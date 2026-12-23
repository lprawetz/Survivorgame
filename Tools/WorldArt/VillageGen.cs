using System;
using System.Collections.Generic;

// Dörfer im Stil der Stilprobe: Häuser, Mauerstücke, Torpfosten, Requisiten, Steg und Boot.
// Gleiches Licht von oben links, Eigenfarb-Umriss und Schlagschatten wie Bäume und Felsen.
//
// Projektion (wie die Welt): Boden 1:1, Höhe geht auf dem Bildschirm nach oben (sy = gy − h).
// Damit sind nur Vorderwände, Dächer und Oberseiten sichtbar, Seitenwände stehen auf Kante.
// Gezeichnet wird mit Tiefenpuffer (Tiefe = gy + h, größer = näher am Betrachter).
//
// Baustile: holz (Wald), fachwerk (Wiese), stein (Berge), lehm (Halbwüste), frost (Kälte), schilf (Sumpf).
public static partial class SceneGen
{
    // ---- Rampen der Dörfer ----
    public static readonly string[] VLog     = { "Tiefbraun_1", "Erde_1", "Erde_2", "Erde_3", "Erde_4" };
    public static readonly string[] VLogDark = { "Tiefbraun_1", "Neutral_2", "Erde_1", "Stein_2", "Neutral_4" };
    public static readonly string[] VPlank   = { "Stein_1", "Stein_2", "Neutral_4", "Stein_3", "Neutral_5" };
    public static readonly string[] VStone   = { "Neutral_2", "Neutral_3", "Neutral_4", "Neutral_5", "Neutral_6" };
    public static readonly string[] VStoneW  = { "Stein_1", "Stein_2", "Stein_3", "Neutral_5", "Neutral_6" };
    public static readonly string[] VPlaster = { "Neutral_4", "Neutral_5", "Neutral_6", "Haut_4", "Neutral_7" };
    public static readonly string[] VBeam    = { "Tiefbraun_1", "Erde_1", "Erde_2", "Erde_3" };
    public static readonly string[] VAdobe   = { "Erde_2", "Erde_3", "Erde_4", "Erde_5" };
    public static readonly string[] VShingle = { "Neutral_2", "Stein_1", "Neutral_3", "Stein_2", "Neutral_4", "Stein_3" };
    public static readonly string[] VTile    = { "Tiefbraun_1", "Erde_1", "Feuer_1", "Feuer_2", "Feuer_3" };
    public static readonly string[] VSlate   = { "Kuehlgrau_1", "Kuehlgrau_2", "Kuehlgrau_3", "Wind_1", "Wind_2" };
    public static readonly string[] VThatch  = { "Tiefbraun_1", "Erde_1", "Erde_2", "Erde_3", "Bernstein_1", "Erde_4", "Erde_5" };
    public static readonly string[] VDoor    = { "Tiefbraun_1", "Erde_1", "Erde_2", "Erde_3" };
    public static readonly string[] VGlow    = { "Erde_1", "Bernstein_1", "Bernstein_3", "Bernstein_4", "Bernstein_5" };
    public static readonly string[] VGlass   = { "Kuehlgrau_1", "Kuehlgrau_2", "Kuehlgrau_3", "Wind_2" };
    public static readonly string[] VWater   = { "Wasser_1", "Wasser_2", "Wasser_3" };
    static readonly string[][] VShutters =
    {
        new[] { "Kuehlgrau_1", "Wasser_2", "Wasser_3", "Wasser_4" },
        new[] { "Gras_1", "Gras_2", "Gras_3", "Gras_4" },
        new[] { "Erde_1", "Feuer_1", "Feuer_2", "Feuer_3" },
    };
    static readonly string[][] VCloth =
    {
        new[] { "Erde_1", "Feuer_1", "Feuer_2", "Feuer_3" },
        new[] { "Wasser_1", "Wasser_2", "Wasser_3", "Wasser_4" },
        new[] { "Tod_2", "Tod_3", "Tod_4", "Tod_5" },
        new[] { "Gras_1", "Gras_2", "Gras_3", "Gras_4" },
    };
    static readonly string[] VClothLight = { "Neutral_5", "Neutral_6", "Haut_4", "Neutral_7" };

    // ---- Ergebnisdaten des letzten Hauses (für village.json) ----
    public static int VLastFW, VLastFD, VLastDoorX;
    public static string VLastSmoke = "";

    // ================= Puffer mit Tiefe und Schattenpunkten =================
    class VBuf
    {
        public int W, H; public double BX, BY; public double[][] Lab; public double[] Dep;
        public double S = 1;   // Maßstab für P3 (Bodenkoordinaten → Pixel); Flächen-Helfer (VFront …) zeichnen ungeskaliert
        public List<double[]> Pts = new List<double[]>();
        public VBuf(int w, int h, double bx, double by)
        {
            W = w; H = h; BX = bx; BY = by; Lab = new double[w * h][]; Dep = new double[w * h];
            for (int i = 0; i < Dep.Length; i++) Dep[i] = -1e9;
        }
        public void Put(int px, int py, double gx, double gy, double h, double[] lab)
        {
            if (lab == null || px < 0 || py < 0 || px >= W || py >= H) return;
            int i = py * W + px; double d = gy + h;
            if (d < Dep[i] - 1e-6) return;
            Dep[i] = d; Lab[i] = lab;
            Pts.Add(new[] { gx + Math.Max(0, h) * ShA, gy + Math.Max(0, h) * ShB });
        }
        // Punkt aus Bodenkoordinaten (für gesampelte Flächen)
        public void P3(double gx, double gy, double h, double[] lab)
        {
            gx *= S; gy *= S; h *= S;
            Put((int)Math.Floor(BX + gx), (int)Math.Floor(BY + gy - h), gx, gy, h, lab);
        }
    }

    delegate double[] MatFn(double u, double v);

    // Vorderwand (Ebene gy = const): u = gx, v = h
    static void VFront(VBuf b, double x0, double x1, double gy, double h0, Func<double, double> hTop, MatFn mat)
    {
        int px0 = (int)Math.Floor(b.BX + x0), px1 = (int)Math.Ceiling(b.BX + x1);
        for (int px = px0; px <= px1; px++)
        {
            double gx = px + 0.5 - b.BX; if (gx < x0 || gx > x1) continue;
            double ht = hTop(gx); if (ht <= h0) continue;
            int py0 = (int)Math.Floor(b.BY + gy - ht), py1 = (int)Math.Floor(b.BY + gy - h0);
            for (int py = py0; py <= py1; py++)
            {
                double h = b.BY + gy - (py + 0.5); if (h < h0 || h > ht) continue;
                b.Put(px, py, gx, gy, h, mat(gx, h));
            }
        }
    }
    static void VFrontRect(VBuf b, double x0, double x1, double gy, double h0, double h1, MatFn mat)
    {
        VFront(b, x0, x1, gy, h0, delegate(double x) { return h1; }, mat);
    }

    // Oberseite (h = const): u = gx, v = gy
    static void VTop(VBuf b, double x0, double x1, double gy0, double gy1, double h, MatFn mat)
    {
        int px0 = (int)Math.Floor(b.BX + x0), px1 = (int)Math.Ceiling(b.BX + x1);
        int py0 = (int)Math.Floor(b.BY + gy0 - h), py1 = (int)Math.Ceiling(b.BY + gy1 - h);
        for (int py = py0; py <= py1; py++)
        {
            double gy = py + 0.5 - b.BY + h; if (gy < gy0 || gy > gy1) continue;
            for (int px = px0; px <= px1; px++)
            {
                double gx = px + 0.5 - b.BX; if (gx < x0 || gx > x1) continue;
                b.Put(px, py, gx, gy, h, mat(gx, gy));
            }
        }
    }

    // Dachfläche mit First entlang x: von Kante A (gyA, hA) nach Kante B (gyB, hB). u = gx, v = Abstand von A
    static void VSlopeX(VBuf b, double x0, double x1, double gyA, double hA, double gyB, double hB, MatFn mat)
    {
        double sA = gyA - hA, sB = gyB - hB, k = sB - sA;
        if (Math.Abs(k) < 0.5) return;
        double len = Math.Sqrt((gyB - gyA) * (gyB - gyA) + (hB - hA) * (hB - hA));
        int py0 = (int)Math.Floor(b.BY + Math.Min(sA, sB)), py1 = (int)Math.Ceiling(b.BY + Math.Max(sA, sB));
        int px0 = (int)Math.Floor(b.BX + x0), px1 = (int)Math.Ceiling(b.BX + x1);
        for (int py = py0; py <= py1; py++)
        {
            double sy = py + 0.5 - b.BY, t = (sy - sA) / k; if (t < 0 || t > 1) continue;
            double gy = gyA + t * (gyB - gyA), h = hA + t * (hB - hA);
            for (int px = px0; px <= px1; px++)
            {
                double gx = px + 0.5 - b.BX; if (gx < x0 || gx > x1) continue;
                b.Put(px, py, gx, gy, h, mat(gx, t * len));
            }
        }
    }

