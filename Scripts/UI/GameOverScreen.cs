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
