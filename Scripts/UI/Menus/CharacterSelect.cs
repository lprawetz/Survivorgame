using Godot;
using System.Collections.Generic;
using SurvivorGame.Characters;
using SurvivorGame.Core;

namespace SurvivorGame.UI.Menus
{
    /// <summary>
    /// Coop-Charakterauswahl (1–4 Spieler, gleichzeitig).
    ///
    /// Aufbau (komplett im Code):
    ///   • oben die Porträtreihe aller Helden; unter jedem Porträt die Marken der Spieler, deren
    ///     Cursor dort steht (P1, P2 ✓ …), der Rahmen in Spielerfarbe
    ///   • darunter eine eigene Karte JE SPIELER, bewusst knapp: Held mit Rolle, Element, dem Attribut,
    ///     mit dem sein Schaden wächst, den Namen von Startattacke, Merkmal und Ausweichen, Waffe,
    ///     Gerät und Bereit-Status. Die Info-Taste (X · F · Num 3) klappt die eigene Karte auf:
    ///     alle Grundwerte, ausführlicher Kampfstil und Beschreibung. Der rechte Stick scrollt die Karte.
    ///
    /// Jedes Gerät ist ein eigener Kanal (PlayerInputManager):
    ///   • Beitreten:  Start am Gamepad · Leertaste (WASD) · Enter (Pfeiltasten) · Mausklick
    ///   • Bewegen:    Stick/D-Pad · WASD · Pfeiltasten (links/rechts) – jeder Spieler hat seinen Cursor
    ///   • Bestätigen: A · Leertaste · Enter → Spieler ist „bereit"; dann ▲▼ = Waffe wechseln
    ///   • Zurück:     B · Esc · Rücktaste → „bereit" aufheben (Tastatur: sonst abmelden)
    ///   • Abmelden:   Zurück-Taste am Gamepad (Back/Select/View)
    /// Sind alle beigetretenen Spieler bereit, startet das Spiel nach kurzem Countdown
    /// – das ist der einzige Weg zur Weltkarte. Ohne beigetretene Spieler führt Zurück ins Hauptmenü.
    /// Die Welt (Seed) wird danach auf der Kartenseite gewählt (SpawnSelect).
    ///
    /// Wählen mehrere denselben Charakter, bekommt jede weitere Instanz (in Spielerreihenfolge)
    /// automatisch die nächste Variante (Tint + Variantenname).
    /// </summary>
    public partial class CharacterSelect : Control
    {
        private const double StartCountdown = 3.0;
        private const float  PortraitSize   = 104f;

        private Label         _playerHint;
        private Label         _joinHint;
        private HBoxContainer _portraitRow;
        private HBoxContainer _cardRow;

        /// <summary>Zustand eines beigetretenen Spielers (Index = Spieler-Slot).</summary>
        private sealed class Picker
        {
            public int  Cursor; // Index in _ids
            public bool Ready;
            public string Weapon; // legendäre Waffe (null = keine), wählbar per Hoch/Runter, wenn bereit
            public bool   Details; // Info-Taste: volle Beschreibung statt der kompakten Karte
        }
        private readonly Picker[] _pickers = new Picker[PlayerInputManager.MaxPlayers];

        // Alle Charaktere in Reihenfolge; gesperrte werden beim Navigieren übersprungen
        private readonly List<string> _ids      = new();
        private readonly List<bool>   _unlocked = new();
        private readonly Dictionary<string, PanelContainer> _frames = new();
        private readonly Dictionary<string, HBoxContainer>  _tags   = new();

        // Karte je Spieler-Slot (ScrollContainer für den rechten Stick)
        private readonly ScrollContainer[] _cardScroll = new ScrollContainer[PlayerInputManager.MaxPlayers];

        private double _countdown = -1; // < 0 = kein Countdown

        // Fortsetzen-Modus: Charaktere stehen fest (Spielstand), Spieler ordnen nur ihre Geräte zu
        private List<PlayerSelection> _resume;
        private bool IsResume => _resume != null;

