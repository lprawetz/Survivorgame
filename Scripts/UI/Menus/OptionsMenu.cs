using System;
using System.Collections.Generic;
using Godot;
using SurvivorGame.Core;

namespace SurvivorGame.UI.Menus
{
    /// <summary>
    /// Einstellungen (Lautstärken, Anzeige) im gemeinsamen Menü-Stil mit Obelisk-Hintergrund.
    /// Lautstärken sind sofort hörbar (Vorschau), Anzeige-Änderungen nur vorgemerkt.
    /// „Übernehmen" wendet alles an und speichert; nach einer Anzeige-Änderung muss sie
    /// binnen 10 s bestätigt werden, sonst wird zurückgesetzt. „Zurück" fragt bei
    /// ungespeicherten Änderungen nach. B/Escape = Zurück bzw. Dialog abbrechen.
    /// Kampf-Schalter (Gegner-Lebensbalken, Schadenszahlen) werden ebenfalls erst mit „Übernehmen" gespeichert.
    /// Aufgeteilt in Tabs: Audio | Anzeige | Spiel (LB/RB bzw. Q/E wechseln).
    /// </summary>
    public partial class OptionsMenu : Control
    {
        private const string Box = "Panel/VBoxContainer/";
        private const double ConfirmSeconds = 10.0;

        private HSlider      _masterVolumeSlider;
        private HSlider      _musicVolumeSlider;
        private HSlider      _sfxVolumeSlider;
        private OptionButton _modeButton;
        private OptionButton _resButton;
        private CheckButton  _healthBarsButton;
        private CheckButton  _damageNumbersButton;
        private CheckButton  _newWorldButton;
        private CheckButton  _muteButton;
        private Button       _backButton;
        private Button       _applyButton;

        // Gespeicherter Stand der Lautstärken (für „Verwerfen")
        private double _savedMaster, _savedMusic, _savedSfx;
        private bool   _savedMuted;

        // Vorgemerkte Anzeige-Werte
        private List<Vector2I> _sizes;
        private bool     _pendingFullscreen;
        private Vector2I _pendingSize;

        // Offener Dialog (Bestätigung / Nachfrage)
        private Control _dialog;
        private Action  _dialogCancel;
        private Label   _countdownLabel;
        private double  _countdown;

