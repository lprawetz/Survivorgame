using Godot;
using System.Collections.Generic;
using SurvivorGame.Core;

namespace SurvivorGame.UI.Menus
{
    /// <summary>
    /// Kartenbildschirm zwischen Charakterauswahl und Spielstart.
    ///
    /// Zeigt alles, was in dieser Welt (Seed) schon aufgedeckt wurde, und lässt den Startpunkt
    /// wählen: den zentralen Spawn oder ein bereits entdecktes Dorf. Legendäre Schmieden sind
    /// eingezeichnet, aber kein Startpunkt – man muss zu ihnen reisen.
    ///
    /// Steuerung wie im Skilltree (jedes beigetretene Gerät):
    ///   • Normal: Stick/D-Pad/WASD/Pfeile springen zum nächsten Startpunkt in dieser Richtung,
    ///     LB/RB · Q/E gehen die Liste durch, A/Enter startet, B/Esc zurück.
    ///   • Flugmodus (Y / F / Tab, rechter Stick oder Maus ziehen): frei über die Karte fliegen;
    ///     die Bildmitte ist der Cursor. A/Enter rastet auf dem Startpunkt darunter ein,
    ///     Y / F / B beendet den Flug (rastet auf dem nächsten Startpunkt ein).
    ///   • Immer: LT/RT · +/− · Mausrad = Zoom. Maus: Klick wählt, Klick auf den gewählten = starten.
    /// </summary>
    public partial class SpawnSelect : Control
    {
        public sealed class Option
        {
            public string   Name;
            public string   Detail;
            public Vector2  WorldPos;   // Markierung auf der Karte
            public Vector2? Spawn;      // null = zentraler Spawn (GameWorld sucht den Platz selbst)
            /// <summary>Karte in der Runde: Spielerposition (Punkt in Spielerfarbe) statt Startpunkt-Symbol.</summary>
            public Color?   PlayerColor;
            /// <summary>Ort hat sein Symbol schon (Schmiede, Turm, Hort): nur Auswahlring und Name.</summary>
            public bool     NoIcon;
        }

        private readonly List<Option> _options = new();
        private int _selected;

        private WorldAtlas   _atlas;
        private SpawnMapView _view;
        private Label        _nameLabel;
        private Label        _detailLabel;
        private Label        _hint;
        private bool         _leaving;

        private static PlayerInputManager Input_ => PlayerInputManager.Instance;

        public override void _Ready()
        {
            MenuStyle.Apply(this, MenuBackground.Layout.Dimmed);

            var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            NameNewWorld(save?.GetOrCreateWorldSeed() ?? 0);
            _atlas = WorldAtlas.For(save?.GetOrCreateWorldSeed() ?? 0);
            BuildOptions();

            var title = new Label
            {
                Text = "Welt und Startpunkt wählen",
                HorizontalAlignment = HorizontalAlignment.Center,
                AnchorRight = 1f, OffsetTop = 14f, OffsetBottom = 56f,
            };
            MenuStyle.StyleTitle(title, 30);
            AddChild(title);

            _seedLabel = new Label
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                AnchorRight = 1f, OffsetTop = 54f, OffsetBottom = 74f,
            };
            MenuStyle.StyleOutlined(_seedLabel, 12, new Color(MenuStyle.TextNormal, 0.7f));
            AddChild(_seedLabel);
            UpdateSeedLabel();

            BuildWorldPanel();

            var frame = new Panel
            {
                AnchorRight = 1f, AnchorBottom = 1f,
                OffsetLeft = MapLeft, OffsetRight = -40f, OffsetTop = 82f, OffsetBottom = -146f,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            frame.AddThemeStyleboxOverride("panel", MenuStyle.WindowBox());
            AddChild(frame);

            _view = new SpawnMapView
            {
                AnchorRight = 1f, AnchorBottom = 1f,
                OffsetLeft = MapLeft + 6f, OffsetRight = -46f, OffsetTop = 88f, OffsetBottom = -152f,
                Atlas = _atlas, Options = _options,
            };
            _view.OptionClicked += i => { if (i == _selected && !_view.Flight) StartRun(); else { SetFlight(false, snap: false); Select(i); } };
            _view.DragStarted += () => SetFlight(true);
            _view.OptionActivated += i => { Select(i); StartRun(); };
            AddChild(_view);

            // Glossar der Kartensymbole unter der Karte
            AddChild(new SpawnMapLegend
            {
                AnchorTop = 1f, AnchorBottom = 1f, AnchorRight = 1f,
                OffsetLeft = 46f, OffsetRight = -46f, OffsetTop = -144f, OffsetBottom = -110f,
            });

            var bottom = new VBoxContainer
            {
                AnchorTop = 1f, AnchorBottom = 1f, AnchorRight = 1f,
                OffsetTop = -104f, OffsetBottom = -8f,
                Alignment = BoxContainer.AlignmentMode.Center,
            };
            bottom.AddThemeConstantOverride("separation", 2);
            AddChild(bottom);

            _nameLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
            MenuStyle.StyleTitle(_nameLabel, 24);
            bottom.AddChild(_nameLabel);

            _detailLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
            MenuStyle.StyleOutlined(_detailLabel, 13, MenuStyle.TextNormal);
            bottom.AddChild(_detailLabel);

            _hint = new Label { HorizontalAlignment = HorizontalAlignment.Center };
            MenuStyle.StyleOutlined(_hint, 11, new Color(MenuStyle.TextNormal, 0.65f));
            bottom.AddChild(_hint);
            RefreshHint();

            Select(Mathf.Clamp(_lastSelected, 0, _options.Count - 1), instant: true);
            Callable.From(_view.FitAll).CallDeferred(); // Übersicht, sobald die Größe feststeht
        }

        /// <summary>Zuletzt gewählter Startpunkt (innerhalb einer Spielsitzung).</summary>
        private static int _lastSelected;

        // ─── Weltwahl (linke Spalte) ──────────────────────────────────────
        // Gespeicherte Welten (WorldList) zum Auswählen, darunter „Neue Welt“. Erstellen, Umbenennen und Löschen öffnen ein
        // Fenster (WorldDialog). Die Karte rechts zeigt immer die gewählte Welt. Gamepad/Tastatur: X / R wechselt in die Liste,
        // ▲▼ wählt, A / Enter übernimmt, Y / F benennt um, LB / Entf löscht, B / Esc zurück zur Karte.

