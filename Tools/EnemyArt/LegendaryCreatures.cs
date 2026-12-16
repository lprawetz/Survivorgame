using System;
using System.Drawing;

// Sprites der Legendären Gegner (Tools/EnemyArt/Export-LegendaryFoes.ps1). Gleicher Aufbau wie die
// Synergie-Gegner (Creatures.cs): gewölbte Formen, Licht von oben links, Umriss Neutral_1, schauen nach rechts.
// Im Spiel doppelt so groß gezeigt – daher klare, große Formen und wenige, gezielte Details.
public static class LegendaryCreatures
{
    static Mat M(params string[] n) { return Sculpt.M(n); }

    // ─── Glutmaul, der Lavaspeier ───────────────────────────────────────
    // Riesige Basaltkröte mit glühenden Rissen, Vulkanzacken auf dem Rücken und Lava im Maul.
    public static Bitmap glutmaul()
    {
        var s = new Sculpt(64, 64);
        var basalt = M("Neutral_1", "Neutral_2", "Neutral_3", "Stein_1", "Neutral_4"); basalt.TexAmp = 0.14; basalt.TexScale = 0.5; basalt.Seed = 101;
        var lava   = M("Feuer_1", "Feuer_2", "Feuer_3", "Bernstein_4", "Bernstein_5"); lava.Emissive = true;
        var spike  = M("Neutral_1", "Neutral_2", "Neutral_3", "Neutral_4"); spike.Spec = 0.2;

        s.Tube(18, 50, 4.5, 14, 60, 3.0, 0, basalt);                 // hinteres Bein
        s.Tube(14, 60, 3.0, 9, 61, 1.6, 0, basalt);
        s.Group = s.NewGroup();
        s.Ellipsoid(29, 44, 22, 15, 6, basalt);                       // Körper
        s.Ellipsoid(44, 40, 13, 11, 10, basalt);                      // Kopf
        s.Group = -1;
        // Vulkanzacken
        double[,] sp = { { 14, 34, 18, 22 }, { 21, 31, 24, 18 }, { 29, 30, 31, 17 }, { 36, 31, 38, 22 } };
        for (int k = 0; k < sp.GetLength(0); k++)
            s.Tube(sp[k, 0], sp[k, 1], 3.4, sp[k, 2], sp[k, 3], 0.6, 4, spike, 0, 0.1);
        // Maul mit Lava
        s.Tube(46, 43, 2.2, 56, 42, 1.6, 16, lava);                  // offenes Maul (Spalt)
        s.Tube(47, 47, 3.2, 55, 46, 2.4, 15, basalt);                // Unterkiefer
        s.Tube(52, 48, 1.0, 52, 52, 0.6, 18, lava);                  // Lavatropfen
        // Vorderbein
        s.Path(14, basalt, 0.05, 0, 40, 50, 4.4, 44, 57, 3.4, 49, 61, 2.2);
        s.Shade();
        s.Bleed(52, 46, 14, 0.35);
        s.Map();
        // glühende Risse
        s.Line(16, 44, 24, 48, "Feuer_3", true); s.Line(24, 48, 30, 45, "Feuer_2", true);
        s.Line(30, 52, 36, 49, "Feuer_3", true); s.Line(38, 36, 42, 33, "Feuer_2", true);
        s.Dot(25, 47, "Bernstein_4"); s.Dot(35, 50, "Bernstein_4");
        s.Dot(47, 35, "Bernstein_5"); s.Dot(48, 35, "Bernstein_4"); s.Dot(47, 36, "Feuer_3");  // Auge
        s.Outline();
        return s.ToBitmap();
    }

