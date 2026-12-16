using System.Collections.Generic;
using SurvivorGame.Characters;

namespace SurvivorGame.Progression
{
    /// <summary>
    /// Ein Knoten im Skilltree. Rang n kostet <see cref="BaseCost"/> × n Erinnerungen (steigend) und
    /// addiert die Effekte einmal (Effektwert × Rang).
    ///
    /// Effekt-Schlüssel (von <see cref="SkillTreeBonuses"/> ausgewertet):
    ///   ab:&lt;fähigkeit&gt;:dmg|cnt|rad|dur|prc|cd|ext   Fähigkeitswerte (* = alle Fähigkeiten)
    ///       dmg/rad/dur/ext = Prozent (0.1 = +10 %), cnt/prc = absolut, cd = Prozent kürzer
    ///   attr:&lt;Attribut&gt; | attr:main                 Attributpunkte zu Rundenbeginn
    ///   g:crit | g:critdmg | g:elite | g:dr | g:gold | g:mat | g:reroll   allgemeine Werte
    ///   g:dodge_cd (Prozent kürzer) | g:dodge_dmg (Schaden kurz nach dem Ausweichen)
    ///   t:...                                            Merkmal des Charakters
    ///   ks:...                                           Schlussstein (Regeländerung)
    /// </summary>
    public class SkillNode
    {
        public string Id;
        public string Name;
        public string Description;   // pro Rang formuliert
        public int    Branch;        // 0 = Stamm, 1–3 = Äste
        public int    Tier;          // 0 = Stamm, 1–3 = Stufe im Ast, 4 = Schlussstein
        public int    MaxRank;
        public int    BaseCost;

        /// <summary>Kosten des Rangs <paramref name="rank"/> (1-basiert): steigt mit jedem Rang.</summary>
        public int CostOfRank(int rank) => BaseCost * rank;
        /// <summary>Summe aller Ränge 1 bis <paramref name="rank"/>.</summary>
        public int CostUpTo(int rank) => BaseCost * rank * (rank + 1) / 2;
        public (string Key, float PerRank)[] Effects;

        public bool IsKeystone => Tier == 4;
    }

    public class SkillTreeDef
    {
        public string   CharacterId;
        public string[] BranchNames = new string[4];   // [0] = Stamm
        public string[] BranchThemes = new string[4];
        public readonly List<SkillNode> Nodes = new();

        public SkillNode Find(string id) => Nodes.Find(n => n.Id == id);
    }

    /// <summary>
    /// Alle Skilltrees (Alpha). Aufbau pro Charakter:
    ///   Stamm (für alle gleich, frei wählbar) + 3 Äste mit je
    ///   2 Knoten Stufe 1 · 2 Knoten Stufe 2 · 1 Knoten Stufe 3 · 1 Schlussstein.
    /// Stufen werden über Punkte im selben Ast freigeschaltet (<see cref="TierRequirement"/>).
    /// Nur ein Schlussstein pro Charakter.
    /// </summary>
    public static class SkillTreeCatalog
    {
        /// <summary>Erinnerungen, die im Ast schon ausgegeben sein müssen, um eine Stufe zu öffnen.</summary>
        public static int TierRequirement(int tier) => tier switch { 2 => 15, 3 => 45, 4 => 90, _ => 0 };

        /// <summary>Grundkosten (Rang 1) je Stufe. Ausgelegt auf ~50+ Runden pro vollem Baum.</summary>
        public static int CostForTier(int tier) => tier switch { 0 => 3, 1 => 3, 2 => 6, 3 => 10, _ => 30 };

        private static readonly Dictionary<string, SkillTreeDef> _trees = new();

        public static SkillTreeDef For(string characterId)
        {
            if (_trees.Count == 0) Build();
            return _trees.TryGetValue(characterId, out var t) ? t : null;
        }

