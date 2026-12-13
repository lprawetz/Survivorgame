using Godot;

namespace SurvivorGame.Legendary
{
    /// <summary>
    /// Zeigt unten rechts die Bruchstücke im Rucksack der Gruppe (Icons mit Rahmen in der Waffenfarbe).
    /// Unsichtbar, solange der Rucksack leer ist.
    /// </summary>
    public partial class FragmentBagHud : CanvasLayer
    {
        private HBoxContainer _row;
        private Label _caption;
        private VBoxContainer _box;

        public override void _Ready()
        {
            Layer = 5;
            _box = new VBoxContainer
            {
                AnchorLeft = 1f, AnchorRight = 1f, AnchorTop = 1f, AnchorBottom = 1f,
                OffsetLeft = -260f, OffsetRight = -12f, OffsetTop = -78f, OffsetBottom = -12f,
                Alignment = BoxContainer.AlignmentMode.End,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            AddChild(_box);
            _caption = new Label { Text = "Bruchstücke im Rucksack", HorizontalAlignment = HorizontalAlignment.Right };
            UI.MenuStyle.StyleOutlined(_caption, 11, UI.MenuStyle.TextNormal);
            _box.AddChild(_caption);
            _row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End, MouseFilter = Control.MouseFilterEnum.Ignore };
            _row.AddThemeConstantOverride("separation", 4);
            _box.AddChild(_row);

            if (LegendaryManager.Instance != null) LegendaryManager.Instance.BagChanged += Rebuild;
            Rebuild();
        }

        public override void _ExitTree()
        {
            if (LegendaryManager.Instance != null) LegendaryManager.Instance.BagChanged -= Rebuild;
        }

        private void Rebuild()
        {
            foreach (Node c in _row.GetChildren()) { _row.RemoveChild(c); c.QueueFree(); }
            var bag = LegendaryManager.Instance?.Bag;
            _box.Visible = bag != null && bag.Count > 0;
            if (!_box.Visible) return;
            foreach (var id in bag)
            {
                var f = LegendaryCatalog.Fragment(id);
                if (f == null) continue;
                var frame = new PanelContainer { TooltipText = $"{f.Name} – {f.Part} von {f.Weapon.Name} ({LegendaryManager.Instance?.ProgressText(f.Weapon)})", MouseFilter = Control.MouseFilterEnum.Ignore };
                var style = new StyleBoxFlat { BgColor = new Color("1B051C", 0.75f), BorderColor = f.Weapon.Accent };
                style.SetBorderWidthAll(2);
                style.SetContentMarginAll(2);
                frame.AddThemeStyleboxOverride("panel", style);
                frame.AddChild(new TextureRect
                {
                    Texture = ResourceLoader.Exists(f.IconPath) ? GD.Load<Texture2D>(f.IconPath) : null,
                    CustomMinimumSize = new Vector2(32, 32), StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    TextureFilter = CanvasItem.TextureFilterEnum.Nearest, MouseFilter = Control.MouseFilterEnum.Ignore,
                });
                _row.AddChild(frame);
            }
        }
    }
}
