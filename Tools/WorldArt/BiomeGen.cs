using System;
using System.Collections.Generic;

// Biom-Objekte im Stil der Stilprobe (gleiches Licht von oben links, Schlagschatten, Eigenfarb-Umriss):
// Nadelbäume (auch verschneit), Kakteen, Schilf, Palmen, Rippen und Stoßzähne. Dazu Schalter für
// Tree2/Rock2 (Rinde, Laub, Felsrampe, Kappe aus Moos/Schnee/Glimmmoos, Glutrisse).
public static partial class SceneGen
{
    // ---- Schalter für Tree2 / Rock2 / Export ----
    public static string[] BarkOverride;   // andere Rinde (verkohlt, Sumpfholz …)
    public static bool     NoLeaves;       // toter Baum: nur Astgerüst
    public static string[] RockOverride;   // andere Felsrampe (Sandstein, Basalt, Eis, Knochen …)
    public static string[] TopRamp;        // Kappe auf flachen Oberseiten statt Moos (Schnee, Glimmmoos)
    public static double   TopAmount = 0.5;
    public static bool     NoMoss;
    public static string[] Cracks;         // leuchtende Risse (Basalt)
    public static bool     NoBlades;       // keine Grashalme am Fuß
    public static string[] BladeRamp;      // andere Halmfarbe am Fuß
    public static bool     AllowTuerkis;   // Türkis beim Export zulassen (Glimmmoos am Heldengrab)

    public static void ResetOverrides()
    {
        LeafOverride = null; BarkOverride = null; NoLeaves = false; RockOverride = null; TopRamp = null;
        TopAmount = 0.5; NoMoss = false; Cracks = null; NoBlades = false; BladeRamp = null; AllowTuerkis = false;
    }

    // ---- Rampen ----
    public static readonly string[] PineRamp   = { "Gras_1", "Gras_2", "Gras_3", "Gras_4", "Gras_5" };
    public static readonly string[] SnowRamp   = { "Wind_1", "Wind_2", "Wind_3", "Wind_4", "Neutral_7" };
    public static readonly string[] CactusRamp = { "Gras_1", "Gras_2", "Gras_3", "Gras_4", "Gras_5", "Gras_6" };
    public static readonly string[] ReedRamp   = { "Gras_2", "Gras_3", "Gras_4", "Gras_5", "Gras_6", "Gras_7" };
    public static readonly string[] DryReedRamp = { "Stein_1", "Stein_2", "Stein_3", "Erde_4", "Erde_5" };
    public static readonly string[] CattailRamp = { "Tiefbraun_1", "Erde_1", "Erde_2", "Erde_3" };
    public static readonly string[] BoneRamp   = { "Neutral_3", "Neutral_4", "Neutral_5", "Neutral_6", "Haut_4", "Neutral_7" };
    public static readonly string[] PalmBark   = { "Tiefbraun_1", "Erde_1", "Erde_2", "Erde_3", "Erde_4", "Erde_5" };
    public static readonly string[] PalmLeaf   = { "Gras_1", "Gras_2", "Gras_3", "Gras_4", "Gras_5", "Gras_6", "Gras_7" };
    public static readonly string[] CharBark   = { "Neutral_1", "Tiefbraun_1", "Neutral_2", "Stein_1", "Neutral_3" };
    public static readonly string[] SwampBark  = { "Tiefbraun_1", "Stein_1", "Stein_2", "Neutral_4", "Stein_3" };

    // ---- Puffer mit Höhe je Pixel (für Kapseln) ----
    class Buf
    {
        public int W, H; public double[][] Lab; public double[] Hgt;
        public Buf(int w, int h) { W = w; H = h; Lab = new double[w * h][]; Hgt = new double[w * h]; for (int i = 0; i < Hgt.Length; i++) Hgt[i] = -1e9; }
    }

