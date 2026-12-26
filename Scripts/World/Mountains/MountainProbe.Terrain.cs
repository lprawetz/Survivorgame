using Godot;
using System;
using System.Collections.Generic;

namespace SurvivorGame.World.Mountains
{
    // Gelände der Probe: Höhe → Orte → Wasser → Wege. Regeln: Docs/Generierungsregeln.md
    public partial class MountainProbe
    {
        private enum Kind { Dorf, Schmiede, Arena, Bergsee }

        /// <summary>Zufällige Umrissform: Radius je Richtung als Summe weniger Wellen (Buchten, Ausbuchtungen).</summary>
        private sealed class Blob
        {
            private readonly float[] _a = new float[6], _p = new float[6];
            public Blob(RandomNumberGenerator rng, float strength)
            {
                float sum = 0f;
                for (int k = 1; k < 6; k++)
                {
                    _a[k] = rng.RandfRange(0.3f, 1f) * strength / k; // tiefe Wellen stärker
                    _p[k] = rng.RandfRange(0f, Mathf.Tau);
                    sum += _a[k];
                }
                const float max = 0.38f;                              // nie zu dünn oder zu ausgefranst
                if (sum > max) for (int k = 1; k < 6; k++) _a[k] *= max / sum;
            }
            public float Radius(float ang)
            {
                float r = 1f;
                for (int k = 1; k < 6; k++) r += _a[k] * Mathf.Cos(k * ang + _p[k]);
                return r;
            }
        }

        /// <summary>Besonderer Ort mit ebenem Boden: Dorf, Schmiede, Arena oder Bergsee.</summary>
        private sealed class Area
        {
            public Kind Kind; public Vector2 C, R; public float Rot, Floor;
            public Blob Shape;
            public string Style;       // Baustil (Dorf)
            public Vector2 Open;       // offene Seite des Felskessels (Schmiede)

            /// <summary>Wie weit außen liegt p (1 = Rand)?</summary>
            public float Rel(Vector2 p)
            {
                var q = (p - C).Rotated(-Rot) / R;
                return q.Length() / Shape.Radius(Mathf.Atan2(q.Y, q.X));
            }
            /// <summary>Punkt in Richtung ang bei r-fachem Formradius.</summary>
            public Vector2 At(float ang, float r)
            {
                r *= Shape.Radius(ang);
                return C + new Vector2(Mathf.Cos(ang) * R.X * r, Mathf.Sin(ang) * R.Y * r).Rotated(Rot);
            }
            /// <summary>Hier endet der Weg zum Ort (am See das Ufer, an der Schmiede vor der Esse).</summary>
            public Vector2 Goal;
        }

        /// <summary>Weg als Linienzug mit eigenem, geglättetem Höhenprofil.</summary>
        private sealed class Road
        {
            public Vector2[] Pts; public float[] H; public float Half, Len, MaxGrade; public string Name; public bool Main;
        }

        private readonly List<Area> _areas = new();
        private readonly List<Road> _roads = new();
        private Vector2 _massC, _massR; private float _massRot, _massH;
        private float _saddle;                                       // Lage des Hauptsattels entlang des Kamms
        private readonly float[] _roadD = new float[N * N];          // Abstand zum nächsten Weg (px, bis RoadReach)
        private const float RoadReach = 200f;

        private const float TreeLineBase = 270f, SnowLineBase = 820f; // Baum- und Schneegrenze (px Höhe)
        private const float ShrubBand = 130f;                         // so hoch über der Baumgrenze wachsen noch Sträucher

        // ─── Ablauf ───────────────────────────────────────────────────────

