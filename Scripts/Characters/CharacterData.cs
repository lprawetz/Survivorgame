using Godot;
using System.Collections.Generic;
using SurvivorGame.Combat;

namespace SurvivorGame.Characters
{
    public enum CharacterElement
    {
        Fire,
        Earth,
        Water,
        Wind,
        Death
    }

    public static class CharacterElementExtensions
    {
        public static string ToGerman(this CharacterElement element) => element switch
        {
            CharacterElement.Fire  => "Feuer",
            CharacterElement.Earth => "Erde",
            CharacterElement.Water => "Wasser",
            CharacterElement.Wind  => "Wind",
            CharacterElement.Death => "Tod",
            _                      => element.ToString()
        };
    }

    /// <summary>
    /// Basisattribute eines Charakters. Alle abgeleiteten Werte berechnen sich aus diesen.
    /// </summary>
    public class CharacterStats
    {
        public int Intelligence { get; set; }  // Magieschaden
        public int Strength { get; set; }       // Angriffsschaden
        public int Agility { get; set; }        // Angriffsgeschwindigkeit / Crit Chance
        public int Constitution { get; set; }   // Max HP / HP-Regen / Widerstände
        public int Willpower { get; set; }      // Aktivfähigkeiten
        public int Endurance { get; set; }      // Bewegungsgeschwindigkeit

        // Abgeleitete Werte
        public float MaxHp        => 50f + Constitution * 15f;
        public float HpRegen      => Constitution * 0.5f;
        public float MoveSpeed    => 80f + Endurance * 10f;
        public float AttackDamage => Strength * 5f;
        public float MagicDamage  => Intelligence * 6f;
        public float AttackSpeed  => 1.0f + Agility * 0.05f;
        public float CritChance   => Agility * 0.02f;

        /// <summary>Schadensreduktion durch Konstitution (Widerstände), max. 40 %.</summary>
        public float DamageReduction => Mathf.Min(0.4f, Constitution * 0.02f);

        /// <summary>Stärke der Aktivfähigkeiten (Schaden/Heilung) durch Willenskraft.</summary>
        public float AbilityPower => 1f + Willpower * 0.05f;

        /// <summary>Abklingzeit-Reduktion der Aktivfähigkeiten durch Willenskraft, max. 40 %.</summary>
        public float AbilityCooldownReduction => Mathf.Min(0.4f, Willpower * 0.02f);
    }

    /// <summary>
    /// Speichert Auswahl eines Spielers im Coop: welcher Slot, welcher Charakter + welche Variante.
    /// </summary>
    public struct PlayerSelection
    {
        public string CharacterId;
        public int    VariantIndex; // 0–3
        public int    PlayerIndex;  // Slot 0–3 (P1–P4)

        public PlayerSelection(string id, int variant, int playerIndex)
        {
            CharacterId  = id;
            VariantIndex = variant;
            PlayerIndex  = playerIndex;
        }
    }

    /// <summary>Gewichteter Eintrag im Skill-Pool eines Charakters.</summary>
    public readonly struct SkillWeight
    {
        public SkillType Type   { get; }
        public int       Weight { get; }
        public SkillWeight(SkillType type, int weight) { Type = type; Weight = weight; }
    }

    public class CharacterData
    {
        public string Id { get; }
        public string DisplayName { get; }
        public string Role { get; }
        public string Description { get; }
        public CharacterElement Element { get; }
        public CharacterStats BaseStats { get; }
        public string PortraitPath { get; }
        public string SpritePath { get; }
        public bool IsStartCharacter { get; }

        /// <summary>
        /// Skill-Pool für die Level-Up-Auswahl (vorläufiger „Skillbaum"): welche Upgrades
        /// dieser Charakter angeboten bekommt und wie häufig.
        /// </summary>
        public IReadOnlyList<SkillWeight> SkillPool { get; }

        /// <summary>
        /// 4 Varianten-Namen (Index 0 = Hauptname). Stammen aus der Kulturtradition des Charakters.
        /// Werden im Coop verwendet wenn derselbe Charakter mehrfach gewählt wird.
        /// </summary>
        public string[] VariantNames { get; }

