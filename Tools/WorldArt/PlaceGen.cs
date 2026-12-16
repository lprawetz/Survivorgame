using System;

// Orte im Stil der Stilprobe: Schrein im Dorf, Legendäre Schmiede, Türme (Wachturm, Leuchtturm,
// Aussichtspunkt) und das Tor der Heldengräber. Gleiche Projektion, gleiches Licht und gleicher
// Umriss wie die Dorf-Sprites (VillageGen). Alles, was leuchtet oder sich bewegt (Runen, Glut, Licht,
// Wimpel), zeichnet das Spiel darüber – die Sprites enthalten nur die unbeleuchteten Fassungen.
public static partial class SceneGen
{
    public static readonly string[] PStone  = { "Neutral_2", "Neutral_3", "Stein_1", "Neutral_4", "Neutral_5", "Neutral_6" };
    public static readonly string[] PCool   = { "Neutral_1", "Neutral_2", "Neutral_3", "Kuehlgrau_1", "Kuehlgrau_2", "Kuehlgrau_3" };
    public static readonly string[] PRock   = { "Neutral_3", "Stein_1", "Neutral_4", "Stein_2", "Neutral_5", "Stein_3" };
    public static readonly string[] PIron   = { "Neutral_1", "Neutral_2", "Neutral_3", "Neutral_4" };
    public static readonly string[] PRed    = { "Tiefbraun_1", "Feuer_1", "Feuer_2" };
    public static readonly string[] PWhite  = { "Neutral_5", "Neutral_6", "Haut_4", "Neutral_7" };
    public static readonly string[] PEmber  = { "Tiefbraun_1", "Feuer_1", "Feuer_2", "Feuer_3", "Bernstein_4" };
    public static readonly string[] PVoid   = { "Neutral_1", "Neutral_2" };

    // Quader: Vorderwand und Deckel; Stein mit Fugen, wenn blocks > 0
    static void PBox(VBuf b, double x0, double x1, double gy0, double gy1, double h0, double h1, string[] ramp, double s, int seed, double blocks)
    {
        VFrontRect(b, x0, x1, gy1, h0, h1, delegate(double u, double v)
        {
            double sh = s - 0.08 - (u - x0) / Math.Max(1, x1 - x0) * 0.12;
            if (blocks > 0)
            {
                double row = Math.Floor((v - h0) / blocks), uu = u + (row % 2) * blocks * 0.8;
                double fu = uu / (blocks * 1.6) - Math.Floor(uu / (blocks * 1.6)), fv = (v - h0) / blocks - row;
                if (fu < 0.08 || fv < 0.12) return Ramp(ramp, Clamp01(sh - 0.22));
                sh += (Hash((int)Math.Floor(uu / (blocks * 1.6)), (int)row, seed) - 0.5) * 0.12;
            }
            return Ramp(ramp, Clamp01(sh));
        });
        VTop(b, x0, x1, gy0, gy1, h1, delegate(double u, double v)
        {
            double sh = s + 0.18 - (u - x0) / Math.Max(1, x1 - x0) * 0.08 + (Hash((int)u, (int)v, seed) - 0.5) * 0.05;
            if (u - x0 < 1.5 || v - gy0 < 1.5) sh += 0.08;   // Lichtkante
            return Ramp(ramp, Clamp01(sh));
        });
    }

    // Kegelstumpf (Radius r0 unten → r1 oben), vordere Hälfte, Farbe je Höhe
    static void PCone(VBuf b, double cx, double cy, double r0, double r1, double h0, double h1, Func<double, string[]> rampAt, double s0)
    {
        for (double h = h0; h <= h1; h += 0.5)
        {
            double r = r0 + (r1 - r0) * (h - h0) / Math.Max(1e-6, h1 - h0);
            int steps = Math.Max(8, (int)(r * Math.PI * 3));
            for (int k = 0; k <= steps; k++)
            {
                double th = Math.PI * k / steps, nx = Math.Cos(th);
                b.P3(cx + r * nx, cy + r * Math.Sin(th), h, Ramp(rampAt(h), Clamp01(s0 - 0.3 * nx + 0.05 * Math.Sin(th))));
            }
        }
    }

