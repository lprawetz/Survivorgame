using Godot;
using System.Collections.Generic;
using SurvivorGame.Characters;

namespace SurvivorGame.Equipment
{
    /// <summary>Ausrüstungsplätze im Diablo-Stil. Die ersten vier sind die Set-Plätze (EquipmentSlot).</summary>
    public enum ItemSlot { Head, Chest, Hands, Feet, Amulet, Belt, Ring }

    public enum ItemRarity { Normal, Magic, Rare, Legendary, Set, Unique }

    /// <summary>
    /// Materialien. Die ersten sechs sind Grundmaterialien: Sie fallen je nach Biom von Gegnern und
    /// dienen zum Aufwerten. Die letzten sechs sind veredelte Materialien (Stufe 2): Nur der Schmied
    /// stellt sie aus Grundmaterialien her, und man braucht sie zum Schmieden von Set-Teilen.
    /// Reihenfolge nicht ändern (der Spielstand speichert nach Index; veredelt = Grund + 6).
    /// </summary>
    public enum MaterialType
    {
        Erz, Frostkristall, Glutstein, Sumpfharz, Wuestenglas, Seelenasche,
        Sternenstahl, Eisherz, Flammenkern, Bernsteinkern, Sturmglas, Seelenkristall,
    }

    public readonly struct AttributeBonus
    {
        public StatAttribute Attribute { get; }
        public int           Amount    { get; }
        public AttributeBonus(StatAttribute attribute, int amount) { Attribute = attribute; Amount = amount; }
    }

    /// <summary>Ein Gegenstand: Grundwerte, Aufwertungsstufen beim Schmied und Icon.</summary>
    public class ItemDef
    {
        public const int MaxUpgrade = 5;

        public string             Id       { get; init; }
        public string             Name     { get; init; }
        public ItemSlot           Slot     { get; init; }
        public ItemRarity         Rarity   { get; init; }
        public string             SetId    { get; init; }   // nur Set-Teile
        public string             Icon     { get; init; }   // Dateiname in Assets/UI/Items ohne .png
        public string             Flavor   { get; init; }
        public string             Effect   { get; init; }   // nur Uniques: besondere Wirkung (Code: Abilities/UniqueEffects)
        public MaterialType       Material { get; init; }   // Material des Schmieds für dieses Teil
        public AttributeBonus[]   Bonuses  { get; init; }

        /// <summary>Werte auf einer Aufwertungsstufe (0–5): jede Stufe +50 % der Grundwerte, mindestens +1.</summary>
        public int BonusAt(int baseAmount, int upgrade) =>
            baseAmount + Mathf.Max(upgrade, Mathf.RoundToInt(baseAmount * 0.5f * upgrade));

        public IEnumerable<AttributeBonus> BonusesAt(int upgrade)
        {
            foreach (var b in Bonuses) yield return new AttributeBonus(b.Attribute, BonusAt(b.Amount, upgrade));
        }

        /// <summary>Kosten für die Aufwertung von „upgrade" auf „upgrade + 1".</summary>
        public (int Gold, int Materials) UpgradeCost(int upgrade) => (100 + 100 * upgrade, 2 + 2 * upgrade);

        /// <summary>z. B. „Konstitution +3, Stärke +1".</summary>
        public string DescribeBonuses(int upgrade = 0)
        {
            var parts = new List<string>();
            foreach (var b in BonusesAt(upgrade)) parts.Add($"{b.Attribute.ToGerman()} +{b.Amount}");
            return string.Join(", ", parts);
        }

        public string DisplayName(int upgrade = 0) => upgrade > 0 ? $"{Name} +{upgrade}" : Name;
    }

    /// <summary>
    /// Alle Gegenstände. Set-Teile heißen „{SetId}_{Slot}" (z. B. Kharad_Head) und geben jetzt
    /// auch einzeln Werte; das vollständige Set schaltet weiterhin die Set-Fähigkeit frei.
    /// Icons: Tools/gen_item_icons.js.
    /// </summary>
    public static class ItemCatalog
    {
        public static readonly Dictionary<string, ItemDef> All = new();

