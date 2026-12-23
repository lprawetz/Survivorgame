using System;
using System.Collections.Generic;

// Händlerlager in der Welt – je nach Umgebung ein anderes Lager (Tools/WorldArt/Export-CampSprites.ps1):
//   wagen  (Steppe, Wiese)    Planenwagen, Pferd, Lagerfeuer
//   wueste (Wüste)            Sonnensegel mit Teppich, Kamel
//   wald   (Wald)             Leinenzelt, Esel mit Packtaschen, Laterne
//   frost  (Eis, Schnee)      Jurte, Schlitten mit Fellen, Rentier
//   sumpf  (Sumpf, Ufer)      Schilfdach mit Kräutern, Kahn, Kessel über dem Feuer
//   berg   (Berge, Vulkan)    Fellzelt, Maultier, Feuerkorb
// Gleiche Projektion, gleiches Licht und gleicher Eigenfarb-Umriss wie die Dörfer (VillageGen.cs).
// Animierte Teile (Tiere, Händler, Flammen, Fähnchen, Laterne) werden als Bildfolge erzeugt: alle Bilder
// einer Folge haben dieselbe Größe und denselben Fußpunkt.
//
// C# 5 (Windows PowerShell Add-Type): keine String-Interpolation, kein ?., keine Ausdruckskörper.
public static partial class SceneGen
{
    // ---- Rampen der Lager ----
    static readonly string[] CHorse    = { "Tiefbraun_1", "Erde_1", "Erde_2", "Erde_3", "Erde_4" };
    static readonly string[] CMane     = { "Tiefbraun_1", "Neutral_2", "Erde_1" };
    static readonly string[] CDonkey   = { "Neutral_2", "Neutral_3", "Neutral_4", "Neutral_5" };
    static readonly string[] CPale     = { "Neutral_4", "Neutral_5", "Neutral_6", "Neutral_7" };
    static readonly string[] CMule     = { "Tiefbraun_1", "Erde_1", "Erde_2", "Erde_3" };
    static readonly string[] CCamel    = { "Erde_2", "Erde_3", "Erde_4", "Erde_5" };
    static readonly string[] CDeer     = { "Tiefbraun_1", "Erde_1", "Erde_2", "Neutral_4", "Neutral_5" };
    static readonly string[] CAntler   = { "Erde_2", "Erde_3", "Erde_4", "Neutral_5" };
    static readonly string[] CHoof     = { "Neutral_2", "Neutral_3", "Neutral_4" };
    static readonly string[] CSkin     = { "Haut_1", "Haut_2", "Haut_3", "Haut_4" };
    static readonly string[] CSteel    = { "Neutral_3", "Kuehlgrau_2", "Kuehlgrau_3", "Neutral_6", "Neutral_7" };
    static readonly string[] CIron     = { "Neutral_2", "Neutral_3", "Kuehlgrau_1", "Neutral_4" };
    static readonly string[] CSnow     = { "Kuehlgrau_3", "Neutral_6", "Neutral_7" };
    static readonly string[] CFelt     = { "Neutral_5", "Neutral_6", "Haut_4", "Neutral_7" };
    static readonly string[] CHide     = { "Tiefbraun_1", "Erde_1", "Erde_2", "Erde_3", "Erde_4" };
    static readonly string[] CBurlap   = { "Erde_2", "Erde_3", "Erde_4", "Erde_5" };
    static readonly string[] CHerb     = { "Gras_1", "Gras_2", "Gras_3", "Gras_4" };
    static readonly string[] CBrew     = { "Gras_3", "Gras_4", "Gras_5", "Gras_6" };
    static readonly string[] CGold     = { "Bernstein_2", "Bernstein_3", "Bernstein_4", "Bernstein_5" };
    static readonly string[] CPotion   = { "Feuer_1", "Feuer_2", "Feuer_3", "Feuer_4" };
    static readonly string[] CRed      = { "Erde_1", "Feuer_1", "Feuer_2", "Feuer_3" };
    static readonly string[] CBlue     = { "Wasser_1", "Wasser_2", "Wasser_3", "Wasser_4" };
    static readonly string[] CGreen    = { "Gras_1", "Gras_2", "Gras_3", "Gras_4" };
    static readonly string[] CPurple   = { "Tod_2", "Tod_3", "Tod_4", "Tod_5" };
    static readonly string[] CCool     = { "Kuehlgrau_1", "Kuehlgrau_2", "Kuehlgrau_3", "Wind_2" };

    // ---- Ankerpunkte des letzten Teils (für camps.json): "name:x,y;…" relativ zum Fußpunkt (Bildschirm) ----
    public static string CLastAnchors = "";
    // Grundfläche des letzten Teils (Kollision): x0,y0,x1,y1 relativ zum Fußpunkt (Boden)
    public static string CLastFoot = "";

    static void CAnchor(VBuf b, string name, double gx, double gy, double h)
    {
        if (CLastAnchors.Length > 0) CLastAnchors += ";";
        CLastAnchors += name + ":" + Math.Round(gx).ToString() + "," + Math.Round(gy - h).ToString();
    }
    static void CFoot(double x0, double y0, double x1, double y1)
    {
        CLastFoot = Math.Round(x0) + "," + Math.Round(y0) + "," + Math.Round(x1) + "," + Math.Round(y1);
    }
    static void CReset() { CLastAnchors = ""; CLastFoot = ""; }

    // Licht von oben links, Vorderflächen mittel, Oberseiten hell
    static double CLight(double nx, double ny, double nz) { return -0.20 * nx + 0.24 * nz + 0.04 * ny; }

    // ================= Körper =================

    // Ellipsoid. rampAt(nx, ny, nz) darf je Stelle eine andere Rampe liefern (null = ramp).
    static void CBlob(VBuf b, double cx, double cy, double ch, double rx, double ry, double rz, string[] ramp, double s0,
                      Func<double, double, double, string[]> rampAt)
    {
        double rmax = Math.Max(rx, Math.Max(ry, rz));
        double dth = 0.42 / (rmax * b.S);
        for (double th = 0; th <= Math.PI + 1e-9; th += dth)
        {
            double st = Math.Sin(th), ct = Math.Cos(th);
            double dph = dth / Math.Max(0.06, st);
            for (double ph = 0; ph < 2 * Math.PI; ph += dph)
            {
                double ux = st * Math.Cos(ph), uy = st * Math.Sin(ph), uz = ct;
                double nx = ux / rx, ny = uy / ry, nz = uz / rz, nl = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                nx /= nl; ny /= nl; nz /= nl;
                if (ny + nz < -0.3) continue;   // Rückseite ist verdeckt
                string[] rp = rampAt != null ? rampAt(ux, uy, uz) : null; if (rp == null) rp = ramp;
                double s = s0 + CLight(nx, ny, nz) + (Hash((int)(ph * rmax), (int)(th * rmax), 17) - 0.5) * 0.04;
                b.P3(cx + rx * ux, cy + ry * uy, ch + rz * uz, Ramp(rp, Clamp01(s)));
            }
        }
    }

    // Röhre von P0 nach P1 (Beine, Hals, Schweif, Stangen)
    static void CTube(VBuf b, double x0, double y0, double h0, double x1, double y1, double h1, double r0, double r1, string[] ramp, double s0)
    {
        double dx = x1 - x0, dy = y1 - y0, dz = h1 - h0, len = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        if (len < 1e-6) return;
        dx /= len; dy /= len; dz /= len;
        double ax = 0, ay = 0, az = 1; if (Math.Abs(dz) > 0.9) { ax = 1; az = 0; }
        double ux = ay * dz - az * dy, uy = az * dx - ax * dz, uz = ax * dy - ay * dx, ul = Math.Sqrt(ux * ux + uy * uy + uz * uz);
        ux /= ul; uy /= ul; uz /= ul;
        double vx = dy * uz - dz * uy, vy = dz * ux - dx * uz, vz = dx * uy - dy * ux;
        for (double t = 0; t <= len + 1e-9; t += 0.4 / b.S)
        {
            double r = r0 + (r1 - r0) * t / len;
            if (r < 0.35) { b.P3(x0 + dx * t, y0 + dy * t, h0 + dz * t, Ramp(ramp, Clamp01(s0))); continue; }
            double da = 0.4 / (r * b.S);
            for (double a = 0; a < 2 * Math.PI; a += da)
            {
                double ca = Math.Cos(a), sa = Math.Sin(a);
                double nx = ca * ux + sa * vx, ny = ca * uy + sa * vy, nz = ca * uz + sa * vz;
                if (ny + nz < -0.3) continue;
                b.P3(x0 + dx * t + nx * r, y0 + dy * t + ny * r, h0 + dz * t + nz * r, Ramp(ramp, Clamp01(s0 + CLight(nx, ny, nz))));
            }
        }
    }
    // Röhre durch mehrere Punkte {x, y, h, r}
    static void CTubes(VBuf b, double[][] pts, string[] ramp, double s0)
    {
        for (int i = 0; i + 1 < pts.Length; i++)
            CTube(b, pts[i][0], pts[i][1], pts[i][2], pts[i + 1][0], pts[i + 1][1], pts[i + 1][2], pts[i][3], pts[i + 1][3], ramp, s0);
    }

