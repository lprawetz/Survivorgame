using Godot;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace SurvivorGame.Generation
{
    /// <summary>
    /// Ein Flussgebiet: Wasserlauf, Täler, Senken und Biome aller Zellen einer <see cref="BasinWorld"/>-Region.
    /// Hängt nur vom Seed und der Gebietsnummer ab, nie von Nachbargebieten oder der Reihenfolge.
    ///
    ///   1. Fluten – vom Meer aus wird immer die niedrigste erreichbare Zelle genommen. So kennt jede Zelle den Nachbarn,
    ///               in den ihr Wasser läuft, und jede Senke ihren Überlauf.
    ///   2. Senken – jede wird als Ganzes entschieden: See, Sumpf, üppiger Bewuchs oder nichts.
    ///   3. Läufe  – Niederschlag aufsummiert: ab StreamFlow Wasserlauf, wo zwei Läufe zusammenkommen Fluss.
    ///   4. Täler  – das Wasser gräbt sich ein, sein Bett steigt flussabwärts nie an.
    ///   5. Biome  – aus Höhe, Wasser und Klima; zu kleine Flecken gehen im Nachbarn auf.
    ///   6. Lava   – läuft aus Vulkangipfeln bergab, kühlt dabei ab und erstarrt.
    ///   7. Übergänge – seichte Stellen im Fluss und tragende Kruste auf der Lava, sodass kein Stück Land eingeschlossen ist.
    /// </summary>
    public sealed class Basin
    {
        public const float StreamFlow = 170f;
        public const int   MinPatch   = 30;       // Zellen (480 Kacheln)

        public readonly Vector2I Id;
        public Vector2I Origin;                   // Zelle links oben
        public int W, H, Count;
        public bool[]      Mine;
        public float[]     Height;                // sichtbarer Boden, bei Wasser der Spiegel
        public byte[]      Biome;                 // BiomeType
        public WaterKind[] Water;
        public LavaKind[]  Lava;
        public byte[]      Down;                  // Nachbar 0 … 7, 255 = Ziel
        public byte[]      Wide;                  // Wassermenge der Läufe: 32 · log2(Menge / StreamFlow); Lava: 1 = großer Strom
        public float[]     CoreGain, HillGain;    // Anteil von Massiv und Kuppe (BasinWorld.CoreShape, HillShape)
        public bool[]      Open;                  // Fluss: seichte Stelle, glühende Lava: Trittsteine oder Steinbrücke (BasinMap.Crossings) – hier kommt man hinüber
        public byte[]      Links;                 // Lava: Bit k = Strom führt weiter zu Nachbar k

        public long Bytes => (long)Mine.Length * (1 + 4 + 1 + 1 + 1 + 1 + 1 + 1 + 1);
        public readonly List<Vector2I> Oases = new(), Vents = new();   // Zellen, für Prüfung und spätere Orte
        public int Orphans;                       // Zellen ohne Verbindung zum Hauptmeer (eigener kleiner Abfluss)

        private static readonly int[] DX = { 1, 0, -1, 0, 1, -1, -1, 1 }, DY = { 0, 1, 0, -1, 1, 1, -1, -1 };

        public bool Has(int x, int y, out int i)
        {
            x -= Origin.X; y -= Origin.Y; i = y * W + x;
            return x >= 0 && y >= 0 && x < W && y < H && Mine[i];
        }

        /// <summary>threads ändert nur die Rechenzeit, nie das Ergebnis.</summary>
        public Basin(BasinWorld world, Vector2I id, int threads = 4)
        {
            Id = id;
            var samples = Collect(world, threads);
            Flood(world, samples, out var order, out var parent, out var level, out var rough);
            var pool = Hollows(world, samples, order, parent, level, rough, out var floor);
            Streams(samples, order, parent, level, floor, pool);
            Classify(world, samples, pool);
            Clean();
            Erupt(world, samples);
            Crossings(world);
        }

        // ─── Zellen des Gebiets ───────────────────────────────────────────

        private BasinWorld.Sample[] Collect(BasinWorld world, int threads)
        {
            // Grobe Suche nach dem Umriss, dann alles genau
            const int reach = (int)(BasinWorld.Spacing * 1.65f), step = 4, margin = 14;
            var mid = world.Site(Id);
            int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
            for (int y = (int)mid.Y - reach; y <= (int)mid.Y + reach; y += step)
                for (int x = (int)mid.X - reach; x <= (int)mid.X + reach; x += step)
                    if (world.OwnerAt(x, y, out _, out _) == Id)
                    { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
            Origin = new Vector2I(x0 - margin, y0 - margin);
            W = x1 - x0 + 2 * margin + 1; H = y1 - y0 + 2 * margin + 1;

            var s = new BasinWorld.Sample[W * H];
            Mine = new bool[W * H]; Height = new float[W * H];
            Biome = new byte[W * H]; Water = new WaterKind[W * H]; Down = new byte[W * H]; Lava = new LavaKind[W * H];
            Wide = new byte[W * H]; Links = new byte[W * H]; Open = new bool[W * H];
            CoreGain = new float[W * H]; HillGain = new float[W * H];
            int count = 0;
            Parallel.For(1, H - 1, new ParallelOptions { MaxDegreeOfParallelism = threads }, y =>
            {
                int row = 0;
                for (int x = 1; x < W - 1; x++)
                {
                    int i = y * W + x;
                    if (world.OwnerAt(Origin.X + x, Origin.Y + y, out float near, out float edge) != Id) continue;
                    s[i] = world.At(Origin.X + x, Origin.Y + y, Id, near, edge);
                    Mine[i] = true; row++;
                    Height[i] = s[i].Height;
                    CoreGain[i] = s[i].CoreGain; HillGain[i] = s[i].HillGain;
                    if (s[i].Sea) Water[i] = WaterKind.Sea;
                }
                Interlocked.Add(ref count, row);
            });
            Count = count;
            return s;
        }

        // ─── 1. Fluten ────────────────────────────────────────────────────

        private void Flood(BasinWorld world, BasinWorld.Sample[] s, out List<int> order, out int[] parent, out float[] level, out float[] rough)
        {
            // Kleine Unebenheiten lenken das Wasser ab, sonst liefe es auf sanften Hängen schnurgerade
            rough = new float[W * H];
            for (int i = 0; i < W * H; i++)
                if (Mine[i] && Water[i] != WaterKind.Sea)
                {
                    int x = Origin.X + i % W, y = Origin.Y + i / W;
                    rough[i] = Height[i] + 7f * world.Noise(x / 6.3f, y / 6.3f, 41) + 3f * ((world.Mix(x, y, 42) & 0xFF) / 255f)
                             + 700f * (1f - BasinWorld.Smooth(1f, 15f, s[i].Edge));     // weg von der Wasserscheide
                }
            order = new List<int>(Count);
            parent = new int[W * H]; level = new float[W * H];
            var seen = new bool[W * H];
            var heap = new PriorityQueue<int, (float, float)>();
            Array.Fill(Down, (byte)255);
            for (int i = 0; i < W * H; i++)
            {
                parent[i] = -1;
                if (Water[i] == WaterKind.Sea) { seen[i] = true; level[i] = 0f; heap.Enqueue(i, (0f, i)); }
            }
            while (true)
            {
                while (heap.TryDequeue(out int i, out _))
                {
                    order.Add(i);
                    for (int k = 0; k < 8; k++)
                    {
                        int n = i + DY[k] * W + DX[k];
                        if (!Mine[n] || seen[n]) continue;
                        seen[n] = true; parent[n] = i; Down[n] = (byte)((k + 2) % 4 + (k & 4));
                        level[n] = MathF.Max(rough[n], level[i]);
                        heap.Enqueue(n, (level[n], rough[n]));            // in Senken zuerst dem Talgrund folgen
                    }
                }
                // Abgeschnittene Reste (vom verbogenen Umriss): eigener Abfluss an der tiefsten Stelle
                int low = -1;
                if (order.Count < Count)
                    for (int i = 0; i < W * H; i++)
                        if (Mine[i] && !seen[i] && (low < 0 || rough[i] < rough[low])) low = i;
                if (low < 0) break;
                Orphans++;
                seen[low] = true; level[low] = rough[low]; heap.Enqueue(low, (level[low], rough[low]));
            }
        }

        // ─── 2. Senken ────────────────────────────────────────────────────

        private enum Pool : byte { None, Lake, Swamp, Lush, Oasis }

        /// <summary>
        /// Senken vom Meer her der Reihe nach. floor = tiefster erlaubter Wasserstand (Spiegel des nächsten Gewässers
        /// flussabwärts), level wird bei Seen zum Seespiegel. Tiefe Bergsenken laufen nicht bis zum Rand voll: Das Wasser
        /// hat sich schon einen Ausgang gegraben, übrig bleibt ein kleinerer See am Talgrund. An die Wasserscheide reicht nie einer.
        /// </summary>
        private Pool[] Hollows(BasinWorld world, BasinWorld.Sample[] s, List<int> order, int[] parent, float[] level, float[] rough, out float[] floor)
        {
            const float ripple = 3.5f;                                    // so tiefe Unebenheiten zählen nicht als Senke
            var pool = new Pool[W * H];
            floor = new float[W * H];
            var seen = new bool[W * H]; var part = new bool[W * H]; var wet = new bool[W * H];
            var cells = new List<int>(); var lake = new List<int>();
            // Tiefster Boden im Einzugsgebiet jeder Zelle: Kein See steht höher als das Gelände, aus dem sein Wasser kommt
            var above = (float[])Height.Clone();
            for (int q = order.Count - 1; q >= 0; q--)
                if (parent[order[q]] >= 0) above[parent[order[q]]] = MathF.Min(above[parent[order[q]]], above[order[q]]);
            foreach (int start in order)
            {
                if (Water[start] == WaterKind.Sea) continue;
                float below = parent[start] < 0 ? Height[start] : floor[parent[start]];
                floor[start] = pool[start] is Pool.Lake or Pool.Oasis ? level[start] : below;
                if (seen[start] || level[start] - rough[start] < ripple) continue;

                cells.Clear(); cells.Add(start); seen[start] = true;
                float rain = 0f, ground = 0f, heat = 0f, bottom = float.MaxValue, rim = float.MaxValue, full = float.MaxValue;
                for (int q = 0; q < cells.Count; q++)
                {
                    int i = cells[q];
                    part[i] = true; bottom = MathF.Min(bottom, Height[i]); full = MathF.Min(full, level[i]);
                    if (s[i].Edge < 7f) rim = MathF.Min(rim, Height[i]);
                    rain += s[i].Rain; ground += Height[i]; heat += s[i].Heat;
                    for (int k = 0; k < 4; k++)
                    {
                        int n = i + DY[k] * W + DX[k];
                        if (Mine[n] && !seen[n] && level[n] - rough[n] >= ripple) { seen[n] = true; cells.Add(n); }
                    }
                }
                foreach (int i in cells)
                    for (int k = 0; k < 8; k++)
                    {
                        int n = i + DY[k] * W + DX[k];
                        if (Mine[n] && parent[n] == i && !part[n]) rim = MathF.Min(rim, above[n] + 2f);
                    }
                rain /= cells.Count; ground /= cells.Count; heat /= cells.Count;
                if (cells.Count >= 14 && rain >= 0.2f)
                {
                    float deep = full - bottom;
                    bool high = ground > BasinWorld.TreeLine;
                    if (deep > 17f - 9f * rain && cells.Count >= 20)
                    {
                        float mirror = MathF.Min(full, bottom + (high ? 16f + 22f * rain : 34f));
                        mirror = MathF.Min(mirror, rim - 2f);
                        if (mirror > below)
                            foreach (int seed in cells)
                            {
                                // Pfützen weglassen, nur richtige Seen
                                if (wet[seed] || Height[seed] >= mirror) continue;
                                lake.Clear(); lake.Add(seed); wet[seed] = true;
                                for (int q = 0; q < lake.Count; q++)
                                    for (int k = 0; k < 4; k++)
                                    {
                                        int n = lake[q] + DY[k] * W + DX[k];
                                        if (part[n] && !wet[n] && Height[n] < mirror) { wet[n] = true; lake.Add(n); }
                                    }
                                if (lake.Count >= 16) foreach (int i in lake) { pool[i] = Pool.Lake; level[i] = mirror; }
                            }
                    }
                    else if (!high && MathF.Abs(heat) <= 0.18f)
                    {
                        var kind = rain > 0.5f && (world.Mix(cells[0], Id.X * 31 + Id.Y, 40) & 1) == 0 ? Pool.Swamp : Pool.Lush;
                        foreach (int i in cells) pool[i] = kind;
                    }
                }
                else if (cells.Count >= 14 && heat > 0.28f && ground < 130f && s[start].Range <= 0f && full - bottom > 5f && (world.Mix(cells[0], Id.X * 31 + Id.Y, 43) & 0xFF) < 220)
                {
                    // Oase: In einer tiefen Wüstensenke tritt Grundwasser aus – ein kleiner Teich an der tiefsten Stelle
                    int pit = cells[0];
                    foreach (int i in cells) if (Height[i] < Height[pit]) pit = i;
                    float mirror = MathF.Min(MathF.Min(full, bottom + 5f), rim - 2f);
                    lake.Clear(); lake.Add(pit); wet[pit] = true;
                    for (int q = 0; q < lake.Count && lake.Count < 26; q++)
                        for (int k = 0; k < 4; k++)
                        {
                            int n = lake[q] + DY[k] * W + DX[k];
                            if (part[n] && !wet[n] && Height[n] < mirror) { wet[n] = true; lake.Add(n); }
                        }
                    if (mirror > below && lake.Count >= 5)
                    {
                        // Wasserspiegel nicht höher als das Ufer des (begrenzten) Teichs
                        float shore = mirror;
                        foreach (int i in lake)
                            for (int k = 0; k < 4; k++) { int n = i + DY[k] * W + DX[k]; if (Mine[n] && !wet[n]) shore = MathF.Min(shore, Height[n]); }
                        shore = MathF.Max(shore, below);
                        foreach (int i in lake) { pool[i] = Pool.Oasis; level[i] = shore; }
                        Oases.Add(Origin + new Vector2I(pit % W, pit / W));
                    }
                }
                foreach (int i in cells) { part[i] = false; wet[i] = false; }
                if (pool[start] is Pool.Lake or Pool.Oasis) floor[start] = level[start];
            }
            return pool;
        }

        // ─── 3. und 4. Läufe und Täler ────────────────────────────────────

        private void Streams(BasinWorld.Sample[] s, List<int> order, int[] parent, float[] level, float[] floor, Pool[] pool)
        {
            int size = W * H;
            var flow = new float[size]; var rank = new byte[size]; var twin = new bool[size];
            for (int q = order.Count - 1; q >= 0; q--)
            {
                int i = order[q], p = parent[i];
                if (Water[i] == WaterKind.Sea) continue;
                flow[i] += s[i].Rain;
                bool lake = pool[i] is Pool.Lake or Pool.Oasis, runs = flow[i] >= StreamFlow;
                if (lake) { Water[i] = WaterKind.Lake; Height[i] = level[i]; }
                else if (runs)
                {
                    if (rank[i] == 0) rank[i] = 1; else if (twin[i]) rank[i]++;
                    Water[i] = rank[i] >= 2 ? WaterKind.River : WaterKind.Stream;
                    Height[i] = MathF.Max(Height[i], floor[i]);
                    Wide[i] = (byte)Math.Clamp(32f * MathF.Log2(flow[i] / StreamFlow), 0f, 255f);
                }
                if (p < 0) continue;
                flow[p] += flow[i];
                if (!runs) continue;
                // zwei gleich große Läufe ergeben einen größeren (Flussordnung)
                if (rank[i] > rank[p]) { rank[p] = rank[i]; twin[p] = false; }
                else if (rank[i] == rank[p] && rank[i] > 0) twin[p] = true;
                if (Water[p] != WaterKind.Sea && pool[p] is not (Pool.Lake or Pool.Oasis))
                    Height[p] = MathF.Max(floor[p], MathF.Min(Height[p], Height[i]));
            }

            // Täler: neben dem Wasser steigt der Boden höchstens allmählich an
            var dist = new float[size]; var bed = new float[size]; _oasis = new bool[size];
            var next = new Queue<int>();
            Array.Fill(dist, float.MaxValue);
            for (int i = 0; i < size; i++)
                if (Water[i] is WaterKind.Stream or WaterKind.River or WaterKind.Lake) { dist[i] = 0f; bed[i] = Height[i]; _oasis[i] = pool[i] == Pool.Oasis; next.Enqueue(i); }
            while (next.TryDequeue(out int i))
                for (int k = 0; k < 8; k++)
                {
                    int n = i + DY[k] * W + DX[k];
                    float d = dist[i] + (k < 4 ? 1f : 1.414f);
                    if (!Mine[n] || d > 14f || d >= dist[n] || Water[n] != WaterKind.None) continue;
                    dist[n] = d; bed[n] = bed[i]; _oasis[n] = _oasis[i]; next.Enqueue(n);
                }
            for (int i = 0; i < size; i++)
                if (dist[i] is > 0f and <= 14f)
                {
                    float cap = bed[i] + 5f * dist[i] + 0.9f * dist[i] * dist[i];
                    float fade = BasinWorld.Smooth(0f, 14f, dist[i]) * 0.5f + (1f - BasinWorld.Smooth(3f, 14f, s[i].Edge));
                    if (Height[i] > cap) Height[i] = BasinWorld.Lerp(cap, Height[i], MathF.Min(1f, fade));
                    if (Height[i] < bed[i] && dist[i] < 2f) Height[i] = bed[i];
                }
            _shore = dist;
        }

        private bool[]  _oasis;       // das nächste Süßwasser ist eine Oase
        private float[] _shore;       // Abstand zum Süßwasser (Zellen), nur während der Berechnung

        // ─── 5. Biome ─────────────────────────────────────────────────────

        private void Classify(BasinWorld world, BasinWorld.Sample[] s, Pool[] pool)
        {
            for (int i = 0; i < W * H; i++)
            {
                if (!Mine[i]) continue;
                int x = Origin.X + i % W, y = Origin.Y + i / W;
                Biome[i] = (byte)Pick(world, s[i], pool[i], Height[i], Water[i], _shore[i], _oasis[i], NearSea(i), x, y);
            }
            _shore = null; _oasis = null;
        }

        private bool NearSea(int i)
        {
            if (Water[i] == WaterKind.Sea) return false;
            for (int k = 0; k < 8; k++)
                for (int r = 1; r <= 2; r++)
                {
                    int x = i % W + DX[k] * r, y = i / W + DY[k] * r;
                    if (x >= 0 && y >= 0 && x < W && y < H && Water[y * W + x] == WaterKind.Sea) return true;
                }
            return false;
        }

        private static BiomeType Pick(BasinWorld w, in BasinWorld.Sample s, Pool pool, float h, WaterKind water, float shore, bool oasis, bool sea, int x, int y)
        {
            // Klimagrenzen leicht wellig, aber ohne Flecken
            float heat = s.Heat + 0.03f * w.Noise(x / 14f, y / 14f, 50);
            float line = BasinWorld.TreeLine + 14f * w.Noise(x / 12f, y / 12f, 52);
            // Eis und Vulkane nur in großen Gebirgszügen (und weit draußen, weil es vorher weder heiß noch kalt ist)
            bool cold = heat < -0.06f && !s.Fire && s.Range > 0.3f;
            if (water is WaterKind.Sea or WaterKind.Lake) return cold ? BiomeType.FrozenWater : BiomeType.Water;
            float fire = s.Fire && s.Range > 0.02f ? MathF.Min(heat + 0.02f, 0.22f + 0.6f * w.Noise(x / 85f, y / 85f, 51)) : -1f;

            if (h > line)
            {
                bool flat = s.Plateau > 0.5f;
                if (cold) return flat ? BiomeType.IceWaste : BiomeType.IceMountain;
                if (fire > 0.10f) return flat ? BiomeType.AshPlain : BiomeType.Volcano;
                if (fire > 0.03f) return BiomeType.ScarredSlope;
                return flat ? BiomeType.Highland : BiomeType.Mountains;
            }
            if (fire > 0.10f) return BiomeType.AshPlain;
            if (fire > 0.03f) return BiomeType.ScarredSlope;
            if (heat < -0.24f || (heat < -0.03f && !s.Fire && s.Range > 0f)) return BiomeType.ColdSteppe;

            if (heat > 0.18f)
            {
                // Trockenes Land: am Wasser ein schmaler Grünstreifen, dann Halbwüste, dann Wüste
                float strip = (oasis ? 3.0f : 1.7f) + 0.8f * w.Noise(x / 9f, y / 9f, 55);
                if (shore <= strip) return BiomeType.Meadow;
                return heat <= 0.28f || sea || shore <= strip + 2.8f ? BiomeType.SemiDesert : BiomeType.Desert;
            }

            if (s.Edge > 12f)
            {
                if (pool == Pool.Swamp && h < BasinWorld.TreeLine - 26f) return BiomeType.Swamp;
                if (pool == Pool.Lush)  return BiomeType.Forest;
                // Küsten- und Flusssumpf: tief, flach, regenreich
                float marsh = s.Rain + 0.35f * w.Noise(x / 34f, y / 34f, 53) + (shore <= 5f ? 0.14f : 0f);
                if (h < BasinWorld.SwampMax && marsh > 0.72f) return BiomeType.Swamp;
                if (h < BasinWorld.SwampMax + 9f && marsh > 0.63f) return BiomeType.WetMeadow;
            }
            if (h > line - 26f) return BiomeType.Highland;
            float wood = s.Rain + 0.40f * w.Noise(x / 42f, y / 42f, 54) + (shore <= 3f ? 0.05f : 0f);
            return wood > 0.60f ? BiomeType.Forest : BiomeType.Meadow;
        }

        /// <summary>Flecken unter MinPatch Zellen gehen im häufigsten Nachbarn auf. Wasser und was an der Gebietsgrenze liegt, bleibt.</summary>
        private void Clean()
        {
            var seen = new bool[W * H];
            var cells = new List<int>();
            var around = new int[64];
            for (int start = 0; start < W * H; start++)
            {
                if (!Mine[start] || seen[start] || IsOpen(Biome[start])) continue;
                byte b = Biome[start];
                bool rim = false;
                cells.Clear(); cells.Add(start); seen[start] = true; Array.Clear(around);
                for (int q = 0; q < cells.Count; q++)
                    for (int k = 0; k < 4; k++)
                    {
                        int n = cells[q] + DY[k] * W + DX[k];
                        if (!Mine[n]) { rim = true; continue; }
                        if (Biome[n] == b) { if (!seen[n]) { seen[n] = true; cells.Add(n); } }
                        else if (!IsOpen(Biome[n])) around[Biome[n]]++;
                    }
                if (rim || cells.Count >= MinPatch) continue;
                if (around[(int)BiomeType.Swamp] > 0)                      // eine Erhebung wird nie zu Sumpf
                {
                    float top = 0f;
                    foreach (int i in cells) top = MathF.Max(top, Height[i]);
                    if (top > 60f) { around[(int)BiomeType.WetMeadow] += around[(int)BiomeType.Swamp]; around[(int)BiomeType.Swamp] = 0; }
                }
                int best = -1;
                for (int k = 0; k < around.Length; k++) if (around[k] > 0 && (best < 0 || around[k] > around[best])) best = k;
                if (best < 0) { if (b is (byte)BiomeType.Meadow or (byte)BiomeType.Forest or (byte)BiomeType.WetMeadow or (byte)BiomeType.Swamp) best = (int)BiomeType.Island; else continue; }
                foreach (int i in cells) Biome[i] = (byte)best;
            }
        }

        private static bool IsOpen(byte b) => b is (byte)BiomeType.Water or (byte)BiomeType.FrozenWater;

        // ─── 6. Lava ──────────────────────────────────────────────────────

        /// <summary>
        /// Aus jedem Vulkangipfel laufen mehrere Ströme auf denselben Wegen bergab wie das Wasser. Unterwegs kühlen sie ab, im
        /// Flachen schneller, weil sie dort langsamer sind: erst glühend, dann erstarrt. An Wasser enden sie sofort, in einer
        /// Mulde sammelt sich ein kleiner Lavasee.
        /// </summary>
        private void Erupt(BasinWorld world, BasinWorld.Sample[] s)
        {
            const int apart = 9;                                          // Zellen zwischen zwei Gipfeln
            var vents = new List<int>();
            for (int i = 0; i < W * H; i++)
            {
                if (!Mine[i] || Biome[i] != (byte)BiomeType.Volcano || Height[i] < 480f || s[i].Edge < 3f) continue;
                bool peak = true;
                for (int v = -apart; v <= apart && peak; v++)
                    for (int u = -apart; u <= apart && peak; u++)
                    {
                        int x = i % W + u, y = i / W + v;
                        if (x < 0 || y < 0 || x >= W || y >= H) continue;
                        int n = y * W + x;
                        if (Mine[n] && (Height[n] > Height[i] || (Height[n] == Height[i] && n < i))) peak = false;
                    }
                if (peak) vents.Add(i);
            }
            foreach (int v in vents) Vents.Add(Origin + new Vector2I(v % W, v / W));
            var trail = new List<int>();
            foreach (int vent in vents)
            {
                uint h = world.Mix(Origin.X + vent % W, Origin.Y + vent / W, 80);
                Lava[vent] = LavaKind.Molten;                             // Krater
                int flows = 2 + (int)(h % 3);
                for (int f = 0; f < flows; f++)
                {
                    float turn = MathF.Tau * (f + (h >> 8 & 0xFF) / 255f) / flows;
                    int x = vent % W + (int)MathF.Round(2f * MathF.Cos(turn)), y = vent / W + (int)MathF.Round(2f * MathF.Sin(turn));
                    int at = y * W + x;
                    if (!Mine[at]) continue;
                    float heat = 0.7f + 0.5f * ((h >> (16 + f * 3) & 7) / 7f);
                    if (Water[at] == WaterKind.None) Lava[vent + Math.Sign(y - vent / W) * W + Math.Sign(x - vent % W)] = LavaKind.Molten;
                    int last = vent + Math.Sign(y - vent / W) * W + Math.Sign(x - vent % W);
                    if (Lava[last] != LavaKind.None) Link(vent, last);
                    trail.Clear();
                    bool quenched = false;
                    while (heat > 0f)
                    {
                        if (Water[at] != WaterKind.None || s[at].Range <= 0.02f) break;
                        trail.Add(at);
                        var kind = heat > 0.45f ? LavaKind.Molten : LavaKind.Solid;
                        if (kind > Lava[at]) Lava[at] = kind;
                        if (heat > BigHeat) Wide[at] = 1;
                        if (Lava[last] != LavaKind.None) Link(last, at);
                        last = at;
                        int n = Next(at);
                        if (n < 0 || Water[n] != WaterKind.None) { quenched = true; break; }
                        float drop = Height[at] - Height[n];
                        if (drop < -1f)
                        {
                            for (int k = 0; k < 8; k++)
                            {
                                int m = at + DY[k] * W + DX[k];
                                if (Mine[m] && Water[m] == WaterKind.None && Height[m] <= Height[at] + 6f && kind > Lava[m]) Lava[m] = kind;
                            }
                            break;
                        }
                        heat -= 0.034f - 0.016f * BasinWorld.Smooth(3f, 28f, drop);
                        at = n;
                    }
                    // Am Wasser erstarrt die Front
                    if (quenched)
                        for (int q = Math.Max(1, trail.Count - 4); q < trail.Count; q++) Lava[trail[q]] = LavaKind.Solid;
                }
            }
            // Neben Lava ist der Boden verbrannt
            for (int i = 0; i < W * H; i++)
                if (Lava[i] != LavaKind.None)
                    for (int k = -1; k < 8; k++)
                    {
                        int n = k < 0 ? i : i + DY[k] * W + DX[k];
                        if (Mine[n] && !IsOpen(Biome[n]) && (BiomeType)Biome[n] is not (BiomeType.Volcano or BiomeType.AshPlain)) Biome[n] = (byte)BiomeType.ScarredSlope;
                    }
        }

        private const float BigHeat = 0.85f;                          // darüber ist der Strom breit (nahe am Krater)

        /// <summary>Zwei benachbarte Lavazellen gehören zum selben Strom.</summary>
        private void Link(int a, int b)
        {
            for (int k = 0; k < 8; k++)
            {
                if (Neighbour(a, k) == b) Links[a] |= (byte)(1 << k);
                if (Neighbour(b, k) == a) Links[b] |= (byte)(1 << k);
            }
        }

        public int Neighbour(int i, int k) => i + DY[k] * W + DX[k];

        // ─── 7. Übergänge ─────────────────────────────────────────────────

        private const int FordEvery = 16, CrustEvery = 9;             // im Mittel jede wievielte Zelle eines Laufs
        public int Enclosed;                                          // Landstücke ohne Ausgang, obwohl nur ein Lauf dazwischenliegt (soll 0 sein)

        private void Crossings(BasinWorld world)
        {
            bool Pick(int i, int salt, int every) => world.Mix(Origin.X + i % W, Origin.Y + i / W, salt) % (uint)every == 0;
            var vent = new HashSet<int>();
            foreach (var v in Vents) vent.Add((v.Y - Origin.Y) * W + v.X - Origin.X);
            for (int i = 0; i < W * H; i++)
                if (Water[i] == WaterKind.River) Open[i] = Pick(i, 91, FordEvery) || (Next(i) is >= 0 and var n && Pick(n, 91, FordEvery));
                else if (Lava[i] == LavaKind.Molten && !vent.Contains(i)) Open[i] = !IsPool(i) && Pick(i, 92, CrustEvery);

            for (int round = 0; round < 6; round++)
            {
                Enclosed = OpenPockets(vent);
                if (Enclosed == 0) break;
            }
        }

        /// <summary>Fläche aus glühender Lava statt eines Stroms.</summary>
        public bool IsPool(int i)
        {
            int around = 0;
            for (int k = 0; k < 8; k++) if (Lava[Neighbour(i, k)] == LavaKind.Molten) around++;
            return around >= 5;
        }

        /// <summary>Kein Durchkommen: tiefes Wasser oder glühende Lava ohne Übergang.</summary>
        public bool Shut(int i) => Water[i] is WaterKind.Sea or WaterKind.Lake || ((Water[i] == WaterKind.River || Lava[i] == LavaKind.Molten) && !Open[i]);

        /// <summary>
        /// Sucht Landstücke, die ringsum von Läufen eingeschlossen sind, und öffnet jeweils den kürzesten Weg hinaus.
        /// Gibt zurück, wie viele es waren. Inseln in Meer und Seen zählen nicht (Fähren und Stege).
        /// </summary>
        private int OpenPockets(HashSet<int> vent)
        {
            var part = new int[W * H];                                    // 0 = noch nicht besucht, 1 = nach außen offen, sonst eigenes Stück
            var cells = new List<int>();
            var closed = new List<List<int>>();
            int next = 2;
            for (int start = 0; start < W * H; start++)
            {
                if (!Mine[start] || part[start] != 0 || Shut(start)) continue;
                bool outside = false;
                cells.Clear(); cells.Add(start); part[start] = next;
                for (int q = 0; q < cells.Count; q++)
                    for (int k = 0; k < 4; k++)
                    {
                        int n = Neighbour(cells[q], k);
                        if (!Mine[n]) { outside = true; continue; }
                        if (part[n] == 0 && !Shut(n)) { part[n] = next; cells.Add(n); }
                    }
                if (outside) foreach (int i in cells) part[i] = 1;
                else { if (cells.Count >= 3) closed.Add(new List<int>(cells)); next++; }
            }
            int opened = 0;
            var from = new Dictionary<int, int>();
            foreach (var pocket in closed)
            {
                from.Clear();
                var queue = new Queue<int>(pocket);
                foreach (int i in pocket) from[i] = -1;
                int own = part[pocket[0]], hit = -1;
                while (hit < 0 && queue.TryDequeue(out int i))
                    for (int k = 0; k < 4; k++)
                    {
                        int n = Neighbour(i, k);
                        if (!Mine[n] || from.ContainsKey(n)) continue;
                        if (!Shut(n)) { if (part[n] == own) continue; from[n] = i; hit = n; break; }
                        if (Water[n] is WaterKind.Sea or WaterKind.Lake || vent.Contains(n)) continue;
                        from[n] = i; queue.Enqueue(n);
                    }
                if (hit < 0) continue;
                opened++;
                for (int i = from[hit]; i >= 0; i = from[i]) if (Shut(i)) Open[i] = true;
            }
            return opened;
        }

        /// <summary>Prüfsumme für den Vergleich zweier Berechnungen.</summary>
        public ulong Hash()
        {
            ulong h = 1469598103934665603;
            unchecked
            {
                for (int i = 0; i < Mine.Length; i++)
                    if (Mine[i]) h = (((h ^ (uint)BitConverter.SingleToInt32Bits(Height[i])) * 1099511628211) ^ Biome[i] ^ ((ulong)Water[i] << 8) ^ ((ulong)Down[i] << 16) ^ ((ulong)Lava[i] << 24) ^ (Open[i] ? 1ul << 32 : 0)) * 1099511628211;
            }
            return h;
        }

        /// <summary>Zelle flussabwärts oder −1.</summary>
        public int Next(int i) => Down[i] == 255 ? -1 : i + DY[Down[i]] * W + DX[Down[i]];
    }
}
