using Godot;
using System.Collections.Generic;

namespace SurvivorGame
{
    /// <summary>
    /// Prozeduraler Weltgenerator (TileMapLayer). Erzeugt Chunks um alle Spieler herum.
    ///
    /// Ablauf je Tile (alles deterministisch aus dem Seed → Chunks passen nahtlos
    /// zusammen und sehen beim Wiederbesuch identisch aus):
    ///   1. Rohbiom   – drei Noise-Schichten (Höhe, Feuchtigkeit, Temperatur) + Zonen:
    ///                  Kernzone (&lt; 800 Tiles), Übergangszone (800–1500), Außenzone (&gt; 1500,
    ///                  Extrembiome mischen sich über ExtremeBlendWidth ein). Große Wasserflächen
    ///                  können Inseln mit Sonderbiomen enthalten.
    ///   2. Mindestgröße – zusammenhängende Gebiete unter MinRegionSize (400) Tiles werden
    ///                  vom häufigsten Nachbarbiom übernommen (Flood-Fill, gecacht).
    ///   3. Übergänge – unverträgliche Nachbarn (z. B. Wald ↔ Wüste, Vulkan ↔ Eis) bekommen
    ///                  ein Pflicht-Übergangsband, verträgliche teilweise ein schmales
    ///                  optionales Band. Wiese am Wasser kann im Umkreis von 3 Tiles versumpfen.
    ///   4. Sumpfgrenze – Sumpfgebiete werden durch ein leicht gewelltes Raster aus
    ///                  Nasswiese getrennt, sodass kein Sumpf größer als 800 Tiles wird.
    ///
    /// Ab Generation 4 gilt das alles nicht mehr: Dort kommen Höhe, Wasser und Biome aus berechneten Flussgebieten
    /// (Generation.BasinMap, Regeln in Docs/Generierungsregeln.md).
    ///
    /// Das TileSet wird zur Laufzeit aus den Biom-Texturen gebaut (BiomeCatalog), falls im
    /// Editor keines zugewiesen ist.
    /// </summary>
    public partial class MapGenerator : TileMapLayer
    {
        [Export] public int ChunkSize          { get; set; } = 16;
        [Export] public int TileSizePx         { get; set; } = 64;
        [Export] public int ViewDistance       { get; set; } = 2;  // Chunks um jeden Spieler
        [Export] public int UnloadDistance     { get; set; } = 4;  // muss > ViewDistance sein
        [Export] public int MaxChunksPerFrame  { get; set; } = 2;

        // Fester Weltseed: 0 = Seed aus dem SaveSystem (fest pro Spielstand).
        [Export] public int WorldSeed { get; set; } = 0;

        /// <summary>Entstehungsregeln (WorldList.Generation); 0 = die der Welt.</summary>
        [Export] public int Generation { get; set; } = 0;

        // Zonen in Tiles (GamesPlan Kap. 3/4)
        [Export] public float InnerZoneRadius   { get; set; } = 800f;
        [Export] public float OuterZoneRadius   { get; set; } = 1500f;
        [Export] public float ExtremeBlendWidth { get; set; } = 500f;

        // Regeln (GamesPlan Kap. 4.2)
        [Export] public int MinRegionSize    { get; set; } = 400;
        [Export] public int SwampCellSpacing { get; set; } = 24; // (24-1+2*2)² = 729 ≤ 800

        private const int TransitionScan = 3;  // max. Suchradius für Übergänge (Tiles)
        private const int CacheLimit     = 1_500_000;

        private readonly FastNoiseLite _altitudeNoise    = new();
        private readonly FastNoiseLite _moistureNoise    = new();
        private readonly FastNoiseLite _temperatureNoise = new();
        private readonly FastNoiseLite _blendNoise       = new();
        private readonly FastNoiseLite _islandNoise      = new();
        private readonly FastNoiseLite _specialNoise     = new();
        private readonly FastNoiseLite _swampNoise       = new();
        private readonly FastNoiseLite _wobbleNoise      = new();

        private int _seed;
        private readonly HashSet<Vector2I> _generatedChunks = new();

        // Biom je erzeugtem Tile (bleibt nach dem Entladen erhalten – für Karte/Fog of War)
        private readonly Dictionary<Vector2I, byte[]> _chunkBiomes = new();