        /// <summary>Welt aus einem Seed planen. Gibt zurück, was fehlt (null = alles da und erreichbar).</summary>
        private string Plan(int seed)
        {
            _rng    = new RandomNumberGenerator { Seed = (ulong)seed };
            _ridge  = new FastNoiseLite { Seed = seed, NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin, FractalType = FastNoiseLite.FractalTypeEnum.Ridged, FractalOctaves = 4, Frequency = 0.0011f };
            _warp   = new FastNoiseLite { Seed = seed + 1, NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, FractalType = FastNoiseLite.FractalTypeEnum.None, Frequency = 0.0007f };
            _detail = new FastNoiseLite { Seed = seed + 2, NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, FractalOctaves = 3, Frequency = 0.004f };
            _areas.Clear(); _roads.Clear();
            Array.Clear(_path); Array.Clear(_water); Array.Fill(_roadD, RoadReach);

            // Langgestreckter Bergrücken quer zwischen den Dörfern; ein Ende läuft aus der Welt hinaus,
            // am anderen liegt das dritte Dorf. Der Hauptsattel liegt etwa in der Mitte.
            float side = _rng.Randf() < 0.5f ? 1f : -1f;
            _massC   = new Vector2(World / 2f - side * 700f, World / 2f + _rng.RandfRange(-150f, 150f));
            _massR   = new Vector2(_rng.RandfRange(2700f, 2900f), _rng.RandfRange(1650f, 1850f));
            _massRot = _rng.RandfRange(-0.16f, 0.16f);
            _massH   = _rng.RandfRange(700f, 780f);
            _saddle  = side * 700f + _rng.RandfRange(-450f, 450f);

            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
                _h[y * N + x] = BaseHeight(CellPos(x, y));

            // Dörfer im Tiefland, je eins südlich, nördlich und am freien Ende des Rückens
            string[] styles = { "Fachwerk", "Holz", "Stein" };
            var spots = new[]
            {
                new Rect2(World / 2f - 900f, World - 1000f, 1800f, 300f),
                new Rect2(World / 2f - 900f, 750f, 1800f, 300f),
                new Rect2(side > 0f ? World - 950f : 650f, World / 2f - 700f, 300f, 1400f),
            };
            for (int i = 0; i < 3; i++)
                if (!Place(Kind.Dorf, new Vector2(400f, 330f), spots[i], 0f, 170f, 0f, styles[i])) return $"Platz für Dorf {i + 1}";

            var all = new Rect2(700f, 700f, World - 1400f, World - 1400f);
            if (!Place(Kind.Schmiede, new Vector2(230f, 200f), all, 480f, 900f, 1150f)) return "Platz für die Schmiede";
            if (!Place(Kind.Bergsee,  new Vector2(300f, 230f), all, 220f, 480f, 850f)) return "Platz für den Bergsee";
            if (!Place(Kind.Arena,    new Vector2(290f, 270f), all, 60f, 330f, 850f)) return "Platz für die Arena";

            // erst die Felsmassive (heben an), dann die ebenen Böden, dann Wasser, zuletzt die Wege
            foreach (var a in _areas) if (a.Kind == Kind.Schmiede) RaiseCrag(a);
            foreach (var a in _areas) Level(a);
            foreach (var a in _areas) if (a.Kind == Kind.Bergsee && !AddLake(a)) return "Abfluss des Bergsees";

            var v = _areas.FindAll(a => a.Kind == Kind.Dorf);
            if (!AddRoad("Dorfweg 1–2 (über den Berg)", v[0].Goal, v[1].Goal, 30f, via: FindPass())) return "Weg über den Berg";
            if (!AddRoad("Dorfweg 1–3", v[0].Goal, v[2].Goal, 28f)) return "Weg zu Dorf 3";
            if (!AddRoad("Dorfweg 2–3", v[1].Goal, v[2].Goal, 28f)) return "Weg zu Dorf 3";
            foreach (var a in _areas)
                if (a.Kind != Kind.Dorf && !AddRoad($"Pfad zu {a.Kind}", a.Goal, null, 17f)) return $"Pfad zu {a.Kind}";
            _start = v[0].Goal;

            ComputeCold();
            PlanGrowth();
            string missing = CheckReachable();
            if (missing != null) return missing;
            foreach (var r in _roads) // jeder Weg muss sich mit der echten Bewegung ablaufen lassen
                if (WalkRoad(r, out _).DistanceTo(r.Pts[^1]) >= 40f) return $"{r.Name} blockiert";
            return null;
        }