    // ─── Rußhäuptling, Herr der Aschepfähle ─────────────────────────────
    // Kobold-Häuptling mit Ascheumhang und Krone aus verkohlten Pfählen; trägt einen glimmenden Riesenpfahl.
    public static Bitmap russhaeuptling()
    {
        var s = new Sculpt(64, 64);
        var skin  = M("Neutral_2", "Neutral_3", "Neutral_4", "Neutral_5"); skin.TexAmp = 0.08; skin.Seed = 111;
        var cloak = M("Neutral_1", "Neutral_2", "Stein_1", "Neutral_3"); cloak.TexAmp = 0.06; cloak.Seed = 113;
        var stake = M("Tiefbraun_1", "Neutral_1", "Erde_1", "Neutral_2"); stake.TexAmp = 0.1; stake.TexStretch = 4; stake.Seed = 115;
        var ember = M("Feuer_1", "Feuer_2", "Feuer_3", "Bernstein_4"); ember.Emissive = true;
        var paint = M("Gefahr_2", "Gefahr_3", "Gefahr_4");

        // Riesenpfahl auf dem Rücken
        s.Path(1, stake, 0, 0.1, 14, 62, 2.6, 18, 34, 2.8, 22, 8, 2.2);
        s.Ellipsoid(22, 7, 3, 3.4, 3, ember);
        // Beine
        s.Tube(28, 50, 2.6, 26, 61, 2.0, 4, skin);
        s.Tube(36, 50, 2.6, 39, 61, 2.0, 6, skin);
        // Umhang + Körper
        s.Poly(5, cloak, 0, -0.1, 0.2, 1.2, 0.5, 22, 30, 40, 30, 44, 52, 40, 50, 36, 55, 32, 50, 27, 55, 22, 50, 18, 52);
        s.Ellipsoid(32, 40, 8, 10, 8, skin);
        // Kopf mit langer Schnauze
        s.Ellipsoid(34, 24, 8, 7, 12, skin);
        s.Tube(38, 26, 4, 46, 27, 2.2, 13, skin);
        // Krone aus Pfählen
        double[] cx = { 28, 32, 36, 40 };
        for (int k = 0; k < cx.Length; k++)
            s.Tube(cx[k], 19, 1.5, cx[k] - 1 + k, 10 - (k % 2) * 3, 0.9, 10, stake);
        // Arm mit Keule
        s.Path(16, skin, 0, 0, 38, 34, 2.4, 44, 40, 2.0, 48, 38, 1.6);
        s.Tube(48, 46, 1.4, 50, 28, 2.4, 17, stake);
        s.Shade();
        s.Bleed(22, 7, 10, 0.3);
        s.Map();
        // Kriegsbemalung, Augen, Glut an Krone
        s.Line(31, 39, 35, 43, "Gefahr_3", true); s.Line(35, 39, 31, 43, "Gefahr_3", true);
        s.Dot(39, 23, "Bernstein_5"); s.Dot(40, 23, "Feuer_3");
        s.Dot(28, 11, "Feuer_3"); s.Dot(36, 11, "Feuer_3"); s.Dot(41, 8, "Bernstein_4"); s.Dot(50, 28, "Feuer_2");
        s.Outline();
        return s.ToBitmap();
    }

    // ─── Der Steinvater, Hüter der Grate ────────────────────────────────
    // Wuchtiger Steinkoloss mit Moospolstern auf den Schultern und einer Felsplatte als Schild.
    public static Bitmap steinvater()
    {
        var s = new Sculpt(64, 64);
        var rock = M("Neutral_2", "Neutral_3", "Stein_1", "Neutral_4", "Stein_2", "Neutral_5"); rock.TexAmp = 0.16; rock.TexScale = 0.4; rock.Seed = 121;
        var moss = M("Gras_1", "Gras_2", "Gras_3", "Gras_4"); moss.TexAmp = 0.14; moss.Seed = 123;
        var slab = M("Stein_1", "Stein_2", "Stein_3", "Neutral_5"); slab.TexAmp = 0.12; slab.Seed = 125;

        s.Tube(22, 46, 5, 20, 61, 4.2, 2, rock);
        s.Tube(36, 46, 5, 38, 61, 4.2, 4, rock);
        s.Path(3, rock, 0, 0, 18, 28, 5, 12, 40, 4.6, 12, 50, 4);    // ferner Arm
        s.Group = s.NewGroup();
        s.Ellipsoid(29, 34, 15, 14, 6, rock);                         // Rumpf
        s.Ellipsoid(31, 18, 7, 6, 10, rock);                          // Kopf, tief zwischen den Schultern
        s.Group = -1;
        s.Ellipsoid(19, 23, 7, 4, 9, moss);
        s.Ellipsoid(40, 23, 7, 4, 12, moss);
        // Felsplatte als Schild vorne
        s.Poly(16, slab, 0.05, 0.3, -0.05, 0, 0, 42, 22, 56, 26, 58, 46, 52, 56, 40, 52, 38, 34);
        s.Shade();
        s.Map();
        // Risse und Runen auf dem Schild, Augen
        s.Line(46, 28, 50, 38, "Neutral_3", true); s.Line(50, 38, 47, 46, "Neutral_3", true);
        s.Dot(49, 33, "Bernstein_4"); s.Dot(48, 41, "Bernstein_4");
        s.Dot(33, 17, "Bernstein_5"); s.Dot(36, 17, "Bernstein_5"); s.Dot(34, 17, "Bernstein_3");
        s.ShiftLine(24, 30, 28, 40, -1); s.ShiftLine(30, 42, 34, 48, -1);
        s.Outline();
        return s.ToBitmap();
    }