        // Grabinseln: Jede Grabstelle liegt in offenem Wasser und bekommt eine Insel in Friedhofsgröße
        // (auch natürliche Gräber, deren Fläche sonst kleiner als der Friedhof sein kann)
        private readonly List<Vector2I> _forcedTombs = new();
        public const int ForcedTombCore   = 11; // Grab der Helden (Friedhof ~1400×1000 px)
        public const int ForcedTombIsland = 17; // Inselrand (Platz um den Zaun und für den Steg)

        private readonly Dictionary<Vector2I, BiomeType> _rawCache   = new();
        private readonly Dictionary<Vector2I, BiomeType> _cleanCache = new();

        // TileSet-Zuordnung
        private readonly Dictionary<BiomeType, int> _variantCount = new();
        private readonly Dictionary<BiomeType, int> _altIds       = new();

        /// <summary>Ein Chunk wurde erzeugt bzw. entladen (z. B. für die neue Weltgrafik).</summary>
        public event System.Action<Vector2I> ChunkGenerated;
        public event System.Action<Vector2I> ChunkUnloaded;

        public int Seed => _seed;
        public IEnumerable<Vector2I> LoadedChunks => _generatedChunks;
        public bool IsChunkLoaded(Vector2I chunk) => _generatedChunks.Contains(chunk);
        /// <summary>Biome eines bereits erzeugten Chunks (ChunkSize² Bytes, Zeile für Zeile) oder null.</summary>
        public byte[] GetChunkBiomeData(Vector2I chunk) => _chunkBiomes.TryGetValue(chunk, out var b) ? b : null;

        private static readonly Vector2I[] Neighbors4 =
            { Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down };

        public override void _Ready()
        {
            _seed = WorldSeed;
            if (_seed == 0)
            {
                var save = GetNodeOrNull<Core.SaveSystem>("/root/SaveSystem");
                _seed = save != null ? save.GetOrCreateWorldSeed() : Core.SaveSystem.CreateRandomSeed();
            }

            if (Generation == 0) Generation = Core.WorldList.Generation(_seed);

            SetupNoise(_altitudeNoise,    0,    0.004f);
            SetupNoise(_moistureNoise,    1000, 0.006f);
            SetupNoise(_temperatureNoise, 2000, 0.005f);
            SetupNoise(_blendNoise,       3000, 0.02f);
            SetupNoise(_islandNoise,      4000, 0.03f);
            SetupNoise(_specialNoise,     5000, 0.008f);
            SetupNoise(_swampNoise,       6000, 0.05f);
            SetupNoise(_wobbleNoise,      7000, 0.04f);

            if (Generation >= 2)
            {
                // Temperatur großflächig und ruhig: Mit diesen Werten liegen Eis und Wüste mindestens rund 110 Kacheln auseinander
                _temperatureNoise.Frequency      = 0.0012f;
                _temperatureNoise.FractalOctaves = 1;
            }

            if (Generation >= 4) Basins = new Generation.BasinMap(_seed);

            BuildTileSet();
        }

        /// <summary>Welt aus Flussgebieten (ab Generation 4), sonst null.</summary>
        public Generation.BasinMap Basins { get; private set; }
        private float _aheadTimer;

        private void SetupNoise(FastNoiseLite noise, int seedOffset, float frequency)
        {
            noise.Seed      = _seed + seedOffset;
            noise.Frequency = frequency;
            noise.NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth;
        }

        public override void _Process(double delta)
        {
            var anchors = GetPlayerChunks();
            if (anchors.Count == 0) return;
            if (Basins != null && (_aheadTimer -= (float)delta) <= 0f)
            {
                _aheadTimer = 0.5f;
                foreach (var a in anchors) Basins.Prepare(a * ChunkSize);
            }

            // Fehlende Chunks sammeln und nach Nähe sortiert mit Zeitbudget erzeugen
            var missing = new List<(Vector2I Chunk, int Dist)>();
            foreach (var anchor in anchors)
                for (int cx = -ViewDistance; cx <= ViewDistance; cx++)
                    for (int cy = -ViewDistance; cy <= ViewDistance; cy++)
                    {
                        var chunk = anchor + new Vector2I(cx, cy);
                        if (!_generatedChunks.Contains(chunk))
                            missing.Add((chunk, Mathf.Max(Mathf.Abs(cx), Mathf.Abs(cy))));
                    }

            missing.Sort((a, b) => a.Dist.CompareTo(b.Dist));
            int budget = MaxChunksPerFrame;
            foreach (var (chunk, dist) in missing)
            {
                if (_generatedChunks.Contains(chunk)) continue;
                // Direkt angrenzende Chunks immer sofort erzeugen, sonst sieht man Lücken
                if (budget <= 0 && dist > 1) break;
                GenerateChunk(chunk);
                budget--;
            }

            UnloadDistantChunks(anchors);
        }