    // Dachfläche mit First entlang y: von Linie A (gxA, hA) nach Linie B (gxB, hB), über gy0..gy1. u = gy, v = Abstand von A
    static void VSlopeY(VBuf b, double gxA, double hA, double gxB, double hB, double gy0, double gy1, MatFn mat)
    {
        double len = Math.Sqrt((gxB - gxA) * (gxB - gxA) + (hB - hA) * (hB - hA));
        int px0 = (int)Math.Floor(b.BX + Math.Min(gxA, gxB)), px1 = (int)Math.Ceiling(b.BX + Math.Max(gxA, gxB));
        for (int px = px0; px <= px1; px++)
        {
            double gx = px + 0.5 - b.BX, t = (gx - gxA) / (gxB - gxA); if (t < 0 || t > 1) continue;
            double h = hA + t * (hB - hA);
            int py0 = (int)Math.Floor(b.BY + gy0 - h), py1 = (int)Math.Ceiling(b.BY + gy1 - h);
            for (int py = py0; py <= py1; py++)
            {
                double gy = py + 0.5 - b.BY + h; if (gy < gy0 || gy > gy1) continue;
                b.Put(px, py, gx, gy, h, mat(gy, t * len));
            }
        }
    }

    // Senkrechter Zylinder (nur die vordere Hälfte ist sichtbar), Licht von links. Deckel optional.
    static void VCyl(VBuf b, double cx, double cy, double r, double h0, double h1, string[] ramp, double s0, bool lid, MatFn side)
    {
        int steps = Math.Max(8, (int)(r * Math.PI * 3));
        for (int k = 0; k <= steps; k++)
        {
            double th = Math.PI * k / steps;        // 0 = rechts, π/2 = vorn, π = links
            double nx = Math.Cos(th);
            double s = s0 - 0.28 * nx + 0.06 * Math.Sin(th);
            for (double h = h0; h <= h1; h += 0.5 / b.S)
            {
                double[] c = side != null ? side(th * r, h) : null;
                if (c == null) c = Ramp(ramp, Clamp01(s + (Hash((int)(th * r), (int)h, 5) - 0.5) * 0.05));
                else c = Shade(c, -0.28 * nx);
                b.P3(cx + r * nx, cy + r * Math.Sin(th), h, c);
            }
        }
        if (lid) VDisk(b, cx, cy, r, h1, ramp, s0 + 0.2);
    }
    static void VDisk(VBuf b, double cx, double cy, double r, double h, string[] ramp, double s)
    {
        for (double y = -r; y <= r; y += 0.5 / b.S)
            for (double x = -r; x <= r; x += 0.5 / b.S)
            {
                if (x * x + y * y > r * r) continue;
                double rim = Math.Sqrt(x * x + y * y) / r;
                b.P3(cx + x, cy + y, h, Ramp(ramp, Clamp01(s - 0.12 * (x + y) / r * 0.5 - (rim > 0.82 ? 0.08 : 0))));
            }
    }
    static double[] Shade(double[] lab, double d) { return new[] { lab[0] + d * 0.25, lab[1], lab[2] }; }

    static Sprite VFinish(VBuf b, int dil, int close)
    {
        Sprite sp = new Sprite(b.W, b.H);
        for (int i = 0; i < b.Lab.Length; i++) sp.Lab[i] = b.Lab[i];
        sp.AddSelOut();
        sp.BaseX = (int)b.BX; sp.BaseY = (int)b.BY;
        BuildShadow(sp, b.Pts, dil, close);
        return sp;
    }

    // ================= Stile =================
    class VStyle
    {
        public string Name, Wall, Roof;
        public string[] WallRamp, RoofRamp;
        public bool Snow, Flat, Frame;
    }
    static VStyle Style(string name)
    {
        VStyle s = new VStyle(); s.Name = name;
        switch (name)
        {
            case "fachwerk": s.Wall = "plaster"; s.WallRamp = VPlaster; s.Roof = "tile";    s.RoofRamp = VTile;    s.Frame = true; break;
            case "stein":    s.Wall = "stone";   s.WallRamp = VStone;   s.Roof = "slate";   s.RoofRamp = VSlate;   break;
            case "lehm":     s.Wall = "adobe";   s.WallRamp = VAdobe;   s.Roof = "flat";    s.RoofRamp = VAdobe;   s.Flat = true; break;
            case "frost":    s.Wall = "logs";    s.WallRamp = VLogDark; s.Roof = "shingle"; s.RoofRamp = VShingle; s.Snow = true; break;
            case "schilf":   s.Wall = "planks";  s.WallRamp = VPlank;   s.Roof = "thatch";  s.RoofRamp = VThatch;  break;
            default:         s.Wall = "logs";    s.WallRamp = VLog;     s.Roof = "shingle"; s.RoofRamp = VShingle; break;
        }
        return s;
    }

    // ---- Wandtexturen: u entlang der Wand (0 = linke Kante), v = Höhe ----
    static double[] WallTex(VStyle st, double u, double v, double wallW, double s0, int seed)
    {
        double s = s0 + 0.10 * (1 - u / wallW) - 0.05;   // links etwas heller
        switch (st.Wall)
        {
            case "logs":
            {
                double row = Math.Floor(v / 12), fv = v / 12 - row;
                s += 0.24 * Math.Sin(Math.PI * fv) - 0.12;
                if (fv < 0.10) s -= 0.26;
                s += (Fbm(u * 0.12, row * 3.1, seed + 11, 2) - 0.5) * 0.16;
                s += (Hash((int)row, 0, seed) - 0.5) * 0.08;
                return Ramp(st.WallRamp, Clamp01(s));
            }
            case "planks":
            {
                double col = Math.Floor(u / 11), fu = u / 11 - col;
                if (fu < 0.10) s -= 0.26;
                s += (Hash((int)col, 1, seed) - 0.5) * 0.18;
                s += (Fbm(col * 2.3, v * 0.08, seed + 13, 2) - 0.5) * 0.18;
                if (v < 12) s -= (12 - v) / 12 * 0.15;         // Fuß dunkler (Feuchte)
                return Ramp(st.WallRamp, Clamp01(s));
            }
            case "stone":
            {
                double row = Math.Floor(v / 11), fv = v / 11 - row;
                double off = Hash((int)row, 7, seed) * 20;
                double wdt = 15 + Hash((int)row, 9, seed) * 8;
                double uu = u + off, col = Math.Floor(uu / wdt), fu = uu / wdt - col;
                double hs = Hash((int)col, (int)row, seed + 3);
                bool mortar = fv < 0.13 || fu < 0.07;
                if (mortar) return Ramp(VStone, Clamp01(s - 0.34));
                s += 0.16 * Math.Sin(Math.PI * fv) * Math.Sin(Math.PI * fu) - 0.04 + (hs - 0.5) * 0.22;
                return Ramp(hs > 0.72 ? VStoneW : st.WallRamp, Clamp01(s));
            }
            case "adobe":
            {
                s += (Fbm(u * 0.05, v * 0.06, seed + 17, 3) - 0.5) * 0.14;
                if (Fbm(u * 0.04, v * 0.05, seed + 19, 2) > 0.74)
                {
                    // freiliegende Lehmziegel
                    double row = Math.Floor(v / 6), fv = v / 6 - row, uu = u + (row % 2) * 6, fu = uu / 12 - Math.Floor(uu / 12);
                    if (fv < 0.2 || fu < 0.1) s -= 0.18; else s -= 0.04;
                }
                return Ramp(st.WallRamp, Clamp01(s));
            }
            default: // plaster (Fachwerk füllt die Balken selbst)
                s += (Fbm(u * 0.06, v * 0.06, seed + 23, 3) - 0.5) * 0.14;
                return Ramp(st.WallRamp, Clamp01(s + 0.05));
        }
    }

