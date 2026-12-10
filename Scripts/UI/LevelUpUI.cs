using Godot;
using SurvivorGame.Combat;
using SurvivorGame.Core;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Level-Up-UI: Pausiert das Spiel und zeigt dem aktuell wählenden Spieler 3 Optionen.
    /// Im Coop wählen die Spieler reihum (Titel in Spielerfarbe). Die erste Option erhält
    /// den Fokus, damit auch Tastatur/Gamepad (ui_accept) funktionieren.
    ///
    /// SZENEN-AUFBAU (LevelUpUI.tscn):
    ///   CanvasLayer  (process_mode = Always)
    ///     Panel  "Backdrop"
    ///       VBoxContainer
    ///         Label  "Title"
    ///         HBoxContainer  "OptionsRow"
    /// </summary>
    public partial class LevelUpUI : CanvasLayer
    {
        private Panel         _backdrop;
        private Label         _titleLabel;
        private HBoxContainer _optionsRow;
        private HBoxContainer _actionsRow; // Buttons unter den Karten („Stattdessen Attribut", „Zurück")
        private LevelUpSystem _levelUpSystem;

        public override void _Ready()
        {
            ProcessMode = ProcessModeEnum.Always;
            _backdrop   = GetNode<Panel>("Backdrop");
            _titleLabel = GetNode<Label>("Backdrop/VBoxContainer/Title");
            _optionsRow = GetNode<HBoxContainer>("Backdrop/VBoxContainer/OptionsRow");
            _actionsRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            _actionsRow.AddThemeConstantOverride("separation", 20);
            _optionsRow.GetParent().AddChild(_actionsRow);
            _backdrop.Visible = false;
            _backdrop.AddToGroup("ui_focus_fallback"); // Pausenmenü gibt den Fokus hierher zurück

            // Stil des Hauptmenüs (Titelfarbe = Spielerfarbe, wird beim Öffnen gesetzt)
            MenuStyle.StyleOverlay(_backdrop);
            MenuStyle.StyleTitle(_titleLabel, 28);
            var box = (VBoxContainer)_optionsRow.GetParent();
            box.AddThemeConstantOverride("separation", 18);
            var divider = MenuStyle.Divider(260f);
            box.AddChild(divider);
            box.MoveChild(divider, _titleLabel.GetIndex() + 1);
        }

        public void ConnectTo(LevelUpSystem levelUpSystem)
        {
            _levelUpSystem = levelUpSystem;
            _levelUpSystem.SkillOptionsReady += OnSkillOptionsReady;
            _levelUpSystem.SelectionFinished += OnSelectionFinished;
        }

        private void OnSkillOptionsReady(int playerIndex)
        {
            foreach (Node child in _optionsRow.GetChildren())
            {
                _optionsRow.RemoveChild(child);
                child.QueueFree();
            }
            foreach (Node child in _actionsRow.GetChildren())
            {
                _actionsRow.RemoveChild(child);
                child.QueueFree();
            }

            Button first = null;
            var options = _levelUpSystem.CurrentOptions;
            for (int i = 0; i < options.Count; i++)
            {
                int capturedIndex = i;
                var opt = options[i];

                // Ausweich-Aktionen als Button unter den Karten
                if (opt.Kind is OfferKind.AttributesInstead or OfferKind.Back)
                {
                    var action = new Button
                    {
                        Text              = opt.Title,
                        TooltipText       = opt.Description,
                        CustomMinimumSize = new Vector2(240, 36),
                    };
                    action.Pressed += () => _levelUpSystem.SelectSkill(capturedIndex);
                    _actionsRow.AddChild(action);
                    continue;
                }

                var card = new PanelContainer { CustomMinimumSize = new Vector2(230, 190) };
                card.AddThemeStyleboxOverride("panel", MenuStyle.WindowBox(TagColor(opt)));
                var vbox = new VBoxContainer();
                card.AddChild(vbox);

                if (!string.IsNullOrEmpty(opt.Tag))
                {
                    var tagLabel = new Label { Text = opt.Tag, HorizontalAlignment = HorizontalAlignment.Center };
                    tagLabel.AddThemeFontSizeOverride("font_size", 11);
                    tagLabel.AddThemeColorOverride("font_color", TagColor(opt));
                    vbox.AddChild(tagLabel);
                }

                var nameLabel = new Label
                {
                    Text                = opt.Title,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    AutowrapMode        = TextServer.AutowrapMode.WordSmart,
                };
                nameLabel.AddThemeFontSizeOverride("font_size", 17);
                nameLabel.AddThemeColorOverride("font_color", MenuStyle.TitleColor);
                vbox.AddChild(nameLabel);

                // Womit skaliert die Fähigkeit? (Intelligenz = blau, Stärke = orange)
                if (opt.Ability != null && opt.Kind is OfferKind.LearnAbility or OfferKind.UpgradeAbility or OfferKind.MasteryChoice)
                {
                    var scaling = new Label { Text = opt.Ability.ScalingLabel, HorizontalAlignment = HorizontalAlignment.Center };
                    scaling.AddThemeFontSizeOverride("font_size", 11);
                    scaling.AddThemeColorOverride("font_color", Abilities.Ability.ScalingColor(opt.Ability.ScalingAttribute));
                    vbox.AddChild(scaling);
                }

                var descLabel = new Label
                {
                    Text                = opt.Description,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    AutowrapMode        = TextServer.AutowrapMode.WordSmart,
                    SizeFlagsVertical   = Control.SizeFlags.ExpandFill,
                };
                descLabel.AddThemeFontSizeOverride("font_size", 12);
                vbox.AddChild(descLabel);

                var btn = new Button { Text = "Wählen" };
                btn.MouseEntered += () => btn.GrabFocus();
                btn.Pressed += () => _levelUpSystem.SelectSkill(capturedIndex);
                vbox.AddChild(btn);
                first ??= btn;

                _optionsRow.AddChild(card);
            }

            string who = "";
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && p.PlayerIndex == playerIndex) who = p.DisplayName;

            _titleLabel.Text = $"Level Up! – P{playerIndex + 1} {who}: {_levelUpSystem.Title}";
            _titleLabel.AddThemeColorOverride("font_color", CoopCamera.GetPlayerColor(playerIndex));
            _backdrop.Visible = true;
            PauseController.Request(this, PauseController.LevelUp);
            // Verzögert, und nur falls die Karte bis dahin nicht schon ersetzt wurde
            if (first != null)
                Callable.From(() => { if (IsInstanceValid(first) && first.IsInsideTree()) first.GrabFocus(); }).CallDeferred();
        }

        private static Color TagColor(LevelUpOffer o) => o.Kind switch
        {
            OfferKind.LearnAbility   => new Color(0.55f, 1f, 0.55f),
            OfferKind.UpgradeAbility => new Color(1f, 0.85f, 0.4f),
            OfferKind.MasteryChoice  => new Color(1f, 0.6f, 1f),
            OfferKind.ReplaceSlot    => new Color(1f, 0.55f, 0.45f),
            _                        => new Color(0.7f, 0.85f, 1f),
        };

        private void OnSelectionFinished()
        {
            _backdrop.Visible = false;
            PauseController.Release(this, PauseController.LevelUp);
        }
    }
}
