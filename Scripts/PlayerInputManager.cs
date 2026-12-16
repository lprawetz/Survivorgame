using System.Collections.Generic;
using Godot;

namespace SurvivorGame
{
    /// <summary>
    /// Autoload-Singleton: Verwaltet die Eingabegeräte für 1–4 Spieler.
    ///
    /// Jedes Gerät ist ein eigener Eingabekanal und gehört höchstens einem Spieler:
    ///   Tastatur WASD    – WASD bewegen, Leertaste = Aktiv/Bestätigen, Esc = Zurück (+ Maus)
    ///   Tastatur Pfeile  – Pfeiltasten bewegen, Enter = Aktiv/Bestätigen, Rücktaste = Zurück
    ///   Gamepad (je)     – Stick/D-Pad bewegen, A = Aktiv/Bestätigen, B = Zurück
    ///
    /// Beitreten passiert in der Charakterauswahl: Bestätigen-Taste eines noch freien Geräts
    /// (JoinFromEvent). Die Slots sind immer lückenlos (P1, P2, …); meldet sich jemand ab,
    /// rücken die folgenden auf.
    ///
    /// Sonderfall „Shared": Wird das Spiel ohne Charakterauswahl gestartet (z. B. GameWorld
    /// direkt im Editor), steuert P1 mit Tastatur und allen Gamepads – wie früher im Solo.
    ///
    /// Wird ein Gamepad getrennt, bleibt sein Slot reserviert; beim Wiederverbinden erhält
    /// es denselben Slot zurück (PadConnectionChanged meldet beides).
    /// </summary>
    public partial class PlayerInputManager : Node
    {
        public static PlayerInputManager Instance { get; private set; }

        public const int MaxPlayers = 4;

        public enum DeviceKind { None, KeyboardWasd, KeyboardArrows, Gamepad, Shared }

        /// <summary>Menü-Eingabe eines Geräts (Charakterauswahl).</summary>
        public enum MenuAction { None, Up, Down, Left, Right, Confirm, Cancel }

        private readonly DeviceKind[] _slotKind  = new DeviceKind[MaxPlayers];
        private readonly int[]        _slotJoyId = { -1, -1, -1, -1 };

        // Getrennte Gamepads: Slot wartet auf Wiederverbindung
        private readonly bool[] _slotWaitingForPad = new bool[MaxPlayers];

        // Zustand aller belegbaren Aktionen je Slot (aktuelles / voriges Bild) – siehe Core.InputBindings
        private readonly bool[,] _bindCur  = new bool[MaxPlayers, BindCount];
        private readonly bool[,] _bindPrev = new bool[MaxPlayers, BindCount];

        // Stick-Stellung je Gamepad/Achse für Menü-Schritte (nur beim Überschreiten der Schwelle)
        private readonly Dictionary<(int, JoyAxis), int> _stickStep = new();

        [Signal] public delegate void PlayersChangedEventHandler(int activeCount);
        /// <summary>Gamepad eines Spielers getrennt (connected = false) bzw. wieder da.</summary>
        [Signal] public delegate void PadConnectionChangedEventHandler(int playerIndex, bool connected);

        public int ActivePlayerCount
        {
            get
            {
                int count = 0;
                foreach (var kind in _slotKind)
                    if (kind != DeviceKind.None) count++;
                return count;
            }
        }

        public override void _Ready()
        {
            if (Instance != null) { QueueFree(); return; }
            Instance    = this;
            ProcessMode = ProcessModeEnum.Always; // Auch im Pausenmenü korrekt aktualisieren

            _slotKind[0] = DeviceKind.Shared; // bis zur Charakterauswahl: Solo mit allem
            Input.JoyConnectionChanged += OnJoyConnectionChanged;
            SetupUiActions();
            LoadMasterControl();
        }

        /// <summary>
        /// Godot belegt die ui_*-Aktionen nur mit Pfeilen/Enter/Esc. Ergänzt: Gamepad A/B,
        /// WASD zum Navigieren (Tastatur-Spieler 1) und Rücktaste als „Zurück" (Spieler mit
        /// den Pfeiltasten). Welcher Spieler ein Menü bedienen darf, regelt IsEventFromPlayer.
        /// </summary>
        private static void SetupUiActions()
        {
            AddEvent("ui_up",     new InputEventKey { PhysicalKeycode = Key.W });
            AddEvent("ui_left",   new InputEventKey { PhysicalKeycode = Key.A });
            AddEvent("ui_down",   new InputEventKey { PhysicalKeycode = Key.S });
            AddEvent("ui_right",  new InputEventKey { PhysicalKeycode = Key.D });
            ApplyMenuBindings();
            Core.InputBindings.Changed += ApplyMenuBindings;
        }

        // Von uns ergänzte Events für Bestätigen/Zurück – bei einer neuen Belegung wieder entfernt
        private static readonly List<(string Action, InputEvent Event)> _boundUiEvents = new();

        /// <summary>Godots ui_accept/ui_cancel (Fokus-Menüs) folgen der Belegung von Bestätigen und Zurück.</summary>
        private static void ApplyMenuBindings()
        {
            foreach (var (action, ev) in _boundUiEvents)
                if (InputMap.HasAction(action) && InputMap.ActionHasEvent(action, ev)) InputMap.ActionEraseEvent(action, ev);
            _boundUiEvents.Clear();

            foreach (var (action, bind) in new[] { ("ui_accept", Core.GameBind.MenuConfirm), ("ui_cancel", Core.GameBind.MenuBack) })
                foreach (Core.BindScheme s in System.Enum.GetValues(typeof(Core.BindScheme)))
                {
                    var b = Core.InputBindings.Get(s, bind);
                    InputEvent ev = b.IsKey ? new InputEventKey { PhysicalKeycode = b.Key }
                                  : b.IsPad && b.Pad < Core.Binding.TriggerLeft ? new InputEventJoypadButton { Device = -1, ButtonIndex = (JoyButton)b.Pad }
                                  : null;
                    if (ev != null && AddEvent(action, ev)) _boundUiEvents.Add((action, ev));
                }
        }

