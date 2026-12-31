using Godot;
using System.Collections.Generic;
using SurvivorGame.Villages;

namespace SurvivorGame.Terrain
{
    /// <summary>
    /// Wege von Dorf zu Dorf. Zwei Dörfer benachbarter Zellen sind verbunden, wenn kein drittes Dorf näher an beiden
    /// liegt (relativer Nachbarschaftsgraph: keine doppelten Verbindungen, kaum Kreuzungen).
    ///
    /// Der Weg führt von Tor zu Tor und wird auf einem 128-px-Raster gesucht: Wasser ist gesperrt, steile Hänge sind
    /// teuer – so folgt er dem Gelände und quert Berge dort, wo es am sanftesten hinübergeht. Er bleibt innerhalb der
    /// Dorfzellen seiner beiden Enden, deshalb genügt es, je Chunk die Dörfer der Nachbarzellen zu kennen.
    /// Findet sich kein trockener Weg, gibt es keinen.
    /// </summary>
    public sealed class RoadMap
    {
        private const float Grid = 128f;
        private const float Bulge = 1500f;    // so weit darf der Weg über das Rechteck seiner Tore hinausgehen (nie über die Dorfzellen)
        public  const float HalfWidth = 46f;  // frei von Büschen und Felsen

        private readonly MapGenerator _map;
        private readonly TerrainMap _terrain;
        private readonly Dictionary<(Vector2I, Vector2I), Vector2[]> _routes = new();
        private readonly Dictionary<Vector2I, float> _ground = new();

        public RoadMap(MapGenerator map, TerrainMap terrain) { _map = map; _terrain = terrain; }

        private static readonly Vector2I[] Links = { new(1, 0), new(0, 1), new(1, 1), new(1, -1) };

        // ─── Abfragen ─────────────────────────────────────────────────────

        public List<(Vector2 A, Vector2 B)> SegmentsNear(Rect2 area)
        {
            var list = new List<(Vector2, Vector2)>();
            foreach (var route in RoutesNear(area))
                for (int i = 1; i < route.Length; i++)
                {
                    Vector2 a = route[i - 1], b = route[i];
                    if (Mathf.Max(a.X, b.X) < area.Position.X || Mathf.Min(a.X, b.X) > area.End.X ||
                        Mathf.Max(a.Y, b.Y) < area.Position.Y || Mathf.Min(a.Y, b.Y) > area.End.Y) continue;
                    list.Add((a, b));
                }
            return list;
        }

        /// <summary>Alle Wege, die diesen Bereich berühren können.</summary>
        public IEnumerable<Vector2[]> RoutesNear(Rect2 area)
        {
            var villages = VillageManager.Instance;
            if (villages == null) yield break;
            float cellPx = villages.CellTiles * _map.TileSizePx;
            var c0 = new Vector2I(Mathf.FloorToInt(area.Position.X / cellPx), Mathf.FloorToInt(area.Position.Y / cellPx));
            var c1 = new Vector2I(Mathf.FloorToInt(area.End.X / cellPx), Mathf.FloorToInt(area.End.Y / cellPx));
            for (int x = c0.X - 1; x <= c1.X + 1; x++)
                for (int y = c0.Y - 1; y <= c1.Y + 1; y++)
                    foreach (var d in Links)
                    {
                        var a = new Vector2I(x, y); var b = a + d;
                        // Zellen, die der Weg berühren kann
                        if (Mathf.Max(a.X, b.X) < c0.X || Mathf.Min(a.X, b.X) > c1.X || Mathf.Max(a.Y, b.Y) < c0.Y || Mathf.Min(a.Y, b.Y) > c1.Y) continue;
                        var r = Route(a, b);
                        if (r != null) yield return r;
                    }
        }

        private Vector2[] Route(Vector2I a, Vector2I b)
        {
            if (_routes.TryGetValue((a, b), out var known)) return known;
            return _routes[(a, b)] = Find(a, b);
        }

