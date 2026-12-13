using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

// Kleine "Bildhauer"-Leinwand für Pixel-Art-Kreaturen, nur mit Palettenfarben.
//
// Ablauf:  Formen setzen (Ellipsoide, Röhren, Flächen) → Shade() → Leuchten (Bleed) →
//          Map() → Details (Augen, Runen, Zähne) → Outline() → ToBitmap()
//
// Jede Form schreibt pro Pixel Material, Normale und Tiefe (Z-Puffer). Shade() berechnet daraus
// eine Helligkeitsstufe: Licht von oben links (Halb-Lambert), Umgebungsverdeckung aus der Tiefe,
// Materialrauschen. Map() wählt die Farbe aus der Rampe des Materials (dunkel/kühl → hell/warm).
// Konturen: Ein Pixel, vor dem ein anderes Teil deutlich näher liegt, wird zwei Stufen dunkler.
// Umriss außen in Neutral_1, kein Dithering (Regeln aus Tools/PaletteTools/Convert-Sprite.ps1).
// Kompatibel mit C# 5 (Add-Type in Windows PowerShell).
public class Mat
{
    public Color[] Ramp;
    public double TexScale = 0.25, TexAmp = 0.0, TexStretch = 1.0; // Rauschen (Stretch > 1 = Maserung längs y)
    public double Spec = 0.0;      // Glanzlicht-Stärke (Knochen, Chitin, Augen)
    public bool   Emissive;        // leuchtet selbst, ignoriert Licht
    public double Ambient = 0.0;   // Grundaufhellung
    public double Contrast = 1.0;  // Licht stärker/schwächer
    public int    Seed = 1;
    public Mat(params Color[] ramp) { Ramp = ramp; }
}

public class Sculpt
{
    // ---------- Palette ----------
    static readonly Dictionary<string, Color> pal = new Dictionary<string, Color>();
    public static void LoadPalette(string gpl)
    {
        pal.Clear();
        foreach (string line in File.ReadAllLines(gpl))
        {
            string[] p = line.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            int r, g, b;
            if (p.Length < 4 || !int.TryParse(p[0], out r) || !int.TryParse(p[1], out g) || !int.TryParse(p[2], out b)) continue;
            pal[p[3]] = Color.FromArgb(r, g, b);
        }
    }
    public static Color P(string name)
    {
        Color c;
        if (!pal.TryGetValue(name, out c)) throw new ArgumentException("Unbekannte Palettenfarbe: " + name);
        return c;
    }
    public static Mat M(params string[] names)
    {
        Color[] r = new Color[names.Length];
        for (int i = 0; i < names.Length; i++) r[i] = P(names[i]);
        return new Mat(r);
    }

    // ---------- Rauschen ----------
    public static double Hash(int x, int y, int s)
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
    public static double Fbm(double x, double y, int s)
    {
        double sum = 0, amp = 0.5, f = 1, n = 0;
        for (int i = 0; i < 3; i++) { sum += amp * VNoise(x * f, y * f, s + i * 31); n += amp; amp *= 0.5; f *= 2; }
        return sum / n;
    }
    static double Clamp01(double v) { return v < 0 ? 0 : (v > 1 ? 1 : v); }

    // Licht von oben links, leicht zum Betrachter
    static readonly double LX, LY, LZ;
    static Sculpt()
    {
        double x = -0.55, y = -0.70, z = 0.55, l = Math.Sqrt(x * x + y * y + z * z);
        LX = x / l; LY = y / l; LZ = z / l;
    }

    // ---------- Leinwand ----------
    public readonly int W, H;
    readonly Mat[] mat; readonly double[] nx, ny, nz, z, bias, grad; readonly int[] grp;
    readonly double[] level; readonly Color[] outc; readonly bool[] solid, edge;
    int nextGroup = 1;
    /// <summary>Gruppe für die nächsten Formen (gleiche Gruppe = keine Kontur dazwischen). -1 = jede Form eigene Gruppe.</summary>
    public int Group = -1;
    /// <summary>Wie stark die Wölbung in die Tiefe geht (Kontur-Schwelle hängt daran).</summary>
    public double DepthScale = 0.6;
    public double ContourThreshold = 1.6;

