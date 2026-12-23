using Godot;
using SurvivorGame.Characters;

namespace SurvivorGame.Combat
{
    /// <summary>Werte, die beim Level-Up direkt gesteigert werden können.</summary>
    public enum UpgradeStat { Damage, Area, Cooldown, Speed, Projectiles }

    /// <summary>Seltenheitsgrad eines Upgrades: je höher, desto stärker die Steigerung.</summary>
    public enum UpgradeGrade { Normal, Magisch, Selten, Heilig }

    /// <summary>
    /// Upgrades der Level-Up-Wahl: Schaden, Fläche, Abklingzeit, Geschwindigkeit und Geschosse,
    /// jeweils in vier Graden (normal, magisch, selten, heilig). Höhere Grade werden mit der Stufe
    /// wahrscheinlicher. Die Werte summieren sich in den CharacterStats (Up…-Felder).
    /// </summary>
    public static class LevelUpgrades
    {
        public static readonly UpgradeStat[] All =
            { UpgradeStat.Damage, UpgradeStat.Area, UpgradeStat.Cooldown, UpgradeStat.Speed, UpgradeStat.Projectiles };

        /// <summary>Steigerung je Grad (normal, magisch, selten, heilig).</summary>
        private static readonly float[] DamageV   = { 0.08f, 0.12f, 0.18f, 0.28f };
        private static readonly float[] AreaV     = { 0.07f, 0.11f, 0.16f, 0.25f };
        private static readonly float[] CooldownV = { 0.05f, 0.08f, 0.12f, 0.18f };
        private static readonly float[] SpeedV    = { 0.04f, 0.06f, 0.09f, 0.14f };
        /// <summary>Geschosse gibt es erst ab „selten“ (+1), „heilig“ bringt +2.</summary>
        private static readonly float[] ProjectilesV = { 0f, 0f, 1f, 2f };

        /// <summary>Höchstens so viele Geschosse über Upgrades (zusätzlich zu Beweglichkeit).</summary>
        public const int MaxProjectiles = 4;

        /// <summary>Wie oft ein Wert im Vergleich angeboten wird (Geschosse seltener, weil stark).</summary>
        public static int Weight(UpgradeStat s) => s == UpgradeStat.Projectiles ? 1 : 3;

        public static float Value(UpgradeStat s, UpgradeGrade g) => s switch
        {
            UpgradeStat.Damage      => DamageV[(int)g],
            UpgradeStat.Area        => AreaV[(int)g],
            UpgradeStat.Cooldown    => CooldownV[(int)g],
            UpgradeStat.Speed       => SpeedV[(int)g],
            _                       => ProjectilesV[(int)g],
        };

        /// <summary>Kann dieser Wert in diesem Grad überhaupt angeboten werden?</summary>
        public static bool Available(UpgradeStat s, UpgradeGrade g, CharacterStats stats) =>
            s != UpgradeStat.Projectiles || (g >= UpgradeGrade.Selten && stats.UpProjectiles < MaxProjectiles);

        /// <summary>
        /// Grad auswürfeln. Stufe 1: 70 % normal, 22 % magisch, 7 % selten, 1 % heilig;
        /// mit jeder Stufe etwas mehr selten/heilig (bei Stufe 30 etwa 42/30/20/8 %).
        /// </summary>
        public static UpgradeGrade RollGrade(int level, RandomNumberGenerator rng)
        {
            float holy  = Mathf.Min(0.10f, 0.01f + 0.0025f * level);
            float rare  = Mathf.Min(0.24f, 0.07f + 0.0045f * level);
            float magic = Mathf.Min(0.32f, 0.22f + 0.0035f * level);
            float r = rng.Randf();
            if (r < holy)                return UpgradeGrade.Heilig;
            if (r < holy + rare)         return UpgradeGrade.Selten;
            if (r < holy + rare + magic) return UpgradeGrade.Magisch;
            return UpgradeGrade.Normal;
        }

