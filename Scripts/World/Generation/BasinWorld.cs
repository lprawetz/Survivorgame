using Godot;
using System;
using System.Collections.Concurrent;

namespace SurvivorGame.Generation
{
    public enum WaterKind : byte { None, Stream, River, Lake, Sea }

    /// <summary>Molten = glühend, Solid = erstarrt.</summary>
    public enum LavaKind : byte { None, Solid, Molten }

    /// <summary>
    /// Endlose Welt aus Flussgebieten (Kartenprobe, noch nicht im Spiel). Regeln: Docs/Generierungsregeln.md.
    ///
    /// Reihenfolge: Höhe → Niederschlag → Wasser → Biome. Gerechnet wird in Zellen zu <see cref="CellTiles"/> Kacheln.
    /// Diese Klasse liefert alles, was sich an jedem Punkt allein aus dem Seed ergibt: Gebietsgrenzen, Rohhöhe und Klima.
    /// Was vom Umland abhängt (Wasserlauf, Senken, Biome), berechnet <see cref="Basin"/> für je ein ganzes Flussgebiet.
    ///
    /// Reines C# ohne Godot-Knoten und ohne veränderlichen Zustand (nur ein Zwischenspeicher): darf in jedem Thread laufen.
    /// </summary>
    public sealed class BasinWorld
    {
        public const int   CellTiles = 4;
        public const int   Spacing   = 256;       // Zellen zwischen zwei Gebieten (1024 Kacheln)
        public const float TreeLine  = 150f;      // ab hier Gebirge
        public const float BareLine  = 250f;      // Bewuchsgrenze: darüber weder Sumpf noch üppiger Bewuchs
        public const float SwampMax  = 20f;

        public readonly int Seed;
        public BasinWorld(int seed) { Seed = seed; }

        /// <summary>Alles, was an einer Zelle ohne Kenntnis der Umgebung feststeht.</summary>
        public struct Sample
        {
            public Vector2I Owner;
            public float Edge;       // Abstand zur Wasserscheide (Zellen)
            public float Height;     // unter 0 = Meer
            public float Rain;       // 0 … etwa 1,2
            public float Heat;       // −1 kalt … +1 heiß
            public float Massif;     // 0 … 1 kleines Gebirge
            public float Range;      // 0 … 1 großer Gebirgszug (nur dort Eis, Vulkane und Schmieden)
            public float Plateau;    // 0 … 1 Hochebene im großen Gebirgszug
            public bool  Fire;       // Gebirgszug vulkanisch (sonst vereist)
            public bool  Sea;
            public float CoreGain;   // Anteil des Massivs (CoreShape), schon in Height enthalten
            public float HillGain;   // Anteil der Kuppen im Flachland (HillShape), schon in Height enthalten
        }

        // ─── Flussgebiete ─────────────────────────────────────────────────

        /// <summary>Mitte (Meer oder großer See) des Gebiets.</summary>
        public Vector2 Site(Vector2I g)
        {
            uint h = Mix(g.X, g.Y, 1);
            return new Vector2(g.X + 0.08f + 0.84f * ((h & 0xFFFF) / 65536f), g.Y + 0.08f + 0.84f * ((h >> 16) / 65536f)) * Spacing;
        }

        /// <summary>Zu welchem Gebiet gehört die Zelle? near = Abstand zur Mitte, edge = Abstand zur Grenze.</summary>
        public Vector2I OwnerAt(float x, float y, out float near, out float edge)
        {
            // verbogene Koordinaten: unregelmäßige Umrisse statt gerader Kanten
            var p = new Vector2(x + 46f * Noise(x / 150f, y / 150f, 2) + 9f * Noise(x / 47f, y / 47f, 3),
                                y + 46f * Noise(x / 150f, y / 150f, 4) + 9f * Noise(x / 47f, y / 47f, 5));
            int gx = (int)MathF.Floor(p.X / Spacing), gy = (int)MathF.Floor(p.Y / Spacing);
            Span<Vector2> sites = stackalloc Vector2[25];
            int best = 0; float d1 = float.MaxValue;
            for (int i = 0; i < 25; i++)
            {
                sites[i] = Site(new Vector2I(gx + i % 5 - 2, gy + i / 5 - 2));
                float d = sites[i].DistanceSquaredTo(p);
                if (d < d1) { d1 = d; best = i; }
            }
            edge = float.MaxValue;
            for (int i = 0; i < 25; i++)
                if (i != best)
                    edge = MathF.Min(edge, (sites[i].DistanceSquaredTo(p) - d1) / (2f * sites[i].DistanceTo(sites[best])));
            near = MathF.Sqrt(d1);
            return new Vector2I(gx + best % 5 - 2, gy + best / 5 - 2);
        }

