using Godot;
using System.Collections.Generic;
using SurvivorGame.Combat;

namespace SurvivorGame.UI
{
    /// <summary>
    /// In-Game HUD für 1–4 Spieler (GamesPlan 13.3):
    ///   - Je Spieler ein Feld in einer Bildschirmecke (P1 oben links, P2 oben rechts,
    ///     P3 unten links, P4 unten rechts) mit HP-Balken in Spielerfarbe, Gold und Set-Status.
    ///   - Oben mittig: gemeinsames Level, XP-Balken, Spielzeit, Endboss-Countdown.
    ///   - Boss-Lebensbalken, sobald der Endboss erscheint.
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
            public Label       SetLabel;
            public Label       AbilityLabel;
            public Label       TraitLabel;
            public ProgressBar TraitBar;   // z. B. Seelen bis zum nächsten Sturm
            public TextureRect[] SlotIcons; // getragene Set-Teile (Kopf, Brust, Hände, Füße)
            public StyleBoxFlat  FrameBox;  // Glasbox des Feldes (blitzt bei „Set bereit" auf)
            public Color         FrameBg;
            public Color         FrameBorder;
            public float         Flash;     // 1 → 0 während des Aufblitzens
            public Color         FlashColor;
        }

        private readonly Dictionary<int, PlayerPanel> _panels = new();

        private ProgressBar  _xpBar;
        private Label        _levelLabel;
        private Label        _timerLabel;
        private Label        _bossTimerLabel;
        private Label        _messageLabel;
        private ProgressBar  _bossBar;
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

            spawner.BossSpawned  += () => ShowMessage("Der Endboss ist erschienen!", 4f);
            spawner.BossDefeated += () => ShowMessage("Endboss besiegt!", 4f);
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
            {
                UpdateSetLabel(panel);
                UpdateFlash(panel, (float)delta);
                var trait = panel.Player.Abilities?.Trait;
                panel.TraitLabel.Text = trait?.StatusText ?? "";
                UpdateTraitBar(panel.TraitBar, trait);
            }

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

            _bossBar = new ProgressBar
            {
                MaxValue          = 1, ShowPercentage = false, Visible = false,
                CustomMinimumSize = new Vector2(400, 14),
                MouseFilter       = MouseFilterEnum.Ignore,
            };
            _bossBar.AddThemeStyleboxOverride("fill", FillStyle(new Color("#9E2228")));
            top.AddChild(_bossBar);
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

            // Glasbox in Spielerfarbe; wächst vom Bildschirmrand weg (unten: nach oben)
            var frame = new PanelContainer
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
            var frameBox = MenuStyle.HudBox(color);
            frame.AddThemeStyleboxOverride("panel", frameBox);
            AddChild(frame);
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

            // Getragene Set-Teile als Icons, daneben Set-Status
            var setRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            setRow.AddThemeConstantOverride("separation", 3);
            box.AddChild(setRow);
            var slotIcons = new TextureRect[Equipment.EquipmentSetData.SlotCount];
            for (int i = 0; i < slotIcons.Length; i++)
            {
                var slotFrame = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
                var slotBox   = MenuStyle.BarTrack();
                slotBox.SetContentMarginAll(1);
                slotFrame.AddThemeStyleboxOverride("panel", slotBox);
                slotIcons[i] = ItemIcons.Rect(null, 22f);
                slotFrame.AddChild(slotIcons[i]);
                setRow.AddChild(slotFrame);
            }
            var setLabel = OutlinedLabel("", 11);
            setLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            setLabel.VerticalAlignment   = VerticalAlignment.Center;
            setRow.AddChild(setLabel);

            // Fähigkeiten-Plätze (Stufe, Meisterschaft) und Charakter-Merkmal
            var abilityLabel = OutlinedLabel("", 11);
            box.AddChild(abilityLabel);
            var traitLabel = OutlinedLabel("", 11);
            traitLabel.AddThemeColorOverride("font_color", new Color(1f, 0.9f, 0.7f));
            box.AddChild(traitLabel);
            var traitBar = new ProgressBar
            {
                MinValue = 0, MaxValue = 1, Step = 0, ShowPercentage = false, Visible = false,
                CustomMinimumSize = new Vector2(220, 6), MouseFilter = MouseFilterEnum.Ignore,
            };
            box.AddChild(traitBar);

            var panel = new PlayerPanel
            {
                Player = player, HpBar = bar, HpLabel = hpLabel, GoldLabel = goldLabel, SetLabel = setLabel,
                AbilityLabel = abilityLabel, TraitLabel = traitLabel, TraitBar = traitBar, SlotIcons = slotIcons,
                FrameBox = frameBox, FrameBg = frameBox.BgColor, FrameBorder = frameBox.BorderColor,
            };
            _panels[index] = panel;

            // Index aus dem Spieler selbst – nicht aus einer Schleifenvariable (früherer Closure-Bug)
            player.HpChanged     += (cur, max) => OnHpChanged(panel, cur, max);
            player.PlayerDied    += () => panel.HpLabel.Text = "Geist – Mitspieler kann wiederbeleben";
            player.PlayerRevived += () => OnHpChanged(panel, player.CurrentHp, player.MaxHp);
            OnHpChanged(panel, player.CurrentHp, player.MaxHp);
            if (player.Abilities != null) player.Abilities.AbilitiesChanged += () => UpdateAbilityLabel(panel);
            UpdateAbilityLabel(panel);

            // Set-Fähigkeit wieder bereit → Feld blitzt kurz in der Set-Farbe auf
            if (player.SetManager != null)
                player.SetManager.SetAbilityReady += () =>
                {
                    if (player.SetManager.ActiveSet == null) return;
                    panel.Flash      = 1f;
                    panel.FlashColor = player.SetManager.ActiveSet.Color;
                };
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

        private static void UpdateAbilityLabel(PlayerPanel panel)
        {
            var mgr = panel.Player.Abilities;
            if (mgr == null) { panel.AbilityLabel.Text = ""; return; }
            var lines = new List<string>();
            for (int i = 0; i < Abilities.AbilityManager.SlotCount; i++)
            {
                var a = mgr.Slots[i];
                if (a == null) lines.Add($"{i + 1}  —");
                else if (a.Mastery > 0) lines.Add($"{i + 1}  {a.Name} ★ {a.MasteryName}  [{a.ScalingShort}]");
                else lines.Add($"{i + 1}  {a.Name}  St. {a.Level}  [{a.ScalingShort}]");
            }
            panel.AbilityLabel.Text = string.Join("\n", lines);
        }

        private static void UpdateSetLabel(PlayerPanel panel)
        {
            var sm = panel.Player.SetManager;
            if (sm == null || !IsInstanceValid(panel.Player)) return;
            for (int i = 0; i < panel.SlotIcons.Length; i++)
            {
                var slot = (Equipment.EquipmentSlot)i;
                panel.SlotIcons[i].Texture = sm.WornPieces.TryGetValue(slot, out var setId)
                    ? ItemIcons.ForPiece(setId, slot) : null;
            }
            Color labelColor = MenuStyle.TextNormal;
            if (sm.HasActiveSet)
            {
                bool ready = sm.CooldownLeft <= 0f;
                panel.SetLabel.Text = ready ? $"{sm.ActiveSetName}: BEREIT" : $"{sm.ActiveSetName}: {sm.CooldownLeft:0}s";
                labelColor = ready ? sm.ActiveSet.Color : new Color(MenuStyle.TextNormal, 0.7f);
            }
            else
                panel.SetLabel.Text = sm.WornPieces.Count > 0 ? $"Ausrüstung {sm.WornPieces.Count}/4" : "";
            if (panel.Flash > 0f) labelColor = labelColor.Lerp(Colors.White, panel.Flash);
            panel.SetLabel.AddThemeColorOverride("font_color", labelColor);
        }

        private const float FlashDuration = 0.7f;

        /// <summary>Kurzes Aufblitzen des Spielerfeldes (Hintergrund, Rand und Schein in der Set-Farbe).</summary>
        private static void UpdateFlash(PlayerPanel panel, float delta)
        {
            if (panel.Flash <= 0f) return;
            panel.Flash = Mathf.Max(0f, panel.Flash - delta / FlashDuration);
            float f = panel.Flash * panel.Flash; // schnell hell, sanft ausklingen
            var box = panel.FrameBox;
            box.BgColor     = panel.FrameBg.Lerp(new Color(panel.FlashColor, 0.55f), f);
            box.BorderColor = panel.FrameBorder.Lerp(panel.FlashColor, f);
            box.BorderWidthTop = box.BorderWidthRight = box.BorderWidthBottom = f > 0.05f ? 1 : 0;
            box.ShadowColor = new Color(panel.FlashColor, 0.6f * f);
            box.ShadowSize  = Mathf.RoundToInt(16f * f);
        }

        private void UpdateBossBar()
        {
            var boss = GetTree().GetFirstNodeInGroup("boss") as EnemyBase;
            _bossBar.Visible = boss != null && IsInstanceValid(boss);
            if (_bossBar.Visible) _bossBar.Value = boss.HpRatio;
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
