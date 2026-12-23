using Godot;
using System;
using SurvivorGame.Core;
using SurvivorGame.Equipment;
using SurvivorGame.Villages;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Fenster der Dorfgebäude (Schmied, Materialhändler, Glücksspieler, Verzauberer, Wirt).
    /// Öffnet ein Spieler ein Gebäude (Aktiv-Taste), bekommt JEDER Spieler sein eigenes Fenster dieses
    /// Gebäudes und bedient es gleichzeitig mit seinem eigenen Gerät – wie beim Level-Up (SeatHost).
    /// Das Spiel pausiert, bis alle ihr Fenster geschlossen haben.
    /// </summary>
    public partial class VillageUI : CanvasLayer
    {
        private static readonly Vector2 DesignSize = new(760, 600);

        private Panel    _backdrop;
        private SeatHost _host;
        private ulong    _closedFrame;

        internal SeatHost Host => _host;

        public override void _Ready()
        {
            ProcessMode = ProcessModeEnum.Always;
            Layer       = 9;
            AddToGroup("village_ui");
            _backdrop = new Panel { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
            _backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            MenuStyle.StyleOverlay(_backdrop, 0.5f);
            AddChild(_backdrop);
            _host = new SeatHost { Name = "Seats", Theme = MenuStyle.Theme, MenuSource = PauseController.Shop, Backdrop = _backdrop, AlwaysOpaque = true };
            _host.Blocked = () => PauseController.IsPausedFor(PauseController.Menu);
            _host.AllClosed += () =>
            {
                _backdrop.Visible = false;
                _closedFrame = Engine.GetProcessFrames();
            };
            AddChild(_host);
        }

        public void Open(VillageBuilding building, int playerIndex)
        {
            // Nur für den Spieler, der eintritt – die anderen spielen weiter (Zeit steht erst, wenn alle in Menüs sind)
            if (building == null || !IsInstanceValid(building) || _host.IsOpen(playerIndex)) return;
            if (Engine.GetProcessFrames() <= _closedFrame + 1 || PauseController.JustLeftMenu(playerIndex)) return; // gleiche Taste wie „Schließen"

            // Außerhalb eines Dorfes (Esse der Legendären Schmiede): Fenster für ALLE, die Zeit steht
            // bis alle es geschlossen haben – wie Händler in der Wildnis (GroupMenu)
            Player opener = null;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && IsInstanceValid(p) && p.PlayerIndex == playerIndex) opener = p;
            if (GroupMenu.IsWilderness(opener))
            {
                bool any = false;
                foreach (Node node in GetTree().GetNodesInGroup("player"))
                    if (node is Player p && IsInstanceValid(p) && !PauseController.IsInMenu(p.PlayerIndex))
                    {
                        OpenSeat(building, p.PlayerIndex, 0);
                        any = true;
                    }
                if (any) GroupMenu.Begin(this);
                return;
            }
            OpenSeat(building, playerIndex, 0);
        }

        /// <summary>Zurück aus dem Inventar (Tab): ohne die Sperren gegen Doppeldrücken, Schmiede-Reiter bleibt.</summary>
        internal void Reopen(VillageBuilding building, int playerIndex, int smithTab)
        {
            if (building == null || !IsInstanceValid(building) || _host.IsOpen(playerIndex)) return;
            OpenSeat(building, playerIndex, smithTab);
        }

        private void OpenSeat(VillageBuilding building, int playerIndex, int smithTab)
        {
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && IsInstanceValid(p) && p.PlayerIndex == playerIndex)
                {
                    var panel = new VillagePanel(this, building, p, _host.IsCoop) { SmithTab = smithTab };
                    _host.Open(p.PlayerIndex, panel, DesignSize, panel.OnCancel);
                }
        }

        internal void CloseSeat(int playerIndex) => _host.Close(playerIndex);

        /// <summary>Gemeinsames hat sich geändert (z. B. Jagdauftrag): alle Fenster neu aufbauen.</summary>
        internal void RefreshAll()
        {
            foreach (var n in GetTree().GetNodesInGroup("village_panel"))
                if (n is VillagePanel vp && IsInstanceValid(vp)) vp.Refresh();
        }
    }

    /// <summary>Fenster eines Dorfgebäudes für einen Spieler.</summary>
    public partial class VillagePanel : PanelContainer, ISeatContent
    {
        private Label          _title;
        private Label          _subtitle;
        private Label          _wallet;
        private HBoxContainer  _materials;
        private VBoxContainer  _entries;
        private HBoxContainer  _tabBar;
        private ScrollContainer _scroll;
        private Label          _status;

        private readonly VillageUI       _ui;
        private readonly VillageBuilding _building;
        private readonly Player          _player;
        private readonly bool            _coop;
        private string          _focusKey;
        private ItemInstance    _enchantItem;   // Verzauberer: aufgerufener Gegenstand
        private string          _enchantReturnKey;    // Verzauberer: Listeneintrag, aus dem der Gegenstand aufgerufen wurde
        private int             _enchantReturnScroll; // … und die Scrollposition der Liste dabei
        private bool            _keepStatus;    // Truhe: Ergebnis-Meldung nach dem Drücken stehen lassen
        private int             _smithTab;      // gewählter Reiter (Schmied: 0 Aufwerten, 1 Veredeln, 2 Set schmieden, 3 Verwerten; Truhe; Verzauberer)

        /// <summary>Schmied: anfangs gewählter Reiter (beim Zurückkommen aus dem Inventar).</summary>
        public int SmithTab { get => _smithTab; set => _smithTab = value; }

        private static readonly Color GoldColor = new("#FFCC44");

        public VillagePanel() { }   // für Godot
        public VillagePanel(VillageUI ui, VillageBuilding building, Player player, bool coop)
        {
            _ui = ui; _building = building; _player = player; _coop = coop;
        }

        public override void _Ready()
        {
            AddToGroup("village_panel");
            Theme = MenuStyle.Theme;
            AddThemeStyleboxOverride("panel", MenuStyle.WindowBox(_coop ? _player.PlayerColor : GoldColor));

            var box = new VBoxContainer();
            box.AddThemeConstantOverride("separation", 8);
            AddChild(box);

            _title = new Label { HorizontalAlignment = HorizontalAlignment.Center };
            MenuStyle.StyleTitle(_title, 26);
            box.AddChild(_title);
            _subtitle = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            _subtitle.AddThemeFontSizeOverride("font_size", 13);
            _subtitle.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.7f));
            box.AddChild(_subtitle);
            box.AddChild(MenuStyle.Divider(200f));

            var walletRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            walletRow.AddThemeConstantOverride("separation", 16);
            box.AddChild(walletRow);
            _wallet = new Label();
            _wallet.AddThemeColorOverride("font_color", GoldColor);
            _wallet.AddThemeFontSizeOverride("font_size", 16);
            walletRow.AddChild(_wallet);
            _materials = new HBoxContainer(); // eine Zeile (ein Fluss-Container bricht in der HBox jedes Material um)
            _materials.AddThemeConstantOverride("separation", 10);
            walletRow.AddChild(_materials);

            // Reiter (Schmied) stehen fest über der Liste – immer sichtbar, scrollen nicht mit
            _tabBar = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, Visible = false };
            _tabBar.AddThemeConstantOverride("separation", 8);
            box.AddChild(_tabBar);

            var scroll = new ScrollContainer
            {
                SizeFlagsVertical    = SizeFlags.ExpandFill,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            };
            box.AddChild(scroll);
            _scroll = scroll;
            _entries = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _entries.AddThemeConstantOverride("separation", 6);
            scroll.AddChild(_entries);

            _status = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            box.AddChild(_status);

            var foot = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            foot.AddThemeConstantOverride("separation", 12);
            box.AddChild(foot);
            // Fuß-Aktionen liegen fest auf Tasten (Y / B) – mit dem Stick bleibt man in der Liste
            var input = PlayerInputManager.Instance;
            int pi = _player.PlayerIndex;
            if (_building.BuildingKind == VillageBuilding.Kind.Truhe)
            {
                // Truhe: schlichtes Navigationsglossar statt Buttons (wie auf der Weltkarte)
                walletRow.Visible = false;   // Gold und Material spielen hier keine Rolle
                var hint = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };
                MenuStyle.StyleOutlined(hint, 11, new Color(MenuStyle.TextNormal, 0.65f));
                hint.Text = $"Stick / Pfeile: Bruchstück wählen   ·   {input?.ConfirmLabel(pi) ?? "A"}: einlagern bzw. mitnehmen   ·   " +
                            $"{input?.ToggleLabel(pi) ?? "Y"}: Inventar   ·   {input?.CancelLabel(pi) ?? "B"}: Schließen";
                foot.AddChild(hint);
            }
            else
            {
                foot.AddChild(MenuKeys.KeyButton("Inventar", input?.ToggleLabel(pi) ?? "Y", OnToggle, 180));
                foot.AddChild(MenuKeys.KeyButton("Schließen", input?.CancelLabel(pi) ?? "B", OnCancel, 180));
            }

            string village = _building.Village?.VillageName;
            _title.Text = _building.DisplayTitle + (string.IsNullOrEmpty(village) ? "" : $" – {village}") +
                          (_coop ? $"  ·  P{_player.PlayerIndex + 1}" : "");
            if (_coop) _title.AddThemeColorOverride("font_color", _player.PlayerColor);
            _subtitle.Text = Subtitle(_building.BuildingKind);
            Refresh();
        }

        /// <summary>B / Rücktaste / Esc: Verzauberer erst zurück zur Gegenstandsauswahl, sonst schließen.</summary>
        public void OnCancel()
        {
            if (_enchantItem != null) LeaveEnchantDetail();
            else Close();
        }

        /// <summary>Verzauberer: zurück zur Liste – Markierung und Scrollposition wie beim Aufrufen.</summary>
        private void LeaveEnchantDetail()
        {
            _enchantItem = null;
            _focusKey    = _enchantReturnKey;
            _status.Text = "";
            Refresh();
            int scroll = _enchantReturnScroll;
            if (_scroll != null) Callable.From(() => { if (IsInstanceValid(_scroll)) _scroll.ScrollVertical = scroll; }).CallDeferred();
        }

        private void Close() => _ui?.CloseSeat(_player.PlayerIndex);

        /// <summary>Y / Tab / Num 2: ins Inventar wechseln – von dort geht es mit derselben Taste zurück.</summary>
        public void OnToggle()
        {
            var inv = InventoryUI.Find(GetTree());
            if (inv == null || _ui == null) return;
            var ui = _ui; var building = _building; int idx = _player.PlayerIndex, tab = _smithTab;
            if (inv.Open(idx, () => ui.Reopen(building, idx, tab), building.DisplayTitle)) ui.CloseSeat(idx);
        }

        /// <summary>LB / RB (Q / E): Reiter wechseln (Schmied, Truhe, Verzauberer).</summary>
        public void OnShoulder(int direction)
        {
            var titles = TabTitles();
            if (titles == null || titles.Length < 2) return;
            SelectTab(Mathf.PosMod(_smithTab + direction, titles.Length));
        }

        private void SelectTab(int tab)
        {
            _smithTab = tab; _focusKey = null; _status.Text = "";
            if (_building.BuildingKind == VillageBuilding.Kind.Verzauberer) _enchantItem = null;
            Refresh();
            if (_scroll != null) _scroll.ScrollVertical = 0;
            _ui?.Host.SelectFirst(_player.PlayerIndex);
        }

        /// <summary>Reiter des Gebäudes (null = keine).</summary>
        private string[] TabTitles() => _building.BuildingKind switch
        {
            VillageBuilding.Kind.Schmied     => SmithTabs,
            _                                => null,
        };

        private static string Subtitle(VillageBuilding.Kind k) => k switch
        {
            VillageBuilding.Kind.Schmied          => "Wertet Gegenstände auf (+1 bis +5), veredelt Materialien, schmiedet Set-Teile und verwertet Altes.",
            VillageBuilding.Kind.Materialhaendler => "Kauft und verkauft Materialien. Das Material des Dorfes ist günstiger.",
            VillageBuilding.Kind.Gluecksspiel     => "Unbekannte Ware – was drin ist, zeigt sich erst nach dem Kauf.",
            VillageBuilding.Kind.Verzauberer      => "Ruf einen Gegenstand auf und wähle, welche Eigenschaft neu gewürfelt wird – oder füge eine Verzauberung hinzu.",
            VillageBuilding.Kind.Truhe            => "Alle Dorftruhen dieser Welt teilen sich einen Speicher. Was hier liegt, bleibt – auch wenn die Runde scheitert.",
            VillageBuilding.Kind.Esse             => "Hier werden legendäre Waffen aus ihren drei Bruchstücken neu geschmiedet.",
            VillageBuilding.Kind.Schrein          => "Ein Ritual verwandelt veredeltes Material deines Elements in Essenz. Sie bleibt für immer und öffnet die großen Punkte im Erinnerungsbaum.",
            _                                     => "Jagdaufträge gegen besondere Gegner. Nur einer zur Zeit.",
        };

        // ─── Inhalt ───────────────────────────────────────────────────────

        public void Refresh()
        {
            if (_building == null || !IsInstanceValid(_building) || _player == null || !IsInstanceValid(_player)) { Close(); return; }
            int scrollBefore = _scroll?.ScrollVertical ?? 0;
            int focusIndex   = _focusKey != null ? ButtonKeys(_entries).IndexOf(_focusKey) : -1;
            foreach (Node c in _entries.GetChildren()) { _entries.RemoveChild(c); c.QueueFree(); }
            foreach (Node c in _materials.GetChildren()) { _materials.RemoveChild(c); c.QueueFree(); }
            foreach (Node c in _tabBar.GetChildren()) { _tabBar.RemoveChild(c); c.QueueFree(); }
            _tabBar.Visible = false;
            if (TabTitles() is { } tabTitles && _smithTab >= tabTitles.Length) _smithTab = 0;

            var economy = GameWorld.Instance?.Experience;
            _wallet.Text = $"Gold: {economy?.GetGold(_player.PlayerIndex) ?? 0}";
            bool smith = _building.BuildingKind is VillageBuilding.Kind.Schmied or VillageBuilding.Kind.Schrein;
            foreach (MaterialType m in Enum.GetValues(typeof(MaterialType)))
            {
                int have = economy?.GetMaterial(_player.PlayerIndex, m) ?? 0;
                // Veredeltes nur beim Schmied oder wenn vorhanden (sonst wird die Zeile zu breit)
                if (MaterialCatalog.IsRefined(m) && !smith && have == 0) continue;
                var row = new HBoxContainer { TooltipText = MaterialCatalog.Name(m) };
                row.AddChild(ItemIcons.Rect(ItemIcons.ForMaterial(m), 20f, have > 0 ? 1f : 0.4f));
                var n = new Label { Text = have.ToString() };
                n.AddThemeFontSizeOverride("font_size", 13);
                row.AddChild(n);
                _materials.AddChild(row);
            }

            switch (_building.BuildingKind)
            {
                case VillageBuilding.Kind.Schmied:          BuildSmith();    break;
                case VillageBuilding.Kind.Materialhaendler: BuildTrader();   break;
                case VillageBuilding.Kind.Gluecksspiel:     BuildGamble();   break;
                case VillageBuilding.Kind.Verzauberer:      BuildEnchant();  break;
                case VillageBuilding.Kind.Truhe:            BuildChest();    break;
                case VillageBuilding.Kind.Esse:             BuildForge();    break;
                case VillageBuilding.Kind.Schrein:          BuildShrine();   break;
                default:                                    BuildInn();      break;
            }

            // Reiter (LB/RB) über der Liste
            var titles = TabTitles();
            if (titles != null)
            {
                _tabBar.AddChild(new MenuTabs(titles, _smithTab, SelectTab, _player.PlayerIndex, titles.Length > 2 ? 130f : 160f));
                _tabBar.Visible = true;
            }

            // Markierung halten: gleiches Element wie vorher. Ist es jetzt gesperrt (Material oder Gold
            // aufgebraucht) oder verschwunden, der nächste wählbare Eintrag an derselben Stelle der Liste.
            Button focus = _focusKey != null
                ? FindByKey(_tabBar, _focusKey) ?? FindByKey(_entries, _focusKey) ?? NearestInList(_entries, _focusKey, focusIndex) : null;
            if (focus == null) return;
            _ui?.Host.Select(_player.PlayerIndex, focus);
            // Die neue Liste ist erst nach dem Anordnen so hoch wie die alte – bis dahin stünde sie wieder ganz oben
            RestoreScroll(scrollBefore, focus);
        }

        private async void RestoreScroll(int scroll, Control focus)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (!IsInstanceValid(this) || !IsInsideTree() || !IsInstanceValid(_scroll)) return;
            if (!IsInstanceValid(focus) || !focus.IsInsideTree()) return; // inzwischen schon neu aufgebaut
            _scroll.ScrollVertical = scroll;
            _scroll.EnsureControlVisible(focus);
        }

        /// <summary>Schlüssel aller Listen-Buttons von oben nach unten (auch gesperrte).</summary>
        private static System.Collections.Generic.List<string> ButtonKeys(Node parent)
        {
            var keys = new System.Collections.Generic.List<string>();
            foreach (var b in KeyedButtons(parent)) keys.Add((string)b.GetMeta("key"));
            return keys;
        }

        private static System.Collections.Generic.List<Button> KeyedButtons(Node parent)
        {
            var list = new System.Collections.Generic.List<Button>();
            void Walk(Node n)
            {
                foreach (Node c in n.GetChildren())
                {
                    if (c is Button b && b.HasMeta("key")) list.Add(b);
                    else Walk(c);
                }
            }
            Walk(parent);
            return list;
        }

        /// <summary>Wählbarer Button, der dem Eintrag <paramref name="key"/> (sonst dem Platz <paramref name="index"/>) am nächsten steht.</summary>
        private static Button NearestInList(Node parent, string key, int index)
        {
            var list = KeyedButtons(parent);
            int at = list.FindIndex(b => (string)b.GetMeta("key") == key);
            if (at < 0) at = index;
            if (at < 0) return null;
            Button best = null; int bd = int.MaxValue;
            for (int i = 0; i < list.Count; i++)
                if (!list[i].Disabled && Mathf.Abs(i - at) < bd) { bd = Mathf.Abs(i - at); best = list[i]; }
            return best;
        }

        private static Button FindByKey(Node parent, string key)
        {
            foreach (Node c in parent.GetChildren())
            {
                if (c is Button b && !b.Disabled && (string)b.GetMeta("key", "") == key) return b;
                if (c.GetChildCount() > 0 && FindByKey(c, key) is { } inner) return inner;
            }
            return null;
        }

        private Button Entry(string key, string text, Texture2D icon, bool enabled, Action onPress, Color? color = null)
        {
            var btn = new Button { Text = text, Disabled = !enabled, Alignment = HorizontalAlignment.Left };
            btn.AddThemeFontSizeOverride("font_size", 14);
            btn.SetMeta("key", key);
            if (icon != null) ItemIcons.Attach(btn, icon);
            if (color is Color c) btn.AddThemeColorOverride("font_color", c);
            btn.Pressed += () =>
            {
                _focusKey = key; onPress();
                if (_building.BuildingKind is VillageBuilding.Kind.Wirt or VillageBuilding.Kind.Truhe or VillageBuilding.Kind.Esse)
                    _ui?.RefreshAll(); // Auftrag bzw. Rucksack und Truhe gelten für alle
                else Refresh();
            };
            _entries.AddChild(btn);
            return btn;
        }

        private void Info(string text)
        {
            var l = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            l.AddThemeFontSizeOverride("font_size", 13);
            l.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.6f));
            _entries.AddChild(l);
        }

        // Schmied in vier Reitern: Aufwerten, Veredeln (Grund → Stufe 2), Set-Teile schmieden, Verwerten
        private static readonly string[] SmithTabs = { "Aufwerten", "Veredeln", "Set schmieden", "Verwerten" };

        private void BuildSmith()
        {
            switch (_smithTab)
            {
                case 1:  BuildSmithRefine(); break;
                case 2:  BuildSmithSets();   break;
                case 3:  BuildSmithSalvage(); break;
                default: BuildSmithUpgrade(); break;
            }
            if (Legendary.LegendaryManager.Instance is { } lm && lm.Bag.Count > 0)
                Info("Bruchstücke legendärer Waffen kann ich nicht zusammenfügen. Dafür braucht es die Glut einer Legendären Schmiede.");
        }

        private void BuildSmithSalvage()
        {
            Info("Gegenstände aus dem Rucksack zerlegen: Je seltener, desto mehr Material. Set-Teile geben veredeltes Material ihres Sets, " +
                 "aufgewertete Teile die Hälfte der Aufwertungs-Materialien zurück. Getragenes wird nicht verwertet.");
            var sm = _player.SetManager;
            int i = 0;
            foreach (var item in new System.Collections.Generic.List<ItemInstance>(sm.Bag))
            {
                var it = item;
                var yield = VillageServices.SalvageYield(it);
                var parts = new System.Collections.Generic.List<string>();
                foreach (var (m, n) in yield) parts.Add($"{n}× {MaterialCatalog.Name(m)}");
                string gain = string.Join(", ", parts);
                Entry($"x{i++}", $"{it.Name}{(it.Upgrade > 0 ? $" +{it.Upgrade}" : "")}  →  {gain}",
                    ItemIcons.ForItem(it.Def), true,
                    () => _status.Text = VillageServices.Salvage(_player, it) ? $"{it.Name} verwertet: {gain}." : "Nicht möglich.",
                    it.RarityColor);
            }
            if (i == 0) Info("Im Rucksack liegt nichts zum Verwerten. Angelegte Teile erst im Inventar ablegen (Tab).");
        }

        private void BuildSmithRefine()
        {
            Info($"{MaterialCatalog.RefineInput} Grundmaterialien + {MaterialCatalog.RefineGold} Gold ergeben 1 veredeltes Material derselben Sorte. " +
                 "Veredeltes Material braucht man zum Schmieden von Set-Teilen.");
            var economy = GameWorld.Instance?.Experience;
            foreach (var m in MaterialCatalog.Base)
            {
                var mat = m;
                var refined = MaterialCatalog.RefinedOf(m);
                int have = economy?.GetMaterial(_player.PlayerIndex, m) ?? 0;
                int haveR = economy?.GetMaterial(_player.PlayerIndex, refined) ?? 0;
                bool ok = VillageServices.CanRefine(_player, m, out string reason);
                Entry($"r{m}",
                    $"{MaterialCatalog.RefineInput}× {MaterialCatalog.Name(m)} → 1× {MaterialCatalog.Name(refined)}  ·  {MaterialCatalog.RefineGold} Gold\n" +
                    $"   du hast {have}× {MaterialCatalog.Name(m)}, {haveR}× {MaterialCatalog.Name(refined)}{(ok ? "" : $"  –  {reason}")}",
                    ItemIcons.ForMaterial(refined), ok,
                    () => _status.Text = VillageServices.Refine(_player, mat) ? $"1× {MaterialCatalog.Name(MaterialCatalog.RefinedOf(mat))} hergestellt." : "Nicht möglich.",
                    MaterialCatalog.Glow(refined));
            }
        }

        private void BuildSmithSets()
        {
            Info("Set-Teile gibt es nicht beim Händler. Der Schmied fertigt sie aus veredeltem Material des Sets. " +
                 "Alle vier Teile eines Sets schalten seine Set-Fähigkeit frei.");
            var sm = _player.SetManager;
            foreach (var (setId, data) in EquipmentSetDatabase.All)
            {
                var mat = ItemCatalog.SetMaterial(setId);
                var head = new Label { Text = $"{data.DisplayName}  ·  {sm.OwnedCountOf(setId)}/4 im Besitz  ·  Material: {MaterialCatalog.Name(mat)}" };
                head.AddThemeFontSizeOverride("font_size", 15);
                head.AddThemeColorOverride("font_color", data.Color);
                _entries.AddChild(head);
                Info($"4 Teile: {data.AbilityDesc}");
                for (int i = 0; i < EquipmentSetData.SlotCount; i++)
                {
                    var slot = (EquipmentSlot)i;
                    var def = ItemCatalog.SetPiece(setId, slot);
                    if (def == null) continue;
                    var (gold, refined) = ItemCatalog.SetCraftCost(slot);
                    bool ok = VillageServices.CanCraftSetPiece(_player, setId, slot, out string reason);
                    string id = setId;
                    Entry($"c{setId}{slot}",
                        $"{def.Name}  ·  {refined}× {MaterialCatalog.Name(mat)}, {gold} Gold\n   {def.DescribeBonuses()}{(ok ? "" : $"  –  {reason}")}",
                        ItemIcons.ForItem(def), ok, () =>
                        {
                            var item = VillageServices.CraftSetPiece(_player, id, slot);
                            _status.Text = item == null ? "Nicht möglich."
                                : $"Geschmiedet: {item.Name}" + (_player.SetManager.IsWorn(item) ? " – direkt angelegt." : " – liegt im Rucksack.");
                        }, ItemCatalog.RarityColor(ItemRarity.Set));
                }
            }
        }

        private void BuildSmithUpgrade()
        {
            var sm = _player.SetManager;
            int i = 0;
            foreach (var item in sm.AllItems())
            {
                var it = item;
                bool worn = sm.IsWorn(it);
                if (it.IsMaxUpgrade)
                {
                    var maxed = Entry($"s{i++}", $"{it.Name} – höchste Stufe erreicht", ItemIcons.ForItem(it.Def), false, () => { }, it.RarityColor);
                    if (worn) MenuStyle.MarkWorn(maxed);
                    continue;
                }
                var (gold, mats) = it.Def.UpgradeCost(it.Upgrade);
                bool ok = Villages.VillageServices.CanUpgrade(_player, it, out string reason);
                string next = it.DescribeBaseAt(it.Upgrade + 1);
                var up = Entry($"s{i++}",
                    $"{it.Name} → +{it.Upgrade + 1}  ·  {gold} Gold, {mats}× {MaterialCatalog.Name(it.Def.Material)}\n   danach: {next}{(ok ? "" : $"  –  {reason}")}",
                    ItemIcons.ForItem(it.Def), ok,
                    () => _status.Text = VillageServices.Upgrade(_player, it) ? $"{it.Name} geschmiedet!" : "Nicht möglich.",
                    it.RarityColor);
                if (worn) MenuStyle.MarkWorn(up);
            }
            if (i == 0) Info("Du hast noch keine Gegenstände.");
        }

        private void BuildTrader()
        {
            var economy = GameWorld.Instance?.Experience;
            var v = _building.Village;
            int gold = economy?.GetGold(_player.PlayerIndex) ?? 0;
            Info($"−  verkauft 1 Stück für {VillageServices.SellPrice} Gold, +  kauft 1 Stück. In der Mitte steht, wie viel du besitzt.");
            foreach (MaterialType m in MaterialCatalog.Base)
            {
                var mat = m;
                int price = VillageServices.BuyPrice(m, v);
                int have  = economy?.GetMaterial(_player.PlayerIndex, m) ?? 0;
                bool local = m == VillageServices.CultureMaterial(v);

                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 8);
                _entries.AddChild(row);
                row.AddChild(ItemIcons.Rect(ItemIcons.ForMaterial(m), 24f, 1f));
                var name = new Label
                {
                    Text = $"{MaterialCatalog.Name(m)}{(local ? "  (Dorfware)" : "")}\n   Kauf {price} Gold  ·  Verkauf {VillageServices.SellPrice} Gold",
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                };
                name.AddThemeFontSizeOverride("font_size", 14);
                if (local) name.AddThemeColorOverride("font_color", GoldColor);
                row.AddChild(name);

                row.AddChild(TradeButton($"v{m}", "−", have > 0,
                    () => _status.Text = VillageServices.SellMaterial(_player, mat) ? $"1× {MaterialCatalog.Name(mat)} verkauft (+{VillageServices.SellPrice} Gold)." : "Nichts zu verkaufen."));
                var count = new Label { Text = have.ToString(), HorizontalAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(56, 0) };
                count.AddThemeFontSizeOverride("font_size", 18);
                count.AddThemeColorOverride("font_color", MaterialCatalog.Glow(m));
                row.AddChild(count);
                row.AddChild(TradeButton($"b{m}", "+", gold >= price,
                    () => _status.Text = VillageServices.BuyMaterial(_player, mat, v) ? $"1× {MaterialCatalog.Name(mat)} gekauft (−{price} Gold)." : "Zu wenig Gold."));
            }
        }

        /// <summary>Kleiner ± -Knopf des Materialhändlers (Markierung bleibt nach dem Kauf auf ihm).</summary>
        private Button TradeButton(string key, string text, bool enabled, Action onPress)
        {
            var b = new Button { Text = text, Disabled = !enabled, CustomMinimumSize = new Vector2(44, 36) };
            b.AddThemeFontSizeOverride("font_size", 20);
            b.SetMeta("key", key);
            b.ActionMode = BaseButton.ActionModeEnum.Press; // Maus: schon beim Drücken, damit Halten wiederholen kann
            b.Pressed += () =>
            {
                _focusKey = key; onPress(); Refresh();
                // Gedrückt halten: nach kurzer Pause wiederholt kaufen/verkaufen
                _repeatKey = key; _repeatAction = onPress; _repeatTimer = RepeatDelay;
            };
            return b;
        }

        // ─── Gedrückt halten (Materialhändler ±) ────────────────────────
        private const float RepeatDelay = 0.4f, RepeatInterval = 0.08f;
        private string _repeatKey;
        private Action _repeatAction;
        private float  _repeatTimer;

        public override void _Process(double delta)
        {
            if (_repeatKey == null) return;
            bool held = (PlayerInputManager.Instance?.IsMenuConfirmHeld(_player.PlayerIndex) ?? false)
                        || Input.IsMouseButtonPressed(MouseButton.Left);
            var btn = FindByKey(_entries, _repeatKey); // null, sobald der Knopf gesperrt ist (kein Gold/Material mehr)
            if (!held || btn == null || _focusKey != _repeatKey) { _repeatKey = null; _repeatAction = null; return; }
            _repeatTimer -= (float)delta;
            if (_repeatTimer > 0f) return;
            _repeatTimer = RepeatInterval;
            _repeatAction?.Invoke();
            Refresh();
        }

        private void BuildGamble()
        {
            int gold = GameWorld.Instance?.Experience?.GetGold(_player.PlayerIndex) ?? 0;
            foreach (VillageServices.GambleKind k in Enum.GetValues(typeof(VillageServices.GambleKind)))
            {
                var kind = k;
                int price = VillageServices.GamblePrice(k);
                Entry($"g{k}", $"{VillageServices.GambleName(k)}  ·  {price} Gold", null, gold >= price, () =>
                {
                    var item = VillageServices.Gamble(_player, kind);
                    _status.Text = item == null ? "Zu wenig Gold."
                        : $"Gewonnen: {item.Name} ({ItemCatalog.RarityName(item.Rarity)}) – {item.DescribeBonuses()}"
                          + (_player.SetManager.IsWorn(item) ? "\nDirekt angelegt." : "\nLiegt im Rucksack.");
                });
            }
        }

        // Verzauberer in zwei Schritten: Gegenstand aufrufen → Eigenschaft wählen, die neu gewürfelt wird
        private void BuildEnchant()
        {
            var sm = _player.SetManager;
            if (_enchantItem != null && !System.Linq.Enumerable.Contains(sm.AllItems(), _enchantItem)) _enchantItem = null;
            if (_enchantItem != null) { BuildEnchantDetail(_enchantItem); return; }

            // Angelegtes ist farblich hinterlegt (MenuStyle.MarkWorn)
            int i = 0;
            foreach (var item in sm.AllItems())
            {
                var it = item;
                string key = $"e{i++}";
                var b = Entry(key, $"{it.Name}\n   {it.DescribeBonuses()}", ItemIcons.ForItem(it.Def), true, () =>
                {
                    _enchantItem = it;
                    _enchantReturnKey    = key;
                    _enchantReturnScroll = _scroll?.ScrollVertical ?? 0;
                    if (_scroll != null) Callable.From(() => _scroll.ScrollVertical = 0).CallDeferred();
                    _focusKey    = null;
                    _status.Text = "";
                }, it.RarityColor);
                if (sm.IsWorn(it)) MenuStyle.MarkWorn(b);
            }
            if (i == 0) Info("Du hast noch keine Gegenstände.");
        }

        private void BuildEnchantDetail(ItemInstance it)
        {
            var sm = _player.SetManager;
            int gold = GameWorld.Instance?.Experience?.GetGold(_player.PlayerIndex) ?? 0;

            var head = new HBoxContainer();
            head.AddThemeConstantOverride("separation", 10);
            head.AddChild(ItemIcons.Rect(ItemIcons.ForItem(it.Def), 48f));
            var name = new Label { Text = $"{it.Name}\n{ItemCatalog.RarityName(it.Rarity)}", VerticalAlignment = VerticalAlignment.Center };
            name.AddThemeColorOverride("font_color", it.RarityColor);
            name.AddThemeFontSizeOverride("font_size", 16);
            head.AddChild(name);
            _entries.AddChild(head);
            Info("Wähle die Eigenschaft, die neu gewürfelt wird. Eigenschaft und Wert ändern sich, die anderen bleiben.");

            // Grundwerte (Werte auf der aktuellen Aufwertungsstufe)
            int price = VillageServices.RerollPrice(it);
            var rolls = it.BaseRolls;
            for (int line = 0; line < rolls.Length; line++)
            {
                int l = line;
                var b = rolls[line];
                int shown = it.Def.BonusAt(b.Amount, it.Upgrade);
                var (lo, hi, elo, ehi) = VillageServices.RerollRange(it, line);
                string range = it.Upgrade > 0 ? "Grundwert" : "Wert";
                Entry($"r{line}",
                    $"{Characters.AttributeExtensions.ToGerman(b.Attribute)} +{shown}  →  neu würfeln  ·  {price} Gold\n   {range} {lo}–{hi} (Beweglichkeit {elo}–{ehi}), keine Eigenschaft doppelt",
                    null, gold >= price, () =>
                    {
                        if (!VillageServices.RerollLine(_player, it, l, out var before, out var after)) { _status.Text = "Zu wenig Gold."; return; }
                        _status.Text = $"{Characters.AttributeExtensions.ToGerman(before.Attribute)} +{it.Def.BonusAt(before.Amount, it.Upgrade)}  →  " +
                                       $"{Characters.AttributeExtensions.ToGerman(after.Attribute)} +{it.Def.BonusAt(after.Amount, it.Upgrade)}";
                    });
            }

            // Verzauberung (Zusatzwert)
            int ePrice = VillageServices.EnchantPrice(it);
            string eText = it.EnchantAttr is Characters.StatAttribute ea
                ? $"Verzauberung: {Characters.AttributeExtensions.ToGerman(ea)} +{it.EnchantAmount}  →  neu würfeln  ·  {ePrice} Gold"
                : $"Verzauberung hinzufügen (ein Zusatzwert)  ·  {ePrice} Gold";
            Entry("ench", eText, null, gold >= ePrice, () =>
            {
                _status.Text = VillageServices.Enchant(_player, it) ? $"Verzaubert: {it.DescribeBonuses()}" : "Zu wenig Gold.";
            }, new Color("86CAF4")); // Wasser_6

            // Zurück zur Auswahl liegt auf B (wie „Zurück“ überall) – kein Listeneintrag mehr
            var back = MenuKeys.KeyButton("Anderen Gegenstand wählen", PlayerInputManager.Instance?.CancelLabel(_player.PlayerIndex) ?? "B", OnCancel, 0, 13);
            back.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            _entries.AddChild(back);
        }

        // ─── Dorftruhe und Legendäre Schmiede ────────────────────────────

        private static Texture2D FragmentIcon(Legendary.Fragment f) =>
            ResourceLoader.Exists(f.IconPath) ? GD.Load<Texture2D>(f.IconPath) : null;

        private static Texture2D WeaponIcon(Legendary.Weapon w) =>
            ResourceLoader.Exists(w.IconPath) ? GD.Load<Texture2D>(w.IconPath) : null;

        private void BuildChest()
        {
            var lm   = Legendary.LegendaryManager.Instance;
            var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            if (lm == null || save == null) { Info("Die Truhe klemmt."); return; }

            // Eine Zeile je Waffe (wie die Sets im Inventar): Waffe, dahinter ihre drei Bruchstücke.
            // Jedes Feld zeigt, wo das Stück liegt; Drücken legt es in die Truhe bzw. nimmt es mit.
            foreach (var w in Legendary.LegendaryCatalog.Weapons)
            {
                bool forged = save.HasWeapon(w.Id);
                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 8);
                _entries.AddChild(row);

                var icon = ItemIcons.Rect(WeaponIcon(w), 44f, forged ? 1f : 0.85f);
                icon.MouseFilter = MouseFilterEnum.Ignore;
                row.AddChild(icon);

                var names = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
                names.AddThemeConstantOverride("separation", 0);
                row.AddChild(names);
                var name = new Label { Text = w.Name, ClipText = true };
                name.AddThemeFontSizeOverride("font_size", 15);
                name.AddThemeColorOverride("font_color", w.Accent.Lerp(Colors.White, 0.25f));
                names.AddChild(name);
                string hero = Characters.CharacterDatabase.All.TryGetValue(w.CharacterId, out var cd) ? cd.DisplayName : w.CharacterId;
                int found = forged ? 3 : lm.CountInBag(w) + lm.CountInChest(w);
                var sub = new Label { Text = forged ? $"{hero}  ·  geschmiedet ✓" : $"{hero}  ·  {found}/3 Bruchstücke" };
                sub.AddThemeFontSizeOverride("font_size", 11);
                sub.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, forged || found == 3 ? 0.9f : 0.6f));
                names.AddChild(sub);

                if (forged) continue;   // Waffe fertig: keine Bruchstücke mehr
                foreach (var f in w.Fragments)
                    row.AddChild(FragmentSlot(f, lm, save));
            }

            // Legende
            var legend = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            legend.AddThemeConstantOverride("separation", 18);
            _entries.AddChild(legend);
            foreach (var (text, color) in new[] { ("Rucksack – geht verloren, wenn die Runde scheitert", BagColor), ("Truhe – bleibt erhalten", ChestColor) })
            {
                var item = new HBoxContainer();
                item.AddThemeConstantOverride("separation", 5);
                item.AddChild(new ColorRect { Color = color, CustomMinimumSize = new Vector2(10, 10), SizeFlagsVertical = SizeFlags.ShrinkCenter });
                var l = new Label { Text = text };
                l.AddThemeFontSizeOverride("font_size", 11);
                l.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.65f));
                item.AddChild(l);
                legend.AddChild(item);
            }
        }

        private static readonly Color BagColor   = new("#F0A040");   // Rucksack: unsicher
        private static readonly Color ChestColor = new("#6FD98A");   // Truhe: sicher

        /// <summary>Feld eines Bruchstücks: Symbol + Ort (Rucksack / Truhe / fehlt). Fehlende sind nicht wählbar.</summary>
        private Control FragmentSlot(Legendary.Fragment f, Legendary.LegendaryManager lm, SaveSystem save)
        {
            string id = f.Id;
            bool inBag   = lm.Bag.Contains(id);
            bool inChest = !inBag && save.ChestContains(id);
            bool have    = inBag || inChest;
            Color where  = inBag ? BagColor : ChestColor;

            var btn = new Button { CustomMinimumSize = new Vector2(78, 70), Disabled = !have, FocusMode = FocusModeEnum.None };
            btn.SetMeta("key", $"c{id}");
            btn.TooltipText = $"{f.Name} – {f.Part}";
            var sb = new StyleBoxFlat
            {
                BgColor = have ? new Color(where, 0.14f) : new Color(0, 0, 0, 0.25f),
                BorderColor = have ? where : new Color(MenuStyle.TextNormal, 0.15f),
            };
            sb.SetBorderWidthAll(have ? 2 : 1);
            sb.SetCornerRadiusAll(5);
            foreach (var state in new[] { "normal", "hover", "pressed", "focus", "disabled" })
                btn.AddThemeStyleboxOverride(state, sb);

            var box = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
            box.SetAnchorsPreset(LayoutPreset.FullRect);
            box.AddThemeConstantOverride("separation", 1);
            btn.AddChild(box);
            var icon = ItemIcons.Rect(FragmentIcon(f), 36f, have ? 1f : 0.18f);
            icon.MouseFilter = MouseFilterEnum.Ignore;
            icon.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
            box.AddChild(icon);
            var where_ = new Label { Text = inBag ? "Rucksack" : inChest ? "Truhe" : "fehlt", HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
            where_.AddThemeFontSizeOverride("font_size", 10);
            where_.AddThemeColorOverride("font_color", have ? where : new Color(MenuStyle.TextNormal, 0.35f));
            box.AddChild(where_);

            if (!have) return btn;
            btn.FocusEntered += () => { if (_keepStatus) { _keepStatus = false; return; } _status.Text = $"{f.Name} ({f.Part} von {f.Weapon.Name})  ·  " +
                (inBag ? "liegt im Rucksack – drücken zum Einlagern" : "liegt sicher in der Truhe – drücken zum Mitnehmen"); };
            btn.Pressed += () =>
            {
                _focusKey = $"c{id}";
                _keepStatus = true;   // Meldung nicht vom erneuten Markieren überschreiben
                if (inBag) _status.Text = lm.Deposit(id) ? $"{f.Name} liegt jetzt sicher in der Truhe." : "Nicht möglich.";
                else       _status.Text = lm.Withdraw(id) ? $"{f.Name} ist im Rucksack. Gut darauf aufpassen!" : "Nicht möglich.";
                _ui?.RefreshAll();   // Rucksack und Truhe gelten für alle
            };
            return btn;
        }

        private void BuildForge()
        {
            var lm   = Legendary.LegendaryManager.Instance;
            var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            var economy = GameWorld.Instance?.Experience;
            if (lm == null || save == null) { Info("Die Esse ist kalt."); return; }

            Info($"Alle drei Bruchstücke müssen im Rucksack liegen. Neu schmieden kostet {Legendary.LegendaryManager.ForgeGold} Gold. " +
                 "Die Waffe gehört danach für immer ihrem Helden und wird in der Charakterauswahl ausgerüstet.");
            int gold = economy?.GetGold(_player.PlayerIndex) ?? 0;
            foreach (var w in Legendary.LegendaryCatalog.Weapons)
            {
                string hero = Characters.CharacterDatabase.All.TryGetValue(w.CharacterId, out var cd) ? cd.DisplayName : w.CharacterId;
                if (save.HasWeapon(w.Id))
                {
                    Entry($"f{w.Id}", $"{w.FullName} ({hero})  ·  geschmiedet ✓", WeaponIcon(w), false, () => { }, w.Accent);
                    continue;
                }

                int inBag = 0;
                var missing = new System.Collections.Generic.List<string>();
                foreach (var f in w.Fragments)
                {
                    if (lm.Bag.Contains(f.Id)) inBag++;
                    else if (save.ChestContains(f.Id)) missing.Add($"{f.Name} (in der Truhe)");
                    else missing.Add(f.Name);
                }
                bool ready = inBag == 3;
                string text = ready
                    ? $"{w.FullName} ({hero})  ·  Neu schmieden für {Legendary.LegendaryManager.ForgeGold} Gold"
                    : $"{w.FullName} ({hero})  ·  {inBag}/3 im Rucksack\n   fehlt: {string.Join(", ", missing)}";
                Entry($"f{w.Id}", text, WeaponIcon(w), ready && gold >= Legendary.LegendaryManager.ForgeGold, () =>
                {
                    if (economy == null || economy.GetGold(_player.PlayerIndex) < Legendary.LegendaryManager.ForgeGold) { _status.Text = "Zu wenig Gold."; return; }
                    if (!lm.Forge(w)) { _status.Text = "Nicht möglich."; return; }
                    economy.SpendGold(_player.PlayerIndex, Legendary.LegendaryManager.ForgeGold);
                    _status.Text = $"{w.FullName} ist neu geschmiedet! Ab der nächsten Runde kann {hero} die Waffe ausrüsten.";
                    (_building.GetParent() as Forge.LegendaryForge)?.Celebrate(w.Accent);
                    UI.DiscoveryBanner.Show("Neu geschmiedet", w.FullName, w.Accent);
                }, w.Accent);
            }
        }

        private void BuildShrine()
        {
            var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            var economy = GameWorld.Instance?.Experience;
            if (save == null || economy == null) { Info("Der Schrein schweigt."); return; }

            string hero    = _player.CharacterId;
            string essence = Progression.Essence.Name(hero);
            var    mat     = Progression.Essence.Material(hero);
            Color  color   = Progression.Essence.Color(hero);
            int    have    = economy.GetMaterial(_player.PlayerIndex, mat);
            int    yield   = VillageServices.RitualYield(_player);

            var head = new HBoxContainer();
            head.AddThemeConstantOverride("separation", 10);
            head.AddChild(ItemIcons.Rect(ItemIcons.ForMaterial(mat), 40f));
            var name = new Label
            {
                Text = $"{essence}: {save.GetEssence(hero)}\n{Progression.Essence.RitualInput}× {MaterialCatalog.Name(mat)} → 1 {essence}   ·   du hast {have}× {MaterialCatalog.Name(mat)}",
                VerticalAlignment = VerticalAlignment.Center,
            };
            name.AddThemeFontSizeOverride("font_size", 16);
            name.AddThemeColorOverride("font_color", color);
            head.AddChild(name);
            _entries.AddChild(head);

            Info($"Kernpunkte im Erinnerungsbaum kosten {Progression.Essence.NotableCost} {essence}, Schlusssteine {Progression.Essence.KeystoneCost}. " +
                 $"{MaterialCatalog.Name(mat)} stellt der Schmied her ({MaterialCatalog.RefineInput}× {MaterialCatalog.Name(MaterialCatalog.BaseOf(mat))} + {MaterialCatalog.RefineGold} Gold). " +
                 "Essenz bleibt auch, wenn die Runde scheitert.");

            string text = yield > 0
                ? $"Ritual durchführen  ·  {yield * Progression.Essence.RitualInput}× {MaterialCatalog.Name(mat)} → {yield} {essence}"
                : $"Ritual durchführen  ·  braucht {Progression.Essence.RitualInput}× {MaterialCatalog.Name(mat)}";
            Entry("ritual", text, ItemIcons.ForMaterial(mat), yield > 0, () =>
            {
                int got = VillageServices.PerformRitual(_player);
                if (got <= 0) { _status.Text = "Nicht genug Material."; return; }
                _building.Celebrate(color);
                UI.DiscoveryBanner.Show("Ritual vollendet", $"+{got} {essence}", color);
                Callable.From(Close).CallDeferred(); // Fenster zu, damit man das Ritual sieht
            }, color);
        }

        /// <summary>Gerücht am Tresen: Sage und grobe Lage eines noch unentdeckten Legendären Gegners.</summary>
        private void InnRumor()
        {
            var lm = Legendary.LegendaryManager.Instance;
            if (lm == null || _building?.Village == null) return;
            if (lm.Rumor(_building.Village.GlobalPosition) is not { } r)
            {
                Info("Der Wirt kennt heute keine neuen Geschichten.");
                return;
            }
            var l = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            l.AddThemeFontSizeOverride("normal_font_size", 13);
            l.AddThemeFontSizeOverride("italics_font_size", 13);
            string c = r.Foe.Tint.Clamp(new Color(0, 0, 0, 0), new Color(1, 1, 1, 1)).Lerp(Colors.White, 0.35f).ToHtml(false);
            l.Text = $"[color=#{c}]Gerücht am Tresen: {r.Foe.FullName}[/color]\n[i]„{r.Foe.Lore}“[/i]\nMan sagt, der Hort liegt {r.Where}.";
            _entries.AddChild(l);
        }

        private void BuildInn()
        {
            var vm = VillageManager.Instance;
            if (vm == null) return;
            if (vm.Active is VillageManager.HuntContract c)
            {
                Info($"Laufender Auftrag: {c.FullName}\nZuletzt gesehen {c.Hint}.\nBelohnung: {c.Reward}");
                Entry("abandon", "Auftrag aufgeben", null, true, () => { vm.Abandon(); _status.Text = "Auftrag aufgegeben."; });
                return;
            }
            InnRumor();
            if (vm.Offers.Count == 0) vm.RefreshOffers();
            for (int i = 0; i < vm.Offers.Count; i++)
            {
                int index = i;
                var o = vm.Offers[i];
                Entry($"h{i}", $"{o.FullName}\n   Belohnung: {o.Reward}", null, true, () =>
                {
                    string hint = vm.Accept(index, _building.Village);
                    _status.Text = hint == null ? "Nicht möglich." : $"Angenommen. Zuletzt gesehen {hint}.";
                }, o.Tint.Lerp(Colors.White, 0.3f));
            }
        }
    }
}
