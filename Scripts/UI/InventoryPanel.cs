using Godot;
using System;
using System.Collections.Generic;
using SurvivorGame.Combat;
using SurvivorGame.Equipment;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Inventar im Pausenmenü, nach Sets gruppiert:
    ///   - Links die 4 getragenen Slots (wählen = ablegen).
    ///   - Rechts je besessenem Set eine Karte in der Set-Farbe: Fortschritt (x/4 gesammelt,
    ///     y/4 angelegt), die 4 Teile als Icons (vorhandene wählen = anlegen/ablegen,
    ///     fehlende als Silhouette) und „Set anlegen", sobald alle 4 Teile da sind.
    /// Im Koop gibt es oben eine Spielerauswahl. Komplett im Code aufgebaut, mit Gamepad/Tastatur bedienbar.
    /// </summary>
    public partial class InventoryPanel : PanelContainer
    {
        public event Action Closed;

        private HBoxContainer _playerTabs;
        private VBoxContainer _wornList;
        private Label         _activeLabel;
        private VBoxContainer _setList;
        private Label         _info;
        private Label         _title;
        private Button        _backButton;
        private Player        _player;

        // Fokus über Neuaufbau hinweg wiederherstellen (Schlüssel → Control)
        private readonly Dictionary<string, Control> _focusables = new();

        public override void _Ready()
        {
            AnchorLeft = 0.5f; AnchorRight = 0.5f; AnchorTop = 0.5f; AnchorBottom = 0.5f;
            OffsetLeft = -490f; OffsetRight = 490f; OffsetTop = -300f; OffsetBottom = 300f;
            GrowHorizontal = GrowDirection.Both; GrowVertical = GrowDirection.Both;
            Visible = false;
            Theme   = MenuStyle.Theme;
            AddThemeStyleboxOverride("panel", MenuStyle.WindowBox());

            var root = new VBoxContainer();
            root.AddThemeConstantOverride("separation", 10);
            AddChild(root);

            _title = new Label { Text = "Inventar", HorizontalAlignment = HorizontalAlignment.Center };
            MenuStyle.StyleTitle(_title, 30);
            root.AddChild(_title);
            root.AddChild(MenuStyle.Divider(240f));

            _playerTabs = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            _playerTabs.AddThemeConstantOverride("separation", 10);
            root.AddChild(_playerTabs);

            var columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
            columns.AddThemeConstantOverride("separation", 18);
            root.AddChild(columns);

            // Links: getragene Slots
            var left = new VBoxContainer { CustomMinimumSize = new Vector2(270, 0) };
            left.AddThemeConstantOverride("separation", 6);
            columns.AddChild(left);
            left.AddChild(MenuStyle.Header("Getragen"));
            _wornList = new VBoxContainer();
            _wornList.AddThemeConstantOverride("separation", 6);
            left.AddChild(_wornList);
            _activeLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
            _activeLabel.AddThemeFontSizeOverride("font_size", 13);
            left.AddChild(_activeLabel);

            // Rechts: Set-Karten
            var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            right.AddThemeConstantOverride("separation", 6);
            columns.AddChild(right);
            right.AddChild(MenuStyle.Header("Sets"));
            var scroll = new ScrollContainer
            {
                SizeFlagsVertical    = SizeFlags.ExpandFill,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                FollowFocus          = true,
            };
            right.AddChild(scroll);
            _setList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            _setList.AddThemeConstantOverride("separation", 10);
            scroll.AddChild(_setList);

            // Unten: Info zum gewählten Teil, Hinweis, Zurück
            _info = new Label { HorizontalAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(0, 20) };
            _info.AddThemeFontSizeOverride("font_size", 13);
            _info.AddThemeColorOverride("font_color", MenuStyle.TitleColor);
            root.AddChild(_info);

            var hint = new Label
            {
                Text = "Teil wählen = anlegen / ablegen · „Set anlegen\" zieht alle 4 Teile auf einmal an",
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            hint.AddThemeFontSizeOverride("font_size", 12);
            hint.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.6f));
            root.AddChild(hint);

            _backButton = new Button { Text = "Zurück", CustomMinimumSize = new Vector2(200, 0), SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
            _backButton.Pressed += Close;
            _backButton.MouseEntered += () => _backButton.GrabFocus();
            root.AddChild(_backButton);
        }

        // ─── Öffnen / Schließen ───────────────────────────────────────────

        public void Open()
        {
            var players = Players();
            if (players.Count == 0) return;
            _player = players[0];
            Visible = true;
            Rebuild(null);
        }

        public void Close()
        {
            Visible = false;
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
            Clear(_playerTabs); Clear(_wornList); Clear(_setList);
            _focusables.Clear();
            var sm = _player?.SetManager;
            if (sm == null) return;

            // Spielerauswahl (nur im Koop)
            var players = Players();
            if (players.Count > 1)
                foreach (var p in players)
                {
                    var pl  = p;
                    var tab = new Button { Text = $"P{p.PlayerIndex + 1} {p.DisplayName}", ToggleMode = true, ButtonPressed = p == _player };
                    tab.AddThemeColorOverride("font_color", p.PlayerColor);
                    tab.Pressed += () => { _player = pl; Rebuild(null); };
                    _playerTabs.AddChild(tab);
                }
            _title.Text = $"Inventar – {_player.DisplayName}";

            BuildWorn(sm);
            BuildSets(sm);
            _info.Text = "";

            // Fokus: gleiches Element wie vorher, sonst sinnvoller Ersatz
            Control focus = null;
            if (focusKey != null && !_focusables.TryGetValue(focusKey, out focus) && focusKey.StartsWith("full:"))
                _focusables.TryGetValue($"piece:{focusKey[5..]}:{EquipmentSlot.Head}", out focus);
            if (focus == null)
                foreach (var c in _focusables.Values) { focus = c; break; }
            focus ??= _backButton;
            Callable.From(() => { if (IsInstanceValid(focus) && focus.IsInsideTree()) focus.GrabFocus(); }).CallDeferred();
        }

        private void BuildWorn(SetManager sm)
        {
            foreach (EquipmentSlot slot in Enum.GetValues(typeof(EquipmentSlot)))
            {
                var s = slot;
                bool worn = sm.WornPieces.TryGetValue(slot, out var setId);
                var btn = new Button
                {
                    Text      = worn ? $"{EquipmentSetData.SlotName(slot)}: {new SetManager.Piece(setId, slot).SetName}"
                                     : $"{EquipmentSetData.SlotName(slot)}: —",
                    Alignment = HorizontalAlignment.Left,
                    Disabled  = !worn,
                    ClipText  = true,
                    CustomMinimumSize = new Vector2(0, 46),
                };
                btn.AddThemeFontSizeOverride("font_size", 14);
                if (worn)
                {
                    ItemIcons.Attach(btn, ItemIcons.ForPiece(setId, slot));
                    if (EquipmentSetDatabase.All.TryGetValue(setId, out var data)) TintBorder(btn, data.Color);
                    btn.Pressed += () => { sm.UnequipToBag(s); Rebuild($"worn:{s}"); };
                    Hook(btn, $"worn:{slot}", $"{EquipmentSetData.SlotName(slot)} ablegen (ins Inventar)");
                }
                else btn.FocusMode = FocusModeEnum.None;
                _wornList.AddChild(btn);
            }

            if (sm.HasActiveSet && EquipmentSetDatabase.All.TryGetValue(ActiveSetId(sm), out var active))
            {
                _activeLabel.Text = $"\nAktives Set:\n{active.DisplayName}\n{active.AbilityDesc}";
                _activeLabel.AddThemeColorOverride("font_color", active.Color);
            }
            else
            {
                _activeLabel.Text = "\nKein aktives Set.\nAlle 4 Teile eines Sets schalten seine Fähigkeit frei (Aktiv-Taste).";
                _activeLabel.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.6f));
            }
        }

        private static string ActiveSetId(SetManager sm)
        {
            foreach (var id in sm.WornPieces.Values) return id; // aktives Set = alle 4 Slots gleich
            return null;
        }

        private void BuildSets(SetManager sm)
        {
            // Besessene Sets: aktives zuerst, dann nach Anzahl gesammelter Teile
            var sets = new List<EquipmentSetData>();
            foreach (var data in EquipmentSetDatabase.All.Values)
                if (sm.OwnedCountOf(data.Id) > 0) sets.Add(data);
            int Rank(EquipmentSetData d) =>
                (sm.WornCountOf(d.Id) == EquipmentSetData.SlotCount ? 100 : 0) + sm.OwnedCountOf(d.Id) * 10 + sm.WornCountOf(d.Id);
            sets.Sort((a, b) => Rank(b).CompareTo(Rank(a)));

            foreach (var data in sets)
                _setList.AddChild(BuildSetCard(sm, data));

            if (sets.Count == 0)
            {
                var empty = new Label
                {
                    Text = "Noch keine Set-Teile.\nHändler verkaufen Teile ihrer Kultur.",
                    AutowrapMode = TextServer.AutowrapMode.WordSmart,
                };
                empty.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.55f));
                _setList.AddChild(empty);
            }
        }

        private Control BuildSetCard(SetManager sm, EquipmentSetData data)
        {
            string id    = data.Id;
            int    owned = sm.OwnedCountOf(id);
            int    worn  = sm.WornCountOf(id);
            bool   complete = worn == EquipmentSetData.SlotCount;

            var card = new PanelContainer();
            var box  = MenuStyle.WindowBox(data.Color);
            box.SetContentMarginAll(12);
            box.ShadowSize = complete ? 10 : 0;
            if (!complete) box.BorderColor = new Color(data.Color, 0.55f);
            card.AddThemeStyleboxOverride("panel", box);

            var col = new VBoxContainer();
            col.AddThemeConstantOverride("separation", 6);
            card.AddChild(col);

            // Kopfzeile: Name, Zähler, „Set anlegen"
            var head = new HBoxContainer();
            head.AddThemeConstantOverride("separation", 10);
            col.AddChild(head);

            var name = new Label { Text = data.DisplayName, SizeFlagsHorizontal = SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center };
            name.AddThemeFontSizeOverride("font_size", 17);
            name.AddThemeColorOverride("font_color", data.Color);
            head.AddChild(name);

            var count = new Label { Text = $"{owned}/4 gesammelt · {worn}/4 angelegt", VerticalAlignment = VerticalAlignment.Center };
            count.AddThemeFontSizeOverride("font_size", 13);
            count.AddThemeColorOverride("font_color", owned == 4 ? MenuStyle.TitleColor : new Color(MenuStyle.TextNormal, 0.75f));
            head.AddChild(count);

            var full = new Button
            {
                Text     = complete ? "Angelegt ✓" : "Set anlegen",
                Disabled = !sm.CanEquipFullSet(id),
                CustomMinimumSize = new Vector2(140, 0),
            };
            full.AddThemeFontSizeOverride("font_size", 14);
            if (full.Disabled) full.FocusMode = FocusModeEnum.None;
            else
            {
                TintBorder(full, data.Color);
                full.Pressed += () => { sm.EquipFullSet(id); Rebuild($"full:{id}"); };
                Hook(full, $"full:{id}", "Alle 4 Teile anlegen – bisher getragene Teile wandern ins Inventar");
            }
            if (owned < 4) full.TooltipText = $"Noch {4 - owned} Teil(e) fehlen";
            head.AddChild(full);

            // Fortschrittsbalken (gesammelt)
            var bar = new ProgressBar
            {
                MinValue = 0, MaxValue = EquipmentSetData.SlotCount, Value = owned,
                ShowPercentage = false, CustomMinimumSize = new Vector2(0, 6),
            };
            bar.AddThemeStyleboxOverride("fill", MenuStyle.BarFill(data.Color));
            col.AddChild(bar);

            // Die 4 Teile
            var pieces = new HBoxContainer();
            pieces.AddThemeConstantOverride("separation", 8);
            col.AddChild(pieces);
            for (int i = 0; i < EquipmentSetData.SlotCount; i++)
                pieces.AddChild(PieceButton(sm, data, (EquipmentSlot)i));

            var desc = new Label { Text = data.AbilityDesc, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            desc.AddThemeFontSizeOverride("font_size", 12);
            desc.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, complete ? 1f : 0.65f));
            col.AddChild(desc);

            return card;
        }

        private Button PieceButton(SetManager sm, EquipmentSetData data, EquipmentSlot slot)
        {
            string id      = data.Id;
            bool   wearing = sm.IsWearing(id, slot);
            int    bagIdx  = sm.BagIndexOf(id, slot);
            bool   has     = wearing || bagIdx >= 0;

            var btn = new Button
            {
                Text                  = EquipmentSetData.SlotName(slot),
                Icon                  = ItemIcons.ForPiece(id, slot),
                ExpandIcon            = true,
                IconAlignment         = HorizontalAlignment.Center,
                VerticalIconAlignment = VerticalAlignment.Top,
                CustomMinimumSize     = new Vector2(92, 74),
                TextureFilter         = TextureFilterEnum.Nearest,
                Disabled              = !has,
            };
            btn.AddThemeFontSizeOverride("font_size", 11);
            btn.AddThemeConstantOverride("icon_max_width", 36);

            if (!has)
            {
                // Fehlendes Teil: dunkle Silhouette
                btn.FocusMode = FocusModeEnum.None;
                btn.AddThemeColorOverride("icon_disabled_color", new Color(0f, 0f, 0f, 0.65f));
                btn.TooltipText = $"Fehlt – bei Händlern der Kultur „{data.Culture}\"";
                return btn;
            }

            if (wearing)
            {
                TintBorder(btn, data.Color);
                btn.AddThemeColorOverride("font_color", data.Color);
                btn.Pressed += () => { sm.UnequipToBag(slot); Rebuild($"piece:{id}:{slot}"); };
                Hook(btn, $"piece:{id}:{slot}", $"{EquipmentSetData.SlotName(slot)} – {data.DisplayName}: angelegt · wählen = ablegen");
            }
            else
            {
                string swap = sm.WornPieces.TryGetValue(slot, out var oldId)
                    ? $" (tauscht mit {new SetManager.Piece(oldId, slot).SetName})" : "";
                btn.Pressed += () =>
                {
                    int idx = sm.BagIndexOf(id, slot);
                    if (idx >= 0) sm.EquipFromBag(idx);
                    Rebuild($"piece:{id}:{slot}");
                };
                Hook(btn, $"piece:{id}:{slot}", $"{EquipmentSetData.SlotName(slot)} – {data.DisplayName}: im Inventar · wählen = anlegen{swap}");
            }
            return btn;
        }

        // ─── Hilfen ───────────────────────────────────────────────────────

        /// <summary>Fokus/Maus zeigen eine Infozeile; Element für Fokus-Wiederherstellung merken.</summary>
        private void Hook(Button btn, string key, string info)
        {
            _focusables[key] = btn;
            btn.FocusEntered += () => _info.Text = info;
            btn.MouseEntered += () => btn.GrabFocus();
        }

        /// <summary>Linker Akzentstreifen eines Buttons in der Set-Farbe.</summary>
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
