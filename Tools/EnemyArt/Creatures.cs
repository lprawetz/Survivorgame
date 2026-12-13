using System;
using System.Drawing;

// Vorläufige Gegner-Sprites (Synergie-Gegner). Alle schauen nach rechts (das Spiel spiegelt sie).
// Koordinaten in Sprite-Pixeln, Füße am unteren Rand.
public static class Creatures
{
    static Mat M(params string[] n) { return Sculpt.M(n); }

    // ─── Moosmutter (Heilerin) ──────────────────────────────────────────
    // Gebeugte Waldalte unter einem Mantel aus Moos, mit langer Rindennase und einer Harzlaterne
    // am gekrümmten Stab. Pilze wachsen auf ihrem Rücken.
    public static Bitmap Moosmutter()
    {
        var s = new Sculpt(64, 64);
        var moss  = M("Gras_1", "Gras_2", "Gras_3", "Gras_4", "Gras_5", "Gras_6"); moss.TexAmp = 0.16; moss.TexScale = 0.45; moss.Seed = 3;
        var mossD = M("Gras_1", "Gras_2", "Gras_3", "Gras_4"); mossD.TexAmp = 0.12; mossD.TexScale = 0.5; mossD.Seed = 5;
        var bark  = M("Tiefbraun_1", "Erde_1", "Erde_2", "Erde_3", "Erde_4"); bark.TexAmp = 0.12; bark.TexScale = 0.6; bark.TexStretch = 3; bark.Seed = 7;
        var hollow = M("Tiefbraun_1", "Gras_1");
        var resin = M("Feuer_2", "Feuer_3", "Bernstein_3", "Bernstein_4", "Bernstein_5"); resin.Emissive = true;
        var shroom = M("Gefahr_1", "Gefahr_2", "Gefahr_3", "Gefahr_4", "Gefahr_5"); shroom.Spec = 0.3;
        var stem  = M("Neutral_4", "Neutral_5", "Neutral_6", "Neutral_7");

        // hinterer Fuß, Stab hinter dem Körper liegt vorne → erst Füße
        s.Tube(26, 52, 3.0, 22, 60, 2.0, 0, bark, -0.15);
        s.Tube(22, 60, 2.0, 17, 61, 1.2, 0, bark, -0.15);
        s.Tube(37, 52, 3.2, 40, 60, 2.2, 2, bark);
        s.Tube(40, 60, 2.2, 46, 61, 1.2, 2, bark);

        // Moosmantel: großer Hügel + Buckel
        s.Group = s.NewGroup();
        s.Ellipsoid(30, 42, 17, 15, 6, moss);
        s.Ellipsoid(24, 33, 12, 11, 8, moss);
        s.Group = -1;
        // herabhängende Moosfransen
        int[] fx = { 15, 19, 23, 28, 33, 38, 43 };
        for (int k = 0; k < fx.Length; k++)
            s.Tube(fx[k], 50, 2.2, fx[k] + (k % 2 == 0 ? -1 : 1), 55 + (k * 7) % 3, 1.0, 9, mossD);

        // Kapuze nach vorne geneigt
        s.Ellipsoid(39, 28, 10, 9.5, 14, moss);
        s.Ellipsoid(43.5, 30, 6.5, 6.5, 22, hollow);         // dunkle Öffnung
        // Rindennase ragt heraus
        s.Path(30, bark, 0.05, 0.1, 46, 33, 1.8, 50, 35, 1.4, 53, 38, 0.9, 54, 40, 0.6);

        // Arm zum Stab
        s.Path(20, bark, 0, 0, 37, 44, 2.6, 43, 47, 2.0, 49, 45, 1.6);
        // Stab mit Krümmung oben
        s.Path(16, bark, 0, 0, 50, 61, 1.4, 50, 40, 1.4, 49, 22, 1.3, 50, 14, 1.2, 54, 11, 1.1, 57, 13, 1.0);
        // Laterne
        s.Ellipsoid(57, 19, 3.2, 3.8, 24, resin, -0.12);
        s.Tube(54, 15.5, 0.7, 60, 15.5, 0.7, 26, bark);
        // Finger um den Stab
        s.Tube(48, 43, 1.1, 52, 44, 0.9, 30, bark, 0.1);
        s.Tube(48, 46, 1.1, 52, 47, 0.9, 30, bark, 0.1);

        // Pilze auf dem Rücken
        s.Tube(17, 28, 1.2, 17, 31, 1.2, 18, stem);
        s.Ellipsoid(17, 27, 4.5, 2.6, 20, shroom);
        s.Tube(23, 22, 1.0, 23, 25, 1.0, 18, stem);
        s.Ellipsoid(23, 21.5, 3.4, 2.1, 20, shroom);
        s.Tube(12, 37, 0.9, 12, 39, 0.9, 16, stem);
        s.Ellipsoid(12, 36.5, 2.6, 1.7, 18, shroom);

        s.Overgrow(moss, mossD, 0.6, 0.62, 0.35, 11);
        s.Shade();
        s.Bleed(57, 19, 13, 0.32);
        s.Map();

        // Augen in der Kapuze, Laternengitter, Pilzpunkte, Blüten im Moos
        // Augen: helle Mitte, glimmender Rand
        s.Dot(42, 30, "Bernstein_5"); s.Dot(43, 30, "Bernstein_4"); s.Dot(42, 31, "Bernstein_2");
        s.Dot(47, 30, "Bernstein_5"); s.Dot(48, 30, "Bernstein_4"); s.Dot(47, 31, "Bernstein_2");
        s.Line(57, 15, 57, 23, "Erde_1", true);
        s.Line(54, 19, 60, 19, "Erde_1", true);
        s.Dot(57, 19, "Bernstein_5");
        s.Dot(15, 26, "Neutral_7"); s.Dot(19, 26, "Neutral_7"); s.Dot(22, 20, "Neutral_7"); s.Dot(11, 36, "Neutral_7");
        int[,] flowers = { { 20, 40 }, { 33, 36 }, { 27, 46 }, { 14, 44 }, { 37, 46 } };
        for (int k = 0; k < flowers.GetLength(0); k++)
            if (s.IsSolid(flowers[k, 0], flowers[k, 1])) s.Dot(flowers[k, 0], flowers[k, 1], k % 2 == 0 ? "Bernstein_4" : "Neutral_7");
        s.Outline();
        return s.ToBitmap();
    }

