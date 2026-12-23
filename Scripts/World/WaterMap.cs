using Godot;
using System.Collections.Generic;

namespace SurvivorGame
{
    /// <summary>
    /// Ufer: Offenes Wasser (BiomeType.Water) ist nicht begehbar, weder für Spieler noch für Gegner. Ins Wasser
    /// führen nur Stege (<see cref="AddPassage"/>); auf die Fähre kommt man über ihren Steg (Tombs.Ferry).
    /// Eis (FrozenWater) bleibt begehbar.
    ///
    /// Gesperrt wird nur ein Streifen am Ufer und rund um die Stege (Ebene <see cref="Layer"/>): Weiter draußen
    /// kommt ohnehin niemand hin. Die Kante liegt wie bei <see cref="CliffMap"/> genau an der gezeichneten
    /// Uferlinie (gleiche Verschiebung wie im Boden-Shader).
    /// </summary>
    public sealed class WaterMap
    {
        /// <summary>Physik-Ebene 7: Uferkante. Spieler und Gegner prallen daran ab, Spieler an Deck der Fähre nicht.</summary>
        public const uint Layer = 1u << 6;

        private const int Step  = 16;   // px je Rasterzelle der Kollision
        private const int Block = 32;   // Rasterzellen je Teilstück
        private const int Border = 2;

        private readonly MapGenerator _map;
        private readonly float _tile;

        public WaterMap(MapGenerator map) { _map = map; _tile = map.TileSizePx; }

        public static bool IsOpenWater(BiomeType b) => b == BiomeType.Water;

        // ─── Stege ────────────────────────────────────────────────────────

        private static readonly List<Rect2> _passages = new();

        /// <summary>Ein Steg kam hinzu oder fiel weg: Die Uferkollision in diesem Bereich wird neu gebaut.</summary>
        public static event System.Action<Rect2> PassagesChanged;

        /// <summary>Begehbare Fläche über dem Wasser (Fußpunkte, Weltkoordinaten).</summary>
        public static void AddPassage(Rect2 rect)
        {
            _passages.Add(rect);
            PassagesChanged?.Invoke(rect);
        }

        public static void RemovePassage(Rect2 rect)
        {
            if (_passages.Remove(rect)) PassagesChanged?.Invoke(rect);
        }

        public static bool InPassage(Vector2 feet)
        {
            foreach (var r in _passages) if (r.HasPoint(feet)) return true;
            return false;
        }

        /// <summary>Beim Verlassen der Spielwelt.</summary>
        public static void Reset() => _passages.Clear();

        // ─── Abfragen ─────────────────────────────────────────────────────

        /// <summary>Steht an diesem Fußpunkt Wasser (so wie gezeichnet)? Stege zählen nicht als Wasser.</summary>
        public bool IsWater(Vector2 feet) => WaterAt(CliffMap.Warped(feet)) && !InPassage(feet);

        /// <summary>Schnelle Abfrage ohne Uferverschiebung (für Platzierung über große Flächen).</summary>
        public bool IsWaterTile(Vector2 pos) => IsOpenWater(_map.GetBiomeAt(pos));

        // Vorab nachgeschlagener Ausschnitt (Chunk + Rand)
        private bool[] _water;
        private Vector2I _from;
        private int _side;

        private bool WaterTile(int x, int y)
        {
            int cx = x - _from.X, cy = y - _from.Y;
            if (_water != null && cx >= 0 && cy >= 0 && cx < _side && cy < _side) return _water[cy * _side + cx];
            return IsOpenWater(_map.GetBiomeAtTile(new Vector2I(x, y)));
        }

        private bool WaterAt(Vector2 q) => WaterTile(Mathf.FloorToInt(q.X / _tile), Mathf.FloorToInt(q.Y / _tile));

        // ─── Kollision ────────────────────────────────────────────────────

