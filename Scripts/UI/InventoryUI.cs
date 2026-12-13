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
            AddToGroup("inventory_ui");
            _backdrop = new Panel { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
            _backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            MenuStyle.StyleOverlay(_backdrop, 0.5f);
            AddChild(_backdrop);
            _host = new SeatHost { Name = "Inventories", Theme = MenuStyle.Theme, MenuSource = PauseController.Inventory, Backdrop = _backdrop };
            _host.Blocked = () => PauseController.IsPausedFor(PauseController.Menu);
            _host.AllClosed += OnAllClosed;
            AddChild(_host);
        }

        public bool IsOpen => _host.Count > 0;

        public override void _Process(double delta)
        {
            if (GetTree().Paused) return; // nur aus dem laufenden Spiel
            if (Engine.GetProcessFrames() <= _closedFrame + 1) return;
            var input = PlayerInputManager.Instance;
            if (input == null) return;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && !_host.IsOpen(p.PlayerIndex) && input.IsInventoryJustPressed(p.PlayerIndex)) Open(p.PlayerIndex);
        }

        /// <summary>Erstes Inventar-Menü im Baum (für den Wechsel aus Laden/Dorf per Tab).</summary>
        public static InventoryUI Find(SceneTree tree) =>
            tree?.GetFirstNodeInGroup("inventory_ui") as InventoryUI;

        /// <summary>
        /// Inventar eines Spielers öffnen (die anderen spielen weiter). Mit <paramref name="returnTo"/>
        /// kommt man per Tab / B / „Zurück“ wieder in das Menü, aus dem man gewechselt hat.
        /// </summary>
        public bool Open(int playerIndex, System.Action returnTo = null, string returnLabel = null)
        {
            if (_host.IsOpen(playerIndex)) return false;
            if (returnTo == null && PauseController.JustLeftMenu(playerIndex)) return false;
            bool opened = false;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && IsInstanceValid(p) && p.PlayerIndex == playerIndex)
                {
                    var inv = new InventoryPanel { Name = $"Inventory_P{p.PlayerIndex + 1}", Host = _host, ReturnTo = returnTo, ReturnLabel = returnLabel };
                    inv.Open(p);
                    _host.Open(p.PlayerIndex, inv, InventoryPanel.DesignSize, inv.Close);
                    opened = true;
                }
            return opened;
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
        }
    }
}