        private static Vector2 CellPos(int x, int y) => new((x + 0.5f) * Cell, (y + 0.5f) * Cell);

        // ─── Höhe ─────────────────────────────────────────────────────────

        /// <summary>
        /// Natürliche Grundform ohne Orte und Wege: sanftes Tiefland und ein breiter Rücken, der vom Wald bis in die
        /// karge Hochlage ansteigt. Hänge bleiben fast überall begehbar; einzelne Felsstufen sind die Ausnahme.
        /// </summary>
        private float BaseHeight(Vector2 p)
        {
            // verbogener Umriss: Ausläufer und Täler statt einer glatten Ellipse
            var w = p + new Vector2(_warp.GetNoise2D(p.X, p.Y), _warp.GetNoise2D(p.X + 4000f, p.Y + 900f)) * 330f;
            var q = (w - _massC).Rotated(-_massRot);
            float d = 1f - (q / _massR).Length();
            float hills = Mathf.Max(0f, _warp.GetNoise2D(p.X * 1.6f + 7000f, p.Y * 1.6f)) * 70f; // Hügel im Tiefland
            if (d <= 0f) return hills;

            float body = SmoothStep(0f, 0.95f, d);
            // Kammlinie: Gipfel und Sättel; am Hauptsattel deutlich tiefer
            float crest = 0.86f + 0.24f * _warp.GetNoise2D(q.X * 1.5f + 2000f, 77f);
            float s = (q.X - _saddle) / 520f;
            crest -= 0.16f * Mathf.Exp(-s * s);
            float ridge = (_ridge.GetNoise2D(p.X, p.Y) + 1f) * 0.5f;
            float h = hills * (1f - body) + body * (_massH * crest + (ridge - 0.5f) * 130f) + _detail.GetNoise2D(p.X, p.Y) * 16f * body;

            // vereinzelte Felsstufen: eine Höhenstufe entlang einer Rauschlinie, läuft an den Enden sanft aus
            float where = SmoothStep(0.12f, 0.42f, _warp.GetNoise2D(p.X * 2.2f + 9000f, p.Y * 2.2f)) * SmoothStep(0.15f, 0.4f, body);
            if (where > 0f) h += 85f * where * SmoothStep(-0.05f, 0.05f, _warp.GetNoise2D(p.X * 2.6f + 500f, p.Y * 2.6f + 6000f));
            return Mathf.Max(0f, h);
        }

        /// <summary>Felsmassiv um die Schmiede: schroffer, unbegehbarer Kessel, nur nach Süden offen (von dort sieht man hinein).</summary>
        private void RaiseCrag(Area a)
        {
            a.Open = Vector2.FromAngle(Mathf.Pi / 2f + _rng.RandfRange(-0.4f, 0.4f));
            float top = _rng.RandfRange(300f, 380f);
            ForCells(a.C, 760f, (i, p) =>
            {
                float rel = a.Rel(p);
                float inner = SmoothStep(1.12f, 1.55f, rel), outer = 1f - SmoothStep(2.25f, 2.75f, rel + 0.25f * _warp.GetNoise2D(p.X * 4f, p.Y * 4f));
                var dir = (p - a.C).Normalized();
                float closed = 1f - SmoothStep(0.3f, 0.6f, dir.Dot(a.Open)); // offene Seite
                float r = (_ridge.GetNoise2D(p.X * 2.2f, p.Y * 2.2f) + 1f) * 0.5f;
                _h[i] = Mathf.Min(HMax - 20f, _h[i] + top * inner * outer * closed * (0.55f + 0.75f * r));
            });
        }

        /// <summary>Boden eines Ortes einebnen; nach außen läuft er breit ins Gelände aus (keine Stufe am Rand).</summary>
        private void Level(Area a)
        {
            float reach = Mathf.Max(a.R.X, a.R.Y) * 1.4f * 2f;
            float outer = a.Kind == Kind.Schmiede ? 1.75f : 1.9f;
            ForCells(a.C, reach, (i, p) =>
            {
                float k = 1f - SmoothStep(0.95f, outer, a.Rel(p));
                if (a.Kind == Kind.Schmiede && (p - a.C).Normalized().Dot(a.Open) < 0.35f) k = 1f - SmoothStep(1.0f, 1.2f, a.Rel(p)); // Felswand bleibt steil
                if (k > 0f) _h[i] = Mathf.Lerp(_h[i], a.Floor + _detail.GetNoise2D(p.X, p.Y) * 4f, k);
            });
        }