        /// <summary>Summe aller Kosten eines vollen Baums (ein Schlussstein).</summary>
        public static int FullCost(SkillTreeDef t)
        {
            int sum = 0, ks = 0;
            foreach (var n in t.Nodes)
                if (n.IsKeystone) ks = n.CostUpTo(1);
                else sum += n.CostUpTo(n.MaxRank);
            return sum + ks;
        }

        // ─── Aufbau ───────────────────────────────────────────────────────

        private static SkillTreeDef _t;

        private static void Node(int branch, int tier, string id, string name, int maxRank, string desc,
                                 params (string, float)[] effects)
        {
            _t.Nodes.Add(new SkillNode
            {
                Id = id, Name = name, Description = desc, Branch = branch, Tier = tier,
                MaxRank = maxRank, BaseCost = CostForTier(tier), Effects = effects,
            });
        }

        private static void Keystone(int branch, string id, string name, string desc, params (string, float)[] effects) =>
            Node(branch, 4, id, name, 1, desc, effects);

        private static void Begin(string characterId, string mainAttrName,
                                  string b1, string t1, string b2, string t2, string b3, string t3)
        {
            _t = new SkillTreeDef { CharacterId = characterId };
            _t.BranchNames  = new[] { "Wurzeln", b1, b2, b3 };
            _t.BranchThemes = new[] { "Allgemein, für jeden Spielstil", t1, t2, t3 };
            _trees[characterId] = _t;

            // Stamm – bei allen gleich
            Node(0, 0, "st_fokus",    "Fokus",       5, $"+1 {mainAttrName} zu Rundenbeginn",          ("attr:main", 1f));
            Node(0, 0, "st_zaeh",     "Zähigkeit",   5, "+1 Konstitution zu Rundenbeginn",             ("attr:Constitution", 1f));
            Node(0, 0, "st_wanderer", "Wanderer",    3, "+1 Beweglichkeit zu Rundenbeginn",                 ("attr:Endurance", 1f));
            Node(0, 0, "st_goldader", "Goldader",    5, "+5 % Gold",                                   ("g:gold", 0.05f));
            Node(0, 0, "st_sammler",  "Sammler",     3, "+20 % Materialfunde",                         ("g:mat", 0.2f));
            Node(0, 0, "st_glueck",   "Glückspilz",  2, "1× kostenlos „Neu würfeln“ pro Runde",        ("g:reroll", 1f));
            Node(0, 0, "st_leichtfuss", "Leichtfuß", 3, "Ausweichen −6 % Abklingzeit",                 ("g:dodge_cd", 0.06f));
            Node(0, 0, "st_nachhall",   "Nachhall",  2, "2 s nach dem Ausweichen +8 % Fähigkeitsschaden", ("g:dodge_dmg", 0.08f));
        }