    // Drehkörper (Töpfe, Gewand, Jurte). rampAt(winkel, h): 0 = rechts, π/2 = vorn.
    static void CLathe(VBuf b, double cx, double cy, double h0, double h1, Func<double, double> rad, string[] ramp, double s0,
                       Func<double, double, string[]> rampAt)
    {
        for (double h = h0; h <= h1 + 1e-9; h += 0.4 / b.S)
        {
            double r = rad(h); if (r <= 0.05) continue;
            double slope = rad(Math.Min(h1, h + 0.5)) - rad(Math.Max(h0, h - 0.5));
            double nl = Math.Sqrt(1 + slope * slope);
            double da = 0.4 / (r * b.S);
            for (double a = 0; a < 2 * Math.PI; a += da)
            {
                double nx = Math.Cos(a) / nl, ny = Math.Sin(a) / nl, nz = -slope / nl;
                if (ny + nz < -0.3) continue;
                string[] rp = rampAt != null ? rampAt(a, h) : null; if (rp == null) rp = ramp;
                double s = s0 + CLight(nx, ny, nz) + (Hash((int)(a * r), (int)h, 3) - 0.5) * 0.03;
                b.P3(cx + r * Math.Cos(a), cy + r * Math.Sin(a), h, Ramp(rp, Clamp01(s)));
            }
        }
    }

    static double[] PalLab(string name) { return pal[name]; }

    // ================= Tiere =================
    // pose: 0 Kopf oben · 1 Schweif links · 2 Schweif rechts · 3 Kopf halb unten · 4/5 grasen (kauen)
    public const int AnimalFrames = 6;
    // Tiere und Händler etwas größer gerechnet, damit sie neben den Spielfiguren (≈ 85 px) stimmig wirken
    const double AnimalScale = 1.2, TraderScale = 1.35;

    public static Sprite Animal(string kind, bool faceLeft, int pose, int seed)
    {
        CReset();
        VBuf b = new VBuf(230, 190, 115, 168);
        b.S = AnimalScale;
        double m = faceLeft ? -1 : 1;
        Random rnd = new Random(seed);

        // Maße je Tier (Blick nach rechts; m spiegelt die Geometrie, nicht das Licht)
        double rx = 34, ry = 12.5, rz = 15.5, bh = 52, legX = 24, neckR = 9, headR = 7.2, earL = 7, tailR = 4.2;
        double[] up = { 46, 88, 60, 70 }, mid = { 50, 60, 60, 40 }, down = { 48, 28, 54, 6 };   // Genick x,h · Maul x,h
        string[] coat = CHorse, mane = CMane, light = null;
        bool longEars = false, hump = false, antlers = false, packs = false, tuft = false, blanket = false;
        switch (kind)
        {
            case "donkey":
                rx = 25; ry = 10.5; rz = 12.5; bh = 40; legX = 17; neckR = 7.5; headR = 6.5; earL = 13; tailR = 2;
                up = new double[] { 34, 66, 46, 53 }; mid = new double[] { 38, 46, 46, 28 }; down = new double[] { 37, 22, 42, 5 };
                coat = CDonkey; mane = new[] { "Neutral_2", "Neutral_3" }; light = CPale; longEars = true; packs = true; tuft = true;
                break;
            case "mule":
                rx = 29; ry = 11; rz = 13.5; bh = 46; legX = 20; neckR = 8; headR = 6.5; earL = 11; tailR = 2.6;
                up = new double[] { 40, 76, 53, 62 }; mid = new double[] { 44, 52, 52, 33 }; down = new double[] { 42, 24, 48, 5 };
                coat = CMule; light = new[] { "Erde_3", "Erde_4", "Erde_5" }; longEars = true; packs = true; tuft = true;
                break;
            case "camel":
                rx = 33; ry = 12.5; rz = 15; bh = 74; legX = 22; neckR = 7.5; headR = 6; earL = 4; tailR = 2;
                up = new double[] { 56, 100, 70, 95 }; mid = new double[] { 60, 62, 68, 48 }; down = new double[] { 56, 26, 61, 6 };
                coat = CCamel; mane = new[] { "Erde_2", "Erde_3" }; hump = true; tuft = true; blanket = true;
                break;
            case "reindeer":
                rx = 29; ry = 11; rz = 14; bh = 48; legX = 20; neckR = 8; headR = 6; earL = 6; tailR = 3;
                up = new double[] { 42, 80, 55, 68 }; mid = new double[] { 46, 56, 55, 38 }; down = new double[] { 44, 26, 50, 5 };
                coat = CDeer; mane = CPale; light = CPale; antlers = true;
                break;
        }
        double[] hd = pose == 3 ? mid : pose >= 4 ? down : up;
        double chew = pose == 5 ? 1.2 : 0;
        int tail = pose == 1 ? -1 : pose == 2 ? 1 : 0;

        // Beine: hinten (fern) dunkler, vorn (nah) heller
        int sock = rnd.Next(5);
        foreach (int far in new[] { 1, 0 })
            foreach (double lx in new[] { -legX, legX })
            {
                double gy = far == 1 ? -ry * 0.45 : ry * 0.45;
                double s = far == 1 ? 0.30 : 0.45;
                bool front = lx > 0;
                double top = bh - rz * 0.55, knee = front ? top * 0.42 : top * 0.5;
                double kx = lx + (front ? 1.5 : -3.5);
                CTubes(b, new[]
                {
                    new[] { m * lx, gy, top, kind == "camel" ? 6.0 : 7.5 },
                    new[] { m * kx, gy, knee, kind == "camel" ? 3.6 : 4.0 },
                    new[] { m * (lx + (front ? 0.5 : -1)), gy, 4.0, kind == "camel" ? 2.6 : 3.0 },
                }, coat, s);
                bool white = sock == (far * 2 + (front ? 1 : 0)) && kind == "horse";
                CTube(b, m * (lx + (front ? 0.5 : -1)), gy, white ? 9 : 4, m * (lx + (front ? 1 : -0.5)), gy, 0.4, 3.0, 3.4, white ? CPale : CHoof, s + 0.1);
                if (kind == "camel") CBlob(b, m * kx, gy, knee, 3.6, 3.4, 3.6, coat, s, null);   // Kniepolster
            }

        // Schweif (hinter dem Rumpf ansetzend)
        {
            double tx = -rx + 2, th = bh + rz * 0.45;
            double[][] tp = kind == "horse" || kind == "reindeer"
                ? new[]
                {
                    new[] { m * tx, 0.0, th, tailR },
                    new[] { m * (tx - 8 + tail * 2), tail * 4.0, th - 12, tailR + 0.6 },
                    new[] { m * (tx - 9 + tail * 4), tail * 9.0, kind == "horse" ? 22.0 : th - 18, tailR - 0.6 },
                }
                : new[]
                {
                    new[] { m * tx, 0.0, th, tailR },
                    new[] { m * (tx - 3 + tail * 2), tail * 5.0, th - 18, tailR * 0.8 },
                };
            CTubes(b, tp, kind == "reindeer" ? CPale : mane, 0.35);
            if (tuft) { double[] e = tp[tp.Length - 1]; CBlob(b, e[0], e[1], e[2] - 2, 2.6, 2.6, 3.4, mane, 0.3, null); }
        }

        // Rumpf mit Brust und Hinterhand
        CBlob(b, m * rx * 0.55, 0, bh + 1, rx * 0.42, ry * 1.02, rz * 1.08, coat, 0.55,
            delegate(double ux, double uy, double uz) { return light != null && uz < -0.6 ? light : null; });
        CBlob(b, m * -rx * 0.55, 0, bh + 2, rx * 0.45, ry * 1.04, rz * 1.06, coat, 0.5,
            delegate(double ux, double uy, double uz) { return light != null && uz < -0.6 ? light : null; });
        CBlob(b, 0, 0, bh, rx, ry, rz, coat, 0.52, delegate(double ux, double uy, double uz)
        {
            if (light != null && uz < -0.55) return light;                              // heller Bauch
            if (blanket && Math.Abs(ux) < 0.24 && uz > 0.1 && kind != "camel")         // Satteldecke
                return Math.Abs(ux) > 0.19 || uz < 0.2 ? CGold : (kind == "reindeer" ? CRed : CBlue);
            return null;
        });
        if (hump)
            CBlob(b, m * -3, 0, bh + rz * 0.75, 16, 10.5, 14, coat, 0.55, delegate(double ux, double uy, double uz)
            {
                if (uz < 0.55) return uz < -0.3 ? CGold : (Math.Abs(ux * 16 + 40) % 8 < 2.5 ? CGold : CRed);   // Decke über dem Höcker
                return null;
            });

        // Packtaschen (Esel, Maultier): Korb auf der nahen Seite, Deckenrolle obenauf
        if (packs)
        {
            // Flächen-Helfer zeichnen in Pixeln: Maße hier selbst mit b.S umrechnen
            double S = b.S, pw = rx * 0.55, ph0 = (bh - 9) * S, ph1 = (bh + 8) * S;
            VFrontRect(b, -pw * 0.9 * S, pw * 0.7 * S, (ry + 3.5) * S, ph0, ph1, delegate(double u, double v)
            {
                double wu = (u + 40) / 4 - Math.Floor((u + 40) / 4), wv = v / 4 - Math.Floor(v / 4);
                bool weave = (wu < 0.5) ^ (wv < 0.5);
                if (v > ph1 - 2) return Ramp(CBurlap, 0.75);
                return Ramp(CBurlap, Clamp01(0.45 + (weave ? 0.1 : -0.06) - (u + pw * S) * 0.004));
            });
            VTop(b, -pw * 0.9 * S, pw * 0.7 * S, (ry - 1) * S, (ry + 3.5) * S, ph1, delegate(double u, double v) { return Ramp(CBurlap, 0.8); });
            CTube(b, -pw, -ry * 0.2, bh + rz + 3, pw * 0.6, -ry * 0.2, bh + rz + 3, 5, 5, kind == "mule" ? CRed : CGreen, 0.5);
            foreach (double sx in new[] { -pw * 0.4, pw * 0.2 })
                CTube(b, sx, -ry * 0.2 - 5.4, bh + rz + 1, sx, -ry * 0.2 + 5.4, bh + rz + 1, 0.9, 0.9, CMane, 0.3);   // Riemen
        }

        // Hals (über die Mitte gebogen) und Mähne
        double nbX = rx * 0.72, nbH = bh + rz * 0.35;
        double pollX = hd[0], pollH = hd[1], muzX = hd[2], muzH = hd[3] + chew;
        double mX = (nbX + pollX) * 0.5 + (kind == "camel" && pose < 3 ? 10 : 0), mH = (nbH + pollH) * 0.5 + (pose >= 3 ? 6 : (kind == "camel" ? -14 : 2));
        CTubes(b, new[]
        {
            new[] { m * nbX, 0.0, nbH, neckR + 1.5 },
            new[] { m * mX, 0.0, mH, neckR },
            new[] { m * pollX, 0.0, pollH, headR * 0.9 },
        }, coat, 0.5);
        if (kind != "camel")
        {
            string[] mr = kind == "reindeer" ? CPale : mane;
            if (kind == "reindeer")   // helle Halskrause unten
                CBlob(b, m * (nbX + 6), 2, nbH - 4, 8, 7, 9, CPale, 0.45, null);
            else
                CTubes(b, new[]
                {
                    new[] { m * (nbX - 4), -1.0, nbH + neckR + 1, 2.8 },
                    new[] { m * (mX - 2), -1.0, mH + neckR * 0.9, 3.2 },
                    new[] { m * (pollX - 1.5), -1.0, pollH + headR * 0.7, 2.4 },
                }, mr, 0.35);
        }

        // Kopf
        CBlob(b, m * pollX, 0, pollH, headR + 0.5, headR * 0.82, headR, coat, 0.55, null);
        CTube(b, m * pollX, 0, pollH, m * muzX, 0, muzH, headR * 0.92, headR * 0.62, coat, 0.55);
        CBlob(b, m * muzX, 0, muzH, headR * 0.7, headR * 0.6, headR * 0.65, light != null ? light : coat, light != null ? 0.35 : 0.4, null);
        // Ohren
        foreach (double ey in new[] { -2.5, 2.5 })
        {
            double ex = pollX - 2.5, eh = pollH + headR * 0.6;
            double tiltX = longEars ? -3 : -2;
            CTube(b, m * ex, ey, eh, m * (ex + tiltX), ey * 1.4, eh + earL, longEars ? 2.6 : 2.0, 0.6, coat, ey > 0 ? 0.5 : 0.35);
        }
        // Geweih (zwei Stangen mit Enden)
        if (antlers)
            foreach (double ay in new[] { -3.0, 3.0 })
            {
                double ax = pollX - 3, ah = pollH + headR;
                double s = ay > 0 ? 0.62 : 0.42;
                double[][] beam =
                {
                    new[] { m * ax, ay, ah, 1.9 },
                    new[] { m * (ax - 7), ay * 2.2, ah + 14, 1.6 },
                    new[] { m * (ax - 6), ay * 2.6, ah + 28, 1.3 },
                    new[] { m * (ax + 2), ay * 2.6, ah + 36, 0.9 },
                };
                CTubes(b, beam, CAntler, s);
                CTube(b, m * (ax - 6.5), ay * 2.3, ah + 16, m * (ax + 2), ay * 2.4, ah + 22, 1.1, 0.6, CAntler, s);
                CTube(b, m * (ax - 6), ay * 2.6, ah + 27, m * (ax + 1), ay * 2.8, ah + 31, 1.0, 0.5, CAntler, s);
                CTube(b, m * (ax - 1), ay * 1.3, ah + 4, m * (ax + 6), ay * 1.3, ah + 8, 1.0, 0.5, CAntler, s);   // Augspross
            }
        // Auge und Nüster (nahe Seite)
        {
            double t = 0.22, ex = pollX + (muzX - pollX) * t, eh = pollH + (muzH - pollH) * t + 1.5;
            b.P3(m * ex, headR * 0.82 + 0.8, eh, PalLab("Neutral_1"));
            b.P3(m * ex + m * 0.6, headR * 0.82 + 0.8, eh, PalLab("Neutral_1"));
            b.P3(m * (muzX + headR * 0.45), headR * 0.55 + 0.6, muzH + 0.5, PalLab("Neutral_2"));
        }

        CFoot((-rx - 4) * b.S, (-ry - 2) * b.S, (rx + 4) * b.S, (ry + 2) * b.S);
        return VFinish(b, 1, 2);
    }

