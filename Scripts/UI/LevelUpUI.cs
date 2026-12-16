using Godot;
using System.Collections.Generic;
using SurvivorGame.Combat;
using SurvivorGame.Core;
using SurvivorGame.Characters;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Level-Up-UI: Pausiert das Spiel, und ALLE Spieler wählen gleichzeitig.
    ///
    /// Jeder Spieler hat einen eigenen Bereich (solo mittig, zu zweit nebeneinander, zu dritt/viert
    /// 2×2) mit eigener Markierung in Spielerfarbe. Weil Godot nur einen GUI-Fokus kennt, läuft die
    /// Navigation nicht über den Fokus, sondern pro Gerät über PlayerInputManager.ReadMenuAction:
    ///   Richtungen = Markierung bewegen, A/Leertaste/Enter = wählen, B/Rücktaste = „Zurück“.
    /// Die Maus klickt direkt – im eigenen Bereich, mit Mastercontrol in allen.
    /// Wer fertig ist, sieht „Warte auf die anderen“; das Spiel läuft weiter, wenn alle fertig sind.
    ///
    /// SZENEN-AUFBAU (LevelUpUI.tscn): CanvasLayer → Panel "Backdrop" (der Rest entsteht im Code;
    /// der alte VBoxContainer der Szene wird ausgeblendet).
    /// </summary>
    public partial class LevelUpUI : CanvasLayer
    {
        private Panel         _backdrop;
        private GridContainer _grid;
        private VBoxContainer _outer;
        private CheckBox      _masterToggle;
        private LevelUpSystem _system;
        private readonly SortedDictionary<int, SeatView> _views = new();

        /// <summary>Ein auswählbares Element im Bereich eines Spielers.</summary>
        private class Item
        {
            public int            Row;       // 0 = Karten, 1 = Aktionen, 2 = Checkbox
            public Control        Visual;
            public System.Action  Activate;
            public System.Action<bool> Highlight;
            public LevelUpOffer   Offer;     // für die Vorschau in der Fähigkeitsleiste
        }

        /// <summary>Leiste „bisheriger Build“: drei Fähigkeitsplätze und die Attribute.</summary>
        private class BuildStrip
        {
            public readonly AbilityChip[] Chips = new AbilityChip[Abilities.AbilityManager.SlotCount];
            public HBoxContainer Attrs;
            public readonly Dictionary<StatAttribute, (Label Value, Label Plus)> AttrLabels = new();
        }

        private class AbilityChip
        {
            public StyleBoxFlat Box;
            public Label        Name, Tag, Note;
            public LevelPips    Pips;
        }

        private class SeatView
        {
            public int            Player;
            public PanelContainer Root;
            public VBoxContainer  Box;
            public readonly List<Item> Items = new();
            public int            Selected;
            public bool           Done;
            public BuildStrip     Strip;
            public System.Action  ToggleAttributes; // nur bei vollen Fähigkeitsplätzen gesetzt
            public PanelContainer Info;             // Fenster „Deine Fähigkeiten“ über dem Bereich
            public VBoxContainer  InfoList;
            public bool           InfoOpen;
        }

        public override void _Ready()
        {
            ProcessMode = ProcessModeEnum.Always;
            _backdrop   = GetNode<Panel>("Backdrop");
            _backdrop.Visible = false;
            _backdrop.AddToGroup("ui_focus_fallback");
            MenuStyle.StyleOverlay(_backdrop);
            var legacy = _backdrop.GetNodeOrNull<Control>("VBoxContainer");
            if (legacy != null) legacy.Visible = false;

            var center = new CenterContainer();
            center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            _backdrop.AddChild(center);
            var outer = new VBoxContainer();
            outer.AddThemeConstantOverride("separation", 10);
            center.AddChild(outer);
            _outer = outer;

            _grid = new GridContainer { Columns = 1 };
            _grid.AddThemeConstantOverride("h_separation", 16);
            _grid.AddThemeConstantOverride("v_separation", 14);
            outer.AddChild(_grid);

            // Mastercontrol: Tastatur/Maus dürfen in allen Bereichen klicken
            _masterToggle = new CheckBox
            {
                Text                = "Mastercontrol (Maus darf überall wählen)",
                TooltipText         = "Tastatur und Maus dürfen in allen Spieler-Menüs auswählen – auch im Level-Up, Laden und Inventar anderer Spieler.",
                FocusMode           = Control.FocusModeEnum.None,
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            };
            _masterToggle.AddThemeFontSizeOverride("font_size", 12);
            _masterToggle.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.7f));
            var flat = new StyleBoxEmpty();
            foreach (var s in new[] { "normal", "hover", "pressed", "hover_pressed", "focus" })
                _masterToggle.AddThemeStyleboxOverride(s, flat);
            _masterToggle.Toggled += on => { if (PlayerInputManager.Instance != null) PlayerInputManager.Instance.MasterControl = on; };
            outer.AddChild(_masterToggle);
        }

        /// <summary>Zu dritt/viert reicht die Höhe nicht immer: dann alles gemeinsam verkleinern.</summary>
        public override void _Process(double delta)
        {
            if (!_backdrop.Visible || _outer == null) return;
            ScrollWithStick(delta);
            Vector2 avail = _backdrop.Size - new Vector2(16, 16);
            Vector2 need  = _outer.GetCombinedMinimumSize();
            if (need.X < 1 || need.Y < 1) return;
            float s = Mathf.Min(1f, Mathf.Min(avail.X / need.X, avail.Y / need.Y));
            _outer.PivotOffset = _outer.Size / 2f;
            if (!Mathf.IsEqualApprox(_outer.Scale.X, s)) _outer.Scale = new Vector2(s, s);
        }

        /// <summary>Rechter Stick: scrollt im eigenen Bereich (z. B. Fenster „Deine Fähigkeiten“), wo es eine Leiste gibt.</summary>
        private void ScrollWithStick(double delta)
        {
            var input = PlayerInputManager.Instance;
            if (input == null || PauseController.IsPausedFor(PauseController.Menu)) return;
            bool solo = PlayerCount() <= 1;
            foreach (var v in _views.Values)
            {
                if (!IsInstanceValid(v.Root)) continue;
                float y = input.MenuScrollStick(v.Player);
                if (solo && y == 0f) y = SeatHost.SoloScrollStick();
                if (y == 0f) continue;
                Node root = v.InfoOpen ? v.Info : v.Root;
                MenuScroll.Apply(MenuScroll.Find(root, v.InfoOpen ? null : SelectedVisual(v)), y, delta);
            }
        }

        private static Control SelectedVisual(SeatView v) =>
            v.Selected >= 0 && v.Selected < v.Items.Count ? v.Items[v.Selected].Visual : null;

        public void ConnectTo(LevelUpSystem levelUpSystem)
        {
            _system = levelUpSystem;
            _system.SkillOptionsReady += OnOptionsReady;
            _system.PlayerDone        += OnPlayerDone;
            _system.SelectionFinished += OnSelectionFinished;
        }

        // ─── Bereiche ─────────────────────────────────────────────────────

        private int PlayerCount()
        {
            int n = 0;
            foreach (Node node in GetTree().GetNodesInGroup("player")) if (node is Player) n++;
            return Mathf.Max(1, n);
        }

        private Player FindPlayer(int index)
        {
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && p.PlayerIndex == index) return p;
            return null;
        }

        private void EnsureOpen()
        {
            if (_backdrop.Visible) return;
            _backdrop.Visible = true;
            PauseController.Request(this, PauseController.LevelUp);
            // Wer gerade läuft, navigiert nicht versehentlich: gehaltene Richtungen zählen erst nach dem Loslassen
            PlayerInputManager.Instance?.BlockHeldMenuInput();
            // Fokus anderer Menüs lösen – hier navigiert jeder Spieler selbst
            GetViewport().GuiReleaseFocus();
            bool coop = PlayerCount() > 1;
            _masterToggle.Visible = coop;
            _masterToggle.SetPressedNoSignal(PlayerInputManager.Instance?.MasterControl ?? false);
            _grid.Columns = coop ? 2 : 1;
            // Alle Spieler bekommen einen Bereich (wer nichts zu wählen hat, wartet)
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && !_views.ContainsKey(p.PlayerIndex))
                    ShowWaiting(GetView(p.PlayerIndex));
        }

        private SeatView GetView(int playerIndex)
        {
            if (_views.TryGetValue(playerIndex, out var v)) return v;
            v = new SeatView { Player = playerIndex };
            v.Root = new PanelContainer();
            Color pc = PlayerCount() > 1 ? CoopCamera.GetPlayerColor(playerIndex) : MenuStyle.Accent;
            var style = MenuStyle.WindowBox(pc);
            style.ContentMarginLeft = style.ContentMarginRight = 14;
            style.ContentMarginTop = style.ContentMarginBottom = 10;
            v.Root.AddThemeStyleboxOverride("panel", style);
            v.Root.CustomMinimumSize = SeatSize();
            // Feste Grundgröße (SeatSize): Ein Bereich wird bei „Fertig“ nicht kleiner, sonst verrutschen die anderen.
            // Kein „wächst nur“ über Resized: umbrechende Labels melden beim Aufbau kurz riesige Höhen.
            v.Box = new VBoxContainer();
            v.Box.AddThemeConstantOverride("separation", 8);
            v.Root.AddChild(v.Box);
            BuildInfoWindow(v);
            _views[playerIndex] = v;
            // In Spielerreihenfolge einsortieren
            _grid.AddChild(v.Root);
            int pos = 0;
            foreach (var key in _views.Keys) { if (key == playerIndex) break; pos++; }
            _grid.MoveChild(v.Root, pos);
            return v;
        }

        private void Clear(SeatView v)
        {
            foreach (Node c in v.Box.GetChildren()) { v.Box.RemoveChild(c); c.QueueFree(); }
            v.Items.Clear();
            v.ToggleAttributes = null;
            v.Selected = 0;
        }

        private Label Header(SeatView v, string text)
        {
            var title = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center };
            MenuStyle.StyleTitle(title, PlayerCount() > 1 ? 20 : 28);
            if (PlayerCount() > 1) title.AddThemeColorOverride("font_color", CoopCamera.GetPlayerColor(v.Player));
            var gold = MenuStyle.GoldLabel(PlayerCount() > 1 ? 13 : 16);
            gold.Text = MenuStyle.GoldText(v.Player);
            v.Box.AddChild(MenuStyle.TitleWithGold(title, gold));
            return title;
        }

        private string Who(int playerIndex)
        {
            var p = FindPlayer(playerIndex);
            string name = p?.DisplayName ?? "";
            return PlayerCount() > 1 ? $"P{playerIndex + 1} {name}" : name;
        }

        private void ShowWaiting(SeatView v)
        {
            Clear(v);
            v.Done = true;
            Header(v, Who(v.Player));
            v.Box.AddChild(BuildStripFor(v));
            var l = new Label
            {
                Text = "✓ Fertig – warte auf die anderen …",
                HorizontalAlignment = HorizontalAlignment.Center,
                CustomMinimumSize = new Vector2(CardSize().X * 2, 60),
                SizeFlagsVertical = Control.SizeFlags.ExpandFill,
                VerticalAlignment = VerticalAlignment.Center,
            };
            l.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.7f));
            v.Box.AddChild(l);
        }

        /// <summary>Grundgröße eines Spieler-Bereichs: drei Karten plus Kopf, Aktionen und Schalter.</summary>
        private Vector2 SeatSize()
        {
            Vector2 card = CardSize();
            bool small = PlayerCount() > 1;
            float width  = card.X * 3 + (small ? 8 : 18) * 2 + 28;
            float height = card.Y + (small ? 150 : 175) + StripHeight();
            return new Vector2(width, height);
        }

        private Vector2 CardSize() => PlayerCount() switch
        {
            1 => new Vector2(250, 226),
            2 => new Vector2(172, 230),
            _ => new Vector2(172, 168),
        };

        private void OnOptionsReady(int playerIndex)
        {
            EnsureOpen();
            var v = GetView(playerIndex);
            Clear(v);
            v.Done = false;
            bool small = PlayerCount() > 1;
            int queued = _system.QueuedFor(playerIndex);
            Header(v, $"Level Up! – {Who(playerIndex)}");
            var sub = new Label
            {
                Text = _system.TitleFor(playerIndex) + (queued > 0 ? $"   (danach noch {queued})" : ""),
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            sub.AddThemeColorOverride("font_color", MenuStyle.Accent);
            sub.AddThemeFontSizeOverride("font_size", small ? 13 : 16);
            v.Box.AddChild(sub);
            v.Box.AddChild(BuildStripFor(v));

            var cards   = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            var actions = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            cards.AddThemeConstantOverride("separation", small ? 8 : 18);
            actions.AddThemeConstantOverride("separation", 10);
            v.Box.AddChild(cards);
            v.Box.AddChild(actions);

            var options = _system.OptionsFor(playerIndex);
            for (int i = 0; i < options.Count; i++)
            {
                int index = i;
                var opt = options[i];
                if (opt.Kind is OfferKind.AttributesInstead or OfferKind.Back or OfferKind.Reroll)
                    AddAction(v, actions, opt, () => _system.SelectSkill(playerIndex, index), small);
                else
                    AddCard(v, cards, opt, () => _system.SelectSkill(playerIndex, index), small);
            }

            // Bei vollen Plätzen: direkt Attribute zeigen (pro Spieler gespeichert)
            if (_system.SlotsFull(playerIndex))
            {
                // Nur per Taste umschaltbar (nicht anwählbar, nicht klickbar) – damit es beim
                // schnellen Wählen nicht versehentlich ausgelöst wird
                var (pill, refresh) = AttributeToggle(playerIndex, small);
                v.Box.AddChild(pill);
                v.ToggleAttributes = () =>
                {
                    bool on = !GameplaySettings.GetLevelUpAttributes(playerIndex);
                    GameplaySettings.SetLevelUpAttributes(playerIndex, on);
                    refresh(on);
                    _system.ApplyAttributePreference(playerIndex, on);
                };
            }

            // Startmarkierung: erste Karte (sonst erste Aktion)
            int first = v.Items.FindIndex(it => it.Row == 0);
            Select(v, first >= 0 ? first : 0);
        }

        // ─── Info-Fenster „Deine Fähigkeiten“ ────────────────────────────

        /// <summary>Kleine Tastenkappe („X“, „Tab“ …) für Hinweise.</summary>
        private static Control KeyCap(string text, int fontSize)
        {
            var cap = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
            var style = new StyleBoxFlat
            {
                BgColor = new Color(MenuStyle.TextNormal, 0.12f),
                BorderColor = new Color(MenuStyle.TextNormal, 0.55f),
                ContentMarginLeft = 5, ContentMarginRight = 5, ContentMarginTop = 0, ContentMarginBottom = 1,
            };
            style.SetBorderWidthAll(1);
            style.BorderWidthBottom = 2;
            style.SetCornerRadiusAll(4);
            cap.AddThemeStyleboxOverride("panel", style);
            var key = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
            key.AddThemeFontSizeOverride("font_size", fontSize);
            key.AddThemeColorOverride("font_color", MenuStyle.TitleColor);
            cap.AddChild(key);
            return cap;
        }

        /// <summary>
        /// Fenster über dem ganzen Spieler-Bereich (zweites Kind des PanelContainers, liegt also darüber).
        /// Inhalt in einem ScrollContainer: ändert die Größe des Bereichs nie.
        /// </summary>
        private void BuildInfoWindow(SeatView v)
        {
            bool small = PlayerCount() > 1;
            Color pc = small ? CoopCamera.GetPlayerColor(v.Player) : MenuStyle.Accent;
            v.Info = new PanelContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Stop };
            var style = MenuStyle.WindowBox(pc);
            style.BgColor = new Color(0.02f, 0.06f, 0.08f, 1f);
            style.ContentMarginLeft = style.ContentMarginRight = 14;
            style.ContentMarginTop = style.ContentMarginBottom = 10;
            v.Info.AddThemeStyleboxOverride("panel", style);

            var outer = new VBoxContainer();
            outer.AddThemeConstantOverride("separation", 6);
            v.Info.AddChild(outer);

            var head = new HBoxContainer();
            head.AddThemeConstantOverride("separation", 6);
            outer.AddChild(head);
            var title = new Label { Text = "Deine Fähigkeiten", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            MenuStyle.StyleTitle(title, small ? 18 : 22);
            head.AddChild(title);
            head.AddChild(KeyCap(PlayerInputManager.Instance?.InfoLabel(v.Player) ?? "X", small ? 10 : 11));
            var close = new Label { Text = "schließen", VerticalAlignment = VerticalAlignment.Center };
            close.AddThemeFontSizeOverride("font_size", small ? 11 : 12);
            close.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.7f));
            head.AddChild(close);

            var scroll = new ScrollContainer
            {
                SizeFlagsVertical = Control.SizeFlags.ExpandFill,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            };
            outer.AddChild(scroll);
            v.InfoList = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            v.InfoList.AddThemeConstantOverride("separation", small ? 6 : 8);
            scroll.AddChild(v.InfoList);

            v.Root.AddChild(v.Info);
        }

        private void SetInfoOpen(SeatView v, bool open)
        {
            v.InfoOpen = open;
            if (open) RefreshInfo(v);
            v.Info.Visible = open;
        }

        /// <summary>Je Platz: Name, Stufe, Skalierung, Beschreibung, aktuelle Werte und Meisterschaft.</summary>
        private void RefreshInfo(SeatView v)
        {
            if (v.InfoList == null) return;
            foreach (Node c in v.InfoList.GetChildren()) { v.InfoList.RemoveChild(c); c.QueueFree(); }
            var mgr = FindPlayer(v.Player)?.Abilities;
            if (mgr == null) return;
            bool small = PlayerCount() > 1;
            int fs = small ? 11 : 13;

            for (int i = 0; i < mgr.Slots.Length; i++)
            {
                var a = mgr.Slots[i];
                var box = new PanelContainer();
                var bs = new StyleBoxFlat { BgColor = new Color(0f, 0.03f, 0.05f, 0.6f), BorderColor = new Color(MenuStyle.AccentDim, 0.7f) };
                bs.SetBorderWidthAll(1);
                bs.SetCornerRadiusAll(4);
                bs.ContentMarginLeft = bs.ContentMarginRight = 10;
                bs.ContentMarginTop = bs.ContentMarginBottom = small ? 4 : 6;
                box.AddThemeStyleboxOverride("panel", bs);
                var lines = new VBoxContainer();
                lines.AddThemeConstantOverride("separation", 1);
                box.AddChild(lines);
                v.InfoList.AddChild(box);

                var top = new HBoxContainer();
                top.AddThemeConstantOverride("separation", 6);
                lines.AddChild(top);
                var no = new Label { Text = $"{i + 1}" };
                no.AddThemeFontSizeOverride("font_size", fs);
                no.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.4f));
                top.AddChild(no);

                if (a == null)
                {
                    var free = new Label { Text = "Freier Platz" };
                    free.AddThemeFontSizeOverride("font_size", fs + 1);
                    free.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.45f));
                    top.AddChild(free);
                    continue;
                }

                var name = new Label { Text = a.Name, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
                name.AddThemeFontSizeOverride("font_size", fs + 2);
                name.AddThemeColorOverride("font_color", MenuStyle.TitleColor);
                top.AddChild(name);
                var lvl = new Label { Text = a.IsMaxed ? $"Stufe {a.Level} (max.)" : $"Stufe {a.Level} / {Abilities.Ability.MaxLevel}" };
                lvl.AddThemeFontSizeOverride("font_size", fs);
                lvl.AddThemeColorOverride("font_color", MenuStyle.Accent);
                top.AddChild(lvl);

                var scaling = new Label { Text = a.ScalingLabel };
                scaling.AddThemeFontSizeOverride("font_size", fs - 1);
                scaling.AddThemeColorOverride("font_color", Abilities.Ability.ScalingColor(a.ScalingAttribute));
                lines.AddChild(scaling);

                lines.AddChild(Wrapped(a.Description, fs, MenuStyle.TextNormal));
                string stats = StatsLine(a);
                if (stats.Length > 0) lines.AddChild(Wrapped(stats, fs - 1, new Color(MenuStyle.TextNormal, 0.7f)));

                if (a.Mastery > 0)
                {
                    var m = a.Mastery == 1 ? a.MasteryA : a.MasteryB;
                    lines.AddChild(Wrapped($"★ {m.Name}: {m.Description}", fs - 1, new Color("F5A3C7")));
                }
                else if (a.IsMaxed)
                    lines.AddChild(Wrapped($"Meisterschaft offen: {a.MasteryA.Name} oder {a.MasteryB.Name}", fs - 1, new Color("F5A3C7")));
            }
        }

        private static Label Wrapped(string text, int fontSize, Color color)
        {
            var l = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            l.AddThemeFontSizeOverride("font_size", fontSize);
            l.AddThemeColorOverride("font_color", color);
            return l;
        }

        /// <summary>Aktuelle Werte in Kurzform: „Schaden 24 · Abklingzeit 1,8 s · Anzahl 3 …“.</summary>
        private static string StatsLine(Abilities.Ability a)
        {
            var s = a.GetStats(a.Level, a.Mastery);
            var parts = new List<string>();
            if (s.Damage   > 0f) parts.Add($"Schaden {s.Damage:0.#}");
            if (s.Cooldown > 0f) parts.Add($"Abklingzeit {s.Cooldown:0.#}\u00A0s");
            if (s.Count    > 0f) parts.Add($"Anzahl {s.Count:0}");
            if (s.Radius   > 0f) parts.Add($"Fläche {s.Radius:0}");
            if (s.Duration > 0f) parts.Add($"Dauer {s.Duration:0.#}\u00A0s");
            if (s.Pierce   > 0f) parts.Add($"Durchschlag {s.Pierce:0}");
            if (a.ExtraLabel != null && s.Extra != 0f)
                parts.Add(a.ExtraIsPercent ? $"{a.ExtraLabel} {s.Extra * 100f:0.#}\u00A0%" : $"{a.ExtraLabel} {s.Extra:0.#}");
            return string.Join("  ·  ", parts);
        }

        /// <summary>
        /// Schalter-Anzeige „[Y] Attribute direkt zeigen  AN/AUS“: Tastenkappe, Text und Zustand.
        /// Reine Anzeige – umgeschaltet wird nur über die Umschalt-Taste des Spielers.
        /// </summary>
        private (Control Root, System.Action<bool> Refresh) AttributeToggle(int playerIndex, bool small)
        {
            int fs = small ? 11 : 13;
            var pill = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore };
            var style = new StyleBoxFlat
            {
                BgColor = new Color(0.02f, 0.06f, 0.08f, 0.85f),
                BorderColor = MenuStyle.AccentDim,
                ContentMarginLeft = 6, ContentMarginRight = 10, ContentMarginTop = 3, ContentMarginBottom = 3,
            };
            style.SetBorderWidthAll(1);
            style.SetCornerRadiusAll(10);
            pill.AddThemeStyleboxOverride("panel", style);

            var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 8);
            pill.AddChild(row);

            // Tastenkappe
            var cap = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
            var capStyle = new StyleBoxFlat
            {
                BgColor = new Color(MenuStyle.TextNormal, 0.12f),
                BorderColor = new Color(MenuStyle.TextNormal, 0.55f),
                ContentMarginLeft = 5, ContentMarginRight = 5, ContentMarginTop = 0, ContentMarginBottom = 1,
            };
            capStyle.SetBorderWidthAll(1);
            capStyle.BorderWidthBottom = 2;
            capStyle.SetCornerRadiusAll(4);
            cap.AddThemeStyleboxOverride("panel", capStyle);
            var key = new Label { Text = PlayerInputManager.Instance?.ToggleLabel(playerIndex) ?? "Y", MouseFilter = Control.MouseFilterEnum.Ignore };
            key.AddThemeFontSizeOverride("font_size", fs);
            key.AddThemeColorOverride("font_color", MenuStyle.TitleColor);
            cap.AddChild(key);
            row.AddChild(cap);

            var text = new Label { Text = "Volle Plätze: Attribute direkt zeigen", VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
            text.AddThemeFontSizeOverride("font_size", fs);
            row.AddChild(text);

            // Kleiner Schiebeschalter + AN/AUS
            var knob = new ToggleKnob { CustomMinimumSize = new Vector2(small ? 24 : 28, small ? 12 : 14), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore };
            row.AddChild(knob);
            var state = new Label { VerticalAlignment = VerticalAlignment.Center, CustomMinimumSize = new Vector2(small ? 24 : 28, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
            state.AddThemeFontSizeOverride("font_size", fs);
            row.AddChild(state);

            void Refresh(bool on)
            {
                state.Text = on ? "AN" : "AUS";
                state.AddThemeColorOverride("font_color", on ? MenuStyle.Accent : new Color(MenuStyle.TextNormal, 0.5f));
                text.AddThemeColorOverride("font_color", on ? MenuStyle.TextNormal : new Color(MenuStyle.TextNormal, 0.65f));
                style.BorderColor = on ? MenuStyle.Accent : MenuStyle.AccentDim;
                knob.On = on;
                knob.QueueRedraw();
            }
            Refresh(GameplaySettings.GetLevelUpAttributes(playerIndex));
            return (pill, Refresh);
        }

        private void AddItem(SeatView v, Item item)
        {
            int idx = v.Items.Count;
            v.Items.Add(item);
            item.Visual.MouseEntered += () => { if (MouseMayControl(v.Player)) Select(v, idx); };
        }

        private void AddCard(SeatView v, HBoxContainer row, LevelUpOffer opt, System.Action pick, bool small)
        {
            Color tag = TagColor(opt);
            var card = new PanelContainer { CustomMinimumSize = CardSize() };
            var normal = MenuStyle.WindowBox(tag);
            if (small) { normal.ContentMarginLeft = normal.ContentMarginRight = 10; normal.ContentMarginTop = normal.ContentMarginBottom = 8; }
            var selected = (StyleBoxFlat)normal.Duplicate();
            Color pc = PlayerCount() > 1 ? CoopCamera.GetPlayerColor(v.Player) : MenuStyle.Accent;
            selected.BorderColor = pc;
            selected.BorderWidthLeft = selected.BorderWidthRight = selected.BorderWidthBottom = 3;
            selected.BorderWidthTop = 4;
            selected.ShadowColor = new Color(pc, 0.45f);
            selected.ShadowSize = 12;
            card.AddThemeStyleboxOverride("panel", normal);
            var vbox = new VBoxContainer();
            card.AddChild(vbox);

            int fs(int big) => small ? Mathf.Max(10, big - 2) : big;
            if (!string.IsNullOrEmpty(opt.Tag))
            {
                var tagLabel = new Label { Text = opt.Tag, HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
                tagLabel.AddThemeFontSizeOverride("font_size", fs(11));
                tagLabel.AddThemeColorOverride("font_color", tag);
                vbox.AddChild(tagLabel);
            }
            var nameLabel = new Label { Text = opt.Title, HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            nameLabel.AddThemeFontSizeOverride("font_size", fs(17));
            nameLabel.AddThemeColorOverride("font_color", MenuStyle.TitleColor);
            vbox.AddChild(nameLabel);

            if (opt.Ability != null && opt.Kind is OfferKind.LearnAbility or OfferKind.UpgradeAbility or OfferKind.MasteryChoice)
            {
                var scaling = new Label { Text = opt.Ability.ScalingLabel, HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
                scaling.AddThemeFontSizeOverride("font_size", fs(11));
                scaling.AddThemeColorOverride("font_color", Abilities.Ability.ScalingColor(opt.Ability.ScalingAttribute));
                vbox.AddChild(scaling);
            }
            if (!string.IsNullOrEmpty(opt.Summary) && !(small && PlayerCount() > 2))
            {
                var summary = new Label { Text = opt.Summary, HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
                summary.AddThemeFontSizeOverride("font_size", fs(11));
                summary.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.7f));
                vbox.AddChild(summary);
                var line = MenuStyle.Divider(100f);
                line.Color = new Color(tag, 0.35f);
                vbox.AddChild(line);
            }
            var desc = new Label
            {
                Text = opt.Description, HorizontalAlignment = HorizontalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            };
            desc.AddThemeFontSizeOverride("font_size", fs(12));
            vbox.AddChild(desc);

            var btn = new Button { Text = "Wählen", FocusMode = Control.FocusModeEnum.None };
            btn.AddThemeFontSizeOverride("font_size", fs(16));
            btn.Pressed += pick;
            vbox.AddChild(btn);
            row.AddChild(card);

            var item = new Item { Row = 0, Visual = card, Activate = pick, Offer = opt };
            item.Highlight = on => card.AddThemeStyleboxOverride("panel", on ? selected : normal);
            AddItem(v, item);
            // Klick irgendwo auf die Karte wählt sie ebenfalls
            card.GuiInput += e =>
            {
                if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left && MouseMayControl(v.Player)) pick();
            };
        }

        private void AddAction(SeatView v, HBoxContainer row, LevelUpOffer opt, System.Action pick, bool small)
        {
            var btn = new Button
            {
                Text = opt.Title, TooltipText = opt.Description, FocusMode = Control.FocusModeEnum.None,
                CustomMinimumSize = new Vector2(small ? 150 : 240, small ? 30 : 36),
            };
            btn.AddThemeFontSizeOverride("font_size", small ? 13 : 16);
            btn.Pressed += pick;
            if (opt.Kind == OfferKind.Back)
            {
                // „Zurück“ liegt fest auf B (Rücktaste) – nicht per Stick anwählbar, die Maus klickt
                row.AddChild(MenuKeys.KeyButton(opt.Title, PlayerInputManager.Instance?.CancelLabel(v.Player) ?? "B", pick,
                                                small ? 150 : 240, small ? 13 : 16));
                btn.Free();
                return;
            }
            row.AddChild(btn);
            Color pc = PlayerCount() > 1 ? CoopCamera.GetPlayerColor(v.Player) : MenuStyle.Accent;
            var item = new Item { Row = 1, Visual = btn, Activate = pick, Offer = opt };
            item.Highlight = on =>
            {
                if (!on) { btn.RemoveThemeStyleboxOverride("normal"); btn.RemoveThemeColorOverride("font_color"); return; }
                if (MenuStyle.Theme.GetStylebox("hover", "Button").Duplicate() is StyleBoxFlat box)
                {
                    box.BorderColor = pc;
                    box.BorderWidthTop = box.BorderWidthBottom = box.BorderWidthRight = 2;
                    btn.AddThemeStyleboxOverride("normal", box);
                }
                btn.AddThemeColorOverride("font_color", Colors.White);
            };
            AddItem(v, item);
        }

        private void Select(SeatView v, int index)
        {
            if (v.Items.Count == 0) return;
            index = Mathf.Clamp(index, 0, v.Items.Count - 1);
            if (v.Selected >= 0 && v.Selected < v.Items.Count) v.Items[v.Selected].Highlight?.Invoke(false);
            v.Selected = index;
            v.Items[index].Highlight?.Invoke(true);
            UpdateStrip(v, v.Items[index].Offer);
        }

        // ─── Fähigkeitsleiste (bisheriger Build) ─────────────────────────

        private float StripHeight() => PlayerCount() switch { 1 => 74, 2 => 66, _ => 58 };

        private Control BuildStripFor(SeatView v)
        {
            int n = PlayerCount();
            bool small = n > 1;
            var strip = new BuildStrip();
            var wrap = new VBoxContainer();
            wrap.AddThemeConstantOverride("separation", 3);
            var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            row.AddThemeConstantOverride("separation", small ? 8 : 18);
            wrap.AddChild(row);

            for (int i = 0; i < strip.Chips.Length; i++)
            {
                var chip = new AbilityChip();
                var panel = new PanelContainer { CustomMinimumSize = new Vector2(CardSize().X, 0) };
                chip.Box = new StyleBoxFlat { BgColor = new Color(0f, 0.03f, 0.05f, 0.55f) };
                chip.Box.SetCornerRadiusAll(4);
                chip.Box.ContentMarginLeft = chip.Box.ContentMarginRight = 8;
                chip.Box.ContentMarginTop = chip.Box.ContentMarginBottom = n > 2 ? 2 : 4;
                panel.AddThemeStyleboxOverride("panel", chip.Box);
                var lines = new VBoxContainer();
                lines.AddThemeConstantOverride("separation", 0);
                panel.AddChild(lines);

                var top = new HBoxContainer();
                top.AddThemeConstantOverride("separation", 4);
                lines.AddChild(top);
                var slotNo = new Label { Text = $"{i + 1}" };
                slotNo.AddThemeFontSizeOverride("font_size", small ? 10 : 11);
                slotNo.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.4f));
                top.AddChild(slotNo);
                chip.Name = new Label { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, ClipText = true };
                chip.Name.AddThemeFontSizeOverride("font_size", n > 2 ? 11 : small ? 12 : 14);
                top.AddChild(chip.Name);
                chip.Tag = new Label();
                chip.Tag.AddThemeFontSizeOverride("font_size", small ? 10 : 11);
                top.AddChild(chip.Tag);

                var bottom = new HBoxContainer();
                bottom.AddThemeConstantOverride("separation", 6);
                lines.AddChild(bottom);
                chip.Pips = new LevelPips { CustomMinimumSize = new Vector2(Abilities.Ability.MaxLevel * 7, 10), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
                bottom.AddChild(chip.Pips);
                chip.Note = new Label { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, HorizontalAlignment = HorizontalAlignment.Right, ClipText = true };
                chip.Note.AddThemeFontSizeOverride("font_size", small ? 10 : 11);
                bottom.AddChild(chip.Note);

                row.AddChild(panel);
                strip.Chips[i] = chip;
            }

            // Einfache Labels (ein RichTextLabel misst beim Aufbau mit Breite 0 und wird riesig hoch)
            strip.Attrs = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
            strip.Attrs.AddThemeConstantOverride("separation", small ? 10 : 16);
            foreach (StatAttribute at in System.Enum.GetValues(typeof(StatAttribute)))
            {
                var cell = new HBoxContainer();
                cell.AddThemeConstantOverride("separation", 3);
                var name = new Label { Text = ItemInfo.Short(at) };
                name.AddThemeFontSizeOverride("font_size", small ? 11 : 12);
                name.AddThemeColorOverride("font_color", ItemInfo.AttributeColor(at));
                cell.AddChild(name);
                var value = new Label();
                value.AddThemeFontSizeOverride("font_size", small ? 11 : 12);
                value.AddThemeColorOverride("font_color", MenuStyle.TextNormal);
                cell.AddChild(value);
                var plus = new Label();
                plus.AddThemeFontSizeOverride("font_size", small ? 11 : 12);
                plus.AddThemeColorOverride("font_color", ItemInfo.Better);
                cell.AddChild(plus);
                strip.Attrs.AddChild(cell);
                strip.AttrLabels[at] = (value, plus);
            }
            wrap.AddChild(strip.Attrs);

            // Hinweis auf die Info-Taste, rechts neben den Attributen (kostet keine Höhe)
            var infoHint = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            infoHint.AddThemeConstantOverride("separation", 4);
            infoHint.AddChild(KeyCap(PlayerInputManager.Instance?.InfoLabel(v.Player) ?? "X", small ? 10 : 11));
            var infoText = new Label { Text = "Details", VerticalAlignment = VerticalAlignment.Center };
            infoText.AddThemeFontSizeOverride("font_size", small ? 11 : 12);
            infoText.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.7f));
            infoHint.AddChild(infoText);
            strip.Attrs.AddChild(new Control { CustomMinimumSize = new Vector2(small ? 4 : 10, 0) });
            strip.Attrs.AddChild(infoHint);

            v.Strip = strip;
            UpdateStrip(v, null);
            if (v.InfoOpen) RefreshInfo(v); // Fähigkeiten können sich seit dem letzten Öffnen geändert haben
            return wrap;
        }

        /// <summary>
        /// Zeigt die drei Plätze; mit <paramref name="offer"/> zusätzlich, was die gewählte Karte ändert:
        /// Aufwertung (gold, neue Stufen-Punkte), Meisterschaft (rosa), Ersetzen (rot), Neu in freien Platz (grün).
        /// </summary>
        private void UpdateStrip(SeatView v, LevelUpOffer offer)
        {
            if (v.Strip == null) return;
            var player = FindPlayer(v.Player);
            var mgr = player?.Abilities;
            if (mgr == null) return;

            int target = -1;
            if (offer != null)
                target = offer.Kind switch
                {
                    OfferKind.UpgradeAbility or OfferKind.MasteryChoice => System.Array.IndexOf(mgr.Slots, offer.Ability),
                    OfferKind.ReplaceSlot  => offer.Slot,
                    OfferKind.LearnAbility => mgr.FreeSlot(),
                    _                      => -1,
                };
            Color hl = offer != null ? TagColor(offer) : Colors.White;

            for (int i = 0; i < v.Strip.Chips.Length; i++)
            {
                var chip = v.Strip.Chips[i];
                var a = mgr.Slots[i];
                bool hit = i == target;
                chip.Box.BorderColor = hit ? hl : new Color(MenuStyle.AccentDim, 0.7f);
                chip.Box.SetBorderWidthAll(hit ? 2 : 1);
                chip.Note.Text = "";
                chip.Note.AddThemeColorOverride("font_color", hit ? hl : new Color(MenuStyle.TextNormal, 0.6f));

                if (a == null)
                {
                    bool learn = hit && offer.Kind == OfferKind.LearnAbility;
                    chip.Name.Text = learn ? $"NEU: {offer.Ability.Name}" : "Freier Platz";
                    chip.Name.AddThemeColorOverride("font_color", learn ? hl : new Color(MenuStyle.TextNormal, 0.45f));
                    chip.Tag.Text = learn ? offer.Ability.ScalingShort : "";
                    if (learn) chip.Tag.AddThemeColorOverride("font_color", Abilities.Ability.ScalingColor(offer.Ability.ScalingAttribute));
                    chip.Pips.Set(learn ? 1 : 0, learn ? 1 : 0, hl);
                    continue;
                }

                chip.Name.Text = a.Name;
                chip.Name.AddThemeColorOverride("font_color", MenuStyle.TitleColor);
                chip.Tag.Text = a.ScalingShort;
                chip.Tag.AddThemeColorOverride("font_color", Abilities.Ability.ScalingColor(a.ScalingAttribute));
                int preview = a.Level;
                if (a.Mastery > 0) chip.Note.Text = $"★ {a.MasteryName}";
                else if (a.IsMaxed) chip.Note.Text = "Meisterschaft offen";
                if (hit)
                {
                    switch (offer.Kind)
                    {
                        case OfferKind.UpgradeAbility:
                            preview = Mathf.Min(a.Level + LevelUpSystem.UpgradeSteps, Abilities.Ability.MaxLevel);
                            chip.Note.Text = preview >= Abilities.Ability.MaxLevel ? "→ Meisterschaft" : $"→ Stufe {preview}";
                            break;
                        case OfferKind.MasteryChoice:
                            chip.Note.Text = $"★ {offer.Title}";
                            break;
                        case OfferKind.ReplaceSlot:
                            chip.Note.Text = $"→ {offer.Ability.Name}";
                            break;
                    }
                }
                chip.Pips.Set(a.Level, preview, hit ? hl : MenuStyle.Accent, a.Mastery > 0);
            }

            // Attribute: „INT 12 · STR 8 …“, bei einer Attribut-Karte mit +N
            foreach (var (at, (value, plus)) in v.Strip.AttrLabels)
            {
                value.Text = player.Stats.Get(at).ToString();
                plus.Text = offer != null && offer.Kind == OfferKind.Attribute && offer.Attribute == at ? $"+{at.PointsPerPick()}" : "";
            }
        }

        private void Move(SeatView v, PlayerInputManager.MenuAction action)
        {
            if (v.Items.Count == 0) return;
            var cur = v.Items[v.Selected];
            if (action is PlayerInputManager.MenuAction.Left or PlayerInputManager.MenuAction.Right)
            {
                var row = v.Items.FindAll(it => it.Row == cur.Row);
                int i = row.IndexOf(cur) + (action == PlayerInputManager.MenuAction.Right ? 1 : -1);
                Select(v, v.Items.IndexOf(row[(i + row.Count) % row.Count]));
                return;
            }
            int dir = action == PlayerInputManager.MenuAction.Down ? 1 : -1;
            for (int r = cur.Row + dir; r >= 0 && r <= 2; r += dir)
            {
                var row = v.Items.FindAll(it => it.Row == r);
                if (row.Count == 0) continue;
                // ungefähr gleiche Spalte
                var curRow = v.Items.FindAll(it => it.Row == cur.Row);
                float t = curRow.Count > 1 ? curRow.IndexOf(cur) / (float)(curRow.Count - 1) : 0f;
                Select(v, v.Items.IndexOf(row[Mathf.RoundToInt(t * (row.Count - 1))]));
                return;
            }
        }

        // ─── Eingabe ──────────────────────────────────────────────────────

        private bool MouseMayControl(int owner)
        {
            var input = PlayerInputManager.Instance;
            if (input == null || PlayerCount() <= 1 || input.MasterControl) return true;
            int slot = input.GetSlotForEvent(new InputEventMouseMotion());
            return slot < 0 || slot == owner || input.IsWaitingForPad(owner);
        }

        private SeatView ViewUnderMouse()
        {
            Vector2 m = _backdrop.GetGlobalMousePosition();
            foreach (var v in _views.Values)
                if (IsInstanceValid(v.Root) && v.Root.GetGlobalRect().HasPoint(m)) return v;
            return null;
        }

        public override void _Input(InputEvent e)
        {
            if (!_backdrop.Visible || _system == null) return;
            if (PauseController.IsPausedFor(PauseController.Menu)) return; // Pausenmenü liegt darüber

            var input = PlayerInputManager.Instance;
            if (e is InputEventMouse)
            {
                // Maus nur im eigenen Bereich (Mastercontrol: überall); die Checkbox geht immer
                if (_masterToggle.IsVisibleInTree() && _masterToggle.GetGlobalRect().HasPoint(_masterToggle.GetGlobalMousePosition())) return;
                var under = ViewUnderMouse();
                if (under != null && !MouseMayControl(under.Player)) GetViewport().SetInputAsHandled();
                return;
            }
            if (e is not (InputEventKey or InputEventJoypadButton or InputEventJoypadMotion)) return;

            // Pause (Start) bleibt dem Pausenmenü überlassen
            if (e is InputEventJoypadButton { ButtonIndex: JoyButton.Start }) return;
            // Esc: „Zurück“, falls der Tastaturspieler gerade einen Zurück-Schritt hat – sonst Pausenmenü
            if (e is InputEventKey { Keycode: Key.Escape } || e is InputEventKey { PhysicalKeycode: Key.Escape })
            {
                if (input == null || !e.IsPressed() || e.IsEcho()) return;
                int es = PlayerCount() <= 1 ? (_views.Count > 0 ? FirstKey() : -1) : input.GetSlotForEvent(e);
                if (!_views.TryGetValue(es, out var ev) || ev.Done || ev.InfoOpen) return;
                var opts = _system.OptionsFor(ev.Player);
                for (int i = 0; i < opts.Count; i++)
                    if (opts[i].Kind == OfferKind.Back)
                    {
                        GetViewport().SetInputAsHandled();
                        _system.SelectSkill(ev.Player, i);
                        return;
                    }
                return;
            }

            GetViewport().SetInputAsHandled(); // keine Godot-Fokusnavigation – wir steuern selbst
            if (input == null) return;

            // Umschalt-Taste: „Attribute direkt zeigen“ (nur im eigenen Bereich)
            if (PlayerInputManager.IsToggleEvent(e))
            {
                int ts = input.GetSlotForEvent(e);
                if (PlayerCount() <= 1) ts = _views.Count > 0 ? FirstKey() : ts;
                if (_views.TryGetValue(ts, out var tv) && !tv.Done && !tv.InfoOpen) tv.ToggleAttributes?.Invoke();
                return;
            }

            // Info-Taste: Details der gelernten Fähigkeiten ein-/ausblenden (auch beim Warten)
            if (PlayerInputManager.IsInfoEvent(e))
            {
                int s = input.GetSlotForEvent(e);
                if (PlayerCount() <= 1) s = _views.Count > 0 ? FirstKey() : s;
                if (_views.TryGetValue(s, out var iv)) SetInfoOpen(iv, !iv.InfoOpen);
                return;
            }

            var action = input.ReadMenuAction(e);
            if (action == PlayerInputManager.MenuAction.None) return;

            int slot = input.GetSlotForEvent(e);
            if (PlayerCount() <= 1) slot = _views.Count > 0 ? FirstKey() : slot; // solo: jedes Gerät
            if (!_views.TryGetValue(slot, out var v) || v.Done)
            {
                // Fertig oder kein eigener Bereich: einem Spieler mit getrenntem Controller helfen
                v = null;
                foreach (var other in _views.Values)
                    if (!other.Done && input.IsWaitingForPad(other.Player)) { v = other; break; }
                if (v == null) return;
            }

            // Offenes Info-Fenster verdeckt die Karten: dann nicht blind wählen, B schließt es
            if (v.InfoOpen)
            {
                if (action == PlayerInputManager.MenuAction.Cancel) SetInfoOpen(v, false);
                return;
            }

            switch (action)
            {
                case PlayerInputManager.MenuAction.Confirm:
                    if (v.Selected < v.Items.Count) v.Items[v.Selected].Activate?.Invoke();
                    break;
                case PlayerInputManager.MenuAction.Cancel:
                    // „Zurück“, falls angeboten
                    var options = _system.OptionsFor(v.Player);
                    int back = -1;
                    for (int i = 0; i < options.Count; i++) if (options[i].Kind == OfferKind.Back) back = i;
                    if (back >= 0) _system.SelectSkill(v.Player, back);
                    break;
                default:
                    Move(v, action);
                    break;
            }
        }

        private int FirstKey() { foreach (var k in _views.Keys) return k; return -1; }

        // ─── Abschluss ────────────────────────────────────────────────────

        private void OnPlayerDone(int playerIndex)
        {
            if (!_backdrop.Visible) return;
            ShowWaiting(GetView(playerIndex));
        }

        private void OnSelectionFinished()
        {
            _backdrop.Visible = false;
            foreach (var v in _views.Values) if (IsInstanceValid(v.Root)) v.Root.QueueFree();
            _views.Clear();
            PauseController.Release(this, PauseController.LevelUp);
        }

        private static Color TagColor(LevelUpOffer o) => o.Kind switch
        {
            OfferKind.LearnAbility   => new Color(0.55f, 1f, 0.55f),
            OfferKind.UpgradeAbility => new Color(1f, 0.85f, 0.4f),
            OfferKind.MasteryChoice  => new Color(1f, 0.6f, 1f),
            OfferKind.ReplaceSlot    => new Color(1f, 0.55f, 0.45f),
            _                        => new Color(0.7f, 0.85f, 1f),
        };
    }
}

