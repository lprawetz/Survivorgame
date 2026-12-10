using Godot;
using SurvivorGame.Combat;
using SurvivorGame.Core;

namespace SurvivorGame.UI
{
    /// <summary>
    /// End-Bildschirm einer Runde:
    ///   - Niederlage (alle Spieler tot): „Neuer Versuch" oder Hauptmenü.
    ///   - Sieg (Endboss besiegt): „Weiterspielen" (endlos) oder Hauptmenü.
    ///
    /// SZENEN-AUFBAU (GameOverScreen.tscn):
    ///   CanvasLayer  [Script]
    ///     Panel "Backdrop"
    ///       VBoxContainer
    ///         Label  "Title"
    ///         Button "RetryButton"
    ///         Button "MenuButton"
    /// </summary>
    public partial class GameOverScreen : CanvasLayer
    {
        private Panel  _backdrop;
        private Label  _title;
        private Button _retryButton;
        private bool   _won;

        public override void _Ready()
        {
            ProcessMode = ProcessModeEnum.Always;
            _backdrop    = GetNode<Panel>("Backdrop");
            _title       = GetNode<Label>("Backdrop/VBoxContainer/Title");
            _retryButton = GetNode<Button>("Backdrop/VBoxContainer/RetryButton");
            _backdrop.Visible = false;

            // Stil des Hauptmenüs
            MenuStyle.StyleOverlay(_backdrop, 0.8f);
            MenuStyle.StyleTitle(_title, 40);
            var box = GetNode<VBoxContainer>("Backdrop/VBoxContainer");
            var divider = MenuStyle.Divider(220f);
            box.AddChild(divider);
            box.MoveChild(divider, _title.GetIndex() + 1);
            box.OffsetLeft -= 120f; box.OffsetRight += 120f; // Platz für den Sieg-Titel
            foreach (var btn in new[] { _retryButton, GetNode<Button>("Backdrop/VBoxContainer/MenuButton") })
            {
                btn.AddThemeFontSizeOverride("font_size", 20);
                btn.CustomMinimumSize   = new Vector2(300f, 0f);
                btn.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
                btn.MouseEntered += () => btn.GrabFocus();
            }

            _retryButton.Pressed += OnRetry;
            GetNode<Button>("Backdrop/VBoxContainer/MenuButton").Pressed += OnMenu;
        }

        public void ConnectTo(RoundManager roundManager)
        {
            roundManager.AllPlayersDead += () => ShowScreen(false);
            roundManager.RoundWon       += () => ShowScreen(true);
        }

        private void ShowScreen(bool won)
        {
            _won               = won;
            _title.Text        = won ? "Sieg! Der Endboss ist besiegt." : "Game Over";
            _title.AddThemeColorOverride("font_shadow_color",
                won ? new Color(MenuStyle.Accent, 0.55f) : new Color(0.85f, 0.2f, 0.2f, 0.5f));
            _retryButton.Text  = won ? "Weiterspielen" : "Neuer Versuch";
            _backdrop.Visible  = true;
            PauseController.Request(this, PauseController.GameOver);
            _retryButton.GrabFocus();
        }

        private void OnRetry()
        {
            if (_won)
            {
                _backdrop.Visible = false;
                PauseController.Release(this, PauseController.GameOver);
                return;
            }
            PauseController.Reset(this);

            // Ist ein gewählter Nebencharakter ins Grab der Helden zurückgekehrt,
            // muss neu gewählt werden.
            var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            var selections = GameState.Instance?.PlayerSelections;
            if (save != null && selections != null)
                foreach (var sel in selections)
                    if (!save.IsCharacterUnlocked(sel.CharacterId))
                    {
                        GetTree().ChangeSceneToFile("res://Scenes/UI/CharacterSelect.tscn");
                        return;
                    }

            GetTree().ReloadCurrentScene();
        }

        private void OnMenu()
        {
            PauseController.Reset(this);
            GetTree().ChangeSceneToFile("res://Scenes/UI/MainMenu.tscn");
        }
    }
}