    // ================= Händler =================
    // frame: 0/1 Stand (atmen) · 2/3 Winken
    public const int TraderFrames = 4;

    public static Sprite Trader(string outfit, int frame, int seed)
    {
        CReset();
        VBuf b = new VBuf(86, 126, 43, 114);
        b.S = TraderScale;
        Random rnd = new Random(seed);
        string[] coat, trim, hat; string hatKind; string[] sash = CRed;
        switch (outfit)
        {
            case "wueste": coat = CFelt; trim = CGold; hat = CPale; hatKind = "turban"; sash = CBlue; break;
            case "wald":   coat = CGreen; trim = CMule; hat = CGreen; hatKind = "hood"; sash = CMule; break;
            case "frost":  coat = CHide; trim = CPale; hat = CHide; hatKind = "fur"; sash = CRed; break;
            case "sumpf":  coat = new[] { "Stein_1", "Stein_2", "Stein_3", "Neutral_5" }; trim = CMule; hat = CBurlap; hatKind = "straw"; sash = CHerb; break;
            case "berg":   coat = CCool; trim = CIron; hat = CCool; hatKind = "hood"; sash = CRed; break;
            default:       coat = CMule; trim = CPale; hat = new[] { "Neutral_2", "Neutral_3", "Erde_1", "Neutral_4" }; hatKind = "brim"; sash = CRed; break;
        }
        double lift = frame == 1 ? 1 : 0;

        // Stiefelspitzen
        foreach (double fx in new[] { -4.0, 4.0 }) CBlob(b, fx, 7, 1.6, 3.2, 3.6, 2, CHoof, 0.4, null);
        // Gewand / Mantel (Saum dunkler, Knopfleiste vorn)
        CLathe(b, 0, 0, 0.5, 34, delegate(double h) { return 11.5 - h * 0.08; }, coat, 0.5, delegate(double a, double h)
        {
            if (h < 2.2) return new[] { coat[0], coat[1] };
            if (Math.Abs(a - Math.PI / 2) < 0.09) return trim;
            return null;
        });
        // Oberkörper, Gürtel/Schärpe
        CLathe(b, 0, 0, 34, 50 + lift, delegate(double h)
        {
            double t = (h - 34) / (16 + lift);
            return t < 0.7 ? 8.8 + t * 1.2 : 9.6 - (t - 0.7) * 9;
        }, coat, 0.55, delegate(double a, double h)
        {
            if (h < 37.5) return sash;
            if (Math.Abs(a - Math.PI / 2) < 0.08) return trim;
            return null;
        });
        if (hatKind == "fur")   // Pelzkragen
            CLathe(b, 0, 0, 45 + lift, 51 + lift, delegate(double h) { return 9.5 - Math.Abs(h - 48 - lift) * 0.4; }, CPale, 0.55, null);
        foreach (double sx in new[] { -1.0, 1.0 }) CBlob(b, sx * 8.6, 0, 46.5 + lift, 3.8, 3.8, 3.6, coat, 0.55, null);

        // Arme: links (Bild) hängt, rechts hängt oder winkt
        double sh = 46.5 + lift;
        CTubes(b, new[] { new[] { -9.5, 0.0, sh, 3.1 }, new[] { -11.5, 2.0, sh - 9, 2.8 }, new[] { -9.5, 5.0, sh - 16, 2.5 } }, coat, 0.42);
        CBlob(b, -9.3, 5.8, sh - 17.5, 2.4, 2.4, 2.4, CSkin, 0.5, null);
        if (frame >= 2)
        {
            double hx = frame == 2 ? 17 : 19.5, hh = frame == 2 ? sh + 20 : sh + 18;
            CTubes(b, new[] { new[] { 9.5, 0.0, sh, 3.1 }, new[] { 15.5, 2.0, sh + 7, 2.8 }, new[] { hx, 3.0, hh - 2, 2.5 } }, coat, 0.55);
            CBlob(b, hx + (frame == 2 ? 0 : 0.8), 3.2, hh, 2.5, 2.2, 2.8, CSkin, 0.6, null);
        }
        else
        {
            CTubes(b, new[] { new[] { 9.5, 0.0, sh, 3.1 }, new[] { 11.5, 2.0, sh - 9, 2.8 }, new[] { 9.5, 5.0, sh - 16, 2.5 } }, coat, 0.5);
            CBlob(b, 9.3, 5.8, sh - 17.5, 2.4, 2.4, 2.4, CSkin, 0.55, null);
        }

        // Kopf
        double hc = 57.5 + lift;
        CTube(b, 0, 0, 49 + lift, 0, 0, 53 + lift, 3, 3, CSkin, 0.4);
        CBlob(b, 0, 0, hc, 6, 5.6, 6.6, CSkin, 0.55, null);
        int beard = rnd.Next(3);
        if (beard > 0)
            CBlob(b, 0, 3.4, hc - 4.3, 4.2, 2.8, 3.6, beard == 1 ? new[] { "Neutral_4", "Neutral_5", "Neutral_6" } : CMule, 0.45, null);
        b.P3(-2.2, 5.9, hc + 0.6, PalLab("Neutral_1"));
        b.P3(2.2, 5.9, hc + 0.6, PalLab("Neutral_1"));

        // Kopfbedeckung
        switch (hatKind)
        {
            case "brim":
                VDisk(b, 0, 0, 12.5, hc + 4.5, hat, 0.45);
                CLathe(b, 0, 0, hc + 4.5, hc + 11, delegate(double h) { return 6.4 - (h - hc - 4.5) * 0.12; }, hat, 0.5, delegate(double a, double h)
                { return h < hc + 6.5 ? CRed : null; });
                VDisk(b, 0, 0, 5.6, hc + 11, hat, 0.62);
                break;
            case "straw":
                VDisk(b, 0, 0, 14, hc + 4, CBurlap, 0.6);
                CLathe(b, 0, 0, hc + 4, hc + 10, delegate(double h) { return 6.2 - (h - hc - 4) * 0.9; }, CBurlap, 0.6, null);
                break;
            case "turban":
                CBlob(b, 0, -0.6, hc + 4.2, 7.4, 6.6, 5.4, hat, 0.6, delegate(double ux, double uy, double uz)
                { return Math.Abs(uz - 0.25 + ux * 0.35) < 0.12 ? CBlue : null; });
                CBlob(b, 0, 5.8, hc + 5.3, 1.6, 1.0, 1.6, CGold, 0.7, null);
                break;
            default:   // Kapuze (hood) oder Pelzkapuze (fur): umschließt den Kopf, Gesicht bleibt frei
                CBlob(b, 0, -2.2, hc + 1.2, 7.6, 7.0, 8.2, hat, 0.5, null);
                if (hatKind == "fur")
                    for (double a = 0; a < 2 * Math.PI; a += 0.05)
                        for (double rr = 5.6; rr <= 7.4; rr += 0.35)
                            b.P3(Math.Cos(a) * rr, 4.6, hc + Math.Sin(a) * rr * 1.08, Ramp(CPale, Clamp01(0.65 - Math.Cos(a) * 0.15 + Hash((int)(a * 20), (int)rr, 9) * 0.15)));
                break;
        }
        CFoot(-11 * b.S, -8 * b.S, 11 * b.S, 8 * b.S);
        Sprite sp = VFinish(b, 1, 1);
        return sp;
    }