    // ---- Dachtexturen: u entlang der Traufe, v = Abstand von der Traufe ----
    static double[] RoofTex(VStyle st, double u, double v, double s0, int seed)
    {
        double s = s0;
        double[] c;
        switch (st.Roof)
        {
            case "tile":
            {
                double row = Math.Floor(v / 8), fv = v / 8 - row, uu = u + (row % 2) * 5, fu = uu / 10 - Math.Floor(uu / 10);
                s += 0.18 * Math.Sin(Math.PI * fu) - 0.07;
                if (fv < 0.2) s -= 0.22;
                s += (Hash((int)Math.Floor(uu / 10), (int)row, seed) - 0.5) * 0.10;
                c = Ramp(st.RoofRamp, Clamp01(s)); break;
            }
            case "slate":
            {
                double row = Math.Floor(v / 7), fv = v / 7 - row;
                double wdt = 12 + Hash((int)row, 3, seed) * 6, uu = u + Hash((int)row, 5, seed) * 14;
                double col = Math.Floor(uu / wdt), fu = uu / wdt - col;
                if (fv < 0.18) s -= 0.24;
                if (fu < 0.08) s -= 0.12;
                s += (Hash((int)col, (int)row, seed + 1) - 0.5) * 0.22;
                c = Ramp(st.RoofRamp, Clamp01(s)); break;
            }
            case "thatch":
            {
                double band = Math.Floor(v / 20), fb = v / 20 - band;
                s += (Fbm(u * 0.3, v * 0.04, seed + 29, 3) - 0.5) * 0.30;
                s += (Hash((int)Math.Floor(u * 0.5), (int)Math.Floor(v / 5), seed) - 0.5) * 0.08;
                if (fb < 0.12) s -= 0.20;
                c = Ramp(st.RoofRamp, Clamp01(s)); break;
            }
            default: // Holzschindeln
            {
                double row = Math.Floor(v / 9), fv = v / 9 - row, uu = u + (row % 2) * 6, col = Math.Floor(uu / 12), fu = uu / 12 - col;
                if (fv < 0.18) s -= 0.24;
                if (fu < 0.08) s -= 0.12;
                s += (Hash((int)col, (int)row, seed) - 0.5) * 0.10;
                s += (Fbm(u * 0.3, v * 0.05, seed + 31, 2) - 0.5) * 0.06;
                c = Ramp(st.RoofRamp, Clamp01(s)); break;
            }
        }
        if (st.Snow)
        {
            // Geschlossene Schneedecke, nur an der Traufe schauen die Schindeln hervor
            double edge = 4 + Fbm(u * 0.08, 1.3, seed + 37, 2) * 7;
            if (v > edge)
            {
                double sn = 0.30 + (s0 - 0.35) * 1.1 + (Fbm(u * 0.03, v * 0.05, seed + 39, 3) - 0.5) * 0.16;
                double row = v / 9 - Math.Floor(v / 9);
                if (row < 0.12) sn -= 0.06;                       // Schindelreihen zeichnen sich ab
                if (v < edge + 3) sn += 0.08;                    // Schneekante
                c = Ramp(SnowRamp, Clamp01(sn));
            }
        }
        return c;
    }

