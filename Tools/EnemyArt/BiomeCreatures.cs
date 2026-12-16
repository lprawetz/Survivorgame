using System;
using System.Drawing;

// Grundgegner je Biom (Tools/EnemyArt/Export-BiomeEnemies.ps1): kleine, schnell lesbare Figuren,
// die in Massen auftreten. Gleicher Aufbau wie Creatures.cs, schauen nach rechts, Füße am unteren Rand.
public static class BiomeCreatures
{
    static Mat M(params string[] n) { return Sculpt.M(n); }

    // ─── Dornling (Wald) ── wandelnder Dornbusch mit Wurzelbeinen und glimmenden Augen ──
    public static Bitmap Dornling()
    {
        var s = new Sculpt(64, 64);
        var leaf  = M("Gras_1", "Gras_2", "Gras_3", "Gras_4", "Gras_5"); leaf.TexAmp = 0.2; leaf.TexScale = 0.6; leaf.Seed = 201;
        var root  = M("Tiefbraun_1", "Erde_1", "Erde_2", "Erde_3"); root.TexStretch = 3; root.TexAmp = 0.1;
        var thorn = M("Erde_2", "Erde_3", "Erde_4", "Haut_4");
        s.Path(2, root, 0, 0, 28, 50, 2.2, 24, 56, 1.6, 20, 61, 1.0);
        s.Path(4, root, 0, 0, 36, 50, 2.2, 40, 56, 1.6, 44, 61, 1.0);
        s.Path(3, root, 0, 0, 32, 51, 2.0, 32, 57, 1.4, 31, 61, 0.9);
        s.Group = s.NewGroup();
        s.Ellipsoid(32, 40, 14, 12, 6, leaf);
        s.Ellipsoid(25, 34, 8, 7, 8, leaf);
        s.Ellipsoid(38, 33, 8, 7, 8, leaf);
        s.Group = -1;
        double[,] th = { { 20, 32, 15, 28 }, { 30, 28, 29, 21 }, { 42, 30, 47, 25 }, { 45, 42, 51, 41 }, { 19, 44, 13, 45 } };
        for (int k = 0; k < th.GetLength(0); k++) s.Tube(th[k, 0], th[k, 1], 1.4, th[k, 2], th[k, 3], 0.3, 12, thorn);
        s.Shade(); s.Map();
        s.Dot(37, 38, "Bernstein_5"); s.Dot(41, 38, "Bernstein_5"); s.Dot(38, 38, "Bernstein_3");
        s.Dot(26, 40, "Gefahr_3"); s.Dot(33, 45, "Gefahr_3");      // Beeren
        s.Outline();
        return s.ToBitmap();
    }

    // ─── Frostwichtel (Kälte) ── zotteliger Eiswicht mit Eiszapfenkeule ──
    public static Bitmap Frostwichtel()
    {
        var s = new Sculpt(64, 64);
        var fur  = M("Kuehlgrau_2", "Kuehlgrau_3", "Wind_2", "Wind_3", "Neutral_7"); fur.TexAmp = 0.18; fur.TexScale = 0.7; fur.Seed = 211;
        var face = M("Wasser_2", "Wasser_3", "Wasser_4");
        var ice  = M("Wasser_4", "Wasser_5", "Wasser_6", "Neutral_7"); ice.Spec = 0.6;
        s.Tube(27, 50, 3, 26, 61, 2.6, 2, fur);
        s.Tube(36, 50, 3, 38, 61, 2.6, 4, fur);
        s.Group = s.NewGroup();
        s.Ellipsoid(32, 42, 12, 12, 6, fur);
        s.Ellipsoid(33, 29, 8, 7.5, 8, fur);
        s.Group = -1;
        s.Ellipsoid(37, 30, 4.5, 4, 12, face);
        s.Path(14, fur, 0, 0, 40, 38, 3, 45, 44, 2.4, 47, 46, 2.0);
        s.Tube(47, 48, 1.4, 52, 30, 3.0, 16, ice);                    // Eiszapfenkeule
        s.Shade(); s.Map();
        s.Dot(36, 29, "Neutral_7"); s.Dot(39, 29, "Neutral_7"); s.Dot(37, 32, "Wasser_1"); s.Dot(38, 32, "Wasser_1");
        s.Outline();
        return s.ToBitmap();
    }

