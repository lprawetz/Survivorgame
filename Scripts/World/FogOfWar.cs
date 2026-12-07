using Godot;
using System.Collections.Generic;

namespace SurvivorGame
{
    /// <summary>
    /// Merkt sich, welche Tiles die Spieler in dieser Runde schon gesehen haben, und das
    /// Biom dieser Tiles (für die Minikarte). Unbekanntes Gebiet bleibt dunkel.
    ///
    /// Gespeichert wird je Chunk (16×16 Tiles) ein Byte pro Tile: 255 = unbekannt,
    /// sonst der BiomeType. Die Daten gelten nur für die laufende Runde.
    /// </summary>
    public partial class FogOfWar : Node
    {
        public const byte Unknown = 255;
        private const int ChunkSize = 16;

        [Export] public int   RevealRadius   { get; set; } = 14;   // Tiles um jeden Spieler
        [Export] public float RevealInterval { get; set; } = 0.2f;

        private readonly Dictionary<Vector2I, byte[]> _known = new();
        private MapGenerator _map;
        private float _timer;

        /// <summary>Zählt hoch, wenn neue Tiles aufgedeckt wurden (Minikarte zeichnet dann neu).</summary>
        public int Revision { get; private set; }

        public override void _Ready()
        {
            AddToGroup("fog_of_war");
        }

        public void Setup(MapGenerator map) => _map = map;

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
                    if (data[index] != Unknown) continue;
                    data[index] = (byte)_map.GetBiomeAtTile(tile);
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