    // ================= Haus =================
    // size 0 = klein (Giebel nach vorn), 1 = mittel (First quer), 2 = groß (zwei Geschosse, First quer)
    public static Sprite House(string style, int size, int seed)
    {
        VStyle st = Style(style);
        Random rnd = new Random(seed);
        int W = size == 0 ? 140 : size == 1 ? 190 : 250;
        int D = size == 0 ? 86 : size == 1 ? 92 : 108;
        double Hw = size == 0 ? 80 : size == 1 ? 84 : 128;
        double R = size == 0 ? 50 : size == 1 ? 34 : 40;
        double o = 10;
        if (st.Flat) { Hw = size == 0 ? 82 : size == 1 ? 88 : 86; R = 0; }
        bool gable = size == 0 && !st.Flat;
        double topExtra = st.Flat && size == 2 ? 70 : 0;   // Obergeschoss beim Lehmhaus

        int padX = 16, padTop = 46;
        int SW = W + 2 * (int)o + 2 * padX;
        int SH = D + (int)o + (int)(Hw + R + topExtra) + padTop + 18;
        VBuf b = new VBuf(SW, SH, SW / 2.0, SH - 16);
        double x0 = -W / 2.0, x1 = W / 2.0;
        int shutter = rnd.Next(VShutters.Length);
        bool flowers = st.Name == "fachwerk" || (st.Name == "holz" && rnd.NextDouble() < 0.5);

        // ---- Tür und Fenster ----
        double doorW = size == 2 ? 34 : 30, doorH = size == 2 ? 68 : 62, doorX = 0;
        if (size == 1) doorX = (rnd.NextDouble() < 0.5 ? -1 : 1) * 30;
        bool arch = st.Name == "stein" || st.Name == "lehm";
        var wins = new List<double[]>();   // cx, v0, w, h, lit
        double wy = 34, wh = 26, ww = 24;
        if (st.Flat) { ww = 18; wh = 20; wy = 40; }
        if (size == 0) { wins.Add(new[] { -44.0, wy, ww, wh, rnd.NextDouble() < 0.5 ? 1 : 0 }); wins.Add(new[] { 44.0, wy, ww, wh, rnd.NextDouble() < 0.5 ? 1 : 0 }); }
        else if (size == 1)
        {
            double side = doorX < 0 ? 1 : -1;
            wins.Add(new[] { side * 30.0, wy, ww, wh, 1 });
            wins.Add(new[] { side * 72.0, wy, ww, wh, rnd.NextDouble() < 0.5 ? 1 : 0 });
            wins.Add(new[] { -side * 75.0, wy, ww, wh, 0 });
        }
        else
        {
            foreach (double cx in new[] { -95.0, -52.0, 52.0, 95.0 }) wins.Add(new[] { cx, wy, ww, wh, rnd.NextDouble() < 0.6 ? 1 : 0 });
            if (!st.Flat) foreach (double cx in new[] { -90.0, -30.0, 30.0, 90.0 }) wins.Add(new[] { cx, 88.0, ww - 2, wh - 2, rnd.NextDouble() < 0.4 ? 1 : 0 });
        }

        MatFn wallMat = delegate(double gx, double h)
        {
            double u = gx - x0, s0 = 0.58;
            // Tür
            double du = gx - doorX;
            double dTop = doorH + (arch ? Math.Sqrt(Math.Max(0, (doorW / 2) * (doorW / 2) - du * du)) * 0.7 : 0);
            if (Math.Abs(du) < doorW / 2 + 3 && h < dTop + 3)
            {
                if (Math.Abs(du) >= doorW / 2 || h >= dTop) return Ramp(arch ? VStone : VBeam, Clamp01(arch ? 0.62 - (h > doorH ? 0.0 : 0.1) : 0.45));
                double col = Math.Floor((du + doorW / 2) / 7.5), fu = (du + doorW / 2) / 7.5 - col;
                double s = 0.42 + (fu < 0.14 ? -0.22 : 0) + (Hash((int)col, 2, seed) - 0.5) * 0.12 - h / doorH * 0.05;
                if (Math.Abs(h - doorH * 0.22) < 2 || Math.Abs(h - doorH * 0.78) < 2) s -= 0.14;   // Querleisten
                if (Math.Abs(du - doorW * 0.3) < 2 && Math.Abs(h - doorH * 0.48) < 2) return Ramp(VGlow, 0.85);  // Griff
                return Ramp(VDoor, Clamp01(s));
            }
            // Fenster
            foreach (double[] w in wins)
            {
                double wu = gx - w[0], wv = h - w[1];
                double fw = w[2] / 2, fh = w[3];
                // Läden
                if (!st.Flat && st.Name != "stein" && Math.Abs(wu) >= fw + 2 && Math.Abs(wu) < fw + 10 && wv >= -1 && wv < fh + 1)
                {
                    double sl = 0.5 + (Math.Abs(wu) < fw + 3 ? -0.2 : 0) + ((int)Math.Floor(wv / 5) % 2 == 0 ? 0.05 : -0.05);
                    return Ramp(VShutters[shutter], Clamp01(sl));
                }
                // Blumenkasten
                if (flowers && Math.Abs(wu) < fw + 3 && wv < -1 && wv >= -8)
                {
                    if (wv >= -4) return Ramp(VBeam, 0.45);
                    double hh = Hash((int)gx, (int)h, seed + 41);
                    return hh < 0.3 ? Ramp(new[] { "Feuer_2", "Feuer_3", "Feuer_4" }, hh * 3) : hh < 0.45 ? Ramp(new[] { "Bernstein_3", "Bernstein_4" }, 0.6) : Ramp(LeafRamp, 0.3 + hh * 0.5);
                }
                if (Math.Abs(wu) < fw + 2 && wv >= -2 && wv < fh + 2)
                {
                    if (Math.Abs(wu) >= fw || wv < 0 || wv >= fh) return Ramp(st.Flat ? VBeam : VBeam, wv < 0 ? 0.62 : 0.48);   // Rahmen, Sims hell
                    if (Math.Abs(wu) < 1 || Math.Abs(wv - fh * 0.5) < 1) return Ramp(VBeam, 0.35);                             // Sprossen
                    if (w[4] > 0.5) return Ramp(VGlow, Clamp01(0.45 + (1 - wv / fh) * 0.35 - (wu + fw) / (2 * fw) * 0.15));
                    double sg = 0.25 + ((wu + wv) % 9 < 2 && wu < 0 ? 0.6 : 0);
                    return Ramp(VGlass, Clamp01(sg));
                }
            }
            // Sockel
            if (h < 9 && !st.Flat && st.Wall != "stone")
            {
                double fu = (u + Math.Floor(h / 5) * 6) / 13 - Math.Floor((u + Math.Floor(h / 5) * 6) / 13);
                double sh = 0.45 + (fu < 0.12 || h % 5 < 1 ? -0.25 : 0) + (Hash((int)((u + Math.Floor(h / 5) * 6) / 13), (int)(h / 5), seed) - 0.5) * 0.2;
                return Ramp(VStone, Clamp01(sh));
            }
            double[] c;
            if (st.Frame && IsBeam(u, h, W, Hw, size)) c = Ramp(VBeam, Clamp01(0.42 + (Fbm(u * 0.2, h * 0.2, seed, 2) - 0.5) * 0.15));
            else c = WallTex(st, u, h, W, s0, seed);
            // Schatten unter der Traufe
            if (!st.Flat && h > Hw - 10 && h <= Hw + 2) c = Shade(c, -0.6 * (h - (Hw - 10)) / 10);
            return c;
        };

        // ---- Wände ----
        Func<double, double> wallTop;
        double ridgeH = Hw + R;
        if (gable)
            wallTop = delegate(double gx) { return Hw + R * Math.Max(0, 1 - Math.Abs(gx) / (W / 2.0 + o)); };
        else if (st.Flat)
            wallTop = delegate(double gx) { return Hw + 7; };
        else
            wallTop = delegate(double gx) { return Hw; };
        MatFn gableMat = wallMat;
        if (gable && !st.Frame)
        {
            // Giebeldreieck: senkrechte Bretter (Stein: Stein)
            gableMat = delegate(double gx, double h)
            {
                if (h <= Hw) return wallMat(gx, h);
                if (st.Wall == "stone") return WallTex(st, gx - x0, h, W, 0.55, seed);
                double col = Math.Floor((gx + 200) / 9), fu = (gx + 200) / 9 - col;
                double s = 0.5 + (fu < 0.12 ? -0.24 : 0) + (Hash((int)col, 4, seed) - 0.5) * 0.14;
                if (Math.Abs(gx) < 6 && Math.Abs(h - (Hw + R * 0.45)) < 6) return Ramp(VBeam, 0.2);   // Luke
                return Ramp(st.Name == "frost" ? VLogDark : st.Name == "schilf" ? VPlank : VLog, Clamp01(s));
            };
        }
        VFront(b, x0, x1, 0, 0, wallTop, gableMat);

        // Ecken: vorstehende Balkenköpfe (Blockhaus)
        if (st.Wall == "logs")
            for (double h = 6; h < Hw - 4; h += 12)
                foreach (double ex in new[] { x0 - 2, x1 + 2 })
                    for (double yy = -5; yy <= 5; yy += 0.5)
                        for (double xx = -5; xx <= 5; xx += 0.5)
                        {
                            double rr = Math.Sqrt(xx * xx + yy * yy); if (rr > 5.5) continue;
                            double ring = Math.Sin(rr * 1.8) * 0.06;
                            b.P3(ex + xx, 1.5, h + yy, Ramp(st.WallRamp, Clamp01(0.75 - rr * 0.04 + ring - (rr > 4.6 ? 0.3 : 0))));
                        }

        // Fachwerk-Giebel: Balken auch im Giebeldreieck
        // (IsBeam deckt den Giebel über die Höhe ab)

        // Trittstein vor der Tür
        VTop(b, doorX - doorW / 2 - 4, doorX + doorW / 2 + 4, 0, 9, 5, delegate(double u, double v) { return Ramp(VStone, Clamp01(0.62 + (Hash((int)u, (int)v, 3) - 0.5) * 0.1)); });
        VFrontRect(b, doorX - doorW / 2 - 4, doorX + doorW / 2 + 4, 9, 0, 5, delegate(double u, double v) { return Ramp(VStone, 0.42); });

        // ---- Dach ----
        double e = o, back = -D - o;
        var smoke = new List<double[]>();
        if (st.Flat)
        {
            // Flachdach mit Brüstung, Balkenköpfe an der Front
            double rim = 6, hr = Hw + 7;
            VTop(b, x0, x1, -D, 0, Hw, delegate(double u, double v) { return Ramp(VAdobe, Clamp01(0.55 + (Fbm(u * 0.04, v * 0.04, seed + 43, 2) - 0.5) * 0.2)); });
            VTop(b, x0, x1, -D, -D + rim, hr, delegate(double u, double v) { return Ramp(VAdobe, 0.78); });
            VTop(b, x0, x0 + rim, -D, 0, hr, delegate(double u, double v) { return Ramp(VAdobe, 0.8); });
            VTop(b, x1 - rim, x1, -D, 0, hr, delegate(double u, double v) { return Ramp(VAdobe, 0.7); });
            VTop(b, x0, x1, -rim, 0, hr, delegate(double u, double v) { return Ramp(VAdobe, 0.82); });
            // Innere Brüstungswände (hinten sichtbar)
            VFrontRect(b, x0 + rim, x1 - rim, -D + rim, Hw, hr, delegate(double u, double v) { return Ramp(VAdobe, 0.5); });
            for (double bx = x0 + 14; bx < x1 - 8; bx += 24)
            {
                VFrontRect(b, bx - 3, bx + 3, 4, Hw - 14, Hw - 8, delegate(double u, double v) { return Ramp(VBeam, 0.45); });
                VTop(b, bx - 3, bx + 3, 0, 4, Hw - 8, delegate(double u, double v) { return Ramp(VBeam, 0.7); });
            }
            if (size == 2)
            {
                // Obergeschoss, zurückgesetzt
                double ux0 = x0 + 34, ux1 = x1 - 70, uf = -D * 0.42, uh = Hw + topExtra;
                VFrontRect(b, ux0, ux1, uf, Hw, uh + 7, delegate(double gx, double h)
                {
                    double wu = gx - (ux0 + ux1) / 2, wv = h - (Hw + 22);
                    if (Math.Abs(wu) < 10 && wv >= 0 && wv < 20) return Math.Abs(wu) >= 8 || wv < 2 ? Ramp(VBeam, 0.45) : Ramp(VGlow, 0.6);
                    return WallTex(st, gx - ux0, h, ux1 - ux0, 0.58, seed + 5);
                });
                VTop(b, ux0, ux1, -D, uf, uh, delegate(double u, double v) { return Ramp(VAdobe, 0.62); });
                VTop(b, ux0, ux1, uf - 5, uf, uh + 7, delegate(double u, double v) { return Ramp(VAdobe, 0.82); });
                VTop(b, ux0, ux0 + 5, -D, uf, uh + 7, delegate(double u, double v) { return Ramp(VAdobe, 0.8); });
                // Leiter
                double lx = ux1 + 22;
                for (double h = 0; h < Hw + 14; h += 0.5)
                    foreach (double lxx in new[] { lx - 7, lx + 7 }) b.P3(lxx, 3, h, Ramp(VBeam, 0.5));
                for (double h = 8; h < Hw + 10; h += 11)
                    for (double xx = lx - 7; xx <= lx + 7; xx += 0.5) b.P3(xx, 3, h, Ramp(VBeam, 0.62));
            }
            // Gestreifte Markise über der Tür
            string[] cloth = VCloth[rnd.Next(VCloth.Length)];
            double ax0 = doorX - doorW / 2 - 16, ax1 = doorX + doorW / 2 + 16;
            VSlopeX(b, ax0, ax1, 0.5, doorH + 18, 18, doorH + 6, delegate(double u, double v)
            {
                bool stripe = (int)Math.Floor((u + 200) / 9) % 2 == 0;
                return Ramp(stripe ? cloth : VClothLight, Clamp01(0.62 - v * 0.004));
            });
            VFront(b, ax0, ax1, 18.5, doorH - 2, delegate(double x) { return doorH + 6; }, delegate(double u, double v)
            {
                double fu = (u + 200) / 9 - Math.Floor((u + 200) / 9);
                if (v < doorH - 2 + 5 * Math.Sin(fu * Math.PI)) return null;
                bool stripe = (int)Math.Floor((u + 200) / 9) % 2 == 0;
                return Ramp(stripe ? cloth : VClothLight, 0.4);
            });
            // Strohmatte und Tonkrug auf dem Dach
            double mx = x0 + 22 + rnd.Next(30), my = -D + 18;
            VTop(b, mx, mx + 34, my, my + 22, Hw + 0.5, delegate(double u, double v)
            {
                double fb = (u - mx) / 4 - Math.Floor((u - mx) / 4);
                return Ramp(VThatch, Clamp01(0.62 + (fb < 0.25 ? -0.12 : 0)));
            });
            VCyl(b, x1 - 26, -D + 26, 7, Hw, Hw + 14, new[] { "Erde_1", "Erde_2", "Erde_3", "Erde_4" }, 0.55, true, null);
        }
        else if (gable)
        {
            double hw = W / 2.0 + o;
            VSlopeY(b, -hw, Hw, 0, ridgeH, back, e, delegate(double gy, double v) { return RoofTex(st, gy, v, 0.68, seed); });
            VSlopeY(b, hw, Hw, 0, ridgeH, back, e, delegate(double gy, double v) { return RoofTex(st, gy, v, 0.42, seed + 7); });
            // Windbretter an der Giebelseite (vorn)
            VFront(b, -hw, hw, e + 0.6, 0, delegate(double gx) { return Hw + R * Math.Max(0, 1 - Math.Abs(gx) / hw) + 1; },
                delegate(double gx, double h)
                {
                    double top = Hw + R * Math.Max(0, 1 - Math.Abs(gx) / hw) + 1;
                    if (h < top - 6) return null;
                    if (st.Snow && h > top - 2.5) return Ramp(SnowRamp, 0.8);
                    return Ramp(st.Roof == "thatch" ? VThatch : VBeam, gx < 0 ? 0.55 : 0.35);
                });
            // Kamin auf der rechten Dachseite
            double cx = hw * 0.45, cgy = -D * 0.6;
            double cTop = ridgeH + 14;
            VFrontRect(b, cx - 9, cx + 9, cgy, Hw, cTop, delegate(double u, double v) { return WallTex(Style("stein"), u - cx + 9, v, 18, 0.5, seed + 9); });
            VTop(b, cx - 9, cx + 9, cgy - 14, cgy, cTop, delegate(double u, double v) { return Math.Abs(u - cx) < 5 && Math.Abs(v - cgy + 7) < 4 ? Ramp(VStone, 0.05) : Ramp(st.Snow ? SnowRamp : VStone, 0.72); });
            smoke.Add(new[] { cx, cgy - 7 - cTop });
        }
        else
        {
            double ridgeGy = -D / 2.0;
            VSlopeX(b, x0 - o, x1 + o, e, Hw, ridgeGy, ridgeH, delegate(double u, double v) { return RoofTex(st, u, v, 0.48, seed); });
            VSlopeX(b, x0 - o, x1 + o, back, Hw, ridgeGy, ridgeH, delegate(double u, double v) { return RoofTex(st, u + 3, v, 0.86, seed + 7); });
            // Traufkante vorn
            VFrontRect(b, x0 - o, x1 + o, e + 0.5, Hw - 5, Hw, delegate(double u, double v)
            {
                if (st.Snow)
                {
                    double ic = Hash((int)Math.Floor(u / 3), 0, seed + 47);
                    if (v > Hw - 2) return Ramp(SnowRamp, 0.75);
                    return ic > 0.6 ? Ramp(new[] { "Wind_2", "Wind_3", "Wind_4" }, 0.6) : Ramp(VBeam, 0.3);
                }
                return Ramp(st.Roof == "thatch" ? VThatch : st.RoofRamp, st.Roof == "thatch" ? 0.35 : 0.22);
            });
            // Eiszapfen
            if (st.Snow)
                for (double ix = x0 - o; ix < x1 + o; ix += 3)
                {
                    if (Hash((int)ix, 1, seed + 49) < 0.55) continue;
                    double len = 3 + Hash((int)ix, 2, seed + 49) * 9;
                    for (double h = Hw - 5 - len; h < Hw - 5; h += 0.5) b.P3(ix, e + 0.7, h, Ramp(new[] { "Wind_2", "Wind_3", "Wind_4" }, 0.4 + (h - (Hw - 5 - len)) / len * 0.4));
                }
            // Firstkappe
            VSlopeX(b, x0 - o, x1 + o, ridgeGy + 3, ridgeH - 2, ridgeGy, ridgeH + 1.5, delegate(double u, double v) { return st.Snow ? Ramp(SnowRamp, 0.85) : Ramp(st.RoofRamp, 0.3 + (Hash((int)(u / 6), 1, seed) - 0.5) * 0.1); });
            // Kamine
            int nCh = size == 2 ? 2 : 1;
            for (int k = 0; k < nCh; k++)
            {
                double cx = nCh == 1 ? (doorX > 0 ? -W * 0.28 : W * 0.28) : (k == 0 ? -W * 0.3 : W * 0.32);
                double cgy = ridgeGy + 16, cTop = ridgeH + 22;
                VFrontRect(b, cx - 10, cx + 10, cgy, Hw, cTop, delegate(double u, double v) { return WallTex(Style("stein"), u - cx + 10, v, 20, 0.5, seed + 9); });
                VTop(b, cx - 10, cx + 10, cgy - 16, cgy, cTop, delegate(double u, double v) { return Math.Abs(u - cx) < 6 && Math.Abs(v - cgy + 8) < 5 ? Ramp(VStone, 0.05) : Ramp(st.Snow ? SnowRamp : VStone, 0.72); });
                smoke.Add(new[] { cx, cgy - 8 - cTop });
            }
        }

        // Laterne neben der Tür (große Häuser)
        if (size == 2)
        {
            double lx = doorX + doorW / 2 + 12;
            for (double yy = -4; yy <= 4; yy += 0.5) for (double xx = -4; xx <= 4; xx += 0.5)
                b.P3(lx + xx, 2, doorH - 4 + yy, Math.Abs(xx) > 3 || Math.Abs(yy) > 3 ? Ramp(VBeam, 0.2) : Ramp(VGlow, 0.9 - (yy + 4) * 0.04));
        }

        VLastFW = W; VLastFD = D; VLastDoorX = (int)doorX;
        var sb = new System.Text.StringBuilder();
        foreach (double[] s in smoke) { if (sb.Length > 0) sb.Append(";"); sb.Append((int)s[0]); sb.Append(","); sb.Append((int)s[1]); }
        VLastSmoke = sb.ToString();
        return VFinish(b, 1, 2);
    }