        public override void _Ready()
        {
            _masterVolumeSlider = GetNode<HSlider>(Box + "MasterVolume");
            _musicVolumeSlider  = GetNode<HSlider>(Box + "MusicVolume");
            _sfxVolumeSlider    = GetNode<HSlider>(Box + "SFXVolume");
            _modeButton         = GetNode<OptionButton>(Box + "ModeRow/WindowMode");
            _resButton          = GetNode<OptionButton>(Box + "ResolutionRow/Resolution");
            _healthBarsButton   = GetNode<CheckButton>(Box + "CombatRow/EnemyHealthBars");
            _damageNumbersButton = GetNode<CheckButton>(Box + "CombatRow/DamageNumbers");

            _newWorldButton = new CheckButton { Name = "NewWorldArt", Text = "Neue Weltgrafik (Probe: Wiese & Wald)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _backButton         = GetNode<Button>("BackButton");
            _applyButton        = GetNode<Button>("ApplyButton");

            MenuStyle.Apply(this, MenuBackground.Layout.Dimmed);
            MenuStyle.StyleTitle(GetNode<Label>("Title"), 40);

            RememberAudio();
            // Werte setzen, bevor die Signale verbunden werden
            _masterVolumeSlider.Value = AudioSettings.Master;
            _musicVolumeSlider.Value  = AudioSettings.Music;
            _sfxVolumeSlider.Value    = AudioSettings.Sfx;

            Bind(_masterVolumeSlider, Box + "MasterVolumeLabel", "Gesamtlautstärke", v => { AudioSettings.Master = v; AudioSettings.Apply("Master", v); });
            Bind(_musicVolumeSlider,  Box + "MusicVolumeLabel",  "Musik",            v => { AudioSettings.Music  = v; AudioSettings.Apply("Music",  v); });
            Bind(_sfxVolumeSlider,    Box + "SFXVolumeLabel",    "Effekte",          v => { AudioSettings.Sfx    = v; AudioSettings.Apply("SFX",    v); });

            // Stummschalten: wirkt sofort (Vorschau), gespeichert wird mit „Übernehmen“ wie die Regler
            _muteButton = new CheckButton { Name = "Mute", Text = "Stummschalten", ButtonPressed = AudioSettings.Muted, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _muteButton.Toggled += on => { AudioSettings.Muted = on; AudioSettings.ApplyMute(); UpdateApplyButton(); };
            _muteButton.MouseEntered += () => _muteButton.GrabFocus();

            SetupDisplay();
            SetupCombat();
            BuildTabs();

            _backButton.Pressed       += OnBackPressed;
            _backButton.MouseEntered  += () => _backButton.GrabFocus();
            _applyButton.Pressed      += OnApplyPressed;
            _applyButton.MouseEntered += () => { if (!_applyButton.Disabled) _applyButton.GrabFocus(); };
            UpdateApplyButton();
            _tabButtons[0].CallDeferred(Control.MethodName.GrabFocus); // Gamepad-Bedienung
        }

        // ───────────────────────── Tabs ─────────────────────────
        // Audio | Anzeige | Spiel | Steuerung. Die Elemente aus der Szene werden in Seiten umgehängt.
        // Wechsel per Klick, LB/RB (Gamepad) oder Q/E (Tastatur).

        private readonly List<Button>        _tabButtons = new();
        private readonly List<VBoxContainer> _pages      = new();
        private int _tab;

        private void BuildTabs()
        {
            var box   = GetNode<VBoxContainer>("Panel/VBoxContainer");
            var panel = GetNode<PanelContainer>("Panel");
            panel.OffsetLeft = -330f; panel.OffsetRight = 330f;
            panel.OffsetTop  = -230f; panel.OffsetBottom = 230f;

            var tabRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            tabRow.AddThemeConstantOverride("separation", 8);

            VBoxContainer Page(string title)
            {
                var page = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
                page.AddThemeConstantOverride("separation", 12);
                int index = _pages.Count;
                var tab = new Button { Text = title, ToggleMode = true, CustomMinimumSize = new Vector2(150, 0) };
                tab.AddThemeFontSizeOverride("font_size", 18);
                tab.Pressed      += () => ShowTab(index);
                tab.MouseEntered += () => tab.GrabFocus();
                tabRow.AddChild(tab);
                _tabButtons.Add(tab);
                _pages.Add(page);
                return page;
            }
            void Move(Node n, Node to) { n.GetParent().RemoveChild(n); to.AddChild(n); }
            Label Sub(string text)
            {
                var l = MenuStyle.Header(text, 15);
                return l;
            }

            var audio = Page("Audio");
            audio.AddChild(_muteButton);
            foreach (var n in new[] { "MasterVolumeLabel", "MasterVolume", "MusicVolumeLabel", "MusicVolume", "SFXVolumeLabel", "SFXVolume" })
                Move(box.GetNode(n), audio);

            var display = Page("Anzeige");
            Move(box.GetNode("ModeRow"), display);
            Move(box.GetNode("ResolutionRow"), display);

            var game = Page("Spiel");
            game.AddChild(Sub("Kampfanzeige"));
            var combatRow = box.GetNode<HBoxContainer>("CombatRow");
            Move(_healthBarsButton, game);
            Move(_damageNumbersButton, game);
            combatRow.QueueFree();
            game.AddChild(Sub("Welt"));
            game.AddChild(_newWorldButton);
            var hint = new Label { Text = "Gilt ab der nächsten Runde.", AutowrapMode = TextServer.AutowrapMode.WordSmart };
            hint.AddThemeFontSizeOverride("font_size", 12);
            hint.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.55f));
            game.AddChild(hint);

            var controls = Page("Steuerung");
            BuildControlsPage(controls);

            // Alte Überschriften weg, Tabs + Seiten rein
            foreach (var n in new[] { "AudioHeader", "DisplayHeader", "CombatHeader" })
                box.GetNodeOrNull(n)?.QueueFree();
            box.AddChild(tabRow);
            box.AddChild(MenuStyle.Divider(480f));
            foreach (var p in _pages) box.AddChild(p);
            ShowTab(0);
        }