        private const float WorldPanelWidth = 250f;
        private const float MapLeft = 40f + WorldPanelWidth + 12f;

        private Label         _seedLabel;
        private VBoxContainer _worldBox;
        private WorldDialog   _dialog;
        private readonly List<WorldList.Entry> _worlds = new();
        private readonly List<Button>          _worldButtons = new(); // Welten + „Neue Welt“
        private readonly List<Control>         _worldKeyCaps = new(); // Tasten gelten nur im Weltwahl-Modus
        private bool _worldMode;
        private int  _worldCursor;

        private int CurrentSeed => GetNodeOrNull<SaveSystem>("/root/SaveSystem")?.WorldSeed ?? _atlas.Seed;

        private void UpdateSeedLabel()
        {
            string name = _worlds.Find(w => w.Seed == _atlas.Seed)?.Label ?? _atlas.Seed.ToString();
            string seed = name == _atlas.Seed.ToString() ? "" : $"  ·  Seed {_atlas.Seed}";
            _seedLabel.Text = $"„{name}“{seed}  ·  {_atlas.Villages.Count} Dörfer  ·  {_atlas.Forges.Count} Legendäre Schmieden  ·  {_atlas.Lairs.Count} Horte  ·  {_atlas.Towers.Count} Türme entdeckt";
        }

        private void BuildWorldPanel()
        {
            var panel = new PanelContainer
            {
                AnchorBottom = 1f,
                OffsetLeft = 40f, OffsetRight = 40f + WorldPanelWidth, OffsetTop = 82f, OffsetBottom = -146f,
            };
            panel.AddThemeStyleboxOverride("panel", MenuStyle.WindowBox());
            AddChild(panel);
            var col = new VBoxContainer();
            col.AddThemeConstantOverride("separation", 6);
            panel.AddChild(col);

            var head = new HBoxContainer();
            head.AddChild(new Label { Text = "Welten", SizeFlagsHorizontal = SizeFlags.ExpandFill });
            MenuStyle.StyleTitle((Label)head.GetChild(0), 18);
            head.AddChild(MenuKeys.KeyCap("X / R", 11));
            col.AddChild(head);

            var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
            col.AddChild(scroll);
            _worldBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _worldBox.AddThemeConstantOverride("separation", 4);
            scroll.AddChild(_worldBox);

            col.AddChild(MenuStyle.Divider(WorldPanelWidth - 30f));
            // Beide gelten für die markierte Welt (Weltwahl-Modus), sonst für die angezeigte
            foreach (var b in new[] { MenuKeys.KeyButton("Umbenennen", "Y / F", OpenRename, 0f, 13), MenuKeys.KeyButton("Löschen", "LB / Entf", OpenDelete, 0f, 13) })
            {
                col.AddChild(b);
                _worldKeyCaps.Add(b.GetChild(0).GetChild<Control>(0));
            }

            RebuildWorldList();
        }

        private void RebuildWorldList()
        {
            _worlds.Clear();
            _worlds.AddRange(WorldList.All());
            int cur = CurrentSeed;
            if (cur != 0 && !_worlds.Exists(w => w.Seed == cur))
                _worlds.Insert(0, new WorldList.Entry { Seed = cur, Label = cur.ToString() });

            foreach (Node c in _worldBox.GetChildren()) { _worldBox.RemoveChild(c); c.QueueFree(); }
            _worldButtons.Clear();
            foreach (var w in _worlds)
            {
                var entry = w;
                string sub = entry.HasMap ? "Karte vorhanden" : "unerkundet";
                string ago = WorldList.Ago(entry.LastPlayed);
                var b = new Button
                {
                    Text = $"{entry.Label}\n{sub}{(ago.Length > 0 ? "  ·  " + ago : "")}",
                    Alignment = HorizontalAlignment.Left, FocusMode = FocusModeEnum.None, ClipText = true,
                    ToggleMode = true, ButtonPressed = entry.Seed == _atlas.Seed,
                };
                b.AddThemeFontSizeOverride("font_size", 12);
                b.Pressed += () => { SelectWorld(entry.Seed); SetWorldMode(false); };
                _worldBox.AddChild(b);
                _worldButtons.Add(b);
            }
            var random = new Button { Text = "＋  Neue Welt", Alignment = HorizontalAlignment.Left, FocusMode = FocusModeEnum.None };
            random.AddThemeFontSizeOverride("font_size", 12);
            random.Pressed += OpenCreate;
            _worldBox.AddChild(random);
            _worldButtons.Add(random);
            _worldCursor = Mathf.Clamp(_worlds.FindIndex(w => w.Seed == _atlas.Seed), 0, _worldButtons.Count - 1);
            HighlightWorldCursor();
        }

        /// <summary>Welt, die noch nie eingetragen wurde (allererster Start oder letzte Welt gelöscht), bekommt einen Namen.</summary>
        private static void NameNewWorld(int seed)
        {
            if (seed != 0 && !WorldList.All().Exists(w => w.Seed == seed)) WorldList.Touch(seed, WorldList.SuggestName());
        }

        /// <summary>Welt, für die Umbenennen und Löschen gelten; null = Markierung steht auf „Neue Welt“.</summary>
        private WorldList.Entry TargetWorld() =>
            !_worldMode ? _worlds.Find(w => w.Seed == _atlas.Seed) : _worldCursor < _worlds.Count ? _worlds[_worldCursor] : null;

        private void Open(WorldDialog dialog)
        {
            SetFlight(false, snap: false);
            _dialog = dialog;
            AddChild(dialog);
        }

        private void OpenCreate()
        {
            if (_dialog != null || _leaving) return;
            Open(WorldDialog.Create(WorldList.SuggestName(), (name, text) =>
            {
                int seed = WorldList.ParseSeed(text);
                if (seed == 0) seed = SaveSystem.CreateRandomSeed();
                else if (_worlds.Find(w => w.Seed == seed) is { } old) return $"Eine Welt mit diesem Seed gibt es schon: „{old.Label}“.";
                WorldList.Touch(seed, name);
                SetWorldMode(false);
                ShowWorld(seed);
                return null;
            }, () => _dialog = null));
        }

