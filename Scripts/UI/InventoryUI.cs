using Godot;
using SurvivorGame.Core;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Inventar direkt aus dem Spiel: Steuerkreuz oben (Gamepad), I (Tastatur WASD) bzw. Num 1
    /// (Tastatur Pfeile). Wie beim Händler bekommt dann JEDER Spieler sein eigenes Inventar und
    /// bedient es gleichzeitig (SeatHost). B schließt das eigene, Esc das des Tastaturspielers;
    /// sind alle zu, läuft das Spiel weiter. Nicht mehr über das Pausenmenü erreichbar.
    /// </summary>
    public partial class InventoryUI : CanvasLayer
    {
        private Panel    _backdrop;
        private SeatHost _host;
        private ulong    _closedFrame;

        public override void _Ready()
        {
            ProcessMode = ProcessModeEnum.Always;
            Layer       = 9;
            _backdrop = new Panel { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
            _backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            MenuStyle.StyleOverlay(_backdrop, 0.5f);
            AddChild(_backdrop);
            _host = new SeatHost { Name = "Inventories", Theme = MenuStyle.Theme };
            _host.Blocked = () => PauseController.IsPausedFor(PauseController.Menu);
            _host.AllClosed += OnAllClosed;
            AddChild(_host);
        }

        public bool IsOpen => _host.Count > 0;

        public override void _Process(double delta)
        {
            if (_host.Count > 0 || GetTree().Paused) return; // nur aus dem laufenden Spiel
            if (Engine.GetProcessFrames() <= _closedFrame + 1) return;
            var input = PlayerInputManager.Instance;
            if (input == null) return;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && input.IsInventoryJustPressed(p.PlayerIndex)) { Open(); return; }
        }

        public void Open()
        {
            if (_host.Count > 0) return;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && IsInstanceValid(p))
                {
                    var inv = new InventoryPanel { Name = $"Inventory_P{p.PlayerIndex + 1}", Host = _host };
                    inv.Open(p);
                    _host.Open(p.PlayerIndex, inv, InventoryPanel.DesignSize, inv.Close);
                }
            if (_host.Count == 0) return;
            _backdrop.Visible = true;
            PauseController.Request(this, PauseController.Inventory);
        }

        public override void _UnhandledInput(InputEvent e)
        {
            // Esc: das Inventar des Tastaturspielers schließen (der SeatHost lässt Esc/Start durch)
            if (_host.Count == 0 || PauseController.IsPausedFor(PauseController.Menu)) return;
            if (e is not InputEventKey { Pressed: true, Echo: false } k ||
                (k.Keycode != Key.Escape && k.PhysicalKeycode != Key.Escape)) return;
            int slot = PlayerInputManager.Instance?.GetSlotForEvent(e) ?? -1;
            if (_host.IsOpen(slot)) _host.Close(slot);
            else _host.CloseAll();
            GetViewport().SetInputAsHandled();
        }

        private void OnAllClosed()
        {
            _backdrop.Visible = false;
            _closedFrame = Engine.GetProcessFrames();
            PauseController.Release(this, PauseController.Inventory);
        }
    }
}