    // Kapsel (verjüngter Zylinder) mit Licht von oben links. ribs = Rippen quer, bands = Ringe entlang.
    static void Cap(Buf b, double x0, double y0, double r0, double x1, double y1, double r1, double z, string[] ramp, double bias,
                    double ribs = 0, double bands = 0, double clipY = 1e9, int seed = 0)
    {
        double vx = x1 - x0, vy = y1 - y0, len2 = vx * vx + vy * vy, len = Math.Sqrt(len2);
        if (len < 1e-6) { len = 1e-3; len2 = 1e-6; vx = 0; vy = 1e-3; }
        int bx0 = (int)Math.Floor(Math.Min(x0 - r0, x1 - r1)) - 1, bx1 = (int)Math.Ceiling(Math.Max(x0 + r0, x1 + r1)) + 1;
        int by0 = (int)Math.Floor(Math.Min(y0 - r0, y1 - r1)) - 1, by1 = (int)Math.Ceiling(Math.Max(y0 + r0, y1 + r1)) + 1;
        for (int y = Math.Max(0, by0); y <= Math.Min(b.H - 1, by1); y++)
            for (int x = Math.Max(0, bx0); x <= Math.Min(b.W - 1, bx1); x++)
            {
                if (y > clipY) continue;
                double px = x + 0.5 - x0, py = y + 0.5 - y0;
                double t = Clamp01((px * vx + py * vy) / len2);
                double r = Math.Max(0.55, r0 + (r1 - r0) * t);
                double qx = px - vx * t, qy = py - vy * t, d = Math.Sqrt(qx * qx + qy * qy);
                if (d >= r) continue;
                double nx = qx / r, ny = qy / r, nz = Math.Sqrt(Math.Max(0, 1 - nx * nx - ny * ny));
                double h = z + nz * r; int i = y * b.W + x;
                if (h <= b.Hgt[i]) continue; b.Hgt[i] = h;
                double s = 0.30 + 0.62 * Dot(nx, ny, nz) + bias;
                double across = (qx * -vy + qy * vx) / len / r;
                if (ribs > 0) s += (0.5 + 0.5 * Math.Cos(across * Math.PI * ribs) - 0.5) * 0.22;
                if (bands > 0) { double ph = (t * len / bands) % 1.0; if (ph < 0.22) s -= 0.18; else if (ph < 0.4) s += 0.05; }
                s += (Hash(x, y, 3 + seed) - 0.5) * 0.07;
                b.Lab[i] = Ramp(ramp, Clamp01(s));
            }
    }

    static Sprite Finish(Buf b, double baseX, double baseY, int dil, int close)
    {
        Sprite sp = new Sprite(b.W, b.H);
        List<double[]> pts = new List<double[]>();
        for (int y = 0; y < b.H; y++)
            for (int x = 0; x < b.W; x++)
            {
                int i = y * b.W + x; if (b.Lab[i] == null) continue;
                sp.Lab[i] = b.Lab[i];
                double hh = Math.Max(0, baseY - y);
                pts.Add(new[] { x - baseX + hh * ShA, hh * ShB });
            }
        sp.AddSelOut();
        sp.BaseX = (int)baseX; sp.BaseY = (int)baseY;
        BuildShadow(sp, pts, dil, close);
        return sp;
    }