        // ─── Große Gebirgszüge ────────────────────────────────────────────

        public const int   RangeSpacing = 640;    // Zellen (2560 Kacheln) im Raster der großen Gebirgszüge
        public const float Uplift = 400f;         // Höhe der Hochebenen

        /// <summary>Ein großer Gebirgszug: langer Bogen von A nach B. Er ist als Ganzes entweder vulkanisch oder vereist.</summary>
        public readonly record struct Range(Vector2 A, Vector2 B, float Width, bool Exists, bool Fire);

        private readonly ConcurrentDictionary<Vector2I, Range[]> _ranges = new();

        /// <summary>Alle Gebirgszüge im Umkreis eines Rasterfelds.</summary>
        private Range[] RangesAround(Vector2I g)
        {
            if (_ranges.TryGetValue(g, out var known)) return known;
            var list = new System.Collections.Generic.List<Range>();
            for (int i = 0; i < 9; i++)
            {
                var r = RangeOf(new Vector2I(g.X + i % 3 - 1, g.Y + i / 3 - 1));
                if (r.Exists) list.Add(r);
            }
            if (_ranges.Count > 256) _ranges.Clear();
            return _ranges[g] = list.ToArray();
        }

        public Range RangeOf(Vector2I g)
        {
            uint h = Mix(g.X, g.Y, 70), k = Mix(g.X, g.Y, 71);
            var mid = new Vector2(g.X + 0.5f + 0.44f * ((h & 0xFFFF) / 32768f - 1f), g.Y + 0.5f + 0.44f * ((h >> 16) / 32768f - 1f)) * RangeSpacing;
            float turn = (k & 0xFFFF) / 65536f * MathF.PI, len = Lerp(130f, 300f, ((k >> 16) & 0xFF) / 255f);
            var dir = new Vector2(MathF.Cos(turn), MathF.Sin(turn));
            Vector2 a = mid - dir * len, b = mid + dir * len;
            float width = Lerp(75f, 125f, (k >> 24) / 255f);
            bool exists = (Mix(g.X, g.Y, 72) & 0xFF) < 215 && SegmentDistance(Vector2.Zero, a, b) > width + 130f;   // nicht am Start
            float heat = Climate(mid.X, mid.Y) + 0.5f * (Climate(a.X, a.Y) + Climate(b.X, b.Y));
            return new Range(a, b, width, exists, heat > 0f);
        }

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Math.Clamp((p - a).Dot(ab) / ab.LengthSquared(), 0f, 1f);
            return p.DistanceTo(a + ab * t);
        }

        /// <summary>Wie weit liegt die Zelle in einem großen Gebirgszug? 0 außerhalb, 1 im Inneren.</summary>
        public float RangeMask(float x, float y, out bool fire)
        {
            const float bend = 100f, outer = 22f;                          // so weit verbiegt das Rauschen höchstens
            fire = false;
            var near = RangesAround(new Vector2I((int)MathF.Floor(x / RangeSpacing), (int)MathF.Floor(y / RangeSpacing)));
            bool any = false;
            foreach (var r in near) any |= SegmentDistance(new Vector2(x, y), r.A, r.B) < r.Width + bend + outer;
            if (!any) return 0f;
            var p = new Vector2(x + 62f * Noise(x / 210f, y / 210f, 73) + 14f * Noise(x / 55f, y / 55f, 74),
                                y + 62f * Noise(x / 210f, y / 210f, 75) + 14f * Noise(x / 55f, y / 55f, 76));
            float best = -1000f;
            foreach (var r in near)
            {
                float d = r.Width - SegmentDistance(p, r.A, r.B);
                if (d > best) { best = d; fire = r.Fire; }
            }
            return Smooth(-outer, 34f, best);
        }

        // ─── Höhe und Klima ───────────────────────────────────────────────

        private float Massif(float x, float y, float s)
        {
            float far = Smooth(60f, 190f, MathF.Sqrt(x * x + y * y));      // ruhige Startregion
            float n = Noise(x / 175f, y / 175f, 10) + 0.3f * Noise(x / 70f, y / 70f, 11);
            return Smooth(0.20f, 0.60f, n + 0.30f * (Smooth(0.5f, 1f, s) - 0.35f) - 0.22f * (1f - far));
        }

