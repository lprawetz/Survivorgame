using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Core
{
    /// <summary>
    /// Verzeichnis der bekannten Welten (Seeds) für die Weltwahl auf der Kartenseite.
    ///
    /// Eine Welt kommt hinein, sobald sie erzeugt oder gespielt wird (<see cref="Touch"/>), dazu
    /// alle Welten, für die schon eine Karte (user://world_&lt;seed&gt;.dat, siehe WorldAtlas) existiert.
    /// Gespeichert in user://worlds.cfg: Name, Entstehungsregeln und wann zuletzt gespielt.
    /// </summary>
    public static class WorldList
    {
        private const string FilePath = "user://worlds.cfg";

        public sealed class Entry
        {
            public int    Seed;
            public string Label;      // Name der Welt; bei älteren der eingegebene Seed-Text oder die Zahl
            public long   LastPlayed; // Unix-Zeit (Sekunden), 0 = unbekannt
            public bool   HasMap;     // es gibt schon eine aufgedeckte Karte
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
        /// Regeln der Weltentstehung, je Welt gespeichert. Der Code kennt nur die aktuellen Regeln (5 = Welt aus
        /// Flussgebieten mit Massiven, Graten und Sätteln, Schrägsicht; Docs/Generierungsregeln.md). Welten mit einer
        /// kleineren Nummer waren Testwelten und entstehen mit den aktuellen Regeln neu. Der Eintrag bleibt, damit spätere
        /// Regeländerungen alte Welten erkennen können.
        /// </summary>
        public const int CurrentGeneration = 5;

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
        public static void Touch(int seed, string label = null)
        {
            if (seed == 0) return;
            var cfg = new ConfigFile();
            cfg.Load(FilePath); // andere Welten erhalten
            string s = Section(seed);
            cfg.SetValue(s, "gen", Generation(cfg, seed)); // vor dem ersten Eintrag bestimmen
            cfg.SetValue(s, "seed", seed);
            if (!string.IsNullOrWhiteSpace(label)) cfg.SetValue(s, "label", label.Trim());
            else if (!cfg.HasSectionKey(s, "label")) cfg.SetValue(s, "label", seed.ToString());
            cfg.SetValue(s, "last", (long)Time.GetUnixTimeFromSystem());
            cfg.Save(FilePath);
        }

        /// <summary>Name ändern, ohne die Reihenfolge „zuletzt gespielt“ anzutasten.</summary>
        public static void Rename(int seed, string label)
        {
            if (seed == 0 || string.IsNullOrWhiteSpace(label)) return;
            var cfg = new ConfigFile();
            cfg.Load(FilePath);
            string s = Section(seed);
            cfg.SetValue(s, "gen", Generation(cfg, seed)); // Welt kann noch ohne Eintrag sein (nur Karte vorhanden)
            cfg.SetValue(s, "seed", seed);
            cfg.SetValue(s, "label", label.Trim());
            cfg.Save(FilePath);
        }

        /// <summary>
        /// Welt endgültig löschen: Karte, Dorftruhen, eine darin gespeicherte Runde und den Eintrag. Der Eintrag geht zuletzt,
        /// damit bei einem Fehler die Entstehungsregeln erhalten bleiben. false = Karte ließ sich nicht entfernen, nichts geändert.
        /// </summary>
        public static bool Delete(int seed, SaveSystem save)
        {
            if (!WorldAtlas.Delete(seed)) return false;
            if (SessionSave.IsIn(seed)) SessionSave.Delete();
            save?.ForgetChest(seed);
            var cfg = new ConfigFile();
            if (cfg.Load(FilePath) == Error.Ok && cfg.HasSection(Section(seed)))
            {
                cfg.EraseSection(Section(seed));
                cfg.Save(FilePath);
            }
            return true;
        }

        /// <summary>Vorschlag für eine neue Welt: „Welt 1“, „Welt 2“ … (kleinste freie Zahl).</summary>
        public static string SuggestName()
        {
            var taken = new HashSet<string>();
            foreach (var w in All()) taken.Add(w.Label);
            int n = 1;
            while (taken.Contains($"Welt {n}")) n++;
            return $"Welt {n}";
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
