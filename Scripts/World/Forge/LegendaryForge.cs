using Godot;
using System.Collections.Generic;
using SurvivorGame.Core;

namespace SurvivorGame.Forge
{
    /// <summary>
    /// Platziert die Legendären Schmieden. Nur dort sollen später legendäre Waffen aus ihren
    /// drei Bruchstücken neu geschmiedet werden (siehe Docs/TODO.md).
    ///
    /// Platzierung wie bei den Dörfern, aber viel seltener: Die Welt ist in große Zellen geteilt,
    /// jede Zelle prüft aus dem Weltseed mehrere Kandidatenpunkte. Eine Schmiede steht nur an
    /// besonderen Orten: begehbarer Boden am Fuß eines Gebirges, Vulkans oder Eisbergs, weit weg
    /// vom Start. Bei gleichem Seed immer an derselben Stelle.
    ///
    /// Den Namen bekommt sie erst beim Entdecken (Zufallsgenerator, danach im WorldAtlas fest).
    /// </summary>
    public partial class ForgeManager : Node
    {
        [Export] public int   CellTiles      { get; set; } = 240;     // 240 × 64 px ≈ 15400 px
        // Selten: Eine Schmiede zu finden soll eine echte Aufgabe sein. Nur die erste Zufallszahl der
        // Zelle entscheidet, darum bleiben die übrigen Schmieden bei gleichem Seed am selben Ort.
        [Export] public float CellChance     { get; set; } = 0.2f;
        [Export] public float StartClearance { get; set; } = 4500f;
        [Export] public float LoadRange      { get; set; } = 4200f;
        [Export] public float UnloadRange    { get; set; } = 7000f;
        [Export] public float DiscoverRange  { get; set; } = 420f;

        public const string UnknownName = "Unbekannte Schmiede";
        public static readonly Color DiscoveryColor = new("EA7105");   // Glut

        private readonly Dictionary<Vector2I, LegendaryForge> _loaded = new();
        private float _scanTimer;
        private int   _seed;

        private static readonly BiomeType[] Feature = { BiomeType.Mountains, BiomeType.Volcano, BiomeType.IceMountain };
        private static readonly BiomeType[] Blocked =
        {
            BiomeType.Water, BiomeType.FrozenWater, BiomeType.Mountains, BiomeType.IceMountain,
            BiomeType.Volcano, BiomeType.HeroTomb, BiomeType.Island, BiomeType.DragonGraveyard,
        };

        public override void _Ready()
        {
            _seed = GetNodeOrNull<SaveSystem>("/root/SaveSystem")?.WorldSeed ?? 1;
        }

        public override void _Process(double delta)
        {
            _scanTimer -= (float)delta;
            if (_scanTimer <= 0f) { _scanTimer = 1f; Scan(); }
            CheckDiscoveries();
        }

        private void Scan()
        {
            var map = GameWorld.Instance?.Map;
            if (map == null) return;
            Vector2 center = GroupCenter();
            if (center == Vector2.Inf) return;

            float cellPx = CellTiles * map.TileSizePx;
            int cx = Mathf.FloorToInt(center.X / cellPx), cy = Mathf.FloorToInt(center.Y / cellPx);
            for (int x = cx - 1; x <= cx + 1; x++)
                for (int y = cy - 1; y <= cy + 1; y++)
                {
                    var cell = new Vector2I(x, y);
                    if (_loaded.ContainsKey(cell)) continue;
                    if (!TryCandidate(map, cell, cellPx, out Vector2 pos)) continue;
                    if (pos.DistanceTo(center) > LoadRange) continue;

                    var forge = new LegendaryForge
                    {
                        Cell           = cell,
                        ForgeName      = WorldAtlas.ForRun(this).FindForge(cell)?.Name ?? UnknownName,
                        GlobalPosition = pos,
                    };
                    GameWorld.Instance.AddChild(forge); // unter den Figuren, über der Karte
                    _loaded[cell] = forge;
                }

            foreach (var (cell, f) in new List<KeyValuePair<Vector2I, LegendaryForge>>(_loaded))
                if (!IsInstanceValid(f) || f.GlobalPosition.DistanceTo(center) > UnloadRange)
                {
                    if (IsInstanceValid(f)) f.QueueFree();
                    _loaded.Remove(cell);
                }
        }

        // Kandidaten je Zelle (gecacht) – für Abfragen wie „Wächst hier ein Baum?“
        private readonly Dictionary<Vector2I, Vector2?> _siteCache = new();