    // ─── Stachelspucker (Fernkämpfer) ───────────────────────────────────
    // Gedrungene Wüstenkröte mit Stachelkamm. Bläht den roten Kehlsack, bevor sie spuckt.
    public static Bitmap Stachelspucker()
    {
        var s = new Sculpt(64, 64);
        var skin  = M("Erde_1", "Erde_2", "Erde_3", "Erde_4", "Erde_5"); skin.TexAmp = 0.14; skin.TexScale = 0.55; skin.Seed = 21;
        var belly = M("Erde_3", "Erde_5", "Neutral_6", "Neutral_7");
        var sac   = M("Gefahr_2", "Gefahr_3", "Gefahr_4", "Gefahr_5"); sac.Spec = 0.5;
        var quill = M("Tiefbraun_1", "Erde_1", "Erde_2", "Neutral_5", "Neutral_6", "Neutral_7");
        var eye   = M("Bernstein_1", "Bernstein_3", "Bernstein_4", "Bernstein_5"); eye.Spec = 0.8;
        var claw  = M("Neutral_3", "Neutral_5", "Neutral_6");

        // hinteres Bein (fern)
        s.Ellipsoid(18, 50, 7, 6, 0, skin, -0.2);
        s.Tube(15, 54, 2.5, 10, 59, 1.6, 0, skin, -0.2);
        // Stacheln auf dem Rücken (hinter dem Körper)
        var rnd = new Random(4);
        double[] band = new double[30];
        for (int k = 0; k < 15; k++)
        {
            double t = k / 14.0;
            double bx = 13 + t * 26, by = 38 - Math.Sin(t * Math.PI) * 12 + 2;
            double ang = -Math.PI / 2 - 0.7 + t * 0.55 + (rnd.NextDouble() - 0.5) * 0.25;
            double len = 8 + Math.Sin(t * Math.PI) * 7 + rnd.NextDouble() * 2;
            s.Tube(bx, by, 1.5, bx + Math.Cos(ang) * len, by + Math.Sin(ang) * len, 0.4, 2 + (k % 2), quill, -0.3, 0.4);
            band[k * 2] = bx + Math.Cos(ang) * len * 0.62; band[k * 2 + 1] = by + Math.Sin(ang) * len * 0.62;
        }
        // Körper
        s.Group = s.NewGroup();
        s.Ellipsoid(28, 43, 18, 12.5, 6, skin);
        s.Ellipsoid(45, 39, 10.5, 8.5, 8, skin);
        s.Ellipsoid(35, 50, 11, 4.5, 9, belly, -0.15);   // gleiche Gruppe: geht weich in den Körper über
        s.Group = -1;
        s.Ellipsoid(47, 46, 5.2, 3.4, 16, sac);
        // vorderes Bein
        s.Path(16, skin, 0.05, 0, 39, 48, 3.4, 43, 54, 2.6, 44, 59, 2.0);
        s.Tube(44, 59.5, 1.1, 49, 60, 0.7, 18, claw);
        s.Tube(44, 59.5, 1.1, 47, 61, 0.7, 18, claw);
        // hinteres sichtbares Bein vorne
        s.Ellipsoid(20, 50, 7.5, 6.5, 14, skin);
        s.Tube(18, 55, 2.6, 23, 60, 1.6, 15, skin);
        s.Tube(23, 60, 1.1, 28, 60.5, 0.7, 16, claw);
        // Auge (vorgewölbt)
        s.Ellipsoid(46, 31.5, 4, 3.6, 18, skin, 0.1);
        s.Ellipsoid(47, 31, 2.8, 2.6, 22, eye);
        s.Shade();
        s.Bleed(47, 47, 7, 0.1);
        s.Map();

        // dunkles Band auf jedem Stachel (wie beim Stachelschwein)
        for (int k = 0; k < 15; k++)
        {
            int qx = (int)band[k * 2], qy = (int)band[k * 2 + 1];
            s.Shift(qx, qy, -2); s.Shift(qx, qy - 1, -1);
        }
        // Pupille (Schlitz), Maul, Nasenloch, Warzen
        s.Line(47, 30, 47, 32, "Tiefbraun_1", true);
        s.Line(40, 42, 54, 41, "Tiefbraun_1", true);
        s.Line(41, 43, 52, 43, "Erde_2", true);
        s.Dot(54, 37, "Tiefbraun_1");
        var w = new Random(9);
        for (int k = 0; k < 18; k++)
        {
            int x = 12 + w.Next(40), y = 34 + w.Next(14);
            if (!s.IsSolid(x, y) || !s.IsSolid(x + 1, y)) continue;
            Color c = s.Get(x, y);
            if (c == Sculpt.P("Erde_3") || c == Sculpt.P("Erde_2")) { s.Shift(x, y, 1); s.Shift(x, y + 1, -1); }
        }
        s.Outline();
        return s.ToBitmap();
    }

