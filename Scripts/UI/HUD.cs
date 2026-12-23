using Godot;
using System.Collections.Generic;
using SurvivorGame.Combat;

namespace SurvivorGame.UI
{
    /// <summary>
    /// In-Game HUD für 1–4 Spieler (GamesPlan 13.3):
    ///   - Je Spieler ein Feld in einer Bildschirmecke (P1 oben links, P2 oben rechts,
    ///     P3 unten links, P4 unten rechts): schlanke Box mit Name, HP-Balken in Spielerfarbe, Lebenszahlen
    ///     und Gold; darunter frei stehend die Fähigkeits-Icons (Abklingzeit-Uhr, Stufe) und dünn die
    ///     Leiste des Charakter-Merkmals (z. B. Seelen bis zum Seelensturm).
    ///   - Oben mittig: gemeinsames Level, XP-Balken, Spielzeit, Endboss-Countdown.
    ///   - Name und Lebensbalken des Bosses, sobald der Endboss erscheint.
    ///
    /// GameWorld ruft Setup() auf, nachdem die Spieler gespawnt wurden.
    /// </summary>
    public partial class HUD : Control
    {
        private class PlayerPanel
        {
            public Player      Player;
            public ProgressBar HpBar;
            public Label       HpLabel;
            public Label       GoldLabel;
            public ProgressBar TraitBar;   // z. B. Seelen bis zum nächsten Sturm
            public AbilitySlotIcon[] Slots; // Fähigkeiten mit Abklingzeit-Uhr
        }

        private readonly Dictionary<int, PlayerPanel> _panels = new();

        private ProgressBar  _xpBar;
        private Label        _levelLabel;
        private Label        _timerLabel;
        private Label        _bossTimerLabel;
        private Label        _messageLabel;
        private ProgressBar  _bossBar;
        private Label        _bossHpLabel;
        private Label        _bossNameLabel;
        private EnemySpawner _spawner;
        private float        _elapsedSeconds;
        private float        _messageTime;

        public override void _Ready()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            Theme       = MenuStyle.Theme;
            BuildTopBar();
            BuildMessage();
        }

        public void Setup(ExperienceSystem xp, EnemySpawner spawner,
                          Tombs.TombManager tombs = null, FogOfWar fog = null, MapGenerator map = null)
        {
            _spawner = spawner;

            if (tombs != null)
            {
                // Leuchten am Rand liegt hinter allen anderen HUD-Elementen
                var glow = new TombGlowHint { Name = "TombGlowHint" };
                AddChild(glow);
                MoveChild(glow, 0);
                glow.Setup(tombs);
                tombs.Announcement += ShowMessage;
            }

            if (fog != null && map != null)
            {
                var minimap = new Minimap { Name = "Minimap" };
                AddChild(minimap);
                minimap.Setup(fog, map);
            }

            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player player)
                    AddPlayerPanel(player);

            xp.ExperienceChanged += OnXpChanged;
            xp.GoldChanged       += OnGoldChanged;
            xp.LevelUp           += lvl => _levelLabel.Text = $"Lv. {lvl}";
            OnXpChanged(xp.CurrentXp, xp.XpRequired);

