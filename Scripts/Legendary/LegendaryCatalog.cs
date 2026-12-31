using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Legendary
{
    /// <summary>Ein Bruchstück einer legendären Waffe (Index 1–3: Kopf/Klinge, Mitte, Griff).</summary>
    public sealed record Fragment(string Id, string Name, string Part, int Index, string WeaponId, string Source)
    {
        public Weapon Weapon => LegendaryCatalog.Weapon(WeaponId);
        public string IconPath => $"res://Assets/UI/Items/Legendary/{Weapon.IconName}_Frag{Index}.png";
    }

    /// <summary>
    /// Eine legendäre Waffe: ersetzt die Starterattacke ihres Charakters durch eine Variante und
    /// gibt zwei Boni. Die Boni sind Schlüssel des Skilltree-Systems (SkillTreeBonuses) bzw. eigene
    /// „w:“-Schlüssel, die Traits und Fähigkeiten abfragen. Entwurf: Docs/Legendaere_Waffen.md.
    /// </summary>
    public sealed record Weapon(
        string Id, string Name, string Title, string CharacterId, string Style, string Lore,
        string StarterName, string StarterDescription, string[] BonusTexts,
        (string Key, float Value)[] Bonuses, Color Accent, string IconName, Fragment[] Fragments)
    {
        public string FullName => $"{Name}, {Title}";
        public string IconPath => $"res://Assets/UI/Items/Legendary/{IconName}.png";
    }

    /// <summary>
    /// Legendärer Gegner: hat feste Orte auf der Karte (aus dem Seed), wird beim Entdecken
    /// eingetragen und kehrt einige geschaffte Runden nach seiner Niederlage zurück.
    /// Vorläufig eine stark vergrößerte, eingefärbte Version eines Synergie-Gegners.
    /// </summary>
    public sealed record Foe(
        string Id, string Name, string Title, BiomeType[] Biomes, string ScenePath, Color Tint,
        string BodyFragmentId, string Lore)
    {
        public string FullName => $"{Name}, {Title}";
    }

    public static class LegendaryCatalog
    {
        // Akzentfarben aus der Palette
        private static readonly Color Fire  = new("EA7105"); // Feuer_3
        private static readonly Color Lava  = new("E7A203"); // Bernstein_3
        private static readonly Color Water = new("2279DC"); // Wasser_4
        private static readonly Color Storm = new("B5D4DB"); // Wind_3
        private static readonly Color Death = new("9B2F9D"); // Tod_4

        public static readonly Weapon[] Weapons =
        {
            new("vaelithra", "Vaelithra", "Zepter der Letzten Sonne", "Esmeralda", "Brand und Flächen",
                "Als die Sonnenkönigin fiel, zerbrach ihr Zepter in drei Teile. Man sagt, die Krone glüht bis heute.",
                "Sonnenfunke",
                "Feuerball, der beim Einschlag eine Glutlache hinterlässt (2 s, setzt Brand). Direktschaden −15 %.",
                new[] { "Brand-Stapel verursachen +20 % Schaden.", "Die Glut-Explosion löst einen Stapel früher aus." },
                new[] { ("w:burn_dmg", 0.2f), ("w:glut_early", 1f) }, Fire, "Vaelithra",
                new[]
                {
                    new Fragment("vaelithra_1", "Sonnenkrone", "Kopf mit Glutjuwel", 1, "vaelithra", "Legendärer Gegner im Vulkan"),
                    new Fragment("vaelithra_2", "Glutader",    "Schaftstück",        2, "vaelithra", "Legendärer Gegner in der Ascheebene"),
                    new Fragment("vaelithra_3", "Aschegriff",  "Griff",              3, "vaelithra", "Esmeraldas Grab"),
                }),
            new("grollmund", "Grollmund", "Hammer des Bergkönigs", "Rusk", "Tank, Stillstehen, Kontrolle",
                "Der Bergkönig schlug damit Täler in die Welt. Im Kopf schläft noch ein Grollen.",
                "Grollschlag",
                "Der Stein schlägt als Fels ein: Schockwelle (70 % Schaden), Getroffene 0,5 s betäubt (Bosse nicht). Abklingzeit +40 %.",
                new[] { "Steinhaut baut sich 30 % schneller auf.", "Bei voller Steinhaut +10 % Schadensreduktion." },
                new[] { ("t:stone_build", 0.3f), ("w:stone_full_dr", 0.1f) }, Lava, "Grollmund",
                new[]
                {
                    new Fragment("grollmund_1", "Grollkopf",   "Hammerkopf mit Lavarune", 1, "grollmund", "Legendärer Gegner im Gebirge"),
                    new Fragment("grollmund_2", "Runenstiel",  "Schaftstück",             2, "grollmund", "Legendärer Gegner am Eisberg"),
                    new Fragment("grollmund_3", "Wurzelknauf", "Griff",                   3, "grollmund", "Rusks Grab"),
                }),
            new("nerys", "Nerys", "Dreizack der Ersten Flut", "Thalira", "Kontrolle und Gruppenunterstützung",
                "Mit Nerys rief die erste Hüterin das Meer an Land. Die Perle im Schaft singt bei Flut.",
                "Gezeitenstoß",
                "Ein Wasserstrahl in einer Linie durchschlägt alle Gegner, schiebt sie zurück und macht sie nass. 80 % Schaden.",
                new[] { "Nasse Gegner erleiden +15 % Schaden von allen Spielern.", "Die Flut dauert 30 % länger." },
                new[] { ("w:wet_vuln", 0.15f), ("w:flood_dur", 0.3f) }, Water, "Nerys",
                new[]
                {
                    new Fragment("nerys_1", "Gezeitenspitze", "Dreizackkopf mit Wasserjuwel", 1, "nerys", "Legendärer Gegner an See- und Meeresufern"),
                    new Fragment("nerys_2", "Perlenschaft",   "Schaftstück",                  2, "nerys", "Legendärer Gegner im Sumpf"),
                    new Fragment("nerys_3", "Muschelknauf",   "Griff",                        3, "nerys", "Thaliras Grab"),
                }),
            new("himmelsriss", "Himmelsriss", "Bogen des Ewigen Sturms", "Vehyr", "Krits und Bewegung",
                "Wer die Sehne spannt, hört den Wind von morgen. Sie riss, als der Sturm verstummte.",
                "Sturmsalve",
                "Drei Pfeile im Fächer mit je 45 % Schaden, Durchschlag bleibt. Aus der Nähe treffen alle drei.",
                new[] { "Krit-Schaden +25 %.", "Bei vollem Rückenwind laufen Abklingzeiten 10 % schneller ab." },
                new[] { ("g:critdmg", 0.25f), ("w:wind_haste", 0.1f) }, Storm, "Himmelsriss",
                new[]
                {
                    new Fragment("himmelsriss_1", "Oberer Sturmarm",  "oberer Wurfarm",       1, "himmelsriss", "Legendärer Gegner in der Wüste"),
                    new Fragment("himmelsriss_2", "Sturmauge",        "Griff mit Sturmjuwel", 2, "himmelsriss", "Legendärer Gegner auf der Hochweide"),
                    new Fragment("himmelsriss_3", "Unterer Sturmarm", "unterer Wurfarm",      3, "himmelsriss", "Vehyrs Grab"),
                }),
            new("letzteernte", "Die Letzte Ernte", "Sense des Schnitters", "Morvaine", "Nahkampf-Schnitter, Hinrichtung",
                "Sie mäht nicht Korn, sondern Zeit. Jeder Schnitt ist ein Ende.",
                "Seelenschnitt",
                "Sensenhieb im Halbkreis (140 % Schaden). Gegner unter 8 % Leben werden hingerichtet, jeder Kill gibt eine Seele. Nur Nahkampf.",
                new[] { "+1 Diener bei der Seelenernte.", "Die Seelensturm-Schwelle sinkt um 10 %." },
                new[] { ("ab:mor_seelenernte:cnt", 1f), ("t:soul_thr", 0.1f) }, Death, "LetzteErnte",
                new[]
                {
                    new Fragment("letzteernte_1", "Mondsichel",    "Sensenblatt",              1, "letzteernte", "Legendärer Gegner im Drachenfriedhof"),
                    new Fragment("letzteernte_2", "Knochenschaft", "Schaftstück mit Griffholz", 2, "letzteernte", "Legendärer Gegner in der Eiswüste"),
                    new Fragment("letzteernte_3", "Totenknauf",    "Griff mit Knochenknauf",    3, "letzteernte", "Morvaines Grab"),
                }),
        };

        private const string Spitter = "res://Scenes/World/Enemies/Stachelspucker.tscn";
        private const string Carrier = "res://Scenes/World/Enemies/Pfahltraeger.tscn";
        private const string Shield  = "res://Scenes/World/Enemies/Borkenwaechter.tscn";
        private const string Healer  = "res://Scenes/World/Enemies/Moosmutter.tscn";
        private const string Necro   = "res://Scenes/World/Enemies/Knochenrufer.tscn";

        public static readonly Foe[] Foes =
        {
            new("glutmaul", "Glutmaul", "der Lavaspeier", new[] { BiomeType.Volcano, BiomeType.ScarredSlope }, Spitter,
                new Color(1.25f, 0.62f, 0.35f), "vaelithra_1", "Schläft im Krater und spuckt Glut, wenn jemand die Sonnenkrone sucht."),
            new("russhaeuptling", "Rußhäuptling", "Herr der Aschepfähle", new[] { BiomeType.AshPlain, BiomeType.AshSnowSlope }, Carrier,
                new Color(0.72f, 0.66f, 0.66f), "vaelithra_2", "Seine Pfähle stehen überall in der Asche. Einer davon war einmal ein Zepter."),
            new("steinvater", "Der Steinvater", "Hüter der Grate", new[] { BiomeType.Mountains }, Shield,
                new Color(0.82f, 0.78f, 0.7f), "grollmund_1", "So alt wie das Gebirge. In seinem Panzer steckt ein Hammerkopf."),
            new("frostpanzer", "Frostpanzer", "Wächter des Eisbergs", new[] { BiomeType.IceMountain, BiomeType.GlacierShore }, Shield,
                new Color(0.72f, 0.88f, 1.15f), "grollmund_2", "Eingefroren, bis jemand nach dem Runenstiel greift."),
            new("gezeitenmutter", "Gezeitenmutter", "Stimme der Brandung", new[] { BiomeType.FrostCoast, BiomeType.Island }, Healer,
                new Color(0.6f, 0.82f, 1.15f), "nerys_1", "Sie singt mit der Flut. Wer sie unterbricht, hört die Perle antworten."),
            new("moorhexe", "Die Moorhexe", "Mutter der Irrlichter", new[] { BiomeType.Swamp, BiomeType.WetMeadow }, Healer,
                new Color(0.85f, 1.05f, 0.75f), "nerys_2", "Heilt alles, was im Moor kriecht – auch die, die du gerade erschlagen hast."),
            new("sandspeier", "Sandspeier", "Plage der Dünen", new[] { BiomeType.Desert, BiomeType.SemiDesert }, Spitter,
                new Color(1.15f, 1.0f, 0.75f), "himmelsriss_1", "Seine Stacheln fliegen weiter als jeder Pfeil. Fast jeder."),
            new("sturmkobold", "Sturmkobold", "Dieb der Winde", new[] { BiomeType.Highland, BiomeType.ColdSteppe }, Carrier,
                new Color(0.88f, 0.96f, 1.15f), "himmelsriss_2", "Hat das Sturmauge gestohlen und lacht seitdem mit dem Wind."),
            new("knochenfuerst", "Knochenfürst", "Herr des Drachenfriedhofs", new[] { BiomeType.DragonGraveyard, BiomeType.Forest }, Necro,
                new Color(1.0f, 0.9f, 1.1f), "letzteernte_1", "Ruft die Knochen der Drachen. Die Mondsichel trägt er als Krone."),
            new("frostrufer", "Frostrufer", "Stimme der Eiswüste", new[] { BiomeType.IceWaste, BiomeType.FrozenWater }, Necro,
                new Color(0.75f, 0.9f, 1.2f), "letzteernte_2", "Wo er geht, erstarren die Toten – und stehen wieder auf."),
        };

        // ─── Abfragen ─────────────────────────────────────────────────────

        private static Dictionary<string, Fragment> _fragments;

        public static IEnumerable<Fragment> AllFragments
        {
            get { foreach (var w in Weapons) foreach (var f in w.Fragments) yield return f; }
        }

        public static Weapon Weapon(string id)
        {
            foreach (var w in Weapons) if (w.Id == id) return w;
            return null;
        }

        public static Fragment Fragment(string id)
        {
            if (_fragments == null)
            {
                _fragments = new Dictionary<string, Fragment>();
                foreach (var f in AllFragments) _fragments[f.Id] = f;
            }
            return id != null && _fragments.TryGetValue(id, out var frag) ? frag : null;
        }

        public static Foe Foe(string id)
        {
            foreach (var f in Foes) if (f.Id == id) return f;
            return null;
        }

        /// <summary>Haust in Welten aus Flussgebieten an den Ufern von Seen und Meer (dort gibt es weder Frostküste noch Inseln).</summary>
        public const string ShoreFoe = "gezeitenmutter";

        /// <summary>Legendärer Gegner, der in diesem Biom haust (null = keiner).</summary>
        public static Foe FoeForBiome(BiomeType biome)
        {
            foreach (var f in Foes)
                if (System.Array.IndexOf(f.Biomes, biome) >= 0) return f;
            return null;
        }

        /// <summary>Alle Waffen eines Charakters (vorerst eine).</summary>
        public static List<Weapon> ForCharacter(string characterId)
        {
            var list = new List<Weapon>();
            foreach (var w in Weapons) if (w.CharacterId == characterId) list.Add(w);
            return list;
        }

        /// <summary>Bruchstück aus dem Grab eines Helden (immer das dritte, der Griff).</summary>
        public static Fragment TombFragment(string characterId)
        {
            foreach (var w in Weapons)
                if (w.CharacterId == characterId) return w.Fragments[2];
            return null;
        }
    }
}