        public static string Name(UpgradeStat s) => s switch
        {
            UpgradeStat.Damage   => "Schaden",
            UpgradeStat.Area     => "Fläche",
            UpgradeStat.Cooldown => "Abklingzeit",
            UpgradeStat.Speed    => "Geschwindigkeit",
            _                    => "Geschosse",
        };

        public static string GradeName(UpgradeGrade g) => g switch
        {
            UpgradeGrade.Magisch => "Magisch",
            UpgradeGrade.Selten  => "Selten",
            UpgradeGrade.Heilig  => "Heilig",
            _                    => "Normal",
        };

        /// <summary>Farben wie bei den Gegenständen: neutral, blau, bernstein, orange.</summary>
        public static Color GradeColor(UpgradeGrade g) => g switch
        {
            UpgradeGrade.Magisch => new Color("45A2EC"), // Wasser_5
            UpgradeGrade.Selten  => new Color("FDCA3A"), // Bernstein_4
            UpgradeGrade.Heilig  => new Color("FE9730"), // Feuer_4
            _                    => new Color("FCF3D9"), // Neutral_7
        };

        /// <summary>Kartentitel, z. B. „Schaden +12 %“ oder „Geschosse +1“.</summary>
        public static string Title(UpgradeStat s, UpgradeGrade g)
        {
            float v = Value(s, g);
            return s == UpgradeStat.Projectiles ? $"{Name(s)} +{v:0}" : $"{Name(s)} +{Mathf.RoundToInt(v * 100f)} %";
        }

        /// <summary>Kartentext: was das Upgrade bewirkt und wie viel es insgesamt schon gibt.</summary>
        public static string Describe(UpgradeStat s, UpgradeGrade g, CharacterStats stats)
        {
            float v = Value(s, g), now = stats.UpgradeTotal(s);
            string Pct(float x) => $"+{Mathf.RoundToInt(x * 100f)} %";
            return s switch
            {
                UpgradeStat.Damage      => $"Mehr Schaden für alle Fähigkeiten.\n(bisher {Pct(now)} → {Pct(now + v)})",
                UpgradeStat.Area        => $"Größere Flächen und Wirkbereiche aller Fähigkeiten.\n(bisher {Pct(now)} → {Pct(now + v)})",
                UpgradeStat.Cooldown    => $"Alle Fähigkeiten laden schneller nach.\n(bisher {Pct(now)} → {Pct(now + v)} Tempo)",
                UpgradeStat.Speed       => $"Schnellere Bewegung.\n(bisher {Pct(now)} → {Pct(now + v)})",
                _                       => $"Mehr Geschosse für alle Geschoss-Fähigkeiten.\n(bisher +{now:0} → +{now + v:0}, höchstens +{MaxProjectiles})",
            };
        }

        // ─── Feste Attribute je Stufe ─────────────────────────────────────

        /// <summary>Attributpunkte je Stufe, verteilt nach der Gewichtung des Charakters.</summary>
        public const float AttributePointsPerLevel = 1.5f;

        /// <summary>Punkte eines Attributs, die bis zu dieser Stufe insgesamt vergeben sind (ohne Zufall).</summary>
        public static int AttributePointsAt(CharacterData data, StatAttribute attr, int level)
        {
            if (data?.AttributeWeights == null || level <= 1) return 0;
            int total = 0, weight = 0;
            foreach (var w in data.AttributeWeights)
            {
                total += w.Weight;
                if (w.Attribute == attr) weight += w.Weight;
            }
            if (total <= 0 || weight <= 0) return 0;
            // kleiner Versatz je Attribut, damit nicht alle Attribute auf derselben Stufe steigen
            float offset = 0.5f * (int)attr / 6f;
            return Mathf.FloorToInt((level - 1) * AttributePointsPerLevel * weight / total + offset);
        }
    }
}