    // Walmdach / Pyramide über einer Grundfläche
    static void PHip(VBuf b, double hx, double gyc, double hy, double h0, double rise, string[] ramp, int seed)
    {
        for (double y = -hy; y <= hy; y += 0.5)
            for (double x = -hx; x <= hx; x += 0.5)
            {
                double ax = Math.Abs(x) / hx, ay = Math.Abs(y) / hy, m = Math.Max(ax, ay);
                double h = h0 + rise * (1 - m);
                double s = ax > ay ? (x < 0 ? 0.72 : 0.36) : (y > 0 ? 0.55 : 0.62);
                double row = (1 - m) * rise / 4;
                if (row - Math.Floor(row) < 0.18) s -= 0.12;
                b.P3(x, gyc + y, h, Ramp(ramp, Clamp01(s + (Hash((int)(x / 4), (int)(row), seed) - 0.5) * 0.08)));
            }
    }

    public static Sprite Place(string kind, int seed)
    {
        VBuf b;
        switch (kind)
        {
            // ── Schrein im Dorf: Stufen, zwei Runensäulen, Altar mit Schale (Grundfläche 96 × 34) ──
            case "shrine":
            {
                b = new VBuf(130, 140, 65, 122);
                PBox(b, -48, 48, -34, 0, 0, 8, VStoneW, 0.5, seed, 8);
                PBox(b, -38, 38, -30, -6, 8, 16, VStoneW, 0.58, seed + 1, 8);
                foreach (double xc in new[] { -28.0, 28.0 })
                {
                    PBox(b, xc - 4, xc + 4, -26, -18, 16, 74, VStoneW, 0.6, seed + 2, 0);
                    PBox(b, xc - 6, xc + 6, -28, -16, 74, 80, VStoneW, 0.62, seed + 3, 0);
                    PBox(b, xc - 5, xc + 5, -27, -17, 16, 20, VStoneW, 0.45, seed + 4, 0);
                    // Runenrillen (das Spiel lässt sie leuchten)
                    foreach (double hr in new[] { 28.0, 41.0, 54.0 })
                        VFrontRect(b, xc - 1, xc + 1, -17.5, hr, hr + 6, delegate(double u, double v) { return Ramp(PVoid, 0.6); });
                }
                // Altar
                PBox(b, -10, 10, -22, -8, 16, 38, VStoneW, 0.5, seed + 5, 6);
                // Schale
                VCyl(b, 0, -15, 12, 38, 43, VStoneW, 0.55, false, null);
                for (double y = -12; y <= 12; y += 0.5) for (double x = -12; x <= 12; x += 0.5)
                {
                    double rr = Math.Sqrt(x * x + y * y); if (rr > 12) continue;
                    b.P3(x, -15 + y, 43, rr > 8.5 ? Ramp(VStoneW, Clamp01(0.82 - (x + y) / 24 * 0.2)) : Ramp(VStoneW, Clamp01(0.15 + rr / 8.5 * 0.2)));
                }
                return VFinish(b, 1, 2);
            }

            // ── Legendäre Schmiede: Esse mit Kamin, Pfeiler mit Glutschale, großer Amboss ──
            case "forge_hearth":
            {
                b = new VBuf(130, 150, 65, 124);
                PBox(b, -48, 48, -20, 0, 0, 44, PStone, 0.5, seed, 7);
                // Mündung der Esse: dunkle Öffnung mit Glutbett (das Spiel lässt sie flackern)
                VFrontRect(b, -32, 32, 0.5, 6, 28, delegate(double u, double v)
                {
                    double arch = 22 + 6 * Math.Sqrt(Math.Max(0, 1 - (u / 32) * (u / 32)));
                    if (v > arch) return null;
                    if (v < 12) return Ramp(PEmber, Clamp01(0.55 + (Hash((int)(u / 3), (int)(v / 3), seed) - 0.5) * 0.5 - (v - 6) * 0.03));
                    return Ramp(PVoid, 0.2);
                });
                VFrontRect(b, -36, 36, 1, 28, 33, delegate(double u, double v) { return Ramp(PStone, 0.3); });   // Sturz
                // Kamin
                PBox(b, -15, 15, -18, -4, 44, 104, PStone, 0.55, seed + 1, 7);
                PBox(b, -18, 18, -20, -2, 104, 110, PStone, 0.6, seed + 2, 0);
                VTop(b, -11, 11, -15, -7, 110.5, delegate(double u, double v) { return Ramp(PVoid, 0.1); });
                return VFinish(b, 1, 2);
            }
            case "forge_pillar":
            {
                b = new VBuf(50, 90, 25, 76);
                PBox(b, -10, 10, -10, 8, 0, 6, PStone, 0.45, seed, 0);
                PBox(b, -8, 8, -8, 6, 6, 40, PStone, 0.58, seed + 1, 7);
                PBox(b, -11, 11, -10, 8, 40, 46, PStone, 0.64, seed + 2, 0);
                VTop(b, -7, 7, -6, 4, 46.5, delegate(double u, double v) { return Ramp(PEmber, Clamp01(0.35 + Hash((int)u, (int)v, seed) * 0.3)); });
                return VFinish(b, 1, 1);
            }
            case "forge_anvil":
            {
                b = new VBuf(130, 80, 65, 60);
                PBox(b, -24, 24, -12, 10, 0, 8, PStone, 0.45, seed, 0);              // Steinsockel
                PBox(b, -14, 14, -7, 5, 8, 24, PIron, 0.55, seed + 1, 0);             // Fuß
                PBox(b, -40, 34, -9, 7, 24, 34, PIron, 0.62, seed + 2, 0);            // Bahn
                // Horn: verjüngt nach rechts
                for (double x = 34; x <= 56; x += 0.5)
                {
                    double t = (x - 34) / 22, hh = 10 * (1 - t), ww = 8 * (1 - t * 0.8);
                    for (double y = -ww; y <= ww; y += 0.5) b.P3(x, y - 1, 24 + (10 - hh) * 0.5 + hh, Ramp(PIron, Clamp01(0.75 - t * 0.2)));
                    VFrontRect(b, x, x + 0.5, 7 - (8 - ww), 24 + (10 - hh) * 0.5, 24 + (10 - hh) * 0.5 + hh, delegate(double u, double v) { return Ramp(PIron, 0.45); });
                }
                VTop(b, -40, 34, -9, 7, 34.2, delegate(double u, double v) { return Ramp(PIron, Clamp01(0.8 - (u + 40) / 74 * 0.15 + (Math.Abs(v + 1) < 1 ? 0.1 : 0))); });
                return VFinish(b, 1, 1);
            }

            // ── Türme ──
            case "tower_watch":
            {
                b = new VBuf(90, 220, 45, 200);
                PBox(b, -22, 22, -22, 0, 0, 58, PStone, 0.52, seed, 8);
                // Holzaufbau mit Streben
                VFrontRect(b, -17, 17, -4, 58, 120, delegate(double u, double v)
                {
                    double t = (v - 58) / 62;
                    bool brace = Math.Abs(u - (-17 + 34 * t)) < 1.6 || Math.Abs(u - (17 - 34 * t)) < 1.6;
                    if (Math.Abs(u) > 14) return Ramp(VBeam, 0.55 - u * 0.006);
                    if (brace) return Ramp(VBeam, 0.3);
                    double fu = (u + 17) / 5 - Math.Floor((u + 17) / 5);
                    return Ramp(VLog, Clamp01(0.55 - (fu < 0.16 ? 0.18 : 0) - u * 0.006));
                });
                VTop(b, -17, 17, -18, -4, 58, delegate(double u, double v) { return Ramp(PStone, 0.7); });
                // Plattform mit Brüstung
                PBox(b, -30, 30, -28, 6, 120, 126, VLog, 0.6, seed + 1, 0);
                VFrontRect(b, -30, 30, 6, 126, 136, delegate(double u, double v)
                {
                    double fu = (u + 30) / 6 - Math.Floor((u + 30) / 6);
                    return v > 133 || fu < 0.25 ? Ramp(VBeam, 0.5 - u * 0.004) : null;
                });
                foreach (double px in new[] { -28.0, 28.0 }) VFrontRect(b, px - 2, px + 2, 4, 126, 146, delegate(double u, double v) { return Ramp(VBeam, 0.45); });
                PHip(b, 34, -11, 21, 146, 44, VTile, seed);
                VFrontRect(b, -6, 6, 0.5, 0, 20, delegate(double u, double v) { return Ramp(VDoor, Math.Abs(u) > 4.5 || v > 18 ? 0.5 : 0.15); });
                return VFinish(b, 1, 2);
            }
            case "tower_light":
            {
                b = new VBuf(80, 230, 40, 212);
                PCone(b, 0, -12, 23, 14, 0, 150, delegate(double h)
                {
                    int band = (int)Math.Floor((h - 30) / 44);
                    bool red = h >= 30 && (h - 30) - band * 44 < 20;
                    return red ? PRed : PWhite;
                }, 0.6);
                VDisk(b, 0, -12, 14, 150, PWhite, 0.7);
                // Umgang, Laternenraum (Glas dunkel), Haube
                VCyl(b, 0, -12, 20, 150, 156, PStone, 0.5, true, null);
                VCyl(b, 0, -12, 11, 156, 178, PCool, 0.35, false, delegate(double u, double v)
                {
                    double fu = u / 7 - Math.Floor(u / 7);
                    return fu < 0.18 ? Ramp(PIron, 0.3) : Ramp(PCool, Clamp01(0.3 + (v - 156) * 0.01));
                });
                PCone(b, 0, -12, 15, 1, 178, 196, delegate(double h) { return PRed; }, 0.7);
                VFrontRect(b, -6, 6, 10.5, 0, 22, delegate(double u, double v) { return Ramp(VDoor, Math.Abs(u) > 4.5 || v > 20 ? 0.5 : 0.15); });
                return VFinish(b, 1, 2);
            }
            case "tower_lookout":
            {
                b = new VBuf(110, 130, 55, 104);
                // Felsnase: Höhenfeld mit Rauschen
                for (double y = -34; y <= 6; y += 0.5)
                    for (double x = -46; x <= 46; x += 0.5)
                    {
                        double ex = x / 46, ey = (y + 14) / 20, d = ex * ex + ey * ey;
                        if (d > 1) continue;
                        double n = Fbm(x * 0.06, y * 0.06, seed, 3);
                        double h = 54 * Math.Pow(1 - d, 0.7) * (0.75 + 0.5 * n);
                        double gx = -ex * 0.6 - ey * 0.25;   // Neigung zum Licht
                        double s = 0.48 + gx * 0.35 + (n - 0.5) * 0.25 + (h / 60) * 0.12;
                        b.P3(x, y, h, Ramp(PRock, Clamp01(s)));
                        for (double hh = 0; hh < h; hh += 1.5) b.P3(x, y, hh, Ramp(PRock, Clamp01(s - 0.2 - (h - hh) * 0.004)));
                    }
                // Steinmännchen
                double top = 48;
                double[][] stones = { new[] { 13.0, 7 }, new[] { 10.0, 6 }, new[] { 7.0, 5 }, new[] { 4.5, 4 } };
                foreach (var st in stones)
                {
                    VCyl(b, -2, -14, st[0], top, top + st[1], VStoneW, 0.6, true, null);
                    top += st[1];
                }
                return VFinish(b, 1, 2);
            }

            // ── Friedhof der Heldengräber ──
            // Krypta: Sockel, Grabhaus mit Schieferdach, zwei Ecktürme mit Spitzen, Säulenportal.
            // Vier Bannsiegel (dunkle Fassungen, Ziel der Energiestrahlen; Lage siehe TombSite.CryptSockets):
            // Turmfronten (±120, −150) und Portalsäulen (±40, −104) relativ zum Fußpunkt.
            case "crypt":
            {
                b = new VBuf(340, 330, 170, 300);
                PBox(b, -150, 150, -100, 0, 0, 10, PCool, 0.5, seed, 0);
                PBox(b, -44, 44, 0, 16, 0, 5, PCool, 0.55, seed + 9, 0);                 // Stufe vor dem Portal
                PBox(b, -110, 110, -90, -10, 10, 130, PCool, 0.56, seed + 1, 10);
                PHip(b, 114, -50, 42, 130, 54, VSlate, seed);
                foreach (double sx in new[] { -1.0, 1.0 })
                {
                    double x0 = sx < 0 ? -134 : 106, x1 = x0 + 28, xc = (x0 + x1) / 2;
                    PBox(b, x0, x1, -34, -6, 10, 160, PCool, 0.62, seed + 2, 10);
                    PBox(b, x0 - 4, x1 + 4, -38, -2, 160, 168, PCool, 0.66, seed + 3, 0);
                    PCone(b, xc, -20, 8, 0.6, 168, 196, delegate(double h) { return PCool; }, 0.62);
                    VFrontRect(b, xc - 5, xc + 5, -5.5, 138, 152, delegate(double u, double v)
                    {
                        double d = Math.Abs(u - xc) / 5 + Math.Abs(v - 145) / 7;
                        return d <= 1 ? Ramp(PVoid, 0.3 + (1 - d) * 0.5) : null;          // Bannsiegel-Fassung
                    });
                    // Portalsäulen
                    double px = sx * 40;
                    PBox(b, px - 6, px + 6, -14, -8, 10, 110, PCool, 0.64, seed + 4, 0);
                    VFrontRect(b, px - 4, px + 4, -7.5, 90, 102, delegate(double u, double v)
                    {
                        double d = Math.Abs(u - px) / 4 + Math.Abs(v - 96) / 6;
                        return d <= 1 ? Ramp(PVoid, 0.3 + (1 - d) * 0.5) : null;
                    });
                }
                PBox(b, -52, 52, -16, -6, 110, 122, PCool, 0.68, seed + 5, 0);             // Sturz
                // Türöffnung (dunkel; die Tür selbst ist ein eigenes Sprite)
                VFront(b, -30, 30, -9.5, 10, delegate(double x) { return 84 + 12 * Math.Sqrt(Math.Max(0, 1 - (x / 30) * (x / 30))); },
                    delegate(double u, double v) { return Ramp(PVoid, Clamp01(0.1 + (v - 10) * 0.004)); });
                return VFinish(b, 1, 2);
            }
            case "crypt_door":
            {
                // Gleiche Leinwand wie die Krypta, damit beide am selben Fußpunkt deckungsgleich liegen
                b = new VBuf(340, 330, 170, 300);
                VFront(b, -30, 30, -9, 10, delegate(double x) { return 84 + 12 * Math.Sqrt(Math.Max(0, 1 - (x / 30) * (x / 30))); },
                    delegate(double u, double v)
                    {
                        double s0 = 0.5 - u * 0.004 + (Hash((int)(u / 5), (int)(v / 7), seed) - 0.5) * 0.08;
                        if (Math.Abs(u) < 0.8) return Ramp(PVoid, 0.5);                                   // Fuge der Flügel
                        if (Math.Abs(v - 30) < 2 || Math.Abs(v - 70) < 2) return Ramp(PIron, 0.5);         // Eisenbänder
                        if ((Math.Abs(v - 30) < 3.5 || Math.Abs(v - 70) < 3.5) && Math.Abs(u % 10) < 1.5) return Ramp(PIron, 0.85);
                        return Ramp(PCool, s0 - 0.08);
                    });
                Sprite sp = VFinish(b, 0, 0);
                sp.ShadowMask = null;
                return sp;
            }
            // Stele mit Bannkristall; Strahlursprung an der Spitze (0, −108)
            case "stele":
            {
                b = new VBuf(60, 150, 30, 132);
                PBox(b, -16, 16, -14, 10, 0, 10, PCool, 0.5, seed, 0);
                PBox(b, -10, 10, -8, 6, 10, 92, PCool, 0.6, seed + 1, 0);
                PHip(b, 11, -1, 8, 92, 16, PCool, seed);
                foreach (double hr in new[] { 22.0, 34.0, 46.0 })
                    VFrontRect(b, -1, 1, 6.5, hr, hr + 6, delegate(double u, double v) { return Ramp(PVoid, 0.5); });
                VFrontRect(b, -5, 5, 6.5, 58, 80, delegate(double u, double v)
                {
                    double d = Math.Abs(u) / 5 + Math.Abs(v - 69) / 11;
                    return d <= 1 ? Ramp(new[] { "Neutral_1", "Tod_1", "Tod_2", "Tod_3" }, 0.2 + (1 - d) * 0.5 - u * 0.03) : null;
                });
                return VFinish(b, 1, 1);
            }
            case "grave_1":   // runder Grabstein
            case "grave_2":   // Kreuz
            case "grave_3":   // geborstene Platte
            {
                b = new VBuf(50, 60, 25, 50);
                if (kind == "grave_1")
                {
                    PBox(b, -12, 12, -5, 0, 0, 26, PCool, 0.58, seed, 0);
                    VFront(b, -12, 12, 0, 26, delegate(double x) { return 26 + 7 * Math.Sqrt(Math.Max(0, 1 - (x / 12) * (x / 12))); },
                        delegate(double u, double v) { return Ramp(PCool, 0.5 - u * 0.006); });
                    VFrontRect(b, -5, 5, 0.3, 18, 19.5, delegate(double u, double v) { return Ramp(PCool, 0.2); });
                }
                else if (kind == "grave_2")
                {
                    PBox(b, -3, 3, -4, 0, 0, 40, PCool, 0.6, seed, 0);
                    PBox(b, -11, 11, -4, 0, 26, 32, PCool, 0.64, seed + 1, 0);
                }
                else
                {
                    VFront(b, -14, 12, 0, 0, delegate(double x) { return x < -2 ? 22 - (x + 14) * 0.3 : 12 + Hash((int)x, 3, seed) * 4; },
                        delegate(double u, double v) { return Ramp(PCool, 0.52 - u * 0.006 + (Hash((int)u / 3, (int)v / 3, seed) - 0.5) * 0.1); });
                    VTop(b, 2, 14, 2, 10, 2, delegate(double u, double v) { return Ramp(PCool, 0.6); });   // abgebrochenes Stück
                }
                return VFinish(b, 1, 1);
            }
            case "fence_h":   // Eisenzaun, 64 px breit (Vorder- und Hinterseite)
            {
                b = new VBuf(76, 64, 38, 52);
                for (double x = -28; x <= 28; x += 8)
                {
                    VFrontRect(b, x - 0.8, x + 0.8, 0.3, 0, 36, delegate(double u, double v) { return Ramp(PIron, 0.55); });
                    VFront(b, x - 1.8, x + 1.8, 0.4, 36, delegate(double xx) { return 41 - Math.Abs(xx - x) * 2.5; }, delegate(double u, double v) { return Ramp(PIron, 0.7); });
                }
                VFrontRect(b, -32, 32, 0.5, 28, 30.5, delegate(double u, double v) { return Ramp(PIron, 0.45); });
                VFrontRect(b, -32, 32, 0.5, 8, 10.5, delegate(double u, double v) { return Ramp(PIron, 0.4); });
                foreach (double px in new[] { -32.0, 32.0 }) PBox(b, px - 3, px + 3, -3, 3, 0, 44, PCool, 0.6, seed, 0);
                return VFinish(b, 1, 1);
            }
            case "fence_post":   // Seiten: Pfosten mit kurzem Stück Gitter (läuft nach Norden/Süden)
            {
                b = new VBuf(24, 64, 12, 52);
                PBox(b, -3, 3, -3, 3, 0, 44, PCool, 0.6, seed, 0);
                PBox(b, -4, 4, -4, 4, 44, 47, PCool, 0.7, seed + 1, 0);
                return VFinish(b, 1, 1);
            }

            // ── Heldengrab: Steintor mit Runenrillen und dunklem Durchgang ──
            case "tomb_gate":
            {
                b = new VBuf(110, 120, 55, 104);
                // Durchgang: dunkle Rückwand
                VFrontRect(b, -24, 24, -10, 0, 78, delegate(double u, double v) { return Ramp(PVoid, Clamp01(0.15 + v * 0.002)); });
                VTop(b, -24, 24, -10, 0, 0.2, delegate(double u, double v) { return Ramp(PVoid, 0.4); });
                foreach (double xc in new[] { -31.0, 31.0 })
                {
                    PBox(b, xc - 8, xc + 8, -12, 0, 0, 6, PCool, 0.5, seed, 0);
                    PBox(b, xc - 7, xc + 7, -10, -1, 6, 78, PCool, 0.6, seed + 1, 10);
                    foreach (double hr in new[] { 22.0, 42.0, 62.0 })
                        VFrontRect(b, xc - 2.5, xc + 2.5, -0.5, hr - 3.5, hr + 3.5, delegate(double u, double v) { return Ramp(PVoid, 0.5); });
                }
                // Sturz mit Mittelrune
                PBox(b, -44, 44, -12, 1, 76, 94, PCool, 0.64, seed + 2, 9);
                VFrontRect(b, -3, 3, 1.5, 81, 89, delegate(double u, double v) { return Ramp(PVoid, 0.5); });
                // Trittsteine vor dem Tor
                foreach (double sx in new[] { -14.0, 6.0, 20.0 })
                    PBox(b, sx - 7, sx + 5, 4, 12, 0, 2, PCool, 0.55, seed + (int)sx, 0);
                return VFinish(b, 1, 2);
            }
        }
        return null;
    }
}