        /// <summary>Kollisionskörper der Uferkante eines Chunks oder null. Positionen sind Weltkoordinaten.</summary>
        public StaticBody2D BuildBody(Vector2I chunk, float lift)
        {
            int cs = _map.ChunkSize, side = cs + 2 * Border;
            int tx = chunk.X * cs, ty = chunk.Y * cs;
            var from = new Vector2I(tx - Border, ty - Border);
            var water = new bool[side * side];
            int count = 0;
            for (int y = 0; y < side; y++)
                for (int x = 0; x < side; x++)
                    if (water[y * side + x] = IsOpenWater(_map.GetBiomeAtTile(from + new Vector2I(x, y)))) count++;
            if (count == 0) return null;

            // Stege, die in diesen Chunk ragen (etwas Rand, damit auch ihre Seiten gesperrt werden)
            Rect2 area = new Rect2(new Vector2(tx, ty) * _tile, new Vector2(cs, cs) * _tile).Grow(_tile);
            var piers = new List<Rect2>();
            foreach (var r in _passages) if (r.Intersects(area)) piers.Add(r);
            if (count == water.Length && piers.Count == 0) return null;   // offenes Wasser ohne Ufer und Stege

            _from = from; _side = side; _water = water;
            try { return Build(tx, ty, lift, piers); }
            finally { _water = null; }
        }

        private StaticBody2D Build(int tx, int ty, float lift, List<Rect2> piers)
        {
            int cs = _map.ChunkSize;
            int perTile = Mathf.RoundToInt(_tile / Step);

            // Kacheln, an denen ein Ufer oder ein Steg liegt: nur dort wird gesperrt
            var near = new bool[cs * cs];
            for (int y = 0; y < cs; y++)
                for (int x = 0; x < cs; x++)
                {
                    bool first = WaterTile(tx + x, ty + y), mixed = false;
                    for (int dy = -1; dy <= 1 && !mixed; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                            if (WaterTile(tx + x + dx, ty + y + dy) != first) { mixed = true; break; }
                    if (!mixed)
                    {
                        var tileRect = new Rect2(new Vector2(tx + x, ty + y) * _tile, new Vector2(_tile, _tile)).Grow(_tile);
                        foreach (var r in piers) if (r.Intersects(tileRect)) { mixed = true; break; }
                    }
                    near[y * cs + x] = mixed;
                }

            StaticBody2D body = null;
            int cells = Mathf.RoundToInt(cs * _tile / Step);
            Vector2 origin = new Vector2(tx, ty) * _tile;
            for (int by = 0; by < cells; by += Block)
                for (int bx = 0; bx < cells; bx += Block)
                {
                    var bits = new Bitmap();
                    bits.Create(new Vector2I(Block, Block));
                    bool found = false;
                    for (int y = 0; y < Block; y++)
                        for (int x = 0; x < Block; x++)
                        {
                            if (!near[(by + y) / perTile * cs + (bx + x) / perTile]) continue;
                            Vector2 p = origin + new Vector2(bx + x + 0.5f, by + y + 0.5f) * Step;
                            if (!WaterAt(CliffMap.Warped(p))) continue;
                            bool onPier = false;
                            foreach (var r in piers) if (r.HasPoint(p)) { onPier = true; break; }
                            if (onPier) continue;
                            bits.SetBit(x, y, true); found = true;
                        }
                    if (!found) continue;

                    body ??= new StaticBody2D { Name = "Shore", CollisionLayer = Layer, CollisionMask = 0 };
                    AddRects(body, bits, origin + new Vector2(bx, by) * Step - new Vector2(0f, lift));
                }
            return body;
        }

        /// <summary>
        /// Gesperrte Zellen eines Blocks als wenige Rechtecke (gierig: Lauf nach rechts, dann so weit nach unten,
        /// wie die ganze Zeile gesperrt ist). Genau und ohne Triangulation, die an Selbstberührungen scheitert.
        /// </summary>
        internal static void AddRects(StaticBody2D body, Bitmap bits, Vector2 at)
        {
            var used = new bool[Block * Block];
            for (int y = 0; y < Block; y++)
                for (int x = 0; x < Block; x++)
                {
                    if (used[y * Block + x] || !bits.GetBit(x, y)) continue;
                    int x1 = x;
                    while (x1 < Block && !used[y * Block + x1] && bits.GetBit(x1, y)) x1++;
                    int y1 = y + 1;
                    for (; y1 < Block; y1++)
                    {
                        bool full = true;
                        for (int i = x; i < x1 && full; i++) full = !used[y1 * Block + i] && bits.GetBit(i, y1);
                        if (!full) break;
                    }
                    for (int j = y; j < y1; j++) for (int i = x; i < x1; i++) used[j * Block + i] = true;
                    body.AddChild(new CollisionShape2D
                    {
                        Position = at + new Vector2(x + x1, y + y1) * 0.5f * Step,
                        Shape    = new RectangleShape2D { Size = new Vector2(x1 - x, y1 - y) * Step },
                    });
                }
        }
    }
}