        private void ShowTab(int index)
        {
            _tab = Mathf.PosMod(index, _pages.Count);
            for (int i = 0; i < _pages.Count; i++)
            {
                _pages[i].Visible = i == _tab;
                _tabButtons[i].SetPressedNoSignal(i == _tab);
            }
        }

        public override void _Input(InputEvent @event)
        {
            if (_listen != null) { if (HandleListening(@event)) GetViewport().SetInputAsHandled(); return; }
            if (_dialog != null || _pages.Count == 0 || !@event.IsPressed() || @event.IsEcho()) return;
            int dir = @event switch
            {
                InputEventJoypadButton { ButtonIndex: JoyButton.LeftShoulder }  => -1,
                InputEventJoypadButton { ButtonIndex: JoyButton.RightShoulder } => 1,
                InputEventKey { Keycode: Key.Q } => -1,
                InputEventKey { Keycode: Key.E } => 1,
                _ => 0,
            };
            if (dir == 0) return;
            ShowTab(_tab + dir);
            _tabButtons[_tab].GrabFocus();
            GetViewport().SetInputAsHandled();
        }

        // ───────────────────────── Steuerung ─────────────────────────
        // Tastenbelegung je Schema (Tastatur 1, Tastatur 2, Gamepad). Knopf drücken, dann die neue Taste;
        // Esc bzw. Start bricht ab. Liegt die Taste schon auf einer anderen Aktion, tauschen beide.
        // Wird sofort gespeichert (Core.InputBindings).

        private BindScheme    _scheme = BindScheme.Wasd;
        private VBoxContainer _bindRows;
        private readonly List<Button> _schemeButtons = new();
        private (BindScheme Scheme, GameBind Bind, Button Button)? _listen;
        private Label _bindHint;

        private void BuildControlsPage(VBoxContainer page)
        {
            var schemes = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            schemes.AddThemeConstantOverride("separation", 6);
            page.AddChild(schemes);
            foreach (BindScheme s in Enum.GetValues(typeof(BindScheme)))
            {
                var scheme = s;
                var b = new Button { Text = InputBindings.SchemeName(s), ToggleMode = true, CustomMinimumSize = new Vector2(170, 0) };
                b.AddThemeFontSizeOverride("font_size", 14);
                b.Pressed      += () => { _scheme = scheme; RefreshBindRows(); };
                b.MouseEntered += () => b.GrabFocus();
                schemes.AddChild(b);
                _schemeButtons.Add(b);
            }

            var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0, 210), SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
            page.AddChild(scroll);
            _bindRows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _bindRows.AddThemeConstantOverride("separation", 4);
            scroll.AddChild(_bindRows);