        private static void ForCells(Vector2 c, float reach, Action<int, Vector2> f)
        {
            int x0 = Math.Max(0, (int)((c.X - reach) / Cell)), x1 = Math.Min(N - 1, (int)((c.X + reach) / Cell));
            int y0 = Math.Max(0, (int)((c.Y - reach) / Cell)), y1 = Math.Min(N - 1, (int)((c.Y + reach) / Cell));
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) f(y * N + x, CellPos(x, y));
        }

        // ─── Orte ─────────────────────────────────────────────────────────

        /// <summary>Den flachsten passenden Platz suchen: Höhe im Bereich, Abstand zu anderen Orten.</summary>
        private bool Place(Kind kind, Vector2 r, Rect2 within, float hMin, float hMax, float apart, string style = null)
        {
            Vector2 best = Vector2.Zero; float bestScore = float.MaxValue, bestH = 0f;
            for (int t = 0; t < 500; t++)
            {
                var p = within.Position + new Vector2(_rng.Randf(), _rng.Randf()) * within.Size;
                float h0 = Height(p);
                if (h0 < hMin || h0 > hMax) continue;
                bool free = true;
                foreach (var o in _areas) if (o.C.DistanceTo(p) < apart) { free = false; break; }
                if (!free) continue;
                float lo = h0, hi = h0, sum = h0;
                for (int i = 0; i < 16; i++)
                {
                    float hr = Height(p + Vector2.FromAngle(Mathf.Tau * i / 8f) * r * (i < 8 ? 0.6f : 1.2f));
                    lo = Mathf.Min(lo, hr); hi = Mathf.Max(hi, hr); sum += hr;
                }
                float score = hi - lo;
                if (kind == Kind.Schmiede) score += Mathf.Max(0f, Height(p + new Vector2(0f, 380f)) - h0 + 20f) - h0 * 0.35f; // hoch oben, nach Süden abfallend (offene Seite)
                if (kind == Kind.Bergsee)  score -= (0.25f * (Height(p + new Vector2(0f, 480f)) - h0)); // Nordseite des Kamms: schattig
                if (score < bestScore) { bestScore = score; best = p; bestH = sum / 17f; }
            }
            if (bestScore == float.MaxValue) return false;
            var a = new Area { Kind = kind, C = best, R = r, Floor = bestH, Style = style, Rot = kind == Kind.Bergsee ? _rng.RandfRange(-0.4f, 0.4f) : 0f };
            a.Shape = new Blob(_rng, kind is Kind.Bergsee or Kind.Arena ? 0.4f : 0.15f);
            a.Goal = kind == Kind.Bergsee ? best : best + new Vector2(0f, 95f);
            _areas.Add(a);
            return true;
        }

        // ─── Wasser ───────────────────────────────────────────────────────

        private const float LakeRim = 0.72f; // bis hierhin (Anteil des Bereichs) reicht das Wasser

