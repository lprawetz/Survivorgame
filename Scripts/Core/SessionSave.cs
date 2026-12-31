using Godot;
using GDict  = Godot.Collections.Dictionary;
using GArray = Godot.Collections.Array;

namespace SurvivorGame.Core
{
    /// <summary>
    /// Spielstand einer laufenden Runde (user://session.json) – getrennt vom dauerhaften
    /// Fortschritt im SaveSystem.
    ///
    /// Gespeichert werden: Weltseed, Spielzeit, gemeinsame XP/Level, Gold je Spieler, je Spieler
    /// Charakter/Variante/Position/LP/Attribute/Fähigkeiten/Ausrüstung, Schwierigkeit und
    /// Boss-Timer, Grab der Helden, aufgedeckte Minikarte, offene Level-Up-Auswahlen und die
    /// Händler (Ort und Angebote). Nicht gespeichert: Gegner, Geschosse – sie entstehen nach dem Laden neu.
    ///
    /// Ablauf: Pausenmenü „Speichern &amp; beenden" (oder Fenster schließen) → Save();
    /// Hauptmenü „Fortsetzen" → Load() → Charakterauswahl im Fortsetzen-Modus (Geräte neu
    /// zuordnen) → GameWorld wendet den Stand an. Game Over, Sieg oder ein neues Spiel
    /// verwerfen den Stand (Delete).
    /// </summary>
    public static class SessionSave
    {
        private const string SavePath = "user://session.json";
        public  const int    Version  = 1;

        public static bool Exists => FileAccess.FileExists(SavePath);

        /// <summary>Spielstand aus der laufenden Runde erzeugen und schreiben.</summary>
        public static bool Save(GameWorld world)
        {
            if (world == null || !GodotObject.IsInstanceValid(world)) return false;
            var data = world.CaptureSession();
            if (data == null) return false;
            data["version"] = Version;
            data["savedAt"] = Time.GetDatetimeStringFromSystem(false, true);

            using var file = FileAccess.Open(SavePath, FileAccess.ModeFlags.Write);
            if (file == null)
            {
                GD.PushError($"[SessionSave] Konnte {SavePath} nicht schreiben: {FileAccess.GetOpenError()}");
                return false;
            }
            file.StoreString(Json.Stringify(data, "\t"));
            GD.Print("[SessionSave] Spielstand gespeichert.");
            return true;
        }

        /// <summary>Gespeicherten Stand lesen; null, wenn keiner da oder unlesbar.</summary>
        public static GDict Load()
        {
            if (!Exists) return null;
            using var file = FileAccess.Open(SavePath, FileAccess.ModeFlags.Read);
            if (file == null) return null;
            var parsed = Json.ParseString(SaveSystem.MigrateLegacyIds(file.GetAsText()));
            if (parsed.VariantType != Variant.Type.Dictionary) return null;
            var data = parsed.AsGodotDictionary();
            if (Int(data, "version") != Version) return null;
            return data;
        }

        /// <summary>Gehört die gespeicherte Runde zu dieser Welt?</summary>
        public static bool IsIn(int seed) => Load() is { } data && Int(Dict(data, "world"), "seed") == seed;

        public static void Delete()
        {
            if (Exists) DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(SavePath));
        }

        /// <summary>Kurzbeschreibung fürs Hauptmenü, z. B. „Level 7 · 12:34 · Esmeralda, Rusk".</summary>
        public static string Describe(GDict data)
        {
            if (data == null) return "";
            var names = new System.Collections.Generic.List<string>();
            foreach (var p in Arr(data, "players"))
            {
                var pd = p.AsGodotDictionary();
                string id = Str(pd, "character");
                names.Add(Characters.CharacterDatabase.All.TryGetValue(id, out var c)
                    ? c.GetVariantName(Int(pd, "variant")) : id);
            }
            int seconds = Mathf.FloorToInt(Float(Dict(data, "world"), "elapsed"));
            int level   = Int(Dict(data, "experience"), "level", 1);
            return $"Level {level} · {seconds / 60}:{seconds % 60:00} · {string.Join(", ", names)}";
        }

        // ─── Lese-Helfer (JSON liefert Zahlen als double) ────────────────

        public static GDict  Dict(GDict d, string key) =>
            d != null && d.TryGetValue(key, out var v) && v.VariantType == Variant.Type.Dictionary ? v.AsGodotDictionary() : new GDict();
        public static GArray Arr(GDict d, string key) =>
            d != null && d.TryGetValue(key, out var v) && v.VariantType == Variant.Type.Array ? v.AsGodotArray() : new GArray();
        public static int    Int(GDict d, string key, int fallback = 0) =>
            d != null && d.TryGetValue(key, out var v) && v.VariantType is Variant.Type.Int or Variant.Type.Float ? (int)v.AsDouble() : fallback;
        public static float  Float(GDict d, string key, float fallback = 0f) =>
            d != null && d.TryGetValue(key, out var v) && v.VariantType is Variant.Type.Int or Variant.Type.Float ? (float)v.AsDouble() : fallback;
        public static bool   Bool(GDict d, string key, bool fallback = false) =>
            d != null && d.TryGetValue(key, out var v) && v.VariantType == Variant.Type.Bool ? v.AsBool() : fallback;
        public static string Str(GDict d, string key, string fallback = "") =>
            d != null && d.TryGetValue(key, out var v) && v.VariantType == Variant.Type.String ? v.AsString() : fallback;
    }
}