        /// <summary>Den nächsten noch unbekannten Weg um diesen Bereich suchen. false = alle bekannt.</summary>
        public bool Prepare(Rect2 area)
        {
            var villages = VillageManager.Instance;
            if (villages == null) return false;
            float cellPx = villages.CellTiles * _map.TileSizePx;
            for (int x = Mathf.FloorToInt(area.Position.X / cellPx) - 1; x <= Mathf.FloorToInt(area.End.X / cellPx) + 1; x++)
                for (int y = Mathf.FloorToInt(area.Position.Y / cellPx) - 1; y <= Mathf.FloorToInt(area.End.Y / cellPx) + 1; y++)
                    foreach (var d in Links)
                    {
                        var a = new Vector2I(x, y);
                        if (_routes.ContainsKey((a, a + d))) continue;
                        Route(a, a + d);
                        return true;
                    }
            return false;
        }

        // ─── Wegsuche ─────────────────────────────────────────────────────

        private Vector2[] Find(Vector2I ca, Vector2I cb)
        {
            var villages = VillageManager.Instance;
            VillageSite a = villages.SiteAt(ca), b = villages.SiteAt(cb);
            if (a == null || b == null) return null;

            float ab = a.Position.DistanceTo(b.Position);
            var near = new List<VillageSite>();
            for (int x = Mathf.Min(ca.X, cb.X) - 1; x <= Mathf.Max(ca.X, cb.X) + 1; x++)
                for (int y = Mathf.Min(ca.Y, cb.Y) - 1; y <= Mathf.Max(ca.Y, cb.Y) + 1; y++)
                {
                    var c = new Vector2I(x, y);
                    if (c == ca || c == cb) continue;
                    bool toA = Mathf.Abs(x - ca.X) <= 1 && Mathf.Abs(y - ca.Y) <= 1, toB = Mathf.Abs(x - cb.X) <= 1 && Mathf.Abs(y - cb.Y) <= 1;
                    if (!toA || !toB) continue;
                    var s = villages.SiteAt(c);
                    if (s == null) continue;
                    if (s.Position.DistanceTo(a.Position) < ab && s.Position.DistanceTo(b.Position) < ab) return null;
                    near.Add(s);
                }
            near.Add(a); near.Add(b);

            Vector2 da = Gate(a, b.Position), db = Gate(b, a.Position);
            Vector2 from = a.Position + da * (a.Radius + 230f), to = b.Position + db * (b.Radius + 230f);
            var shut = new HashSet<Vector2I>();
            for (int attempt = 0; attempt < 5; attempt++)
            {
                var path = Search(from, to, ca, cb, near, shut);
                if (path == null) return null;
                path.Insert(0, a.Position + da * (a.Radius + 40f));
                path.Add(b.Position + db * (b.Radius + 40f));
                var smooth = Soften(path);
                if (Clear(smooth, shut)) return smooth;
            }
            return null;
        }

        /// <summary>Richtung des Tors, das am besten zum Ziel zeigt (nicht das Tor zum Steg).</summary>
        private static Vector2 Gate(VillageSite s, Vector2 target)
        {
            float want = (target - s.Position).Angle(), best = float.MaxValue, pick = 0f;
            foreach (float g in new VillageLayout(s).Gates)
            {
                float d = Mathf.Abs(Mathf.AngleDifference(g, want));
                if (s.IsLake && Mathf.Abs(Mathf.AngleDifference(g, s.LakeDir * Mathf.Pi * 0.5f)) < 0.6f) d += 10f;
                if (d < best) { best = d; pick = g; }
            }
            return Vector2.FromAngle(pick);
        }