    // ─── Frostpanzer, Wächter des Eisbergs ──────────────────────────────
    // Schildkrötenartiger Koloss: Panzer aus Eisblöcken mit Kristallen, gedrungener Kopf mit Eisbart.
    public static Bitmap frostpanzer()
    {
        var s = new Sculpt(64, 64);
        var hide  = M("Kuehlgrau_1", "Kuehlgrau_2", "Kuehlgrau_3", "Wind_2"); hide.TexAmp = 0.1; hide.Seed = 131;
        var shell = M("Wasser_1", "Wasser_2", "Wasser_3", "Wasser_4", "Wind_3", "Wasser_6"); shell.Spec = 0.4; shell.TexAmp = 0.08; shell.Seed = 133;
        var ice   = M("Wasser_4", "Wasser_5", "Wasser_6", "Neutral_7"); ice.Spec = 0.6;

        s.Tube(18, 50, 4, 16, 61, 3.4, 2, hide);
        s.Tube(42, 50, 4, 45, 61, 3.4, 8, hide);
        s.Ellipsoid(30, 42, 21, 15, 6, shell);                        // Panzer
        double[,] cr = { { 18, 30, 15, 18 }, { 26, 28, 25, 14 }, { 34, 28, 36, 16 }, { 40, 32, 44, 22 } };
        for (int k = 0; k < cr.GetLength(0); k++)
            s.Tube(cr[k, 0], cr[k, 1], 3.2, cr[k, 2], cr[k, 3], 0.6, 8, ice, 0, 0.15);
        s.Ellipsoid(51, 42, 8, 7, 14, hide);                          // Kopf
        s.Tube(54, 47, 2.4, 56, 53, 0.8, 16, ice);                    // Eisbart
        s.Tube(51, 48, 2.0, 51, 54, 0.7, 16, ice);
        s.Tube(30, 55, 3.6, 30, 61, 3.2, 10, hide);                   // mittleres Bein
        s.Shade();
        s.Map();
        // Panzerfelder
        s.ShiftLine(14, 42, 46, 42, -1); s.ShiftLine(22, 34, 22, 54, -1); s.ShiftLine(34, 32, 34, 55, -1);
        s.Dot(54, 40, "Wasser_6"); s.Dot(55, 40, "Neutral_7"); s.Dot(54, 41, "Wasser_3");
        s.Outline();
        return s.ToBitmap();
    }

