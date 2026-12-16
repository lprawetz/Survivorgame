using System;
using System.Drawing;

// Untote der Heldengräber (Tools/EnemyArt/Export-UndeadEnemies.ps1). Jede Figur ist ein Animationsstreifen:
// alle Bilder nebeneinander, gleiche Größe, Füße am unteren Rand, Blick nach rechts.
//   Grabschlurfer, Gerippe: 4 Laufbilder (Kontakt – Mitte – Kontakt – Mitte, Beine wechseln)
//   Kryptalord: 0–1 Schweben, 2 Ausholen (Sense hoch über dem Kopf), 3 Sturmangriff (vorgebeugt, Sense vorn)
public static class UndeadCreatures
{
    static Mat M(params string[] n) { return Sculpt.M(n); }

    public static int Frames(string name) { return 4; }

    // ─── Grabschlurfer ── vorgebeugter Untoter in zerfetztem Leichenhemd, Arme nach vorn gestreckt ──
    public static Bitmap Grabschlurfer(int f)
    {
        var s = new Sculpt(64, 64);
        var skin  = M("Neutral_2", "Stein_1", "Stein_2", "Gras_2", "Stein_3"); skin.TexAmp = 0.14; skin.Seed = 301;
        var cloth = M("Neutral_2", "Neutral_3", "Neutral_4", "Neutral_5"); cloth.TexAmp = 0.12; cloth.Seed = 303;
        var hair  = M("Neutral_1", "Neutral_2");
        double ph = f * Math.PI / 2;                       // Laufphase
        double sw = Math.Sin(ph), bob = Math.Abs(Math.Cos(ph)) * 1.2;
        // Beine: wechseln vor/zurück, das hintere schleift
        s.Tube(29, 46 - bob, 2.6, 29 - 5 * sw, 61, 2.0, 2, skin);
        s.Tube(35, 46 - bob, 2.8, 35 + 5 * sw, 61, 2.1, 6, cloth);
        s.Tube(29 - 5 * sw, 61, 2.0, 25 - 5 * sw, 62, 1.2, 2, skin);
        s.Tube(35 + 5 * sw, 61, 2.1, 40 + 5 * sw, 62, 1.3, 6, skin);
        // Leichenhemd, unten zerfetzt
        s.Poly(4, cloth, 0, -0.1, 0.2, 1.4, 0.6, 24, 30 - bob, 40, 30 - bob, 43, 48 - bob, 40, 46, 37, 50 - bob, 33, 46, 29, 50 - bob, 25, 46, 22, 48 - bob);
        s.Ellipsoid(32, 36 - bob, 8, 10, 6, cloth);
        // ferner Arm
        s.Path(3, skin, 0, 0, 29, 31 - bob, 2.2, 38, 33 - bob + sw, 1.8, 45, 33 - bob + sw, 1.4);
        // Kopf hängt vorn
        s.Ellipsoid(39, 24 - bob, 6, 6, 10, skin);
        s.Ellipsoid(36, 20 - bob, 5, 3, 11, hair);
        // naher Arm, schwingt gegenläufig
        s.Path(14, skin, 0, 0, 35, 31 - bob, 2.4, 43, 34 - bob - sw, 2.0, 50, 33 - bob - sw, 1.5);
        s.Tube(50, 33 - bob - sw, 1.0, 53, 34 - bob - sw, 0.6, 15, skin);
        s.Shade(); s.Map();
        int ey = (int)Math.Round(23 - bob);
        s.Dot(42, ey, "Gefahr_4"); s.Dot(43, ey, "Gefahr_3");   // glimmende Augen
        s.Line(40, ey + 4, 44, ey + 4, "Neutral_1", true);
        s.Dot(30, (int)(40 - bob), "Neutral_1"); s.Dot(36, (int)(44 - bob), "Neutral_1");   // Risse im Hemd
        s.Outline();
        return s.ToBitmap();
    }

