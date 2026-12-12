using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;

public class Ramp
{
    public string Name;
    public double[] L, C, H;
    public Color[] Cols;
    public Ramp(string name, double[] l, double[] c, double[] h) { Name = name; L = l; C = c; H = h; }
}

public static class PaletteGenerator
{
    // ---------- OKLab / OKLCH ----------
    static double Enc(double x) { x = Math.Max(0, Math.Min(1, x)); return x <= 0.0031308 ? 12.92 * x : 1.055 * Math.Pow(x, 1 / 2.4) - 0.055; }
    static double Dec(double x) { return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }

    static double[] LabToLin(double L, double a, double b)
    {
        double l_ = L + 0.3963377774 * a + 0.2158037573 * b;
        double m_ = L - 0.1055613458 * a - 0.0638541728 * b;
        double s_ = L - 0.0894841775 * a - 1.2914855480 * b;
        double l = l_ * l_ * l_, m = m_ * m_ * m_, s = s_ * s_ * s_;
        return new double[] {
            4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s,
           -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s,
           -0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s };
    }

    public static double[] ToLab(Color c)
    {
        double r = Dec(c.R / 255.0), g = Dec(c.G / 255.0), b = Dec(c.B / 255.0);
        double l = Math.Pow(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b, 1 / 3.0);
        double m = Math.Pow(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b, 1 / 3.0);
        double s = Math.Pow(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b, 1 / 3.0);
        return new double[] {
            0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s,
            1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s,
            0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s };
    }

    // OKLCH -> sRGB, Chroma wird reduziert, bis die Farbe im sRGB-Raum liegt
    public static Color Oklch(double L, double C, double h)
    {
        double hr = h * Math.PI / 180;
        for (double c = C; c >= 0; c -= 0.002)
        {
            double[] rgb = LabToLin(L, c * Math.Cos(hr), c * Math.Sin(hr));
            if (rgb[0] >= -1e-4 && rgb[0] <= 1.0001 && rgb[1] >= -1e-4 && rgb[1] <= 1.0001 && rgb[2] >= -1e-4 && rgb[2] <= 1.0001)
                return Color.FromArgb((int)Math.Round(Enc(rgb[0]) * 255), (int)Math.Round(Enc(rgb[1]) * 255), (int)Math.Round(Enc(rgb[2]) * 255));
        }
        double[] g = LabToLin(L, 0, 0);
        int v = (int)Math.Round(Enc(g[0]) * 255);
        return Color.FromArgb(v, v, v);
    }

    public static double Dist(Color a, Color b)
    {
        double[] x = ToLab(a), y = ToLab(b);
        return Math.Sqrt((x[0] - y[0]) * (x[0] - y[0]) + (x[1] - y[1]) * (x[1] - y[1]) + (x[2] - y[2]) * (x[2] - y[2]));
    }

    // Deuteranopie (Machado 2009, Schweregrad 1.0) in linearem RGB
    public static Color Deut(Color c)
    {
        double r = Dec(c.R / 255.0), g = Dec(c.G / 255.0), b = Dec(c.B / 255.0);
        double R = 0.367322 * r + 0.860646 * g - 0.227968 * b;
        double G = 0.280085 * r + 0.672501 * g + 0.047413 * b;
        double B = -0.011820 * r + 0.042940 * g + 0.968881 * b;
        return Color.FromArgb((int)Math.Round(Enc(R) * 255), (int)Math.Round(Enc(G) * 255), (int)Math.Round(Enc(B) * 255));
    }

    public static Color Gray(Color c)
    {
        double[] g = LabToLin(ToLab(c)[0], 0, 0);
        int v = (int)Math.Round(Enc(g[0]) * 255);
        return Color.FromArgb(v, v, v);
    }