            spawner.BossSpawned  += () => ShowMessage("Skarnyx, die Gewitterschwinge, ist erschienen!", 4f);
            spawner.BossDefeated += () => ShowMessage("Die Gewitterschwinge ist besiegt!", 4f);
        }

        public override void _Process(double delta)
        {
            _elapsedSeconds += (float)delta;
            _timerLabel.Text = FormatTime(_elapsedSeconds);

            if (_spawner != null)
            {
                float left = _spawner.BossTimeLeft;
                _bossTimerLabel.Visible = left > 0f;
                _bossTimerLabel.Text    = $"Endboss in {FormatTime(left)}";
            }

            UpdateBossBar();

            foreach (var panel in _panels.Values)
                if (IsInstanceValid(panel.Player)) UpdateTraitBar(panel.TraitBar, panel.Player.Abilities?.Trait);

            if (_messageTime > 0f)
            {
                _messageTime -= (float)delta;
                _messageLabel.Modulate = new Color(1, 1, 1, Mathf.Clamp(_messageTime, 0f, 1f));
            }
        }

        public void ShowMessage(string text, float seconds)
        {
            _messageLabel.Text = text;
            _messageTime       = seconds;
        }

        // ─── Aufbau ──────────────────────────────────────────────────────

        private void BuildTopBar()
        {
            var top = new VBoxContainer
            {
                AnchorLeft   = 0.5f, AnchorRight = 0.5f,
                OffsetLeft   = -200f, OffsetRight = 200f, OffsetTop = 8f,
                MouseFilter  = MouseFilterEnum.Ignore,
            };
            AddChild(top);

            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            top.AddChild(row);

            _levelLabel = OutlinedLabel("Lv. 1", 16, MenuStyle.Accent);
            row.AddChild(_levelLabel);

            _timerLabel = OutlinedLabel("00:00", 20, MenuStyle.TitleColor);
            _timerLabel.HorizontalAlignment = HorizontalAlignment.Center;
            _timerLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(_timerLabel);

            _bossTimerLabel = OutlinedLabel("", 12);
            row.AddChild(_bossTimerLabel);

            _xpBar = new ProgressBar
            {
                MaxValue          = 100, ShowPercentage = false,
                CustomMinimumSize = new Vector2(400, 10),
                MouseFilter       = MouseFilterEnum.Ignore,
            };
            _xpBar.AddThemeStyleboxOverride("fill", FillStyle(MenuStyle.Accent));
            top.AddChild(_xpBar);

            // Name des Bosses über seinem Lebensbalken
            _bossNameLabel = OutlinedLabel("", 17, MenuStyle.TitleColor);
            _bossNameLabel.HorizontalAlignment = HorizontalAlignment.Center;
            _bossNameLabel.Visible = false;
            top.AddChild(_bossNameLabel);

            _bossBar = new ProgressBar
            {
                MaxValue          = 1, ShowPercentage = false, Visible = false,
                CustomMinimumSize = new Vector2(400, 18),
                MouseFilter       = MouseFilterEnum.Ignore,
            };
            _bossBar.AddThemeStyleboxOverride("fill", FillStyle(new Color("#9E2228")));
            top.AddChild(_bossBar);

            // Lebenspunkte als Zahl mittig im Balken
            _bossHpLabel = OutlinedLabel("", 12, MenuStyle.TitleColor);
            _bossHpLabel.HorizontalAlignment = HorizontalAlignment.Center;
            _bossHpLabel.VerticalAlignment   = VerticalAlignment.Center;
            _bossHpLabel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            _bossBar.AddChild(_bossHpLabel);
        }

        private void BuildMessage()
        {
            _messageLabel = OutlinedLabel("", 26);
            MenuStyle.StyleTitle(_messageLabel, 26);
            _messageLabel.AnchorLeft  = 0f; _messageLabel.AnchorRight = 1f;
            _messageLabel.AnchorTop   = 0.3f; _messageLabel.AnchorBottom = 0.3f;
            _messageLabel.HorizontalAlignment = HorizontalAlignment.Center;
            _messageLabel.Modulate = new Color(1, 1, 1, 0);
            AddChild(_messageLabel);
        }

        private void AddPlayerPanel(Player player)
        {
            int   index = player.PlayerIndex;
            Color color = player.PlayerColor;
            bool  right  = index is 1 or 3;
            bool  bottom = index is 2 or 3;

            // Ecke: Glasbox in Spielerfarbe und darunter frei stehend die Fähigkeiten
            // (unten liegende Spieler: Fähigkeiten über der Box, alles wächst vom Bildschirmrand weg)
            var corner = new VBoxContainer
            {
                AnchorLeft     = right ? 1f : 0f, AnchorRight  = right ? 1f : 0f,
                AnchorTop      = bottom ? 1f : 0f, AnchorBottom = bottom ? 1f : 0f,
                OffsetLeft     = right ? -250f : 10f,
                OffsetRight    = right ? -10f : 250f,
                OffsetTop      = bottom ? -10f : 10f,
                OffsetBottom   = bottom ? -10f : 10f,
                GrowHorizontal = right ? GrowDirection.Begin : GrowDirection.End,
                GrowVertical   = bottom ? GrowDirection.Begin : GrowDirection.End,
                MouseFilter    = MouseFilterEnum.Ignore,
            };
            corner.AddThemeConstantOverride("separation", 5);
            AddChild(corner);

            var frame = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
            frame.AddThemeStyleboxOverride("panel", MenuStyle.HudBox(color));
            var box = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            box.AddThemeConstantOverride("separation", 3);
            frame.AddChild(box);

            var name = OutlinedLabel($"P{index + 1}  {player.DisplayName}", 14, color);
            box.AddChild(name);

            var bar = new ProgressBar
            {
                MinValue          = 0, MaxValue = player.MaxHp, Value = player.CurrentHp,
                ShowPercentage    = false,
                CustomMinimumSize = new Vector2(220, 16),
                MouseFilter       = MouseFilterEnum.Ignore,
            };
            bar.AddThemeStyleboxOverride("fill", FillStyle(color));
            box.AddChild(bar);

            var info = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            box.AddChild(info);
            var hpLabel   = OutlinedLabel("", 11);
            var goldLabel = OutlinedLabel("Gold: 0", 11, new Color("#FFCC44"));
            goldLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            goldLabel.HorizontalAlignment = HorizontalAlignment.Right;
            info.AddChild(hpLabel);
            info.AddChild(goldLabel);

            // Fähigkeiten: Icons mit Abklingzeit-Uhr und Stufe; darunter dünn die Leiste des Merkmals
            var abilities = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            abilities.AddThemeConstantOverride("separation", 3);
            var iconRow = new HBoxContainer
            {
                MouseFilter = MouseFilterEnum.Ignore,
                Alignment   = right ? BoxContainer.AlignmentMode.End : BoxContainer.AlignmentMode.Begin,
            };
            iconRow.AddThemeConstantOverride("separation", 4);
            abilities.AddChild(iconRow);
            var slots = new AbilitySlotIcon[Abilities.AbilityManager.SlotCount];
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i] = new AbilitySlotIcon(34f);
                iconRow.AddChild(slots[i]);
            }
            var traitBar = new ProgressBar
            {
                MinValue = 0, MaxValue = 1, Step = 0, ShowPercentage = false, Visible = false,
                CustomMinimumSize = new Vector2(3 * 34 + 8, 4), MouseFilter = MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = right ? SizeFlags.ShrinkEnd : SizeFlags.ShrinkBegin,
            };
            abilities.AddChild(traitBar);

            if (bottom) { corner.AddChild(abilities); corner.AddChild(frame); }
            else        { corner.AddChild(frame); corner.AddChild(abilities); }

            var panel = new PlayerPanel
            {
                Player = player, HpBar = bar, HpLabel = hpLabel, GoldLabel = goldLabel, TraitBar = traitBar, Slots = slots,
            };
            _panels[index] = panel;

            // Index aus dem Spieler selbst – nicht aus einer Schleifenvariable (früherer Closure-Bug)
            player.HpChanged     += (cur, max) => OnHpChanged(panel, cur, max);
            player.PlayerDied    += () => panel.HpLabel.Text = "Geist – Mitspieler kann wiederbeleben";
            player.PlayerRevived += () => OnHpChanged(panel, player.CurrentHp, player.MaxHp);
            OnHpChanged(panel, player.CurrentHp, player.MaxHp);
            if (player.Abilities != null) player.Abilities.AbilitiesChanged += () => UpdateAbilitySlots(panel);
            UpdateAbilitySlots(panel);
        }

        // ─── Updates ──────────────────────────────────────────────────────

        private static void OnHpChanged(PlayerPanel panel, float current, float max)
        {
            panel.HpBar.MaxValue = max;
            panel.HpBar.Value    = current;
            if (!panel.Player.IsDead)
                panel.HpLabel.Text = panel.Player.Shield > 0.5f
                    ? $"{(int)current}/{(int)max}  +{(int)panel.Player.Shield} Schild"
                    : $"{(int)current}/{(int)max}";
        }

        private void OnGoldChanged(int playerIndex, int gold)
        {
            if (_panels.TryGetValue(playerIndex, out var panel))
                panel.GoldLabel.Text = $"Gold: {gold}";
        }

        private void OnXpChanged(int current, int required)
        {
            _xpBar.MaxValue = required;
            _xpBar.Value    = current;
        }

        private static void UpdateAbilitySlots(PlayerPanel panel)
        {
            var mgr = panel.Player.Abilities;
            for (int i = 0; i < panel.Slots.Length; i++)
                panel.Slots[i].Ability = mgr?.Slots[i];
        }

        private const string EndBossName = "Skarnyx, die Gewitterschwinge";

        private void UpdateBossBar()
        {
            var boss = GetTree().GetFirstNodeInGroup("boss") as EnemyBase;
            _bossBar.Visible = boss != null && IsInstanceValid(boss);
            _bossNameLabel.Visible = _bossBar.Visible;
            if (!_bossBar.Visible) return;
            _bossNameLabel.Text = string.IsNullOrEmpty(boss.DisplayTitle) ? EndBossName : boss.DisplayTitle;
            _bossBar.Value = boss.HpRatio;
            _bossHpLabel.Text = $"{Mathf.CeilToInt(Mathf.Max(0f, boss.Health))} / {Mathf.CeilToInt(boss.MaxHp)}";
        }

        // ─── Hilfen ───────────────────────────────────────────────────────

        private static string FormatTime(float seconds)
        {
            int s = Mathf.Max(0, (int)seconds);
            return $"{s / 60:00}:{s % 60:00}";
        }

        private static Label OutlinedLabel(string text, int size, Color? color = null)
        {
            var label = new Label { Text = text, MouseFilter = MouseFilterEnum.Ignore };
            MenuStyle.StyleOutlined(label, size, color);
            return label;
        }

        private static StyleBoxFlat FillStyle(Color color) => MenuStyle.BarFill(color);

        /// <summary>Leiste des Charakter-Merkmals (z. B. Seelen bis zum nächsten Seelensturm).</summary>
        private static void UpdateTraitBar(ProgressBar bar, Abilities.CharacterTrait trait)
        {
            float? meter = trait?.Meter;
            bar.Visible = meter.HasValue;
            if (!meter.HasValue) return;
            bar.Value = Mathf.Clamp(meter.Value, 0f, 1f);
            if (!bar.HasMeta("fill_color") || (Color)bar.GetMeta("fill_color") != trait.MeterColor)
            {
                bar.SetMeta("fill_color", trait.MeterColor);
                bar.AddThemeStyleboxOverride("fill", FillStyle(trait.MeterColor));
            }
        }
    }
}