        /// <summary>Erzeugt sofort alle Chunks im Umkreis einer Weltposition (z. B. beim Spawn).</summary>
        public void GenerateAround(Vector2 worldPos)
        {
            var center = WorldToChunk(worldPos);
            for (int cx = -ViewDistance; cx <= ViewDistance; cx++)
                for (int cy = -ViewDistance; cy <= ViewDistance; cy++)
                {
                    var chunk = center + new Vector2I(cx, cy);
                    if (!_generatedChunks.Contains(chunk)) GenerateChunk(chunk);
                }
        }

        private List<Vector2I> GetPlayerChunks()
        {
            var result = new List<Vector2I>();
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Node2D p && IsInstanceValid(p))
                {
                    var c = WorldToChunk(p.GlobalPosition);
                    if (!result.Contains(c)) result.Add(c);
                }
            return result;
        }

        // Entlädt Chunks, die von ALLEN Spielern weiter als UnloadDistance entfernt sind.
        private void UnloadDistantChunks(List<Vector2I> anchors)
        {
            var toUnload = new List<Vector2I>();
            foreach (var chunk in _generatedChunks)
            {
                bool near = false;
                foreach (var a in anchors)
                    if (Mathf.Abs(chunk.X - a.X) <= UnloadDistance && Mathf.Abs(chunk.Y - a.Y) <= UnloadDistance)
                    { near = true; break; }
                if (!near) toUnload.Add(chunk);
            }

            foreach (var chunk in toUnload)
            {
                int startX = chunk.X * ChunkSize, startY = chunk.Y * ChunkSize;
                for (int x = startX; x < startX + ChunkSize; x++)
                    for (int y = startY; y < startY + ChunkSize; y++)
                        EraseCell(new Vector2I(x, y));
                _generatedChunks.Remove(chunk);
                ChunkUnloaded?.Invoke(chunk);
            }

            if (_rawCache.Count > CacheLimit || _cleanCache.Count > CacheLimit)
            {
                _rawCache.Clear();
                _cleanCache.Clear();
            }
        }

        private void GenerateChunk(Vector2I chunkCoord)
        {
            int startX = chunkCoord.X * ChunkSize;
            int startY = chunkCoord.Y * ChunkSize;

            if (!_chunkBiomes.TryGetValue(chunkCoord, out var biomes))
            {
                biomes = new byte[ChunkSize * ChunkSize];
                _chunkBiomes[chunkCoord] = biomes;
            }

            for (int x = startX; x < startX + ChunkSize; x++)
                for (int y = startY; y < startY + ChunkSize; y++)
                {
                    var biome = DetermineBiome(x, y);
                    biomes[(y - startY) * ChunkSize + (x - startX)] = (byte)biome;
                    PlaceTile(new Vector2I(x, y), biome);
                }

            _generatedChunks.Add(chunkCoord);
            ChunkGenerated?.Invoke(chunkCoord);
        }

        private void PlaceTile(Vector2I cell, BiomeType biome)
        {
            var (group, _) = BiomeCatalog.Visuals[biome];
            int variants = _variantCount.TryGetValue(group, out int n) ? n : 1;
            int variant  = (int)(Hash(cell.X, cell.Y) % (uint)variants);
            int alt      = _altIds.TryGetValue(biome, out int a) ? a : 0;
            SetCell(cell, (int)group, new Vector2I(variant, 0), alt);
        }

        // ─── Öffentliche Abfragen ─────────────────────────────────────────

        /// <summary>Gibt das Biom an einer Weltposition zurück (für Gegner-Spawns, Boni, …).</summary>
        public BiomeType GetBiomeAt(Vector2 worldPos)
        {
            return GetBiomeAtTile(WorldToTile(worldPos));
        }

