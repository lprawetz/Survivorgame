using Godot;
using System.Collections.Generic;
using SurvivorGame.Characters;
using SurvivorGame.Core;

namespace SurvivorGame.UI.Menus
{
    /// <summary>
    /// Coop-fähiges Charakterauswahlmenü (1–4 Spieler, sequenziell).
    ///
    /// Ablauf:
    ///   0. Mitspieler treten bei: Enter (Pfeiltasten-Tastatur) oder Start am Gamepad,
    ///      und melden sich ab: Rücktaste bzw. Back/Select (oder Button „Abmelden").
    ///   1. P1 wählt einen freigeschalteten Charakter → bestätigt mit „Bestätigen".
    ///   2. Danach wählt P2, usw.
    ///   3. Sobald alle beigetretenen Spieler gewählt haben → Szene wechselt.
    ///
    /// Wird derselbe Charakter mehrfach gewählt, erhält jede weitere Instanz
    /// automatisch die nächste Variante (Tint + Variantenname).
    /// </summary>
    public partial class CharacterSelect : Control
    {
        private Label         _playerHint;
        private Label         _joinHint;
        private GridContainer _characterGrid;
        private Panel         _infoPanel;
        private Label         _nameLabel;
        private Label         _roleLabel;
        private Label         _elementLabel;
        private Label         _descriptionLabel;
        private Label         _combatLabel;
        private GridContainer _statsGrid;
        private HBoxContainer _selectionBar;
        private Button        _startButton;
        private Button        _backButton;
        private LineEdit      _seedEdit;
        private Button        _randomizeSeedButton;

        // Auswahl je Spieler-Slot (null = noch nicht gewählt)
        private readonly PlayerSelection?[] _selections = new PlayerSelection?[PlayerInputManager.MaxPlayers];

        private int    _currentPickingPlayer = 0;
        private string _pendingId;
        private BaseButton _firstCharButton;
        private string     _focusedId;
        private readonly Dictionary<string, PanelContainer> _frames = new();

        // Wie oft ist ein bestimmter Charakter schon gewählt? → bestimmt den VariantIndex
        private readonly Dictionary<string, int> _pickCount = new();

        private static int TotalActivePlayers => PlayerInputManager.Instance?.ActivePlayerCount ?? 1;

        public override void _Ready()
        {
            _playerHint       = GetNode<Label>("PlayerHint");
            _joinHint         = GetNode<Label>("JoinHint");
            _characterGrid    = GetNode<GridContainer>("CharacterGrid");
            _infoPanel        = GetNode<Panel>("InfoPanel");
            _nameLabel        = _infoPanel.GetNode<Label>("VBoxContainer/CharacterName");
            _roleLabel        = _infoPanel.GetNode<Label>("VBoxContainer/CharacterRole");
            _elementLabel     = _infoPanel.GetNode<Label>("VBoxContainer/CharacterElement");
            _descriptionLabel = _infoPanel.GetNode<Label>("VBoxContainer/CharacterDescription");
            _statsGrid        = _infoPanel.GetNode<GridContainer>("VBoxContainer/StatsGrid");

            // Kampfstil: Skalierung, Merkmal, Startattacke (im Code ergänzt)
            _combatLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
            _combatLabel.AddThemeFontSizeOverride("font_size", 11);
            _descriptionLabel.AddSibling(_combatLabel);
            _selectionBar     = GetNode<HBoxContainer>("SelectionBar");
            _startButton      = GetNode<Button>("StartButton");
            _backButton       = GetNode<Button>("BackButton");
            _seedEdit             = GetNode<LineEdit>("SeedBar/SeedEdit");
            _randomizeSeedButton  = GetNode<Button>("SeedBar/RandomizeSeedButton");

            _startButton.Pressed += OnConfirmPressed;

            // Obelisk-Hintergrund und gemeinsamer Menü-Stil
            MenuStyle.Apply(this, MenuBackground.Layout.Dimmed);
            _nameLabel.AddThemeColorOverride("font_color", MenuStyle.TitleColor);
            _joinHint.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.75f));
            foreach (var b in new BaseButton[] { _startButton, _backButton, _randomizeSeedButton })
                b.MouseEntered += () => b.GrabFocus();
            _backButton.Pressed  += OnBackPressed;
            _randomizeSeedButton.Pressed += OnRandomizeSeedPressed;