        private static PlayerInputManager Input_ => PlayerInputManager.Instance;

        public override void _Ready()
        {
            // Obelisk-Hintergrund und gemeinsamer Menü-Stil
            MenuStyle.Apply(this, MenuBackground.Layout.Dimmed);

            var root = new VBoxContainer
            {
                AnchorRight = 1f, AnchorBottom = 1f,
                OffsetLeft = 18f, OffsetRight = -18f, OffsetTop = 10f, OffsetBottom = -10f,
            };
            root.AddThemeConstantOverride("separation", 8);
            AddChild(root);

            _playerHint = new Label { HorizontalAlignment = HorizontalAlignment.Center };
            _playerHint.AddThemeFontSizeOverride("font_size", 18);
            root.AddChild(_playerHint);
            _portraitRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            _portraitRow.AddThemeConstantOverride("separation", 16);
            root.AddChild(_portraitRow);

            _cardRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, SizeFlagsVertical = SizeFlags.ExpandFill };
            _cardRow.AddThemeConstantOverride("separation", 10);
            root.AddChild(_cardRow);

            // Steuerungshinweise am unteren Rand (keine Start-/Zurück-Buttons: Start nur per Countdown)
            _joinHint = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            _joinHint.AddThemeFontSizeOverride("font_size", 12);
            _joinHint.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.75f));
            root.AddChild(_joinHint);

            var state = GetNodeOrNull<GameState>("/root/GameState");
            if (state?.ResumeData != null)
                _resume = new List<PlayerSelection>(state.PlayerSelections);

            Input_?.ClearForSelection(); // alle treten neu bei
            BuildPortraits();
            RefreshUi();
        }

        // ─── Eingabe ─────────────────────────────────────────────────────

        public override void _Input(InputEvent @event)
        {
            var input = Input_;
            if (input == null || @event is InputEventMouse) return; // Maus: über die Buttons

            if (@event is InputEventJoypadButton or InputEventJoypadMotion)
                GetViewport().SetInputAsHandled(); // keine GUI-Fokus-Navigation

            // Gamepad: Start meldet an, Zurück (Back/Select/View) meldet ab
            if (@event is InputEventJoypadButton { Pressed: true } jb && !jb.IsEcho()
                && jb.ButtonIndex is JoyButton.Start or JoyButton.Back)
            {
                int padSlot = input.GetSlotForEvent(@event);
                if (jb.ButtonIndex == JoyButton.Start)
                {
                    if (padSlot < 0) { int joined = input.JoinFromEvent(@event); if (joined >= 0) OnJoined(joined); }
                }
                else if (padSlot >= 0 && _pickers[padSlot] != null) LeavePlayer(padSlot);
                else if (JoinedCount == 0) BackToMainMenu();
                return;
            }

            // Info-Taste: eigene Karte zwischen kompakt und ausführlich umschalten
            if (PlayerInputManager.IsInfoEvent(@event))
            {
                int infoSlot = input.GetSlotForEvent(@event);
                if (infoSlot >= 0 && _pickers[infoSlot] != null)
                {
                    GetViewport().SetInputAsHandled();
                    _pickers[infoSlot].Details = !_pickers[infoSlot].Details;
                    RefreshUi();
                    return;
                }
            }

            var action = input.ReadMenuAction(@event);
            if (action == PlayerInputManager.MenuAction.None) return;
            GetViewport().SetInputAsHandled();

            int slot = input.GetSlotForEvent(@event);
            if (slot < 0)
            {
                bool pad = @event is InputEventJoypadButton or InputEventJoypadMotion;
                // Tastatur: Leertaste/Enter meldet an (Gamepads nur per Start)
                if (action == PlayerInputManager.MenuAction.Confirm && !pad)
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

            HandlePlayerAction(slot, action, @event is InputEventKey);
        }

        private void BackToMainMenu()
        {
            var state = GetNodeOrNull<GameState>("/root/GameState");
            if (state != null) state.ResumeData = null;
            Input_?.ResetToSolo();
            GetTree().ChangeSceneToFile("res://Scenes/UI/MainMenu.tscn");
        }

        private void HandlePlayerAction(int slot, PlayerInputManager.MenuAction action, bool keyboard)
        {
            var picker = _pickers[slot];
            if (picker == null) return;

            switch (action)
            {
                case PlayerInputManager.MenuAction.Confirm:
                    // Nur „bereit“ – losgehen tut es ausschließlich über den Countdown
                    if (picker.Ready) return;
                    picker.Ready  = true;
                    picker.Weapon = GetNodeOrNull<SaveSystem>("/root/SaveSystem")?.GetEquippedWeapon(_ids[picker.Cursor]);
                    break;

                case PlayerInputManager.MenuAction.Cancel:
                    if (picker.Ready && !IsResume) picker.Ready = false;
                    else if (keyboard) { LeavePlayer(slot); return; } // Tastatur hat keine Zurück-Taste
                    else return;                                      // Gamepad: abmelden nur mit Zurück
                    break;

                default:
                    if (picker.Ready && !IsResume && action is PlayerInputManager.MenuAction.Up or PlayerInputManager.MenuAction.Down)
                    {
                        CycleWeapon(picker, action == PlayerInputManager.MenuAction.Down ? 1 : -1);
                        break;
                    }
                    if (picker.Ready || IsResume) return; // bereit bzw. Spielstand = Cursor eingerastet
                    MoveCursor(picker, action);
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
                RefreshUi();
                return;
            }

            // Spieler starten verteilt, damit die Cursor nicht übereinander liegen
            var free = new List<int>();
            for (int i = 0; i < _ids.Count; i++)
                if (_unlocked[i]) free.Add(i);
            _pickers[slot] = new Picker { Cursor = free.Count > 0 ? free[slot % free.Count] : 0 };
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

        /// <summary>Schritt in der Porträtreihe (links/rechts); gesperrte Charaktere werden übersprungen.</summary>
        private void MoveCursor(Picker picker, PlayerInputManager.MenuAction action)
        {
            int step = action switch
            {
                PlayerInputManager.MenuAction.Left  => -1,
                PlayerInputManager.MenuAction.Right => 1,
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
            // Rechter Stick: jeder Spieler scrollt seine eigene Karte
            var input = Input_;
            if (input != null)
                for (int i = 0; i < _cardScroll.Length; i++)
                    if (_pickers[i] != null && _cardScroll[i] != null && IsInstanceValid(_cardScroll[i]))
                        MenuScroll.Apply(_cardScroll[i], input.MenuScrollStick(i), delta);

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
                var list = new List<PlayerSelection>();
                for (int i = 0; i < _pickers.Length; i++)
                    if (_pickers[i] != null)
                        list.Add(new PlayerSelection(_ids[_pickers[i].Cursor], VariantFor(i), i, _pickers[i].Weapon));
                GetNodeOrNull<GameState>("/root/GameState")?.SetSelections(list);
            }
            // Fortsetzen: Auswahl und Seed hat das Hauptmenü bereits aus dem Spielstand gesetzt

            SetProcess(false);
            // Neue Runde: erst Welt und Startpunkt auf der Karte wählen. Fortsetzen: direkt ins Spiel.
            GetTree().ChangeSceneToFile(IsResume ? "res://Scenes/World/GameWorld.tscn" : "res://Scenes/UI/SpawnSelect.tscn");
        }

        // ─── Porträtreihe ────────────────────────────────────────────────

        private void BuildPortraits()
        {
            foreach (Node child in _portraitRow.GetChildren())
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
                tile.AddThemeConstantOverride("separation", 2);
                // Rahmen um das Porträt: zeigt, welche Spieler-Cursor hier stehen
                var frame = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
                var btn  = new TextureButton
                {
                    IgnoreTextureSize = true,
                    StretchMode       = TextureButton.StretchModeEnum.KeepAspectCentered,
                    CustomMinimumSize = new Vector2(PortraitSize, PortraitSize),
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
                    CustomMinimumSize   = new Vector2(PortraitSize + 10, 0),
                    ClipText            = true,
                };
                label.AddThemeFontSizeOverride("font_size", 13);

                // Spieler-Marken unter dem Porträt (P1, P2 ✓, …) – feste Höhe, damit nichts springt
                var tags = new HBoxContainer
                {
                    Alignment         = BoxContainer.AlignmentMode.Center,
                    CustomMinimumSize = new Vector2(0, 18),
                    MouseFilter       = MouseFilterEnum.Ignore,
                };
                tags.AddThemeConstantOverride("separation", 5);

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
                _portraitRow.AddChild(tile);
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
            if (slot < 0 || _pickers[slot] == null || _pickers[slot].Ready || IsResume) return;
            if (_pickers[slot].Cursor == index) return;
            _pickers[slot].Cursor = index;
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
            else
            {
                picker.Cursor = index;
                picker.Ready  = true;
                picker.Weapon = GetNodeOrNull<SaveSystem>("/root/SaveSystem")?.GetEquippedWeapon(_ids[index]);
            }
            RefreshUi();
        }

        // ─── UI-Updates ───────────────────────────────────────────────────

        private void RefreshUi()
        {
            // Countdown läuft nur, solange alle bereit sind
            if (AllReady) { if (_countdown < 0) _countdown = StartCountdown; }
            else _countdown = -1;

            UpdatePlayerHint();
            UpdateFrames();
            UpdateCards();
            string back = JoinedCount == 0 ? "   ·   Hauptmenü: B · Esc" : "";
            if (IsResume)
                _joinHint.Text = "Spielstand fortsetzen – Gamepad: Start meldet an, Zurück meldet ab   ·   " +
                                 "Tastatur: Leertaste (WASD) · Enter (Pfeile) meldet an, Esc · Rücktaste ab   " +
                                 "(Reihenfolge P1, P2, …)" + back;
            else
                _joinHint.Text = "Gamepad: Start anmelden · A bereit · B nicht mehr bereit · Zurück abmelden · ▲▼ Waffe · rechter Stick scrollt die eigene Karte\n" +
                                 "Tastatur: Leertaste (WASD) / Enter (Pfeile) anmelden und bereit · Esc / Rücktaste zurück bzw. abmelden   ·   " +
                                 "Sind alle bereit, geht es nach 3 Sekunden zur Weltkarte" + back +
                                 (SessionSave.Exists ? "\nHinweis: Ein neues Spiel ersetzt den gespeicherten Spielstand." : "");
        }

        private void UpdatePlayerHint()
        {
            Color color = Colors.White;
            string text;
            if (IsResume && !AllReady)
                text = $"Fortsetzen: {JoinedCount} von {_resume.Count} Spielern angemeldet …";
            else if (JoinedCount == 0)
                text = "Drückt Start am Gamepad, Leertaste oder Enter, um beizutreten";
            else if (AllReady)
                text = $"Alle bereit – weiter zur Weltkarte in {Mathf.CeilToInt(_countdown)} …";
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

        // ─── Spielerkarten ────────────────────────────────────────────────

        /// <summary>Breite einer belegten Karte: je mehr Spieler, desto schmaler (passt in 1152 px).</summary>
        private float CardWidth(int joined) => joined <= 1 ? 520f : joined == 2 ? 400f : 264f;
        private const float EmptyCardWidth = 150f;

        private void UpdateCards()
        {
            // Scrollstand je Spieler über den Neuaufbau retten, solange sich der Held nicht ändert
            var keep = new (string Id, int Scroll)[_cardScroll.Length];
            for (int i = 0; i < _cardScroll.Length; i++)
                if (_cardScroll[i] != null && IsInstanceValid(_cardScroll[i]))
                    keep[i] = ((string)_cardScroll[i].GetMeta("hero", ""), _cardScroll[i].ScrollVertical);

            foreach (Node child in _cardRow.GetChildren()) { _cardRow.RemoveChild(child); child.QueueFree(); }
            System.Array.Clear(_cardScroll);

            int joined = Mathf.Max(JoinedCount, IsResume ? _resume.Count : 0);
            for (int i = 0; i < PlayerInputManager.MaxPlayers; i++)
            {
                var p = _pickers[i];
                Control card = p != null ? PlayerCard(i, p, CardWidth(joined)) : EmptyCard(i);
                _cardRow.AddChild(card);
                if (_cardScroll[i] != null && keep[i].Id == _ids[p.Cursor])
                {
                    var sc = _cardScroll[i]; int v = keep[i].Scroll;
                    Callable.From(() => { if (IsInstanceValid(sc)) sc.ScrollVertical = v; }).CallDeferred();
                }
            }
        }

        private static PanelContainer CardFrame(Color color, float width, bool strong)
        {
            var panel = new PanelContainer { CustomMinimumSize = new Vector2(width, 0) };
            var style = MenuStyle.WindowBox(color);
            style.ContentMarginLeft = style.ContentMarginRight = 10;
            style.ContentMarginTop = style.ContentMarginBottom = 8;
            if (strong) { style.SetBorderWidthAll(3); style.BorderWidthLeft = 6; }
            panel.AddThemeStyleboxOverride("panel", style);
            return panel;
        }

        private Control EmptyCard(int slot)
        {
            Color c = CoopCamera.GetPlayerColor(slot);
            var panel = CardFrame(new Color(c, 0.5f), EmptyCardWidth, false);
            panel.Modulate = new Color(1f, 1f, 1f, 0.55f);
            var box = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            panel.AddChild(box);
            var title = new Label { Text = $"P{slot + 1}", HorizontalAlignment = HorizontalAlignment.Center };
            title.AddThemeFontSizeOverride("font_size", 20);
            title.AddThemeColorOverride("font_color", c);
            box.AddChild(title);

            string sub;
            if (IsResume && slot >= _resume.Count) sub = "nicht im Spielstand";
            else if (IsResume)
            {
                var data = CharacterDatabase.All.TryGetValue(_resume[slot].CharacterId, out var cd) ? cd : null;
                sub = $"{data?.GetVariantName(_resume[slot].VariantIndex) ?? _resume[slot].CharacterId}\nStart zum Anmelden";
            }
            else sub = "frei\nStart · Leertaste · Enter\nzum Beitreten";
            var l = new Label { Text = sub, HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            l.AddThemeFontSizeOverride("font_size", 12);
            box.AddChild(l);
            return panel;
        }

        private Control PlayerCard(int slot, Picker p, float width)
        {
            string id = _ids[p.Cursor];
            var data = CharacterDatabase.All[id];
            Color pc = CoopCamera.GetPlayerColor(slot);
            bool narrow = width < 300f;

            var panel = CardFrame(pc, width, p.Ready);
            var box = new VBoxContainer();
            box.AddThemeConstantOverride("separation", 4);
            panel.AddChild(box);

            // Kopf: Spieler, Gerät, Status
            var head = new HBoxContainer();
            head.AddThemeConstantOverride("separation", 6);
            box.AddChild(head);
            var who = new Label { Text = $"P{slot + 1}" };
            who.AddThemeFontSizeOverride("font_size", 18);
            who.AddThemeColorOverride("font_color", pc);
            head.AddChild(who);
            var device = new Label { Text = Input_?.GetDeviceLabel(slot) ?? "", SizeFlagsHorizontal = SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center, ClipText = true };
            device.AddThemeFontSizeOverride("font_size", 11);
            device.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.6f));
            head.AddChild(device);
            var status = new Label { Text = p.Ready ? "✓ bereit" : "wählt …", VerticalAlignment = VerticalAlignment.Center };
            status.AddThemeFontSizeOverride("font_size", 13);
            status.AddThemeColorOverride("font_color", p.Ready ? pc.Lerp(Colors.White, 0.3f) : new Color(MenuStyle.TextNormal, 0.7f));
            head.AddChild(status);

            // Held: Porträt + Name, Rolle, Element
            var hero = new HBoxContainer();
            hero.AddThemeConstantOverride("separation", 8);
            box.AddChild(hero);
            if (ResourceLoader.Exists(data.PortraitPath))
                hero.AddChild(new TextureRect
                {
                    Texture = GD.Load<Texture2D>(data.PortraitPath), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, CustomMinimumSize = new Vector2(52, 52),
                    TextureFilter = TextureFilterEnum.LinearWithMipmaps, Modulate = CharacterData.GetVariantTint(VariantFor(slot)),
                });
            var names = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
            names.AddThemeConstantOverride("separation", 0);
            hero.AddChild(names);
            var name = new Label { Text = data.GetVariantName(VariantFor(slot)), AutowrapMode = TextServer.AutowrapMode.WordSmart };
            name.AddThemeFontSizeOverride("font_size", narrow ? 15 : 18);
            name.AddThemeColorOverride("font_color", MenuStyle.TitleColor);
            names.AddChild(name);
            var role = new Label { Text = $"{data.Role}  ·  {data.Element.ToGerman()}" };
            role.AddThemeFontSizeOverride("font_size", 12);
            role.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.75f));
            names.AddChild(role);

            // Das Attribut, mit dem der Schaden wächst – das Wichtigste aus den Werten
            var pool = Abilities.AbilityCatalog.CreatePool(id, p.Weapon);
            StatAttribute? scaling = pool.Count > 0 ? pool[0].ScalingAttribute : null;
            if (scaling is StatAttribute sa)
            {
                var grows = new Label { Text = $"★ Schaden wächst mit {sa.ToGerman()}" };
                grows.AddThemeFontSizeOverride("font_size", 11);
                grows.AddThemeColorOverride("font_color", ItemInfo.AttributeColor(sa));
                names.AddChild(grows);
            }

            // Ausführlich (Info-Taste): alle Grundwerte
            if (p.Details)
            {
                var stats = new GridContainer { Columns = narrow ? 3 : 6 };
                stats.AddThemeConstantOverride("h_separation", 4);
                stats.AddThemeConstantOverride("v_separation", 2);
                foreach (StatAttribute a in System.Enum.GetValues(typeof(StatAttribute)))
                    stats.AddChild(StatCell(a, data.BaseStats.Get(a), a == scaling));
                box.AddChild(stats);
            }

            // Waffe (nur, wenn eine für diesen Charakter geschmiedet ist)
            if (WeaponOptions(id).Count > 1)
            {
                var w = Legendary.LegendaryCatalog.Weapon(p.Weapon);
                var weapon = new Label
                {
                    Text = (w != null ? $"⚔ {w.Name}" : "⚔ ohne Waffe") + (p.Ready && !IsResume ? "   (▲▼ wechseln)" : ""),
                    AutowrapMode = TextServer.AutowrapMode.WordSmart,
                };
                weapon.AddThemeFontSizeOverride("font_size", 12);
                weapon.AddThemeColorOverride("font_color", w?.Accent.Lerp(Colors.White, 0.35f) ?? new Color(1f, 1f, 1f, 0.6f));
                box.AddChild(weapon);
            }

            // Kampfstil und Beschreibung: scrollbar (rechter Stick des Spielers)
            var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
            scroll.SetMeta("hero", id);
            box.AddChild(scroll);
            _cardScroll[slot] = scroll;
            var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            text.AddThemeConstantOverride("separation", 6);
            scroll.AddChild(text);
            var combat = new Label
            {
                Text = p.Details ? CombatInfo(id, p.Weapon) : CombatSummary(id, p.Weapon),
                AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            combat.AddThemeFontSizeOverride("font_size", 11);
            combat.AddThemeColorOverride("font_color", CardText);
            text.AddChild(combat);
            if (p.Details)
            {
                var desc = new Label { Text = data.Description, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };
                desc.AddThemeFontSizeOverride("font_size", 11);
                desc.AddThemeColorOverride("font_color", CardText);
                text.AddChild(desc);
            }

            // Dezenter Hinweis auf die Info-Taste
            var hint = new Label { Text = $"[{Input_?.InfoLabel(slot) ?? "X"}] " + (p.Details ? "weniger" : "Details"), HorizontalAlignment = HorizontalAlignment.Right };
            hint.AddThemeFontSizeOverride("font_size", 10);
            hint.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.45f));
            box.AddChild(hint);
            return panel;
        }

        /// <summary>Kompakte Karte: nur die Namen von Startattacke, Merkmal und Ausweichen.</summary>
        private static string CombatSummary(string id, string weaponId)
        {
            var pool  = Abilities.AbilityCatalog.CreatePool(id, weaponId);
            var trait = Abilities.CharacterTrait.Create(id);
            var dodge = Abilities.DodgeMove.StyleOf(id);
            if (pool.Count == 0) return "";
            return $"Start: {pool[0].Name}" +
                   (trait != null ? $"   ·   Merkmal: {trait.Name}" : "") +
                   $"\nAusweichen: {dodge.Name}";
        }

        /// <summary>Einheitliche Schriftfarbe der Kartentexte.</summary>
        private static Color CardText => new(MenuStyle.TextNormal, 0.85f);

        /// <summary>
        /// Ein Wert der Karte (Kürzel + Zahl). Das Schadensattribut des Helden bekommt einen
        /// farbigen Rahmen, einen getönten Hintergrund und ein ★.
        /// </summary>
        private static Control StatCell(StatAttribute a, int value, bool scaling)
        {
            Color c = ItemInfo.AttributeColor(a);
            var cell = new PanelContainer { MouseFilter = MouseFilterEnum.Pass };
            var sb = new StyleBoxFlat
            {
                BgColor = scaling ? new Color(c, 0.22f) : new Color(0, 0, 0, 0),
                ContentMarginLeft = 4, ContentMarginRight = 4, ContentMarginTop = 0, ContentMarginBottom = 0,
            };
            if (scaling) { sb.SetBorderWidthAll(1); sb.BorderColor = c; sb.SetCornerRadiusAll(3); }
            cell.AddThemeStyleboxOverride("panel", sb);
            cell.TooltipText = scaling ? $"{a.ToGerman()} – der Schaden dieses Helden wächst damit" : a.ToGerman();

            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 4);
            cell.AddChild(row);
            var k = new Label { Text = (scaling ? "★" : "") + ItemInfo.Short(a) };
            k.AddThemeFontSizeOverride("font_size", 11);
            k.AddThemeColorOverride("font_color", scaling ? c : CardText);
            row.AddChild(k);
            var v = new Label { Text = value.ToString() };
            v.AddThemeFontSizeOverride("font_size", 11);
            v.AddThemeColorOverride("font_color", scaling ? Colors.White : CardText);
            row.AddChild(v);
            return cell;
        }

        private static string CombatInfo(string id, string weaponId)
        {
            var pool  = Abilities.AbilityCatalog.CreatePool(id, weaponId);
            var weapon = Legendary.LegendaryCatalog.Weapon(weaponId);
            var trait = Abilities.CharacterTrait.Create(id);
            var dodge = Abilities.DodgeMove.StyleOf(id);
            if (pool.Count == 0) return "";

            var starter = pool[0];
            return
                $"Startattacke: {starter.Name} – {starter.Description}" +
                (trait != null ? $"\nMerkmal „{trait.Name}“: {trait.Description}" : "") +
                $"\nAusweichen: {dodge.Name} – {dodge.Description} Abklingzeit {dodge.BaseCooldown:0} s." +
                (weapon != null ? $"\nWaffe: {weapon.FullName} – {string.Join(" ", weapon.BonusTexts)}" : "");
        }
    }
}
