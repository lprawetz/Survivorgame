using Godot;
using SurvivorGame.Core;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Inventar direkt aus dem Spiel: Steuerkreuz oben (Gamepad), I (Tastatur WASD) bzw. Num 1
    /// (Tastatur Pfeile). Jeder Spieler bedient sein eigenes Inventar (SeatHost). In der Wildnis geht
    /// es für ALLE auf und das Spiel steht, bis alle es geschlossen haben (GroupMenu); im Dorf nur für
    /// den Spieler selbst. B schließt das eigene, Esc das des Tastaturspielers. Nicht über das Pausenmenü erreichbar.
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
            // Nur aus dem laufenden Spiel – oder als Wartender im Gruppenmenü (Inventar noch einmal öffnen)
            bool group = GroupMenu.Active && !PauseController.IsPausedFor(PauseController.Menu);
            if (GetTree().Paused && !group) return;
            if (Engine.GetProcessFrames() <= _closedFrame + 1) return;
            var input = PlayerInputManager.Instance;
            if (input == null) return;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && !_host.IsOpen(p.PlayerIndex) && input.IsInventoryJustPressed(p.PlayerIndex))
                {
                    if (group) Open(p.PlayerIndex);
                    else OpenFromGame(p);
                }
        }

        /// <summary>
        /// Inventar-Taste im laufenden Spiel: in der Wildnis geht es für ALLE auf und das Spiel steht,
        /// bis alle es geschlossen haben (GroupMenu); im Dorf nur für diesen Spieler.
        /// </summary>
        private void OpenFromGame(Player opener)
        {
            if (!GroupMenu.IsWilderness(opener)) { Open(opener.PlayerIndex); return; }
            if (PauseController.JustLeftMenu(opener.PlayerIndex)) return;
            bool any = false;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && IsInstanceValid(p) && !PauseController.IsInMenu(p.PlayerIndex))
                    any |= Open(p.PlayerIndex, force: true);
            if (any) GroupMenu.Begin(this);
        }

        /// <summary>Erstes Inventar-Menü im Baum (für den Wechsel aus Laden/Dorf per Tab).</summary>
        public static InventoryUI Find(SceneTree tree) =>
            tree?.GetFirstNodeInGroup("inventory_ui") as InventoryUI;

        /// <summary>
        /// Inventar eines Spielers öffnen (die anderen spielen weiter). Mit <paramref name="returnTo"/>
        /// kommt man per Tab / B / „Zurück“ wieder in das Menü, aus dem man gewechselt hat.
        /// </summary>
        public bool Open(int playerIndex, System.Action returnTo = null, string returnLabel = null, bool force = false)
        {
            if (_host.IsOpen(playerIndex)) return false;
            if (returnTo == null && !force && PauseController.JustLeftMenu(playerIndex)) return false;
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
            if (_host.Count == 0 || SeatHost.Suspended || PauseController.IsPausedFor(PauseController.Menu)) return;
            if (e is not InputEventKey { Pressed: true, Echo: false } k ||
                (k.Keycode != Key.Escape && k.PhysicalKeycode != Key.Escape)) return;
            int slot = PlayerInputManager.Instance?.GetSlotForEvent(e) ?? -1;
            if (_host.IsOpen(slot)) _host.Close(slot);
            else if (GroupMenu.Active) return; // Wartender Tastaturspieler: nicht die Fenster der anderen schließen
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