        public static string SlotName(ItemSlot slot) => slot switch
        {
            ItemSlot.Head   => "Kopf",
            ItemSlot.Chest  => "Brust",
            ItemSlot.Hands  => "Hände",
            ItemSlot.Feet   => "Füße",
            ItemSlot.Amulet => "Amulett",
            ItemSlot.Belt   => "Gürtel",
            ItemSlot.Ring   => "Ring",
            _               => slot.ToString(),
        };

        public static string RarityName(ItemRarity r) => r switch
        {
            ItemRarity.Magic     => "Magisch",
            ItemRarity.Rare      => "Selten",
            ItemRarity.Legendary => "Legendär",
            ItemRarity.Set       => "Set",
            ItemRarity.Unique    => "Unique",
            _                    => "Gewöhnlich",
        };

        /// <summary>Farbe der Seltenheit (aus der Spielpalette).</summary>
        public static Color RarityColor(ItemRarity r) => r switch
        {
            ItemRarity.Magic     => new Color("45A2EC"), // Wasser_5
            ItemRarity.Rare      => new Color("FDCA3A"), // Bernstein_4
            ItemRarity.Legendary => new Color("FE9730"), // Feuer_4
            ItemRarity.Set       => new Color("9DB033"), // Gras_6
            ItemRarity.Unique    => new Color("C95BBA"), // Seelen_5 (Violett)
            _                    => new Color("FCF3D9"), // Neutral_7
        };

        public static ItemDef SetPiece(string setId, EquipmentSlot slot) =>
            All.TryGetValue($"{setId}_{slot}", out var d) ? d : null;

        /// <summary>
        /// Kosten, ein Set-Teil beim Schmied herzustellen: veredeltes Material des Sets plus Gold.
        /// Ein ganzes Set braucht 13 veredelte, also 65 Grundmaterialien (Balance-Richtwert).
        /// </summary>
        public static (int Gold, int Refined) SetCraftCost(EquipmentSlot slot) => slot switch
        {
            EquipmentSlot.Chest => (450, 4),
            _                   => (350, 3),
        };

        /// <summary>Veredeltes Material, das man für Teile dieses Sets braucht.</summary>
        public static MaterialType SetMaterial(string setId) =>
            MaterialCatalog.RefinedOf(SetPiece(setId, EquipmentSlot.Head)?.Material ?? MaterialType.Erz);