    // ================= Fährmann =================
    // Steht an der Reling der Fähre (Fußpunkt = Deck) und stakt sie mit einer langen Stange voran.
    // dir: Fahrtrichtung 0 Ost · 1 Süd · 2 West · 3 Nord. Die Stange taucht seitlich ins Wasser:
    // bei Ost/West südlich der Fähre (zur Kamera), bei Nord/Süd östlich.
    // frame: 0 Stand (Stange aufrecht) · 1 einstechen · 2 drücken · 3 durchdrücken · 4 Stange heben
    public const int FerrymanFrames = 5;

    public static Sprite Ferryman(int dir, int frame, int seed)
    {
        CReset();
        VBuf b = new VBuf(170, 210, 85, 150);
        b.S = TraderScale;
        double tx = dir == 0 ? 1 : dir == 2 ? -1 : 0, ty = dir == 1 ? 1 : dir == 3 ? -1 : 0;   // Fahrtrichtung
        double sx = ty != 0 ? 1 : 0, sy = ty != 0 ? 0 : 1;                                   // zur Stangenseite
        string[] cloak = { "Neutral_1", "Neutral_2", "Neutral_3", "Kuehlgrau_2" };
        string[] pole  = CMule;

        // Stangenspitze (u = längs der Fahrt, v = zur Seite, h) und Griffpunkt der Hände je Bild
        double[][] tipUVH  = { new[] { 2.0, 9, 0 }, new[] { 18.0, 30, -3 }, new[] { -4.0, 30, -3 }, new[] { -28.0, 30, -3 }, new[] { -12.0, 24, 12 } };
        double[][] gripUVH = { new[] { 2.0, 9, 44 }, new[] { 7.0, 9, 50 }, new[] { -1.0, 9, 44 }, new[] { -10.0, 9, 37 }, new[] { 0.0, 9, 52 } };
        double lean = frame == 3 ? -2.5 : frame == 1 ? 1.5 : 0;   // Oberkörper legt sich ins Staken
        Func<double[], double[]> W = delegate(double[] p)
        { return new[] { tx * p[0] + sx * p[1], ty * p[0] + sy * p[1], p[2] }; };
        double[] tip = W(tipUVH[frame]), grip = W(gripUVH[frame]);
        double lx = tx * lean, ly = ty * lean;

        // Kutte bis zum Boden, Strick als Gürtel
        foreach (double fx in new[] { -4.0, 4.0 }) CBlob(b, fx, 6, 1.6, 3.0, 3.4, 2, CHoof, 0.35, null);
        CLathe(b, lx * 0.3, ly * 0.3, 0.5, 34, delegate(double h) { return 11 - h * 0.07; }, cloak, 0.45, delegate(double a, double h)
        { return h < 2.2 ? new[] { cloak[0], cloak[1] } : null; });
        CLathe(b, lx, ly, 34, 50, delegate(double h)
        {
            double t = (h - 34) / 16;
            return t < 0.7 ? 8.6 + t * 1.2 : 9.4 - (t - 0.7) * 9;
        }, cloak, 0.5, delegate(double a, double h) { return h < 36.5 ? CBurlap : null; });
        foreach (double s in new[] { -1.0, 1.0 }) CBlob(b, lx + s * 8.4, ly, 46.5, 3.7, 3.7, 3.5, cloak, 0.5, null);

        // Stange: von der Spitze durch die Hände und ein gutes Stück darüber hinaus
        double dx = grip[0] - tip[0], dy = grip[1] - tip[1], dh = grip[2] - tip[2];
        double dl = Math.Sqrt(dx * dx + dy * dy + dh * dh); dx /= dl; dy /= dl; dh /= dl;
        double over = 44;
        CTube(b, tip[0], tip[1], Math.Max(tip[2], -2), grip[0] + dx * over, grip[1] + dy * over, grip[2] + dh * over, 1.3, 1.3, pole, 0.5);

        // Arme zu zwei Griffen an der Stange
        double[] g1 = { grip[0] - dx * 5, grip[1] - dy * 5, grip[2] - dh * 5 }, g2 = { grip[0] + dx * 6, grip[1] + dy * 6, grip[2] + dh * 6 };
        foreach (double s in new[] { -1.0, 1.0 })
        {
            double[] g = (s < 0) == (g1[0] < g2[0]) ? g1 : g2;
            double shx = lx + s * 9.2, shy = ly, sh = 46.5;
            double ex = (shx + g[0]) / 2 + s * 2.5, ey = (shy + g[1]) / 2 + 1.5, eh = Math.Min(sh, g[2]) - 4;
            CTubes(b, new[] { new[] { shx, shy, sh, 3.0 }, new[] { ex, ey, eh, 2.7 }, new[] { g[0], g[1], g[2], 2.4 } }, cloak, 0.48);
            CBlob(b, g[0], g[1] + 0.6, g[2], 2.3, 2.3, 2.3, CSkin, 0.5, null);
        }

        // Kopf unter einer tiefen Kapuze, nur Bart und Nase schauen heraus
        double hc = 57.5;
        CBlob(b, lx, ly, hc, 5.8, 5.4, 6.4, CSkin, 0.4, null);
        CBlob(b, lx, ly + 3.2, hc - 4.2, 4.0, 2.6, 3.4, new[] { "Neutral_4", "Neutral_5", "Neutral_6" }, 0.45, null);
        CBlob(b, lx, ly - 3.0, hc + 1.4, 7.6, 6.8, 8.4, cloak, 0.5, null);   // Kapuze sitzt hinten: Gesicht bleibt vorn frei
        CBlob(b, lx, ly + 5.6, hc - 0.4, 1.0, 0.8, 1.2, CSkin, 0.55, null);

        Sprite sp = VFinish(b, 1, 1);
        sp.ShadowMask = null;   // steht auf dem Deck über dem Wasser
        return sp;
    }

