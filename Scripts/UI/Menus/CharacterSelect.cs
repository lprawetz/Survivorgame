using Godot;
using System.Collections.Generic;
using SurvivorGame.Characters;
using SurvivorGame.Core;

namespace SurvivorGame.UI.Menus
{
    /// <summary>
    /// Coop-Charakterauswahl (1–4 Spieler, gleichzeitig).
    ///
    /// Jedes Gerät ist ein eigener Kanal (PlayerInputManager):
    ///   • Beitreten:  A am Gamepad · Leertaste (WASD) · Enter (Pfeiltasten) · Mausklick
    ///   • Bewegen:    Stick/D-Pad · WASD · Pfeiltasten – jeder Spieler hat seinen eigenen Cursor
    ///   • Bestätigen: dieselbe Taste wie Beitreten → Spieler ist „bereit"
    ///   • Zurück:     B · Esc · Rücktaste → „bereit" aufheben, sonst abmelden
    /// Sind alle beigetretenen Spieler bereit, startet das Spiel nach kurzem Countdown
    /// (erneutes Bestätigen startet sofort). Ohne beigetretene Spieler führt Zurück ins Hauptmenü.
    ///
    /// Wählen mehrere denselben Charakter, bekommt jede weitere Instanz (in Spielerreihenfolge)
    /// automatisch die nächste Variante (Tint + Variantenname).
    /// </summary>
    public partial class CharacterSelect : Control
    {
        private const double StartCountdown = 3.0;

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

        /// <summary>Zustand eines beigetretenen Spielers (Index = Spieler-Slot).</summary>
        private sealed class Picker
        {
            public int  Cursor; // Index in _ids
            public bool Ready;
            public string Weapon; // legendäre Waffe (null = keine), wählbar per Hoch/Runter, wenn bereit
        }
        private readonly Picker[] _pickers = new Picker[PlayerInputManager.MaxPlayers];

        // Alle Charaktere in Gitter-Reihenfolge; gesperrte werden beim Navigieren übersprungen
        private readonly List<string> _ids      = new();
        private readonly List<bool>   _unlocked = new();
        private readonly Dictionary<string, PanelContainer> _frames = new();
        private readonly Dictionary<string, HBoxContainer>  _tags   = new();

        private double _countdown = -1; // < 0 = kein Countdown

        // Fortsetzen-Modus: Charaktere stehen fest (Spielstand), Spieler ordnen nur ihre Geräte zu
        private List<PlayerSelection> _resume;
        private bool IsResume => _resume != null;

        private static PlayerInputManager Input_ => PlayerInputManager.Instance;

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
            _selectionBar        = GetNode<HBoxContainer>("SelectionBar");
            _startButton         = GetNode<Button>("StartButton");
            _backButton          = GetNode<Button>("BackButton");
            _seedEdit            = GetNode<LineEdit>("SeedBar/SeedEdit");
            _randomizeSeedButton = GetNode<Button>("SeedBar/RandomizeSeedButton");

