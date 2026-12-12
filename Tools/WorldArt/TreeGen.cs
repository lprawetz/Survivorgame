using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

// Prozeduraler Laubbaum in Pixel-Art, nur mit Palettenfarben.
// Licht von oben links. Krone = viele beleuchtete Blattbüschel, Stamm = schattierte Röhren mit Rinde.
public static class TreeGen
{
    // ---------- Farbe (OKLab) ----------
    static double Lin(double c) { return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }
    static double Gam(double c) { c = Math.Max(0, Math.Min(1, c)); return c <= 0.0031308 ? 12.92 * c : 1.055 * Math.Pow(c, 1 / 2.4) - 0.055; }
    public static double[] ToLab(Color c)
    {
        double r = Lin(c.R / 255.0), g = Lin(c.G / 255.0), b = Lin(c.B / 255.0);
        double l = Math.Pow(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b, 1 / 3.0);
        double m = Math.Pow(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b, 1 / 3.0);
        double s = Math.Pow(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b, 1 / 3.0);
        return new[] { 0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s, 1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s, 0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s };
    }

    // ---------- Rauschen ----------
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

    // Licht von oben links, leicht zum Betrachter
    static readonly double LX = -0.52, LY = -0.68, LZ = 0.52;
    static double Dot(double nx, double ny, double nz)
    {
        double len = Math.Sqrt(LX * LX + LY * LY + LZ * LZ);
        return (nx * LX + ny * LY + nz * LZ) / len;
    }

    class Seg { public double X0, Y0, R0, X1, Y1, R1, Z; public bool Root; }
    class Clump { public double X, Y, R, Z; }

    const int EMPTY = 0, LEAF = 1, WOOD = 2, DEEP = 3, MOSS = 4, OUTLINE = 5;

    public static int W = 160, H = 200;
    static int[] mat; static double[] shade; static double[] hgt;

