using Godot;
using SurvivorGame.Core;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Pause-Menü. Öffnet/schließt mit ESC, Gamepad B oder Start. Nutzt den PauseController,
    /// damit „Fortsetzen" eine offene Level-Up-Auswahl oder den Laden nicht aufhebt.
    /// „Inventar" öffnet die Ausrüstungsansicht (InventoryPanel, im Code ergänzt).
    ///
    /// SZENEN-AUFBAU (PauseMenu.tscn):
    ///   CanvasLayer  [Script]
    ///     Panel "Backdrop"
    ///       VBoxContainer
    ///         Label  "Title"
    ///         Button "ResumeButton"
    ///         Button "InventoryButton"
    ///         Button "MenuButton"
    /// </summary>
    public partial class PauseMenu : CanvasLayer
    {
        private Panel          _backdrop;
        private VBoxContainer  _mainBox;
        private SeatHost _inventoryHost;   // ein Inventar pro Spieler gleichzeitig
        private Control        _focusBeforePause;

        public override void _Ready()
        {
            ProcessMode = ProcessModeEnum.Always; // reagiert auch bei Pause
            _backdrop = GetNode<Panel>("Backdrop");
            _mainBox  = GetNode<VBoxContainer>("Backdrop/VBoxContainer");
            _backdrop.Visible = false;

            // Stil des Hauptmenüs: Glas-Overlay, leuchtender Titel, türkise Linie
            MenuStyle.StyleOverlay(_backdrop);
            var title = GetNode<Label>("Backdrop/VBoxContainer/Title");
            MenuStyle.StyleTitle(title, 40);
            var divider = MenuStyle.Divider(180f);
            _mainBox.AddChild(divider);
            _mainBox.MoveChild(divider, title.GetIndex() + 1);
            _mainBox.OffsetTop -= 20f; _mainBox.OffsetBottom += 20f;
            foreach (var name in new[] { "ResumeButton", "InventoryButton", "MenuButton" })
            {
                var btn = GetNode<Button>($"Backdrop/VBoxContainer/{name}");
                btn.AddThemeFontSizeOverride("font_size", 20);
                btn.MouseEntered += () => btn.GrabFocus();
            }

            GetNode<Button>("Backdrop/VBoxContainer/ResumeButton").Pressed    += Resume;
            GetNode<Button>("Backdrop/VBoxContainer/InventoryButton").Pressed += OpenInventory;
            GetNode<Button>("Backdrop/VBoxContainer/MenuButton").Pressed      += OnMenu;

            _inventoryHost = new SeatHost { Name = "Inventories", Theme = MenuStyle.Theme };
            _backdrop.AddChild(_inventoryHost);
            _inventoryHost.AllClosed += CloseInventory;

            // Hinweis bei getrenntem Controller (unter der Trennlinie)
            _padNotice = new Label { HorizontalAlignment = HorizontalAlignment.Center, Visible = false };
            _padNotice.AddThemeColorOverride("font_color", new Color(1f, 0.6f, 0.45f));
            _padNotice.AddThemeFontSizeOverride("font_size", 15);
            _mainBox.AddChild(_padNotice);
            _mainBox.MoveChild(_padNotice, divider.GetIndex() + 1);

            if (PlayerInputManager.Instance != null)
                PlayerInputManager.Instance.PadConnectionChanged += OnPadConnectionChanged;

            BuildExitBox();
        }

        // ─── Verlassen: speichern? ───────────────────────────────────────

        private VBoxContainer _exitBox;
        private Button        _saveQuitButton;
        private Label         _exitStatus;
        private Label         _exitInfo;

        /// <summary>Rückfrage beim Verlassen: Speichern &amp; beenden / Ohne Speichern / Abbrechen.</summary>
        private void BuildExitBox()
        {
            _exitBox = new VBoxContainer
            {
                Visible        = false,
                AnchorLeft     = 0.5f, AnchorRight = 0.5f, AnchorTop = 0.5f, AnchorBottom = 0.5f,
                OffsetLeft     = -170f, OffsetRight = 170f, OffsetTop = -130f, OffsetBottom = 130f,
                GrowHorizontal = Control.GrowDirection.Both, GrowVertical = Control.GrowDirection.Both,
            };
            _exitBox.AddThemeConstantOverride("separation", 16);
            _backdrop.AddChild(_exitBox);

            var title = new Label { Text = "Runde verlassen", HorizontalAlignment = HorizontalAlignment.Center };
            MenuStyle.StyleTitle(title, 32);
            _exitBox.AddChild(title);
            _exitBox.AddChild(MenuStyle.Divider(180f));

            _exitInfo = new Label
            {
                Text                = "Mit „Speichern“ könnt ihr die Runde später im Hauptmenü fortsetzen.",
                HorizontalAlignment = HorizontalAlignment.Center,
                AutowrapMode        = TextServer.AutowrapMode.WordSmart,
            };
            _exitInfo.AddThemeFontSizeOverride("font_size", 14);
            _exitBox.AddChild(_exitInfo);

            _saveQuitButton = AddExitButton("Speichern & beenden", () => LeaveToMenu(save: true));
            AddExitButton("Ohne Speichern beenden", () => LeaveToMenu(save: false));
            AddExitButton("Abbrechen", CloseExitBox);

            _exitStatus = new Label { HorizontalAlignment = HorizontalAlignment.Center };
            _exitStatus.AddThemeColorOverride("font_color", new Color(1f, 0.6f, 0.45f));
            _exitBox.AddChild(_exitStatus);
        }

        private Button AddExitButton(string text, System.Action action)
        {
            var b = new Button { Text = text };
            b.AddThemeFontSizeOverride("font_size", 20);
            b.MouseEntered += () => b.GrabFocus();
            b.Pressed      += action;
            _exitBox.AddChild(b);
            return b;
        }

        private void OpenExitBox()
        {
            _mainBox.Visible   = false;
            _exitBox.Visible   = true;
            _exitStatus.Text   = "";
            bool canSave = GameWorld.Instance?.CanSaveSession ?? false;
            _saveQuitButton.Disabled = !canSave;
            bool won = GameWorld.Instance?.RunWon ?? false;
            _exitInfo.Text = won ? "Der Endboss ist besiegt – wer die Runde jetzt verlässt, beendet sie endgültig."
                           : canSave ? "Mit „Speichern“ könnt ihr die Runde später im Hauptmenü fortsetzen."
                           : "Diese Runde kann nicht mehr gespeichert werden.";
            (canSave ? _saveQuitButton : (Button)_exitBox.GetChild(_saveQuitButton.GetIndex() + 1)).GrabFocus();
        }

        private void CloseExitBox()
        {
            _exitBox.Visible = false;
            _mainBox.Visible = true;
            GetNode<Button>("Backdrop/VBoxContainer/MenuButton").GrabFocus();
        }

        private void LeaveToMenu(bool save)
        {
            if (save && !SessionSave.Save(GameWorld.Instance))
            {
                _exitStatus.Text = "Speichern fehlgeschlagen.";
                return;
            }
            PauseController.Reset(this);
            GetTree().ChangeSceneToFile("res://Scenes/UI/MainMenu.tscn");
        }

        public override void _ExitTree()
        {
            if (PlayerInputManager.Instance != null)
                PlayerInputManager.Instance.PadConnectionChanged -= OnPadConnectionChanged;
        }

        private Label _padNotice;

        /// <summary>Controller getrennt → Spiel pausieren, bis er wieder da ist (oder fortgesetzt wird).</summary>
        private void OnPadConnectionChanged(int playerIndex, bool connected)
        {
            UpdatePadNotice();
            if (!connected && !_backdrop.Visible && !PauseController.IsPausedFor(PauseController.GameOver))
                Pause();
        }

        private void UpdatePadNotice()
        {
            var input = PlayerInputManager.Instance;
            var missing = new System.Collections.Generic.List<string>();
            for (int i = 0; i < PlayerInputManager.MaxPlayers; i++)
                if (input != null && input.IsWaitingForPad(i)) missing.Add($"P{i + 1}");
            _padNotice.Visible = missing.Count > 0;
            _padNotice.Text    = missing.Count > 0
                ? $"Controller von {string.Join(", ", missing)} getrennt – bitte wieder verbinden"
                : "";
        }

        // Spieler, der zuletzt im Pausenmenü eine Taste gedrückt hat (öffnet sein eigenes Inventar)
        private int _lastInputSlot = -1;

        public override void _Input(InputEvent @event)
        {
            if (!_backdrop.Visible) return;
            bool press = @event is InputEventKey { Pressed: true } or InputEventJoypadButton { Pressed: true }
                                 or InputEventMouseButton { Pressed: true };
            if (press && PlayerInputManager.Instance != null)
                _lastInputSlot = PlayerInputManager.Instance.GetSlotForEvent(@event);
        }

        public override void _UnhandledInput(InputEvent @event)
        {
            // ESC, Gamepad B oder Gamepad Start
            bool startButton = @event is InputEventJoypadButton jb && jb.Pressed && jb.ButtonIndex == JoyButton.Start;
            bool cancel      = @event.IsActionPressed("ui_cancel");
            if (!cancel && !startButton) return;
            if (PauseController.IsPausedFor(PauseController.GameOver)) return;
            // Im Laden schließt ESC den Laden (MerchantUI), nicht das Pausenmenü öffnen
            if (!_backdrop.Visible && PauseController.IsPausedFor(PauseController.Shop)) return;

            if (_exitBox.Visible && cancel)   CloseExitBox();        // B/ESC: zurück ins Pausenmenü
            else if (_inventoryHost.Count > 0 && cancel)
            {
                // ESC: das Inventar des Tastaturspielers schließen (B schließt im SeatHost das eigene)
                int slot = PlayerInputManager.Instance?.GetSlotForEvent(@event) ?? -1;
                if (_inventoryHost.IsOpen(slot)) _inventoryHost.Close(slot);
                else _inventoryHost.CloseAll();
            }
            else if (_backdrop.Visible)       Resume();
            else                              Pause();
            GetViewport().SetInputAsHandled();
        }

        private void Pause()
        {
            // Fokus des darunterliegenden Menüs (z. B. Level-Up-Karte, Laden) merken,
            // damit Gamepad/Tastatur dort nach „Weiter" weiter funktionieren.
            _focusBeforePause = GetViewport().GuiGetFocusOwner();

            _backdrop.Visible = true;
            _mainBox.Visible  = true;
            UpdatePadNotice();
            PauseController.Request(this, PauseController.Menu);
            GetNode<Button>("Backdrop/VBoxContainer/ResumeButton").GrabFocus();
        }

        private void Resume()
        {
            if (_inventoryHost.Count > 0) _inventoryHost.CloseAll();
            _exitBox.Visible   = false;
            _backdrop.Visible  = false;
            PauseController.Release(this, PauseController.Menu);
            RestoreFocus();
        }

        private void RestoreFocus()
        {
            var target = _focusBeforePause;
            _focusBeforePause = null;
            if (target != null && IsInstanceValid(target) && target.IsVisibleInTree() &&
                target.FocusMode != Control.FocusModeEnum.None)
            {
                target.GrabFocus();
                return;
            }
            // Fallback: das gemerkte Element gibt es nicht mehr → nur den Fokus des Pausenmenüs lösen
            GetViewport().GuiReleaseFocus();
            // Liegt ein anderes Menü offen (Level-Up, Laden), dessen ersten Button fokussieren
            foreach (Node n in GetTree().GetNodesInGroup("ui_focus_fallback"))
                if (n is Control c && c.IsVisibleInTree() && FindFirstFocusable(c) is Control f) { f.GrabFocus(); return; }
        }

        private static Control FindFirstFocusable(Node node)
        {
            foreach (Node child in node.GetChildren())
            {
                if (child is Control c && c.IsVisibleInTree() && c.FocusMode == Control.FocusModeEnum.All &&
                    !(c is BaseButton b && b.Disabled))
                    return c;
                if (FindFirstFocusable(child) is Control found) return found;
            }
            return null;
        }

        private void OpenInventory()
        {
            _mainBox.Visible = false;
            // Jeder Spieler bekommt sein eigenes Inventar und bedient es gleichzeitig (wie beim Level-Up)
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && IsInstanceValid(p))
                {
                    var inv = new InventoryPanel { Name = $"Inventory_P{p.PlayerIndex + 1}", Host = _inventoryHost };
                    inv.Open(p);
                    _inventoryHost.Open(p.PlayerIndex, inv, InventoryPanel.DesignSize, inv.Close);
                }
            if (_inventoryHost.Count == 0) _mainBox.Visible = true;
        }

        private void CloseInventory()
        {
            if (!_backdrop.Visible) return;
            _mainBox.Visible = true;
            GetNode<Button>("Backdrop/VBoxContainer/InventoryButton").GrabFocus();
        }

        private void OnMenu() => OpenExitBox();
    }
}