        /// <summary>Bergsee in seiner Mulde und ein Bach, der dem Gefälle bis an den Rand der Welt folgt.</summary>
        private bool AddLake(Area a)
        {
            ForCells(a.C, Mathf.Max(a.R.X, a.R.Y) * 1.4f, (i, p) =>
                _water[i] = Mathf.Max(_water[i], 1f - SmoothStep(LakeRim - 0.05f, LakeRim + 0.05f, a.Rel(p) + 0.05f * _warp.GetNoise2D(p.X * 5f, p.Y * 5f))));

            // Bergab kostet fast nichts, bergauf sehr viel: so findet das Wasser das Tal
            var pts = Route(a.C, i => i % M < 3 || i % M >= M - 3 || i / M < 3 || i / M >= M - 3,
                (from, to, len) => len * 0.35f + Mathf.Max(0f, _gh[to] - _gh[from]) * 60f + _gh[to] * 0.12f,
                i => InVillage(CellG(i), 1.35f));
            if (pts == null) return false;
            pts = Smooth(pts, 24f, 6);
            var h = new float[pts.Length];
            for (int i = 0; i < pts.Length; i++) h[i] = Mathf.Min(i == 0 ? a.Floor : h[i - 1], Height(pts[i])); // nie bergauf
            int first = 0; while (first < pts.Length - 1 && a.Rel(pts[first]) < LakeRim * 0.8f) first++;

            // Bett eingraben: flache Ufer, damit der Bach kein Graben wird
            var dist = new Dictionary<int, (float D, float H, float W)>();
            for (int k = first; k < pts.Length - 1; k++)
            {
                float w = Mathf.Lerp(9f, 19f, (float)k / pts.Length); // wird unterwegs breiter
                Stamp(pts[k], pts[k + 1], 120f, (i, d, t) =>
                { if (!dist.TryGetValue(i, out var o) || d < o.D) dist[i] = (d, Mathf.Lerp(h[k], h[k + 1], t), w); });
            }
            foreach (var (i, (d, bh, w)) in dist)
            {
                float bank = bh - 4f + Mathf.Max(0f, d - w) * 0.75f;
                if (bank < _h[i]) _h[i] = Mathf.Max(0f, bank);
                _water[i] = Mathf.Max(_water[i], 1f - SmoothStep(w * 0.7f, w * 1.25f, d));
            }
            return true;
        }

        private bool InVillage(Vector2 p, float r)
        {
            foreach (var a in _areas) if (a.Kind == Kind.Dorf && a.Rel(p) < r) return true;
            return false;
        }

        // ─── Wege ─────────────────────────────────────────────────────────

        private const int   M = 192;              // Raster der Wegsuche
        private const float G = World / M;        // 32 px je Zelle
        private readonly float[] _gh = new float[M * M], _gs = new float[M * M]; // Höhe und Steigung im Wegraster
        private readonly bool[]  _gw = new bool[M * M], _gr = new bool[M * M];   // Wasser, schon ein Weg

        private static Vector2 CellG(int i) => new((i % M + 0.5f) * G, (i / M + 0.5f) * G);
        private static int IdxG(Vector2 p) => Mathf.Clamp((int)(p.Y / G), 0, M - 1) * M + Mathf.Clamp((int)(p.X / G), 0, M - 1);

        private void SampleGrid()
        {
            for (int i = 0; i < M * M; i++)
            {
                var p = CellG(i);
                _gh[i] = Height(p);
                float s = SlopeAt(p); bool w = IsWater(p);
                foreach (var d in Dirs4) { s = Mathf.Max(s, Mathf.Max(SlopeAt(p + d * 14f), SlopeAt(p - d * 14f))); w |= IsWater(p + d * 12f) || IsWater(p - d * 12f); }
                _gs[i] = s; _gw[i] = w;
            }
        }

        // 16 Richtungen, damit Wege nicht im 45°-Raster laufen
        private static readonly Vector2I[] Steps16 =
        {
            new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(1, 1), new(1, -1), new(-1, 1), new(-1, -1),
            new(2, 1), new(2, -1), new(-2, 1), new(-2, -1), new(1, 2), new(1, -2), new(-1, 2), new(-1, -2),
        };

