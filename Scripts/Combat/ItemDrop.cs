using Godot;
using System.Collections.Generic;
using SurvivorGame.Characters;
using SurvivorGame.Equipment;
using SurvivorGame.UI;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// Gegenstand am Boden (von Gegnern und aus Caches). Hüpft beim Erscheinen kurz weg, schwebt
    /// leicht und leuchtet in seiner Seltenheitsfarbe – ab „Selten“ zusätzlich mit einem dezenten
    /// Lichtschein nach oben, damit man ihn auch im Getümmel findet.
    /// Aufheben und Anzeigen steuert der <see cref="ItemDropManager"/>.
    /// </summary>
    public partial class ItemDrop : Node2D
    {
        public ItemInstance Item { get; private set; }

        private const float Lifetime  = 240f;   // Gewöhnlich/Magisch verschwinden irgendwann
        private const float BlinkTime = 10f;

        private Sprite2D _sprite;
        private Vector2  _velocity;
        private float    _age;
        private Player   _flyTo;
        private float    _flySpeed;
        private bool     _focused;

        public bool  IsFlying => _flyTo != null;
        public float Age      => _age;
        /// <summary>Von einem Spieler fallen gelassen: bleibt liegen, bis jemand ihn aufhebt.</summary>
        public bool PlayerDropped { get; private set; }
        private bool Expires  => !PlayerDropped && Item.Rarity is ItemRarity.Normal or ItemRarity.Magic;

        /// <summary>Lässt einen Gegenstand an <paramref name="position"/> fallen.</summary>
        public static void Drop(Node caller, Vector2 position, ItemInstance item, float hop = 1f, bool playerDropped = false)
        {
            if (item?.Def == null || caller == null || !GodotObject.IsInstanceValid(caller)) return;
            var drop = new ItemDrop { Item = item, GlobalPosition = position, PlayerDropped = playerDropped };
            drop._velocity = Vector2.FromAngle((float)GD.RandRange(0, Mathf.Tau)) * (float)GD.RandRange(70, 120) * hop;
            Callable.From(() =>
            {
                if (!GodotObject.IsInstanceValid(caller)) return;
                GameWorld.AddToWorld(caller, drop);
                ItemDropManager.Ensure(caller);
            }).CallDeferred();
        }

        public override void _Ready()
        {
            AddToGroup("item_drop");
            ZIndex = 3;
            _sprite = new Sprite2D
            {
                Texture       = ItemIcons.ForItem(Item.Def),
                TextureFilter = TextureFilterEnum.Nearest,
                Scale         = new Vector2(1.5f, 1.5f),
            };
            AddChild(_sprite);
        }

        public void SetFocused(bool on) { if (_focused != on) { _focused = on; QueueRedraw(); } }

        /// <summary>Fliegt zum Spieler und wird dort eingesammelt (Alles aufheben).</summary>
        public void FlyTo(Player p) { _flyTo = p; _flySpeed = 120f; }

        public override void _Process(double delta)
        {
            float dt = (float)delta;
            _age += dt;
            if (Expires && _age >= Lifetime && _flyTo == null) { QueueFree(); return; }

            if (_flyTo != null)
            {
                if (!IsInstanceValid(_flyTo) || _flyTo.IsDead) { _flyTo = null; }
                else
                {
                    _flySpeed = Mathf.Min(_flySpeed + 1400f * dt, 700f);
                    Vector2 to = _flyTo.GlobalPosition - GlobalPosition;
                    if (to.Length() <= 12f + _flySpeed * dt) { ItemDropManager.Give(_flyTo, this); return; }
                    GlobalPosition += to.Normalized() * _flySpeed * dt;
                }
            }
            else if (_velocity.LengthSquared() > 1f)
            {
                GlobalPosition += _velocity * dt;
                _velocity = _velocity.Lerp(Vector2.Zero, 7f * dt);
            }

            _sprite.Position = new Vector2(0, Mathf.Sin(_age * 2.6f) * 1.5f - 6f);
            _sprite.Visible  = !Expires || _age < Lifetime - BlinkTime || Mathf.PosMod(_age, 0.3f) < 0.2f;
            QueueRedraw();
        }

        public override void _Draw()
        {
            Color c = Item.RarityColor;
            float pulse = 0.5f + 0.5f * Mathf.Sin(_age * 3.5f);
            var rarity = Item.Rarity;

            // Lichtschein nach oben ab „Selten“ (Legendär/Set kräftiger)
            if (rarity >= ItemRarity.Rare && _flyTo == null)
            {
                float h = rarity >= ItemRarity.Legendary ? 46f : 30f;
                float a = (rarity >= ItemRarity.Legendary ? 0.32f : 0.20f) * (0.8f + 0.2f * pulse);
                DrawPolygon(
                    new[] { new Vector2(-4, 2), new Vector2(4, 2), new Vector2(2, -h), new Vector2(-2, -h) },
                    new[] { new Color(c, a), new Color(c, a), new Color(c, 0f), new Color(c, 0f) });
            }
            // Bodenschein (flache Ellipse); gewählt: heller mit Ring
            DrawSetTransform(new Vector2(0, 4), 0f, new Vector2(1f, 0.45f));
            DrawCircle(Vector2.Zero, 12f, new Color(c, (_focused ? 0.28f : 0.12f) + 0.06f * pulse));
            DrawCircle(Vector2.Zero, 7f,  new Color(c, (_focused ? 0.40f : 0.20f) + 0.08f * pulse));
            if (_focused) DrawArc(Vector2.Zero, 14f, 0f, Mathf.Tau, 32, new Color(c, 0.85f), 1.5f);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
    }

    /// <summary>
    /// Verwaltet die Gegenstände am Boden: pro Spieler den nächsten Gegenstand unter den Füßen
    /// (Infokarte mit Werten und Vergleich zum Angelegten), Aktiv-Taste = diesen aufheben,
    /// „Alles aufheben“ (X / F / Num 0) = alle im Umkreis fliegen zum Spieler.
    /// Die Infokarte liegt in einer eigenen CanvasLayer, damit sie bei jedem Zoom lesbar bleibt.
    /// </summary>
    public partial class ItemDropManager : Node
    {
        public static ItemDropManager Instance { get; private set; }

        public const float PickupRadius  = 26f;   // „darauf laufen“
        public const float LootAllRadius = 170f;
        private const int  MaxDrops      = 80;

        private CanvasLayer _layer;
        private readonly Dictionary<int, Tooltip> _tips = new();

        private sealed class Tooltip
        {
            public PanelContainer Root;
            public Label          Name, Type, Prompt;
            public RichTextLabel  Stats, Compare;
            public ItemDrop       Shown;
            public int            NearCount = -1;
        }

        public static void Ensure(Node caller)
        {
            if (Instance != null && IsInstanceValid(Instance)) return;
            var m = new ItemDropManager { Name = "ItemDrops" };
            if (GameWorld.Instance != null) GameWorld.Instance.AddChild(m);
            else caller.GetTree().CurrentScene.AddChild(m);
        }

        public override void _EnterTree() => Instance = this;
        public override void _ExitTree() { if (Instance == this) Instance = null; }

        public override void _Ready()
        {
            ProcessMode = ProcessModeEnum.Always; // damit die Karten bei Pause/Menüs verschwinden
            _layer = new CanvasLayer { Layer = 4 };
            AddChild(_layer);
        }

        private static List<ItemDrop> Drops(SceneTree tree)
        {
            var list = new List<ItemDrop>();
            foreach (Node n in tree.GetNodesInGroup("item_drop"))
                if (n is ItemDrop d && IsInstanceValid(d) && !d.IsQueuedForDeletion()) list.Add(d);
            return list;
        }

        public override void _Process(double delta)
        {
            if (GetTree().Paused)
            {
                foreach (var tip in _tips.Values) if (IsInstanceValid(tip.Root)) tip.Root.Visible = false;
                return;
            }
            var drops = Drops(GetTree());
            if (drops.Count > MaxDrops) TrimOldest(drops);
            var input = PlayerInputManager.Instance;
            var focused = new HashSet<ItemDrop>();
            var seen = new HashSet<int>();

            foreach (Node node in GetTree().GetNodesInGroup("player"))
            {
                if (node is not Player p || !IsInstanceValid(p)) continue;
                seen.Add(p.PlayerIndex);
                ItemDrop near = null;
                if (!p.IsDead)
                {
                    float best = PickupRadius * PickupRadius;
                    foreach (var d in drops)
                    {
                        if (d.IsFlying) continue;
                        float dist = d.GlobalPosition.DistanceSquaredTo(p.GlobalPosition);
                        if (dist <= best) { best = dist; near = d; }
                    }
                }
                p.NearbyItem = near;
                if (near != null) focused.Add(near);

                if (input != null && !p.IsDead)
                {
                    if (near != null && input.IsActiveAbilityJustPressed(p.PlayerIndex))
                    {
                        Give(p, near);
                        near = null;
                        p.NearbyItem = null;
                    }
                    else if (input.IsLootAllJustPressed(p.PlayerIndex))
                        LootAll(p, drops);
                }
                UpdateTooltip(p, near, drops);
            }

            foreach (var d in drops) d.SetFocused(focused.Contains(d));
            // Tooltips von Spielern, die es nicht mehr gibt
            foreach (var key in new List<int>(_tips.Keys))
                if (!seen.Contains(key)) { _tips[key].Root.QueueFree(); _tips.Remove(key); }
        }

        private static void LootAll(Player p, List<ItemDrop> drops)
        {
            int n = 0;
            foreach (var d in drops)
                if (!d.IsFlying && d.GlobalPosition.DistanceSquaredTo(p.GlobalPosition) <= LootAllRadius * LootAllRadius)
                { d.FlyTo(p); n++; }
            if (n == 0) FloatingText.Spawn(p, p.GlobalPosition + new Vector2(0, -40), "Nichts in der Nähe", new Color(MenuStyle.TextNormal, 0.7f));
        }

        /// <summary>Gegenstand an den Spieler: freier Platz → angelegt, sonst in den Rucksack.</summary>
        public static void Give(Player p, ItemDrop d)
        {
            if (d == null || !IsInstanceValid(d) || d.IsQueuedForDeletion() || p?.SetManager == null) return;
            var item = d.Item;
            bool equipped = p.SetManager.AddItem(item);
            FloatingText.Spawn(p, p.GlobalPosition + new Vector2(0, -44),
                equipped ? $"{item.Name} (angelegt)" : item.Name, item.RarityColor);
            d.QueueFree();
        }

        /// <summary>Zu viele am Boden: die ältesten der niedrigsten Seltenheit verschwinden.</summary>
        private static void TrimOldest(List<ItemDrop> drops)
        {
            drops.Sort((a, b) =>
            {
                int r = a.Item.Rarity.CompareTo(b.Item.Rarity);
                return r != 0 ? r : b.Age.CompareTo(a.Age);
            });
            for (int i = 0; i < drops.Count - MaxDrops; i++) drops[i].QueueFree();
        }

        // ─── Infokarte ────────────────────────────────────────────────────

        private Tooltip GetTip(Player p)
        {
            if (_tips.TryGetValue(p.PlayerIndex, out var t) && IsInstanceValid(t.Root)) return t;
            t = new Tooltip();
            t.Root = new PanelContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore, Theme = MenuStyle.Theme };
            var box = InventoryPanel.InfoCardBox();
            box.BgColor = new Color(0.01f, 0.04f, 0.06f, 0.88f);
            t.Root.AddThemeStyleboxOverride("panel", box);
            var v = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            v.AddThemeConstantOverride("separation", 1);
            t.Root.AddChild(v);
            t.Name = new Label();
            t.Name.AddThemeFontSizeOverride("font_size", 14);
            v.AddChild(t.Name);
            t.Type = new Label();
            t.Type.AddThemeFontSizeOverride("font_size", 10);
            t.Type.AddThemeColorOverride("font_color", new Color(MenuStyle.TextNormal, 0.55f));
            v.AddChild(t.Type);
            t.Stats = Rich(12);
            v.AddChild(t.Stats);
            t.Compare = Rich(11);
            v.AddChild(t.Compare);
            t.Prompt = new Label();
            t.Prompt.AddThemeFontSizeOverride("font_size", 10);
            t.Prompt.AddThemeColorOverride("font_color", MenuStyle.Accent);
            v.AddChild(t.Prompt);
            _layer.AddChild(t.Root);
            _tips[p.PlayerIndex] = t;
            return t;
        }

        private static RichTextLabel Rich(int size)
        {
            var r = new RichTextLabel
            {
                BbcodeEnabled = true, FitContent = true, ScrollActive = false,
                AutowrapMode = TextServer.AutowrapMode.Off, MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            r.AddThemeFontSizeOverride("normal_font_size", size);
            r.AddThemeColorOverride("default_color", MenuStyle.TextNormal);
            return r;
        }

        private void UpdateTooltip(Player p, ItemDrop d, List<ItemDrop> drops)
        {
            var t = GetTip(p);
            if (d == null || !IsInstanceValid(d)) { t.Root.Visible = false; t.Shown = null; return; }

            int nearCount = 0;
            foreach (var o in drops)
                if (!o.IsFlying && o.GlobalPosition.DistanceSquaredTo(p.GlobalPosition) <= LootAllRadius * LootAllRadius) nearCount++;

            if (t.Shown != d || t.NearCount != nearCount)
            {
                t.Shown = d;
                t.NearCount = nearCount;
                Fill(t, p, d.Item, nearCount);
                t.Root.ResetSize();
            }
            bool coop = GetTree().GetNodesInGroup("player").Count > 1;
            var style = (StyleBoxFlat)t.Root.GetThemeStylebox("panel");
            style.BorderColor = coop ? p.PlayerColor : new Color(d.Item.RarityColor, 0.8f);

            // Über dem Gegenstand, innerhalb des Bildes
            Vector2 at = d.GetGlobalTransformWithCanvas().Origin;
            Vector2 size = t.Root.GetCombinedMinimumSize();
            Vector2 view = t.Root.GetViewportRect().Size;
            Vector2 pos = at + new Vector2(-size.X / 2f, -size.Y - 26f);
            // Steht der Spieler darauf: über seinen Kopf (samt „P1“-Schild), damit die Figur sichtbar bleibt
            float head = (p.GetGlobalTransformWithCanvas() * new Vector2(0, -60f)).Y - 4f;
            pos.Y = Mathf.Min(pos.Y, head - size.Y);
            pos.X = Mathf.Clamp(pos.X, 4f, view.X - size.X - 4f);
            pos.Y = Mathf.Clamp(pos.Y, 4f, view.Y - size.Y - 4f);
            t.Root.Position = pos.Round();
            t.Root.Visible = true;
        }

        private static void Fill(Tooltip t, Player p, ItemInstance item, int nearCount)
        {
            t.Name.Text = item.Name;
            t.Name.AddThemeColorOverride("font_color", item.RarityColor);
            t.Type.Text  = ItemInfo.TypeLine(item);
            t.Stats.Text = ItemInfo.BonusesBBCode(item);

            // Vergleich mit dem Angelegten (was ändert sich beim Anlegen?)
            var worn = ItemInfo.WornFor(p.SetManager, item.Def);
            int slots = EquipSlots.For(item.Def.Slot).Length;
            if (worn.Count < slots)
                t.Compare.Text = $"[color=#{ItemInfo.Better.ToHtml(false)}]Platz frei – wird angelegt[/color]";
            else
            {
                var delta = ItemInfo.EquipDelta(p.SetManager, item);
                var parts = new List<string>();
                foreach (StatAttribute a in System.Enum.GetValues(typeof(StatAttribute)))
                {
                    if (!delta.TryGetValue(a, out int d) || d == 0) continue;
                    string arrow = d > 0 ? $"[color=#{ItemInfo.Better.ToHtml(false)}]▲{d}[/color]" : $"[color=#{ItemInfo.Worse.ToHtml(false)}]▼{-d}[/color]";
                    parts.Add($"{arrow} [color=#{ItemInfo.AttributeColor(a).ToHtml(false)}]{ItemInfo.Short(a)}[/color]");
                }
                string vs = worn.Count > 0 ? worn[0].Name : "";
                t.Compare.Text = parts.Count == 0
                    ? $"[color=#{new Color(MenuStyle.TextNormal, 0.6f).ToHtml(false)}]gleichwertig zu {vs}[/color]"
                    : $"vs. {vs}:  " + string.Join("  ", parts);
            }

            var input = PlayerInputManager.Instance;
            string a1 = input?.ActiveLabel(p.PlayerIndex);
            string a2 = input?.LootAllLabel(p.PlayerIndex);
            if (string.IsNullOrEmpty(a1)) a1 = "A";
            if (string.IsNullOrEmpty(a2)) a2 = "X";
            t.Prompt.Text = nearCount > 1 ? $"[{a1}] Aufheben   [{a2}] Alle {nearCount} aufheben" : $"[{a1}] Aufheben";
        }
    }
}