        /// <summary>
        /// Steht etwas Festes auf dem Weg (Versteck, Turm, Hort, Schmiede)? Dann diese Stelle sperren und neu suchen.
        /// </summary>
        private bool Clear(Vector2[] path, HashSet<Vector2I> shut)
        {
            var world = GameWorld.Instance;
            bool clear = true;
            for (int i = 3; i < path.Length - 3; i++)
            {
                Vector2 p = path[i];
                float r = world.Forges?.IsForgeSite(p, 480f) == true ? 420f
                        : world.Legendary?.IsLairSite(p, 260f) == true ? 260f
                        : world.Pois?.IsPoiSite(p, 70f) == true ? 130f : 0f;
                if (r == 0f) continue;
                clear = false;
                var c = Node(p);
                int n = Mathf.CeilToInt(r / Grid);
                for (int y = -n; y <= n; y++)
                    for (int x = -n; x <= n; x++)
                        if (Point(c + new Vector2I(x, y)).DistanceTo(p) <= r) shut.Add(c + new Vector2I(x, y));
            }
            return clear;
        }

        private static Vector2I Node(Vector2 p) => new(Mathf.RoundToInt(p.X / Grid), Mathf.RoundToInt(p.Y / Grid));
        private static Vector2 Point(Vector2I n) => new Vector2(n.X, n.Y) * Grid;

        /// <summary>Wie gern führt ein Weg über diesen Boden (1 = gut, höher = lieber nicht, 0 = gesperrt)?</summary>
        private float Ground(Vector2I n)
        {
            if (_ground.TryGetValue(n, out float v)) return v;
            Vector2 p = Point(n);
            int tx = Mathf.FloorToInt(p.X / _map.TileSizePx), ty = Mathf.FloorToInt(p.Y / _map.TileSizePx);
            v = _map.NaturalBiome(tx, ty) switch
            {
                BiomeType.Water or BiomeType.HeroTomb or BiomeType.DragonGraveyard or BiomeType.Island or BiomeType.Lava => 0f,
                BiomeType.FrozenWater => 2.5f,
                BiomeType.Volcano     => 3f,
                BiomeType.Swamp       => 1.6f,
                _                     => 1f,
            };
            if (v > 0f && (_map.Basins != null || _map.MaybeWater(tx, ty)))   // Abstand zum Ufer halten (die Uferlinie ist bis zu 42 px verschoben)
                foreach (var (dx, dy) in new[] { (2, 0), (-2, 0), (0, 2), (0, -2) })
                    if (_map.NaturalBiome(tx + dx, ty + dy) is BiomeType.Water or BiomeType.Lava) { v = 0f; break; }
            if (v > 0f) v *= 1f + 0.7f * Mathf.Max(0f, _terrain.Noise(p.X / 800f, p.Y / 800f, 51));   // leichte Bögen
            return _ground[n] = v;
        }

        private static readonly Vector2I[] Dirs =
        {
            new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(1, 1), new(1, -1), new(-1, 1), new(-1, -1),
            new(2, 1), new(2, -1), new(-2, 1), new(-2, -1), new(1, 2), new(1, -2), new(-1, 2), new(-1, -2),
        };