    // Fachwerk: Schwelle, Riegel, Rähm, Ständer und Streben
    static bool IsBeam(double u, double h, double W, double Hw, int size)
    {
        if (h < 9) return false;
        if (h < 15 || Math.Abs(h - Hw) < 4) return true;
        if (size == 2 && Math.Abs(h - Hw * 0.55) < 3) return true;
        if (size < 2 && Math.Abs(h - Hw * 0.62) < 2.5) return true;
        double panel = W / Math.Max(3, Math.Round(W / 48));
        double pu = u % panel;
        if (pu < 6 || u > W - 6) return true;
        int pi = (int)(u / panel);
        if (h > Hw + 2)   // Giebeldreieck: Mittelständer und Kehlbalken
            return Math.Abs(u - W / 2) < 3 || Math.Abs(h - (Hw + 26)) < 2.5;
        double lo = 15, hi = size == 2 ? Hw * 0.55 : Hw * 0.62;
        if (h > lo && h < hi && pi % 2 == 0)
        {
            double t = (h - lo) / (hi - lo), x = 6 + t * (panel - 6);
            if (Math.Abs(pu - x) < 3) return true;
        }
        return false;
    }

    // ================= Mauerstück =================
    public static Sprite WallPiece(string style, int seed)
    {
        VStyle st = Style(style);
        Random rnd = new Random(seed);
        VBuf b = new VBuf(48, 130, 24, 112);
        switch (style)
        {
            case "stein":
            {
                double h = 46 + rnd.Next(6);
                VFrontRect(b, -15, 15, 8, 0, h, delegate(double u, double v) { return WallTex(st, u + 15 + seed * 7, v, 30, 0.55, seed); });
                VTop(b, -15, 15, -8, 8, h, delegate(double u, double v)
                {
                    double moss = Fbm(u * 0.12, v * 0.12, seed + 3, 2);
                    if (moss > 0.62) return Ramp(LeafRamp, 0.35 + moss * 0.3);
                    return Ramp(VStone, Clamp01(0.7 + (Hash((int)(u / 8 + 9), (int)(v / 8 + 9), seed) - 0.5) * 0.2));
                });
                break;
            }
            case "lehm":
            {
                double h = 50;
                VFront(b, -15, 15, 9, 0, delegate(double x) { return h + 3 * Math.Cos(x / 15 * 1.4); }, delegate(double u, double v) { return WallTex(st, u + 15 + seed * 7, v, 30, 0.56, seed); });
                VTop(b, -15, 15, -9, 9, h + 2, delegate(double u, double v) { return Ramp(VAdobe, Clamp01(0.74 - Math.Abs(u) / 15 * 0.1)); });
                break;
            }
            case "fachwerk":
            {
                // Lattenzaun: spitze Latten
                for (int k = -1; k <= 1; k++)
                {
                    double cx = k * 10 + rnd.Next(2), h = 44 + rnd.Next(5);
                    VFront(b, cx - 4, cx + 4, 0, 0, delegate(double x) { return h - Math.Abs(x - cx) * 1.2; }, delegate(double u, double v)
                    {
                        double s = 0.6 - (u - cx) * 0.03 + (Hash((int)u, (int)(v / 7), seed) - 0.5) * 0.08;
                        return Ramp(VLog, Clamp01(s + 0.1));
                    });
                }
                VFrontRect(b, -16, 16, 1, 12, 17, delegate(double u, double v) { return Ramp(VBeam, 0.45); });
                VFrontRect(b, -16, 16, 1, 30, 35, delegate(double u, double v) { return Ramp(VBeam, 0.45); });
                break;
            }
            case "schilf":
            {
                // Schilfbündel mit Bindung
                double h = 58 + rnd.Next(8);
                VCyl(b, 0, 0, 9, 0, h, VThatch, 0.55, false, delegate(double u, double v)
                {
                    double s = 0.52 + (Fbm(u * 0.9, v * 0.04, seed, 2) - 0.5) * 0.45;
                    if (Math.Abs(v - h * 0.35) < 2 || Math.Abs(v - h * 0.75) < 2) return Ramp(VBeam, 0.35);
                    return Ramp(VThatch, Clamp01(s));
                });
                for (double hh = h; hh < h + 10; hh += 0.5)   // Ähren oben
                    for (int k = -3; k <= 3; k++)
                        b.P3(k * 2.4 + Math.Sin(hh * 0.4 + k) * (hh - h) * 0.12, 1, hh, Ramp(VThatch, 0.6 + k * 0.03));
                break;
            }
            default: // holz, frost: Palisadenpfahl
            {
                double h = 64 + rnd.Next(10), r = 7.5;
                string[] ramp = style == "frost" ? VLogDark : VLog;
                VCyl(b, 0, 0, r, 0, h, ramp, 0.55, false, null);
                for (double hh = h; hh < h + 12; hh += 0.5)
                {
                    double rr = r * (1 - (hh - h) / 12);
                    for (double th = 0; th <= Math.PI; th += 0.08)
                    {
                        double[] c = Ramp(ramp, Clamp01(0.62 - 0.3 * Math.Cos(th)));
                        if (style == "frost" && hh > h + 2) c = Ramp(SnowRamp, Clamp01(0.7 - 0.25 * Math.Cos(th)));
                        b.P3(rr * Math.Cos(th), rr * Math.Sin(th), hh, c);
                    }
                }
                // Querriegel
                VFrontRect(b, -12, 12, r + 0.5, h * 0.3, h * 0.3 + 5, delegate(double u, double v) { return Ramp(ramp, 0.4); });
                if (style == "frost") VTop(b, -12, 12, r - 4, r + 0.5, h * 0.3 + 5, delegate(double u, double v) { return Ramp(SnowRamp, 0.8); });
                break;
            }
        }
        return VFinish(b, 1, 1);
    }

