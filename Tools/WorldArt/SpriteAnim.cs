using System;
using System.Drawing;
using System.Drawing.Imaging;

// Erzeugt aus einem einzelnen Figuren-Sprite ein Spritesheet mit einfachen Animationen.
// Es werden nur Pixel verschoben (keine neuen Farben, kein Dithering) – die Palette bleibt exakt.
//
//   Stand   (4 Bilder): Oberkörper hebt sich beim Einatmen um 1 px (Hüftzeile wird gedehnt).
//   Laufen  (6 Bilder): Wippen, leichte Vorlage, abwechselnd linkes/rechtes Bein angehoben.
//   Treffer (2 Bilder): Rückstoß nach hinten und leicht gestaucht.
//
// Stil „Schweben“ (Figuren ohne Beine, z. B. Morvaine): Stand und Laufen heben/senken die ganze Figur,
// beim Laufen weht der Saum nach hinten (unterer Teil wird nach unten zunehmend verschoben).
//
// Reihenfolge im Sheet: Stand 0–3, Laufen 4–9, Treffer 10–11 (alle gleich groß wie das Original).
public static class SpriteAnim
{
    public const int IdleFrames = 4, WalkFrames = 6, HitFrames = 2;
    public const int FrameCount = IdleFrames + WalkFrames + HitFrames;

    struct Frame
    {
        public int BreathUp;   // Oberkörper (über der Hüfte) nach oben
        public int Bob;        // ganze Figur nach oben (negativ = hoch)
        public int Lean;       // Oberkörper in Blickrichtung (x)
        public int LiftL, LiftR; // Beine anheben
        public int ShiftX;     // ganze Figur (Rückstoß)
        public int Squash;     // Zeilen, die oben weggestaucht werden
        public int Sway;       // Saum: unterste Zeile so viele px nach hinten, darüber linear weniger
        public Frame(int breath = 0, int bob = 0, int lean = 0, int liftL = 0, int liftR = 0, int shiftX = 0, int squash = 0, int sway = 0)
        { BreathUp = breath; Bob = bob; Lean = lean; LiftL = liftL; LiftR = liftR; ShiftX = shiftX; Squash = squash; Sway = sway; }
    }

    static readonly Frame[] Frames =
    {
        // Stand
        new Frame(), new Frame(breath: 1), new Frame(breath: 1), new Frame(),
        // Laufen (Kontakt – links hoch – links runter – Kontakt – rechts hoch – rechts runter)
        new Frame(lean: 1), new Frame(bob: -1, lean: 1, liftL: 2), new Frame(bob: -1, lean: 1, liftL: 1),
        new Frame(lean: 1), new Frame(bob: -1, lean: 1, liftR: 2), new Frame(bob: -1, lean: 1, liftR: 1),
        // Treffer
        new Frame(shiftX: -2, squash: 2), new Frame(shiftX: -1, squash: 1),
    };

    static readonly Frame[] HoverFrames =
    {
        // Stand: langsames Auf und Ab, Saum schwingt leicht nach
        new Frame(), new Frame(bob: -1), new Frame(bob: -2, sway: 1), new Frame(bob: -1, sway: 1),
        // Laufen: Gleiten mit Vorlage, Saum weht nach hinten und flattert
        new Frame(bob: -1, lean: 1, sway: 2), new Frame(bob: -2, lean: 1, sway: 3), new Frame(bob: -2, lean: 1, sway: 4),
        new Frame(bob: -1, lean: 1, sway: 3), new Frame(bob: 0, lean: 1, sway: 2), new Frame(bob: 0, lean: 1, sway: 3),
        // Treffer
        new Frame(shiftX: -2, squash: 2), new Frame(shiftX: -1, squash: 1),
    };

    public static Bitmap Build(Bitmap src, out string info) { return Build(src, out info, false); }