        private void OpenRename()
        {
            if (_dialog != null || _leaving || TargetWorld() is not { } world) return;
            Open(WorldDialog.Rename(world.Label, (name, _) =>
            {
                WorldList.Rename(world.Seed, name);
                int cursor = _worldCursor;
                RebuildWorldList();
                if (_worldMode) { _worldCursor = cursor; HighlightWorldCursor(); }
                UpdateSeedLabel();
                return null;
            }, () => _dialog = null));
        }

        private void OpenDelete()
        {
            if (_dialog != null || _leaving || TargetWorld() is not { } world) return;
            var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            var lost = new List<string> { "die aufgedeckte Karte mit allen entdeckten Orten" };
            int pieces = save?.ChestCount(world.Seed) ?? 0;
            if (pieces > 0) lost.Add(pieces == 1 ? "1 Bruchstück in den Dorftruhen" : $"{pieces} Bruchstücke in den Dorftruhen");
            if (SessionSave.IsIn(world.Seed)) lost.Add("die gespeicherte Runde („Fortsetzen“ im Hauptmenü)");
            string text = "Das geht verloren:\n" + string.Join("\n", lost.ConvertAll(l => "•  " + l))
                        + "\n\nCharaktere, Skilltrees und fertige Waffen bleiben.\nDas Löschen lässt sich nicht rückgängig machen.";
            Open(WorldDialog.Delete(world.Label, text, (_, _) =>
            {
                if (!WorldList.Delete(world.Seed, save)) return "Die Karte ließ sich nicht löschen. Es wurde nichts verändert.";
                if (world.Seed != _atlas.Seed) { RebuildWorldList(); return null; }
                // Angezeigte Welt gelöscht: weiter mit der zuletzt gespielten, ohne weitere Welten mit einer neuen
                int next = WorldList.All() is { Count: > 0 } left ? left[0].Seed : SaveSystem.CreateRandomSeed();
                NameNewWorld(next);
                ShowWorld(next);
                return null;
            }, () => _dialog = null));
        }

        private void ShowWorld(int seed)
        {
            SelectWorld(seed);
            RebuildWorldList();
            UpdateSeedLabel();
        }

        /// <summary>Welt wechseln: Seed setzen, Atlas laden, Startpunkte und Karte neu aufbauen.</summary>
        private void SelectWorld(int seed)
        {
            if (seed == 0) return;
            GetNodeOrNull<SaveSystem>("/root/SaveSystem")?.SetWorldSeed(seed);
            _atlas = WorldAtlas.For(seed);
            _options.Clear();
            BuildOptions();
            _view.SetAtlas(_atlas, _options);
            _shownOption = -2;
            _lastSelected = 0;
            SetFlight(false, snap: false);
            Select(0, instant: true);
            Callable.From(_view.FitAll).CallDeferred();
            UpdateSeedLabel();
            for (int i = 0; i < _worlds.Count && i < _worldButtons.Count; i++)
                _worldButtons[i].SetPressedNoSignal(_worlds[i].Seed == seed);
        }

        private void SetWorldMode(bool on)
        {
            _worldMode = on;
            if (on) _worldCursor = Mathf.Clamp(_worlds.FindIndex(w => w.Seed == _atlas.Seed), 0, _worldButtons.Count - 1);
            HighlightWorldCursor();
            RefreshHint();
        }

        /// <summary>Markierung in der Weltliste (nur im Weltwahl-Modus sichtbar).</summary>
        private void HighlightWorldCursor()
        {
            foreach (var cap in _worldKeyCaps) cap.Visible = _worldMode;
            for (int i = 0; i < _worldButtons.Count; i++)
            {
                var b = _worldButtons[i];
                if (_worldMode && i == _worldCursor)
                {
                    if (MenuStyle.Theme.GetStylebox("hover", "Button").Duplicate() is StyleBoxFlat box)
                    {
                        box.BorderColor = MenuStyle.Accent;
                        box.SetBorderWidthAll(2);
                        b.AddThemeStyleboxOverride("normal", box);
                        b.AddThemeStyleboxOverride("pressed", box);
                    }
                    b.GetParent()?.GetParent<ScrollContainer>()?.EnsureControlVisible(b);
                }
                else { b.RemoveThemeStyleboxOverride("normal"); b.RemoveThemeStyleboxOverride("pressed"); }
            }
        }

        private void BuildOptions()
        {
            _options.Add(new Option
            {
                Name = "Zentrum der Welt",
                WorldPos = Vector2.Zero,
                Spawn = null,
            });

            var villages = new List<WorldAtlas.Place>(_atlas.Villages);
            villages.Sort((a, b) => a.Position.LengthSquared().CompareTo(b.Position.LengthSquared()));
            foreach (var v in villages)
                _options.Add(new Option
                {
                    Name = v.Name,
                    WorldPos = v.Position,
                    Spawn = v.Position,
                });
        }

        private static string Direction(Vector2 d)
        {
            string[] names = { "Osten", "Südosten", "Süden", "Südwesten", "Westen", "Nordwesten", "Norden", "Nordosten" };
            return names[Mathf.PosMod(Mathf.RoundToInt(d.Angle() / (Mathf.Tau / 8f)), 8)];
        }

        private void Select(int index, bool instant = false)
        {
            if (_options.Count == 0) return;
            _selected = Mathf.PosMod(index, _options.Count);
            _lastSelected = _selected;
            ShowOption(_selected);
            _view.Selected = _selected;
            _view.FocusOn(_options[_selected].WorldPos, instant);
        }

        private int _shownOption = -2;

        private void ShowOption(int index)
        {
            if (index == _shownOption) return;
            _shownOption = index;
            if (index < 0)
            {
                _nameLabel.Text = "Flugmodus";
                _detailLabel.Text = "Einen Startpunkt in die Bildmitte bringen, um ihn zu wählen.";
                return;
            }
            var o = _options[index];
            _nameLabel.Text = _options.Count > 1 ? $"{o.Name}   ({index + 1}/{_options.Count})" : o.Name;
            _detailLabel.Text = o.Detail;
        }

