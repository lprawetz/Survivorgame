using Godot;
using System.Collections.Generic;

namespace SurvivorGame
{
    /// <summary>
    /// Merkt sich, welche Tiles die Spieler schon gesehen haben, und das Biom dieser Tiles
    /// (für Minikarte und Kartenbildschirm). Unbekanntes Gebiet bleibt dunkel.
    ///
    /// Gespeichert wird je Chunk (16×16 Tiles) ein Byte pro Tile: 255 = unbekannt,
    /// sonst der BiomeType. Die Daten liegen im WorldAtlas des Seeds und bleiben damit
    /// über alle Runden erhalten.
    /// </summary>
    public partial class FogOfWar : Node
    {
        public const byte Unknown = 255;
        private const int ChunkSize = 16;

        [Export] public int   RevealRadius   { get; set; } = 14;   // Tiles um jeden Spieler
        [Export] public float RevealInterval { get; set; } = 0.2f;

        private Dictionary<Vector2I, byte[]> _known = new();
        private MapGenerator _map;
        private float _timer;

        /// <summary>Zählt hoch, wenn neue Tiles aufgedeckt wurden (Minikarte zeichnet dann neu).</summary>
        public int Revision { get; private set; }

        public override void _Ready()
        {
            AddToGroup("fog_of_war");
        }

        /// <summary>Mit Atlas: aufgedeckte Gebiete gehören zur Welt und bleiben über Runden erhalten.</summary>
        public void Setup(MapGenerator map, Core.WorldAtlas atlas = null)
        {
            _map = map;
            if (atlas != null) { _known = atlas.Fog; Revision++; }
        }

        public override void _Process(double delta)
        {
            if (_map == null) return;
            _timer -= (float)delta;
            if (_timer > 0f) return;
            _timer = RevealInterval;

            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && IsInstanceValid(p))
                    Reveal(_map.WorldToTile(p.GlobalPosition), RevealRadius);
        }

        /// <summary>Deckt einen Kreis um ein Tile auf.</summary>
        public void Reveal(Vector2I center, int radius)
        {
            bool changed = false;
            int r2 = radius * radius;
            for (int dy = -radius; dy <= radius; dy++)
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (dx * dx + dy * dy > r2) continue;
                    var tile = new Vector2I(center.X + dx, center.Y + dy);
                    var data = ChunkData(tile, out int index, create: true);
                    // Auch Bekanntes neu lesen: die Karte stammt evtl. aus einer früheren Runde
                    // (z. B. stand die Grabinsel damals woanders)
                    byte biome = (byte)_map.GetBiomeAtTile(tile);
                    if (data[index] == biome) continue;
                    data[index] = biome;
                    changed = true;
                }
            if (changed) Revision++;
        }

        /// <summary>Deckt einen Ring zwischen zwei Radien auf (Türme decken so nach und nach auf, ohne Ruckeln).</summary>
        public void RevealRing(Vector2I center, int innerRadius, int outerRadius)
        {
            bool changed = false;
            int ri2 = innerRadius * innerRadius, ro2 = outerRadius * outerRadius;
            for (int dy = -outerRadius; dy <= outerRadius; dy++)
                for (int dx = -outerRadius; dx <= outerRadius; dx++)
                {
                    int d2 = dx * dx + dy * dy;
                    if (d2 > ro2 || d2 < ri2) continue;
                    var tile = new Vector2I(center.X + dx, center.Y + dy);
                    var data = ChunkData(tile, out int index, create: true);
                    byte biome = (byte)_map.GetBiomeAtTile(tile);
                    if (data[index] == biome) continue;
                    data[index] = biome;
                    changed = true;
                }
            if (changed) Revision++;
        }

        /// <summary>Liest bereits aufgedeckte Tiles in einem Bereich neu ein (z. B. neue Grabinsel).</summary>
        public void RefreshArea(Vector2I center, int radius)
        {
            for (int dy = -radius; dy <= radius; dy++)
                for (int dx = -radius; dx <= radius; dx++)
                {
                    var tile = new Vector2I(center.X + dx, center.Y + dy);
                    var data = ChunkData(tile, out int index, create: false);
                    if (data == null || data[index] == Unknown) continue;
                    data[index] = (byte)_map.GetBiomeAtTile(tile);
                }
            Revision++;
        }

        // ─── Spielstand ───────────────────────────────────────────────────

        /// <summary>Aufgedeckte Chunks als „x,y" → Base64 (256 Bytes je Chunk).</summary>
        public Godot.Collections.Dictionary CaptureState()
        {
            var d = new Godot.Collections.Dictionary();
            foreach (var (key, data) in _known)
                d[$"{key.X},{key.Y}"] = Marshalls.RawToBase64(data);
            return d;
        }

        public void RestoreState(Godot.Collections.Dictionary d)
        {
            foreach (var (k, v) in d)
            {
                var parts = k.AsString().Split(',');
                if (parts.Length != 2 || !int.TryParse(parts[0], out int x) || !int.TryParse(parts[1], out int y)) continue;
                byte[] data = Marshalls.Base64ToRaw(v.AsString());
                if (data.Length == ChunkSize * ChunkSize) _known[new Vector2I(x, y)] = data;
            }
            Revision++;
        }

        public bool IsRevealed(Vector2I tile)
        {
            var data = ChunkData(tile, out int index, create: false);
            return data != null && data[index] != Unknown;
        }

        /// <summary>Rohdaten eines Chunks über seine Chunk-Koordinate (Index = y * 16 + x).</summary>
        public bool TryGetChunk(Vector2I chunk, out byte[] data) => _known.TryGetValue(chunk, out data);

        public const int ChunkTiles = ChunkSize;

        /// <summary>
        /// Rohdaten eines Chunks (oder null). index = Position des Tiles im Array.
        /// Für schnelles Zeichnen der Minikarte.
        /// </summary>
        public byte[] ChunkData(Vector2I tile, out int index, bool create = false)
        {
            int cx = Mathf.FloorToInt((float)tile.X / ChunkSize);
            int cy = Mathf.FloorToInt((float)tile.Y / ChunkSize);
            index = (tile.Y - cy * ChunkSize) * ChunkSize + (tile.X - cx * ChunkSize);

            var key = new Vector2I(cx, cy);
            if (_known.TryGetValue(key, out var data)) return data;
            if (!create) return null;

            data = new byte[ChunkSize * ChunkSize];
            System.Array.Fill(data, Unknown);
            _known[key] = data;
            return data;
        }
    }
}