    // ─── Gerippe ── aufrechtes Skelett mit rostiger Klinge und Schildfetzen ──
    public static Bitmap Gerippe(int f)
    {
        var s = new Sculpt(64, 64);
        var bone = M("Neutral_3", "Neutral_4", "Neutral_5", "Neutral_6", "Neutral_7"); bone.Spec = 0.4;
        var rust = M("Tiefbraun_1", "Erde_1", "Erde_2", "Feuer_1"); rust.Spec = 0.2; rust.TexAmp = 0.15;
        var wood = M("Tiefbraun_1", "Erde_1", "Erde_2"); wood.TexAmp = 0.1;
        double ph = f * Math.PI / 2;
        double sw = Math.Sin(ph), bob = Math.Abs(Math.Cos(ph)) * 1.5;
        // Beine
        s.Tube(30, 44 - bob, 1.6, 30 - 5 * sw, 53, 1.4, 2, bone); s.Tube(30 - 5 * sw, 53, 1.4, 29 - 6 * sw, 61, 1.2, 2, bone);
        s.Tube(35, 44 - bob, 1.6, 35 + 5 * sw, 53, 1.4, 6, bone); s.Tube(35 + 5 * sw, 53, 1.4, 36 + 6 * sw, 61, 1.2, 6, bone);
        s.Ellipsoid(32.5, 43 - bob, 5, 2.6, 7, bone);                   // Becken
        s.Tube(32, 42 - bob, 1.4, 32, 27 - bob, 1.4, 6, bone);          // Wirbelsäule
        for (int k = 0; k < 4; k++)                                    // Rippen
            s.Ellipsoid(33, 29 + k * 3.2 - bob, 6 - k * 0.6, 1.2, 8, bone);
        // Schildfetzen am fernen Arm
        s.Path(3, bone, 0, 0, 28, 27 - bob, 1.3, 25, 34 - bob + sw, 1.2, 25, 40 - bob + sw, 1.0);
        s.Ellipsoid(23, 37 - bob + sw, 5, 7, 4, wood);
        // Schädel
        s.Ellipsoid(35, 19 - bob, 6, 5.5, 10, bone);
        s.Ellipsoid(38, 23 - bob, 3.4, 2.2, 11, bone);
        // naher Arm mit Klinge
        s.Path(14, bone, 0, 0, 36, 27 - bob, 1.4, 41, 32 - bob - sw, 1.3, 45, 30 - bob - sw, 1.1);
        s.Tube(45, 32 - bob - sw, 1.2, 55, 18 - bob - sw, 0.8, 16, rust);
        s.Tube(43, 31 - bob - sw, 0.8, 47, 33 - bob - sw, 0.8, 17, wood);
        s.Shade(); s.Map();
        int ey = (int)Math.Round(18 - bob);
        s.Dot(36, ey, "Neutral_1"); s.Dot(37, ey, "Gefahr_4"); s.Dot(39, ey, "Neutral_1"); s.Dot(40, ey, "Gefahr_3");
        s.Line(36, ey + 5, 40, ey + 5, "Neutral_2", true);
        s.Outline();
        return s.ToBitmap();
    }

