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
            CharacterElement.Death => "Seelen",
            _                      => element.ToString()
        };
    }

    /// <summary>Die sechs Attribute. Sie steigen mit jeder Stufe fest nach der Gewichtung des Charakters (Combat.LevelUpgrades).</summary>
    public enum StatAttribute { Intelligence, Strength, Agility, Constitution, Willpower, Endurance }

    public static class AttributeExtensions
    {
        public static string ToGerman(this StatAttribute a) => a switch
        {
            StatAttribute.Intelligence => "Intelligenz",
            StatAttribute.Strength     => "Stärke",
            StatAttribute.Agility      => "Geschick",
            StatAttribute.Constitution => "Konstitution",
            StatAttribute.Willpower    => "Willenskraft",
            StatAttribute.Endurance    => "Beweglichkeit",
            _                      => a.ToString()
        };

        /// <summary>Wirkung eines Attributs für diesen Charakter (Vehyr: Geschick, Rusk: Konstitution statt Stärke für Schaden).</summary>
        public static string Effect(this StatAttribute a, CharacterData character)
        {
            var physical = character?.PhysicalAttribute ?? StatAttribute.Strength;
            if (physical == StatAttribute.Agility && a == StatAttribute.Agility)            return "Schaden physischer Fähigkeiten, Krit-Chance, kürzere Abklingzeiten, Ausweichchance";
            if (physical == StatAttribute.Constitution && a == StatAttribute.Constitution) return "Schaden physischer Fähigkeiten, Leben, Regeneration und Widerstand";
            if (physical != StatAttribute.Strength && a == StatAttribute.Strength) return "Leben, Rückstoß";
            return a.Effect();
        }

        public static string Effect(this StatAttribute a) => a switch
        {
            StatAttribute.Intelligence => "Schaden magischer Fähigkeiten, Erfahrung, Sammelradius, Set-Fähigkeit",
            StatAttribute.Strength     => "Schaden physischer Fähigkeiten, Leben, Rückstoß",
            StatAttribute.Agility      => "Krit-Chance, kürzere Abklingzeiten und Ausweichchance",
            StatAttribute.Constitution => "Leben, Regeneration und Widerstand",
            StatAttribute.Willpower    => "Fläche und Dauer der Fähigkeiten, Set-Fähigkeit",
            StatAttribute.Endurance    => "Bewegungsgeschwindigkeit, kürzere Ausweich-Abklingzeit, Geschosse (je 15 Punkte)",
            _                      => ""
        };
    }

    /// <summary>
    /// Basisattribute eines Charakters. Alle abgeleiteten Werte berechnen sich aus diesen.
    /// </summary>
    public class CharacterStats
    {
        public int Intelligence { get; set; }  // Schaden magischer Fähigkeiten
        public int Strength { get; set; }       // Schaden physischer Fähigkeiten
        public int Agility { get; set; }        // Krit-Chance / Abklingzeiten / Ausweichchance
        public int Constitution { get; set; }   // Max HP / HP-Regen / Widerstände
        public int Willpower { get; set; }      // Fläche / Dauer / Set-Fähigkeit
        public int Endurance { get; set; }      // Bewegungsgeschwindigkeit / Ausweich-Abklingzeit / Geschosse

        // Level-Up-Upgrades dieser Runde (Combat.LevelUpgrades), additiv als Anteil (0,12 = +12 %)
        public float UpDamage { get; set; }      // Schaden aller Fähigkeiten (AbilityManager.DamageMultiplier)
        public float UpArea { get; set; }        // Fläche
        public float UpHaste { get; set; }       // Abklingzeit-Tempo
        public float UpSpeed { get; set; }       // Bewegungstempo
        public int   UpProjectiles { get; set; } // zusätzliche Geschosse

        public float UpgradeTotal(UpgradeStat s) => s switch
        {
            UpgradeStat.Damage   => UpDamage,
            UpgradeStat.Area     => UpArea,
            UpgradeStat.Cooldown => UpHaste,
            UpgradeStat.Speed    => UpSpeed,
            _                    => UpProjectiles,
        };

        public void AddUpgrade(UpgradeStat s, float amount)
        {
            switch (s)
            {
                case UpgradeStat.Damage:   UpDamage += amount; break;
                case UpgradeStat.Area:     UpArea   += amount; break;
                case UpgradeStat.Cooldown: UpHaste  += amount; break;
                case UpgradeStat.Speed:    UpSpeed  += amount; break;
                default:                   UpProjectiles += Mathf.RoundToInt(amount); break;
            }
        }

        public CharacterStats Clone() => (CharacterStats)MemberwiseClone();

        public int Get(StatAttribute a) => a switch
        {
            StatAttribute.Intelligence => Intelligence,
            StatAttribute.Strength     => Strength,
            StatAttribute.Agility      => Agility,
            StatAttribute.Constitution => Constitution,
            StatAttribute.Willpower    => Willpower,
            _                      => Endurance,
        };

        public void Add(StatAttribute a, int amount)
        {
            switch (a)
            {
                case StatAttribute.Intelligence: Intelligence += amount; break;
                case StatAttribute.Strength:     Strength     += amount; break;
                case StatAttribute.Agility:      Agility      += amount; break;
                case StatAttribute.Constitution: Constitution += amount; break;
                case StatAttribute.Willpower:    Willpower    += amount; break;
                case StatAttribute.Endurance:    Endurance    += amount; break;
            }
        }

        // Abgeleitete Werte
        public float MaxHp        => 50f + Constitution * 15f + Strength * 3f;   // Stärke: rohe Kraft macht zäher
        public float HpRegen      => Constitution * 0.5f;
        public float MoveSpeed    => (BaseMoveSpeed + Endurance * MoveSpeedPerPoint) * (1f + UpSpeed);
        /// <summary>Grundtempo und Zuwachs je Punkt Beweglichkeit (×1,5 gegenüber früher 80 + 10).</summary>
        public const float BaseMoveSpeed = 120f, MoveSpeedPerPoint = 15f;
        public float CritChance   => Agility * 0.02f;

        /// <summary>Schadensfaktor magischer Fähigkeiten (Intelligenz).</summary>
        public float MagicScale    => 0.6f + Intelligence * 0.06f;
        /// <summary>Schadensfaktor physischer Fähigkeiten (Stärke).</summary>
        public float PhysicalScale => 0.6f + Strength * 0.06f;
        /// <summary>Schadensfaktor physischer Fähigkeiten von Geschick-Kämpfern (Vehyr).</summary>
        public float AgilityScale  => 0.6f + Agility * 0.06f;
        /// <summary>Schadensfaktor physischer Fähigkeiten von Konstitutions-Kämpfern (Rusk).</summary>
        public float ConstitutionScale => 0.6f + Constitution * 0.06f;
        /// <summary>Schadensfaktor zum jeweiligen Skalierungsattribut.</summary>
        public float ScaleFor(StatAttribute a) => a switch
        {
            StatAttribute.Intelligence => MagicScale,
            StatAttribute.Agility      => AgilityScale,
            StatAttribute.Constitution => ConstitutionScale,
            _                          => PhysicalScale,
        };
        /// <summary>Teiler der Abklingzeiten (Beweglichkeit).</summary>
        public float AbilityHaste    => 1f + Agility * 0.03f + UpHaste;
        /// <summary>Faktor für Flächen (Willenskraft).</summary>
        public float AbilityArea     => 1f + Willpower * 0.025f + UpArea;
        /// <summary>Faktor für Wirkungsdauern (Willenskraft).</summary>
        public float AbilityDuration => 1f + Willpower * 0.03f;

        /// <summary>Schadensreduktion durch Konstitution (Widerstände), max. 40 %.</summary>
        public float DamageReduction => Mathf.Min(0.4f, Constitution * 0.02f);

        /// <summary>Stärke der Set-Fähigkeit (Schaden/Heilung) durch Willenskraft.</summary>
        public float AbilityPower => 1f + Willpower * 0.05f + Intelligence * 0.01f;

        // ─── Zweitwirkungen, damit Stärke und Intelligenz für jeden Charakter zählen ───

        /// <summary>Rückstoß der eigenen Fähigkeiten (Stärke): +1 % je Punkt.</summary>
        public float KnockbackScale => 1f + Strength * 0.01f;

        /// <summary>Zusätzliche Erfahrung für eigene Kills (Intelligenz): +0,5 % je Punkt, höchstens +25 %.</summary>
        public float XpBonus => Mathf.Min(0.25f, Intelligence * 0.005f);

        /// <summary>Größerer Sammelradius für Materialien (Intelligenz): +1,5 px je Punkt.</summary>
        public float PickupBonus => Intelligence * 1.5f;

        /// <summary>Chance, einem Treffer ganz auszuweichen (Beweglichkeit): 0,3 % je Punkt, höchstens 20 %.</summary>
        public float DodgeChance => Mathf.Min(0.20f, Agility * 0.003f);

        // ─── Beweglichkeit (Endurance) ───

        /// <summary>Teiler der Ausweich-Abklingzeit (Beweglichkeit): 5 % je Punkt, höchstens 2,5-mal so schnell.</summary>
        public float DodgeCooldownDivisor => Mathf.Min(MaxDodgeDivisor, 1f + Endurance * DodgeHastePerPoint);
        public const float DodgeHastePerPoint = 0.05f, MaxDodgeDivisor = 2.5f;

        public const int PointsPerProjectile = 15;
        public const int MaxExtraProjectiles = 2;
        /// <summary>Zusätzliche Geschosse für alle Geschoss-Fähigkeiten (Beweglichkeit): +1 je 15 Punkte, höchstens +2.</summary>
        public int ExtraProjectiles => Mathf.Clamp(Endurance / PointsPerProjectile, 0, MaxExtraProjectiles) + UpProjectiles;

        /// <summary>Abklingzeit-Reduktion der Set-Fähigkeit durch Willenskraft, max. 40 %.</summary>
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
        public string WeaponId;     // ausgerüstete legendäre Waffe (null = keine)

        public PlayerSelection(string id, int variant, int playerIndex, string weaponId = null)
        {
            CharacterId  = id;
            VariantIndex = variant;
            PlayerIndex  = playerIndex;
            WeaponId     = weaponId;
        }
    }

    /// <summary>Gewichtung eines Attributs beim festen Zuwachs je Stufe.</summary>
    public readonly struct AttributeWeight
    {
        public StatAttribute Attribute { get; }
        public int       Weight { get; }
        public AttributeWeight(StatAttribute attribute, int weight) { Attribute = attribute; Weight = weight; }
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
        /// <summary>Attribut, mit dem physischer Schaden wächst (Stärke; bei Vehyr Geschick).</summary>
        public StatAttribute PhysicalAttribute { get; }

        /// <summary>
        /// Gewichtung der Attribute beim festen Zuwachs je Stufe: welche Attribute dieser
        /// Charakter wie viele Punkte bekommt.
        /// </summary>
        public IReadOnlyList<AttributeWeight> AttributeWeights { get; }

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
            string[] variantNames, IReadOnlyList<AttributeWeight> attributeWeights, bool isStartCharacter = false,
            StatAttribute physicalAttribute = StatAttribute.Strength)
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
            AttributeWeights = attributeWeights;
            IsStartCharacter = isStartCharacter;
            PhysicalAttribute = physicalAttribute;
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
        private static AttributeWeight W(StatAttribute a, int w = 1) => new(a, w);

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
                    portraitPath: "res://Assets/Characters/Fire/Esmeralda_portrait_pixel.png",
                    spritePath:   "res://Assets/Characters/Fire/Esmeralda_sprite.png",
                    variantNames: new[] { "Esmeralda", "Sera", "Vael", "Kaelra" },
                    attributeWeights: new[]
                    {
                        W(StatAttribute.Intelligence, 3), W(StatAttribute.Willpower, 2), W(StatAttribute.Agility, 2),
                        W(StatAttribute.Constitution), W(StatAttribute.Endurance), W(StatAttribute.Strength),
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
                    portraitPath: "res://Assets/Characters/Earth/Rusk_portrait_pixel.png",
                    spritePath:   "res://Assets/Characters/Earth/Rusk_sprite.png",
                    variantNames: new[] { "Rusk", "Korrath", "Borvann", "Tharok" },
                    attributeWeights: new[]
                    {
                        W(StatAttribute.Constitution, 3), W(StatAttribute.Strength, 3), W(StatAttribute.Willpower, 2),
                        W(StatAttribute.Agility), W(StatAttribute.Endurance), W(StatAttribute.Intelligence),
                    },
                    physicalAttribute: StatAttribute.Constitution)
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
                    portraitPath: "res://Assets/Characters/Water/Thalira_portrait_pixel.png",
                    spritePath:   "res://Assets/Characters/Water/Thalira_sprite.png",
                    variantNames: new[] { "Thalira", "Nyris", "Selva", "Osea" },
                    attributeWeights: new[]
                    {
                        W(StatAttribute.Willpower, 3), W(StatAttribute.Intelligence, 3), W(StatAttribute.Constitution, 2),
                        W(StatAttribute.Agility), W(StatAttribute.Endurance), W(StatAttribute.Strength),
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
                    portraitPath: "res://Assets/Characters/Wind/Vehyr_portrait_pixel.png",
                    spritePath:   "res://Assets/Characters/Wind/Vehyr_sprite.png",
                    variantNames: new[] { "Vehyr", "Caelan", "Aeron", "Ilyr" },
                    attributeWeights: new[]
                    {
                        W(StatAttribute.Agility, 3), W(StatAttribute.Endurance, 2), W(StatAttribute.Constitution, 2),
                        W(StatAttribute.Strength), W(StatAttribute.Willpower), W(StatAttribute.Intelligence),
                    },
                    physicalAttribute: StatAttribute.Agility)
            },
            {
                "Morvaine", new CharacterData(
                    id: "Morvaine",
                    displayName: "Morvaine",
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
                    portraitPath: "res://Assets/Characters/Death/Morvaine_portrait_pixel.png",
                    spritePath:   "res://Assets/Characters/Death/Morvaine_sprite.png",
                    variantNames: new[] { "Morvaine", "Varkh", "Nyxar", "Drenhal" },
                    attributeWeights: new[]
                    {
                        W(StatAttribute.Intelligence, 3), W(StatAttribute.Willpower, 3), W(StatAttribute.Constitution, 2),
                        W(StatAttribute.Agility), W(StatAttribute.Endurance), W(StatAttribute.Strength),
                    })
            }
        };
    }
}