    // ─── Borkenwächter (Schildträger) ───────────────────────────────────
    // Schwerer Käfer, dessen Panzer aus Borkenplatten wächst. Zwischen den Platten glimmt Harz,
    // oben wuchert Moos. Die große Stirnplatte dient als Schild.
    public static Bitmap Borkenwaechter()
    {
        var s = new Sculpt(80, 64);
        var bark   = M("Tiefbraun_1", "Erde_1", "Erde_2", "Erde_3", "Erde_4"); bark.TexAmp = 0.12; bark.TexScale = 0.9; bark.TexStretch = 0.3; bark.Seed = 31;
        var moss   = M("Gras_2", "Gras_3", "Gras_4", "Gras_5", "Gras_6"); moss.TexAmp = 0.15; moss.TexScale = 0.5; moss.Seed = 33;
        var chitin = M("Tiefbraun_1", "Tod_1", "Neutral_2", "Neutral_3", "Neutral_5"); chitin.Spec = 0.9; chitin.Seed = 37;
        var bone   = M("Neutral_4", "Neutral_5", "Neutral_6", "Neutral_7"); bone.Spec = 0.4;
        var resin  = M("Feuer_1", "Feuer_2", "Bernstein_2", "Bernstein_3"); resin.Emissive = true;

        // ferne Beine (dunkler), angewinkelt
        double[] farLegs = { 22, 37, 52 };
        foreach (double lx in farLegs)
        {
            s.Path(0, chitin, -0.3, 0, lx, 44, 2.6, lx + 4, 50, 2.2, lx + 3, 58, 1.6);
            s.Tube(lx + 3, 58, 1.2, lx + 6, 59, 0.6, 0, chitin, -0.3);
        }
        // Bauch / Harzkern (scheint unten und durch die Fugen)
        s.Ellipsoid(38, 42, 23, 9, 4, resin, -0.15);
        // Panzerplatten von hinten nach vorne, jede näher am Betrachter
        double[,] plates = { { 15, 38, 8, 11 }, { 24, 34, 9, 14.5 }, { 34, 32, 9.5, 16 }, { 45, 32, 9.5, 15.5 } };
        for (int k = 0; k < plates.GetLength(0); k++)
            s.Ellipsoid(plates[k, 0], plates[k, 1], plates[k, 2], plates[k, 3], 8 + k * 3, bark, 0.04 * k);
        // Kopf unter der Stirnplatte
        s.Ellipsoid(63, 44, 7.5, 6.5, 18, chitin);
        // Stirnplatte (Schild) mit Hornkante
        s.Ellipsoid(56, 35, 8.5, 14, 24, bark, 0.12);
        s.Path(30, bark, 0.1, 0, 58, 22, 2.2, 63, 23, 1.6, 66, 27, 0.8);
        // Kiefer (Zangen)
        s.Path(30, bone, 0, 0, 67, 47, 2.0, 72, 48, 1.5, 75, 51, 1.0, 74, 54, 0.6);
        s.Path(27, bone, -0.2, 0, 65, 49, 1.8, 69, 52, 1.3, 70, 55, 0.6);
        // Fühler
        s.Path(16, chitin, 0.1, 0, 64, 39, 0.8, 70, 31, 0.6, 77, 28, 0.5);
        // nahe Beine: kräftig, mit Gelenk und Klaue
        double[] nearLegs = { 17, 32, 47 };
        foreach (double lx in nearLegs)
        {
            s.Path(34, chitin, 0.05, 0, lx + 2, 45, 3.2, lx + 7, 51, 2.6, lx + 6, 60, 1.9);
            s.Ellipsoid(lx + 7, 51, 2.4, 2.2, 36, chitin, 0.1);
            s.Tube(lx + 6, 60, 1.4, lx + 10, 61.5, 0.6, 35, chitin);
        }
        s.Overgrow(bark, moss, -0.5, 0.42, 0.45, 35);
        s.Shade();
        s.Map();

        // Fugen zwischen den Platten glimmen (Harz)
        s.RecolorEdges(bark, "Bernstein_2", 0, 46);
        // Rinden-Maserung auf den Platten
        var r = new Random(12);
        for (int k = 0; k < plates.GetLength(0); k++)
            for (int n = 0; n < 3; n++)
            {
                int x = (int)(plates[k, 0] - 3 + r.Next(6)), y0 = (int)plates[k, 1] - 4 + r.Next(4);
                s.ShiftLine(x, y0, x + 1, y0 + 7 + r.Next(5), -1);
            }
        // Auge
        s.Dot(65, 42, "Bernstein_5"); s.Dot(66, 42, "Bernstein_4"); s.Dot(65, 43, "Bernstein_2");
        s.Outline();
        return s.ToBitmap();
    }

