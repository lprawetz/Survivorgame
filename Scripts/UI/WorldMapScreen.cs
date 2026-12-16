using Godot;
using System.Collections.Generic;
using SurvivorGame.Core;
using SurvivorGame.UI.Menus;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Weltkarte in der Runde: M (Gamepad: Back/Select) öffnet sie, die Zeit steht solange.
    /// Dieselbe Ansicht und Steuerung wie die Startpunktwahl (SpawnMapView), nur mit dem Stand der
    /// laufenden Runde: Spieler, Dörfer, Legendäre Schmieden, Türme und Horte.
    ///   • Stick/D-Pad/WASD/Pfeile: zum nächsten Ort in dieser Richtung, LB/RB · Q/E der Reihe nach
    ///   • Flugmodus (Y / F / Tab, rechter Stick oder Maus ziehen): frei über die Karte fliegen
    ///   • LT/RT · +/− · Mausrad: Zoom
    ///   • B / Esc / M / Back: schließen (im Flugmodus beendet B erst den Flug)
    /// </summary>
    public partial class WorldMapScreen : CanvasLayer
    {
        private readonly List<SpawnSelect.Option> _options = new();
        private Control       _root;
        private SpawnMapView  _view;
        private Label         _nameLabel, _detailLabel, _hint;
        private int           _selected;
        private int           _shownOption = -2;
        private ulong         _openedFrame;

        public bool IsOpen => _root != null;

        public override void _Ready()
        {
            ProcessMode = ProcessModeEnum.Always;
            Layer = 12; // über Level-Up/Fenstern, unter dem Pausenmenü (15)
        }

        public override void _ExitTree()
        {
            if (IsOpen) PauseController.Release(this, PauseController.Map);
        }

        // ─── Öffnen / Schließen ───────────────────────────────────────────

        private static bool IsMapKey(InputEvent e) =>
            (e is InputEventKey k && k.Pressed && !k.Echo && (k.PhysicalKeycode == Key.M || k.Keycode == Key.M)) ||
            (e is InputEventJoypadButton j && j.Pressed && j.ButtonIndex == JoyButton.Back);

        public override void _UnhandledInput(InputEvent e)
        {
            if (IsOpen || !IsMapKey(e)) return;
            // Nur im laufenden Spiel – nicht über Level-Up, Läden, Pausenmenü oder Zwischensequenzen
            if (GetTree().Paused) return;
            Open();
            GetViewport().SetInputAsHandled();
        }

        private void Open()
        {
            var atlas = WorldAtlas.ForRun(this);
            if (atlas == null) return;
            BuildOptions(atlas);

            _root = new Control { Theme = MenuStyle.Theme, MouseFilter = Control.MouseFilterEnum.Stop };
            _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            AddChild(_root);

            var dim = new ColorRect { Color = new Color(0.01f, 0.03f, 0.05f, 0.94f), MouseFilter = Control.MouseFilterEnum.Ignore };
            dim.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            _root.AddChild(dim);

            var title = new Label
            {
                Text = "Karte", HorizontalAlignment = HorizontalAlignment.Center,
                AnchorRight = 1f, OffsetTop = 14f, OffsetBottom = 56f,
            };
            MenuStyle.StyleTitle(title, 30);
            _root.AddChild(title);

            var frame = new Panel
            {
                AnchorRight = 1f, AnchorBottom = 1f,
                OffsetLeft = 40f, OffsetRight = -40f, OffsetTop = 62f, OffsetBottom = -146f,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            frame.AddThemeStyleboxOverride("panel", MenuStyle.WindowBox());
            _root.AddChild(frame);

            _view = new SpawnMapView
            {
                AnchorRight = 1f, AnchorBottom = 1f,
                OffsetLeft = 46f, OffsetRight = -46f, OffsetTop = 68f, OffsetBottom = -152f,
                Atlas = atlas, Options = _options,
            };
            _view.OptionClicked += i => { SetFlight(false, snap: false); Select(i); };
            _view.DragStarted += () => SetFlight(true);
            _view.OptionActivated += i => { SetFlight(false, snap: false); Select(i); };
            _root.AddChild(_view);

            _root.AddChild(new SpawnMapLegend
            {
                InRun = true,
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
            _root.AddChild(bottom);
            _nameLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
            MenuStyle.StyleTitle(_nameLabel, 24);
            bottom.AddChild(_nameLabel);
            _detailLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
            MenuStyle.StyleOutlined(_detailLabel, 13, MenuStyle.TextNormal);
            bottom.AddChild(_detailLabel);
            _hint = new Label { HorizontalAlignment = HorizontalAlignment.Center };
            MenuStyle.StyleOutlined(_hint, 11, new Color(MenuStyle.TextNormal, 0.65f));
            bottom.AddChild(_hint);

            _shownOption = -2;
            RefreshHint();
            PauseController.Request(this, PauseController.Map);
            PlayerInputManager.Instance?.BlockHeldMenuInput();
            GetViewport().GuiReleaseFocus();
            _openedFrame = Engine.GetProcessFrames();
            Select(0, instant: true); // eigene Position zuerst
        }

        private void Close()
        {
            if (!IsOpen) return;
            _root.QueueFree();
            _root = null; _view = null;
            PauseController.Release(this, PauseController.Map);
            PlayerInputManager.Instance?.BlockHeldMenuInput();
        }

        // ─── Orte ─────────────────────────────────────────────────────────

        private Player _reference; // Bezug für Entfernungsangaben (erster lebender Spieler)

        private void BuildOptions(WorldAtlas atlas)
        {
            _options.Clear();
            var players = new List<Player>();
            foreach (Node n in GetTree().GetNodesInGroup("player"))
                if (n is Player p && IsInstanceValid(p)) players.Add(p);
            players.Sort((a, b) => a.PlayerIndex.CompareTo(b.PlayerIndex));
            _reference = players.Find(p => !p.IsDead) ?? (players.Count > 0 ? players[0] : null);

            bool coop = players.Count > 1;
            foreach (var p in players)
                _options.Add(new SpawnSelect.Option
                {
                    Name = coop ? $"Spieler {p.PlayerIndex + 1} · {p.DisplayName}" : p.DisplayName,
                    Detail = p.IsDead ? "gefallen" : Villages.Village.IsInside(p.GlobalPosition) ? "im Dorf" : "unterwegs",
                    WorldPos = p.GlobalPosition,
                    Spawn = p.GlobalPosition,
                    PlayerColor = p.PlayerColor,
                });

            void AddPlaces(List<WorldAtlas.Place> list, string kind, System.Func<WorldAtlas.Place, string> extra = null, bool noIcon = true)
            {
                var sorted = new List<WorldAtlas.Place>(list);
                Vector2 from = _reference?.GlobalPosition ?? Vector2.Zero;
                sorted.Sort((a, b) => a.Position.DistanceSquaredTo(from).CompareTo(b.Position.DistanceSquaredTo(from)));
                foreach (var pl in sorted)
                {
                    string more = extra?.Invoke(pl);
                    _options.Add(new SpawnSelect.Option
                    {
                        Name = pl.Name,
                        Detail = Distance(pl.Position) + " · " + kind + (string.IsNullOrEmpty(more) ? "" : " · " + more),
                        WorldPos = pl.Position,
                        Spawn = pl.Position,
                        NoIcon = noIcon,
                    });
                }
            }
            AddPlaces(atlas.Villages, "Dorf", noIcon: false);
            AddPlaces(atlas.Forges, "Legendäre Schmiede");
            AddPlaces(atlas.Towers, "Turm");
            AddPlaces(atlas.Lairs, "Hort", l =>
            {
                if (!atlas.IsFoeDefeated(l.Key)) return "ein Legendärer Gegner lauert hier";
                int n = atlas.FoeReturnsIn(l.Key);
                return n == 1 ? "besiegt, kehrt in 1 Runde zurück" : $"besiegt, kehrt in {n} Runden zurück";
            });
        }

        private string Distance(Vector2 pos)
        {
            if (_reference == null) return "";
            Vector2 d = pos - _reference.GlobalPosition;
            int tiles = Mathf.RoundToInt(d.Length() / 64f);
            if (tiles < 8) return "hier";
            string[] names = { "Osten", "Südosten", "Süden", "Südwesten", "Westen", "Nordwesten", "Norden", "Nordosten" };
            return $"{tiles} Kacheln Richtung {names[Mathf.PosMod(Mathf.RoundToInt(d.Angle() / (Mathf.Tau / 8f)), 8)]}";
        }

        // ─── Auswahl ──────────────────────────────────────────────────────

        private void Select(int index, bool instant = false)
        {
            if (_options.Count == 0 || _view == null) return;
            _selected = Mathf.PosMod(index, _options.Count);
            ShowOption(_selected);
            _view.Selected = _selected;
            _view.FocusOn(_options[_selected].WorldPos, instant);
        }

        private void ShowOption(int index)
        {
            if (index == _shownOption) return;
            _shownOption = index;
            if (index < 0)
            {
                _nameLabel.Text = "Flugmodus";
                _detailLabel.Text = "Einen Ort in die Bildmitte bringen, um ihn zu wählen.";
                return;
            }
            var o = _options[index];
            _nameLabel.Text = _options.Count > 1 ? $"{o.Name}   ({index + 1}/{_options.Count})" : o.Name;
            _detailLabel.Text = o.Detail;
        }

        private void RefreshHint()
        {
            if (_hint == null) return;
            _hint.Text = _view.Flight
                ? "FLUGMODUS   ·   Stick / WASD: fliegen   ·   LT/RT · +/− · Mausrad: Zoom   ·   A / Enter: auf Ort einrasten   ·   Y / F / B: Flug beenden"
                : "Stick / WASD: nächster Ort   ·   LB/RB · Q/E: der Reihe nach   ·   Y / F: Flugmodus   ·   LT/RT · +/−: Zoom   ·   B / Esc / M: Karte schließen";
        }

        private void SetFlight(bool on, bool snap = true)
        {
            if (_view == null || _view.Flight == on) return;
            _view.Flight = on;
            if (!on)
            {
                _shownOption = -2;
                if (snap) Select(_view.Hover >= 0 ? _view.Hover : _view.NearestToCamera());
                else ShowOption(_selected);
            }
            RefreshHint();
        }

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
                float score = len * (2.2f - dot * 1.2f);
                if (score < bestScore) { bestScore = score; best = i; }
            }
            if (best >= 0) Select(best);
        }

        // ─── Eingabe ──────────────────────────────────────────────────────

        public override void _Input(InputEvent e)
        {
            if (!IsOpen || e is InputEventMouse) return;
            if (PauseController.IsPausedFor(PauseController.Menu)) return; // Pausenmenü liegt darüber
            if (Engine.GetProcessFrames() <= _openedFrame) return;          // dieselbe Taste hat gerade geöffnet
            // Start öffnet weiter das Pausenmenü (liegt über der Karte); Esc schließt die Karte
            if (e is InputEventJoypadButton { ButtonIndex: JoyButton.Start }) return;

            if (IsMapKey(e)) { Close(); Accept(); return; }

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
                    case Key.Escape: if (_view.Flight) SetFlight(false); else Close(); Accept(); return;
                }
            }

            var action = PlayerInputManager.Instance?.ReadMenuAction(e) ?? PlayerInputManager.MenuAction.None;
            if (e is InputEventJoypadButton or InputEventJoypadMotion or InputEventKey) Accept(); // nichts ins Spiel durchreichen
            if (action == PlayerInputManager.MenuAction.None) return;

            if (_view.Flight)
            {
                if (action == PlayerInputManager.MenuAction.Confirm && _view.Hover >= 0) SetFlight(false);
                else if (action == PlayerInputManager.MenuAction.Cancel) SetFlight(false);
                return;
            }
            switch (action)
            {
                case PlayerInputManager.MenuAction.Up:     Step(Vector2.Up); break;
                case PlayerInputManager.MenuAction.Down:   Step(Vector2.Down); break;
                case PlayerInputManager.MenuAction.Left:   Step(Vector2.Left); break;
                case PlayerInputManager.MenuAction.Right:  Step(Vector2.Right); break;
                case PlayerInputManager.MenuAction.Cancel: Close(); break;
            }
        }

        private void Accept() => GetViewport().SetInputAsHandled();

        public override void _Process(double delta)
        {
            if (!IsOpen || _view == null) return;
            if (PauseController.IsPausedFor(PauseController.Menu)) return;
            float dt = (float)delta;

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

            if (Input.IsPhysicalKeyPressed(Key.Equal) || Input.IsPhysicalKeyPressed(Key.KpAdd))      zoom += 1f;
            if (Input.IsPhysicalKeyPressed(Key.Minus) || Input.IsPhysicalKeyPressed(Key.KpSubtract)) zoom -= 1f;
            if (Mathf.Abs(zoom) > 0.15f) _view.ZoomBy(Mathf.Exp(Mathf.Clamp(zoom, -1f, 1f) * 1.6f * dt));
        }
    }
}