        /// <summary>Sucht spiralförmig vom Weltzentrum aus einen guten Startplatz (Wiese/Wald).</summary>
        public Vector2 FindSpawnPoint()
        {
            for (int r = 0; r < (Basins != null ? 1200 : 300); r += 2)
                for (int i = -r; i <= r; i += 2)
                    foreach (var t in new[] { new Vector2I(i, -r), new Vector2I(i, r), new Vector2I(-r, i), new Vector2I(r, i) })
                    {
                        var b = DetermineBiome(t.X, t.Y);
                        if (b is BiomeType.Meadow or BiomeType.Forest or BiomeType.Highland)
                            return ToGlobal(MapToLocal(t));
                    }
            return ToGlobal(MapToLocal(Vector2I.Zero));
        }

        public Vector2I WorldToTile(Vector2 worldPos) => LocalToMap(ToLocal(worldPos));
        public Vector2  TileToWorld(Vector2I tile)    => ToGlobal(MapToLocal(tile));

        /// <summary>
        /// Biom eines Tiles. Bereits erzeugte Tiles kommen aus dem Speicher (schnell),
        /// alle anderen werden berechnet.
        /// </summary>
        public BiomeType GetBiomeAtTile(Vector2I tile)
        {
            var chunk = new Vector2I(Mathf.FloorToInt((float)tile.X / ChunkSize),
                                     Mathf.FloorToInt((float)tile.Y / ChunkSize));
            if (_chunkBiomes.TryGetValue(chunk, out var biomes))
                return (BiomeType)biomes[(tile.Y - chunk.Y * ChunkSize) * ChunkSize + (tile.X - chunk.X * ChunkSize)];
            return DetermineBiome(tile.X, tile.Y);
        }

        /// <summary>
        /// Prüft ohne Cache, ob an einem Tile natürlich ein Grab der Helden liegt
        /// (dieselben Bedingungen wie in RawBiome). Für die Grabsuche über große Flächen.
        /// </summary>
        public bool IsNaturalHeroTomb(int x, int y)
        {
            if (Basins != null) return false;   // Gräber bekommen dort immer eine eigene Insel (AddForcedTomb)
            if (_altitudeNoise.GetNoise2D(x, y) >= -0.5f) return false;
            if (_islandNoise.GetNoise2D(x, y)   <= 0.45f) return false;
            if (_specialNoise.GetNoise2D(x, y)  <= 0.45f) return false;
            float dist = Mathf.Sqrt((float)x * x + (float)y * y);
            return !(dist > OuterZoneRadius && _specialNoise.GetNoise2D(y, x) > 0f);
        }

        /// <summary>Natürliche Insel an diesem Tile (ohne Cache, wie in RawBiome; Gräber und Drachenfriedhöfe zählen mit).</summary>
        public bool IsNaturalIsland(int x, int y) => Basins != null ? Basins.Tile(x, y) == BiomeType.Island :
            _altitudeNoise.GetNoise2D(x, y) < -0.5f && _islandNoise.GetNoise2D(x, y) > 0.45f;

        /// <summary>
        /// Schnelle Vorprüfung ohne Cache: false heißt kein Wasser von Natur aus (zu hoch für jede Zone; nur
        /// winzige Flecken im See werden beim Bereinigen noch zu Wasser). Spart die teure Biomabfrage in
        /// unerforschtem Gelände.
        /// </summary>
        public bool MaybeWater(int x, int y) => Basins != null ? Basins.MaybeWater(x, y) : _altitudeNoise.GetNoise2D(x, y) < -0.2f;

        /// <summary>
        /// Legt eine Grabinsel (Grab der Helden mit Inselrand) an einem Tile an; das Wasser drumherum bleibt,
        /// wie es ist. Bereits erzeugte Chunks in dem Bereich werden neu gezeichnet.
        /// </summary>
        public void AddForcedTomb(Vector2I centerTile)
        {
            if (_forcedTombs.Contains(centerTile)) return;
            _forcedTombs.Add(centerTile);
            int r = ForcedTombIsland + TransitionScan;
            int fromX = Mathf.FloorToInt((float)(centerTile.X - r) / ChunkSize);
            int fromY = Mathf.FloorToInt((float)(centerTile.Y - r) / ChunkSize);
            int toX   = Mathf.FloorToInt((float)(centerTile.X + r) / ChunkSize);
            int toY   = Mathf.FloorToInt((float)(centerTile.Y + r) / ChunkSize);
            for (int cx = fromX; cx <= toX; cx++)
                for (int cy = fromY; cy <= toY; cy++)
                {
                    var chunk = new Vector2I(cx, cy);
                    if (_generatedChunks.Contains(chunk)) GenerateChunk(chunk);
                    else _chunkBiomes.Remove(chunk);
                }
        }