        /// <summary>true, wenn an dieser Stelle eine Legendäre Schmiede steht oder stehen wird.</summary>
        public bool IsForgeSite(Vector2 pos, float margin)
        {
            var map = GameWorld.Instance?.Map;
            if (map == null) return false;
            float cellPx = CellTiles * map.TileSizePx;
            int cx = Mathf.FloorToInt(pos.X / cellPx), cy = Mathf.FloorToInt(pos.Y / cellPx);
            float r = LegendaryForge.Radius + margin;
            for (int x = cx - 1; x <= cx + 1; x++)
                for (int y = cy - 1; y <= cy + 1; y++)
                {
                    var cell = new Vector2I(x, y);
                    if (!_siteCache.TryGetValue(cell, out Vector2? site))
                    {
                        site = TryCandidate(map, cell, cellPx, out Vector2 p) ? p : null;
                        _siteCache[cell] = site;
                    }
                    if (site.HasValue && site.Value.DistanceSquaredTo(pos) < r * r) return true;
                }
            return false;
        }

        private int CellHash(Vector2I cell) =>
            (int)((uint)(cell.X * 50331653) ^ (uint)(cell.Y * 12582917) ^ (uint)(_seed * 25165843) ^ 0x5F0E6Du);

        /// <summary>Erster passender Kandidatenpunkt einer Zelle (deterministisch).</summary>
        private bool TryCandidate(MapGenerator map, Vector2I cell, float cellPx, out Vector2 pos)
        {
            var rng = new RandomNumberGenerator { Seed = (ulong)(uint)CellHash(cell) };
            pos = Vector2.Zero;
            if (rng.Randf() > CellChance) return false;

            for (int attempt = 0; attempt < 14; attempt++)
            {
                var p = new Vector2((cell.X + rng.RandfRange(0.15f, 0.85f)) * cellPx, (cell.Y + rng.RandfRange(0.15f, 0.85f)) * cellPx);
                if (p.Length() < StartClearance) continue;
                if (IsBlocked(map.GetBiomeAt(p))) continue;

                // Platz für die Schmiede selbst
                bool free = true;
                for (int i = 0; i < 8 && free; i++)
                    free = !IsBlocked(map.GetBiomeAt(p + Vector2.FromAngle(Mathf.Tau * i / 8f) * LegendaryForge.Radius));
                if (!free) continue;

                // Besonderer Ort: ein Berg/Vulkan/Eisberg ganz in der Nähe
                bool feature = false;
                for (int i = 0; i < 12 && !feature; i++)
                    for (float d = 380f; d <= 760f && !feature; d += 190f)
                        feature = System.Array.IndexOf(Feature, map.GetBiomeAt(p + Vector2.FromAngle(Mathf.Tau * i / 12f) * d)) >= 0;
                if (!feature) continue;

                pos = p;
                return true;
            }
            return false;
        }

        private static bool IsBlocked(BiomeType b) => System.Array.IndexOf(Blocked, b) >= 0;

        private void CheckDiscoveries()
        {
            foreach (var (cell, f) in _loaded)
            {
                if (!IsInstanceValid(f) || f.ForgeName != UnknownName) continue;
                foreach (Node node in GetTree().GetNodesInGroup("player"))
                {
                    if (node is not Player p || p.IsDead || p.GlobalPosition.DistanceTo(f.GlobalPosition) > DiscoverRange) continue;
                    var atlas = WorldAtlas.ForRun(this);
                    string name = PlaceNames.Forge(atlas.AllNames());
                    atlas.AddForge(cell, f.GlobalPosition, name);
                    f.ForgeName = name;
                    UI.DiscoveryBanner.Show("Legendäre Schmiede entdeckt", name, DiscoveryColor);
                    break;
                }
            }
        }