        /// <summary>Günstigster Weg im Raster (Dijkstra) von from bis zu einer Zelle, die goal erfüllt.</summary>
        private Vector2[] Route(Vector2 from, Func<int, bool> goal, Func<int, int, float, float> cost, Func<int, bool> blocked)
        {
            SampleGrid();
            var best = new float[M * M]; Array.Fill(best, float.MaxValue);
            var prev = new int[M * M]; Array.Fill(prev, -1);
            var queue = new PriorityQueue<int, float>();
            int start = IdxG(from);
            best[start] = 0f; queue.Enqueue(start, 0f);
            while (queue.TryDequeue(out int i, out float c))
            {
                if (c > best[i]) continue;
                if (goal(i))
                {
                    var list = new List<Vector2>();
                    for (int k = i; k >= 0; k = prev[k]) list.Add(CellG(k));
                    list.Reverse(); list[0] = from;
                    return list.ToArray();
                }
                int x = i % M, y = i / M;
                foreach (var d in Steps16)
                {
                    int nx = x + d.X, ny = y + d.Y;
                    if (nx < 2 || ny < 2 || nx >= M - 2 || ny >= M - 2) continue;
                    int j = ny * M + nx;
                    if (blocked(j)) continue;
                    if (Math.Abs(d.X) + Math.Abs(d.Y) == 3 && (blocked((y + d.Y / 2) * M + x + d.X / 2) || blocked((y + d.Y - d.Y / 2) * M + x + d.X - d.X / 2))) continue;
                    float nc = c + cost(i, j, d.Length() * G);
                    if (nc < best[j]) { best[j] = nc; prev[j] = i; queue.Enqueue(j, nc); }
                }
            }
            return null;
        }

        /// <summary>Pass des Bergwegs: eine sanfte Stelle auf dem Kamm nahe dem Hauptsattel, hoch genug für die karge Zone.</summary>
        private Vector2 FindPass()
        {
            Vector2 best = _massC; float bestScore = float.MaxValue;
            for (int i = 0; i < 400; i++)
            {
                var p = _massC + new Vector2(_saddle + _rng.RandfRange(-650f, 650f), _rng.RandfRange(-380f, 380f)).Rotated(_massRot);
                float h = Height(p), rough = 0f;
                for (int k = 0; k < 8; k++) rough = Mathf.Max(rough, SlopeAt(p + Vector2.FromAngle(Mathf.Tau * k / 8f) * 90f));
                bool near = false;
                foreach (var a in _areas) if (a.Rel(p) < 1.8f) near = true;
                if (near || rough > 0.6f) continue;
                float want = TreeLineBase + ShrubBand + 50f;
                float score = Mathf.Abs(h - want) + rough * 60f;
                if (score < bestScore) { bestScore = score; best = p; }
            }
            return best;
        }

        private const float MaxGrade  = 0.42f; // steiler wird kein Weg, notfalls schneidet er ein
        private const float GoodGrade = 0.30f; // bis hierhin geht ein Weg gern bergauf, darüber legt er Kehren an