        /// <returns>true, wenn das Event neu hinzugefügt wurde (nicht schon vorhanden).</returns>
        private static bool AddEvent(string action, InputEvent ev)
        {
            if (!InputMap.HasAction(action)) return false;
            foreach (var e in InputMap.ActionGetEvents(action))
            {
                if (e is InputEventJoypadButton jb && ev is InputEventJoypadButton nb && jb.ButtonIndex == nb.ButtonIndex) return false;
                if (e is InputEventKey k && ev is InputEventKey nk && k.PhysicalKeycode == nk.PhysicalKeycode && k.PhysicalKeycode != Key.None) return false;
            }
            InputMap.ActionAddEvent(action, ev);
            return true;
        }

        private static readonly int BindCount = System.Enum.GetValues(typeof(Core.GameBind)).Length;

        public override void _Process(double delta)
        {
            // Seiten-Tasten (linke/rechte Strg, Umschalt, Alt): Loslassen per Abfrage erkennen,
            // falls ein Menü das Loslassen-Event verschluckt hat
            if (Core.InputBindings.SidesDown.Count > 0)
                Core.InputBindings.SidesDown.RemoveWhere(s => !Input.IsPhysicalKeyPressed(s.Item1));
            ReleaseHeldMenuInput();
            ScrollFocusedMenu(delta);

            // Tastenzustand aller belegbaren Aktionen einmal pro Frame erfassen (Autoloads laufen vor der Szene)
            for (int i = 0; i < MaxPlayers; i++)
                for (int b = 0; b < BindCount; b++)
                {
                    _bindPrev[i, b] = _bindCur[i, b];
                    _bindCur[i, b]  = BindDown(i, (Core.GameBind)b);
                }
        }

        /// <summary>Ist die Aktion für diesen Slot gerade gedrückt (nach seiner Belegung)?</summary>
        private bool BindDown(int slot, Core.GameBind b)
        {
            switch (_slotKind[slot])
            {
                case DeviceKind.KeyboardWasd:   return Core.InputBindings.KeyDown(Core.InputBindings.Get(Core.BindScheme.Wasd, b));
                case DeviceKind.KeyboardArrows: return Core.InputBindings.KeyDown(Core.InputBindings.Get(Core.BindScheme.Arrows, b));
                case DeviceKind.Gamepad:        return Core.InputBindings.PadDown(_slotJoyId[slot], Core.InputBindings.Get(Core.BindScheme.Pad, b));
                case DeviceKind.Shared:
                    if (Core.InputBindings.KeyDown(Core.InputBindings.Get(Core.BindScheme.Wasd, b))) return true;
                    if (Core.InputBindings.KeyDown(Core.InputBindings.Get(Core.BindScheme.Arrows, b))) return true;
                    var pb = Core.InputBindings.Get(Core.BindScheme.Pad, b);
                    foreach (int pad in Input.GetConnectedJoypads())
                        if (!IsPadAssigned(pad) && Core.InputBindings.PadDown(pad, pb)) return true;
                    return false;
                default: return false;
            }
        }

        public override void _Input(InputEvent e)
        {
            // Tasten mit Seite getrennt erfassen (z. B. Ausweichen: linke Strg WASD, rechte Strg Pfeiltasten)
            if (e is InputEventKey k && k.Location != KeyLocation.Unspecified)
            {
                Key code = k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;
                if (k.Pressed) Core.InputBindings.SidesDown.Add((code, k.Location));
                else           Core.InputBindings.SidesDown.Remove((code, k.Location));
            }
        }

        // ─── Abfragen ────────────────────────────────────────────────────

        /// <summary>Spieler steckt in einem Menü oder hat es gerade erst verlassen (dieselbe Taste zählt nicht doppelt).</summary>
        private static bool InMenu(int playerIndex) =>
            Core.PauseController.IsInMenu(playerIndex) || Core.PauseController.JustLeftMenu(playerIndex);

        /// <summary>True genau in dem Frame, in dem die Aktion gedrückt wurde (nicht im Menü, nicht direkt nach dem Schließen).</summary>
        public bool IsBindJustPressed(int playerIndex, Core.GameBind b)
        {
            if (!IsSlotActive(playerIndex)) return false;
            if (InMenu(playerIndex)) return false;
            // Tastendruck, der gerade ein Menü geschlossen hat (z. B. Leertaste = ui_accept), zählt nicht
            if (Engine.GetProcessFrames() <= Core.PauseController.LastUnpauseFrame + 1) return false;
            return _bindCur[playerIndex, (int)b] && !_bindPrev[playerIndex, (int)b];
        }

        public bool IsLootAllJustPressed(int playerIndex)   => IsBindJustPressed(playerIndex, Core.GameBind.LootAll);
        public bool IsDodgeJustPressed(int playerIndex)     => IsBindJustPressed(playerIndex, Core.GameBind.Dodge);
        public bool IsInventoryJustPressed(int playerIndex) => IsBindJustPressed(playerIndex, Core.GameBind.Inventory);
        public bool IsSpecialJustPressed(int playerIndex)   => IsBindJustPressed(playerIndex, Core.GameBind.Special);
        public bool IsActiveAbilityJustPressed(int playerIndex) => IsBindJustPressed(playerIndex, Core.GameBind.Active);