        private void RefreshHint()
        {
            if (_hint == null) return;
            _hint.Text = _worldMode
                ? "WELTWAHL   ·   ▲▼: Welt wählen   ·   A / Enter: übernehmen   ·   Y / F: umbenennen   ·   LB / Entf: löschen   ·   B / Esc · X / R: zurück zur Karte"
                : _view.Flight
                ? "FLUGMODUS   ·   Stick / WASD: fliegen   ·   LT/RT · +/− · Mausrad: Zoom   ·   A / Enter: auf Startpunkt einrasten   ·   Y / F / B: Flug beenden"
                : "Stick / WASD: nächster Startpunkt   ·   LB/RB · Q/E: der Reihe nach   ·   Y / F: Flugmodus   ·   X / R: Welten verwalten   ·   LT/RT · +/−: Zoom   ·   A / Enter: Starten   ·   B / Esc: Zurück";
        }

        /// <summary>Flugmodus an/aus. Beim Beenden auf dem Startpunkt unter der Bildmitte einrasten, sonst dem nächsten.</summary>
        private void SetFlight(bool on, bool snap = true)
        {
            if (_view.Flight == on) return;
            _view.Flight = on;
            if (!on)
            {
                _shownOption = -2;
                if (snap) Select(_view.Hover >= 0 ? _view.Hover : _view.NearestToCamera());
                else ShowOption(_selected);
            }
            RefreshHint();
        }

        /// <summary>Zum Startpunkt, der am besten in diese Richtung liegt (Richtung zählt mehr als Entfernung).</summary>
        private void Step(Vector2 dir)
        {
            if (_options.Count < 2) return;
            Vector2 cur = _options[_selected].WorldPos;
            int best = -1; float bestScore = float.MaxValue;
            for (int i = 0; i < _options.Count; i++)
            {
                if (i == _selected) continue;
                Vector2 d = _options[i].WorldPos - cur;
                float len = d.Length();
                if (len < 1f) continue;
                float dot = (d / len).Dot(dir);
                if (dot < 0.35f) continue;
                float score = len * (2.2f - dot * 1.2f); // seitlich liegende zählen als weiter weg
                if (score < bestScore) { bestScore = score; best = i; }
            }
            if (best >= 0) Select(best);
        }

        // ─── Eingabe ──────────────────────────────────────────────────────