    // ─── Pfahlträger (Kobold, trägt das Bufftotem) ─────────────────────
    // Kleiner, flinker Kobold mit Riesenohren. Rammt den Blutpfahl in den Boden, sobald er die
    // Helden sieht, und kämpft dann mit dem Knochenmesser weiter.
    public static Bitmap Pfahltraeger() { return Kobold(true); }
    public static Bitmap PfahltraegerLeer() { return Kobold(false); }

    static Bitmap Kobold(bool carrying)
    {
        var s = new Sculpt(64, 64);
        var skin    = M("Stein_1", "Stein_2", "Stein_3", "Gras_6", "Gras_7"); skin.TexAmp = 0.06; skin.Seed = 41;
        var leather = M("Tiefbraun_1", "Erde_1", "Erde_2", "Erde_3"); leather.TexAmp = 0.1; leather.TexScale = 0.8; leather.Seed = 43;
        var wood    = M("Tiefbraun_1", "Erde_1", "Erde_2", "Erde_3", "Erde_4"); wood.TexAmp = 0.1; wood.TexScale = 0.8; wood.TexStretch = 4; wood.Seed = 45;
        var bone    = M("Neutral_4", "Neutral_5", "Neutral_6", "Neutral_7"); bone.Spec = 0.4;
        var cloth   = M("Gefahr_1", "Gefahr_2", "Gefahr_3", "Gefahr_4");
        var eye     = M("Bernstein_3", "Bernstein_4", "Bernstein_5"); eye.Emissive = true;

        if (carrying)
        {
            // Pfahl auf dem Rücken mit Schädel, Stoffstreifen
            s.Tube(22, 60, 2.2, 20, 8, 2.4, 0, wood);
            s.Ellipsoid(20, 10, 4.8, 4.2, 4, bone);
            s.Path(3, bone, -0.1, 0, 17, 8, 1.4, 13, 5, 1.0, 12, 1.5, 0.6);
            s.Path(3, bone, -0.1, 0, 23, 8, 1.4, 27, 5, 1.0, 28, 1.5, 0.6);
            s.Poly(1, cloth, 0, 0.2, 0, 1.4, 0.4, 18, 16, 22, 16, 21, 28, 18, 25, 16, 29);
        }
        // fernes Bein
        s.Path(2, skin, -0.25, 0, 28, 46, 2.4, 25, 53, 2.0, 24, 59, 1.6);
        s.Tube(24, 59.5, 1.4, 20, 60, 1.0, 3, skin, -0.25);
        // ferner Arm
        s.Path(4, skin, -0.2, 0, 27, 34, 2.0, 22, 40, 1.6, 24, 46, 1.4);
        // Körper
        s.Ellipsoid(31, 40, 7.5, 9, 8, skin);
        // Lendenschurz
        s.Poly(16, leather, 0, 0.3, 0, 1.2, 0.5, 23, 44, 39, 43, 38, 51, 34, 49, 31, 53, 27, 50, 23, 52);
        // Gurt über die Brust
        s.Tube(26, 33, 1.3, 37, 45, 1.3, 15, leather);
        // nahes Bein
        s.Path(17, skin, 0, 0, 34, 47, 2.6, 37, 53, 2.1, 36, 59, 1.7);
        s.Tube(36, 59.5, 1.5, 41, 60, 1.0, 18, skin);
        // Kopf: großer Schädel, spitze Nase, Ohren
        s.Path(9, skin, -0.1, 0, 30, 26, 3.0, 22, 21, 1.8, 14, 19, 0.6);   // fernes Ohr
        s.Ellipsoid(35, 26, 8, 7, 12, skin);
        s.Path(16, skin, 0.05, 0, 38, 24, 3.0, 45, 18, 1.6, 51, 15, 0.6);  // nahes Ohr
        s.Path(20, skin, 0.1, 0, 41, 28, 1.8, 46, 30, 1.0, 48, 31, 0.5);   // Nase
        // naher Arm mit Knochenmesser
        if (carrying)
            s.Path(22, skin, 0.05, 0, 36, 34, 2.1, 40, 38, 1.7, 38, 33, 1.5); // greift den Gurt
        else
        {
            s.Path(22, skin, 0.05, 0, 36, 34, 2.1, 41, 39, 1.7, 46, 37, 1.5);
            s.Tube(46, 37, 1.6, 53, 27, 0.5, 21, bone, 0, 0.2);
            s.Tube(44, 38.5, 0.8, 48, 35.5, 0.8, 23, leather);
        }
        s.Shade();
        s.Map();
        // Augen, Zähne, Ohrring
        s.Dot(38, 25, "Bernstein_5"); s.Dot(39, 25, "Bernstein_4"); s.Dot(38, 26, "Bernstein_2");
        s.Line(35, 23, 39, 23, "Stein_1", true);   // finstere Braue
        s.Line(37, 30, 41, 30, "Tiefbraun_1", true);
        s.Dot(38, 31, "Neutral_7"); s.Dot(40, 31, "Neutral_7");
        s.Dot(44, 21, "Bernstein_3");
        s.Outline();
        return s.ToBitmap();
    }