    public Sculpt(int w, int h)
    {
        W = w; H = h; int n = w * h;
        mat = new Mat[n]; nx = new double[n]; ny = new double[n]; nz = new double[n]; z = new double[n];
        bias = new double[n]; grad = new double[n]; grp = new int[n]; level = new double[n];
        outc = new Color[n]; solid = new bool[n]; edge = new bool[n];
        for (int i = 0; i < n; i++) z[i] = double.NegativeInfinity;
    }

    int TakeGroup() { return Group >= 0 ? Group : nextGroup++; }
    public int NewGroup() { return nextGroup++; }

    bool Put(int x, int y, double depth, Mat m, double vx, double vy, double vz, double b, int g, double gr)
    {
        if (x < 0 || y < 0 || x >= W || y >= H) return false;
        int i = y * W + x;
        if (depth < z[i]) return false;
        double l = Math.Sqrt(vx * vx + vy * vy + vz * vz); if (l < 1e-9) { vz = 1; l = 1; }
        z[i] = depth; mat[i] = m; nx[i] = vx / l; ny[i] = vy / l; nz[i] = vz / l; bias[i] = b; grp[i] = g; grad[i] = gr;
        return true;
    }

    /// <summary>Gewölbter Körper (Ellipse in der Bildebene, Tiefe ~ kleiner Radius).</summary>
    public void Ellipsoid(double cx, double cy, double rx, double ry, double zBase, Mat m, double b = 0, double flat = 1.0)
    {
        int g = TakeGroup();
        for (int y = (int)Math.Floor(cy - ry); y <= (int)Math.Ceiling(cy + ry); y++)
            for (int x = (int)Math.Floor(cx - rx); x <= (int)Math.Ceiling(cx + rx); x++)
            {
                double u = (x + 0.5 - cx) / rx, v = (y + 0.5 - cy) / ry, q = u * u + v * v;
                if (q > 1) continue;
                double h = Math.Sqrt(1 - q);
                Put(x, y, zBase + h * Math.Min(rx, ry) * DepthScale, m, u * flat, v * flat, h, b, g, 0);
            }
    }

    /// <summary>Röhre mit wechselndem Radius (Glieder, Stäbe, Stacheln, Hörner). Gradient 0 → 1 entlang der Röhre.</summary>
    public void Tube(double x0, double y0, double r0, double x1, double y1, double r1, double zBase, Mat m, double b = 0, double gradAmp = 0)
    {
        int g = TakeGroup();
        TubeInto(x0, y0, r0, x1, y1, r1, zBase, m, b, gradAmp, g, 0, 1);
    }

    void TubeInto(double x0, double y0, double r0, double x1, double y1, double r1, double zBase, Mat m, double b, double gradAmp, int g, double t0, double t1)
    {
        double rmax = Math.Max(r0, r1) + 1;
        double dx = x1 - x0, dy = y1 - y0, len2 = dx * dx + dy * dy;
        for (int y = (int)Math.Floor(Math.Min(y0, y1) - rmax); y <= (int)Math.Ceiling(Math.Max(y0, y1) + rmax); y++)
            for (int x = (int)Math.Floor(Math.Min(x0, x1) - rmax); x <= (int)Math.Ceiling(Math.Max(x0, x1) + rmax); x++)
            {
                double px = x + 0.5, py = y + 0.5;
                double t = len2 < 1e-9 ? 0 : Math.Max(0, Math.Min(1, ((px - x0) * dx + (py - y0) * dy) / len2));
                double cx = x0 + dx * t, cy = y0 + dy * t, r = r0 + (r1 - r0) * t;
                if (r < 0.5) r = 0.5;
                double ox = px - cx, oy = py - cy, d = Math.Sqrt(ox * ox + oy * oy);
                if (d > r) continue;
                double h = Math.Sqrt(Math.Max(0, 1 - (d / r) * (d / r)));
                double tt = t0 + (t1 - t0) * t;
                Put(x, y, zBase + h * r * DepthScale, m, ox / r, oy / r, h, b, g, gradAmp * tt);
            }
    }