        /// <summary>
        /// Grate im Maßstab des Bildschirms. Alle 10 bis 14 Zellen (rund 3.000 px) ein Kamm, scharf oben und
        /// nach unten flacher auslaufend; entlang des Kamms wechseln Gipfel und Sättel. Die Kämme eines Massivs streichen
        /// ungefähr in dieselbe Richtung, dazwischen liegen Längstäler, von den Kämmen laufen kürzere Rippen herab.
        /// Der Mittelwert bleibt etwa gleich: Täler werden tiefer, Kämme höher. Weil das vor dem Wasserlauf passiert, fließen
        /// Bäche durch die neuen Täler, und die Wegsuche (Steigung kostet) nimmt von selbst die Sättel.
        /// amount = wie gebirgig (0 … 1); Hochebenen haben hier schon 0.
        /// </summary>
        private float Crests(float x, float y, float amount)
        {
            float k = Smooth(0.12f, 0.65f, amount);
            if (k <= 0f) return 0f;
            // Streichrichtung: großräumig ruhig, so laufen benachbarte Kämme ungefähr parallel
            float turn = MathF.PI * Noise(x / 420f, y / 420f, 60);
            float c = MathF.Cos(turn), sn = MathF.Sin(turn);
            float wx = x + 3.5f * Noise(x / 10f, y / 10f, 61), wy = y + 3.5f * Noise(x / 10f, y / 10f, 62);
            float u = (wx * c + wy * sn) / 21f, v = (-wx * sn + wy * c) / 11f;      // längs des Kamms gestreckt
            float crest = 1f - MathF.Min(1f, 1.55f * MathF.Abs(Noise(u, v, 63)));
            crest *= crest;
            // entlang des Kamms: Gipfel und Sättel im Wechsel (Sattel etwa ein Drittel so hoch wie der Gipfel daneben)
            float tops = Smooth(-0.45f, 0.55f, Noise(u * 3.2f, v * 0.6f + 17f, 64));
            crest *= 0.32f + 0.68f * tops;
            // Rippen, die vom Kamm ins Tal laufen
            float spur = 1f - MathF.Min(1f, 1.7f * MathF.Abs(Noise(wx / 5.5f, wy / 5.5f, 65)));
            float shape = crest + 0.28f * spur * spur * (0.25f + crest);
            return k * 230f * (shape - 0.22f);
        }

        // ─── Massive und Kuppen ─────────────────────────

        public const float CoreTop = 1200f, CoreSpan = 1000f;   // höchster Gipfel; CoreShape reicht bis etwa CoreSpan

        /// <summary>
        /// Unbegehbares Massiv (Zellkoordinaten, darf auch zwischen den Zellen gefragt werden): 0 außerhalb, sonst 250 bis
        /// etwa 1000 über dem Gelände darunter. Der Rand ist eine steile Felswand, innen steigt es zu Graten und spitzen
        /// Gipfeln an. Die Lage hängt nicht vom Gebirge ab: Der Kern sitzt mal in der Mitte, mal am Rand (dann als Wand
        /// über dem Vorland), und wo das Rauschen zwischen zwei Kernen absinkt, bleibt ein begehbarer Pass.
        /// TerrainMap holt damit die Form zwischen den Zellen nach (scharfe Kanten, Spitzen).
        /// </summary>
        public float CoreShape(float x, float y)
        {
            float n = Noise(x / 34f, y / 34f, 80) + 0.42f * Noise(x / 13f, y / 13f, 81) + 0.10f * Noise(x / 3.5f, y / 3.5f, 82);
            float edge = Smooth(CoreEdge, CoreEdge + 0.045f, n);
            if (edge <= 0f) return 0f;
            float inner = Smooth(CoreEdge + 0.045f, CoreEdge + 0.5f, n);
            float wx = x + 2.5f * Noise(x / 7f, y / 7f, 85), wy = y + 2.5f * Noise(x / 7f, y / 7f, 86);
            float ridge = 1f - MathF.Min(1f, 1.6f * MathF.Abs(Noise(wx / 6f, wy / 6f, 83)));
            float spike = 1f - MathF.Min(1f, 2.2f * MathF.Abs(Noise(wx / 2.2f, wy / 2.2f, 84)));
            return edge * 260f + inner * (260f + 330f * ridge * ridge) + inner * inner * 150f * spike * spike;
        }
        private const float CoreEdge = 0.22f;

