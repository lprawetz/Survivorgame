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

        // Für „gerade gedrückt"-Erkennung der Gamepad-Südtaste
        private readonly bool[] _padPrev = new bool[MaxPlayers];
        private readonly bool[] _padCur  = new bool[MaxPlayers];

        // Shared-Modus: freie Gamepads steuern P1
        private bool _freePadPrev, _freePadCur;
        // „Alles aufheben“ (X / F / Num 0 bzw. rechte Strg)
        private readonly bool[] _lootCur  = new bool[MaxPlayers];
        private readonly bool[] _lootPrev = new bool[MaxPlayers];
        private bool _rightCtrl;
        // Inventar (Steuerkreuz oben / I / Num 1)
        private readonly bool[] _invCur  = new bool[MaxPlayers];
        private readonly bool[] _invPrev = new bool[MaxPlayers];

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
            AddEvent("ui_accept", new InputEventJoypadButton { Device = -1, ButtonIndex = JoyButton.A });
            AddEvent("ui_cancel", new InputEventJoypadButton { Device = -1, ButtonIndex = JoyButton.B });
            AddEvent("ui_cancel", new InputEventKey { PhysicalKeycode = Key.Backspace });
            AddEvent("ui_up",     new InputEventKey { PhysicalKeycode = Key.W });
            AddEvent("ui_left",   new InputEventKey { PhysicalKeycode = Key.A });
            AddEvent("ui_down",   new InputEventKey { PhysicalKeycode = Key.S });
            AddEvent("ui_right",  new InputEventKey { PhysicalKeycode = Key.D });
        }

        private static void AddEvent(string action, InputEvent ev)
        {
            if (!InputMap.HasAction(action)) return;
            foreach (var e in InputMap.ActionGetEvents(action))
            {
                if (e is InputEventJoypadButton jb && ev is InputEventJoypadButton nb && jb.ButtonIndex == nb.ButtonIndex) return;
                if (e is InputEventKey k && ev is InputEventKey nk && k.PhysicalKeycode == nk.PhysicalKeycode && k.PhysicalKeycode != Key.None) return;
            }
            InputMap.ActionAddEvent(action, ev);
        }

        public override void _Process(double delta)
        {
            // Gamepad-Tastenzustand einmal pro Frame erfassen (Autoloads laufen vor der Szene)
            for (int i = 0; i < MaxPlayers; i++)
            {
                _padPrev[i] = _padCur[i];
                _padCur[i]  = _slotKind[i] == DeviceKind.Gamepad && _slotJoyId[i] >= 0
                              && Input.IsJoyButtonPressed(_slotJoyId[i], JoyButton.A);
            }

            for (int i = 0; i < MaxPlayers; i++)
            {
                _lootPrev[i] = _lootCur[i];
                _lootCur[i]  = _slotKind[i] switch
                {
                    DeviceKind.Gamepad        => _slotJoyId[i] >= 0 && Input.IsJoyButtonPressed(_slotJoyId[i], JoyButton.X),
                    DeviceKind.KeyboardWasd   => Input.IsPhysicalKeyPressed(Key.F),
                    DeviceKind.KeyboardArrows => Input.IsPhysicalKeyPressed(Key.Kp0) || _rightCtrl,
                    DeviceKind.Shared         => Input.IsPhysicalKeyPressed(Key.F) || FreePadPressed(JoyButton.X),
                    _                         => false,
                };
            }

            for (int i = 0; i < MaxPlayers; i++)
            {
                _invPrev[i] = _invCur[i];
                _invCur[i]  = _slotKind[i] switch
                {
                    DeviceKind.Gamepad        => _slotJoyId[i] >= 0 && Input.IsJoyButtonPressed(_slotJoyId[i], JoyButton.DpadUp),
                    DeviceKind.KeyboardWasd   => Input.IsPhysicalKeyPressed(Key.I),
                    DeviceKind.KeyboardArrows => Input.IsPhysicalKeyPressed(Key.Kp1),
                    DeviceKind.Shared         => Input.IsPhysicalKeyPressed(Key.I) || FreePadPressed(JoyButton.DpadUp),
                    _                         => false,
                };
            }

            _freePadPrev = _freePadCur;
            _freePadCur  = false;
            if (FindSlot(DeviceKind.Shared, -1) >= 0)
                foreach (int pad in Input.GetConnectedJoypads())
                    if (!IsPadAssigned(pad) && Input.IsJoyButtonPressed(pad, JoyButton.A))
                        _freePadCur = true;
        }

        private bool FreePadPressed(JoyButton button)
        {
            foreach (int pad in Input.GetConnectedJoypads())
                if (!IsPadAssigned(pad) && Input.IsJoyButtonPressed(pad, button)) return true;
            return false;
        }

        public override void _Input(InputEvent e)
        {
            // Rechte Strg-Taste getrennt erfassen (linke gehört niemandem)
            if (e is InputEventKey k && k.Keycode == Key.Ctrl && k.Location == KeyLocation.Right)
                _rightCtrl = k.Pressed;
        }

        // ─── Abfragen ────────────────────────────────────────────────────

        /// <summary>True genau in dem Frame, in dem „Alles aufheben“ gedrückt wurde (X / F / Num 0, rechte Strg).</summary>
        public bool IsLootAllJustPressed(int playerIndex)
        {
            if (!IsSlotActive(playerIndex)) return false;
            if (Engine.GetProcessFrames() <= Core.PauseController.LastUnpauseFrame + 1) return false;
            return _lootCur[playerIndex] && !_lootPrev[playerIndex];
        }

        /// <summary>True genau in dem Frame, in dem die Inventar-Taste gedrückt wurde (Steuerkreuz oben / I / Num 1).</summary>
        public bool IsInventoryJustPressed(int playerIndex)
        {
            if (!IsSlotActive(playerIndex)) return false;
            if (Engine.GetProcessFrames() <= Core.PauseController.LastUnpauseFrame + 1) return false;
            return _invCur[playerIndex] && !_invPrev[playerIndex];
        }

        /// <summary>Tastenname für Hinweise („[X] Alles“).</summary>
        public string LootAllLabel(int playerIndex) => GetDeviceKind(playerIndex) switch
        {
            DeviceKind.Gamepad        => "X",
            DeviceKind.KeyboardWasd   => "F",
            DeviceKind.KeyboardArrows => "Num 0",
            DeviceKind.Shared         => "F / X",
            _                         => "",
        };

        /// <summary>
        /// Umschalt-Taste in Menüs (Y am Gamepad, Tab für WASD, Num 2 für die Pfeiltasten):
        /// z. B. Vergleich beim Händler, „Attribute direkt zeigen“ im Level-Up.
        /// </summary>
        public static bool IsToggleEvent(InputEvent e) => e switch
        {
            InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.Y } => true,
            InputEventKey { Pressed: true, Echo: false } k =>
                (k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode) is Key.Tab or Key.Kp2,
            _ => false,
        };

        /// <summary>
        /// Info-Taste in Menüs (X am Gamepad, F für WASD, Num 3 für die Pfeiltasten):
        /// z. B. Details der gelernten Fähigkeiten im Level-Up ein-/ausblenden.
        /// </summary>
        public static bool IsInfoEvent(InputEvent e) => e switch
        {
            InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.X } => true,
            InputEventKey { Pressed: true, Echo: false } k =>
                (k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode) is Key.F or Key.Kp3,
            _ => false,
        };

        /// <summary>Tastenname der Info-Taste für Hinweise.</summary>
        public string InfoLabel(int playerIndex) => GetDeviceKind(playerIndex) switch
        {
            DeviceKind.Gamepad        => "X",
            DeviceKind.KeyboardWasd   => "F",
            DeviceKind.KeyboardArrows => "Num 3",
            DeviceKind.Shared         => "F / X",
            _                         => "X",
        };

        /// <summary>Tastenname der Umschalt-Taste für Hinweise.</summary>
        public string ToggleLabel(int playerIndex) => GetDeviceKind(playerIndex) switch
        {
            DeviceKind.Gamepad        => "Y",
            DeviceKind.KeyboardWasd   => "Tab",
            DeviceKind.KeyboardArrows => "Num 2",
            DeviceKind.Shared         => "Tab / Y",
            _                         => "Y",
        };

        /// <summary>Tastenname der Aktiv-Taste für Hinweise.</summary>
        public string ActiveLabel(int playerIndex) => GetDeviceKind(playerIndex) switch
        {
            DeviceKind.Gamepad        => "A",
            DeviceKind.KeyboardWasd   => "Leertaste",
            DeviceKind.KeyboardArrows => "Enter",
            DeviceKind.Shared         => "Leertaste / A",
            _                         => "",
        };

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

            return _slotKind[playerIndex] switch
            {
                DeviceKind.KeyboardWasd   => GetKeyboardMovement("left_p1", "right_p1", "up_p1", "down_p1"),
                DeviceKind.KeyboardArrows => GetKeyboardMovement("left_p2", "right_p2", "up_p2", "down_p2"),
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

        /// <summary>True genau in dem Frame, in dem die Aktivtaste dieses Spielers gedrückt wurde.</summary>
        public bool IsActiveAbilityJustPressed(int playerIndex)
        {
            if (!IsSlotActive(playerIndex)) return false;
            // Tastendruck, der gerade ein Menü geschlossen hat (z. B. Leertaste = ui_accept),
            // soll nicht zusätzlich eine Fähigkeit auslösen.
            if (Engine.GetProcessFrames() <= Core.PauseController.LastUnpauseFrame + 1) return false;

            return _slotKind[playerIndex] switch
            {
                DeviceKind.KeyboardWasd   => Input.IsActionJustPressed("active_p1"),
                DeviceKind.KeyboardArrows => Input.IsActionJustPressed("active_p2"),
                DeviceKind.Gamepad        => _padCur[playerIndex] && !_padPrev[playerIndex],
                DeviceKind.Shared         => Input.IsActionJustPressed("active_p1") || (_freePadCur && !_freePadPrev),
                _                         => false
            };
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
            switch (e)
            {
                case InputEventJoypadButton jb when jb.Pressed:
                    return jb.ButtonIndex switch
                    {
                        JoyButton.DpadUp    => MenuAction.Up,
                        JoyButton.DpadDown  => MenuAction.Down,
                        JoyButton.DpadLeft  => MenuAction.Left,
                        JoyButton.DpadRight => MenuAction.Right,
                        JoyButton.A         => MenuAction.Confirm,
                        JoyButton.B         => MenuAction.Cancel,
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
                        Key.Space or Key.Enter or Key.KpEnter => MenuAction.Confirm,
                        Key.Escape or Key.Backspace           => MenuAction.Cancel,
                        _ => MenuAction.None,
                    };
                    // Gehaltene Richtungstasten wiederholen, Bestätigen/Zurück nicht
                    if (k.Echo && a is MenuAction.Confirm or MenuAction.Cancel) return MenuAction.None;
                    return a;
                }
            }
            return MenuAction.None;
        }

        /// <summary>Tasten des zweiten Tastatur-Spielers (Pfeile, Enter, Rücktaste, Ziffernblock).</summary>
        private static bool IsArrowSetKey(InputEventKey k)
        {
            Key code = k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;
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
                _padCur[i]            = _padCur[i + 1];
                _padPrev[i]           = _padPrev[i + 1];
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
            _padCur[i] = _padPrev[i] = false;
            _lootCur[i] = _lootPrev[i] = false;
            _invCur[i]  = _invPrev[i]  = false;
        }

        private int Join(DeviceKind kind, int joyId)
        {
            for (int i = 0; i < MaxPlayers; i++)
            {
                if (_slotKind[i] != DeviceKind.None) continue;
                _slotKind[i]  = kind;
                _slotJoyId[i] = joyId;
                // Die A-Taste, die evtl. noch gehalten wird, nicht als Druck werten
                _padCur[i] = _padPrev[i] = true;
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
            var dir = GetKeyboardMovement("left_p1", "right_p1", "up_p1", "down_p1");
            if (dir != Vector2.Zero) return dir;
            dir = GetKeyboardMovement("left_p2", "right_p2", "up_p2", "down_p2");
            if (dir != Vector2.Zero) return dir;

            foreach (int pad in Input.GetConnectedJoypads())
            {
                if (IsPadAssigned(pad)) continue;
                var padDir = GetGamepadMovement(pad);
                if (padDir != Vector2.Zero) return padDir;
            }
            return Vector2.Zero;
        }

        private static Vector2 GetKeyboardMovement(string left, string right, string up, string down)
        {
            var dir = new Vector2(
                Input.GetActionStrength(right) - Input.GetActionStrength(left),
                Input.GetActionStrength(down)  - Input.GetActionStrength(up)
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
                        _padCur[i] = _padPrev[i] = true;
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
