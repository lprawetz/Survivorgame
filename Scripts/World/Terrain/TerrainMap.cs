using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SurvivorGame.Terrain
{
    /// <summary>Gelände eines Chunks: Höhe, Wege und Felswände (siehe <see cref="TerrainMap"/>).</summary>
    public sealed class TerrainChunk
    {
        public Vector2I Chunk;
        public bool  Empty;       // weder Berg noch Hügel noch Weg: überall flach und frei
        public bool  HasWalls;
        public float[] Height;    // sichtbare Höhe je Texel (Side × Side, mit 1 Texel Rand)
        public float[] Road;      // Abstand zum nächsten Weg (px, höchstens TerrainMap.RoadReach)
        public float[] Rock;      // 0 … 1: Felskuppe
        public bool[]  Wall;      // Felswand je Kollisionszelle (16 px)
    }

    /// <summary>
    /// Gelände der Spielwelt: Berge steigen vom Fuß bis zum Gipfel an, dazwischen Felsstufen, die den Weg versperren.
    ///
    /// Alles liegt in Bildkoordinaten: height(s) ist die Höhe des Bodens, den man am Punkt s sieht. Weil begehbare
    /// Hänge nichts verdecken, laufen Figuren, Geschosse und Beute weiter auf derselben Ebene wie bisher; nur
    /// Bodenbild, Bewuchs und Felswände richten sich nach der Höhe.
    ///
    /// In Welten aus Flussgebieten (Generation 4) kommt die Grundform direkt aus Generation.Basin.Height.
    ///
    ///   1. Grundform – Anteil von Gebirgskacheln in der Umgebung, weich gemittelt (Gitter von 4 Kacheln):
    ///                  außen 0, tief im Gebirge <see cref="PeakHeight"/>. Hänge bleiben dadurch überall begehbar.
    ///   2. Relief    – sanfte Buckel und einzelne Felskuppen. Deren Rand ist abschnittsweise Wand, abschnittsweise
    ///                  Hang, so kommt man fast überall irgendwo hinauf.
    ///   3. Wände     – nach Süden fällt die sichtbare Höhe höchstens 1 px je px (senkrechte Wand). Ein Durchlauf von
    ///                  Nord nach Süd macht aus jeder Stufe eine Felswand, die genau so hoch gezeichnet wird, wie sie ist.
    ///
    ///   4. Hügel     – in Wiese und Wald sanfte Kuppen, in der Wüste Dünen (<see cref="Rolling"/>). Nur Form für Licht und
    ///                  Schatten, nie Wand. BaseHeight kennt sie nicht: Wege und Orte bestehender Welten bleiben, wo sie sind.
    ///
    /// Um Dörfer, Wege, Verstecke, Horte und Schmieden gibt es keine Felskuppen (Calm). Alles folgt aus dem
    /// Seed und hängt nicht davon ab, in welcher Reihenfolge Chunks entstehen.
    /// </summary>
    public sealed class TerrainMap
    {
        public const int   Step  = 8;             // px je Texel
        public const int   Inner = 128;           // Texel je Chunk
        public const int   Side  = Inner + 2;     // mit Rand (weiche Filterung über die Chunkgrenze)
        public const int   WallStep  = 16;        // px je Kollisionszelle
        public const int   WallCells = 64;
        public const float PeakHeight = 480f;
        public const float RoadReach  = 256f;
        public const float RoadFree   = 76f;      // so nah am Weg gilt kein Hang als Wand

        // Höhenstufen (auch in Shaders/WorldGround.gdshader)
        public const float TreeLine  = 150f;      // darunter Bergwald
        public const float ShrubLine = 250f;      // bis hier Sträucher, darüber Geröll und Fels

        private const int   North   = 88;         // Texel Vorlauf nach Norden (höchste Wand)
        private const float Fall    = 0.97f;      // Höhenverlust je px in einer Wand
        private const int   Lattice = 4;          // Kacheln je Gitterpunkt der Grundform

        private readonly MapGenerator _map;
        private readonly float _chunkPx, _latticePx;
        private readonly int _seed;
        private readonly Dictionary<Vector2I, BiomeType> _biome = new();
        private readonly Dictionary<Vector2I, Vector3> _soft = new();
        private readonly Dictionary<Vector2I, float> _mass = new();
        private readonly Dictionary<Vector2I, TerrainChunk> _chunks = new();

        public RoadMap Roads { get; }

        public TerrainMap(MapGenerator map)
        {
            _map = map;
            _seed = map.Seed;
            _basins = map.Basins;
            _chunkPx = map.ChunkSize * map.TileSizePx;
            _latticePx = Lattice * map.TileSizePx;
            Roads = new RoadMap(map, this);
        }

        // ─── Grundform ────────────────────────────────────────────────────

        private static readonly float[] Bell = MakeBell(6, 3f);
        private static float[] MakeBell(int r, float sigma)
        {
            var w = new float[2 * r + 1];
            float sum = 0f;
            for (int i = -r; i <= r; i++) sum += w[i + r] = Mathf.Exp(-i * i / (2f * sigma * sigma));
            for (int i = 0; i < w.Length; i++) w[i] /= sum;
            return w;
        }

        private BiomeType BiomeOf(int x, int y)
        {
            if (_basins != null) return _basins.CellBiome(x, y);
            var key = new Vector2I(x, y);
            return _biome.TryGetValue(key, out var v) ? v : _biome[key] = _map.NaturalBiome(x * Lattice, y * Lattice);
        }

        /// <summary>Welt aus Flussgebieten (ab Generation 4): Dort steht die Höhe fest und das Biom folgt ihr, nicht umgekehrt.</summary>
        private readonly Generation.BasinMap _basins;

        private bool High(int x, int y) => BiomeOf(x, y) is BiomeType.Mountains or BiomeType.IceMountain;

        private static readonly float[] SoftBell = MakeBell(2, 1f);

        /// <summary>Anteil von Hügelland (x: Wiese und Wald) Dünen (y: Wüste) und Hochebene (z) um einen Gitterpunkt.</summary>
        private Vector3 Soft(int x, int y)
        {
            var key = new Vector2I(x, y);
            if (_soft.TryGetValue(key, out var v)) return v;
            for (int j = -2; j <= 2; j++)
                for (int i = -2; i <= 2; i++)
                {
                    float w = SoftBell[i + 2] * SoftBell[j + 2];
                    var b = BiomeOf(x + i, y + j);
                    if (b is BiomeType.Meadow or BiomeType.Forest) v.X += w;
                    else if (b is BiomeType.Desert) v.Y += w;
                    else if (_basins != null && b is BiomeType.Highland or BiomeType.IceWaste or BiomeType.AshPlain) v.Z += w;
                }
            if (_soft.Count > 200_000) _soft.Clear();
            return _soft[key] = v;
        }

        /// <summary>
        /// Sanfte Hügel (bis etwa 75 px hoch) und Dünen (bis etwa 55 px, flache Seite nach Westen). land = Anteile aus Soft;
        /// zum Rand des Bioms hin laufen sie aus, damit Ufer und Sümpfe flach bleiben.
        /// </summary>
        private float Rolling(Vector2 p, Vector3 land)
        {
            float h = 0f, grass = Smooth(0.5f, 1f, land.X), sand = Smooth(0.5f, 1f, land.Y);
            if (grass > 0f)
                h += grass * 75f * Smooth(-0.45f, 0.65f, 0.8f * Noise(p.X / 900f, p.Y / 760f, 51) + 0.22f * Noise(p.X / 380f, p.Y / 340f, 52));
            if (sand > 0f)
            {
                float u = (p.X * 0.9f + p.Y * 0.35f) / 620f + 0.5f * Noise(p.X / 1400f, p.Y / 1400f, 53);
                u -= MathF.Floor(u);
                float ridge = u < 0.66f ? Smooth(0f, 0.66f, u) : 1f - Smooth(0.66f, 1f, u);
                h += sand * 55f * ridge * Mathf.Clamp(0.65f + 0.5f * Noise(p.X / 1100f, p.Y / 800f, 54), 0.2f, 1f);
            }
            return h;
        }

        /// <summary>Gebirgsanteil rund um einen Gitterpunkt (0 … 1).</summary>
        private float Mass(int x, int y)
        {
            if (_basins != null) return _basins.Height(x, y);   // schon die Höhe selbst
            var key = new Vector2I(x, y);
            if (_mass.TryGetValue(key, out float v)) return v;
            int r = Bell.Length / 2;
            for (int j = -r; j <= r; j++)
                for (int i = -r; i <= r; i++)
                    if (High(x + i, y + j)) v += Bell[i + r] * Bell[j + r];
            return _mass[key] = v;
        }

        /// <summary>Höhe aus dem Gebirgsanteil: steigt vom Rand her an, im Inneren wechseln Gipfel und Täler.</summary>
        private float BaseOf(float mass, float x, float y)
        {
            if (_basins != null) return mass;
            float k = Smooth(0.36f, 1f, mass);
            return k <= 0f ? 0f : PeakHeight * k * Mathf.Clamp(0.74f + 0.62f * Noise(x / 2700f, y / 2700f, 10), 0.34f, 1.15f);
        }

        private static void Spline(float t, Span<float> w)
        {
            float a = 1f - t, t2 = t * t, t3 = t2 * t;
            w[0] = a * a * a / 6f;
            w[1] = (3f * t3 - 6f * t2 + 4f) / 6f;
            w[2] = (-3f * t3 + 3f * t2 + 3f * t + 1f) / 6f;
            w[3] = t3 / 6f;
        }

        /// <summary>Höhe der Grundform (ohne Buckel und Felsen) – für Wegsuche und Platzierung, ohne den Chunk zu berechnen.</summary>
        public float BaseHeight(Vector2 p)
        {
            float gx = p.X / _latticePx, gy = p.Y / _latticePx;
            int ix = Mathf.FloorToInt(gx), iy = Mathf.FloorToInt(gy);
            Span<float> wx = stackalloc float[4], wy = stackalloc float[4];
            Spline(gx - ix, wx); Spline(gy - iy, wy);
            float m = 0f;
            for (int j = 0; j < 4; j++)
                for (int i = 0; i < 4; i++) m += wx[i] * wy[j] * Mass(ix + i - 1, iy + j - 1);
            return BaseOf(m, p.X, p.Y);
        }

        // ─── Chunks ───────────────────────────────────────────────────────

        private const float CalmFade = 200f;      // so weit laufen Felskuppen neben einer Ruhezone aus
        private const float FlatFade = 420f;      // … und Hügel

        /// <summary>Kreise ohne Felskuppen (x, y, Radius): Dörfer, Horte, Verstecke, Türme, Schmieden.</summary>
        private void Calm(Rect2 area, List<Vector2> forges, List<Vector3> into)
        {
            var world = GameWorld.Instance;
            world.VillageSystem?.CollectSites(area, into);
            for (int i = 0; i < into.Count; i++) into[i] += new Vector3(0f, 0f, 90f);
            world.Legendary?.CollectSites(area, into);
            world.Pois?.CollectSites(area, into);
            foreach (var f in forges) into.Add(new Vector3(f.X, f.Y, HasCrags ? 640f : 260f));
            foreach (var c in CrossingsNear(area)) into.Add(new Vector3(c.Mid.X, c.Mid.Y, c.A.DistanceTo(c.B) * 0.5f + 160f));
        }

        /// <summary>Brücken der Wege und Übergänge über Lava, deren Mitte in diesem Bereich liegt (Welten aus Flussgebieten).</summary>
        public List<CrossingPlan> CrossingsNear(Rect2 area)
        {
            var list = new List<CrossingPlan>();
            if (_basins == null) return list;
            _basins.Crossings(area, list);
            foreach (var b in Roads.BridgesNear(area))
            {
                // Führt ein Weg dort hinüber, wo schon Trittsteine liegen, genügt sein Übergang
                list.RemoveAll(c => !c.Joint && c.Mid.DistanceTo(b.Mid) < 150f);
                list.Add(b);
            }
            return list;
        }

        /// <summary>Wie felsig ist es hier (0 … 1)? Für Wege, die sich zwischen den Kuppen hindurchwinden; ohne den Chunk zu berechnen.</summary>
        public float RockAt(Vector2 p, float height) => Mathf.Clamp(Outcrop(p, height - 70f) / 60f, 0f, 1f);

        /// <summary>Ab Generation 3 liegen Legendäre Schmieden in einem Felskessel, vorher am Fuß der Berge.</summary>
        private bool HasCrags => _map.Generation >= 3;

        // Rechenzeiten (TerrainCheck)
        public double ComputeMs, ComputeMax, PrepareMs;
        public int ComputeCount;

        public TerrainChunk Get(Vector2I chunk)
        {
            if (_chunks.TryGetValue(chunk, out var c)) return c;
            if (_chunks.Count > 400)   // die am weitesten entfernten vergessen
                foreach (var old in _chunks.Keys.OrderByDescending(k => (k - chunk).LengthSquared()).Take(150).ToList()) _chunks.Remove(old);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            c = _chunks[chunk] = Compute(chunk);
            double ms = watch.Elapsed.TotalMilliseconds;
            ComputeMs += ms; ComputeCount++; ComputeMax = Math.Max(ComputeMax, ms);
            return c;
        }

        /// <summary>
        /// Vorausrechnen, je Aufruf höchstens ein Schritt (ein Weg oder ein Chunk): Kommt die Gruppe dort an, ist alles da
        /// und nichts ruckelt.
        /// </summary>
        public void Prepare(Vector2 center)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            PrepareStep(center);
            PrepareMs += watch.Elapsed.TotalMilliseconds;
        }

        private void PrepareStep(Vector2 center)
        {
            const int reach = 4;
            if (Roads.Prepare(new Rect2(center, Vector2.Zero).Grow((reach + 1) * _chunkPx))) return;
            var mid = ChunkOf(center);
            for (int r = 1; r <= reach; r++)
                for (int y = -r; y <= r; y++)
                    for (int x = -r; x <= r; x += Mathf.Abs(y) == r ? 1 : 2 * r)
                    {
                        var c = mid + new Vector2I(x, y);
                        if (_chunks.ContainsKey(c)) continue;
                        Get(c);
                        return;
                    }
        }

        private TerrainChunk Compute(Vector2I chunk)
        {
            Vector2 origin = new Vector2(chunk.X, chunk.Y) * _chunkPx;
            var result = new TerrainChunk { Chunk = chunk };
            var area = new Rect2(origin - new Vector2(Step, (North + 1) * Step), new Vector2(Side * Step, (Side + North) * Step));

            // Gitterausschnitt der Grundform vorab holen (die Rechenschritte unten laufen parallel)
            int lx0 = Mathf.FloorToInt(area.Position.X / _latticePx) - 1, ly0 = Mathf.FloorToInt(area.Position.Y / _latticePx) - 1;
            int lw = Mathf.FloorToInt(area.End.X / _latticePx) + 3 - lx0, lh = Mathf.FloorToInt(area.End.Y / _latticePx) + 3 - ly0;
            var mass = new float[lw * lh];
            var soft = new Vector3[lw * lh];
            float top = 0f, gentle = 0f;
            for (int y = 0; y < lh; y++)
                for (int x = 0; x < lw; x++)
                {
                    top = Mathf.Max(top, mass[y * lw + x] = Mass(lx0 + x, ly0 + y));
                    var land = soft[y * lw + x] = Soft(lx0 + x, ly0 + y);
                    gentle = Mathf.Max(gentle, Mathf.Max(land.X, land.Y));
                }

            var crags = new List<Vector2>();
            GameWorld.Instance.Forges?.CollectSites(area.Grow(CragReach + CragTop), crags);
            bool hills = top > (_basins != null ? 0.5f : 0.36f), rolling = gentle > 0.5f;   // Gebirge / Hügel und Dünen
            var segs = Roads.SegmentsNear(area.Grow(RoadReach));
            if (!hills && !rolling && segs.Count == 0) { result.Empty = true; return result; }

            int rows = Side + North;
            var h = new float[Side * rows];
            var road = new float[Side * Side];
            var rock = new float[Side * Side];
            var calm = new List<Vector3>();
            if (hills || rolling) Calm(area.Grow(1100f), crags, calm);
            if (!HasCrags) crags.Clear();

            Parallel.For(0, rows, row =>
            {
                Span<float> wx = stackalloc float[4], wy = stackalloc float[4];
                float py = area.Position.Y + (row + 0.5f) * Step;
                float gy = py / _latticePx; int iy = Mathf.FloorToInt(gy);
                Spline(gy - iy, wy);
                for (int col = 0; col < Side; col++)
                {
                    float px = area.Position.X + (col + 0.5f) * Step;
                    var p = new Vector2(px, py);
                    float rd = RoadReach * RoadReach;
                    foreach (var s in segs)
                    {
                        float d2 = SegmentDistance2(p, s.A, s.B);
                        if (d2 < rd) rd = d2;
                    }
                    rd = Mathf.Sqrt(rd);
                    int inner = (row - North) * Side + col;
                    if (inner >= 0) road[inner] = rd;
                    if (!hills && !rolling) continue;

                    float gx = px / _latticePx; int ix = Mathf.FloorToInt(gx);
                    Spline(gx - ix, wx);
                    float m = 0f;
                    Vector3 land = Vector3.Zero;
                    for (int j = 0; j < 4; j++)
                        for (int i = 0; i < 4; i++)
                        {
                            float w = wx[i] * wy[j];
                            int at = (iy + j - 1 - ly0) * lw + ix + i - 1 - lx0;
                            m += w * mass[at]; land += w * soft[at];
                        }
                    float b = BaseOf(m, px, py), up = b / PeakHeight;

                    // Hügel: um Dörfer und andere Orte eben, am Fuß der Berge gehen sie in deren Hang über
                    float roll = rolling ? Rolling(p, land) * (1f - (_basins != null ? Smooth(90f, 190f, b) : Smooth(10f, 120f, b))) : 0f;
                    if (roll > 0f)
                        foreach (var c in calm)
                        {
                            float d = new Vector2(c.X - px, c.Y - py).Length();
                            if (d < c.Z + FlatFade) roll *= Smooth(c.Z, c.Z + FlatFade, d);
                        }
                    if (!hills) { h[row * Side + col] = roll; continue; }

                    float quiet = Smooth(70f, 210f, rd);
                    foreach (var c in calm)
                    {
                        float d = new Vector2(c.X - px, c.Y - py).Length();
                        if (d < c.Z + CalmFade) quiet = Mathf.Min(quiet, Smooth(c.Z, c.Z + CalmFade, d));
                    }
                    // In der Welt aus Flussgebieten ist auch das Tiefland nicht mehr auf Höhe 0: Fels beginnt erst darüber,
                    // und Hochebenen bleiben überwiegend frei
                    float outcrop = _basins != null ? Outcrop(p, b - 70f) * quiet * (1f - 0.85f * Smooth(0.35f, 0.8f, land.Z)) : Outcrop(p, b) * quiet;
                    float rough = _basins != null ? Smooth(90f, 210f, b) : Mathf.Min(1f, up * 4f);
                    float t = b + rough * (Noise(px / 1300f, py / 1300f, 11) * 55f + Noise(px / 230f, py / 230f, 12) * 6f * quiet) + outcrop + roll;
                    foreach (var c in crags) t = Mathf.Max(t, b + CragAt(p, c));
                    h[row * Side + col] = Mathf.Max(0f, t);
                    if (inner >= 0) rock[inner] = Mathf.Clamp(outcrop / 60f, 0f, 1f);
                }
            });

            if (hills)
            {
                // Wände: nach Süden höchstens senkrecht abfallend
                for (int row = 1; row < rows; row++)
                    for (int col = 0; col < Side; col++)
                    {
                        int i = row * Side + col;
                        h[i] = Mathf.Max(h[i], h[i - Side] - Fall * Step);
                    }
            }
            result.Height = new float[Side * Side];
            Array.Copy(h, North * Side, result.Height, 0, Side * Side);
            result.Road = road; result.Rock = rock;
            result.Wall = new bool[WallCells * WallCells];
            if (hills)
                for (int y = 0; y < WallCells; y++)
                    for (int x = 0; x < WallCells; x++)
                    {
                        int n = 0;
                        for (int k = 0; k < 4; k++)
                            if (Steep(result.Height, 1 + x * 2 + (k & 1), 1 + y * 2 + (k >> 1))) n++;
                        // auf Wegen steht nie eine Wand (auch im Shader: ROAD_FREE)
                        if (n >= 2 && road[(1 + y * 2) * Side + 1 + x * 2] > RoadFree) result.HasWalls = result.Wall[y * WallCells + x] = true;
                    }
            return result;
        }

        // Grenzen auch in WorldGround.gdshader (isWall)
        private static bool Steep(float[] h, int x, int y)
        {
            int i = y * Side + x;
            float tx = (h[i + 1] - h[i - 1]) / (2f * Step), ty = (h[i + Side] - h[i - Side]) / (2f * Step);
            return ty < -0.62f || ty > 1f || Mathf.Abs(tx) > 0.8f;
        }

        /// <summary>
        /// Felskuppen: Flächen über einer Rauschschwelle stehen 50 … 150 px höher als ihre Umgebung. „hard“ entscheidet,
        /// ob der Rand dort eine Wand oder ein Hang ist.
        /// </summary>
        private float Outcrop(Vector2 p, float b)
        {
            float amount = Smooth(70f, 210f, b);
            if (amount <= 0f) return 0f;
            float n = Noise(p.X / 620f, p.Y / 460f, 21) + 0.35f * Noise(p.X / 210f, p.Y / 170f, 22) + 0.10f * Noise(p.X / 62f, p.Y / 62f, 25);
            float hard = Smooth(-0.06f, 0.14f, Noise(p.X / 520f, p.Y / 520f, 23));
            float edge = Mathf.Lerp(0.62f, 0.035f, hard);
            float k = Smooth(0.13f, 0.13f + edge, n);
            return k <= 0f ? 0f : amount * k * (85f + 75f * Noise(p.X / 1500f, p.Y / 1500f, 24));
        }

        // ─── Felskessel der Schmiede ──────────────────────────────────────

        private const float CragTop = 260f, CragReach = 760f;

        /// <summary>Höhe des Kessels am Bodenpunkt q (relativ zur Mitte): Felsring, nach Süden offen.</summary>
        private float CragGround(Vector2 q, Vector2 c)
        {
            float r = new Vector2(q.X, q.Y * 1.15f).Length() + 34f * Noise((q.X + c.X) / 150f, (q.Y + c.Y) / 150f, 31);
            float ring = Smooth(215f, 233f, r) * (1f - Smooth(400f, 620f, r));
            if (ring <= 0f) return 0f;
            float open = Smooth(0.45f, 1.05f, Mathf.Abs(Mathf.AngleDifference(q.Angle(), Mathf.Pi * 0.5f)));   // Süden = π/2
            float jag = 0.86f + 0.14f * Noise((q.X + c.X) / 90f, (q.Y + c.Y) / 90f, 32);
            return CragTop * ring * open * jag;
        }

        /// <summary>Am Bildpunkt sichtbare Höhe des Kessels: von oben nach unten der erste Punkt, der im Fels liegt.</summary>
        private float CragAt(Vector2 s, Vector2 c)
        {
            Vector2 q = s - c;
            if (Mathf.Abs(q.X) > CragReach || q.Y > CragReach || q.Y < -CragReach - CragTop) return 0f;
            const float step = 8f;
            for (float t = CragTop; t > 0f; t -= step)
            {
                if (CragGround(q + new Vector2(0f, t), c) < t) continue;
                // Treffer zwischen t und t + step genau eingrenzen, sonst entstehen Treppenmuster
                float lo = t, hi = t + step;
                for (int i = 0; i < 5; i++)
                {
                    float m = 0.5f * (lo + hi);
                    if (CragGround(q + new Vector2(0f, m), c) >= m) lo = m; else hi = m;
                }
                return lo;
            }
            return 0f;
        }

        // ─── Abfragen ─────────────────────────────────────────────────────

        private Vector2I ChunkOf(Vector2 p) => new(Mathf.FloorToInt(p.X / _chunkPx), Mathf.FloorToInt(p.Y / _chunkPx));

        private float Read(TerrainChunk c, float[] data, Vector2 p, float empty)
        {
            if (c.Empty) return empty;
            Vector2 q = p - new Vector2(c.Chunk.X, c.Chunk.Y) * _chunkPx;
            return data[(1 + Mathf.Clamp((int)(q.Y / Step), 0, Inner - 1)) * Side + 1 + Mathf.Clamp((int)(q.X / Step), 0, Inner - 1)];
        }

        public float Height(Vector2 p)       { var c = Get(ChunkOf(p)); return Read(c, c.Height, p, 0f); }
        public float RoadDistance(Vector2 p) { var c = Get(ChunkOf(p)); return Read(c, c.Road, p, RoadReach); }

        /// <summary>Steht an diesem Fußpunkt eine Felswand?</summary>
        public bool IsWall(Vector2 p)
        {
            var c = Get(ChunkOf(p));
            if (!c.HasWalls) return false;
            Vector2 q = p - new Vector2(c.Chunk.X, c.Chunk.Y) * _chunkPx;
            return c.Wall[Mathf.Clamp((int)(q.Y / WallStep), 0, WallCells - 1) * WallCells + Mathf.Clamp((int)(q.X / WallStep), 0, WallCells - 1)];
        }

        /// <summary>Ist ein Umkreis frei von Felswänden?</summary>
        public bool IsOpen(Vector2 p, float radius)
        {
            for (float y = -radius; y <= radius; y += WallStep)
                for (float x = -radius; x <= radius; x += WallStep)
                    if (x * x + y * y <= radius * radius && IsWall(p + new Vector2(x, y))) return false;
            return true;
        }

        /// <summary>Nächster freier Fußpunkt (falls jemand in einer Felswand steht), sonst der Punkt selbst.</summary>
        public Vector2 NearestOpen(Vector2 p)
        {
            for (float r = 0f; r <= 900f; r += 32f)
            {
                int n = r == 0f ? 1 : Mathf.CeilToInt(r / 6f);
                for (int i = 0; i < n; i++)
                {
                    var q = p + Vector2.FromAngle(Mathf.Tau * i / n) * r;
                    if (IsOpen(q, 26f)) return q;
                }
            }
            return p;
        }

        /// <summary>Kollisionskörper der Felswände eines Chunks oder null. Positionen sind Weltkoordinaten.</summary>
        public StaticBody2D BuildBody(Vector2I chunk, uint layer, float lift)
        {
            var c = Get(chunk);
            if (!c.HasWalls) return null;
            var body = new StaticBody2D { Name = "Cliffs", CollisionLayer = layer, CollisionMask = 0 };
            Vector2 origin = new Vector2(chunk.X, chunk.Y) * _chunkPx;
            const int block = WaterMap.Block;
            for (int by = 0; by < WallCells; by += block)
                for (int bx = 0; bx < WallCells; bx += block)
                {
                    var bits = new Bitmap();
                    bits.Create(new Vector2I(block, block));
                    bool found = false;
                    for (int y = 0; y < block; y++)
                        for (int x = 0; x < block; x++)
                            if (c.Wall[(by + y) * WallCells + bx + x]) { bits.SetBit(x, y, true); found = true; }
                    if (found) WaterMap.AddRects(body, bits, origin + new Vector2(bx, by) * WallStep - new Vector2(0f, lift));
                }
            return body;
        }

        // ─── Lichtungen im Wald ───────────────────────────────────────────

        private const float GladeCell = 1050f;

        /// <summary>Kleine natürliche Lichtung im Wald? grow vergrößert (px) den Kreis, z. B. für Bäume am Rand.</summary>
        public bool InGlade(Vector2 p, float grow = 0f)
        {
            int cx = Mathf.FloorToInt(p.X / GladeCell), cy = Mathf.FloorToInt(p.Y / GladeCell);
            for (int y = cy - 1; y <= cy + 1; y++)
                for (int x = cx - 1; x <= cx + 1; x++)
                {
                    uint a = Mix(x, y, 41);
                    if ((a & 0xFF) > 200) continue;      // gut drei Viertel der Zellen
                    uint b = Mix(x, y, 42);
                    var c = new Vector2(x + 0.15f + 0.7f * ((b & 0xFFFF) / 65536f), y + 0.15f + 0.7f * ((b >> 16) / 65536f)) * GladeCell;
                    float r = Mathf.Lerp(130f, 260f, ((a >> 8) & 0xFF) / 255f) * (1f + 0.45f * Noise(p.X / 190f, p.Y / 190f, 43)) + grow;
                    var d = p - c; d.Y *= 1.25f;
                    if (d.LengthSquared() < r * r) return true;
                }
            return false;
        }

        // ─── Rauschen ─────────────────────────────────────────────────────

        public static float Smooth(float a, float b, float x)
        {
            x = Mathf.Clamp((x - a) / (b - a), 0f, 1f);
            return x * x * (3f - 2f * x);
        }

        private uint Mix(int x, int y, int salt)
        {
            unchecked
            {
                uint h = (uint)_seed ^ ((uint)salt * 0x9E3779B9u);
                h = (h ^ (uint)x) * 2654435761u; h ^= h >> 15;
                h = (h ^ (uint)y) * 2246822519u; h ^= h >> 13;
                h *= 3266489917u;
                return h ^ (h >> 16);
            }
        }

        private float Grad(int x, int y, int salt, float dx, float dy)
        {
            uint h = Mix(x, y, salt);
            float a = (h & 0xFFFF) / 32768f - 1f, b = (h >> 16) / 32768f - 1f;
            return a * dx + b * dy;
        }

        /// <summary>Gradientenrauschen, etwa −0,9 … 0,9. Reines C#, damit die Chunks parallel gerechnet werden können.</summary>
        public float Noise(float x, float y, int salt)
        {
            int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y);
            float fx = x - ix, fy = y - iy;
            float u = fx * fx * fx * (fx * (fx * 6f - 15f) + 10f), v = fy * fy * fy * (fy * (fy * 6f - 15f) + 10f);
            float a = Grad(ix, iy, salt, fx, fy), b = Grad(ix + 1, iy, salt, fx - 1f, fy);
            float c = Grad(ix, iy + 1, salt, fx, fy - 1f), d = Grad(ix + 1, iy + 1, salt, fx - 1f, fy - 1f);
            float top = a + (b - a) * u, bottom = c + (d - c) * u;
            return 1.5f * (top + (bottom - top) * v);
        }

        private static float SegmentDistance2(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a, ap = p - a;
            float t = Mathf.Clamp(ap.Dot(ab) / Mathf.Max(1f, ab.LengthSquared()), 0f, 1f);
            return (ap - ab * t).LengthSquared();
        }
    }
}