        private List<Vector2> Search(Vector2 from, Vector2 to, Vector2I ca, Vector2I cb, List<VillageSite> villages, HashSet<Vector2I> shut)
        {
            Vector2I start = Node(from), goal = Node(to);
            var lo = new Vector2(Mathf.Min(from.X, to.X), Mathf.Min(from.Y, to.Y)) - new Vector2(Bulge, Bulge);
            var hi = new Vector2(Mathf.Max(from.X, to.X), Mathf.Max(from.Y, to.Y)) + new Vector2(Bulge, Bulge);
            // innerhalb der Dorfzellen bleiben: Nur dort sucht RoutesNear nach diesem Weg
            float cellPx = VillageManager.Instance.CellTiles * _map.TileSizePx;
            lo = lo.Max(new Vector2(Mathf.Min(ca.X, cb.X), Mathf.Min(ca.Y, cb.Y)) * cellPx + new Vector2(Grid, Grid));
            hi = hi.Min(new Vector2(Mathf.Max(ca.X, cb.X) + 1, Mathf.Max(ca.Y, cb.Y) + 1) * cellPx - new Vector2(Grid, Grid));
            var min = Node(lo); var max = Node(hi);
            if (start.X < min.X || start.Y < min.Y || start.X > max.X || start.Y > max.Y || goal.X < min.X || goal.Y < min.Y || goal.X > max.X || goal.Y > max.Y) return null;
            int w = max.X - min.X + 1, count = w * (max.Y - min.Y + 1);
            var cost = new float[count]; var prev = new int[count]; var height = new float[count];
            System.Array.Fill(cost, float.MaxValue); System.Array.Fill(prev, -1); System.Array.Fill(height, float.NaN);
            int Id(Vector2I n) => (n.Y - min.Y) * w + n.X - min.X;
            float H(Vector2I n) { ref float h = ref height[Id(n)]; if (float.IsNaN(h)) h = _terrain.BaseHeight(Point(n)); return h; }
            bool Free(Vector2I n)
            {
                if (n == start || n == goal) return true;
                if (Ground(n) == 0f || shut.Contains(n)) return false;
                Vector2 p = Point(n);
                foreach (var s in villages) if (s.Position.DistanceTo(p) < s.Radius + 150f) return false;
                return true;
            }

            var open = new PriorityQueue<Vector2I, float>();
            cost[Id(start)] = 0f;
            open.Enqueue(start, 0f);
            while (open.TryDequeue(out var n, out float f))
            {
                if (n == goal) break;
                float g = cost[Id(n)];
                if (f > g + Point(n).DistanceTo(to) + 1f) continue;   // veraltet
                foreach (var d in Dirs)
                {
                    var m = n + d;
                    if (m.X < min.X || m.Y < min.Y || m.X > max.X || m.Y > max.Y || !Free(m)) continue;
                    // lange Schritte nicht über Eck durch Gesperrtes
                    if (Mathf.Abs(d.X) + Mathf.Abs(d.Y) == 3 && (Ground(n + new Vector2I(d.X / 2, d.Y / 2)) == 0f || Ground(n + new Vector2I(Mathf.Sign(d.X), Mathf.Sign(d.Y))) == 0f)) continue;
                    float len = new Vector2(d.X, d.Y).Length() * Grid;
                    float grade = Mathf.Abs(H(m) - H(n)) / len;
                    float c = g + len * (Mathf.Max(1f, Ground(m)) + 14f * grade * grade);
                    int i = Id(m);
                    if (c >= cost[i]) continue;
                    cost[i] = c; prev[i] = Id(n);
                    open.Enqueue(m, c + Point(m).DistanceTo(to));
                }
            }
            if (cost[Id(goal)] == float.MaxValue || cost[Id(goal)] > from.DistanceTo(to) * 3.2f + 1500f) return null;   // unmöglich oder absurd lang
            var path = new List<Vector2>();
            for (int i = Id(goal); i >= 0; i = prev[i]) path.Add(Point(new Vector2I(i % w + min.X, i / w + min.Y)));
            path.Reverse();
            path[0] = from; path[^1] = to;
            return path;
        }

        /// <summary>Ecken abrunden (Chaikin); Anfang und Ende bleiben genau am Tor.</summary>
        private static Vector2[] Soften(List<Vector2> p)
        {
            for (int k = 0; k < 2; k++)
            {
                var q = new List<Vector2>(p.Count * 2) { p[0] };
                for (int i = 1; i < p.Count; i++)
                {
                    if (i > 1) q.Add(p[i - 1].Lerp(p[i], 0.25f));
                    if (i < p.Count - 1) q.Add(p[i - 1].Lerp(p[i], 0.75f));
                }
                q.Add(p[^1]);
                p = q;
            }
            return p.ToArray();
        }
    }
}