    // ─── Gezeitenmutter, Stimme der Brandung ────────────────────────────
    // Meereshexe mit Tanghaar und Muschelkrone; hält einen Korallenstab mit schwebender Wasserkugel.
    public static Bitmap gezeitenmutter()
    {
        var s = new Sculpt(64, 72);
        var skin  = M("Tuerkis_1", "Tuerkis_2", "Tuerkis_3", "Tuerkis_4"); skin.Seed = 141;
        var kelp  = M("Gras_1", "Gras_2", "Tuerkis_1", "Gras_3"); kelp.TexAmp = 0.1; kelp.TexStretch = 3; kelp.Seed = 143;
        var robe  = M("Wasser_1", "Wasser_2", "Wasser_3", "Wasser_4"); robe.TexAmp = 0.05; robe.Seed = 145;
        var coral = M("Gefahr_2", "Gefahr_3", "Gefahr_4", "Haut_3"); coral.Spec = 0.2;
        var shellM = M("Haut_2", "Haut_3", "Haut_4", "Neutral_7"); shellM.Spec = 0.4;
        var orb   = M("Wasser_4", "Wasser_5", "Wasser_6", "Neutral_7"); orb.Emissive = true;

        // Tanghaar hinten
        s.Path(2, kelp, 0, 0.1, 28, 14, 3, 22, 26, 3, 20, 40, 2.4, 18, 52, 1.4);
        s.Path(2, kelp, 0, 0.1, 31, 14, 3, 27, 30, 2.6, 26, 46, 1.6);
        // Robe, unten wellig
        s.Poly(4, robe, 0, -0.1, 0.25, 1.0, 0.6, 24, 26, 40, 26, 46, 48, 50, 66, 44, 64, 38, 68, 32, 64, 26, 68, 20, 64, 16, 66, 20, 48);
        s.Ellipsoid(32, 40, 10, 14, 6, robe);
        s.Ellipsoid(33, 17, 6.5, 7, 12, skin);                        // Kopf
        // Muschelkrone
        s.Ellipsoid(28, 10, 3, 3.6, 14, shellM); s.Ellipsoid(33, 8, 3.4, 4, 15, shellM); s.Ellipsoid(38, 10, 3, 3.6, 14, shellM);
        // Korallenstab mit Kugel
        s.Path(10, coral, 0, 0.1, 50, 70, 1.4, 49, 40, 1.5, 48, 20, 1.3, 50, 14, 1.0);
        s.Tube(48, 26, 0.9, 44, 22, 0.6, 11, coral); s.Tube(49, 30, 0.8, 54, 26, 0.5, 11, coral);
        s.Ellipsoid(51, 8, 4.4, 4.4, 20, orb);
        s.Path(18, skin, 0.05, 0, 40, 30, 3, 45, 36, 2.4, 48, 36, 1.8);   // Arm
        s.Shade();
        s.Bleed(51, 8, 14, 0.35);
        s.Map();
        s.Dot(36, 16, "Wasser_6"); s.Dot(37, 16, "Neutral_7");
        s.Line(30, 21, 36, 21, "Tuerkis_1", true);
        // Wassertropfen unter dem Saum
        int[,] drops = { { 22, 70 }, { 33, 70 }, { 44, 69 } };
        for (int k = 0; k < drops.GetLength(0); k++) s.Dot(drops[k, 0], drops[k, 1], "Wasser_5");
        s.Outline();
        return s.ToBitmap();
    }

    // ─── Die Moorhexe, Mutter der Irrlichter ────────────────────────────
    // Gebeugte Sumpfhexe mit spitzem, moosbewachsenem Hut; um sie kreisen grüne Irrlichter.
    public static Bitmap moorhexe()
    {
        var s = new Sculpt(64, 72);
        var rag   = M("Neutral_1", "Gras_1", "Neutral_2", "Gras_2", "Neutral_3"); rag.TexAmp = 0.1; rag.Seed = 151;
        var skin  = M("Gras_2", "Gras_3", "Gras_4", "Haut_2"); skin.Seed = 153;
        var hat   = M("Neutral_1", "Neutral_2", "Tod_1", "Neutral_3"); hat.TexAmp = 0.06; hat.Seed = 155;
        var moss  = M("Gras_2", "Gras_3", "Gras_4", "Gras_5"); moss.TexAmp = 0.12;
        var wisp  = M("Gras_4", "Gras_5", "Gras_6", "Gras_7"); wisp.Emissive = true;
        var wood  = M("Tiefbraun_1", "Erde_1", "Erde_2"); wood.TexStretch = 4; wood.TexAmp = 0.1;

        s.Path(3, wood, 0, 0, 14, 70, 1.3, 15, 40, 1.4, 13, 24, 1.2, 9, 20, 1.0);   // Krückstock hinten
        s.Poly(5, rag, 0, -0.1, 0.25, 1.3, 0.7, 22, 30, 40, 30, 46, 50, 48, 66, 42, 63, 37, 68, 31, 63, 25, 68, 20, 64, 18, 50);
        s.Group = s.NewGroup();
        s.Ellipsoid(32, 44, 11, 15, 6, rag);
        s.Ellipsoid(29, 33, 9, 8, 8, rag);                            // Buckel
        s.Group = -1;
        s.Ellipsoid(38, 27, 6, 6, 12, skin);                          // Kopf vorgebeugt
        s.Tube(42, 28, 2.2, 48, 31, 0.8, 13, skin);                   // Hakennase
        // Hut: Krempe + schiefer Spitzkegel
        s.Ellipsoid(36, 22, 12, 3, 14, hat);
        s.Path(15, hat, 0, 0.1, 35, 20, 6, 33, 12, 4, 28, 5, 2, 22, 3, 0.8);
        s.Ellipsoid(31, 19, 4, 2, 16, moss);
        s.Path(18, skin, 0, 0, 38, 36, 2.6, 44, 42, 2.0, 48, 40, 1.4);   // Arm, Krallenhand
        s.Ellipsoid(52, 38, 3.4, 3.4, 20, wisp);
        s.Ellipsoid(10, 46, 2.6, 2.6, 20, wisp);
        s.Ellipsoid(54, 56, 2.2, 2.2, 20, wisp);
        s.Shade();
        s.Bleed(52, 38, 12, 0.3);
        s.Map();
        s.Dot(41, 26, "Gras_7"); s.Dot(42, 26, "Gras_6");
        s.Dot(52, 38, "Gras_7"); s.Dot(10, 46, "Gras_7"); s.Dot(54, 56, "Gras_7");
        s.Outline();
        return s.ToBitmap();
    }