    public static void Generate(int seed)
    {
        Random rnd = new Random(seed);
        mat = new int[W * H]; shade = new double[W * H]; hgt = new double[W * H];
        for (int i = 0; i < hgt.Length; i++) hgt[i] = -1e9;

        // ---------- Holz: Stamm, Wurzeln, Äste ----------
        List<Seg> wood = new List<Seg>();
        double baseX = 80, baseY = 184, topY = 118;
        int steps = 9; double px = baseX, py = baseY, pr = 13.5;
        for (int i = 1; i <= steps; i++)
        {
            double t = i / (double)steps;
            double x = baseX + 3.0 * Math.Sin(t * 2.4 + 0.4) - 2.0 * t;
            double y = baseY - (baseY - topY) * t;
            double r = 13.5 - 7.5 * Math.Sqrt(t) + 1.0 * t;   // unten stark ausgestellt
            wood.Add(new Seg { X0 = px, Y0 = py, R0 = pr, X1 = x, Y1 = y, R1 = r, Z = 0 });
            px = x; py = y; pr = r;
        }
        double topX = px;
        // Wurzeln: flach zum Boden, nach außen
        // Winkel in Bildschirmrichtung (0° = rechts, 90° = nach unten/vorn)
        double[] rootAng = { 168, 136, 46, 12 };
        double[] rootLen = { 22, 15, 16, 23 };
        foreach (int k in new[] { 0, 1, 2, 3 })
        {
            double a = rootAng[k] * Math.PI / 180, len = rootLen[k];
            double sx = baseX + Math.Cos(a) * 6, sy = baseY - 9;
            double cx = sx, cy = sy, cr = 7.0;
            for (int j = 1; j <= 4; j++)
            {
                double t = j / 4.0;
                // nach außen und in den Boden abfallend (Bogen), leicht geschwungen
                double nx = sx + Math.Cos(a) * len * t + Math.Sin(t * 4 + k) * 0.8;
                double ny = sy + Math.Sin(a) * len * t * 0.45 + 9 * Math.Sin(t * Math.PI * 0.5);
                double nr = 7.0 * (1 - 0.8 * t);
                wood.Add(new Seg { X0 = cx, Y0 = cy, R0 = cr, X1 = nx, Y1 = ny, R1 = nr, Z = 2, Root = true });
                cx = nx; cy = ny; cr = nr;
            }
        }
        // Äste in die Krone (rekursiv)
        Action<double, double, double, double, double, int> branch = null;
        branch = (x, y, ang, len, r, depth) =>
        {
            double x1 = x + Math.Cos(ang) * len, y1 = y + Math.Sin(ang) * len;
            wood.Add(new Seg { X0 = x, Y0 = y, R0 = r, X1 = x1, Y1 = y1, R1 = r * 0.6, Z = 0 });
            if (depth <= 0 || r < 1.2) return;
            int n = 2;
            for (int i = 0; i < n; i++)
            {
                double na = ang + (i == 0 ? -1 : 1) * (0.35 + rnd.NextDouble() * 0.35);
                branch(x1, y1, na, len * (0.62 + rnd.NextDouble() * 0.15), r * 0.55, depth - 1);
            }
        };
        int branchStart = wood.Count;
        branch(topX, topY + 6, -Math.PI / 2 - 0.80, 26, 5.5, 2);
        branch(topX, topY + 4, -Math.PI / 2 + 0.75, 27, 5.5, 2);
        branch(topX, topY, -Math.PI / 2 + 0.05, 28, 6.0, 2);

        foreach (Seg s in wood) DrawSeg(s, rnd);

        // ---------- Krone: Blattbüschel ----------
        double CX = 80, CY = 80, RX = 68, RY = 58;
        List<Clump> clumps = new List<Clump>();
        clumps.Add(new Clump { X = CX, Y = CY + 2, R = 42, Z = 60 });
        for (int i = 0; i < 46; i++)
        {
            double a = rnd.NextDouble() * Math.PI * 2;
            double rr = 0.35 + 0.62 * Math.Sqrt(rnd.NextDouble());
            double x = CX + Math.Cos(a) * RX * rr * 0.86;
            double y = CY + Math.Sin(a) * RY * rr * 0.86;
            double r = 11 + rnd.NextDouble() * 9 + (1 - rr) * 6;
            double z = 80 + (y - CY) * 0.9 + rnd.NextDouble() * 8;
            clumps.Add(new Clump { X = x, Y = y, R = r, Z = z });
        }
        // Höhenkarte + Zuordnung
        int[] top = new int[W * H]; double[] cn = new double[W * H * 3]; double[] rim = new double[W * H];
        double[] ch = new double[W * H];
        for (int i = 0; i < top.Length; i++) { top[i] = -1; ch[i] = -1e9; }
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x; double best = -1e9; int bi = -1;
                for (int c = 0; c < clumps.Count; c++)
                {
                    Clump k = clumps[c];
                    // leicht unregelmäßiger Büschelrand
                    double ang = Math.Atan2(y - k.Y, x - k.X);
                    double rr = k.R * (0.9 + 0.16 * VNoise(Math.Cos(ang) * 2.2 + c * 7.1, Math.Sin(ang) * 2.2, 11));
                    double dx = x + 0.5 - k.X, dy = y + 0.5 - k.Y, d2 = dx * dx + dy * dy;
                    if (d2 >= rr * rr) continue;
                    double h = k.Z + Math.Sqrt(rr * rr - d2);
                    if (h > best) { best = h; bi = c; }
                }
                if (bi < 0) continue;
                Clump b = clumps[bi];
                double ang2 = Math.Atan2(y - b.Y, x - b.X);
                double rb = b.R * (0.9 + 0.16 * VNoise(Math.Cos(ang2) * 2.2 + bi * 7.1, Math.Sin(ang2) * 2.2, 11));
                double ddx = (x + 0.5 - b.X) / rb, ddy = (y + 0.5 - b.Y) / rb;
                double dd = Math.Sqrt(ddx * ddx + ddy * ddy);
                top[i] = bi; ch[i] = best; rim[i] = dd;
                cn[i * 3] = ddx; cn[i * 3 + 1] = ddy; cn[i * 3 + 2] = Math.Sqrt(Math.Max(0, 1 - dd * dd));
            }