    /// <summary>Gebogene Röhre durch mehrere Punkte (x,y,r,…), eine Gruppe.</summary>
    public void Path(double zBase, Mat m, double b, double gradAmp, params double[] pts)
    {
        int g = TakeGroup(); int n = pts.Length / 3;
        for (int i = 0; i + 1 < n; i++)
            TubeInto(pts[i * 3], pts[i * 3 + 1], pts[i * 3 + 2], pts[i * 3 + 3], pts[i * 3 + 4], pts[i * 3 + 5],
                     zBase, m, b, gradAmp, g, (double)i / (n - 1), (double)(i + 1) / (n - 1));
    }

    /// <summary>Fläche (Stoff, Platten). Normale fest, optional senkrechte Falten (foldFreq).</summary>
    public void Poly(double zBase, Mat m, double b, double tnx, double tny, double foldFreq, double foldAmp, params double[] pts)
    {
        int g = TakeGroup(); int n = pts.Length / 2;
        double minx = 1e9, maxx = -1e9, miny = 1e9, maxy = -1e9;
        for (int i = 0; i < n; i++) { minx = Math.Min(minx, pts[i * 2]); maxx = Math.Max(maxx, pts[i * 2]); miny = Math.Min(miny, pts[i * 2 + 1]); maxy = Math.Max(maxy, pts[i * 2 + 1]); }
        for (int y = (int)Math.Floor(miny); y <= (int)Math.Ceiling(maxy); y++)
            for (int x = (int)Math.Floor(minx); x <= (int)Math.Ceiling(maxx); x++)
            {
                double px = x + 0.5, py = y + 0.5; bool inside = false;
                for (int i = 0, j = n - 1; i < n; j = i++)
                {
                    double xi = pts[i * 2], yi = pts[i * 2 + 1], xj = pts[j * 2], yj = pts[j * 2 + 1];
                    if ((yi > py) != (yj > py) && px < (xj - xi) * (py - yi) / (yj - yi) + xi) inside = !inside;
                }
                if (!inside) continue;
                double fx = tnx + (foldFreq > 0 ? Math.Sin(px * foldFreq) * foldAmp : 0);
                Put(x, y, zBase, m, fx, tny, 1, b, g, 0);
            }
    }

