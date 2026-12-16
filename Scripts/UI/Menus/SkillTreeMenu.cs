using Godot;
using System.Collections.Generic;
using SurvivorGame.Characters;
using SurvivorGame.Core;
using SurvivorGame.Progression;
using SurvivorGame.Tombs;

namespace SurvivorGame.UI.Menus
{
    /// <summary>
    /// Erinnerungsbaum eines Charakters als vernetzter Skilltree (Path-of-Exile-Stil).
    ///
    /// Zwei Modi:
    ///   • Normal: Der Cursor sitzt auf einem Punkt und springt mit Stick/D-Pad/WASD zum verbundenen
    ///     Nachbarn in dieser Richtung. A/Enter lernt den Punkt.
    ///   • Flugmodus (Y / F / Tab): frei über das Netz fliegen und zoomen. Die Bildmitte ist der
    ///     Cursor – liegt sie auf einem Punkt, erscheint seine Beschreibung. A/Enter rastet auf
    ///     diesem Punkt ein und wechselt in den Normalmodus.
    ///
    /// Immer: LT/RT · +/− · Mausrad = Zoom, LB/RB · Q/E = Held wechseln, X/R zweimal = zurücksetzen,
    /// B/Esc = zurück (im Flugmodus: Flug beenden). Maus: Ziehen = fliegen, Klick = Punkt wählen,
    /// Klick auf den gewählten Punkt = lernen.
    /// </summary>
    public partial class SkillTreeMenu : Control
    {
        /// <summary>Vor dem Szenenwechsel setzen (ProgressMenu).</summary>
        public static string CharacterId = SaveSystem.MainCharacterId;

        private SaveSystem    _save;
        private SkillGraph    _graph;
        private SkillTreeView _view;
        private Color         _element;

        private Label _title, _stats, _hint;
        private HBoxContainer _tabs;
        private PanelContainer _tip;
        private Label _tipName, _tipKind, _tipDesc, _tipChain, _tipState;
        private string _flashText;
        private float  _flashTime;
        private bool   _resetArmed;

        private static PlayerInputManager Input_ => PlayerInputManager.Instance;

        public override void _Ready()
        {
            _save = GetNode<SaveSystem>("/root/SaveSystem");
            MenuStyle.Apply(this, MenuBackground.Layout.Dimmed);
            if (SkillGraph.For(CharacterId) == null) CharacterId = SaveSystem.MainCharacterId;

            _view = new SkillTreeView();
            _view.SetAnchorsPreset(LayoutPreset.FullRect);
            _view.NodeClicked += OnNodeClicked;
            _view.DragStarted += () => SetFlight(true);
            AddChild(_view);

            BuildHeader();
            BuildTooltip();

            _hint = new Label
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                AnchorTop = 1f, AnchorBottom = 1f, AnchorRight = 1f, OffsetTop = -30f, OffsetBottom = -8f,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            MenuStyle.StyleOutlined(_hint, 12, new Color(MenuStyle.TextNormal, 0.75f));
            AddChild(_hint);

            LoadCharacter(CharacterId);
        }

        // ─── Aufbau ───────────────────────────────────────────────────────

        private void BuildHeader()
        {
            var head = new VBoxContainer { Position = new Vector2(28, 16), MouseFilter = MouseFilterEnum.Ignore };
            head.AddThemeConstantOverride("separation", 0);
            AddChild(head);
            _title = new Label { MouseFilter = MouseFilterEnum.Ignore };
            MenuStyle.StyleTitle(_title, 32);
            head.AddChild(_title);
            _stats = new Label { MouseFilter = MouseFilterEnum.Ignore };
            MenuStyle.StyleOutlined(_stats, 15, new Color("C9BCE8"));
            head.AddChild(_stats);

            var right = new HBoxContainer
            {
                AnchorLeft = 1f, AnchorRight = 1f, OffsetLeft = -720f, OffsetRight = -24f, OffsetTop = 18f, OffsetBottom = 52f,
                Alignment = BoxContainer.AlignmentMode.End,
            };
            right.AddThemeConstantOverride("separation", 8);
            AddChild(right);
            _tabs = new HBoxContainer();
            _tabs.AddThemeConstantOverride("separation", 6);
            right.AddChild(_tabs);

            var reset = new Button { Text = "Zurücksetzen", FocusMode = FocusModeEnum.None };
            reset.Pressed += OnReset;
            right.AddChild(reset);
            var back = new Button { Text = "Zurück", FocusMode = FocusModeEnum.None };
            back.Pressed += OnBack;
            right.AddChild(back);
        }