        /// <summary>
        /// Kuppen im Flachland (Zellkoordinaten): selten, 150 bis 300 hoch. Die meisten steigen sanft an, manche haben ringsum
        /// einen schroffen Felsabbruch (Tafelberg), der nicht begehbar ist.
        /// </summary>
        public float HillShape(float x, float y)
        {
            float n = Noise(x / 26f, y / 26f, 90) + 0.35f * Noise(x / 8f, y / 8f, 91);
            if (n < 0.55f) return 0f;
            float tall = 150f + 150f * Smooth(-0.5f, 0.5f, Noise(x / 45f, y / 45f, 92));
            bool mesa = Noise(x / 30f, y / 30f, 93) > 0.38f;
            float rise = mesa ? Smooth(0.55f, 0.58f, n) * (0.85f + 0.15f * Smooth(0.58f, 0.9f, n)) : Smooth(0.55f, 0.9f, n);
            return tall * rise;
        }

        /// <summary>Wärme −1 … +1. In der Startregion mild, erst weit draußen gibt es Extreme.</summary>
        private float Climate(float x, float y) => Smooth(1200f, 2000f, MathF.Sqrt(x * x + y * y) * CellTiles)
            * Math.Clamp(1.35f * Noise(x / 340f, y / 340f, 30) + 0.16f * Noise(x / 80f, y / 80f, 32), -1f, 1f);

        public Sample At(int x, int y) => At(x, y, OwnerAt(x, y, out float near, out float edge), near, edge);