            var foot = new HBoxContainer();
            foot.AddThemeConstantOverride("separation", 10);
            page.AddChild(foot);
            _bindHint = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _bindHint.AddThemeFontSizeOverride("font_size", 12);
            _bindHint.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.6f));
            foot.AddChild(_bindHint);
            var reset = new Button { Text = "Standard" };
            reset.AddThemeFontSizeOverride("font_size", 14);
            reset.Pressed      += () => { InputBindings.ResetScheme(_scheme); RefreshBindRows(); };
            reset.MouseEntered += () => reset.GrabFocus();
            foot.AddChild(reset);

            RefreshBindRows();
        }

        private void RefreshBindRows()
        {
            for (int i = 0; i < _schemeButtons.Count; i++) _schemeButtons[i].SetPressedNoSignal(i == (int)_scheme);
            foreach (Node c in _bindRows.GetChildren()) { _bindRows.RemoveChild(c); c.QueueFree(); }
            bool menuHeader = false;
            foreach (var bind in InputBindings.BindsOf(_scheme))
            {
                var b = bind;
                if (InputBindings.IsMenuBind(b) && !menuHeader)
                {
                    menuHeader = true;
                    var head = MenuStyle.Header("Menüs", 14);
                    head.CustomMinimumSize = new Vector2(0, 26);
                    head.VerticalAlignment = VerticalAlignment.Bottom;
                    _bindRows.AddChild(head);
                }
                var row = new HBoxContainer();
                row.SetMeta("bind", (int)b);
                var name = new Label { Text = InputBindings.BindName(b), SizeFlagsHorizontal = SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center };
                name.AddThemeFontSizeOverride("font_size", 15);
                row.AddChild(name);
                var key = new Button { Text = InputBindings.Label(InputBindings.Get(_scheme, b)), CustomMinimumSize = new Vector2(190, 0) };
                key.AddThemeFontSizeOverride("font_size", 15);
                key.Pressed      += () => StartListening(b, key);
                key.MouseEntered += () => key.GrabFocus();
                row.AddChild(key);
                _bindRows.AddChild(row);
            }
            _bindHint.Text = _scheme == BindScheme.Pad
                ? "Bewegen und Zielen bleiben auf den Sticks, in Menüs zusätzlich das Steuerkreuz. Gilt für alle Gamepads. Menütasten dürfen wie eine Spielaktion belegt sein."
                : "Knopf wählen, dann die neue Taste drücken (Esc bricht ab). In Menüs bleiben die Richtungstasten fest, Esc ist immer „Zurück“. Menütasten dürfen wie eine Spielaktion belegt sein.";
        }

        private void StartListening(GameBind bind, Button button)
        {
            _listen = (_scheme, bind, button);
            button.Text = _scheme == BindScheme.Pad ? "Knopf drücken … (Start = Abbruch)" : "Taste drücken … (Esc = Abbruch)";
        }

        /// <summary>Wartet auf die neue Taste. true = Event verbraucht.</summary>
        private bool HandleListening(InputEvent e)
        {
            if (_listen is not var (scheme, bind, button)) return false;
            Binding? result = null;
            bool cancel = false;
            switch (e)
            {
                case InputEventKey { Pressed: true, Echo: false } k:
                {
                    Key code = k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;
                    if (code == Key.Escape) cancel = true;
                    else if (scheme != BindScheme.Pad)
                    {
                        // Strg/Umschalt/Alt mit Seite merken (linke Strg ≠ rechte Strg)
                        var loc = code is Key.Ctrl or Key.Shift or Key.Alt or Key.Meta ? k.Location : KeyLocation.Unspecified;
                        result = Binding.K(code, loc);
                    }
                    break;
                }
                case InputEventJoypadButton { Pressed: true } jb:
                    if (jb.ButtonIndex == JoyButton.Start) cancel = true;
                    else if (scheme == BindScheme.Pad) result = Binding.P(jb.ButtonIndex);
                    else if (jb.ButtonIndex == JoyButton.B) cancel = true;
                    break;
                case InputEventJoypadMotion jm when scheme == BindScheme.Pad && jm.AxisValue > 0.6f &&
                                                    jm.Axis is JoyAxis.TriggerLeft or JoyAxis.TriggerRight:
                    result = Binding.P(jm.Axis == JoyAxis.TriggerLeft ? Binding.TriggerLeft : Binding.TriggerRight);
                    break;
                case InputEventMouseButton:
                    return true; // Maus beim Warten ignorieren
                default:
                    return e is InputEventKey or InputEventJoypadButton or InputEventJoypadMotion;
            }
            if (!cancel && result == null) return true;
            _listen = null;
            if (result is Binding r) InputBindings.Set(scheme, bind, r);
            RefreshBindRows();
            // Fokus wieder auf denselben Knopf (Gamepad-Bedienung)
            Callable.From(() =>
            {
                foreach (Node row in _bindRows.GetChildren())
                    if (row.HasMeta("bind") && row.GetMeta("bind").AsInt32() == (int)bind && row.GetChild(1) is Button b) { b.GrabFocus(); break; }
            }).CallDeferred();
            return true;
        }

        // ───────────────────────── Anzeige ─────────────────────────

        private void SetupDisplay()
        {
            Window root = GetTree().Root;

            _modeButton.AddItem("Fenster",  0);
            _modeButton.AddItem("Vollbild", 1);

            _sizes = DisplaySettings.AvailableSizes(root);
            foreach (var s in _sizes) _resButton.AddItem($"{s.X} × {s.Y}");

            ResetPendingDisplay();

            _modeButton.ItemSelected += idx =>
            {
                _pendingFullscreen = idx == 1;
                _resButton.Disabled = _pendingFullscreen; // im Vollbild gilt die Bildschirmauflösung
                UpdateApplyButton();
            };
            _resButton.ItemSelected += idx =>
            {
                _pendingSize = _sizes[(int)idx];
                UpdateApplyButton();
            };

            _modeButton.MouseEntered += () => _modeButton.GrabFocus();
            _resButton.MouseEntered  += () => { if (!_resButton.Disabled) _resButton.GrabFocus(); };
        }

        /// <summary>Vorgemerkte Werte und Auswahllisten auf den aktuell aktiven Stand setzen.</summary>
        private void ResetPendingDisplay()
        {
            _pendingFullscreen = DisplaySettings.Fullscreen;
            _pendingSize = DisplaySettings.WindowSize.X > 0 ? DisplaySettings.WindowSize : GetTree().Root.Size;
            if (!_sizes.Contains(_pendingSize)) _pendingSize = _sizes[^1];

            _modeButton.Selected = _pendingFullscreen ? 1 : 0;
            _resButton.Selected  = _sizes.IndexOf(_pendingSize);
            _resButton.Disabled  = _pendingFullscreen;
        }

        private bool DisplayChanged()
        {
            if (_pendingFullscreen != DisplaySettings.Fullscreen) return true;
            if (_pendingFullscreen) return false; // Fenstergröße spielt im Vollbild keine Rolle
            Vector2I active = DisplaySettings.WindowSize.X > 0 ? DisplaySettings.WindowSize : GetTree().Root.Size;
            return _pendingSize != active;
        }

        // ───────────────────────── Kampf ─────────────────────────

        private void SetupCombat()
        {
            ResetCombat();
            foreach (var b in new[] { _healthBarsButton, _damageNumbersButton, _newWorldButton })
            {
                b.Toggled      += _ => UpdateApplyButton();
                b.MouseEntered += () => b.GrabFocus();
            }
        }

        private void ResetCombat()
        {
            _healthBarsButton.SetPressedNoSignal(GameplaySettings.ShowEnemyHealthBars);
            _damageNumbersButton.SetPressedNoSignal(GameplaySettings.ShowDamageNumbers);
            _newWorldButton.SetPressedNoSignal(GameplaySettings.NewWorldArt);
        }

        private bool CombatChanged() =>
            _healthBarsButton.ButtonPressed    != GameplaySettings.ShowEnemyHealthBars ||
            _damageNumbersButton.ButtonPressed != GameplaySettings.ShowDamageNumbers ||
            _newWorldButton.ButtonPressed      != GameplaySettings.NewWorldArt;

        // ───────────────────────── Audio ─────────────────────────

        private void RememberAudio()
        {
            _savedMaster = AudioSettings.Master;
            _savedMusic  = AudioSettings.Music;
            _savedSfx    = AudioSettings.Sfx;
            _savedMuted  = AudioSettings.Muted;
        }

        private bool AudioChanged() =>
            !Mathf.IsEqualApprox(_savedMaster, AudioSettings.Master) ||
            !Mathf.IsEqualApprox(_savedMusic,  AudioSettings.Music)  ||
            !Mathf.IsEqualApprox(_savedSfx,    AudioSettings.Sfx) ||
            _savedMuted != AudioSettings.Muted;

        private void RevertAudio()
        {
            AudioSettings.Master = _savedMaster;
            AudioSettings.Music  = _savedMusic;
            AudioSettings.Sfx    = _savedSfx;
            AudioSettings.Muted  = _savedMuted;
            _muteButton?.SetPressedNoSignal(_savedMuted);
            AudioSettings.ApplyAll();
        }

        /// <summary>Regler mit Beschriftung „Name  80 %" verbinden.</summary>
        private void Bind(HSlider slider, string labelPath, string name, Action<double> apply)
        {
            var label = GetNode<Label>(labelPath);
            void Show(double v) => label.Text = $"{name}  {Mathf.RoundToInt((float)v * 100f)} %";
            Show(slider.Value);
            slider.ValueChanged += v => { apply(v); Show(v); UpdateApplyButton(); };
            slider.MouseEntered += () => slider.GrabFocus();
        }

        // ───────────────────────── Übernehmen / Zurück ─────────────────────────

        private bool HasChanges() => AudioChanged() || DisplayChanged() || CombatChanged();

        private void UpdateApplyButton() => _applyButton.Disabled = !HasChanges();

        private void OnApplyPressed() => ApplyChanges(null);

        /// <summary>Alles übernehmen und speichern; <paramref name="then"/> läuft danach
        /// (bei Anzeige-Änderung erst nach der Bestätigung).</summary>
        private void ApplyChanges(Action then)
        {
            AudioSettings.Save();
            RememberAudio();

            GameplaySettings.ShowEnemyHealthBars = _healthBarsButton.ButtonPressed;
            GameplaySettings.ShowDamageNumbers   = _damageNumbersButton.ButtonPressed;
            GameplaySettings.NewWorldArt         = _newWorldButton.ButtonPressed;
            GameplaySettings.Save();

            if (!DisplayChanged())
            {
                UpdateApplyButton();
                then?.Invoke();
                return;
            }

            Window root = GetTree().Root;
            bool     oldFullscreen = DisplaySettings.Fullscreen;
            Vector2I oldSize       = DisplaySettings.WindowSize.X > 0 ? DisplaySettings.WindowSize : root.Size;

            DisplaySettings.Fullscreen = _pendingFullscreen;
            DisplaySettings.WindowSize = _pendingSize;
            DisplaySettings.Apply(root);

            void Keep()
            {
                DisplaySettings.Save();
                UpdateApplyButton();
                then?.Invoke();
            }
            void Revert()
            {
                DisplaySettings.Fullscreen = oldFullscreen;
                DisplaySettings.WindowSize = oldSize;
                DisplaySettings.Apply(root);
                ResetPendingDisplay();
                UpdateApplyButton();
            }

            ShowDialog("Anzeige-Einstellungen beibehalten?",
                ("Beibehalten", Keep), ("Zurücksetzen", Revert), countdown: true);
        }

        private void OnBackPressed()
        {
            if (!HasChanges())
            {
                LeaveMenu();
                return;
            }
            ShowDialog("Es gibt ungespeicherte Änderungen.",
                ("Übernehmen", () => ApplyChanges(LeaveMenu)),
                ("Verwerfen",  () => { RevertAudio(); LeaveMenu(); }));
        }

        /// <summary>Gesetzt, wenn das Menü als Overlay geöffnet ist (z. B. aus dem Pausenmenü):
        /// „Zurück“ schließt dann nur das Overlay, statt ins Hauptmenü zu wechseln.</summary>
        public Action Closed;

        private void LeaveMenu()
        {
            if (Closed == null) { GetTree().ChangeSceneToFile("res://Scenes/UI/MainMenu.tscn"); return; }
            Closed.Invoke();
            QueueFree();
        }

        // ───────────────────────── Dialog ─────────────────────────

        /// <summary>Modaler Dialog mit zwei Knöpfen. Der zweite gilt auch für B/Escape
        /// und – mit <paramref name="countdown"/> – für das Ablaufen der Zeit.</summary>
        private void ShowDialog(string text, (string label, Action action) confirm,
                                (string label, Action action) cancel, bool countdown = false)
        {
            CloseDialog();

            var backdrop = new Panel { MouseFilter = MouseFilterEnum.Stop };
            backdrop.SetAnchorsPreset(LayoutPreset.FullRect);
            MenuStyle.StyleOverlay(backdrop, 0.6f);

            var window = new PanelContainer();
            window.AddThemeStyleboxOverride("panel", MenuStyle.WindowBox());
            window.SetAnchorsPreset(LayoutPreset.Center);
            window.GrowHorizontal = GrowDirection.Both;
            window.GrowVertical   = GrowDirection.Both;
            backdrop.AddChild(window);

            var vbox = new VBoxContainer();
            vbox.AddThemeConstantOverride("separation", 14);
            window.AddChild(vbox);

            var label = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center };
            label.AddThemeFontSizeOverride("font_size", 20);
            vbox.AddChild(label);

            _countdownLabel = null;
            if (countdown)
            {
                _countdown = ConfirmSeconds;
                _countdownLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
                vbox.AddChild(_countdownLabel);
                UpdateCountdownLabel();
            }

            var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            buttons.AddThemeConstantOverride("separation", 16);
            vbox.AddChild(buttons);

            Button MakeButton((string label, Action action) def)
            {
                var b = new Button { Text = def.label, CustomMinimumSize = new Vector2(160, 0) };
                b.Pressed      += () => { CloseDialog(); def.action(); };
                b.MouseEntered += () => b.GrabFocus();
                buttons.AddChild(b);
                return b;
            }
            var confirmButton = MakeButton(confirm);
            MakeButton(cancel);

            _dialogCancel = cancel.action;
            _dialog = backdrop;
            AddChild(backdrop);
            confirmButton.CallDeferred(Control.MethodName.GrabFocus);
        }

        private void CloseDialog()
        {
            _dialog?.QueueFree();
            _dialog         = null;
            _dialogCancel   = null;
            _countdownLabel = null;
            // Fokus zurück ins Menü (Gamepad), sonst hängt er am gelöschten Dialog-Knopf
            Callable.From(() =>
            {
                if (_dialog != null || !IsInsideTree()) return;
                (_applyButton.Disabled ? _backButton : _applyButton).GrabFocus();
            }).CallDeferred();
        }

        private void UpdateCountdownLabel() =>
            _countdownLabel.Text = $"Zurücksetzen in {Mathf.CeilToInt(_countdown)} s";

        public override void _Process(double delta)
        {
            if (_countdownLabel == null) return;
            _countdown -= delta;
            if (_countdown <= 0)
            {
                var cancel = _dialogCancel;
                CloseDialog();
                cancel?.Invoke();
                return;
            }
            UpdateCountdownLabel();
        }

        public override void _UnhandledInput(InputEvent @event)
        {
            if (!@event.IsActionPressed("ui_cancel")) return;
            GetViewport().SetInputAsHandled();

            if (_dialog != null)
            {
                var cancel = _dialogCancel;
                CloseDialog();
                cancel?.Invoke();
            }
            else
            {
                OnBackPressed();
            }
        }
    }
}