        private void BuildTooltip()
        {
            _tip = new PanelContainer { CustomMinimumSize = new Vector2(360, 0), MouseFilter = MouseFilterEnum.Ignore, Visible = false };
            AddChild(_tip);
            var box = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            box.AddThemeConstantOverride("separation", 4);
            _tip.AddChild(box);

            _tipName = new Label { MouseFilter = MouseFilterEnum.Ignore };
            MenuStyle.StyleOutlined(_tipName, 20, MenuStyle.TitleColor);
            box.AddChild(_tipName);
            _tipKind = new Label { MouseFilter = MouseFilterEnum.Ignore };
            MenuStyle.StyleOutlined(_tipKind, 12, new Color(MenuStyle.TextNormal, 0.7f));
            box.AddChild(_tipKind);
            box.AddChild(MenuStyle.Divider(330f));
            _tipDesc = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(340, 0), MouseFilter = MouseFilterEnum.Ignore };
            _tipDesc.AddThemeFontSizeOverride("font_size", 16);
            box.AddChild(_tipDesc);
            _tipChain = new Label { MouseFilter = MouseFilterEnum.Ignore };
            _tipChain.AddThemeFontSizeOverride("font_size", 13);
            _tipChain.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.75f));
            box.AddChild(_tipChain);
            _tipState = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(340, 0), MouseFilter = MouseFilterEnum.Ignore };
            _tipState.AddThemeFontSizeOverride("font_size", 14);
            box.AddChild(_tipState);
        }

        private List<string> VisibleCharacters()
        {
            var ids = new List<string>();
            foreach (var (id, _) in CharacterDatabase.All)
                if (id == CharacterId || _save.IsCharacterUnlocked(id) || _save.GetMemories(id) > 0 || _save.GetLearned(id).Count > 0)
                    if (SkillGraph.For(id) != null) ids.Add(id);
            return ids;
        }

        private void LoadCharacter(string id)
        {
            CharacterId = id;
            _graph = SkillGraph.For(id);
            var data = CharacterDatabase.All[id];
            _element = TombSite.ElementColor(data.Element);
            _resetArmed = false;

            _title.Text = $"Erinnerungsbaum · {data.DisplayName}";
            _title.AddThemeColorOverride("font_color", _element.Lerp(Colors.White, 0.55f));

            foreach (Node c in _tabs.GetChildren()) c.QueueFree();
            foreach (var cid in VisibleCharacters())
            {
                var d = CharacterDatabase.All[cid];
                var tab = new Button { Text = cid, ToggleMode = true, ButtonPressed = cid == id, FocusMode = FocusModeEnum.None };
                tab.AddThemeFontSizeOverride("font_size", 14);
                tab.AddThemeColorOverride("font_color", TombSite.ElementColor(d.Element));
                string target = cid;
                tab.Pressed += () => LoadCharacter(target);
                _tabs.AddChild(tab);
            }

            _view.Setup(_graph, _save.GetLearned(id), _element);
            _view.EssenceColor = Essence.Color(id);
            _view.EssenceNow   = () => _save.GetEssence(id);
            _view.Cursor = _graph.Start;
            _view.Flight = false;
            _view.FocusOn(_graph.Start.Position, instant: true);
            RefreshTexts();
        }

        private void RefreshTexts()
        {
            var learned = _save.GetLearned(CharacterId);
            _stats.Text = $"Erinnerungen: {_save.GetMemories(CharacterId)}     {Essence.Name(CharacterId)}: {_save.GetEssence(CharacterId)}     ausgegeben {_graph.Spent(learned)} / {_graph.FullCost}     " +
                          $"Punkte {learned.Count} / {_graph.Nodes.Count - 1}     Merkmal: {Abilities.CharacterTrait.Create(CharacterId)?.Name}";
            _hint.Text = _view.Flight
                ? "FLUGMODUS   ·   Stick / WASD: fliegen   ·   LT/RT · +/− · Mausrad: Zoom   ·   A / Enter: auf Punkt einrasten   ·   Y / F / B: Flug beenden"
                : "Stick / WASD: zum Nachbarn   ·   A / Enter: lernen   ·   Y / F: Flugmodus   ·   LT/RT · +/−: Zoom   ·   LB/RB · Q/E: Held   ·   X / R: zurücksetzen   ·   B / Esc: zurück";
        }

        // ─── Tooltip ──────────────────────────────────────────────────────

        public override void _Process(double delta)
        {
            float dt = (float)delta;
            if (_flashTime > 0f) _flashTime -= dt;

            if (_view.Flight) FlyStep(dt);
            ZoomStep(dt);
            UpdateTooltip();
        }

        private void UpdateTooltip()
        {
            var node = _view.Flight ? _view.Hover : _view.Cursor;
            if (node == null) { _tip.Visible = false; return; }

            var learned = _save.GetLearned(CharacterId);
            int memories = _save.GetMemories(CharacterId);
            _tip.Visible = true;
            _tip.AddThemeStyleboxOverride("panel", MenuStyle.WindowBox(node.Kind == TreePointKind.Small ? MenuStyle.Accent : _element));

            if (node.Kind == TreePointKind.Start)
            {
                _tipName.Text = "Ursprung";
                _tipName.AddThemeColorOverride("font_color", _element.Lerp(Colors.White, 0.4f));
                _tipKind.Text = "Startpunkt";
                _tipDesc.Text = $"Hier wächst der Baum. Merkmal: {Abilities.CharacterTrait.Create(CharacterId)?.Name}.\nLerne Punkte, die mit dem Ursprung oder bereits Gelerntem verbunden sind.";
                _tipChain.Text = "";
                _tipState.Text = "";
            }
            else
            {
                var g = node.Group;
                _tipName.Text = g.Name;
                _tipName.AddThemeColorOverride("font_color", node.Kind switch
                {
                    TreePointKind.Keystone => _element.Lerp(Colors.White, 0.35f),
                    TreePointKind.Notable  => new Color("FDCA3A"),
                    _                      => MenuStyle.TitleColor,
                });
                string kind = node.Kind switch
                {
                    TreePointKind.Keystone => "Schlussstein",
                    TreePointKind.Notable  => "Kernpunkt",
                    _                      => "Punkt",
                };
                _tipKind.Text = $"{kind}  ·  {_graph.Tree.BranchNames[node.Branch]}";
                _tipDesc.Text = g.Description;
                int have = _graph.CountInGroup(g, learned);
                _tipChain.Text = g.MaxRank > 1 ? $"Kette „{g.Name}“: {have}/{g.MaxRank} gelernt (jeder Punkt gibt den Wert einmal)" : "";

                if (_graph.IsLearned(node, learned))
                {
                    _tipState.Text = "✓ Gelernt";
                    _tipState.AddThemeColorOverride("font_color", new Color("FDCA3A"));
                }
                else
                {
                    string reason = _graph.CanLearn(node, learned, memories, _save.GetEssence(CharacterId));
                    string cost = CostText(node, learned);
                    _tipState.Text = reason == null
                        ? $"Kosten: {cost}   ·   {(_view.Flight ? "A: einrasten, dann lernen" : "A / Enter: lernen")}"
                        : $"Kosten: {cost}\n{reason}";
                    _tipState.AddThemeColorOverride("font_color", reason == null ? MenuStyle.Accent : new Color(0.9f, 0.55f, 0.55f));
                }
            }

            if (_flashTime > 0f && _flashText != null)
            {
                _tipState.Text = _flashText;
                _tipState.AddThemeColorOverride("font_color", new Color("FDCA3A"));
            }

            // Neben dem Punkt, im Bild gehalten
            Vector2 screen = _view.WorldToScreen(node.Position);
            float r = SkillTreeView.Radius(node.Kind) * _view.Zoom;
            _tip.ResetSize();
            Vector2 size = _tip.Size;
            Vector2 pos = screen + new Vector2(r + 28f, -size.Y / 2f);
            if (pos.X + size.X > Size.X - 16f) pos.X = screen.X - r - 28f - size.X;
            pos.Y = Mathf.Clamp(pos.Y, 70f, Mathf.Max(70f, Size.Y - size.Y - 40f));
            _tip.Position = pos;
        }

        // ─── Flug und Zoom ────────────────────────────────────────────────

        private void FlyStep(float dt)
        {
            Vector2 move = Vector2.Zero;
            foreach (int device in Input.GetConnectedJoypads())
            {
                var v = new Vector2(Input.GetJoyAxis(device, JoyAxis.LeftX), Input.GetJoyAxis(device, JoyAxis.LeftY));
                if (v.Length() > 0.2f) move += v;
                var r = new Vector2(Input.GetJoyAxis(device, JoyAxis.RightX), Input.GetJoyAxis(device, JoyAxis.RightY));
                if (r.Length() > 0.2f) move += r;
            }
            if (Input.IsPhysicalKeyPressed(Key.W) || Input.IsPhysicalKeyPressed(Key.Up))    move.Y -= 1f;
            if (Input.IsPhysicalKeyPressed(Key.S) || Input.IsPhysicalKeyPressed(Key.Down))  move.Y += 1f;
            if (Input.IsPhysicalKeyPressed(Key.A) || Input.IsPhysicalKeyPressed(Key.Left))  move.X -= 1f;
            if (Input.IsPhysicalKeyPressed(Key.D) || Input.IsPhysicalKeyPressed(Key.Right)) move.X += 1f;
            if (move.Length() > 1f) move = move.Normalized();
            if (move != Vector2.Zero) _view.PanScreen(move * 720f * dt);
        }

        private void ZoomStep(float dt)
        {
            float z = 0f;
            foreach (int device in Input.GetConnectedJoypads())
                z += Input.GetJoyAxis(device, JoyAxis.TriggerRight) - Input.GetJoyAxis(device, JoyAxis.TriggerLeft);
            if (Input.IsPhysicalKeyPressed(Key.Equal) || Input.IsPhysicalKeyPressed(Key.KpAdd))      z += 1f;
            if (Input.IsPhysicalKeyPressed(Key.Minus) || Input.IsPhysicalKeyPressed(Key.KpSubtract)) z -= 1f;
            if (Mathf.Abs(z) > 0.15f) _view.ZoomBy(Mathf.Exp(Mathf.Clamp(z, -1f, 1f) * 1.6f * dt));
        }

        private void SetFlight(bool on)
        {
            if (_view.Flight == on) return;
            _view.Flight = on;
            if (!on)
            {
                // Einrasten: auf dem Punkt unter der Bildmitte, sonst dem nächsten
                _view.Cursor = _view.Hover ?? _view.NearestToCamera();
                _view.FocusOn(_view.Cursor.Position, instant: false);
            }
            RefreshTexts();
        }

        // ─── Eingabe ──────────────────────────────────────────────────────

        public override void _Input(InputEvent e)
        {
            if (e is InputEventMouse) return; // Maus: SkillTreeView und Buttons

            if (e is InputEventJoypadButton jb && jb.Pressed)
            {
                switch (jb.ButtonIndex)
                {
                    case JoyButton.Y:             SetFlight(!_view.Flight); Accept(); return;
                    case JoyButton.X:             OnReset(); Accept(); return;
                    case JoyButton.LeftShoulder:  CycleCharacter(-1); Accept(); return;
                    case JoyButton.RightShoulder: CycleCharacter(1); Accept(); return;
                }
            }
            if (e is InputEventKey k && k.Pressed && !k.Echo)
            {
                Key code = k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;
                switch (code)
                {
                    case Key.F: case Key.Tab: SetFlight(!_view.Flight); Accept(); return;
                    case Key.R:               OnReset(); Accept(); return;
                    case Key.Q:               CycleCharacter(-1); Accept(); return;
                    case Key.E:               CycleCharacter(1); Accept(); return;
                }
            }

            var action = Input_?.ReadMenuAction(e) ?? PlayerInputManager.MenuAction.None;
            if (e is InputEventJoypadButton or InputEventJoypadMotion || action != PlayerInputManager.MenuAction.None)
                Accept(); // keine GUI-Fokus-Navigation
            if (action == PlayerInputManager.MenuAction.None) return;

            if (_view.Flight)
            {
                // Richtungen fliegen (in _Process); Bestätigen rastet ein, Zurück beendet den Flug
                if (action == PlayerInputManager.MenuAction.Confirm && _view.Hover != null) SetFlight(false);
                else if (action == PlayerInputManager.MenuAction.Cancel) SetFlight(false);
                return;
            }

            switch (action)
            {
                case PlayerInputManager.MenuAction.Up:    Step(Vector2.Up); break;
                case PlayerInputManager.MenuAction.Down:  Step(Vector2.Down); break;
                case PlayerInputManager.MenuAction.Left:  Step(Vector2.Left); break;
                case PlayerInputManager.MenuAction.Right: Step(Vector2.Right); break;
                case PlayerInputManager.MenuAction.Confirm: Learn(_view.Cursor); break;
                case PlayerInputManager.MenuAction.Cancel:  OnBack(); break;
            }
        }

        private void Accept() => GetViewport().SetInputAsHandled();

        /// <summary>Zum verbundenen Nachbarn, der am besten in die Richtung liegt (sonst zum nächsten Punkt dort).</summary>
        private void Step(Vector2 dir)
        {
            var cur = _view.Cursor ?? _graph.Start;
            TreePoint best = null; float bestScore = float.MinValue;
            foreach (var n in cur.Links)
            {
                Vector2 d = n.Position - cur.Position;
                float dot = d.Normalized().Dot(dir);
                if (dot < 0.35f) continue;
                float score = dot * 2f - d.Length() / 1500f;
                if (score > bestScore) { bestScore = score; best = n; }
            }
            if (best == null)
            {
                foreach (var n in _graph.Nodes)
                {
                    if (n == cur) continue;
                    Vector2 d = n.Position - cur.Position;
                    float len = d.Length();
                    if (len > 520f) continue;
                    float dot = d.Normalized().Dot(dir);
                    if (dot < 0.7f) continue;
                    float score = dot - len / 400f;
                    if (score > bestScore) { bestScore = score; best = n; }
                }
            }
            if (best == null) return;
            _view.Cursor = best;
            _view.FocusOn(best.Position, instant: false);
            _resetArmed = false;
        }

        private void Learn(TreePoint node)
        {
            if (node == null || node.Kind == TreePointKind.Start) return;
            var learned = _save.GetLearned(CharacterId);
            if (_graph.IsLearned(node, learned)) return;
            string cost = CostText(node, learned);
            if (_save.TryLearnNode(CharacterId, node.Id, out string reason))
            {
                Flash($"Gelernt: {node.Name}  (−{cost})");
                _view.Setup(_graph, _save.GetLearned(CharacterId), _element);
                _view.Burst(node);
            }
            else Flash(reason);
            _resetArmed = false;
            RefreshTexts();
        }

        /// <summary>„10 Erinnerungen + 1 Glutessenz“ (Essenz nur bei Kernpunkten und Schlusssteinen).</summary>
        private string CostText(TreePoint node, ICollection<string> learned)
        {
            int ess = SkillGraph.EssenceCostOf(node);
            string text = $"{_graph.CostOf(node, learned)} Erinnerungen";
            return ess > 0 ? $"{text} + {ess} {Essence.Name(CharacterId)}" : text;
        }

        private void OnNodeClicked(TreePoint node)
        {
            if (node == null) return;
            if (!_view.Flight && _view.Cursor == node) { Learn(node); return; }
            _view.Flight = false;
            _view.Cursor = node;
            _view.FocusOn(node.Position, instant: false);
            RefreshTexts();
        }

        private void Flash(string text)
        {
            _flashText = text;
            _flashTime = 2.2f;
        }

        private void OnReset()
        {
            if (_save.GetLearned(CharacterId).Count == 0) { Flash("Noch nichts gelernt."); return; }
            if (!_resetArmed)
            {
                _resetArmed = true;
                Flash("Nochmal drücken: Baum kostenlos zurücksetzen");
                if (_view.Flight) SetFlight(false);
                return;
            }
            int refund = _save.ResetTree(CharacterId, out int essRefund);
            _resetArmed = false;
            _view.Setup(_graph, _save.GetLearned(CharacterId), _element);
            Flash($"Zurückgesetzt: {refund} Erinnerungen" + (essRefund > 0 ? $" und {essRefund} {Essence.Name(CharacterId)}" : "") + " erstattet");
            RefreshTexts();
        }

        private void CycleCharacter(int dir)
        {
            var ids = VisibleCharacters();
            if (ids.Count < 2) return;
            int i = Mathf.Max(0, ids.IndexOf(CharacterId));
            LoadCharacter(ids[Mathf.PosMod(i + dir, ids.Count)]);
        }

        private void OnBack() => GetTree().ChangeSceneToFile("res://Scenes/UI/ProgressMenu.tscn");
    }

    /// <summary>
    /// Zeichnet das Netz: Sternenhimmel, Ringe, Astnamen, Verbindungen und Punkte.
    /// Kamera in Weltkoordinaten des <see cref="SkillGraph"/> (Ursprung = 0,0).
    /// </summary>
    public partial class SkillTreeView : Control
    {
        public const float MinZoom = 0.3f, MaxZoom = 2.6f;

        public event System.Action<TreePoint> NodeClicked;
        public event System.Action DragStarted;

        public TreePoint Cursor;
        public TreePoint Hover { get; private set; }
        public bool      Flight;
        public float     Zoom { get; private set; } = 0.9f;

        private SkillGraph      _graph;
        private HashSet<string> _learned = new();
        private Color           _element = Colors.White;
        private Vector2 _cam, _camTarget;
        private float   _time;
        private readonly List<(Vector2 Pos, float Size, float Alpha)> _stars = new();
        private TreePoint _burst;
        private float     _burstTime;

        private bool    _dragging, _dragMoved;
        private Vector2 _dragStart;

        // Palette
        private static readonly Color Outline = new("1B051C");   // Neutral_1
        private static readonly Color Dark    = new("332039");   // Neutral_2
        private static readonly Color Mid     = new("4E415B");   // Neutral_3
        private static readonly Color Grey    = new("6A657D");   // Neutral_4
        private static readonly Color Light   = new("FCF3D9");   // Neutral_7
        private static readonly Color Gold    = new("FDCA3A");   // Bernstein_4
        private static readonly Color GoldDim = new("CA7F08");   // Bernstein_2

        public static float Radius(TreePointKind kind) => kind switch
        {
            TreePointKind.Start    => 36f,
            TreePointKind.Keystone => 34f,
            TreePointKind.Notable  => 21f,
            _                      => 13f,
        };

        public override void _Ready()
        {
            MouseFilter = MouseFilterEnum.Stop;
            var rng = new RandomNumberGenerator { Seed = 7331 };
            for (int i = 0; i < 420; i++)
                _stars.Add((new Vector2(rng.RandfRange(-2600f, 2600f), rng.RandfRange(-2000f, 2000f)),
                            rng.RandfRange(0.8f, 2.2f), rng.RandfRange(0.15f, 0.6f)));
        }

        /// <summary>Für das Essenz-Symbol an Kernpunkten: Farbe und aktueller Vorrat des Charakters.</summary>
        public Color EssenceColor { get; set; } = Colors.White;
        public System.Func<int> EssenceNow { get; set; }

        public void Setup(SkillGraph graph, HashSet<string> learned, Color element)
        {
            _graph = graph;
            _learned = learned ?? new HashSet<string>();
            _element = element;
        }

        public void Burst(TreePoint node) { _burst = node; _burstTime = 0.7f; }

        // ─── Kamera ───────────────────────────────────────────────────────

        public Vector2 WorldToScreen(Vector2 w) => Size / 2f + (w - _cam) * Zoom;
        private Vector2 ScreenToWorld(Vector2 s) => _cam + (s - Size / 2f) / Zoom;

        public void FocusOn(Vector2 world, bool instant)
        {
            _camTarget = world;
            if (instant) _cam = world;
        }

        public void PanScreen(Vector2 screenDelta)
        {
            _cam += screenDelta / Zoom;
            _cam = _cam.Clamp(new Vector2(-2200, -2000), new Vector2(2200, 2000));
            _camTarget = _cam;
        }

        public void ZoomBy(float factor) => ZoomAt(Size / 2f, factor);

        private void ZoomAt(Vector2 screen, float factor)
        {
            Vector2 before = ScreenToWorld(screen);
            Zoom = Mathf.Clamp(Zoom * factor, MinZoom, MaxZoom);
            if (Flight || screen != Size / 2f)
            {
                Vector2 delta = before - ScreenToWorld(screen);
                _cam += delta;
                if (Flight) _camTarget = _cam; else _camTarget += delta;
            }
        }

        public TreePoint NearestToCamera()
        {
            if (_graph == null) return null;
            TreePoint best = _graph.Start; float bestD = float.MaxValue;
            foreach (var n in _graph.Nodes)
            {
                float d = n.Position.DistanceSquaredTo(_cam);
                if (d < bestD) { bestD = d; best = n; }
            }
            return best;
        }

        public override void _Process(double delta)
        {
            float dt = (float)delta;
            _time += dt;
            if (_burstTime > 0f) _burstTime -= dt;
            if (!Flight) _cam = _cam.Lerp(_camTarget, 1f - Mathf.Exp(-12f * dt));

            // Bildmitte als Cursor im Flugmodus
            Hover = null;
            if (Flight && _graph != null)
            {
                float best = float.MaxValue;
                foreach (var n in _graph.Nodes)
                {
                    float reach = Radius(n.Kind) + 10f / Zoom;
                    float d = n.Position.DistanceTo(_cam);
                    if (d < reach && d < best) { best = d; Hover = n; }
                }
            }
            QueueRedraw();
        }

        // ─── Maus ─────────────────────────────────────────────────────────

        public override void _GuiInput(InputEvent e)
        {
            switch (e)
            {
                case InputEventMouseButton mb when mb.Pressed && mb.ButtonIndex == MouseButton.WheelUp:
                    ZoomAt(mb.Position, 1.15f); AcceptEvent(); break;
                case InputEventMouseButton mb when mb.Pressed && mb.ButtonIndex == MouseButton.WheelDown:
                    ZoomAt(mb.Position, 1f / 1.15f); AcceptEvent(); break;
                case InputEventMouseButton mb when mb.ButtonIndex is MouseButton.Left or MouseButton.Right or MouseButton.Middle:
                    if (mb.Pressed) { _dragging = true; _dragMoved = false; _dragStart = mb.Position; }
                    else
                    {
                        if (_dragging && !_dragMoved && mb.ButtonIndex == MouseButton.Left)
                            NodeClicked?.Invoke(NodeAt(mb.Position));
                        _dragging = false;
                    }
                    AcceptEvent();
                    break;
                case InputEventMouseMotion mm when _dragging:
                    if (!_dragMoved && mm.Position.DistanceTo(_dragStart) < 6f) break;
                    if (!_dragMoved) { _dragMoved = true; DragStarted?.Invoke(); }
                    PanScreen(-mm.Relative);
                    AcceptEvent();
                    break;
            }
        }

        private TreePoint NodeAt(Vector2 screen)
        {
            if (_graph == null) return null;
            TreePoint best = null; float bestD = float.MaxValue;
            foreach (var n in _graph.Nodes)
            {
                float d = WorldToScreen(n.Position).DistanceTo(screen);
                float reach = Radius(n.Kind) * Zoom + 8f;
                if (d < reach && d < bestD) { bestD = d; best = n; }
            }
            return best;
        }

        // ─── Zeichnen ─────────────────────────────────────────────────────

        private bool IsLearned(TreePoint n) => n.Kind == TreePointKind.Start || _learned.Contains(n.Id);

        public override void _Draw()
        {
            DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.035f, 0.02f, 0.06f, 0.88f));
            if (_graph == null) return;
            var font = ThemeDB.FallbackFont;

            // Sternenhimmel mit leichter Parallaxe
            foreach (var (pos, size, alpha) in _stars)
            {
                Vector2 p = Size / 2f + (pos - _cam * 0.45f) * Mathf.Sqrt(Zoom) * 0.8f;
                if (p.X < -4 || p.Y < -4 || p.X > Size.X + 4 || p.Y > Size.Y + 4) continue;
                float tw = 0.75f + 0.25f * Mathf.Sin(_time * 1.3f + pos.X);
                DrawRect(new Rect2(p, new Vector2(size, size)), new Color(Light, alpha * tw));
            }

            // Zierringe und Leuchten um den Ursprung
            Vector2 c = WorldToScreen(Vector2.Zero);
            DrawCircle(c, 260f * Zoom, new Color(_element, 0.05f));
            // Zierringe folgen der Netzform des Charakters (Quadrat bei Rusk, Wellen bei Thalira …)
            foreach (float r in new[] { 190f, 560f, 880f, 1180f })
            {
                var ringPts = new Vector2[97];
                for (int i = 0; i <= 96; i++)
                    ringPts[i] = WorldToScreen(_graph.Warp(Vector2.FromAngle(Mathf.Tau * i / 96f) * r));
                DrawPolyline(ringPts, new Color(Grey, 0.18f), 1.5f);
            }

            // Astnamen groß im Hintergrund
            for (int b = 1; b <= 3; b++)
            {
                string name = _graph.Tree.BranchNames[b].ToUpperInvariant();
                Vector2 p = WorldToScreen(_graph.BranchLabelPosition(b));
                int fs = Mathf.Clamp((int)(46 * Zoom), 12, 60);
                var s = font.GetStringSize(name, HorizontalAlignment.Left, -1, fs);
                DrawString(font, p - new Vector2(s.X / 2f, -fs * 0.35f), name, HorizontalAlignment.Left, -1, fs, new Color(_element, 0.28f));
                string theme = _graph.Tree.BranchThemes[b];
                int ts = Mathf.Clamp((int)(18 * Zoom), 9, 24);
                var s2 = font.GetStringSize(theme, HorizontalAlignment.Left, -1, ts);
                DrawString(font, p + new Vector2(-s2.X / 2f, fs * 0.35f + ts + 4f), theme, HorizontalAlignment.Left, -1, ts, new Color(Light, 0.22f));
            }

            float lw = Mathf.Clamp(5f * Zoom, 1.5f, 7f);

            // Verbindungen
            foreach (var a in _graph.Nodes)
                foreach (var b in a.Links)
                {
                    if (string.CompareOrdinal(a.Id, b.Id) > 0) continue; // jede Verbindung einmal
                    Vector2 pa = WorldToScreen(a.Position), pb = WorldToScreen(b.Position);
                    if (!SegmentVisible(pa, pb)) continue;
                    bool la = IsLearned(a), lb = IsLearned(b);
                    if (la && lb)
                    {
                        DrawLine(pa, pb, new Color(_element, 0.25f), lw * 2.6f);
                        DrawLine(pa, pb, Outline, lw + 2f);
                        DrawLine(pa, pb, Gold, lw);
                    }
                    else if (la || lb)
                    {
                        float pulse = 0.55f + 0.25f * Mathf.Sin(_time * 3f);
                        DrawLine(pa, pb, Outline, lw + 2f);
                        DrawLine(pa, pb, new Color(MenuStyle.Accent, pulse), lw * 0.7f);
                    }
                    else
                    {
                        DrawLine(pa, pb, Outline, lw + 1f);
                        DrawLine(pa, pb, Mid, lw * 0.6f);
                    }
                }

            // Punkte
            foreach (var n in _graph.Nodes)
            {
                Vector2 p = WorldToScreen(n.Position);
                float r = Radius(n.Kind) * Zoom;
                if (p.X < -r - 10 || p.Y < -r - 10 || p.X > Size.X + r + 10 || p.Y > Size.Y + r + 10) continue;
                DrawNode(n, p, r);
            }

            // Lern-Effekt
            if (_burst != null && _burstTime > 0f)
            {
                float t = 1f - _burstTime / 0.7f;
                Vector2 p = WorldToScreen(_burst.Position);
                float r = Radius(_burst.Kind) * Zoom;
                DrawArc(p, r + 40f * t * Zoom + 4f, 0f, Mathf.Tau, 48, new Color(Gold, 1f - t), 3f);
                DrawCircle(p, r * (1f + t * 0.6f), new Color(Gold, 0.35f * (1f - t)));
            }

            // Cursor bzw. Fadenkreuz
            if (Flight) DrawCrosshair();
            else if (Cursor != null) DrawCursor(WorldToScreen(Cursor.Position), Radius(Cursor.Kind) * Zoom);
        }

        private bool SegmentVisible(Vector2 a, Vector2 b)
        {
            var rect = new Rect2(Vector2.Zero, Size).Grow(20f);
            if (rect.HasPoint(a) || rect.HasPoint(b)) return true;
            var box = new Rect2(a, Vector2.Zero).Expand(b);
            return rect.Intersects(box);
        }

        private void DrawNode(TreePoint n, Vector2 p, float r)
        {
            bool learned   = IsLearned(n);
            bool reachable = !learned && _graph.IsReachable(n, _learned);
            float pulse    = 0.5f + 0.5f * Mathf.Sin(_time * 3.2f);

            Color ring = learned ? Gold : reachable ? new Color(MenuStyle.Accent, 0.7f + 0.3f * pulse) : Grey;
            Color fill = learned ? _element.Darkened(0.15f) : reachable ? Mid : Dark;

            switch (n.Kind)
            {
                case TreePointKind.Start:
                {
                    DrawCircle(p, r + 10f * Zoom, new Color(_element, 0.18f + 0.08f * pulse));
                    DrawCircle(p, r + 3f, Outline);
                    DrawCircle(p, r, _element.Darkened(0.35f));
                    DrawArc(p, r - 3f, 0f, Mathf.Tau, 48, Gold, Mathf.Max(2f, 3f * Zoom));
                    var star = new Vector2[16];
                    for (int i = 0; i < 16; i++)
                        star[i] = p + Vector2.FromAngle(-Mathf.Pi / 2f + Mathf.Tau * i / 16f + _time * 0.15f) * (i % 2 == 0 ? r * 0.62f : r * 0.26f);
                    DrawColoredPolygon(star, Light);
                    break;
                }
                case TreePointKind.Keystone:
                {
                    if (learned) DrawCircle(p, r + 14f * Zoom, new Color(_element, 0.25f));
                    DrawPolygonRing(p, r + 4f, 8, Mathf.Pi / 8f, Outline, null);
                    DrawPolygonRing(p, r, 8, Mathf.Pi / 8f, learned ? GoldDim : Mid, null);
                    DrawCircle(p, r * 0.74f, Outline);
                    DrawCircle(p, r * 0.68f, fill);
                    DrawPolygonRing(p, r, 8, Mathf.Pi / 8f, null, ring);
                    DrawGlyph(n, p, r * 0.45f, learned);
                    break;
                }
                case TreePointKind.Notable:
                {
                    if (learned) DrawCircle(p, r + 8f * Zoom, new Color(_element, 0.2f));
                    DrawCircle(p, r + 3f, Outline);
                    DrawCircle(p, r, learned ? GoldDim : Mid);
                    DrawCircle(p, r * 0.78f, Outline);
                    DrawCircle(p, r * 0.72f, fill);
                    DrawArc(p, r, 0f, Mathf.Tau, 40, ring, Mathf.Max(1.5f, 2.5f * Zoom));
                    DrawGlyph(n, p, r * 0.42f, learned);
                    break;
                }
                default:
                {
                    DrawCircle(p, r + 2.5f, Outline);
                    DrawCircle(p, r, fill);
                    DrawArc(p, r, 0f, Mathf.Tau, 28, ring, Mathf.Max(1.5f, 2.2f * Zoom));
                    if (Zoom > 0.75f) DrawGlyph(n, p, r * 0.45f, learned);
                    break;
                }
            }

            if (!learned && SkillGraph.EssenceCostOf(n) is var ess and > 0)
                DrawEssenceMark(p + new Vector2(r * 0.78f, r * 0.72f), Mathf.Max(5f, 7f * Zoom), ess);

            if (n == Hover)
                DrawArc(p, r + 6f, 0f, Mathf.Tau, 40, new Color(Light, 0.8f), 2f);
        }

        /// <summary>
        /// Essenz-Symbol an Kernpunkten und Schlusssteinen: kleine Kristalle in der Elementfarbe,
        /// einer je Essenz. Grau, wenn die Essenz noch nicht reicht.
        /// </summary>
        private void DrawEssenceMark(Vector2 at, float s, int count)
        {
            bool enough = (EssenceNow?.Invoke() ?? 0) >= count;
            Color c = enough ? EssenceColor : Grey;
            Color hi = enough ? c.Lightened(0.45f) : Light.Darkened(0.3f);
            for (int o = 0; o < count; o++)
            {
                // Mehrere Kristalle fächern sich leicht auf; die äußeren zuerst, der mittlere liegt vorn
                int i = count == 3 ? new[] { 0, 2, 1 }[o] : o;
                float k = count == 1 ? 0f : i - (count - 1) * 0.5f;
                Vector2 c0 = at + new Vector2(k * s * 0.9f, Mathf.Abs(k) * s * 0.25f);
                float sz = count > 1 && k == 0f ? s * 1.1f : s;
                var gem = new[]
                {
                    c0 + new Vector2(0, -sz * 1.25f), c0 + new Vector2(sz * 0.7f, -sz * 0.2f),
                    c0 + new Vector2(0, sz),          c0 + new Vector2(-sz * 0.7f, -sz * 0.2f),
                };
                var outline = new Vector2[4];
                for (int j = 0; j < 4; j++) outline[j] = c0 + (gem[j] - c0) * 1f + (gem[j] - c0).Normalized() * 2f;
                DrawColoredPolygon(outline, Outline);
                DrawColoredPolygon(gem, c);
                // Lichtkante oben links
                DrawColoredPolygon(new[] { gem[0], c0 + new Vector2(0, -sz * 0.2f), gem[3] }, hi);
            }
        }

        private void DrawPolygonRing(Vector2 p, float r, int sides, float rot, Color? fill, Color? line)
        {
            var pts = new Vector2[sides];
            for (int i = 0; i < sides; i++) pts[i] = p + Vector2.FromAngle(rot + Mathf.Tau * i / sides) * r;
            if (fill is { } f) DrawColoredPolygon(pts, f);
            if (line is { } l)
            {
                var loop = new Vector2[sides + 1];
                pts.CopyTo(loop, 0);
                loop[sides] = pts[0];
                DrawPolyline(loop, l, Mathf.Max(1.5f, 2.5f * Zoom));
            }
        }

        /// <summary>Kleines Symbol je Art des Effekts: Fähigkeit, Attribut, Allgemein, Merkmal, Schlussstein.</summary>
        private void DrawGlyph(TreePoint n, Vector2 p, float s, bool learned)
        {
            if (n.Group == null || n.Group.Effects.Length == 0) return;
            Color col = learned ? Light : new Color(Light, 0.45f);
            string key = n.Group.Effects[0].Key;
            float w = Mathf.Max(1.2f, s * 0.28f);
            if (key.StartsWith("ks:") || n.Kind == TreePointKind.Keystone)
            {
                var star = new Vector2[10];
                for (int i = 0; i < 10; i++) star[i] = p + Vector2.FromAngle(-Mathf.Pi / 2f + Mathf.Tau * i / 10f) * (i % 2 == 0 ? s : s * 0.42f);
                DrawColoredPolygon(star, col);
            }
            else if (key.StartsWith("attr:"))
            {
                DrawLine(p + new Vector2(-s, 0), p + new Vector2(s, 0), col, w);
                DrawLine(p + new Vector2(0, -s), p + new Vector2(0, s), col, w);
            }
            else if (key.StartsWith("ab:"))
            {
                DrawColoredPolygon(new[] { p + new Vector2(0, -s), p + new Vector2(s * 0.6f, 0), p + new Vector2(0, s), p + new Vector2(-s * 0.6f, 0) }, col);
            }
            else if (key.StartsWith("t:"))
            {
                DrawColoredPolygon(new[] { p + new Vector2(0, -s), p + new Vector2(s * 0.8f, s * 0.7f), p + new Vector2(-s * 0.8f, s * 0.7f) }, col);
            }
            else
            {
                DrawArc(p, s * 0.75f, 0f, Mathf.Tau, 20, col, w);
            }
        }

        private void DrawCursor(Vector2 p, float r)
        {
            float rr = r + 9f + 2f * Mathf.Sin(_time * 5f);
            float rot = _time * 1.2f;
            for (int i = 0; i < 4; i++)
            {
                float a = rot + Mathf.Tau * i / 4f;
                DrawArc(p, rr, a - 0.35f, a + 0.35f, 10, Outline, 6f);
                DrawArc(p, rr, a - 0.35f, a + 0.35f, 10, MenuStyle.Accent, 3f);
            }
        }

        private void DrawCrosshair()
        {
            Vector2 c = Size / 2f;
            Color col = Hover != null ? Gold : new Color(Light, 0.85f);
            foreach (var d in new[] { Vector2.Up, Vector2.Down, Vector2.Left, Vector2.Right })
            {
                DrawLine(c + d * 8f, c + d * 20f, Outline, 4f);
                DrawLine(c + d * 8f, c + d * 20f, col, 2f);
            }
            DrawArc(c, 26f, 0f, Mathf.Tau, 40, new Color(col, 0.35f), 1.5f);
        }
    }
}