        /// <summary>Liegt dieses Tile auf oder nahe einer Grabinsel (ForcedTombIsland + margin Kacheln)?</summary>
        public bool NearForcedTomb(Vector2I tile, int margin)
        {
            int r = ForcedTombIsland + margin;
            foreach (var c in _forcedTombs)
                if ((tile - c).LengthSquared() <= r * r) return true;
            return false;
        }

        private bool TryForcedBiome(int x, int y, out BiomeType biome)
        {
            biome = BiomeType.Water;
            foreach (var c in _forcedTombs)
            {
                int dx = x - c.X, dy = y - c.Y;
                int d2 = dx * dx + dy * dy;
                if (d2 > ForcedTombIsland * ForcedTombIsland) continue;
                biome = d2 <= ForcedTombCore * ForcedTombCore ? BiomeType.HeroTomb : BiomeType.Island;
                return true;
            }
            return false;
        }

        public Vector2I WorldToChunk(Vector2 worldPos)
        {
            Vector2I tilePos = LocalToMap(ToLocal(worldPos));
            return new Vector2I(
                Mathf.FloorToInt((float)tilePos.X / ChunkSize),
                Mathf.FloorToInt((float)tilePos.Y / ChunkSize));
        }

        // ─── Stufe 1: Rohbiom ─────────────────────────────────────────────

        private BiomeType RawBiome(int x, int y)
        {
            var key = new Vector2I(x, y);
            if (_rawCache.TryGetValue(key, out var cached)) return cached;
            return _rawCache[key] = NaturalBiome(x, y);
        }

        /// <summary>Rohbiom ohne Zwischenspeicher und ohne Bereinigung (für Gelände und Wegsuche über große Flächen).</summary>
        public BiomeType NaturalBiome(int x, int y)
        {
            if (Basins != null) return Basins.Tile(x, y);
            float dist     = Mathf.Sqrt((float)x * x + (float)y * y);
            float altitude = _altitudeNoise.GetNoise2D(x, y);
            float moisture = _moistureNoise.GetNoise2D(x, y);

            BiomeType biome;
            if (dist < InnerZoneRadius)
            {
                biome = DetermineInnerBiome(altitude, moisture);
            }
            else
            {
                // Ab der Außenzone mischen sich Extrembiome allmählich ein
                float extremeWeight = Mathf.Clamp((dist - OuterZoneRadius) / ExtremeBlendWidth, 0f, 1f);
                float blend         = _blendNoise.GetNoise2D(x, y) * 0.5f + 0.5f;
                biome = blend < extremeWeight
                    ? Generation >= 2 ? DetermineClimateBiome(altitude, moisture, _temperatureNoise.GetNoise2D(x, y))
                                      : DetermineFarBiome(altitude, moisture, _temperatureNoise.GetNoise2D(x, y))
                    : DetermineTransitionZoneBiome(altitude, moisture);
            }

            // Inseln in großen, tiefen Wasserflächen
            if (biome is BiomeType.Water or BiomeType.FrozenWater && altitude < -0.5f &&
                _islandNoise.GetNoise2D(x, y) > 0.45f)
            {
                biome = BiomeType.Island;
                float special = _specialNoise.GetNoise2D(x, y);
                if (special > 0.45f)
                    biome = dist > OuterZoneRadius && _specialNoise.GetNoise2D(y, x) > 0f
                        ? BiomeType.DragonGraveyard
                        : BiomeType.HeroTomb;
            }
            return biome;
        }

        // Kernzone: lebendige, grüne Biome
        private static BiomeType DetermineInnerBiome(float altitude, float moisture)
        {
            if (altitude < -0.35f)                       return BiomeType.Water;
            if (altitude < -0.10f && moisture > 0.15f)   return BiomeType.Swamp;
            if (altitude <  0.25f && moisture > 0.20f)   return BiomeType.Forest;
            if (altitude <  0.25f)                       return BiomeType.Meadow;
            return BiomeType.Mountains;
        }

        // Übergangszone: noch Kernbiome, aber rauer – mehr Wasser und Gebirge, weniger Wald
        private static BiomeType DetermineTransitionZoneBiome(float altitude, float moisture)
        {
            if (altitude < -0.28f)                       return BiomeType.Water;
            if (altitude < -0.10f && moisture > 0.25f)   return BiomeType.Swamp;
            if (altitude <  0.15f && moisture > 0.30f)   return BiomeType.Forest;
            if (altitude <  0.15f)                       return BiomeType.Meadow;
            return BiomeType.Mountains;
        }

