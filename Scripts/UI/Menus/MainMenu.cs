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

            // Gespeicherte Runde? → „Fortsetzen" ganz oben, mit Kurzinfo
            Button first = _playButton;
            _session = SessionSave.Load();
            if (_session != null)
            {
                var box = _playButton.GetParent<VBoxContainer>();
                var resume = new Button { Text = "Fortsetzen" };
                resume.AddThemeFontSizeOverride("font_size", 20);
                resume.MouseEntered += () => resume.GrabFocus();
                resume.Pressed      += OnResumePressed;
                box.AddChild(resume);
                box.MoveChild(resume, 0);

                var info = new Label { Text = SessionSave.Describe(_session) };
                info.AddThemeFontSizeOverride("font_size", 12);
                info.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.7f));
                box.AddChild(info);
                box.MoveChild(info, 1);

                _playButton.Text = "Neues Spiel";
                first = resume;
            }

            // Startfokus, damit das Menü auch per Gamepad bedienbar ist
            first.CallDeferred(Control.MethodName.GrabFocus);
        }

        private Godot.Collections.Dictionary _session;

        /// <summary>Gespeicherte Runde laden: Seed setzen, Charaktere vorgeben, Geräte neu zuordnen.</summary>
        private void OnResumePressed()
        {
            if (_session == null) return;
            var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            save?.SetWorldSeed(SessionSave.Int(SessionSave.Dict(_session, "world"), "seed"));

            var selections = new System.Collections.Generic.List<Characters.PlayerSelection>();
            int slot = 0;
            foreach (var v in SessionSave.Arr(_session, "players"))
            {
                var pd = v.AsGodotDictionary();
                selections.Add(new Characters.PlayerSelection(
                    SessionSave.Str(pd, "character"), SessionSave.Int(pd, "variant"), slot,
                    SessionSave.Str(pd, "weapon") is { Length: > 0 } w ? w : null));
                pd["index"] = slot++; // Spieler-Indizes lückenlos halten
            }
            if (selections.Count == 0) return;

            GameState.Instance.SetSelections(selections);
            GameState.Instance.ResumeData = _session;
            GetTree().ChangeSceneToFile("res://Scenes/UI/CharacterSelect.tscn");
        }

        private void OnPlayPressed()
        {
            if (GameState.Instance != null) GameState.Instance.ResumeData = null;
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