        /// <summary>Wie oben, wenn OwnerAt für die Zelle schon bekannt ist.</summary>
        public Sample At(int x, int y, Vector2I owner, float near, float edge)
        {
            var r = new Sample { Owner = owner, Edge = edge };
            float soft = MathF.Sqrt(edge * edge + 49f) - 7f;               // runde Kuppe statt Knick auf der Wasserscheide
            float s = near / (near + soft);                                // 0 Mitte … 1 Wasserscheide
            float calm = Smooth(0f, 30f, edge);

            // Küste: jedes Gebiet hat ein anders großes Meer
            uint h = Mix(r.Owner.X, r.Owner.Y, 6);
            float shore = Lerp(0.19f, 0.55f, (h & 0xFFFF) / 65536f);
            float c = (s - shore) / (1f - shore) + calm * (0.20f * Noise(x / 48f, y / 48f, 7) + 0.07f * Noise(x / 15f, y / 15f, 8));
            if (edge < 12f) c = MathF.Max(c, 0.25f);

            float inland;
            r.Range = RangeMask(x, y, out r.Fire);
            // Im großen Gebirgszug schrumpft das Meer zum See
            c += 0.30f * r.Range * (1f - Smooth(0f, 0.6f, c)) * Smooth(0.10f, 0.40f, s);
            inland = Smooth(0.02f, 0.30f, c);
            r.Massif = Massif(x, y, s) * inland * (1f - r.Range);
            r.Sea = c < 0f;

            if (c < 0f)
            {
                r.Height = 90f * c - 1f;
                float isle = Noise(x / 11f, y / 11f, 9) + 0.5f * Noise(x / 60f, y / 60f, 12);
                if (c < -0.16f && isle > 0.62f) { r.Height = 3f + 60f * (isle - 0.62f); r.Sea = false; }
            }
            else
            {
                // Tiefland: steigt langsam zur Wasserscheide, wenige breite Wellen, dazu flache Senken
                float low = 78f * MathF.Pow(MathF.Min(c, 1.2f), 1.25f);
                low += inland * (0.12f + 0.88f * calm) * (24f * Noise(x / 44f, y / 44f, 13) + 7f * Noise(x / 17f, y / 17f, 14));
                low += 10f * (1f - Smooth(0f, 34f, soft));
                low -= inland * calm * 34f * Smooth(0.30f, 0.62f, Noise(x / 36f, y / 36f, 15));
                // Gebirge: Kämme und Täler; je höher, desto rauer
                float m = r.Massif, big = r.Range * inland;
                if (m > 0f || big > 0f)
                {
                    float wx = x + 9f * Noise(x / 30f, y / 30f, 16), wy = y + 9f * Noise(x / 30f, y / 30f, 17);
                    float ridge = 1f - MathF.Min(1f, 1.9f * MathF.Abs(Noise(wx / 62f, wy / 62f, 18)));
                    ridge = MathF.Max(ridge, 1f - Smooth(0f, 30f, soft));      // auf der Wasserscheide liegt immer ein Kamm
                    float spur  = 1f - MathF.Min(1f, 1.9f * MathF.Abs(Noise(wx / 24f, wy / 24f, 19)));
                    float tall  = 0.72f + 0.5f * Noise(x / 120f, y / 120f, 20);
                    low += m * (95f + m * tall * (290f * ridge * ridge + 120f * spur * (0.3f + ridge)));
                    // Großer Gebirgszug: Hochebenen, dazwischen und am Rand Gipfelketten
                    r.Plateau = Smooth(0.6f, 0.95f, r.Range) * Smooth(-0.10f, 0.16f, Noise(x / 78f, y / 78f, 22) + 0.25f * Noise(x / 26f, y / 26f, 23));
                    float peaks = big * (1f - r.Plateau);
                    low += peaks * peaks * tall * (270f * ridge * ridge + 105f * spur * (0.3f + ridge));
                    float rough = MathF.Max(m, peaks);
                    low += rough * rough * 30f * Noise(x / 7f, y / 7f, 21);
                    low += Crests(x, y, rough);
                }
                // Hebung: am Ufer null, zur Wasserscheide hin die volle Höhe des Gebirgszugs
                float lift = Uplift * r.Range * Smooth(0f, 0.34f, c);
                r.Height = lift + MathF.Max(low, edge < 12f ? 25f : 1f);
                // Massive: wo es gebirgig ist, aber nicht auf Hochebenen. Je höher es schon ist, desto weniger kommt dazu,
                // so bleibt der höchste Gipfel bei etwa CoreTop.
                float mountain = MathF.Max(m, big * (1f - r.Plateau));
                r.CoreGain = Smooth(0.22f, 0.5f, mountain) * Math.Clamp((CoreTop - r.Height) / CoreSpan, 0f, 1f);
                // Kuppen im Flachland: nicht am Ufer, nicht an der Wasserscheide, nicht im Gebirge
                r.HillGain = inland * calm * (1f - Smooth(0.05f, 0.25f, mountain)) * Smooth(0.15f, 0.35f, c);
                r.Height += r.CoreGain * CoreShape(x, y) + r.HillGain * HillShape(x, y);
            }

            // Klima: weite, ruhige Wellen; heiß und kalt gibt es erst weit draußen
            r.Heat = Climate(x, y);
            // Regenschatten: Der Wind kommt immer aus Westen
            float here = MathF.Max(Massif(x, y, s), r.Range);
            float shadow = MathF.Max(0f, MathF.Max(Massif(x - 34f, y, s), RangeMask(x - 34f, y, out _)) - here);
            r.Rain = Mathf.Clamp(0.56f + 0.62f * Noise(x / 150f, y / 150f, 31) + 0.12f * here - 0.45f * MathF.Max(0f, r.Heat) - 0.30f * shadow, 0.15f, 1.2f);
            // In der Wüste regnet es fast nie; Gebirge fangen auch dort etwas Regen ab
            r.Rain *= Lerp(1f, 0.06f + 0.30f * here, Smooth(0.14f, 0.30f, r.Heat));
            // Auf heißem Vulkangestein verdunstet das meiste
            if (r.Fire) r.Rain *= Lerp(1f, 0.2f, r.Range * Smooth(0f, 0.12f, r.Heat));
            return r;
        }

        // ─── Rauschen (wie TerrainMap) ────────────────────────────────────

        public static float Lerp(float a, float b, float t) => a + (b - a) * t;

        public static float Smooth(float a, float b, float x)
        {
            x = Math.Clamp((x - a) / (b - a), 0f, 1f);
            return x * x * (3f - 2f * x);
        }

        public uint Mix(int x, int y, int salt)
        {
            unchecked
            {
                uint h = (uint)Seed ^ ((uint)salt * 0x9E3779B9u);
                h = (h ^ (uint)x) * 2654435761u; h ^= h >> 15;
                h = (h ^ (uint)y) * 2246822519u; h ^= h >> 13;
                h *= 3266489917u;
                return h ^ (h >> 16);
            }
        }

        private float Grad(int x, int y, int salt, float dx, float dy)
        {
            uint h = Mix(x, y, salt);
            return ((h & 0xFFFF) / 32768f - 1f) * dx + ((h >> 16) / 32768f - 1f) * dy;
        }

        /// <summary>Gradientenrauschen, etwa −0,9 … 0,9.</summary>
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
    }
}