        /// <summary>
        /// Subtile Sprite-Einfärbung je Variante. Variant 0 = Standard (weiß = kein Tint).
        /// </summary>
        public static readonly Color[] VariantTints =
        {
            new Color(1.00f, 1.00f, 1.00f), // Variante 0: Standard
            new Color(1.00f, 0.88f, 0.75f), // Variante 1: Warmer Sonnenuntergang-Tint
            new Color(0.78f, 0.90f, 1.00f), // Variante 2: Kühler Mondlicht-Tint
            new Color(0.90f, 0.78f, 1.00f), // Variante 3: Zwielicht/Lila-Tint
        };

        public CharacterData(string id, string displayName, string role, string description,
            CharacterElement element, CharacterStats baseStats, string portraitPath, string spritePath,
            string[] variantNames, IReadOnlyList<SkillWeight> skillPool, bool isStartCharacter = false)
        {
            Id               = id;
            DisplayName      = displayName;
            Role             = role;
            Description      = description;
            Element          = element;
            BaseStats        = baseStats;
            PortraitPath     = portraitPath;
            SpritePath       = spritePath;
            VariantNames     = variantNames ?? new[] { displayName, displayName, displayName, displayName };
            SkillPool        = skillPool;
            IsStartCharacter = isStartCharacter;
        }

        /// <summary>Gibt den Namen für eine bestimmte Variante zurück.</summary>
        public string GetVariantName(int variantIndex)
            => VariantNames[Mathf.Clamp(variantIndex, 0, VariantNames.Length - 1)];

        public static Color GetVariantTint(int variantIndex)
            => VariantTints[Mathf.Clamp(variantIndex, 0, VariantTints.Length - 1)];
    }

    /// <summary>
    /// Enthält alle spielbaren Charaktere mit ihren Basis-Daten aus dem Lore-Dokument.
    /// </summary>
    public static class CharacterDatabase
    {
        private static SkillWeight W(SkillType t, int w = 1) => new(t, w);