    // ─── Blutpfahl (Bufftotem) ──────────────────────────────────────────
    // Geschnitzter Pfahl mit zwei Fratzen und einem gehörnten Schädel. Rote Runen pulsieren;
    // Gegner in der Nähe werden schneller und schlagen härter zu.
    public static Bitmap Blutpfahl()
    {
        var s = new Sculpt(48, 80);
        var wood  = M("Tiefbraun_1", "Erde_1", "Erde_2", "Erde_3", "Erde_4"); wood.TexAmp = 0.12; wood.TexScale = 0.9; wood.TexStretch = 5; wood.Seed = 51;
        var stone = M("Stein_1", "Stein_2", "Stein_3", "Neutral_5"); stone.TexAmp = 0.1; stone.Seed = 53;
        var bone  = M("Neutral_3", "Neutral_5", "Neutral_6", "Neutral_7"); bone.Spec = 0.45;
        var horn  = M("Tiefbraun_1", "Neutral_3", "Neutral_4", "Neutral_5", "Neutral_6");
        var cloth = M("Gefahr_1", "Gefahr_2", "Gefahr_3", "Gefahr_4");
        var rope  = M("Erde_2", "Erde_4", "Erde_5", "Bernstein_5");
        var feather = M("Tiefbraun_1", "Neutral_2", "Neutral_3", "Neutral_5");

        // Steinhaufen am Fuß
        s.Ellipsoid(14, 74, 7, 5, 0, stone);
        s.Ellipsoid(33, 74, 7.5, 5, 0, stone);
        s.Ellipsoid(24, 76, 8, 4, 6, stone);
        // Pfahl
        s.Tube(24, 76, 6.5, 24, 22, 5.8, 2, wood);
        // geschnitzte Fratzen (Wülste)
        s.Group = s.NewGroup();
        s.Ellipsoid(24, 57, 7.5, 7, 6, wood);
        s.Ellipsoid(24, 41, 7, 6.5, 6, wood);
        s.Group = -1;
        // Querholz mit Stoffbahnen und Federn
        s.Tube(9, 29, 1.6, 39, 29, 1.6, 12, wood);
        s.Poly(10, cloth, 0, 0.3, 0, 1.5, 0.5, 10, 30, 14, 30, 15, 39, 13, 37, 12, 42, 10, 38);
        s.Poly(10, cloth, -0.1, -0.3, 0, 1.5, 0.5, 34, 30, 38, 30, 39, 41, 37, 39, 35, 44, 34, 39);
        s.Path(13, feather, 0, 0.3, 9, 30, 1.0, 7, 36, 1.4, 7, 40, 0.5);
        s.Path(13, feather, 0, 0.3, 39, 30, 1.0, 41, 36, 1.4, 41, 40, 0.5);
        // Schädel mit Hörnern
        s.Path(8, horn, 0, 0.2, 20, 15, 2.4, 13, 12, 2.0, 8, 15, 1.4, 7, 20, 0.6);
        s.Path(8, horn, 0, 0.2, 28, 15, 2.4, 35, 12, 2.0, 40, 15, 1.4, 41, 20, 0.6);
        s.Ellipsoid(24, 17, 6.5, 5.5, 14, bone);
        s.Ellipsoid(24, 22.5, 3.8, 3.2, 16, bone, -0.05);
        // Seilwicklungen
        s.Tube(18, 49, 1.1, 30, 49, 1.1, 14, rope);
        s.Tube(18, 51, 1.1, 30, 51, 1.1, 14, rope);
        s.Tube(18, 65, 1.1, 30, 65, 1.1, 14, rope);
        s.Shade();
        s.Bleed(24, 42, 12, 0.18);
        s.Bleed(24, 58, 12, 0.18);
        s.Map();

        // Fratzen: glühende Augen, Mund
        int[] faces = { 41, 57 };
        foreach (int fy in faces)
        {
            s.Dot(21, fy - 2, "Gefahr_4"); s.Dot(20, fy - 2, "Gefahr_3"); s.Dot(21, fy - 1, "Gefahr_2");
            s.Dot(27, fy - 2, "Gefahr_4"); s.Dot(28, fy - 2, "Gefahr_3"); s.Dot(27, fy - 1, "Gefahr_2");
            s.Line(21, fy + 2, 27, fy + 2, "Tiefbraun_1", true);
            s.Line(22, fy + 3, 26, fy + 3, "Gefahr_2", true);
            s.ShiftLine(19, fy - 4, 22, fy - 3, -2); s.ShiftLine(29, fy - 4, 26, fy - 3, -2);
        }
        // Runen den Pfahl hinunter
        s.Line(23, 67, 25, 69, "Gefahr_4", true); s.Line(25, 67, 23, 69, "Gefahr_4", true);
        s.Line(24, 31, 24, 35, "Gefahr_4", true); s.Dot(23, 33, "Gefahr_3"); s.Dot(25, 33, "Gefahr_3");
        // Schädel: Augenhöhlen, Nasenloch, Riss
        s.Dot(21, 17, "Tiefbraun_1"); s.Dot(22, 17, "Tiefbraun_1"); s.Dot(21, 18, "Gefahr_3");
        s.Dot(26, 17, "Tiefbraun_1"); s.Dot(27, 17, "Tiefbraun_1"); s.Dot(27, 18, "Gefahr_3");
        s.Dot(23, 22, "Neutral_3"); s.Dot(25, 22, "Neutral_3");
        s.ShiftLine(24, 12, 25, 15, -2);
        s.Outline();
        return s.ToBitmap();
    }

