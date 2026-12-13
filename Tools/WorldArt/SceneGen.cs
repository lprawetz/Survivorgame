using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

// Stilprobe: Wiese von schräg oben mit Bäumen, Büschen, Felsen und Schlagschatten.
// Alles wird in OKLab gemalt und erst am Ende auf die Spielpalette umgerechnet. Licht von oben links.
public static partial class SceneGen
{
    // ================= Farbe =================
    static double Lin(double c) { return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }
    public static double[] ToLab(Color c)
    {
        double r = Lin(c.R / 255.0), g = Lin(c.G / 255.0), b = Lin(c.B / 255.0);
        double l = Math.Pow(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b, 1 / 3.0);
        double m = Math.Pow(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b, 1 / 3.0);
        double s = Math.Pow(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b, 1 / 3.0);
        return new[] { 0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s, 1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s, 0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s };
    }
    static Dictionary<string, double[]> pal = new Dictionary<string, double[]>();
    static Dictionary<string, Color> palC = new Dictionary<string, Color>();
    static List<string> palNames = new List<string>();
    public static void LoadPalette(string gpl)
    {
        pal.Clear(); palC.Clear(); palNames.Clear();
        foreach (string line in File.ReadAllLines(gpl))
        {
            string[] p = line.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            int r, g, b; if (p.Length < 4 || !int.TryParse(p[0], out r) || !int.TryParse(p[1], out g) || !int.TryParse(p[2], out b)) continue;
            Color c = Color.FromArgb(r, g, b); palC[p[3]] = c; pal[p[3]] = ToLab(c); palNames.Add(p[3]);
        }
    }
    static double[] Ramp(string[] names, double s)
    {
        double f = Clamp01(s) * (names.Length - 1); int a = (int)Math.Floor(f); int b = Math.Min(names.Length - 1, a + 1); double t = f - a;
        double[] A = pal[names[a]], B = pal[names[b]];
        return new[] { A[0] + (B[0] - A[0]) * t, A[1] + (B[1] - A[1]) * t, A[2] + (B[2] - A[2]) * t };
    }
    static double[] Mix(double[] a, double[] b, double t) { return new[] { a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t }; }

    static readonly string[] LeafRamp = { "Gras_1", "Gras_2", "Gras_3", "Gras_4", "Gras_5", "Gras_6", "Gras_7" };
    static readonly string[] GroundRamp = { "Gras_2", "Gras_3", "Gras_4", "Gras_5", "Gras_6", "Gras_7" };
    static readonly string[] WoodRamp = { "Tiefbraun_1", "Erde_1", "Erde_2", "Erde_3", "Erde_4" };
    static readonly string[] RockRamp = { "Neutral_2", "Neutral_3", "Neutral_4", "Neutral_5", "Neutral_6", "Neutral_7" };
    static readonly string[] RockLight = { "Neutral_4", "Neutral_5", "Neutral_6", "Neutral_7" };