        public static readonly Dictionary<string, CharacterData> All = new()
        {
            {
                "Esmeralda", new CharacterData(
                    id: "Esmeralda",
                    displayName: "Prinzessin Esmeralda",
                    role: "Magierin",
                    description: "Die letzte Erbin eines alten Königshauses, das einst den Obelisken bewachte. " +
                                 "Ihr Feuer ist kein bloßes Element – es ist die Erinnerung an ein verbranntes " +
                                 "Königreich und der Anfang von etwas Neuem.",
                    element: CharacterElement.Fire,
                    baseStats: new CharacterStats
                    {
                        Intelligence = 8,
                        Strength     = 4,
                        Agility      = 6,
                        Constitution = 5,
                        Willpower    = 7,
                        Endurance    = 5
                    },
                    portraitPath: "res://Assets/Characters/Fire/Esmeralda.png",
                    spritePath:   "res://Assets/Characters/Fire/Esmeralda_sketch.svg",
                    variantNames: new[] { "Esmeralda", "Sera", "Vael", "Kaelra" },
                    skillPool: new[]
                    {
                        W(SkillType.MagicDamageUp, 3), W(SkillType.AreaUp, 2), W(SkillType.Multishot, 2),
                        W(SkillType.AttackSpeed, 2), W(SkillType.CritChance), W(SkillType.HpUp),
                        W(SkillType.HpRegen), W(SkillType.SpeedUp),
                    },
                    isStartCharacter: true)
            },
            {
                "Rusk", new CharacterData(
                    id: "Rusk",
                    displayName: "Rusk",
                    role: "Tank / Supporter",
                    description: "Ein uralter Steinwächter aus den Tiefen der Erde. " +
                                 "Träge, geduldig, enorm stabil – der letzte, der noch weiß, " +
                                 "wie die Erde einmal eine Seele hatte.",
                    element: CharacterElement.Earth,
                    baseStats: new CharacterStats
                    {
                        Intelligence = 3,
                        Strength     = 7,
                        Agility      = 2,
                        Constitution = 10,
                        Willpower    = 5,
                        Endurance    = 2
                    },
                    portraitPath: "res://Assets/Characters/Earth/Rusk_sketch.svg",
                    spritePath:   "res://Assets/Characters/Earth/Rusk_sketch.svg",
                    variantNames: new[] { "Rusk", "Korrath", "Borvann", "Tharok" },
                    skillPool: new[]
                    {
                        W(SkillType.HpUp, 3), W(SkillType.HpRegen, 2), W(SkillType.DamageUp, 3),
                        W(SkillType.AreaUp, 2), W(SkillType.AttackSpeed), W(SkillType.SpeedUp),
                    })
            },
            {
                "Thalira", new CharacterData(
                    id: "Thalira",
                    displayName: "Thalira",
                    role: "Heilerin / Magierin",
                    description: "Eine Wasserwächterin aus den Spiegelseen – weder Mensch noch Geist, " +
                                 "sondern eine lebendige Erinnerung. Sie erinnert sich an alle, die im " +
                                 "Wasser gestorben sind, und hält dennoch ihre Hand über die Überlebenden.",
                    element: CharacterElement.Water,
                    baseStats: new CharacterStats
                    {
                        Intelligence = 7,
                        Strength     = 2,
                        Agility      = 4,
                        Constitution = 7,
                        Willpower    = 8,
                        Endurance    = 4
                    },
                    portraitPath: "res://Assets/Characters/Water/Thalira_sketch.svg",
                    spritePath:   "res://Assets/Characters/Water/Thalira_sketch.svg",
                    variantNames: new[] { "Thalira", "Nyris", "Selva", "Osea" },
                    skillPool: new[]
                    {
                        W(SkillType.HpRegen, 3), W(SkillType.MagicDamageUp, 2), W(SkillType.HpUp, 2),
                        W(SkillType.AreaUp, 2), W(SkillType.Multishot), W(SkillType.SpeedUp),
                    })
            },
            {
                "Vehyr", new CharacterData(
                    id: "Vehyr",
                    displayName: "Vehyr",
                    role: "Ranger / Assassine / Duelist",
                    description: "Ein Windläufer – weder ganz Mensch noch ganz Elementar. " +
                                 "Extrem agil und unberechenbar. " +
                                 "Seine Freiheit ist seine größte Stärke und seine größte Schwäche.",
                    element: CharacterElement.Wind,
                    baseStats: new CharacterStats
                    {
                        Intelligence = 5,
                        Strength     = 5,
                        Agility      = 10,
                        Constitution = 4,
                        Willpower    = 4,
                        Endurance    = 8
                    },
                    portraitPath: "res://Assets/Characters/Wind/Vehyr_sketch.svg",
                    spritePath:   "res://Assets/Characters/Wind/Vehyr_sketch.svg",
                    variantNames: new[] { "Vehyr", "Caelan", "Aeron", "Ilyr" },
                    skillPool: new[]
                    {
                        W(SkillType.AttackSpeed, 3), W(SkillType.CritChance, 3), W(SkillType.SpeedUp, 2),
                        W(SkillType.DamageUp, 2), W(SkillType.Multishot, 2), W(SkillType.HpUp),
                    })
            },
            {
                "Morvane", new CharacterData(
                    id: "Morvane",
                    displayName: "Morvane",
                    role: "Totensprecher / Magier",
                    description: "Eine Präsenz zwischen Leben, Erinnerung und Verfall. " +
                                 "Er ist nicht der Feind des Lebens – sondern jener, der es versteht. " +
                                 "Seine Macht ist eine Art letzter Respekt vor allem, was vergeht.",
                    element: CharacterElement.Death,
                    baseStats: new CharacterStats
                    {
                        Intelligence = 9,
                        Strength     = 3,
                        Agility      = 4,
                        Constitution = 6,
                        Willpower    = 9,
                        Endurance    = 3
                    },
                    portraitPath: "res://Assets/Characters/Death/Morvane_sketch.svg",
                    spritePath:   "res://Assets/Characters/Death/Morvane_sketch.svg",
                    variantNames: new[] { "Morvane", "Varkh", "Nyxar", "Drenhal" },
                    skillPool: new[]
                    {
                        W(SkillType.MagicDamageUp, 3), W(SkillType.Multishot, 3), W(SkillType.AreaUp, 2),
                        W(SkillType.CritChance), W(SkillType.HpUp), W(SkillType.HpRegen),
                    })
            }
        };
    }
}