        static ItemCatalog()
        {
            // ─── Set-Teile: Haupt- und Nebenattribut je Set ───────────────
            AddSet("Kharad",      StatAttribute.Constitution, StatAttribute.Strength,     MaterialType.Erz);
            AddSet("Spiegelsee",  StatAttribute.Willpower,    StatAttribute.Constitution, MaterialType.Frostkristall);
            AddSet("Wind",        StatAttribute.Agility,      StatAttribute.Willpower,    MaterialType.Wuestenglas);
            AddSet("Asche",       StatAttribute.Intelligence, StatAttribute.Willpower,    MaterialType.Seelenasche);
            // Feuer-Set: Intelligenz zuerst, damit es zu Esmeralda passt (Balance 2026-12-12)
            AddSet("Koenigserbe", StatAttribute.Intelligence, StatAttribute.Strength,     MaterialType.Glutstein);
            AddSet("Haendler",    StatAttribute.Agility,      StatAttribute.Constitution, MaterialType.Sumpfharz);

            // Grundtypen für den ItemGenerator: Platz, Icon, Material, Grundname. Neue Gegenstände bekommen
            // Seltenheit, Werte und Namen vom Generator; die Werte hier gelten nur noch für Gegenstände aus
            // älteren Spielständen. Wertbudget je Seltenheit (ItemGenerator.Budget, Ausdauer zählt doppelt):
            //   Normal 2 · Magisch 4 · Selten 7   (Brustteile je +1: 3 / 5 / 8)
            //   Set-Teile etwa wie Magisch, dazu die Set-Fähigkeit bei 4 Teilen
            // ─── Amulette ─────────────────────────────────────────────────
            Add("Amulet_Bernstein", "Bernsteinamulett", ItemSlot.Amulet, ItemRarity.Magic, MaterialType.Glutstein,
                "In Harz gefangene Glut. Die Gedanken werden schneller.",
                B(StatAttribute.Intelligence, 3), B(StatAttribute.Willpower, 1));
            Add("Amulet_Sturmauge", "Sturmauge", ItemSlot.Amulet, ItemRarity.Rare, MaterialType.Frostkristall,
                "Ein Stein, in dem ein Gewitter kreist.",
                B(StatAttribute.Willpower, 4), B(StatAttribute.Agility, 2), B(StatAttribute.Intelligence, 1));
            Add("Amulet_Blutstein", "Blutstein-Anhänger", ItemSlot.Amulet, ItemRarity.Magic, MaterialType.Erz,
                "Warm wie ein schlagendes Herz.",
                B(StatAttribute.Strength, 3), B(StatAttribute.Constitution, 1));

            // ─── Ringe (zwei Plätze) ──────────────────────────────────────
            Add("Ring_Eisen", "Eisenring", ItemSlot.Ring, ItemRarity.Normal, MaterialType.Erz,
                "Schlicht, schwer, zuverlässig.",
                B(StatAttribute.Constitution, 2));
            Add("Ring_Boeen", "Ring der Böen", ItemSlot.Ring, ItemRarity.Magic, MaterialType.Wuestenglas,
                "Wer ihn trägt, spürt immer Rückenwind.",
                B(StatAttribute.Agility, 2), B(StatAttribute.Endurance, 1));
            Add("Ring_Knochen", "Knochenring", ItemSlot.Ring, ItemRarity.Magic, MaterialType.Seelenasche,
                "Aus dem Fingerknochen eines Totenbeschwörers geschnitzt.",
                B(StatAttribute.Intelligence, 3), B(StatAttribute.Willpower, 1));
            Add("Ring_Mondstein", "Mondsteinring", ItemSlot.Ring, ItemRarity.Magic, MaterialType.Frostkristall,
                "Sein Schimmer folgt den Gezeiten.",
                B(StatAttribute.Willpower, 3), B(StatAttribute.Constitution, 1));
            Add("Ring_Siegel", "Siegelring des Königs", ItemSlot.Ring, ItemRarity.Rare, MaterialType.Glutstein,
                "Das Wappen ist abgegriffen, die Macht nicht.",
                B(StatAttribute.Strength, 4), B(StatAttribute.Intelligence, 3));

            // ─── Gürtel ───────────────────────────────────────────────────
            Add("Belt_Leder", "Ledergürtel", ItemSlot.Belt, ItemRarity.Normal, MaterialType.Sumpfharz,
                "Hält Tränke, Beutel und den Gürtel selbst.",
                B(StatAttribute.Constitution, 2));
            Add("Belt_Sturm", "Sturmschärpe", ItemSlot.Belt, ItemRarity.Magic, MaterialType.Wuestenglas,
                "Flattert auch, wenn kein Wind weht.",
                B(StatAttribute.Endurance, 1), B(StatAttribute.Agility, 2));
            Add("Belt_Wacht", "Kettengürtel der Wacht", ItemSlot.Belt, ItemRarity.Rare, MaterialType.Erz,
                "Getragen von den Wächtern der Kharadschen Pässe.",
                B(StatAttribute.Constitution, 4), B(StatAttribute.Strength, 3));

            // ─── Rüstung ohne Set (Händler, Glücksspiel, Funde) ──────────
            // Etwa so stark wie ein Set-Teil auf demselben Platz, aber ohne Set-Fähigkeit.
            // Kopf
            Add("Head_Lederkappe", "Lederkappe", ItemSlot.Head, ItemRarity.Normal, MaterialType.Sumpfharz,
                "Riecht nach Regen und altem Fett.",
                B(StatAttribute.Constitution, 2));
            Add("Head_Eisenhelm", "Eisenhelm", ItemSlot.Head, ItemRarity.Magic, MaterialType.Erz,
                "Verbeult, aber er hat schon manchen Schädel gerettet.",
                B(StatAttribute.Constitution, 3), B(StatAttribute.Strength, 1));
            Add("Head_Kapuze", "Gelehrtenkapuze", ItemSlot.Head, ItemRarity.Magic, MaterialType.Seelenasche,
                "Innen mit Formeln bestickt, die keiner mehr lesen kann.",
                B(StatAttribute.Intelligence, 3), B(StatAttribute.Willpower, 1));
            Add("Head_Spaeher", "Späherhaube", ItemSlot.Head, ItemRarity.Rare, MaterialType.Wuestenglas,
                "Die Gläser vor den Augen sehen weiter als das Auge.",
                B(StatAttribute.Agility, 4), B(StatAttribute.Endurance, 1), B(StatAttribute.Willpower, 1));
            // Brust
            Add("Chest_Wams", "Gepolstertes Wams", ItemSlot.Chest, ItemRarity.Normal, MaterialType.Sumpfharz,
                "Dick genug gegen Dornen, zu dünn gegen Zähne.",
                B(StatAttribute.Constitution, 3));
            Add("Chest_Kettenhemd", "Kettenhemd", ItemSlot.Chest, ItemRarity.Magic, MaterialType.Erz,
                "Klirrt bei jedem Schritt.",
                B(StatAttribute.Constitution, 3), B(StatAttribute.Strength, 2));
            Add("Chest_Robe", "Robe des Adepten", ItemSlot.Chest, ItemRarity.Magic, MaterialType.Frostkristall,
                "Der Stoff bleibt kühl, auch in der Wüste.",
                B(StatAttribute.Willpower, 3), B(StatAttribute.Intelligence, 2));
            Add("Chest_Schuppen", "Schuppenpanzer", ItemSlot.Chest, ItemRarity.Rare, MaterialType.Glutstein,
                "Aus den Schuppen eines Tiers, das niemand benennen will.",
                B(StatAttribute.Constitution, 5), B(StatAttribute.Strength, 3));
            // Hände
            Add("Hands_Leder", "Lederhandschuhe", ItemSlot.Hands, ItemRarity.Normal, MaterialType.Sumpfharz,
                "Weich gegriffen, fest gehalten.",
                B(StatAttribute.Agility, 2));
            Add("Hands_Eisen", "Eisenfäuste", ItemSlot.Hands, ItemRarity.Magic, MaterialType.Erz,
                "Für Leute, die Türen lieber nicht öffnen.",
                B(StatAttribute.Strength, 3), B(StatAttribute.Constitution, 1));
            Add("Hands_Runen", "Runenhandschuhe", ItemSlot.Hands, ItemRarity.Rare, MaterialType.Seelenasche,
                "Die Runen glimmen, sobald man an Zauber denkt.",
                B(StatAttribute.Intelligence, 4), B(StatAttribute.Willpower, 3));
            // Füße
            Add("Feet_Wander", "Wanderstiefel", ItemSlot.Feet, ItemRarity.Normal, MaterialType.Sumpfharz,
                "Eingelaufen auf tausend Meilen.",
                B(StatAttribute.Endurance, 1));
            Add("Feet_Leicht", "Leichte Treter", ItemSlot.Feet, ItemRarity.Magic, MaterialType.Wuestenglas,
                "Man hört sie nicht kommen.",
                B(StatAttribute.Agility, 2), B(StatAttribute.Endurance, 1));
            Add("Feet_Eisen", "Eisenbeschlagene Stiefel", ItemSlot.Feet, ItemRarity.Magic, MaterialType.Erz,
                "Schwer, aber nichts wirft dich um.",
                B(StatAttribute.Constitution, 3), B(StatAttribute.Strength, 1));
            Add("Feet_Sturm", "Sturmläufer", ItemSlot.Feet, ItemRarity.Rare, MaterialType.Frostkristall,
                "Wo sie auftreten, friert der Boden kurz.",
                B(StatAttribute.Agility, 3), B(StatAttribute.Endurance, 1), B(StatAttribute.Willpower, 2));

            AddUniques();
        }