    // ─── Glutling (Feuer) ── kleiner Magmawicht, Flammenschopf, glühende Risse ──
    public static Bitmap Glutling()
    {
        var s = new Sculpt(64, 64);
        var rock  = M("Neutral_1", "Neutral_2", "Tiefbraun_1", "Neutral_3"); rock.TexAmp = 0.14; rock.Seed = 221;
        var flame = M("Feuer_1", "Feuer_2", "Feuer_3", "Bernstein_4", "Bernstein_5"); flame.Emissive = true;
        s.Tube(28, 50, 2.6, 25, 61, 2.0, 2, rock);
        s.Tube(36, 50, 2.6, 40, 61, 2.0, 4, rock);
        s.Group = s.NewGroup();
        s.Ellipsoid(32, 42, 10, 11, 6, rock);
        s.Ellipsoid(34, 30, 7, 6.5, 8, rock);
        s.Group = -1;
        s.Path(10, flame, 0, 0.2, 33, 25, 4.6, 31, 18, 3.4, 34, 12, 2.0, 32, 6, 0.6);
        s.Path(10, flame, 0, 0.2, 37, 25, 2.6, 40, 19, 1.6, 42, 14, 0.6);
        s.Path(14, rock, 0, 0, 40, 38, 2.4, 46, 42, 2.0, 49, 40, 1.6);
        s.Ellipsoid(50, 39, 2.4, 2.4, 16, flame);
        s.Shade(); s.Bleed(33, 16, 14, 0.3); s.Map();
        s.Line(26, 40, 31, 46, "Feuer_3", true); s.Line(31, 46, 36, 42, "Feuer_2", true);
        s.Dot(37, 29, "Bernstein_5"); s.Dot(38, 29, "Feuer_3");
        s.Outline();
        return s.ToBitmap();
    }

    // ─── Sandschakal (Wüste) ── dürrer Wüstenhund mit großen Ohren ──
    public static Bitmap Sandschakal()
    {
        var s = new Sculpt(64, 64);
        var fur  = M("Erde_3", "Erde_4", "Erde_5", "Haut_4"); fur.TexAmp = 0.1; fur.Seed = 231;
        var dark = M("Erde_1", "Erde_2", "Erde_3");
        s.Tube(22, 46, 2.2, 20, 61, 1.6, 2, dark);
        s.Tube(40, 46, 2.2, 42, 61, 1.6, 2, dark);
        s.Path(3, fur, 0, 0.1, 18, 40, 2.4, 11, 38, 1.8, 7, 42, 1.0);  // Schwanz
        s.Ellipsoid(30, 42, 13, 7, 6, fur);
        s.Tube(26, 46, 2.4, 25, 61, 1.8, 8, fur);
        s.Tube(36, 46, 2.4, 38, 61, 1.8, 8, fur);
        s.Ellipsoid(45, 33, 6, 5.5, 10, fur);
        s.Tube(48, 35, 3, 56, 37, 1.2, 11, fur);                      // Schnauze
        s.Tube(43, 29, 2.4, 41, 20, 0.6, 9, fur);                     // Ohren
        s.Tube(47, 29, 2.4, 48, 20, 0.6, 12, fur);
        s.Shade(); s.Map();
        s.Dot(48, 32, "Neutral_1"); s.Dot(56, 37, "Neutral_1");
        s.Line(24, 38, 34, 38, "Erde_2", true);                        // Rückenstreif
        s.Outline();
        return s.ToBitmap();
    }

    // ─── Moorkriecher (Sumpf) ── schleimiger Molch mit Blasenrücken ──
    public static Bitmap Moorkriecher()
    {
        var s = new Sculpt(64, 64);
        var skin = M("Neutral_1", "Gras_1", "Gras_2", "Gras_3", "Gras_4"); skin.TexAmp = 0.12; skin.Spec = 0.35; skin.Seed = 241;
        var bel  = M("Bernstein_1", "Bernstein_2", "Bernstein_3");
        var blob = M("Gras_4", "Gras_5", "Gras_6"); blob.Spec = 0.5;
        s.Path(2, skin, 0, 0.1, 22, 50, 4, 12, 54, 2.6, 5, 52, 1.0);
        s.Tube(22, 52, 2.2, 17, 60, 1.6, 2, skin);
        s.Ellipsoid(31, 50, 13, 7, 6, skin);
        s.Ellipsoid(47, 47, 7, 5.5, 9, skin);
        s.Ellipsoid(32, 55, 10, 2.4, 10, bel);
        s.Tube(38, 54, 2.2, 42, 61, 1.6, 12, skin);
        s.Ellipsoid(25, 44, 2.6, 2.6, 10, blob); s.Ellipsoid(32, 43, 3, 3, 10, blob); s.Ellipsoid(38, 45, 2.2, 2.2, 10, blob);
        s.Shade(); s.Map();
        s.Dot(49, 44, "Bernstein_5"); s.Dot(50, 44, "Neutral_1");
        s.Line(50, 50, 54, 49, "Neutral_1", true);
        s.Outline();
        return s.ToBitmap();
    }