    // ─── Sandspeier, Plage der Dünen ────────────────────────────────────
    // Langgestreckte Wüstenechse mit Stachelkragen und Sandkruste; reißt das Maul zum Speien auf.
    public static Bitmap sandspeier()
    {
        var s = new Sculpt(64, 64);
        var scale = M("Erde_2", "Erde_3", "Erde_4", "Erde_5", "Haut_4"); scale.TexAmp = 0.14; scale.TexScale = 0.6; scale.Seed = 161;
        var belly = M("Erde_4", "Erde_5", "Haut_4", "Neutral_7");
        var frill = M("Gefahr_1", "Feuer_1", "Feuer_2", "Bernstein_2", "Bernstein_3"); frill.TexAmp = 0.06;
        var spike = M("Neutral_4", "Neutral_5", "Neutral_6", "Neutral_7"); spike.Spec = 0.3;

        s.Path(2, scale, 0, 0.1, 22, 46, 4.4, 12, 50, 3.4, 4, 46, 2.0, 2, 40, 1.0);   // Schwanz
        s.Tube(22, 50, 3, 18, 60, 2.4, 3, scale);
        s.Group = s.NewGroup();
        s.Ellipsoid(30, 46, 13, 9, 6, scale);
        s.Ellipsoid(44, 40, 8, 7, 9, scale);
        s.Group = -1;
        // Kragen hinter dem Kopf
        s.Poly(8, frill, 0, -0.2, -0.1, 0, 0, 38, 30, 42, 22, 46, 26, 50, 22, 52, 32, 46, 38, 40, 38);
        s.Ellipsoid(50, 40, 6, 5, 12, scale);                         // Kopf
        s.Tube(53, 43, 3.6, 59, 46, 1.4, 13, belly);                  // Unterkiefer, offen
        s.Tube(53, 38, 3.4, 60, 38, 1.4, 13, scale);
        double[] dx = { 18, 24, 30, 36 };
        for (int k = 0; k < dx.Length; k++) s.Tube(dx[k], 38, 1.6, dx[k] + 1, 32, 0.4, 7, spike);
        s.Tube(38, 50, 3, 42, 60, 2.4, 12, scale);
        s.Ellipsoid(30, 51, 9, 3, 10, belly);
        s.Shade();
        s.Map();
        s.Dot(51, 37, "Bernstein_5"); s.Dot(52, 37, "Neutral_1");
        s.Dot(57, 42, "Gefahr_3"); s.Dot(58, 43, "Gefahr_3");
        s.Outline();
        return s.ToBitmap();
    }

