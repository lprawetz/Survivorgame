using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Core
{
    /// <summary>
    /// Verzeichnis der bekannten Welten (Seeds) für die Weltwahl auf der Kartenseite.
    ///
    /// Eine Welt kommt hinein, sobald sie erzeugt oder gespielt wird (<see cref="Touch"/>), dazu
    /// alle Welten, für die schon eine Karte (user://world_&lt;seed&gt;.dat, siehe WorldAtlas) existiert.
    /// Gespeichert in user://worlds.cfg: Anzeigename (z. B. der eingegebene Seed-Text) und
    /// wann zuletzt gespielt.
    /// </summary>
    public static class WorldList
    {
        private const string FilePath = "user://worlds.cfg";

        public sealed class Entry
        {
            public int    Seed;
            public string Label;      // eingegebener Text oder die Zahl
            public long   LastPlayed; // Unix-Zeit (Sekunden), 0 = unbekannt
            public bool   HasMap;     // es gibt schon eine aufgedeckte Karte
            public bool   Preview;    // Welt mit der neuen, noch unfertigen Weltgenerierung
        }

        private static string Section(int seed) => $"w{(uint)seed}";

        /// <summary>Alle bekannten Welten, zuletzt gespielte zuerst.</summary>
        public static List<Entry> All()
        {
            var bySeed = new Dictionary<int, Entry>();
            var cfg = new ConfigFile();
            if (cfg.Load(FilePath) == Error.Ok)
                foreach (string section in cfg.GetSections())
                {
                    int seed = (int)cfg.GetValue(section, "seed", 0);
                    if (seed == 0) continue;
                    bySeed[seed] = new Entry
                    {
                        Seed       = seed,
                        Label      = (string)cfg.GetValue(section, "label", seed.ToString()),
                        LastPlayed = (long)cfg.GetValue(section, "last", 0L),
                        Preview    = (int)cfg.GetValue(section, "gen", 0) > CurrentGeneration,
                    };
                }

            // Welten mit Karte, die (noch) nicht im Verzeichnis stehen (z. B. aus älteren Versionen)
            using var dir = DirAccess.Open("user://");
            if (dir != null)
                foreach (string file in dir.GetFiles())
                {
                    if (!file.StartsWith("world_") || !file.EndsWith(".dat")) continue;
                    if (!uint.TryParse(file["world_".Length..^".dat".Length], out uint u) || u == 0) continue;
                    int seed = (int)u;
                    if (!bySeed.TryGetValue(seed, out var e))
                        bySeed[seed] = e = new Entry { Seed = seed, Label = seed.ToString() };
                    e.HasMap = true;
                }

            var list = new List<Entry>(bySeed.Values);
            list.Sort((a, b) => b.LastPlayed != a.LastPlayed ? b.LastPlayed.CompareTo(a.LastPlayed) : string.CompareOrdinal(a.Label, b.Label));
            return list;
        }

        /// <summary>
        /// Regeln der Weltentstehung. 1 = bis Dezember 2026, 2 = Klimazonen (kein Eis neben Wüste),
        /// 3 = Legendäre Schmieden nur noch oben in hohen Felsmassiven.
        /// Jede Welt behält die Regeln, mit denen sie begonnen wurde – sonst passten aufgedeckte Karte,
        /// Dörfer und Schmieden nicht mehr zum Boden.
        /// </summary>
        public const int CurrentGeneration = 3;

        /// <summary>
        /// 4 = endlose Welt aus Flussgebieten (Generation.BasinMap). Noch im Einbau und deshalb nur auf Wunsch (Häkchen in der
        /// Weltwahl): Orte und Wege solcher Welten können sich bis zur Fertigstellung noch verschieben.
        /// </summary>
        public const int PreviewGeneration = 4;

        /// <summary>Entstehungsregeln einer Welt. Schon bekannte Welten ohne Eintrag stammen aus der Zeit davor.</summary>
        public static int Generation(int seed)
        {
            var cfg = new ConfigFile();
            cfg.Load(FilePath);
            return Generation(cfg, seed);
        }

        private static int Generation(ConfigFile cfg, int seed)
        {
            string s = Section(seed);
            if (cfg.HasSectionKey(s, "gen")) return (int)cfg.GetValue(s, "gen", CurrentGeneration);
            bool known = cfg.HasSection(s) || FileAccess.FileExists($"user://world_{(uint)seed}.dat");
            return known ? 1 : CurrentGeneration;
        }

        /// <summary>Welt eintragen bzw. als zuletzt gespielt markieren (Anzeigename optional).</summary>
        /// <param name="preview">Neue Welt mit der Vorschau-Generierung beginnen; bekannte Welten behalten ihre Regeln.</param>
        public static void Touch(int seed, string label = null, bool preview = false)
        {
            if (seed == 0) return;
            var cfg = new ConfigFile();
            cfg.Load(FilePath); // andere Welten erhalten
            string s = Section(seed);
            bool fresh = !cfg.HasSection(s) && !FileAccess.FileExists($"user://world_{(uint)seed}.dat");
            cfg.SetValue(s, "gen", fresh && preview ? PreviewGeneration : Generation(cfg, seed)); // vor dem ersten Eintrag bestimmen
            cfg.SetValue(s, "seed", seed);
            if (!string.IsNullOrWhiteSpace(label)) cfg.SetValue(s, "label", label.Trim());
            else if (!cfg.HasSectionKey(s, "label")) cfg.SetValue(s, "label", seed.ToString());
            cfg.SetValue(s, "last", (long)Time.GetUnixTimeFromSystem());
            cfg.Save(FilePath);
        }

        /// <summary>
        /// Wandelt eine Texteingabe in einen Seed: Zahl direkt, sonst stabiler String-Hash.
        /// Leer = 0 („zufällig“).
        /// </summary>
        public static int ParseSeed(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return 0;
            text = text.Trim();
            if (int.TryParse(text, out int numeric)) return numeric == 0 ? 1 : numeric;
            int hash = 17;
            unchecked { foreach (char c in text) hash = hash * 31 + c; }
            return hash == 0 ? 1 : hash;
        }

        /// <summary>„vor 3 Tagen“ o. Ä. für die Liste.</summary>
        public static string Ago(long unix)
        {
            if (unix <= 0) return "";
            double s = Time.GetUnixTimeFromSystem() - unix;
            if (s < 3600) return "gerade eben";
            if (s < 86400) return $"vor {(int)(s / 3600)} Std.";
            int d = (int)(s / 86400);
            return d == 1 ? "gestern" : $"vor {d} Tagen";
        }
    }
}