    // ================= Torpfosten =================
    public static Sprite GatePost(string style, int seed)
    {
        VStyle st = Style(style);
        VBuf b = new VBuf(70, 200, 35, 180);
        switch (style)
        {
            case "stein":
            {
                double h = 104;
                VFrontRect(b, -20, 20, 16, 0, h, delegate(double u, double v) { return WallTex(st, u + 20, v, 40, 0.56, seed); });
                VTop(b, -20, 20, -16, 16, h, delegate(double u, double v) { return Ramp(VStone, 0.7); });
                VFrontRect(b, -23, 23, 19, h, h + 8, delegate(double u, double v) { return Ramp(VStone, 0.62); });
                VTop(b, -23, 23, -19, 19, h + 8, delegate(double u, double v) { return Ramp(VStone, 0.78); });
                Lantern(b, 0, 0, h + 8);
                break;
            }
            case "lehm":
            {
                double h = 96;
                VFront(b, -18, 18, 14, 0, delegate(double x) { return h + 10 * Math.Sqrt(Math.Max(0, 1 - x * x / 324)); }, delegate(double u, double v) { return WallTex(st, u + 18, v, 36, 0.56, seed); });
                VTop(b, -18, 18, -14, 14, h, delegate(double u, double v) { return Ramp(VAdobe, 0.72); });
                VCyl(b, 0, 0, 9, h + 6, h + 22, new[] { "Erde_1", "Erde_2", "Erde_3", "Erde_4" }, 0.55, true, null);   // Krug
                for (double yy = -3; yy <= 3; yy += 0.5) for (double xx = -6; xx <= 6; xx += 0.5)
                    b.P3(xx, yy, h + 23, Ramp(LeafRamp, 0.4 + Hash((int)(xx * 2), (int)(yy * 2), 3) * 0.4));
                break;
            }
            case "fachwerk":
            {
                double h = 110;
                VFrontRect(b, -9, 9, 9, 0, h, delegate(double u, double v) { return Ramp(VBeam, Clamp01(0.5 - (u) * 0.02 + (Hash(0, (int)(v / 9), seed) - 0.5) * 0.08)); });
                VTop(b, -9, 9, -9, 9, h, delegate(double u, double v) { return Ramp(VBeam, 0.6); });
                // kleines Dach
                VSlopeY(b, -20, h + 4, 0, h + 22, -14, 14, delegate(double gy, double v) { return RoofTex(Style("fachwerk"), gy, v, 0.68, seed); });
                VSlopeY(b, 20, h + 4, 0, h + 22, -14, 14, delegate(double gy, double v) { return RoofTex(Style("fachwerk"), gy, v, 0.42, seed); });
                Lantern(b, 13, 12, h - 20);
                break;
            }
            case "schilf":
            {
                double h = 112;
                VCyl(b, 0, 0, 9, 0, h, VLogDark, 0.55, true, null);
                VCyl(b, 0, 0, 14, h - 30, h - 6, VThatch, 0.55, true, delegate(double u, double v)
                { return Ramp(VThatch, Clamp01(0.52 + (Fbm(u * 0.9, v * 0.05, seed, 2) - 0.5) * 0.4)); });
                Lantern(b, 0, 0, h);
                break;
            }
            default:
            {
                double h = 118, r = 11;
                string[] ramp = style == "frost" ? VLogDark : VLog;
                VCyl(b, 0, 0, r, 0, h, ramp, 0.55, false, null);
                for (double hh = h; hh < h + 16; hh += 0.5)
                {
                    double rr = r * (1 - (hh - h) / 16);
                    for (double th = 0; th <= Math.PI; th += 0.06)
                    {
                        double[] c = Ramp(ramp, Clamp01(0.62 - 0.3 * Math.Cos(th)));
                        if (style == "frost" && hh > h + 3) c = Ramp(SnowRamp, Clamp01(0.7 - 0.25 * Math.Cos(th)));
                        b.P3(rr * Math.Cos(th), rr * Math.Sin(th), hh, c);
                    }
                }
                // Fackel
                VFrontRect(b, 9, 13, r + 2, h * 0.62, h * 0.62 + 16, delegate(double u, double v) { return Ramp(VBeam, 0.4); });
                for (double hh = 0; hh < 14; hh += 0.5)
                    for (double xx = -4; xx <= 4; xx += 0.5)
                    {
                        double w = 4 * (1 - hh / 14); if (Math.Abs(xx) > w) continue;
                        b.P3(11 + xx, r + 2.5, h * 0.62 + 16 + hh, Ramp(new[] { "Feuer_1", "Feuer_3", "Bernstein_4", "Bernstein_5" }, Clamp01(0.9 - Math.Abs(xx) / 4 * 0.5 - hh / 14 * 0.3)));
                    }
                break;
            }
        }
        return VFinish(b, 1, 1);
    }

    static void Lantern(VBuf b, double gx, double gy, double h)
    {
        for (double yy = 0; yy <= 14; yy += 0.5)
            for (double xx = -6; xx <= 6; xx += 0.5)
            {
                bool frame = Math.Abs(xx) > 4.5 || yy < 2 || yy > 12;
                b.P3(gx + xx, gy + 6, h + yy, frame ? Ramp(VBeam, 0.25) : Ramp(VGlow, Clamp01(0.95 - yy * 0.02 - Math.Abs(xx) * 0.03)));
            }
        for (double xx = -7; xx <= 7; xx += 0.5) for (double yy = -6; yy <= 6; yy += 0.5)
            if (Math.Abs(xx) + Math.Abs(yy) * 0.8 < 8) b.P3(gx + xx, gy + yy, h + 15 + (7 - Math.Abs(xx)) * 0.5, Ramp(VBeam, 0.35));
    }

