using Godot;
using System;
using System.Collections.Generic;
using SurvivorGame.Combat;
using SurvivorGame.Equipment;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Inventar im Pausenmenü: getragene Teile (4 Slots) und gekaufte Teile im Inventar.
    ///   - Teil im Inventar wählen → anlegen (ein getragenes Teil im selben Slot wandert ins Inventar)
    ///   - Getragenes Teil wählen  → ablegen (ins Inventar)
    /// Im Koop gibt es oben eine Spielerauswahl. Rechts stehen Set-Fortschritt und Set-Fähigkeiten.
    /// Komplett im Code aufgebaut, mit Gamepad/Tastatur bedienbar.
    /// </summary>
    public partial class InventoryPanel : PanelContainer
    {
        public event Action Closed;

        private HBoxContainer _playerTabs;
        private VBoxContainer _wornList;
        private VBoxContainer _bagList;
        private Label         _info;
        private Label         _title;
        private Button        _backButton;
        private Player        _player;

        public override void _Ready()
        {
            AnchorLeft = 0.5f; AnchorRight = 0.5f; AnchorTop = 0.5f; AnchorBottom = 0.5f;
            OffsetLeft = -420f; OffsetRight = 420f; OffsetTop = -250f; OffsetBottom = 250f;
            Visible = false;

            var root = new VBoxContainer();
            root.AddThemeConstantOverride("separation", 10);
            AddChild(root);

            _title = new Label { Text = "Inventar", HorizontalAlignment = HorizontalAlignment.Center };
            _title.AddThemeFontSizeOverride("font_size", 26);
            root.AddChild(_title);

            _playerTabs = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            _playerTabs.AddThemeConstantOverride("separation", 10);
            root.AddChild(_playerTabs);

            var columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
            columns.AddThemeConstantOverride("separation", 16);
            root.AddChild(columns);

            _wornList = Column(columns, "Getragen", 260);
            _bagList  = Column(columns, "Im Inventar", 260, scroll: true);

            var infoBox = new VBoxContainer { CustomMinimumSize = new Vector2(250, 0) };
            columns.AddChild(infoBox);
            infoBox.AddChild(Header("Sets"));
            _info = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsVertical = SizeFlags.ExpandFill };
            _info.AddThemeFontSizeOverride("font_size", 12);
            infoBox.AddChild(_info);

            var hint = new Label
            {
                Text = "Teil im Inventar wählen = anlegen · Getragenes Teil wählen = ablegen",
                HorizontalAlignment = HorizontalAlignment.Center,
                Modulate = new Color(1f, 1f, 1f, 0.6f),
            };
            hint.AddThemeFontSizeOverride("font_size", 11);
            root.AddChild(hint);

            _backButton = new Button { Text = "Zurück", CustomMinimumSize = new Vector2(200, 0), SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
            _backButton.Pressed += Close;
            root.AddChild(_backButton);
        }

        private static Label Header(string text)
        {
            var l = new Label { Text = text };
            l.AddThemeFontSizeOverride("font_size", 16);
            return l;
        }

        private static VBoxContainer Column(Container parent, string title, float width, bool scroll = false)
        {
            var box = new VBoxContainer { CustomMinimumSize = new Vector2(width, 0) };
            parent.AddChild(box);
            box.AddChild(Header(title));
            var list = new VBoxContainer();
            list.AddThemeConstantOverride("separation", 4);
            if (scroll)
            {
                var sc = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
                list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                sc.AddChild(list);
                box.AddChild(sc);
            }
            else box.AddChild(list);
            return list;
        }

        // ─── Öffnen / Schließen ───────────────────────────────────────────

        public void Open()
        {
            var players = Players();
            if (players.Count == 0) return;
            _player = players[0];
            Visible = true;
            Rebuild(focusFirst: true);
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

        private void Rebuild(bool focusFirst = false, int focusBag = -1, EquipmentSlot? focusWorn = null)
        {
            Clear(_playerTabs); Clear(_wornList); Clear(_bagList);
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
                    tab.Pressed += () => { _player = pl; Rebuild(focusFirst: true); };
                    _playerTabs.AddChild(tab);
                }
            _title.Text = $"Inventar – {_player.DisplayName}";

            Control first = null, focus = null;

            // Getragene Teile
            foreach (EquipmentSlot slot in Enum.GetValues(typeof(EquipmentSlot)))
            {
                var s = slot;
                bool worn = sm.WornPieces.TryGetValue(slot, out var setId);
                var piece = worn ? new SetManager.Piece(setId, slot) : default;
                var btn = new Button
                {
                    Text      = worn ? $"{EquipmentSetData.SlotName(slot)}: {piece.SetName}" : $"{EquipmentSetData.SlotName(slot)}: —",
                    Alignment = HorizontalAlignment.Left,
                    Disabled  = !worn,
                    ClipText  = true,
                };
                if (worn)
                {
                    btn.Pressed      += () => { sm.UnequipToBag(s); Rebuild(focusWorn: s); };
                    btn.FocusEntered += () => ShowInfo(sm, setId);
                    btn.MouseEntered += () => btn.GrabFocus();
                }
                else btn.FocusMode = FocusModeEnum.None;
                _wornList.AddChild(btn);
                if (worn) first ??= btn;
                if (focusWorn == slot) focus = btn.Disabled ? null : btn;
            }

            // Inventar
            for (int i = 0; i < sm.Bag.Count; i++)
            {
                int index = i;
                var piece = sm.Bag[i];
                string replaces = sm.WornPieces.TryGetValue(piece.Slot, out var oldId)
                    ? $"  (tauscht mit {new SetManager.Piece(oldId, piece.Slot).SetName})" : "";
                var btn = new Button { Text = piece.Describe(), Alignment = HorizontalAlignment.Left, ClipText = true, TooltipText = "Anlegen" + replaces };
                btn.Pressed      += () => { sm.EquipFromBag(index); Rebuild(focusBag: index); };
                btn.FocusEntered += () => ShowInfo(sm, piece.SetId, replaces);
                btn.MouseEntered += () => btn.GrabFocus();
                _bagList.AddChild(btn);
                first ??= btn;
                if (focusBag == i) focus = btn;
            }
            if (sm.Bag.Count == 0)
                _bagList.AddChild(new Label { Text = "Leer – gekaufte Teile landen hier,\nwenn der Slot schon belegt ist.", Modulate = new Color(1, 1, 1, 0.6f) });

            ShowInfo(sm, null);

            // Fokus für Gamepad/Tastatur
            if (focus == null && focusBag >= 0 && _bagList.GetChildCount() > 0)
                focus = _bagList.GetChild(Mathf.Min(focusBag, _bagList.GetChildCount() - 1)) as Button;
            focus ??= (focusFirst || focusBag >= 0 || focusWorn != null) ? (first ?? _backButton) : null;
            if (focus != null)
                Callable.From(() => { if (IsInstanceValid(focus) && focus.IsInsideTree()) focus.GrabFocus(); }).CallDeferred();
        }

        /// <summary>Set-Fortschritt aller getragenen/besessenen Sets, das gewählte hervorgehoben.</summary>
        private void ShowInfo(SetManager sm, string highlightSet, string extra = "")
        {
            var sets = new List<string>();
            foreach (var id in sm.WornPieces.Values) if (!sets.Contains(id)) sets.Add(id);
            foreach (var p in sm.Bag) if (!sets.Contains(p.SetId)) sets.Add(p.SetId);
            if (highlightSet != null && !sets.Contains(highlightSet)) sets.Insert(0, highlightSet);

            var lines = new List<string>();
            if (sm.HasActiveSet) lines.Add($"Aktiv: {sm.ActiveSetName}\n");
            foreach (var id in sets)
            {
                if (!EquipmentSetDatabase.All.TryGetValue(id, out var data)) continue;
                int worn = sm.WornCountOf(id);
                string mark = id == highlightSet ? "▶ " : "";
                lines.Add($"{mark}{data.DisplayName}  {worn}/{EquipmentSetData.SlotCount}\n{data.AbilityDesc}\n");
            }
            if (lines.Count == 0) lines.Add("Noch keine Ausrüstung.\nAlle 4 Teile eines Sets schalten seine Fähigkeit frei (Aktiv-Taste).");
            if (!string.IsNullOrEmpty(extra)) lines.Add(extra.Trim());
            _info.Text = string.Join("\n", lines);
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