            // Vorhandenen Seed aus dem SaveSystem ins Feld schreiben
            var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            if (save != null && save.WorldSeed != 0)
                _seedEdit.Text = save.WorldSeed.ToString();

            BuildCharacterGrid();
            UpdateInfoPanel(SaveSystem.MainCharacterId);
            RefreshPlayerUi();
            _firstCharButton?.CallDeferred(Control.MethodName.GrabFocus); // Gamepad-Bedienung
        }

        public override void _Input(InputEvent @event)
        {
            // Beitreten (Enter bzw. Gamepad Start) und Abmelden (Rücktaste bzw. Gamepad Back)
            // – nicht an die GUI weiterreichen
            var input = PlayerInputManager.Instance;
            if (input == null || _seedEdit.HasFocus()) return;

            int joined = input.TryJoinFromEvent(@event);
            if (joined >= 0)
            {
                GetViewport().SetInputAsHandled();
                RefreshPlayerUi();
                return;
            }

            int left = input.TryLeaveFromEvent(@event);
            if (left >= 0)
            {
                GetViewport().SetInputAsHandled();
                OnPlayerLeft(left);
                return;
            }

            // Escape / Gamepad B = „Zurück" (letzte Wahl rückgängig bzw. Hauptmenü)
            if (@event.IsActionPressed("ui_cancel") && !@event.IsEcho())
            {
                GetViewport().SetInputAsHandled();
                OnBackPressed();
            }
        }

        /// <summary>Mitspieler per Button abmelden (Maus).</summary>
        private void LogoutPlayer(int index)
        {
            var input = PlayerInputManager.Instance;
            if (input == null || index <= 0 || !input.IsSlotActive(index)) return;
            input.Leave(index);
            OnPlayerLeft(index);
        }

        /// <summary>
        /// Ein Slot wurde frei, die folgenden Spieler sind aufgerückt: Auswahlen ebenso
        /// aufrücken lassen, Spielernummern und Varianten neu vergeben.
        /// </summary>
        private void OnPlayerLeft(int index)
        {
            if (_selections[index].HasValue && _pickCount.TryGetValue(_selections[index]!.Value.CharacterId, out int c))
                _pickCount[_selections[index]!.Value.CharacterId] = Mathf.Max(0, c - 1);

            for (int i = index; i < _selections.Length - 1; i++)
                _selections[i] = _selections[i + 1];
            _selections[^1] = null;

            // Bereits gewählte Spieler vor dem Abgemeldeten zählen weiter, danach rückt alles auf
            if (index < _currentPickingPlayer) _currentPickingPlayer--;

            // Spielernummern und Varianten (Reihenfolge der Wahl) neu vergeben
            _pickCount.Clear();
            for (int i = 0; i < _selections.Length; i++)
            {
                if (!_selections[i].HasValue) continue;
                string id = _selections[i]!.Value.CharacterId;
                _pickCount.TryGetValue(id, out int count);
                _selections[i] = new PlayerSelection(id, count % CharacterData.VariantTints.Length, i);
                _pickCount[id] = count + 1;
            }

            // Haben damit schon alle verbliebenen Spieler gewählt, startet „Bestätigen" das Spiel
            if (_currentPickingPlayer > TotalActivePlayers) _currentPickingPlayer = TotalActivePlayers;
            RefreshPlayerUi();
        }

        // ─── Charaktergitter ─────────────────────────────────────────────

        private void BuildCharacterGrid()
        {
            foreach (Node child in _characterGrid.GetChildren())
                child.QueueFree();
            _frames.Clear();

            var saveSystem = GetNode<SaveSystem>("/root/SaveSystem");

            foreach (var (id, data) in CharacterDatabase.All)
            {
                bool unlocked = data.IsStartCharacter || saveSystem.IsCharacterUnlocked(id);

                var tile = new VBoxContainer();
                // Rahmen um das Porträt: zeigt, welcher Charakter angeschaut bzw. vorgemerkt ist
                var frame = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
                var btn  = new TextureButton
                {
                    IgnoreTextureSize = true,
                    StretchMode       = TextureButton.StretchModeEnum.KeepAspectCentered,
                    CustomMinimumSize = new Vector2(140, 140),
                    TextureFilter     = TextureFilterEnum.LinearWithMipmaps, // 1024er-Porträts sauber verkleinern
                    TooltipText       = unlocked ? data.DisplayName : "Noch nicht befreit – in einem Grab der Helden zu finden",
                };
                if (ResourceLoader.Exists(data.PortraitPath))
                    btn.TextureNormal = GD.Load<Texture2D>(data.PortraitPath);

                var label = new Label
                {
                    Text                = unlocked ? data.GetVariantName(0) : "???",
                    HorizontalAlignment = HorizontalAlignment.Center,
                };

                if (!unlocked)
                {
                    btn.Modulate  = new Color(0.05f, 0.05f, 0.08f); // Silhouette
                    btn.Disabled  = true;
                    btn.FocusMode = FocusModeEnum.None;              // beim Navigieren überspringen
                }
                else
                {
                    btn.Pressed      += () => OnCharacterSelected(id);
                    btn.FocusEntered += () => { _focusedId = id; UpdateInfoPanel(id); UpdateFrames(); };
                    btn.FocusExited  += () =>
                    {
                        if (_focusedId == id) _focusedId = null;
                        if (_pendingId != null) UpdateInfoPanel(_pendingId); // Info zeigt wieder den vorgemerkten
                        UpdateFrames();
                    };
                    btn.MouseEntered += () => btn.GrabFocus(); // Maus und Gamepad zeigen dasselbe an
                    _firstCharButton ??= btn;
                }

                frame.AddChild(btn);
                tile.AddChild(frame);
                tile.AddChild(label);
                _characterGrid.AddChild(tile);
                _frames[id] = frame;
            }
            UpdateFrames();
        }

        /// <summary>
        /// Vorgemerkt (angeklickt, wartet auf „Bestätigen"): dicker Rahmen in Spielerfarbe.
        /// Angeschaut (Fokus/Maus): dünner heller Rahmen. Sonst unsichtbar.
        /// </summary>
        private void UpdateFrames()
        {
            Color player = CoopCamera.GetPlayerColor(Mathf.Min(_currentPickingPlayer, PlayerInputManager.MaxPlayers - 1));
            foreach (var (id, frame) in _frames)
            {
                var style = new StyleBoxFlat { BgColor = Colors.Transparent, DrawCenter = false };
                style.SetContentMarginAll(4);
                style.SetCornerRadiusAll(6);
                if (id == _pendingId)
                {
                    style.BorderColor = player;
                    style.SetBorderWidthAll(4);
                    style.BgColor     = new Color(player, 0.18f);
                    style.DrawCenter  = true;
                }
                else if (id == _focusedId)
                {
                    style.BorderColor = new Color(1f, 1f, 1f, 0.85f);
                    style.SetBorderWidthAll(2);
                }
                frame.AddThemeStyleboxOverride("panel", style);
            }
        }

        // ─── Auswahl-Logik ────────────────────────────────────────────────

        private void OnCharacterSelected(string id)
        {
            UpdateInfoPanel(id);
            // Info anzeigen; erst bei Confirm-Button bestätigen
            _pendingId = id;
            UpdateFrames();
            _startButton.Disabled = false;
            _startButton.GrabFocus(); // direkt bestätigen können (Gamepad: A, A)
        }

        private bool AllPicked => _currentPickingPlayer >= TotalActivePlayers;

        private void OnConfirmPressed()
        {
            // Alle haben gewählt (z. B. nachdem sich der letzte Wählende abgemeldet hat)
            if (AllPicked) { StartGame(); return; }
            if (_pendingId == null) return;
            string id = _pendingId;

            // Variant-Index bestimmen (wie oft wurde dieser Char schon gewählt?)
            _pickCount.TryGetValue(id, out int count);
            _selections[_currentPickingPlayer] = new PlayerSelection(
                id, count % CharacterData.VariantTints.Length, _currentPickingPlayer);
            _pickCount[id] = count + 1;

            _pendingId = null;
            _startButton.Disabled = true;
            _currentPickingPlayer++;

            // Alle aktiven Spieler haben gewählt → Spiel starten
            if (_currentPickingPlayer >= TotalActivePlayers)
            {
                StartGame();
                return;
            }

            RefreshPlayerUi();
            _firstCharButton?.GrabFocus(); // nächster Spieler wählt
        }

        private void OnBackPressed()
        {
            if (_currentPickingPlayer > 0)
            {
                // Letzte Auswahl rückgängig machen
                _currentPickingPlayer--;
                string undoneId = _selections[_currentPickingPlayer]!.Value.CharacterId;
                _selections[_currentPickingPlayer] = null;
                if (_pickCount.ContainsKey(undoneId))
                    _pickCount[undoneId] = Mathf.Max(0, _pickCount[undoneId] - 1);
                RefreshPlayerUi();
            }
            else
            {
                PlayerInputManager.Instance?.ResetToSolo();
                GetTree().ChangeSceneToFile("res://Scenes/UI/MainMenu.tscn");
            }
        }

        // ─── Game starten ─────────────────────────────────────────────────

        private void StartGame()
        {
            // Seed aus dem Eingabefeld übernehmen (leer = neuer zufälliger Seed)
            var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            save?.SetWorldSeed(ParseSeed(_seedEdit.Text));

            var list = new List<PlayerSelection>();
            for (int i = 0; i < TotalActivePlayers; i++)
                if (_selections[i].HasValue)
                    list.Add(_selections[i]!.Value);
            GetNodeOrNull<GameState>("/root/GameState")?.SetSelections(list);

            GetTree().ChangeSceneToFile("res://Scenes/World/GameWorld.tscn");
        }

        // ─── Seed ──────────────────────────────────────────────────────

        private void OnRandomizeSeedPressed()
        {
            _seedEdit.Text = SaveSystem.CreateRandomSeed().ToString();
        }

        // Wandelt die Texteingabe in einen Seed: Zahl direkt, sonst stabiler String-Hash.
        // 0 bedeutet „zufällig" (SaveSystem erzeugt dann einen neuen Seed).
        private static int ParseSeed(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return 0;
            text = text.Trim();
            if (int.TryParse(text, out int numeric)) return numeric == 0 ? 1 : numeric;

            int hash = 17;
            unchecked { foreach (char c in text) hash = hash * 31 + c; }
            return hash == 0 ? 1 : hash;
        }

        // ─── UI-Updates ───────────────────────────────────────────────────

        private void RefreshPlayerUi()
        {
            UpdatePlayerHint();
            UpdateFrames();
            UpdateSelectionBar();
            _joinHint.Text = TotalActivePlayers < PlayerInputManager.MaxPlayers
                ? "Beitreten: Enter (Pfeiltasten) oder Start am Gamepad · Abmelden: Rücktaste bzw. Back/Select"
                : "Abmelden: Rücktaste (Pfeiltasten) bzw. Back/Select am Gamepad";
            _joinHint.Visible = true;
            if (AllPicked) _startButton.Disabled = false;
            else _startButton.Disabled = _pendingId == null;
        }

        private void UpdatePlayerHint()
        {
            if (AllPicked)
            {
                _playerHint.AddThemeColorOverride("font_color", Colors.White);
                _playerHint.Text = "Alle Spieler bereit – Bestätigen startet das Spiel";
                return;
            }
            Color c = CoopCamera.GetPlayerColor(_currentPickingPlayer);
            _playerHint.AddThemeColorOverride("font_color", c);
            _playerHint.Text = $"Spieler {_currentPickingPlayer + 1} wählt einen Charakter ...";
        }

        private void UpdateSelectionBar()
        {
            foreach (Node child in _selectionBar.GetChildren())
            {
                _selectionBar.RemoveChild(child);
                child.QueueFree();
            }

            for (int i = 0; i < TotalActivePlayers; i++)
            {
                var panel = new PanelContainer { CustomMinimumSize = new Vector2(130, 0) };
                var box   = new VBoxContainer();
                panel.AddChild(box);
                var label = new Label { HorizontalAlignment = HorizontalAlignment.Center };

                if (_selections[i].HasValue)
                {
                    var sel  = _selections[i]!.Value;
                    var data = CharacterDatabase.All[sel.CharacterId];
                    label.Text = $"P{i + 1}\n{data.GetVariantName(sel.VariantIndex)}";
                }
                else
                {
                    label.Text = $"P{i + 1}\n–";
                }
                label.AddThemeColorOverride("font_color", CoopCamera.GetPlayerColor(i));
                box.AddChild(label);

                var device = new Label
                {
                    Text                = PlayerInputManager.Instance?.GetDeviceLabel(i) ?? "",
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Modulate            = new Color(1f, 1f, 1f, 0.6f),
                };
                device.AddThemeFontSizeOverride("font_size", 11);
                box.AddChild(device);

                // Mitspieler können sich abmelden (P1 bleibt immer)
                if (i > 0)
                {
                    int index = i;
                    var logout = new Button { Text = "Abmelden", FocusMode = FocusModeEnum.None };
                    logout.AddThemeFontSizeOverride("font_size", 11);
                    logout.Pressed += () => LogoutPlayer(index);
                    box.AddChild(logout);
                }

                _selectionBar.AddChild(panel);
            }
        }

        private void UpdateInfoPanel(string id)
        {
            if (id == null || !CharacterDatabase.All.TryGetValue(id, out var data)) return;

            _nameLabel.Text        = data.DisplayName;
            _roleLabel.Text        = $"Rolle: {data.Role}";
            _elementLabel.Text     = $"Element: {data.Element.ToGerman()}";
            _descriptionLabel.Text = data.Description;
            UpdateCombatInfo(id);
            BuildStatsGrid(data.BaseStats);
        }

        private void UpdateCombatInfo(string id)
        {
            if (_combatLabel == null) return;
            var pool  = Abilities.AbilityCatalog.CreatePool(id);
            var trait = Abilities.CharacterTrait.Create(id);
            if (pool.Count == 0) { _combatLabel.Text = ""; return; }

            var starter = pool[0];
            _combatLabel.Text =
                $"Fähigkeiten: {starter.ScalingLabel}\n" +
                $"Startattacke: {starter.Name} – {starter.Description}" +
                (trait != null ? $"\nMerkmal „{trait.Name}“: {trait.Description}" : "");
            _combatLabel.AddThemeColorOverride("font_color", Abilities.Ability.ScalingColor(starter.ScalingAttribute).Lerp(Colors.White, 0.5f));
        }

        private void BuildStatsGrid(CharacterStats stats)
        {
            foreach (Node child in _statsGrid.GetChildren())
            {
                _statsGrid.RemoveChild(child);
                child.QueueFree();
            }

            AddStatRow("Intelligenz",   stats.Intelligence);
            AddStatRow("Stärke",        stats.Strength);
            AddStatRow("Beweglichkeit", stats.Agility);
            AddStatRow("Konstitution",  stats.Constitution);
            AddStatRow("Willenskraft",  stats.Willpower);
            AddStatRow("Ausdauer",      stats.Endurance);
        }

        private void AddStatRow(string name, int value)
        {
            _statsGrid.AddChild(new Label { Text = name });
            _statsGrid.AddChild(new Label { Text = value.ToString() });
        }
    }
}
