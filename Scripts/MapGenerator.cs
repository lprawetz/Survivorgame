using Godot;
using System.Collections.Generic;

namespace SurvivorGame
{
    /// <summary>
    /// Prozeduraler Weltgenerator. Berechnet die Biome in Chunks um alle Spieler herum; gezeichnet wird die Welt
    /// von WorldArt.WorldArtLayer. Höhe, Wasser und Biome kommen aus berechneten Flussgebieten
    /// (Generation.BasinMap, Regeln in Docs/Generierungsregeln.md); alles deterministisch aus dem Seed, sodass
    /// Chunks nahtlos zusammenpassen und beim Wiederbesuch identisch aussehen. Dazu kommen die Grabinseln
    /// (AddForcedTomb), die über die Flussgebiete gelegt werden.
    /// </summary>
    public partial class MapGenerator : Node2D
    {
        [Export] public int ChunkSize          { get; set; } = 16;
        [Export] public int TileSizePx         { get; set; } = 64;
        [Export] public int ViewDistance       { get; set; } = 2;  // Chunks um jeden Spieler
        [Export] public int UnloadDistance     { get; set; } = 4;  // muss > ViewDistance sein
        [Export] public int MaxChunksPerFrame  { get; set; } = 2;

        // Fester Weltseed: 0 = Seed aus dem SaveSystem (fest pro Spielstand).
        [Export] public int WorldSeed { get; set; } = 0;

        private const int TransitionScan = 3;  // Rand um eine Grabinsel, in dem Chunks neu gezeichnet werden (Tiles)

        private int _seed;
        private readonly HashSet<Vector2I> _generatedChunks = new();

        // Biom je erzeugtem Tile (bleibt nach dem Entladen erhalten – für Karte/Fog of War)
        private readonly Dictionary<Vector2I, byte[]> _chunkBiomes = new();

        // Grabinseln: Jede Grabstelle liegt in offenem Wasser und bekommt eine Insel in Friedhofsgröße
        // (über die Flussgebiete gelegt, damit der Friedhof immer Platz hat)
        private readonly List<Vector2I> _forcedTombs = new();
        public const int ForcedTombCore   = 11; // Grab der Helden (Friedhof ~1400×1000 px)
        public const int ForcedTombIsland = 17; // Inselrand (Platz um den Zaun und für den Steg)

        /// <summary>Ein Chunk wurde erzeugt bzw. entladen (für die Weltgrafik).</summary>
        public event System.Action<Vector2I> ChunkGenerated;
        public event System.Action<Vector2I> ChunkUnloaded;

        public int Seed => _seed;
        public IEnumerable<Vector2I> LoadedChunks => _generatedChunks;
        public bool IsChunkLoaded(Vector2I chunk) => _generatedChunks.Contains(chunk);
        /// <summary>Biome eines bereits erzeugten Chunks (ChunkSize² Bytes, Zeile für Zeile) oder null.</summary>
        public byte[] GetChunkBiomeData(Vector2I chunk) => _chunkBiomes.TryGetValue(chunk, out var b) ? b : null;

        public override void _Ready()
        {
            _seed = WorldSeed;
            if (_seed == 0)
            {
                var save = GetNodeOrNull<Core.SaveSystem>("/root/SaveSystem");
                _seed = save != null ? save.GetOrCreateWorldSeed() : Core.SaveSystem.CreateRandomSeed();
            }

            Basins = new Generation.BasinMap(_seed);
        }

        /// <summary>Die Welt aus Flussgebieten: Höhe, Wasser und Biome.</summary>
        public Generation.BasinMap Basins { get; private set; }
        private float _aheadTimer;

        public override void _Process(double delta)
        {
            var anchors = GetPlayerChunks();
            if (anchors.Count == 0) return;
            if ((_aheadTimer -= (float)delta) <= 0f)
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
                _generatedChunks.Remove(chunk);
                ChunkUnloaded?.Invoke(chunk);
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
                    biomes[(y - startY) * ChunkSize + (x - startX)] = (byte)DetermineBiome(x, y);

            _generatedChunks.Add(chunkCoord);
            ChunkGenerated?.Invoke(chunkCoord);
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
            for (int r = 0; r < 1200; r += 2)
                for (int i = -r; i <= r; i += 2)
                    foreach (var t in new[] { new Vector2I(i, -r), new Vector2I(i, r), new Vector2I(-r, i), new Vector2I(r, i) })
                    {
                        var b = DetermineBiome(t.X, t.Y);
                        if (b is BiomeType.Meadow or BiomeType.Forest or BiomeType.Highland)
                            return TileToWorld(t);
                    }
            return TileToWorld(Vector2I.Zero);
        }

        public Vector2I WorldToTile(Vector2 worldPos) => new(Mathf.FloorToInt(worldPos.X / TileSizePx), Mathf.FloorToInt(worldPos.Y / TileSizePx));
        public Vector2  TileToWorld(Vector2I tile)    => new((tile.X + 0.5f) * TileSizePx, (tile.Y + 0.5f) * TileSizePx);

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

        /// <summary>Natürliche Insel an diesem Tile (ohne Cache; Drachenfriedhöfe zählen mit).</summary>
        public bool IsNaturalIsland(int x, int y) => Basins.Tile(x, y) == BiomeType.Island;

        /// <summary>
        /// Schnelle Vorprüfung ohne Cache: false heißt kein Wasser von Natur aus. Spart die teure Biomabfrage in
        /// unerforschtem Gelände.
        /// </summary>
        public bool MaybeWater(int x, int y) => Basins.MaybeWater(x, y);

        /// <summary>Biom ohne Zwischenspeicher und ohne Grabinseln (für Gelände und Wegsuche über große Flächen).</summary>
        public BiomeType NaturalBiome(int x, int y) => Basins.Tile(x, y);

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
            Vector2I tilePos = WorldToTile(worldPos);
            return new Vector2I(
                Mathf.FloorToInt((float)tilePos.X / ChunkSize),
                Mathf.FloorToInt((float)tilePos.Y / ChunkSize));
        }

        private BiomeType DetermineBiome(int x, int y)
        {
            if (_forcedTombs.Count > 0 && TryForcedBiome(x, y, out var forced)) return forced;
            return Basins.Tile(x, y);
        }
    }
}