            // Obelisk-Hintergrund und gemeinsamer Menü-Stil
            MenuStyle.Apply(this, MenuBackground.Layout.Dimmed);
            _nameLabel.AddThemeColorOverride("font_color", MenuStyle.TitleColor);
            _joinHint.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.75f));

            // Buttons nur per Maus: Gamepads/Tastaturen steuern ihre eigenen Cursor
            foreach (var b in new BaseButton[] { _startButton, _backButton, _randomizeSeedButton })
                b.FocusMode = FocusModeEnum.None;
            _startButton.Text            = "Starten";
            _startButton.Pressed         += StartGame;
            _backButton.Pressed          += BackToMainMenu;
            _randomizeSeedButton.Pressed += OnRandomizeSeedPressed;

            // Vorhandenen Seed aus dem SaveSystem ins Feld schreiben
            var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            if (save != null && save.WorldSeed != 0)
                _seedEdit.Text = save.WorldSeed.ToString();

            var state = GetNodeOrNull<GameState>("/root/GameState");
            if (state?.ResumeData != null)
            {
                _resume = new List<PlayerSelection>(state.PlayerSelections);
                GetNode<Control>("SeedBar").Visible = false; // Seed kommt aus dem Spielstand
            }

            Input_?.ClearForSelection(); // alle treten neu bei
            BuildCharacterGrid();
            UpdateInfoPanel(SaveSystem.MainCharacterId);
            RefreshUi();
        }

        // ─── Eingabe ─────────────────────────────────────────────────────

        public override void _Input(InputEvent @event)
        {
            var input = Input_;
            if (input == null || @event is InputEventMouse) return; // Maus: über die Buttons

            // Seed-Feld: Tastatur gehört dem Textfeld; Enter/Esc verlassen es
            if (_seedEdit.HasFocus() && @event is InputEventKey key)
            {
                if (key.Pressed && key.Keycode is Key.Escape or Key.Enter or Key.KpEnter)
                {
                    _seedEdit.ReleaseFocus();
                    GetViewport().SetInputAsHandled();
                }
                return;
            }

            var action = input.ReadMenuAction(@event);
            if (@event is InputEventJoypadButton or InputEventJoypadMotion || action != PlayerInputManager.MenuAction.None)
                GetViewport().SetInputAsHandled(); // keine GUI-Fokus-Navigation
            if (action == PlayerInputManager.MenuAction.None) return;

            int slot = input.GetSlotForEvent(@event);
            if (slot < 0)
            {
                if (action == PlayerInputManager.MenuAction.Confirm)
                {
                    int joined = input.JoinFromEvent(@event);
                    if (joined >= 0) OnJoined(joined);
                }
                else if (action == PlayerInputManager.MenuAction.Cancel && JoinedCount == 0)
                {
                    BackToMainMenu();
                }
                return;
            }

            HandlePlayerAction(slot, action);
        }

        private void BackToMainMenu()
        {
            var state = GetNodeOrNull<GameState>("/root/GameState");
            if (state != null) state.ResumeData = null;
            Input_?.ResetToSolo();
            GetTree().ChangeSceneToFile("res://Scenes/UI/MainMenu.tscn");
        }

        private void HandlePlayerAction(int slot, PlayerInputManager.MenuAction action)
        {
            var picker = _pickers[slot];
            if (picker == null) return;

            switch (action)
            {
                case PlayerInputManager.MenuAction.Confirm:
                    if (!picker.Ready)
                    {
                        picker.Ready  = true;
                        picker.Weapon = GetNodeOrNull<SaveSystem>("/root/SaveSystem")?.GetEquippedWeapon(_ids[picker.Cursor]);
                        UpdateInfoPanel(_ids[picker.Cursor], picker.Weapon);
                    }
                    else if (AllReady) { StartGame(); return; } // alle bereit → sofort los
                    break;

                case PlayerInputManager.MenuAction.Cancel:
                    if (picker.Ready && !IsResume) picker.Ready = false;
                    else { LeavePlayer(slot); return; }
                    break;

                default:
                    if (picker.Ready && !IsResume && action is PlayerInputManager.MenuAction.Up or PlayerInputManager.MenuAction.Down)
                    {
                        CycleWeapon(picker, action == PlayerInputManager.MenuAction.Down ? 1 : -1);
                        break;
                    }
                    if (picker.Ready || IsResume) return; // bereit bzw. Spielstand = Cursor eingerastet
                    MoveCursor(picker, action);
                    UpdateInfoPanel(_ids[picker.Cursor]);
                    break;
            }
            RefreshUi();
        }

        private void OnJoined(int slot)
        {
            if (IsResume)
            {
                // Nur so viele Spieler wie im Spielstand; jeder übernimmt „seinen" Helden
                if (slot >= _resume.Count) { Input_?.Leave(slot); return; }
                int idx = _ids.IndexOf(_resume[slot].CharacterId);
                _pickers[slot] = new Picker { Cursor = Mathf.Max(0, idx), Ready = true, Weapon = _resume[slot].WeaponId };
                UpdateInfoPanel(_resume[slot].CharacterId, _resume[slot].WeaponId);
                RefreshUi();
                return;
            }

            // Spieler starten verteilt, damit die Cursor nicht übereinander liegen
            var free = new List<int>();
            for (int i = 0; i < _ids.Count; i++)
                if (_unlocked[i]) free.Add(i);
            _pickers[slot] = new Picker { Cursor = free.Count > 0 ? free[slot % free.Count] : 0 };
            UpdateInfoPanel(_ids[_pickers[slot].Cursor]);
            RefreshUi();
        }

        /// <summary>Spieler abmelden; die folgenden rücken auf (wie im PlayerInputManager).</summary>
        private void LeavePlayer(int slot)
        {
            Input_?.Leave(slot);
            for (int i = slot; i < _pickers.Length - 1; i++)
                _pickers[i] = _pickers[i + 1];
            _pickers[^1] = null;
            RefreshUi();
        }

        /// <summary>Schritt im Gitter; gesperrte Charaktere werden übersprungen.</summary>
        private void MoveCursor(Picker picker, PlayerInputManager.MenuAction action)
        {
            int cols = Mathf.Max(1, _characterGrid.Columns);
            int step = action switch
            {
                PlayerInputManager.MenuAction.Left  => -1,
                PlayerInputManager.MenuAction.Right => 1,
                PlayerInputManager.MenuAction.Up    => -cols,
                PlayerInputManager.MenuAction.Down  => cols,
                _ => 0,
            };
            if (step == 0) return;
            for (int i = picker.Cursor + step; i >= 0 && i < _ids.Count; i += step)
                if (_unlocked[i]) { picker.Cursor = i; return; }
        }

        // ─── Legendäre Waffe ─────────────────────────────────────────────

        /// <summary>Wählbare Waffen eines Charakters: „keine“ plus alle geschmiedeten.</summary>
        private List<string> WeaponOptions(string characterId)
        {
            var list = new List<string> { null };
            var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            foreach (var w in Legendary.LegendaryCatalog.ForCharacter(characterId))
                if (save != null && save.HasWeapon(w.Id)) list.Add(w.Id);
            return list;
        }

        private void CycleWeapon(Picker picker, int step)
        {
            string id = _ids[picker.Cursor];
            var options = WeaponOptions(id);
            if (options.Count < 2) return;
            int i = Mathf.PosMod(options.IndexOf(picker.Weapon) + step, options.Count);
            picker.Weapon = options[i];
            GetNodeOrNull<SaveSystem>("/root/SaveSystem")?.SetEquippedWeapon(id, picker.Weapon);
            UpdateInfoPanel(id, picker.Weapon);
        }

        // ─── Bereit / Countdown / Start ──────────────────────────────────

        private int JoinedCount
        {
            get { int n = 0; foreach (var p in _pickers) if (p != null) n++; return n; }
        }

        private bool AllReady
        {
            get
            {
                if (JoinedCount == 0) return false;
                if (IsResume && JoinedCount != _resume.Count) return false;
                foreach (var p in _pickers) if (p != null && !p.Ready) return false;
                return true;
            }
        }

        public override void _Process(double delta)
        {
            if (_countdown < 0) return;
            _countdown -= delta;
            if (_countdown <= 0) { StartGame(); return; }
            UpdatePlayerHint();
        }

        /// <summary>Variante je Spieler: wie oft wurde der Charakter von Spielern davor gewählt?</summary>
        private int VariantFor(int slot)
        {
            if (IsResume) return slot < _resume.Count ? _resume[slot].VariantIndex : 0;
            string id = _ids[_pickers[slot].Cursor];
            int count = 0;
            for (int i = 0; i < slot; i++)
                if (_pickers[i] != null && _ids[_pickers[i].Cursor] == id) count++;
            return count % CharacterData.VariantTints.Length;
        }

        private void StartGame()
        {
            if (!AllReady) return;
            _countdown = -1;

            if (!IsResume)
            {
                // Seed aus dem Eingabefeld übernehmen (leer = neuer zufälliger Seed)
                var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
                save?.SetWorldSeed(ParseSeed(_seedEdit.Text));

                var list = new List<PlayerSelection>();
                for (int i = 0; i < _pickers.Length; i++)
                    if (_pickers[i] != null)
                        list.Add(new PlayerSelection(_ids[_pickers[i].Cursor], VariantFor(i), i, _pickers[i].Weapon));
                GetNodeOrNull<GameState>("/root/GameState")?.SetSelections(list);
            }
            // Fortsetzen: Auswahl und Seed hat das Hauptmenü bereits aus dem Spielstand gesetzt

            SetProcess(false);
            // Neue Runde: erst den Startpunkt auf der Karte wählen. Fortsetzen: direkt ins Spiel.
            GetTree().ChangeSceneToFile(IsResume ? "res://Scenes/World/GameWorld.tscn" : "res://Scenes/UI/SpawnSelect.tscn");
        }

        // ─── Charaktergitter ─────────────────────────────────────────────

        private void BuildCharacterGrid()
        {
            foreach (Node child in _characterGrid.GetChildren())
                child.QueueFree();
            _frames.Clear();
            _tags.Clear();
            _ids.Clear();
            _unlocked.Clear();

            var saveSystem = GetNode<SaveSystem>("/root/SaveSystem");

            foreach (var (id, data) in CharacterDatabase.All)
            {
                bool unlocked = data.IsStartCharacter || saveSystem.IsCharacterUnlocked(id);
                int  index    = _ids.Count;
                _ids.Add(id);
                _unlocked.Add(unlocked);

                var tile = new VBoxContainer();
                // Rahmen um das Porträt: zeigt, welche Spieler-Cursor hier stehen
                var frame = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
                var btn  = new TextureButton
                {
                    IgnoreTextureSize = true,
                    StretchMode       = TextureButton.StretchModeEnum.KeepAspectCentered,
                    CustomMinimumSize = new Vector2(140, 140),
                    TextureFilter     = TextureFilterEnum.LinearWithMipmaps, // 1024er-Porträts sauber verkleinern
                    TooltipText       = unlocked ? data.DisplayName : "Noch nicht befreit – in einem Grab der Helden zu finden",
                    FocusMode         = FocusModeEnum.None,
                };
                if (ResourceLoader.Exists(data.PortraitPath))
                    btn.TextureNormal = GD.Load<Texture2D>(data.PortraitPath);

                var label = new Label
                {
                    Text                = unlocked ? data.GetVariantName(0) : "???",
                    HorizontalAlignment = HorizontalAlignment.Center,
                };

                // Spieler-Marken unter dem Porträt (P1, P2 ✓, …) – feste Höhe, damit nichts springt
                var tags = new HBoxContainer
                {
                    Alignment         = BoxContainer.AlignmentMode.Center,
                    CustomMinimumSize = new Vector2(0, 20),
                    MouseFilter       = MouseFilterEnum.Ignore,
                };
                tags.AddThemeConstantOverride("separation", 6);

                if (!unlocked)
                {
                    btn.Modulate = new Color(0.05f, 0.05f, 0.08f); // Silhouette
                    btn.Disabled = true;
                }
                else
                {
                    btn.MouseEntered += () => OnMouseHover(index);
                    btn.Pressed      += () => OnMouseClick(index);
                }

                frame.AddChild(btn);
                tile.AddChild(frame);
                tile.AddChild(label);
                tile.AddChild(tags);
                _characterGrid.AddChild(tile);
                _frames[id] = frame;
                _tags[id]   = tags;
            }
        }

        // ─── Maus (gehört zum Tastatur-Spieler) ─────────────────────────

        private int MouseSlot()
        {
            var probe = new InputEventMouseMotion();
            return Input_?.GetSlotForEvent(probe) ?? -1;
        }

        private void OnMouseHover(int index)
        {
            int slot = MouseSlot();
            if (slot < 0 || _pickers[slot] == null || _pickers[slot].Ready || IsResume) { UpdateInfoPanel(_ids[index]); return; }
            _pickers[slot].Cursor = index;
            UpdateInfoPanel(_ids[index]);
            RefreshUi();
        }

        private void OnMouseClick(int index)
        {
            int slot = MouseSlot();
            if (slot < 0)
            {
                slot = Input_?.JoinFromEvent(new InputEventMouseButton()) ?? -1;
                if (slot < 0) return;
                OnJoined(slot);
            }
            var picker = _pickers[slot];
            if (picker == null || IsResume) return; // Fortsetzen: Held steht fest
            if (picker.Ready && picker.Cursor == index) picker.Ready = false; // erneuter Klick = abwählen
            else { picker.Cursor = index; picker.Ready = true; }
            UpdateInfoPanel(_ids[index]);
            RefreshUi();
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

        private void RefreshUi()
        {
            // Countdown läuft nur, solange alle bereit sind
            if (AllReady) { if (_countdown < 0) _countdown = StartCountdown; }
            else _countdown = -1;

            UpdatePlayerHint();
            UpdateFrames();
            UpdateSelectionBar();
            if (IsResume)
                _joinHint.Text = "Spielstand fortsetzen – jeder Spieler meldet sich mit A · Leertaste · Enter an " +
                                 "(in der Reihenfolge P1, P2, …)";
            else
                _joinHint.Text = "Beitreten / Bereit: A am Gamepad · Leertaste (WASD) · Enter (Pfeile)   ·   " +
                                 "Zurück / Abmelden: B · Esc · Rücktaste" +
                                 (SessionSave.Exists ? "\nHinweis: Ein neues Spiel ersetzt den gespeicherten Spielstand." : "");
            _startButton.Disabled = !AllReady;
        }

        private void UpdatePlayerHint()
        {
            Color color = Colors.White;
            string text;
            if (IsResume && !AllReady)
                text = $"Fortsetzen: {JoinedCount} von {_resume.Count} Spielern angemeldet …";
            else if (JoinedCount == 0)
                text = "Drückt A, Leertaste oder Enter, um beizutreten";
            else if (AllReady)
                text = $"Alle bereit – Spiel startet in {Mathf.CeilToInt(_countdown)} …";
            else
            {
                int waiting = 0;
                foreach (var p in _pickers) if (p != null && !p.Ready) waiting++;
                text = waiting == 1 ? "Noch 1 Spieler wählt …" : $"Noch {waiting} Spieler wählen …";
                color = MenuStyle.TextNormal;
            }
            _playerHint.AddThemeColorOverride("font_color", color);
            _playerHint.Text = text;
        }

        /// <summary>
        /// Rahmen: Farbe des ersten Spielers auf dem Feld – dick, sobald jemand dort bereit ist.
        /// Darunter die Marken aller Spieler, deren Cursor hier steht.
        /// </summary>
        private void UpdateFrames()
        {
            foreach (var id in _ids)
            {
                Color? first = null;
                bool   ready = false;
                var tags = _tags[id];
                foreach (Node child in tags.GetChildren()) { tags.RemoveChild(child); child.QueueFree(); }

                for (int i = 0; i < _pickers.Length; i++)
                {
                    var p = _pickers[i];
                    if (p == null || _ids[p.Cursor] != id) continue;
                    Color c = CoopCamera.GetPlayerColor(i);
                    first ??= c;
                    ready |= p.Ready;

                    var tag = new Label { Text = p.Ready ? $"P{i + 1} ✓" : $"P{i + 1}" };
                    tag.AddThemeFontSizeOverride("font_size", 13);
                    tag.AddThemeColorOverride("font_color", c);
                    tags.AddChild(tag);
                }

                var style = new StyleBoxFlat { BgColor = Colors.Transparent, DrawCenter = false };
                style.SetContentMarginAll(4);
                style.SetCornerRadiusAll(6);
                if (first is Color col)
                {
                    style.BorderColor = col;
                    style.SetBorderWidthAll(ready ? 4 : 2);
                    if (ready) { style.BgColor = new Color(col, 0.18f); style.DrawCenter = true; }
                }
                _frames[id].AddThemeStyleboxOverride("panel", style);
            }
        }

        private void UpdateSelectionBar()
        {
            foreach (Node child in _selectionBar.GetChildren())
            {
                _selectionBar.RemoveChild(child);
                child.QueueFree();
            }

            for (int i = 0; i < PlayerInputManager.MaxPlayers; i++)
            {
                var panel = new PanelContainer { CustomMinimumSize = new Vector2(124, 0) };
                var box   = new VBoxContainer();
                box.AddThemeConstantOverride("separation", 0);
                panel.AddChild(box);
                Color c = CoopCamera.GetPlayerColor(i);

                var title = new Label { HorizontalAlignment = HorizontalAlignment.Center };
                title.AddThemeColorOverride("font_color", c);
                box.AddChild(title);

                var sub = new Label
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Modulate            = new Color(1f, 1f, 1f, 0.65f),
                };
                sub.AddThemeFontSizeOverride("font_size", 11);
                box.AddChild(sub);

                var p = _pickers[i];
                if (p == null && IsResume && i >= _resume.Count)
                {
                    title.Text = $"P{i + 1}";
                    sub.Text   = "nicht im Spielstand";
                    panel.Modulate = new Color(1f, 1f, 1f, 0.25f);
                }
                else if (p == null && IsResume)
                {
                    title.Text = $"P{i + 1}";
                    sub.Text   = "A zum Anmelden";
                    var data = CharacterDatabase.All.TryGetValue(_resume[i].CharacterId, out var cd) ? cd : null;
                    var name = new Label { Text = data?.GetVariantName(_resume[i].VariantIndex) ?? _resume[i].CharacterId, HorizontalAlignment = HorizontalAlignment.Center };
                    name.AddThemeFontSizeOverride("font_size", 13);
                    box.AddChild(name);
                    panel.Modulate = new Color(1f, 1f, 1f, 0.55f);
                }
                else if (p == null)
                {
                    title.Text = $"P{i + 1}";
                    sub.Text   = "frei – A zum Beitreten";
                    panel.Modulate = new Color(1f, 1f, 1f, 0.45f);
                }
                else
                {
                    var data = CharacterDatabase.All[_ids[p.Cursor]];
                    title.Text = $"P{i + 1}  {(p.Ready ? "✓" : "…")}";
                    sub.Text   = Input_?.GetDeviceLabel(i) ?? "";

                    var name = new Label { Text = data.GetVariantName(VariantFor(i)), HorizontalAlignment = HorizontalAlignment.Center };
                    name.AddThemeFontSizeOverride("font_size", 13);
                    box.AddChild(name);

                    // Legendäre Waffe (nur, wenn eine für diesen Charakter geschmiedet ist)
                    if (WeaponOptions(_ids[p.Cursor]).Count > 1)
                    {
                        var w = Legendary.LegendaryCatalog.Weapon(p.Weapon);
                        var weapon = new Label
                        {
                            Text = w != null ? $"⚔ {w.Name}" : "⚔ ohne Waffe",
                            HorizontalAlignment = HorizontalAlignment.Center,
                        };
                        weapon.AddThemeFontSizeOverride("font_size", 11);
                        weapon.AddThemeColorOverride("font_color", w?.Accent.Lerp(Colors.White, 0.35f) ?? new Color(1f, 1f, 1f, 0.6f));
                        box.AddChild(weapon);
                        if (p.Ready && !IsResume)
                        {
                            var hint = new Label { Text = "▲▼ Waffe wechseln", HorizontalAlignment = HorizontalAlignment.Center, Modulate = new Color(1f, 1f, 1f, 0.55f) };
                            hint.AddThemeFontSizeOverride("font_size", 10);
                            box.AddChild(hint);
                        }
                    }

                    // Abmelden per Maus
                    int index = i;
                    var logout = new Button { Text = "Abmelden", FocusMode = FocusModeEnum.None };
                    logout.AddThemeFontSizeOverride("font_size", 11);
                    logout.Pressed += () => LeavePlayer(index);
                    box.AddChild(logout);
                }

                _selectionBar.AddChild(panel);
            }
        }

        private void UpdateInfoPanel(string id) => UpdateInfoPanel(id, null);

        private void UpdateInfoPanel(string id, string weaponId)
        {
            if (id == null || !CharacterDatabase.All.TryGetValue(id, out var data)) return;

            _nameLabel.Text        = data.DisplayName;
            _roleLabel.Text        = $"Rolle: {data.Role}";
            _elementLabel.Text     = $"Element: {data.Element.ToGerman()}";
            _descriptionLabel.Text = data.Description;
            UpdateCombatInfo(id, weaponId);
            BuildStatsGrid(data.BaseStats);
        }

        private void UpdateCombatInfo(string id, string weaponId)
        {
            if (_combatLabel == null) return;
            var pool  = Abilities.AbilityCatalog.CreatePool(id, weaponId);
            var weapon = Legendary.LegendaryCatalog.Weapon(weaponId);
            var trait = Abilities.CharacterTrait.Create(id);
            var dodge = Abilities.DodgeMove.StyleOf(id);
            if (pool.Count == 0) { _combatLabel.Text = ""; return; }

            var starter = pool[0];
            _combatLabel.Text =
                $"Fähigkeiten: {starter.ScalingLabel}\n" +
                $"Startattacke: {starter.Name} – {starter.Description}" +
                (trait != null ? $"\nMerkmal „{trait.Name}“: {trait.Description}" : "") +
                $"\nAusweichen: {dodge.Name} – {dodge.Description} Abklingzeit {dodge.BaseCooldown:0} s." +
                (weapon != null ? $"\nWaffe: {weapon.FullName} – {string.Join(" ", weapon.BonusTexts)}" : "");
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