    // ================= Planenwagen =================
    public static Sprite Wagon(int seed)
    {
        CReset();
        VBuf b = new VBuf(300, 210, 150, 178);
        Random rnd = new Random(seed);
        // Räder hinten (zum Teil verdeckt)
        foreach (double wx in new[] { -48.0, 48.0 }) Wheel(b, wx, -25, 23, 0.32);
        // Wagenkasten
        VFrontRect(b, -70, 70, 20, 24, 50, delegate(double u, double v)
        {
            double band = (v - 24) / 6.5, fb = band - Math.Floor(band);
            if (v > 47) return Ramp(VBeam, 0.5);
            double s = 0.5 + (fb < 0.14 ? -0.18 : 0) + (Hash((int)Math.Floor(band), (int)((u + 80) / 34), seed) - 0.5) * 0.12;
            if (Math.Abs(u + 40) < 2 || Math.Abs(u - 40) < 2 || Math.Abs(u) < 2) s -= 0.12;     // Rungen
            return Ramp(VLog, Clamp01(s));
        });
        VTop(b, -70, 70, -20, 20, 24, delegate(double u, double v) { return Ramp(VLog, 0.35); });
        // Plane: Halbtonne über dem Kasten, Spriegel als dunklere Bögen, Enden zusammengezogen
        for (double x = -66; x <= 66; x += 0.5)
        {
            double ax = Math.Abs(x), f = ax > 56 ? 1 - Math.Pow((ax - 56) / 10.5, 2) * 0.45 : 1;
            double R = 22 * f, Hh = 38 * (0.75 + 0.25 * f);
            for (double a = 0; a <= Math.PI; a += 0.4 / 38)
            {
                double gy = R * Math.Cos(a), h = 49 + Hh * Math.Sin(a);
                double ny = Math.Cos(a) / R, nz = Math.Sin(a) / Hh, nl = Math.Sqrt(ny * ny + nz * nz);
                double s = 0.52 + CLight(ax > 56 ? -Math.Sign(x) * 0.4 : 0, ny / nl, nz / nl);
                double rib = ((x + 66) % 33.0);
                string[] ramp = VClothLight;
                if (rib < 2.2) s -= 0.16;                                                            // Spriegel
                s += (Fbm(x * 0.08, a * 6, seed, 2) - 0.5) * 0.14;                                    // Falten
                if (a < 0.12 && ((int)((x + 70) / 6)) % 3 == 0) { ramp = CMane; s = 0.5; }           // Schnürung
                b.P3(x, gy, h, Ramp(ramp, Clamp01(s)));
            }
        }
        // Räder vorn
        foreach (double wx in new[] { -48.0, 48.0 }) Wheel(b, wx, 24, 23, 0.55);
        // Deichsel am Boden, Laterne und Eimer an der Seite
        CTube(b, 70, 2, 26, 124, 3, 3, 2.6, 2.4, VLog, 0.5);
        CTube(b, 120, -9, 4, 122, 14, 4, 1.8, 1.8, VLog, 0.45);
        Lantern(b, 62, 18, 28);
        CAnchor(b, "glow", 62, 26, 34);
        CFoot(-72, -26, 72, 26);
        return VFinish(b, 1, 2);
    }

    // Speichenrad in der Ebene gy = const
    static void Wheel(VBuf b, double cx, double gy, double R, double s0)
    {
        double ch = R + 1;
        for (double dx = -R; dx <= R; dx += 0.5)
            for (double dz = -R; dz <= R; dz += 0.5)
            {
                double r = Math.Sqrt(dx * dx + dz * dz); if (r > R) continue;
                double a = Math.Atan2(dz, dx);
                double[] c = null;
                if (r > R - 2.5) c = Ramp(CIron, Clamp01(s0 + 0.1 - dx / R * 0.12 + dz / R * 0.1));
                else if (r > R - 6) c = Ramp(VLog, Clamp01(s0 + 0.05 - dx / R * 0.1 + dz / R * 0.12));
                else if (r < 4.5) c = Ramp(VLogDark, Clamp01(s0 + 0.1 - dx * 0.03));
                else
                {
                    double sp = (a + Math.PI) / (Math.PI * 2) * 10, fs = sp - Math.Floor(sp);
                    if (Math.Abs(fs - 0.5) * (Math.PI * 2 / 10) * r < 1.4) c = Ramp(VLog, Clamp01(s0 + 0.1));
                }
                if (c != null) b.P3(cx + dx, gy, ch + dz, c);
            }
    }

    // ================= Sonnensegel mit Teppich (Wüste) =================
    public static Sprite Canopy(int seed)
    {
        CReset();
        VBuf b = new VBuf(240, 200, 120, 160);
        Random rnd = new Random(seed);
        // Teppich
        VTop(b, -72, 72, -46, 30, 0.6, delegate(double u, double v)
        {
            double bx = Math.Min(u + 72, 72 - u), by = Math.Min(v + 46, 30 - v), bd = Math.Min(bx, by);
            if (bd < 2.5) return Ramp(CGold, 0.6);
            if (bd < 8) return Ramp(((int)((u + v + 200) / 4)) % 2 == 0 ? CBlue : CGold, 0.45);
            double cu = u / 18 - Math.Floor(u / 18) - 0.5, cv = (v + 8) / 18 - Math.Floor((v + 8) / 18) - 0.5;
            if (Math.Abs(cu) + Math.Abs(cv) < 0.22) return Ramp(CGold, 0.55);
            if (Math.Abs(Math.Abs(cu) + Math.Abs(cv) - 0.34) < 0.05) return Ramp(CBlue, 0.4);
            return Ramp(CRed, Clamp01(0.45 + (Fbm(u * 0.1, v * 0.1, seed, 2) - 0.5) * 0.1));
        });
        // Ware hinten: Krüge, Teppichrollen, Kissen
        foreach (double[] pot in new[] { new[] { -52.0, -34, 24 }, new[] { -36.0, -38, 18 }, new[] { 50.0, -36, 22 } })
        {
            double ph = pot[2];
            CLathe(b, pot[0], pot[1], 0.6, ph, delegate(double h)
            {
                double t = h / ph;
                return t < 0.8 ? 4 + Math.Sin(t / 0.8 * Math.PI) * 5.5 : 2.6 + (t - 0.8) * 6;
            }, CCamel, 0.5, delegate(double a, double h) { return Math.Abs(h - ph * 0.55) < 1.1 ? CBlue : null; });
        }
        CTube(b, 6, -36, 5, 38, -36, 5, 5, 5, CBlue, 0.5);
        CTube(b, 8, -26, 5, 36, -26, 5, 5, 5, CGold, 0.5);
        CTube(b, 10, -31, 14, 34, -31, 14, 4.5, 4.5, CRed, 0.55);
        CBlob(b, -12, -30, 6, 10, 8, 5.5, CPurple, 0.5, null);
        // Pfosten und Segel (gestreift), vorn mit Wimpelspitzen
        string[] cloth = rnd.Next(2) == 0 ? CRed : CBlue;
        foreach (double px in new[] { -76.0, 76.0 })
        {
            VCyl(b, px, -46, 2.6, 0, 97, VBeam, 0.45, false, null);
            VCyl(b, px, 34, 2.6, 0, 88, VBeam, 0.55, false, null);
        }
        VSlopeX(b, -84, 84, 40, 78, -54, 96, delegate(double u, double v)
        {
            bool stripe = (int)Math.Floor((u + 90) / 14) % 2 == 0;
            return Ramp(stripe ? cloth : VClothLight, Clamp01(0.6 + (Fbm(u * 0.08, v * 0.15, seed, 2) - 0.5) * 0.12 - v * 0.0015));
        });
        VFront(b, -84, 84, 40.5, 68, delegate(double x) { return 78; }, delegate(double u, double v)
        {
            double fu = (u + 90) / 14 - Math.Floor((u + 90) / 14);
            if (v < 69 + 7 * Math.Sin(fu * Math.PI)) return null;
            bool stripe = (int)Math.Floor((u + 90) / 14) % 2 == 0;
            return Ramp(stripe ? cloth : VClothLight, 0.42);
        });
        CAnchor(b, "flagL", -76, 34, 88);
        CAnchor(b, "flagR", 76, 34, 88);
        CFoot(-80, -50, 80, -20);
        return VFinish(b, 1, 2);
    }

    // ================= Zelt (Leinen oder Fell) =================
    public static Sprite Tent(bool hide, int seed)
    {
        CReset();
        VBuf b = new VBuf(180, 150, 90, 120);
        string[] ramp = hide ? CHide : VClothLight;
        double W = 42, H = 58, gyB = -40, gyF = 34;
        MatFn tex = delegate(double u, double v)
        {
            double s = 0.5 + (Fbm(u * 0.07, v * 0.1, seed, 2) - 0.5) * 0.14;
            if (hide)
            {
                double cu = (u + 60) / 22, cv = v / 18;
                double fu = cu - Math.Floor(cu), fv = cv - Math.Floor(cv);
                if (fu < 0.05 || fv < 0.06) return Ramp(CMane, 0.45);                       // Nähte zwischen Fellen
                s += (Hash((int)Math.Floor(cu), (int)Math.Floor(cv), seed) - 0.5) * 0.2;
            }
            else
            {
                double fu = (u + 60) / 19 - Math.Floor((u + 60) / 19);
                if (fu < 0.07) s -= 0.1;                                                     // Bahnen
            }
            return Ramp(ramp, Clamp01(s));
        };
        VSlopeY(b, -W, 0, 0, H, gyB, gyF, delegate(double gy, double v) { double[] c = tex(gy, v); return Shade(c, 0.35 - (v < 4 ? 0.5 : 0)); });
        VSlopeY(b, W, 0, 0, H, gyB, gyF, delegate(double gy, double v) { double[] c = tex(gy + 31, v); return Shade(c, -0.45 - (v < 4 ? 0.4 : 0)); });
        // Giebel vorn mit Eingang und zurückgeschlagenen Planen
        VFront(b, -W, W, gyF, 0, delegate(double x) { return H * (1 - Math.Abs(x) / W); }, delegate(double u, double v)
        {
            double open = 15 * (1 - v / 40);
            if (v < 40 && Math.Abs(u) < open) return Ramp(new[] { "Neutral_1", "Neutral_2", "Tiefbraun_1" }, Clamp01(0.3 + v * 0.008));
            if (v < 40 && Math.Abs(u) < open + 5) return Shade(tex(u + 13, v), 0.25);   // Planenwulst
            return tex(u, v);
        });
        // Firststange, Spannleinen, Heringe
        CTube(b, 0, gyB - 4, H + 1, 0, gyF + 5, H + 1, 1.8, 1.8, VBeam, 0.5);
        CTube(b, 0, gyF + 5, H, 0, gyF + 30, 0, 0.5, 0.5, CMane, 0.5);
        CTube(b, 0, gyF + 30, 4, 0, gyF + 31, -1, 1.3, 1.3, VBeam, 0.5);
        foreach (double sx in new[] { -1.0, 1.0 })
        {
            CTube(b, sx * W * 0.5, gyF - 2, H * 0.5, sx * (W + 14), gyF + 6, 0, 0.45, 0.45, CMane, 0.45);
            CTube(b, sx * (W + 14), gyF + 6, 4, sx * (W + 14), gyF + 6, -1, 1.2, 1.2, VBeam, 0.5);
        }
        CAnchor(b, "flag", 0, gyF + 5, H + 1);
        CFoot(-W, gyB, W, gyF);
        return VFinish(b, 1, 2);
    }

