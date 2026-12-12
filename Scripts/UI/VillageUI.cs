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
            _host = new SeatHost { Name = "Seats", Theme = MenuStyle.Theme };
            _host.Blocked = () => PauseController.IsPausedFor(PauseController.Menu);
            _host.AllClosed += () =>
            {
                _backdrop.Visible = false;
                _closedFrame = Engine.GetProcessFrames();
                PauseController.Release(this, PauseController.Shop);
            };
            AddChild(_host);
        }

        public void Open(VillageBuilding building, int playerIndex)
        {
            if (_host.Count > 0 || building == null || !IsInstanceValid(building)) return;
            if (Engine.GetProcessFrames() <= _closedFrame + 1) return; // gleiche Taste wie „Schließen"

            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && IsInstanceValid(p))
                {
                    var panel = new VillagePanel(this, building, p, _host.IsCoop);
                    _host.Open(p.PlayerIndex, panel, DesignSize, panel.OnCancel);
                }
            if (_host.Count == 0) return;
            _backdrop.Visible = true;
            PauseController.Request(this, PauseController.Shop);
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
    public partial class VillagePanel : PanelContainer
    {
        private Label          _title;
        private Label          _subtitle;
        private Label          _wallet;
        private HBoxContainer  _materials;
        private VBoxContainer  _entries;
        private Label          _status;

        private readonly VillageUI       _ui;
        private readonly VillageBuilding _building;
        private readonly Player          _player;
        private readonly bool            _coop;
        private string          _focusKey;
        private ItemInstance    _enchantItem;   // Verzauberer: aufgerufener Gegenstand
        private int             _smithTab;      // Schmied: 0 Aufwerten, 1 Veredeln, 2 Set schmieden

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

            var scroll = new ScrollContainer
            {
                SizeFlagsVertical    = SizeFlags.ExpandFill,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            };
            box.AddChild(scroll);
            _entries = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _entries.AddThemeConstantOverride("separation", 6);
            scroll.AddChild(_entries);

            _status = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            box.AddChild(_status);

            var close = new Button { Text = "Schließen", CustomMinimumSize = new Vector2(220, 0), SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
            close.Pressed += Close;
            box.AddChild(close);

            string village = _building.Village?.VillageName;
            _title.Text = VillageBuilding.Title(_building.BuildingKind) + (string.IsNullOrEmpty(village) ? "" : $" – {village}") +
                          (_coop ? $"  ·  P{_player.PlayerIndex + 1}" : "");
            if (_coop) _title.AddThemeColorOverride("font_color", _player.PlayerColor);
            _subtitle.Text = Subtitle(_building.BuildingKind);
            Refresh();
        }

        /// <summary>B / Rücktaste: Verzauberer erst zurück zur Gegenstandsauswahl, sonst schließen.</summary>
        public void OnCancel()
        {
            if (_enchantItem != null) { _enchantItem = null; _focusKey = null; _status.Text = ""; Refresh(); }
            else if (_building.BuildingKind == VillageBuilding.Kind.Schmied && _smithTab != 0) { _smithTab = 0; _focusKey = "tab0"; _status.Text = ""; Refresh(); }
            else Close();
        }

        private void Close() => _ui?.CloseSeat(_player.PlayerIndex);

        private static string Subtitle(VillageBuilding.Kind k) => k switch
        {
            VillageBuilding.Kind.Schmied          => "Wertet Gegenstände auf (+1 bis +5), veredelt Materialien und schmiedet Set-Teile.",
            VillageBuilding.Kind.Materialhaendler => "Kauft und verkauft Materialien. Das Material des Dorfes ist günstiger.",
            VillageBuilding.Kind.Gluecksspiel     => "Unbekannte Ware – was drin ist, zeigt sich erst nach dem Kauf.",
            VillageBuilding.Kind.Verzauberer      => "Ruf einen Gegenstand auf und wähle, welche Eigenschaft neu gewürfelt wird – oder füge eine Verzauberung hinzu.",
            _                                     => "Jagdaufträge gegen besondere Gegner. Nur einer zur Zeit.",
        };

        // ─── Inhalt ───────────────────────────────────────────────────────

        public void Refresh()
        {
            if (_building == null || !IsInstanceValid(_building) || _player == null || !IsInstanceValid(_player)) { Close(); return; }
            foreach (Node c in _entries.GetChildren()) { _entries.RemoveChild(c); c.QueueFree(); }
            foreach (Node c in _materials.GetChildren()) { _materials.RemoveChild(c); c.QueueFree(); }

            var economy = GameWorld.Instance?.Experience;
            _wallet.Text = $"Gold: {economy?.GetGold(_player.PlayerIndex) ?? 0}";
            bool smith = _building.BuildingKind == VillageBuilding.Kind.Schmied;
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
                default:                                    BuildInn();      break;
            }

            // Markierung halten: gleiches Element wie vorher (sonst wählt der SeatHost den nächstgelegenen Button)
            Button focus = _focusKey != null ? FindByKey(_entries, _focusKey) : null;
            if (focus != null) _ui?.Host.Select(_player.PlayerIndex, focus);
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
                if (_building.BuildingKind == VillageBuilding.Kind.Wirt) _ui?.RefreshAll(); // Auftrag gilt für alle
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

        // Schmied in drei Reitern: Aufwerten, Veredeln (Grund → Stufe 2), Set-Teile schmieden
        private static readonly string[] SmithTabs = { "Aufwerten", "Veredeln", "Set schmieden" };

        private void BuildSmith()
        {
            var tabs = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            tabs.AddThemeConstantOverride("separation", 8);
            _entries.AddChild(tabs);
            for (int t = 0; t < SmithTabs.Length; t++)
            {
                int tab = t;
                var b = new Button { Text = SmithTabs[t], ToggleMode = true, ButtonPressed = t == _smithTab, CustomMinimumSize = new Vector2(170, 0) };
                b.AddThemeFontSizeOverride("font_size", 14);
                b.SetMeta("key", $"tab{t}");
                if (t == _smithTab) b.AddThemeColorOverride("font_color", MenuStyle.Accent);
                b.Pressed += () => { _smithTab = tab; _focusKey = $"tab{tab}"; _status.Text = ""; Refresh(); };
                tabs.AddChild(b);
            }

            switch (_smithTab)
            {
                case 1:  BuildSmithRefine(); break;
                case 2:  BuildSmithSets();   break;
                default: BuildSmithUpgrade(); break;
            }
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
                string where = sm.IsWorn(it) ? "getragen" : "Rucksack";
                if (it.IsMaxUpgrade)
                {
                    Entry($"s{i++}", $"{it.Name} ({where}) – höchste Stufe erreicht", ItemIcons.ForItem(it.Def), false, () => { }, it.RarityColor);
                    continue;
                }
                var (gold, mats) = it.Def.UpgradeCost(it.Upgrade);
                bool ok = Villages.VillageServices.CanUpgrade(_player, it, out string reason);
                string next = it.DescribeBaseAt(it.Upgrade + 1);
                Entry($"s{i++}",
                    $"{it.Name} → +{it.Upgrade + 1} ({where})  ·  {gold} Gold, {mats}× {MaterialCatalog.Name(it.Def.Material)}\n   danach: {next}{(ok ? "" : $"  –  {reason}")}",
                    ItemIcons.ForItem(it.Def), ok,
                    () => _status.Text = VillageServices.Upgrade(_player, it) ? $"{it.Name} geschmiedet!" : "Nicht möglich.",
                    it.RarityColor);
            }
            if (i == 0) Info("Du hast noch keine Gegenstände.");
        }

        private void BuildTrader()
        {
            var economy = GameWorld.Instance?.Experience;
            var v = _building.Village;
            foreach (MaterialType m in MaterialCatalog.Base)
            {
                var mat = m;
                int price = VillageServices.BuyPrice(m, v);
                int gold = economy?.GetGold(_player.PlayerIndex) ?? 0;
                Entry($"b{m}", $"{MaterialCatalog.Name(m)} kaufen  ·  {price} Gold{(m == VillageServices.CultureMaterial(v) ? "  (Dorfware)" : "")}",
                    ItemIcons.ForMaterial(m), gold >= price,
                    () => _status.Text = VillageServices.BuyMaterial(_player, mat, v) ? $"1× {MaterialCatalog.Name(mat)} gekauft." : "Zu wenig Gold.");
            }
            foreach (MaterialType m in MaterialCatalog.Base)
            {
                var mat = m;
                int have = economy?.GetMaterial(_player.PlayerIndex, m) ?? 0;
                Entry($"v{m}", $"{MaterialCatalog.Name(m)} verkaufen  ·  +{VillageServices.SellPrice} Gold  (du hast {have})",
                    ItemIcons.ForMaterial(m), have > 0,
                    () => _status.Text = VillageServices.SellMaterial(_player, mat) ? $"1× {MaterialCatalog.Name(mat)} verkauft." : "Nichts zu verkaufen.");
            }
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
                        : $"Gewonnen: {item.Name} ({ItemCatalog.RarityName(item.Def.Rarity)}) – {item.DescribeBonuses()}"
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

            int i = 0;
            foreach (var item in sm.AllItems())
            {
                var it = item;
                string where = sm.IsWorn(it) ? "getragen" : "Rucksack";
                Entry($"e{i++}", $"{it.Name} ({where})\n   {it.DescribeBonuses()}", ItemIcons.ForItem(it.Def), true, () =>
                {
                    _enchantItem = it;
                    _focusKey    = null;
                    _status.Text = "";
                }, it.RarityColor);
            }
            if (i == 0) Info("Du hast noch keine Gegenstände.");
        }

        private void BuildEnchantDetail(ItemInstance it)
        {
            var sm = _player.SetManager;
            int gold = GameWorld.Instance?.Experience?.GetGold(_player.PlayerIndex) ?? 0;
            string where = sm.IsWorn(it) ? "getragen" : "Rucksack";

            var head = new HBoxContainer();
            head.AddThemeConstantOverride("separation", 10);
            head.AddChild(ItemIcons.Rect(ItemIcons.ForItem(it.Def), 48f));
            var name = new Label { Text = $"{it.Name}\n{ItemCatalog.RarityName(it.Def.Rarity)} · {where}", VerticalAlignment = VerticalAlignment.Center };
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
                    $"{Characters.AttributeExtensions.ToGerman(b.Attribute)} +{shown}  →  neu würfeln  ·  {price} Gold\n   {range} {lo}–{hi} (Ausdauer {elo}–{ehi}), keine Eigenschaft doppelt",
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

            Entry("back", "← Anderen Gegenstand wählen", null, true, () =>
            {
                _enchantItem = null;
                _focusKey    = null;
                _status.Text = "";
            });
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
