using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;

// Legendäre Schmiede: ein steinerner Zwergenkönig als Hochofen (Maul = Feuerstelle), Bodenplatte mit Lavarinne,
// Blasebalg, Amboss und Runenhammer. Projektion, Licht und Umriss wie VillageGen/PlaceGen.
//
// Zu manchen Sprites gehört eine Leuchtmaske gleicher Größe (<Name>_fx.png). Sie enthält keine Farben, sondern
// Angaben für Shaders/ForgeGlow.gdshader: Rot = Art × 16 (Fx-Konstanten), Grün und Blau = Lage innerhalb der Fläche.
public static partial class SceneGen
{
    public const int FxFire = 1, FxLava = 2, FxRune = 3, FxEye = 4, FxChimney = 5, FxEmblem = 6, FxWork = 7;

    static readonly string[] FBasalt = { "Neutral_1", "Neutral_2", "Neutral_3", "Neutral_4", "Neutral_5", "Neutral_6" };   // immer über RampP: Zwischentöne würden oliv
    static readonly string[] FGold   = { "Tiefbraun_1", "Erde_1", "Bernstein_1", "Bernstein_2", "Bernstein_3", "Bernstein_4" };
    static readonly string[] FSteel  = { "Neutral_1", "Kuehlgrau_1", "Kuehlgrau_2", "Kuehlgrau_3", "Wind_1", "Wind_2" };
    static readonly string[] FLeather = { "Tiefbraun_1", "Erde_1", "Erde_2", "Erde_3" };

    public class ForgePart { public Sprite[] Frames; public Bitmap Fx; }

    // ================= Leuchtmaske =================
    class FxMask
    {
        public int W, H; public Color[] C;
        public FxMask(VBuf b) { W = b.W; H = b.H; C = new Color[W * H]; }
        public Bitmap ToBitmap()
        {
            Bitmap m = new Bitmap(W, H, PixelFormat.Format32bppArgb);
            for (int i = 0; i < C.Length; i++) m.SetPixel(i % W, i / W, C[i]);
            return m;
        }
    }
    delegate double[] FxFn(double u, double v);   // Lage 0..1, 0..1 oder null = nichts

    static void FxPut(FxMask m, VBuf b, int px, int py, double depth, int kind, double[] uv)
    {
        if (uv == null || px < 0 || py < 0 || px >= b.W || py >= b.H) return;
        int i = py * b.W + px; if (depth < b.Dep[i] - 0.6) return;   // verdeckt
        m.C[i] = Color.FromArgb(255, kind * 16, (int)(Clamp01(uv[0]) * 255), (int)(Clamp01(uv[1]) * 255));
    }
    static void FxFront(FxMask m, VBuf b, double x0, double x1, double gy, double h0, double h1, int kind, FxFn fn)
    {
        for (int py = (int)Math.Floor(b.BY + gy - h1); py <= (int)Math.Ceiling(b.BY + gy - h0); py++)
            for (int px = (int)Math.Floor(b.BX + x0); px <= (int)Math.Ceiling(b.BX + x1); px++)
            {
                double x = px + 0.5 - b.BX, h = b.BY + gy - (py + 0.5);
                if (x < x0 || x > x1 || h < h0 || h > h1) continue;
                FxPut(m, b, px, py, gy + h, kind, fn(x, h));
            }
    }
    static void FxTop(FxMask m, VBuf b, double x0, double x1, double gy0, double gy1, double h, int kind, FxFn fn)
    {
        for (int py = (int)Math.Floor(b.BY + gy0 - h); py <= (int)Math.Ceiling(b.BY + gy1 - h); py++)
            for (int px = (int)Math.Floor(b.BX + x0); px <= (int)Math.Ceiling(b.BX + x1); px++)
            {
                double x = px + 0.5 - b.BX, y = py + 0.5 - b.BY + h;
                if (x < x0 || x > x1 || y < gy0 || y > gy1) continue;
                FxPut(m, b, px, py, y + h, kind, fn(x, y));
            }
    }