    // ─── Sturmkobold, Dieb der Winde ────────────────────────────────────
    // Drahtiger Kobold mit knisterndem Blitzhaar, zerfetztem Umhang und einem prall gefüllten Windsack.
    public static Bitmap sturmkobold()
    {
        var s = new Sculpt(64, 64);
        var skin  = M("Kuehlgrau_1", "Kuehlgrau_2", "Kuehlgrau_3", "Wind_2"); skin.Seed = 171;
        var cape  = M("Wasser_1", "Wasser_2", "Wind_1", "Wasser_3"); cape.TexAmp = 0.06; cape.Seed = 173;
        var sack  = M("Erde_2", "Erde_3", "Erde_4", "Haut_3"); sack.TexAmp = 0.1; sack.Seed = 175;
        var bolt  = M("Wind_2", "Wind_3", "Wind_4", "Neutral_7"); bolt.Emissive = true;

        s.Ellipsoid(16, 34, 10, 11, 2, sack);                         // Windsack auf dem Rücken
        s.Tube(16, 22, 2.4, 18, 25, 1.4, 3, sack);
        s.Poly(4, cape, 0, -0.1, 0.2, 1.4, 0.8, 24, 28, 38, 28, 42, 44, 38, 42, 35, 48, 30, 43, 26, 48, 20, 44);
        s.Tube(30, 44, 2.0, 26, 54, 1.6, 5, skin); s.Tube(26, 54, 1.6, 30, 61, 1.2, 5, skin);
        s.Tube(35, 44, 2.0, 40, 53, 1.6, 7, skin); s.Tube(40, 53, 1.6, 44, 60, 1.2, 7, skin);
        s.Ellipsoid(32, 36, 7, 9, 8, skin);
        s.Ellipsoid(36, 22, 7, 6, 12, skin);                          // Kopf
        s.Tube(40, 22, 3, 48, 20, 1.2, 13, skin);                     // spitze Schnauze
        s.Tube(32, 18, 1.4, 26, 10, 0.5, 11, skin);                   // Ohr
        // Blitzhaar
        s.Path(14, bolt, 0, 0, 34, 16, 1.6, 31, 9, 1.2, 35, 6, 1.0, 32, 0, 0.5);
        s.Path(14, bolt, 0, 0, 38, 16, 1.4, 41, 9, 1.0, 39, 6, 0.8, 43, 1, 0.4);
        s.Path(18, skin, 0, 0, 38, 32, 2.0, 44, 36, 1.6, 50, 32, 1.2);   // Arm
        s.Shade();
        s.Bleed(36, 8, 14, 0.3);
        s.Map();
        s.Dot(41, 20, "Wind_4"); s.Dot(42, 20, "Neutral_7");
        s.Line(50, 32, 54, 28, "Wind_4", false); s.Line(54, 28, 52, 26, "Wind_4", false); s.Line(52, 26, 57, 22, "Neutral_7", false);
        s.Line(12, 28, 20, 38, "Erde_2", true);                       // Naht am Sack
        s.Outline();
        return s.ToBitmap();
    }

    // ─── Knochenfürst, Herr des Drachenfriedhofs ────────────────────────
    // Gerippe in Fürstenrobe mit einem Drachenschädel als Helm und einem Zepter aus Wirbelknochen.
    public static Bitmap knochenfuerst()
    {
        var s = new Sculpt(64, 72);
        var robe  = M("Tod_1", "Tod_2", "Tod_3", "Tod_4"); robe.TexAmp = 0.05; robe.Seed = 181;
        var trim  = M("Bernstein_1", "Bernstein_2", "Bernstein_3", "Bernstein_4"); trim.Spec = 0.4;
        var bone  = M("Neutral_3", "Neutral_5", "Neutral_6", "Neutral_7"); bone.Spec = 0.45;
        var flame = M("Tod_3", "Tod_4", "Tod_5", "Tod_6", "Neutral_7"); flame.Emissive = true;

        // Drachenhörner hinten
        s.Path(2, bone, 0, 0.15, 28, 10, 2.2, 22, 4, 1.4, 16, 2, 0.6);
        s.Path(3, bone, 0, 0.15, 36, 10, 2.2, 40, 3, 1.4, 46, 0, 0.6);
        s.Poly(4, robe, 0, -0.1, 0.25, 1.0, 0.6, 20, 26, 44, 26, 48, 46, 52, 68, 12, 68, 16, 46);
        s.Ellipsoid(32, 40, 12, 15, 6, robe);
        s.Ellipsoid(32, 25, 14, 6, 10, trim);                         // Kragen
        // Drachenschädelhelm mit langer Schnauze
        s.Ellipsoid(32, 15, 8, 7.5, 14, bone);
        s.Tube(36, 17, 5, 46, 19, 2.6, 15, bone);
        s.Path(18, bone, 0.05, 0, 38, 30, 3, 44, 36, 2.4, 48, 38, 1.6);   // Arm
        // Zepter aus Wirbeln mit Seelenflamme
        for (int k = 0; k < 7; k++) s.Ellipsoid(50, 66 - k * 7, 1.8, 2.6, 12, bone);
        s.Path(20, flame, -0.05, 0.15, 50, 18, 3.4, 50, 12, 2.4, 51, 7, 1.2, 52, 3, 0.5);
        s.Shade();
        s.Bleed(50, 12, 16, 0.3);
        s.Map();
        s.Dot(34, 15, "Tiefbraun_1"); s.Dot(35, 15, "Tod_6"); s.Dot(34, 16, "Tiefbraun_1");
        s.Line(38, 20, 45, 21, "Neutral_3", true);
        s.Dot(40, 21, "Neutral_7"); s.Dot(43, 21, "Neutral_7");
        s.Line(20, 50, 44, 50, "Bernstein_2", true);                  // Saumborte
        s.Outline();
        return s.ToBitmap();
    }

