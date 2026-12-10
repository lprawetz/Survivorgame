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
        private Control        _focusBeforePause;

        public override void _Ready()
        {
            ProcessMode = ProcessModeEnum.Always; // reagiert auch bei Pause
            _backdrop = GetNode<Panel>("Backdrop");
            _mainBox  = GetNode<VBoxContainer>("Backdrop/VBoxContainer");
            _backdrop.Visible = false;

            // Stil des Hauptmenüs: Glas-Overlay, leuchtender Titel, türkise Linie
            MenuStyle.StyleOverlay(_backdrop);
            var title = GetNode<Label>("Backdrop/VBoxContainer/Title");
            MenuStyle.StyleTitle(title, 40);
            var divider = MenuStyle.Divider(180f);
            _mainBox.AddChild(divider);
            _mainBox.MoveChild(divider, title.GetIndex() + 1);
            _mainBox.OffsetTop -= 20f; _mainBox.OffsetBottom += 20f;
            foreach (var name in new[] { "ResumeButton", "InventoryButton", "MenuButton" })
            {
                var btn = GetNode<Button>($"Backdrop/VBoxContainer/{name}");
                btn.AddThemeFontSizeOverride("font_size", 20);
                btn.MouseEntered += () => btn.GrabFocus();
            }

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
            // Fokus des darunterliegenden Menüs (z. B. Level-Up-Karte, Laden) merken,
            // damit Gamepad/Tastatur dort nach „Weiter" weiter funktionieren.
            _focusBeforePause = GetViewport().GuiGetFocusOwner();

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
            RestoreFocus();
        }

        private void RestoreFocus()
        {
            var target = _focusBeforePause;
            _focusBeforePause = null;
            if (target != null && IsInstanceValid(target) && target.IsVisibleInTree() &&
                target.FocusMode != Control.FocusModeEnum.None)
            {
                target.GrabFocus();
                return;
            }
            // Fallback: das gemerkte Element gibt es nicht mehr → nur den Fokus des Pausenmenüs lösen
            GetViewport().GuiReleaseFocus();
            // Liegt ein anderes Menü offen (Level-Up, Laden), dessen ersten Button fokussieren
            foreach (Node n in GetTree().GetNodesInGroup("ui_focus_fallback"))
                if (n is Control c && c.IsVisibleInTree() && FindFirstFocusable(c) is Control f) { f.GrabFocus(); return; }
        }

        private static Control FindFirstFocusable(Node node)
        {
            foreach (Node child in node.GetChildren())
            {
                if (child is Control c && c.IsVisibleInTree() && c.FocusMode == Control.FocusModeEnum.All &&
                    !(c is BaseButton b && b.Disabled))
                    return c;
                if (FindFirstFocusable(child) is Control found) return found;
            }
            return null;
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