        /// <summary>
        /// Unique: kleiner, fest gestalteter Pool mit eigenem Namen und festen Werten (Budget etwa 9,
        /// Brust 11 – deutlich über „Selten“). Alle anderen Gegenstände erzeugt der ItemGenerator.
        /// Jedes Unique verändert eine Attacke, die alle Helden haben (Startattacke, Ausweichen) –
        /// Wirkung in Abilities/UniqueEffects. Icons: Tools/gen_unique_icons.js (Dateiname = Id).
        /// </summary>
        private static void AddUniques()
        {
            Unique("U_Bettlerkrone", "Krone des Bettlerkönigs", ItemSlot.Head, MaterialType.Seelenasche,
                "Aus Lumpen geflochten, und doch beugen sich die Klugen vor ihr.",
                "Kritische Treffer der Startattacke verkürzen die Abklingzeit deiner anderen Fähigkeiten um 0,3 s.",
                B(StatAttribute.Intelligence, 4), B(StatAttribute.Willpower, 3), B(StatAttribute.Agility, 2));
            Unique("U_Steinvaterhaut", "Haut des Steinvaters", ItemSlot.Chest, MaterialType.Erz,
                "Was den Grat hütete, hütet nun dich.",
                "Gegenschlag: Wirst du getroffen, löst deine Startattacke sofort aus (höchstens alle 2 s).",
                B(StatAttribute.Constitution, 6), B(StatAttribute.Strength, 3), B(StatAttribute.Endurance, 1));
            Unique("U_Glutfaeuste", "Glutfäuste", ItemSlot.Hands, MaterialType.Glutstein,
                "Noch warm von der Esse, in der sie nie geschmiedet wurden.",
                "Jeder 4. Treffer der Startattacke explodiert in Glut: 80 % Schaden im Umkreis, setzt in Brand.",
                B(StatAttribute.Strength, 5), B(StatAttribute.Intelligence, 2), B(StatAttribute.Agility, 2));
            Unique("U_Nachtwind", "Schritte des Nachtwinds", ItemSlot.Feet, MaterialType.Wuestenglas,
                "Wer sie trägt, hinterlässt keine Spuren – nur kühle Luft.",
                "Ausweichen macht die Startattacke sofort wieder bereit; ihr nächster Treffer ist kritisch.",
                B(StatAttribute.Agility, 5), B(StatAttribute.Endurance, 2));
            Unique("U_Mondsichel", "Mondsichel", ItemSlot.Ring, MaterialType.Frostkristall,
                "Nimmt zu und ab, aber nie ganz.",
                "Nach 8 Treffern der Startattacke steht der Mond voll: Der nächste Treffer richtet dreifachen Schaden an und heilt 2 % Leben.",
                B(StatAttribute.Willpower, 4), B(StatAttribute.Intelligence, 3), B(StatAttribute.Constitution, 2));
            Unique("U_Gewitterherz", "Herz der Gewitterschwinge", ItemSlot.Amulet, MaterialType.Frostkristall,
                "Es schlägt im Takt eines Donners, der noch nicht gefallen ist.",
                "Treffer der Startattacke springen als Blitz auf bis zu 2 weitere Gegner über (je 40 % Schaden).",
                B(StatAttribute.Agility, 3), B(StatAttribute.Willpower, 3), B(StatAttribute.Strength, 3));
            Unique("U_Faehrmann", "Gürtel des Fährmanns", ItemSlot.Belt, MaterialType.Seelenasche,
                "Jede Münze daran ist eine Überfahrt, die nie bezahlt wurde.",
                "Die Startattacke richtet normale Gegner unter 12 % Leben hin; jede Hinrichtung bringt 1 Gold.",
                B(StatAttribute.Constitution, 4), B(StatAttribute.Endurance, 2), B(StatAttribute.Willpower, 1));
            Unique("U_Federsohlen", "Federleichte Sohlen", ItemSlot.Feet, MaterialType.Wuestenglas,
                "Genäht aus den Federn eines Vogels, der nie gelandet ist.",
                "Ausweichen lädt sich 30 % schneller auf; jedes Ausweichen heilt 3 % Leben.",
                B(StatAttribute.Endurance, 4), B(StatAttribute.Agility, 3));
            Unique("U_Sprungecho", "Gurt des Nachhalls", ItemSlot.Belt, MaterialType.Glutstein,
                "Wo du eben noch standest, bist du noch ein bisschen.",
                "Am Absprungpunkt des Ausweichens bleibt ein Echo, das nach 0,6 s explodiert (150 % Schaden der Startattacke).",
                B(StatAttribute.Agility, 4), B(StatAttribute.Strength, 3), B(StatAttribute.Endurance, 2));
        }