    // ─── Frostrufer, Stimme der Eiswüste ────────────────────────────────
    // Verhüllter Eisschamane mit Eiskranz aus Zacken; ein Kristall schwebt über seinem Stab.
    public static Bitmap frostrufer()
    {
        var s = new Sculpt(64, 72);
        var robe  = M("Wasser_1", "Kuehlgrau_1", "Kuehlgrau_2", "Kuehlgrau_3", "Wind_2"); robe.TexAmp = 0.06; robe.Seed = 191;
        var fur   = M("Neutral_5", "Neutral_6", "Wind_3", "Neutral_7"); fur.TexAmp = 0.16; fur.TexScale = 0.7; fur.Seed = 193;
        var ice   = M("Wasser_4", "Wasser_5", "Wasser_6", "Neutral_7"); ice.Spec = 0.6;
        var glow  = M("Wasser_5", "Wasser_6", "Wind_4", "Neutral_7"); glow.Emissive = true;
        var hollow = M("Neutral_1", "Wasser_1");
        var wood  = M("Neutral_2", "Kuehlgrau_1", "Kuehlgrau_2"); wood.TexStretch = 4; wood.TexAmp = 0.1;

        s.Poly(4, robe, 0, -0.1, 0.25, 1.1, 0.6, 22, 26, 42, 26, 47, 46, 50, 66, 44, 64, 38, 68, 32, 64, 26, 68, 20, 64, 14, 66, 17, 46);
        s.Ellipsoid(32, 40, 10, 14, 6, robe);
        s.Ellipsoid(32, 26, 13, 6, 10, fur);                          // Pelzkragen
        s.Ellipsoid(33, 17, 8, 8, 12, robe);                          // Kapuze
        s.Ellipsoid(36, 18, 5, 5.5, 16, hollow);
        double[,] cr = { { 26, 11, 24, 3 }, { 31, 9, 31, 0 }, { 36, 9, 38, 1 }, { 40, 12, 44, 5 } };
        for (int k = 0; k < cr.GetLength(0); k++) s.Tube(cr[k, 0], cr[k, 1], 1.6, cr[k, 2], cr[k, 3], 0.4, 14, ice);
        s.Path(12, wood, 0, 0, 50, 70, 1.3, 49, 40, 1.4, 49, 18, 1.2);
        s.Path(18, robe, 0.05, 0, 40, 30, 3.2, 45, 36, 2.6, 48, 37, 2.0);
        // schwebender Kristall
        s.Poly(20, glow, 0, -0.3, -0.2, 0, 0, 49, 4, 53, 10, 49, 16, 45, 10);
        s.Shade();
        s.Bleed(49, 10, 16, 0.35);
        s.Map();
        s.Dot(36, 18, "Wasser_6"); s.Dot(39, 18, "Wasser_6");
        int[,] flakes = { { 20, 70 }, { 30, 70 }, { 41, 70 }, { 56, 14 }, { 42, 6 } };
        for (int k = 0; k < flakes.GetLength(0); k++) s.Dot(flakes[k, 0], flakes[k, 1], k % 2 == 0 ? "Neutral_7" : "Wind_3");
        s.Outline();
        return s.ToBitmap();
    }
}
