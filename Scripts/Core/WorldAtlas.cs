using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Core
{
    /// <summary>
    /// Dauerhaftes Wissen über eine Welt (einen Seed), über alle Runden hinweg:
    ///   - aufgedeckte Tiles (Fog of War, je Chunk 256 Bytes Biom bzw. 255 = unbekannt)
    ///   - entdeckte Dörfer und Legendäre Schmieden mit ihren beim Entdecken gewürfelten Namen
    ///
    /// Während einer Runde arbeitet das Spiel auf einer Kopie (<see cref="RunCopy"/>). Nur wenn die
    /// Runde geschafft wird, übernimmt <see cref="CommitRun"/> sie dauerhaft – wer stirbt, verliert,
    /// was er in dieser Runde aufgedeckt und entdeckt hat.
    ///
    /// Gespeichert in user://world_&lt;seed&gt;.dat (komprimiert). Jeder Seed hat seine eigene Datei,
    /// ein Seedwechsel beginnt also mit einer neuen, unbekannten Karte.
    /// </summary>
    public sealed class WorldAtlas
    {
        public sealed class Place
        {
            public Vector2I Cell;
            public Vector2  Position;
            public string   Name;
        }

        private const int Version = 1;

        public int Seed { get; private set; }
        public Dictionary<Vector2I, byte[]> Fog { get; } = new();
        public List<Place> Villages { get; } = new();
        public List<Place> Forges   { get; } = new();

        private static WorldAtlas _current;

        /// <summary>true = Arbeitskopie einer Runde, wird nie direkt in die Datei geschrieben.</summary>
        public bool IsRunCopy { get; private set; }

        /// <summary>Tiefe Kopie für eine Runde.</summary>
        public WorldAtlas RunCopy()
        {
            var c = new WorldAtlas { Seed = Seed, IsRunCopy = true };
            foreach (var (k, v) in Fog) c.Fog[k] = (byte[])v.Clone();
            foreach (var p in Villages) c.Villages.Add(new Place { Cell = p.Cell, Position = p.Position, Name = p.Name });
            foreach (var p in Forges)   c.Forges.Add(new Place { Cell = p.Cell, Position = p.Position, Name = p.Name });
            return c;
        }

        /// <summary>Runde geschafft: Arbeitskopie wird zum dauerhaften Stand der Welt und gespeichert.</summary>
        public static void CommitRun(WorldAtlas run)
        {
            if (run == null || !run.IsRunCopy) return;
            var saved = run.RunCopy();
            saved.IsRunCopy = false;
            _current = saved;
            saved.Save();
        }

        /// <summary>Entdeckte Orte für den Spielstand einer laufenden Runde.</summary>
        public Godot.Collections.Dictionary CapturePlaces() => new()
        {
            ["villages"] = PlacesToArray(Villages),
            ["forges"]   = PlacesToArray(Forges),
        };

        public void RestorePlaces(Godot.Collections.Dictionary d)
        {
            if (d == null || d.Count == 0) return;
            Villages.Clear(); Forges.Clear();
            ReadPlaces(SessionSave.Arr(d, "villages"), Villages);
            ReadPlaces(SessionSave.Arr(d, "forges"), Forges);
        }

        /// <summary>Atlas eines Seeds (wird beim ersten Zugriff geladen und dann behalten).</summary>
        public static WorldAtlas For(int seed)
        {
            if (_current == null || _current.Seed != seed)
                _current = Load(seed);
            return _current;
        }

        /// <summary>Atlas der laufenden Runde (Arbeitskopie), außerhalb einer Runde der gespeicherte.</summary>
        public static WorldAtlas ForRun(Node any) => GameWorld.Instance?.Atlas ?? Current(any);

        /// <summary>Atlas der aktuellen Welt laut SaveSystem.</summary>
        public static WorldAtlas Current(Node any)
        {
            int seed = any.GetNodeOrNull<SaveSystem>("/root/SaveSystem")?.WorldSeed ?? 0;
            return For(seed);
        }

        private static string PathFor(int seed) => $"user://world_{(uint)seed}.dat";

        public Place FindVillage(Vector2I cell) => Villages.Find(p => p.Cell == cell);
        public Place FindForge(Vector2I cell)   => Forges.Find(p => p.Cell == cell);

        public IEnumerable<string> AllNames()
        {
            foreach (var p in Villages) yield return p.Name;
            foreach (var p in Forges)   yield return p.Name;
        }

        public Place AddVillage(Vector2I cell, Vector2 pos, string name)
        {
            var p = FindVillage(cell);
            if (p != null) return p;
            p = new Place { Cell = cell, Position = pos, Name = name };
            Villages.Add(p);
            if (!IsRunCopy) Save();
            return p;
        }

        public Place AddForge(Vector2I cell, Vector2 pos, string name)
        {
            var p = FindForge(cell);
            if (p != null) return p;
            p = new Place { Cell = cell, Position = pos, Name = name };
            Forges.Add(p);
            if (!IsRunCopy) Save();
            return p;
        }

        // ─── Datei ────────────────────────────────────────────────────────

        public void Save()
        {
            if (IsRunCopy) return;
            var fog = new Godot.Collections.Dictionary();
            foreach (var (key, data) in Fog)
                fog[$"{key.X},{key.Y}"] = data;

            var root = new Godot.Collections.Dictionary
            {
                ["version"]  = Version,
                ["seed"]     = Seed,
                ["fog"]      = fog,
                ["villages"] = PlacesToArray(Villages),
                ["forges"]   = PlacesToArray(Forges),
            };

            using var file = FileAccess.OpenCompressed(PathFor(Seed), FileAccess.ModeFlags.Write, FileAccess.CompressionMode.Zstd);
            if (file == null)
            {
                GD.PushWarning($"[WorldAtlas] Konnte {PathFor(Seed)} nicht schreiben: {FileAccess.GetOpenError()}");
                return;
            }
            file.StoreVar(root);
        }

        private static WorldAtlas Load(int seed)
        {
            var atlas = new WorldAtlas { Seed = seed };
            string path = PathFor(seed);
            if (!FileAccess.FileExists(path)) return atlas;

            using var file = FileAccess.OpenCompressed(path, FileAccess.ModeFlags.Read, FileAccess.CompressionMode.Zstd);
            if (file == null) return atlas;
            var v = file.GetVar();
            if (v.VariantType != Variant.Type.Dictionary) return atlas;
            var root = v.AsGodotDictionary();

            foreach (var (k, data) in SessionSave.Dict(root, "fog"))
            {
                var parts = k.AsString().Split(',');
                if (parts.Length != 2 || !int.TryParse(parts[0], out int x) || !int.TryParse(parts[1], out int y)) continue;
                byte[] bytes = data.AsByteArray();
                if (bytes.Length == FogOfWar.ChunkTiles * FogOfWar.ChunkTiles)
                    atlas.Fog[new Vector2I(x, y)] = bytes;
            }
            ReadPlaces(SessionSave.Arr(root, "villages"), atlas.Villages);
            ReadPlaces(SessionSave.Arr(root, "forges"), atlas.Forges);
            return atlas;
        }

        private static Godot.Collections.Array PlacesToArray(List<Place> places)
        {
            var arr = new Godot.Collections.Array();
            foreach (var p in places)
                arr.Add(new Godot.Collections.Dictionary
                {
                    ["cx"] = p.Cell.X, ["cy"] = p.Cell.Y,
                    ["x"]  = p.Position.X, ["y"] = p.Position.Y,
                    ["name"] = p.Name,
                });
            return arr;
        }

        private static void ReadPlaces(Godot.Collections.Array arr, List<Place> into)
        {
            foreach (var v in arr)
            {
                if (v.VariantType != Variant.Type.Dictionary) continue;
                var d = v.AsGodotDictionary();
                into.Add(new Place
                {
                    Cell     = new Vector2I(SessionSave.Int(d, "cx"), SessionSave.Int(d, "cy")),
                    Position = new Vector2(SessionSave.Float(d, "x"), SessionSave.Float(d, "y")),
                    Name     = SessionSave.Str(d, "name"),
                });
            }
        }
    }

    /// <summary>
    /// Namensgeneratoren für entdeckte Orte. Gewürfelt wird beim Entdecken (echter Zufall),
    /// danach steht der Name im WorldAtlas fest. Doppelte Namen in einer Welt werden vermieden.
    /// </summary>
    public static class PlaceNames
    {
        // ─── Dörfer: Vorsilbe + Endung („Erlenfurt", „Rabenmoor") ─────────

        private static readonly string[] VillageStart =
        {
            "Eichen", "Linden", "Birken", "Erlen", "Weiden", "Hasel", "Tannen", "Ahorn", "Eschen", "Holunder",
            "Fuchs", "Raben", "Falken", "Hirsch", "Wolfs", "Bären", "Kranich", "Otter", "Dachs", "Lerchen",
            "Mühl", "Stein", "Sonnen", "Mond", "Grau", "Gold", "Silber", "Kessel", "Hage", "Dorn",
            "Moos", "Heide", "Nebel", "Schilf", "Brom", "Kupfer", "Roggen", "Hafer", "Wachol", "Quendel",
        };

        private static readonly string[] VillageEnd =
        {
            "rast", "bach", "weide", "dorf", "hain", "furt", "brunn", "feld", "au", "moor",
            "stieg", "hang", "tal", "heim", "wald", "born", "hof", "grund", "ried", "kamp",
            "quell", "wiesen", "winkel", "eck", "rode", "stätt", "mühle", "senke",
        };

        private static readonly string[] VillagePrefix = { "Alt", "Ober", "Nieder", "Klein", "Groß" };

        public static string Village(IEnumerable<string> taken)
        {
            var used = new HashSet<string>(taken);
            var rng  = new RandomNumberGenerator();
            rng.Randomize();
            for (int tries = 0; tries < 60; tries++)
            {
                string start = VillageStart[rng.RandiRange(0, VillageStart.Length - 1)];
                string end   = VillageEnd[rng.RandiRange(0, VillageEnd.Length - 1)];
                // Doppelbuchstaben an der Fuge vermeiden („Moosstieg" ist ok, „Heideeck" nicht)
                if (char.ToLowerInvariant(start[^1]) == end[0] && "aeiou".Contains(end[0])) continue;
                string name = start + end;
                if (rng.Randf() < 0.12f) name = VillagePrefix[rng.RandiRange(0, VillagePrefix.Length - 1)] + "-" + name;
                if (!used.Contains(name)) return name;
            }
            return "Dorf " + rng.RandiRange(2, 999);
        }

        // ─── Legendäre Schmieden ──────────────────────────────────────────

        private enum G { F, M, N }

        private static readonly (string Word, G Gender)[] ForgeNouns =
        {
            ("Esse", G.F), ("Schmiede", G.F), ("Glutkammer", G.F), ("Feuergrube", G.F), ("Hammerhalle", G.F),
            ("Amboss", G.M), ("Hammerschrein", G.M), ("Glutthron", G.M), ("Schmelzofen", G.M),
            ("Feuerherz", G.N), ("Glutgrab", G.N), ("Sternenfeuer", G.N),
        };

        private static readonly string[] ForgeOf =
        {
            "der Gefallenen Sterne", "des Letzten Königs", "der Ewigen Glut", "des Sterbenden Drachen",
            "der Vergessenen Götter", "des Zerbrochenen Mondes", "der Tausend Hämmer", "des Aschenen Eides",
            "der Schweigenden Titanen", "des Ersten Feuers", "der Verlorenen Klingen", "des Blutroten Himmels",
            "der Sieben Schwüre", "des Ewigen Sturms", "der Namenlosen Helden", "des Gebrochenen Schwurs",
            "der Letzten Dämmerung", "des Weinenden Berges",
        };

        private static readonly string[] ForgeAdjective =
        {
            "Brennende", "Schweigende", "Blutende", "Ewige", "Gebrochene", "Uralte", "Verfluchte",
            "Erwachte", "Flüsternde", "Rastlose", "Verborgene", "Glühende",
        };

        private static string Article(G g) => g switch { G.F => "Die", G.M => "Der", _ => "Das" };

        public static string Forge(IEnumerable<string> taken)
        {
            var used = new HashSet<string>(taken);
            var rng  = new RandomNumberGenerator();
            rng.Randomize();
            for (int tries = 0; tries < 60; tries++)
            {
                var (noun, g) = ForgeNouns[rng.RandiRange(0, ForgeNouns.Length - 1)];
                string name = rng.Randf() < 0.6f
                    ? $"{Article(g)} {noun} {ForgeOf[rng.RandiRange(0, ForgeOf.Length - 1)]}"         // „Die Esse der Ewigen Glut"
                    : $"{Article(g)} {ForgeAdjective[rng.RandiRange(0, ForgeAdjective.Length - 1)]} {noun}"; // „Der Schweigende Amboss"
                if (!used.Contains(name)) return name;
            }
            return "Die Namenlose Esse";
        }
    }
}