    // ================= Nadelbaum (optional verschneit) =================
    public static Sprite Pine(int seed, double size, bool snow)
    {
        Random rnd = new Random(seed);
        double u = size / 300.0;
        int W = (int)(size * 0.78), H = (int)(size + 24 * u);
        double baseX = W / 2.0, baseY = H - 14 * u;
        Buf b = new Buf(W, H);
        double lean = (rnd.NextDouble() - 0.5) * 10 * u;
        // Stamm
        Cap(b, baseX, baseY, 8 * u, baseX + lean * 0.4, baseY - size * 0.45, 4 * u, 0, BarkOverride ?? new[] { "Tiefbraun_1", "Erde_1", "Erde_2", "Erde_3" }, -0.05, 0, 0, baseY - 2 * u, seed);
        for (int k = 0; k < 2; k++)  // Wurzelansätze
        {
            double side = k == 0 ? -1 : 1;
            Cap(b, baseX + side * 3 * u, baseY - 6 * u, 5 * u, baseX + side * 13 * u, baseY + 1 * u, 1.5 * u, 1, new[] { "Tiefbraun_1", "Erde_1", "Erde_2" }, -0.05, 0, 0, 1e9, seed);
        }

        int n = 5 + rnd.Next(2);
        double topY = baseY - size * 0.97;
        for (int tier = 0; tier < n; tier++)
        {
            double f = tier / (double)(n - 1);
            double yb = baseY - size * 0.17 - f * size * 0.62;           // Unterkante der Stufe
            double ya = tier == n - 1 ? topY : yb - size * (0.30 - 0.06 * f);
            double hw = size * (0.36 - 0.25 * f) * (0.92 + rnd.NextDouble() * 0.12);
            double cx = baseX + lean * (0.4 + 0.6 * f);
            double ybNext = tier < n - 1 ? baseY - size * 0.17 - (tier + 1) / (double)(n - 1) * size * 0.62 : -1e9;
            int scal = 4 + rnd.Next(3); double ph = rnd.NextDouble() * 6;
            for (int y = Math.Max(0, (int)ya); y < Math.Min(H, (int)(yb + 16 * u)); y++)
                for (int x = 0; x < W; x++)
                {
                    double v = (y + 0.5 - ya) / (yb - ya);
                    if (v < 0) continue;
                    double vv = Math.Min(v, 1.0);
                    double half = hw * Math.Pow(vv, 0.85) * (0.93 + 0.14 * VNoise(y * 0.22, tier * 7.1, 61 + seed));
                    double dx = (x + 0.5 - cx);
                    double ax = Math.Abs(dx) / Math.Max(1, half);
                    // Unterkante: hängende Zweigbögen, außen tiefer
                    double droop = yb + (5 + 9 * ax * ax) * u + Math.Abs(Math.Sin(ax * scal * 1.6 + ph + (dx < 0 ? 1.3 : 0))) * -7 * u;
                    if (ax > 1.0 || y > droop) continue;
                    // Nadelzacken am Rand
                    if (ax > 0.86 && Hash(x, y, 63 + seed) < (ax - 0.86) * 6) continue;
                    int i = y * W + x;
                    double nx = dx / Math.Max(1, hw) * 0.95, ny = -0.55 + 1.1 * SStep(0.55, 1.05, (y + 0.5 - ya) / (droop - ya + 1e-6));
                    double nz = Math.Sqrt(Math.Max(0.05, 1 - nx * nx - Math.Min(0.9, ny * ny)));
                    double s = 0.24 + 0.58 * Dot(nx, ny, nz);
                    // Nadelstriche schräg nach außen unten
                    double sa = dx < 0 ? 0.7 : -0.7;
                    s += (Fbm((x * Math.Cos(sa) + y * Math.Sin(sa)) * 0.35, (-x * Math.Sin(sa) + y * Math.Cos(sa)) * 0.09, 65 + seed + tier, 3) - 0.5) * 0.42;
                    if (y + 0.5 < ybNext + 12 * u && y + 0.5 > ybNext - 2 * u) s -= 0.14;  // Schatten der Stufe darüber
                    s -= 0.10 * (1 - f) * 0.5;
                    double[] col = Ramp(PineRamp, Clamp01(s));
                    if (snow)
                    {
                        double sn = Fbm(x * 0.09, y * 0.16, 67 + seed, 3) + (0.55 - vv) * 0.5 + (dx < 0 ? 0.06 : -0.04) - Math.Max(0, ny) * 0.6;
                        if (sn > 0.52) col = Ramp(SnowRamp, Clamp01(0.35 + (s - 0.2) * 1.1));
                    }
                    b.Lab[i] = col; b.Hgt[i] = 100 + tier;
                }
        }
        return Finish(b, baseX, baseY, 1, 4);
    }

