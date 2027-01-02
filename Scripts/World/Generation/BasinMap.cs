using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SurvivorGame.Generation
{
    /// <summary>
    /// Verbindet die Flussgebiete (<see cref="Basin"/>, Zellen zu 4 Kacheln) mit der Spielwelt: Biom je Kachel und Höhe je Zelle.
    ///
    /// Zelle (x, y) liegt am Kachelpunkt (4x, 4y), also genau auf dem Gitter von Terrain.TerrainMap. Biomgrenzen werden
    /// weich hochgerechnet statt in 4er-Klötzen. Läufe sind geschwungene Linien durch die Zellen: Wasserläufe schmal
    /// und seicht (Shallows, begehbar), Flüsse breit und tief (Water, sperrt) mit seichten Stellen in Abständen. Glühende
    /// Lava (Lava) sperrt ebenfalls; hinüber führen Trittsteine und Steinbrücken (<see cref="Crossings"/>). Erstarrte Lava
    /// (CooledLava) ist begehbar.
    ///
    /// Nur vom Hauptthread aus benutzen; vorausberechnet werden die Gebiete im <see cref="BasinStore"/>.
    /// </summary>
    public sealed class BasinMap
    {
        private const int Side = 32, Rim = 3, Full = Side + 2 * Rim;   // Zellen je Seite, mit Rand für Nachbarn
        private const int KeepPages = 1000;

        /// <summary>Teilstück eines Laufs in Zellkoordinaten; A == B ist ein runder Fleck.</summary>
        /// Brook: Wasserlauf, der viel schmaler gezeichnet wird als seine Kacheln (<see cref="BrookField"/>). Spring: Quelle, beginnt spitz.
        private readonly record struct Seg(Vector2 A, Vector2 B, float WideA, float WideB, BiomeType Kind, bool Brook = false, bool Spring = false);

        private sealed class Page
        {
            public readonly float[]     Height = new float[Full * Full];
            public readonly BiomeType[] Biome  = new BiomeType[Full * Full];
            public readonly bool[]      Wet    = new bool[Full * Full];
            public readonly Seg[][]     Runs   = new Seg[Full * Full][];
            public readonly bool[]      Landing = new bool[Full * Full];   // Land am Ende eines Übergangs: dort bleibt die Mitte frei von Lava
            public readonly bool[]      Ford    = new bool[Full * Full];   // seichte Stelle eines Flusses
            public readonly float[]     Core    = new float[Full * Full];  // Anteil von Massiv und Kuppe (0 bei Wasser)
            public readonly float[]     Hill    = new float[Full * Full];
            public bool AnyRuns;
            public long Used;
        }

        public readonly BasinStore Store;
        private readonly BasinWorld _world;
        private readonly Dictionary<Vector2I, Page> _pages = new();
        private Vector2I _lastKey = new(int.MinValue, 0);
        private Page _last;
        private Basin _basin;        // zuletzt benutztes Gebiet: spart meist die Suche nach dem Besitzer
        private long _clock;

        public BasinMap(int seed) { Store = new BasinStore(seed); _world = Store.World; }

        // ─── Vorausberechnung ─────────────────────────────────────────────

        /// <summary>Gebiete rund um eine Kachel im Hintergrund berechnen, die nächsten zuerst.</summary>
        public void Prepare(Vector2I tile)
        {
            float x = tile.X / (float)BasinWorld.CellTiles, y = tile.Y / (float)BasinWorld.CellTiles;
            foreach (int r in new[] { 0, 60, 130, 200, 270 })
                for (int i = 0; i < (r == 0 ? 1 : 12); i++)
                {
                    float a = MathF.Tau * i / 12f;
                    if (!Store.Prepare(_world.OwnerAt(x + r * MathF.Cos(a), y + r * MathF.Sin(a), out _, out _))) return;
                }
        }

        // ─── Zellen ───────────────────────────────────────────────────────

        private static int Floor(int a, int b) => a >= 0 ? a / b : -((b - 1 - a) / b);

        private Page At(int x, int y, out int i)
        {
            var key = new Vector2I(Floor(x, Side), Floor(y, Side));
            i = (y - key.Y * Side + Rim) * Full + x - key.X * Side + Rim;
            if (key == _lastKey) return _last;
            if (!_pages.TryGetValue(key, out var page))
            {
                if (_pages.Count >= KeepPages)
                    foreach (var old in _pages.OrderBy(p => p.Value.Used).Take(KeepPages / 3).Select(p => p.Key).ToList()) _pages.Remove(old);
                _pages[key] = page = Build(key);
            }
            page.Used = ++_clock;
            _lastKey = key; _last = page;
            return page;
        }

        /// <summary>Geländehöhe am Gitterpunkt (Kachel 4x, 4y); Meer = 0.</summary>
        public float Height(int x, int y) { var p = At(x, y, out int i); return p.Height[i]; }

        /// <summary>Biom des Gitterpunkts. Zellen mit einem Lauf gelten als Wasser (dort bleibt das Gelände eben).</summary>
        public BiomeType CellBiome(int x, int y) { var p = At(x, y, out int i); return p.Wet[i] ? BiomeType.Water : p.Biome[i]; }

        /// <summary>Anteile von Massiv und Kuppe am Gitterpunkt (in Height schon enthalten, siehe BasinWorld.CoreShape).</summary>
        public Vector2 Gains(int x, int y) { var p = At(x, y, out int i); return new Vector2(p.Core[i], p.Hill[i]); }

        public BasinWorld World => _world;

        private Page Build(Vector2I key)
        {
            var page = new Page();
            for (int v = 0; v < Full; v++)
                for (int u = 0; u < Full; u++)
                {
                    int x = key.X * Side + u - Rim, y = key.Y * Side + v - Rim, at = v * Full + u;
                    if (_basin == null || !_basin.Has(x, y, out int i))
                    {
                        _basin = Store.Get(_world.OwnerAt(x, y, out _, out _));
                        if (!_basin.Has(x, y, out i)) { page.Biome[at] = BiomeType.Meadow; continue; }   // kommt laut Prüfung nicht vor
                    }
                    page.Height[at] = MathF.Max(0f, _basin.Height[i]);
                    page.Biome[at] = (BiomeType)_basin.Biome[i];
                    page.Wet[at] = _basin.Water[i] != WaterKind.None;
                    page.Ford[at] = _basin.Water[i] == WaterKind.River && _basin.Open[i];
                    if (!page.Wet[at]) { page.Core[at] = _basin.CoreGain[i]; page.Hill[at] = _basin.HillGain[i]; }
                    if (_basin.Lava[i] != LavaKind.Molten && !_basin.Shut(i))
                        for (int k = 0; k < 4; k++) { int n = _basin.Neighbour(i, k); page.Landing[at] |= _basin.Lava[n] == LavaKind.Molten && _basin.Open[n]; }
                    var runs = Runs(_basin, i, x, y);
                    if (runs != null) { page.Runs[at] = runs; page.AnyRuns = true; }
                }
            return page;
        }

        // ─── Läufe ────────────────────────────────────────────────────────

        /// <summary>Punkt des Laufs in einer Zelle: leicht versetzt, damit keine geraden Linien entstehen.</summary>
        private Vector2 Bend(int x, int y)
        {
            uint h = _world.Mix(x, y, 90);
            return new Vector2(x + 0.30f * ((h & 0xFFFF) / 32768f - 1f), y + 0.30f * ((h >> 16) / 32768f - 1f));
        }

        private static bool Runs(WaterKind w) => w is WaterKind.Stream or WaterKind.River;

        /// <summary>Halbe Breite in Zellen: Wasserlauf rund 1,5 Kacheln breit, Fluss 2,5 bis knapp 5.</summary>
        private static float Wide(Basin b, int i) =>
            (b.Water[i] == WaterKind.River ? 1.25f + 0.15f * b.Wide[i] / 32f : 0.74f + 0.04f * b.Wide[i] / 32f) / BasinWorld.CellTiles;

        private Seg[] Runs(Basin b, int i, int x, int y)
        {
            if (b.Lava[i] != LavaKind.None) return LavaRuns(b, i, x, y);
            if (!Runs(b.Water[i])) return null;

            Vector2 mid = Bend(x, y), end = mid;
            float wide = Wide(b, i), wideEnd = wide;
            int n = b.Next(i);
            bool shallow = b.Water[i] == WaterKind.Stream || b.Open[i];
            if (n >= 0)
            {
                int nx = b.Origin.X + n % b.W, ny = b.Origin.Y + n / b.W;
                end = Bend(nx, ny);
                if (Runs(b.Water[n])) { end = (mid + end) * 0.5f; wideEnd = (wide + Wide(b, n)) * 0.5f; }
            }
            bool ice = (BiomeType)b.Biome[i] is BiomeType.IceWaste or BiomeType.IceMountain or BiomeType.FrozenWater;
            var kind = ice ? BiomeType.FrozenWater : shallow ? BiomeType.Shallows : BiomeType.Water;

            bool brook = b.Water[i] == WaterKind.Stream;
            var list = new List<Seg>();
            for (int k = 0; k < 8; k++)
            {
                int u = b.Neighbour(i, k);
                if (!b.Mine[u] || b.Next(u) != i || b.Water[u] is WaterKind.None or WaterKind.Sea) continue;
                Vector2 from = Bend(b.Origin.X + u % b.W, b.Origin.Y + u / b.W);
                float wideFrom = wide;
                if (Runs(b.Water[u])) { from = (from + mid) * 0.5f; wideFrom = MathF.Min(wide, (wide + Wide(b, u)) * 0.5f); }
                // Bogen über die Zellmitte
                const int steps = 4;
                Vector2 a = from; float wa = wideFrom;
                for (int s = 1; s <= steps; s++)
                {
                    float t = s / (float)steps;
                    Vector2 q = from.Lerp(mid, t).Lerp(mid.Lerp(end, t), t);
                    float wq = BasinWorld.Lerp(wideFrom, wideEnd, t);
                    list.Add(new Seg(a, q, wa, wq, kind, brook));
                    a = q; wa = wq;
                }
            }
            if (list.Count == 0) list.Add(new Seg(mid, end, wide, wideEnd, kind, brook, brook));    // Quelle
            return list.ToArray();
        }

        private Seg[] LavaRuns(Basin b, int i, int x, int y)
        {
            Vector2 mid = Bend(x, y);
            bool vent = b.Vents.Contains(new Vector2I(x, y));
            bool pool = !vent && b.IsPool(i), crust = b.Lava[i] == LavaKind.Solid;
            var kind = crust ? BiomeType.CooledLava : BiomeType.Lava;
            float Line(int at) => (b.Wide[at] > 0 && b.Lava[at] == LavaKind.Molten ? 2.3f : 1.45f) / BasinWorld.CellTiles;
            float line = Line(i);
            var list = new List<Seg> { new(mid, mid, vent ? 0.95f : pool ? 0.75f : line, 0f, kind) };
            for (int k = 0; k < 8; k++)
            {
                if ((b.Links[i] >> k & 1) == 0) continue;
                int n = b.Neighbour(i, k);
                list.Add(new Seg(mid, (mid + Bend(b.Origin.X + n % b.W, b.Origin.Y + n / b.W)) * 0.5f, line, (line + Line(n)) * 0.5f, kind));
            }
            return list.ToArray();
        }

        // ─── Übergänge über Lava ──────────────────────────────────────────

        private static readonly int[] Ring = { 0, 4, 1, 5, 2, 6, 3, 7 };   // Nachbarn im Kreis: O SO S SW W NW N NO
        private const float CellPx = BasinWorld.CellTiles * 64f;

        /// <summary>
        /// Übergänge an den dafür vorgesehenen Stellen der Lava (Basin.Open), deren Mitte in diesem Bereich liegt. Jede verbindet die
        /// Landstücke rund um ihre Zelle; geht das nicht geradeaus, entsteht eine geknickte Reihe aus Trittsteinen.
        /// </summary>
        public void Crossings(Rect2 area, List<CrossingPlan> into)
        {
            var cells = area.Grow(CellPx);
            var plans = new List<CrossingPlan>();
            for (int y = Mathf.CeilToInt(cells.Position.Y / CellPx); y * CellPx <= cells.End.Y; y++)
                for (int x = Mathf.CeilToInt(cells.Position.X / CellPx); x * CellPx <= cells.End.X; x++)
                {
                    if (At(x, y, out int at).Runs[at] == null) continue;
                    var b = Store.Get(_world.OwnerAt(x, y, out _, out _));
                    if (b.Has(x, y, out int i) && b.Lava[i] == LavaKind.Molten && b.Open[i]) Cross(b, i, new Vector2(x, y) * CellPx, plans);
                }
            foreach (var p in plans) if (area.HasPoint(p.Mid)) into.Add(p);
        }

        private static void Cross(Basin b, int i, Vector2 mid, List<CrossingPlan> plans)
        {
            bool Land(int k) { int n = b.Neighbour(i, k); return !b.Shut(n) && b.Lava[n] != LavaKind.Molten; }
            // Zusammenhängendes Land im Kreis: ein Anschluss je Stück
            int start = 0;
            while (start < 8 && Land(Ring[start])) start++;
            if (start == 8) return;                                        // einzelner Fleck: außen herum
            var sides = new List<List<int>>();
            List<int> run = null;
            for (int s = 1; s <= 8; s++)
            {
                int k = Ring[(start + s) % 8];
                if (!Land(k)) { run = null; continue; }
                if (run == null) sides.Add(run = new List<int>());
                if (k < 4) run.Add(k);
            }
            sides.RemoveAll(s => s.Count == 0);                            // nur über Eck erreichbar

            // Weitere Übergangszellen nebenan nur, wo sie gebraucht werden (Lavasee, Gabelung, Knick)
            var next = new List<int>();
            for (int k = 0; k < 4; k++) { int n = b.Neighbour(i, k); if (b.Lava[n] == LavaKind.Molten && b.Open[n]) next.Add(k); }
            int links = 0;
            for (int k = 0; k < 8; k++) links += b.Links[i] >> k & 1;
            var spokes = new HashSet<int>();
            if (sides.Count < 2 || links > 2 || b.IsPool(i)) spokes.UnionWith(next);
            if (sides.Count + spokes.Count < 2) return;

            // Aus jedem Stück möglichst die Richtung, die einer anderen gegenüberliegt
            foreach (var s in sides)
                spokes.Add(s.Find(k => spokes.Contains((k + 2) % 4) || sides.Exists(o => o != s && o.Contains((k + 2) % 4))) is var best && s.Contains(best) ? best : s[0]);

            Vector2 To(int k) => mid + new Vector2(k == 0 ? 1 : k == 2 ? -1 : 0, k == 1 ? 1 : k == 3 ? -1 : 0) * CellPx;
            for (int k = 0; k < 4; k++)
            {
                if (!spokes.Contains(k)) continue;
                if (!spokes.Contains((k + 2) % 4)) plans.Add(new CrossingPlan(To(k), mid, next.Contains(k), true));
                else if (k < 2) plans.Add(new CrossingPlan(To(k + 2), To(k), next.Contains(k + 2), next.Contains(k), b.Wide[i] > 0));
            }
        }

        // ─── Kacheln ──────────────────────────────────────────────────────

        /// <summary>Liegt in der Nähe der Kachel irgendein Gewässer? Billige Vorprüfung: false heißt sicher kein Wasser.</summary>
        public bool MaybeWater(int tx, int ty)
        {
            int cx = Floor(tx + 2, 4), cy = Floor(ty + 2, 4);
            var page = At(cx, cy, out int at);
            for (int v = -2; v <= 2; v++)
                for (int u = -2; u <= 2; u++)
                    if (page.Wet[at + v * Full + u]) return true;
            return false;
        }

        // ─── Gezeichnete Bäche ────────────────────────────────────────────

        /// <summary>Halbe gezeichnete Breite in px; vor der Mündung in einen Fluss werden Bäche breiter.</summary>
        private static float BrookHalf(float wide) => Math.Clamp(13f + (wide * CellPx - 48f) * 0.6f, 11f, 30f);

        private List<Seg> BrooksIn(Rect2 area)
        {
            List<Seg> found = null;
            Vector2 lo = area.Position / CellPx, hi = area.End / CellPx;
            for (int y = Mathf.FloorToInt(lo.Y) - 1; y <= Mathf.CeilToInt(hi.Y) + 1; y++)
                for (int x = Mathf.FloorToInt(lo.X) - 1; x <= Mathf.CeilToInt(hi.X) + 1; x++)
                    if (At(x, y, out int at).Runs[at] is { } runs)
                        foreach (var s in runs) if (s.Brook) (found ??= new()).Add(s);
            return found;
        }

        private static float BrookEdge(in Seg s, Vector2 p)
        {
            Vector2 a = s.A * CellPx, ab = (s.B - s.A) * CellPx;
            float t = ab == Vector2.Zero ? 0f : Math.Clamp((p - a).Dot(ab) / ab.LengthSquared(), 0f, 1f);
            return BasinWorld.Lerp(s.Spring ? 3f : BrookHalf(s.WideA), BrookHalf(s.WideB), t) - (p - a - ab * t).Length();
        }

        /// <summary>
        /// Abstand zum gezeichneten Bachufer in px (innen positiv, höchstens ±BrookReach) an side × side Punkten. null = hier fließt keiner.
        /// </summary>
        public float[] BrookField(Vector2 origin, float step, int side)
        {
            if (BrooksIn(new Rect2(origin, Vector2.One * step * side).Grow(BrookReach)) is not { } brooks) return null;
            var field = new float[side * side];
            Array.Fill(field, -BrookReach);
            foreach (var s in brooks)
            {
                Vector2 a = (s.A * CellPx - origin) / step, b = (s.B * CellPx - origin) / step;
                float r = (BrookReach + 32f) / step;
                int x0 = Math.Max(0, Mathf.FloorToInt(MathF.Min(a.X, b.X) - r)), x1 = Math.Min(side - 1, Mathf.CeilToInt(MathF.Max(a.X, b.X) + r));
                int y0 = Math.Max(0, Mathf.FloorToInt(MathF.Min(a.Y, b.Y) - r)), y1 = Math.Min(side - 1, Mathf.CeilToInt(MathF.Max(a.Y, b.Y) + r));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                        field[y * side + x] = MathF.Max(field[y * side + x], MathF.Min(BrookReach, BrookEdge(s, origin + new Vector2(x, y) * step)));
            }
            return field;
        }
        public const float BrookReach = 48f;

        /// <summary>Fließt näher als gap (px) an diesem Punkt ein Bach?</summary>
        public bool NearBrook(Vector2 p, float gap)
        {
            if (BrooksIn(new Rect2(p, Vector2.Zero)) is { } brooks)
                foreach (var s in brooks) if (BrookEdge(s, p) > -gap) return true;
            return false;
        }

        /// <summary>Boden einer Kachel für die Grafik: unter Bächen das Biom daneben, sonst wie <see cref="Tile"/>.</summary>
        public BiomeType Ground(int tx, int ty) { var b = Look(tx, ty, out var ground, out bool brook); return brook ? ground : b; }

        /// <summary>Biom einer Kachel.</summary>
        public BiomeType Tile(int tx, int ty) => Look(tx, ty, out _, out _);

        private BiomeType Look(int tx, int ty, out BiomeType ground, out bool brook)
        {
            brook = false;
            const float cell = BasinWorld.CellTiles;
            var p = new Vector2((tx + 0.5f) / cell, (ty + 0.5f) / cell);
            // Grenzen leicht wellig
            var q = new Vector2(p.X + 0.55f * _world.Noise(p.X / 2.7f, p.Y / 2.7f, 93), p.Y + 0.55f * _world.Noise(p.X / 2.7f, p.Y / 2.7f, 94));
            ground = Vote(q);
            if (ground is BiomeType.Water or BiomeType.FrozenWater) return ground;

            var page = At((int)MathF.Floor(p.X + 0.5f), (int)MathF.Floor(p.Y + 0.5f), out int at);
            if (!page.AnyRuns) return ground;
            int best = 0; var result = ground;
            for (int v = -2; v <= 2; v++)
                for (int u = -2; u <= 2; u++)
                {
                    var runs = page.Runs[at + v * Full + u];
                    if (runs == null) continue;
                    foreach (var s in runs)
                    {
                        int rank = Rank(s.Kind);
                        if (rank < best || (rank == best && !(brook && !s.Brook))) continue;   // seichte Stellen von Flüssen gehen vor Bächen
                        Vector2 ab = s.B - s.A;
                        float t = ab == Vector2.Zero ? 0f : Math.Clamp((p - s.A).Dot(ab) / ab.LengthSquared(), 0f, 1f);
                        float wide = BasinWorld.Lerp(s.WideA, s.WideB, t);
                        if ((p - s.A - ab * t).LengthSquared() < wide * wide) { best = rank; result = s.Kind; brook = s.Brook; }
                    }
                }
            if (result == BiomeType.Lava)
                for (int v = -1; v <= 1; v++)
                    for (int u = -1; u <= 1; u++)
                    {
                        if (!page.Landing[at + v * Full + u]) continue;
                        var land = new Vector2(MathF.Floor(p.X + 0.5f) + u, MathF.Floor(p.Y + 0.5f) + v);
                        if (p.DistanceSquaredTo(land) < LandingWide * LandingWide) return BiomeType.CooledLava;
                    }
            return result;
        }

        private const float LandingWide = 1.5f / BasinWorld.CellTiles;

        /// <summary>Offenes Wasser eines Sees oder des Meeres (kein Fluss, kein Bach, nicht zugefroren)?</summary>
        public bool IsLakeOrSea(int tx, int ty)
        {
            var page = At(Floor(tx + 2, 4), Floor(ty + 2, 4), out int at);
            return page.Biome[at] == BiomeType.Water && Tile(tx, ty) == BiomeType.Water;
        }

        /// <summary>Liegt hier die seichte Stelle eines Flusses? Wege nehmen dort lieber eine Brücke.</summary>
        public bool IsFord(int tx, int ty)
        {
            var page = At(Floor(tx + 2, 4), Floor(ty + 2, 4), out int at);
            for (int v = -1; v <= 1; v++) for (int u = -1; u <= 1; u++) if (page.Ford[at + v * Full + u]) return Tile(tx, ty) == BiomeType.Shallows;
            return false;
        }

        /// <summary>Wo sich Läufe überdecken: Der Fluss geht vor dem Bach, feste Kruste vor glühender Lava.</summary>
        private static int Rank(BiomeType kind) => kind switch
        {
            BiomeType.Shallows    => 1,
            BiomeType.Water       => 2,
            BiomeType.FrozenWater => 3,
            BiomeType.Lava        => 4,
            _                     => 5,
        };

        /// <summary>Häufigstes Biom der umliegenden Zellen, nach Nähe gewichtet.</summary>
        private BiomeType Vote(Vector2 q)
        {
            int cx = (int)MathF.Floor(q.X + 0.5f), cy = (int)MathF.Floor(q.Y + 0.5f);
            var page = At(cx, cy, out int at);
            var mid = page.Biome[at];
            bool same = true;
            for (int k = 0; k < 9 && same; k++) same = page.Biome[at + (k / 3 - 1) * Full + k % 3 - 1] == mid;
            if (same) return mid;

            Span<float> wx = stackalloc float[3], wy = stackalloc float[3], sum = stackalloc float[32];
            Bell(q.X - cx, wx); Bell(q.Y - cy, wy);
            sum.Clear();
            for (int k = 0; k < 9; k++) sum[(int)page.Biome[at + (k / 3 - 1) * Full + k % 3 - 1]] += wx[k % 3] * wy[k / 3];
            int best = (int)mid;
            for (int k = 0; k < sum.Length; k++) if (sum[k] > sum[best]) best = k;
            return (BiomeType)best;
        }

        private static void Bell(float d, Span<float> w)
        {
            w[0] = 0.5f * (0.5f - d) * (0.5f - d);
            w[1] = 0.75f - d * d;
            w[2] = 0.5f * (0.5f + d) * (0.5f + d);
        }
    }
}