    // ================= Requisiten =================
    public static Sprite Prop(string kind, string style, int seed)
    {
        Random rnd = new Random(seed);
        VStyle st = Style(style);
        VBuf b;
        switch (kind)
        {
            case "well":
            {
                b = new VBuf(120, 190, 60, 160);   // hoch genug für den First (Höhe 104 hinter dem Schacht)
                string[] rim = style == "lehm" ? VAdobe : style == "holz" || style == "frost" ? VStone : VStone;
                VCyl(b, 0, -26, 28, 0, 28, rim, 0.55, false, delegate(double u, double v)
                {
                    double row = Math.Floor(v / 9), uu = u + (row % 2) * 7, fu = uu / 13 - Math.Floor(uu / 13), fv = v / 9 - row;
                    if (fu < 0.1 || fv < 0.14) return Ramp(rim, 0.18);
                    return Ramp(rim, Clamp01(0.58 + (Hash((int)(uu / 13), (int)row, seed) - 0.5) * 0.2));
                });
                // Rand oben und Wasser
                for (double y = -28; y <= 28; y += 0.5) for (double x = -28; x <= 28; x += 0.5)
                {
                    double rr = Math.Sqrt(x * x + y * y); if (rr > 28) continue;
                    if (rr > 21) b.P3(x, -26 + y, 28, Ramp(rim, Clamp01(0.75 - (x + y) / 56 * 0.2)));
                    else b.P3(x, -26 + y, 12, Ramp(VWater, Clamp01(0.4 + (Fbm(x * 0.2, y * 0.2, 3, 2) - 0.5) * 0.3)));
                }
                // Innenseite des Schachts: die hintere Hälfte der Wand, vom Wasser bis unter den Rand
                for (double th = Math.PI; th <= Math.PI * 2; th += 0.012)
                    for (double h = 12; h < 28; h += 0.5)
                    {
                        double gap = Math.Floor(h / 9), uu = th * 21 + (gap % 2) * 6;
                        bool joint = uu / 11 - Math.Floor(uu / 11) < 0.12 || h / 9 - gap < 0.12;
                        b.P3(21 * Math.Cos(th), -26 + 21 * Math.Sin(th), h, Ramp(rim, joint ? 0.06 : Clamp01(0.16 + (h - 12) / 16 * 0.14 + Math.Cos(th) * 0.08)));
                    }
                // Pfosten, Querholz, Dach
                foreach (double px in new[] { -24.0, 24.0 }) VFrontRect(b, px - 3, px + 3, -26, 0, 84, delegate(double u, double v) { return Ramp(VBeam, 0.5 - (u - px) * 0.04); });
                VFrontRect(b, -24, 24, -25, 66, 70, delegate(double u, double v) { return Ramp(VBeam, 0.4); });
                for (double h = 40; h < 66; h += 0.5) b.P3(4, -25, h, Ramp(VBeam, 0.6));    // Seil
                for (double yy = 0; yy < 10; yy += 0.5) for (double xx = -6; xx <= 6; xx += 0.5) b.P3(4 + xx * (1 - yy * 0.02), -24, 30 + yy, Ramp(VLog, Clamp01(0.5 - xx * 0.03)));  // Eimer
                VStyle rs = style == "lehm" ? Style("holz") : st;
                VSlopeY(b, -36, 80, 0, 104, -48, -2, delegate(double gy, double v) { return RoofTex(rs, gy, v, 0.68, seed); });
                VSlopeY(b, 36, 80, 0, 104, -48, -2, delegate(double gy, double v) { return RoofTex(rs, gy, v, 0.42, seed); });
                return VFinish(b, 1, 2);
            }
            case "barrel":
            {
                b = new VBuf(36, 50, 18, 38);
                VCyl(b, 0, 0, 11, 0, 26, VLog, 0.55, false, delegate(double u, double v)
                {
                    if (Math.Abs(v - 5) < 1.5 || Math.Abs(v - 21) < 1.5) return Ramp(VStone, 0.35);
                    double fu = u / 5 - Math.Floor(u / 5);
                    return Ramp(VLog, Clamp01(0.62 + Math.Sin(v / 26 * Math.PI) * 0.1 - (fu < 0.15 ? 0.2 : 0)));
                });
                VDisk(b, 0, 0, 11, 26, VLog, 0.7);
                return VFinish(b, 1, 1);
            }
            case "crates":
            {
                b = new VBuf(70, 80, 32, 64);
                MatFn plank = delegate(double u, double v)
                {
                    double fu = (u + 40) / 7 - Math.Floor((u + 40) / 7);
                    return Ramp(VLog, Clamp01(0.66 + (fu < 0.14 ? -0.2 : 0) + (Hash((int)((u + 40) / 7), 1, seed) - 0.5) * 0.12));
                };
                VFrontRect(b, -24, 2, 6, 0, 24, plank); VTop(b, -24, 2, -18, 6, 24, delegate(double u, double v) { return Ramp(VLog, 0.8 + ((u + 40) % 7 < 1 ? -0.2 : 0)); });
                VFrontRect(b, 4, 26, 2, 0, 22, plank); VTop(b, 4, 26, -18, 2, 22, delegate(double u, double v) { return Ramp(VLog, 0.78); });
                VFrontRect(b, -16, 6, 0, 24, 44, plank); VTop(b, -16, 6, -16, 0, 44, delegate(double u, double v) { return Ramp(VLog, 0.82); });
                return VFinish(b, 1, 1);
            }
            case "hay":
            {
                b = new VBuf(90, 80, 45, 62);
                for (double h = 0; h < 40; h += 0.5)
                {
                    double rr = 34 * Math.Sqrt(Math.Max(0, 1 - (h / 40) * (h / 40)));
                    for (double th = 0; th <= Math.PI * 2; th += 0.4 / Math.Max(4, rr))
                    {
                        double nx = Math.Cos(th), ny = Math.Sin(th) * 0.8;
                        double s = 0.55 - 0.25 * nx + 0.2 * h / 40 + (Fbm(th * 9, h * 0.15, seed, 2) - 0.5) * 0.4;
                        b.P3(rr * nx, rr * Math.Sin(th) * 0.8, h, Ramp(VThatch, Clamp01(s)));
                    }
                }
                return VFinish(b, 1, 2);
            }
            case "woodpile":
            {
                b = new VBuf(80, 70, 40, 54);
                // Stapel aus Scheiten (Stirnseiten zeigen nach vorn)
                for (int row = 0; row < 3; row++)
                    for (int k = 0; k < 4 - row; k++)
                    {
                        double cx = -21 + k * 14 + row * 7, h = 7 + row * 12;
                        VTop(b, cx - 6, cx + 6, -26, 2, h + 6, delegate(double u, double v) { return Ramp(VLog, Clamp01(0.6 + (Fbm(u * 0.3, v * 0.05, seed, 2) - 0.5) * 0.3)); });
                        for (double yy = -7; yy <= 7; yy += 0.5) for (double xx = -7; xx <= 7; xx += 0.5)
                        {
                            double rr = Math.Sqrt(xx * xx + yy * yy); if (rr > 7) continue;
                            double s = rr > 5.8 ? 0.3 : 0.75 + Math.Sin(rr * 1.7) * 0.07 - (xx + yy) * 0.01;
                            b.P3(cx + xx, 2.5, h + yy, Ramp(rr > 5.8 ? VLog : new[] { "Erde_3", "Erde_4", "Erde_5" }, Clamp01(s)));
                        }
                    }
                return VFinish(b, 1, 1);
            }
            case "lantern":
            {
                b = new VBuf(40, 130, 20, 116);
                VCyl(b, 0, 0, 4, 0, 82, VBeam, 0.5, false, null);
                VFrontRect(b, 0, 12, 4.5, 78, 82, delegate(double u, double v) { return Ramp(VBeam, 0.4); });
                Lantern(b, 10, -2, 64);
                return VFinish(b, 1, 1);
            }
            case "stall":
            {
                b = new VBuf(150, 150, 75, 128);
                string[] cloth = VCloth[rnd.Next(VCloth.Length)];
                // Theke
                VFrontRect(b, -54, 54, 0, 0, 34, delegate(double u, double v) { return WallTex(Style(style == "stein" ? "stein" : "holz"), u + 54, v, 108, 0.55, seed); });
                VTop(b, -54, 54, -26, 0, 34, delegate(double u, double v) { return Ramp(VLog, 0.72); });
                // Ware
                for (int k = 0; k < 7; k++)
                {
                    double gx = -44 + k * 14 + rnd.Next(4), gy = -12 + rnd.Next(6);
                    string[] good = k % 3 == 0 ? new[] { "Feuer_1", "Feuer_2", "Feuer_3" } : k % 3 == 1 ? new[] { "Gras_2", "Gras_3", "Gras_5" } : new[] { "Bernstein_2", "Bernstein_3", "Bernstein_4" };
                    for (double yy = -5; yy <= 5; yy += 0.5) for (double xx = -5; xx <= 5; xx += 0.5)
                        if (xx * xx + yy * yy < 25) b.P3(gx + xx, gy + yy * 0.6, 36 + (5 - Math.Abs(yy)) * 0.5, Ramp(good, Clamp01(0.7 - (xx + yy) * 0.04)));
                }
                // Pfosten und Markise (gestreift)
                foreach (double px in new[] { -56.0, 56.0 }) VFrontRect(b, px - 3, px + 3, 2, 0, 84, delegate(double u, double v) { return Ramp(VBeam, 0.5); });
                foreach (double px in new[] { -56.0, 56.0 }) VFrontRect(b, px - 3, px + 3, -28, 34, 96, delegate(double u, double v) { return Ramp(VBeam, 0.4); });
                VSlopeX(b, -62, 62, 12, 82, -30, 100, delegate(double u, double v)
                {
                    bool stripe = (int)Math.Floor((u + 70) / 12) % 2 == 0;
                    return Ramp(stripe ? cloth : VClothLight, Clamp01(0.58 + (Fbm(u * 0.1, v * 0.2, seed, 2) - 0.5) * 0.1));
                });
                // Volant
                VFront(b, -62, 62, 12.5, 72, delegate(double x) { return 82; }, delegate(double u, double v)
                {
                    double fu = (u + 70) / 12 - Math.Floor((u + 70) / 12);
                    if (v < 72 + 6 * Math.Sin(fu * Math.PI)) return null;
                    bool stripe = (int)Math.Floor((u + 70) / 12) % 2 == 0;
                    return Ramp(stripe ? cloth : VClothLight, 0.42);
                });
                return VFinish(b, 1, 2);
            }
            case "anvil":
            {
                b = new VBuf(60, 60, 30, 46);
                VFrontRect(b, -8, 8, 6, 0, 16, delegate(double u, double v) { return Ramp(VLog, 0.5); });
                VTop(b, -8, 8, -6, 6, 16, delegate(double u, double v) { return Ramp(VLog, 0.75); });
                VFrontRect(b, -18, 16, 5, 16, 26, delegate(double u, double v) { return Ramp(VStone, Clamp01(0.3 - u * 0.005)); });
                VTop(b, -18, 16, -5, 5, 26, delegate(double u, double v) { return Ramp(VStone, Clamp01(0.62 - u * 0.006)); });
                VFrontRect(b, -26, -18, 3, 20, 26, delegate(double u, double v) { return Ramp(VStone, 0.35); });
                return VFinish(b, 1, 1);
            }
        }
        return null;
    }

