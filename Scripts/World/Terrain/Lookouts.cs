using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Terrain
{
    /// <summary>
    /// Aussichtspunkte (Docs/Gelaende_Zielbild.md): auf Pässen (höchster Punkt eines Wegs zwischen zwei Anhöhen) und Kuppen
    /// (Hügel oder Bergrücken, die deutlich über ihre Umgebung ragen). Höchstens einer je Gebiet von <see cref="Cell"/> px,
    /// markiert mit einem Steinmann. Stehen alle Spieler dort, zoomt die Kamera langsam heraus (CoopCamera).
    /// Alles folgt aus dem Seed; gerechnet wird mit der Grundform (BaseHeight), ohne Chunks zu berechnen.
    /// </summary>
    public partial class Lookouts : Node
    {
        public const float Cell = 3072f;           // ein Aussichtspunkt höchstens je Gebiet
        public const float Reach = 260f;           // so nah muss jeder Spieler am Steinmann stehen
        private const float MinHeight = 180f;
        private const float MinRise = 130f;        // Kuppe: so viel höher als der Ring im Abstand Ring
        private const float Ring = 1024f;

        private static Lookouts _instance;
        private TerrainMap _terrain;
        private MapGenerator _map;
        private readonly Dictionary<Vector2I, Vector2?> _cells = new();
        private readonly Dictionary<Vector2I, Node2D> _markers = new();

        public override void _EnterTree() => _instance = this;
        public override void _ExitTree()
        {
            if (_instance == this) _instance = null;
            if (_map != null) { _map.ChunkGenerated -= OnChunk; _map.ChunkUnloaded -= OnUnload; }
        }

        public override void _Ready()
        {
            _terrain = GameWorld.Instance.Terrain;
            _map = GameWorld.Instance.Map;
            _map.ChunkGenerated += OnChunk;
            _map.ChunkUnloaded += OnUnload;
            foreach (var c in new List<Vector2I>(_map.LoadedChunks)) OnChunk(c);
        }

        private float ChunkPx => _map.ChunkSize * _map.TileSizePx;

        private void OnChunk(Vector2I chunk)
        {
            var mid = (new Vector2(chunk.X, chunk.Y) + new Vector2(0.5f, 0.5f)) * ChunkPx;
            var cell = new Vector2I(Mathf.FloorToInt(mid.X / Cell), Mathf.FloorToInt(mid.Y / Cell));
            if (_markers.ContainsKey(cell) || Find(cell) is not Vector2 at) return;
            if (new Vector2I(Mathf.FloorToInt(at.X / ChunkPx), Mathf.FloorToInt(at.Y / ChunkPx)) != chunk) return;
            var marker = new Cairn { Name = $"Lookout_{cell.X}_{cell.Y}", Position = at - new Vector2(0f, Elevation.FootLift) };
            GameWorld.Instance.Entities.AddChild(marker);
            _markers[cell] = marker;
        }

        private void OnUnload(Vector2I chunk)
        {
            foreach (var (cell, m) in new List<KeyValuePair<Vector2I, Node2D>>(_markers))
            {
                var at = m.Position + new Vector2(0f, Elevation.FootLift);
                if (new Vector2I(Mathf.FloorToInt(at.X / ChunkPx), Mathf.FloorToInt(at.Y / ChunkPx)) != chunk) continue;
                m.QueueFree();
                _markers.Remove(cell);
            }
        }

        /// <summary>Aussichtspunkt eines Gebiets (Fußpunkt) oder null.</summary>
        private Vector2? Find(Vector2I cell)
        {
            if (_cells.TryGetValue(cell, out var v)) return v;
            var rect = new Rect2(new Vector2(cell.X, cell.Y) * Cell, new Vector2(Cell, Cell));
            Vector2? best = null; float score = 0f;

            // Pässe: höchster Punkt eines Wegabschnitts, links und rechts davon steigt es an
            foreach (var (a, b) in _terrain.Roads.SegmentsNear(rect))
            {
                float len = a.DistanceTo(b);
                for (float t = 0f; t <= len; t += 128f)
                {
                    var p = a.Lerp(b, len < 1f ? 0f : t / len);
                    if (!rect.HasPoint(p)) continue;
                    float h = _terrain.BaseHeight(p);
                    if (h < MinHeight) continue;
                    var dir = (b - a).Normalized(); var side = new Vector2(-dir.Y, dir.X);
                    float sideRise = Mathf.Min(_terrain.BaseHeight(p + side * 700f), _terrain.BaseHeight(p - side * 700f)) - h;
                    float alongDrop = h - Mathf.Max(_terrain.BaseHeight(p + dir * 700f), _terrain.BaseHeight(p - dir * 700f));
                    if (sideRise < 50f || alongDrop < 15f) continue;
                    float s = 1.5f * Mathf.Min(sideRise, alongDrop * 3f) + h * 0.2f;
                    if (s > score) { score = s; best = p; }
                }
            }

            // Kuppen: höchster Punkt im Raster, deutlich über dem Ring drumherum
            for (float y = rect.Position.Y + 128f; y < rect.End.Y; y += 256f)
                for (float x = rect.Position.X + 128f; x < rect.End.X; x += 256f)
                {
                    var p = new Vector2(x, y);
                    float h = _terrain.BaseHeight(p);
                    if (h < MinHeight) continue;
                    float ring = 0f;
                    for (int i = 0; i < 8; i++) ring += _terrain.BaseHeight(p + Vector2.FromAngle(i * Mathf.Tau / 8f) * Ring);
                    float rise = h - ring / 8f;
                    if (rise < MinRise) continue;
                    float s = rise + h * 0.1f;
                    if (s > score) { score = s; best = p; }
                }

            // Begehbar? Sonst im Umkreis den nächsten freien Fleck nehmen (auf einem Massiv gibt es keinen)
            if (best is Vector2 at)
            {
                var open = _terrain.NearestOpen(at);
                best = open.DistanceTo(at) < 400f && _terrain.IsOpen(open, 40f) ? open : null;
            }
            if (_cells.Count > 4000) _cells.Clear();
            return _cells[cell] = best;
        }

        /// <summary>Stehen alle diese Fußpunkte am selben Aussichtspunkt?</summary>
        public static bool AllAt(IReadOnlyList<Vector2> feet)
        {
            if (_instance == null || feet.Count == 0) return false;
            foreach (var m in _instance._markers.Values)
            {
                var at = m.Position + new Vector2(0f, Elevation.FootLift);
                bool all = true;
                foreach (var f in feet) if (f.DistanceSquaredTo(at) > Reach * Reach) { all = false; break; }
                if (all) return true;
            }
            return false;
        }
    }

    /// <summary>Steinmann: aufgeschichtete flache Steine, markiert einen Aussichtspunkt. Farben aus der Palette.</summary>
    public partial class Cairn : Node2D
    {
        private static readonly Color Dark = new("#393929"), Mid = new("#55543e"), Light = new("#737058"), Top = new("#9d8b7d");

        public override void _Draw()
        {
            // Fuß liegt 40 px unter dem Ursprung (wie bei allen Objekten)
            var foot = new Vector2(0f, Elevation.FootLift);
            DrawSetTransform(foot + new Vector2(2f, 1f), 0f, new Vector2(1f, 0.35f));
            DrawCircle(Vector2.Zero, 20f, new Color(0.05f, 0.03f, 0.07f, 0.35f));    // Schatten
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            (float W, float H)[] stones = { (30f, 10f), (25f, 9f), (22f, 9f), (17f, 8f), (13f, 7f), (8f, 6f) };
            float y = foot.Y;
            for (int i = 0; i < stones.Length; i++)
            {
                var (w, h) = stones[i];
                float dx = (i % 2 == 0 ? 1f : -1f) * (i * 0.7f);
                var r = new Rect2(new Vector2(dx - w * 0.5f, y - h), new Vector2(w, h));
                DrawRect(r.Grow(1f), Dark);
                DrawRect(r, i == stones.Length - 1 ? Top : Mid);
                DrawRect(new Rect2(r.Position, new Vector2(w, 2f)), Light);
                y -= h - 1f;
            }
        }
    }
}
