using Godot;
using SurvivorGame.Core;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Pause-Menü. Öffnet nur mit Start (Gamepad) bzw. Esc (Tastatur); schließt mit Start, Esc oder B.
    /// Nutzt den PauseController, damit „Fortsetzen" eine offene Level-Up-Auswahl oder den Laden
    /// nicht aufhebt. Das Inventar ist nicht mehr hier, sondern direkt im Spiel (InventoryUI).
    ///
    /// SZENEN-AUFBAU (PauseMenu.tscn):
    ///   CanvasLayer  [Script]
    ///     Panel "Backdrop"
    ///       VBoxContainer
    ///         Label  "Title"
    ///         Button "ResumeButton"
    ///         Button "InventoryButton"   (ausgeblendet – Inventar öffnet im Spiel)
    ///         Button "SettingsButton"    (im Code erzeugt – öffnet das OptionsMenu als Overlay)
    ///         Button "MenuButton"
    /// </summary>
    public partial class PauseMenu : CanvasLayer
    {
        private Panel          _backdrop;
        private VBoxContainer  _mainBox;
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
            // Inventar öffnet jetzt im Spiel (Steuerkreuz oben / I) – Knopf der Szene ausblenden
            GetNode<Button>("Backdrop/VBoxContainer/InventoryButton").Visible = false;
            foreach (var name in new[] { "ResumeButton", "MenuButton" })
            {
                var btn = GetNode<Button>($"Backdrop/VBoxContainer/{name}");
                btn.AddThemeFontSizeOverride("font_size", 20);
                btn.MouseEntered += () => btn.GrabFocus();
            }

            GetNode<Button>("Backdrop/VBoxContainer/ResumeButton").Pressed    += Resume;
            GetNode<Button>("Backdrop/VBoxContainer/MenuButton").Pressed      += OnMenu;

            // Einstellungen: dasselbe Menü wie im Hauptmenü, hier als Overlay über dem pausierten Spiel
            _settingsButton = new Button { Text = "Einstellungen", Name = "SettingsButton" };
            _settingsButton.AddThemeFontSizeOverride("font_size", 20);
            _settingsButton.MouseEntered += () => _settingsButton.GrabFocus();
            _settingsButton.Pressed      += OpenSettings;
            _mainBox.AddChild(_settingsButton);
            _mainBox.MoveChild(_settingsButton, GetNode<Button>("Backdrop/VBoxContainer/MenuButton").GetIndex());

            // Hinweis bei getrenntem Controller (unter der Trennlinie)
            _padNotice = new Label { HorizontalAlignment = HorizontalAlignment.Center, Visible = false };
            _padNotice.AddThemeColorOverride("font_color", new Color(1f, 0.6f, 0.45f));
            _padNotice.AddThemeFontSizeOverride("font_size", 15);
            _mainBox.AddChild(_padNotice);
            _mainBox.MoveChild(_padNotice, divider.GetIndex() + 1);

            if (PlayerInputManager.Instance != null)
                PlayerInputManager.Instance.PadConnectionChanged += OnPadConnectionChanged;

            // Schaden je Fähigkeit (oben im Pausenmenü, rein informativ)
            _damage = new DamageSummary { Name = "DamageSummary" };
            _damage.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
            _damage.OffsetTop = 14f;
            _backdrop.AddChild(_damage);

            BuildExitBox();
        }

        private DamageSummary _damage;

        // ─── Einstellungen ───────────────────────────────────────────────

        private Button             _settingsButton;
        private Menus.OptionsMenu  _settings;

        private void OpenSettings()
        {
            _settings = GD.Load<PackedScene>("res://Scenes/UI/OptionsMenu.tscn").Instantiate<Menus.OptionsMenu>();
            _settings.ProcessMode = ProcessModeEnum.Always;
            _settings.Closed = () =>
            {
                _settings = null;
                _mainBox.Visible = true;
                _settingsButton.GrabFocus();
            };
            _mainBox.Visible = false;
            AddChild(_settings);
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

        public override void _UnhandledInput(InputEvent @event)
        {
            // Öffnen: nur Start (Gamepad) oder Esc (Tastatur). Schließen zusätzlich mit B.
            bool startButton = @event is InputEventJoypadButton jb && jb.Pressed && jb.ButtonIndex == JoyButton.Start;
            bool escape      = @event is InputEventKey { Pressed: true, Echo: false } k &&
                               (k.Keycode == Key.Escape || k.PhysicalKeycode == Key.Escape);
            bool cancel      = escape || @event.IsActionPressed("ui_cancel");
            if (!cancel && !startButton) return;
            if (PauseController.IsPausedFor(PauseController.GameOver)) return;
            if (_settings != null) return; // Einstellungen offen: die behandeln B/Esc selbst
            if (!_backdrop.Visible)
            {
                if (!startButton && !escape) return; // B öffnet nichts
                // Im Laden/Inventar schließt Esc das eigene Fenster, statt das Pausenmenü zu öffnen
                int slot = PlayerInputManager.Instance?.GetSlotForEvent(@event) ?? -1;
                if (PauseController.IsInMenu(slot, PauseController.Shop) || PauseController.IsInMenu(slot, PauseController.Inventory)) return;
            }

            if (_exitBox.Visible && cancel)   CloseExitBox();        // B/ESC: zurück ins Pausenmenü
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
            _damage.Refresh();
            PauseController.Request(this, PauseController.Menu);
            GetNode<Button>("Backdrop/VBoxContainer/ResumeButton").GrabFocus();
        }

        private void Resume()
        {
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

        private void OnMenu() => OpenExitBox();
    }
}