        private static void Unique(string id, string name, ItemSlot slot, MaterialType material,
                                   string flavor, string effect, params AttributeBonus[] bonuses)
        {
            All[id] = new ItemDef
            {
                Id = id, Name = name, Slot = slot, Rarity = ItemRarity.Unique, Material = material,
                Icon = id, Flavor = flavor, Effect = effect, Bonuses = bonuses,
            };
        }

        private static AttributeBonus B(StatAttribute a, int n) => new(a, n);

        private static void Add(string id, string name, ItemSlot slot, ItemRarity rarity, MaterialType material,
                                string flavor, params AttributeBonus[] bonuses)
        {
            All[id] = new ItemDef
            {
                Id = id, Name = name, Slot = slot, Rarity = rarity, Material = material,
                Icon = id, Flavor = flavor, Bonuses = bonuses,
            };
        }

        /// <summary>Kopf: Haupt +3 · Brust: Haupt +4 · Hände: Neben +3 · Füße: Ausdauer +1, Haupt +2 (je etwa „Magisch“, dazu die Set-Fähigkeit).</summary>
        private static void AddSet(string setId, StatAttribute main, StatAttribute side, MaterialType material)
        {
            string setName = EquipmentSetDatabase.All.TryGetValue(setId, out var d) ? d.DisplayName : setId;
            void Piece(EquipmentSlot slot, params AttributeBonus[] bonuses) =>
                All[$"{setId}_{slot}"] = new ItemDef
                {
                    Id = $"{setId}_{slot}", Name = $"{EquipmentSetData.SlotName(slot)} – {setName}",
                    Slot = (ItemSlot)(int)slot, Rarity = ItemRarity.Set, SetId = setId, Material = material,
                    Icon = $"{setId}_{slot}", Bonuses = bonuses,
                };
            Piece(EquipmentSlot.Head,  B(main, 3));
            Piece(EquipmentSlot.Chest, B(main, 4));
            Piece(EquipmentSlot.Hands, B(side, 3));
            Piece(EquipmentSlot.Feet,  B(StatAttribute.Endurance, 1), B(main, 2));
        }
    }