    // ================= Runen (5 × 7 Zellen) =================
    static readonly string[][] Runes =
    {
        new[] { "10001", "11001", "10101", "10011", "10001", "10001", "10001" },
        new[] { "11110", "10001", "10001", "11110", "10100", "10010", "10001" },
        new[] { "00100", "01110", "10101", "00100", "00100", "00100", "00100" },
        new[] { "10000", "11000", "10100", "10010", "10100", "11000", "10000" },
        new[] { "10001", "01010", "00100", "01010", "10001", "01010", "00100" },
        new[] { "10100", "11010", "10101", "10100", "10100", "10100", "10100" },
        new[] { "00100", "01010", "10001", "01010", "00100", "01010", "10001" },
    };
    static bool RuneAt(int r, double x, double y, double cell)   // x, y ab der linken oberen Ecke
    {
        int cx = (int)Math.Floor(x / cell), cy = (int)Math.Floor(y / cell);
        return cx >= 0 && cy >= 0 && cx < 5 && cy < 7 && Runes[r % Runes.Length][cy][cx] == '1';
    }
    static void RuneFront(VBuf b, FxMask m, int r, double xc, double gy, double h0, double cell, double phase)
    {
        double w = cell * 2.5, h1 = h0 + cell * 7;
        VFrontRect(b, xc - w, xc + w, gy, h0, h1, delegate(double u, double v) { return RuneAt(r, u - xc + w, h1 - v, cell) ? Ramp(PVoid, 0.1) : null; });
        FxFront(m, b, xc - w, xc + w, gy, h0, h1, FxRune, delegate(double u, double v) { return RuneAt(r, u - xc + w, h1 - v, cell) ? new[] { phase, 0.5 } : null; });
    }

    // Quader aus groben Blöcken mit Lichtkante links und oben
    static void FBlock(VBuf b, double x0, double x1, double gy0, double gy1, double h0, double h1, string[] ramp, double s, int seed, double bw, double bh)
    {
        VFrontRect(b, x0, x1, gy1, h0, h1, delegate(double u, double v)
        {
            double sh = s - 0.06 - (u - x0) / Math.Max(1, x1 - x0) * 0.10 - (h1 - v) / Math.Max(40, h1 - h0) * 0.05;
            if (bw > 0)
            {
                double row = Math.Floor((v - h0) / bh), uu = u - x0 + (row % 2) * bw * 0.5, col = Math.Floor(uu / bw);
                double du = uu - col * bw, dv = (v - h0) - row * bh;
                if (du < 1 || dv < 1) return RampP(ramp, Clamp01(sh - 0.24));
                if (dv > bh - 1.2 || du < 2) sh += 0.10;
                sh += (Hash((int)col, (int)row, seed) - 0.5) * 0.14;
                if (Hash((int)(u / 2), (int)(v / 2), seed + 3) > 0.965) sh -= 0.14;   // Scharten
            }
            else if (u - x0 < 1.5 || h1 - v < 1.5) sh += 0.14;
            else if (x1 - u < 1.5) sh -= 0.10;
            return RampP(ramp, Clamp01(sh));
        });
        VTop(b, x0, x1, gy0, gy1, h1, delegate(double u, double v)
        {
            double sh = s + 0.16 - (u - x0) / Math.Max(1, x1 - x0) * 0.08 + (Hash((int)(u / 6), (int)(v / 6), seed) - 0.5) * 0.06;
            if (u - x0 < 1.5 || gy1 - v < 1.5) sh += 0.10;
            return RampP(ramp, Clamp01(sh));
        });
    }

    static void Band(VBuf b, double x0, double x1, double gy, double h0, double h1)
    {
        for (int g = 0; g <= 2; g++)
        {
            int gg = g;
            VFrontRect(b, x0, x1, gy + g, h0, h1, delegate(double u, double v)
            {
                if (gg < 2) return RampP(FGold, 0.8);
                bool rivet = Math.Abs((u - x0) % 12 - 6) < 1.2 && Math.Abs(v - (h0 + h1) / 2) < 1.2;
                return RampP(FGold, Clamp01(rivet ? 1.0 : (h1 - v < 1.2 ? 0.8 : v - h0 < 1.2 ? 0.3 : 0.62) - (u - x0) / (x1 - x0) * 0.16));
            });
        }
    }

    // Reliefteil: Vorderfläche mit freier Kontur (unten/oben je x), steht d px vor; unter der Kante liegt Schatten
    static void Relief(VBuf b, double x0, double x1, double gy, double d, Func<double, double> lo, Func<double, double> hi, string[] ramp, double s)
    {
        for (double g = 0; g <= d; g += 1)
            VFront(b, x0, x1, gy + g, 0, hi, delegate(double u, double v)
            {
                double l = lo(u); if (v < l) return null;
                double top = hi(u), sh = s - 0.004 * (u - x0);
                if (g < d) sh += 0.16;                                    // Oberkante (sichtbare Tiefe)
                else if (top - v < 1.6) sh += 0.18;
                else if (v - l < 2) sh -= 0.20;
                if (u - x0 < 1.3) sh += 0.10; else if (x1 - u < 1.3) sh -= 0.12;
                return RampP(ramp, Clamp01(sh));
            });
    }

    static void Chain(VBuf b, double xa, double ga, double ha, double xb, double gb, double hb, double sag)
    {
        double len = Math.Abs(xb - xa) + Math.Abs(hb - ha);
        for (double k = 0; k <= len; k += 0.25)
        {
            double t = k / len, x = xa + (xb - xa) * t, g = ga + (gb - ga) * t, h = ha + (hb - ha) * t - sag * 4 * t * (1 - t);
            bool wide = ((int)(k / 4)) % 2 == 0;
            for (double o = -2; o <= 2; o += 0.5)
            {
                if (!wide && Math.Abs(o) > 0.6) continue;
                if (wide && Math.Abs(o) < 0.9 && k % 4 > 1 && k % 4 < 3) continue;
                b.P3(x, g, h + o, Ramp(FSteel, wide ? 0.55 + o * 0.12 : 0.35));
            }
        }
    }