    // ================= Rauschen =================
    static double Hash(int x, int y, int s)
    {
        unchecked { int h = x * 374761393 + y * 668265263 + s * 1442695041; h = (h ^ (h >> 13)) * 1274126177; h ^= h >> 16; return (h & 0x7fffffff) / 2147483647.0; }
    }
    static double Sm(double t) { return t * t * (3 - 2 * t); }
    static double VNoise(double x, double y, int s)
    {
        int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y); double fx = x - xi, fy = y - yi;
        double a = Hash(xi, yi, s), b = Hash(xi + 1, yi, s), c = Hash(xi, yi + 1, s), d = Hash(xi + 1, yi + 1, s);
        double u = Sm(fx), v = Sm(fy);
        return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
    }
    static double Fbm(double x, double y, int s, int oct)
    {
        double sum = 0, amp = 0.5, f = 1, n = 0;
        for (int i = 0; i < oct; i++) { sum += amp * VNoise(x * f, y * f, s + i * 31); n += amp; amp *= 0.5; f *= 2; }
        return sum / n;
    }
    static double Clamp01(double v) { return v < 0 ? 0 : (v > 1 ? 1 : v); }
    static double SStep(double a, double b, double x) { return Sm(Clamp01((x - a) / (b - a))); }

    static readonly double LX = -0.52, LY = -0.68, LZ = 0.52;
    static double Dot(double nx, double ny, double nz)
    {
        double len = Math.Sqrt(LX * LX + LY * LY + LZ * LZ), nl = Math.Sqrt(nx * nx + ny * ny + nz * nz);
        if (nl < 1e-9) return 0;
        return (nx * LX + ny * LY + nz * LZ) / len / nl;
    }

    // ================= Sprite (Objekt) =================
    // Lab-Farbe je Pixel, Maske, Umriss; BaseX/BaseY = Fußpunkt im Sprite (für Y-Sortierung und Platzierung)
    public class Sprite
    {
        public int W, H; public double[][] Lab; public bool[] Outline; public int BaseX, BaseY;
        public double[] ShadowMask; public int ShX, ShY, ShW, ShH; // Bodenschatten relativ zum Fußpunkt
        public Sprite(int w, int h) { W = w; H = h; Lab = new double[w * h][]; Outline = new bool[w * h]; }
        // Umriss in der dunkleren Eigenfarbe: auf der Lichtseite (oben links) heller, unten rechts dunkel
        public void AddSelOut()
        {
            bool[] solid = new bool[W * H]; for (int i = 0; i < solid.Length; i++) solid[i] = Lab[i] != null;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x; if (solid[i]) continue;
                    double L = 0, A = 0, B = 0; int n = 0; bool lit = false;
                    int[] ox = { 1, -1, 0, 0 }, oy = { 0, 0, 1, -1 };
                    for (int k = 0; k < 4; k++)
                    {
                        int xx = x + ox[k], yy = y + oy[k]; if (xx < 0 || yy < 0 || xx >= W || yy >= H) continue;
                        int j = yy * W + xx; if (!solid[j]) continue;
                        L += Lab[j][0]; A += Lab[j][1]; B += Lab[j][2]; n++; if (k == 0 || k == 2) lit = true;
                    }
                    if (n == 0) continue;
                    bool shade = (x > 0 && solid[i - 1]) || (y > 0 && solid[i - W]);
                    double d = shade ? 0.20 : (lit ? 0.15 : 0.17);
                    Lab[i] = new[] { L / n - d, A / n * 1.1, B / n * 1.1 };
                }
        }
        public void AddOutline()
        {
            bool[] solid = new bool[W * H]; for (int i = 0; i < solid.Length; i++) solid[i] = Lab[i] != null;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x; if (solid[i]) continue;
                    if ((x > 0 && solid[i - 1]) || (x < W - 1 && solid[i + 1]) || (y > 0 && solid[i - W]) || (y < H - 1 && solid[i + W]))
                    { Outline[i] = true; Lab[i] = pal["Neutral_1"]; }
                }
        }
    }

    // ================= Baum / Busch =================
    class Seg { public double X0, Y0, R0, X1, Y1, R1, Z; public bool Root; }
    class Clump { public double X, Y, R, Z; }

    // K = Größenfaktor (1 = 160x200). bush = nur Krone, am Boden.
    public static Sprite Tree(int seed, double K, bool bush)
    {
        Random rnd = new Random(seed);
        int W = (int)(160 * K), H = (int)((bush ? 110 : 200) * K);
        const int EMPTY = 0, LEAF = 1, WOOD = 2, DEEP = 3, MOSS = 4;
        int[] mat = new int[W * H]; double[] shade = new double[W * H]; double[] hgt = new double[W * H];
        for (int i = 0; i < hgt.Length; i++) hgt[i] = -1e9;
        List<Seg> wood = new List<Seg>();
        double baseX = 80 * K, baseY = (bush ? 104 : 184) * K, topY = 118 * K;
        int branchStart = 0; double topX = baseX;
        if (!bush)
        {
            int steps = 10; double px = baseX, py = baseY, pr = 13.5 * K;
            double sway = (rnd.NextDouble() - 0.5) * 6;
            for (int i = 1; i <= steps; i++)
            {
                double t = i / (double)steps;
                double x = baseX + (3.0 * Math.Sin(t * 2.4 + 0.4) + sway * t) * K;
                double y = baseY - (baseY - topY) * t;
                double r = (13.5 - 7.5 * Math.Sqrt(t) + 1.0 * t) * K;
                wood.Add(new Seg { X0 = px, Y0 = py, R0 = pr, X1 = x, Y1 = y, R1 = r });
                px = x; py = y; pr = r;
            }
            topX = px;
            double[] rootAng = { 168, 136, 46, 12 }; double[] rootLen = { 22, 15, 16, 23 };
            for (int k = 0; k < 4; k++)
            {
                double a = (rootAng[k] + (rnd.NextDouble() - 0.5) * 14) * Math.PI / 180, len = rootLen[k] * K * (0.85 + rnd.NextDouble() * 0.3);
                double sx = baseX + Math.Cos(a) * 6 * K, sy = baseY - 9 * K, cx = sx, cy = sy, cr = 7.0 * K;
                for (int j = 1; j <= 4; j++)
                {
                    double t = j / 4.0;
                    double nx = sx + Math.Cos(a) * len * t + Math.Sin(t * 4 + k) * 0.8 * K;
                    double ny = sy + Math.Sin(a) * len * t * 0.45 + 9 * K * Math.Sin(t * Math.PI * 0.5);
                    double nr = 7.0 * K * (1 - 0.8 * t);
                    wood.Add(new Seg { X0 = cx, Y0 = cy, R0 = cr, X1 = nx, Y1 = ny, R1 = nr, Z = 2, Root = true });
                    cx = nx; cy = ny; cr = nr;
                }
            }
            Action<double, double, double, double, double, int> branch = null;
            branch = (x, y, ang, len, r, depth) =>
            {
                double x1 = x + Math.Cos(ang) * len, y1 = y + Math.Sin(ang) * len;
                wood.Add(new Seg { X0 = x, Y0 = y, R0 = r, X1 = x1, Y1 = y1, R1 = r * 0.6 });
                if (depth <= 0 || r < 1.2) return;
                for (int i = 0; i < 2; i++)
                {
                    double na = ang + (i == 0 ? -1 : 1) * (0.35 + rnd.NextDouble() * 0.35);
                    branch(x1, y1, na, len * (0.62 + rnd.NextDouble() * 0.15), r * 0.55, depth - 1);
                }
            };
            branchStart = wood.Count;
            branch(topX, topY + 6 * K, -Math.PI / 2 - 0.80, 26 * K, 5.5 * K, 2);
            branch(topX, topY + 4 * K, -Math.PI / 2 + 0.75, 27 * K, 5.5 * K, 2);
            branch(topX, topY, -Math.PI / 2 + 0.05, 28 * K, 6.0 * K, 2);
        }
        foreach (Seg s in wood)
        {
            double vx = s.X1 - s.X0, vy = s.Y1 - s.Y0, len2 = vx * vx + vy * vy, len = Math.Sqrt(len2);
            int x0 = (int)Math.Floor(Math.Min(s.X0 - s.R0, s.X1 - s.R1)) - 1, x1 = (int)Math.Ceiling(Math.Max(s.X0 + s.R0, s.X1 + s.R1)) + 1;
            int y0 = (int)Math.Floor(Math.Min(s.Y0 - s.R0, s.Y1 - s.R1)) - 1, y1 = (int)Math.Ceiling(Math.Max(s.Y0 + s.R0, s.Y1 + s.R1)) + 1;
            for (int y = Math.Max(0, y0); y <= Math.Min(H - 1, y1); y++)
                for (int x = Math.Max(0, x0); x <= Math.Min(W - 1, x1); x++)
                {
                    double px = x + 0.5 - s.X0, py = y + 0.5 - s.Y0;
                    double t = Clamp01((px * vx + py * vy) / len2);
                    double r = s.R0 + (s.R1 - s.R0) * t;
                    double qx = px - vx * t, qy = py - vy * t, d = Math.Sqrt(qx * qx + qy * qy);
                    if (d >= r) continue;
                    if (!s.Root && y > baseY - 3 * K) continue;
                    double nx = qx / r, ny = qy / r, nz = Math.Sqrt(Math.Max(0, 1 - nx * nx - ny * ny));
                    if (s.Root) { nz = nz * 0.8 + 0.2; ny -= 0.25; }
                    double h = s.Z + nz * r; int i = y * W + x;
                    if (h <= hgt[i]) continue; hgt[i] = h;
                    double diff = Dot(nx, ny, nz);
                    double along = t * len, across = (qx * -vy + qy * vx) / len / r;
                    double groove = Fbm(across * 3.4 + s.X0 * 0.1, along * 0.13 / K + s.Y0 * 0.05, 41, 3);
                    double sh = 0.30 + 0.62 * diff;
                    if (groove < 0.42) sh -= 0.40 * (0.42 - groove) / 0.42 + 0.14; else if (groove > 0.62) sh += 0.10 * diff + 0.04;
                    sh += (Hash(x, y, 3) - 0.5) * 0.10; sh -= SStep(0.75, 1.0, d / r) * 0.12;
                    int m = WOOD;
                    double moss = Fbm(x * 0.22 / K, y * 0.22 / K, 55, 3);
                    if (moss > 0.66 && ny < 0.2 && (s.Root || y > baseY - 16 * K) && diff > 0.25 && Hash(x, y, 9) < 0.8) m = MOSS;
                    mat[i] = m; shade[i] = Clamp01(sh);
                }
        }

        // Krone
        double CX = 80 * K, CY = (bush ? 62 : 80) * K, RX = (bush ? 62 : 68) * K, RY = (bush ? 40 : 58) * K;
        List<Clump> clumps = new List<Clump>();
        clumps.Add(new Clump { X = CX, Y = CY + 2 * K, R = (bush ? 30 : 42) * K, Z = 60 * K });
        int nCl = (int)((bush ? 26 : 46) * Math.Pow(K, 1.3));
        for (int i = 0; i < nCl; i++)
        {
            double a = rnd.NextDouble() * Math.PI * 2, rr = 0.35 + 0.62 * Math.Sqrt(rnd.NextDouble());
            double x = CX + Math.Cos(a) * RX * rr * 0.86, y = CY + Math.Sin(a) * RY * rr * 0.86;
            double r = (11 + rnd.NextDouble() * 9 + (1 - rr) * 6) * K * (bush ? 0.85 : 1);
            clumps.Add(new Clump { X = x, Y = y, R = r, Z = 80 * K + (y - CY) * 0.9 + rnd.NextDouble() * 8 * K });
        }
        int[] top = new int[W * H]; double[] cn = new double[W * H * 3]; double[] rim = new double[W * H]; double[] ch = new double[W * H];
        for (int i = 0; i < top.Length; i++) { top[i] = -1; ch[i] = -1e9; }
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                double best = -1e9; int bi = -1; double bdx = 0, bdy = 0, brr = 1;
                for (int c = 0; c < clumps.Count; c++)
                {
                    Clump k = clumps[c];
                    double dx = x + 0.5 - k.X, dy = y + 0.5 - k.Y;
                    if (Math.Abs(dx) > k.R * 1.1 || Math.Abs(dy) > k.R * 1.1) continue;
                    double ang = Math.Atan2(dy, dx);
                    double rr = k.R * (0.9 + 0.16 * VNoise(Math.Cos(ang) * 2.2 + c * 7.1, Math.Sin(ang) * 2.2, 11 + seed));
                    double d2 = dx * dx + dy * dy; if (d2 >= rr * rr) continue;
                    double h = k.Z + Math.Sqrt(rr * rr - d2);
                    if (h > best) { best = h; bi = c; bdx = dx; bdy = dy; brr = rr; }
                }
                if (bi < 0) continue;
                int i = y * W + x; double ddx = bdx / brr, ddy = bdy / brr, dd = Math.Sqrt(ddx * ddx + ddy * ddy);
                top[i] = bi; ch[i] = best; rim[i] = dd;
                cn[i * 3] = ddx; cn[i * 3 + 1] = ddy; cn[i * 3 + 2] = Math.Sqrt(Math.Max(0, 1 - dd * dd));
            }
        List<double[]> hl = new List<double[]>();
        for (int k = branchStart; k < wood.Count && hl.Count < 0 && !bush; k++)
        {
            Seg s = wood[k]; double mx = (s.X0 + s.X1) / 2, my = (s.Y0 + s.Y1) / 2;
            double gx0 = (mx - CX) / RX, gy0 = (my - CY) / RY;
            if (gx0 * gx0 + gy0 * gy0 > 0.55 || my < CY - 10 * K) continue;
            bool close = false; foreach (double[] o in hl) if (Math.Abs(o[0] - mx) + Math.Abs(o[1] - my) < 22 * K) close = true;
            if (close) continue;
            hl.Add(new[] { mx, my, (4.0 + rnd.NextDouble() * 2.0) * K });
        }
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x; if (top[i] < 0) continue;
                bool hole = false;
                for (int hI = 0; hI < hl.Count; hI++)
                {
                    double dx = x - hl[hI][0], dy = y - hl[hI][1];
                    double r = hl[hI][2] * (0.6 + 0.7 * VNoise(x * 0.45 / K, y * 0.45 / K, 77 + hI));
                    if (dx * dx * 0.8 + dy * dy * 1.3 < r * r) { hole = true; break; }
                }
                if (hole) { if (mat[i] == WOOD) shade[i] = 0.02 + shade[i] * 0.16; else { mat[i] = DEEP; shade[i] = 0; } continue; }
                double gx = (x - CX) / RX, gy = (y - CY) / RY, gz = Math.Sqrt(Math.Max(0, 1 - gx * gx - gy * gy)) + 0.35;
                double gd = Dot(gx, gy, gz), ld = Dot(cn[i * 3], cn[i * 3 + 1], cn[i * 3 + 2]);
                double ao = SStep(0.72, 1.0, rim[i]) * 0.30, sh = 0;
                for (int k = 2; k <= 10; k += 2)
                {
                    int sx = x - (int)Math.Round(k * 0.6 * K), sy = y - (int)Math.Round(k * 0.8 * K);
                    if (sx < 0 || sy < 0) break; int j = sy * W + sx;
                    if (top[j] >= 0 && top[j] != top[i] && ch[j] > ch[i] + k * 1.1 * K) { sh = 0.22; break; }
                }
                // Blätter: 3-px-Zellen, länglich und leicht gedreht
                int cx = (int)Math.Floor(x / 3.0), cy = (int)Math.Floor(y / 3.0); double leaf = 0;
                for (int oy = -1; oy <= 1; oy++)
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        int gxI = cx + ox, gyI = cy + oy;
                        double lx = gxI * 3 + 0.5 + Hash(gxI, gyI, 5 + seed) * 2.4, ly = gyI * 3 + 0.5 + Hash(gxI, gyI, 6 + seed) * 2.4;
                        double ddx = x + 0.5 - lx, ddy = y + 0.5 - ly, d = Math.Sqrt(ddx * ddx + ddy * ddy * 1.6);
                        if (d < 1.7) leaf = Math.Max(leaf, 1 - d / 1.7);
                    }
                double tex = (leaf - 0.35) * 0.16 + (Fbm(x * 0.18 / K, y * 0.18 / K, 21 + seed, 3) - 0.5) * 0.22;
                double s2 = 0.10 + 0.42 * gd + 0.40 * ld - ao - sh + tex;
                if (leaf > 0.6 && ld > 0.55 && gd > 0.35) s2 += 0.10;
                mat[i] = LEAF; shade[i] = Clamp01(s2);
            }
        int[] snap = (int[])mat.Clone();
        for (int y = 1; y < H - 1; y++)
            for (int x = 1; x < W - 1; x++)
            {
                int i = y * W + x; if (snap[i] != EMPTY) continue;
                int n = 0; double sum = 0;
                for (int oy = -1; oy <= 1; oy++) for (int ox = -1; ox <= 1; ox++) { int j = (y + oy) * W + x + ox; if (snap[j] == LEAF) { n++; sum += shade[j]; } }
                if (n >= 2 && Hash(x, y, 99 + seed) < 0.42 + 0.05 * n) { mat[i] = LEAF; shade[i] = Clamp01(sum / n + (Hash(x, y, 98) - 0.5) * 0.2); }
            }
        for (int x = 0; x < W; x++)
        {
            int bottom = -1;
            for (int y = 0; y < H; y++) if (mat[y * W + x] == LEAF || mat[y * W + x] == DEEP) bottom = y;
            if (bottom < 0) continue;
            for (int y = bottom + 1; y < Math.Min(H, bottom + (int)(22 * K)); y++)
            { int i = y * W + x; if (mat[i] == WOOD || mat[i] == MOSS) shade[i] *= 0.45 + 0.55 * ((y - bottom) / (22.0 * K)); }
        }
        Sprite sp = new Sprite(W, H);
        for (int i = 0; i < W * H; i++)
        {
            switch (mat[i])
            {
                case LEAF: sp.Lab[i] = Ramp(LeafRamp, shade[i]); break;
                case WOOD: sp.Lab[i] = Ramp(WoodRamp, shade[i]); break;
                case MOSS: sp.Lab[i] = Ramp(new[] { "Gras_2", "Gras_3", "Gras_4", "Gras_5" }, shade[i] * 0.85); break;
                case DEEP: sp.Lab[i] = new[] { pal["Gras_1"][0] - 0.06, pal["Gras_1"][1] * 0.7, pal["Gras_1"][2] * 0.7 }; break;
            }
        }
        sp.AddOutline();
        sp.BaseX = (int)baseX; sp.BaseY = (int)baseY;
        // Bodenschatten: Kronenumriss, flach gedrückt, nach unten rechts versetzt
        int sw = (int)(RX * 2.3), shh = (int)(RY * 1.15);
        sp.ShW = sw; sp.ShH = shh; sp.ShadowMask = new double[sw * shh];
        sp.ShX = (int)(-sw / 2 + 34 * K); sp.ShY = (int)(-shh / 2 + (bush ? 6 : 10) * K);
        for (int y = 0; y < shh; y++)
            for (int x = 0; x < sw; x++)
            {
                double dx = (x - sw / 2.0) / (sw / 2.0), dy = (y - shh / 2.0) / (shh / 2.0);
                double ang = Math.Atan2(dy, dx);
                double edge = 0.86 + 0.14 * VNoise(Math.Cos(ang) * 3 + seed, Math.Sin(ang) * 3, 61) + 0.05 * (Hash(x, y, 62) - 0.5);
                double d = Math.Sqrt(dx * dx + dy * dy);
                sp.ShadowMask[y * sw + x] = d < edge ? 1 : 0;
            }
        return sp;
    }

    // ================= Fels =================
    // Grundfläche rx*ry (Draufsicht), Höhe hz; erhöhte Punkte werden um hz*0.75 nach oben verschoben (Schrägsicht).
    public static Sprite Rock(int seed, double rx, double ry, double hz)
    {
        Random rnd = new Random(seed);
        int pad = 4, W = (int)(rx * 2) + pad * 2, H = (int)(ry * 2 + hz * 0.8) + pad * 2;
        double cx = W / 2.0, cy = H - pad - ry;   // Mittelpunkt der Grundfläche
        Sprite sp = new Sprite(W, H);
        double[] zb = new double[W * H]; for (int i = 0; i < zb.Length; i++) zb[i] = -1e9;
        // Facetten: Voronoi-Zellen auf der Grundfläche
        int nSeeds = 9 + (int)(rx / 8);
        double[] sxs = new double[nSeeds], sys = new double[nSeeds], snx = new double[nSeeds], sny = new double[nSeeds];
        Func<double, double, double> height = (fx, fy) =>
        {
            double dx = (fx - cx) / rx, dy = (fy - cy) / ry;
            double ang = Math.Atan2(dy, dx);
            double edge = 0.82 + 0.22 * VNoise(Math.Cos(ang) * 1.6 + seed, Math.Sin(ang) * 1.6, 71);
            double d = Math.Sqrt(dx * dx + dy * dy) / edge;
            if (d >= 1) return -1;
            double h = Math.Pow(1 - d * d, 0.55) * (0.85 + 0.3 * Fbm(fx * 0.05, fy * 0.05, 72 + seed, 2));
            // flache Kuppe oben (Felsplatte)
            return Math.Min(h, 0.92) * hz;
        };
        for (int k = 0; k < nSeeds; k++)
        {
            double a = rnd.NextDouble() * Math.PI * 2, r = Math.Sqrt(rnd.NextDouble()) * 0.85;
            sxs[k] = cx + Math.Cos(a) * rx * r; sys[k] = cy + Math.Sin(a) * ry * r;
            double e = 1.0, hx = height(sxs[k] + e, sys[k]) - height(sxs[k] - e, sys[k]), hy = height(sxs[k], sys[k] + e) - height(sxs[k], sys[k] - e);
            snx[k] = -hx * 0.9 + (rnd.NextDouble() - 0.5) * 1.1; sny[k] = -hy * 0.9 + (rnd.NextDouble() - 0.5) * 1.1;
        }
        double step = 0.5;
        for (double fy = cy - ry * 1.1; fy <= cy + ry * 1.1; fy += step)
            for (double fx = cx - rx * 1.1; fx <= cx + rx * 1.1; fx += step)
            {
                double h = height(fx, fy); if (h < 0) continue;
                double e = 0.8;
                double hx = (Math.Max(0, height(fx + e, fy)) - Math.Max(0, height(fx - e, fy))) / (2 * e);
                double hy = (Math.Max(0, height(fx, fy + e)) - Math.Max(0, height(fx, fy - e))) / (2 * e);
                // nächste und zweitnächste Facette
                int b1 = 0; double d1 = 1e9, d2 = 1e9; int b2 = 0;
                for (int k = 0; k < nSeeds; k++)
                {
                    double dx = fx - sxs[k], dy = (fy - sys[k]) * 1.3, d = dx * dx + dy * dy;
                    if (d < d1) { d2 = d1; b2 = b1; d1 = d; b1 = k; } else if (d < d2) { d2 = d; b2 = k; }
                }
                double nx = -hx * 0.25 + snx[b1], ny = -hy * 0.25 + sny[b1], nz = 1.0;
                // Schrägsicht: Flächen, die zum Betrachter (unten) zeigen, sind die Vorderwände
                double s = 0.20 + 0.85 * Dot(nx, ny, nz);
                double border = Math.Sqrt(d2) - Math.Sqrt(d1);
                bool crack = border < 1.1 && Hash(Math.Min(b1, b2), Math.Max(b1, b2), seed) < 0.55;
                if (crack) s -= 0.32; else if (border < 2.2 && Dot(nx, ny, nz) > 0.5) s += 0.08; // Kante im Licht
                s += (Fbm(fx * 0.35, fy * 0.35, 73 + seed, 2) - 0.5) * 0.12;
                s += (Hash((int)fx, (int)fy, 74) - 0.5) * 0.05;
                int px = (int)Math.Floor(fx), pyTop = (int)Math.Floor(fy - h * 0.75), pyGround = (int)Math.Floor(fy);
                // Spalte von der Oberfläche bis zum Boden füllen (Vorderwand), weiter vorne liegende Punkte überschreiben
                for (int py = pyTop; py <= pyGround; py++)
                {
                    if (px < 0 || py < 0 || px >= W || py >= H) continue;
                    int i = py * W + px; if (fy < zb[i]) continue; zb[i] = fy;
                    double ss = s;
                    if (py > pyTop) { ss = 0.30 + 0.20 * Dot(nx * 0.5, 1.0, 0.25) - (py - pyTop) / (hz * 0.75 + 1) * 0.12 + (snx[b1] < -0.2 ? 0.08 : 0); if (crack) ss -= 0.2; }
                    double lichen = Fbm(fx * 0.12, fy * 0.12, 75 + seed, 3);
                    double[] col = py == pyTop ? Ramp(RockLight, Clamp01((ss - 0.25) / 0.75)) : Ramp(RockRamp, ss);
                    if (py == pyTop && ss < 0.25) col = Ramp(RockRamp, 0.2 + ss);
                    if (py == pyTop && lichen > 0.68 && ss > 0.45) col = Mix(col, Ramp(new[] { "Gras_3", "Gras_4", "Gras_5" }, ss), 0.75);
                    sp.Lab[i] = col;
                }
            }
        sp.AddOutline();
        sp.BaseX = (int)cx; sp.BaseY = (int)(cy + ry * 0.6);
        int sw = (int)(rx * 2.4), shh = (int)(ry * 2.0);
        sp.ShW = sw; sp.ShH = shh; sp.ShadowMask = new double[sw * shh];
        sp.ShX = (int)(-sw / 2 + rx * 0.35); sp.ShY = (int)(-shh / 2 - ry * 0.35);
        for (int y = 0; y < shh; y++)
            for (int x = 0; x < sw; x++)
            {
                double dx = (x - sw / 2.0) / (sw / 2.0), dy = (y - shh / 2.0) / (shh / 2.0);
                sp.ShadowMask[y * sw + x] = dx * dx + dy * dy < 0.92 + 0.1 * VNoise(x * 0.1, y * 0.1, 76) ? 1 : 0;
            }
        return sp;
    }

    // ================= Schlagschatten aus der Silhouette =================
    // Jeder Punkt (Bodenposition gx/gy relativ zum Fußpunkt, Höhe h) wird in Lichtrichtung auf den Boden geworfen.
    public static double ShA = 0.36, ShB = 0.30;
    static void BuildShadow(Sprite sp, List<double[]> pts, int dil, int close)
    {
        if (pts.Count == 0) return;
        double minX = 1e9, minY = 1e9, maxX = -1e9, maxY = -1e9;
        foreach (double[] p in pts) { minX = Math.Min(minX, p[0]); maxX = Math.Max(maxX, p[0]); minY = Math.Min(minY, p[1]); maxY = Math.Max(maxY, p[1]); }
        int pad = dil + close + 2;
        int x0 = (int)Math.Floor(minX) - pad, y0 = (int)Math.Floor(minY) - pad;
        int w = (int)Math.Ceiling(maxX) - x0 + pad + 1, h = (int)Math.Ceiling(maxY) - y0 + pad + 1;
        bool[] m = new bool[w * h];
        foreach (double[] p in pts) { int x = (int)Math.Round(p[0]) - x0, y = (int)Math.Round(p[1]) - y0; m[y * w + x] = true; }
        for (int i = 0; i < dil + close; i++) m = Morph(m, w, h, true);
        for (int i = 0; i < close; i++) m = Morph(m, w, h, false);
        sp.ShX = x0; sp.ShY = y0; sp.ShW = w; sp.ShH = h; sp.ShadowMask = new double[w * h];
        for (int i = 0; i < m.Length; i++) sp.ShadowMask[i] = m[i] ? 1 : 0;
    }
    static bool[] Morph(bool[] m, int w, int h, bool dilate) { return Morph(m, w, h, dilate, false); }
    static bool[] Morph(bool[] m, int w, int h, bool dilate, bool diag)
    {
        bool[] o = new bool[m.Length];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool any = false, all = true;
                for (int oy = -1; oy <= 1; oy++)
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        if (ox != 0 && oy != 0 && !diag) continue;
                        int xx = x + ox, yy = y + oy; bool v = xx >= 0 && yy >= 0 && xx < w && yy < h && m[yy * w + xx];
                        any |= v; all &= v;
                    }
                o[y * w + x] = dilate ? any : all;
            }
        return o;
    }

    // ================= Baum 2: sichtbares Astgerüst, viele Blattbüschel =================
    class Clump2 { public double X, Y, RX, RY, Z; }
    static readonly string[] BarkRamp = { "Tiefbraun_1", "Stein_1", "Erde_1", "Stein_2", "Stein_3" };

    // size = Gesamthöhe in px. bush = kein Stamm, Büschel direkt am Boden.
    public static Sprite Tree2(int seed, double size, bool bush)
    {
        Random rnd = new Random(seed);
        double u = size / 300.0;
        int W = (int)((bush ? 520 : 360) * u), H = (int)(size + 24 * u);
        double baseX = W / 2.0, baseY = H - 14 * u;
        List<Seg> wood = new List<Seg>(); List<Clump2> cl = new List<Clump2>();
        Action<double, double, int, double> addClump = (x, y, depth, frontP) =>
        {
            if (NoLeaves) return;   // toter Baum: nur Äste
            double rx = (11 + rnd.NextDouble() * 8) * u * (depth == 0 ? 1.0 : 1.2) * (bush ? 1.6 : 1);
            double z = rnd.NextDouble() < frontP ? 0.55 + rnd.NextDouble() * 0.45 : rnd.NextDouble() * 0.45;
            cl.Add(new Clump2 { X = x, Y = y, RX = rx, RY = rx * (0.62 + rnd.NextDouble() * 0.15), Z = z });
        };
        Action<double, double, double, double, double, int> grow = null;
        grow = (x, y, ang, len, r, depth) =>
        {
            double bend = (rnd.NextDouble() - 0.5) * 0.5;
            double mx = x + Math.Cos(ang) * len * 0.5, my = y + Math.Sin(ang) * len * 0.5, a2 = ang + bend;
            double x1 = mx + Math.Cos(a2) * len * 0.5, y1 = my + Math.Sin(a2) * len * 0.5;
            double rm = Math.Max(0.7, r * 0.82), r1 = Math.Max(0.7, r * 0.66);
            wood.Add(new Seg { X0 = x, Y0 = y, R0 = r, X1 = mx, Y1 = my, R1 = rm });
            wood.Add(new Seg { X0 = mx, Y0 = my, R0 = rm, X1 = x1, Y1 = y1, R1 = r1 });
            if (depth <= 3) { addClump(x1, y1, depth, depth >= 2 ? 0.4 : (depth == 1 ? 0.55 : 0.7)); if (depth >= 1) { addClump(mx + (rnd.NextDouble() - 0.5) * 12 * u, my, depth, 0.35); addClump((mx + x1) / 2 + (rnd.NextDouble() - 0.5) * 14 * u, (my + y1) / 2, depth, 0.45); } }
            if (depth == 0)
            {
                int extra = 2 + rnd.Next(2);
                for (int e = 0; e < extra; e++)
                {
                    double ea = rnd.NextDouble() * Math.PI * 2, ed = (10 + rnd.NextDouble() * 6) * u;
                    addClump(x1 + Math.Cos(ea) * ed, y1 + Math.Sin(ea) * ed * 0.7, 0, 0.6);
                }
                return;
            }
            int n = rnd.NextDouble() < 0.3 ? 3 : 2;
            for (int k = 0; k < n; k++)
            {
                double spread = n == 2 ? (k == 0 ? -1 : 1) * (0.22 + rnd.NextDouble() * 0.30) : (k - 1) * (0.38 + rnd.NextDouble() * 0.15);
                double up = -Math.PI / 2, dev = a2 + spread - up;
                if (dev > 0.75) dev = 0.75; if (dev < -0.75) dev = -0.75;
                grow(x1, y1, up + dev * 0.85, len * (0.70 + rnd.NextDouble() * 0.12), r1 * 0.85, depth - 1);
            }
        };
        double topX = baseX, topY = baseY;
        if (!bush)
        {
            double forkY = baseY - size * 0.26, px = baseX, py = baseY, pr = 10 * u, lean = (rnd.NextDouble() - 0.5) * 16 * u;
            double lowX = 0, lowY = 0;
            for (int i = 1; i <= 8; i++)
            {
                double t = i / 8.0;
                double x = baseX + lean * t + Math.Sin(t * 3 + seed) * 3 * u, y = baseY - (baseY - forkY) * t, r = (10 - 3.5 * t) * u;
                wood.Add(new Seg { X0 = px, Y0 = py, R0 = pr, X1 = x, Y1 = y, R1 = r });
                px = x; py = y; pr = r;
                if (i == 5) { lowX = x; lowY = y; }
            }
            topX = px; topY = py;
            double[] rootAng = { 168, 140, 42, 10 }; double[] rootLen = { 18, 12, 13, 19 };
            for (int k = 0; k < 4; k++)
            {
                double a = (rootAng[k] + (rnd.NextDouble() - 0.5) * 14) * Math.PI / 180, len = rootLen[k] * u * (0.85 + rnd.NextDouble() * 0.3);
                double sx = baseX + Math.Cos(a) * 5 * u, sy = baseY - 8 * u, cx = sx, cy = sy, cr = 5.5 * u;
                for (int j = 1; j <= 4; j++)
                {
                    double t = j / 4.0;
                    double nx = sx + Math.Cos(a) * len * t, ny = sy + Math.Sin(a) * len * t * 0.45 + 8 * u * Math.Sin(t * Math.PI * 0.5);
                    double nr = 5.5 * u * (1 - 0.8 * t);
                    wood.Add(new Seg { X0 = cx, Y0 = cy, R0 = cr, X1 = nx, Y1 = ny, R1 = nr, Z = 2, Root = true });
                    cx = nx; cy = ny; cr = nr;
                }
            }
            grow(topX, topY, -Math.PI / 2 - 0.40 - rnd.NextDouble() * 0.15, size * 0.18, 6.5 * u, 4);
            grow(topX, topY, -Math.PI / 2 + 0.38 + rnd.NextDouble() * 0.15, size * 0.17, 6.0 * u, 4);
            grow(topX, topY, -Math.PI / 2 + (rnd.NextDouble() - 0.5) * 0.2, size * 0.21, 6.5 * u, 4);
            double side = rnd.NextDouble() < 0.5 ? -1 : 1;
            grow(lowX, lowY, -Math.PI / 2 + side * 1.05, size * 0.12, 3.5 * u, 3);
        }
        else
        {
            for (int k = 0; k < 4; k++)
                grow(baseX + (k - 1.5) * 8 * u, baseY - 2 * u, -Math.PI / 2 + (k - 1.5) * 0.45, size * 0.16, 2.6 * u, 2);
        }

        // --- Holz rendern ---
        int N = W * H;
        bool[] isWood = new bool[N]; double[] wShade = new double[N]; double[] wH = new double[N];
        for (int i = 0; i < N; i++) wH[i] = -1e9;
        foreach (Seg s in wood)
        {
            double vx = s.X1 - s.X0, vy = s.Y1 - s.Y0, len2 = vx * vx + vy * vy, len = Math.Sqrt(len2);
            if (len < 1e-6) continue;
            int x0 = (int)Math.Floor(Math.Min(s.X0 - s.R0, s.X1 - s.R1)) - 1, x1 = (int)Math.Ceiling(Math.Max(s.X0 + s.R0, s.X1 + s.R1)) + 1;
            int y0 = (int)Math.Floor(Math.Min(s.Y0 - s.R0, s.Y1 - s.R1)) - 1, y1 = (int)Math.Ceiling(Math.Max(s.Y0 + s.R0, s.Y1 + s.R1)) + 1;
            for (int y = Math.Max(0, y0); y <= Math.Min(H - 1, y1); y++)
                for (int x = Math.Max(0, x0); x <= Math.Min(W - 1, x1); x++)
                {
                    double px = x + 0.5 - s.X0, py = y + 0.5 - s.Y0;
                    double t = Clamp01((px * vx + py * vy) / len2);
                    double r = Math.Max(0.55, s.R0 + (s.R1 - s.R0) * t);
                    double qx = px - vx * t, qy = py - vy * t, d = Math.Sqrt(qx * qx + qy * qy);
                    if (d >= r) continue;
                    if (!s.Root && y > baseY - 3 * u) continue;
                    double nx = qx / r, ny = qy / r, nz = Math.Sqrt(Math.Max(0, 1 - nx * nx - ny * ny));
                    if (s.Root) { nz = nz * 0.8 + 0.2; ny -= 0.25; }
                    double h = s.Z + nz * r; int i = y * W + x;
                    if (h <= wH[i]) continue; wH[i] = h;
                    double diff = Dot(nx, ny, nz);
                    double across = (qx * -vy + qy * vx) / len / r;
                    double groove = Fbm(across * 3.0 + s.X0 * 0.1, t * len * 0.13 / u + s.Y0 * 0.05, 41, 3);
                    double sh = 0.28 + 0.60 * diff;
                    if (r > 2.5 * u) { if (groove < 0.42) sh -= 0.35 * (0.42 - groove) / 0.42 + 0.10; else if (groove > 0.62) sh += 0.08; }
                    sh += (Hash(x, y, 3) - 0.5) * 0.08;
                    isWood[i] = true; wShade[i] = Clamp01(sh);
                }
        }

        // --- Büschel: oberstes Büschel je Pixel ---
        int[] cid = new int[N]; double[] dep = new double[N], ndx = new double[N], ndy = new double[N], nd = new double[N];
        for (int i = 0; i < N; i++) { cid[i] = -1; dep[i] = isWood[i] ? 50 : -1e9; }
        for (int c = 0; c < cl.Count; c++)
        {
            Clump2 k = cl[c];
            int bx0 = (int)(k.X - k.RX * 1.3), bx1 = (int)(k.X + k.RX * 1.3) + 1, by0 = (int)(k.Y - k.RY * 1.3), by1 = (int)(k.Y + k.RY * 1.3) + 1;
            for (int y = Math.Max(0, by0); y <= Math.Min(H - 1, by1); y++)
                for (int x = Math.Max(0, bx0); x <= Math.Min(W - 1, bx1); x++)
                {
                    double dx = (x + 0.5 - k.X) / k.RX, dy = (y + 0.5 - k.Y) / k.RY, d = Math.Sqrt(dx * dx + dy * dy);
                    if (d > 1.3) continue;
                    double ca = d > 1e-6 ? dx / d : 1, sa = d > 1e-6 ? dy / d : 0;
                    double edge = 0.84 + 0.14 * VNoise(ca * 1.8 + c * 3.7, sa * 1.8, 11 + seed)
                                       + 0.16 * VNoise(ca * 5.5 + c * 1.3, sa * 5.5, 12 + seed)
                                       + 0.18 * (VNoise(ca * 13 + c, sa * 13, 13 + seed) - 0.5);
                    if (d >= edge) continue;
                    double dv = k.Z * 100 + (1 - d / edge) * 8;
                    int i = y * W + x;
                    if (dv <= dep[i]) continue;
                    dep[i] = dv; cid[i] = c; ndx[i] = dx / edge; ndy[i] = dy / edge; nd[i] = d / edge;
                }
        }
        // Krone schließen: kleine Lücken innen werden dunkles Blattinneres
        bool[] leafM = new bool[N]; for (int i = 0; i < N; i++) leafM[i] = cid[i] >= 0;
        bool[] closed = leafM; int cr2 = Math.Max(2, (int)(6 * u));
        for (int i = 0; i < cr2; i++) closed = Morph(closed, W, H, true, (i & 1) == 1);
        for (int i = 0; i < cr2; i++) closed = Morph(closed, W, H, false, (i & 1) == 1);
        // Kronenrahmen für globale Beleuchtung
        double cminX = 1e9, cmaxX = -1e9, cminY = 1e9, cmaxY = -1e9;
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (leafM[y * W + x]) { cminX = Math.Min(cminX, x); cmaxX = Math.Max(cmaxX, x); cminY = Math.Min(cminY, y); cmaxY = Math.Max(cmaxY, y); }
        double ccx = (cminX + cmaxX) / 2, ccy = (cminY + cmaxY) / 2, crx = (cmaxX - cminX) / 2 + 1, cry = (cmaxY - cminY) / 2 + 1;

        Sprite sp = new Sprite(W, H);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x;
                if (cid[i] >= 0)
                {
                    Clump2 k = cl[cid[i]];
                    double nx = ndx[i], ny = ndy[i] - 0.1, nz = Math.Sqrt(Math.Max(0, 1 - nd[i] * nd[i])) + 0.25;
                    double ld = Dot(nx, ny, nz);
                    double gx = (x - ccx) / crx, gy = (y - ccy) / cry, gr = Math.Sqrt(gx * gx + gy * gy);
                    if (gr > 0.98) { gx *= 0.98 / gr; gy *= 0.98 / gr; }
                    double gd = Dot(gx, gy, Math.Sqrt(Math.Max(0, 1 - gx * gx - gy * gy)) + 0.3);
                    double s = 0.27 + 0.24 * ld + 0.36 * gd;
                    double ang = Math.Atan2(ndy[i], ndx[i]);   // gebogene Pinselstriche entlang der Büschelform
                    s += (Fbm(Math.Cos(ang) * 1.6 + cid[i] * 5.3, Math.Sin(ang) * 1.6 + nd[i] * 7.0, 23 + seed, 3) - 0.5) * 0.30;
                    s -= 0.20 * SStep(0.30, 0.95, ndy[i]);           // dunkle Unterseite
                    s -= SStep(0.85, 1.0, nd[i]) * 0.08;
                    if (k.Z < 0.5) s -= 0.16 + (0.5 - k.Z) * 0.2;   // hintere Büschel
                    for (int q = 3; q <= 12; q += 3)                 // Schatten von höheren Büscheln Richtung Licht
                    {
                        int sx = x - (int)Math.Round(q * 0.6), sy = y - (int)Math.Round(q * 0.8);
                        if (sx < 0 || sy < 0) break; int j = sy * W + sx;
                        if (cid[j] >= 0 && cid[j] != cid[i] && dep[j] > dep[i] + 6) { s -= 0.16 * (1 - q / 15.0) * (0.5 + VNoise(x * 0.2, y * 0.2, 31)); break; }
                    }
                    // Blätter: längliche Formen in 4x3-Zellen
                    int gxI = (int)Math.Floor(x / 6.0), gyI = (int)Math.Floor(y / 5.0); double leaf = 0, loff = -0.03;
                    for (int oy = -1; oy <= 1; oy++)
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            int ax = gxI + ox, ay = gyI + oy;
                            double lx = ax * 6 + 0.5 + Hash(ax, ay, 5 + seed) * 5.5, ly = ay * 5 + 0.5 + Hash(ax, ay, 6 + seed) * 4.5;
                            double an = (0.15 + Hash(ax, ay, 7 + seed) * 0.7) * Math.PI * 0.5 - 0.2, ddx = x + 0.5 - lx, ddy = y + 0.5 - ly;
                            double a1 = (ddx * Math.Cos(an) + ddy * Math.Sin(an)) / 3.6, a2 = (-ddx * Math.Sin(an) + ddy * Math.Cos(an)) / 1.7;
                            double dd = Math.Sqrt(a1 * a1 + a2 * a2); if (dd < 1 && 1 - dd > leaf) { leaf = 1 - dd; loff = (Hash(ax, ay, 8 + seed) - 0.35) * 0.30; }
                        }
                    s += loff * 0.7 * (0.3 + Clamp01(ld + gd));
                    sp.Lab[i] = Ramp(LeafOverride ?? LeafRamp, Clamp01(s));
                }
                else if (isWood[i])
                {
                    double s = wShade[i];
                    if (closed[i]) s = s * 0.5; else if (y < cmaxY + 6 * u) s = s * 0.75;      // im Kronenschatten
                    sp.Lab[i] = Ramp(BarkOverride ?? BarkRamp, Clamp01(s));
                }
                else if (closed[i] && Enclosed(leafM, W, H, x, y, (int)(14 * u)))
                    sp.Lab[i] = new[] { pal["Gras_1"][0] - 0.03, pal["Gras_1"][1] * 0.8, pal["Gras_1"][2] * 0.8 };
            }
        // einzelne Blätter am Rand
        double[][] snap = (double[][])sp.Lab.Clone();
        for (int y = 1; y < H - 1; y++)
            for (int x = 1; x < W - 1; x++)
            {
                int i = y * W + x; if (snap[i] != null) continue;
                int n = 0; for (int oy = -1; oy <= 1; oy++) for (int ox = -1; ox <= 1; ox++) { int j = (y + oy) * W + x + ox; if (cid[j] >= 0 && cl[cid[j]].Z >= 0.5) n++; }
                if (n >= 2 && Hash(x, y, 99 + seed) < 0.30 + 0.05 * n) sp.Lab[i] = Ramp(LeafOverride ?? LeafRamp, 0.35 + Hash(x, y, 98) * 0.25);
            }
        // Schatten-Punkte (vor dem Umriss sammeln)
        List<double[]> pts = new List<double[]>();
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                if (sp.Lab[y * W + x] == null) continue;
                double hh = Math.Max(0, baseY - y);
                pts.Add(new[] { x - baseX + hh * ShA, hh * ShB * (bush ? 1.0 : 1.0) });
            }
        sp.AddSelOut();
        sp.BaseX = (int)baseX; sp.BaseY = (int)baseY;
        BuildShadow(sp, pts, 1, 5);
        return sp;
    }

    static bool Enclosed(bool[] m, int w, int h, int x, int y, int r)
    {
        int[] dx = { 1, -1, 0, 0, 1, -1, 1, -1 }, dy = { 0, 0, 1, -1, 1, 1, -1, -1 };
        for (int d = 0; d < 8; d++)
        {
            bool hit = false;
            for (int k = 1; k <= r && !hit; k++) { int xx = x + dx[d] * k, yy = y + dy[d] * k; if (xx < 0 || yy < 0 || xx >= w || yy >= h) break; hit = m[yy * w + xx]; }
            if (!hit) return false;
        }
        return true;
    }

    // ================= Fels 2: konvexe Facetten, echte Schrägsicht =================
    class Chunk { public double CX, CY, RX, RY, HZ; public List<double[]> Planes = new List<double[]>(); public List<double[]> Tops = new List<double[]>(); }

    public static Sprite Rock2(int seed, double rx, double ry, double hz)
    {
        Random rnd = new Random(seed);
        const double K = 0.8;
        int pad = 6, W = (int)(rx * 2.8) + pad * 2, H = (int)(ry * 2.8 + hz * K) + pad * 2;
        double cx = W / 2.0, cy = H - pad - ry * 1.35;
        List<Chunk> chunks = new List<Chunk>();
        int nCh = 1 + (rx > 25 ? 1 + rnd.Next(2) : rnd.Next(2));
        for (int c = 0; c < nCh; c++)
        {
            Chunk ch = new Chunk();
            if (c == 0) { ch.CX = cx; ch.CY = cy; ch.RX = rx; ch.RY = ry; ch.HZ = hz; }
            else
            {
                double a = rnd.NextDouble() * Math.PI * 2, f = 0.45 + rnd.NextDouble() * 0.2;
                ch.CX = cx + Math.Cos(a) * rx * 0.65; ch.CY = cy + Math.Sin(a) * ry * 0.5;
                ch.RX = rx * f; ch.RY = ry * f; ch.HZ = hz * (0.45 + rnd.NextDouble() * 0.3);
            }
            int n = 8 + rnd.Next(4);
            for (int i = 0; i < n; i++)
            {
                double th = 2 * Math.PI * i / n + (rnd.NextDouble() - 0.5) * 0.5;
                ch.Planes.Add(new[] { Math.Cos(th), Math.Sin(th), 0.9 + rnd.NextDouble() * 1.1, 0.85 + rnd.NextDouble() * 0.2 });
            }
            for (int i = 0; i < 3; i++)
            {
                double th = rnd.NextDouble() * Math.PI * 2;
                ch.Tops.Add(new[] { Math.Cos(th), Math.Sin(th), 0.15 + rnd.NextDouble() * 0.25, 0.66 + rnd.NextDouble() * 0.18 });
            }
            chunks.Add(ch);
        }
        Func<double, double, double> Hf = (x, y) =>
        {
            double best = -1;
            foreach (Chunk ch in chunks)
            {
                double uu = (x - ch.CX) / ch.RX, vv = (y - ch.CY) / ch.RY, h = 1e9;
                foreach (double[] p in ch.Planes) h = Math.Min(h, ch.HZ * p[2] * (p[3] - (uu * p[0] + vv * p[1])));
                foreach (double[] p in ch.Tops) h = Math.Min(h, ch.HZ * (p[3] - p[2] * (uu * p[0] + vv * p[1])));
                if (h > best) best = h;
            }
            if (best > 0) best += (Fbm(x * 0.12, y * 0.12, 81 + seed, 2) - 0.5) * hz * 0.02;
            return best;
        };
        Sprite sp = new Sprite(W, H);
        double[] hitH = new double[W * H], hitF = new double[W * H];
        List<double[]> pts = new List<double[]>();
        double fyFront = cy + ry * 1.45, fyBack = cy - ry * 1.45;
        for (int py = 0; py < H; py++)
            for (int px = 0; px < W; px++)
            {
                double fx = px + 0.5, sy = py + 0.5, hit = double.NaN, hh = 0;
                for (double fy = fyFront; fy >= Math.Max(fyBack, sy - 0.5); fy -= 0.33)
                {
                    double h = Hf(fx, fy); if (h <= 0) continue;
                    if (fy - h * K <= sy) { hit = fy; hh = h; break; }
                }
                if (double.IsNaN(hit)) continue;
                int i = py * W + px;
                double e = 0.75;
                double hx = (Math.Max(0, Hf(fx + e, hit)) - Math.Max(0, Hf(fx - e, hit))) / (2 * e);
                double hy = (Math.Max(0, Hf(fx, hit + e)) - Math.Max(0, Hf(fx, hit - e))) / (2 * e);
                double nx = -hx, ny = -hy, nz = 1, nl = Math.Sqrt(nx * nx + ny * ny + 1);
                double dot = Dot(nx, ny, nz);
                double wrap = Clamp01((dot + 0.35) / 1.35); double s = 0.15 + 0.95 * wrap + 0.06 * Math.Max(0, ny / nl);   // Grünreflex unten
                double ra = 0.5;  // Pinselstriche schräg über die Facetten
                s += (Fbm((fx * Math.Cos(ra) + hit * Math.Sin(ra)) * 0.07, (-fx * Math.Sin(ra) + hit * Math.Cos(ra) - hh) * 0.40, 89 + seed, 3) - 0.5) * 0.16;
                s += (Fbm(fx * 0.12, (hit - hh) * 0.12, 82 + seed, 2) - 0.5) * 0.05;

                double[] col = Ramp(RockOverride ?? RockRamp, Clamp01(s));
                if (s > 0.72) col = Mix(col, pal["Erde_5"], 0.25 * SStep(0.72, 0.95, s));      // warmes Licht
                else if (s < 0.40) col = Mix(col, pal["Kuehlgrau_3"], 0.25 * SStep(0.40, 0.15, s));  // kühler Schatten
                if (Cracks != null && Math.Abs(Fbm(fx * 0.05, hit * 0.05, 91 + seed, 3) - 0.5) < 0.018 && ny / nl > -0.2)
                    col = Ramp(Cracks, Clamp01(0.5 + (Fbm(fx * 0.2, hit * 0.2, 92, 2) - 0.5) * 2));
                else if (TopRamp != null && nz / nl > 0.80 && Fbm(fx * 0.08, hit * 0.08, 86 + seed, 3) > TopAmount)
                    col = Ramp(TopRamp, Clamp01(s));
                else if (TopRamp == null && !NoMoss && nz / nl > 0.85 && Fbm(fx * 0.08, hit * 0.08, 86 + seed, 3) > 0.62)
                    col = Ramp(new[] { "Gras_3", "Gras_4", "Gras_5", "Gras_6" }, Clamp01(s - 0.1));
                sp.Lab[i] = col; hitH[i] = hh; hitF[i] = hit;
            }
        sp.BaseX = (int)cx; sp.BaseY = (int)(cy + ry * 0.5);
        for (int i = 0; i < W * H; i++)
            if (sp.Lab[i] != null) pts.Add(new[] { (i % W) + 0.5 - sp.BaseX + hitH[i] * ShA, hitF[i] - sp.BaseY + hitH[i] * ShB });
        sp.AddSelOut();
        // Grashalme vor dem Fuß
        for (int x = 0; x < W; x++)
        {
            int bottom = -1;
            for (int y = 0; y < H; y++) if (sp.Lab[y * W + x] != null) bottom = y;
            if (NoBlades || bottom < 0 || Hash(x, 7, 87 + seed) > 0.35) continue;
            int len = 2 + (int)(Hash(x, 8, 88 + seed) * 4);
            for (int k = 0; k < len; k++)
            {
                int y = bottom + 1 - k; if (y < 0 || y >= H) continue;
                int i = y * W + x; sp.Lab[i] = Ramp(BladeRamp ?? GroundRamp, 0.25 + 0.45 * k / (double)len); sp.Outline[i] = false;
            }
        }
        BuildShadow(sp, pts, 1, 2);
        return sp;
    }

    // ================= Biomübergang =================
    static readonly string[] ForestRamp = { "Gras_1", "Gras_2", "Gras_3", "Gras_4", "Gras_5" };
    static readonly string[] LitterRamp = { "Tiefbraun_1", "Erde_1", "Stein_2", "Erde_2", "Stein_3" };
    static readonly string[] SandRamp = { "Stein_2", "Stein_3", "Erde_4", "Erde_5", "Neutral_6" };
    static double[] RampP(string[] names, double s) { return pal[names[(int)Math.Round(Clamp01(s) * (names.Length - 1))]]; }   // nur Rampenfarben, keine Zwischentöne
    static readonly string[] DryGrassRamp = { "Stein_1", "Stein_2", "Stein_3", "Gras_6" };
    public static readonly string[] DryLeafRamp = { "Tiefbraun_1", "Stein_1", "Stein_2", "Stein_3", "Gras_6", "Gras_7" };
    public static string[] LeafOverride;        // andere Blattfarben (z. B. Dornbusch), null = Standard
    public static int[] BiomeMap;               // je Pixel 0 Wiese, 1 Wald, 2 Halbwüste

    // Weiche Biomachse 0..1 (links Wiese, Mitte Wald, rechts Halbwüste), großräumig verbogen (Domain Warping)
    static double BiomeTAt(double x, double y)
    {
        double wx = x + (Fbm(x * 0.0022, y * 0.0022, 301, 3) - 0.5) * 760;
        return wx / SW;
    }
    // Harte Grenze je Pixel, aber mit Pinselstrich-Rauschen verschoben: die Böden greifen ineinander
    public static void MakeTransition()
    {
        BiomeMap = new int[SW * SH];
        double sa = Math.Cos(-0.35), sb = Math.Sin(-0.35);
        for (int y = 0; y < SH; y++)
            for (int x = 0; x < SW; x++)
            {
                double u = x * sa - y * sb, v = x * sb + y * sa;
                double st = (Fbm(u * 0.010, v * 0.05, 302, 3) - 0.5) * 0.34 + (Fbm(u * 0.035, v * 0.18, 303, 2) - 0.5) * 0.06;
                double t = BiomeTAt(x, y) + st;
                BiomeMap[y * SW + x] = t < 0.36 ? 0 : (t < 0.64 ? 1 : 2);
            }
    }
    // Objekte nach weichen Biomgewichten verteilen: Bäume dünnen am Waldrand aus, Büsche säumen ihn
    public static List<Placed> PlaceTransition(int seed, List<Sprite> trees, List<Sprite> bushes, List<Sprite> dry, List<Sprite> rocks, int keepX, int keepY)
    {
        Random rnd = new Random(seed);
        List<Placed> list = new List<Placed>(); List<double[]> taken = new List<double[]>();
        int cell = 72;
        for (int gy = 40; gy < SH + 140; gy += cell)
            for (int gx = -20; gx < SW + 20; gx += cell)
            {
                double x = gx + rnd.NextDouble() * cell, y = gy + rnd.NextDouble() * cell, r = rnd.NextDouble();
                int pick = rnd.Next(1000);
                double t = BiomeTAt(x, y);
                double forest = SStep(0.24, 0.46, t) * (1 - SStep(0.56, 0.80, t));
                double meadow = 1 - SStep(0.27, 0.40, t), desert = SStep(0.60, 0.74, t);
                double edge = 4 * forest * (1 - forest);
                double pTree = forest * 0.55 + meadow * 0.02;
                double pBush = pTree + edge * 0.35 + meadow * 0.04 + forest * 0.10;
                double pDry = pBush + desert * 0.22 + edge * desert * 0.2;
                double pRock = pDry + 0.025 + desert * 0.10;
                if (Math.Abs(x - keepX) < 110 && Math.Abs(y - keepY) < 70) continue;
                Sprite s = null; double rad = 0;
                if (r < pTree) { s = trees[pick % trees.Count]; rad = 62; }
                else if (r < pBush) { s = bushes[pick % bushes.Count]; rad = 30; }
                else if (r < pDry) { s = dry[pick % dry.Count]; rad = 26; }
                else if (r < pRock) { s = rocks[pick % rocks.Count]; rad = 26; }
                if (s == null) continue;
                bool ok = true;
                foreach (double[] q in taken) { double dx = q[0] - x, dy = (q[1] - y) * 1.4; if (dx * dx + dy * dy < (rad + q[2]) * (rad + q[2]) * 0.8) { ok = false; break; } }
                if (!ok) continue;
                taken.Add(new[] { x, y, rad });
                list.Add(new Placed { S = s, X = (int)x, Y = (int)y });
            }
        return list;
    }

    // ================= Szene =================
    public class Placed { public Sprite S; public int X, Y; }   // X/Y = Fußpunkt in der Szene
    public static int SW = 1152, SH = 648;

    public static Bitmap Compose(List<Placed> objs, Bitmap figure, int figX, int figY, double dither, out Dictionary<string, int> usage)
    {
        double[][] lab = new double[SW * SH][]; bool[] fixedPx = new bool[SW * SH]; Color[] fixedC = new Color[SW * SH];
        double[] shadow = new double[SW * SH];
        foreach (Placed p in objs)
            for (int y = 0; y < p.S.ShH; y++)
                for (int x = 0; x < p.S.ShW; x++)
                {
                    int sx = p.X + p.S.ShX + x, sy = p.Y + p.S.ShY + y;
                    if (sx < 0 || sy < 0 || sx >= SW || sy >= SH) continue;
                    double m = p.S.ShadowMask[y * p.S.ShW + x]; if (m > shadow[sy * SW + sx]) shadow[sy * SW + sx] = m;
                }
        // Figur wirft auch einen kleinen Schatten
        if (figure != null)
            for (int y = -9; y <= 9; y++) for (int x = -26; x <= 26; x++)
                {
                    int sx = figX + x + 10, sy = figY + y - 2; if (sx < 0 || sy < 0 || sx >= SW || sy >= SH) continue;
                    if (x * x / 676.0 + y * y / 81.0 < 1) shadow[sy * SW + sx] = 1;
                }
        // Boden: Biom je Pixel aus BiomeMap (0 Wiese, 1 Waldboden, 2 Halbwüste); ohne Karte überall Wiese
        double sa = Math.Cos(-0.35), sb = Math.Sin(-0.35);
        for (int y = 0; y < SH; y++)
            for (int x = 0; x < SW; x++)
            {
                int i = y * SW + x, b = BiomeMap == null ? 0 : BiomeMap[i];
                double bt = BiomeMap == null ? 0 : BiomeTAt(x, y);   // weiche Achse für Vorlauf an den Grenzen
                double u = x * sa - y * sb, v = x * sb + y * sa;           // Strichrichtung leicht schräg
                double big = Fbm(x * 0.004, y * 0.004, 201, 3);             // große helle/dunkle Flächen
                double strokes = Fbm(u * 0.035, v * 0.16, 202, 3);          // lange Pinselstriche
                double fine = Fbm(u * 0.11, v * 0.5, 203, 2);
                double sh = shadow[i];
                if (b == 0)
                {
                    double s = 0.52 + (big - 0.5) * 0.36 + (strokes - 0.5) * 0.10 + (fine - 0.5) * 0.05 - sh * 0.30 - 0.12 * SStep(0.26, 0.37, bt);
                    lab[i] = Ramp(GroundRamp, s);
                }
                else if (b == 1)
                {
                    double s = 0.46 + (big - 0.5) * 0.30 + (strokes - 0.5) * 0.12 + (fine - 0.5) * 0.05 - sh * 0.24;
                    lab[i] = Ramp(ForestRamp, s);
                    double litter = Fbm(u * 0.02, v * 0.07, 204, 3);       // Laub- und Erdflecken
                    double lt = 0.60 - 0.22 * SStep(0.54, 0.68, bt);
                    if (litter > lt) lab[i] = Ramp(LitterRamp, s + (litter - lt) * 0.8 - 0.05);
                }
                else
                {
                    double dry = Fbm(u * 0.025, v * 0.10, 205, 3);         // trockene Grasinseln auf Sand
                    double s = 0.66 + (big - 0.5) * 0.30 + (strokes - 0.5) * 0.12 + (fine - 0.5) * 0.05;
                    double dt = 0.50 - 0.30 * (1 - SStep(0.62, 0.78, bt));
                    if (dry > dt) lab[i] = RampP(DryGrassRamp, s - 0.12 - sh * 0.35);
                    else lab[i] = RampP(SandRamp, s - 0.04 - sh * 0.30);
                }
            }
        // Grashalme: kurze Striche, dunkler Fuß, helle Spitze (im Schatten gedämpft)
        Random rnd = new Random(5);
        double area = SW * SH / (1152.0 * 648.0);
        for (int n = 0; n < (int)(2600 * area); n++)
        {
            int x0 = rnd.Next(SW), y0 = rnd.Next(SH); int len = 3 + rnd.Next(4); double lean = (rnd.NextDouble() - 0.3) * 0.8;
            int b = BiomeMap == null ? 0 : BiomeMap[y0 * SW + x0];
            if (b == 2 && rnd.NextDouble() > 0.35) continue;
            string[] ramp = b == 0 ? GroundRamp : (b == 1 ? ForestRamp : DryGrassRamp);
            double sh = shadow[y0 * SW + x0];
            for (int k = 0; k < len; k++)
            {
                int x = x0 + (int)Math.Round(lean * k), y = y0 - k; if (x < 0 || y < 0 || x >= SW || y >= SH) continue;
                double t = k / (double)(len - 1);
                double s = 0.30 + 0.50 * t - sh * 0.32 + (Fbm(x * 0.004, y * 0.004, 201, 3) - 0.5) * 0.25;
                lab[y * SW + x] = Ramp(ramp, s);
            }
        }
        // Blumen in kleinen Gruppen, nur in der Sonne
        string[] flowers = { "Neutral_7", "Bernstein_5", "Haut_4", "Neutral_7" };
        for (int g = 0; g < (int)(34 * area); g++)
        {
            int cx = rnd.Next(SW), cy = rnd.Next(SH); string f = flowers[rnd.Next(flowers.Length)];
            if (BiomeMap != null && BiomeMap[cy * SW + cx] != 0) continue;
            for (int n = 0; n < 7; n++)
            {
                int x = cx + rnd.Next(-14, 15), y = cy + rnd.Next(-8, 9); if (x < 1 || y < 1 || x >= SW - 1 || y >= SH - 1) continue;
                if (shadow[y * SW + x] > 0) continue;
                if (BiomeMap != null && BiomeMap[y * SW + x] != 0) continue;
                lab[y * SW + x] = pal[f]; lab[(y + 1) * SW + x] = Ramp(GroundRamp, 0.25);
                if (rnd.NextDouble() < 0.4) lab[y * SW + x + 1] = pal[f];
            }
        }
        // Objekte und Figur nach Fußpunkt sortiert einzeichnen
        List<KeyValuePair<int, Action>> draws = new List<KeyValuePair<int, Action>>();
        foreach (Placed p in objs)
        {
            Placed pp = p;
            draws.Add(new KeyValuePair<int, Action>(p.Y, () =>
            {
                for (int y = 0; y < pp.S.H; y++)
                    for (int x = 0; x < pp.S.W; x++)
                    {
                        double[] c = pp.S.Lab[y * pp.S.W + x]; if (c == null) continue;
                        int sx = pp.X - pp.S.BaseX + x, sy = pp.Y - pp.S.BaseY + y; if (sx < 0 || sy < 0 || sx >= SW || sy >= SH) continue;
                        int i = sy * SW + sx;
                        if (pp.S.Outline[y * pp.S.W + x]) { fixedPx[i] = true; fixedC[i] = palC["Neutral_1"]; }
                        else { fixedPx[i] = false; lab[i] = c; }
                    }
            }));
        }
        if (figure != null)
            draws.Add(new KeyValuePair<int, Action>(figY, () =>
            {
                for (int y = 0; y < figure.Height; y++)
                    for (int x = 0; x < figure.Width; x++)
                    {
                        Color c = figure.GetPixel(x, y); if (c.A < 128) continue;
                        int sx = figX - figure.Width / 2 + x, sy = figY - figure.Height + y; if (sx < 0 || sy < 0 || sx >= SW || sy >= SH) continue;
                        int i = sy * SW + sx; fixedPx[i] = true; fixedC[i] = NearestColor(ToLab(c));
                    }
            }));
        draws.Sort((a, b) => a.Key.CompareTo(b.Key));
        foreach (var d in draws) d.Value();

        // Umrechnen (Floyd-Steinberg in OKLab, serpentinenförmig), feste Pixel (Umriss, Figur) bleiben
        usage = new Dictionary<string, int>();
        Bitmap bmp = new Bitmap(SW, SH, PixelFormat.Format24bppRgb);
        double[][] err = new double[SW * SH][];
        List<string> cand = new List<string>(); foreach (string n in palNames) if ((AllowTuerkis || !n.StartsWith("Tuerkis")) && !n.StartsWith("Gefahr")) cand.Add(n);
        for (int y = 0; y < SH; y++)
        {
            bool rev = (y & 1) == 1;
            for (int k = 0; k < SW; k++)
            {
                int x = rev ? SW - 1 - k : k, i = y * SW + x;
                if (fixedPx[i]) { bmp.SetPixel(x, y, fixedC[i]); continue; }
                double L = lab[i][0], A = lab[i][1], B = lab[i][2];
                if (err[i] != null) { L += err[i][0]; A += err[i][1]; B += err[i][2]; }
                string best = null; double bd = 1e9;
                foreach (string n in cand) { double[] p = pal[n]; double dl = (L - p[0]) * 1.2, da = A - p[1], db = B - p[2]; double d = dl * dl + da * da + db * db; if (d < bd) { bd = d; best = n; } }
                bmp.SetPixel(x, y, palC[best]); int u; usage.TryGetValue(best, out u); usage[best] = u + 1;
                if (dither <= 0) continue;
                double[] q = pal[best]; double eL = (L - q[0]) * dither, eA = (A - q[1]) * dither, eB = (B - q[2]) * dither; int dir = rev ? -1 : 1;
                Spread(err, fixedPx, x + dir, y, eL, eA, eB, 7 / 16.0); Spread(err, fixedPx, x - dir, y + 1, eL, eA, eB, 3 / 16.0);
                Spread(err, fixedPx, x, y + 1, eL, eA, eB, 5 / 16.0); Spread(err, fixedPx, x + dir, y + 1, eL, eA, eB, 1 / 16.0);
            }
        }
        return bmp;
    }