        /// <summary>
        /// Weg anlegen (to = null: bis zum nächsten vorhandenen Weg). Die Wegsuche meidet Steigung in Laufrichtung, Fels
        /// und Wasser und nutzt vorhandene Wege mit; daraus ergeben sich Sättel, Kehren und Kreuzungen von selbst.
        /// </summary>
        private bool AddRoad(string name, Vector2 from, Vector2? to, float half, Vector2? via = null)
        {
            Array.Fill(_gr, false);
            foreach (var r in _roads) foreach (var p in r.Pts) _gr[IdxG(p)] = true;
            int target = to is Vector2 q ? IdxG(q) : -1;
            Area lake = _areas.Find(a => a.Kind == Kind.Bergsee);
            bool ToLake = lake != null && from == lake.C;
            if (ToLake) // Pfad beginnt am Ufer, auf der Seite des nächsten Wegs
            {
                float bd = float.MaxValue; Vector2 near = from;
                foreach (var r in _roads) foreach (var p in r.Pts) if (p.DistanceTo(lake.C) < bd) { bd = p.DistanceTo(lake.C); near = p; }
                float ang = (near - lake.C).Rotated(-lake.Rot).Angle();
                for (int k = 0; k < 24; k++)
                {
                    var cand = lake.At(ang + (k % 2 == 0 ? 1f : -1f) * (k / 2) * 0.26f, 1.0f);
                    if (IsWater(cand) || SlopeAt(cand) > 0.6f) continue;
                    from = lake.Goal = cand; break;
                }
            }
            float Cost(int a, int b, float len)
                {
                    float g = Mathf.Abs(_gh[b] - _gh[a]) / len;
                    float c = 1f + 0.5f * (g / GoodGrade) * (g / GoodGrade) + 14f * Mathf.Max(0f, g - GoodGrade);
                    c += Mathf.Max(0f, _gs[b] - 0.45f) * 2.5f + Mathf.Max(0f, _gs[b] - 0.9f) * 30f; // quer am Steilhang ist mühsam, durch Fels nur zur Not
                    if (_gw[b]) c += 9f;                        // Furt: nur, wo sie sich lohnt
                    if (_gr[b]) c *= 0.55f;                     // vorhandenen Weg mitbenutzen
                    return len * c;
                }
            bool Shut(int i)
            {
                if (_gs[i] > 1.7f || (lake != null && lake.Rel(CellG(i)) < 0.86f)) return true;
                if (to == null) return false;
                foreach (var a in _areas) // Dorfwege führen an Arena und Schmiede vorbei, nicht hindurch
                    if (a.Kind is Kind.Arena or Kind.Schmiede && a.Rel(CellG(i)) < 1.35f) return true;
                return false;
            }
            Vector2[] pts;
            if (via is Vector2 pass)
            {
                var up = Route(from, i => i == IdxG(pass), Cost, Shut);
                var down = up == null ? null : Route(pass, i => i == target, Cost, Shut);
                if (down == null) return false;
                pts = new Vector2[up.Length + down.Length - 1];
                up.CopyTo(pts, 0); down.CopyTo(pts, up.Length - 1);
            }
            else pts = Route(from, i => to != null ? i == target : _gr[i], Cost, Shut);
            if (pts == null) return false;
            if (to is Vector2 end) pts[^1] = end;
            pts = Smooth(pts, 24f, 5);

            // Höhenprofil: dem Gelände folgen, kleine Buckel ausgleichen
            var h = new float[pts.Length];
            for (int i = 0; i < h.Length; i++) h[i] = Height(pts[i]);
            for (int it = 0; it < 10; it++)
            {
                var o = (float[])h.Clone();
                for (int i = 1; i < h.Length - 1; i++) h[i] = 0.25f * o[i - 1] + 0.5f * o[i] + 0.25f * o[i + 1];
            }
            // Höchststeigung: Kuppen abtragen, Senken auffüllen (Enden bleiben)
            for (int it = 0; it < 400; it++)
            {
                bool changed = false;
                for (int i = 1; i < h.Length; i++)
                {
                    float over = Mathf.Abs(h[i] - h[i - 1]) - MaxGrade * pts[i].DistanceTo(pts[i - 1]);
                    if (over <= 0.05f) continue;
                    float dir = Mathf.Sign(h[i] - h[i - 1]) * over;
                    bool endA = i == 1, endB = i == h.Length - 1;
                    if (!endA) h[i - 1] += endB ? dir : dir * 0.5f;
                    if (!endB) h[i] -= endA ? dir : dir * 0.5f;
                    changed = true;
                }
                if (!changed) break;
            }
            var road = new Road { Name = name, Pts = pts, H = h, Half = half, Main = to != null };
            for (int i = 1; i < pts.Length; i++)
            {
                float len = pts[i].DistanceTo(pts[i - 1]);
                road.Len += len;
                if (len > 1f) road.MaxGrade = Mathf.Max(road.MaxGrade, Mathf.Abs(h[i] - h[i - 1]) / len);
            }
            _roads.Add(road);

            // Trasse: auf Wegbreite eben, daneben weich ins Gelände. Mehrere nahe Stücke (Kehren) werden gewichtet gemischt.
            float soft = 85f, reach = half + soft;
            var acc = new Dictionary<int, (float W, float H, float D)>();
            var before = (float[])_roadD.Clone();
            for (int k = 0; k < pts.Length - 1; k++)
                Stamp(pts[k], pts[k + 1], RoadReach, (i, d, t) =>
                {
                    _roadD[i] = Mathf.Min(_roadD[i], Mathf.Max(0f, d - half));
                    if (d > reach) return;
                    float w = Mathf.Exp(-d * d / 500f) + 1e-6f, hh = Mathf.Lerp(h[k], h[k + 1], t);
                    acc.TryGetValue(i, out var o);
                    acc[i] = (o.W + w, o.H + w * hh, o.W == 0f ? d : Mathf.Min(o.D, d));
                });
            foreach (var (i, (w, hw, d)) in acc)
            {
                float k = 1f - SmoothStep(half, reach, d);
                k *= SmoothStep(6f, 45f, before[i]);       // vorhandene Wege samt Rand bleiben, wie sie sind
                _h[i] = Mathf.Lerp(_h[i], hw / w, k);
                float path = 1f - SmoothStep(half - 8f, half + 6f, d);
                _path[i] = Mathf.Max(_path[i], path);
                if (_path[i] > 0.3f) _water[i] = 0f; // Weg kreuzt Bach: Furt
            }
            return true;
        }