    public static class MaterialCatalog
    {
        public static string Name(MaterialType m) => m switch
        {
            MaterialType.Erz           => "Erz",
            MaterialType.Frostkristall => "Frostkristall",
            MaterialType.Glutstein     => "Glutstein",
            MaterialType.Sumpfharz     => "Sumpfharz",
            MaterialType.Wuestenglas   => "Wüstenglas",
            MaterialType.Seelenasche   => "Seelenasche",
            MaterialType.Sternenstahl  => "Sternenstahl",
            MaterialType.Eisherz       => "Eisherz",
            MaterialType.Flammenkern   => "Flammenkern",
            MaterialType.Bernsteinkern => "Bernsteinkern",
            MaterialType.Sturmglas     => "Sturmglas",
            MaterialType.Seelenkristall => "Seelenkristall",
            _                          => m.ToString(),
        };

        public static string Icon(MaterialType m) => $"Mat_{m}";

        public const int BaseCount = 6;

        /// <summary>Die sechs Grundmaterialien (Drops, Materialhändler, Aufwerten).</summary>
        public static readonly MaterialType[] Base =
        {
            MaterialType.Erz, MaterialType.Frostkristall, MaterialType.Glutstein,
            MaterialType.Sumpfharz, MaterialType.Wuestenglas, MaterialType.Seelenasche,
        };

