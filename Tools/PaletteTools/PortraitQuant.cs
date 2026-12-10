using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class PortraitQuant
{
    static double Dec(double x) { return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }

    static double[] ToLab(double R, double G, double B)
    {
        double r = Dec(Math.Max(0, Math.Min(1, R))), g = Dec(Math.Max(0, Math.Min(1, G))), b = Dec(Math.Max(0, Math.Min(1, B)));
        double l = Math.Pow(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b, 1 / 3.0);
        double m = Math.Pow(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b, 1 / 3.0);
        double s = Math.Pow(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b, 1 / 3.0);
        return new double[] {
            0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s,
            1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s,
            0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s };
    }

    static List<Color> _pal;
    static List<double[]> _labs;
    static List<string> _names;
    static Dictionary<int, int> _cache;

    public static void LoadPalette(string gplPath)
    {
        _pal = new List<Color>(); _labs = new List<double[]>(); _names = new List<string>(); _cache = new Dictionary<int, int>();
        foreach (string line in File.ReadAllLines(gplPath))
        {
            string[] p = line.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            int r, g, b;
            if (p.Length < 4 || !int.TryParse(p[0], out r) || !int.TryParse(p[1], out g) || !int.TryParse(p[2], out b)) continue;
            Color c = Color.FromArgb(r, g, b);
            _pal.Add(c); _labs.Add(ToLab(r / 255.0, g / 255.0, b / 255.0)); _names.Add(p[3]);
        }
    }

    // Sperrt Palettenfarben (per Name, z. B. "Gefahr_4") für die folgende Umrechnung.
    public static void ExcludeColors(string[] names)
    {
        for (int i = _pal.Count - 1; i >= 0; i--)
            if (Array.IndexOf(names, _names[i]) >= 0) { _pal.RemoveAt(i); _labs.RemoveAt(i); _names.RemoveAt(i); }
        _cache = new Dictionary<int, int>();
    }

    static int Nearest(int r, int g, int b)
    {
        r = Math.Max(0, Math.Min(255, r)); g = Math.Max(0, Math.Min(255, g)); b = Math.Max(0, Math.Min(255, b));
        int key = (r << 16) | (g << 8) | b, idx;
        if (_cache.TryGetValue(key, out idx)) return idx;
        double[] l = ToLab(r / 255.0, g / 255.0, b / 255.0);
        double bd = 1e9; idx = 0;
        for (int i = 0; i < _labs.Count; i++)
        {
            double d = (l[0] - _labs[i][0]) * (l[0] - _labs[i][0]) + (l[1] - _labs[i][1]) * (l[1] - _labs[i][1]) + (l[2] - _labs[i][2]) * (l[2] - _labs[i][2]);
            if (d < bd) { bd = d; idx = i; }
        }
        _cache[key] = idx;
        return idx;
    }

    static double Enc(double x) { x = Math.Max(0, Math.Min(1, x)); return x <= 0.0031308 ? 12.92 * x : 1.055 * Math.Pow(x, 1 / 2.4) - 0.055; }

    static Color FromLab(double L, double a, double b)
    {
        double l_ = L + 0.3963377774 * a + 0.2158037573 * b;
        double m_ = L - 0.1055613458 * a - 0.0638541728 * b;
        double s_ = L - 0.0894841775 * a - 1.2914855480 * b;
        double l = l_ * l_ * l_, m = m_ * m_ * m_, s = s_ * s_ * s_;
        double R = 4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s;
        double G = -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s;
        double B = -0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s;
        return Color.FromArgb((int)Math.Round(Enc(R) * 255), (int)Math.Round(Enc(G) * 255), (int)Math.Round(Enc(B) * 255));
    }

    /// <summary>Farbtöne im Bereich hMin..hMax (OKLCH) um rot Grad drehen; dunklere Töne (L < lMax) zusätzlich abdunkeln, Chroma skalieren.</summary>
    public static Bitmap Recolor(Bitmap src, double hMin, double hMax, double rot, double darken, double lMax, double chromaMul)
    {
        Bitmap r = new Bitmap(src.Width, src.Height, PixelFormat.Format24bppRgb);
        for (int y = 0; y < src.Height; y++)
            for (int x = 0; x < src.Width; x++)
            {
                Color c = src.GetPixel(x, y);
                double[] lab = ToLab(c.R / 255.0, c.G / 255.0, c.B / 255.0);
                double C = Math.Sqrt(lab[1] * lab[1] + lab[2] * lab[2]);
                double h = Math.Atan2(lab[2], lab[1]) * 180 / Math.PI; if (h < 0) h += 360;
                // weicher Übergang an den Rändern des Bereichs (15°), sehr graue Pixel bleiben unverändert
                double w = Math.Min(1, Math.Min((h - hMin) / 15.0, (hMax - h) / 15.0));
                w = Math.Max(0, w) * Math.Min(1, C / 0.03);
                if (w <= 0) { r.SetPixel(x, y, c); continue; }
                double nh = (h + rot * w) * Math.PI / 180;
                double nC = C * (1 + (chromaMul - 1) * w);
                double nL = lab[0] - (lab[0] < lMax ? darken * w * Math.Min(1, (lMax - lab[0]) / 0.1) : 0);
                r.SetPixel(x, y, FromLab(nL, nC * Math.Cos(nh), nC * Math.Sin(nh)));
            }
        return r;
    }

    public static double SkinChromaCap = 0.048, SkinDarken = 0.0, SkinPaleLimit = 0.025, SkinHighlightDamp = 0.0, SkinContrast = 1.0, SkinMidL = 0.68, SkinMaxL = 0.97, SkinMaxBand = 0.03;

    /// <summary>
    /// Zielgerichtetes Umfärben: Töne im Bereich hMin..hMax wandern auf den Zielfarbton
    /// (helle Töne auf targetLight), dunkle werden abgedunkelt und stärker gesättigt, helle nur leicht.
    /// Hauttöne (skinMin..skinMax, hell) bekommen mehr Sättigung.
    /// </summary>
    // Glut verstärken: Pixel im Farbtonbereich hMin–hMax mit Sättigung über minC werden zum Zielfarbton
    // gedreht, gesättigt und aufgehellt (weicher Übergang ab minC). Für Rusks Lavarisse -> Bernstein.
    public static Bitmap BoostGlow(Bitmap src, double hMin, double hMax, double minC, double targetHue, double chromaMul, double lighten)
    {
        int W = src.Width, H = src.Height;
        Bitmap r = new Bitmap(W, H, PixelFormat.Format24bppRgb);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                Color c = src.GetPixel(x, y);
                double[] lab = ToLab(c.R / 255.0, c.G / 255.0, c.B / 255.0);
                double L = lab[0], C = Math.Sqrt(lab[1] * lab[1] + lab[2] * lab[2]);
                double h = Math.Atan2(lab[2], lab[1]) * 180 / Math.PI; if (h < 0) h += 360;
                double w = Math.Max(0, Math.Min(1, Math.Min((h - hMin) / 10.0, (hMax - h) / 10.0)));
                w *= Math.Max(0, Math.Min(1, (C - minC) / 0.03));
                if (w <= 0) { r.SetPixel(x, y, c); continue; }
                double nh = h + (targetHue - h) * w, nC = C * (1 + (chromaMul - 1) * w), nL = Math.Min(0.95, L + lighten * w);
                double rad = nh * Math.PI / 180;
                r.SetPixel(x, y, FromLab(nL, nC * Math.Cos(rad), nC * Math.Sin(rad)));
            }
        return r;
    }

    public static Bitmap RecolorTarget(Bitmap src, double hMin, double hMax, double targetDark, double targetLight,
                                       double darken, double chromaDark, double chromaLight,
                                       double skinMin, double skinMax, double skinHue, double skinChroma)
    {
        int W = src.Width, H = src.Height;
        double[] aL = new double[W * H], aC = new double[W * H], aH = new double[W * H], aS = new double[W * H];

        // Pass 1: Lab-Werte und Haut-Wahrscheinlichkeit über den Farbton
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                Color c = src.GetPixel(x, y);
                double[] lab = ToLab(c.R / 255.0, c.G / 255.0, c.B / 255.0);
                double L = lab[0], C = Math.Sqrt(lab[1] * lab[1] + lab[2] * lab[2]);
                double h = Math.Atan2(lab[2], lab[1]) * 180 / Math.PI; if (h < 0) h += 360;
                double s = Math.Min(1, Math.Min((h - skinMin) / 12.0, (skinMax - h) / 12.0));
                // Obergrenze der Hauthelligkeit (Thalira final: 0.97/0.03; 0.995/0.02 erfasst auch Stirn-Glanzlichter)
                s = Math.Max(0, s) * Math.Max(0, Math.Min(1, (L - 0.40) / 0.15)) * Math.Max(0, Math.Min(1, (SkinMaxL - L) / SkinMaxBand)) * (C > 0.006 ? 1 : 0);
                int i = y * W + x; aL[i] = L; aC[i] = C; aH[i] = h; aS[i] = s;
            }

        // Pass 2: Hautanteil in der Umgebung (Box-Filter über Integralbild, Radius 28 px)
        int R = 28;
        double[] integ = new double[(W + 1) * (H + 1)];
        for (int y = 0; y < H; y++)
        {
            double row = 0;
            for (int x = 0; x < W; x++) { row += aS[y * W + x]; integ[(y + 1) * (W + 1) + x + 1] = integ[y * (W + 1) + x + 1] + row; }
        }

        Bitmap r = new Bitmap(W, H, PixelFormat.Format24bppRgb);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x;
                double L = aL[i], C = aC[i], h = aH[i];
                double nL = L, nC = C, nh = h;
                int x0 = Math.Max(0, x - R), x1 = Math.Min(W, x + R + 1), y0 = Math.Max(0, y - R), y1 = Math.Min(H, y + R + 1);
                double frac = (integ[y1 * (W + 1) + x1] - integ[y0 * (W + 1) + x1] - integ[y1 * (W + 1) + x0] + integ[y0 * (W + 1) + x0]) / ((x1 - x0) * (y1 - y0));

                // Anteil "hell" (0 = dunkles Wasser, 1 = Haar/Lichter)
                double light = Math.Max(0, Math.Min(1, (L - 0.62) / 0.18));

                double w = Math.Min(1, Math.Min((h - hMin) / 15.0, (hMax - h) / 15.0));
                w = Math.Max(0, w) * Math.Min(1, C / 0.025);
                if (w > 0)
                {
                    double target = targetDark + (targetLight - targetDark) * light;
                    nh = h + (target - h) * w;
                    double mul = chromaDark + (chromaLight - chromaDark) * light;
                    nC = C * (1 + (mul - 1) * w);
                    nL = L - darken * w * (1 - light);
                }

                // Haut: über den Farbton erkannt ODER blasses Pixel (kaum Farbe, hell) mitten in Hautfläche (Stirn, Glanzlichter)
                double s = aS[i];
                bool paleInSkin = C < 0.02 && L > 0.55 && L < 0.995 && w <= 0;
                if (paleInSkin) s = Math.Max(s, Math.Max(0, Math.Min(1, (frac - 0.35) / 0.25)));
                if (s > 0)
                {
                    // blasse Haut satter machen (gedeckelt); Wangenrot behält seinen Farbton weitgehend
                    double boosted = Math.Max(Math.Min(C * skinChroma, SkinChromaCap), paleInSkin ? SkinChromaCap * 0.75 : 0);
                    nC = C + (Math.Max(C, boosted) - C) * s;
                    double pale = Math.Max(0, 1 - C / SkinPaleLimit);
                    double dh = ((skinHue - h + 540) % 360) - 180; // kürzester Weg auf dem Farbkreis
                    nh = h + dh * s * 0.7 * pale;
                    if (C < 0.008) nh = skinHue; // Farbton bei fast grauen Pixeln ist unzuverlässig
                    nL = L - SkinDarken * s;
                    // Glanzlichter der Haut zusätzlich dämpfen (dunklerer Teint hat weichere Lichter)
                    if (L > 0.80) nL -= (L - 0.80) * SkinHighlightDamp * s;
                    // Hauthelligkeit zur Mitte hin zusammenziehen (gleichmäßigerer Teint, Formen bleiben erhalten)
                    nL = SkinMidL + (nL - SkinMidL) * (1 - (1 - SkinContrast) * s);
                }

                double rad = nh * Math.PI / 180;
                r.SetPixel(x, y, FromLab(nL, nC * Math.Cos(rad), nC * Math.Sin(rad)));
            }
        return r;
    }

    /// <summary>Gewichtung der Helligkeit beim Farbabgleich (1 = rein perzeptuell, >1 = Formen/Helligkeit bevorzugen).</summary>
    public static double LWeight = 1.0;

    static int NearestLab(double L, double a, double b)
    {
        double bd = 1e9; int idx = 0;
        for (int i = 0; i < _labs.Count; i++)
        {
            double dl = (L - _labs[i][0]) * LWeight, da = a - _labs[i][1], db = b - _labs[i][2];
            double d = dl * dl + da * da + db * db;
            if (d < bd) { bd = d; idx = i; }
        }
        return idx;
    }

    /// <summary>Umrechnen mit Helligkeitsgewichtung; diffusion > 0 = Floyd-Steinberg-Fehlerverteilung in OKLab (Stärke 0..1).</summary>
    public static Bitmap QuantizeDetail(Bitmap src, double diffusion, Dictionary<string, int> usage)
    {
        int w = src.Width, h = src.Height;
        double[,,] lab = new double[w, h, 3];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color c = src.GetPixel(x, y);
                double[] l = ToLab(c.R / 255.0, c.G / 255.0, c.B / 255.0);
                lab[x, y, 0] = l[0]; lab[x, y, 1] = l[1]; lab[x, y, 2] = l[2];
            }
        Bitmap r = new Bitmap(w, h, PixelFormat.Format24bppRgb);
        for (int y = 0; y < h; y++)
        {
            bool ltr = (y % 2 == 0); // Serpentine, vermeidet Richtungsartefakte
            for (int k = 0; k < w; k++)
            {
                int x = ltr ? k : w - 1 - k;
                int i = NearestLab(lab[x, y, 0], lab[x, y, 1], lab[x, y, 2]);
                r.SetPixel(x, y, _pal[i]);
                if (usage != null) { int n; usage.TryGetValue(_names[i], out n); usage[_names[i]] = n + 1; }
                if (diffusion <= 0) continue;
                int dir = ltr ? 1 : -1;
                for (int ch = 0; ch < 3; ch++)
                {
                    double e = (lab[x, y, ch] - _labs[i][ch]) * diffusion;
                    if (x + dir >= 0 && x + dir < w) lab[x + dir, y, ch] += e * 7 / 16;
                    if (y + 1 < h)
                    {
                        if (x - dir >= 0 && x - dir < w) lab[x - dir, y + 1, ch] += e * 3 / 16;
                        lab[x, y + 1, ch] += e * 5 / 16;
                        if (x + dir >= 0 && x + dir < w) lab[x + dir, y + 1, ch] += e * 1 / 16;
                    }
                }
            }
        }
        return r;
    }

    static readonly int[,] Bayer4 ={ { 0, 8, 2, 10 }, { 12, 4, 14, 6 }, { 3, 11, 1, 9 }, { 15, 7, 13, 5 } };

    /// <summary>Bild auf die Palette umrechnen; spread > 0 = geordnetes 4x4-Dithering (Stärke in RGB-Stufen).</summary>
    public static Bitmap Quantize(Bitmap src, double spread, Dictionary<string, int> usage)
    {
        Bitmap r = new Bitmap(src.Width, src.Height, PixelFormat.Format24bppRgb);
        for (int y = 0; y < src.Height; y++)
            for (int x = 0; x < src.Width; x++)
            {
                Color c = src.GetPixel(x, y);
                int off = spread > 0 ? (int)Math.Round(((Bayer4[y % 4, x % 4] + 0.5) / 16.0 - 0.5) * spread) : 0;
                int i = Nearest(c.R + off, c.G + off, c.B + off);
                r.SetPixel(x, y, _pal[i]);
                if (usage != null) { int n; usage.TryGetValue(_names[i], out n); usage[_names[i]] = n + 1; }
            }
        return r;
    }

    // Nur die Helligkeit schärfen (OKLab-L, unscharf maskieren gegen eine Fassung, die über blurSize x blurSize
    // weichgezeichnet ist). Farbton und Sättigung bleiben, daher keine farbigen Säume.
    public static Bitmap SharpenL(Bitmap src, int blurSize, double amount)
    {
        int W = src.Width, H = src.Height;
        Bitmap b1 = Resize(src, blurSize, blurSize, InterpolationMode.HighQualityBicubic);
        Bitmap blur = Resize(b1, W, H, InterpolationMode.HighQualityBicubic);
        b1.Dispose();
        Bitmap r = new Bitmap(W, H, PixelFormat.Format24bppRgb);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                Color c = src.GetPixel(x, y), d = blur.GetPixel(x, y);
                double[] a = ToLab(c.R / 255.0, c.G / 255.0, c.B / 255.0);
                double[] bl = ToLab(d.R / 255.0, d.G / 255.0, d.B / 255.0);
                double L = Math.Max(0, Math.Min(1, a[0] + amount * (a[0] - bl[0])));
                r.SetPixel(x, y, FromLab(L, a[1], a[2]));
            }
        blur.Dispose();
        return r;
    }

    public static Bitmap Resize(Image src, int w, int h, InterpolationMode mode)
    {
        Bitmap r = new Bitmap(w, h, PixelFormat.Format24bppRgb);
        using (Graphics g = Graphics.FromImage(r))
        {
            g.InterpolationMode = mode;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.SmoothingMode = SmoothingMode.None;
            using (ImageAttributes ia = new ImageAttributes())
            {
                ia.SetWrapMode(WrapMode.TileFlipXY); // keine dunklen Ränder beim Verkleinern
                g.DrawImage(src, new Rectangle(0, 0, w, h), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, ia);
            }
        }
        return r;
    }

    static string Top(Dictionary<string, int> u, int total, int n)
    {
        List<KeyValuePair<string, int>> l = new List<KeyValuePair<string, int>>(u);
        l.Sort(delegate (KeyValuePair<string, int> a, KeyValuePair<string, int> b) { return b.Value.CompareTo(a.Value); });
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        for (int i = 0; i < Math.Min(n, l.Count); i++) sb.Append(string.Format("{0} {1:0.0}%  ", l[i].Key, 100.0 * l[i].Value / total));
        return sb.ToString();
    }

    /// <summary>Drei Fassungen eines Porträts erzeugen + Vergleichsbild. crop = Gesichtsausschnitt in 1024er-Koordinaten (x, y, Größe).</summary>
    public static string Compare(string srcPath, string outDir, string name, int size, double spread, int cx, int cy, int cs)
    {
        System.Text.StringBuilder log = new System.Text.StringBuilder();
        using (Bitmap orig = new Bitmap(srcPath))
        {
            Dictionary<string, int> u1 = new Dictionary<string, int>(), u2 = new Dictionary<string, int>(), u3 = new Dictionary<string, int>();
            Bitmap v1 = Quantize(orig, 0, u1);
            Bitmap small = Resize(orig, size, size, InterpolationMode.HighQualityBicubic);
            Bitmap v2 = Quantize(small, 0, u2);
            Bitmap v3 = Quantize(small, spread, u3);
            v1.Save(Path.Combine(outDir, name + "_v1_voll.png"), ImageFormat.Png);
            v2.Save(Path.Combine(outDir, name + "_v2_" + size + ".png"), ImageFormat.Png);
            v3.Save(Path.Combine(outDir, name + "_v3_" + size + "_dither.png"), ImageFormat.Png);
            log.AppendLine("V1: " + u1.Count + " Farben  " + Top(u1, orig.Width * orig.Height, 8));
            log.AppendLine("V2: " + u2.Count + " Farben  " + Top(u2, size * size, 8));
            log.AppendLine("V3: " + u3.Count + " Farben  " + Top(u3, size * size, 8));

            int P = 380, gap = 12, top = 30;
            Bitmap[] imgs = { orig, v1, v2, v3 };
            string[] labels = { "Original (JPG)", "1: nur Palette, 1024 px", "2: " + size + " px", "3: " + size + " px + Dithering" };
            using (Bitmap sheet = new Bitmap(4 * P + 5 * gap, 2 * P + 2 * top + 3 * gap))
            using (Graphics g = Graphics.FromImage(sheet))
            using (Font f = new Font("Segoe UI", 11, FontStyle.Bold))
            {
                g.Clear(_pal[0]);
                Brush tb = new SolidBrush(_pal[6]);
                for (int i = 0; i < 4; i++)
                {
                    int x = gap + i * (P + gap);
                    g.DrawString(labels[i], f, tb, x, 6);
                    // Gesamtansicht
                    g.InterpolationMode = (i >= 2) ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(imgs[i], new Rectangle(x, top, P, P));
                    // Gesichtsausschnitt (pixelgenau)
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    double sc = imgs[i].Width / 1024.0;
                    Rectangle srcR = new Rectangle((int)(cx * sc), (int)(cy * sc), (int)(cs * sc), (int)(cs * sc));
                    g.DrawImage(imgs[i], new Rectangle(x, top + P + top + gap, P, P), srcR, GraphicsUnit.Pixel);
                }
                g.DrawString("Ausschnitt (pixelgenau vergrößert)", f, tb, gap, top + P + gap + 4);
                sheet.Save(Path.Combine(outDir, name + "_vergleich.png"), ImageFormat.Png);
            }
            v1.Dispose(); small.Dispose(); v2.Dispose(); v3.Dispose();
        }
        return log.ToString();
    }
}
