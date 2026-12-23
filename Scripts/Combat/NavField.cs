using Godot;
using System;
using System.Collections.Generic;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// Wegfindung der Gegner: ein Raster (32 px) aller festen Hindernisse (SolidLayer: Klippen, Häuser, Mauern,
    /// Krypta, Bäume, Felsen) und je Spieler ein Entfernungsfeld darum herum. Viele Gegner teilen sich so eine
    /// einzige Wegsuche: Jeder liest nur die Richtung ab, in der die Entfernung kleiner wird.
    ///
    /// Hindernisse melden sich von selbst: Jede Kollisionsform auf der SolidLayer wird eingetragen, sobald sie in
    /// die Szene kommt, und wieder ausgetragen, wenn sie verschwindet. Felder werden nur neu berechnet, wenn der
    /// Spieler die Zelle wechselt oder sich Hindernisse ändern (höchstens alle <see cref="Interval"/> Sekunden).
    /// Bei freier Sicht laufen Gegner weiter geradewegs auf ihr Ziel zu.
    /// </summary>
    public partial class NavField : Node
    {
        public static NavField Instance { get; private set; }

        public const int Cell = 32;
        private const int   Side     = 96;      // Zellen je Seite eines Feldes (3072 px)
        private const float Interval = 0.25f;
        private const float Inflate  = 10f;     // Körper der Gegner haben 14 px Radius
        private const int   Bits     = 5;       // Hinderniskacheln zu 32 × 32 Zellen
        private static readonly Vector2 BodyOffset = new(0f, 8f);  // Körpermitte der Figuren

        private readonly Dictionary<Vector2I, byte[]> _tiles = new();
        private readonly Dictionary<ulong, List<Vector2I>> _shapes = new();
        private int _version;

        private sealed class Field
        {
            public Vector2I Origin, PlayerCell;
            public int   Version = -1;
            public float Wait;
            public bool  Open;                                     // kein Hindernis im ganzen Feld
            public readonly bool[] Blocked = new bool[Side * Side];
            public readonly int[]  Dist    = new int[Side * Side]; // 10 je Zelle, 14 diagonal; int.MaxValue = unerreichbar
        }
        private readonly Dictionary<Player, Field> _fields = new();

        public override void _EnterTree()
        {
            Instance = this;
            GetTree().NodeAdded   += OnNodeAdded;
            GetTree().NodeRemoved += OnNodeRemoved;
        }

        public override void _ExitTree()
        {
            if (Instance == this) Instance = null;
            GetTree().NodeAdded   -= OnNodeAdded;
            GetTree().NodeRemoved -= OnNodeRemoved;
        }

        // ─── Hindernisse ──────────────────────────────────────────────────

        private static bool IsObstacle(CollisionShape2D cs) =>
            cs.GetParent() is StaticBody2D body && (body.CollisionLayer & (WorldArt.WorldArtLayer.SolidLayer | WaterMap.Layer)) != 0;

        private void OnNodeAdded(Node n)
        {
            if (n is not CollisionShape2D cs || !IsObstacle(cs)) return;
            // Erst am Ende des Bildes steht fest, wo der Körper liegt
            Callable.From(() => { if (IsInstanceValid(cs) && cs.IsInsideTree()) Register(cs); }).CallDeferred();
        }

        private void OnNodeRemoved(Node n)
        {
            if (n is not CollisionShape2D || !_shapes.Remove(n.GetInstanceId(), out var cells)) return;
            foreach (var c in cells) Count(c, -1);
            _version++;
        }

        private void Register(CollisionShape2D cs)
        {
            ulong id = cs.GetInstanceId();
            if (cs.Shape == null || cs.Disabled || _shapes.ContainsKey(id)) return;
            Transform2D t = cs.GlobalTransform, inv = t.AffineInverse();
            Rect2 r = (t * cs.Shape.GetRect()).Grow(Inflate);
            Vector2I a = ToCell(r.Position), b = ToCell(r.End);
            var outline = (cs.Shape as ConvexPolygonShape2D)?.Points;   // einmal holen, nicht je Zelle
            var cells = new List<Vector2I>();
            for (int y = a.Y; y <= b.Y; y++)
                for (int x = a.X; x <= b.X; x++)
                {
                    var c = new Vector2I(x, y);
                    if (!Touches(cs.Shape, outline, inv * Center(c))) continue;
                    cells.Add(c);
                    Count(c, 1);
                }
            _shapes[id] = cells;
            if (cells.Count > 0) _version++;
        }

        /// <summary>Liegt der Punkt (Koordinaten der Form) näher als Inflate an der Form?</summary>
        private static bool Touches(Shape2D shape, Vector2[] outline, Vector2 p)
        {
            if (outline != null)
            {
                if (Geometry2D.IsPointInPolygon(p, outline)) return true;
                for (int i = 0; i < outline.Length; i++)
                    if (Geometry2D.GetClosestPointToSegment(p, outline[i], outline[(i + 1) % outline.Length]).DistanceSquaredTo(p) <= Inflate * Inflate) return true;
                return false;
            }
            return shape switch
            {
                CircleShape2D c    => p.Length() <= c.Radius + Inflate,
                RectangleShape2D r => (p.Abs() - r.Size * 0.5f).Max(Vector2.Zero).Length() <= Inflate,
                _                  => shape.GetRect().Grow(Inflate).HasPoint(p),
            };
        }

        // Zähler je Zelle: ein byte genügt, an einer Zelle liegen höchstens eine Handvoll Formen
        private void Count(Vector2I c, int delta)
        {
            var key = new Vector2I(c.X >> Bits, c.Y >> Bits);
            if (!_tiles.TryGetValue(key, out var t)) _tiles[key] = t = new byte[1 << (2 * Bits)];
            int mask = (1 << Bits) - 1, i = ((c.Y & mask) << Bits) | (c.X & mask);
            t[i] = (byte)Mathf.Clamp(t[i] + delta, 0, 255);
        }

        private static Vector2I ToCell(Vector2 p) => new(Mathf.FloorToInt(p.X / Cell), Mathf.FloorToInt(p.Y / Cell));
        private static Vector2  Center(Vector2I c) => new((c.X + 0.5f) * Cell, (c.Y + 0.5f) * Cell);

        // ─── Entfernungsfelder ────────────────────────────────────────────

        public override void _PhysicsProcess(double delta)
        {
            bool built = false;
            foreach (Node n in GetTree().GetNodesInGroup("player"))
            {
                if (n is not Player p || p.IsDead) continue;
                if (!_fields.TryGetValue(p, out var f)) _fields[p] = f = new Field();
                f.Wait -= (float)delta;
                Vector2I cell = ToCell(p.GlobalPosition + BodyOffset);
                if (built || f.Wait > 0f || (f.Version == _version && f.PlayerCell == cell)) continue;
                built = true;            // höchstens ein Feld je Physik-Schritt
                f.Wait = Interval;
                f.PlayerCell = cell;
                Build(f);
            }
        }

        private static readonly (int X, int Y, int Cost)[] Steps =
            { (1, 0, 10), (-1, 0, 10), (0, 1, 10), (0, -1, 10), (1, 1, 14), (1, -1, 14), (-1, 1, 14), (-1, -1, 14) };

        // Eimer nach Entfernung (Kosten ≤ 14): Dijkstra ohne sortierte Warteschlange
        private readonly List<int>[] _buckets = NewBuckets();
        private static List<int>[] NewBuckets()
        {
            var b = new List<int>[15];
            for (int i = 0; i < b.Length; i++) b[i] = new List<int>(256);
            return b;
        }

        private void Build(Field f)
        {
            f.Version = _version;
            f.Origin  = f.PlayerCell - new Vector2I(Side / 2, Side / 2);
            f.Open    = true;
            Array.Clear(f.Blocked);
            int mask = (1 << Bits) - 1;
            Vector2I last = f.Origin + new Vector2I(Side - 1, Side - 1);
            for (int ty = f.Origin.Y >> Bits; ty <= last.Y >> Bits; ty++)
                for (int tx = f.Origin.X >> Bits; tx <= last.X >> Bits; tx++)
                {
                    if (!_tiles.TryGetValue(new Vector2I(tx, ty), out var t)) continue;
                    for (int i = 0; i < t.Length; i++)
                    {
                        if (t[i] == 0) continue;
                        int x = (tx << Bits) + (i & mask) - f.Origin.X, y = (ty << Bits) + (i >> Bits) - f.Origin.Y;
                        if (x < 0 || y < 0 || x >= Side || y >= Side) continue;
                        f.Blocked[y * Side + x] = true;
                        f.Open = false;
                    }
                }
            if (f.Open) return;

            Array.Fill(f.Dist, int.MaxValue);
            int start = FreeCellNear(f, Side / 2, Side / 2);
            if (start < 0) return;
            foreach (var b in _buckets) b.Clear();
            f.Dist[start] = 0;
            _buckets[0].Add(start);
            int pending = 1;
            for (int d = 0; pending > 0; d++)
            {
                var bucket = _buckets[d % 15];
                foreach (int i in bucket)
                {
                    pending--;
                    if (f.Dist[i] != d) continue;
                    int x = i % Side, y = i / Side;
                    foreach (var (sx, sy, cost) in Steps)
                    {
                        int nx = x + sx, ny = y + sy;
                        if (nx < 0 || ny < 0 || nx >= Side || ny >= Side) continue;
                        int j = ny * Side + nx;
                        if (f.Blocked[j] || f.Dist[j] <= d + cost) continue;
                        if (cost == 14 && (f.Blocked[y * Side + nx] || f.Blocked[ny * Side + x])) continue; // nicht über Ecken
                        f.Dist[j] = d + cost;
                        _buckets[(d + cost) % 15].Add(j);
                        pending++;
                    }
                }
                bucket.Clear();
            }
        }

        private static int FreeCellNear(Field f, int x, int y)
        {
            int best = -1, bestD = int.MaxValue;
            for (int dy = -3; dy <= 3; dy++)
                for (int dx = -3; dx <= 3; dx++)
                {
                    int nx = x + dx, ny = y + dy, d = dx * dx + dy * dy;
                    if (d >= bestD || nx < 0 || ny < 0 || nx >= Side || ny >= Side || f.Blocked[ny * Side + nx]) continue;
                    best = ny * Side + nx; bestD = d;
                }
            return best;
        }

        // ─── Abfragen ─────────────────────────────────────────────────────

        private static bool Local(Field f, Vector2 world, out int x, out int y)
        {
            Vector2I c = ToCell(world) - f.Origin;
            x = c.X; y = c.Y;
            return x >= 0 && y >= 0 && x < Side && y < Side;
        }

        /// <summary>
        /// Laufrichtung zum Spieler um Hindernisse herum. false = geradeaus laufen (freie Sicht, außerhalb des
        /// Feldes oder kein Weg bekannt).
        /// </summary>
        public bool TryDirection(Player target, Vector2 position, out Vector2 direction)
        {
            direction = Vector2.Zero;
            if (target == null || !_fields.TryGetValue(target, out var f) || f.Version < 0 || f.Open) return false;
            Vector2 from = position + BodyOffset;
            if (!Local(f, from, out int x, out int y) || !Local(f, target.GlobalPosition + BodyOffset, out int gx, out int gy)) return false;
            if (Clear(f, x, y, gx, gy)) return false;

            // Ein paar Zellen bergab gehen und die weiteste ansteuern, zu der freie Sicht besteht (weniger eckig)
            int cx = x, cy = y, aimX = -1, aimY = -1;
            for (int step = 0; step < 6; step++)
            {
                if (!Lowest(f, cx, cy, out int nx, out int ny)) break;
                cx = nx; cy = ny;
                if (step > 0 && !Clear(f, x, y, cx, cy)) break;
                aimX = cx; aimY = cy;
            }
            if (aimX < 0) return false;
            direction = (Center(f.Origin + new Vector2I(aimX, aimY)) - from).Normalized();
            return direction != Vector2.Zero;
        }

        private static bool Lowest(Field f, int x, int y, out int bx, out int by)
        {
            bx = by = -1;
            int best = f.Dist[y * Side + x];
            foreach (var (sx, sy, cost) in Steps)
            {
                int nx = x + sx, ny = y + sy;
                if (nx < 0 || ny < 0 || nx >= Side || ny >= Side) continue;
                int d = f.Dist[ny * Side + nx];
                if (d >= best) continue;
                if (cost == 14 && !f.Blocked[y * Side + x] && (f.Blocked[y * Side + nx] || f.Blocked[ny * Side + x])) continue;
                best = d; bx = nx; by = ny;
            }
            return bx >= 0;
        }

        /// <summary>Freie Gerade zwischen zwei Zellen (Start und Ziel selbst dürfen am Hindernis stehen).</summary>
        private static bool Clear(Field f, int x0, int y0, int x1, int y1)
        {
            int dx = Math.Abs(x1 - x0), dy = Math.Abs(y1 - y0), sx = Math.Sign(x1 - x0), sy = Math.Sign(y1 - y0), err = dx - dy;
            int x = x0, y = y0;
            while (x != x1 || y != y1)
            {
                int e2 = 2 * err;
                bool mx = e2 > -dy, my = e2 < dx;
                if (mx && my && (f.Blocked[y * Side + x + sx] || f.Blocked[(y + sy) * Side + x])) return false;
                if (mx) { err -= dy; x += sx; }
                if (my) { err += dx; y += sy; }
                if ((x != x1 || y != y1) && f.Blocked[y * Side + x]) return false;
            }
            return true;
        }

        /// <summary>
        /// Nächste Stelle, von der aus ein Gegner die Gruppe zu Fuß erreicht – nicht in einer Wand und nicht auf einem
        /// abgeschnittenen Plateau. Rückt nie näher an den Spieler heran; ohne Alternative bleibt die Stelle.
        /// </summary>
        public Vector2 ReachableNear(Vector2 position)
        {
            Player near = null; Field f = null; float best = float.MaxValue;
            foreach (var (p, field) in _fields)
            {
                if (!IsInstanceValid(p) || p.IsDead) continue;
                float d = p.GlobalPosition.DistanceSquaredTo(position);
                if (d < best) { best = d; near = p; f = field; }
            }
            if (near == null || f.Version < 0 || f.Open || !Local(f, position + BodyOffset, out int x, out int y)) return position;
            if (f.Dist[y * Side + x] != int.MaxValue) return position;
            int pick = -1, pickD = int.MaxValue;
            float keep = best * 0.95f;
            for (int dy = -20; dy <= 20; dy++)
                for (int dx = -20; dx <= 20; dx++)
                {
                    int nx = x + dx, ny = y + dy, d = dx * dx + dy * dy;
                    if (d >= pickD || nx < 0 || ny < 0 || nx >= Side || ny >= Side || f.Dist[ny * Side + nx] == int.MaxValue) continue;
                    if (Center(f.Origin + new Vector2I(nx, ny)).DistanceSquaredTo(near.GlobalPosition) < keep) continue;
                    pick = ny * Side + nx; pickD = d;
                }
            return pick < 0 ? position : Center(f.Origin + new Vector2I(pick % Side, pick / Side)) - BodyOffset;
        }
    }
}
