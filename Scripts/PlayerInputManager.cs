using Godot;

namespace SurvivorGame
{
    /// <summary>
    /// Autoload-Singleton: Verwaltet die Eingabegeräte für 1–4 Spieler.
    ///
    /// Geräte:
    ///   Tastatur A – WASD     + Leertaste (Aktivfähigkeit)   → immer Spieler 1
    ///   Tastatur B – Pfeile   + Enter                         → tritt per Enter bei
    ///   Gamepads   – Stick/D-Pad + Südtaste (A)               → treten per A/Start bei
    ///
    /// Beitreten passiert bewusst in der Charakterauswahl (TryJoinFromEvent), damit
    /// z. B. das Navigieren im Menü mit den Pfeiltasten nicht versehentlich Spieler 2
    /// aktiviert. Jedes beitretende Gerät belegt den nächsten freien Slot, so sind die
    /// Spieler-Indizes immer lückenlos (P1, P2, P3, P4).
    ///
    /// Wird ein Gamepad getrennt, bleibt sein Slot reserviert; beim Wiederverbinden
    /// erhält es denselben Slot zurück.
    /// </summary>
    public partial class PlayerInputManager : Node
    {
        public static PlayerInputManager Instance { get; private set; }

        public const int MaxPlayers = 4;

        public enum DeviceKind { None, KeyboardWasd, KeyboardArrows, Gamepad }

        private readonly DeviceKind[] _slotKind  = new DeviceKind[MaxPlayers];
        private readonly int[]        _slotJoyId = { -1, -1, -1, -1 };

        // Getrennte Gamepads: Slot wartet auf Wiederverbindung
        private readonly bool[] _slotWaitingForPad = new bool[MaxPlayers];

        // Für „gerade gedrückt"-Erkennung der Gamepad-Südtaste
        private readonly bool[] _padPrev = new bool[MaxPlayers];
        private readonly bool[] _padCur  = new bool[MaxPlayers];

        [Signal] public delegate void PlayersChangedEventHandler(int activeCount);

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

            _slotKind[0] = DeviceKind.KeyboardWasd; // P1 ist immer aktiv
            Input.JoyConnectionChanged += OnJoyConnectionChanged;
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
        }

        // ─── Öffentliche API ─────────────────────────────────────────────

        public bool IsSlotActive(int playerIndex) =>
            playerIndex >= 0 && playerIndex < MaxPlayers && _slotKind[playerIndex] != DeviceKind.None;

        public DeviceKind GetDeviceKind(int playerIndex) =>
            playerIndex >= 0 && playerIndex < MaxPlayers ? _slotKind[playerIndex] : DeviceKind.None;

        /// <summary>Gibt die Bewegungsrichtung für einen Spieler zurück (Länge 0–1).</summary>
        public Vector2 GetMovement(int playerIndex)
        {
            if (!IsSlotActive(playerIndex)) return Vector2.Zero;

            return _slotKind[playerIndex] switch
            {
                DeviceKind.KeyboardWasd   => GetKeyboardMovement("left_p1", "right_p1", "up_p1", "down_p1"),
                DeviceKind.KeyboardArrows => GetKeyboardMovement("left_p2", "right_p2", "up_p2", "down_p2"),
                DeviceKind.Gamepad        => GetGamepadMovement(_slotJoyId[playerIndex]),
                _                         => Vector2.Zero
            };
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
                _                         => false
            };
        }

        /// <summary>
        /// Prüft ob ein Eingabe-Event ein neues Gerät beitreten lässt (Enter für die
        /// Pfeiltasten-Tastatur, A/Start für ein noch nicht zugeordnetes Gamepad).
        /// Gibt den neuen Slot-Index zurück oder -1.
        /// </summary>
        public int TryJoinFromEvent(InputEvent @event)
        {
            if (@event.IsEcho()) return -1;

            if (@event.IsActionPressed("active_p2") && FindSlot(DeviceKind.KeyboardArrows, -1) < 0)
                return Join(DeviceKind.KeyboardArrows, -1);

            if (@event is InputEventJoypadButton jb && jb.Pressed &&
                (jb.ButtonIndex == JoyButton.A || jb.ButtonIndex == JoyButton.Start) &&
                FindSlot(DeviceKind.Gamepad, jb.Device) < 0)
                return Join(DeviceKind.Gamepad, jb.Device);

            return -1;
        }

        /// <summary>Entfernt alle Mitspieler, nur P1 (WASD) bleibt.</summary>
        public void ResetToSolo()
        {
            for (int i = 1; i < MaxPlayers; i++)
            {
                _slotKind[i]          = DeviceKind.None;
                _slotJoyId[i]         = -1;
                _slotWaitingForPad[i] = false;
            }
            EmitSignal(SignalName.PlayersChanged, ActivePlayerCount);
        }

        // ─── Interne Logik ───────────────────────────────────────────────

        private int Join(DeviceKind kind, int joyId)
        {
            for (int i = 0; i < MaxPlayers; i++)
            {
                if (_slotKind[i] != DeviceKind.None) continue;
                _slotKind[i]  = kind;
                _slotJoyId[i] = joyId;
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

            // D-Pad hat Vorrang, falls gedrückt
            var dpad = new Vector2(
                (Input.IsJoyButtonPressed(deviceId, JoyButton.DpadRight) ? 1 : 0) -
                (Input.IsJoyButtonPressed(deviceId, JoyButton.DpadLeft)  ? 1 : 0),
                (Input.IsJoyButtonPressed(deviceId, JoyButton.DpadDown)  ? 1 : 0) -
                (Input.IsJoyButtonPressed(deviceId, JoyButton.DpadUp)    ? 1 : 0));
            if (dpad != Vector2.Zero) return dpad.Normalized();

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
                        GD.Print($"[PlayerInputManager] Gamepad {id} → Slot P{i + 1} (wiederverbunden)");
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
                    }
                }
            }
        }
    }
}