    // ─── Knochenrufer (Nekromant) ───────────────────────────────────────
    // Schwebende Gestalt in zerfetzter violetter Robe, Schädelmaske mit Geweih. Am Stab hängt eine
    // Seelenflamme, mit der sie gefallene Gegner als Knochenknechte zurückholt.
    public static Bitmap Knochenrufer()
    {
        var s = new Sculpt(64, 72);
        var robe  = M("Tod_1", "Tod_2", "Tod_3", "Tod_4"); robe.TexAmp = 0.05; robe.Seed = 61;
        var robeD = M("Neutral_2", "Tod_1", "Tod_2", "Tod_3");
        var bone  = M("Neutral_3", "Neutral_5", "Neutral_6", "Neutral_7"); bone.Spec = 0.45;
        var antler = M("Neutral_2", "Neutral_4", "Neutral_5", "Neutral_6");
        var wood  = M("Tiefbraun_1", "Erde_1", "Erde_2", "Erde_3"); wood.TexAmp = 0.1; wood.TexStretch = 4; wood.Seed = 63;
        var flame = M("Tod_3", "Tod_4", "Tod_5", "Tod_6", "Neutral_7"); flame.Emissive = true;
        var hollow = M("Tiefbraun_1", "Tod_1");

        // Geweih hinter dem Kopf
        s.Path(2, antler, 0, 0.15, 27, 16, 1.8, 22, 9, 1.4, 19, 3, 0.9, 17, 0, 0.5);
        s.Path(2, antler, 0, 0.15, 22, 9, 1.1, 15, 8, 0.7, 12, 5, 0.4);
        s.Path(3, antler, 0, 0.15, 37, 15, 1.8, 41, 8, 1.4, 45, 3, 0.9, 47, 0, 0.5);
        s.Path(3, antler, 0, 0.15, 41, 8, 1.1, 47, 8, 0.7, 50, 6, 0.4);
        // Robe: Faltenwurf, unten zerfetzt
        s.Poly(4, robe, 0, -0.1, 0.25, 1.1, 0.6,
               22, 26, 42, 26, 47, 44, 50, 60, 46, 58, 44, 64, 40, 59, 36, 66, 32, 60, 28, 65, 24, 59, 19, 63, 18, 56, 14, 60, 17, 44);
        s.Group = s.NewGroup();
        s.Ellipsoid(32, 38, 10, 14, 6, robe);
        s.Group = -1;
        // Kapuzenkragen
        s.Ellipsoid(32, 25, 12, 7, 10, robeD);
        // Schädelmaske
        s.Ellipsoid(33, 17, 6.5, 7, 14, bone);
        s.Ellipsoid(34, 23, 4, 2.6, 15, bone, -0.1);
        // ferner Arm
        s.Path(9, robeD, 0, 0, 23, 29, 3.2, 19, 38, 2.8, 20, 46, 2.2);
        s.Tube(20, 46, 1.6, 21, 50, 0.8, 10, bone);
        // Stab
        s.Path(12, wood, 0, 0, 50, 68, 1.4, 49, 40, 1.4, 49, 14, 1.3, 47, 9, 1.1, 50, 6, 0.9);
        // naher Arm hält den Stab
        s.Path(18, robe, 0.05, 0, 40, 29, 3.4, 45, 36, 2.8, 48, 38, 2.2);
        s.Tube(47, 37, 1.1, 51, 37, 0.9, 22, bone);
        s.Tube(47, 39.5, 1.1, 51, 39.5, 0.9, 22, bone);
        // hängender kleiner Schädel und Seelenflamme
        s.Tube(46, 10, 0.5, 46, 15, 0.5, 13, wood);
        s.Ellipsoid(46, 17, 2.4, 2.2, 14, bone);
        s.Path(20, flame, -0.05, 0.15, 51, 13, 3.2, 51, 8, 2.2, 52, 4, 1.0, 53, 1, 0.5);
        s.Shade();
        s.Bleed(51, 9, 16, 0.3);
        s.Map();

        // Augenhöhlen mit violettem Glimmen, Nase, Zähne
        s.Dot(33, 16, "Tiefbraun_1"); s.Dot(34, 16, "Tiefbraun_1"); s.Dot(33, 17, "Tiefbraun_1"); s.Dot(34, 17, "Tod_6");
        s.Dot(37, 16, "Tiefbraun_1"); s.Dot(38, 16, "Tiefbraun_1"); s.Dot(37, 17, "Tiefbraun_1"); s.Dot(38, 17, "Tod_6");
        s.Dot(36, 20, "Neutral_3");
        s.Line(32, 23, 37, 23, "Neutral_3", true);
        s.Dot(33, 24, "Neutral_7"); s.Dot(35, 24, "Neutral_7");
        // Knochenkette auf der Robe
        int[,] beads = { { 26, 30 }, { 28, 32 }, { 30, 33 }, { 32, 34 }, { 34, 33 }, { 36, 32 } };
        for (int k = 0; k < beads.GetLength(0); k++) s.Dot(beads[k, 0], beads[k, 1], k % 3 == 1 ? "Neutral_6" : "Neutral_7");
        s.Dot(46, 17, "Tiefbraun_1"); s.Dot(47, 17, "Tod_6");
        // Seelenfetzen unter dem Saum
        int[,] wisps = { { 22, 66 }, { 31, 68 }, { 39, 68 }, { 45, 66 }, { 27, 70 }, { 42, 70 } };
        for (int k = 0; k < wisps.GetLength(0); k++) s.Dot(wisps[k, 0], wisps[k, 1], k < 4 ? "Tod_4" : "Tod_3");
        s.Outline();
        return s.ToBitmap();
    }

