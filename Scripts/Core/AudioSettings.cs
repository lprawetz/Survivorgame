using Godot;

namespace SurvivorGame.Core
{
    /// <summary>
    /// Lädt, speichert und wendet die Lautstärke-Einstellungen (user://settings.cfg) an.
    /// Werte sind linear 0.0–1.0 und werden auf die Busse Master, Music und SFX gelegt.
    /// </summary>
    public static class AudioSettings
    {
        private const string SettingsPath = "user://settings.cfg";

        public static readonly string[] Buses = { "Master", "Music", "SFX" };

        public static double Master { get; set; } = 1.0;
        public static double Music  { get; set; } = 1.0;
        public static double Sfx    { get; set; } = 1.0;
        /// <summary>Alles stumm (Master-Bus), die Lautstärken bleiben dabei erhalten.</summary>
        public static bool   Muted  { get; set; }

        public static void LoadAndApply()
        {
            var cfg = new ConfigFile();
            if (cfg.Load(SettingsPath) == Error.Ok)
            {
                Master = (double)cfg.GetValue("audio", "master", 1.0);
                Music  = (double)cfg.GetValue("audio", "music",  1.0);
                Sfx    = (double)cfg.GetValue("audio", "sfx",    1.0);
                Muted  = (bool)cfg.GetValue("audio", "muted", false);
            }
            ApplyAll();
        }

        public static void Save()
        {
            var cfg = new ConfigFile();
            cfg.Load(SettingsPath); // andere Abschnitte (Anzeige) erhalten
            cfg.SetValue("audio", "master", Master);
            cfg.SetValue("audio", "music",  Music);
            cfg.SetValue("audio", "sfx",    Sfx);
            cfg.SetValue("audio", "muted",  Muted);
            cfg.Save(SettingsPath);
        }

        public static void ApplyAll()
        {
            Apply("Master", Master);
            Apply("Music",  Music);
            Apply("SFX",    Sfx);
            ApplyMute();
        }

        public static void ApplyMute()
        {
            int idx = AudioServer.GetBusIndex("Master");
            if (idx >= 0) AudioServer.SetBusMute(idx, Muted);
        }

        public static void Apply(string busName, double linearValue)
        {
            int idx = AudioServer.GetBusIndex(busName);
            if (idx < 0) return;
            // Lautstärke 0.0–1.0 → Dezibel; Stille bei 0 = -80 dB
            float db = linearValue <= 0.0001 ? -80f : Mathf.LinearToDb((float)linearValue);
            AudioServer.SetBusVolumeDb(idx, db);
        }
    }
}