// ================= Export einzelner Sprites (fürs Spiel) =================
    // Farben direkt auf die Palette (ohne Dithering), Umriss Neutral_1, sonst transparent.
    public static Bitmap SpriteToBitmap(Sprite s)
    {
        Bitmap bmp = new Bitmap(s.W, s.H, PixelFormat.Format32bppArgb);
        List<string> cand = new List<string>(); foreach (string n in palNames) if ((AllowTuerkis || !n.StartsWith("Tuerkis")) && !n.StartsWith("Gefahr")) cand.Add(n);
        for (int y = 0; y < s.H; y++)
            for (int x = 0; x < s.W; x++)
            {
                int i = y * s.W + x; double[] c = s.Lab[i];
                if (c == null) { bmp.SetPixel(x, y, Color.Transparent); continue; }
                if (s.Outline[i]) { bmp.SetPixel(x, y, palC["Neutral_1"]); continue; }
                string best = null; double bd = 1e9;
                foreach (string n in cand) { double[] p = pal[n]; double dl = (c[0] - p[0]) * 1.2, da = c[1] - p[1], db = c[2] - p[2]; double d = dl * dl + da * da + db * db; if (d < bd) { bd = d; best = n; } }
                bmp.SetPixel(x, y, palC[best]);
            }
        return bmp;
    }
    // Schattenmaske: weiß = Schatten, transparent = kein Schatten (Position ShX/ShY relativ zum Fußpunkt)
    public static Bitmap ShadowToBitmap(Sprite s)
    {
        if (s.ShadowMask == null) return null;
        Bitmap bmp = new Bitmap(s.ShW, s.ShH, PixelFormat.Format32bppArgb);
        for (int y = 0; y < s.ShH; y++)
            for (int x = 0; x < s.ShW; x++)
                bmp.SetPixel(x, y, s.ShadowMask[y * s.ShW + x] > 0.5 ? Color.White : Color.Transparent);
        return bmp;
    }
    // Palette als Liste (Name, Farbe) für den Paletten-Schatten im Spiel
    public static string[] PaletteNames() { return palNames.ToArray(); }

    static Color NearestColor(double[] l)
    {
        string best = null; double bd = 1e9;
        foreach (string n in palNames) { double[] p = pal[n]; double dl = (l[0] - p[0]) * 1.2, da = l[1] - p[1], db = l[2] - p[2]; double d = dl * dl + da * da + db * db; if (d < bd) { bd = d; best = n; } }
        return palC[best];
    }
    static void Spread(double[][] err, bool[] fixedPx, int x, int y, double l, double a, double b, double f)
    {
        if (x < 0 || y < 0 || x >= SW || y >= SH) return; int i = y * SW + x; if (fixedPx[i]) return;
        if (err[i] == null) err[i] = new double[3]; err[i][0] += l * f; err[i][1] += a * f; err[i][2] += b * f;
    }
}