    // ─── Knochenknecht (vom Knochenrufer erweckt) ───────────────────────
    public static Bitmap Knochenknecht()
    {
        var s = new Sculpt(64, 64);
        var bone  = M("Neutral_3", "Neutral_4", "Neutral_5", "Neutral_6", "Neutral_7"); bone.Spec = 0.35;
        var rust  = M("Tiefbraun_1", "Erde_1", "Stein_2", "Stein_3", "Neutral_5"); rust.Spec = 0.4; rust.TexAmp = 0.12; rust.TexScale = 0.9; rust.Seed = 71;
        var wood  = M("Tiefbraun_1", "Erde_1", "Erde_2", "Erde_3"); wood.TexAmp = 0.1; wood.Seed = 73;
        var rag   = M("Gefahr_1", "Erde_1", "Erde_2");
        var dark  = M("Tiefbraun_1", "Neutral_2");

        // Rundschild am fernen Arm
        s.Ellipsoid(22, 40, 6.5, 7.5, 2, wood, -0.1);
        s.Ellipsoid(22, 40, 2, 2, 5, rust);
        s.Path(1, bone, -0.2, 0, 28, 29, 1.4, 25, 35, 1.2, 24, 40, 1.1);
        // fernes Bein
        s.Path(3, bone, -0.2, 0, 29, 44, 1.6, 27, 52, 1.3, 26, 59, 1.2);
        s.Tube(26, 59.5, 1.2, 22, 60, 0.8, 3, bone, -0.2);
        // Wirbelsäule und Becken
        s.Tube(32, 28, 1.4, 31, 42, 1.4, 6, bone);
        s.Ellipsoid(31, 43, 5, 3, 7, bone);
        // Brustkorb (hohl, dunkles Inneres)
        s.Ellipsoid(32, 33, 7, 6, 4, dark);
        int[] ribs = { 29, 32, 35, 38 };
        foreach (int ry in ribs)
            s.Path(8, bone, 0, 0, 26, ry, 1.0, 32, ry + 1.5, 1.1, 38, ry, 1.0);
        // Lumpen
        s.Poly(10, rag, 0, 0.3, 0, 1.6, 0.5, 26, 42, 37, 42, 36, 49, 33, 47, 30, 50, 27, 47);
        // nahes Bein
        s.Path(12, bone, 0, 0, 34, 45, 1.7, 37, 52, 1.4, 38, 59, 1.3);
        s.Ellipsoid(37, 52, 1.8, 1.6, 14, bone);
        s.Tube(38, 59.5, 1.3, 43, 60, 0.8, 13, bone);
        // Schädel
        s.Ellipsoid(34, 20, 6.5, 6, 14, bone);
        s.Ellipsoid(36, 25.5, 3.6, 2.2, 13, bone, -0.15);
        // naher Arm mit rostigem Schwert
        s.Path(16, bone, 0, 0, 37, 29, 1.5, 41, 35, 1.3, 46, 36, 1.2);
        s.Tube(46, 36, 1.7, 58, 21, 0.9, 15, rust);
        s.Tube(43, 39, 1.1, 48, 33, 1.1, 17, rust);
        s.Tube(44.5, 37.5, 1.2, 46.5, 35.5, 1.2, 18, wood);
        s.Shade();
        s.Map();

        // Augenhöhlen mit violettem Glimmen (gleiche Magie wie der Knochenrufer)
        s.Dot(35, 19, "Tiefbraun_1"); s.Dot(36, 19, "Tod_5"); s.Dot(35, 20, "Tiefbraun_1"); s.Dot(36, 20, "Tiefbraun_1");
        s.Dot(39, 19, "Tiefbraun_1"); s.Dot(39, 20, "Tod_5");
        s.Dot(38, 23, "Neutral_3");
        s.Line(34, 25, 39, 25, "Neutral_3", true);
        // Scharten in der Klinge, Riss im Schädel
        s.Dot(52, 29, "Neutral_1"); s.Dot(55, 25, "Neutral_1");
        s.ShiftLine(31, 15, 33, 18, -2);
        s.Outline();
        return s.ToBitmap();
    }
}