    // ================= Steg und Boot (liegen flach, ohne Umriss nach unten) =================
    // Stegstück 64 lang; vertical = Steg läuft nach Norden/Süden
    public static Sprite Pier(bool vertical, int seed)
    {
        VBuf b = new VBuf(100, 110, 50, 80);
        double hx = vertical ? 24 : 34, hy = vertical ? 34 : 22, h = 10;
        VTop(b, -hx, hx, -hy, hy, h, delegate(double u, double v)
        {
            double a = vertical ? v : u, c = vertical ? u : v;
            double bd = (a + 200) / 9, fb = bd - Math.Floor(bd);
            double s = 0.62 + (fb < 0.14 ? -0.28 : 0) + (Hash((int)Math.Floor(bd), 3, seed) - 0.5) * 0.18 + (Fbm(c * 0.15, Math.Floor(bd) * 3, seed, 2) - 0.5) * 0.12;
            if (Math.Abs(Math.Abs(c) - (vertical ? hx : hy) + 5) < 1.2 && Hash((int)Math.Floor(bd), 7, seed) < 0.7) return Ramp(VStone, 0.25);   // Nägel
            return Ramp(VPlank, Clamp01(s + 0.06));
        });
        VFrontRect(b, -hx, hx, hy, h - 4, h, delegate(double u, double v) { return Ramp(VPlank, 0.3); });
        foreach (double px in new[] { -hx + 4, hx - 4 })
            VCyl(b, px, hy - 3, 4, -2, h + 6, VLogDark, 0.5, true, null);
        return VFinish(b, 0, 0);
    }

    public static Sprite Boat(bool vertical, int seed)
    {
        double L = 46, Wd = 17;
        VBuf b = new VBuf(vertical ? 70 : 130, vertical ? 140 : 70, vertical ? 35 : 65, vertical ? 75 : 40);
        Func<double, double, double> hull = delegate(double a, double c)   // a entlang, c quer → Rand 0..1
        {
            double t = Math.Abs(a) / L; if (t > 1) return 9;
            double half = Wd * Math.Pow(Math.Max(0, 1 - t * t), 0.6) * (a > 0 ? 1 - 0.25 * t : 1);
            return Math.Abs(c) / Math.Max(0.1, half);
        };
        for (double y = -70; y <= 70; y += 0.5)
            for (double x = -70; x <= 70; x += 0.5)
            {
                double a = vertical ? y : x, c = vertical ? x : y;
                double r = hull(a, c); if (r > 1) continue;
                double[] col;
                double h;
                if (r > 0.82) { h = 7; col = Ramp(VLog, Clamp01(0.7 - c / Wd * 0.25)); }
                else
                {
                    h = 3;
                    double bd = (a + 100) / 12, fb = bd - Math.Floor(bd);
                    col = Ramp(VLog, Clamp01(0.42 + (fb < 0.12 ? -0.15 : 0) - c / Wd * 0.1));
                    if (Math.Abs(a - 14) < 3 || Math.Abs(a + 18) < 3) { h = 6; col = Ramp(VLog, 0.66); }   // Bänke
                }
                b.P3(x, y, h, col);
            }
        // Ruder
        for (double k = -26; k <= 26; k += 0.5)
        {
            double a = k * 0.9 + 4, c = Wd * 0.4 + k * 0.08;
            if (vertical) b.P3(c, a, 7.5, Ramp(VLog, 0.8)); else b.P3(a, c, 7.5, Ramp(VLog, 0.8));
        }
        Sprite sp = VFinish(b, 0, 0);
        sp.ShadowMask = null;
        return sp;
    }

    // Fähre zur Grabinsel: flacher Lastkahn, auf dessen Deck die ganze Gruppe Platz hat.
    // Deck 2·FerryLen × 2·FerryWid (Bodenmaß), rundum ein Dollbord, Pfosten mit Seil an den Längsseiten.
    public const double FerryLen = 150, FerryWid = 58;
    public static Sprite Ferry(bool vertical, int seed)
    {
        double L = FerryLen, Wd = FerryWid;
        int w = vertical ? 170 : 350, hgt = vertical ? 360 : 170;
        VBuf b = new VBuf(w, hgt, w / 2, vertical ? hgt / 2 + 12 : hgt / 2 + 12);
        Func<double, double, double> hull = delegate(double a, double c)   // Superellipse: abgerundetes Rechteck
        {
            return Math.Pow(Math.Pow(Math.Abs(a) / L, 5) + Math.Pow(Math.Abs(c) / Wd, 5), 0.2);
        };
        for (double y = -180; y <= 180; y += 0.5)
            for (double x = -180; x <= 180; x += 0.5)
            {
                double a = vertical ? y : x, c = vertical ? x : y;
                double r = hull(a, c); if (r > 1) continue;
                if (r > 0.93)
                {
                    // Bordwand (sichtbar an der Südseite) und Dollbord obendrauf
                    for (double h = 0; h < 8; h += 0.5)
                        b.P3(x, y, h, Ramp(VLogDark, Clamp01(0.18 + h * 0.03 + (Hash((int)Math.Floor((a + 400) / 22), 1, seed) - 0.5) * 0.1)));
                    b.P3(x, y, 8, Ramp(VLog, Clamp01(0.42 - c / Wd * 0.12 - a / L * 0.06)));
                    continue;
                }
                // Deckplanken quer zur Fahrtrichtung, Fugen dunkel, Bretter leicht unterschiedlich
                double bd = (a + 400) / 13, fb = bd - Math.Floor(bd);
                double s = 0.5 + (Hash((int)Math.Floor(bd), 3, seed) - 0.5) * 0.12 + (Fbm(c * 0.05, Math.Floor(bd) * 2.7, seed, 2) - 0.5) * 0.06 - c / Wd * 0.05;
                if (fb < 0.1) s -= 0.22;
                if (Math.Abs(Math.Abs(c) - Wd * 0.62) < 1.0 && Hash((int)Math.Floor(bd), 9, seed) < 0.6) s -= 0.12;   // Nagelreihen
                b.P3(x, y, 4, Ramp(VLog, Clamp01(s + 0.12)));
            }
        // Pfosten an den Längsseiten, dazwischen ein durchhängendes Seil
        double[] posts = { -L + 22, -L * 0.33, L * 0.33, L - 22 };
        foreach (double side in new[] { -1.0, 1.0 })
        {
            double cpos = side * (Wd - 6);
            foreach (double ap in posts)
            {
                if (vertical) VCyl(b, cpos, ap, 3.5, 4, 20, VLogDark, 0.5, true, null);
                else VCyl(b, ap, cpos, 3.5, 4, 20, VLogDark, 0.5, true, null);
            }
            for (int k = 0; k < posts.Length - 1; k++)
                for (double t = 0; t <= 1; t += 0.004)
                {
                    double ap = posts[k] + (posts[k + 1] - posts[k]) * t, h = 18 - 4 * Math.Sin(Math.PI * t);
                    double[] col = Ramp(VThatch, Clamp01(0.62 + ((int)(t * 40) % 2) * 0.08));
                    if (vertical) b.P3(cpos, ap, h, col); else b.P3(ap, cpos, h, col);
                }
        }
        // Laterne am Bug (Osten bzw. Süden)
        if (vertical) Lantern(b, Wd - 6, L - 8, 20); else Lantern(b, L - 8, -(Wd - 6), 20);
        Sprite sp = VFinish(b, 0, 0);
        sp.ShadowMask = null;
        return sp;
    }
}
