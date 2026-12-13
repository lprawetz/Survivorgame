using Godot;
using System.Collections.Generic;
using SurvivorGame.Combat;
using SurvivorGame.Core;
using SurvivorGame.Characters;
using SurvivorGame.Equipment;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Ladenfenster eines Händlers. Öffnet ein Spieler den Laden (Aktiv-Taste), bekommt JEDER Spieler
    /// sein eigenes Fenster und kauft gleichzeitig mit seinem eigenen Gold – wie beim Level-Up
    /// (SeatHost: eigener Bereich, eigene Markierung, eigenes Gerät). Wer fertig ist, schließt sein
    /// Fenster (B / „Schließen“); sind alle zu, läuft das Spiel weiter.
    /// Die Oberfläche wird im Code aufgebaut (MerchantUI.tscn ist nur die Hülle).
    /// </summary>
    public partial class MerchantUI : CanvasLayer
    {
        private static readonly Vector2 DesignSize = new(760, 470);

        private Panel    _backdrop;
        private SeatHost _host;
        private Merchant _merchant;
        private ulong    _closedFrame;

        public override void _Ready()
        {
            ProcessMode = ProcessModeEnum.Always;
            Layer       = 9;
            _backdrop = new Panel { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
            _backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            MenuStyle.StyleOverlay(_backdrop, 0.5f);
            AddChild(_backdrop);
            _host = new SeatHost { Name = "Seats", Theme = MenuStyle.Theme, MenuSource = PauseController.Shop, Backdrop = _backdrop };
            _host.Blocked = () => PauseController.IsPausedFor(PauseController.Menu);
            _host.AllClosed += OnAllClosed;
            AddChild(_host);
        }

        public void Open(Merchant merchant, int playerIndex)
        {
            // Nur für den Spieler, der den Laden öffnet – die anderen spielen weiter
            if (merchant == null || !IsInstanceValid(merchant) || _host.IsOpen(playerIndex)) return;
            if (_host.Count > 0 && _merchant != merchant) return; // ein anderer Händler ist gerade offen
            // Dieselbe Taste kann „Schließen" drücken und im selben Frame als Aktiv-Taste gelten
            if (Engine.GetProcessFrames() <= _closedFrame + 1 || PauseController.JustLeftMenu(playerIndex)) return;

            OpenSeat(merchant, playerIndex);
        }

        /// <summary>Zurück aus dem Inventar (Tab): ohne die Sperren gegen Doppeldrücken.</summary>
        internal void Reopen(Merchant merchant, int playerIndex)
        {
            if (merchant == null || !IsInstanceValid(merchant) || _host.IsOpen(playerIndex)) return;
            if (_host.Count > 0 && _merchant != merchant) return;
            OpenSeat(merchant, playerIndex);
        }

        private void OpenSeat(Merchant merchant, int playerIndex)
        {
            _merchant = merchant;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && IsInstanceValid(p) && p.PlayerIndex == playerIndex)
                {
                    var panel = new MerchantPanel { Ui = this, Merchant = merchant, Buyer = p, Coop = _host.IsCoop };
                    int index = p.PlayerIndex;
                    _host.Open(index, panel, DesignSize, () => CloseSeat(index));
                }
        }

        internal SeatHost Host => _host;

        internal void CloseSeat(int playerIndex) => _host.Close(playerIndex);

        /// <summary>Nach einem Kauf: Fenster der anderen aktualisieren (Bestand hat sich geändert).</summary>
        internal void RefreshAll()
        {
            foreach (var c in GetTree().GetNodesInGroup("merchant_panel"))
                if (c is MerchantPanel mp && IsInstanceValid(mp)) mp.Refresh();
        }

        private void OnAllClosed()
        {
            _backdrop.Visible = false;
            _closedFrame = Engine.GetProcessFrames();
            _merchant = null;
        }
    }

    /// <summary>
    /// Ladenfenster eines Spielers, drei Spalten:
    ///   Angebote (Icon, Name, Preis) │ Details des gewählten Angebots + (umschaltbar) die angelegten
    ///   Teile desselben Platzes │ eigene Attribute mit ▲/▼-Vorschau „wenn ich es anlege“.
    /// Vergleich umschalten: Schalter im Fenster oder X / F; Y / Tab wechselt ins Inventar und zurück (gilt pro Spieler, bleibt gemerkt).
    /// Zu teure Angebote bleiben wählbar (zum Ansehen), der Kauf wird dann abgelehnt.
    /// </summary>
    public partial class MerchantPanel : PanelContainer, ISeatContent
    {
        public MerchantUI Ui;
        public Merchant   Merchant;
        public Player     Buyer;
        public bool       Coop;

        private const float OfferWidth  = 290f;
        private const float DetailWidth = 236f;
        private const float StatsWidth  = 168f;

        private static readonly Dictionary<int, bool> CompareOn = new(); // pro Spieler gemerkt
        private static readonly Color GoldColor = new("#FFCC44");

        private Label         _goldLabel;
        private Label         _status;
        private VBoxContainer _offers;
        private CheckButton   _compareToggle;
        private int           _lastIndex = -1;
        private int           _shownIndex = -1;

        // Details
        private Label         _dName, _dType, _dFlavor;
        private RichTextLabel _dStats;
        private VBoxContainer _wornBox;
        // Attribute
        private readonly Dictionary<StatAttribute, (Label Value, Label Delta)> _attrRows = new();
        private Label _hpLabel, _deltaHint;

        private bool Compare => !CompareOn.TryGetValue(Buyer.PlayerIndex, out bool on) || on;

        public override void _Ready()
        {
            AddToGroup("merchant_panel");
            Theme = MenuStyle.Theme;
            AddThemeStyleboxOverride("panel", MenuStyle.WindowBox(Coop ? Buyer.PlayerColor : GoldColor));

            var root = new VBoxContainer();
            root.AddThemeConstantOverride("separation", 8);
            AddChild(root);

            // Kopf: Titel links, Gold rechts
            var head = new HBoxContainer();
            root.AddChild(head);
            var title = new Label { Text = $"Händler · {Merchant.CultureName}" + (Coop ? $"  –  P{Buyer.PlayerIndex + 1}" : ""), SizeFlagsHorizontal = SizeFlags.ExpandFill };
            MenuStyle.StyleTitle(title, 24);
            if (Coop) title.AddThemeColorOverride("font_color", Buyer.PlayerColor);
            head.AddChild(title);
            _goldLabel = new Label { VerticalAlignment = VerticalAlignment.Center };
            _goldLabel.AddThemeColorOverride("font_color", GoldColor);
            _goldLabel.AddThemeFontSizeOverride("font_size", 18);
            head.AddChild(_goldLabel);

            var columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
            columns.AddThemeConstantOverride("separation", 14);
            root.AddChild(columns);

            // ── Angebote
            var left = new VBoxContainer { CustomMinimumSize = new Vector2(OfferWidth, 0) };
            left.AddThemeConstantOverride("separation", 6);
            columns.AddChild(left);
            left.AddChild(MenuStyle.Header("Angebote"));
            var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
            left.AddChild(scroll);
            _offers = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _offers.AddThemeConstantOverride("separation", 5);
            scroll.AddChild(_offers);

            // ── Details + Vergleich
            var mid = new VBoxContainer { CustomMinimumSize = new Vector2(DetailWidth, 0) };
            mid.AddThemeConstantOverride("separation", 6);
            columns.AddChild(mid);
            mid.AddChild(MenuStyle.Header("Details"));
            var card = new PanelContainer();
            card.AddThemeStyleboxOverride("panel", InventoryPanel.InfoCardBox());
            mid.AddChild(card);
            var info = new VBoxContainer();
            info.AddThemeConstantOverride("separation", 2);
            card.AddChild(info);
            _dName = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
            _dName.AddThemeFontSizeOverride("font_size", 15);
            info.AddChild(_dName);
            _dType = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
            _dType.AddThemeFontSizeOverride("font_size", 11);
            _dType.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.55f));
            info.AddChild(_dType);
            _dStats = NewRich(13);
            info.AddChild(_dStats);
            _dFlavor = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
            _dFlavor.AddThemeFontSizeOverride("font_size", 11);
            _dFlavor.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.6f));
            info.AddChild(_dFlavor);

            _compareToggle = new CheckButton { Text = $"Angelegtes zeigen  ({PlayerInputManager.Instance?.InfoLabel(Buyer.PlayerIndex) ?? "X"})", ButtonPressed = Compare };
            _compareToggle.AddThemeFontSizeOverride("font_size", 12);
            _compareToggle.Toggled += on => { CompareOn[Buyer.PlayerIndex] = on; ShowDetail(_shownIndex); };
            _compareToggle.FocusEntered += () => ShowDetail(_shownIndex); // Details bleiben stehen
            mid.AddChild(_compareToggle);
            var wornScroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
            mid.AddChild(wornScroll);
            _wornBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _wornBox.AddThemeConstantOverride("separation", 4);
            wornScroll.AddChild(_wornBox);

            // ── Attribute
            var right = new VBoxContainer { CustomMinimumSize = new Vector2(StatsWidth, 0) };
            right.AddThemeConstantOverride("separation", 3);
            columns.AddChild(right);
            right.AddChild(MenuStyle.Header("Attribute"));
            foreach (StatAttribute a in System.Enum.GetValues(typeof(StatAttribute)))
            {
                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 4);
                var name = new Label { Text = a.ToGerman(), SizeFlagsHorizontal = SizeFlags.ExpandFill };
                name.AddThemeFontSizeOverride("font_size", 13);
                name.AddThemeColorOverride("font_color", ItemInfo.AttributeColor(a));
                row.AddChild(name);
                var value = new Label { HorizontalAlignment = HorizontalAlignment.Right };
                value.AddThemeFontSizeOverride("font_size", 13);
                value.AddThemeColorOverride("font_color", MenuStyle.TitleColor);
                row.AddChild(value);
                var delta = new Label { HorizontalAlignment = HorizontalAlignment.Right, CustomMinimumSize = new Vector2(30, 0) };
                delta.AddThemeFontSizeOverride("font_size", 13);
                row.AddChild(delta);
                right.AddChild(row);
                _attrRows[a] = (value, delta);
            }
            _deltaHint = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
            _deltaHint.AddThemeFontSizeOverride("font_size", 10);
            _deltaHint.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.5f));
            right.AddChild(_deltaHint);
            right.AddChild(MenuStyle.Divider(StatsWidth));
            _hpLabel = new Label();
            _hpLabel.AddThemeFontSizeOverride("font_size", 13);
            _hpLabel.AddThemeColorOverride("font_color", new Color("FF9FA2"));
            right.AddChild(_hpLabel);

            // ── Fuß
            _status = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            _status.AddThemeFontSizeOverride("font_size", 13);
            root.AddChild(_status);
            var foot = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            foot.AddThemeConstantOverride("separation", 12);
            root.AddChild(foot);
            var toInv = new Button { Text = $"Inventar  ({PlayerInputManager.Instance?.ToggleLabel(Buyer.PlayerIndex) ?? "Y"})", CustomMinimumSize = new Vector2(200, 0) };
            toInv.Pressed += OnToggle;
            toInv.FocusEntered += () => ShowDetail(_shownIndex);
            foot.AddChild(toInv);
            var close = new Button { Text = "Schließen", CustomMinimumSize = new Vector2(200, 0) };
            close.Pressed += () => Ui.CloseSeat(Buyer.PlayerIndex);
            close.FocusEntered += () => ShowDetail(_shownIndex);
            foot.AddChild(close);

            Refresh();
        }

        private static RichTextLabel NewRich(int size)
        {
            var r = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            r.AddThemeFontSizeOverride("normal_font_size", size);
            r.AddThemeColorOverride("default_color", MenuStyle.TextNormal);
            return r;
        }

        public void OnShoulder(int direction) { }

        /// <summary>X / F / Num 3: Vergleich mit Angelegtem ein/aus.</summary>
        public void OnInfo() => _compareToggle.ButtonPressed = !_compareToggle.ButtonPressed;

        /// <summary>Y / Tab / Num 2: ins Inventar wechseln – von dort geht es mit derselben Taste zurück.</summary>
        public void OnToggle()
        {
            var inv = InventoryUI.Find(GetTree());
            if (inv == null) return;
            var ui = Ui; var merchant = Merchant; int idx = Buyer.PlayerIndex;
            if (inv.Open(idx, () => ui.Reopen(merchant, idx), "Laden")) ui.CloseSeat(idx);
        }

        // ─── Angebote ─────────────────────────────────────────────────────

        private static ItemInstance AsItem(Merchant.Offer o) =>
            o.Kind == Merchant.OfferKind.Item ? new ItemInstance(o.ItemId) : null;

        private static string ShortName(Merchant.Offer o, ItemInstance item) => o.Kind switch
        {
            Merchant.OfferKind.HealthPotion => "Heiltrank",
            _ when item?.Def != null        => item.Name,
            _                               => o.Describe(),
        };

        private int Gold => GameWorld.Instance?.Experience?.GetGold(Buyer.PlayerIndex) ?? 0;

        public void Refresh()
        {
            if (Merchant == null || !IsInstanceValid(Merchant) || Buyer == null || !IsInstanceValid(Buyer)) { Ui.CloseSeat(Buyer?.PlayerIndex ?? -1); return; }
            foreach (Node child in _offers.GetChildren()) { _offers.RemoveChild(child); child.QueueFree(); }

            int gold = Gold;
            _goldLabel.Text = $"{gold} Gold";

            var buttons = new List<Button>();
            for (int i = 0; i < Merchant.Inventory.Count; i++)
            {
                int index = i;
                var offer = Merchant.Inventory[i];
                var item  = AsItem(offer);
                bool cheap = gold >= offer.Price;

                var btn = new Button { CustomMinimumSize = new Vector2(OfferWidth - 12, 46), ClipText = true };
                ItemIcons.Attach(btn, item?.Def != null ? ItemIcons.ForItem(item.Def) : ItemIcons.Potion);
                // Zwei Zeilen: Name oben, Preis darunter (lange Namen passen so ganz hinein)
                var row = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
                row.SetAnchorsPreset(LayoutPreset.FullRect);
                row.OffsetLeft = 44; row.OffsetRight = -8;
                row.AddThemeConstantOverride("separation", -2);
                btn.AddChild(row);
                var name = new Label { Text = ShortName(offer, item), ClipText = true, MouseFilter = MouseFilterEnum.Ignore };
                name.AddThemeFontSizeOverride("font_size", 14);
                if (item != null) name.AddThemeColorOverride("font_color", item.RarityColor);
                row.AddChild(name);
                var price = new Label { Text = $"{offer.Price} Gold", MouseFilter = MouseFilterEnum.Ignore };
                price.AddThemeFontSizeOverride("font_size", 12);
                price.AddThemeColorOverride("font_color", cheap ? GoldColor : ItemInfo.Worse);
                row.AddChild(price);
                if (!cheap) btn.Modulate = new Color(1f, 1f, 1f, 0.6f);

                btn.Pressed      += () => Buy(index);
                btn.FocusEntered += () => ShowDetail(index);
                _offers.AddChild(btn);
                buttons.Add(btn);
            }
            if (Merchant.Inventory.Count == 0)
                _offers.AddChild(new Label { Text = "Ausverkauft." });

            if (_lastIndex >= 0 && buttons.Count > 0)
                Ui.Host.Select(Buyer.PlayerIndex, buttons[Mathf.Min(_lastIndex, buttons.Count - 1)]);
            else
                ShowDetail(Mathf.Clamp(_shownIndex, 0, Merchant.Inventory.Count - 1));
        }

        // ─── Details und Vergleich ────────────────────────────────────────

        private void ShowDetail(int index)
        {
            if (Merchant == null || !IsInstanceValid(Merchant)) return;
            Clear(_wornBox);
            var sm = Buyer.SetManager;
            _hpLabel.Text = $"Leben {(int)Buyer.CurrentHp} / {(int)Buyer.MaxHp}";

            if (index < 0 || index >= Merchant.Inventory.Count)
            {
                _shownIndex = -1;
                _dName.Text = ""; _dType.Text = ""; _dStats.Text = ""; _dFlavor.Text = "Angebot wählen, um Details zu sehen.";
                _compareToggle.Visible = false;
                RefreshAttributes(null);
                return;
            }
            _shownIndex = index;
            var offer = Merchant.Inventory[index];
            var item  = AsItem(offer);

            if (item?.Def == null)
            {
                // Heiltrank
                _dName.Text = "Heiltrank";
                _dName.AddThemeColorOverride("font_color", MenuStyle.TitleColor);
                _dType.Text = $"Verbrauchsgut · {offer.Price} Gold";
                float heal = Mathf.Min(Buyer.MaxHp * 0.5f, Buyer.MaxHp - Buyer.CurrentHp);
                _dStats.Text = $"Heilt sofort 50 % deines Lebens.\n[color=#FF9FA2]+{(int)heal} Leben[/color] jetzt";
                _dFlavor.Text = Buyer.CurrentHp >= Buyer.MaxHp ? "Du bist schon bei vollem Leben." : "";
                _compareToggle.Visible = false;
                RefreshAttributes(null);
                return;
            }

            _dName.Text = item.Name;
            _dName.AddThemeColorOverride("font_color", item.RarityColor);
            _dType.Text  = $"{ItemInfo.TypeLine(item)} · {offer.Price} Gold";
            _dStats.Text = ItemInfo.BonusesBBCode(item, "\n");
            _dFlavor.Text = SetLine(item.Def, sm) ?? item.Def.Flavor ?? "";
            _compareToggle.Visible = true;
            RefreshAttributes(item);

            if (!Compare) return;
            var worn = ItemInfo.WornFor(sm, item.Def);
            var head = new Label { Text = "Angelegt" };
            head.AddThemeFontSizeOverride("font_size", 12);
            head.AddThemeColorOverride("font_color", MenuStyle.Accent);
            _wornBox.AddChild(head);
            if (worn.Count == 0)
            {
                var free = new Label { Text = "Platz frei – wird beim Kauf direkt angelegt.", AutowrapMode = TextServer.AutowrapMode.WordSmart };
                free.AddThemeFontSizeOverride("font_size", 12);
                free.AddThemeColorOverride("font_color", ItemInfo.Better);
                _wornBox.AddChild(free);
                return;
            }
            foreach (var w in worn) _wornBox.AddChild(WornCard(w, item));
        }

        /// <summary>Karte eines getragenen Teils; Werte, die das Angebot übertrifft, grün/rot daneben.</summary>
        private static Control WornCard(ItemInstance worn, ItemInstance offer)
        {
            var card = new PanelContainer();
            var box = InventoryPanel.InfoCardBox();
            box.BorderColor = new Color(worn.RarityColor, 0.6f);
            box.ContentMarginTop = box.ContentMarginBottom = 5;
            card.AddThemeStyleboxOverride("panel", box);
            var v = new VBoxContainer();
            v.AddThemeConstantOverride("separation", 1);
            card.AddChild(v);
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 6);
            row.AddChild(ItemIcons.Rect(ItemIcons.ForItem(worn.Def), 24f));
            var name = new Label { Text = worn.Name, SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true, VerticalAlignment = VerticalAlignment.Center };
            name.AddThemeFontSizeOverride("font_size", 13);
            name.AddThemeColorOverride("font_color", worn.RarityColor);
            row.AddChild(name);
            v.AddChild(row);

            // Je Attribut: getragen → Angebot
            var have = new Dictionary<StatAttribute, int>();
            var want = new Dictionary<StatAttribute, int>();
            foreach (var b in worn.Bonuses())  have[b.Attribute] = (have.TryGetValue(b.Attribute, out int n) ? n : 0) + b.Amount;
            foreach (var b in offer.Bonuses()) want[b.Attribute] = (want.TryGetValue(b.Attribute, out int n) ? n : 0) + b.Amount;
            var lines = new List<string>();
            foreach (StatAttribute a in System.Enum.GetValues(typeof(StatAttribute)))
            {
                have.TryGetValue(a, out int h);
                want.TryGetValue(a, out int w);
                if (h == 0 && w == 0) continue;
                int d = w - h;
                string diff = d == 0 ? "" : d > 0 ? $"  [color=#{ItemInfo.Better.ToHtml(false)}]▲{d}[/color]" : $"  [color=#{ItemInfo.Worse.ToHtml(false)}]▼{-d}[/color]";
                lines.Add($"[color=#{ItemInfo.AttributeColor(a).ToHtml(false)}]{a.ToGerman()}[/color] {(h > 0 ? "+" + h : "–")}{diff}");
            }
            var stats = NewRich(12);
            stats.Text = string.Join("\n", lines);
            v.AddChild(stats);
            return card;
        }

        private static string SetLine(ItemDef def, SetManager sm)
        {
            if (def.SetId == null || !EquipmentSetDatabase.All.TryGetValue(def.SetId, out var set)) return null;
            int wornCount  = sm?.WornCountOf(def.SetId) ?? 0;
            int ownedCount = sm?.OwnedCountOf(def.SetId) ?? 0;
            return $"Set {set.DisplayName}: {wornCount}/4 getragen, {ownedCount}/4 im Besitz.\n4 Teile: {set.AbilityDesc}";
        }

        private void RefreshAttributes(ItemInstance preview)
        {
            var sm    = Buyer.SetManager;
            var delta = ItemInfo.EquipDelta(sm, preview);
            bool any  = false;
            foreach (var (a, (value, deltaLabel)) in _attrRows)
            {
                value.Text = Buyer.Stats.Get(a).ToString();
                delta.TryGetValue(a, out int d);
                any |= d != 0;
                deltaLabel.Text = d == 0 ? "" : d > 0 ? $"▲{d}" : $"▼{-d}";
                deltaLabel.AddThemeColorOverride("font_color", d > 0 ? ItemInfo.Better : ItemInfo.Worse);
            }
            _deltaHint.Text = any ? "▲▼ = Änderung beim Anlegen" : "";
        }

        private static void Clear(Node container)
        {
            foreach (Node c in container.GetChildren()) { container.RemoveChild(c); c.QueueFree(); }
        }

        // ─── Kauf ─────────────────────────────────────────────────────────

        private void Buy(int offerIndex)
        {
            var economy = GameWorld.Instance?.Experience;
            if (economy == null || Merchant == null || !IsInstanceValid(Merchant)) { Ui.CloseSeat(Buyer.PlayerIndex); return; }
            if (offerIndex < 0 || offerIndex >= Merchant.Inventory.Count) return;

            var offer = Merchant.Inventory[offerIndex];
            string what = ShortName(offer, AsItem(offer));
            _lastIndex = offerIndex;
            if (economy.GetGold(Buyer.PlayerIndex) < offer.Price) { _status.Text = $"Zu wenig Gold – dir fehlen {offer.Price - economy.GetGold(Buyer.PlayerIndex)}."; return; }
            if (offer.Kind == Merchant.OfferKind.HealthPotion && Buyer.CurrentHp >= Buyer.MaxHp) { _status.Text = "Du bist schon bei vollem Leben."; return; }

            if (!Merchant.TryBuy(offerIndex, economy, Buyer))
                _status.Text = "Kauf nicht möglich.";
            else if (offer.Kind == Merchant.OfferKind.HealthPotion)
                _status.Text = "Geheilt.";
            else if (Buyer.SetManager != null && ItemWorn(offer))
                _status.Text = $"Gekauft und angelegt: {what}";
            else
                _status.Text = $"Gekauft: {what} – liegt im Inventar (Steuerkreuz oben / I zum Anlegen).";
            Ui.RefreshAll(); // Bestand ist für alle gleich
        }

        private bool ItemWorn(Merchant.Offer offer)
        {
            string id = offer.ItemId;
            foreach (var w in Buyer.SetManager.Worn.Values) if (w?.DefId == id) return true;
            return false;
        }
    }
}