    // ================= Jurte (Kälte) =================
    public static Sprite Yurt(int seed)
    {
        CReset();
        VBuf b = new VBuf(180, 176, 90, 122);
        double R = 44, Hw = 36, Ht = 58;
        CLathe(b, 0, 0, 0, Hw, delegate(double h) { return R; }, CFelt, 0.5, delegate(double a, double h)
        {
            double da = Math.Abs(a - Math.PI / 2);
            if (da < 0.2 && h < 28) return h > 26 || da > 0.17 ? CGold : CRed;                // Tür
            if (Math.Abs(h - 8) < 1 || Math.Abs(h - 31) < 1) return CMane;                       // Gurte
            if (h > 17 && h < 25) return (((int)(a * R / 5)) % 2 == 0) == (h > 21) ? CRed : CBlue;   // Zierband
            if (h < 3) return CSnow;
            return null;
        });
        // Dach aus dunklerem Filz mit Spannseilen, Schnee nur in Flecken
        string[] roofFelt = { "Neutral_3", "Neutral_4", "Stein_3", "Neutral_5" };
        CLathe(b, 0, 0, Hw, Ht, delegate(double h) { return R + 3 - (h - Hw) * (R - 4) / (Ht - Hw); }, roofFelt, 0.5, delegate(double a, double h)
        {
            double rr = R + 3 - (h - Hw) * (R - 4) / (Ht - Hw);
            double snow = Fbm(Math.Cos(a) * rr * 0.09 + 5, Math.Sin(a) * rr * 0.09 + 5, seed, 3);
            if ((h - Hw) / (Ht - Hw) > 0.5 + (snow - 0.5) * 0.7) return CSnow;            // Schneekappe, Rand franst aus
            if (h < Hw + 2.5) return CMane;                                         // Saum
            double sp = a / (Math.PI * 2) * 16, fs = sp - Math.Floor(sp);
            if (fs < 1.3 / Math.Max(4, rr) * 16 / (Math.PI * 2)) return CMane;          // Spannseile
            return null;
        });
        CLathe(b, 0, 0, Ht - 1, Ht + 3, delegate(double h) { return 6; }, VLogDark, 0.5, null);
        VDisk(b, 0, 0, 4.5, Ht + 3, new[] { "Neutral_1", "Neutral_2" }, 0.3);
        CAnchor(b, "smoke", 0, 0, Ht + 3);
        CFoot(-R, -R, R, R);
        return VFinish(b, 1, 2);
    }

    // ================= Schlitten mit Fellen =================
    public static Sprite Sled(int seed)
    {
        CReset();
        VBuf b = new VBuf(160, 110, 80, 86);
        foreach (double gy in new[] { -15.0, 15.0 })
        {
            double s = gy > 0 ? 0.5 : 0.3;
            for (double x = -46; x <= 50; x += 0.4)
            {
                double h = x > 38 ? Math.Pow((x - 38) / 12, 2) * 12 : 0;
                for (double t = 0; t < 2.4; t += 0.4) b.P3(x, gy, h + t, Ramp(VLog, Clamp01(s + 0.1)));
            }
            foreach (double sx in new[] { -38.0, -10.0, 18.0 }) CTube(b, sx, gy, 2, sx, gy, 13, 1.4, 1.4, VLog, s);
        }
        VTop(b, -46, 38, -16, 16, 13, delegate(double u, double v)
        {
            double fb = (v + 40) / 6.4 - Math.Floor((v + 40) / 6.4);
            return Ramp(VLog, fb < 0.15 ? 0.45 : 0.68);
        });
        VFrontRect(b, -46, 38, 16, 9, 13, delegate(double u, double v) { return Ramp(VLog, 0.45); });
        // Ladung: Felle, Bündel, Truhe
        CBlob(b, -16, 0, 19, 22, 13, 7, CHide, 0.55, delegate(double ux, double uy, double uz) { return uz > 0.6 && ux > 0.2 ? CPale : null; });
        CBlob(b, 12, -2, 21, 14, 11, 8, CPale, 0.5, null);
        CBlob(b, -4, 4, 27, 11, 7, 5, new[] { "Neutral_3", "Neutral_4", "Stein_2", "Neutral_5" }, 0.55, null);
        VFrontRect(b, -42, -26, 10, 13, 30, delegate(double u, double v) { return Math.Abs(v - 21) < 1.2 ? Ramp(CIron, 0.5) : Ramp(VLogDark, 0.5); });
        VTop(b, -42, -26, -4, 10, 30, delegate(double u, double v) { return Ramp(VLogDark, 0.7); });
        CTube(b, -20, -12, 30, -20, 12, 30, 0.8, 0.8, CMane, 0.4);
        CTube(b, 6, -12, 29, 6, 12, 29, 0.8, 0.8, CMane, 0.4);
        CFoot(-48, -17, 50, 17);
        return VFinish(b, 1, 1);
    }

    // ================= Schilfdach mit Kräutern (Sumpf) =================
    public static Sprite LeanTo(int seed)
    {
        CReset();
        VBuf b = new VBuf(200, 160, 100, 128);
        VStyle reed = Style("schilf");
        // Körbe und Krüge darunter
        CLathe(b, -34, -12, 0, 16, delegate(double h) { return 9 + h * 0.12; }, CBurlap, 0.5, delegate(double a, double h)
        { return (((int)(a * 11)) + ((int)(h / 3))) % 2 == 0 ? new[] { "Erde_2", "Erde_3", "Erde_4" } : null; });
        CBlob(b, -34, -12, 15, 8, 8, 4, CHerb, 0.55, null);
        CLathe(b, 22, -20, 0, 20, delegate(double h) { double t = h / 20; return t < 0.8 ? 4 + Math.Sin(t / 0.8 * Math.PI) * 4.5 : 2.4; }, VStone, 0.5, null);
        CLathe(b, 36, -10, 0, 14, delegate(double h) { return 6.5 - Math.Abs(h - 7) * 0.2; }, CCamel, 0.5, null);
        // Pfosten (hinten höher: das Dach fällt nach vorn ab)
        foreach (double px in new[] { -62.0, 62.0 })
        {
            VCyl(b, px, 24, 2.8, 0, 62, VBeam, 0.5, false, null);
            VCyl(b, px, -30, 2.6, 0, 78, VBeam, 0.35, false, null);
        }
        // Dach
        VSlopeX(b, -70, 70, -34, 80, 30, 62, delegate(double u, double v) { return RoofTex(reed, u, v, 0.6, seed); });
        VFront(b, -72, 72, 30.5, 56, delegate(double x) { return 62; }, delegate(double u, double v)
        {
            double f = Hash((int)((u + 80) / 2), 1, seed);
            return v < 56 + f * 5 ? null : Ramp(VThatch, 0.35 + f * 0.1);
        });
        // Kräuterbündel und Fische an der Dachkante
        Random rnd = new Random(seed);
        for (int k = 0; k < 7; k++)
        {
            double x = -54 + k * 18 + rnd.Next(5);
            bool fish = k % 3 == 1;
            CTube(b, x, 31, 58, x, 31, fish ? 52 : 50, 0.45, 0.45, CMane, 0.4);
            if (fish) CBlob(b, x, 31.5, 44, 2.6, 1.4, 7, CCool, 0.6, null);
            else CTube(b, x, 31.5, 50, x, 31.5, 38, 1.2, 3.8, k % 2 == 0 ? CHerb : CGold, 0.5);
        }
        CFoot(-66, -32, 66, 26);
        return VFinish(b, 1, 2);
    }