        /// <summary>Linienzug glätten und gleichmäßig abtasten (Endpunkte bleiben).</summary>
        private static Vector2[] Smooth(Vector2[] pts, float step, int rounds)
        {
            var list = new List<Vector2> { pts[0] };
            float rest = step;
            for (int i = 1; i < pts.Length; i++)
            {
                Vector2 a = pts[i - 1], b = pts[i]; float len = a.DistanceTo(b), u = rest;
                while (u < len) { list.Add(a.Lerp(b, u / len)); u += step; }
                rest = u - len;
            }
            if (list[^1].DistanceTo(pts[^1]) < step * 0.5f && list.Count > 1) list.RemoveAt(list.Count - 1);
            list.Add(pts[^1]);
            var r = list.ToArray();
            for (int it = 0; it < rounds; it++)
            {
                var o = (Vector2[])r.Clone();
                for (int i = 1; i < r.Length - 1; i++) r[i] = 0.25f * o[i - 1] + 0.5f * o[i] + 0.25f * o[i + 1];
            }
            return r;
        }

        /// <summary>Alle Zellen im Abstand reach um eine Strecke besuchen: f(Zelle, Abstand, Lage 0…1 auf der Strecke).</summary>
        private static void Stamp(Vector2 a, Vector2 b, float reach, Action<int, float, float> f)
        {
            Vector2 ab = b - a; float l2 = Mathf.Max(ab.LengthSquared(), 1e-3f);
            ForCells((a + b) * 0.5f, reach + a.DistanceTo(b) * 0.5f, (i, p) =>
            {
                float t = Mathf.Clamp((p - a).Dot(ab) / l2, 0f, 1f), d = p.DistanceTo(a + ab * t);
                if (d <= reach) f(i, d, t);
            });
        }

        // ─── Höhenstufen ──────────────────────────────────────────────────

        /// <summary>Nordhänge (Gelände steigt nach Süden an) liegen im Schatten: Baum- und Schneegrenze tiefer;
        /// Südhänge etwas höher. Großräumig gemessen, damit ganze Bergflanken gleich wirken.</summary>
        private void ComputeCold()
        {
            const int R = 6; // ±48 px
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float hy = (_h[Math.Min(y + R, N - 1) * N + x] - _h[Math.Max(y - R, 0) * N + x]) / (2f * R * Cell);
                float hx = (_h[y * N + Math.Min(x + R, N - 1)] - _h[y * N + Math.Max(x - R, 0)]) / (2f * R * Cell);
                float len = Mathf.Sqrt(hx * hx + hy * hy);
                float aspect = len < 0.03f ? 0f : hy / len * Mathf.Clamp(len / 0.4f, 0f, 1f); // +1 Nordhang, −1 Südhang
                float cold = aspect > 0f ? aspect * 80f : aspect * 40f;
                cold += _warp.GetNoise2D(x * Cell * 1.7f + 900f, y * Cell * 1.7f) * 40f;
                _cold[y * N + x] = cold;
            }
        }

        private float TreeLine(Vector2 p) => TreeLineBase - Sample(_cold, p);

        private static float SmoothStep(float a, float b, float x)
        {
            float t = Mathf.Clamp((x - a) / (b - a), 0f, 1f);
            return t * t * (3f - 2f * t);
        }
    }
}
