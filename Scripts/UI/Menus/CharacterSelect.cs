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
    ///   0. Mitspieler treten bei: Enter (Pfeiltasten-Tastatur) oder A/Start am Gamepad.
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
            _selectionBar     = GetNode<HBoxContainer>("SelectionBar");
            _startButton      = GetNode<Button>("StartButton");
            _backButton       = GetNode<Button>("BackButton");
            _seedEdit             = GetNode<LineEdit>("SeedBar/SeedEdit");
            _randomizeSeedButton  = GetNode<Button>("SeedBar/RandomizeSeedButton");

            _startButton.Pressed += OnConfirmPressed;
            _backButton.Pressed  += OnBackPressed;
            _randomizeSeedButton.Pressed += OnRandomizeSeedPressed;

            // Vorhandenen Seed aus dem SaveSystem ins Feld schreiben
            var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            if (save != null && save.WorldSeed != 0)
                _seedEdit.Text = save.WorldSeed.ToString();

            BuildCharacterGrid();
            UpdateInfoPanel(SaveSystem.MainCharacterId);
            RefreshPlayerUi();
        }

        public override void _Input(InputEvent @event)
        {
            // Beitritt neuer Mitspieler (Enter bzw. Gamepad A/Start) – nicht an die GUI weiterreichen
            var input = PlayerInputManager.Instance;
            if (input == null || _seedEdit.HasFocus()) return;

            int joined = input.TryJoinFromEvent(@event);
            if (joined >= 0)
            {
                GetViewport().SetInputAsHandled();
                RefreshPlayerUi();
            }
        }

        // ─── Charaktergitter ─────────────────────────────────────────────

        private void BuildCharacterGrid()
        {
            foreach (Node child in _characterGrid.GetChildren())
                child.QueueFree();

            var saveSystem = GetNode<SaveSystem>("/root/SaveSystem");

            foreach (var (id, data) in CharacterDatabase.All)
            {
                bool unlocked = data.IsStartCharacter || saveSystem.IsCharacterUnlocked(id);

                var tile = new VBoxContainer();
                var btn  = new TextureButton
                {
                    IgnoreTextureSize = true,
                    StretchMode       = TextureButton.StretchModeEnum.KeepAspectCentered,
                    CustomMinimumSize = new Vector2(110, 110),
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
                    btn.Modulate = new Color(0.05f, 0.05f, 0.08f); // Silhouette
                    btn.Disabled = true;
                }
                else
                {
                    btn.Pressed += () => OnCharacterSelected(id);
                }

                tile.AddChild(btn);
                tile.AddChild(label);
                _characterGrid.AddChild(tile);
            }
        }

        // ─── Auswahl-Logik ────────────────────────────────────────────────

        private void OnCharacterSelected(string id)
        {
            UpdateInfoPanel(id);
            // Info anzeigen; erst bei Confirm-Button bestätigen
            _pendingId = id;
            _startButton.Disabled = false;
        }

        private void OnConfirmPressed()
        {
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
            UpdateSelectionBar();
            _joinHint.Visible = TotalActivePlayers < PlayerInputManager.MaxPlayers;
        }

        private void UpdatePlayerHint()
        {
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
                var panel = new PanelContainer { CustomMinimumSize = new Vector2(110, 0) };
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

                panel.AddChild(label);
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
            BuildStatsGrid(data.BaseStats);
        }

        private void BuildStatsGrid(CharacterStats stats)
        {
            foreach (Node child in _statsGrid.GetChildren())
                child.QueueFree();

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