        // Außenzone nach Klima: Eis – Kältesteppe – gemäßigt – Halbwüste – Wüste. Die Temperatur ändert sich stetig,
        // deshalb liegt zwischen Eis und Wüste immer das ganze gemäßigte Band mit seinen grünen Biomen.
        private static BiomeType DetermineClimateBiome(float altitude, float moisture, float temperature)
        {
            if (temperature < -0.28f)
            {
                if (altitude < -0.25f) return BiomeType.FrozenWater;
                return altitude > 0.30f ? BiomeType.IceMountain : BiomeType.IceWaste;
            }
            if (temperature > 0.28f)
            {
                if (altitude < -0.25f) return BiomeType.Water;
                return altitude > 0.30f ? BiomeType.Volcano : BiomeType.Desert;
            }
            if (altitude < -0.25f) return BiomeType.Water;
            if (altitude >  0.28f) return BiomeType.Mountains;
            if (temperature < -0.18f) return BiomeType.ColdSteppe;
            if (temperature >  0.18f) return BiomeType.SemiDesert;
            return DetermineTransitionZoneBiome(altitude, moisture);
        }

        // Außenzone (Welten der Generation 1): kalt, trocken, vulkanisch, wasserreich
        private static BiomeType DetermineFarBiome(float altitude, float moisture, float temperature)
        {
            if (temperature < -0.10f)
            {
                if (altitude < -0.25f) return BiomeType.FrozenWater;
                if (altitude >  0.30f) return BiomeType.IceMountain;
                return BiomeType.IceWaste;
            }
            if (temperature > 0.15f)
            {
                if (altitude < -0.25f) return BiomeType.Water;
                if (altitude >  0.35f) return BiomeType.Volcano;
                return BiomeType.Desert;
            }
            // Gemäßigtes Band zwischen heiß und kalt
            if (altitude < -0.20f) return BiomeType.Water;
            if (altitude >  0.35f) return BiomeType.Mountains;
            return moisture > 0f ? BiomeType.IceWaste : BiomeType.Desert;
        }

        // ─── Stufe 2: Mindestgröße ────────────────────────────────────────

        private static bool IsExemptFromMinSize(BiomeType b) =>
            b is BiomeType.Island or BiomeType.DragonGraveyard or BiomeType.HeroTomb;

        private BiomeType CleanedBiome(int x, int y)
        {
            var start = new Vector2I(x, y);
            if (_cleanCache.TryGetValue(start, out var cached)) return cached;

            BiomeType raw = RawBiome(x, y);
            if (IsExemptFromMinSize(raw))
            {
                _cleanCache[start] = raw;
                return raw;
            }

            // Flood-Fill (4er-Nachbarschaft) bis MinRegionSize – größer heißt „groß genug"
            var visited = new HashSet<Vector2I> { start };
            var queue   = new Queue<Vector2I>();
            var border  = new Dictionary<BiomeType, int>();
            queue.Enqueue(start);

            while (queue.Count > 0 && visited.Count < MinRegionSize)
            {
                var cur = queue.Dequeue();
                foreach (var d in Neighbors4)
                {
                    var n = cur + d;
                    if (visited.Contains(n)) continue;
                    var nb = RawBiome(n.X, n.Y);
                    if (nb == raw)
                    {
                        // Nachbar desselben Gebiets ist bereits als „groß genug" bekannt
                        // (kleine Gebiete werden immer durch ein anderes Biom ersetzt)
                        if (_cleanCache.TryGetValue(n, out var known) && known == raw)
                        {
                            foreach (var v in visited) _cleanCache[v] = raw;
                            return raw;
                        }
                        visited.Add(n);
                        queue.Enqueue(n);
                    }
                    else
                    {
                        border.TryGetValue(nb, out int c);
                        border[nb] = c + 1;
                    }
                }
            }

            BiomeType result = raw;
            if (visited.Count < MinRegionSize && queue.Count == 0 && border.Count > 0)
            {
                // Zu kleines Gebiet: das häufigste angrenzende Biom übernimmt es
                int best = -1;
                foreach (var kv in border)
                    if (kv.Value > best || (kv.Value == best && kv.Key < result))
                    { best = kv.Value; result = kv.Key; }
            }

            foreach (var v in visited)
                _cleanCache[v] = result;
            return result;
        }

