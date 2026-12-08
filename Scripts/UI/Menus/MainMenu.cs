using Godot;
using SurvivorGame.Core;

namespace SurvivorGame.UI.Menus
{
    /// <summary>
    /// Hauptmenü mit Obelisk-Hintergrund (MenuBackground) im gemeinsamen Menü-Stil (MenuStyle).
    /// Titel und Buttons stehen links auf einem dunklen Verlauf, der Obelisk bleibt frei.
    /// </summary>
    public partial class MainMenu : Control
    {
        private Button _playButton;
        private Button _progressButton;
        private Button _optionsButton;
        private Button _quitButton;

        public override void _Ready()
        {
            _playButton     = GetNode<Button>("VBoxContainer/PlayButton");
            _progressButton = GetNode<Button>("VBoxContainer/ProgressButton");
            _optionsButton  = GetNode<Button>("VBoxContainer/OptionsButton");
            _quitButton     = GetNode<Button>("VBoxContainer/QuitButton");

            _playButton.Pressed     += OnPlayPressed;
            _progressButton.Pressed += OnProgressPressed;
            _optionsButton.Pressed  += OnOptionsPressed;
            _quitButton.Pressed     += OnQuitPressed;

            MenuStyle.Apply(this, MenuBackground.Layout.LeftPanel);

            var title = GetNode<Label>("Title");
            title.Text = ProjectSettings.GetSetting("application/config/name").AsString();
            MenuStyle.StyleTitle(title, 48);

            // Feine Linie unter dem Titel
            AddChild(new ColorRect
            {
                Color       = new Color(MenuStyle.Accent, 0.6f),
                AnchorTop   = 0.5f, AnchorBottom = 0.5f,
                OffsetLeft  = 72f, OffsetRight = 300f, OffsetTop = -146f, OffsetBottom = -144f,
                MouseFilter = MouseFilterEnum.Ignore,
            });

            // Maus und Gamepad/Tastatur zeigen dieselbe Hervorhebung
            foreach (var btn in new[] { _playButton, _progressButton, _optionsButton, _quitButton })
            {
                btn.AddThemeFontSizeOverride("font_size", 20);
                btn.MouseEntered += () => btn.GrabFocus();
            }

            // Startfokus, damit das Menü auch per Gamepad bedienbar ist
            _playButton.CallDeferred(Control.MethodName.GrabFocus);
        }

        private void OnPlayPressed()
        {
            GetTree().ChangeSceneToFile("res://Scenes/UI/CharacterSelect.tscn");
        }

        private void OnProgressPressed()
        {
            GetTree().ChangeSceneToFile("res://Scenes/UI/ProgressMenu.tscn");
        }

        private void OnOptionsPressed()
        {
            GetTree().ChangeSceneToFile("res://Scenes/UI/OptionsMenu.tscn");
        }

        private void OnQuitPressed()
        {
            Game.Instance.QuitGame();
        }
    }
}
