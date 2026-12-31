using System;
using System.Collections.Generic;

// Übergänge der Wege: ausgebaute Brücke über Flüsse, behelfsmäßige Steinbrücke und Trittsteine über Lava.
// Brückenstücke sind 64 px lang und liegen flach unter den Figuren; der Fußpunkt ist die Mitte der Lauffläche
// (nicht des Bodens darunter), damit Füße genau auf den Steinen stehen. Projektion und Licht wie VillageGen.
public static partial class SceneGen
{
    const double CrossH = 12;   // Höhe der Lauffläche über dem Wasser

    // Quaderverband: a entlang, c quer
    static double Blocks(double a, double c, double la, double lc, int seed)
    {
        double row = Math.Floor(c / lc), off = ((int)row & 1) * la * 0.5, col = Math.Floor((a + off) / la);
        double fa = (a + off) / la - col, fc = c / lc - row;
        double s = (Hash((int)col, (int)row, seed) - 0.5) * 0.26 + (Fbm(a * 0.16, c * 0.16, seed + 3, 2) - 0.5) * 0.16;
        if (fa * la < 1.2 || fc * lc < 1.2) s -= 0.30; else if (fa * la < 2.4 || fc * lc < 2.4) s += 0.10;
        return s;
    }

    // Brückenstück über einen Fluss: Pflaster, gemauerte Brüstung auf beiden Seiten, darunter ein Bogen.
    public static Sprite BridgePiece(bool vertical, int seed)
    {
        VBuf b = new VBuf(130, 154, 65, 70);
        const double half = 40, wall = 50, top = 22;
        double hx = vertical ? wall : 32, hy = vertical ? 32 : wall;
        VTop(b, -hx, hx, -hy, hy, 0, delegate(double u, double v)
        {
            double a = vertical ? v : u, c = vertical ? u : v;
            if (Math.Abs(c) > half) return null;
            double shade = c < -half + 6 ? -0.16 : 0;                            // Schatten der Brüstung
            return RampP(VStone, Clamp01(0.62 + shade + Blocks(a + 64, c + 64, 16, 11, seed)));
        });
        for (int side = -1; side <= 1; side += 2)
        {
            double c0 = side < 0 ? -wall : half, c1 = side < 0 ? -half : wall;
            MatFn cap = delegate(double u, double v)
            {
                double a = vertical ? v : u, c = vertical ? u : v;
                double joint = Math.Abs((a + 64) % 21.333); 
                return RampP(VStone, joint < 1.2 ? 0.30 : Clamp01(0.88 - (c > (c0 + c1) / 2 ? 0.14 : 0) + (Hash((int)((a + 64) / 21.333), side, seed) - 0.5) * 0.16));
            };
            MatFn face = delegate(double u, double v) { return RampP(VStone, Clamp01(0.40 + Blocks(u + 64, v + 64, 14, 8, seed + 5))); };
            if (vertical) { VTop(b, c0, c1, -32, 32, top - CrossH, cap); VFrontRect(b, c0, c1, 32, 0, top - CrossH, face); }
            else { VTop(b, -32, 32, c0, c1, top - CrossH, cap); VFrontRect(b, -32, 32, c1, side < 0 ? 0 : -CrossH - 14, top - CrossH, delegate(double u, double v)
            {
                double arch = -CrossH - 14 + 20 * Math.Sqrt(Math.Max(0, 1 - u * u / (23.0 * 23.0)));
                if (v < arch && Math.Abs(u) < 23) return v < arch - 9 ? null : RampP(VStone, 0.02);   // Bogenöffnung, unten sieht man das Wasser
                if (v < arch + 4 && Math.Abs(u) < 27) return RampP(VStone, Math.Abs(Math.Atan2(v + 26, u) * 9 % 1) < 0.16 ? 0.25 : 0.70);   // Keilsteine
                return face(u, v);
            }); }
        }
        return Flat(b);
    }

