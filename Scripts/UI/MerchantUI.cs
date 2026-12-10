using Godot;
using SurvivorGame.Combat;
using SurvivorGame.Core;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Ladenfenster eines Händlers. Wird geöffnet, wenn ein Spieler in Reichweite die
    /// Aktiv-Taste drückt; das Spiel pausiert solange. Gekauft wird mit dem Gold dieses
    /// Spielers. Die Oberfläche wird im Code aufgebaut (MerchantUI.tscn ist nur die Hülle).
    /// </summary>
    public partial class MerchantUI : CanvasLayer
    {
        private PanelContainer _panel;
        private Label          _title;
        private Label          _goldLabel;
        private Label          _status;
        private VBoxContainer  _offers;

        private static readonly Color GoldColor = new("#FFCC44");

        private Merchant _merchant;
        private Player   _buyer;
        private ulong    _closedFrame;

        public override void _Ready()
        {
            ProcessMode = ProcessModeEnum.Always;
            Layer       = 9;

            _panel = new PanelContainer
            {
                AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 0.5f, AnchorBottom = 0.5f,
                OffsetLeft = -300f, OffsetRight = 300f, OffsetTop = -230f, OffsetBottom = 230f,
                GrowHorizontal = Control.GrowDirection.Both, GrowVertical = Control.GrowDirection.Both,
                Visible    = false,
                Theme      = MenuStyle.Theme,
            };
            _panel.AddThemeStyleboxOverride("panel", MenuStyle.WindowBox(GoldColor));
            AddChild(_panel);
            _panel.AddToGroup("ui_focus_fallback"); // Pausenmenü gibt den Fokus hierher zurück

            var box = new VBoxContainer();
            box.AddThemeConstantOverride("separation", 10);
            _panel.AddChild(box);

            _title = new Label { HorizontalAlignment = HorizontalAlignment.Center };
            MenuStyle.StyleTitle(_title, 26);
            box.AddChild(_title);
            box.AddChild(MenuStyle.Divider(200f));

            _goldLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
            _goldLabel.AddThemeColorOverride("font_color", GoldColor);
            _goldLabel.AddThemeFontSizeOverride("font_size", 16);
            box.AddChild(_goldLabel);

            _offers = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
            _offers.AddThemeConstantOverride("separation", 6);
            box.AddChild(_offers);

            _status = new Label { HorizontalAlignment = HorizontalAlignment.Center };
            box.AddChild(_status);

            var close = new Button { Text = "Schließen", CustomMinimumSize = new Vector2(220, 0), SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
            close.MouseEntered += () => close.GrabFocus();
            close.Pressed += Close;
            box.AddChild(close);
        }

        public void Open(Merchant merchant, int playerIndex)
        {
            if (_panel.Visible || merchant == null || !IsInstanceValid(merchant)) return;
            // Dieselbe Taste (z. B. Leertaste) kann „Schließen" drücken und im selben Frame
            // als Aktiv-Taste gelten – dann nicht sofort wieder öffnen.
            if (Engine.GetProcessFrames() <= _closedFrame + 1) return;

            _buyer = null;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && p.PlayerIndex == playerIndex) _buyer = p;
            if (_buyer == null) return;

            _merchant      = merchant;
            _status.Text   = "";
            _title.Text    = $"Händler ({merchant.CultureName}) – P{playerIndex + 1}";
            _title.AddThemeColorOverride("font_color", _buyer.PlayerColor);
            _panel.Visible = true;
            PauseController.Request(this, PauseController.Shop);
            Refresh();
        }

        public override void _UnhandledInput(InputEvent @event)
        {
            if (_panel.Visible && @event.IsActionPressed("ui_cancel") &&
                !PauseController.IsPausedFor(PauseController.Menu))
            {
                Close();
                GetViewport().SetInputAsHandled();
            }
        }

        private void Refresh()
        {
            foreach (Node child in _offers.GetChildren())
            {
                _offers.RemoveChild(child);
                child.QueueFree();
            }

            var economy = GameWorld.Instance?.Experience;
            int gold    = economy?.GetGold(_buyer.PlayerIndex) ?? 0;
            _goldLabel.Text = $"Dein Gold: {gold}";

            Button first = null;
            for (int i = 0; i < _merchant.Inventory.Count; i++)
            {
                int index = i;
                var offer = _merchant.Inventory[i];
                bool owned = offer.Kind == Merchant.OfferKind.SetPiece &&
                             _buyer.SetManager != null && _buyer.SetManager.Owns(offer.SetId, offer.Slot);

                var btn = new Button
                {
                    Text      = $"{offer.Describe()}  ·  {offer.Price} Gold{(owned ? "  (im Besitz)" : "")}",
                    Disabled  = owned || gold < offer.Price,
                    Alignment = HorizontalAlignment.Left,
                };
                btn.AddThemeFontSizeOverride("font_size", 15);
                ItemIcons.Attach(btn, offer.Kind == Merchant.OfferKind.SetPiece
                    ? ItemIcons.ForPiece(offer.SetId, offer.Slot) : ItemIcons.Potion);
                btn.Pressed += () => Buy(index);
                btn.MouseEntered += () => { if (!btn.Disabled) btn.GrabFocus(); };
                _offers.AddChild(btn);
                if (!btn.Disabled) first ??= btn;
            }

            if (_merchant.Inventory.Count == 0)
                _offers.AddChild(new Label { Text = "Ausverkauft." });

            first?.CallDeferred(Control.MethodName.GrabFocus);
        }

        private void Buy(int offerIndex)
        {
            var economy = GameWorld.Instance?.Experience;
            if (economy == null || _merchant == null || !IsInstanceValid(_merchant)) { Close(); return; }

            var offer = _merchant.Inventory[offerIndex];
            string what = offer.Describe();
            if (!_merchant.TryBuy(offerIndex, economy, _buyer))
                _status.Text = "Kauf nicht möglich.";
            else if (offer.Kind == Merchant.OfferKind.SetPiece && !_buyer.SetManager.IsWearing(offer.SetId, offer.Slot))
                _status.Text = $"Gekauft: {what}\nLiegt im Inventar – im Pausenmenü anlegen.";
            else
                _status.Text = $"Gekauft: {what}";
            Refresh();
        }

        private void Close()
        {
            _panel.Visible = false;
            _closedFrame   = Engine.GetProcessFrames();
            _merchant      = null;
            _buyer         = null;
            PauseController.Release(this, PauseController.Shop);
        }
    }
}
