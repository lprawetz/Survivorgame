using Godot;
using System;
using System.Collections.Generic;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// Grobe Wegfindung über das Gelände (Docs/Gelaende_Zielbild.md): Zellen zu <see cref="Cell"/> px,
    /// je Spieler ein Entfernungsfeld von gut 25.000 px Umkreis. Gesperrt sind nur große Hindernisse: Massive, zu steile
    /// Hänge, Seen und Lava – außer wo ein Weg hindurchführt (Brücke, Furt, Pass) oder ein Tunnel (TunnelMap).
    /// Das feine Feld (NavField) kümmert sich um alles in der Nähe; dieses hier hilft, wenn der Spieler weit weg oder
    /// hinter einem Berg ist, und sagt dem Spawner, wie lang der Weg zum Spieler ist.
    ///
    /// Sperren werden aus den Flussgebieten gelesen (ohne Chunks zu berechnen), über mehrere Bilder verteilt und
    /// behalten. Ein Feld wird neu gerechnet, wenn der Spieler sich ein paar Zellen von seiner Mitte entfernt hat.
    /// </summary>
    public partial class TerrainNav : Node
    {
        public static TerrainNav Instance { get; private set; }

        public const float Cell = 256f;
        private const int Side = 196;             // Zellen je Seite (gut 50.000 px)
        private const int Budget = 3000;          // Zellen je Bild prüfen
        private const int Recenter = 6;           // so viele Zellen darf der Spieler von der Mitte abrücken
        private const float SteepRise = 260f;     // so viel Höhe zwischen Nachbarzellen: zu steil
        private const int Unknown = int.MaxValue;

        private readonly Dictionary<Vector2I, bool> _blocked = new();
        private readonly HashSet<Vector2I> _open = new();     // Weg oder Tunnel führt durch
        private Rect2I _openArea;

        private sealed class Field
        {
            public Vector2I Origin = new(int.MinValue / 2, 0), Center;
            public int[] Dist = new int[Side * Side];
            public bool Ready;
            // im Aufbau
            public Vector2I NextOrigin;
            public int Scan = -1;
        }
        private readonly Dictionary<Player, Field> _fields = new();
        private Generation.BasinMap _basins;
        private Terrain.TerrainMap _terrain;

        public override void _EnterTree() => Instance = this;
        public override void _ExitTree() { if (Instance == this) Instance = null; }

        public override void _Ready()
        {
            _terrain = GameWorld.Instance.Terrain;
            _basins = GameWorld.Instance.Map.Basins;
        }

        private static Vector2I ToCell(Vector2 p) => new(Mathf.FloorToInt(p.X / Cell), Mathf.FloorToInt(p.Y / Cell));
        private static Vector2 Center(Vector2I c) => new((c.X + 0.5f) * Cell, (c.Y + 0.5f) * Cell);

        // ─── Sperren ──────────────────────────────────────────────────────

        private bool Blocked(Vector2I c)
        {
            if (_blocked.TryGetValue(c, out bool b)) return b;
            b = !_open.Contains(c) && Compute(c.X, c.Y);
            if (_blocked.Count > 400_000) _blocked.Clear();
            return _blocked[c] = b;
        }

        private bool Compute(int x, int y)
        {
            var biome = _basins.CellBiome(x, y);
            if (biome is BiomeType.Water or BiomeType.Lava) return true;
            var g = _basins.Gains(x, y);
            if (g.X > 0f && g.X * _basins.World.CoreShape(x, y) > Terrain.TerrainMap.CoreSolid) return true;
            float h = _basins.Height(x, y);
            return Mathf.Abs(_basins.Height(x + 1, y) - h) > SteepRise || Mathf.Abs(_basins.Height(x, y + 1) - h) > SteepRise;
        }

        /// <summary>Zellen, durch die ein Weg führt, sind nie gesperrt (Brücken, Furten, Pässe). Tunnel tragen sich selbst ein.</summary>
        private void MarkRoads(Rect2I cells)
        {
            if (_openArea.Encloses(cells)) return;
            _openArea = cells.Grow(Side / 2);
            var area = new Rect2(new Vector2(_openArea.Position.X, _openArea.Position.Y) * Cell, new Vector2(_openArea.Size.X, _openArea.Size.Y) * Cell);
            foreach (var (a, b) in _terrain.Roads.SegmentsNear(area))
            {
                float len = a.DistanceTo(b);
                for (float t = 0f; t <= len; t += Cell * 0.5f) Open(ToCell(a.Lerp(b, len < 1f ? 0f : t / len)));
                Open(ToCell(b));
            }
            // Tunnel durch Massive sind für Gegner ein Korridor
            foreach (var tn in _terrain.Tunnels.Near(area))
            {
                float len = tn.A.DistanceTo(tn.B);
                for (float t = 0f; t <= len; t += Cell * 0.5f) Open(ToCell(tn.A.Lerp(tn.B, t / Mathf.Max(1f, len))));
                Open(ToCell(tn.B));
            }
        }

        /// <summary>Zelle durchgängig machen (Weg, Tunnel).</summary>
        public void Open(Vector2I c)
        {
            if (_open.Add(c) && _blocked.TryGetValue(c, out bool b) && b) _blocked[c] = false;
        }
        public void OpenAt(Vector2 p) => Open(ToCell(p));

        // ─── Felder ───────────────────────────────────────────────────────

        public override void _PhysicsProcess(double delta)
        {
            int budget = Budget;
            foreach (Node n in GetTree().GetNodesInGroup("player"))
            {
                if (n is not Player p || p.IsDead) continue;
                if (!_fields.TryGetValue(p, out var f)) _fields[p] = f = new Field();
                var cell = ToCell(p.GlobalPosition + new Vector2(0f, Terrain.Elevation.FootLift));
                if (f.Scan < 0)
                {
                    var c = f.Center;
                    if (f.Ready && Mathf.Abs(cell.X - c.X) <= Recenter && Mathf.Abs(cell.Y - c.Y) <= Recenter) continue;
                    f.NextOrigin = cell - new Vector2I(Side / 2, Side / 2);
                    f.Scan = 0;
                    MarkRoads(new Rect2I(f.NextOrigin, new Vector2I(Side, Side)));
                }
                // Sperren der neuen Lage über mehrere Bilder einlesen, dann in einem Rutsch das Feld
                while (f.Scan < Side * Side && budget > 0)
                {
                    var c = f.NextOrigin + new Vector2I(f.Scan % Side, f.Scan / Side);
                    if (!_blocked.ContainsKey(c)) budget--;
                    Blocked(c);
                    f.Scan++;
                }
                if (f.Scan < Side * Side) return;
                f.Scan = -1;
                Build(f, f.NextOrigin, cell);
                return;   // höchstens ein Feld je Schritt
            }
        }

        private static readonly (int X, int Y, int Cost)[] Steps =
            { (1, 0, 10), (-1, 0, 10), (0, 1, 10), (0, -1, 10), (1, 1, 14), (1, -1, 14), (-1, 1, 14), (-1, -1, 14) };
        private readonly List<int>[] _buckets = NewBuckets();
        private static List<int>[] NewBuckets() { var b = new List<int>[15]; for (int i = 0; i < 15; i++) b[i] = new List<int>(1024); return b; }
        private readonly bool[] _blk = new bool[Side * Side];

        private void Build(Field f, Vector2I origin, Vector2I player)
        {
            for (int i = 0; i < Side * Side; i++) _blk[i] = Blocked(origin + new Vector2I(i % Side, i / Side));
            var dist = f.Dist;
            Array.Fill(dist, Unknown);
            int sx = player.X - origin.X, sy = player.Y - origin.Y;
            int start = sy * Side + sx;
            _blk[start] = false;   // wo der Spieler steht, kommt man hin
            foreach (var b in _buckets) b.Clear();
            dist[start] = 0; _buckets[0].Add(start);
            int pending = 1;
            for (int d = 0; pending > 0; d++)
            {
                var bucket = _buckets[d % 15];
                foreach (int i in bucket)
                {
                    pending--;
                    if (dist[i] != d) continue;
                    int x = i % Side, y = i / Side;
                    foreach (var (ox, oy, cost) in Steps)
                    {
                        int nx = x + ox, ny = y + oy;
                        if (nx < 0 || ny < 0 || nx >= Side || ny >= Side) continue;
                        int j = ny * Side + nx;
                        if (_blk[j] || dist[j] <= d + cost) continue;
                        if (cost == 14 && (_blk[y * Side + nx] || _blk[ny * Side + x])) continue;
                        dist[j] = d + cost;
                        _buckets[(d + cost) % 15].Add(j);
                        pending++;
                    }
                }
                bucket.Clear();
            }
            f.Origin = origin; f.Center = player; f.Ready = true;
        }

        // ─── Abgeschnittene Gegner ────────────────────────────────────────

        public const float CutOffPath = 2800f;    // länger ist der Weg zum Spieler: abgeschnitten (Spieler über einen Pass entkommen)
        private float _sweep;

        /// <summary>
        /// Gegner, deren Weg zum Spieler zu lang geworden ist, verschwinden außerhalb des Bildes – der Spawner ersetzt sie
        /// auf der richtigen Seite. Bosse, Bewacher, Flieger und Standgegner bleiben.
        /// </summary>
        public override void _Process(double delta)
        {
            _sweep -= (float)delta;
            if (_sweep > 0f) return;
            _sweep = 1.5f;
            var view = GetViewport().GetCanvasTransform().AffineInverse() * GetViewport().GetVisibleRect();
            var foot = new Vector2(0f, Terrain.Elevation.FootLift);
            var players = new List<Vector2>();
            foreach (Node n in GetTree().GetNodesInGroup("player")) if (n is Player p && !p.IsDead) players.Add(p.GlobalPosition);
            var seen = new HashSet<EnemyBase>();
            foreach (var e in new List<EnemyBase>(EnemyBase.Active))
            {
                if (!IsInstanceValid(e) || e.IsBoss || e.Persistent || e.Stationary || e.Flying || e.Summoned) continue;
                seen.Add(e);
                bool cut = PathLength(e.GlobalPosition + foot) > CutOffPath || Stuck(e, players);
                if (!cut) continue;
                var drawn = e.GlobalPosition - new Vector2(0f, Terrain.Elevation.LiftAt(e.GlobalPosition));
                if (view.Grow(120f).HasPoint(drawn)) continue;
                _stuck.Remove(e);
                e.QueueFree();
            }
            if (_stuck.Count > seen.Count) foreach (var k in new List<EnemyBase>(_stuck.Keys)) if (!seen.Contains(k)) _stuck.Remove(k);
        }

        // Festsitzend: jagt, ist weit weg von jedem Spieler und kommt seit StuckTime kaum vom Fleck (z. B. auf einem
        // Felsabsatz, den das grobe Raster nicht als abgeschnitten erkennt)
        private const float StuckTime = 6f, StuckMove = 30f;
        private readonly Dictionary<EnemyBase, (Vector2 At, float Since)> _stuck = new();

        private bool Stuck(EnemyBase e, List<Vector2> players)
        {
            bool far = e.IsEngaged;
            foreach (var p in players) if (p.DistanceSquaredTo(e.GlobalPosition) < 450f * 450f) far = false;
            if (!far) { _stuck.Remove(e); return false; }
            if (!_stuck.TryGetValue(e, out var s) || s.At.DistanceTo(e.GlobalPosition) > StuckMove) { _stuck[e] = (e.GlobalPosition, 0f); return false; }
            _stuck[e] = (s.At, s.Since + 1.5f);
            return s.Since + 1.5f >= StuckTime;
        }

        // ─── Abfragen ─────────────────────────────────────────────────────

        private int DistAt(Field f, Vector2I c)
        {
            int x = c.X - f.Origin.X, y = c.Y - f.Origin.Y;
            return x < 0 || y < 0 || x >= Side || y >= Side ? Unknown : f.Dist[y * Side + x];
        }

        /// <summary>
        /// Länge des Wegs (px) vom Fußpunkt zum nächsten Spieler über das Gelände. float.MaxValue = kein Weg;
        /// 0, solange noch kein Feld fertig ist (dann gilt alles als erreichbar).
        /// </summary>
        public float PathLength(Vector2 foot)
        {
            var c = ToCell(foot);
            int best = Unknown; bool any = false;
            foreach (var (p, f) in _fields)
            {
                if (!IsInstanceValid(p) || p.IsDead || !f.Ready) continue;
                any = true;
                best = Math.Min(best, DistAt(f, c));
            }
            if (!any) return 0f;
            return best == Unknown ? float.MaxValue : best * Cell / 10f;
        }

        /// <summary>Laufrichtung zum Spieler über das Gelände. false = geradeaus (freie Bahn im groben Raster, kein Feld).</summary>
        public bool TryDirection(Player target, Vector2 position, out Vector2 direction)
        {
            direction = Vector2.Zero;
            if (target == null || !_fields.TryGetValue(target, out var f) || !f.Ready) return false;
            var foot = new Vector2(0f, Terrain.Elevation.FootLift);
            Vector2I from = ToCell(position + foot), to = ToCell(target.GlobalPosition + foot);
            if (DistAt(f, from) == Unknown || Clear(f, from, to)) return false;
            // ein paar Zellen bergab, die weiteste mit freier Bahn ansteuern
            Vector2I cur = from, aim = from;
            for (int step = 0; step < 5; step++)
            {
                int best = DistAt(f, cur); Vector2I next = cur;
                foreach (var (ox, oy, _) in Steps)
                {
                    var n = cur + new Vector2I(ox, oy);
                    int d = DistAt(f, n);
                    if (d < best) { best = d; next = n; }
                }
                if (next == cur) break;
                cur = next;
                if (step > 0 && !Clear(f, from, cur)) break;
                aim = cur;
            }
            if (aim == from) return false;
            direction = (Center(aim) - (position + foot)).Normalized();
            return direction != Vector2.Zero;
        }

        private bool Clear(Field f, Vector2I a, Vector2I b)
        {
            int dx = Math.Abs(b.X - a.X), dy = Math.Abs(b.Y - a.Y), sx = Math.Sign(b.X - a.X), sy = Math.Sign(b.Y - a.Y), err = dx - dy;
            int x = a.X, y = a.Y;
            while (x != b.X || y != b.Y)
            {
                int e2 = 2 * err;
                if (e2 > -dy) { err -= dy; x += sx; }
                if (e2 < dx) { err += dx; y += sy; }
                if (DistAt(f, new Vector2I(x, y)) == Unknown) return false;
            }
            return true;
        }
    }
}
