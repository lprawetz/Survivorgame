using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Core
{
    /// <summary>
    /// Belegbare Aktionen: im Spiel und in Menüs (Bestätigen, Zurück, Umschalten, Info). Menütasten
    /// dürfen dieselbe Taste wie eine Spielaktion haben (z. B. Leertaste = Aktiv-Taste und Bestätigen).
    /// Fest bleiben die Richtungen in Menüs (Steuerkreuz/Stick, WASD, Pfeile) und Esc als „Zurück“.
    /// </summary>
    public enum GameBind { Up, Down, Left, Right, Active, Dodge, LootAll, Inventory, Special, MenuConfirm, MenuBack, MenuToggle, MenuInfo }

    /// <summary>Belegungsschema: erster Tastatur-Spieler (WASD), zweiter (Pfeile), alle Gamepads.</summary>
    public enum BindScheme { Wasd, Arrows, Pad }

    /// <summary>Eine Taste: Tastatur (Key + Seite, z. B. linke Strg) oder Gamepad-Knopf (Pad ≥ 0; 100/101 = LT/RT).</summary>
    public readonly struct Binding
    {
        public const int PadNone = -1, TriggerLeft = 100, TriggerRight = 101;

        public Key         Key { get; }
        public KeyLocation Loc { get; }
        public int         Pad { get; }

        private Binding(Key key, KeyLocation loc, int pad) { Key = key; Loc = loc; Pad = pad; }
        public static Binding K(Key key, KeyLocation loc = KeyLocation.Unspecified) => new(key, loc, PadNone);
        public static Binding P(JoyButton b) => new(Key.None, KeyLocation.Unspecified, (int)b);
        public static Binding P(int pad)     => new(Key.None, KeyLocation.Unspecified, pad);
        public static readonly Binding None  = new(Key.None, KeyLocation.Unspecified, PadNone);

        public bool IsKey  => Key != Key.None;
        public bool IsPad  => Pad >= 0;
        public bool IsNone => !IsKey && !IsPad;

        public bool SameAs(Binding o) => IsKey ? o.IsKey && Key == o.Key && (Loc == o.Loc || Loc == KeyLocation.Unspecified || o.Loc == KeyLocation.Unspecified)
                                               : IsPad && o.Pad == Pad;

        public string Serialize() => IsKey ? $"k:{(long)Key}:{(int)Loc}" : IsPad ? $"p:{Pad}" : "-";

        public static Binding Parse(string s)
        {
            if (string.IsNullOrEmpty(s) || s == "-") return None;
            var parts = s.Split(':');
            if (parts[0] == "k" && parts.Length == 3 && long.TryParse(parts[1], out long k) && int.TryParse(parts[2], out int l))
                return K((Key)k, (KeyLocation)l);
            if (parts[0] == "p" && parts.Length == 2 && int.TryParse(parts[1], out int p)) return P(p);
            return None;
        }
    }

    /// <summary>
    /// Tastenbelegung (Einstellungen → Steuerung), gespeichert in settings.cfg [bindings].
    /// PlayerInputManager fragt hierüber Bewegung (Tastatur), Aktiv-Taste, Ausweichen,
    /// „Alles aufheben“, Inventar und die Spezial-Taste (z. B. Morvaines Seelensturm) ab.
    /// </summary>
    public static class InputBindings
    {
        private const string Path    = "user://settings.cfg";
        private const string Section = "bindings";

        public static readonly GameBind[] KeyboardBinds = { GameBind.Up, GameBind.Down, GameBind.Left, GameBind.Right, GameBind.Active, GameBind.Dodge, GameBind.LootAll, GameBind.Inventory, GameBind.Special,
                                                            GameBind.MenuConfirm, GameBind.MenuBack, GameBind.MenuToggle, GameBind.MenuInfo };
        public static readonly GameBind[] PadBinds      = { GameBind.Active, GameBind.Dodge, GameBind.LootAll, GameBind.Inventory, GameBind.Special,
                                                            GameBind.MenuConfirm, GameBind.MenuBack, GameBind.MenuToggle, GameBind.MenuInfo };

        public static GameBind[] BindsOf(BindScheme s) => s == BindScheme.Pad ? PadBinds : KeyboardBinds;

        /// <summary>Menütaste (eigene Gruppe: Überschneidungen mit Spielaktionen sind erlaubt).</summary>
        public static bool IsMenuBind(GameBind b) => b >= GameBind.MenuConfirm;

        public static string BindName(GameBind b) => b switch
        {
            GameBind.Up        => "Hoch",
            GameBind.Down      => "Runter",
            GameBind.Left      => "Links",
            GameBind.Right     => "Rechts",
            GameBind.Active    => "Aktiv-Fähigkeit / Interagieren",
            GameBind.Dodge     => "Ausweichen",
            GameBind.LootAll   => "Alles aufheben",
            GameBind.Inventory => "Inventar",
            GameBind.Special   => "Spezial (Seelensturm, Steinsplitter)",
            GameBind.MenuConfirm => "Bestätigen",
            GameBind.MenuBack    => "Zurück / Schließen",
            GameBind.MenuToggle  => "Umschalten (z. B. Vergleich)",
            GameBind.MenuInfo    => "Info / Details",
            _                  => b.ToString(),
        };

        public static string SchemeName(BindScheme s) => s switch
        {
            BindScheme.Wasd   => "Tastatur 1 (WASD)",
            BindScheme.Arrows => "Tastatur 2 (Pfeile)",
            _                 => "Gamepad",
        };

        public static Binding Default(BindScheme s, GameBind b) => s switch
        {
            BindScheme.Wasd => b switch
            {
                GameBind.Up => Binding.K(Key.W), GameBind.Down => Binding.K(Key.S),
                GameBind.Left => Binding.K(Key.A), GameBind.Right => Binding.K(Key.D),
                GameBind.Active    => Binding.K(Key.Space),
                GameBind.Dodge     => Binding.K(Key.Ctrl, KeyLocation.Left),
                GameBind.LootAll   => Binding.K(Key.F),
                GameBind.Inventory => Binding.K(Key.I),
                GameBind.Special   => Binding.K(Key.E),
                GameBind.MenuConfirm => Binding.K(Key.Space),
                GameBind.MenuBack    => Binding.K(Key.Escape),
                GameBind.MenuToggle  => Binding.K(Key.Tab),
                GameBind.MenuInfo    => Binding.K(Key.F),
                _ => Binding.None,
            },
            BindScheme.Arrows => b switch
            {
                GameBind.Up => Binding.K(Key.Up), GameBind.Down => Binding.K(Key.Down),
                GameBind.Left => Binding.K(Key.Left), GameBind.Right => Binding.K(Key.Right),
                GameBind.Active    => Binding.K(Key.Enter),
                GameBind.Dodge     => Binding.K(Key.Ctrl, KeyLocation.Right),
                GameBind.LootAll   => Binding.K(Key.Kp0),
                GameBind.Inventory => Binding.K(Key.Kp1),
                GameBind.Special   => Binding.K(Key.Shift, KeyLocation.Right),
                GameBind.MenuConfirm => Binding.K(Key.Enter),
                GameBind.MenuBack    => Binding.K(Key.Backspace),
                GameBind.MenuToggle  => Binding.K(Key.Kp2),
                GameBind.MenuInfo    => Binding.K(Key.Kp3),
                _ => Binding.None,
            },
            _ => b switch
            {
                GameBind.Active    => Binding.P(JoyButton.A),
                GameBind.Dodge     => Binding.P(JoyButton.B),
                GameBind.LootAll   => Binding.P(JoyButton.X),
                GameBind.Inventory => Binding.P(JoyButton.DpadUp),
                GameBind.Special   => Binding.P(JoyButton.RightShoulder),
                GameBind.MenuConfirm => Binding.P(JoyButton.A),
                GameBind.MenuBack    => Binding.P(JoyButton.B),
                GameBind.MenuToggle  => Binding.P(JoyButton.Y),
                GameBind.MenuInfo    => Binding.P(JoyButton.X),
                _ => Binding.None,
            },
        };

        private static readonly Dictionary<(BindScheme, GameBind), Binding> Map = new();
        private static bool _loaded;

        public static Binding Get(BindScheme s, GameBind b)
        {
            EnsureLoaded();
            return Map.TryGetValue((s, b), out var v) ? v : Default(s, b);
        }

        /// <summary>
        /// Neu belegen. Liegt die Taste im selben Schema schon auf einer anderen Aktion derselben Gruppe
        /// (Spiel bzw. Menü), tauschen beide. Spiel- und Menütasten dürfen sich überschneiden.
        /// </summary>
        public static void Set(BindScheme s, GameBind b, Binding value)
        {
            EnsureLoaded();
            var old = Get(s, b);
            foreach (var other in BindsOf(s))
                if (other != b && IsMenuBind(other) == IsMenuBind(b) && Get(s, other).SameAs(value)) Map[(s, other)] = old;
            Map[(s, b)] = value;
            Save();
            Changed?.Invoke();
        }

        /// <summary>Belegung geändert (z. B. damit Godots ui_accept/ui_cancel nachgezogen werden).</summary>
        public static event System.Action Changed;

        /// <summary>Passt das Tasten-Event zu dieser Menütaste in einem der beiden Tastatur-Schemata?</summary>
        public static bool KeyMatches(InputEventKey k, GameBind b)
        {
            Key code = k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;
            foreach (var s in new[] { BindScheme.Wasd, BindScheme.Arrows })
            {
                var v = Get(s, b);
                if (v.IsKey && v.Key == code && (v.Loc == KeyLocation.Unspecified || v.Loc == k.Location)) return true;
            }
            return false;
        }

        /// <summary>Passt der Gamepad-Knopf zu dieser Menütaste?</summary>
        public static bool PadMatches(JoyButton button, GameBind b) => Get(BindScheme.Pad, b).Pad == (int)button;

        public static void ResetScheme(BindScheme s)
        {
            EnsureLoaded();
            foreach (var b in BindsOf(s)) Map.Remove((s, b));
            Save();
            Changed?.Invoke();
        }

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            var cfg = new ConfigFile();
            if (cfg.Load(Path) != Error.Ok) return;
            foreach (BindScheme s in System.Enum.GetValues(typeof(BindScheme)))
                foreach (var b in BindsOf(s))
                {
                    string key = $"{s}_{b}";
                    if (cfg.HasSectionKey(Section, key))
                    {
                        var v = Binding.Parse((string)cfg.GetValue(Section, key));
                        if (!v.IsNone) Map[(s, b)] = v;
                    }
                }
        }

        private static void Save()
        {
            var cfg = new ConfigFile();
            cfg.Load(Path); // andere Abschnitte erhalten
            if (cfg.HasSection(Section)) cfg.EraseSection(Section);
            foreach (var ((s, b), v) in Map) cfg.SetValue(Section, $"{s}_{b}", v.Serialize());
            cfg.Save(Path);
        }

        // ─── Abfragen ────────────────────────────────────────────────────

        /// <summary>Gedrückte Tasten mit Seite (linke/rechte Strg, Umschalt, Alt) – füttert PlayerInputManager.</summary>
        internal static readonly HashSet<(Key, KeyLocation)> SidesDown = new();

        public static bool KeyDown(Binding b)
        {
            if (!b.IsKey || !Input.IsPhysicalKeyPressed(b.Key)) return false;
            return b.Loc == KeyLocation.Unspecified || SidesDown.Contains((b.Key, b.Loc));
        }

        public static bool PadDown(int device, Binding b)
        {
            if (device < 0 || !b.IsPad) return false;
            return b.Pad switch
            {
                Binding.TriggerLeft  => Input.GetJoyAxis(device, JoyAxis.TriggerLeft)  > 0.5f,
                Binding.TriggerRight => Input.GetJoyAxis(device, JoyAxis.TriggerRight) > 0.5f,
                _                    => Input.IsJoyButtonPressed(device, (JoyButton)b.Pad),
            };
        }

        /// <summary>Gehört die Taste dieses Events zu einer Belegung des Schemas?</summary>
        public static bool Matches(BindScheme s, InputEventKey k)
        {
            Key code = k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;
            foreach (var b in BindsOf(s))
            {
                var v = Get(s, b);
                if (v.IsKey && v.Key == code && (v.Loc == KeyLocation.Unspecified || v.Loc == k.Location)) return true;
            }
            return false;
        }

        // ─── Namen für Hinweise und die Einstellungen ────────────────────

        public static string Label(Binding b)
        {
            if (b.IsPad) return PadName(b.Pad);
            if (!b.IsKey) return "–";
            string side = b.Loc switch { KeyLocation.Left => " links", KeyLocation.Right => " rechts", _ => "" };
            string name = b.Key switch
            {
                Key.Space => "Leertaste", Key.Enter => "Enter", Key.KpEnter => "Num Enter",
                Key.Ctrl => "Strg", Key.Shift => "Umschalt", Key.Alt => "Alt", Key.Escape => "Esc",
                Key.Backspace => "Rücktaste", Key.Tab => "Tab",
                Key.Up => "↑", Key.Down => "↓", Key.Left => "←", Key.Right => "→",
                >= Key.Kp0 and <= Key.Kp9 => $"Num {(int)(b.Key - Key.Kp0)}",
                Key.KpAdd => "Num +", Key.KpSubtract => "Num −", Key.KpMultiply => "Num ×", Key.KpDivide => "Num ÷", Key.KpPeriod => "Num ,",
                _ => OS.GetKeycodeString(b.Key),
            };
            return name + side;
        }

        public static string PadName(int pad) => pad switch
        {
            Binding.TriggerLeft  => "LT",
            Binding.TriggerRight => "RT",
            (int)JoyButton.A => "A", (int)JoyButton.B => "B", (int)JoyButton.X => "X", (int)JoyButton.Y => "Y",
            (int)JoyButton.LeftShoulder => "LB", (int)JoyButton.RightShoulder => "RB",
            (int)JoyButton.LeftStick => "Linker Stick", (int)JoyButton.RightStick => "Rechter Stick",
            (int)JoyButton.Back => "Back", (int)JoyButton.Start => "Start", (int)JoyButton.Guide => "Home",
            (int)JoyButton.DpadUp => "Steuerkreuz ↑", (int)JoyButton.DpadDown => "Steuerkreuz ↓",
            (int)JoyButton.DpadLeft => "Steuerkreuz ←", (int)JoyButton.DpadRight => "Steuerkreuz →",
            _ => $"Knopf {pad}",
        };
    }
}