    // ─── Kryptalord ── der Sensenmann: zerfetzte schwarze Kutte, Schädel mit roter Glut, riesige Sense ──
    public static Bitmap Kryptalord(int f)
    {
        var s = new Sculpt(80, 80);
        var robe  = M("Neutral_1", "Tod_1", "Neutral_2", "Tod_2", "Neutral_3"); robe.TexAmp = 0.06; robe.Seed = 321;
        var robeD = M("Neutral_1", "Neutral_2", "Tod_1");
        var bone  = M("Neutral_3", "Neutral_5", "Neutral_6", "Neutral_7"); bone.Spec = 0.45;
        var hollow = M("Neutral_1", "Tod_1");
        var shaft = M("Tiefbraun_1", "Neutral_2", "Erde_1", "Erde_2"); shaft.TexStretch = 4; shaft.TexAmp = 0.1;
        var blade = M("Neutral_2", "Neutral_4", "Kuehlgrau_2", "Neutral_6", "Neutral_7"); blade.Spec = 0.7;

        bool windup = f == 2, charge = f == 3;
        double lean = charge ? 7 : windup ? -3 : 0;        // Oberkörper nach vorn/hinten
        double fl = f == 1 ? 2 : 0;                         // Schweben: auf und ab
        double hem = f == 1 ? 1.5 : -1.5;                  // Saum weht

        // Sense hinter dem Körper beim Ausholen
        if (windup)
        {
            s.Path(2, shaft, 0, 0, 30, 46, 1.5, 24, 24, 1.5, 22, 4, 1.3);
            s.Poly(3, blade, 0.1, -0.3, -0.3, 0, 0, 22, 3, 34, 0, 48, 6, 58, 16, 44, 9, 30, 8, 23, 9);
        }
        // Kutte: weiter Kegel, schwebt über dem Boden, Saum zerfetzt
        double cx = 38 + lean * 0.4;
        s.Poly(4, robe, 0, -0.1, 0.25, 1.1, 0.8,
            cx - 8, 26 - fl, cx + 8, 26 - fl, cx + 15 + lean * 0.5, 56 - fl, cx + 18 + hem, 72 - fl,
            cx + 12, 68 - fl, cx + 8, 75 - fl, cx + 3, 69 - fl, cx - 2, 76 - fl, cx - 7, 69 - fl,
            cx - 12, 74 - fl, cx - 16 - hem, 68 - fl, cx - 14, 52 - fl);
        s.Group = s.NewGroup();
        s.Ellipsoid(cx, 42 - fl, 11, 15, 6, robe);
        s.Group = -1;
        // Kapuze
        double hx = 40 + lean, hy = 20 - fl + (charge ? 3 : 0);
        s.Ellipsoid(hx, hy, 10, 10, 10, robeD);
        s.Ellipsoid(hx + 3, hy + 1, 6.5, 7, 14, hollow);
        s.Ellipsoid(hx + 4, hy + 1, 4.5, 5, 16, bone);                // Schädel im Dunkel
        // Arme und Sense je nach Pose
        if (charge)
        {
            s.Path(18, robeD, 0, 0, hx - 2, 32 - fl, 3.4, hx + 10, 38 - fl, 2.8, hx + 18, 40 - fl, 2.2);
            s.Path(20, shaft, 0, 0, hx - 8, 54 - fl, 1.5, hx + 10, 40 - fl, 1.5, hx + 30, 26 - fl, 1.3);
            s.Poly(21, blade, 0.1, 0.3, -0.3, 0, 0, hx + 29, 25 - fl, hx + 36, 32 - fl, hx + 38, 44 - fl, hx + 34, 56 - fl, hx + 33, 44 - fl, hx + 30, 34 - fl);
            s.Tube(hx + 17, 40 - fl, 1.2, hx + 20, 42 - fl, 0.9, 22, bone);
        }
        else if (windup)
        {
            s.Path(18, robeD, 0, 0, hx - 4, 30 - fl, 3.4, hx - 6, 22 - fl, 2.8, hx - 8, 16 - fl, 2.2);
            s.Tube(hx - 8, 15, 1.2, hx - 8, 12, 0.9, 20, bone);
        }
        else
        {
            // Ruhe: Sense aufrecht vor dem Körper
            s.Path(16, shaft, 0, 0, 56, 74 - fl, 1.5, 55, 40 - fl, 1.5, 54, 10 - fl, 1.3);
            s.Poly(17, blade, 0.1, -0.3, -0.3, 0, 0, 54, 9 - fl, 44, 4 - fl, 30, 6 - fl, 22, 14 - fl, 34, 10 - fl, 46, 11 - fl, 53, 14 - fl);
            s.Path(18, robeD, 0, 0, hx + 2, 32 - fl, 3.4, hx + 10, 38 - fl, 2.8, 54, 38 - fl, 2.2);
            s.Tube(53, 37 - fl, 1.2, 57, 37 - fl, 0.9, 20, bone);
            s.Tube(53, 40 - fl, 1.2, 57, 40 - fl, 0.9, 20, bone);
        }
        s.Shade();
        s.Bleed(hx + 4, hy, 10, 0.2);
        s.Map();
        int ex = (int)Math.Round(hx + 3), ey = (int)Math.Round(hy);
        s.Dot(ex, ey, "Gefahr_4"); s.Dot(ex + 1, ey, "Gefahr_5"); s.Dot(ex + 4, ey, "Gefahr_4"); s.Dot(ex + 5, ey, "Gefahr_5");
        s.Dot(ex, ey + 1, "Gefahr_2"); s.Dot(ex + 4, ey + 1, "Gefahr_2");
        s.Line(ex, ey + 4, ex + 5, ey + 4, "Neutral_3", true);
        if (charge)                                                    // Fahrtstreifen hinter der Kutte
            for (int k = 0; k < 4; k++) s.Line(4 + k * 3, 34 + k * 9, 14 + k * 3, 34 + k * 9, "Tod_2", false);
        s.Outline();
        return s.ToBitmap();
    }
}
