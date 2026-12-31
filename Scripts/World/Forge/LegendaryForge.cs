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
    /// besonderen Orten: in einem Felskessel hoch oben in einem Gebirge, weit weg vom Start (Welten vor
    /// Generation 3 behalten ihre Plätze am Fuß von Gebirge, Vulkan oder Eisberg). Bei gleichem Seed
    /// immer an derselben Stelle.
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
            BiomeType.Volcano, BiomeType.HeroTomb, BiomeType.Island, BiomeType.DragonGraveyard, BiomeType.Shallows, BiomeType.Lava,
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
                    if (SiteAt(cell) is not Vector2 pos) continue;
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
                    if (SiteAt(new Vector2I(x, y)) is Vector2 site && site.DistanceSquaredTo(pos) < r * r) return true;
            return false;
        }

        /// <summary>Schmiede einer Zelle (deterministisch, gecacht) oder null.</summary>
        public Vector2? SiteAt(Vector2I cell)
        {
            if (_siteCache.TryGetValue(cell, out Vector2? site)) return site;
            var map = GameWorld.Instance?.Map;
            if (map == null) return null;
            return _siteCache[cell] = TryCandidate(map, cell, CellTiles * map.TileSizePx, out Vector2 p) ? p : null;
        }

        /// <summary>Alle Schmieden in einem Bereich.</summary>
        public void CollectSites(Rect2 area, List<Vector2> into)
        {
            var map = GameWorld.Instance?.Map;
            if (map == null) return;
            float cellPx = CellTiles * map.TileSizePx;
            for (int x = Mathf.FloorToInt(area.Position.X / cellPx); x <= Mathf.FloorToInt(area.End.X / cellPx); x++)
                for (int y = Mathf.FloorToInt(area.Position.Y / cellPx); y <= Mathf.FloorToInt(area.End.Y / cellPx); y++)
                    if (SiteAt(new Vector2I(x, y)) is Vector2 s && area.HasPoint(s)) into.Add(s);
        }

        private int CellHash(Vector2I cell) =>
            (int)((uint)(cell.X * 50331653) ^ (uint)(cell.Y * 12582917) ^ (uint)(_seed * 25165843) ^ 0x5F0E6Du);

        /// <summary>Erster passender Kandidatenpunkt einer Zelle (deterministisch).</summary>
        private bool TryCandidate(MapGenerator map, Vector2I cell, float cellPx, out Vector2 pos)
        {
            var rng = new RandomNumberGenerator { Seed = (ulong)(uint)CellHash(cell) };
            pos = Vector2.Zero;
            if (rng.Randf() > CellChance) return false;
            if (map.Basins != null) return TryRange(map, cell, cellPx, rng, out pos);
            if (map.Generation >= 3) return TryPeak(map, cell, cellPx, rng, out pos);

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

        /// <summary>Höchster von vielen Kandidatenpunkten – steht dort kein hohes Massiv, bekommt die Zelle keine Schmiede.</summary>
        private bool TryPeak(MapGenerator map, Vector2I cell, float cellPx, RandomNumberGenerator rng, out Vector2 pos)
        {
            pos = Vector2.Zero;
            var terrain = GameWorld.Instance?.Terrain;
            if (terrain == null) return false;
            float best = PeakMin;
            for (int attempt = 0; attempt < 160; attempt++)
            {
                var p = new Vector2((cell.X + rng.RandfRange(0.08f, 0.92f)) * cellPx, (cell.Y + rng.RandfRange(0.08f, 0.92f)) * cellPx);
                if (p.Length() < StartClearance) continue;
                var t = map.WorldToTile(p);
                if (map.NaturalBiome(t.X, t.Y) is not (BiomeType.Mountains or BiomeType.IceMountain)) continue;   // schnelle Vorprüfung
                float h = terrain.BaseHeight(p);
                if (h <= best) continue;
                if (map.GetBiomeAt(p) is not (BiomeType.Mountains or BiomeType.IceMountain)) continue;
                if (Villages.VillageManager.Instance?.IsVillageSite(p, 900f) == true) continue;
                if (Legendary.LegendaryManager.Instance?.IsLairSite(p, 900f) == true) continue;
                best = h; pos = p;
            }
            return best > PeakMin;
        }

        /// <summary>
        /// Ab Generation 4: nur mitten in einem großen Gebirgszug (vulkanisch oder vereist), an der höchsten freien Stelle
        /// der Zelle. Die Vorauswahl braucht nur die Formel der Landschaft; Flussgebiete werden erst für die besten Plätze geladen.
        /// </summary>
        private static bool TryRange(MapGenerator map, Vector2I cell, float cellPx, RandomNumberGenerator rng, out Vector2 pos)
        {
            pos = Vector2.Zero;
            var world = map.Basins.Store.World;
            float grid = Generation.BasinWorld.CellTiles * map.TileSizePx;
            var spots = new List<(float Height, Vector2 Pos)>();
            for (int attempt = 0; attempt < 160; attempt++)
            {
                var p = new Vector2((cell.X + rng.RandfRange(0.08f, 0.92f)) * cellPx, (cell.Y + rng.RandfRange(0.08f, 0.92f)) * cellPx);
                int x = Mathf.RoundToInt(p.X / grid), y = Mathf.RoundToInt(p.Y / grid);
                if (world.RangeMask(x, y, out _) < 0.75f) continue;
                float h = world.At(x, y).Height;
                if (h >= RangePeakMin) spots.Add((h, p));
            }
            spots.Sort((a, b) => b.Height.CompareTo(a.Height));
            foreach (var (_, p) in spots)
            {
                if (map.GetBiomeAt(p) is not (BiomeType.Mountains or BiomeType.IceMountain or BiomeType.Volcano)) continue;
                if (!Dry(map, p)) continue;
                if (Villages.VillageManager.Instance?.IsVillageSite(p, 900f) == true) continue;
                if (Legendary.LegendaryManager.Instance?.IsLairSite(p, 900f) == true) continue;
                pos = p;
                return true;
            }
            return false;
        }

        /// <summary>Weder Wasser noch Lava im Felskessel und vor seinem Ausgang im Süden.</summary>
        private static bool Dry(MapGenerator map, Vector2 p)
        {
            static bool Wet(BiomeType b) => b is BiomeType.Water or BiomeType.FrozenWater or BiomeType.Shallows or BiomeType.Lava or BiomeType.CooledLava;
            foreach (float r in new[] { 0f, 150f, 300f, 450f })
                for (int i = 0; i < 12; i++)
                    if (Wet(map.GetBiomeAt(p + Vector2.FromAngle(Mathf.Tau * i / 12f) * r))) return false;
            for (float d = 500f; d <= 900f; d += 100f)
                for (float s = -200f; s <= 200f; s += 100f)
                    if (Wet(map.GetBiomeAt(p + new Vector2(s, d)))) return false;
            return true;
        }

        /// <summary>Mindesthöhe im großen Gebirgszug: über den Hochebenen, die bei etwa 400 liegen.</summary>
        private const float RangePeakMin = 480f;

        /// <summary>So hoch muss das Massiv an der Stelle mindestens sein (TerrainMap.BaseHeight).</summary>
        private const float PeakMin = 260f;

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
    /// Eine Legendäre Schmiede: ein steinerner Zwergenkönig als Hochofen (sein Maul ist die Feuerstelle), davor eine
    /// Bodenplatte mit Lavarinne und Runen, links ein Blasebalg, rechts ein Amboss mit schwebendem Runenhammer.
    /// An der Esse (Aktiv-Taste) werden legendäre Waffen aus ihren drei Bruchstücken neu geschmiedet
    /// (Fenster: VillageUI, Gebäudeart Esse).
    ///
    /// Was sich bewegt: Feuer, Lava, Runen und Augen laufen im Shader (ForgeGlow, Leuchtmasken aus ForgeGen.cs).
    /// Der Blasebalg pumpt und facht das Feuer an, der Hammer schlägt mit Funken auf den Rohling, der Schlot raucht.
    /// Kommt eine Figur näher, öffnet der König die Augen und die Runen werden hell. Liegen alle drei Bruchstücke
    /// im Rucksack, leuchten Hammerzeichen und Krone in der Farbe der Waffe. Beim Schmieden schlägt der Hammer
    /// dreimal zu, dann steigt eine Lichtsäule auf.
    /// </summary>
    public partial class LegendaryForge : Node2D
    {
        /// <summary>Freigehaltener Platz bei der Standortsuche. Nicht ändern: Sonst rücken Schmieden in bestehenden Welten.</summary>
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
        private Label  _label, _hint;
        private Villages.VillageBuilding _station;

        // Farben aus der Spielpalette
        private static readonly Color Fire  = new("EA7105");   // Feuer_3
        private static readonly Color Amber = new("FDCA3A");   // Bernstein_4
        private static readonly Color Pale  = new("FFEC95");   // Bernstein_5

        // Aufbau: Fußpunkte relativ zur Mitte der Bodenplatte
        private static readonly Vector2 TitanAt = new(0, -28), AnvilAt = new(80, 6), BellowsAt = new(-82, -2);
        private static readonly Vector2 EmblemAt = new(0, 38);                       // Hammerzeichen im Boden (Bildpunkt)
        private static readonly Vector2 StrikeAt = new(-2, -38);                     // Rohling, relativ zum Fuß des Ambosses
        private const float ChimneyTop = 252f + 50f;                                 // Bildhöhe der Schlotöffnung über dem Fuß

        private const string DefaultHint = "Die Esse wartet auf die drei Bruchstücke einer legendären Waffe.";

        public override void _Ready()
        {
            AddToGroup("legendary_forge");
            ZIndex = -5;

            // Beschriftung unter der Bodenplatte, damit sie Krone und Schlot nicht verdeckt
            _label = MakeLabel(_name, 148f, 16, Amber);
            _hint  = MakeLabel(DefaultHint, 171f, 11, UI.MenuStyle.TextNormal);
            _hint.Visible = false;

            // Bedienung wie ein Dorfgebäude (Fenster der Esse)
            _station = new Villages.VillageBuilding { BuildingKind = Villages.VillageBuilding.Kind.Esse, CustomTitle = _name };
            AddChild(_station);

            BuildArt();
        }

        private Label MakeLabel(string text, float y, int size, Color color)
        {
            var l = new Label
            {
                Text = text, HorizontalAlignment = HorizontalAlignment.Center,
                Position = new Vector2(-260, y), Size = new Vector2(520, 24), ZIndex = 40, ZAsRelative = false,
            };
            UI.MenuStyle.StyleOutlined(l, size, color);
            AddChild(l);
            return l;
        }

        public override void _ExitTree()
        {
            if (_art != null && IsInstanceValid(_art)) _art.QueueFree();
        }

        // ─── Aufbau ───────────────────────────────────────────────────────

        private Node2D _art;                                    // y-sortiert bei den Figuren
        private Sprite2D _bellows, _hammer, _hammerGlow;
        private Node2D _smoke, _sparks, _light, _beam;
        private readonly List<ShaderMaterial> _glow = new();

        private void BuildArt()
        {
            var titan = World.PlaceArt.GetAlways("Forge_Titan");
            var floor = World.PlaceArt.GetAlways("Forge_Floor");
            var anvil = World.PlaceArt.GetAlways("Forge_RuneAnvil");
            var bellows = World.PlaceArt.GetAlways("Forge_Bellows");
            var hammer = World.PlaceArt.GetAlways("Forge_Hammer");
            if (titan == null || floor == null || anvil == null || bellows == null || hammer == null || GameWorld.Instance?.Entities == null)
            {
                GD.PushError("Legendäre Schmiede: Sprites fehlen (Tools/WorldArt/Export-PlaceSprites.ps1)");
                return;
            }

            var ground = Villages.VillageArt.MakeFlat(floor, Vector2.Zero);
            AddChild(ground);
            AddGlow(ground, floor);

            // Schatten liegen auf der Bodenplatte (Ebene −5), also darüber – mit frischer Bildschirmkopie
            var shadows = new Node2D { Name = "ForgeShadows", ZIndex = -4, ZAsRelative = false };
            shadows.AddChild(new BackBufferCopy { CopyMode = BackBufferCopy.CopyModeEnum.Viewport });
            AddChild(shadows);
            _light = Painter(this, Vector2.Zero, DrawLight);
            _light.ZIndex = -3; _light.ZAsRelative = false;
            _light.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
            _beam = Painter(this, EmblemAt, DrawBeam);
            _beam.ZIndex = 30; _beam.ZAsRelative = false;

            _art = new Node2D { Name = "ForgeArt", YSortEnabled = true };
            GameWorld.Instance.Entities.AddChild(_art);
            _art.GlobalPosition = GlobalPosition;
            var body = new StaticBody2D { Name = "Solid", CollisionLayer = WorldArt.WorldArtLayer.SolidLayer, CollisionMask = 0 };
            AddChild(body);

            // depth = Tiefe der Grundfläche hinter dem Fußpunkt
            Sprite2D Place(Villages.VillageDef def, Vector2 at, float width, float depth)
            {
                var s = Villages.VillageArt.MakeSprite(def, at);
                _art.AddChild(s);
                if (Villages.VillageArt.MakeShadow(def, at) is { } sh) shadows.AddChild(sh);
                body.AddChild(new CollisionShape2D
                {
                    Shape = new RectangleShape2D { Size = new Vector2(width, depth) },
                    Position = at - new Vector2(0f, depth * 0.5f + Villages.VillageArt.CollisionLift - 8f),
                });
                return s;
            }

            // Kinder eines Sprites liegen darüber und sortieren mit ihm; ihr Ursprung ist der Fußpunkt
            var foot = new Vector2(0f, Villages.VillageArt.SortLift);
            var king = Place(titan, TitanAt, 252f, 74f);
            AddGlow(king, titan);
            _smoke = Painter(king, foot - new Vector2(0f, ChimneyTop), DrawSmoke);

            _bellows = Place(bellows, BellowsAt, 62f, 16f);

            var block = Place(anvil, AnvilAt, 58f, 16f);
            AddGlow(block, anvil);
            _hammer = Villages.VillageArt.MakeFlat(hammer, foot + StrikeAt);
            block.AddChild(_hammer);
            _hammerGlow = AddGlow(_hammer, hammer);
            _sparks = Painter(block, foot + StrikeAt, DrawSparks);
        }

        private static Node2D Painter(Node parent, Vector2 at, System.Action<Node2D> draw)
        {
            var n = new Node2D { Position = at };
            n.Draw += () => draw(n);
            parent.AddChild(n);
            return n;
        }

        /// <summary>Legt die Leuchtmaske (Shader ForgeGlow) deckungsgleich über ein Sprite.</summary>
        private Sprite2D AddGlow(Sprite2D over, Villages.VillageDef def)
        {
            var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/ForgeGlow.gdshader") };
            var s = new Sprite2D
            {
                Texture = def.Fx, Hframes = over.Hframes, Centered = false, Offset = over.Offset,
                Material = mat, TextureFilter = TextureFilterEnum.Nearest,
            };
            over.AddChild(s);
            _glow.Add(mat);
            return s;
        }

        private void SetGlow(string name, Variant value) { foreach (var m in _glow) m.SetShaderParameter(name, value); }

        // ─── Bewegung ─────────────────────────────────────────────────────

        private float _time, _hintTimer;
        private bool  _near;
        private float _awake;                 // 0 … 1, folgt weich der Nähe einer Figur
        private Legendary.Weapon _readyFor;   // alle drei Bruchstücke im Rucksack
        private float _gust;                  // 0 … 1, Luftstoß des Blasebalgs
        private float _sinceStrike = 99f;     // Sekunden seit dem letzten Hammerschlag
        private float _forging = -1f;         // Sekunden seit Beginn des Schmiede-Effekts, −1 = aus
        private Color _forgeColor = Amber;

        private const float NearRange = Radius + 120f, AnimRange = 1500f;
        private const float HammerPeriod = 2.6f, BellowsPeriod = 2.6f, FirstBlow = 0.35f, BlowGap = 0.55f, ForgeTime = 4.6f;
        private const int   Blows = 3;

        /// <summary>Schmiede-Effekt: drei wuchtige Hammerschläge mit Druckwellen, dann eine Lichtsäule in der Farbe der Waffe.</summary>
        public void Celebrate(Color color)
        {
            _forging = 0f;
            _forgeColor = color;
        }

        public override void _Process(double delta)
        {
            float dt = (float)delta;
            _time += dt;

            float dist = float.MaxValue;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && !p.IsDead) dist = Mathf.Min(dist, p.GlobalPosition.DistanceTo(GlobalPosition));
            _near = dist < NearRange;
            _hint.Visible = _near;
            if (_near && (_hintTimer -= dt) <= 0f) { _hintTimer = 0.3f; _hint.Text = HintText(out _readyFor); }
            if (_art == null || (dist > AnimRange && _forging < 0f)) return;     // außer Sicht: alles steht

            _awake = Mathf.MoveToward(_awake, _near || _forging >= 0f ? 1f : 0f, dt * 1.1f);
            if (_forging >= 0f && (_forging += dt) > ForgeTime) _forging = -1f;

            MoveBellows();
            MoveHammer(dt);

            bool ready = _forging >= 0f || (_readyFor != null && _near);
            SetGlow("heat", 0.8f + 0.55f * _gust + (_forging >= 0f ? 0.45f : 0f));
            SetGlow("awake", _awake);
            SetGlow("ready", ready ? 1f : 0f);
            if (ready)
            {
                Color c = _forging >= 0f ? _forgeColor : _readyFor.Accent;
                SetGlow("ready_color", new Vector3(c.R, c.G, c.B));
            }
            SetGlow("work", 0.42f + 0.6f * Mathf.Exp(-_sinceStrike * 1.8f));

            _smoke.QueueRedraw(); _sparks.QueueRedraw(); _light.QueueRedraw(); _beam.QueueRedraw();
        }

        /// <summary>Blasebalg: kräftig zudrücken, langsam wieder Luft holen. Der Stoß facht das Feuer an.</summary>
        private void MoveBellows()
        {
            float t = Mathf.PosMod(_time, BellowsPeriod) / BellowsPeriod;
            const float push = 0.26f, hold = 0.36f;
            float closed = t < push ? Mathf.SmoothStep(0f, 1f, t / push) : t < hold ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (t - hold) / (1f - hold));
            _bellows.Frame = Mathf.Clamp(Mathf.RoundToInt(closed * (_bellows.Hframes - 1)), 0, _bellows.Hframes - 1);
            _gust = t < push ? Mathf.SmoothStep(0f, 1f, t / push) : Mathf.Exp(-(t - push) * 6f);
        }

        /// <summary>Runenhammer: schwebt, holt aus, schlägt zu. Beim Schmieden drei schnelle, schwere Schläge.</summary>
        private void MoveHammer(float dt)
        {
            // Zeit bis (−) und seit (+) dem nächstliegenden Schlag
            float phase;
            if (_forging >= 0f)
            {
                int blow = Mathf.Clamp(Mathf.RoundToInt((_forging - FirstBlow) / BlowGap), 0, Blows - 1);
                phase = _forging - FirstBlow - blow * BlowGap;
            }
            else phase = Mathf.PosMod(_time + 0.9f, HammerPeriod) - HammerPeriod * 0.5f;     // versetzt zum Blasebalg

            const float swing = 0.13f, rest = 0.10f, lift = 0.5f;
            float raised = phase < 0f ? Mathf.Clamp(-phase / swing, 0f, 1f)
                         : phase < rest ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp((phase - rest) / (_forging >= 0f ? 0.25f : lift), 0f, 1f));
            int last = _hammer.Hframes - 1;
            _hammer.Frame = _hammerGlow.Frame = Mathf.Clamp(last - Mathf.RoundToInt(raised * last), 0, last);
            _hammer.Position = new Vector2(0f, Villages.VillageArt.SortLift) + StrikeAt
                             + new Vector2(0f, raised > 0.99f ? Mathf.Round(-4f + 2.5f * Mathf.Sin(_time * 2.4f)) : Mathf.Round(-4f * raised));

            bool hit = phase >= 0f && phase - dt < 0f;
            _sinceStrike = hit ? 0f : _sinceStrike + dt;
            if (hit && _forging >= 0f)
                GameWorld.AddToWorld(this, Combat.AbilityEffect.Ring(GlobalPosition + EmblemAt, 110f + 260f * _forging, _forgeColor, 0.7f));
        }

        // ─── Gemalte Effekte ──────────────────────────────────────────────

        /// <summary>Feuerschein vor dem Maul, atmet mit dem Blasebalg; beim Hammerschlag blitzt es am Amboss.</summary>
        private void DrawLight(Node2D n)
        {
            float flicker = Mathf.Floor((0.8f + 0.12f * Mathf.Sin(_time * 9f) * Mathf.Sin(_time * 5.3f) + 0.5f * _gust) * 8f) / 8f;
            void Pool(Vector2 at, float r, float strength)
            {
                n.DrawSetTransform(at, 0f, new Vector2(1f, 0.6f));
                for (int i = 1; i <= 3; i++) n.DrawCircle(Vector2.Zero, r * i / 3f, new Color(Fire, strength));
            }
            Pool(TitanAt + new Vector2(0f, 14f), 105f, 0.075f * flicker);
            float flash = Mathf.Exp(-_sinceStrike * 9f);
            if (flash > 0.05f) Pool(AnvilAt, 62f, 0.12f * flash);
            n.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }

        /// <summary>Rauch und Glutfunken über dem Schlot (Ursprung = Schlotöffnung).</summary>
        private void DrawSmoke(Node2D n)
        {
            for (int i = 0; i < 8; i++)
            {
                float t = Mathf.PosMod(_time * 0.2f + i / 8f, 1f);
                var p = new Vector2(Mathf.Sin(t * 5f + i) * 12f * t + 26f * t * t, -10f - t * 190f);
                n.DrawCircle(p, 9f + 24f * t, new Color("4E415B", 0.26f * (1f - t) * Mathf.Min(1f, t * 8f)));   // Neutral_3
            }
            int count = _forging >= 0f ? 26 : 9;
            for (int i = 0; i < count; i++)
            {
                float speed = 0.42f + 0.05f * (i % 5), t = Mathf.PosMod(_time * speed + i * 0.381f, 1f);
                var p = new Vector2(Mathf.Sin(i * 2.3f + _time * 1.4f) * (8f + 16f * t) + 14f * t, 4f - t * (95f + 8f * (i % 7)));
                Dot(n, p, t > 0.75f ? 2f : 3f, t < 0.35f ? Pale : t < 0.7f ? Amber : Fire);
            }
        }

        /// <summary>Funken vom Amboss, fallen im Bogen (Ursprung = Rohling).</summary>
        private void DrawSparks(Node2D n)
        {
            bool heavy = _forging >= 0f;
            float life = heavy ? 0.75f : 0.5f;
            if (_sinceStrike > life) return;
            float t = _sinceStrike, k = t / life;
            for (int i = 0; i < (heavy ? 26 : 13); i++)
            {
                float a = -Mathf.Pi * (0.08f + 0.84f * Frac(i * 0.618f)), v = (heavy ? 150f : 95f) * (0.5f + 0.5f * Frac(i * 0.37f + 0.2f));
                var p = Vector2.FromAngle(a) * v * t + new Vector2(0f, 260f * t * t);
                if (k > 0.55f + 0.45f * Frac(i * 0.77f)) continue;
                Dot(n, p, k < 0.4f ? 3f : 2f, heavy && i % 2 == 0 ? _forgeColor : k < 0.3f ? Pale : k < 0.65f ? Amber : Fire);
            }
        }

        /// <summary>Lichtsäule über dem Hammerzeichen, sobald der letzte Schlag gefallen ist.</summary>
        private void DrawBeam(Node2D n)
        {
            float t = _forging - FirstBlow - (Blows - 1) * BlowGap;
            if (_forging < 0f || t < 0f) return;
            float k = t / (ForgeTime - FirstBlow - (Blows - 1) * BlowGap);          // 0 → 1
            float a = Mathf.Min(1f, t * 7f) * (1f - k * k);
            float w = Mathf.Round((1f - 0.7f * k) * 38f + 2f * Mathf.Sin(_time * 22f));
            n.DrawRect(new Rect2(-w, -900, 2 * w, 900), new Color(_forgeColor, 0.20f * a));
            n.DrawRect(new Rect2(-w * 0.5f, -900, w, 900), new Color(_forgeColor, 0.42f * a));
            n.DrawRect(new Rect2(-w * 0.14f, -900, w * 0.28f, 900), new Color(Pale, 0.8f * a));
            n.DrawSetTransform(Vector2.Zero, 0f, new Vector2(1f, 0.55f));
            n.DrawCircle(Vector2.Zero, w * 1.9f, new Color(_forgeColor, 0.25f * a));
            n.DrawCircle(Vector2.Zero, w * 1.1f, new Color(Pale, 0.35f * a));
            n.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            for (int i = 0; i < 24; i++)
            {
                float s = Frac(t * 0.55f + i * 0.13f), turn = i * 1.7f + t * 2.4f;
                Dot(n, new Vector2(Mathf.Cos(turn) * (26f + 60f * s), Mathf.Sin(turn) * 12f - s * 300f), 3f, new Color(i % 3 == 0 ? Pale : _forgeColor, (1f - s) * a));
            }
        }

        private static float Frac(float x) => x - Mathf.Floor(x);

        private static void Dot(Node2D n, Vector2 p, float size, Color c) => n.DrawRect(new Rect2(p.Round(), new Vector2(size, size)), c);

        /// <summary>Hinweis je nach Rucksack: bereit zum Schmieden, Fortschritt oder die Grundregel.</summary>
        private static string HintText(out Legendary.Weapon ready)
        {
            ready = null;
            var lm = Legendary.LegendaryManager.Instance;
            if (lm == null) return DefaultHint;
            var save = lm.GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            Legendary.Weapon best = null; int bestN = 0;
            foreach (var w in Legendary.LegendaryCatalog.Weapons)
            {
                if (save != null && save.HasWeapon(w.Id)) continue;
                int n = 0;
                foreach (var f in w.Fragments) if (lm.Bag.Contains(f.Id)) n++;
                if (n > bestN) { best = w; bestN = n; }
            }
            if (best == null) return DefaultHint;
            if (bestN == 3) { ready = best; return $"Die Glut erkennt {best.Name}. Tritt an die Esse."; }
            return $"{best.Name}: {bestN} von 3 Bruchstücken im Rucksack.";
        }
    }
}