        /// <summary>Tastenname einer Aktion für Hinweise, passend zum Gerät des Spielers.</summary>
        public string BindLabel(int playerIndex, Core.GameBind b)
        {
            string L(Core.BindScheme s) => Core.InputBindings.Label(Core.InputBindings.Get(s, b));
            return GetDeviceKind(playerIndex) switch
            {
                DeviceKind.Gamepad        => L(Core.BindScheme.Pad),
                DeviceKind.KeyboardWasd   => L(Core.BindScheme.Wasd),
                DeviceKind.KeyboardArrows => L(Core.BindScheme.Arrows),
                DeviceKind.Shared         => $"{L(Core.BindScheme.Wasd)} / {L(Core.BindScheme.Pad)}",
                _                         => L(Core.BindScheme.Pad),
            };
        }

        public string DodgeLabel(int playerIndex)     => BindLabel(playerIndex, Core.GameBind.Dodge);
        public string LootAllLabel(int playerIndex)   => BindLabel(playerIndex, Core.GameBind.LootAll);
        public string InventoryLabel(int playerIndex) => BindLabel(playerIndex, Core.GameBind.Inventory);
        public string SpecialLabel(int playerIndex)   => BindLabel(playerIndex, Core.GameBind.Special);
        public string ActiveLabel(int playerIndex)    => BindLabel(playerIndex, Core.GameBind.Active);

        /// <summary>Passt das Event zu dieser Menütaste (Belegung, Standard: siehe InputBindings.Default)?</summary>
        private static bool IsMenuBindEvent(InputEvent e, Core.GameBind b) => e switch
        {
            InputEventJoypadButton { Pressed: true } jb => Core.InputBindings.PadMatches(jb.ButtonIndex, b),
            InputEventKey { Pressed: true, Echo: false } k => Core.InputBindings.KeyMatches(k, b),
            _ => false,
        };

        /// <summary>
        /// Umschalt-Taste in Menüs (Standard: Y am Gamepad, Tab für WASD, Num 2 für die Pfeiltasten):
        /// z. B. Vergleich beim Händler, „Attribute direkt zeigen“ im Level-Up.
        /// </summary>
        public static bool IsToggleEvent(InputEvent e) => IsMenuBindEvent(e, Core.GameBind.MenuToggle);

        /// <summary>
        /// Info-Taste in Menüs (Standard: X am Gamepad, F für WASD, Num 3 für die Pfeiltasten):
        /// z. B. Details der gelernten Fähigkeiten im Level-Up ein-/ausblenden.
        /// </summary>
        public static bool IsInfoEvent(InputEvent e) => IsMenuBindEvent(e, Core.GameBind.MenuInfo);

        /// <summary>Tastenname der Info-Taste für Hinweise.</summary>
        public string InfoLabel(int playerIndex) => BindLabel(playerIndex, Core.GameBind.MenuInfo);

        /// <summary>Tastenname von „Bestätigen“ in Menüs.</summary>
        public string ConfirmLabel(int playerIndex) => BindLabel(playerIndex, Core.GameBind.MenuConfirm);

        /// <summary>Tastenname von „Zurück/Schließen“ in Menüs.</summary>
        public string CancelLabel(int playerIndex) => BindLabel(playerIndex, Core.GameBind.MenuBack);

