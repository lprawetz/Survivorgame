using System.Collections.Generic;
using Godot;

namespace SurvivorGame.Core
{
    /// <summary>
    /// Lädt, speichert und wendet die Anzeige-Einstellungen (user://settings.cfg, Abschnitt [display]) an.
    /// Die UI skaliert über den Stretch-Modus (project.godot) automatisch mit der Fenstergröße;
    /// hier wird nur festgelegt, ob Fenster oder Vollbild und wie groß das Fenster ist.
    /// </summary>
    public static class DisplaySettings
    {
        private const string SettingsPath = "user://settings.cfg";

        /// <summary>Gängige Fenstergrößen (16:9); angeboten werden nur die, die auf den Bildschirm passen.</summary>
        private static readonly Vector2I[] Presets =
        {
            new(1152, 648), new(1280, 720), new(1366, 768), new(1600, 900),
            new(1920, 1080), new(2560, 1440), new(3200, 1800), new(3840, 2160),
        };

        public static bool     Fullscreen { get; set; } = false;
        /// <summary>Fenstergröße im Fenstermodus; (0,0) = noch nie gesetzt → Projektstandard behalten.</summary>
        public static Vector2I WindowSize { get; set; } = Vector2I.Zero;

        public static void LoadAndApply(Window root)
        {
            var cfg = new ConfigFile();
            if (cfg.Load(SettingsPath) == Error.Ok)
            {
                Fullscreen = (bool)cfg.GetValue("display", "fullscreen", false);
                WindowSize = new Vector2I(
                    (int)cfg.GetValue("display", "width",  0),
                    (int)cfg.GetValue("display", "height", 0));
            }
            Apply(root);
        }

        public static void Save()
        {
            var cfg = new ConfigFile();
            cfg.Load(SettingsPath); // andere Abschnitte (Audio) erhalten
            cfg.SetValue("display", "fullscreen", Fullscreen);
            cfg.SetValue("display", "width",  WindowSize.X);
            cfg.SetValue("display", "height", WindowSize.Y);
            cfg.Save(SettingsPath);
        }

        public static void Apply(Window root)
        {
            if (Fullscreen)
            {
                root.Mode = Window.ModeEnum.Fullscreen;
                return;
            }

            root.Mode = Window.ModeEnum.Windowed;
            if (WindowSize.X <= 0 || WindowSize.Y <= 0) return;

            // Nie größer als der nutzbare Bildschirmbereich (Taskleiste abgezogen)
            Vector2I usable = DisplayServer.ScreenGetUsableRect(root.CurrentScreen).Size;
            root.Size = new Vector2I(Mathf.Min(WindowSize.X, usable.X), Mathf.Min(WindowSize.Y, usable.Y));
            root.MoveToCenter();
        }

        /// <summary>Fenstergrößen, die auf den aktuellen Bildschirm passen (inkl. der aktuellen).</summary>
        public static List<Vector2I> AvailableSizes(Window root)
        {
            Vector2I usable = DisplayServer.ScreenGetUsableRect(root.CurrentScreen).Size;
            var list = new List<Vector2I>();
            foreach (var p in Presets)
                if (p.X <= usable.X && p.Y <= usable.Y) list.Add(p);

            Vector2I current = WindowSize.X > 0 ? WindowSize : root.Size;
            if (!list.Contains(current)) list.Add(current);
            list.Sort((a, b) => (a.X * a.Y).CompareTo(b.X * b.Y));
            return list;
        }
    }
}