    // ================= Kahn (Sumpf) =================
    public static Sprite Punt(int seed)
    {
        CReset();
        VBuf b = new VBuf(210, 110, 105, 70);
        double L = 66, Wd = 19;
        for (double y = -Wd - 1; y <= Wd + 1; y += 0.5)
            for (double x = -L - 2; x <= L + 2; x += 0.5)
            {
                double ax = Math.Abs(x), half = ax < L - 12 ? Wd : Wd * (1 - Math.Pow((ax - L + 12) / 12, 2) * 0.35);
                if (ax > L || Math.Abs(y) > half) continue;
                bool rim = Math.Abs(y) > half - 2.5 || ax > L - 2.5;
                double h = rim ? 10 + (ax > L - 14 ? (ax - L + 14) * 0.35 : 0) : 3;
                double bd = (y + 50) / 6.5, fb = bd - Math.Floor(bd);
                double[] col = rim ? Ramp(VLogDark, Clamp01(0.62 - y / Wd * 0.2)) : Ramp(VLogDark, Clamp01(0.45 + (fb < 0.15 ? -0.15 : 0)));
                b.P3(x, y, h, col);
            }
        VFront(b, -L, L, Wd + 0.5, 0, delegate(double x) { double ax = Math.Abs(x); return ax > L - 14 ? 10 + (ax - L + 14) * 0.35 : 10; },
            delegate(double u, double v) { return Ramp(VLogDark, Clamp01(0.4 + (v > 7 ? 0.08 : 0) + (Math.Floor(v / 3.5) % 2) * 0.04)); });
        // Ladung
        CLathe(b, -30, -4, 3, 19, delegate(double h) { double t = (h - 3) / 16; return t < 0.8 ? 3.6 + Math.Sin(t / 0.8 * Math.PI) * 4.4 : 2.2; }, CCamel, 0.5, null);
        CLathe(b, -16, 6, 3, 15, delegate(double h) { return 6.5; }, CBurlap, 0.5, delegate(double a, double h)
        { return (((int)(a * 9)) + ((int)(h / 3))) % 2 == 0 ? new[] { "Erde_2", "Erde_3", "Erde_4" } : null; });
        CBlob(b, 8, -2, 9, 11, 8, 6, CBurlap, 0.55, null);
        CBlob(b, 26, 5, 8, 9, 7, 5, CBurlap, 0.5, null);
        CTube(b, -56, -10, 12, 60, 8, 12, 1.4, 1.4, VLog, 0.6);      // Stakstange
        CFoot(-L, -Wd, L, Wd);
        return VFinish(b, 1, 1);
    }

    // ================= Feuerstelle, Flammen, Kessel, Feuerkorb =================
    public static Sprite FireBase(bool snow, int seed)
    {
        CReset();
        VBuf b = new VBuf(84, 60, 42, 42);
        Random rnd = new Random(seed);
        // Glut
        for (double y = -10; y <= 10; y += 0.5) for (double x = -11; x <= 11; x += 0.5)
        {
            double r = Math.Sqrt(x * x + y * y * 1.2); if (r > 11) continue;
            double e = Hash((int)(x * 2), (int)(y * 2), seed);
            b.P3(x, y, 0.8, e > 0.82 ? Ramp(CPotion, 0.9) : Ramp(new[] { "Neutral_1", "Neutral_2", "Neutral_3" }, 0.3 + e * 0.4));
        }
        // Scheite (Enden verkohlt)
        double[][] logs = { new[] { -13.0, -5, 2, 10, 5, 7 }, new[] { 12.0, -7, 2, -9, 6, 6 }, new[] { 1.0, -12, 2, 3, 10, 6.5 } };
        foreach (double[] l in logs)
        {
            CTube(b, l[0], l[1], l[2], (l[0] + l[3]) * 0.5, (l[1] + l[4]) * 0.5, (l[2] + l[5]) * 0.5, 2.6, 2.4, VLog, 0.55);
            CTube(b, (l[0] + l[3]) * 0.5, (l[1] + l[4]) * 0.5, (l[2] + l[5]) * 0.5, l[3], l[4], l[5], 2.4, 2.2, new[] { "Neutral_1", "Neutral_2", "Tiefbraun_1" }, 0.5);
        }
        // Steinring
        for (int k = 0; k < 10; k++)
        {
            double a = Math.PI * 2 * k / 10 + rnd.NextDouble() * 0.2;
            CBlob(b, Math.Cos(a) * 17, Math.Sin(a) * 14, 2.6, 4.8 + rnd.NextDouble(), 4.2, 3.6, VStone, 0.45 + rnd.NextDouble() * 0.1,
                snow ? (Func<double, double, double, string[]>)delegate(double ux, double uy, double uz) { return uz > 0.5 ? CSnow : null; } : null);
        }
        CFoot(-20, -16, 20, 16);
        return VFinish(b, 0, 1);
    }

    // Flammen (ohne Schatten). scale 1 = Lagerfeuer, 0.6 = klein (Kessel, Feuerkorb)
    public const int FlameFrames = 6;
    public static Sprite Flame(double scale, int frame, int seed)
    {
        CReset();
        int W = (int)(36 * scale) + 8, H = (int)(58 * scale) + 8;
        Sprite sp = new Sprite(W, H);
        int bx = W / 2, by = H - 4;
        string[] steps = { "Feuer_1", "Feuer_2", "Feuer_3", "Feuer_4", "Bernstein_4", "Bernstein_5" };
        double k = frame, N = FlameFrames, speed = 7 * scale;
        for (int py = 0; py < H; py++)
            for (int px = 0; px < W; px++)
            {
                double X = (px + 0.5 - bx) / (12 * scale), T = (by - py - 0.5) / (48 * scale);
                if (T < -0.06 || T > 1.1) continue;
                double w = Math.Max(0.05, 1 - T * 0.8);
                double n1 = Fbm(px * 0.17 / scale, (py + k * speed) * 0.13 / scale, seed, 3);
                double n2 = Fbm(px * 0.17 / scale, (py + (k - N) * speed) * 0.13 / scale, seed, 3);
                double n = n1 + (n2 - n1) * (k / N);
                double f = 1.05 - Math.Pow(Math.Abs(X) / w, 1.4) * 0.95 - T * 0.95 + (n - 0.5) * 1.25;
                if (T < 0.08) f = Math.Max(f, 0.9 - Math.Abs(X) * 0.9);
                if (f < 0.12) continue;
                int idx = f > 0.86 ? 5 : f > 0.7 ? 4 : f > 0.52 ? 3 : f > 0.36 ? 2 : f > 0.22 ? 1 : 0;
                sp.Lab[py * W + px] = pal[steps[idx]];
            }
        sp.BaseX = bx; sp.BaseY = by;
        return sp;
    }

    public static Sprite Cauldron(int seed)
    {
        CReset();
        VBuf b = new VBuf(84, 80, 42, 60);
        // Feuerholz und Glut unter dem Kessel
        CTube(b, -13, -4, 2, 12, 4, 3, 2.4, 2.2, VLog, 0.5);
        CTube(b, 12, -5, 2, -11, 5, 3, 2.4, 2.2, VLog, 0.45);
        // drei Steine tragen den Kessel
        foreach (double a in new[] { 0.4, 2.5, 4.6 })
            CBlob(b, Math.Cos(a) * 14, Math.Sin(a) * 11, 4, 6, 5, 5, VStone, 0.5, null);
        // bauchiger Kessel mit Sud und Henkel
        CLathe(b, 0, 0, 6, 27, delegate(double h)
        {
            double t = (h - 6) / 21;
            return 7 + Math.Sin(Math.Min(1, t * 1.25) * Math.PI * 0.82) * 9.5;
        }, CIron, 0.48, null);
        CLathe(b, 0, 0, 26, 29, delegate(double h) { return 14.5; }, CIron, 0.58, null);
        VDisk(b, 0, 0, 13, 28.5, CBrew, 0.6);
        CTubes(b, new[]
        {
            new[] { -14.5, 0.0, 28, 0.9 }, new[] { -11.0, 0.0, 37, 0.9 }, new[] { 0.0, 0.0, 41, 0.9 },
            new[] { 11.0, 0.0, 37, 0.9 }, new[] { 14.5, 0.0, 28, 0.9 },
        }, CIron, 0.5);
        CAnchor(b, "brew", 0, 0, 29);
        CFoot(-18, -14, 18, 14);
        return VFinish(b, 1, 1);
    }

    public static Sprite Brazier(int seed)
    {
        CReset();
        VBuf b = new VBuf(60, 80, 30, 66);
        foreach (double[] l in new[] { new[] { -11.0, -5 }, new[] { 11.0, -5 }, new[] { 0.0, 10 } })
            CTube(b, l[0], l[1], 0, l[0] * 0.4, l[1] * 0.4, 36, 1.5, 1.3, CIron, l[1] > 0 ? 0.55 : 0.4);
        CLathe(b, 0, 0, 34, 46, delegate(double h) { return 5 + (h - 34) * 0.62; }, CIron, 0.5, delegate(double a, double h)
        { return (((int)(a * 7)) % 2 == 0) && h > 37 && h < 44 ? new[] { "Neutral_1", "Neutral_2" } : null; });
        VDisk(b, 0, 0, 11.5, 45.5, new[] { "Feuer_1", "Feuer_2", "Feuer_3", "Bernstein_4" }, 0.5);
        CAnchor(b, "flame", 0, 0, 45);
        CFoot(-10, -8, 10, 8);
        return VFinish(b, 1, 1);
    }