        // ─── Stufe 3 + 4: Übergänge und Sumpfgrenze ───────────────────────

        private readonly struct TransitionRule
        {
            public BiomeType Result   { get; }
            public int       Width    { get; }
            public int       Priority { get; }
            public TransitionRule(BiomeType result, int width, int priority)
            { Result = result; Width = width; Priority = priority; }
        }

        // Gerichtete Regeln: (eigenes Biom, Nachbar) → Übergangsbiom für das eigene Tile.
        // Pflicht-Übergänge (Kap. 5.2) gelten beidseitig mit Breite 2, optionale (Kap. 6.3)
        // nur auf einer Seite mit Breite 1.
        private static readonly Dictionary<(BiomeType, BiomeType), TransitionRule> Rules = BuildRules();

        private static Dictionary<(BiomeType, BiomeType), TransitionRule> BuildRules()
        {
            var r = new Dictionary<(BiomeType, BiomeType), TransitionRule>();
            void Both(BiomeType a, BiomeType b, BiomeType result, int width = 2, int prio = 10)
            {
                r[(a, b)] = new TransitionRule(result, width, prio);
                r[(b, a)] = new TransitionRule(result, width, prio);
            }
            void One(BiomeType self, BiomeType other, BiomeType result, int width = 1, int prio = 1)
                => r[(self, other)] = new TransitionRule(result, width, prio);

            // Pflicht: nicht direkt benachbart
            Both(BiomeType.Forest,  BiomeType.Desert,      BiomeType.SemiDesert);
            Both(BiomeType.Desert,  BiomeType.IceWaste,    BiomeType.ColdSteppe);
            Both(BiomeType.Desert,  BiomeType.IceMountain, BiomeType.ColdSteppe);
            Both(BiomeType.Desert,  BiomeType.FrozenWater, BiomeType.ColdSteppe);
            Both(BiomeType.Volcano, BiomeType.IceMountain, BiomeType.AshSnowSlope, 2, 12); // „Kampfzone"
            Both(BiomeType.Volcano, BiomeType.IceWaste,    BiomeType.AshSnowSlope, 2, 12);
            Both(BiomeType.Volcano, BiomeType.FrozenWater, BiomeType.AshSnowSlope, 2, 12);
            Both(BiomeType.Swamp,   BiomeType.Volcano,     BiomeType.AshPlain);
            Both(BiomeType.Forest,  BiomeType.Volcano,     BiomeType.ScarredSlope);
            Both(BiomeType.Meadow,  BiomeType.Volcano,     BiomeType.ScarredSlope);
            foreach (var core in new[] { BiomeType.Forest, BiomeType.Meadow, BiomeType.Swamp })
                foreach (var ice in new[] { BiomeType.IceWaste, BiomeType.IceMountain, BiomeType.FrozenWater })
                    Both(core, ice, BiomeType.ColdSteppe, 2, 8);

            // Optional: schmale Übergangsbänder zwischen verträglichen Biomen
            One(BiomeType.Meadow,      BiomeType.Mountains,   BiomeType.Highland);
            One(BiomeType.Meadow,      BiomeType.Swamp,       BiomeType.WetMeadow);
            One(BiomeType.IceWaste,    BiomeType.Water,       BiomeType.FrostCoast);
            One(BiomeType.Desert,      BiomeType.Volcano,     BiomeType.AshPlain);
            One(BiomeType.IceMountain, BiomeType.FrozenWater, BiomeType.GlacierShore);
            One(BiomeType.Meadow,      BiomeType.Desert,      BiomeType.SemiDesert);
            return r;
        }

        private BiomeType DetermineBiome(int x, int y)
        {
            if (_forcedTombs.Count > 0 && TryForcedBiome(x, y, out var forced)) return forced;
            if (Basins != null) return Basins.Tile(x, y);

            BiomeType self = CleanedBiome(x, y);
            if (IsExemptFromMinSize(self)) return self;

            BiomeType result   = self;
            int       bestPrio = 0;
            int       bestDist = int.MaxValue;
            bool      nearWater = false;

            for (int dy = -TransitionScan; dy <= TransitionScan; dy++)
                for (int dx = -TransitionScan; dx <= TransitionScan; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int d = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
                    BiomeType other = CleanedBiome(x + dx, y + dy);
                    if (other == self) continue;

                    if (other == BiomeType.Water) nearWater = true;

                    if (Rules.TryGetValue((self, other), out var rule) && d <= rule.Width &&
                        (rule.Priority > bestPrio || (rule.Priority == bestPrio && d < bestDist)))
                    {
                        result   = rule.Result;
                        bestPrio = rule.Priority;
                        bestDist = d;
                    }
                }

            // Wasser trifft Wiese: im Umkreis von 3 Tiles kann sich Sumpf bilden
            if (bestPrio < 5 && self == BiomeType.Meadow && nearWater && _swampNoise.GetNoise2D(x, y) > 0f)
                result = BiomeType.Swamp;

            // Sumpfgebiete per gewelltem Raster begrenzen (max. 800 Tiles)
            if (result == BiomeType.Swamp && IsOnSwampCellBorder(x, y))
                result = BiomeType.WetMeadow;

            return result;
        }

