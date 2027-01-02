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
        public bool  HasWalls;
        // Height, Road und Rock gelten je Bildpunkt (projiziert), Ground, GroundRoad und GroundRock je Bodenpunkt
        public float[] Height;    // sichtbare Höhe je Texel (Side × Side, mit 1 Texel Rand)
        public float[] Road;      // Abstand zum nächsten Weg (px, höchstens TerrainMap.RoadReach)
        public float[] Rock;      // 0 … 1: Felskuppe, zusätzlich + 2 an Felswänden
        public bool[]  Wall;      // Felswand je Kollisionszelle (16 px, am Boden)
        public float[] Ground;
        public float[] GroundRoad;
        public float[] GroundRock;      // im Tunnel: 10 + Gangboden / 256 (Shaders/Lift.gdshaderinc, floorH)
        public float[] Floor;           // Gangboden im Tunnel (sonst NaN), null = kein Tunnel im Chunk
    }

    /// <summary>
    /// Gelände der Spielwelt (Docs/Gelaende.md, Docs/Gelaende_Zielbild.md). Die Höhe gilt am Boden und wird je Spalte
    /// schräg von oben projiziert (Bildpunkt s = p − (0, h)): Südhänge werden gestreckt, Nordhänge gestaucht, was hinter
    /// einem Kamm liegt, ist verdeckt. Der Shader liest Biom und Wasser bei s + (0, Höhe), Figuren werden um die Bodenhöhe
    /// nach oben versetzt gezeichnet (Elevation).
    ///
    ///   1. Grundform – Höhe der Flussgebiete (Generation.BasinMap), weich zwischen den Gitterpunkten, dazu die scharfe Form
    ///                  von Massiven und Kuppen (BasinWorld.CoreShape, HillShape).
    ///   2. Relief    – Felskuppen (<see cref="Outcrop"/>) und leichte Unebenheit; um Wege und Orte laufen sie aus (Calm).
    ///   3. Orte      – Dörfer auf Terrassen, Felskessel der Schmieden, Einschnitte vor Tunneln.
    ///   4. Wände     – gesperrt ist, was am Boden steiler als <see cref="Walkable"/> ist, und jedes Massiv; auf Wegen nie.
    ///
    /// Alles folgt aus dem Seed und hängt nicht davon ab, in welcher Reihenfolge Chunks entstehen.
    /// </summary>
    public sealed class TerrainMap
    {
        public const int   Step  = 8;             // px je Texel
        public const int   Inner = 128;           // Texel je Chunk
        public const int   Side  = Inner + 2;     // mit Rand (weiche Filterung über die Chunkgrenze)
        public const int   WallStep  = 16;        // px je Kollisionszelle
        public const int   WallCells = 64;
        public const float RoadReach  = 256f;
        public const float RoadFree   = 76f;      // so nah am Weg gilt kein Hang als Wand

        // Höhenstufen (auch in Shaders/WorldGround.gdshader)
        public const float TreeLine  = 150f;      // darunter Bergwald
        public const float ShrubLine = 250f;      // bis hier Sträucher, darüber Geröll und Fels

        public const int South = 164;             // Texel Vorlauf nach Süden: so hoch kann Boden ins Bild ragen (gut BasinWorld.CoreTop)
        public const float Walkable = 0.9f;       // steilste begehbare Bodensteigung
        private const int   Lattice = 4;          // Kacheln je Gitterpunkt der Grundform

        private readonly MapGenerator _map;
        private readonly float _chunkPx, _latticePx;
        private readonly int _seed;
        private readonly Dictionary<Vector2I, Vector3> _soft = new();
        private readonly Dictionary<Vector2I, TerrainChunk> _chunks = new();

        /// <summary>Die Welt aus Flussgebieten: Dort steht die Höhe fest, das Biom folgt ihr.</summary>
        private readonly Generation.BasinMap _basins;

        public RoadMap Roads { get; }

        public TerrainMap(MapGenerator map)
        {
            _map = map;
            _seed = map.Seed;
            _basins = map.Basins;
            _chunkPx = map.ChunkSize * map.TileSizePx;
            _latticePx = Lattice * map.TileSizePx;
            Roads = new RoadMap(map, this);
            Tunnels = new TunnelMap(_basins);
        }

        /// <summary>Tunnel durch Massive.</summary>
        public TunnelMap Tunnels { get; }

        // ─── Grundform ────────────────────────────────────────────────────

        private static float[] MakeBell(int r, float sigma)
        {
            var w = new float[2 * r + 1];
            float sum = 0f;
            for (int i = -r; i <= r; i++) sum += w[i + r] = Mathf.Exp(-i * i / (2f * sigma * sigma));
            for (int i = 0; i < w.Length; i++) w[i] /= sum;
            return w;
        }

        private static readonly float[] SoftBell = MakeBell(2, 1f);

        /// <summary>Anteil von Wiese und Wald (x), Wüste (y) und Hochebene (z) um einen Gitterpunkt.</summary>
        private Vector3 Soft(int x, int y)
        {
            var key = new Vector2I(x, y);
            if (_soft.TryGetValue(key, out var v)) return v;
            for (int j = -2; j <= 2; j++)
                for (int i = -2; i <= 2; i++)
                {
                    float w = SoftBell[i + 2] * SoftBell[j + 2];
                    var b = _basins.CellBiome(x + i, y + j);
                    if (b is BiomeType.Meadow or BiomeType.Forest) v.X += w;
                    else if (b is BiomeType.Desert) v.Y += w;
                    else if (b is BiomeType.Highland or BiomeType.IceWaste or BiomeType.AshPlain) v.Z += w;
                }
            if (_soft.Count > 200_000) _soft.Clear();
            return _soft[key] = v;
        }

        /// <summary>Höhe der Grundform an einem Gitterpunkt.</summary>
        private float Mass(int x, int y) => _basins.Height(x, y);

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
            return m;
        }

        // ─── Chunks ───────────────────────────────────────────────────────

        private const float CalmFade = 200f;      // so weit laufen Felskuppen neben einer Ruhezone aus

        /// <summary>Kreise ohne Felskuppen (x, y, Radius): Dörfer, Horte, Verstecke, Türme, Schmieden.</summary>
        private void Calm(Rect2 area, List<Vector2> forges, List<Vector3> into)
        {
            var world = GameWorld.Instance;
            world.VillageSystem?.CollectSites(area, into);
            for (int i = 0; i < into.Count; i++) into[i] += new Vector3(0f, 0f, 90f);
            world.Legendary?.CollectSites(area, into);
            world.Pois?.CollectSites(area, into);
            foreach (var f in forges) into.Add(new Vector3(f.X, f.Y, 640f));
            foreach (var c in CrossingsNear(area)) into.Add(new Vector3(c.Mid.X, c.Mid.Y, c.A.DistanceTo(c.B) * 0.5f + 160f));
        }

        /// <summary>Brücken der Wege und Übergänge über Lava, deren Mitte in diesem Bereich liegt .</summary>
        public List<CrossingPlan> CrossingsNear(Rect2 area)
        {
            var list = new List<CrossingPlan>();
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

        private static float RoadDistanceTo(Vector2 p, List<(Vector2 A, Vector2 B)> segs)
        {
            float rd = RoadReach * RoadReach;
            foreach (var s in segs)
            {
                float d2 = SegmentDistance2(p, s.A, s.B);
                if (d2 < rd) rd = d2;
            }
            return Mathf.Sqrt(rd);
        }

        /// <summary>1 = frei, 0 = auf einem Weg oder in einer Ruhezone (Dörfer, Orte): dort laufen Felsen und Kanten aus.</summary>
        private static float Quiet(Vector2 p, float rd, List<Vector3> calm)
        {
            float quiet = Smooth(70f, 210f, rd);
            foreach (var c in calm)
            {
                float d = new Vector2(c.X - p.X, c.Y - p.Y).Length();
                if (d < c.Z + CalmFade) quiet = Mathf.Min(quiet, Smooth(c.Z, c.Z + CalmFade, d));
            }
            return quiet;
        }

        // ─── Dörfer auf Terrassen ─────────────────────────────────────────

        private sealed class VillageTerrace
        {
            public Vector2 Center;
            public float R, PlazaR, PlazaH;
            public readonly List<(Rect2 Rect, float H)> Pads = new();
        }

        private const float PadMargin = 22f, RampSlope = 0.5f;

        /// <summary>
        /// Dörfer im Bereich (Docs/Gelaende_Zielbild.md): Das Dorf folgt der weichen Grundform (ohne Unebenheit und
        /// Felskuppen), eingeebnet wird nur im Kleinen – eine Terrasse je Haus und für den Platz, mit einer Böschung, die
        /// nie steiler als <see cref="RampSlope"/> ist. Höhen der Terrassen aus der Grundform (BaseHeight), in jedem Chunk gleich.
        /// </summary>
        private List<VillageTerrace> Terraces(Rect2 area)
        {
            var list = new List<VillageTerrace>();
            var vm = GameWorld.Instance?.VillageSystem;
            if (vm == null) return list;
            var found = new List<(Villages.VillageSite Site, Villages.VillageLayout Layout)>();
            vm.CollectLayouts(area.Grow(1000f), found);
            foreach (var (s, l) in found)
            {
                var v = new VillageTerrace { Center = s.Position, R = s.Radius, PlazaR = l.PlazaRadius + 30f, PlazaH = BaseHeight(s.Position) };
                foreach (var h in l.Houses)
                {
                    var r = new Rect2(h.Foot.Position + s.Position, h.Foot.Size).Grow(PadMargin);
                    v.Pads.Add((r, BaseHeight(r.GetCenter())));
                }
                list.Add(v);
            }
            return list;
        }

        /// <summary>Bodenhöhe im Dorf (b = weiche Grundform an p). false = außerhalb jedes Dorfes.</summary>
        private static bool Terrace(Vector2 p, float t, float b, List<VillageTerrace> villages, out float result)
        {
            result = t;
            foreach (var v in villages)
            {
                float d = p.DistanceTo(v.Center);
                if (d > v.R + 220f) continue;
                float h = Mathf.Lerp(t, b, 1f - Smooth(v.R + 40f, v.R + 220f, d));
                // Platz und Häuser: die nächstgelegene Terrasse gewinnt
                float best = Pad(d - v.PlazaR, v.PlazaH, b), padH = v.PlazaH;
                foreach (var (r, ph) in v.Pads)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(r.Position.X - p.X, p.X - r.End.X));
                    float dy = Mathf.Max(0f, Mathf.Max(r.Position.Y - p.Y, p.Y - r.End.Y));
                    float m = Pad(Mathf.Sqrt(dx * dx + dy * dy), ph, b);
                    if (m > best) { best = m; padH = ph; }
                }
                result = Mathf.Lerp(h, padH, best);
                return d < v.R + 140f;
            }
            return false;
        }

        /// <summary>Liegt p im Gang eines Tunnels? floor = Höhe des Gangbodens dort.</summary>
        private static bool InTunnel(Vector2 p, List<TunnelMap.Tunnel> tunnels, out float floor)
        {
            floor = float.NaN;
            foreach (var t in tunnels)
            {
                Vector2 ab = t.B - t.A;
                float u = Mathf.Clamp((p - t.A).Dot(ab) / Mathf.Max(1f, ab.LengthSquared()), 0f, 1f);
                if ((t.A + ab * u).DistanceSquaredTo(p) > TunnelMap.HalfWidth * TunnelMap.HalfWidth) continue;
                floor = t.FloorAt(u);
                return true;
            }
            return false;
        }

        // Anteil einer Terrasse im Abstand dist von ihrer Kante: Die Böschung ist so breit, dass sie begehbar bleibt
        private static float Pad(float dist, float padH, float b)
        {
            if (dist <= 0f) return 1f;
            float w = Mathf.Clamp(Mathf.Abs(padH - b) / RampSlope, 32f, 160f);
            return 1f - Smooth(0f, w, dist);
        }

        // ─── Boden, Projektion, Wände aus der Bodensteigung ───────────────

        public const float CoreSolid = 150f;      // so hoch muss ein Massiv über dem Gelände darunter aufragen, um zu sperren

        /// <summary>
        /// Chunk berechnen. Erst die Bodenhöhe je Texel: Grundform aus den Flussgebieten (weich zwischen den Zellen),
        /// dazu die Form von Massiven und Kuppen zwischen den Zellen (BasinWorld.CoreShape, HillShape: scharfe Kanten, Spitzen),
        /// Felskuppen und leichte Unebenheit. Dann wird jede Spalte projiziert (<see cref="Project"/>). Gesperrt ist, was am
        /// Boden steiler als <see cref="Walkable"/> ist, und jedes Massiv. Auf Wegen steht nie eine Wand.
        /// </summary>
        private TerrainChunk Compute(Vector2I chunk)
        {
            Vector2 origin = new Vector2(chunk.X, chunk.Y) * _chunkPx;
            var result = new TerrainChunk { Chunk = chunk };
            int rows = Side + South;
            var area = new Rect2(origin - new Vector2(Step, Step), new Vector2(Side * Step, rows * Step));
            var world = _basins.World;

            int lx0 = Mathf.FloorToInt(area.Position.X / _latticePx) - 1, ly0 = Mathf.FloorToInt(area.Position.Y / _latticePx) - 1;
            int lw = Mathf.FloorToInt(area.End.X / _latticePx) + 3 - lx0, lh = Mathf.FloorToInt(area.End.Y / _latticePx) + 3 - ly0;
            var mass = new float[lw * lh]; var soft = new Vector3[lw * lh];
            var coreGain = new float[lw * lh]; var hillGain = new float[lw * lh];
            var coreAt = new float[lw * lh]; var hillAt = new float[lw * lh];
            bool anyCore = false, anyHill = false;
            for (int y = 0; y < lh; y++)
                for (int x = 0; x < lw; x++)
                {
                    int i = y * lw + x;
                    mass[i] = Mass(lx0 + x, ly0 + y);
                    soft[i] = Soft(lx0 + x, ly0 + y);
                    var g = _basins.Gains(lx0 + x, ly0 + y);
                    coreGain[i] = g.X; hillGain[i] = g.Y;
                    anyCore |= g.X > 0f; anyHill |= g.Y > 0f;
                    if (g.X > 0f) coreAt[i] = world.CoreShape(lx0 + x, ly0 + y);
                    if (g.Y > 0f) hillAt[i] = world.HillShape(lx0 + x, ly0 + y);
                }
            // Nachbarn ohne Anteil brauchen den Wert trotzdem, damit der Übergang stimmt
            if (anyCore || anyHill)
                for (int i = 0; i < lw * lh; i++)
                {
                    int x = lx0 + i % lw, y = ly0 + i / lw;
                    if (anyCore && coreGain[i] == 0f) coreAt[i] = world.CoreShape(x, y);
                    if (anyHill && hillGain[i] == 0f) hillAt[i] = world.HillShape(x, y);
                }

            var crags = new List<Vector2>();
            GameWorld.Instance.Forges?.CollectSites(area.Grow(CragReach), crags);
            var segs = Roads.SegmentsNear(area.Grow(RoadReach));
            var calm = new List<Vector3>();
            Calm(area.Grow(1100f), crags, calm);
            var villages = Terraces(area);
            var tunnels = Tunnels.Near(area);
            float[] floor = null;
            if (tunnels.Count > 0) { floor = new float[Side * rows]; Array.Fill(floor, float.NaN); }

            var g0 = new float[Side * rows];
            var road = new float[Side * rows];
            var rock = new float[Side * rows];
            var solid = new bool[Side * rows];
            var flat = new bool[Side * rows];   // im Dorf: nie Felswand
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
                    float rd = RoadDistanceTo(p, segs);
                    int inner = row * Side + col;
                    road[inner] = rd;

                    float gx = px / _latticePx; int ix = Mathf.FloorToInt(gx);
                    Spline(gx - ix, wx);
                    float b = 0f, cg = 0f, hg = 0f, cs = 0f, hs = 0f;
                    Vector3 land = Vector3.Zero;
                    for (int j = 0; j < 4; j++)
                        for (int i = 0; i < 4; i++)
                        {
                            float w = wx[i] * wy[j];
                            int at = (iy + j - 1 - ly0) * lw + ix + i - 1 - lx0;
                            b += w * mass[at]; land += w * soft[at];
                            cg += w * coreGain[at]; hg += w * hillGain[at];
                            cs += w * coreAt[at]; hs += w * hillAt[at];
                        }
                    float quiet = Quiet(p, rd, calm);
                    // Massiv und Kuppe zwischen den Zellen: nur, was über die weiche Grundform hinausgeht
                    float core = cg > 1e-3f ? cg * world.CoreShape(gx, gy) : 0f;
                    float detail = (cg > 1e-3f ? core - cg * cs : 0f) + (hg > 1e-3f ? hg * (world.HillShape(gx, gy) - hs) : 0f);
                    float outcrop = Outcrop(p, b - 70f) * quiet * (1f - 0.85f * Smooth(0.35f, 0.8f, land.Z)) * (1f - Smooth(40f, 160f, core));
                    float rough = Smooth(90f, 210f, b);
                    float t = b + detail * Mathf.Lerp(0.25f, 1f, quiet) + rough * (Noise(px / 1300f, py / 1300f, 11) * 40f + Noise(px / 230f, py / 230f, 12) * 6f * quiet) + outcrop;
                    foreach (var c in crags) t = Mathf.Max(t, b + CragGround(p - c, c));
                    if (villages.Count > 0 && Terrace(p, t, b, villages, out float tt)) { t = tt; flat[inner] = true; outcrop = 0f; }
                    float fl = float.NaN;
                    if (floor != null && InTunnel(p, tunnels, out fl))
                    {
                        if (t - fl < TunnelMap.PortalHeight) t = fl;   // Einschnitt vor der Öffnung
                        floor[inner] = fl; flat[inner] = true;
                    }
                    g0[inner] = Mathf.Max(0f, t);
                    solid[inner] = core > CoreSolid && rd > RoadFree && float.IsNaN(fl);
                    rock[inner] = float.IsNaN(fl) ? Mathf.Clamp(Mathf.Max(outcrop / 60f, Smooth(60f, 200f, core)), 0f, 1f) : 10f + fl / 256f;
                }
            });

            // Felswand: zu steil zum Gehen (Steigung am Boden) oder Massiv
            var cliff = new bool[Side * rows];
            for (int row = 1; row < rows - 1; row++)
                for (int col = 1; col < Side - 1; col++)
                {
                    int i = row * Side + col;
                    float sx = (g0[i + 1] - g0[i - 1]) / (2f * Step), sy = (g0[i + Side] - g0[i - Side]) / (2f * Step);
                    cliff[i] = !flat[i] && (solid[i] || (sx * sx + sy * sy > Walkable * Walkable && road[i] > RoadFree));
                    if (cliff[i]) rock[i] += 2f;
                }

            result.Ground = new float[Side * Side];
            result.GroundRoad = new float[Side * Side];
            Array.Copy(g0, result.Ground, Side * Side);
            Array.Copy(road, result.GroundRoad, Side * Side);
            result.GroundRock = new float[Side * Side];
            Array.Copy(rock, result.GroundRock, Side * Side);
            if (floor != null) { result.Floor = new float[Side * Side]; Array.Copy(floor, result.Floor, Side * Side); }
            result.Height = new float[Side * Side];
            result.Road = new float[Side * Side];
            result.Rock = new float[Side * Side];
            Project(g0, road, rock, rows, result);

            result.Wall = new bool[WallCells * WallCells];
            for (int y = 0; y < WallCells; y++)
                for (int x = 0; x < WallCells; x++)
                {
                    int n = 0;
                    for (int k = 0; k < 4; k++)
                        if (cliff[(1 + y * 2 + (k >> 1)) * Side + 1 + x * 2 + (k & 1)]) n++;
                    if (n >= 2) result.HasWalls = result.Wall[y * WallCells + x] = true;
                }
            return result;
        }

        /// <summary>
        /// Sichttest: Bodenraster (Zeile 0 = oberste Bildzeile des Chunks, darunter Vorlauf nach Süden) je Spalte schräg von
        /// oben projizieren. Von Nord nach Süd: Jeder Bodenpunkt landet bei y − h; zwischen zwei Nachbarn wird aufgefüllt
        /// (gestreckter Hang, senkrechte Wand). Südliche Punkte überschreiben nördliche – was hinter einem Kamm liegt, fällt weg.
        /// </summary>
        private static void Project(float[] h, float[] road, float[] rock, int rows, TerrainChunk result)
        {
            var H = result.Height; var R = result.Road; var K = result.Rock;
            var set = new bool[Side * Side];
            for (int col = 0; col < Side; col++)
            {
                float pSy = 0f, pH = 0f, pR = 0f, pK = 0f;
                for (int row = 0; row < rows; row++)
                {
                    int i = row * Side + col;
                    float sy = row - h[i] / Step;   // Bildzeile in Texeln (Zeilenmitte = ganze Zahl)
                    if (row > 0)
                    {
                        float lo = Mathf.Min(pSy, sy), hi = Mathf.Max(pSy, sy);
                        int j0 = Math.Max(0, Mathf.CeilToInt(lo)), j1 = Math.Min(Side - 1, Mathf.FloorToInt(hi));
                        for (int j = j0; j <= j1; j++)
                        {
                            float t = hi - lo < 1e-4f ? 1f : (j - pSy) / (sy - pSy);
                            int o = j * Side + col;
                            H[o] = Mathf.Lerp(pH, h[i], t); R[o] = Mathf.Lerp(pR, road[i], t); K[o] = Mathf.Lerp(pK, rock[i], t);
                            set[o] = true;
                        }
                    }
                    pSy = sy; pH = h[i]; pR = road[i]; pK = rock[i];
                }
                // Lücken (zu wenig Vorlauf) mit der Zeile darüber füllen
                for (int j = 1; j < Side; j++)
                {
                    int o = j * Side + col;
                    if (!set[o] && set[o - Side]) { H[o] = H[o - Side]; R[o] = R[o - Side]; K[o] = K[o - Side]; set[o] = true; }
                }
            }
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

        // ─── Abfragen ─────────────────────────────────────────────────────

        private Vector2I ChunkOf(Vector2 p) => new(Mathf.FloorToInt(p.X / _chunkPx), Mathf.FloorToInt(p.Y / _chunkPx));

        private float Read(TerrainChunk c, float[] data, Vector2 p)
        {
            Vector2 q = p - new Vector2(c.Chunk.X, c.Chunk.Y) * _chunkPx;
            return data[(1 + Mathf.Clamp((int)(q.Y / Step), 0, Inner - 1)) * Side + 1 + Mathf.Clamp((int)(q.X / Step), 0, Inner - 1)];
        }

        /// <summary>Bodenhöhe am Fußpunkt.</summary>
        public float Height(Vector2 p)
        {
            var c = Get(ChunkOf(p));
            if (c.Floor != null) { float f = Read(c, c.Floor, p); if (!float.IsNaN(f)) return f; }   // im Tunnel: Gangboden
            return Read(c, c.Ground, p);
        }
        public float RoadDistance(Vector2 p) { var c = Get(ChunkOf(p)); return Read(c, c.GroundRoad, p); }

        /// <summary>Bodenhöhe weich zwischen den Texeln (wie der Shader sie liest): Kamera und Anheben ohne Ruckeln.</summary>
        public float HeightSmooth(Vector2 p)
        {
            Vector2 q = p / Step - new Vector2(0.5f, 0.5f);
            int x = Mathf.FloorToInt(q.X), y = Mathf.FloorToInt(q.Y);
            float fx = q.X - x, fy = q.Y - y;
            float At(int ix, int iy) => Height(new Vector2((ix + 0.5f) * Step, (iy + 0.5f) * Step));
            return Mathf.Lerp(Mathf.Lerp(At(x, y), At(x + 1, y), fx), Mathf.Lerp(At(x, y + 1), At(x + 1, y + 1), fx), fy);
        }

        /// <summary>Höhe des Bodens, den man am Bildpunkt s sieht (verschieden von <see cref="Height"/>).</summary>
        public float VisibleHeight(Vector2 s) { var c = Get(ChunkOf(s)); return Read(c, c.Height, s); }

        /// <summary>
        /// Bildpunkt → Bodenpunkt (Maus zielen, Klicks): Der sichtbare Boden bei s liegt um seine Höhe weiter südlich.
        /// </summary>
        public Vector2 GroundAt(Vector2 s) => s + new Vector2(0f, VisibleHeight(s));

        /// <summary>Bodenpunkt → Bildpunkt (wo etwas am Boden gezeichnet wird).</summary>
        public Vector2 ScreenAt(Vector2 g) => g - new Vector2(0f, Height(g));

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