    // ================= Fähnchen, Laterne am Haken =================
    public const int PennantFrames = 4;
    public static Sprite Pennant(int color, int frame)
    {
        CReset();
        VBuf b = new VBuf(44, 30, 3, 8);
        string[] cl = color == 0 ? CRed : color == 1 ? CBlue : CGold;
        double L = 32;
        for (double u = 0; u <= L; u += 0.4)
        {
            double ph = u * 0.24 - frame * Math.PI / 2;
            double dy = Math.Sin(ph) * u / L * 3.2, w = 6.5 * (1 - u / L) + 0.6;
            double s = 0.55 + Math.Cos(ph) * 0.12 * (u / L + 0.3);
            for (double v = -w; v <= w; v += 0.4)
                b.P3(u, 0, -(dy + v), Ramp(Math.Abs(v) > w - 1.4 && u < L - 3 ? CGold : cl, Clamp01(s - v * 0.01)));
        }
        Sprite sp = VFinish(b, 0, 0);
        sp.ShadowMask = null;
        return sp;
    }

    public const int LanternFrames = 5;
    public static Sprite HangLantern(int frame)
    {
        CReset();
        VBuf b = new VBuf(40, 44, 20, 4);
        double a = (frame - 2) * 0.11;
        double rx = Math.Sin(a), rh = -Math.Cos(a), px = Math.Cos(a), ph = Math.Sin(a);
        // Bügel/Seil
        for (double d = 0; d <= 8; d += 0.4) b.P3(rx * d, 0, rh * d, Ramp(CIron, 0.4));
        // Gehäuse: Dach, Glas mit Licht, Boden
        for (double d = 8; d <= 26; d += 0.4)
            for (double l = -6.5; l <= 6.5; l += 0.4)
            {
                double half = d < 12 ? (d - 8) * 1.6 + 0.5 : 6;
                if (Math.Abs(l) > half) continue;
                double[] c;
                if (d < 12) c = Ramp(CIron, Clamp01(0.55 - l * 0.03));
                else if (d > 23.5) c = Ramp(CIron, 0.35);
                else if (Math.Abs(l) > 4.8) c = Ramp(VBeam, 0.3);
                else c = Ramp(VGlow, Clamp01(0.95 - Math.Abs(l) * 0.05 - (d - 12) * 0.012));
                b.P3(rx * d + px * l, 0, rh * d + ph * l, c);
            }
        Sprite sp = VFinish(b, 0, 0);
        sp.ShadowMask = null;
        return sp;
    }

    public static Sprite LanternPost(int seed)
    {
        CReset();
        VBuf b = new VBuf(50, 120, 16, 108);
        VCyl(b, 0, 0, 3, 0, 88, VBeam, 0.5, false, null);
        CTube(b, 0, 0, 84, 18, 0, 84, 1.8, 1.8, VBeam, 0.5);
        CTube(b, 2, 0, 74, 10, 0, 84, 1.2, 1.2, VBeam, 0.45);
        CAnchor(b, "hook", 16, 1, 83);
        CFoot(-4, -4, 4, 4);
        return VFinish(b, 1, 1);
    }

    // ================= Rüstungsständer, Tisch, Säcke =================
    public static Sprite ArmorStand(int seed)
    {
        CReset();
        VBuf b = new VBuf(76, 116, 38, 100);
        CTube(b, -12, 0, 1.5, 12, 0, 1.5, 1.8, 1.8, VBeam, 0.45);
        CTube(b, 0, -10, 1.5, 0, 10, 1.5, 1.8, 1.8, VBeam, 0.5);
        VCyl(b, 0, 0, 2.2, 0, 72, VBeam, 0.5, false, null);
        CTube(b, -15, 0, 62, 15, 0, 62, 1.8, 1.8, VBeam, 0.5);
        // Brustpanzer mit Nieten
        CLathe(b, 0, 1, 34, 62, delegate(double h) { double t = (h - 34) / 28; return 9.5 + Math.Sin(t * Math.PI * 0.8) * 2.6; }, CSteel, 0.5, delegate(double a, double h)
        {
            if (Math.Abs(h - 36) < 1.2) return CGold;
            if (Math.Abs(a - Math.PI / 2) < 0.05 && h > 40) return CIron;
            return null;
        });
        foreach (double sx in new[] { -1.0, 1.0 }) CBlob(b, sx * 12, 1, 59, 6, 6.5, 4.5, CSteel, 0.55, null);
        // Helm mit Sehschlitz und Federbusch
        CBlob(b, 0, 1, 72, 7, 7, 7.5, CSteel, 0.55, delegate(double ux, double uy, double uz)
        { return uy > 0.6 && Math.Abs(uz - 0.05) < 0.1 ? new[] { "Neutral_1", "Neutral_2" } : null; });
        CTubes(b, new[] { new[] { 0.0, -1.0, 79, 2.2 }, new[] { -3.0, -3.0, 85, 2.6 }, new[] { -9.0, -5.0, 84, 1.2 } }, CRed, 0.55);
        // Schild an den Pfosten gelehnt
        for (double dx = -11; dx <= 11; dx += 0.5)
            for (double dz = -13; dz <= 13; dz += 0.5)
            {
                double r = Math.Sqrt(dx * dx / 121 + dz * dz / 169); if (r > 1) continue;
                double[] c = r > 0.86 ? Ramp(CIron, 0.55 - dx * 0.02) : Math.Abs(dx) < 2 || Math.Abs(dz) < 2 ? Ramp(CGold, 0.6) : Ramp(CBlue, 0.5 - dx * 0.015 + dz * 0.01);
                b.P3(dx + 9, 9 + dz * 0.15, 14 + dz, c);
            }
        CFoot(-12, -10, 12, 10);
        return VFinish(b, 1, 1);
    }

    public static Sprite Table(int cloth, int seed)
    {
        CReset();
        VBuf b = new VBuf(120, 90, 60, 64);
        Random rnd = new Random(seed);
        string[] cl = cloth == 0 ? CRed : cloth == 1 ? CBlue : cloth == 2 ? CGreen : cloth == 3 ? CPurple : CGold;
        // Böcke
        foreach (double sx in new[] { -34.0, 34.0 })
        {
            CTube(b, sx - 6, 9, 0, sx + 5, -9, 25, 1.6, 1.6, VBeam, 0.45);
            CTube(b, sx + 6, 9, 0, sx - 5, -9, 25, 1.6, 1.6, VBeam, 0.45);
        }
        VTop(b, -44, 44, -14, 14, 26, delegate(double u, double v) { return Ramp(VLog, 0.7 + (((int)((v + 30) / 7)) % 2) * 0.05); });
        // Decke mit Fransen
        VFront(b, -44, 44, 14.5, 10, delegate(double x) { return 26.5; }, delegate(double u, double v)
        {
            if (v < 13 && Hash((int)((u + 50) * 2), 2, 7) < 0.4) return null;
            if (v < 13) return Ramp(CGold, 0.5);
            if (Math.Abs(v - 16) < 1) return Ramp(CGold, 0.6);
            return Ramp(cl, Clamp01(0.5 + Math.Sin((u + 44) * 0.35) * 0.04));
        });
        VTop(b, -44, 44, 6, 14.5, 26.5, delegate(double u, double v) { return Ramp(cl, 0.75); });
        // Ware: Heiltränke, Helm, Stiefel, Schmuckkästchen
        double gx0 = -36;
        for (int k = 0; k < 3; k++)
        {
            double px = gx0 + k * 7, py = -4 + (k % 2) * 4;
            CLathe(b, px, py, 26.5, 37, delegate(double h) { return h < 33 ? 3.3 : h < 35 ? 1.3 : 1.7; }, CPotion, 0.55, delegate(double a, double h)
            { return h > 35 ? CMule : h > 33 ? CCool : null; });
        }
        CBlob(b, -2, -2, 32, 7, 7, 6.5, CSteel, 0.55, delegate(double ux, double uy, double uz)
        { return uz < -0.2 ? CIron : (uy > 0.55 && Math.Abs(uz - 0.1) < 0.12 ? new[] { "Neutral_1", "Neutral_2" } : null); });
        CBlob(b, 14, -6, 29, 3.5, 6, 3.4, CMule, 0.5, null);
        CBlob(b, 21, -5, 29, 3.5, 6, 3.4, CMule, 0.45, null);
        VFrontRect(b, 28, 40, 4, 26.5, 33, delegate(double u, double v) { return Ramp(CPurple, 0.45); });
        VTop(b, 28, 40, -4, 4, 33, delegate(double u, double v) { return Math.Abs(u - 34) < 1.5 && Math.Abs(v) < 1.5 ? Ramp(CGold, 0.9) : Ramp(CPurple, 0.65); });
        CFoot(-44, -14, 44, 14);
        return VFinish(b, 1, 1);
    }

    public static Sprite Sacks(int seed)
    {
        CReset();
        VBuf b = new VBuf(80, 70, 40, 54);
        CBlob(b, -10, -4, 10, 11, 9, 11, CBurlap, 0.5, null);
        CTube(b, -10, -4, 20, -10, -4, 25, 3, 2, CBurlap, 0.55);
        CBlob(b, 10, -2, 9, 10, 8, 9.5, CBurlap, 0.45, null);
        CTube(b, 10, -2, 17, 11, -2, 22, 2.6, 1.8, CBurlap, 0.5);
        CBlob(b, 0, 8, 6, 9, 6, 6, CBurlap, 0.55, delegate(double ux, double uy, double uz) { return uz > 0.6 ? CHerb : null; });
        CFoot(-20, -12, 20, 12);
        return VFinish(b, 1, 1);
    }
}