        /// <summary>
        /// Reiter wechseln in Menüs: LB/RB am Gamepad, Q/E für WASD, Num 7/Num 9 für die Pfeiltasten.
        /// −1 = links, +1 = rechts, 0 = kein Reiterwechsel.
        /// </summary>
        public static int TabDirection(InputEvent e) => e switch
        {
            InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder }  => -1,
            InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.RightShoulder } => 1,
            InputEventKey { Pressed: true, Echo: false } k => (k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode) switch
            {
                Key.Q or Key.Kp7 => -1,
                Key.E or Key.Kp9 => 1,
                _ => 0,
            },
            _ => 0,
        };

        /// <summary>Tastennamen für „Reiter links / rechts“.</summary>
        public (string Left, string Right) TabLabels(int playerIndex) => GetDeviceKind(playerIndex) switch
        {
            DeviceKind.KeyboardWasd   => ("Q", "E"),
            DeviceKind.KeyboardArrows => ("Num 7", "Num 9"),
            DeviceKind.Shared         => ("Q / LB", "E / RB"),
            _                         => ("LB", "RB"),
        };

        /// <summary>Tastenname der Umschalt-Taste für Hinweise.</summary>
        public string ToggleLabel(int playerIndex) => BindLabel(playerIndex, Core.GameBind.MenuToggle);


        public bool IsSlotActive(int playerIndex) =>
            playerIndex >= 0 && playerIndex < MaxPlayers && _slotKind[playerIndex] != DeviceKind.None;

        public DeviceKind GetDeviceKind(int playerIndex) =>
            playerIndex >= 0 && playerIndex < MaxPlayers ? _slotKind[playerIndex] : DeviceKind.None;

        public bool IsWaitingForPad(int playerIndex) =>
            playerIndex >= 0 && playerIndex < MaxPlayers && _slotWaitingForPad[playerIndex];

        /// <summary>Kurzer Text fürs UI, z. B. „Gamepad 2" oder „Tastatur (WASD)".</summary>
        public string GetDeviceLabel(int playerIndex) => GetDeviceKind(playerIndex) switch
        {
            DeviceKind.KeyboardWasd   => "Tastatur (WASD)",
            DeviceKind.KeyboardArrows => "Tastatur (Pfeile)",
            DeviceKind.Gamepad        => _slotWaitingForPad[playerIndex] ? "Gamepad (getrennt)" : $"Gamepad {_slotJoyId[playerIndex] + 1}",
            DeviceKind.Shared         => "Tastatur / Gamepad",
            _                         => "",
        };

        /// <summary>Gibt die Bewegungsrichtung für einen Spieler zurück (Länge 0–1).</summary>
        public Vector2 GetMovement(int playerIndex)
        {
            if (!IsSlotActive(playerIndex)) return Vector2.Zero;
            if (Core.PauseController.IsInMenu(playerIndex)) return Vector2.Zero; // Stick steuert das Menü (die Figur folgt dann der Gruppe)

            return _slotKind[playerIndex] switch
            {
                DeviceKind.KeyboardWasd   => GetKeyboardMovement(Core.BindScheme.Wasd),
                DeviceKind.KeyboardArrows => GetKeyboardMovement(Core.BindScheme.Arrows),
                DeviceKind.Gamepad        => GetGamepadMovement(_slotJoyId[playerIndex]),
                DeviceKind.Shared         => GetSharedMovement(),
                _                         => Vector2.Zero
            };
        }

        /// <summary>
        /// Zielrichtung über den rechten Stick (normalisiert) oder Vector2.Zero, wenn nicht
        /// gezielt wird. Tastatur-Spieler zielen nicht – bei ihnen gilt die Laufrichtung.
        /// </summary>
        public Vector2 GetAim(int playerIndex)
        {
            if (Core.PauseController.IsInMenu(playerIndex)) return Vector2.Zero;
            switch (GetDeviceKind(playerIndex))
            {
                case DeviceKind.Gamepad:
                    return GetStickAim(_slotJoyId[playerIndex]);
                case DeviceKind.Shared:
                    foreach (int pad in Input.GetConnectedJoypads())
                    {
                        if (IsPadAssigned(pad)) continue;
                        var aim = GetStickAim(pad);
                        if (aim != Vector2.Zero) return aim;
                    }
                    return Vector2.Zero;
                default:
                    return Vector2.Zero;
            }
        }

        private static Vector2 GetStickAim(int deviceId)
        {
            if (deviceId < 0) return Vector2.Zero;
            var v = new Vector2(Input.GetJoyAxis(deviceId, JoyAxis.RightX), Input.GetJoyAxis(deviceId, JoyAxis.RightY));
            return v.Length() >= 0.35f ? v.Normalized() : Vector2.Zero; // Deadzone gegen Stick-Drift
        }


        // ─── Geräte-Zuordnung von Eingabe-Events ─────────────────────────

        /// <summary>
        /// Welcher Spieler hat dieses Event ausgelöst? -1 = Gerät gehört niemandem.
        /// Maus zählt zur Tastatur (WASD, sonst Pfeile).
        /// </summary>
        public int GetSlotForEvent(InputEvent e)
        {
            int slot = -1;
            switch (e)
            {
                case InputEventJoypadButton or InputEventJoypadMotion:
                    slot = FindSlot(DeviceKind.Gamepad, e.Device);
                    break;
                case InputEventKey key:
                    slot = FindSlot(IsArrowSetKey(key) ? DeviceKind.KeyboardArrows : DeviceKind.KeyboardWasd, -1);
                    break;
                case InputEventMouse:
                    slot = FindSlot(DeviceKind.KeyboardWasd, -1);
                    if (slot < 0) slot = FindSlot(DeviceKind.KeyboardArrows, -1);
                    break;
                default:
                    return -1;
            }
            return slot >= 0 ? slot : FindSlot(DeviceKind.Shared, -1);
        }

        // ─── Mastercontrol ────────────────────────────────────────────────

        private const string SettingsPath = "user://settings.cfg";
        private bool _masterControl;

        /// <summary>
        /// Mastercontrol: Tastatur und Maus dürfen zusätzlich alle spielergebundenen Menüs
        /// (Level-Up, Händler, Inventar) bedienen. Wird in settings.cfg gespeichert.
        /// </summary>
        public bool MasterControl
        {
            get => _masterControl;
            set
            {
                if (_masterControl == value) return;
                _masterControl = value;
                var cfg = new ConfigFile();
                cfg.Load(SettingsPath); // andere Abschnitte erhalten
                cfg.SetValue("input", "master_control", value);
                cfg.Save(SettingsPath);
            }
        }

        private void LoadMasterControl()
        {
            var cfg = new ConfigFile();
            if (cfg.Load(SettingsPath) == Error.Ok)
                _masterControl = (bool)cfg.GetValue("input", "master_control", false);
        }

        /// <summary>
        /// Darf dieses Event ein Menü bedienen, das Spieler <paramref name="owner"/> gehört?
        /// Ja, wenn es von seinem Gerät kommt, bei Mastercontrol von Tastatur/Maus, oder wenn
        /// sein Controller getrennt ist (sonst käme niemand mehr weiter).
        /// </summary>
        public bool MayControlMenu(InputEvent e, int owner)
        {
            if (IsWaitingForPad(owner) || IsEventFromPlayer(e, owner)) return true;
            return _masterControl && e is InputEventKey or InputEventMouse;
        }

        /// <summary>
        /// Darf dieses Event Spieler <paramref name="playerIndex"/> steuern? Events ohne Gerät
        /// (z. B. Aktionen aus dem Code) gelten für alle.
        /// </summary>
        public bool IsEventFromPlayer(InputEvent e, int playerIndex)
        {
            if (e is not (InputEventJoypadButton or InputEventJoypadMotion or InputEventKey or InputEventMouse))
                return true;
            return GetSlotForEvent(e) == playerIndex;
        }

        /// <summary>
        /// Übersetzt ein Event in einen Menü-Schritt des Geräts. Stick-Bewegungen zählen nur
        /// beim Überschreiten der Schwelle – pro Event daher nur EINMAL aufrufen.
        /// </summary>
        public MenuAction ReadMenuAction(InputEvent e)
        {
            if (IsHeldFromBefore(e)) return MenuAction.None;
            var action = ReadMenuActionRaw(e);
            // Kurz nach dem Öffnen nichts bestätigen: ein Tastendruck aus dem Spiel soll nicht versehentlich wählen
            if (action == MenuAction.Confirm && Time.GetTicksMsec() < _confirmLockUntil) return MenuAction.None;
            return action;
        }

        // ─── Scrollen mit dem rechten Stick ──────────────────────────────

        /// <summary>
        /// Rechter Stick (senkrecht) eines Spielers zum Scrollen in Menüs (−1…1). Tastatur-Spieler: 0.
        /// </summary>
        public float MenuScrollStick(int playerIndex)
        {
            switch (GetDeviceKind(playerIndex))
            {
                case DeviceKind.Gamepad: return UI.MenuScroll.StickY(_slotJoyId[playerIndex]);
                case DeviceKind.Shared:
                {
                    float best = 0f;
                    foreach (int pad in Input.GetConnectedJoypads())
                    {
                        if (IsPadAssigned(pad)) continue;
                        float v = UI.MenuScroll.StickY(pad);
                        if (Mathf.Abs(v) > Mathf.Abs(best)) best = v;
                    }
                    return best;
                }
                default: return 0f;
            }
        }

        /// <summary>
        /// Menüs mit normalem Godot-Fokus (Hauptmenü, Optionen, Pause …): jedes Gamepad scrollt mit dem
        /// rechten Stick den Bereich um das fokussierte Element. Spieler-Menüs (SeatHost, Level-Up)
        /// haben keinen Godot-Fokus und scrollen selbst pro Spieler.
        /// </summary>
        private void ScrollFocusedMenu(double delta)
        {
            var focus = GetViewport()?.GuiGetFocusOwner();
            if (focus == null || !focus.IsVisibleInTree()) return;
            // Im laufenden Spiel zielt der rechte Stick – nur in angehaltenen Menüs oder außerhalb einer Runde
            var tree = GetTree();
            if (!tree.Paused && tree.GetFirstNodeInGroup("player") != null) return;
            float y = 0f;
            foreach (int pad in Input.GetConnectedJoypads())
            {
                float v = UI.MenuScroll.StickY(pad);
                if (Mathf.Abs(v) > Mathf.Abs(y)) y = v;
            }
            if (y == 0f) return;
            Node root = focus;
            while (root.GetParent() is Control parent) root = parent;
            UI.MenuScroll.Apply(UI.MenuScroll.Find(root, focus), y, delta);
        }

        /// <summary>Losgelassenes freigeben, auch wenn das Loslassen-Event woanders verbraucht wurde.</summary>
        private void ReleaseHeldMenuInput()
        {
            if (_heldKeys.Count > 0) _heldKeys.RemoveWhere(k => !Input.IsPhysicalKeyPressed(k));
            if (_heldButtons.Count > 0) _heldButtons.RemoveWhere(b => !Input.IsJoyButtonPressed(b.Item1, b.Item2));
            if (_stickStep.Count == 0) return;
            List<(int, JoyAxis)> neutral = null;
            foreach (var (key, step) in _stickStep)
                if (step != 0 && Mathf.Abs(Input.GetJoyAxis(key.Item1, key.Item2)) < 0.3f) (neutral ??= new()).Add(key);
            if (neutral != null) foreach (var key in neutral) _stickStep[key] = 0;
        }

        // ─── Gehaltene Eingaben beim Öffnen eines Menüs ───────────────────
        // Läuft man gerade mit Stick/WASD, wenn ein Menü aufgeht (z. B. Level-Up), soll diese
        // Richtung nicht sofort im Menü navigieren: Alles, was beim Öffnen gedrückt ist, zählt erst
        // wieder, nachdem es einmal losgelassen wurde. Zusätzlich wird Bestätigen kurz gesperrt.

        private readonly HashSet<Key>             _heldKeys    = new();
        private readonly HashSet<(int, JoyButton)> _heldButtons = new();
        private ulong _confirmLockUntil;

        private static readonly Key[] MenuKeys =
        {
            Key.W, Key.A, Key.S, Key.D, Key.Up, Key.Down, Key.Left, Key.Right,
            Key.Space, Key.Enter, Key.KpEnter, Key.Backspace,
        };
        private static readonly JoyButton[] MenuButtons =
        {
            JoyButton.DpadUp, JoyButton.DpadDown, JoyButton.DpadLeft, JoyButton.DpadRight, JoyButton.A, JoyButton.B,
        };

        /// <summary>
        /// Beim Öffnen eines Menüs aufrufen: Was jetzt gedrückt ist (Stick, Steuerkreuz, Tasten),
        /// navigiert erst nach dem Loslassen. Bestätigen ist für <paramref name="confirmLockMs"/> ms gesperrt.
        /// </summary>
        /// <summary>
        /// Hält der Spieler „Bestätigen“ gerade gedrückt? (Für Knöpfe, die beim Halten wiederholen,
        /// z. B. ± beim Materialhändler.) Solo/gemeinsames Gerät: jede Tastatur und jedes Gamepad.
        /// </summary>
        public bool IsMenuConfirmHeld(int playerIndex)
        {
            var kind = GetDeviceKind(playerIndex);
            bool KeyHeld(Core.BindScheme s)
            {
                var b = Core.InputBindings.Get(s, Core.GameBind.MenuConfirm);
                return (b.IsKey && Input.IsPhysicalKeyPressed(b.Key)) || Input.IsPhysicalKeyPressed(Key.KpEnter);
            }
            bool PadHeld(int pad)
            {
                var b = Core.InputBindings.Get(Core.BindScheme.Pad, Core.GameBind.MenuConfirm);
                return b.IsPad && b.Pad < Core.Binding.TriggerLeft && Input.IsJoyButtonPressed(pad, (JoyButton)b.Pad);
            }
            switch (kind)
            {
                case DeviceKind.KeyboardWasd:   return KeyHeld(Core.BindScheme.Wasd);
                case DeviceKind.KeyboardArrows: return KeyHeld(Core.BindScheme.Arrows);
                case DeviceKind.Gamepad:        return _slotJoyId[playerIndex] >= 0 && PadHeld(_slotJoyId[playerIndex]);
                default:
                    if (KeyHeld(Core.BindScheme.Wasd) || KeyHeld(Core.BindScheme.Arrows)) return true;
                    foreach (int pad in Input.GetConnectedJoypads()) if (PadHeld(pad)) return true;
                    return false;
            }
        }

        public void BlockHeldMenuInput(int confirmLockMs = 250)
        {
            _confirmLockUntil = Time.GetTicksMsec() + (ulong)Mathf.Max(0, confirmLockMs);
            foreach (var k in MenuKeys)
                if (Input.IsPhysicalKeyPressed(k)) _heldKeys.Add(k);
            // Dazu die belegten Bestätigen-/Zurück-Tasten
            foreach (var bind in new[] { Core.GameBind.MenuConfirm, Core.GameBind.MenuBack })
                foreach (var s in new[] { Core.BindScheme.Wasd, Core.BindScheme.Arrows })
                {
                    var key = Core.InputBindings.Get(s, bind);
                    if (key.IsKey && Input.IsPhysicalKeyPressed(key.Key)) _heldKeys.Add(key.Key);
                }
            foreach (int pad in Input.GetConnectedJoypads())
            {
                foreach (var b in MenuButtons)
                    if (Input.IsJoyButtonPressed(pad, b)) _heldButtons.Add((pad, b));
                foreach (var bind in new[] { Core.GameBind.MenuConfirm, Core.GameBind.MenuBack })
                {
                    var pb = Core.InputBindings.Get(Core.BindScheme.Pad, bind);
                    if (pb.IsPad && pb.Pad < Core.Binding.TriggerLeft && Input.IsJoyButtonPressed(pad, (JoyButton)pb.Pad))
                        _heldButtons.Add((pad, (JoyButton)pb.Pad));
                }
                foreach (var axis in new[] { JoyAxis.LeftX, JoyAxis.LeftY })
                {
                    // Stick schon ausgelenkt: zählt wie „bereits gedrückt“ – erst unter 0,3 wieder frei
                    float v = Input.GetJoyAxis(pad, axis);
                    _stickStep[(pad, axis)] = v >= 0.3f ? 1 : v <= -0.3f ? -1 : 0;
                }
            }
        }

        /// <summary>Gehört das Event zu einer Taste, die schon vor dem Öffnen gedrückt war? (Loslassen gibt sie frei.)</summary>
        private bool IsHeldFromBefore(InputEvent e)
        {
            switch (e)
            {
                case InputEventKey k:
                {
                    Key code = k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;
                    if (!_heldKeys.Contains(code)) return false;
                    if (!k.Pressed) _heldKeys.Remove(code);
                    return true;
                }
                case InputEventJoypadButton jb:
                {
                    var key = (jb.Device, jb.ButtonIndex);
                    if (!_heldButtons.Contains(key)) return false;
                    if (!jb.Pressed) _heldButtons.Remove(key);
                    return true;
                }
            }
            return false;
        }

        private MenuAction ReadMenuActionRaw(InputEvent e)
        {
            switch (e)
            {
                case InputEventJoypadButton jb when jb.Pressed:
                    return jb.ButtonIndex switch
                    {
                        JoyButton.DpadUp    => MenuAction.Up,
                        JoyButton.DpadDown  => MenuAction.Down,
                        JoyButton.DpadLeft  => MenuAction.Left,
                        JoyButton.DpadRight => MenuAction.Right,
                        _ when Core.InputBindings.PadMatches(jb.ButtonIndex, Core.GameBind.MenuConfirm) => MenuAction.Confirm,
                        _ when Core.InputBindings.PadMatches(jb.ButtonIndex, Core.GameBind.MenuBack)    => MenuAction.Cancel,
                        _                   => MenuAction.None,
                    };

                case InputEventJoypadMotion jm when jm.Axis is JoyAxis.LeftX or JoyAxis.LeftY:
                {
                    // Hysterese: ab 0,6 auslösen, erst unter 0,3 wieder freigeben
                    var key  = (jm.Device, jm.Axis);
                    _stickStep.TryGetValue(key, out int prev);
                    int step = jm.AxisValue >= 0.6f ? 1 : jm.AxisValue <= -0.6f ? -1
                             : Mathf.Abs(jm.AxisValue) < 0.3f ? 0 : prev;
                    _stickStep[key] = step;
                    if (step == 0 || step == prev) return MenuAction.None;
                    return jm.Axis == JoyAxis.LeftX
                        ? (step > 0 ? MenuAction.Right : MenuAction.Left)
                        : (step > 0 ? MenuAction.Down  : MenuAction.Up);
                }

                case InputEventKey k when k.Pressed:
                {
                    Key code = k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;
                    MenuAction a = code switch
                    {
                        Key.W or Key.Up    => MenuAction.Up,
                        Key.S or Key.Down  => MenuAction.Down,
                        Key.A or Key.Left  => MenuAction.Left,
                        Key.D or Key.Right => MenuAction.Right,
                        Key.Escape         => MenuAction.Cancel,   // Esc bleibt immer „Zurück“
                        Key.KpEnter        => MenuAction.Confirm,
                        _ when Core.InputBindings.KeyMatches(k, Core.GameBind.MenuConfirm) => MenuAction.Confirm,
                        _ when Core.InputBindings.KeyMatches(k, Core.GameBind.MenuBack)    => MenuAction.Cancel,
                        _ => MenuAction.None,
                    };
                    // Gehaltene Richtungstasten wiederholen, Bestätigen/Zurück nicht
                    if (k.Echo && a is MenuAction.Confirm or MenuAction.Cancel) return MenuAction.None;
                    return a;
                }
            }
            return MenuAction.None;
        }

        /// <summary>Tasten des zweiten Tastatur-Spielers (seine Belegung, sonst Pfeile, Enter, Rücktaste, Ziffernblock).</summary>
        private static bool IsArrowSetKey(InputEventKey k)
        {
            Key code = k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;
            // Eigene Belegung des zweiten Tastatur-Spielers zählt zu ihm (sofern nicht auch beim ersten belegt)
            if (Core.InputBindings.Matches(Core.BindScheme.Arrows, k) && !Core.InputBindings.Matches(Core.BindScheme.Wasd, k)) return true;
            if (Core.InputBindings.Matches(Core.BindScheme.Wasd, k)) return false;
            return code is Key.Up or Key.Down or Key.Left or Key.Right
                        or Key.Enter or Key.KpEnter or Key.Backspace
                || (code >= Key.Kp0 && code <= Key.Kp9);
        }

        // ─── Beitreten / Abmelden ────────────────────────────────────────

        /// <summary>
        /// Lässt das Gerät dieses Events beitreten, wenn es noch keinem Spieler gehört
        /// (Gamepad, Tastatur WASD, Tastatur Pfeile, Maus = Tastatur WASD). Gibt den neuen
        /// Slot zurück oder -1.
        /// </summary>
        public int JoinFromEvent(InputEvent e)
        {
            if (FindSlot(DeviceKind.Shared, -1) >= 0) return -1; // erst ClearForSelection()
            switch (e)
            {
                case InputEventJoypadButton or InputEventJoypadMotion:
                    return FindSlot(DeviceKind.Gamepad, e.Device) < 0 ? Join(DeviceKind.Gamepad, e.Device) : -1;
                case InputEventKey key:
                {
                    var kind = IsArrowSetKey(key) ? DeviceKind.KeyboardArrows : DeviceKind.KeyboardWasd;
                    return FindSlot(kind, -1) < 0 ? Join(kind, -1) : -1;
                }
                case InputEventMouseButton:
                    return FindSlot(DeviceKind.KeyboardWasd, -1) < 0 ? Join(DeviceKind.KeyboardWasd, -1) : -1;
            }
            return -1;
        }

        /// <summary>Alle Slots leeren – Spieler treten danach einzeln bei (Charakterauswahl).</summary>
        public void ClearForSelection()
        {
            for (int i = 0; i < MaxPlayers; i++) ClearSlot(i);
            EmitSignal(SignalName.PlayersChanged, ActivePlayerCount);
        }

        /// <summary>Zurück zum Solo-Standard: P1 steuert mit Tastatur und allen Gamepads.</summary>
        public void ResetToSolo()
        {
            for (int i = 0; i < MaxPlayers; i++) ClearSlot(i);
            _slotKind[0] = DeviceKind.Shared;
            EmitSignal(SignalName.PlayersChanged, ActivePlayerCount);
        }

        /// <summary>Meldet einen Spieler ab; die folgenden Slots rücken auf.</summary>
        public void Leave(int playerIndex)
        {
            if (playerIndex < 0 || playerIndex >= MaxPlayers || _slotKind[playerIndex] == DeviceKind.None) return;

            GD.Print($"[PlayerInputManager] Spieler {playerIndex + 1} abgemeldet ({_slotKind[playerIndex]}).");
            for (int i = playerIndex; i < MaxPlayers - 1; i++)
            {
                _slotKind[i]          = _slotKind[i + 1];
                _slotJoyId[i]         = _slotJoyId[i + 1];
                _slotWaitingForPad[i] = _slotWaitingForPad[i + 1];
                for (int b = 0; b < BindCount; b++) { _bindCur[i, b] = _bindCur[i + 1, b]; _bindPrev[i, b] = _bindPrev[i + 1, b]; }
            }
            ClearSlot(MaxPlayers - 1);
            EmitSignal(SignalName.PlayersChanged, ActivePlayerCount);
        }

        // ─── Vibration ───────────────────────────────────────────────────

        /// <summary>Lässt das Gamepad dieses Spielers kurz vibrieren (nur eigene Gamepads).</summary>
        public void Rumble(int playerIndex, float weak, float strong, float seconds)
        {
            if (GetDeviceKind(playerIndex) != DeviceKind.Gamepad || _slotJoyId[playerIndex] < 0) return;
            Input.StartJoyVibration(_slotJoyId[playerIndex], weak, strong, seconds);
        }

        // ─── Interne Logik ───────────────────────────────────────────────

        private void ClearSlot(int i)
        {
            _slotKind[i]          = DeviceKind.None;
            _slotJoyId[i]         = -1;
            _slotWaitingForPad[i] = false;
            for (int b = 0; b < BindCount; b++) _bindCur[i, b] = _bindPrev[i, b] = false;
        }

        /// <summary>Alle Aktionen als „gehalten“ markieren: zählen erst nach erneutem Drücken.</summary>
        private void HoldAll(int i) { for (int b = 0; b < BindCount; b++) _bindCur[i, b] = _bindPrev[i, b] = true; }

        private int Join(DeviceKind kind, int joyId)
        {
            for (int i = 0; i < MaxPlayers; i++)
            {
                if (_slotKind[i] != DeviceKind.None) continue;
                _slotKind[i]  = kind;
                _slotJoyId[i] = joyId;
                // Tasten, die evtl. noch gehalten werden (A zum Beitreten), nicht als Druck werten
                HoldAll(i);
                GD.Print($"[PlayerInputManager] Spieler {i + 1} beigetreten ({kind}{(joyId >= 0 ? " " + joyId : "")}).");
                EmitSignal(SignalName.PlayersChanged, ActivePlayerCount);
                return i;
            }
            return -1;
        }

        private int FindSlot(DeviceKind kind, int joyId)
        {
            for (int i = 0; i < MaxPlayers; i++)
                if (_slotKind[i] == kind && (kind != DeviceKind.Gamepad || _slotJoyId[i] == joyId))
                    return i;
            return -1;
        }

        private bool IsPadAssigned(int joyId)
        {
            for (int i = 0; i < MaxPlayers; i++)
                if (_slotKind[i] == DeviceKind.Gamepad && _slotJoyId[i] == joyId) return true;
            return false;
        }

        /// <summary>Shared-Modus: Tastatur hat Vorrang, sonst das erste freie Gamepad, das bewegt wird.</summary>
        private Vector2 GetSharedMovement()
        {
            var dir = GetKeyboardMovement(Core.BindScheme.Wasd);
            if (dir != Vector2.Zero) return dir;
            dir = GetKeyboardMovement(Core.BindScheme.Arrows);
            if (dir != Vector2.Zero) return dir;

            foreach (int pad in Input.GetConnectedJoypads())
            {
                if (IsPadAssigned(pad)) continue;
                var padDir = GetGamepadMovement(pad);
                if (padDir != Vector2.Zero) return padDir;
            }
            return Vector2.Zero;
        }

        private static Vector2 GetKeyboardMovement(Core.BindScheme s)
        {
            static float D(Core.BindScheme s, Core.GameBind b) => Core.InputBindings.KeyDown(Core.InputBindings.Get(s, b)) ? 1f : 0f;
            var dir = new Vector2(
                D(s, Core.GameBind.Right) - D(s, Core.GameBind.Left),
                D(s, Core.GameBind.Down)  - D(s, Core.GameBind.Up)
            );
            return dir.LengthSquared() > 0.01f ? dir.Normalized() : Vector2.Zero;
        }

        private static Vector2 GetGamepadMovement(int deviceId)
        {
            if (deviceId < 0) return Vector2.Zero;

            var dir = new Vector2(
                Input.GetJoyAxis(deviceId, JoyAxis.LeftX),
                Input.GetJoyAxis(deviceId, JoyAxis.LeftY)
            );

            // Das Steuerkreuz bewegt im Spiel nicht mehr (oben öffnet das Inventar), nur noch in Menüs

            // Deadzone 0.2, darüber analog (langsames Gehen möglich)
            float len = dir.Length();
            if (len < 0.2f) return Vector2.Zero;
            return dir / len * Mathf.Min(1f, (len - 0.2f) / 0.8f);
        }

        private void OnJoyConnectionChanged(long device, bool connected)
        {
            int id = (int)device;
            if (connected)
            {
                // Ein zuvor getrenntes Gamepad bekommt seinen alten Slot zurück
                for (int i = 0; i < MaxPlayers; i++)
                {
                    if (_slotWaitingForPad[i])
                    {
                        _slotJoyId[i]         = id;
                        _slotWaitingForPad[i] = false;
                        HoldAll(i);
                        GD.Print($"[PlayerInputManager] Gamepad {id} → Slot P{i + 1} (wiederverbunden)");
                        EmitSignal(SignalName.PadConnectionChanged, i, true);
                        return;
                    }
                }
            }
            else
            {
                for (int i = 0; i < MaxPlayers; i++)
                {
                    if (_slotKind[i] == DeviceKind.Gamepad && _slotJoyId[i] == id)
                    {
                        _slotJoyId[i]         = -1;
                        _slotWaitingForPad[i] = true;
                        GD.Print($"[PlayerInputManager] Gamepad {id} (Slot P{i + 1}) getrennt – wartet auf Wiederverbindung.");
                        EmitSignal(SignalName.PadConnectionChanged, i, false);
                    }
                }
            }
        }
    }
}