        private bool IsOnSwampCellBorder(int x, int y)
        {
            int s    = SwampCellSpacing;
            int offX = Mathf.RoundToInt(_wobbleNoise.GetNoise1D(y) * 2f);
            int offY = Mathf.RoundToInt(_wobbleNoise.GetNoise1D(x + 10000) * 2f);
            return Mathf.PosMod(x - offX, s) == 0 || Mathf.PosMod(y - offY, s) == 0;
        }

        private uint Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)_seed;
                h ^= (uint)x * 374761393u;
                h  = (h << 13) | (h >> 19);
                h ^= (uint)y * 668265263u;
                h *= 2246822519u;
                h ^= h >> 15;
                return h;
            }
        }

        // ─── TileSet zur Laufzeit ─────────────────────────────────────────

        private void BuildTileSet()
        {
            if (TileSet != null && TileSet.GetSourceCount() > 0)
            {
                GD.Print("[MapGenerator] Nutze TileSet aus dem Editor.");
                return;
            }

            int t = TileSizePx;
            var tileSet = new TileSet { TileSize = new Vector2I(t, t) };

            foreach (var (group, defs) in BiomeCatalog.TextureGroups)
            {
                var atlasImage = Image.CreateEmpty(t * defs.Length, t, false, Image.Format.Rgba8);
                for (int i = 0; i < defs.Length; i++)
                {
                    var img = LoadTileImage(defs[i], group, t);
                    atlasImage.BlitRect(img, new Rect2I(0, 0, t, t), new Vector2I(i * t, 0));
                }

                var source = new TileSetAtlasSource
                {
                    Texture           = ImageTexture.CreateFromImage(atlasImage),
                    TextureRegionSize = new Vector2I(t, t),
                };
                tileSet.AddSource(source, (int)group);
                for (int i = 0; i < defs.Length; i++)
                    source.CreateTile(new Vector2I(i, 0));
                _variantCount[group] = defs.Length;
            }

            // Eingefärbte Alternativen für Übergangs- und Sonderbiome
            foreach (var (biome, (group, tint)) in BiomeCatalog.Visuals)
            {
                if (tint == Colors.White) continue;
                var source = (TileSetAtlasSource)tileSet.GetSource((int)group);
                int altId = -1;
                for (int i = 0; i < _variantCount[group]; i++)
                {
                    var coords = new Vector2I(i, 0);
                    int id = source.CreateAlternativeTile(coords, altId); // gleiche ID für alle Varianten
                    altId = id;
                    source.GetTileData(coords, id).Modulate = tint;
                }
                _altIds[biome] = altId;
            }

            TileSet = tileSet;
        }

        private static Image LoadTileImage(BiomeCatalog.TextureDef def, BiomeType group, int size)
        {
            Image img = null;
            if (ResourceLoader.Exists(def.Path))
            {
                img = GD.Load<Texture2D>(def.Path)?.GetImage();
                if (img != null)
                {
                    if (img.IsCompressed()) img.Decompress();
                    img.Convert(Image.Format.Rgba8);
                    if (def.Region is Rect2I region)
                        img = img.GetRegion(region);
                }
            }

            if (img == null)
            {
                GD.PushWarning($"[MapGenerator] Textur nicht ladbar: {def.Path} – nutze Ersatzfarbe.");
                img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
                img.Fill(BiomeCatalog.FallbackColors.TryGetValue(group, out var c) ? c : Colors.Magenta);
                return img;
            }

            if (img.GetWidth() != size || img.GetHeight() != size)
                img.Resize(size, size, Image.Interpolation.Lanczos);
            return img;
        }
    }
}
