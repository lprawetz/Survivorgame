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
        private LevelUpSystem _levelUpSystem;

        public override void _Ready()
        {
            ProcessMode = ProcessModeEnum.Always;
            _backdrop   = GetNode<Panel>("Backdrop");
            _titleLabel = GetNode<Label>("Backdrop/VBoxContainer/Title");
            _optionsRow = GetNode<HBoxContainer>("Backdrop/VBoxContainer/OptionsRow");
            _backdrop.Visible = false;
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

            Button first = null;
            var options = _levelUpSystem.CurrentOptions;
            for (int i = 0; i < options.Count; i++)
            {
                int capturedIndex = i;
                var opt = options[i];

                var card = new PanelContainer { CustomMinimumSize = new Vector2(200, 130) };
                var vbox = new VBoxContainer();
                card.AddChild(vbox);

                var nameLabel = new Label
                {
                    Text                = opt.DisplayName,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    AutowrapMode        = TextServer.AutowrapMode.WordSmart,
                };
                nameLabel.AddThemeFontSizeOverride("font_size", 16);
                vbox.AddChild(nameLabel);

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
                btn.Pressed += () => _levelUpSystem.SelectSkill(capturedIndex);
                vbox.AddChild(btn);
                first ??= btn;

                _optionsRow.AddChild(card);
            }

            string who = "";
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && p.PlayerIndex == playerIndex) who = p.DisplayName;

            _titleLabel.Text = $"Level Up! – P{playerIndex + 1} {who} wählt";
            _titleLabel.AddThemeColorOverride("font_color", CoopCamera.GetPlayerColor(playerIndex));
            _backdrop.Visible = true;
            PauseController.Request(this, PauseController.LevelUp);
            first?.CallDeferred(Control.MethodName.GrabFocus);
        }

        private void OnSelectionFinished()
        {
            _backdrop.Visible = false;
            PauseController.Release(this, PauseController.LevelUp);
        }
    }
}