        private Vector2 GroupCenter()
        {
            Vector2 sum = Vector2.Zero; int n = 0;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && !p.IsDead) { sum += p.GlobalPosition; n++; }
            return n == 0 ? Vector2.Inf : sum / n;
        }
    }

    /// <summary>
    /// Eine Legendäre Schmiede: Steinplattform mit Runenring, Amboss und glühender Esse.
    /// An der Esse (Aktiv-Taste) werden legendäre Waffen aus ihren drei Bruchstücken neu geschmiedet
    /// (Fenster: VillageUI, Gebäudeart Esse). Gelingt es, steigt eine Lichtsäule in der Farbe der Waffe auf.
    /// </summary>
    public partial class LegendaryForge : Node2D
    {
        public const float Radius = 170f;

        public Vector2I Cell { get; set; }
        public string   ForgeName
        {
            get => _name;
            set
            {
                _name = value;
                if (_label != null) _label.Text = value;
                if (_station != null) _station.CustomTitle = value;
            }
        }

        private string _name = ForgeManager.UnknownName;
        private Label  _label;
        private Label  _hint;
        private float  _time;
        private Villages.VillageBuilding _station;
        private float  _celebrate;          // Restzeit des Schmiede-Effekts
        private Color  _celebrateColor;
        private const float CelebrateTime = 3.5f;

        /// <summary>Schmiede-Effekt: Lichtsäule, Druckwellen und Funkenregen in der Farbe der Waffe.</summary>
        public void Celebrate(Color color)
        {
            _celebrate = CelebrateTime;
            _celebrateColor = color;
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                float delay = k * 0.35f;
                GetTree().CreateTimer(delay, processAlways: true).Timeout += () =>
                {
                    if (IsInstanceValid(this))
                        GameWorld.AddToWorld(this, Combat.AbilityEffect.Ring(GlobalPosition, 140f + 90f * k, color, 0.7f));
                };
            }
        }

        // Farben aus der Spielpalette
        private static readonly Color Outline   = new("1B051C");
        private static readonly Color Stone     = new("4E415B");   // Neutral_3
        private static readonly Color StoneDark = new("332039");   // Neutral_2
        private static readonly Color StoneLite = new("9D8B7D");   // Neutral_5
        private static readonly Color Iron      = new("332039");   // Neutral_2
        private static readonly Color Glow      = new("EA7105");   // Feuer_3
        private static readonly Color GlowHot   = new("FDCA3A");   // Bernstein_4

        public override void _Ready()
        {
            AddToGroup("legendary_forge");
            ZIndex = -5;

            _label = new Label
            {
                Text = _name, HorizontalAlignment = HorizontalAlignment.Center,
                Position = new Vector2(-200, -Radius - 46), Size = new Vector2(400, 24),
                ZIndex = 40, ZAsRelative = false,
            };
            UI.MenuStyle.StyleOutlined(_label, 16, GlowHot);
            AddChild(_label);

            _hint = new Label
            {
                Text = "Die Esse wartet auf die drei Bruchstücke einer legendären Waffe.",
                HorizontalAlignment = HorizontalAlignment.Center,
                Position = new Vector2(-260, -Radius - 22), Size = new Vector2(520, 20),
                ZIndex = 40, ZAsRelative = false, Visible = false,
            };
            UI.MenuStyle.StyleOutlined(_hint, 11, UI.MenuStyle.TextNormal);
            AddChild(_hint);

            // Bedienung wie ein Dorfgebäude (Fenster der Esse)
            _station = new Villages.VillageBuilding { BuildingKind = Villages.VillageBuilding.Kind.Esse, CustomTitle = _name };
            AddChild(_station);

            BuildArt();
        }

        // ─── Neue Weltgrafik: Esse, Pfeiler und Amboss als Sprites ────────

        private Node2D _art;   // y-sortiert bei den Figuren; null = alte Zeichnung

        private static readonly Vector2 HearthAt = new(0, -24), AnvilAt = new(0, 40);

        private static IEnumerable<Vector2> PillarSpots()
        {
            for (int i = 0; i < 4; i++)
                yield return Vector2.FromAngle(Mathf.Tau * i / 4f + Mathf.Pi / 4f) * (Radius - 34f);
        }

        private void BuildArt()
        {
            var hearth = World.PlaceArt.Get("Forge_Hearth");
            var pillar = World.PlaceArt.Get("Forge_Pillar");
            var anvil  = World.PlaceArt.Get("Forge_Anvil");
            if (hearth == null || pillar == null || anvil == null || GameWorld.Instance?.Entities == null) return;

            _art = new Node2D { Name = "ForgeArt", YSortEnabled = true };
            GameWorld.Instance.Entities.AddChild(_art);
            _art.GlobalPosition = GlobalPosition;

            // Schatten liegen auf der Plattform (Ebene −5), also darüber – mit frischer Bildschirmkopie
            var shadows = new Node2D { Name = "ForgeShadows", ZIndex = -4, ZAsRelative = false };
            shadows.AddChild(new BackBufferCopy { CopyMode = BackBufferCopy.CopyModeEnum.Viewport });
            AddChild(shadows);
            var body = new StaticBody2D { Name = "Solid", CollisionLayer = WorldArt.WorldArtLayer.SolidLayer, CollisionMask = 0 };
            AddChild(body);

            void Place(Villages.VillageDef def, Vector2 at, Shape2D shape, System.Action<Node2D> fx)
            {
                var s = Villages.VillageArt.MakeSprite(def, at);
                _art.AddChild(s);
                if (Villages.VillageArt.MakeShadow(def, at) is { } sh) shadows.AddChild(sh);
                if (shape != null)
                    body.AddChild(new CollisionShape2D { Shape = shape, Position = at - new Vector2(0, Villages.VillageArt.CollisionLift - 4f) });
                if (fx != null)
                {
                    // Effekte als Kind des Sprites: liegen darüber und sortieren mit ihm
                    var node = new Node2D { Position = new Vector2(0, Villages.VillageArt.SortLift) };
                    node.Draw += () => fx(node);
                    node.SetMeta("fx", true);
                    s.AddChild(node);
                }
            }

            Place(hearth, HearthAt, new RectangleShape2D { Size = new Vector2(92, 16) }, DrawHearthFx);
            int k = 0;
            foreach (var p in PillarSpots())
            {
                int idx = k++;
                Place(pillar, p, new CircleShape2D { Radius = 10f }, n => DrawPillarFx(n, idx));
            }
            Place(anvil, AnvilAt, new RectangleShape2D { Size = new Vector2(52, 12) }, null);
        }

        public override void _ExitTree()
        {
            if (_art != null && IsInstanceValid(_art)) _art.QueueFree();
        }

        /// <summary>Glut in der Essenmündung und Funken über dem Kamin (Ursprung = Fußpunkt der Esse).</summary>
        private void DrawHearthFx(Node2D n)
        {
            float flicker = 0.75f + 0.25f * Mathf.Sin(_time * 9f) * Mathf.Sin(_time * 5.3f);
            n.DrawRect(new Rect2(-28, -38, 56, 8), new Color(Glow, 0.45f * flicker));
            n.DrawRect(new Rect2(-18, -36, 36, 5), new Color(GlowHot, 0.55f * flicker));
            n.DrawCircle(new Vector2(0, -36), 34f, new Color(Glow, 0.08f * flicker));
            for (int i = 0; i < 5; i++)
            {
                float t = (_time * 0.8f + i * 0.21f) % 1f;
                Vector2 s = new(Mathf.Sin(i * 2.3f + _time) * 10f, -126f - t * 50f);
                n.DrawRect(new Rect2(s, new Vector2(3, 3)), new Color(GlowHot, 1f - t));
            }
        }

        /// <summary>Glutschale auf dem Pfeiler, langsam pulsierend.</summary>
        private void DrawPillarFx(Node2D n, int i)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(_time * 1.6f + i * 1.3f);
            n.DrawCircle(new Vector2(0, -47), 7f + 2f * pulse, new Color(Glow, 0.18f + 0.2f * pulse));
            n.DrawRect(new Rect2(-5, -50, 10, 5), new Color(GlowHot, 0.35f + 0.35f * pulse));
        }

        /// <summary>Hinweis je nach Rucksack: bereit zum Schmieden, Fortschritt oder die Grundregel.</summary>
        private static string HintText()
        {
            var lm = Legendary.LegendaryManager.Instance;
            if (lm == null) return "Die Esse wartet auf die drei Bruchstücke einer legendären Waffe.";
            var save = lm.GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            Legendary.Weapon best = null; int bestN = 0;
            foreach (var w in Legendary.LegendaryCatalog.Weapons)
            {
                if (save != null && save.HasWeapon(w.Id)) continue;
                int n = 0;
                foreach (var f in w.Fragments) if (lm.Bag.Contains(f.Id)) n++;
                if (n > bestN) { best = w; bestN = n; }
            }
            if (best == null) return "Die Esse wartet auf die drei Bruchstücke einer legendären Waffe.";
            return bestN == 3 ? $"Die Glut erkennt {best.Name}. Tritt an die Esse." : $"{best.Name}: {bestN} von 3 Bruchstücken im Rucksack.";
        }

        public override void _Process(double delta)
        {
            _time += (float)delta;
            if (_celebrate > 0f) _celebrate -= (float)delta;
            bool near = false;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && !p.IsDead && p.GlobalPosition.DistanceTo(GlobalPosition) < Radius + 120f) { near = true; break; }
            _hint.Visible = near;
            if (near) _hint.Text = HintText();
            QueueRedraw();
            if (_art != null && IsInstanceValid(_art))
                foreach (Node s in _art.GetChildren())
                    foreach (Node c in s.GetChildren())
                        if (c is Node2D fx && fx.HasMeta("fx")) fx.QueueRedraw();
        }

        public override void _Draw()
        {
            // Plattform
            DrawCircle(Vector2.Zero, Radius + 4f, Outline);
            DrawCircle(Vector2.Zero, Radius, StoneDark);
            DrawCircle(Vector2.Zero, Radius - 18f, Stone);

            // Runenring: glimmt langsam
            float pulse = 0.5f + 0.5f * Mathf.Sin(_time * 1.6f);
            for (int i = 0; i < 12; i++)
            {
                float a = Mathf.Tau * i / 12f + _time * 0.05f;
                Vector2 p = Vector2.FromAngle(a) * (Radius - 9f);
                var rune = new[] { p + new Vector2(0, -5), p + new Vector2(4, 0), p + new Vector2(0, 5), p + new Vector2(-4, 0) };
                DrawColoredPolygon(rune, new Color(Glow, 0.35f + 0.5f * pulse));
            }

            if (_art != null) { DrawCelebrate(); return; }

            // Steinpfeiler im Kreis
            for (int i = 0; i < 4; i++)
            {
                Vector2 p = Vector2.FromAngle(Mathf.Tau * i / 4f + Mathf.Pi / 4f) * (Radius - 34f);
                DrawRect(new Rect2(p + new Vector2(-11, -26), new Vector2(22, 34)), Outline);
                DrawRect(new Rect2(p + new Vector2(-9, -24), new Vector2(18, 30)), StoneLite);
                DrawRect(new Rect2(p + new Vector2(-9, -24), new Vector2(18, 6)), new Color(GlowHot, 0.25f + 0.35f * pulse));
            }

            // Esse (hinten) mit Glut
            var forge = new Rect2(-42, -70, 84, 46);
            DrawRect(forge.Grow(3f), Outline);
            DrawRect(forge, StoneDark);
            float flicker = 0.75f + 0.25f * Mathf.Sin(_time * 9f) * Mathf.Sin(_time * 5.3f);
            DrawRect(new Rect2(-30, -58, 60, 22), new Color(Glow, flicker));
            DrawRect(new Rect2(-20, -54, 40, 12), new Color(GlowHot, flicker));
            DrawCircle(new Vector2(0, -47), 40f, new Color(Glow, 0.10f * flicker));

            // Amboss (vorne)
            var top  = new[] { new Vector2(-46, 6), new Vector2(40, 6), new Vector2(54, 12), new Vector2(40, 18), new Vector2(-46, 18) };
            var foot = new Rect2(-22, 18, 44, 22);
            DrawRect(foot.Grow(3f), Outline);
            DrawColoredPolygon(new[] { top[0] + new Vector2(-3, -3), top[1] + new Vector2(0, -3), top[2] + new Vector2(4, 0), top[3] + new Vector2(0, 3), top[4] + new Vector2(-3, 3) }, Outline);
            DrawRect(foot, Iron);
            DrawColoredPolygon(top, new Color("6A657D"));
            DrawLine(top[0], top[1], StoneLite, 2f);

            DrawCelebrate();

            // Funken über der Esse
            for (int i = 0; i < 5; i++)
            {
                float t = (_time * 0.8f + i * 0.21f) % 1f;
                Vector2 s = new(Mathf.Sin(i * 2.3f + _time) * 14f, -64f - t * 50f);
                DrawRect(new Rect2(s, new Vector2(3, 3)), new Color(GlowHot, 1f - t));
            }
        }

        /// <summary>Schmiede-Effekt: Lichtsäule in der Farbe der Waffe.</summary>
        private void DrawCelebrate()
        {
            if (_celebrate > 0f)
            {
                float k = _celebrate / CelebrateTime;               // 1 → 0
                float a = Mathf.Min(1f, (1f - k) * 6f) * k;
                DrawRect(new Rect2(-34, -900, 68, 900), new Color(_celebrateColor, 0.22f * a));
                DrawRect(new Rect2(-14, -900, 28, 900), new Color(_celebrateColor, 0.45f * a));
                DrawRect(new Rect2(-4, -900, 8, 900), new Color(GlowHot, 0.7f * a));
                DrawCircle(new Vector2(0, -20), 90f * (1.2f - k), new Color(_celebrateColor, 0.25f * a));
                for (int i = 0; i < 18; i++)
                {
                    float t = ((1f - k) * 1.6f + i * 0.13f) % 1f;
                    Vector2 s = new(Mathf.Sin(i * 1.7f) * (30f + 80f * t), -30f - t * 260f);
                    DrawRect(new Rect2(s, new Vector2(3, 3)), new Color(i % 3 == 0 ? GlowHot : _celebrateColor, (1f - t) * a));
                }
            }
        }
    }
}