        public override void _Input(InputEvent e)
        {
            if (_leaving || _dialog != null || e is InputEventMouse) return; // Maus: SpawnMapView

            // X / R: Weltwahl an/aus
            if (e is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.X } ||
                e is InputEventKey { Pressed: true, Echo: false } rk && (rk.PhysicalKeycode == Key.R || rk.Keycode == Key.R))
            {
                SetFlight(false, snap: false);
                SetWorldMode(!_worldMode);
                Accept();
                return;
            }
            if (_worldMode)
            {
                if (e is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.Y } ||
                    e is InputEventKey { Pressed: true, Echo: false } fk && (fk.PhysicalKeycode == Key.F || fk.Keycode == Key.F))
                { Accept(); OpenRename(); return; }
                if (e is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.LeftShoulder } ||
                    e is InputEventKey { Pressed: true, Echo: false } dk && (dk.PhysicalKeycode == Key.Delete || dk.Keycode == Key.Delete))
                { Accept(); OpenDelete(); return; }
                var wa = Input_?.ReadMenuAction(e) ?? PlayerInputManager.MenuAction.None;
                if (e is InputEventJoypadButton or InputEventJoypadMotion || wa != PlayerInputManager.MenuAction.None) Accept();
                switch (wa)
                {
                    case PlayerInputManager.MenuAction.Up:   _worldCursor = Mathf.Max(0, _worldCursor - 1); HighlightWorldCursor(); break;
                    case PlayerInputManager.MenuAction.Down: _worldCursor = Mathf.Min(_worldButtons.Count - 1, _worldCursor + 1); HighlightWorldCursor(); break;
                    case PlayerInputManager.MenuAction.Confirm:
                        if (_worldCursor < _worldButtons.Count) _worldButtons[_worldCursor].EmitSignal(BaseButton.SignalName.Pressed);
                        break;
                    case PlayerInputManager.MenuAction.Cancel: SetWorldMode(false); break;
                }
                return;
            }

            // Wie im Skilltree: Y/F/Tab = Flugmodus, LB/RB · Q/E = der Reihe nach (Zoom läuft in _Process)
            if (e is InputEventJoypadButton jb && jb.Pressed)
            {
                switch (jb.ButtonIndex)
                {
                    case JoyButton.Y:             SetFlight(!_view.Flight); Accept(); return;
                    case JoyButton.LeftShoulder:  SetFlight(false, snap: false); Select(_selected - 1); Accept(); return;
                    case JoyButton.RightShoulder: SetFlight(false, snap: false); Select(_selected + 1); Accept(); return;
                }
            }
            if (e is InputEventKey k && k.Pressed && !k.Echo)
            {
                Key code = k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;
                switch (code)
                {
                    case Key.F: case Key.Tab: SetFlight(!_view.Flight); Accept(); return;
                    case Key.Q: SetFlight(false, snap: false); Select(_selected - 1); Accept(); return;
                    case Key.E: SetFlight(false, snap: false); Select(_selected + 1); Accept(); return;
                }
            }

            var action = Input_?.ReadMenuAction(e) ?? PlayerInputManager.MenuAction.None;
            if (e is InputEventJoypadButton or InputEventJoypadMotion || action != PlayerInputManager.MenuAction.None)
                Accept(); // keine GUI-Fokus-Navigation
            if (action == PlayerInputManager.MenuAction.None) return;

            if (_view.Flight)
            {
                // Richtungen fliegen (in _Process); Bestätigen rastet ein, Zurück beendet den Flug
                if (action == PlayerInputManager.MenuAction.Confirm && _view.Hover >= 0) SetFlight(false);
                else if (action == PlayerInputManager.MenuAction.Cancel) SetFlight(false);
                return;
            }

            switch (action)
            {
                case PlayerInputManager.MenuAction.Up:      Step(Vector2.Up); break;
                case PlayerInputManager.MenuAction.Down:    Step(Vector2.Down); break;
                case PlayerInputManager.MenuAction.Left:    Step(Vector2.Left); break;
                case PlayerInputManager.MenuAction.Right:   Step(Vector2.Right); break;
                case PlayerInputManager.MenuAction.Confirm: StartRun(); break;
                case PlayerInputManager.MenuAction.Cancel:  Back(); break;
            }
        }

        private void Accept() => GetViewport().SetInputAsHandled();

        public override void _Process(double delta)
        {
            if (_leaving) return;
            if (_worldMode || _dialog != null) return; // Weltliste bzw. Fenster: Karte ruht
            float dt = (float)delta;

            // Fliegen: im Flugmodus Sticks und Tasten, sonst startet der rechte Stick den Flug
            Vector2 move = Vector2.Zero, right = Vector2.Zero;
            float zoom = 0f;
            foreach (int device in Input.GetConnectedJoypads())
            {
                var l = new Vector2(Input.GetJoyAxis(device, JoyAxis.LeftX), Input.GetJoyAxis(device, JoyAxis.LeftY));
                if (l.Length() > 0.2f) move += l;
                var r = new Vector2(Input.GetJoyAxis(device, JoyAxis.RightX), Input.GetJoyAxis(device, JoyAxis.RightY));
                if (r.Length() > 0.2f) right += r;
                zoom += Input.GetJoyAxis(device, JoyAxis.TriggerRight) - Input.GetJoyAxis(device, JoyAxis.TriggerLeft);
            }
            if (right != Vector2.Zero) SetFlight(true);
            if (_view.Flight)
            {
                move += right;
                if (Input.IsPhysicalKeyPressed(Key.W) || Input.IsPhysicalKeyPressed(Key.Up))    move.Y -= 1f;
                if (Input.IsPhysicalKeyPressed(Key.S) || Input.IsPhysicalKeyPressed(Key.Down))  move.Y += 1f;
                if (Input.IsPhysicalKeyPressed(Key.A) || Input.IsPhysicalKeyPressed(Key.Left))  move.X -= 1f;
                if (Input.IsPhysicalKeyPressed(Key.D) || Input.IsPhysicalKeyPressed(Key.Right)) move.X += 1f;
                if (move.Length() > 1f) move = move.Normalized();
                if (move != Vector2.Zero) _view.PanScreen(move * 640f * dt);
                ShowOption(_view.Hover);
            }

            // Zoom: LT/RT, +/−
            if (Input.IsPhysicalKeyPressed(Key.Equal) || Input.IsPhysicalKeyPressed(Key.KpAdd))      zoom += 1f;
            if (Input.IsPhysicalKeyPressed(Key.Minus) || Input.IsPhysicalKeyPressed(Key.KpSubtract)) zoom -= 1f;
            if (Mathf.Abs(zoom) > 0.15f) _view.ZoomBy(Mathf.Exp(Mathf.Clamp(zoom, -1f, 1f) * 1.6f * dt));
        }

        private void StartRun()
        {
            if (_leaving || _options.Count == 0) return;
            _leaving = true;
            var state = GetNodeOrNull<GameState>("/root/GameState");
            if (state != null) state.SpawnPosition = _options[_selected].Spawn;
            WorldList.Touch(_atlas.Seed); // in die Weltliste, zuletzt gespielt zuerst
            GetTree().ChangeSceneToFile("res://Scenes/World/GameWorld.tscn");
        }

        private void Back()
        {
            if (_leaving) return;
            _leaving = true;
            GetTree().ChangeSceneToFile("res://Scenes/UI/CharacterSelect.tscn");
        }
    }

    /// <summary>
    /// Zoom- und verschiebbare Ansicht der aufgedeckten Welt. Das Kartenbild entsteht einmal
    /// aus dem Fog of War (1 Pixel = 1 Tile) und wird beim Zeichnen nur skaliert.
    /// </summary>
    public partial class SpawnMapView : Control
    {
        private const float TilePx  = 64f;
        private const float MinZoom = 0.25f, MaxZoom = 12f;   // Bildschirmpixel pro Tile

        public WorldAtlas Atlas;
        public List<SpawnSelect.Option> Options;
        public int Selected;

        public event System.Action<int> OptionClicked;
        public event System.Action<int> OptionActivated;
        public event System.Action      DragStarted;

        /// <summary>Flugmodus: die Bildmitte ist der Cursor (wie im Skilltree).</summary>
        public bool Flight;
        /// <summary>Startpunkt unter der Bildmitte im Flugmodus (−1 = keiner).</summary>
        public int  Hover { get; private set; } = -1;

        private ImageTexture _texture;
        private Vector2I     _originTile;     // Tile oben links im Kartenbild
        private Vector2I     _sizeTiles;
        private bool         _empty = true;

        private Vector2 _cam;                 // Kartenmitte in Tiles
        private Vector2 _camTarget;
        private float   _zoom = 3f;
        private float   _time;

        private bool    _dragging;
        private bool    _dragMoved;
        private Vector2 _dragStart;

        private static readonly Color Background = new(0.02f, 0.07f, 0.10f, 0.92f);
        private static readonly Color Outline    = new("1B051C");

        public override void _Ready()
        {
            ClipContents  = true;
            TextureFilter = TextureFilterEnum.Nearest;
            MouseFilter   = MouseFilterEnum.Stop;
            BuildTexture();
        }

        // ─── Kartenbild ───────────────────────────────────────────────────

        /// <summary>Andere Welt anzeigen (Weltwahl): Kartenbild neu erzeugen.</summary>
        public void SetAtlas(WorldAtlas atlas, List<SpawnSelect.Option> options)
        {
            Atlas = atlas;
            Options = options;
            Selected = 0;
            _texture = null;
            BuildTexture();
            QueueRedraw();
        }

        private void BuildTexture()
        {
            if (Atlas == null || Atlas.Fog.Count == 0) { _empty = true; return; }

            int cs = FogOfWar.ChunkTiles;
            Vector2I min = Vector2I.Zero, max = Vector2I.Zero;
            foreach (var key in Atlas.Fog.Keys)
            {
                min = new Vector2I(Mathf.Min(min.X, key.X), Mathf.Min(min.Y, key.Y));
                max = new Vector2I(Mathf.Max(max.X, key.X), Mathf.Max(max.Y, key.Y));
            }
            // Bild nicht größer als die Texturgrenze (sehr weit erkundete Welten)
            const int MaxChunks = 1000; // 16000 Pixel
            if (max.X - min.X + 1 > MaxChunks) { min.X = Mathf.Max(min.X, -MaxChunks / 2); max.X = min.X + MaxChunks - 1; }
            if (max.Y - min.Y + 1 > MaxChunks) { min.Y = Mathf.Max(min.Y, -MaxChunks / 2); max.Y = min.Y + MaxChunks - 1; }

            _originTile = min * cs;
            _sizeTiles  = (max - min + Vector2I.One) * cs;
            int w = _sizeTiles.X, h = _sizeTiles.Y;
            var pixels = new byte[w * h * 4];

            foreach (var (key, data) in Atlas.Fog)
            {
                if (key.X < min.X || key.Y < min.Y || key.X > max.X || key.Y > max.Y) continue;
                int ox = (key.X - min.X) * cs, oy = (key.Y - min.Y) * cs;
                for (int ly = 0; ly < cs; ly++)
                    for (int lx = 0; lx < cs; lx++)
                    {
                        byte[] c = Minimap.BiomeColorBytes(data[ly * cs + lx]);
                        if (c == null) continue;
                        int o = ((oy + ly) * w + ox + lx) * 4;
                        pixels[o] = c[0]; pixels[o + 1] = c[1]; pixels[o + 2] = c[2]; pixels[o + 3] = 255;
                    }
            }

            // Ränder zum Unbekannten etwas abdunkeln – die Küstenlinie des Wissens
            var edged = (byte[])pixels.Clone();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int o = (y * w + x) * 4;
                    if (pixels[o + 3] == 0) continue;
                    bool edge = x == 0 || y == 0 || x == w - 1 || y == h - 1
                             || pixels[o - 4 + 3] == 0 || pixels[o + 4 + 3] == 0
                             || pixels[o - w * 4 + 3] == 0 || pixels[o + w * 4 + 3] == 0;
                    if (!edge) continue;
                    edged[o] = (byte)(pixels[o] * 0.55f); edged[o + 1] = (byte)(pixels[o + 1] * 0.55f); edged[o + 2] = (byte)(pixels[o + 2] * 0.55f);
                }

            var image = Image.CreateFromData(w, h, false, Image.Format.Rgba8, edged);
            _texture = ImageTexture.CreateFromImage(image);
            _empty = false;
        }

        // ─── Kamera ───────────────────────────────────────────────────────

        private static Vector2 WorldToTile(Vector2 world) => world / TilePx;

        private Vector2 TileToScreen(Vector2 tile) => Size / 2f + (tile - _cam) * _zoom;
        private Vector2 ScreenToTile(Vector2 screen) => _cam + (screen - Size / 2f) / _zoom;

        /// <summary>Ganze bekannte Karte einpassen.</summary>
        public void FitAll()
        {
            if (_empty || Size.X < 10f) { _zoom = 3f; return; }
            float fit = Mathf.Min(Size.X / _sizeTiles.X, Size.Y / _sizeTiles.Y) * 0.92f;
            _zoom = Mathf.Clamp(fit, MinZoom, 4f);
            _cam = _camTarget = (Vector2)_originTile + (Vector2)_sizeTiles / 2f;
        }

        public void FocusOn(Vector2 worldPos, bool instant)
        {
            _camTarget = WorldToTile(worldPos);
            if (instant) _cam = _camTarget;
        }

        public void ZoomBy(float factor) => ZoomAt(Size / 2f, factor);

        private void ZoomAt(Vector2 screenPos, float factor)
        {
            Vector2 before = ScreenToTile(screenPos);
            _zoom = Mathf.Clamp(_zoom * factor, MinZoom, MaxZoom);
            Vector2 after = ScreenToTile(screenPos);
            _cam += before - after;          // Punkt unter dem Mauszeiger bleibt stehen
            _camTarget += before - after;
        }

        public void PanScreen(Vector2 screenDelta)
        {
            _cam += screenDelta / _zoom;
            _camTarget = _cam;
        }

        public int NearestToCamera()
        {
            int best = 0; float bestD = float.MaxValue;
            for (int i = 0; i < Options.Count; i++)
            {
                float d = WorldToTile(Options[i].WorldPos).DistanceSquaredTo(_cam);
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        public override void _Process(double delta)
        {
            _time += (float)delta;
            if (!Flight) _cam = _cam.Lerp(_camTarget, 1f - Mathf.Exp(-10f * (float)delta));

            Hover = -1;
            if (Flight)
            {
                float best = 26f;
                for (int i = 0; i < Options.Count; i++)
                {
                    float d = TileToScreen(WorldToTile(Options[i].WorldPos)).DistanceTo(Size / 2f);
                    if (d < best) { best = d; Hover = i; }
                }
            }
            QueueRedraw();
        }

        // ─── Maus ─────────────────────────────────────────────────────────

        public override void _GuiInput(InputEvent e)
        {
            switch (e)
            {
                case InputEventMouseButton mb when mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed:
                    ZoomAt(mb.Position, 1.2f); AcceptEvent(); break;
                case InputEventMouseButton mb when mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed:
                    ZoomAt(mb.Position, 1f / 1.2f); AcceptEvent(); break;

                case InputEventMouseButton mb when mb.ButtonIndex is MouseButton.Left or MouseButton.Right or MouseButton.Middle:
                    if (mb.Pressed)
                    {
                        if (mb.ButtonIndex == MouseButton.Left && mb.DoubleClick)
                        {
                            int hit = OptionAt(mb.Position);
                            if (hit >= 0) OptionActivated?.Invoke(hit);
                        }
                        _dragging = true; _dragMoved = false; _dragStart = mb.Position;
                    }
                    else
                    {
                        if (_dragging && !_dragMoved && mb.ButtonIndex == MouseButton.Left)
                        {
                            int hit = OptionAt(mb.Position);
                            if (hit >= 0) OptionClicked?.Invoke(hit);
                        }
                        _dragging = false;
                    }
                    AcceptEvent();
                    break;

                case InputEventMouseMotion mm when _dragging:
                    if (!_dragMoved && mm.Position.DistanceTo(_dragStart) < 5f) break;
                    if (!_dragMoved) { _dragMoved = true; DragStarted?.Invoke(); }
                    PanScreen(-mm.Relative);
                    AcceptEvent();
                    break;
            }
        }

        private int OptionAt(Vector2 screen)
        {
            int best = -1; float bestD = 22f;
            for (int i = 0; i < Options.Count; i++)
            {
                float d = TileToScreen(WorldToTile(Options[i].WorldPos)).DistanceTo(screen);
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        // ─── Zeichnen ─────────────────────────────────────────────────────

        public override void _Draw()
        {
            DrawRect(new Rect2(Vector2.Zero, Size), Background);
            var font = ThemeDB.FallbackFont;

            if (!_empty && _texture != null)
            {
                Vector2 topLeft = TileToScreen(_originTile);
                DrawTextureRect(_texture, new Rect2(topLeft, (Vector2)_sizeTiles * _zoom), false);
            }
            else
            {
                const string text = "Diese Welt ist noch unerkundet. Alles, was ihr aufdeckt, bleibt auf dieser Karte.";
                var size = font.GetStringSize(text, HorizontalAlignment.Left, -1, 14);
                DrawString(font, new Vector2(Size.X / 2f - size.X / 2f, Size.Y * 0.25f), text, HorizontalAlignment.Left, -1, 14,
                    new Color(MenuStyle.TextNormal, 0.7f));
            }

            float iconScale = Mathf.Clamp(0.9f + _zoom * 0.25f, 1.2f, 2.4f);
            bool showNames = _zoom >= 1.2f;

            // Legendäre Schmieden (kein Startpunkt, nur zur Orientierung)
            foreach (var f in Atlas?.Forges ?? new List<WorldAtlas.Place>())
            {
                Vector2 p = TileToScreen(WorldToTile(f.Position));
                if (!new Rect2(Vector2.Zero, Size).Grow(40f).HasPoint(p)) continue;
                Minimap.DrawForgeIcon(this, p, iconScale, _time);
                if (showNames) DrawLabel(font, p + new Vector2(0, 12f * iconScale + 10f), f.Name, 12, new Color("FDCA3A"));
            }

            // Entdeckte Türme (nur zur Orientierung; in jeder Runde wieder benutzbar)
            foreach (var t in Atlas?.Towers ?? new List<WorldAtlas.Place>())
            {
                Vector2 p = TileToScreen(WorldToTile(t.Position));
                if (!new Rect2(Vector2.Zero, Size).Grow(40f).HasPoint(p)) continue;
                Minimap.DrawTowerIcon(this, p, iconScale, false);
                if (showNames) DrawLabel(font, p + new Vector2(0, 10f * iconScale + 10f), t.Name, 11, new Color(MenuStyle.TextNormal, 0.75f));
            }

            // Horte Legendärer Gegner mit Status
            foreach (var l in Atlas?.Lairs ?? new List<WorldAtlas.Place>())
            {
                Vector2 p = TileToScreen(WorldToTile(l.Position));
                if (!new Rect2(Vector2.Zero, Size).Grow(40f).HasPoint(p)) continue;
                bool defeated = Atlas.IsFoeDefeated(l.Key);
                Minimap.DrawLairIcon(this, p, iconScale, _time, defeated);
                if (!showNames) continue;
                DrawLabel(font, p + new Vector2(0, 12f * iconScale + 10f), l.Name, 12, defeated ? new Color("9D8B7D") : new Color("FF9FA2"));
                int n = Atlas.FoeReturnsIn(l.Key);
                string status = !defeated ? "lauert hier" : n == 1 ? "besiegt · kehrt in 1 Runde zurück" : $"besiegt · kehrt in {n} Runden zurück";
                DrawLabel(font, p + new Vector2(0, 12f * iconScale + 25f), status, 11, new Color(MenuStyle.TextNormal, 0.7f));
            }

            // Startpunkte
            for (int i = 0; i < Options.Count; i++)
            {
                var o = Options[i];
                Vector2 p = TileToScreen(WorldToTile(o.WorldPos));
                if (!new Rect2(Vector2.Zero, Size).Grow(40f).HasPoint(p)) continue;
                bool sel = Flight ? i == Hover : i == Selected;

                if (sel)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(_time * 4f);
                    DrawArc(p, 13f * iconScale + 3f * pulse, 0f, Mathf.Tau, 40, Outline, 4f);
                    DrawArc(p, 13f * iconScale + 3f * pulse, 0f, Mathf.Tau, 40, MenuStyle.Accent, 2f);
                }

                if (o.PlayerColor is Color pc)
                {
                    DrawCircle(p, 6.5f * iconScale * 0.8f, Outline);
                    DrawCircle(p, 5f * iconScale * 0.8f, pc);
                    DrawCircle(p + new Vector2(-1.2f, -1.2f) * iconScale * 0.8f, 1.8f * iconScale * 0.8f, pc.Lightened(0.5f));
                }
                else if (o.NoIcon) { }
                else if (o.Spawn == null) DrawCenterIcon(this, p, iconScale);
                else Minimap.DrawVillageIcon(this, p, iconScale);

                if ((showNames && !o.NoIcon) || sel) // Orte mit eigenem Symbol beschriften sich selbst
                    DrawLabel(font, p + new Vector2(0, -12f * iconScale - 6f), o.Name, sel ? 15 : 12,
                         sel ? MenuStyle.TitleColor : new Color(MenuStyle.TextNormal, 0.85f));
            }

            if (Flight) DrawCrosshair();
            DrawRect(new Rect2(Vector2.Zero, Size), new Color(MenuStyle.Accent, 0.5f), false, 1.5f);
        }

        /// <summary>Fadenkreuz in der Bildmitte (Flugmodus); gold, wenn ein Startpunkt darunter liegt.</summary>
        private void DrawCrosshair()
        {
            Vector2 c = (Size / 2f).Round();
            Color col = Hover >= 0 ? new Color("FDCA3A") : new Color(MenuStyle.TextNormal, 0.85f);
            foreach (var d in new[] { Vector2.Up, Vector2.Down, Vector2.Left, Vector2.Right })
            {
                DrawLine(c + d * 8f, c + d * 20f, Outline, 4f);
                DrawLine(c + d * 8f, c + d * 20f, col, 2f);
            }
            DrawArc(c, 26f, 0f, Mathf.Tau, 40, new Color(col, 0.35f), 1.5f);
        }

        /// <summary>Zentraler Spawn: heller Stern.</summary>
        public static void DrawCenterIcon(CanvasItem c, Vector2 p, float scale)
        {
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float r = (i % 2 == 0 ? 7.5f : 3.2f) * scale;
                pts[i] = p + Vector2.FromAngle(-Mathf.Pi / 2f + Mathf.Tau * i / 10f) * r;
            }
            c.DrawCircle(p, 8.5f * scale, new Color(Outline, 0.7f));
            c.DrawColoredPolygon(pts, new Color("FCF3D9")); // Neutral_7
            var outline = new Vector2[11];
            pts.CopyTo(outline, 0);
            outline[10] = pts[0];
            c.DrawPolyline(outline, Outline, 1.2f);
        }

        private void DrawLabel(Font font, Vector2 center, string text, int size, Color color)
        {
            var s = font.GetStringSize(text, HorizontalAlignment.Left, -1, size);
            var pos = new Vector2(center.X - s.X / 2f, center.Y);
            DrawStringOutline(font, pos, text, HorizontalAlignment.Left, -1, size, 4, Outline);
            DrawString(font, pos, text, HorizontalAlignment.Left, -1, size, color);
        }
    }

    /// <summary>
    /// Glossar unter der Karte: jedes Kartensymbol mit kurzer Erklärung, mittig in einer Zeile.
    /// Nutzt dieselben Zeichenroutinen wie Karte und Minimap, damit die Symbole exakt gleich aussehen.
    /// </summary>
    public partial class SpawnMapLegend : Control
    {
        private const float IconScale = 1.6f;
        private const int   FontSize  = 12;
        private const float IconW     = 30f;   // Platz für das Symbol
        private const float Gap       = 26f;   // Abstand zwischen den Einträgen

        private static readonly Color Outline = new("1B051C");
        private float _time;

        private static readonly (string Text, System.Action<CanvasItem, Vector2, float> Draw)[] Entries =
        {
            ("Zentrum der Welt · Startpunkt", (c, p, t) => SpawnMapView.DrawCenterIcon(c, p, IconScale)),
            ("Dorf · Startpunkt",             (c, p, t) => Minimap.DrawVillageIcon(c, p, IconScale)),
            ("Legendäre Schmiede",            (c, p, t) => Minimap.DrawForgeIcon(c, p, IconScale, t)),
            ("Hort · Gegner lauert",          (c, p, t) => Minimap.DrawLairIcon(c, p, IconScale * 0.85f, t, false)),
            ("Hort · besiegt",                (c, p, t) => Minimap.DrawLairIcon(c, p, IconScale * 0.85f, t, true)),
            ("Gewählter Startpunkt",          (c, p, t) =>
            {
                c.DrawArc(p, 11f, 0f, Mathf.Tau, 32, Outline, 4f);
                c.DrawArc(p, 11f, 0f, Mathf.Tau, 32, MenuStyle.Accent, 2f);
            }),
        };

        public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;

        /// <summary>Karte in der Runde (WorldMapScreen): Spieler und Türme statt Startpunkten.</summary>
        public bool InRun;

        private static readonly (string Text, System.Action<CanvasItem, Vector2, float> Draw)[] RunEntries =
        {
            ("Spieler",                (c, p, t) => { c.DrawCircle(p, 6f, Outline); c.DrawCircle(p, 4.5f, MenuStyle.Accent); }),
            ("Dorf",                   (c, p, t) => Minimap.DrawVillageIcon(c, p, IconScale)),
            ("Legendäre Schmiede",     (c, p, t) => Minimap.DrawForgeIcon(c, p, IconScale, t)),
            ("Turm",                   (c, p, t) => Minimap.DrawTowerIcon(c, p, IconScale, false)),
            ("Hort · Gegner lauert",   (c, p, t) => Minimap.DrawLairIcon(c, p, IconScale * 0.85f, t, false)),
            ("Hort · besiegt",         (c, p, t) => Minimap.DrawLairIcon(c, p, IconScale * 0.85f, t, true)),
        };

        public override void _Process(double delta)
        {
            _time += (float)delta;
            QueueRedraw(); // Schmiede und Hort pulsieren wie auf der Karte
        }

        public override void _Draw()
        {
            var font = ThemeDB.FallbackFont;
            var entries = InRun ? RunEntries : Entries;
            float total = -Gap;
            var widths = new float[entries.Length];
            for (int i = 0; i < entries.Length; i++)
            {
                widths[i] = IconW + font.GetStringSize(entries[i].Text, HorizontalAlignment.Left, -1, FontSize).X;
                total += widths[i] + Gap;
            }

            // Hintergrundleiste wie das Kartenfenster, nur dezenter
            var bar = new Rect2(Size.X / 2f - total / 2f - 16f, 2f, total + 32f, Size.Y - 4f);
            DrawRect(bar, new Color(0.02f, 0.07f, 0.10f, 0.75f));
            DrawRect(bar, new Color(MenuStyle.Accent, 0.35f), false, 1f);

            float x = Size.X / 2f - total / 2f, cy = Size.Y / 2f;
            float textY = cy + font.GetAscent(FontSize) / 2f - 2f;
            for (int i = 0; i < entries.Length; i++)
            {
                entries[i].Draw(this, new Vector2(x + IconW / 2f - 2f, cy), _time);
                var pos = new Vector2(x + IconW, textY);
                DrawStringOutline(font, pos, entries[i].Text, HorizontalAlignment.Left, -1, FontSize, 4, Outline);
                DrawString(font, pos, entries[i].Text, HorizontalAlignment.Left, -1, FontSize, new Color(MenuStyle.TextNormal, 0.9f));
                x += widths[i] + Gap;
            }
        }
    }
}