namespace SurvivorGame.UI
{
    /// <summary>Stufen-Punkte einer Fähigkeit (1–8); neue Stufen einer Aufwertung in der Kartenfarbe.</summary>
    public partial class LevelPips : Control
    {
        private int   _level, _preview;
        private Color _color = MenuStyle.Accent;
        private bool  _mastered;

        public void Set(int level, int preview, Color color, bool mastered = false)
        {
            _level = level; _preview = preview; _color = color; _mastered = mastered;
            QueueRedraw();
        }

        public override void _Draw()
        {
            int max = Abilities.Ability.MaxLevel;
            float step = Size.X / max;
            float d = Mathf.Min(step - 2f, Size.Y);
            float y = (Size.Y - d) / 2f;
            Color full = _mastered ? new Color("FF99FF") : MenuStyle.TextNormal;
            for (int i = 0; i < max; i++)
            {
                var r = new Rect2(i * step, y, d, d);
                if (i < _level)        DrawRect(r, full);
                else if (i < _preview) DrawRect(r, _color);
                else                   DrawRect(r, new Color(MenuStyle.TextNormal, 0.18f));
            }
        }
    }

    /// <summary>Kleiner Schiebeschalter für die Level-Up-Schalteranzeige.</summary>
    public partial class ToggleKnob : Control
    {
        public bool On;

        public override void _Draw()
        {
            var r = new Rect2(Vector2.Zero, Size);
            var track = new StyleBoxFlat { BgColor = On ? new Color(MenuStyle.Accent, 0.55f) : new Color(MenuStyle.TextNormal, 0.15f) };
            track.SetCornerRadiusAll((int)(Size.Y / 2f));
            DrawStyleBox(track, r);
            float d = Size.Y - 4f;
            var c = new Vector2(On ? Size.X - 2f - d / 2f : 2f + d / 2f, Size.Y / 2f);
            DrawCircle(c, d / 2f, On ? MenuStyle.TitleColor : new Color(MenuStyle.TextNormal, 0.55f));
        }
    }
}