    static string Hex(Color c) { return string.Format("{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B); }

    // ---------- Palette ----------
    public static List<Ramp> Ramps = new List<Ramp>();
    static Ramp R(string n) { foreach (Ramp r in Ramps) if (r.Name == n) return r; return null; }

    // k = Sättigungsfaktor (1.0 = Variante B, Gras_5 = Chroma 0.156 wie die Gras-Tiles)
    static void Build(double k)
    {
        // Gemeinsames Dunkel (Pflaume, = Umriss) bis gemeinsames Hell (Creme); Mitten leicht violett getönt
        Ramps.Add(new Ramp("Neutral",
            new[] { .17, .28, .40, .52, .65, .80, .965 },
            new[] { .055, .052, .045, .038, .030, .032, .036 },
            new double[] { 325, 318, 308, 295, 60, 80, 92 }));
        // Gras: Mitte = Farbe der Gras-Tiles (128°, L .61); Schatten satt Richtung Blaugrün, Lichter Richtung Gelb
        Ramps.Add(new Ramp("Gras",
            new[] { .30, .39, .47, .54, .61, .72, .84 },
            new[] { .085, .115, .135, .150, .156, .148, .125 },
            new double[] { 168, 156, 146, 136, 128, 118, 110 }));
        // Stein: warmes Olivgrau (Rusks Steinhaut, Fels, Ruinen, Stoffe)
        Ramps.Add(new Ramp("Stein",
            new[] { .34, .44, .54 },
            new[] { .028, .034, .036 },
            new double[] { 110, 106, 102 }));
        // Kühlgrau: gedämpftes Nachtblau-Grau (Schatten, Nacht, Vehyrs Umhang, Morvaines Friedhof)
        Ramps.Add(new Ramp("Kuehlgrau",
            new[] { .24, .36, .50 },
            new[] { .035, .042, .042 },
            new double[] { 262, 255, 248 }));
        // Erde: wärmer/orangefarbener, damit sie neben sattem Grün nicht matschig wirkt
        Ramps.Add(new Ramp("Erde",
            new[] { .37, .46, .55, .65, .76 },
            new[] { .070, .088, .098, .096, .080 },
            new double[] { 30, 40, 50, 60, 76 }));
        Ramps.Add(new Ramp("Bernstein",
            new[] { .55, .66, .76, .86, .94 },
            new[] { .140, .165, .170, .160, .110 },
            new double[] { 58, 68, 78, 88, 98 }));
        Ramps.Add(new Ramp("Feuer",
            new[] { .50, .59, .68, .77 },
            new[] { .190, .210, .200, .170 },
            new double[] { 37, 44, 51, 60 }));
        // Gefahr: bleibt in beiden Varianten maximal gesättigt (Signal)
        Ramps.Add(new Ramp("Gefahr",
            new[] { .30, .41, .52, .62, .80 },
            new[] { .110, .170, .215, .250, .120 },
            new double[] { 15, 20, 25, 28, 18 }));
        Ramps.Add(new Ramp("Haut",
            new[] { .64, .74, .83, .91 },
            new[] { .090, .080, .064, .044 },
            new double[] { 30, 40, 52, 68 }));
        Ramps.Add(new Ramp("Wasser",
            new[] { .28, .37, .47, .58, .69, .81 },
            new[] { .110, .150, .180, .170, .140, .090 },
            new double[] { 275, 268, 262, 255, 246, 236 }));
        Ramps.Add(new Ramp("Tuerkis",
            new[] { .48, .60, .72, .83, .92 },
            new[] { .095, .130, .145, .130, .080 },
            new double[] { 215, 205, 198, 192, 185 }));
        // Wind: hell & blass, Silberblau
        Ramps.Add(new Ramp("Wind",
            new[] { .66, .76, .85, .93 },
            new[] { .035, .040, .035, .025 },
            new double[] { 225, 220, 212, 200 }));
        Ramps.Add(new Ramp("Tod",
            new[] { .22, .31, .41, .51, .64, .80 },
            new[] { .090, .140, .175, .190, .180, .110 },
            new double[] { 305, 313, 320, 327, 333, 340 }));
        // Farbe 65: warmes, fast neutrales Dunkelbraun zwischen Neutral_1 (Pflaume) und Stein_1 –
        // für dunkle, warme Flächen (Rusks Schatten/Hintergrund), die sonst lila, blau oder grün kippen.
        // Bewusst am Ende angehängt, damit die Namen und Positionen der ersten 64 Farben gleich bleiben.
        Ramps.Add(new Ramp("Tiefbraun",
            new[] { .22 },
            new[] { .022 },
            new double[] { 60 }));

        foreach (Ramp r in Ramps)
        {
            double f = (r.Name == "Gefahr") ? 1.0 : k;
            r.Cols = new Color[r.L.Length];
            for (int i = 0; i < r.L.Length; i++) r.Cols[i] = Oklch(r.L[i], r.C[i] * f, r.H[i]);
        }
    }

    // Bild auf die Palette umrechnen (nächste Farbe in OKLab)
    static Bitmap Quantize(Bitmap src, List<Color> pal)
    {
        List<double[]> labs = new List<double[]>();
        foreach (Color c in pal) labs.Add(ToLab(c));
        Dictionary<int, Color> cache = new Dictionary<int, Color>();
        Bitmap r = new Bitmap(src.Width, src.Height);
        for (int y = 0; y < src.Height; y++)
            for (int x = 0; x < src.Width; x++)
            {
                Color c = src.GetPixel(x, y);
                int key = c.ToArgb();
                Color best;
                if (!cache.TryGetValue(key, out best))
                {
                    double[] l = ToLab(c); double bd = 1e9; best = pal[0];
                    for (int i = 0; i < labs.Count; i++)
                    {
                        double d = (l[0] - labs[i][0]) * (l[0] - labs[i][0]) + (l[1] - labs[i][1]) * (l[1] - labs[i][1]) + (l[2] - labs[i][2]) * (l[2] - labs[i][2]);
                        if (d < bd) { bd = d; best = pal[i]; }
                    }
                    cache[key] = best;
                }
                r.SetPixel(x, y, best);
            }
        return r;
    }
    // ---------- Testszene ----------
    static Bitmap _b;
    static void P(int x, int y, Color c) { if (x >= 0 && y >= 0 && x < _b.Width && y < _b.Height) _b.SetPixel(x, y, c); }
    static int Hash(int x, int y, int s) { unchecked { int h = x * 374761393 + y * 668265263 + s * 982451653; h = (h ^ (h >> 13)) * 1274126177; return (h ^ (h >> 16)) & 0x7fffffff; } }

    static void Ellipse(int cx, int cy, int rx, int ry, Color fill, Color shade, Color light, bool outline)
    {
        Color o = R("Neutral").Cols[0];
        for (int y = -ry - 1; y <= ry + 1; y++)
            for (int x = -rx - 1; x <= rx + 1; x++)
            {
                double d = (x * x) / (double)(rx * rx) + (y * y) / (double)(ry * ry);
                double dOut = (x * x) / (double)((rx + 1) * (rx + 1)) + (y * y) / (double)((ry + 1) * (ry + 1));
                if (d <= 1)
                {
                    Color c = fill;
                    if (x + y * 0.6 > rx * 0.35) c = shade;
                    else if (x + y * 0.6 < -rx * 0.55) c = light;
                    P(cx + x, cy + y, c);
                }
                else if (outline && dOut <= 1) P(cx + x, cy + y, o);
            }
    }

    static void Hero(int x, int y, Color[] body, int b, Color[] hair, int h, Color skin, Color accent)
    {
        Ellipse(x, y + 8, 6, 2, R("Gras").Cols[3], R("Gras").Cols[3], R("Gras").Cols[3], false); // Schatten
        Ellipse(x, y, 5, 7, body[b], body[b - 1], body[b + 1], true);
        Ellipse(x, y - 9, 4, 4, skin, R("Haut").Cols[1], R("Haut").Cols[3], true);
        for (int i = -4; i <= 4; i++) { P(x + i, y - 13, hair[h]); P(x + i, y - 12, hair[h + 1]); }
        P(x - 4, y - 11, hair[h]); P(x + 4, y - 11, hair[h - 1]); P(x - 4, y - 10, hair[h]); P(x + 4, y - 10, hair[h - 1]);
        P(x - 2, y - 9, R("Neutral").Cols[0]); P(x + 2, y - 9, R("Neutral").Cols[0]);
        P(x + 7, y - 2, accent); P(x + 8, y - 3, accent); P(x + 7, y - 3, accent);
    }

    static void Scene(Bitmap b)
    {
        _b = b;
        Color[] g = R("Gras").Cols, e = R("Erde").Cols, n = R("Neutral").Cols, w = R("Wasser").Cols, t = R("Tuerkis").Cols,
                f = R("Feuer").Cols, d = R("Gefahr").Cols, a = R("Bernstein").Cols, tod = R("Tod").Cols, wi = R("Wind").Cols, h = R("Haut").Cols, st = R("Stein").Cols;

        // Boden: grasig-warm, ruhig (Stufen 4–6)
        for (int y = 0; y < b.Height; y++)
            for (int x = 0; x < b.Width; x++)
            {
                int cell = Hash(x / 6, y / 5, 1) % 10;
                Color c = cell < 5 ? g[4] : cell < 8 ? g[5] : g[3];
                int px = Hash(x, y, 2) % 100;
                if (px < 4) c = g[6]; else if (px < 7) c = g[2];
                P(x, y, c);
            }
        // Weg
        for (int x = 0; x < b.Width; x++)
        {
            int cy = 128 + (int)(Math.Sin(x / 28.0) * 10);
            for (int y = cy - 6; y <= cy + 6; y++)
            {
                Color c = (y == cy - 6 || y == cy + 6) ? e[2] : (Hash(x, y, 3) % 9 == 0 ? e[2] : (Hash(x, y, 4) % 7 == 0 ? e[4] : e[3]));
                P(x, y, c);
            }
        }
        // Teich
        for (int y = -14; y <= 14; y++)
            for (int x = -26; x <= 26; x++)
            {
                double dd = x * x / 676.0 + y * y / 196.0;
                if (dd <= 1) P(262 + x, 40 + y, dd > 0.75 ? w[2] : (Hash(x, y, 5) % 23 == 0 ? t[3] : (y < -6 ? w[4] : w[3])));
                else if (dd <= 1.18) P(262 + x, 40 + y, e[2]);
            }
        // Blumen
        for (int i = 0; i < 40; i++)
        {
            int x = Hash(i, 7, 6) % b.Width, y = Hash(i, 9, 6) % 110;
            Color c = i % 3 == 0 ? n[6] : i % 3 == 1 ? tod[5] : a[3];
            P(x, y, c); P(x + 1, y, g[3]);
        }
        // Bäume
        int[,] trees = { { 20, 30 }, { 40, 18 }, { 300, 150 }, { 12, 160 } };
        for (int i = 0; i < trees.GetLength(0); i++)
        {
            int tx = trees[i, 0], ty = trees[i, 1];
            Ellipse(tx, ty + 14, 9, 3, g[3], g[3], g[3], false);
            for (int y = 6; y < 14; y++) { P(tx - 1, ty + y, e[1]); P(tx, ty + y, e[2]); P(tx + 1, ty + y, e[1]); }
            Ellipse(tx, ty, 10, 9, g[2], g[1], g[4], true);
        }

        // Gegner (Tod/Neutral/Erde, mittlere Helligkeit, Umriss)
        int[,] en = { { 150, 30 }, { 175, 45 }, { 200, 28 }, { 222, 70 }, { 130, 62 }, { 245, 95 }, { 120, 100 }, { 210, 160 }, { 290, 110 }, { 95, 150 } };
        for (int i = 0; i < en.GetLength(0); i++)
        {
            int ex = en[i, 0], ey = en[i, 1];
            Ellipse(ex, ey + 6, 5, 2, g[3], g[3], g[3], false);
            if (i % 3 == 0) Ellipse(ex, ey, 5, 5, tod[3], tod[2], tod[4], true);
            else if (i % 3 == 1) Ellipse(ex, ey, 5, 5, st[1], st[0], st[2], true);
            else Ellipse(ex, ey, 5, 5, e[1], e[0], e[2], true);
            P(ex - 2, ey - 1, d[3]); P(ex + 1, ey - 1, d[3]);
        }

        // Helden
        Hero(60, 88, f, 1, d, 2, h[3], a[3]);            // Esmeralda: Feuer
        Hero(82, 104, e, 2, e, 1, e[3], a[3]);           // Rusk: Erde + Bernstein
        Hero(104, 82, w, 3, t, 2, h[3], w[5]);           // Thalira: Wasser
        Hero(70, 62, wi, 1, R("Kuehlgrau").Cols, 1, h[2], wi[3]);          // Vehyr: Wind (hell & blass)
        Hero(92, 54, tod, 3, tod, 1, n[6], tod[5]);      // Morvaine: Tod
        // Rusks Bernstein-Risse
        P(81, 101, a[2]); P(82, 102, a[3]); P(83, 103, a[2]); P(82, 106, a[2]);

        // Gefahr: rote Geschosse mit dunklem Umriss + Warnkreis
        int[,] shots = { { 140, 84 }, { 160, 78 }, { 182, 92 }, { 136, 118 } };
        for (int i = 0; i < shots.GetLength(0); i++) Ellipse(shots[i, 0], shots[i, 1], 2, 2, d[3], d[2], d[4], true);
        for (int k = 0; k < 360; k += 3)
        {
            double r = k * Math.PI / 180;
            P(250 + (int)(Math.Cos(r) * 18), 150 + (int)(Math.Sin(r) * 10), d[3]);
            P(250 + (int)(Math.Cos(r) * 19), 150 + (int)(Math.Sin(r) * 11), n[0]);
        }

        // Erfahrung (Türkis) und Gold (Bernstein)
        int[,] xp = { { 150, 120 }, { 170, 110 }, { 190, 135 }, { 230, 120 }, { 200, 100 } };
        for (int i = 0; i < xp.GetLength(0); i++)
        {
            int x = xp[i, 0], y = xp[i, 1];
            P(x, y - 2, n[0]); P(x - 1, y - 1, n[0]); P(x + 1, y - 1, n[0]); P(x - 2, y, n[0]); P(x + 2, y, n[0]); P(x - 1, y + 1, n[0]); P(x + 1, y + 1, n[0]); P(x, y + 2, n[0]);
            P(x, y - 1, t[4]); P(x - 1, y, t[3]); P(x, y, t[2]); P(x + 1, y, t[1]); P(x, y + 1, t[1]);
        }
        Ellipse(120, 140, 2, 2, a[2], a[1], a[4], true);
        Ellipse(126, 143, 2, 2, a[2], a[1], a[4], true);

        // Feuer-Effekt bei Esmeralda, Wind-Streifen bei Vehyr
        for (int i = 0; i < 14; i++) P(48 + Hash(i, 1, 8) % 6, 80 + Hash(i, 2, 8) % 10, i % 4 == 0 ? a[4] : f[1 + Hash(i, 3, 8) % 3]);
        for (int i = 0; i < 12; i++) { P(56 + i, 58, wi[3]); P(58 + i, 66, wi[2]); }
    }

    static Bitmap Map(Bitmap src, Func<Color, Color> f)
    {
        Bitmap r = new Bitmap(src.Width, src.Height);
        for (int y = 0; y < src.Height; y++) for (int x = 0; x < src.Width; x++) r.SetPixel(x, y, f(src.GetPixel(x, y)));
        return r;
    }

    public static string Run(string outDir, string previewPath, double sat, string title, string tileDir)
    {
        Ramps.Clear();
        Build(sat);
        StringBuilder log = new StringBuilder();
        List<Color> all = new List<Color>();
        List<string> names = new List<string>();
        foreach (Ramp r in Ramps) for (int i = 0; i < r.Cols.Length; i++) { all.Add(r.Cols[i]); names.Add(r.Name + "_" + (i + 1)); }
        log.AppendLine("Farben: " + all.Count);

        // Prüfung: zu ähnliche Farben
        for (int i = 0; i < all.Count; i++)
            for (int j = i + 1; j < all.Count; j++)
                if (Dist(all[i], all[j]) < 0.045) log.AppendLine(string.Format("  ähnlich: {0} {1} / {2} {3}  dE={4:0.000}", names[i], Hex(all[i]), names[j], Hex(all[j]), Dist(all[i], all[j])));

        // Prüfung: Element-Mitten unter Deuteranopie
        string[] el = { "Feuer_3", "Erde_4", "Wind_2", "Wasser_4", "Tod_4", "Gras_5", "Gefahr_3", "Tuerkis_3", "Bernstein_3" };
        log.AppendLine("Deuteranopie-Abstände (OKLab):");
        for (int i = 0; i < el.Length; i++)
            for (int j = i + 1; j < el.Length; j++)
            {
                Color x = all[names.IndexOf(el[i])], y = all[names.IndexOf(el[j])];
                double dd = Dist(Deut(x), Deut(y));
                if (dd < 0.10) log.AppendLine(string.Format("  knapp: {0} / {1}  dE={2:0.000} (normal {3:0.000})", el[i], el[j], dd, Dist(x, y)));
            }

        // Dateien
        StringBuilder hex = new StringBuilder(), gpl = new StringBuilder();
        gpl.Append("GIMP Palette\nName: Survivorgame\nColumns: 8\n#\n");
        for (int i = 0; i < all.Count; i++)
        {
            hex.Append(Hex(all[i]).ToLower()).Append('\n');
            gpl.Append(string.Format("{0,3} {1,3} {2,3}\t{3}\n", all[i].R, all[i].G, all[i].B, names[i]));
        }
        File.WriteAllText(Path.Combine(outDir, "Survivorgame_Palette.hex"), hex.ToString());
        File.WriteAllText(Path.Combine(outDir, "Survivorgame_Palette.gpl"), gpl.ToString());
        using (Bitmap p = new Bitmap(8, (all.Count + 7) / 8))
        {
            for (int i = 0; i < all.Count; i++) p.SetPixel(i % 8, i / 8, all[i]);
            p.Save(Path.Combine(outDir, "Survivorgame_Palette.png"), ImageFormat.Png);
        }

        // Vorschau: Palette + Szene in Farbe / Graustufen / Deuteranopie
        Bitmap scene = new Bitmap(320, 180);
        Scene(scene);
        Bitmap gray = Map(scene, Gray), deut = Map(scene, Deut);
        int S = 2, W = 320 * S, Hh = 180 * S;
        using (Bitmap img = new Bitmap(W * 2 + 30, Hh * 2 + 30 + 60 + 230))
        using (Graphics gfx = Graphics.FromImage(img))
        using (Font font = new Font("Segoe UI", 11, FontStyle.Bold))
        using (Font small = new Font("Consolas", 8))
        {
            gfx.Clear(all[0]);
            gfx.InterpolationMode = InterpolationMode.NearestNeighbor;
            gfx.PixelOffsetMode = PixelOffsetMode.Half;
            Brush txt = new SolidBrush(all[6]);
            gfx.DrawImage(scene, new Rectangle(10, 30, W, Hh));
            gfx.DrawImage(gray, new Rectangle(W + 20, 30, W, Hh));
            gfx.DrawImage(deut, new Rectangle(10, Hh + 60, W, Hh));
            gfx.DrawString("Farbe", font, txt, 10, 6);
            gfx.DrawString("Graustufen (Helligkeit)", font, txt, W + 20, 6);
            gfx.DrawString("Deuteranopie (Rot-Grün-Schwäche)", font, txt, 10, Hh + 36);
            gfx.DrawString("Palette (" + all.Count + ")", font, txt, W + 20, Hh + 36);
            int ox = W + 20, oy = Hh + 60, k = 0, row = 0;
            int sw = W / 8, sh = Hh / Ramps.Count;
            foreach (Ramp r in Ramps)
            {
                for (int i = 0; i < r.Cols.Length; i++)
                {
                    Rectangle rc = new Rectangle(ox + i * sw, oy + row * sh, sw, sh);
                    gfx.FillRectangle(new SolidBrush(r.Cols[i]), rc);
                    gfx.DrawString(Hex(r.Cols[i]), small, new SolidBrush(r.L[i] > 0.62 ? all[0] : all[6]), rc.X + 2, rc.Y + sh - 14);
                    k++;
                }
                gfx.DrawString(r.Name, small, new SolidBrush(r.L[0] > 0.62 ? all[0] : all[6]), ox + 2, oy + row * sh + 1);
                row++;
            }
            gfx.DrawString(title, font, txt, W + 200, Hh + 36);
            string[] tn = { "Grass1", "Forest1" };
            int tx = 10, ty = Hh * 2 + 100;
            gfx.DrawString("Tiles: Original  →  auf Palette umgerechnet", font, txt, 10, ty - 26);
            foreach (string t in tn)
            {
                using (Bitmap orig = new Bitmap(Path.Combine(tileDir, t + ".png")))
                using (Bitmap q = Quantize(orig, all))
                {
                    gfx.DrawImage(orig, new Rectangle(tx, ty, 190, 190)); tx += 200;
                    gfx.DrawImage(q, new Rectangle(tx, ty, 190, 190)); tx += 240;
                }
            }
            img.Save(previewPath, ImageFormat.Png);
        }
        return log.ToString();
    }
}
