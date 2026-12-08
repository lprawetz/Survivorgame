using Godot;
using SurvivorGame.Core;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Pause-Menü. Öffnet/schließt mit ESC, Gamepad B oder Start. Nutzt den PauseController,
    /// damit „Fortsetzen" eine offene Level-Up-Auswahl oder den Laden nicht aufhebt.
    /// „Inventar" öffnet die Ausrüstungsansicht (InventoryPanel, im Code ergänzt).
    ///
    /// SZENEN-AUFBAU (PauseMenu.tscn):
    ///   CanvasLayer  [Script]
    ///     Panel "Backdrop"
    ///       VBoxContainer
    ///         Label  "Title"
    ///         Button "ResumeButton"
    ///         Button "InventoryButton"
    ///         Button "MenuButton"
    /// </summary>
    public partial class PauseMenu : CanvasLayer
    {
        private Panel          _backdrop;
        private VBoxContainer  _mainBox;
        private InventoryPanel _inventory;

        public override void _Ready()
        {
            ProcessMode = ProcessModeEnum.Always; // reagiert auch bei Pause
            _backdrop = GetNode<Panel>("Backdrop");
            _mainBox  = GetNode<VBoxContainer>("Backdrop/VBoxContainer");
            _backdrop.Visible = false;

            GetNode<Button>("Backdrop/VBoxContainer/ResumeButton").Pressed    += Resume;
            GetNode<Button>("Backdrop/VBoxContainer/InventoryButton").Pressed += OpenInventory;
            GetNode<Button>("Backdrop/VBoxContainer/MenuButton").Pressed      += OnMenu;

            _inventory = new InventoryPanel { Name = "Inventory" };
            _backdrop.AddChild(_inventory);
            _inventory.Closed += CloseInventory;
        }

        public override void _UnhandledInput(InputEvent @event)
        {
            // ESC, Gamepad B oder Gamepad Start
            bool startButton = @event is InputEventJoypadButton jb && jb.Pressed && jb.ButtonIndex == JoyButton.Start;
            bool cancel      = @event.IsActionPressed("ui_cancel");
            if (!cancel && !startButton) return;
            if (PauseController.IsPausedFor(PauseController.GameOver)) return;
            // Im Laden schließt ESC den Laden (MerchantUI), nicht das Pausenmenü öffnen
            if (!_backdrop.Visible && PauseController.IsPausedFor(PauseController.Shop)) return;

            if (_inventory.Visible && cancel) _inventory.Close();   // B/ESC: zurück ins Pausenmenü
            else if (_backdrop.Visible)       Resume();
            else                              Pause();
            GetViewport().SetInputAsHandled();
        }

        private void Pause()
        {
            _backdrop.Visible = true;
            _mainBox.Visible  = true;
            PauseController.Request(this, PauseController.Menu);
            GetNode<Button>("Backdrop/VBoxContainer/ResumeButton").GrabFocus();
        }

        private void Resume()
        {
            _inventory.Visible = false;
            _backdrop.Visible  = false;
            PauseController.Release(this, PauseController.Menu);
        }

        private void OpenInventory()
        {
            _mainBox.Visible = false;
            _inventory.Open();
        }

        private void CloseInventory()
        {
            _mainBox.Visible = true;
            GetNode<Button>("Backdrop/VBoxContainer/InventoryButton").GrabFocus();
        }

        private void OnMenu()
        {
            PauseController.Reset(this);
            GetTree().ChangeSceneToFile("res://Scenes/UI/MainMenu.tscn");
        }
    }
}