        private static void Build()
        {
            // ═══ Esmeralda – Glut ═══
            Begin("Esmeralda", "Intelligenz",
                "Flächenbrand", "Brand und Ketten-Explosionen",
                "Funkenflug",   "Projektile und Abklingzeit",
                "Flammenherz",  "Nahkampf, Aura und Überleben");

            Node(1, 1, "esm_schwelbrand", "Schwelbrand", 5, "Glut-Explosion +6 % Fläche",                      ("t:glut_rad", 0.06f));
            Node(1, 1, "esm_saatkorn",    "Saatkorn",    5, "Glutsaat +6 % Schaden, +1 Samen je 2 Ränge",       ("ab:esm_glutsaat:dmg", 0.06f), ("ab:esm_glutsaat:cnt", 0.5f));
            Node(1, 2, "esm_lauffeuer",   "Lauffeuer",   2, "Glut-Explosion setzt +1 Brand-Stapel bei Nachbarn", ("t:glut_spread", 1f));
            Node(1, 2, "esm_glutregen",   "Glutregen",   3, "Funkenregen +1 Einschlag, brennender Boden +10 % Dauer", ("ab:esm_funkenregen:cnt", 1f), ("ab:esm_funkenregen:dur", 0.1f));
            Node(1, 3, "esm_glutkern",    "Glutkern",    3, "Glut-Explosion +15 % Schaden",                     ("t:glut_dmg", 0.15f));
            Keystone(1, "esm_ks_brunst",  "Feuersbrunst",
                "Gegner explodieren schon bei 4 Brand-Stapeln. Direktschaden aller Fähigkeiten −15 %.",
                ("ks:feuersbrunst", 1f), ("ab:*:dmg", -0.15f));

            Node(2, 1, "esm_flammenzunge", "Flammenzunge",   5, "Feuerball +6 % Schaden",                       ("ab:esm_feuerball:dmg", 0.06f));
            Node(2, 1, "esm_federkiel",    "Federkiel",      5, "Phönixfeder +8 % Schaden, +5 % Reichweite",     ("ab:esm_phoenixfeder:dmg", 0.08f), ("ab:esm_phoenixfeder:rad", 0.05f));
            Node(2, 2, "esm_zwillingsfunke","Zwillingsfunke",2, "Feuerball +1 Projektil",                        ("ab:esm_feuerball:cnt", 1f));
            Node(2, 2, "esm_federsturm",   "Federsturm",     2, "Phönixfeder +1 Feder",                          ("ab:esm_phoenixfeder:cnt", 1f));
            Node(2, 3, "esm_hitzeflimmern","Hitzeflimmern",  3, "Alle Fähigkeiten −4 % Abklingzeit",             ("ab:*:cd", 0.04f));
            Keystone(2, "esm_ks_funken",   "Funkenspalter",
                "Tötet ein Feuerball einen Gegner, springen 2 Funken (50 % Schaden) auf Gegner in der Nähe.",
                ("ks:funkenspalter", 1f));

            Node(3, 1, "esm_kronenglanz",  "Kronenglanz",    5, "Kronenflammen +8 % Schaden",                    ("ab:esm_kronenflammen:dmg", 0.08f));
            Node(3, 1, "esm_gluehaut",     "Glühende Haut",  5, "+1 Konstitution zu Rundenbeginn",               ("attr:Constitution", 1f));
            Node(3, 2, "esm_sonnenkranz",  "Sonnenkranz",    2, "Kronenflammen +1 Flamme",                       ("ab:esm_kronenflammen:cnt", 1f));
            Node(3, 2, "esm_drachenlunge", "Drachenlunge",   3, "Flammenatem +10 % Länge, +10 % Schaden",        ("ab:esm_flammenatem:rad", 0.1f), ("ab:esm_flammenatem:dmg", 0.1f));
            Node(3, 3, "esm_aschenerbe",   "Aschenerbe",     3, "Erbe der Asche +15 % Fläche, +10 % Bonus je brennendem Gegner", ("ab:esm_erbe:rad", 0.15f), ("ab:esm_erbe:ext", 0.1f));
            Keystone(3, "esm_ks_phoenix",  "Phönixglut",
                "Einmal pro Runde: Ein tödlicher Treffer lässt Esmeralda mit 40 % Leben in einer großen Glut-Explosion wieder aufstehen.",
                ("ks:phoenixglut", 1f));

            // ═══ Rusk – Steinhaut ═══
            Begin("Rusk", "Konstitution",
                "Bollwerk",    "Stillstehen und Gegenschlag",
                "Steinschlag", "Würfe und Felsen",
                "Erdhüter",    "Schilde und Schutz");

            Node(1, 1, "rusk_granit",     "Granit",        5, "Steinhaut baut sich 10 % schneller auf",       ("t:stone_build", 0.1f));
            Node(1, 1, "rusk_stampfen",   "Stampfen",      5, "Erdstampfer +8 % Schaden, +4 % Fläche",        ("ab:rusk_erdstampfer:dmg", 0.08f), ("ab:rusk_erdstampfer:rad", 0.04f));
            Node(1, 2, "rusk_schiefer",   "Schieferhaut",  3, "Steinhaut-Maximum +3 %",                       ("t:stone_max", 0.03f));
            Node(1, 2, "rusk_dornen",     "Dornenkleid",   3, "Dornenpanzer +15 % Rückwurf, +10 % Schaden",   ("ab:rusk_dornen:ext", 0.15f), ("ab:rusk_dornen:dmg", 0.1f));
            Node(1, 3, "rusk_tiefenruf",  "Tiefenruf",     3, "Ruf der Tiefe +12 % Fläche, −6 % Abklingzeit", ("ab:rusk_ruf:rad", 0.12f), ("ab:rusk_ruf:cd", 0.06f));
            Keystone(1, "rusk_ks_berg",   "Berg",
                "Bei voller Steinhaut bebt alle 4 s die Erde um Rusk. Dafür zerfällt die Steinhaut beim Laufen doppelt so schnell.",
                ("ks:berg", 1f));

            Node(2, 1, "rusk_wurfarm",    "Wurfarm",       5, "Steinwurf +6 % Schaden",                       ("ab:rusk_steinwurf:dmg", 0.06f));
            Node(2, 1, "rusk_brocken",    "Felsbrocken",   5, "Rollender Fels +8 % Schaden, +6 % Größe",      ("ab:rusk_fels:dmg", 0.08f), ("ab:rusk_fels:rad", 0.06f));
            Node(2, 2, "rusk_hagel",      "Steinhagel",    2, "Steinwurf +1 Stein",                           ("ab:rusk_steinwurf:cnt", 1f));
            Node(2, 2, "rusk_lawine",     "Lawine",        2, "Rollender Fels +1 Fels",                       ("ab:rusk_fels:cnt", 1f));
            Node(2, 3, "rusk_wucht",      "Wucht",         3, "Alle Fähigkeiten +5 % Schaden",                ("ab:*:dmg", 0.05f));
            Keystone(2, "rusk_ks_rutsch", "Erdrutsch",
                "Treffer von Steinwurf und Rollendem Fels verlangsamen Gegner 2 s lang um 40 %.",
                ("ks:erdrutsch", 1f));

            Node(3, 1, "rusk_erzgang",    "Erzgänge",      5, "Erzader +10 % Schild pro Sekunde",             ("ab:rusk_erzader:ext", 0.1f));
            Node(3, 1, "rusk_bergblut",   "Bergblut",      5, "+1 Konstitution zu Rundenbeginn",              ("attr:Constitution", 1f));
            Node(3, 2, "rusk_kristall",   "Kristallader",  2, "Erzader +1 Kristall",                          ("ab:rusk_erzader:cnt", 1f));
            Node(3, 2, "rusk_mauer",      "Mauerwerk",     3, "Steinwall +1 Säule, +10 % Dauer",              ("ab:rusk_steinwall:cnt", 1f), ("ab:rusk_steinwall:dur", 0.1f));
            Node(3, 3, "rusk_urgestein",  "Urgestein",     3, "+2 % Schadensreduktion",                       ("g:dr", 0.02f));
            Keystone(3, "rusk_ks_herz",   "Kristallherz",
                "Solange Rusk einen Schild trägt, verursacht er 25 % mehr Schaden. Erzader-Schilde +30 %.",
                ("ks:kristallherz", 1f), ("ab:rusk_erzader:ext", 0.3f));

            // ═══ Thalira – Gezeiten ═══
            Begin("Thalira", "Intelligenz",
                "Springflut",    "Schaden in der Flut",
                "Strömung",      "Kontrolle und Fallen",
                "Quellhüterin",  "Heilung und Schutz der Gruppe");

            Node(1, 1, "tha_hochwasser",  "Hochwasser",    5, "Flut +3 % Schaden",                            ("t:flood_dmg", 0.03f));
            Node(1, 1, "tha_kugel",       "Wasserkraft",   5, "Wasserkugel +6 % Schaden",                     ("ab:tha_wasserkugel:dmg", 0.06f));
            Node(1, 2, "tha_abpraller",   "Abpraller",     3, "Wasserkugel +1 Abpraller",                     ("ab:tha_wasserkugel:prc", 1f));
            Node(1, 2, "tha_brandung",    "Brandung",      3, "Gezeitenwelle +10 % Fläche, +8 % Schaden",     ("ab:tha_welle:rad", 0.1f), ("ab:tha_welle:dmg", 0.08f));
            Node(1, 3, "tha_mondzug",     "Mondzug",       3, "Alle Fähigkeiten −4 % Abklingzeit",            ("ab:*:cd", 0.04f));
            Keystone(1, "tha_ks_flut",    "Ewige Flut",
                "Es herrscht immer Flut. Dafür heilen die Gezeiten nicht mehr.",
                ("ks:ewigeflut", 1f));

            Node(2, 1, "tha_wirbel",      "Wirbel",        5, "Strudel +8 % Dauer, +5 % Fläche",              ("ab:tha_strudel:dur", 0.08f), ("ab:tha_strudel:rad", 0.05f));
            Node(2, 1, "tha_niesel",      "Nieselregen",   5, "Regenschleier +8 % Anfälligkeit",              ("ab:tha_regen:ext", 0.08f));
            Node(2, 2, "tha_doppelstrudel","Doppelstrudel",1, "Strudel +1",                                  ("ab:tha_strudel:cnt", 1f));
            Node(2, 2, "tha_wolkenbruch", "Wolkenbruch",   3, "Regenschleier +10 % Fläche, +10 % Dauer",      ("ab:tha_regen:rad", 0.1f), ("ab:tha_regen:dur", 0.1f));
            Node(2, 3, "tha_spiegelung",  "Spiegelung",    2, "Spiegelbild +1 Abbild, +10 % Dauer",           ("ab:tha_spiegelbild:cnt", 1f), ("ab:tha_spiegelbild:dur", 0.1f));
            Keystone(2, "tha_ks_sog",     "Sog",
                "Treffer bei Ebbe ziehen Gegner zu Thalira heran und verlangsamen sie um 40 % statt 20 %.",
                ("ks:sog", 1f));

            Node(3, 1, "tha_ebbe",        "Stille Ebbe",   5, "Ebbe heilt 15 % mehr",                         ("t:ebb_heal", 0.15f));
            Node(3, 1, "tha_quellwasser", "Quellwasser",   5, "Heilquelle +10 % Heilung",                     ("ab:tha_quelle:ext", 0.1f));
            Node(3, 2, "tha_traenenfluss","Tränenfluss",   3, "Tränen der Erinnerung +10 % Tropfchance",      ("ab:tha_traenen:ext", 0.1f));
            Node(3, 2, "tha_klarheit",    "Klarheit",      3, "+1 Willenskraft zu Rundenbeginn",              ("attr:Willpower", 1f));
            Node(3, 3, "tha_lebensquell", "Lebensquell",   3, "Heilquelle +12 % Fläche, −6 % Abklingzeit",    ("ab:tha_quelle:rad", 0.12f), ("ab:tha_quelle:cd", 0.06f));
            Keystone(3, "tha_ks_quellherz","Quellherz",
                "Heilung über das volle Leben hinaus wird zu einem Schild (bis 30 % des max. Lebens).",
                ("ks:quellherz", 1f));

            // ═══ Vehyr – Rückenwind ═══
            Begin("Vehyr", "Stärke",
                "Sturmläufer", "Bewegung ohne Pause",
                "Jäger",       "Krits und Champions",
                "Klingentanz", "Projektile füllen den Schirm");

            Node(1, 1, "veh_leichtfuss",  "Leichtfuß",     5, "Rückenwind baut sich 10 % schneller auf",      ("t:wind_build", 0.1f));
            Node(1, 1, "veh_schleppe",    "Sturmschleppe", 5, "Windschleppe +8 % Schaden, +5 % Breite",       ("ab:veh_schleppe:dmg", 0.08f), ("ab:veh_schleppe:rad", 0.05f));
            Node(1, 2, "veh_sturmlauf",   "Sturmlauf",     3, "Rückenwind +3 % Tempo-Maximum",                ("t:wind_speed", 0.03f));
            Node(1, 2, "veh_wirbelsturm", "Wirbelsturm",   2, "Zyklon +1 Tornado, +10 % Dauer",               ("ab:veh_zyklon:cnt", 1f), ("ab:veh_zyklon:dur", 0.1f));
            Node(1, 3, "veh_boeenlaeufer","Böenläufer",    3, "Böenschild +8 % Ausweichchance",               ("ab:veh_boeenschild:ext", 0.08f));
            Keystone(1, "veh_ks_wind",    "Ewiger Wind",
                "Rückenwind verfällt erst nach 2 s Stillstand, baut sich aber 30 % langsamer auf.",
                ("ks:ewigerwind", 1f));

            Node(2, 1, "veh_auge",        "Scharfes Auge", 5, "+1 % Krit-Chance",                             ("g:crit", 0.01f));
            Node(2, 1, "veh_falke",       "Falkenblick",   5, "Falkenauge +5 % Schaden, +1 Pfeil je 2 Ränge", ("ab:veh_falkenauge:dmg", 0.05f), ("ab:veh_falkenauge:cnt", 0.5f));
            Node(2, 2, "veh_schaerfe",    "Klingenschärfe",3, "Krit-Schaden +15 %",                           ("g:critdmg", 0.15f));
            Node(2, 2, "veh_henker",      "Henker",        3, "Scherenschnitt +1 Sprung, +10 % Schaden",      ("ab:veh_scherenschnitt:prc", 1f), ("ab:veh_scherenschnitt:dmg", 0.1f));
            Node(2, 3, "veh_grosswild",   "Großwild",      3, "+8 % Schaden gegen Champions und Bosse",       ("g:elite", 0.08f));
            Keystone(2, "veh_ks_mal",     "Todesmal",
                "Krits markieren Champions und Bosse 5 s lang: Sie erleiden +25 % Schaden von allen Spielern.",
                ("ks:todesmal", 1f));

            Node(3, 1, "veh_pfeil",       "Windpfeil",     5, "Windpfeil +6 % Schaden",                       ("ab:veh_windpfeil:dmg", 0.06f));
            Node(3, 1, "veh_klinge",      "Klingenwind",   5, "Klingenwind +8 % Schaden",                     ("ab:veh_klingenwind:dmg", 0.08f));
            Node(3, 2, "veh_faecher",     "Pfeilfächer",   2, "Windpfeil +1 Pfeil",                           ("ab:veh_windpfeil:cnt", 1f));
            Node(3, 2, "veh_kranz",       "Klingenkranz",  3, "Klingenwind +1 Klinge",                        ("ab:veh_klingenwind:cnt", 1f));
            Node(3, 3, "veh_durchschlag", "Durchschlag",   2, "Alle Fähigkeiten +1 Durchschlag",              ("ab:*:prc", 1f));
            Keystone(3, "veh_ks_schneide","Sturmschneide",
                "Jeder Krit springt mit 25 % Chance auf einen weiteren Gegner in der Nähe über (60 % Schaden).",
                ("ks:sturmschneide", 1f));

            // ═══ Morvaine – Seelen ═══
            Begin("Morvaine", "Intelligenz",
                "Totenheer",       "Diener und Kälte",
                "Seelenschnitter", "Seelenstürme und Hinrichtung",
                "Blutmagie",       "Leben als Waffe");

            Node(1, 1, "mor_ernte",       "Reiche Ernte",  5, "Seelenernte +8 % Chance",                      ("ab:mor_seelenernte:ext", 0.08f));
            Node(1, 1, "mor_knochenmark", "Knochenmark",   5, "Diener +8 % Schaden, +5 % Dauer",              ("ab:mor_seelenernte:dmg", 0.08f), ("ab:mor_seelenernte:dur", 0.05f));
            Node(1, 2, "mor_heerschau",   "Heerschau",     2, "Seelenernte +1 Diener",                        ("ab:mor_seelenernte:cnt", 1f));
            Node(1, 2, "mor_kaelte",      "Grabesfrost",   3, "Grabeskälte +10 % Fläche, +10 % Schaden",      ("ab:mor_grabeskaelte:rad", 0.1f), ("ab:mor_grabeskaelte:dmg", 0.1f));
            Node(1, 3, "mor_hunger",      "Seelenhunger",  3, "Normale Gegner geben 5 % öfter Seelen",        ("t:soul_chance", 0.05f));
            Keystone(1, "mor_ks_heer",    "Heerführer",
                "Diener +60 % Schaden und +2 Diener. Der Seelensturm verursacht 50 % weniger Schaden.",
                ("ab:mor_seelenernte:dmg", 0.6f), ("ab:mor_seelenernte:cnt", 2f), ("t:soul_storm", -0.5f));

            Node(2, 1, "mor_funke",       "Seelenglut",    5, "Seelenfunke +6 % Schaden",                     ("ab:mor_seelenfunke:dmg", 0.06f));
            Node(2, 1, "mor_glocke",      "Totenglocke",   5, "Hinrichtungsschwelle +5 %",                    ("ab:mor_totenglocke:ext", 0.05f));
            Node(2, 2, "mor_funkenflug",  "Funkenflug",    2, "Seelenfunke +1 Funke",                         ("ab:mor_seelenfunke:cnt", 1f));
            Node(2, 2, "mor_sturmgewalt", "Sturmgewalt",   3, "Seelensturm +15 % Schaden",                    ("t:soul_storm", 0.15f));
            Node(2, 3, "mor_schwelle",    "Schwellenwächter",3,"Seelenschwelle −5 %",                         ("t:soul_thr", 0.05f));
            Keystone(2, "mor_ks_ernte",   "Ewige Ernte",
                "Der Seelensturm entlädt sich schon bei halber Schwelle – mit halber Stärke, dafür doppelt so oft.",
                ("ks:ewigeernte", 1f));

            Node(3, 1, "mor_blutpakt",    "Blutdurst",     5, "Blutpakt +10 % Lebensraub",                    ("ab:mor_blutpakt:ext", 0.1f));
            Node(3, 1, "mor_lebenskraft", "Lebenskraft",   5, "+1 Konstitution zu Rundenbeginn",              ("attr:Constitution", 1f));
            Node(3, 2, "mor_speer",       "Pfählung",      2, "Knochenspeer +1 Speer, +10 % Schaden",         ("ab:mor_knochenspeer:cnt", 1f), ("ab:mor_knochenspeer:dmg", 0.1f));
            Node(3, 2, "mor_blutnova",    "Blutnova",      3, "Blutpakt +10 % Schaden, +8 % Fläche",          ("ab:mor_blutpakt:dmg", 0.1f), ("ab:mor_blutpakt:rad", 0.08f));
            Node(3, 3, "mor_steine",      "Verfluchte Erde",3,"Namenlose Steine +10 % Schaden, +10 % Dauer",  ("ab:mor_steine:dmg", 0.1f), ("ab:mor_steine:dur", 0.1f));
            Keystone(3, "mor_ks_untot",   "Untot",
                "Ein tödlicher Treffer lässt Morvaine mit 1 Leben stehen und löst sofort einen Seelensturm aus (alle 90 s).",
                ("ks:untot", 1f));
        }
    }
}