    /// <summary>Tauscht das Material oben liegender Pixel (z. B. Moos auf Rinde), gesteuert über Rauschen.</summary>
    public void Overgrow(Mat from, Mat to, double nyMax, double noiseMin, double scale, int seed)
    {
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x;
                if (mat[i] != from || ny[i] > nyMax) continue;
                if (Fbm(x * scale, y * scale, seed) > noiseMin) mat[i] = to;
            }
    }

    // ---------- Schattierung ----------
    public void Shade()
    {
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x; Mat m = mat[i];
                if (m == null) continue;
                solid[i] = true;
                if (m.Emissive) { level[i] = 0.55 + 0.45 * Clamp01(nz[i]) + bias[i] + grad[i]; continue; }
                double d = nx[i] * LX + ny[i] * LY + nz[i] * LZ;
                // Lambert mit Grundlicht: Vorderseite mittel, oben links hell, unten rechts dunkel
                double v = 0.5 + (0.40 + 0.52 * d - 0.5) * m.Contrast + m.Ambient;
                // Verdeckung: Nachbarn, die deutlich näher am Betrachter liegen, werfen Schatten
                int occ = 0, cnt = 0;
                for (int k = 0; k < 8; k++)
                {
                    double a = k * Math.PI / 4; int sx = x + (int)Math.Round(Math.Cos(a) * 3), sy = y + (int)Math.Round(Math.Sin(a) * 3);
                    if (sx < 0 || sy < 0 || sx >= W || sy >= H) continue;
                    cnt++; int j = sy * W + sx;
                    if (mat[j] != null && z[j] > z[i] + 2.5) occ++;
                }
                if (cnt > 0) v -= 0.28 * occ / cnt;
                if (m.TexAmp > 0) v += (Fbm(x * m.TexScale, y * m.TexScale / m.TexStretch, m.Seed) - 0.5) * 2 * m.TexAmp;
                if (m.Spec > 0)
                {
                    // Reflexionsvektor gegen Blickrichtung (0,0,1)
                    double rz = 2 * d * nz[i] - LZ;
                    if (rz > 0.86) v += m.Spec * (rz - 0.86) / 0.14;
                }
                level[i] = v + bias[i] + grad[i];
            }
        // Konturen: liegt ein Nachbar eines anderen Teils deutlich davor, wird dieser Pixel dunkler
        double[] add = new double[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x; if (mat[i] == null || mat[i].Emissive) continue;
                bool edge = false;
                for (int k = 0; k < 4 && !edge; k++)
                {
                    int sx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), sy = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (sx < 0 || sy < 0 || sx >= W || sy >= H) continue;
                    int j = sy * W + sx;
                    if (mat[j] != null && grp[j] != grp[i] && z[j] > z[i] + ContourThreshold) edge = true;
                }
                if (edge) { add[i] = -0.3; this.edge[i] = true; }
            }
        for (int i = 0; i < W * H; i++) level[i] += add[i];
    }

    /// <summary>Licht einer Quelle (Laterne, Glut) hellt die Umgebung auf.</summary>
    public void Bleed(double cx, double cy, double r, double amount)
    {
        for (int y = (int)(cy - r); y <= (int)(cy + r); y++)
            for (int x = (int)(cx - r); x <= (int)(cx + r); x++)
            {
                if (x < 0 || y < 0 || x >= W || y >= H) continue;
                int i = y * W + x; if (!solid[i] || mat[i].Emissive) continue;
                double d = Math.Sqrt((x + 0.5 - cx) * (x + 0.5 - cx) + (y + 0.5 - cy) * (y + 0.5 - cy));
                if (d < r) level[i] += amount * (1 - d / r);
            }
    }

    public void Map()
    {
        for (int i = 0; i < W * H; i++)
        {
            if (!solid[i]) continue;
            Color[] r = mat[i].Ramp;
            int k = (int)Math.Floor(Clamp01(level[i]) * r.Length);
            if (k >= r.Length) k = r.Length - 1;
            outc[i] = r[k];
        }
    }

    // ---------- Details nach Map() ----------
    /// <summary>Färbt die Konturpixel eines Materials um (z. B. glimmende Harzfugen zwischen Platten).</summary>
    public void RecolorEdges(Mat m, string name, double yMin, double yMax)
    {
        Color c = P(name);
        for (int y = Math.Max(0, (int)yMin); y < Math.Min(H, (int)yMax); y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x;
                if (edge[i] && mat[i] == m) outc[i] = c;
            }
    }
    public bool IsSolid(int x, int y) { return x >= 0 && y >= 0 && x < W && y < H && solid[y * W + x]; }
    public void Dot(int x, int y, string name) { Dot(x, y, P(name)); }
    public void Dot(int x, int y, Color c)
    {
        if (x < 0 || y < 0 || x >= W || y >= H) return;
        int i = y * W + x; outc[i] = c; solid[i] = true;
    }
    /// <summary>Linie (Bresenham). onlyOnBody: nur auf vorhandenen Pixeln (Runen, Risse).</summary>
    public void Line(int x0, int y0, int x1, int y1, string name, bool onlyOnBody)
    {
        Color c = P(name);
        int dx = Math.Abs(x1 - x0), dy = -Math.Abs(y1 - y0), sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1, err = dx + dy;
        while (true)
        {
            if (!onlyOnBody || IsSolid(x0, y0)) Dot(x0, y0, c);
            if (x0 == x1 && y0 == y1) break;
            int e2 = 2 * err;
            if (e2 >= dy) { err += dy; x0 += sx; }
            if (e2 <= dx) { err += dx; y0 += sy; }
        }
    }
    /// <summary>Setzt jede Farbe auf dem Körper eine Rampenstufe dunkler/heller (für Ritzungen).</summary>
    public void Shift(int x, int y, int steps)
    {
        if (!IsSolid(x, y)) return;
        int i = y * W + x; if (mat[i] == null) return;
        Color[] r = mat[i].Ramp; int k = Array.IndexOf(r, outc[i]);
        if (k < 0) return;
        outc[i] = r[Math.Max(0, Math.Min(r.Length - 1, k + steps))];
    }
    public void ShiftLine(int x0, int y0, int x1, int y1, int steps)
    {
        int dx = Math.Abs(x1 - x0), dy = -Math.Abs(y1 - y0), sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1, err = dx + dy;
        while (true)
        {
            Shift(x0, y0, steps);
            if (x0 == x1 && y0 == y1) break;
            int e2 = 2 * err;
            if (e2 >= dy) { err += dy; x0 += sx; }
            if (e2 <= dx) { err += dx; y0 += sy; }
        }
    }
    public Color Get(int x, int y) { return outc[y * W + x]; }

    /// <summary>Dunkler Umriss außen (4er-Nachbarschaft), Figurpixel bleiben unverändert.</summary>
    public void Outline()
    {
        Color o = P("Neutral_1");
        bool[] add = new bool[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x; if (solid[i]) continue;
                if (IsSolid(x + 1, y) || IsSolid(x - 1, y) || IsSolid(x, y + 1) || IsSolid(x, y - 1)) add[i] = true;
            }
        for (int i = 0; i < W * H; i++) if (add[i]) { solid[i] = true; outc[i] = o; }
    }

    public Bitmap ToBitmap()
    {
        Bitmap b = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x;
                b.SetPixel(x, y, solid[i] ? Color.FromArgb(255, outc[i]) : Color.Transparent);
            }
        return b;
    }

    /// <summary>Vergrößerte Vorschau mehrerer Sprites nebeneinander auf Grasgrund, mit Namen.</summary>
    public static Bitmap Sheet(Bitmap[] sprites, string[] names, int scale)
    {
        int pad = 8 * scale, cellH = 0, totalW = pad;
        foreach (Bitmap s in sprites) { cellH = Math.Max(cellH, s.Height * scale); totalW += s.Width * scale + pad; }
        int labelH = 14 * scale / 2 + 8;
        Bitmap sheet = new Bitmap(totalW, cellH + pad * 2 + labelH, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(sheet))
        {
            g.Clear(P("Gras_4"));
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
            int x = pad;
            using (Font f = new Font("Segoe UI", 6 * scale / 2f, FontStyle.Bold))
            using (Brush br = new SolidBrush(P("Neutral_7")))
            using (Brush sh = new SolidBrush(P("Neutral_1")))
                for (int k = 0; k < sprites.Length; k++)
                {
                    Bitmap s = sprites[k]; int w = s.Width * scale, h = s.Height * scale;
                    int y = pad + cellH - h;
                    // weicher Bodenschatten
                    using (Brush sb = new SolidBrush(Color.FromArgb(90, P("Gras_1"))))
                        g.FillEllipse(sb, x + w * 0.2f, y + h - 5 * scale, w * 0.6f, 6 * scale);
                    g.DrawImage(s, new Rectangle(x, y, w, h));
                    SizeF sz = g.MeasureString(names[k], f);
                    float tx = x + (w - sz.Width) / 2, ty = pad + cellH + 6;
                    g.DrawString(names[k], f, sh, tx + 2, ty + 2);
                    g.DrawString(names[k], f, br, tx, ty);
                    x += w + pad;
                }
        }
        return sheet;
    }
}