        // Lücken in der Krone (Äste sichtbar)
        // Lücken entlang der Äste: Mittelpunkte von Astsegmenten im unteren/mittleren Kronenbereich
        List<double[]> hl = new List<double[]>();
        for (int k = branchStart; k < wood.Count && hl.Count < 7; k++)
        {
            Seg s = wood[k];
            double mx = (s.X0 + s.X1) / 2, my = (s.Y0 + s.Y1) / 2;
            double gx0 = (mx - CX) / RX, gy0 = (my - CY) / RY;
            if (gx0 * gx0 + gy0 * gy0 > 0.55 || my < CY - 10) continue;
            bool close = false; foreach (double[] o in hl) if (Math.Abs(o[0] - mx) + Math.Abs(o[1] - my) < 16) close = true;
            if (close) continue;
            hl.Add(new[] { mx, my, 5.5 + rnd.NextDouble() * 2.5 });
        }
        double[,] holes = new double[hl.Count, 3];
        for (int k = 0; k < hl.Count; k++) { holes[k, 0] = hl[k][0]; holes[k, 1] = hl[k][1]; holes[k, 2] = hl[k][2]; }

        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x; if (top[i] < 0) continue;
                bool hole = false;
                for (int hI = 0; hI < holes.GetLength(0); hI++)
                {
                    double dx = x - holes[hI, 0], dy = y - holes[hI, 1];
                    double r = holes[hI, 2] * (0.6 + 0.7 * VNoise(x * 0.45, y * 0.45, 77 + hI));
                    if (dx * dx * 0.8 + dy * dy * 1.3 < r * r) { hole = true; break; }
                }
                if (hole)
                {
                    if (mat[i] == WOOD) shade[i] = 0.02 + shade[i] * 0.16;   // Ast im Kronenschatten
                    else { mat[i] = DEEP; shade[i] = 0.0; }
                    continue;
                }
                // globale Kronenwölbung
                double gx = (x - CX) / RX, gy = (y - CY) / RY;
                double gz = Math.Sqrt(Math.Max(0, 1 - gx * gx - gy * gy)) + 0.35;
                double gl = Math.Sqrt(gx * gx + gy * gy + gz * gz);
                double gd = Dot(gx / gl, gy / gl, gz / gl);
                double ld = Dot(cn[i * 3], cn[i * 3 + 1], cn[i * 3 + 2]);
                // Kerben zwischen Büscheln (Umgebungsverdeckung): Rand eines Büschels, hinter dem ein anderes liegt
                double ao = SStep(0.72, 1.0, rim[i]) * 0.30;
                // Eigenschatten: liegt Richtung Licht ein deutlich höheres Büschel?
                double sh = 0;
                for (int k = 2; k <= 8; k += 2)
                {
                    int sx = x - (int)Math.Round(k * 0.6), sy = y - (int)Math.Round(k * 0.8);
                    if (sx < 0 || sy < 0) break;
                    int j = sy * W + sx;
                    if (top[j] >= 0 && top[j] != top[i] && ch[j] > ch[i] + k * 1.1) { sh = 0.22; break; }
                }
                // Blattstruktur: kleine Blätter in 3-px-Zellen
                int cx = (int)Math.Floor(x / 3.0), cy = (int)Math.Floor(y / 3.0);
                double leaf = 0;
                for (int oy = -1; oy <= 1; oy++)
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        int gxI = cx + ox, gyI = cy + oy;
                        double lx = gxI * 3 + 0.5 + Hash(gxI, gyI, 5) * 2.4, ly = gyI * 3 + 0.5 + Hash(gxI, gyI, 6) * 2.4;
                        double ddx = x + 0.5 - lx, ddy = y + 0.5 - ly;
                        double d = Math.Sqrt(ddx * ddx * 1.0 + ddy * ddy * 1.6);
                        if (d < 1.6) { leaf = Math.Max(leaf, 1 - d / 1.6); }
                    }
                double tex = (leaf - 0.35) * 0.16 + (Fbm(x * 0.18, y * 0.18, 21, 3) - 0.5) * 0.22;
                double s = 0.10 + 0.42 * gd + 0.40 * ld - ao - sh + tex;
                // Glanzlichter auf hellen Blättern (oben links an jedem Blatt)
                if (leaf > 0.6 && ld > 0.55 && gd > 0.35) s += 0.10;
                mat[i] = LEAF; shade[i] = Clamp01(s);
            }

        // Einzelne Blätter am Kronenrand (gezackter Umriss)
        int[] snap = (int[])mat.Clone();
        for (int y = 1; y < H - 1; y++)
            for (int x = 1; x < W - 1; x++)
            {
                int i = y * W + x; if (snap[i] != EMPTY) continue;
                int n = 0; double sum = 0;
                for (int oy = -1; oy <= 1; oy++) for (int ox = -1; ox <= 1; ox++)
                    { int j = (y + oy) * W + x + ox; if (snap[j] == LEAF) { n++; sum += shade[j]; } }
                if (n >= 2 && Hash(x, y, 99) < 0.42 + 0.05 * n)
                { mat[i] = LEAF; shade[i] = Clamp01(sum / n + (Hash(x, y, 98) - 0.5) * 0.2); }
            }

        // Kronenschatten auf Stamm/Ästen unterhalb der Krone
        for (int x = 0; x < W; x++)
        {
            int bottom = -1;
            for (int y = 0; y < H; y++) if (mat[y * W + x] == LEAF || mat[y * W + x] == DEEP) bottom = y;
            if (bottom < 0) continue;
            for (int y = bottom + 1; y < Math.Min(H, bottom + 22); y++)
            {
                int i = y * W + x;
                if (mat[i] == WOOD || mat[i] == MOSS) shade[i] *= 0.45 + 0.55 * ((y - bottom) / 22.0);
            }
        }

        // Umriss (gemeinsames Dunkel)
        snap = (int[])mat.Clone();
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x; if (snap[i] != EMPTY) continue;
                bool edge = false;
                for (int oy = -1; oy <= 1 && !edge; oy++) for (int ox = -1; ox <= 1; ox++)
                {
                    if (Math.Abs(ox) + Math.Abs(oy) != 1) continue;
                    int xx = x + ox, yy = y + oy; if (xx < 0 || yy < 0 || xx >= W || yy >= H) continue;
                    if (snap[yy * W + xx] != EMPTY) { edge = true; break; }
                }
                if (edge) mat[i] = OUTLINE;
            }
    }

    static void DrawSeg(Seg s, Random rnd)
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
                if (!s.Root && y > 181) continue;   // Stammfuß geht in den Boden über (keine runde Kappe)
                double nx = qx / r, ny = qy / r, nz = Math.Sqrt(Math.Max(0, 1 - nx * nx - ny * ny));
                if (s.Root) { nz = nz * 0.8 + 0.2; ny -= 0.25; }
                double h = s.Z + nz * r;
                int i = y * W + x;
                if (h <= hgt[i]) continue;
                hgt[i] = h;
                double diff = Dot(nx, ny, nz);
                // Rinde: Furchen entlang des Astes
                double along = t * len, across = (qx * -vy + qy * vx) / len / r; // -1..1
                double groove = Fbm(across * 3.4 + s.X0 * 0.1, along * 0.13 + s.Y0 * 0.05, 41, 3);
                double sh = 0.30 + 0.62 * diff;
                if (groove < 0.42) sh -= 0.40 * (0.42 - groove) / 0.42 + 0.14;      // Furche
                else if (groove > 0.62) sh += 0.10 * diff + 0.04;                  // Rindenkante im Licht
                sh += (Hash(x, y, 3) - 0.5) * 0.10;
                // Rand zum Schatten hin dunkler (Röhre)
                sh -= SStep(0.75, 1.0, d / r) * 0.12;
                int m = WOOD;
                // Moos auf der Lichtseite unten am Stamm und auf Wurzeln
                double moss = Fbm(x * 0.22, y * 0.22, 55, 3);
                if (moss > 0.66 && ny < 0.2 && (s.Root || y > 168) && diff > 0.25 && Hash(x, y, 9) < 0.8) m = MOSS;
                mat[i] = m; shade[i] = Clamp01(sh);
            }
    }

    // ---------- Umrechnen ----------
    static Dictionary<string, double[]> pal = new Dictionary<string, double[]>();
    static Dictionary<string, Color> palC = new Dictionary<string, Color>();
    public static void LoadPalette(string gpl)
    {
        foreach (string line in File.ReadAllLines(gpl))
        {
            string[] p = line.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            int r, g, b; if (p.Length < 4 || !int.TryParse(p[0], out r) || !int.TryParse(p[1], out g) || !int.TryParse(p[2], out b)) continue;
            Color c = Color.FromArgb(r, g, b); palC[p[3]] = c; pal[p[3]] = ToLab(c);
        }
    }
    static double[] RampAt(string[] names, double s)
    {
        double f = Clamp01(s) * (names.Length - 1); int a = (int)Math.Floor(f); int b = Math.Min(names.Length - 1, a + 1); double t = f - a;
        double[] A = pal[names[a]], B = pal[names[b]];
        return new[] { A[0] + (B[0] - A[0]) * t, A[1] + (B[1] - A[1]) * t, A[2] + (B[2] - A[2]) * t };
    }

    static readonly string[] LeafRamp = { "Gras_1", "Gras_2", "Gras_3", "Gras_4", "Gras_5", "Gras_6", "Gras_7" };
    static readonly string[] WoodRamp = { "Tiefbraun_1", "Erde_1", "Erde_2", "Erde_3", "Erde_4" };
    static readonly string[] MossRamp = { "Gras_2", "Gras_3", "Gras_4", "Gras_5" };
    static readonly string[] Allowed = { "Gras_1", "Gras_2", "Gras_3", "Gras_4", "Gras_5", "Gras_6", "Gras_7", "Tiefbraun_1", "Erde_1", "Erde_2", "Erde_3", "Erde_4", "Erde_5" };

    // scale = Vergrößerung (Pixelblock), dither = Fehlerverteilung (0 = aus)
    public static Bitmap Render(int scale, double dither, double lweight, Dictionary<string, int> usage)
    {
        int w = W * scale, h = H * scale;
        double[][] lab = new double[w * h][]; bool[] mask = new bool[w * h]; bool[] outl = new bool[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int si = (y / scale) * W + (x / scale), i = y * w + x; int m = mat[si];
                if (m == EMPTY) continue;
                mask[i] = true;
                if (m == OUTLINE) { outl[i] = true; continue; }
                double s = shade[si];
                if (m == LEAF) lab[i] = RampAt(LeafRamp, s);
                else if (m == WOOD) lab[i] = RampAt(WoodRamp, s);
                else if (m == MOSS) lab[i] = RampAt(MossRamp, s * 0.85);
                else lab[i] = new[] { pal["Gras_1"][0] - 0.06, pal["Gras_1"][1] * 0.7, pal["Gras_1"][2] * 0.7 };
            }
        List<string> cand = new List<string>(Allowed);
        Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        double[][] err = new double[w * h][];
        for (int y = 0; y < h; y++)
        {
            bool rev = (y & 1) == 1;
            for (int k = 0; k < w; k++)
            {
                int x = rev ? w - 1 - k : k, i = y * w + x;
                if (!mask[i]) { bmp.SetPixel(x, y, Color.FromArgb(0, 0, 0, 0)); continue; }
                if (outl[i]) { bmp.SetPixel(x, y, palC["Neutral_1"]); Count(usage, "Neutral_1"); continue; }
                double[] c = lab[i]; double L = c[0], A = c[1], B = c[2];
                if (err[i] != null) { L += err[i][0]; A += err[i][1]; B += err[i][2]; }
                string best = null; double bd = 1e9;
                foreach (string n in cand)
                {
                    double[] p = pal[n]; double dl = (L - p[0]) * lweight, da = A - p[1], db = B - p[2];
                    double d = dl * dl + da * da + db * db; if (d < bd) { bd = d; best = n; }
                }
                bmp.SetPixel(x, y, palC[best]); Count(usage, best);
                if (dither <= 0) continue;
                double[] q = pal[best]; double eL = (L - q[0]) * dither, eA = (A - q[1]) * dither, eB = (B - q[2]) * dither;
                int dir = rev ? -1 : 1;
                Spread(err, mask, outl, w, h, x + dir, y, eL, eA, eB, 7 / 16.0);
                Spread(err, mask, outl, w, h, x - dir, y + 1, eL, eA, eB, 3 / 16.0);
                Spread(err, mask, outl, w, h, x, y + 1, eL, eA, eB, 5 / 16.0);
                Spread(err, mask, outl, w, h, x + dir, y + 1, eL, eA, eB, 1 / 16.0);
            }
        }
        return bmp;
    }
    static void Count(Dictionary<string, int> u, string n) { if (u == null) return; int v; u.TryGetValue(n, out v); u[n] = v + 1; }
    static void Spread(double[][] err, bool[] mask, bool[] outl, int w, int h, int x, int y, double l, double a, double b, double f)
    {
        if (x < 0 || y < 0 || x >= w || y >= h) return; int i = y * w + x; if (!mask[i] || outl[i]) return;
        if (err[i] == null) err[i] = new double[3];
        err[i][0] += l * f; err[i][1] += a * f; err[i][2] += b * f;
    }

    // Vorschau: Baum auf Grasfläche mit Bodenschatten (Hintergrund nur zur Ansicht)
    public static Bitmap OnGrass(Bitmap tree, int scale)
    {
        Bitmap bg = new Bitmap(tree.Width + 80 * scale / 4, tree.Height + 40 * scale / 4, PixelFormat.Format32bppArgb);
        int ox = (bg.Width - tree.Width) / 2, oy = (bg.Height - tree.Height) / 2;
        Color g5 = palC["Gras_5"], g4 = palC["Gras_4"], g3 = palC["Gras_3"];
        double cx = ox + tree.Width * 0.56, cy = oy + 189 * scale, rx = 58 * scale, ry = 13 * scale;
        for (int y = 0; y < bg.Height; y++)
            for (int x = 0; x < bg.Width; x++)
            {
                double dx = (x - cx) / rx, dy = (y - cy) / ry, d = dx * dx + dy * dy;
                int bx = x / scale, by = y / scale;
                Color c = Hash(bx, by, 7) < 0.12 ? g4 : g5;
                if (d < 1) c = d < 0.55 ? g3 : g4;
                bg.SetPixel(x, y, c);
            }
        using (Graphics g = Graphics.FromImage(bg)) g.DrawImage(tree, ox, oy, tree.Width, tree.Height);
        return bg;
    }
}