    // ─── Felsbeißer (Gebirge) ── Dachs mit Steinplatten auf dem Rücken ──
    public static Bitmap Felsbeisser()
    {
        var s = new Sculpt(64, 64);
        var fur  = M("Neutral_2", "Neutral_3", "Neutral_4", "Neutral_5"); fur.TexAmp = 0.1; fur.Seed = 251;
        var stone = M("Stein_1", "Stein_2", "Stein_3", "Neutral_5", "Neutral_6"); stone.TexAmp = 0.12; stone.Seed = 253;
        var white = M("Neutral_5", "Neutral_6", "Neutral_7");
        s.Tube(22, 50, 3, 20, 61, 2.4, 2, fur);
        s.Tube(40, 50, 3, 42, 61, 2.4, 2, fur);
        s.Ellipsoid(31, 47, 15, 9, 6, fur);
        s.Ellipsoid(20, 40, 6, 4, 10, stone); s.Ellipsoid(29, 38, 7, 4.5, 11, stone); s.Ellipsoid(38, 40, 6, 4, 10, stone);
        s.Ellipsoid(47, 46, 7, 6, 10, fur);
        s.Tube(50, 48, 3.4, 57, 50, 1.6, 11, white);                  // helle Schnauze
        s.Tube(27, 52, 3, 26, 61, 2.4, 12, fur);
        s.Tube(36, 52, 3, 38, 61, 2.4, 12, fur);
        s.Shade(); s.Map();
        s.Line(44, 42, 54, 46, "Neutral_7", true);                     // Streifen
        s.Dot(50, 45, "Neutral_1"); s.Dot(57, 50, "Neutral_1");
        s.Dot(56, 52, "Neutral_7"); s.Dot(54, 52, "Neutral_7");        // Zähne
        s.Outline();
        return s.ToBitmap();
    }

    // ─── Strandkrabbe (Inseln, Küste) ── breite Krabbe mit einer großen Schere ──
    public static Bitmap Strandkrabbe()
    {
        var s = new Sculpt(64, 64);
        var shell = M("Tiefbraun_1", "Feuer_1", "Feuer_2", "Feuer_3", "Haut_3"); shell.Spec = 0.35; shell.TexAmp = 0.06; shell.Seed = 261;
        var leg   = M("Feuer_1", "Feuer_2", "Haut_2");
        for (int k = 0; k < 3; k++)
        {
            s.Path(2, leg, 0, 0, 24 - k * 2, 50, 1.6, 16 - k * 3, 54, 1.2, 14 - k * 3, 61, 0.7);
            s.Path(8, leg, 0, 0, 40 + k * 2, 50, 1.6, 48 + k * 3, 54, 1.2, 50 + k * 3, 61, 0.7);
        }
        s.Ellipsoid(32, 47, 15, 9, 6, shell);
        s.Tube(28, 40, 0.8, 27, 34, 0.6, 10, leg); s.Tube(36, 40, 0.8, 37, 34, 0.6, 10, leg);   // Augenstiele
        s.Ellipsoid(27, 33, 1.8, 1.8, 11, M("Neutral_1", "Neutral_2"));
        s.Ellipsoid(37, 33, 1.8, 1.8, 11, M("Neutral_1", "Neutral_2"));
        s.Path(12, leg, 0, 0, 44, 46, 2.0, 50, 42, 1.8);
        s.Ellipsoid(54, 38, 6, 5, 14, shell);                          // große Schere
        s.Tube(56, 34, 2.4, 61, 31, 0.8, 15, shell);
        s.Shade(); s.Map();
        s.Dot(27, 32, "Neutral_7"); s.Dot(37, 32, "Neutral_7");
        s.ShiftLine(22, 46, 42, 46, 1);
        s.Outline();
        return s.ToBitmap();
    }

    // ─── Knochenratte (Drachenfriedhof) ── große Ratte, halb Skelett, mit Seelenglut im Auge ──
    public static Bitmap Knochenratte()
    {
        var s = new Sculpt(64, 64);
        var fur  = M("Neutral_1", "Tod_1", "Neutral_2", "Tod_2"); fur.TexAmp = 0.12; fur.Seed = 271;
        var bone = M("Neutral_3", "Neutral_5", "Neutral_6", "Neutral_7"); bone.Spec = 0.4;
        var tail = M("Haut_1", "Haut_2", "Haut_3");
        s.Path(1, tail, 0, 0, 18, 50, 1.6, 10, 52, 1.2, 4, 48, 0.8, 2, 42, 0.5);
        s.Tube(22, 52, 2.2, 20, 61, 1.6, 2, fur);
        s.Ellipsoid(29, 48, 12, 8, 6, fur);
        // freigelegte Rippen
        for (int k = 0; k < 4; k++) s.Tube(24 + k * 4, 42, 1.0, 25 + k * 4, 52, 0.8, 9, bone);
        s.Ellipsoid(44, 46, 6, 5, 10, bone);                           // Schädel
        s.Tube(47, 48, 2.6, 55, 50, 0.9, 11, bone);
        s.Ellipsoid(42, 41, 2.6, 3, 9, fur);                           // Ohr
        s.Tube(36, 52, 2.2, 39, 61, 1.6, 12, fur);
        s.Shade(); s.Map();
        s.Dot(46, 45, "Neutral_1"); s.Dot(47, 45, "Tod_6");
        s.Dot(53, 51, "Neutral_7"); s.Dot(51, 51, "Neutral_7");
        s.Outline();
        return s.ToBitmap();
    }
}