    // Pfeiler am Brückenkopf, steht zwischen den Figuren
    public static Sprite BridgePost(int seed)
    {
        VBuf b = new VBuf(50, 80, 25, 62);
        VFrontRect(b, -10, 10, 9, 0, 30, delegate(double u, double v) { return RampP(VStone, Clamp01(0.46 - u * 0.012 + Blocks(u + 64, v + 60, 12, 8, seed))); });
        VTop(b, -10, 10, -9, 9, 30, delegate(double u, double v) { return RampP(VStone, 0.6); });
        VFrontRect(b, -13, 13, 11, 30, 36, delegate(double u, double v) { return RampP(VStone, Clamp01(0.55 - u * 0.012)); });
        VTop(b, -13, 13, -11, 11, 36, delegate(double u, double v) { return RampP(VStone, Clamp01(0.86 - (u + v) * 0.008)); });
        return VFinish(b, 1, 1);
    }

    // Fels aus einer Form: Oberseite auf Höhe 0, darunter dunkle Flanke mit Glut am Fuß
    delegate double ShapeFn(double x, double y);   // < 1 innen
    static void Slab(VBuf b, ShapeFn shape, double depth, double light, int seed)
    {
        for (double y = -48; y <= 48; y += 0.5)
            for (double x = -48; x <= 48; x += 0.5)
            {
                double r = shape(x, y); if (r > 1) continue;
                if (shape(x, y + 1) > 1)
                    for (double h = -depth; h < 0; h += 0.5)
                        b.P3(x, y, h, h < -depth + 2 ? Ramp(PEmber, 0.62) : h < -depth + 3.5 ? Ramp(PEmber, 0.3) : RampP(FBasalt, Clamp01(0.10 + (h + depth) * 0.018)));
                double s = light + (Fbm(x * 0.11 + 9, y * 0.11, seed, 3) - 0.5) * 0.42 - (x + y) * 0.0022;
                double crack = Math.Abs(Fbm(x * 0.055 + 31, y * 0.055, seed + 9, 3) - 0.5);
                if (crack < 0.014) s -= 0.30;
                if (r > 0.90) s += (x + y < 0 ? 0.14 : -0.10);
                b.P3(x, y, 0, RampP(FBasalt, Clamp01(s)));
            }
    }

    // Stück der behelfsmäßigen Steinbrücke: zwei grob verlegte Platten, keine Brüstung, ungleiche Ränder
    public static Sprite RoughPiece(bool vertical, int seed)
    {
        VBuf b = new VBuf(110, 120, 55, 55);
        for (int k = 0; k < 2; k++)
        {
            double mid = -16 + 32 * k, wide = 41 + 6 * Hash(k, 1, seed), shift = 7 * (Hash(k, 2, seed) - 0.5), tilt = 0.10 * (Hash(k, 3, seed) - 0.5);
            int sd = seed * 7 + k;
            Slab(b, delegate(double x, double y)
            {
                double a = (vertical ? y : x) - mid, c = (vertical ? x : y) - shift;
                a += c * tilt;
                double n = (Fbm(x * 0.09 + 50, y * 0.09 + 50, sd, 2) - 0.5) * 0.16;
                return Math.Max(Math.Abs(a) / 15.2, Math.Abs(c) / wide) + n + 0.02 + 0.35 * Math.Max(0, Math.Abs(a) / 15.2 + Math.Abs(c) / wide - 1.75);
            }, 13, 0.60 + 0.14 * (Hash(k, 4, seed) - 0.5), sd);
        }
        return Flat(b);
    }

    // Trittstein: einzelner flacher Fels
    public static Sprite SteppingStone(int seed)
    {
        VBuf b = new VBuf(90, 90, 45, 42);
        Slab(b, delegate(double x, double y)
        {
            double th = Math.Atan2(y, x), r = Math.Sqrt(x * x + y * y);
            double edge = 27 + 3.2 * Math.Sin(2 * th + seed) + 2.2 * Math.Sin(3 * th + seed * 2.3) + 1.2 * Math.Sin(5 * th + seed * 1.7);
            return r / edge;
        }, 9, 0.66, seed);
        return Flat(b);
    }

    static Sprite Flat(VBuf b) { Sprite sp = VFinish(b, 0, 0); sp.ShadowMask = null; return sp; }
}