    public static Bitmap Build(Bitmap src, out string info, bool hover)
    {
        Frame[] frames = hover ? HoverFrames : Frames;
        int W = src.Width, H = src.Height;
        Color[,] px = new Color[W, H];
        int top = H, bottom = -1, left = W, right = -1;
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                Color c = src.GetPixel(x, y); px[x, y] = c;
                if (c.A < 128) continue;
                top = Math.Min(top, y); bottom = Math.Max(bottom, y); left = Math.Min(left, x); right = Math.Max(right, x);
            }
        int h = bottom - top + 1;
        int hip = top + (int)(h * 0.52);      // über dieser Zeile „atmet“ der Oberkörper
        // Beine: ab der Zeile, unter der nichts mehr breiter ist als die Füße (Hände/Fäuste hängen oft tief)
        int footL = W, footR = -1;
        for (int y = bottom - 3; y <= bottom; y++) for (int x = 0; x < W; x++) if (px[x, y].A >= 128) { footL = Math.Min(footL, x); footR = Math.Max(footR, x); }
        int legTop = bottom - (int)(h * 0.08);
        for (int y = bottom - 4; y >= bottom - (int)(h * 0.3); y--)
        {
            int l = W, r = -1;
            for (int x = 0; x < W; x++) if (px[x, y].A >= 128) { l = Math.Min(l, x); r = Math.Max(r, x); }
            if (r - l > footR - footL + 6) { legTop = y + 1; break; }
            legTop = y;
        }
        // Mitte zwischen den Beinen: Schwerpunkt der Beinpixel
        long sx = 0, n = 0;
        for (int y = legTop; y <= bottom; y++) for (int x = 0; x < W; x++) if (px[x, y].A >= 128) { sx += x; n++; }
        int mid = n > 0 ? (int)(sx / n) : W / 2;
        int skirtTop = top + (int)(h * 0.55);   // ab hier weht der Saum (Schweben)
        info = string.Format("Figur y {0}–{1}, Hüfte {2}, Beine ab {3}, Mitte x {4}", top, bottom, hip, legTop, mid);

        Bitmap sheet = new Bitmap(W * FrameCount, H, PixelFormat.Format32bppArgb);
        for (int f = 0; f < FrameCount; f++)
        {
            Frame fr = frames[f];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    // Rückwärts: Welches Quellpixel landet auf (x, y)?
                    int ox = x - fr.ShiftX, oy = y - fr.Bob; // ganze Figur
                    // Stauchen: oberhalb der Hüfte Zeilen überspringen (von unten her gedacht)
                    if (fr.Squash > 0 && oy < hip)
                    {
                        int span = hip - top;
                        int d = hip - oy;
                        oy = hip - (int)Math.Round(d * (span + fr.Squash) / (double)span);
                    }
                    // Atmen: Oberkörper eine Zeile höher, Hüftzeile doppelt
                    if (fr.BreathUp > 0 && oy < hip) oy = Math.Min(hip, oy + fr.BreathUp);
                    // Vorlage: Oberkörper in Blickrichtung (nach rechts; im Spiel gespiegelt)
                    if (fr.Lean != 0 && oy < hip - (hip - top) / 3) ox -= fr.Lean;
                    // Saum nach hinten (Blickrichtung rechts → nach links), nach unten zunehmend
                    if (fr.Sway != 0 && oy > skirtTop)
                        ox += (int)Math.Round(fr.Sway * (oy - skirtTop) / (double)(bottom - skirtTop));
                    // Beine anheben: Pixel der Beinhälfte kommen von weiter unten
                    if (oy >= legTop - 2)
                    {
                        int lift = ox < mid ? fr.LiftL : fr.LiftR;
                        if (lift > 0)
                        {
                            int sy = oy + lift;
                            if (sy > bottom) { sheet.SetPixel(f * W + x, y, Color.Transparent); continue; }
                            if (oy < legTop) { // Übergang: Oberschenkel überdeckt den Saum nur, wo Bein ist
                                Color leg = Get(px, ox, sy, W, H);
                                if (leg.A >= 128) { sheet.SetPixel(f * W + x, y, leg); continue; }
                            }
                            else oy = sy;
                        }
                    }
                    sheet.SetPixel(f * W + x, y, Get(px, ox, oy, W, H));
                }
        }
        return sheet;
    }

    static Color Get(Color[,] px, int x, int y, int W, int H)
    {
        if (x < 0 || y < 0 || x >= W || y >= H) return Color.Transparent;
        Color c = px[x, y];
        return c.A < 128 ? Color.Transparent : c;
    }

    /// <summary>Vorschau: alle Bilder vergrößert nebeneinander, darunter beschriftet nicht nötig.</summary>
    public static Bitmap Preview(Bitmap sheet, int frameW, int scale)
    {
        Bitmap z = new Bitmap(sheet.Width * scale, sheet.Height * scale, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(z))
        {
            g.Clear(Color.FromArgb(255, 0x42, 0x81, 0x16)); // Gras_3 als Hintergrund
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
            g.DrawImage(sheet, new Rectangle(0, 0, z.Width, z.Height));
            using (Pen p = new Pen(Color.FromArgb(120, 0x1B, 0x05, 0x1C)))
                for (int i = 1; i < sheet.Width / frameW; i++) g.DrawLine(p, i * frameW * scale, 0, i * frameW * scale, z.Height);
        }
        return z;
    }
}