        /// <summary>Veredelte Materialien (Stufe 2), nur beim Schmied herstellbar.</summary>
        public static readonly MaterialType[] Refined =
        {
            MaterialType.Sternenstahl, MaterialType.Eisherz, MaterialType.Flammenkern,
            MaterialType.Bernsteinkern, MaterialType.Sturmglas, MaterialType.Seelenkristall,
        };

        public static bool IsRefined(MaterialType m) => (int)m >= BaseCount;

        /// <summary>Veredelte Form eines Grundmaterials (Erz → Sternenstahl usw.).</summary>
        public static MaterialType RefinedOf(MaterialType m) => IsRefined(m) ? m : (MaterialType)((int)m + BaseCount);

        /// <summary>Grundmaterial, aus dem ein veredeltes Material entsteht.</summary>
        public static MaterialType BaseOf(MaterialType m) => IsRefined(m) ? (MaterialType)((int)m - BaseCount) : m;

        /// <summary>Veredeln beim Schmied: so viele Grundmaterialien plus Gold ergeben ein veredeltes.</summary>
        public const int RefineInput = 5;
        public const int RefineGold  = 40;

        /// <summary>Leuchtfarbe des Drops am Boden (Palette).</summary>
        public static Color Glow(MaterialType m) => m switch
        {
            MaterialType.Erz           => new Color("D6EDEE"),
            MaterialType.Frostkristall => new Color("86CAF4"),
            MaterialType.Glutstein     => new Color("FE9730"),
            MaterialType.Sumpfharz     => new Color("FDCA3A"),
            MaterialType.Wuestenglas   => new Color("FFEC95"),
            MaterialType.Seelenasche   => new Color("C95BBA"),
            MaterialType.Sternenstahl  => new Color("B5D4DB"),
            MaterialType.Eisherz       => new Color("45A2EC"),
            MaterialType.Flammenkern   => new Color("F90C17"),
            MaterialType.Bernsteinkern => new Color("E7A203"),
            MaterialType.Sturmglas     => new Color("D6EDEE"),
            MaterialType.Seelenkristall => new Color("EEA2D4"),
            _                          => Colors.White,
        };

        /// <summary>Welches Material Gegner in einem Biom fallen lassen.</summary>
        public static MaterialType ForBiome(BiomeType biome) => biome switch
        {
            BiomeType.Mountains or BiomeType.Highland or BiomeType.IceMountain                    => MaterialType.Erz,
            BiomeType.IceWaste or BiomeType.FrozenWater or BiomeType.FrostCoast
                or BiomeType.GlacierShore or BiomeType.ColdSteppe or BiomeType.AshSnowSlope       => MaterialType.Frostkristall,
            BiomeType.Volcano or BiomeType.ScarredSlope or BiomeType.AshPlain
                or BiomeType.Lava or BiomeType.CooledLava                                         => MaterialType.Glutstein,
            BiomeType.Swamp or BiomeType.WetMeadow or BiomeType.Water                             => MaterialType.Sumpfharz,
            BiomeType.Desert or BiomeType.SemiDesert                                              => MaterialType.Wuestenglas,
            BiomeType.DragonGraveyard or BiomeType.HeroTomb                                       => MaterialType.Seelenasche,
            _                                                                                     => MaterialType.Erz, // Wiese, Wald, Insel
        };
    }
}
