using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

// Sprites mit transparentem Hintergrund auf die Palette umrechnen (Regeln siehe README, Abschnitt Sprites):
// kein Dithering, nur erlaubte Farben, Einzelpixel mild bereinigen, dunkler Umriss AUSSEN um die Figur.
public static class SpriteQuant
{
    static double Dec(double x) { return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }

    static double[] ToLab(Color c)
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

    static double Dist(double[] a, double[] b)
    {
        double dl = a[0] - b[0], da = a[1] - b[1], db = a[2] - b[2];
        return Math.Sqrt(dl * dl + da * da + db * db);
    }

    public static List<string> Names = new List<string>();
    static List<Color> _pal = new List<Color>();
    static List<double[]> _labs = new List<double[]>();
    static List<bool> _allowed = new List<bool>();
    // Feste Zuordnung Quellfarbe (RGB ohne Alpha) -> Palettenindex; gilt auch für sonst nicht erlaubte Farben.
    static Dictionary<int, int> _override = new Dictionary<int, int>();

    // Lädt die Palette; der automatische Abgleich nutzt nur die erlaubten Farben.
    // allowed: Namen oder Reihen mit Stufenbereich, z. B. "Kuehlgrau_1-3", "Neutral_1", "Wind".
    public static void LoadPalette(string gplPath, string[] allowed)
    {
        Names.Clear(); _pal.Clear(); _labs.Clear(); _allowed.Clear(); _override.Clear();
        foreach (string line in File.ReadAllLines(gplPath))
        {
            string[] p = line.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            int r, g, b;
            if (p.Length < 4 || !int.TryParse(p[0], out r) || !int.TryParse(p[1], out g) || !int.TryParse(p[2], out b)) continue;
            Color c = Color.FromArgb(r, g, b);
            Names.Add(p[3]); _pal.Add(c); _labs.Add(ToLab(c));
            _allowed.Add(allowed == null || allowed.Length == 0 || IsAllowed(p[3], allowed));
        }
    }

    /// <summary>Quellfarbe (Hex, z. B. "EBDF9E") immer auf die genannte Palettenfarbe setzen, z. B. um Risse umzufärben.</summary>
    public static void AddOverride(string srcHex, string paletteName)
    {
        int i = Names.IndexOf(paletteName);
        if (i < 0) throw new ArgumentException("Unbekannte Palettenfarbe: " + paletteName);
        _override[System.Convert.ToInt32(srcHex.TrimStart('#'), 16)] = i;
    }

    static bool IsAllowed(string name, string[] allowed)
    {
        int us = name.LastIndexOf('_');
        string row = name.Substring(0, us); int step = int.Parse(name.Substring(us + 1));
        foreach (string a in allowed)
        {
            if (a == row || a == name) return true;
            int u = a.LastIndexOf('_');
            if (u < 0 || a.Substring(0, u) != row) continue;
            string[] range = a.Substring(u + 1).Split('-');
            if (range.Length == 2 && step >= int.Parse(range[0]) && step <= int.Parse(range[1])) return true;
        }
        return false;
    }

    static int Nearest(double[] lab, double lWeight)
    {
        double bd = 1e9; int idx = 0;
        for (int i = 0; i < _labs.Count; i++)
        {
            if (!_allowed[i]) continue;
            double dl = (lab[0] - _labs[i][0]) * lWeight, da = lab[1] - _labs[i][1], db = lab[2] - _labs[i][2];
            double d = dl * dl + da * da + db * db;
            if (d < bd) { bd = d; idx = i; }
        }
        return idx;
    }

    /// <summary>
    /// Rechnet um. alphaCut: ab diesem Alpha gilt ein Pixel als Figur. cleanDist: Einzelpixel werden nur durch die
    /// häufigste Nachbarfarbe ersetzt, wenn diese höchstens so weit entfernt ist (OKLab). outline: Index der
    /// Umrissfarbe (-1 = keiner); gesetzt wird er nur auf transparente Pixel neben Figurpixeln, die selbst nicht
    /// schon fast so dunkel sind wie der Umriss (outlineSkipL), damit vorhandene Umrisse nicht doppelt dick werden.
    /// </summary>
    public static Bitmap Convert(Bitmap src, double lWeight, int alphaCut, double cleanDist, string outlineName, double outlineSkipL, Dictionary<string, int> usage)
    {
        int w = src.Width, h = src.Height;
        int[,] idx = new int[w, h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color c = src.GetPixel(x, y);
                int ov;
                if (c.A < alphaCut) idx[x, y] = -1;
                else if (_override.TryGetValue(c.ToArgb() & 0xFFFFFF, out ov)) idx[x, y] = ov;
                else idx[x, y] = Nearest(ToLab(c), lWeight);
            }

        // Einzelpixel bereinigen: Pixel, dessen Farbe keiner der 8 Nachbarn hat.
        int[,] clean = (int[,])idx.Clone();
        for (int y = 1; y < h - 1; y++)
            for (int x = 1; x < w - 1; x++)
            {
                int me = idx[x, y]; if (me < 0) continue;
                var count = new Dictionary<int, int>(); bool alone = true;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        int n = idx[x + dx, y + dy]; if (n < 0) continue;
                        if (n == me) { alone = false; break; }
                        int k; count.TryGetValue(n, out k); count[n] = k + 1;
                    }
                if (!alone || count.Count == 0) continue;
                int best = -1, bc = 0;
                foreach (var kv in count) if (kv.Value > bc) { bc = kv.Value; best = kv.Key; }
                if (bc >= 3 && Dist(_labs[me], _labs[best]) <= cleanDist) clean[x, y] = best;
            }

        int o = outlineName == null ? -1 : Names.IndexOf(outlineName);
        Bitmap r = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = clean[x, y];
                if (i >= 0) { r.SetPixel(x, y, _pal[i]); Count(usage, i); continue; }
                r.SetPixel(x, y, Color.Transparent);
                if (o < 0) continue;
                // Umriss außen: 4er-Nachbarschaft, nur wenn der Nachbar nicht selbst schon Umriss-dunkel ist.
                int[] nx = { x - 1, x + 1, x, x }, ny = { y, y, y - 1, y + 1 };
                for (int k = 0; k < 4; k++)
                {
                    if (nx[k] < 0 || ny[k] < 0 || nx[k] >= w || ny[k] >= h) continue;
                    int n = clean[nx[k], ny[k]];
                    if (n >= 0 && _labs[n][0] > _labs[o][0] + outlineSkipL) { r.SetPixel(x, y, _pal[o]); Count(usage, o); break; }
                }
            }
        return r;
    }

    static void Count(Dictionary<string, int> usage, int i)
    {
        if (usage == null) return;
        int n; usage.TryGetValue(Names[i], out n); usage[Names[i]] = n + 1;
    }
}