    // ================= Kaktus (Säule mit Armen) =================
    public static Sprite Cactus(int seed, double size, bool flower)
    {
        Random rnd = new Random(seed);
        double r = size * 0.10;
        int W = (int)(size * 0.95), H = (int)(size + r + 8);
        double baseX = W / 2.0, baseY = H - 6;
        Buf b = new Buf(W, H);
        double top = baseY - size + r;
        Cap(b, baseX, baseY + 2, r * 1.05, baseX + (rnd.NextDouble() - 0.5) * r * 0.4, top, r * 0.92, 10, CactusRamp, 0, 4.5, 0, baseY, seed);
        int arms = 1 + rnd.Next(2);
        double firstSide = rnd.NextDouble() < 0.5 ? -1 : 1;
        for (int a = 0; a < arms; a++)
        {
            double side = a == 0 ? firstSide : -firstSide;
            double ay = baseY - size * (0.32 + rnd.NextDouble() * 0.22);
            double ar = r * (0.62 + rnd.NextDouble() * 0.1);
            double out_ = size * (0.17 + rnd.NextDouble() * 0.06);
            double up = size * (0.20 + rnd.NextDouble() * 0.15);
            double z = side < 0 ? 12 : 8;
            Cap(b, baseX, ay, ar, baseX + side * out_ * 0.75, ay + ar * 0.2, ar, z, CactusRamp, -0.02, 3.5, 0, 1e9, seed);
            Cap(b, baseX + side * out_ * 0.75, ay + ar * 0.2, ar, baseX + side * out_, ay - ar * 1.0, ar, z, CactusRamp, -0.02, 3.5, 0, 1e9, seed);
            Cap(b, baseX + side * out_, ay - ar * 1.0, ar, baseX + side * out_, ay - up, ar * 0.9, z, CactusRamp, -0.02, 3.5, 0, 1e9, seed);
        }
        // Stacheln: helle Einzelpixel auf den Rippenkämmen
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x; if (b.Lab[i] == null) continue;
                if (Hash(x, y, 71 + seed) < 0.045) b.Lab[i] = pal[Hash(x, y, 72) < 0.5 ? "Erde_5" : "Neutral_7"];
            }
        if (flower)
            for (int k = 0; k < 3; k++)
            {
                double fx = baseX + (k - 1) * r * 0.55, fy = top - r * 0.75 + Math.Abs(k - 1) * 2;
                Cap(b, fx, fy, r * 0.32, fx, fy - 1, r * 0.28, 40, new[] { "Tod_3", "Tod_4", "Tod_5", "Tod_6" }, 0.05, 0, 0, 1e9, seed);
            }
        return Finish(b, baseX, baseY, 1, 2);
    }

    // ================= Schilf / Rohrkolben (begehbar) =================
    public static Sprite Reeds(int seed, double size, bool dry)
    {
        Random rnd = new Random(seed);
        double u = size / 100.0;
        int W = (int)(size * 1.3), H = (int)(size * 1.15);
        double baseX = W / 2.0, baseY = H - 8 * u;
        Buf b = new Buf(W, H);
        string[] ramp = dry ? DryReedRamp : ReedRamp;
        int n = 16 + rnd.Next(8);
        var blades = new List<double[]>();
        for (int k = 0; k < n; k++) blades.Add(new[] { baseX + (rnd.NextDouble() - 0.5) * size * 0.75, baseY + (rnd.NextDouble() - 0.5) * 10 * u, rnd.NextDouble() });
        blades.Sort((p, q) => p[1].CompareTo(q[1]));
        foreach (var bl in blades)
        {
            double x = bl[0], y = bl[1], h = size * (0.55 + 0.45 * bl[2]) * (1 - Math.Abs(x - baseX) / size * 0.6);
            double lean = (x - baseX) / size * 0.9 + (rnd.NextDouble() - 0.5) * 0.35;
            double z = (y - baseY) * 2, px = x, py = y, pr = 2.0 * u;
            bool tail = rnd.NextDouble() < 0.35;
            int seg = 6;
            for (int j = 1; j <= seg; j++)
            {
                double t = j / (double)seg;
                double nx = x + lean * h * t * t, ny = y - h * t;
                double nr = 2.0 * u * (1 - 0.75 * t);
                Cap(b, px, py, pr, nx, ny, nr, z, ramp, -0.12 + 0.25 * t, 0, 0, baseY + 6 * u, seed);
                if (tail && j == seg - 1)
                    Cap(b, px + (nx - px) * 0.1, py + (ny - py) * 0.1, 3.4 * u, nx, ny, 3.2 * u, z + 3, CattailRamp, 0.05, 0, 0, 1e9, seed);
                px = nx; py = ny; pr = nr;
            }
        }
        return Finish(b, baseX, baseY, 1, 3);
    }

    // ================= Rippenbogen (Drachenfriedhof) =================
    public static Sprite RibCage(int seed, double length)
    {
        Random rnd = new Random(seed);
        double u = length / 300.0;
        int W = (int)(length * 1.15), H = (int)(length * 0.85);
        double baseX = W / 2.0, baseY = H - 30 * u;
        Buf b = new Buf(W, H);
        int n = 6 + rnd.Next(2);
        double x0 = baseX - length * 0.40, x1 = baseX + length * 0.40;
        double R = length * 0.20;                    // halbe Breite des Brustkorbs (Tiefe)
        // Rippenbögen: in 3D ein Halbkreis von der nahen Seite (Tiefe +R) über den Rücken zur fernen (−R).
        // Bildschirm: Y = Boden(Tiefe) − Höhe, Boden(Tiefe) = baseY − (R − Tiefe)·0.5
        var spine = new List<double[]>();
        for (int k = 0; k < n; k++)
        {
            double t = (k + 0.5) / n, sx = x0 + (x1 - x0) * t;
            double hk = length * (0.30 - 0.14 * t) * (0.92 + rnd.NextDouble() * 0.16);
            double lean = length * 0.05;             // Bögen neigen sich leicht nach hinten
            bool brokenNear = rnd.NextDouble() < 0.3, brokenFar = rnd.NextDouble() < 0.2;
            double px = 0, py = 0, pr = 0;
            for (int j = 0; j <= 16; j++)
            {
                double a = j / 16.0 * Math.PI;       // 0 = nahe Seite, π = ferne Seite
                double depth = Math.Cos(a) * R, hgt = Math.Sin(a) * hk;
                double nx = sx + depth * 0.62 + Math.Sin(a) * lean, ny = baseY - R * 0.55 + depth * 0.45 - hgt;
                double nr = 6.0 * u * (0.7 + 0.3 * Math.Sin(a));
                bool skip = (brokenNear && j < 5) || (brokenFar && j > 12);
                if (j > 0 && !skip) Cap(b, px, py, pr, nx, ny, nr, depth, BoneRamp, depth > 0 ? 0.04 : -0.16, 0, 0, 1e9, seed + k);
                if (j == 8) spine.Add(new[] { nx, ny });
                px = nx; py = ny; pr = nr;
            }
        }
        // Wirbelsäule über die Bogenscheitel, zum Schwanz hin absinkend
        spine.Insert(0, new[] { spine[0][0] - length * 0.08, spine[0][1] + 6 * u });
        double lx = spine[spine.Count - 1][0], ly = spine[spine.Count - 1][1];
        for (int k = 1; k <= 3; k++) spine.Add(new[] { lx + k * length * 0.07, ly + k * k * length * 0.03 });
        for (int k = 0; k + 1 < spine.Count; k++)
            for (int v = 0; v < 3; v++)
            {
                double t0 = v / 3.0, t1 = (v + 0.7) / 3.0, f = 1 - k / (double)spine.Count * 0.6;
                double ax = spine[k][0] + (spine[k + 1][0] - spine[k][0]) * t0, ay = spine[k][1] + (spine[k + 1][1] - spine[k][1]) * t0;
                double bx = spine[k][0] + (spine[k + 1][0] - spine[k][0]) * t1, by = spine[k][1] + (spine[k + 1][1] - spine[k][1]) * t1;
                Cap(b, ax, ay, 6.5 * u * f, bx, by, 6 * u * f, R + 5, BoneRamp, 0.06, 0, 0, 1e9, seed);
            }
        return Finish(b, baseX, baseY, 1, 3);
    }

    // ================= Stoßzahn / Horn aus dem Boden =================
    public static Sprite Tusk(int seed, double size)
    {
        Random rnd = new Random(seed);
        double u = size / 200.0;
        int W = (int)(size * 0.9), H = (int)(size * 1.1);
        double baseX = W / 2.0, baseY = H - 14 * u;
        Buf b = new Buf(W, H);
        double dir = rnd.NextDouble() < 0.5 ? -1 : 1;
        double px = baseX - dir * 18 * u, py = baseY, pr = 17 * u;
        for (int j = 1; j <= 16; j++)
        {
            double t = j / 16.0, a = t * Math.PI * 0.75;
            double nx = baseX - dir * 18 * u + dir * (1 - Math.Cos(a)) * size * 0.45;
            double ny = baseY - Math.Sin(a) * size * 0.85;
            double nr = 17 * u * (1 - 0.92 * t) + 0.6;
            Cap(b, px, py, pr, nx, ny, nr, 0, BoneRamp, 0.0, 0, 0, baseY + 2, seed);
            px = nx; py = ny; pr = nr;
        }
        return Finish(b, baseX, baseY, 1, 2);
    }

    // ================= Palme =================
    public static Sprite Palm(int seed, double size)
    {
        Random rnd = new Random(seed);
        double u = size / 300.0;
        int W = (int)(size * 1.15), H = (int)(size + 40 * u);
        double baseX = W / 2.0, baseY = H - 14 * u;
        Buf b = new Buf(W, H);
        double bend = (rnd.NextDouble() < 0.5 ? -1 : 1) * size * (0.10 + rnd.NextDouble() * 0.10);
        double px = baseX, py = baseY, pr = 9 * u, tx = 0, ty = 0;
        for (int j = 1; j <= 12; j++)
        {
            double t = j / 12.0;
            double nx = baseX + bend * t * t, ny = baseY - size * 0.72 * t;
            double nr = (9 - 3.5 * t) * u;
            Cap(b, px, py, pr, nx, ny, nr, 0, PalmBark, 0, 0, 10 * u, baseY - 1, seed);
            px = nx; py = ny; pr = nr; tx = nx; ty = ny;
        }
        // Kokosnüsse
        for (int k = 0; k < 3; k++)
        {
            double cxk = tx + (k - 1) * 6 * u, cyk = ty + 6 * u + (k == 1 ? 3 * u : 0);
            Cap(b, cxk, cyk, 5 * u, cxk, cyk + 0.5, 5 * u, 30, new[] { "Tiefbraun_1", "Erde_1", "Erde_2", "Erde_3" }, 0, 0, 0, 1e9, seed);
        }
        // Wedel: Mittelrippe mit Fiedern, hängt nach außen durch
        int fronds = 8;
        double a0 = rnd.NextDouble() * Math.PI;
        for (int f = 0; f < fronds; f++)
        {
            double a = a0 + f * Math.PI * 2 / fronds + (rnd.NextDouble() - 0.5) * 0.3;
            double dx = Math.Cos(a), dy = Math.Sin(a) * 0.5;
            bool front = Math.Sin(a) > 0;
            double z = 60 + Math.Sin(a) * 30, L = size * (0.36 + rnd.NextDouble() * 0.08);
            double bias = front ? 0.04 : -0.16;
            double qx = tx, qy = ty - 2 * u;
            for (int j = 1; j <= 18; j++)
            {
                double t = j / 18.0;
                double nx = tx + dx * L * t, ny = ty - 2 * u + dy * L * t - Math.Sin(t * Math.PI * 0.6) * L * 0.28 + t * t * L * 0.55;
                Cap(b, qx, qy, 1.8 * u, nx, ny, 1.2 * u, z + 2, PalmLeaf, bias - 0.1, 0, 0, 1e9, seed);
                double w = 16 * u * Math.Sin(Math.Min(1, t * 1.25) * Math.PI) + 2 * u;
                double tgx = nx - qx, tgy = ny - qy, tl = Math.Sqrt(tgx * tgx + tgy * tgy) + 1e-6; tgx /= tl; tgy /= tl;
                for (int s = -1; s <= 1; s += 2)
                {
                    double lx = -tgy * s, ly = tgx * s;                      // senkrecht zur Rippe
                    double ex = nx + (lx * 0.8 + tgx * 0.45) * w, ey = ny + (ly * 0.8 + tgy * 0.45) * w + w * 0.35;
                    double lb = bias + (ly < 0 ? 0.08 : -0.06);
                    Cap(b, nx, ny, 1.7 * u, ex, ey, 0.8 * u, z - t, PalmLeaf, lb, 0, 0, 1e9, seed + f);
                }
                qx = nx; qy = ny;
            }
        }
        return Finish(b, baseX, baseY, 1, 4);
    }
}