    // Feuerschale mit Flammenfläche in der Maske
    static void Bowl(VBuf b, FxMask m, double cx, double cy, double h, double r)
    {
        for (double t = 0; t <= 1; t += 0.04) VCyl(b, cx, cy, r * (0.55 + 0.45 * Math.Sqrt(t)), h + t * 10, h + t * 10 + 0.5, FGold, 0.55, false, null);
        VCyl(b, cx, cy, r + 1.5, h + 10, h + 13, FGold, 0.72, false, null);
        for (double y = -r; y <= r; y += 0.5) for (double x = -r; x <= r; x += 0.5)
        {
            double q = Math.Sqrt(x * x + y * y) / r; if (q > 1) continue;
            b.P3(cx + x, cy + y, 12.5 + h, q > 0.86 ? Ramp(FGold, 0.8) : Ramp(PEmber, Clamp01(0.45 + (Hash((int)(x / 2), (int)(y / 2), 9) - 0.5) * 0.6)));
        }
        double hh = r * 2.9;
        FxFront(m, b, cx - r, cx + r, cy + r * 0.45, h + 12, h + 12 + hh, FxFire, delegate(double u, double v) { return new[] { (u - cx + r) / (2 * r), (v - h - 12) / hh }; });
    }

    public static ForgePart Forge(string kind, int seed)
    {
        VBuf b; FxMask m;
        switch (kind)
        {
            // ── Hochofen in Gestalt eines Zwergenkönigs (Grundfläche 256 × 84) ──
            case "titan":
            {
                b = new VBuf(300, 400, 150, 366); m = new FxMask(b);
                FBlock(b, -128, 128, -84, 0, 0, 10, FBasalt, 0.44, seed, 32, 10);
                FBlock(b, -118, 118, -80, -8, 10, 20, FBasalt, 0.50, seed + 1, 26, 10);

                // Schlot hinter der Krone
                FBlock(b, -34, 34, -66, -34, 20, 206, FBasalt, 0.46, seed + 2, 17, 10);
                Band(b, -35, 35, -34, 196, 203);
                FBlock(b, -29, 29, -64, -36, 206, 240, FBasalt, 0.50, seed + 3, 15, 10);
                FBlock(b, -35, 35, -68, -32, 240, 252, FBasalt, 0.58, seed + 4, 12, 12);
                VTop(b, -27, 27, -62, -38, 252.2, delegate(double u, double v) { return v < -57 ? RampP(FBasalt, 0.2) : Ramp(PEmber, Clamp01(0.05 + (v + 57) / 19 * 0.5)); });
                FxFront(m, b, -24, 24, -44, 253, 296, FxChimney, delegate(double u, double v) { return new[] { (u + 24) / 48, (v - 253) / 43 }; });

                // Seitentürme mit Feuerschalen und Runen
                foreach (double sx in new[] { -1.0, 1.0 })
                {
                    double xc = sx * 90;
                    FBlock(b, xc - 25, xc + 25, -56, -14, 20, 34, FBasalt, 0.56, seed + 5, 0, 0);
                    FBlock(b, xc - 21, xc + 21, -52, -18, 34, 112, FBasalt, 0.52, seed + 6, 14, 13);
                    Band(b, xc - 22, xc + 22, -18, 103, 110);
                    FBlock(b, xc - 26, xc + 26, -54, -14, 112, 124, FBasalt, 0.56, seed + 7, 13, 12);
                    // eingelassenes Runenfeld
                    VFrontRect(b, xc - 9, xc + 9, -17.5, 40, 100, delegate(double u, double v)
                    {
                        bool rim = u - xc < -7.5 || v > 98.5; bool low = u - xc > 7.5 || v < 41.5;
                        return RampP(FBasalt, rim ? 0.16 : low ? 0.66 : 0.30);
                    });
                    for (int k = 0; k < 3; k++) RuneFront(b, m, k + (sx > 0 ? 3 : 0), xc, -17, 44 + k * 18.5, 2, (2 - k) * 0.12 + 0.1);
                    Bowl(b, m, xc, -34, 124, 16);
                    // Schulter zwischen Turm und Kopf
                    double a = sx < 0 ? -72 : 50, e = sx < 0 ? -50 : 72;
                    FBlock(b, a, e, -62, -26, 20, 92, FBasalt, 0.42, seed + 8, 11, 12);
                    Chain(b, sx * 46, -20, 158, xc - sx * 14, -20, 118, 14);
                }

                // Kopf: Grundblock, davor das Gesicht als Relief
                const double F = -14;
                FBlock(b, -52, 52, -42, F, 20, 150, FBasalt, 0.50, seed + 9, 0, 0);
                VFrontRect(b, -52, 52, F + 0.2, 20, 136, delegate(double u, double v)
                {
                    double sh = 0.50 - u * 0.0016 + (Fbm(u * 0.09, v * 0.09, seed, 3) - 0.5) * 0.16;
                    if (u < -50.5) sh += 0.14; if (u > 50.5) sh -= 0.12;
                    // Augenhöhlen liegen im Schatten
                    if (Math.Abs(u) > 9 && Math.Abs(u) < 42 && v > 97 && v < 117) sh -= 0.24;
                    return RampP(FBasalt, Clamp01(sh));
                });
                foreach (double sx in new[] { -1.0, 1.0 })
                {
                    double s = sx;
                    double lit = s < 0 ? 0.06 : -0.04;
                    // Wangenknochen
                    Relief(b, s < 0 ? -48 : 14, s < 0 ? -14 : 48, F, 3, delegate(double u) { return 84; }, delegate(double u) { return 92 + (Math.Abs(u) - 14) * 0.12; }, FBasalt, 0.58 + lit);
                    // Augen: schräge Schlitze
                    double xa = s < 0 ? -37 : 13, xb = s < 0 ? -13 : 37;
                    FxFn eye = delegate(double u, double v)
                    {
                        double q = (Math.Abs(u) - 13) / 24, c = 102 + q * 6;
                        double lidH = 4.6 * Math.Sqrt(Math.Max(0, 1 - Math.Pow(2 * q - 1, 2) * 0.8));
                        double d = Math.Abs(v - c) / lidH;
                        return d <= 1 ? new[] { q, 1 - d } : null;
                    };
                    VFrontRect(b, xa, xb, F + 1, 94, 116, delegate(double u, double v) { return eye(u, v) != null ? Ramp(PEmber, 0.12) : null; });
                    FxFront(m, b, xa, xb, F + 1.5, 94, 116, FxEye, eye);
                    // Brauen: nach innen abfallend, golden beschlagen
                    Relief(b, s < 0 ? -48 : 7, s < 0 ? -7 : 48, F, 7, delegate(double u) { return 108 + (Math.Abs(u) - 7) * 0.24; }, delegate(double u) { return 118 + (Math.Abs(u) - 7) * 0.30; }, FBasalt, 0.68 + lit);
                    // Schnurrbart: zwei dicke Zöpfe über dem Maul, laufen in den Bart aus
                    Relief(b, s < 0 ? -46 : 2, s < 0 ? -2 : 46, F, 6, delegate(double u) { return 74 - Math.Pow(Math.Abs(u) / 46, 2) * 18; }, delegate(double u) { return 86 - Math.Pow(Math.Abs(u) / 46, 2) * 14; }, FBasalt, 0.72 + lit);
                    // Bartsträhnen links und rechts des Mauls mit goldenen Ringen
                    for (int k = 0; k < 2; k++)
                    {
                        double w = 11, x0 = s < 0 ? -56 + k * 12 : 45 - k * 12, foot = k == 0 ? 26 : 21;
                        Relief(b, x0, x0 + w, F, 5 + k, delegate(double u) { return foot + Math.Abs(u - x0 - w / 2) * 0.6; }, delegate(double u) { return 66 + (1 - k) * 4; }, FBasalt, 0.60 + lit - k * 0.04);
                        // Flechtmuster
                        double front = F + 5 + k + 0.4;
                        VFrontRect(b, x0 + 1, x0 + w - 1, front, foot + 6, 64, delegate(double u, double v)
                        {
                            double z = (v + Math.Abs(u - x0 - w / 2) * 1.1) / 8; z -= Math.Floor(z);
                            return z < 0.16 ? RampP(FBasalt, 0.26) : null;
                        });
                        VFrontRect(b, x0, x0 + w, front + 0.4, 38 - k * 4, 43 - k * 4, delegate(double u, double v) { return Ramp(FGold, Clamp01(0.82 - (u - x0) / w * 0.4)); });
                    }
                }
                // Nase
                Relief(b, -9, 9, F, 11, delegate(double u) { return 81 + Math.Abs(u) * 0.35; }, delegate(double u) { return 97 - Math.Max(0, Math.Abs(u) - 4) * 1.2; }, FBasalt, 0.74);
                Relief(b, -5, 5, F, 8, delegate(double u) { return 92; }, delegate(double u) { return 120; }, FBasalt, 0.70);

                // Maul: Feuerbogen
                Func<double, double> arch = delegate(double x) { return 58 + 14 * Math.Sqrt(Math.Max(0, 1 - (x / 31) * (x / 31))); };
                VFront(b, -31, 31, F + 1, 20, arch, delegate(double u, double v)
                {
                    if (arch(u) - v < 3 || 31 - Math.Abs(u) < 2.5) return Ramp(PEmber, 0.22);            // glühende Laibung
                    if (v < 30) return Ramp(PEmber, Clamp01(0.62 + (Hash((int)(u / 3), (int)(v / 3), seed) - 0.5) * 0.6));
                    return Ramp(new[] { "Neutral_1", "Tiefbraun_1", "Feuer_1" }, Clamp01(0.75 - (v - 30) * 0.02));
                });
                FxFront(m, b, -29, 29, F + 1.5, 22, 72, FxFire, delegate(double u, double v) { return v < arch(u) - 2 ? new[] { (u + 29) / 58, (v - 22) / 50 * 0.86 } : null; });
                // Zahnrost
                for (int k = -2; k <= 2; k++)
                    VFront(b, k * 11 - 2.5, k * 11 + 2.5, F + 4, 20, delegate(double x) { return 33 - Math.Abs(x - k * 11) * 1.6; }, delegate(double u, double v) { return Ramp(FSteel, 0.42 - (u - k * 11) * 0.06); });

                // Krone: Reif mit Zacken, Runen und Mittelstein
                FBlock(b, -57, 57, F - 4, F + 5, 132, 150, FGold, 0.62, seed, 0, 0);
                VFrontRect(b, -54, 54, F + 5.3, 135, 137, delegate(double u, double v) { return Ramp(FGold, 0.30); });
                VFrontRect(b, -54, 54, F + 5.3, 145.5, 147, delegate(double u, double v) { return Ramp(FGold, 0.34); });
                for (int k = -2; k <= 2; k++)
                {
                    double xc = k * 24, tip = k == 0 ? 186 : Math.Abs(k) == 1 ? 172 : 176, w = k == 0 ? 13 : 9;
                    for (int g = 0; g <= 5; g++)
                    {
                        int gg = g;
                        VFront(b, xc - w, xc + w, F + gg, 150, delegate(double x) { return tip - Math.Abs(x - xc) / w * (tip - 151); },
                            delegate(double u, double v) { return Ramp(FGold, Clamp01((gg < 5 ? 0.40 : 0.68) - (u - xc) / w * 0.16 + (u < xc && gg == 5 ? 0.12 : 0))); });
                    }
                }
                for (int k = 0; k < 4; k++) { double xc = (k < 2 ? -44 + k * 20 : -16 + k * 20); RuneFront(b, m, k, xc, F + 5.6, 137.5, 1, 0.55); }
                // Mittelstein (Raute)
                FxFn gem = delegate(double u, double v) { double d = Math.Abs(u) / 8 + Math.Abs(v - 152) / 14; return d <= 1 ? new[] { 0.6, 1 - d } : null; };
                VFrontRect(b, -11, 11, F + 6, 134, 170, delegate(double u, double v) { double d = Math.Abs(u) / 11 + Math.Abs(v - 152) / 18; return d > 1 ? null : d > 0.8 ? Ramp(FGold, 0.25) : Ramp(PEmber, Clamp01(0.45 - u * 0.03)); });
                FxFront(m, b, -8, 8, F + 6.5, 138, 166, FxEmblem, gem);

                // Lavazunge: über die Lippe und die beiden Sockelstufen in die Bodenrinne
                Func<double, double> half = delegate(double v) { return 7 + (Fbm(v * 0.15, 3, seed, 2) - 0.5) * 5; };
                Action<double, double, double> spill = delegate(double gy0, double gy1, double h)
                {
                    VTop(b, -12, 12, gy0, gy1, h + 0.3, delegate(double u, double v) { double w = half(v); return Math.Abs(u) < w ? Ramp(PEmber, 0.7) : Math.Abs(u) < w + 2 ? Ramp(PVoid, 0.2) : null; });
                    FxTop(m, b, -12, 12, gy0, gy1, h + 0.4, FxLava, delegate(double u, double v) { double w = half(v); return Math.Abs(u) < w ? new[] { (v + 14 + (20 - h)) / 512, 0.5 + u / w * 0.5 } : null; });
                };
                Action<double, double, double> fall = delegate(double gy, double h0, double h1)
                {
                    VFrontRect(b, -12, 12, gy + 0.4, h0, h1, delegate(double u, double v) { double w = half(gy); return Math.Abs(u) < w ? Ramp(PEmber, 0.6) : Math.Abs(u) < w + 2 ? Ramp(PVoid, 0.2) : null; });
                    FxFront(m, b, -12, 12, gy + 0.5, h0, h1, FxLava, delegate(double u, double v) { double w = half(gy); return Math.Abs(u) < w ? new[] { (gy + 14 + (20 - v)) / 512, 0.5 + u / w * 0.5 } : null; });
                };
                spill(-13, -8, 20); fall(-8, 10, 20); spill(-8, 0, 10); fall(0, 0, 10);
                return Part(VFinish(b, 1, 2), m);
            }

            // ── Bodenplatte: Ringe aus Platten, Lavarinne, Runen, Hammerzeichen. Fußpunkt = Mitte ──
            case "floor":
            {
                const double R = 142, Ring = 114, TroughY = -25;
                b = new VBuf(300, 304, 150, 150 + 5); m = new FxMask(b);
                double start = Math.Asin(TroughY / Ring);
                Func<double, double, double> channel = delegate(double x, double y)   // Abstand zur Rinnenmitte
                {
                    double d = 1e9, r = Math.Sqrt(x * x + y * y);
                    if (y > TroughY) d = Math.Abs(r - Ring);
                    if (Math.Abs(x) < Ring * Math.Cos(start)) d = Math.Min(d, Math.Abs(y - TroughY));
                    return d;
                };
                Func<double, double, double> flow = delegate(double x, double y)
                {
                    double r = Math.Sqrt(x * x + y * y);
                    return Math.Abs(y - TroughY) < 3.6 && r < Ring - 1 ? 38 + Math.Abs(x) : 38 + Ring * Math.Cos(start) + Ring * (Math.Atan2(y, Math.Abs(x)) - start);
                };
                double ey = 42, er = 38;                                              // Hammerzeichen
                Func<double, double, bool> emblem = delegate(double x, double y)
                {
                    double dx = x, dy = y - ey, r = Math.Sqrt(dx * dx + dy * dy);
                    if (Math.Abs(r - er) < 1.5) return true;
                    if (Math.Abs(dx) < 3 && dy > -8 && dy < 27) return true;           // Stiel
                    if (Math.Abs(dx) < 19 - Math.Max(0, -14 - dy) * 0.9 && dy > -23 && dy < -8) return Math.Abs(dy + 15.5) > 1 || Math.Abs(dx) > 11;
                    return false;
                };
                var glyph = new List<double[]>();
                for (int k = 0; k < 9; k++) { double a = Math.PI * (0.13 + 0.74 * k / 8.0); glyph.Add(new[] { Math.Cos(a) * 93, Math.Sin(a) * 93, k, Math.Abs(k - 4) / 4.0 }); }

                for (int py = 0; py < b.H; py++)
                    for (int px = 0; px < b.W; px++)
                    {
                        double x = px + 0.5 - b.BX, y = py + 0.5 - b.BY + 5, r = Math.Sqrt(x * x + y * y), a = Math.Atan2(y, x);
                        double edge = R - 5 * Fbm(Math.Cos(a) * 5 + 9, Math.Sin(a) * 5 + 9, seed, 2) - (Hash((int)Math.Floor((a + 4) * 9), 1, seed) > 0.8 ? 6 : 0);
                        if (r > edge) continue;
                        // Platten in Ringen
                        double w = 23.5; int ring = (int)(r / w); int seg = Math.Max(1, ring * 5 + 1);
                        double t = (a + Math.PI) / (2 * Math.PI) * seg + ring * 0.37, ft = t - Math.Floor(t); int id = (int)Math.Floor(t) % seg;
                        double arc = ft * 2 * Math.PI * r / seg, fr = r - ring * w;
                        double sh = 0.42 + (Hash(id, ring, seed) - 0.5) * 0.16 + (Fbm(x * 0.05, y * 0.05, seed + 4, 3) - 0.5) * 0.14;
                        if (ring > 0 && (arc < 1.2 || fr < 1.2)) sh -= 0.20;
                        else if (ring > 0 && (arc < 2.4 || fr < 2.4)) sh += 0.07;
                        if (Hash((int)(x / 2), (int)(y / 2), seed + 8) > 0.975) sh -= 0.12;
                        if (edge - r < 2) sh += 0.14;
                        double c = channel(x, y);
                        if (c < 9) sh = 0.56 + (Math.Abs(c - 8) < 1 ? -0.18 : 0) + (Hash((int)Math.Floor(flow(x, y) / 14), 2, seed) - 0.5) * 0.10;   // Einfassung
                        if (c < 5) sh = y < 0 || y * 1.0 > 0 && r > Ring ? 0.10 : 0.0;
                        double[] col = RampP(FBasalt, Clamp01(sh));
                        if (c < 3.6) col = Ramp(PEmber, 0.55);
                        bool em = emblem(x, y), ru = false; double ph = 0;
                        foreach (var g in glyph) if (c >= 9 && RuneAt((int)g[2], x - g[0] + 5, y - g[1] + 7, 2)) { ru = true; ph = 0.2 + g[3] * 0.0 + (1 - g[3]) * 0.5; }
                        if (em || ru) col = Ramp(PVoid, 0.15);
                        b.Put(px, py, x, y, 5, col);
                        if (c < 3.6) FxPut(m, b, px, py, 1e9, FxLava, new[] { flow(x, y) / 512, 0.5 + 0.5 * c / 3.6 });
                        if (em) FxPut(m, b, px, py, 1e9, FxEmblem, new[] { r / R, 0.6 });
                        else if (ru) FxPut(m, b, px, py, 1e9, FxRune, new[] { ph, 0.5 });
                        // Kante nach Süden
                        double below = Math.Sqrt(x * x + (y + 1.5) * (y + 1.5));
                        if (y > 0 && below > edge) for (int h = 1; h <= 5; h++) b.Put(px, py + h, x, y, 5 - h, RampP(FBasalt, 0.22 - h * 0.02));
                    }
                Sprite sp = VFinish(b, 0, 0); sp.BaseY = 150; sp.ShadowMask = null;
                return Part(sp, m);
            }

            // ── Amboss auf Basaltblock, darauf der glühende Rohling ──
            case "anvil":
            {
                b = new VBuf(110, 80, 52, 62); m = new FxMask(b);
                FBlock(b, -21, 21, -12, 8, 0, 14, FBasalt, 0.52, seed, 14, 7);
                Band(b, -21, 21, 7, 8, 13);
                FBlock(b, -15, 15, -8, 5, 14, 18, FSteel, 0.42, seed, 0, 0);
                FBlock(b, -9, 9, -6, 3, 18, 25, FSteel, 0.34, seed, 0, 0);
                FBlock(b, -27, 25, -7, 4, 25, 35, FSteel, 0.56, seed, 0, 0);
                for (double x = 25; x <= 44; x += 0.5)      // Horn
                {
                    double t = (x - 25) / 19, hh = 9 * (1 - t * 0.85), ww = 7.5 * (1 - t * 0.8);
                    for (double y = -ww; y <= ww; y += 0.5) b.P3(x, y - 1.5, 35 - t * 1.5, Ramp(FSteel, Clamp01(0.78 - y / 20)));
                    double xx = x, top = 35 - t * 1.5;
                    VFrontRect(b, xx, xx + 0.5, -1.5 + ww, top - hh, top, delegate(double u, double v) { return Ramp(FSteel, 0.40 - (top - v) * 0.02); });
                }
                FxFn blade = delegate(double u, double v)
                {
                    double t = (u + 25) / 46, w = t < 0.18 ? 1.2 : 3.2 * (1 - Math.Max(0, t - 0.75) / 0.25);
                    return t >= 0 && t <= 1 && Math.Abs(v + 1.5) <= w ? new[] { t, 1 - Math.Abs(v + 1.5) / 3.4 } : null;
                };
                VTop(b, -27, 25, -9, 6, 36.5, delegate(double u, double v) { return blade(u, v) != null ? Ramp(PEmber, 0.5) : null; });
                FxTop(m, b, -27, 25, -9, 6, 36.6, FxWork, blade);
                return Part(VFinish(b, 1, 1), m);
            }

            // ── Blasebalg: sechs Bilder von offen nach zusammengedrückt, Düse zeigt nach rechts zum Maul ──
            case "bellows":
            {
                var frames = new Sprite[6];
                for (int f = 0; f < 6; f++)
                {
                    b = new VBuf(96, 84, 50, 66);
                    double open = 30 - f * 4.2;
                    FBlock(b, -26, -20, -14, 6, 0, 13, FLeather, 0.5, seed, 0, 0);
                    FBlock(b, 12, 18, -14, 6, 0, 13, FLeather, 0.5, seed, 0, 0);
                    FBlock(b, -34, 24, -14, 6, 13, 17, VLog, 0.62, seed, 0, 0);                    // unteres Brett
                    Func<double, double> top = delegate(double x) { return 17 + open * (24 - x) / 58; };
                    VFront(b, -32, 24, 4, 17, top, delegate(double u, double v)                     // Leder in Falten
                    {
                        double q = (v - 17) / Math.Max(1, top(u) - 17), z = q * 4 - Math.Floor(q * 4);
                        return Ramp(FLeather, Clamp01(0.42 + Math.Sin(z * Math.PI) * 0.5 - (u + 32) * 0.003 - (z < 0.12 ? 0.2 : 0)));
                    });
                    for (double x = -36; x <= 26; x += 0.5)                                           // oberes Brett
                    {
                        double h = top(x);
                        for (double y = -14; y <= 6; y += 0.5) b.P3(x, y, h + 4, Ramp(VLog, Clamp01(0.80 - (x + 36) * 0.002 - (Math.Abs(y + 4) < 0.6 ? 0.2 : 0))));
                        for (double q = 0; q < 4; q += 0.5) b.P3(x, 6, h + q, Ramp(VLog, 0.5));
                    }
                    for (double x = -46; x <= -36; x += 0.5) for (double q = 0; q < 4; q += 0.5) for (double y = -6; y <= -2; y += 0.5)
                        b.P3(x, y, top(-36) + q, Ramp(VLog, 0.55));                                    // Griff
                    foreach (double xx in new[] { -28.0, 10.0 }) VFrontRect(b, xx - 1.5, xx + 1.5, 6.5, top(xx) - 0.5, top(xx) + 4.5, delegate(double u, double v) { return Ramp(FGold, 0.7); });
                    for (double x = 24; x <= 44; x += 0.5)                                             // Düse
                    {
                        double r = 5 - (x - 24) / 20 * 2.4;
                        for (double t = 0; t <= Math.PI; t += 0.1) b.P3(x, -4 + r * Math.Cos(t), 18 + r * Math.Sin(t), Ramp(FSteel, Clamp01(0.7 - Math.Cos(t) * 0.35)));
                    }
                    frames[f] = VFinish(b, 1, 1);
                }
                return new ForgePart { Frames = frames };
            }

            // ── Runenhammer: acht Bilder, gehoben (0) bis Aufschlag (7). Fußpunkt = Aufschlagstelle ──
            case "hammer":
            {
                var frames = new Sprite[8];
                double[] deg = { 58, 56, 52, 44, 33, 20, 8, 0 };
                m = null; Bitmap strip = null;
                for (int f = 0; f < 8; f++)
                {
                    b = new VBuf(150, 130, 48, 112); FxMask fm = new FxMask(b);
                    // Drehpunkt am Stielende rechts; Kopf links. Im Aufschlag liegt der Stiel waagerecht.
                    double a = deg[f] * Math.PI / 180, ca = Math.Cos(a), sa = Math.Sin(a), pvx = 66, pvy = 15;
                    for (int py = 0; py < b.H; py++) for (int px = 0; px < b.W; px++)
                    {
                        double x = px + 0.5 - b.BX - pvx, y = b.BY - (py + 0.5) - pvy;          // y nach oben
                        double lx = x * ca - y * sa + pvx, ly = x * sa + y * ca + 15;             // zurückgedreht
                        double[] c = null;
                        double ax = Math.Abs(lx);
                        if (ax < 14 && ly >= 0 && ly < 30)
                        {
                            double cut = Math.Max(0, ax - 10) * 0.8; if (ly < cut || ly > 30 - cut) continue;
                            double s = 0.62 - lx * 0.012; if (ly > 27) s += 0.16; if (ly < 3) s -= 0.18;
                            c = Ramp(FSteel, Clamp01(s));
                            if (Math.Abs(ly - 5.5) < 1.2 || Math.Abs(ly - 24.5) < 1.2) c = Ramp(FGold, Clamp01(0.75 - lx * 0.015));
                            if (RuneAt(2, lx + 5, 22 - ly, 2)) { c = Ramp(PVoid, 0.2); FxPut(fm, b, px, py, 1e9, FxEmblem, new[] { 0.3, 0.8 }); }
                        }
                        else if (lx >= 14 && lx < 68 && Math.Abs(ly - 15) < 3)
                        {
                            c = Ramp(VLog, Clamp01(0.55 + (ly - 15) * 0.09));
                            if (lx > 44 && ((int)((lx + ly) / 3)) % 2 == 0) c = Ramp(FLeather, 0.5 + (ly - 15) * 0.06);
                            if (lx < 18) c = Ramp(FGold, 0.65);
                        }
                        else if (lx >= 66 && lx < 73 && Math.Abs(ly - 15) < 4.5) c = Ramp(FGold, Clamp01(0.6 + (ly - 15) * 0.06));
                        if (c != null) b.Put(px, py, x, 0, ly, c);
                    }
                    frames[f] = VFinish(b, 1, 1);
                    if (strip == null) strip = new Bitmap(b.W * 8, b.H, PixelFormat.Format32bppArgb);
                    using (Bitmap one = fm.ToBitmap()) for (int py = 0; py < b.H; py++) for (int px = 0; px < b.W; px++) strip.SetPixel(f * b.W + px, py, one.GetPixel(px, py));
                }
                return new ForgePart { Frames = frames, Fx = strip };
            }
        }
        throw new ArgumentException("Unbekanntes Schmiedeteil " + kind);
    }

    static ForgePart Part(Sprite s, FxMask m) { return new ForgePart { Frames = new[] { s }, Fx = m.ToBitmap() }; }

    /// Alle Bilder eines Teils nebeneinander
    public static Bitmap StripToBitmap(ForgePart p)
    {
        int w = p.Frames[0].W, h = p.Frames[0].H;
        Bitmap all = new Bitmap(w * p.Frames.Length, h, PixelFormat.Format32bppArgb);
        for (int f = 0; f < p.Frames.Length; f++)
            using (Bitmap one = SpriteToBitmap(p.Frames[f]))
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) all.SetPixel(f * w + x, y, one.GetPixel(x, y));
        return all;
    }
}
