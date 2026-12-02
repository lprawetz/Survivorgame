using Godot;
using SurvivorGame.Core;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Pause-Menü. Öffnet/schließt mit ESC. Nutzt den PauseController, damit
    /// „Fortsetzen" eine offene Level-Up-Auswahl oder den Laden nicht aufhebt.
    ///
    /// SZENEN-AUFBAU (PauseMenu.tscn):
    ///   CanvasLayer  [Script]
    ///     Panel "Backdrop"
    ///       VBoxContainer
    ///         Label  "Title"
    ///         Button "ResumeButton"
    ///         Button "MenuButton"
    /// </summary>
    public partial class PauseMenu : CanvasLayer
    {
        private Panel _backdrop;

        public override void _Ready()
        {
            ProcessMode = ProcessModeEnum.Always; // reagiert auch bei Pause
            _backdrop = GetNode<Panel>("Backdrop");
            _backdrop.Visible = false;

            GetNode<Button>("Backdrop/VBoxContainer/ResumeButton").Pressed += Resume;
            GetNode<Button>("Backdrop/VBoxContainer/MenuButton").Pressed   += OnMenu;
        }

        public override void _UnhandledInput(InputEvent @event)
        {
            if (!@event.IsActionPressed("ui_cancel")) return;
            if (PauseController.IsPausedFor(PauseController.GameOver)) return;
            // Im Laden schließt ESC den Laden (MerchantUI), nicht das Pausenmenü öffnen
            if (!_backdrop.Visible && PauseController.IsPausedFor(PauseController.Shop)) return;

            if (_backdrop.Visible) Resume();
            else                   Pause();
            GetViewport().SetInputAsHandled();
        }

        private void Pause()
        {
            _backdrop.Visible = true;
            PauseController.Request(this, PauseController.Menu);
            GetNode<Button>("Backdrop/VBoxContainer/ResumeButton").GrabFocus();
        }

        private void Resume()
        {
            _backdrop.Visible = false;
            PauseController.Release(this, PauseController.Menu);
        }

        private void OnMenu()
        {
            PauseController.Reset(this);
            GetTree().ChangeSceneToFile("res://Scenes/UI/MainMenu.tscn");
        }
    }
}
