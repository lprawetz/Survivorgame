using Godot;
using System;
using System.Collections.Generic;
using SurvivorGame.Combat;
using SurvivorGame.Equipment;
using SurvivorGame.Characters;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Inventar (InventoryUI: Steuerkreuz oben / I), Diablo-Stil, in drei Spalten (passt in 1152 × 648):
    ///   - Links die Figur mit 8 Plätzen; belegten Platz wählen = ablegen. Darunter nur das aktive Set.
    ///   - Mitte als Reiter (LB/RB): Rucksack (wählen = anlegen) und Sets als kompakte Zeilen (wählen = ganzes Set anlegen).
    ///   - Rechts Attribute (mit ▲▼-Vorschau), Materialien und eine Detailkarte zum gewählten Element.
    /// Im Koop gibt es oben eine Spielerauswahl. Komplett im Code aufgebaut, mit Gamepad/Tastatur bedienbar.
    /// </summary>
    public partial class InventoryPanel : PanelContainer, ISeatContent
    {
        public event Action Closed;

        private const float SlotSize  = 60f;
        private const float BagSize   = 54f;
        private const float RightWidth = 340f;

        private HBoxContainer  _playerTabs;
        private GridContainer  _doll;
        private GridContainer  _bagGrid;
        private VBoxContainer  _setList;
        private Label          _activeLabel;
        private HFlowContainer _materialsRow;
        private Label          _infoName;
        private Label          _infoType;
        private RichTextLabel  _infoStats;
        private Label          _infoFlavor;
        private Label          _infoAction;
        private VBoxContainer  _infoWorn;   // Vergleich: was in diesem Platz gerade angelegt ist
        private Label          _title, _gold;
        private Button         _backButton;
        private Player         _player;

        // Fokus über Neuaufbau hinweg wiederherstellen (Schlüssel → Control)
        private readonly Dictionary<string, Control> _focusables = new();

        // Anordnung der Plätze auf der Figur (3 Spalten × 4 Zeilen, null = leer / Figur)
        private static readonly EquipSlot?[] DollLayout =
        {
            null,            EquipSlot.Head,  EquipSlot.Amulet,
            EquipSlot.Hands, EquipSlot.Chest, null,
            EquipSlot.Ring1, EquipSlot.Belt,  EquipSlot.Ring2,
            null,            EquipSlot.Feet,  null,
        };

        public override void _Ready()
        {
            // Passt in das kleinste Spielbild (1152 × 648)
            GrowHorizontal = GrowDirection.Both; GrowVertical = GrowDirection.Both;
            Theme   = MenuStyle.Theme;
            AddThemeStyleboxOverride("panel", MenuStyle.WindowBox());

            var root = new VBoxContainer();
            root.AddThemeConstantOverride("separation", 10);
            AddChild(root);

            // Kopf: im Solo der Titel, im Koop die Spieler-Tabs (sie nennen den Charakter schon)
            _title = new Label { Text = "Inventar", HorizontalAlignment = HorizontalAlignment.Center };
            MenuStyle.StyleTitle(_title, 26);
            _gold = MenuStyle.GoldLabel();
            root.AddChild(MenuStyle.TitleWithGold(_title, _gold));
            _playerTabs = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            _playerTabs.AddThemeConstantOverride("separation", 10);
            root.AddChild(_playerTabs);

            var columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
            columns.AddThemeConstantOverride("separation", 20);
            root.AddChild(columns);

            // Links: Figur mit Plätzen
            var left = new VBoxContainer { CustomMinimumSize = new Vector2(3 * SlotSize + 12, 0) };
            left.AddThemeConstantOverride("separation", 6);
            columns.AddChild(left);
            left.AddChild(MenuStyle.Header("Ausrüstung"));
            _doll = new GridContainer { Columns = 3, SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
            _doll.AddThemeConstantOverride("h_separation", 6);
            _doll.AddThemeConstantOverride("v_separation", 6);
            left.AddChild(_doll);
            _activeLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center, ClipText = true, CustomMinimumSize = new Vector2(3 * SlotSize, 0) };
            _activeLabel.AddThemeFontSizeOverride("font_size", 13);
            left.AddChild(_activeLabel);

            // Mitte: Rucksack + Sets
            var mid = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            mid.AddThemeConstantOverride("separation", 6);
            columns.AddChild(mid);
            // Rucksack und Sets als Reiter (LB/RB): jede Liste bekommt die volle Höhe
            _bagScroll = new ScrollContainer
            {
                SizeFlagsVertical    = SizeFlags.ExpandFill,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                FollowFocus          = true,
            };
            _bagGrid = new GridContainer { Columns = 7 };
            _bagGrid.AddThemeConstantOverride("h_separation", 6);
            _bagGrid.AddThemeConstantOverride("v_separation", 6);
            _bagScroll.AddChild(_bagGrid);

            var setScroll = new ScrollContainer
            {
                SizeFlagsVertical    = SizeFlags.ExpandFill,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                FollowFocus          = true,
            };
            _setScroll = setScroll;
            _midTabs = new MenuTabs(MidTabs, _midTab, ShowMidTab, _player?.PlayerIndex ?? 0, 130f);
            mid.AddChild(_midTabs);
            mid.AddChild(_bagScroll);
            mid.AddChild(setScroll);
            _setList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _setList.AddThemeConstantOverride("separation", 4);
            setScroll.AddChild(_setList);

            // Rechts: Attribute, Materialien und darunter die Details zum gewählten Element
            var right = new VBoxContainer { CustomMinimumSize = new Vector2(RightWidth, 0) };
            right.AddThemeConstantOverride("separation", 6);
            columns.AddChild(right);
            right.AddChild(MenuStyle.Header("Attribute"));
            var attrGrid = new GridContainer { Columns = 2 };
            attrGrid.AddThemeConstantOverride("h_separation", 6);
            attrGrid.AddThemeConstantOverride("v_separation", 4);
            right.AddChild(attrGrid);
            foreach (StatAttribute a in Enum.GetValues(typeof(StatAttribute)))
                attrGrid.AddChild(BuildAttributeRow(a));
            _materialsRow = new HFlowContainer();
            _materialsRow.AddThemeConstantOverride("h_separation", 10);
            _materialsRow.AddThemeConstantOverride("v_separation", 4);
            right.AddChild(_materialsRow);

            var card = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
            card.AddThemeStyleboxOverride("panel", InfoCardBox());
            right.AddChild(card);
            var info = new VBoxContainer();
            info.AddThemeConstantOverride("separation", 3);
            card.AddChild(info);
            _infoName = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
            _infoName.AddThemeFontSizeOverride("font_size", 16);
            info.AddChild(_infoName);
            _infoType = new Label();
            _infoType.AddThemeFontSizeOverride("font_size", 12);
            _infoType.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.55f));
            info.AddChild(_infoType);
            _infoStats = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            _infoStats.AddThemeFontSizeOverride("normal_font_size", 13);
            _infoStats.AddThemeColorOverride("default_color", MenuStyle.TextNormal);
            info.AddChild(_infoStats);
            _infoFlavor = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
            _infoFlavor.AddThemeFontSizeOverride("font_size", 12);
            _infoFlavor.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.6f));
            info.AddChild(_infoFlavor);
            _infoWorn = new VBoxContainer { Visible = false };
            _infoWorn.AddThemeConstantOverride("separation", 4);
            info.AddChild(_infoWorn);
            info.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
            _infoAction = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
            _infoAction.AddThemeFontSizeOverride("font_size", 12);
            _infoAction.AddThemeColorOverride("font_color", MenuStyle.Accent);
            info.AddChild(_infoAction);

            // Schließen / Zurück liegt fest auf B (Esc, Rücktaste) – nicht per Stick anwählbar
            int pi = _player?.PlayerIndex ?? 0;
            _backButton = MenuKeys.KeyButton(ReturnTo != null ? $"Zurück: {ReturnLabel ?? "Laden"}" : "Schließen",
                                             PlayerInputManager.Instance?.CancelLabel(pi) ?? "B", Close, 180);
            _backButton.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
            ShowMidTab(_midTab);
            if (_player != null) Rebuild(null);
            root.AddChild(_backButton);
        }

        /// <summary>Dezente Karte für die Details (dunkler als das Fenster, feine Kante).</summary>
        internal static StyleBoxFlat InfoCardBox()
        {
            var s = new StyleBoxFlat
            {
                BgColor     = new Color(0f, 0.03f, 0.05f, 0.55f),
                BorderColor = new Color(MenuStyle.AccentDim, 0.7f),
                ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 8, ContentMarginBottom = 8,
            };
            s.SetBorderWidthAll(1);
            s.SetCornerRadiusAll(4);
            return s;
        }

        // ─── Öffnen / Schließen ───────────────────────────────────────────

        /// <summary>Gesamtgröße, für die das Inventar gebaut ist (der SeatHost verkleinert es bei Bedarf).</summary>
        public static readonly Vector2 DesignSize = new(1080, 600);

        /// <summary>Bereich-Verwaltung (ein Inventar pro Spieler gleichzeitig, wie beim Level-Up).</summary>
        public SeatHost Host { get; set; }

        /// <summary>Zeigt das Inventar dieses Spielers.</summary>
        public void Open(Player player)
        {
            _player = player;
            if (IsInsideTree()) Rebuild(null);
        }

        /// <summary>Gewechselt aus Laden/Dorf: dorthin zurück (Tab / B / „Zurück“). Sonst null.</summary>
        public Action ReturnTo { get; set; }
        /// <summary>Name des Menüs, in das ReturnTo zurückführt (für den Button).</summary>
        public string ReturnLabel { get; set; }

        /// <summary>LB / RB (Q / E): Reiter der mittleren Spalte (Rucksack ⇄ Sets).</summary>
        public void OnShoulder(int direction) => _midTabs?.Step(direction);

        private static readonly string[] MidTabs = { "Rucksack", "Sets" };
        private MenuTabs        _midTabs;
        private ScrollContainer _bagScroll, _setScroll;
        private int             _midTab;

        private void ShowMidTab(int tab)
        {
            _midTab = tab;
            if (_bagScroll != null) _bagScroll.Visible = tab == 0;
            if (_setScroll != null) _setScroll.Visible = tab == 1;
            // Markierung in die sichtbare Liste setzen (sonst bliebe sie auf etwas Verstecktem)
            if (_player == null || Host == null || !IsInsideTree()) return;
            Node list = tab == 0 ? _bagGrid : _setList;
            foreach (Node c in list.GetChildren())
                if (c is BaseButton b && b.Visible && !b.Disabled) { Host.Select(_player.PlayerIndex, b); return; }
        }

        /// <summary>Y / Tab: zurück in das Menü, aus dem man gewechselt hat.</summary>
        public void OnToggle() { if (ReturnTo != null) Close(); }

        public void Close()
        {
            // Erst das alte Menü wieder öffnen, dann dieses schließen: so verlässt der Spieler
            // zwischendurch kein Menü (die Zeit läuft nicht kurz an, „gerade verlassen“ sperrt nichts)
            var back = ReturnTo;
            ReturnTo = null;
            back?.Invoke();
            if (_player != null) Host?.Close(_player.PlayerIndex);
            Closed?.Invoke();
        }

        private List<Player> Players()
        {
            var list = new List<Player>();
            foreach (Node n in GetTree().GetNodesInGroup("player"))
                if (n is Player p && IsInstanceValid(p)) list.Add(p);
            list.Sort((a, b) => a.PlayerIndex.CompareTo(b.PlayerIndex));
            return list;
        }

        // ─── Aufbau ───────────────────────────────────────────────────────

        private void Rebuild(string focusKey)
        {
            Clear(_doll); Clear(_bagGrid); Clear(_setList); Clear(_materialsRow);
            _focusables.Clear();
            var sm = _player?.SetManager;
            if (sm == null) return;

            // Jeder Spieler hat sein eigenes Inventar (im Koop mit Rahmen und Titel in Spielerfarbe)
            bool coop = Players().Count > 1;
            _title.Text = coop ? $"Inventar – P{_player.PlayerIndex + 1} {_player.DisplayName}" : $"Inventar – {_player.DisplayName}";
            _title.AddThemeColorOverride("font_color", coop ? _player.PlayerColor.Lerp(Colors.White, 0.25f) : MenuStyle.TitleColor);
            _playerTabs.Visible = false;
            _gold.Text = MenuStyle.GoldText(_player.PlayerIndex);
            AddThemeStyleboxOverride("panel", MenuStyle.WindowBox(coop ? _player.PlayerColor : (Color?)null));

            BuildDoll(sm);
            BuildBag(sm);
            BuildSets(sm);
            BuildStats(sm);
            ShowInfo(null, "");

            // Markierung: gleiches Element wie vorher, sonst sinnvoller Ersatz
            Control focus = null;
            if (focusKey != null) _focusables.TryGetValue(focusKey, out focus);
            if (focus == null && focusKey != null && focusKey.StartsWith("bag:"))
                _focusables.TryGetValue("bag:0", out focus); // Rucksack-Platz ist weg → erster Platz
            if (focus == null)
                foreach (var c in _focusables.Values) { focus = c; break; }
            if (focus == null) return; // nichts wählbar (Schließen liegt auf einer Taste)
            int owner = _player.PlayerIndex;
            Callable.From(() => { if (IsInstanceValid(focus) && focus.IsInsideTree()) Host?.Select(owner, focus); }).CallDeferred();
        }

        private void BuildDoll(SetManager sm)
        {
            foreach (var cell in DollLayout)
            {
                if (cell is not EquipSlot slot)
                {
                    _doll.AddChild(new Control { CustomMinimumSize = new Vector2(SlotSize, SlotSize) });
                    continue;
                }
                sm.Worn.TryGetValue(slot, out var item);
                var btn = ItemButton(item, SlotSize, item == null ? EquipSlots.Name(slot) : null);
                if (item != null)
                {
                    btn.Pressed += () => { sm.UnequipToBag(slot); Rebuild($"slot:{slot}"); };
                    MenuStyle.MarkWorn(btn); // angelegt: farblich hinterlegt
                    Hook(btn, $"slot:{slot}", item, "Wählen: ablegen");
                }
                else
                {
                    Hook(btn, $"slot:{slot}", null, $"{EquipSlots.Name(slot)}: leer");
                }
                _doll.AddChild(btn);
            }

            // Figur des Charakters in die freie Mitte rechts neben der Brust
            if (_player.SpriteTexture != null && _doll.GetChildCount() > 5)
            {
                var figure = ItemIcons.Rect(_player.SpriteTexture, SlotSize);
                var holder = _doll.GetChild(5) as Control;
                holder?.AddChild(figure);
            }

            // Nur das aktive Set nennen; Erklärungen stehen in den Details der Set-Zeilen
            _activeLabel.Text = sm.HasActiveSet ? $"★ {sm.ActiveSet.DisplayName}" : "";
            if (sm.HasActiveSet) _activeLabel.AddThemeColorOverride("font_color", sm.ActiveSet.Color);
        }

        private void BuildBag(SetManager sm)
        {
            if (sm.Bag.Count == 0)
            {
                var empty = new Label { Text = "Leer", TooltipText = "Gegenstände gibt es bei Händlern, im Dorf und von Champions." };
                empty.AddThemeFontSizeOverride("font_size", 12);
                empty.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.5f));
                _bagGrid.AddChild(empty);
                return;
            }
            for (int i = 0; i < sm.Bag.Count; i++)
            {
                int index = i;
                var item  = sm.Bag[i];
                var btn   = ItemButton(item, BagSize, null);
                var slots = EquipSlots.For(item.Def.Slot);
                string swap = "";
                foreach (var s in slots)
                    if (!sm.Worn.ContainsKey(s)) { swap = ""; break; }
                    else swap = $" · ersetzt {sm.Worn[s].Name}";
                btn.Pressed += () => { sm.EquipFromBag(index); Rebuild($"bag:{index}"); };
                Hook(btn, $"bag:{i}", item, $"Wählen: anlegen{swap}");
                _bagGrid.AddChild(btn);
            }
        }

        private void BuildSets(SetManager sm)
        {
            var sets = new List<EquipmentSetData>();
            foreach (var data in EquipmentSetDatabase.All.Values)
                if (sm.OwnedCountOf(data.Id) > 0) sets.Add(data);
            sets.Sort((a, b) => sm.OwnedCountOf(b.Id).CompareTo(sm.OwnedCountOf(a.Id)));

            if (sets.Count == 0)
            {
                var none = new Label { Text = "Noch keine Set-Teile." };
                none.AddThemeFontSizeOverride("font_size", 12);
                none.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.5f));
                _setList.AddChild(none);
                return;
            }

            // Eine Zeile je Set: 4 Teile als Icons, Name, Fortschritt. Wählen legt das ganze Set an.
            foreach (var data in sets)
            {
                string id = data.Id;
                var d = data;
                bool canEquip = sm.CanEquipFullSet(id);
                var btn = new Button { CustomMinimumSize = new Vector2(0, 32), SizeFlagsHorizontal = SizeFlags.ExpandFill };
                var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
                row.SetAnchorsPreset(LayoutPreset.FullRect);
                row.OffsetLeft = 6; row.OffsetRight = -8;
                row.AddThemeConstantOverride("separation", 4);
                btn.AddChild(row);

                for (int i = 0; i < EquipmentSetData.SlotCount; i++)
                {
                    var slot = (EquipmentSlot)i;
                    float alpha = sm.IsWearing(id, slot) ? 1f : sm.Owns(id, slot) ? 0.6f : 0.15f;
                    var icon = ItemIcons.Rect(ItemIcons.ForPiece(id, slot), 24f, alpha);
                    icon.MouseFilter = MouseFilterEnum.Ignore;
                    row.AddChild(icon);
                }
                var name = new Label { Text = data.DisplayName, SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true, VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
                name.AddThemeFontSizeOverride("font_size", 13);
                name.AddThemeColorOverride("font_color", data.Color);
                row.AddChild(name);
                var count = new Label { Text = $"{sm.WornCountOf(id)}/4", VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
                count.AddThemeFontSizeOverride("font_size", 13);
                count.AddThemeColorOverride("font_color", sm.WornCountOf(id) == 4 ? data.Color : canEquip ? MenuStyle.Accent : new Color(MenuStyle.TextNormal, 0.55f));
                row.AddChild(count);

                if (canEquip) btn.Pressed += () => { sm.EquipFullSet(id); Rebuild($"set:{id}"); };
                btn.FocusEntered += () => ShowSetInfo(d, sm);
                _focusables[$"set:{id}"] = btn;
                _setList.AddChild(btn);
            }
        }

        private void BuildStats(SetManager sm)
        {
            RefreshAttributes(null);

            var economy = GameWorld.Instance?.Experience;
            if (economy == null) return;
            foreach (MaterialType m in Enum.GetValues(typeof(MaterialType)))
            {
                int n   = economy.GetMaterial(_player.PlayerIndex, m);
                var box = new HBoxContainer { TooltipText = MaterialCatalog.Name(m) };
                box.AddThemeConstantOverride("separation", 2);
                box.AddChild(ItemIcons.Rect(ItemIcons.ForMaterial(m), 24f, n > 0 ? 1f : 0.35f));
                var count = new Label { Text = n.ToString() };
                count.AddThemeFontSizeOverride("font_size", 13);
                box.AddChild(count);
                _materialsRow.AddChild(box);
            }
        }

        // ─── Details ──────────────────────────────────────────────────────

        private void ShowInfo(ItemInstance item, string action)
        {
            _infoAction.Text = action;
            RefreshAttributes(item); // Vorschau: was ändert sich beim Anlegen/Ablegen?
            ShowWornCompare(item);
            if (item == null)
            {
                _infoName.Text = "";
                _infoType.Text = "";
                _infoStats.Text = "";
                _infoFlavor.Text = "Gegenstand, Set oder Attribut wählen, um Details zu sehen.";
                return;
            }
            var def = item.Def;
            _infoName.Text = item.Name;
            _infoName.AddThemeColorOverride("font_color", item.RarityColor);
            _infoType.Text  = ItemInfo.TypeLine(item);
            _infoStats.Text = ItemInfo.BonusesBBCode(item);

            _infoFlavor.Text = def.SetId != null && EquipmentSetDatabase.All.TryGetValue(def.SetId, out var set)
                ? $"Set (4 Teile): {set.AbilityDesc}"
                : def.Flavor ?? "";
        }

        /// <summary>
        /// Vergleich wie beim Händler: Für einen Gegenstand aus dem Rucksack werden die Teile gezeigt,
        /// die in seinem Platz gerade angelegt sind (farblich hinterlegt).
        /// </summary>
        private void ShowWornCompare(ItemInstance item)
        {
            ClearWorn();
            var sm = _player?.SetManager;
            if (item == null || sm == null) return;
            foreach (var w in sm.Worn.Values) if (w == item) return; // ist selbst angelegt
            var worn = ItemInfo.WornFor(sm, item.Def);
            var head = new Label { Text = worn.Count == 0 ? "Platz frei – wird direkt angelegt." : "Angelegt:" };
            head.AddThemeFontSizeOverride("font_size", 12);
            head.AddThemeColorOverride("font_color", worn.Count == 0 ? ItemInfo.Better : new Color(MenuStyle.TextNormal, 0.6f));
            _infoWorn.AddChild(head);
            foreach (var w in worn) _infoWorn.AddChild(MerchantPanel.WornCard(w));
            _infoWorn.Visible = true;
        }

        private void ClearWorn()
        {
            if (_infoWorn == null) return;
            Clear(_infoWorn);
            _infoWorn.Visible = false;
        }

        // ─── Attributübersicht ────────────────────────────────────────────

        private readonly Dictionary<StatAttribute, (Label Value, Label Items, Label Delta)> _attrRows = new();

        /// <summary>Eine Zeile „Stärke 24 (+5)“; Fokus/Maus zeigen die Details unten links.</summary>
        private Control BuildAttributeRow(StatAttribute a)
        {
            var btn = new Button { CustomMinimumSize = new Vector2((RightWidth - 6f) / 2f, 26), FocusMode = FocusModeEnum.All, TooltipText = "Gesamt (davon Gegenstände)" };
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.SetAnchorsPreset(LayoutPreset.FullRect);
            row.OffsetLeft = 8; row.OffsetRight = -6;
            row.AddThemeConstantOverride("separation", 4);
            btn.AddChild(row);

            var name = new Label { Text = a.ToGerman(), SizeFlagsHorizontal = SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
            name.AddThemeFontSizeOverride("font_size", 13);
            name.AddThemeColorOverride("font_color", AttributeColor(a));
            row.AddChild(name);
            var value = new Label { VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
            value.AddThemeFontSizeOverride("font_size", 13);
            row.AddChild(value);
            var items = new Label { VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
            items.AddThemeFontSizeOverride("font_size", 11);
            items.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.5f));
            row.AddChild(items);
            var delta = new Label { VerticalAlignment = VerticalAlignment.Center, CustomMinimumSize = new Vector2(26, 0), HorizontalAlignment = HorizontalAlignment.Right, MouseFilter = MouseFilterEnum.Ignore };
            delta.AddThemeFontSizeOverride("font_size", 13);
            row.AddChild(delta);

            _attrRows[a] = (value, items, delta);
            btn.FocusEntered += () => ShowAttributeInfo(a);
            return btn;
        }

        private static Color AttributeColor(StatAttribute a) => ItemInfo.AttributeColor(a);

        /// <summary>Werte aktualisieren; mit <paramref name="preview"/> zusätzlich die Änderung beim Wechsel.</summary>
        private void RefreshAttributes(ItemInstance preview)
        {
            if (_player == null || !IsInstanceValid(_player) || _player.SetManager == null) return;
            var worn  = _player.SetManager.WornBonuses();
            var delta = PreviewDelta(preview);
            foreach (var (a, (value, itemsLabel, deltaLabel)) in _attrRows)
            {
                int total = _player.Stats.Get(a);
                worn.TryGetValue(a, out int items);
                value.Text = total.ToString();
                value.AddThemeColorOverride("font_color", MenuStyle.TitleColor);
                itemsLabel.Text = items != 0 ? $"({(items > 0 ? "+" : "")}{items})" : "";
                delta.TryGetValue(a, out int d);
                deltaLabel.Text = d == 0 ? "" : d > 0 ? $"▲{d}" : $"▼{-d}";
                deltaLabel.AddThemeColorOverride("font_color", d > 0 ? new Color(0.55f, 1f, 0.55f) : new Color(1f, 0.5f, 0.5f));
            }
        }

        /// <summary>Attributänderung, wenn der Gegenstand angelegt (Rucksack) bzw. abgelegt (getragen) würde.</summary>
        private Dictionary<StatAttribute, int> PreviewDelta(ItemInstance item) => ItemInfo.EquipDelta(_player?.SetManager, item);

        /// <summary>Beweglichkeit: Name und Abklingzeit des eigenen Ausweich-Moves.</summary>
        private string DodgeText(CharacterStats s)
        {
            var move = SurvivorGame.Abilities.DodgeMove.StyleOf(_player?.CharacterId);
            return $"{move.Name} alle {move.BaseCooldown / s.DodgeCooldownDivisor:0.#} s  (je Punkt {CharacterStats.DodgeHastePerPoint * 100f:0} % schneller, höchstens {CharacterStats.MaxDodgeDivisor:0.#}-mal so schnell)";
        }

        /// <summary>Details eines Attributs im Infofeld: Herkunft der Punkte und was sie gerade bewirken.</summary>
        private void ShowAttributeInfo(StatAttribute a)
        {
            if (_player == null || !IsInstanceValid(_player)) return;
            RefreshAttributes(null);
            var s = _player.Stats;
            int total = s.Get(a);
            _player.SetManager.WornBonuses().TryGetValue(a, out int items);

            _infoName.Text = $"{a.ToGerman()}  {total}";
            _infoType.Text = $"{total - items} Grundwert, Level-ups, Skilltree  ·  {items} Gegenstände";
            _infoName.AddThemeColorOverride("font_color", AttributeColor(a));
            ClearWorn();
            var physical = _player.Data?.PhysicalAttribute ?? StatAttribute.Strength;
            string effect = a switch
            {
                StatAttribute.Intelligence => $"Schaden magischer Fähigkeiten ×{s.MagicScale:0.00}  (0,6 + 0,06 je Punkt){Scaling(a)}\nFür alle: Erfahrung +{s.XpBonus * 100f:0.#} % (0,5 % je Punkt, höchstens 25 %)  ·  Sammelradius +{s.PickupBonus:0} px  ·  Set-Fähigkeit +{s.Intelligence} %",
                StatAttribute.Strength when physical == StatAttribute.Strength
                                           => $"Schaden physischer Fähigkeiten ×{s.PhysicalScale:0.00}  (0,6 + 0,06 je Punkt){Scaling(a)}\nFür alle: Leben +{s.Strength * 3} (3 je Punkt)  ·  Rückstoß +{(s.KnockbackScale - 1f) * 100f:0} % (1 % je Punkt)",
                StatAttribute.Strength     => $"Leben +{s.Strength * 3} (3 je Punkt)  ·  Rückstoß +{(s.KnockbackScale - 1f) * 100f:0} % (1 % je Punkt)",
                StatAttribute.Agility when physical == StatAttribute.Agility
                                           => $"Schaden physischer Fähigkeiten ×{s.AgilityScale:0.00}  (0,6 + 0,06 je Punkt){Scaling(a)}\nKrit-Chance {s.CritChance * 100f:0} %  (2 % je Punkt)  ·  Abklingzeiten ÷{s.AbilityHaste:0.00}  (3 % je Punkt)  ·  Ausweichchance {s.DodgeChance * 100f:0.#} %  (0,3 % je Punkt, höchstens 20 %)",
                StatAttribute.Agility      => $"Krit-Chance {s.CritChance * 100f:0} %  (2 % je Punkt)  ·  Abklingzeiten ÷{s.AbilityHaste:0.00}  (3 % je Punkt)\nAusweichchance {s.DodgeChance * 100f:0.#} %  (0,3 % je Punkt, höchstens 20 %)",
                StatAttribute.Constitution when physical == StatAttribute.Constitution
                                           => $"Schaden physischer Fähigkeiten ×{s.ConstitutionScale:0.00}  (0,6 + 0,06 je Punkt){Scaling(a)}\nLeben +{s.Constitution * 15} (15 je Punkt)  ·  Regeneration {s.HpRegen:0.0}/s  ·  Schadensreduktion {s.DamageReduction * 100f:0} %  (2 % je Punkt, höchstens 40 %)",
                StatAttribute.Constitution => $"Leben +{s.Constitution * 15} (15 je Punkt)  ·  Regeneration {s.HpRegen:0.0}/s\nSchadensreduktion {s.DamageReduction * 100f:0} %  (2 % je Punkt, höchstens 40 %)",
                StatAttribute.Willpower    => $"Fläche ×{s.AbilityArea:0.00}  ·  Dauer ×{s.AbilityDuration:0.00}\nSet-Fähigkeit: Stärke ×{s.AbilityPower:0.00}, Abklingzeit −{s.AbilityCooldownReduction * 100f:0} %",
                _                          => $"Bewegungstempo {s.MoveSpeed:0}  ({CharacterStats.BaseMoveSpeed:0} + {CharacterStats.MoveSpeedPerPoint:0} je Punkt)  ·  {DodgeText(s)}\nGeschosse +{s.ExtraProjectiles}  (+1 je {CharacterStats.PointsPerProjectile} Punkte, höchstens +{CharacterStats.MaxExtraProjectiles})" +
                                              (s.ExtraProjectiles < CharacterStats.MaxExtraProjectiles ? $"  ·  nächstes bei {(s.ExtraProjectiles + 1) * CharacterStats.PointsPerProjectile}" : ""),
            };
            _infoStats.Text = effect;
            _infoFlavor.Text = "";
            _infoAction.Text = "";
        }

        /// <summary>Welche eigenen Fähigkeiten skalieren mit Intelligenz bzw. Stärke?</summary>
        private string Scaling(StatAttribute a)
        {
            var names = new List<string>();
            if (_player.Abilities != null)
                foreach (var ab in _player.Abilities.Slots)
                    if (ab != null && ab.ScalingAttribute == a) names.Add(ab.Name);
            return names.Count > 0 ? $"\nStärkt: {string.Join(", ", names)}" : "\nStärkt aktuell keine deiner Fähigkeiten";
        }

        private void ShowSetInfo(EquipmentSetData data, SetManager sm)
        {
            RefreshAttributes(null);
            _infoName.Text = data.DisplayName;
            _infoName.AddThemeColorOverride("font_color", data.Color);
            ClearWorn();
            _infoType.Text = $"{sm.OwnedCountOf(data.Id)}/4 gesammelt  ·  {sm.WornCountOf(data.Id)}/4 angelegt";
            _infoStats.Text = data.AbilityDesc;
            var missing = new List<string>();
            for (int i = 0; i < EquipmentSetData.SlotCount; i++)
                if (!sm.Owns(data.Id, (EquipmentSlot)i)) missing.Add(ItemCatalog.SlotName((ItemSlot)i));
            _infoFlavor.Text = missing.Count > 0 ? $"Fehlt: {string.Join(", ", missing)}" : "Alle 4 Teile (Kopf, Brust, Hände, Füße) schalten die Set-Fähigkeit frei.";
            _infoAction.Text = sm.WornCountOf(data.Id) == 4 ? "Aktiv" : sm.CanEquipFullSet(data.Id) ? "Wählen: ganzes Set anlegen" : "";
        }

        // ─── Hilfen ───────────────────────────────────────────────────────

        /// <summary>Quadratischer Platz mit Icon, Rahmen in Seltenheitsfarbe, Aufwertung unten rechts.</summary>
        private static Button ItemButton(ItemInstance item, float size, string emptyText)
        {
            var btn = new Button
            {
                CustomMinimumSize = new Vector2(size, size),
                ClipText          = true,
            };
            if (item == null)
            {
                // Eigenes Label statt Button-Text: die Innenränder des Buttons schnitten „Brust“/„Füße“ ab
                var label = new Label
                {
                    Text                = emptyText ?? "",
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment   = VerticalAlignment.Center,
                    AutowrapMode        = TextServer.AutowrapMode.WordSmart, // „Ring rechts“ → zwei Zeilen
                    MouseFilter         = Control.MouseFilterEnum.Ignore,
                };
                label.AddThemeFontSizeOverride("font_size", 11);
                btn.AddChild(label);
                label.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
                label.OffsetLeft = 4; label.OffsetRight = -4;
                btn.Modulate = new Color(1f, 1f, 1f, 0.55f);
                return btn;
            }
            btn.Icon          = ItemIcons.ForItem(item.Def);
            btn.ExpandIcon    = true;
            btn.IconAlignment = HorizontalAlignment.Center;
            btn.TextureFilter = TextureFilterEnum.Nearest;
            btn.AddThemeConstantOverride("icon_max_width", (int)(size - 18));
            TintBorder(btn, item.RarityColor);
            if (item.Upgrade > 0)
            {
                var up = new Label
                {
                    Text = $"+{item.Upgrade}", HorizontalAlignment = HorizontalAlignment.Right,
                    AnchorLeft = 0, AnchorRight = 1, AnchorTop = 1, AnchorBottom = 1,
                    OffsetLeft = 0, OffsetRight = -4, OffsetTop = -18, OffsetBottom = -2,
                    MouseFilter = MouseFilterEnum.Ignore,
                };
                up.AddThemeFontSizeOverride("font_size", 12);
                up.AddThemeColorOverride("font_color", ItemCatalog.RarityColor(ItemRarity.Rare));
                up.AddThemeConstantOverride("outline_size", 4);
                up.AddThemeColorOverride("font_outline_color", MenuStyle.Outline);
                btn.AddChild(up);
            }
            return btn;
        }

        /// <summary>Fokus/Maus zeigen die Details; Element für Fokus-Wiederherstellung merken.</summary>
        private void Hook(Button btn, string key, ItemInstance item, string action)
        {
            _focusables[key] = btn;
            btn.FocusEntered += () =>
            {
                _shownItem = item; _shownKey = key; _dropArmed = false;
                ShowInfo(item, action);
                if (item != null) _infoAction.Text = $"{action}   ·   {DropLabel()}: fallen lassen";
            };
        }

        // ─── Fallenlassen (X / F / Num 3) ────────────────────────────────
        // Erst nachfragen, beim zweiten Drücken landet der Gegenstand vor den Füßen auf dem Boden –
        // dort kann ihn jeder aufheben (z. B. ein Mitspieler).

        private ItemInstance _shownItem;
        private string       _shownKey;
        private bool         _dropArmed;

        private string DropLabel() => PlayerInputManager.Instance?.InfoLabel(_player?.PlayerIndex ?? 0) ?? "X";

        public void OnInfo()
        {
            var sm = _player?.SetManager;
            if (_shownItem == null || sm == null || !IsInstanceValid(_player)) return;
            if (!_dropArmed)
            {
                _dropArmed = true;
                _infoAction.Text = $"Wirklich fallen lassen? Noch einmal {DropLabel()} drücken.";
                _infoAction.AddThemeColorOverride("font_color", ItemInfo.Worse);
                return;
            }
            var item = _shownItem;
            _dropArmed = false; _shownItem = null;
            _infoAction.AddThemeColorOverride("font_color", MenuStyle.Accent);
            if (!sm.Discard(item)) return;
            Combat.ItemDrop.Drop(_player, _player.GlobalPosition + new Vector2(0, 10), item, 0.5f, playerDropped: true);
            Rebuild(_shownKey);
        }

        /// <summary>Rahmen eines Buttons in einer Akzentfarbe (Seltenheit, Set).</summary>
        private static void TintBorder(Button btn, Color color)
        {
            foreach (var state in new[] { "normal", "hover", "pressed", "focus" })
                if (MenuStyle.Theme.GetStylebox(state, "Button").Duplicate() is StyleBoxFlat box)
                {
                    box.BorderColor = state == "normal" ? new Color(color, 0.8f) : color;
                    if (state == "focus") box.ShadowColor = new Color(color, 0.35f);
                    btn.AddThemeStyleboxOverride(state, box);
                }
        }

        private static void Clear(Node container)
        {
            foreach (Node c in container.GetChildren())
            {
                container.RemoveChild(c);
                c.QueueFree();
            }
        }
    }
}
