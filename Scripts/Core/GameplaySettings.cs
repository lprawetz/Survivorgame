using Godot;

namespace SurvivorGame.Core
{
    /// <summary>
    /// Kampfanzeige-Optionen (user://settings.cfg, Abschnitt [gameplay]):
    /// Lebensbalken über Gegnern und Schadenszahlen (beides standardmäßig aus) sowie pro Spieler
    /// die Level-Up-Checkbox „Volle Plätze: Upgrades direkt zeigen" (wird sofort gespeichert).
    /// </summary>
    public static class GameplaySettings
    {
        private const string SettingsPath = "user://settings.cfg";

        public static bool ShowEnemyHealthBars { get; set; } = false;
        public static bool ShowDamageNumbers   { get; set; } = false;

        /// <summary>Probe der neuen Weltgrafik (Stilprobe-Stil) für Wiese und Wald – gilt ab der nächsten Runde.</summary>
        public static bool NewWorldArt         { get; set; } = true;

        // Level-Up pro Spieler (P1–P4): Bei vollen Fähigkeitsplätzen direkt Upgrades statt Fähigkeiten zeigen
        private static readonly bool[] LevelUpAttributes = new bool[PlayerInputManager.MaxPlayers];

        public static bool GetLevelUpAttributes(int playerIndex) =>
            playerIndex >= 0 && playerIndex < LevelUpAttributes.Length && LevelUpAttributes[playerIndex];

        public static void SetLevelUpAttributes(int playerIndex, bool on)
        {
            if (playerIndex < 0 || playerIndex >= LevelUpAttributes.Length) return;
            LevelUpAttributes[playerIndex] = on;
            Save();
        }

        public static void Load()
        {
            var cfg = new ConfigFile();
            if (cfg.Load(SettingsPath) != Error.Ok) return;
            ShowEnemyHealthBars = (bool)cfg.GetValue("gameplay", "enemy_health_bars", false);
            ShowDamageNumbers   = (bool)cfg.GetValue("gameplay", "damage_numbers",    false);
            NewWorldArt         = (bool)cfg.GetValue("gameplay", "new_world_art",     true);
            for (int i = 0; i < LevelUpAttributes.Length; i++)
                LevelUpAttributes[i] = (bool)cfg.GetValue("gameplay", $"levelup_attributes_p{i + 1}", false);
        }

        public static void Save()
        {
            var cfg = new ConfigFile();
            cfg.Load(SettingsPath); // andere Abschnitte (Audio, Anzeige) erhalten
            cfg.SetValue("gameplay", "enemy_health_bars", ShowEnemyHealthBars);
            cfg.SetValue("gameplay", "damage_numbers",    ShowDamageNumbers);
            cfg.SetValue("gameplay", "new_world_art",     NewWorldArt);
            for (int i = 0; i < LevelUpAttributes.Length; i++)
                cfg.SetValue("gameplay", $"levelup_attributes_p{i + 1}", LevelUpAttributes[i]);
            cfg.Save(SettingsPath);
        }
    }
}
