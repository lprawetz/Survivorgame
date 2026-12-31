using Godot;
using System.Collections.Generic;
using SurvivorGame.Combat;
using SurvivorGame.Equipment;

namespace SurvivorGame.Poi
{
    /// <summary>
    /// Kleine Fundorte in der Welt, deterministisch aus dem Seed verteilt (wie Dörfer und Schmieden):
    ///
    ///   Caches  – Verstecke unter einem Stein oder an einem Baum, dezent markiert (eingeritztes
    ///             Zeichen, bei wertvollen ein kurzes Glitzern). Drei Wertstufen: Versteck, Vorrat,
    ///             Schatz. Durchsuchen gibt Gold, Materialien und mit einer Chance Gegenstände.
    ///             Weiter draußen sind die wertvollen häufiger.
    ///   Türme   – Wachtürme, Aussichtspunkte (bei Bergen) und Leuchttürme (an der Küste). Wer
    ///             hinaufsteigt, deckt die Karte im Umkreis auf (Leuchtturm am weitesten).
    ///
    /// Geöffnete Caches und benutzte Türme gelten für die laufende Runde (Spielstand der Runde);
    /// in der nächsten Runde sind die Caches wieder gefüllt. Aufgedecktes bleibt wie sonst nur
    /// nach einem Sieg erhalten.
    /// </summary>
    public partial class PoiManager : Node
    {
        [Export] public int   CacheCellTiles { get; set; } = 22;   // ≈ 1400 px
        [Export] public float CacheChance    { get; set; } = 0.5f;
        [Export] public int   TowerCellTiles { get; set; } = 64;   // ≈ 4100 px
        [Export] public float TowerChance    { get; set; } = 0.6f;
        [Export] public float LoadRange      { get; set; } = 2600f;
        [Export] public float UnloadRange    { get; set; } = 4200f;

        public static PoiManager Instance { get; private set; }

        private readonly Dictionary<Vector2I, LootCache> _caches = new();
        private readonly Dictionary<Vector2I, Watchtower> _towers = new();
        private readonly HashSet<Vector2I> _openedCaches = new();
        private readonly HashSet<Vector2I> _usedTowers   = new();
        private float _scanTimer;
        private int   _seed;

        private static readonly BiomeType[] Blocked =
        {
            BiomeType.Water, BiomeType.FrozenWater, BiomeType.Mountains, BiomeType.IceMountain,
            BiomeType.Volcano, BiomeType.HeroTomb, BiomeType.Shallows, BiomeType.Lava,
        };
        private static readonly BiomeType[] TreeBiomes = { BiomeType.Forest, BiomeType.Meadow, BiomeType.WetMeadow, BiomeType.Highland, BiomeType.Swamp };
        private static readonly BiomeType[] WaterBiomes = { BiomeType.Water, BiomeType.FrozenWater };
        private static readonly BiomeType[] HighBiomes = { BiomeType.Mountains, BiomeType.IceMountain, BiomeType.Highland };

        public override void _EnterTree() => Instance = this;
        public override void _ExitTree() { if (Instance == this) Instance = null; }

        public override void _Ready()
        {
            _seed = GetNodeOrNull<Core.SaveSystem>("/root/SaveSystem")?.WorldSeed ?? 1;
        }

        public override void _Process(double delta)
        {
            _scanTimer -= (float)delta;
            if (_scanTimer > 0f) return;
            _scanTimer = 0.5f;
            Scan();
        }

        public bool IsCacheOpened(Vector2I cell) => _openedCaches.Contains(cell);
        public bool IsTowerUsed(Vector2I cell)   => _usedTowers.Contains(cell);
        internal void MarkCacheOpened(Vector2I cell) => _openedCaches.Add(cell);
        internal void MarkTowerUsed(Vector2I cell)   => _usedTowers.Add(cell);

        // ─── Platzierung ──────────────────────────────────────────────────

        private void Scan()
        {
            var map = GameWorld.Instance?.Map;
            if (map == null) return;
            var players = new List<Vector2>();
            foreach (Node n in GetTree().GetNodesInGroup("player"))
                if (n is Player p && !p.IsDead) players.Add(p.GlobalPosition);
            if (players.Count == 0) return;

            ScanCells(map, players, CacheCellTiles * map.TileSizePx, _caches, TryCache);
            ScanCells(map, players, TowerCellTiles * map.TileSizePx, _towers, TryTower);
            RecordTowers(map);
        }

        /// <summary>
        /// Türme, deren Platz auf der Karte aufgedeckt ist, kommen in den WorldAtlas – so erscheinen
        /// sie auch auf dem Kartenbildschirm (nach einem Sieg dauerhaft, wie alles Entdeckte).
        /// </summary>
        private void RecordTowers(MapGenerator map)
        {
            var world = GameWorld.Instance;
            if (world?.Fog == null || world.Atlas == null) return;
            foreach (var (cell, tower) in _towers)
            {
                if (tower == null || !IsInstanceValid(tower) || world.Atlas.FindTower(cell) != null) continue;
                if (world.Fog.IsRevealed(map.WorldToTile(tower.GlobalPosition)))
                    world.Atlas.AddTower(cell, tower.GlobalPosition, Watchtower.KindName(tower.Kind));
            }
        }

        private delegate T Factory<T>(MapGenerator map, Vector2I cell, float cellPx) where T : Node2D;

        private void ScanCells<T>(MapGenerator map, List<Vector2> players, float cellPx, Dictionary<Vector2I, T> loaded, Factory<T> make) where T : Node2D
        {
            var wanted = new HashSet<Vector2I>();
            int reach = Mathf.CeilToInt(LoadRange / cellPx);
            foreach (var p in players)
            {
                int cx = Mathf.FloorToInt(p.X / cellPx), cy = Mathf.FloorToInt(p.Y / cellPx);
                for (int x = cx - reach; x <= cx + reach; x++)
                    for (int y = cy - reach; y <= cy + reach; y++)
                        wanted.Add(new Vector2I(x, y));
            }
            foreach (var cell in wanted)
            {
                if (loaded.ContainsKey(cell)) continue;
                loaded[cell] = null; // auch „kein Fund“ merken, damit nicht jede Runde neu gerechnet wird
                var node = make(map, cell, cellPx);
                if (node == null) continue;
                bool near = false;
                foreach (var p in players) if (p.DistanceTo(node.GlobalPosition) < LoadRange) { near = true; break; }
                if (!near) { node.QueueFree(); loaded.Remove(cell); continue; }
                GameWorld.Instance.Entities.AddChild(node); // y-sortiert mit den Figuren (Türme sind hoch)
                loaded[cell] = node;
            }
            foreach (var (cell, node) in new List<KeyValuePair<Vector2I, T>>(loaded))
            {
                Vector2 c = new Vector2(cell.X + 0.5f, cell.Y + 0.5f) * cellPx;
                bool keep = false;
                foreach (var p in players) if (p.DistanceTo(node != null && IsInstanceValid(node) ? node.GlobalPosition : c) < UnloadRange) { keep = true; break; }
                if (keep) continue;
                if (node != null && IsInstanceValid(node)) node.QueueFree();
                loaded.Remove(cell);
            }
        }

        private RandomNumberGenerator CellRng(Vector2I cell, uint salt) => new()
        {
            Seed = (ulong)((uint)(cell.X * 2654435761u) ^ (uint)(cell.Y * 40503u) ^ (uint)(_seed * 2246822519u) ^ salt),
        };

        private static bool IsBlocked(BiomeType b) => System.Array.IndexOf(Blocked, b) >= 0;

        /// <summary>Weder Dorf noch Legendäre Schmiede in der Nähe.</summary>
        private static bool IsFree(Vector2 pos, float margin)
        {
            if (Villages.VillageManager.Instance?.IsVillageSite(pos, margin) == true) return false;
            if (GameWorld.Instance?.Forges?.IsForgeSite(pos, margin) == true) return false;
            return pos.Length() > 600f; // nicht direkt am Weltstart
        }

        private struct CacheSpot { public Vector2 Pos; public CacheTier Tier; public bool AtTree; public BiomeType Biome; public int Variant; }
        private struct TowerSpot { public Vector2 Pos; public TowerKind Kind; }

        private readonly Dictionary<Vector2I, CacheSpot?> _cacheSpots = new();
        private readonly Dictionary<Vector2I, TowerSpot?> _towerSpots = new();

        /// <summary>Insel ohne Steg und Fähre oder Grabinsel: kein Platz für Verstecke und Türme.</summary>
        private static bool Unreachable(MapGenerator map, Vector2 pos) =>
            map.NearForcedTomb(map.WorldToTile(pos), 4) || Tombs.IslandManager.Instance?.IsUnreachableIsland(pos) == true;

        private CacheSpot? FindCache(MapGenerator map, Vector2I cell, float cellPx)
        {
            if (_cacheSpots.TryGetValue(cell, out var known)) return known;
            CacheSpot? result = null;
            var rng = CellRng(cell, 0xC0FFEEu);
            if (rng.Randf() <= CacheChance)
                for (int attempt = 0; attempt < 6; attempt++)
                {
                    var pos = new Vector2((cell.X + rng.RandfRange(0.1f, 0.9f)) * cellPx, (cell.Y + rng.RandfRange(0.1f, 0.9f)) * cellPx);
                    var biome = map.GetBiomeAt(pos);
                    if (IsBlocked(biome) || !IsFree(pos, 120f) || Unreachable(map, pos)) continue;

                    // Wertstufe: weiter draußen sind die wertvollen häufiger
                    float tiles = pos.Length() / map.TileSizePx;
                    int wPlain = tiles > 1500 ? 35 : tiles > 800 ? 50 : 70;
                    int wGood  = tiles > 1500 ? 45 : tiles > 800 ? 38 : 25;
                    int roll = rng.RandiRange(0, 99);
                    var tier = roll < wPlain ? CacheTier.Versteck : roll < wPlain + wGood ? CacheTier.Vorrat : CacheTier.Schatz;
                    bool tree = System.Array.IndexOf(TreeBiomes, biome) >= 0 && rng.Randf() < 0.55f;
                    result = new CacheSpot { Pos = pos, Tier = tier, AtTree = tree, Biome = biome, Variant = (int)rng.Randi() };
                    break;
                }
            _cacheSpots[cell] = result;
            return result;
        }

        private TowerSpot? FindTower(MapGenerator map, Vector2I cell, float cellPx)
        {
            if (_towerSpots.TryGetValue(cell, out var known)) return known;
            TowerSpot? result = null;
            var rng = CellRng(cell, 0x70E3u);
            if (rng.Randf() <= TowerChance)
                for (int attempt = 0; attempt < 10; attempt++)
                {
                    var pos = new Vector2((cell.X + rng.RandfRange(0.15f, 0.85f)) * cellPx, (cell.Y + rng.RandfRange(0.15f, 0.85f)) * cellPx);
                    if (IsBlocked(map.GetBiomeAt(pos)) || !IsFree(pos, 260f) || Unreachable(map, pos)) continue;

                    // Art nach Umgebung: Wasser nah → Leuchtturm, Berge nah → Aussichtspunkt, sonst Wachturm
                    bool coast = false, high = false;
                    for (int i = 0; i < 12; i++)
                        for (float d = 180f; d <= 540f; d += 180f)
                        {
                            var b = map.GetBiomeAt(pos + Vector2.FromAngle(Mathf.Tau * i / 12f) * d);
                            if (System.Array.IndexOf(WaterBiomes, b) >= 0) coast = true;
                            else if (System.Array.IndexOf(HighBiomes, b) >= 0) high = true;
                        }
                    result = new TowerSpot { Pos = pos, Kind = coast ? TowerKind.Leuchtturm : high ? TowerKind.Aussichtspunkt : TowerKind.Wachturm };
                    break;
                }
            _towerSpots[cell] = result;
            return result;
        }

        private LootCache TryCache(MapGenerator map, Vector2I cell, float cellPx)
        {
            if (FindCache(map, cell, cellPx) is not CacheSpot c) return null;
            return new LootCache { Cell = cell, Tier = c.Tier, AtTree = c.AtTree, Biome = c.Biome, VariantSeed = c.Variant, GlobalPosition = c.Pos };
        }

        private Watchtower TryTower(MapGenerator map, Vector2I cell, float cellPx)
        {
            if (FindTower(map, cell, cellPx) is not TowerSpot t) return null;
            return new Watchtower { Cell = cell, Kind = t.Kind, GlobalPosition = t.Pos };
        }

        /// <summary>Alle Verstecke und Türme in einem Bereich als Kreise (x, y, Radius).</summary>
        public void CollectSites(Rect2 area, List<Vector3> into)
        {
            var map = GameWorld.Instance?.Map;
            if (map == null) return;
            float cp = CacheCellTiles * map.TileSizePx, tp = TowerCellTiles * map.TileSizePx;
            for (int x = Mathf.FloorToInt(area.Position.X / cp); x <= Mathf.FloorToInt(area.End.X / cp); x++)
                for (int y = Mathf.FloorToInt(area.Position.Y / cp); y <= Mathf.FloorToInt(area.End.Y / cp); y++)
                    if (FindCache(map, new Vector2I(x, y), cp) is CacheSpot c) into.Add(new Vector3(c.Pos.X, c.Pos.Y, 60f));
            for (int x = Mathf.FloorToInt(area.Position.X / tp); x <= Mathf.FloorToInt(area.End.X / tp); x++)
                for (int y = Mathf.FloorToInt(area.Position.Y / tp); y <= Mathf.FloorToInt(area.End.Y / tp); y++)
                    if (FindTower(map, new Vector2I(x, y), tp) is TowerSpot t) into.Add(new Vector3(t.Pos.X, t.Pos.Y, 110f));
        }

        /// <summary>true, wenn hier ein Cache oder Turm steht (auch wenn er noch nicht geladen ist) – z. B. damit dort kein Baum wächst.</summary>
        public bool IsPoiSite(Vector2 pos, float margin)
        {
            var map = GameWorld.Instance?.Map;
            if (map == null) return false;
            float cp = CacheCellTiles * map.TileSizePx, tp = TowerCellTiles * map.TileSizePx;
            int cx = Mathf.FloorToInt(pos.X / cp), cy = Mathf.FloorToInt(pos.Y / cp);
            for (int x = cx - 1; x <= cx + 1; x++)
                for (int y = cy - 1; y <= cy + 1; y++)
                    if (FindCache(map, new Vector2I(x, y), cp) is CacheSpot c && c.Pos.DistanceTo(pos) < 40f + margin) return true;
            int tx = Mathf.FloorToInt(pos.X / tp), ty = Mathf.FloorToInt(pos.Y / tp);
            for (int x = tx - 1; x <= tx + 1; x++)
                for (int y = ty - 1; y <= ty + 1; y++)
                    if (FindTower(map, new Vector2I(x, y), tp) is TowerSpot t && t.Pos.DistanceTo(pos) < 90f + margin) return true;
            return false;
        }

        // ─── Spielstand der Runde ─────────────────────────────────────────

        public Godot.Collections.Dictionary CaptureState()
        {
            static Godot.Collections.Array Pack(HashSet<Vector2I> set)
            {
                var a = new Godot.Collections.Array();
                foreach (var c in set) { a.Add(c.X); a.Add(c.Y); }
                return a;
            }
            return new Godot.Collections.Dictionary { ["caches"] = Pack(_openedCaches), ["towers"] = Pack(_usedTowers) };
        }

        public void RestoreState(Godot.Collections.Dictionary d)
        {
            static void Unpack(Godot.Collections.Dictionary d, string key, HashSet<Vector2I> set)
            {
                set.Clear();
                if (d == null || !d.TryGetValue(key, out Variant v) || v.VariantType != Variant.Type.Array) return;
                var a = v.AsGodotArray();
                for (int i = 0; i + 1 < a.Count; i += 2) set.Add(new Vector2I(a[i].AsInt32(), a[i + 1].AsInt32()));
            }
            Unpack(d, "caches", _openedCaches);
            Unpack(d, "towers", _usedTowers);
            foreach (var c in _caches.Values) if (c != null && IsInstanceValid(c)) c.QueueRedraw();
            foreach (var t in _towers.Values) if (t != null && IsInstanceValid(t)) t.QueueRedraw();
        }
    }

    public enum CacheTier { Versteck, Vorrat, Schatz }
    public enum TowerKind { Wachturm, Aussichtspunkt, Leuchtturm }

    /// <summary>Etwas, das man mit der Aktiv-Taste benutzt (Cache, Turm). Zeigt einen Hinweis in Reichweite.</summary>
    public partial class WorldInteractable : Area2D
    {
        protected readonly List<Player> InRange = new();
        private Label _prompt;

        protected virtual float  InteractRadius => 64f;
        protected virtual string PromptText     => "[Aktiv-Taste] Benutzen";
        protected virtual bool   CanInteract    => true;
        protected virtual void   Interact(Player p) { }

        public override void _Ready()
        {
            CollisionLayer = 16; // interactable
            CollisionMask  = 1;  // player_body
            Monitorable    = false;
            AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = InteractRadius } });
            BodyEntered += b => { if (b is Player p && !InRange.Contains(p)) { InRange.Add(p); UpdatePrompt(); } };
            BodyExited  += b => { if (b is Player p) { InRange.Remove(p); if (p.NearbyInteractable == this) p.NearbyInteractable = null; UpdatePrompt(); } };

            _prompt = new Label { HorizontalAlignment = HorizontalAlignment.Center, Position = new Vector2(-100, -InteractRadius - 40), Size = new Vector2(200, 20), Visible = false };
            _prompt.AddThemeFontSizeOverride("font_size", 12);
            _prompt.AddThemeConstantOverride("outline_size", 4);
            _prompt.AddThemeColorOverride("font_outline_color", UI.MenuStyle.Outline);
            _prompt.AddThemeColorOverride("font_color", UI.MenuStyle.Accent);
            AddChild(_prompt);
        }

        protected void UpdatePrompt()
        {
            _prompt.Text = PromptText;
            bool show = CanInteract && InRange.Count > 0;
            _prompt.Visible = show;
            foreach (var p in InRange)
                if (IsInstanceValid(p)) p.NearbyInteractable = show ? this : (p.NearbyInteractable == this ? null : p.NearbyInteractable);
        }

        public override void _Process(double delta)
        {
            if (!CanInteract || InRange.Count == 0) return;
            var input = PlayerInputManager.Instance;
            if (input == null) return;
            foreach (var p in InRange)
                if (IsInstanceValid(p) && !p.IsDead && (p.NearbyItem == null || !IsInstanceValid(p.NearbyItem)) && input.IsActiveAbilityJustPressed(p.PlayerIndex))
                {
                    Interact(p);
                    UpdatePrompt();
                    break;
                }
        }

        public override void _ExitTree()
        {
            foreach (var p in InRange)
                if (IsInstanceValid(p) && p.NearbyInteractable == this) p.NearbyInteractable = null;
            InRange.Clear();
        }

        protected static readonly Color Outline = new("1B051C");
    }

    /// <summary>Versteck unter einem Stein oder an einem Baum.</summary>
    public partial class LootCache : WorldInteractable
    {
        public Vector2I  Cell        { get; set; }
        public CacheTier Tier        { get; set; }
        public bool      AtTree      { get; set; }
        public BiomeType Biome       { get; set; }
        public int       VariantSeed { get; set; }

        private float _time;
        private bool Opened => PoiManager.Instance?.IsCacheOpened(Cell) ?? false;

        protected override float  InteractRadius => 58f;
        protected override string PromptText     => "[Aktiv-Taste] Durchsuchen";
        protected override bool   CanInteract    => !Opened;

        public static string TierName(CacheTier t) => t switch
        {
            CacheTier.Versteck => "Versteck",
            CacheTier.Vorrat   => "Vorrat",
            _                  => "Schatz",
        };

        public override void _Process(double delta)
        {
            base._Process(delta);
            if (Opened || Tier == CacheTier.Versteck) return;
            _time += (float)delta;
            QueueRedraw(); // Glitzern
        }

        protected override void Interact(Player p)
        {
            if (Opened) return;
            PoiManager.Instance?.MarkCacheOpened(Cell);
            var lines = CacheLoot.Give(p, Tier, Biome, this);
            for (int i = 0; i < lines.Count; i++)
                FloatingText.Spawn(this, GlobalPosition + new Vector2(0, -40 - 22 * i), lines[i].Text, lines[i].Color);
            QueueRedraw();
        }

        // ─── Grafik (Palette, Licht von oben links) ───────────────────────

        private static readonly Color Stone1 = new("4E415B"), Stone2 = new("6A657D"), Stone3 = new("9D8B7D");
        private static readonly Color Wood1 = new("5F3029"), Wood2 = new("814530"), Wood3 = new("9F5F3A");
        private static readonly Color Leaf1 = new("03532F"), Leaf2 = new("116E25"), Leaf3 = new("428116");
        private static readonly Color Dark  = new("221810");
        private static readonly Color Mark  = new("C9BCA7"), Gold = new("FDCA3A"), GoldHi = new("FFEC95");

        public override void _Draw()
        {
            bool opened = Opened;
            if (AtTree) DrawTreeCache(opened); else DrawStoneCache(opened);

            // Dezentes Glitzern bei Vorrat/Schatz (kein Pfeil, nur ein kurzes Aufblitzen)
            if (opened || Tier == CacheTier.Versteck) return;
            float period = Tier == CacheTier.Schatz ? 2.2f : 3.4f;
            float t = Mathf.PosMod(_time + (VariantSeed & 255) / 100f, period);
            if (t > 0.35f) return;
            float k = Mathf.Sin(t / 0.35f * Mathf.Pi);
            Vector2 c = AtTree ? new Vector2(4, -34) : new Vector2(6, -12);
            float s = 2f + 4f * k;
            Color g = new(GoldHi, k);
            DrawLine(c + new Vector2(-s, 0), c + new Vector2(s, 0), g, 1f);
            DrawLine(c + new Vector2(0, -s), c + new Vector2(0, s), g, 1f);
        }

        private void DrawStoneCache(bool opened)
        {
            // Bodenschatten
            DrawColoredPolygon(Ellipse(new Vector2(4, 2), 26, 7), new Color(0.04f, 0.03f, 0.06f, 0.35f));
            if (opened)
            {
                // Stein zur Seite gerollt, leere Mulde sichtbar
                DrawColoredPolygon(Ellipse(new Vector2(-4, -2), 14, 6), Dark);
                DrawStone(new Vector2(18, -4), 0.75f);
                return;
            }
            DrawStone(new Vector2(0, -4), 1f);
            // Eingeritztes Zeichen (Kreuz), bei Schatz in Gold gefasst
            Color m = Tier == CacheTier.Schatz ? Gold : Mark;
            DrawLine(new Vector2(-4, -16), new Vector2(4, -8), m, 2f);
            DrawLine(new Vector2(4, -16), new Vector2(-4, -8), m, 2f);
            if (Tier != CacheTier.Versteck) DrawCircle(new Vector2(-14, 0), 2.5f, Tier == CacheTier.Schatz ? Gold : Wood3); // Ecke einer Kiste lugt hervor
        }

        private void DrawStone(Vector2 at, float scale)
        {
            DrawColoredPolygon(Ellipse(at, 22 * scale + 2, 15 * scale + 2), Outline);
            DrawColoredPolygon(Ellipse(at, 22 * scale, 15 * scale), Stone1);
            DrawColoredPolygon(Ellipse(at + new Vector2(-3, -3) * scale, 17 * scale, 11 * scale), Stone2);
            DrawColoredPolygon(Ellipse(at + new Vector2(-7, -7) * scale, 8 * scale, 4 * scale), Stone3);
        }

        private void DrawTreeCache(bool opened)
        {
            DrawColoredPolygon(Ellipse(new Vector2(10, 2), 34, 9), new Color(0.04f, 0.03f, 0.06f, 0.35f));
            // Alter Stumpf mit Astloch
            var trunk = new[] { new Vector2(-16, 0), new Vector2(-14, -40), new Vector2(-8, -48), new Vector2(10, -48), new Vector2(15, -38), new Vector2(17, 0) };
            DrawColoredPolygon(Grow(trunk, 2f), Outline);
            DrawColoredPolygon(trunk, Wood1);
            DrawColoredPolygon(new[] { new Vector2(-12, 0), new Vector2(-11, -40), new Vector2(-6, -46), new Vector2(2, -46), new Vector2(2, 0) }, Wood2);
            DrawLine(new Vector2(-8, -44), new Vector2(-9, -4), Wood3, 2f);
            // Wurzeln
            DrawLine(new Vector2(-16, -2), new Vector2(-26, 4), Wood1, 4f);
            DrawLine(new Vector2(17, -2), new Vector2(28, 3), Wood1, 4f);
            // Moos oben
            DrawColoredPolygon(Ellipse(new Vector2(0, -48), 14, 5), Leaf1);
            DrawColoredPolygon(Ellipse(new Vector2(-3, -50), 9, 3), Leaf2);
            DrawCircle(new Vector2(-6, -51), 1.5f, Leaf3);
            // Astloch (dunkel) – gefüllt oder leer
            DrawColoredPolygon(Ellipse(new Vector2(3, -26), 6, 8), Dark);
            if (!opened)
            {
                DrawCircle(new Vector2(3, -24), 2.5f, Tier == CacheTier.Schatz ? Gold : Tier == CacheTier.Vorrat ? Wood3 : Stone2);
                // Kerben in der Rinde als Markierung
                Color m = Tier == CacheTier.Schatz ? Gold : Mark;
                DrawLine(new Vector2(-8, -18), new Vector2(-2, -14), m, 1.5f);
                DrawLine(new Vector2(-8, -13), new Vector2(-2, -9), m, 1.5f);
            }
        }

        private static Vector2[] Ellipse(Vector2 c, float rx, float ry, int n = 14)
        {
            var pts = new Vector2[n];
            for (int i = 0; i < n; i++) pts[i] = c + new Vector2(Mathf.Cos(Mathf.Tau * i / n) * rx, Mathf.Sin(Mathf.Tau * i / n) * ry);
            return pts;
        }

        private static Vector2[] Grow(Vector2[] poly, float by)
        {
            Vector2 c = Vector2.Zero; foreach (var p in poly) c += p; c /= poly.Length;
            var r = new Vector2[poly.Length];
            for (int i = 0; i < poly.Length; i++) r[i] = poly[i] + (poly[i] - c).Normalized() * by;
            return r;
        }
    }

    /// <summary>Beute eines Caches. Bekommt der Spieler, der ihn durchsucht.</summary>
    public static class CacheLoot
    {
        private static readonly RandomNumberGenerator Rng = new();
        static CacheLoot() => Rng.Randomize();

        public readonly struct Line
        {
            public readonly string Text; public readonly Color Color;
            public Line(string text, Color color) { Text = text; Color = color; }
        }

        public static List<Line> Give(Player p, CacheTier tier, BiomeType biome, Node2D source = null)
        {
            var lines = new List<Line>();
            var economy = GameWorld.Instance?.Experience;
            if (economy == null) return lines;

            // Gold
            int gold = tier switch
            {
                CacheTier.Versteck => Rng.RandiRange(20, 50),
                CacheTier.Vorrat   => Rng.RandiRange(60, 120),
                _                  => Rng.RandiRange(150, 300),
            };
            economy.AddGold(p.PlayerIndex, gold);
            lines.Add(new Line($"+{gold} Gold", new Color("FFCC44")));

            // Materialien: meist das der Gegend, manchmal ein anderes
            int mats = tier switch
            {
                CacheTier.Versteck => Rng.Randf() < 0.35f ? 1 : 0,
                CacheTier.Vorrat   => Rng.RandiRange(1, 2),
                _                  => Rng.RandiRange(2, 3),
            };
            if (mats > 0)
            {
                var all = MaterialCatalog.Base; // veredeltes Material gibt es nur beim Schmied
                var m = Rng.Randf() < 0.7f ? MaterialCatalog.ForBiome(biome) : all[Rng.RandiRange(0, all.Length - 1)];
                if (source != null)
                    // Fällt sichtbar heraus und fliegt dann zum Spieler (wie bei Gegnern)
                    for (int i = 0; i < mats; i++)
                    {
                        var drop = new MaterialDrop { Kind = m, Amount = 1, GlobalPosition = source.GlobalPosition };
                        Callable.From(() => GameWorld.AddToWorld(source, drop)).CallDeferred();
                    }
                else
                {
                    economy.AddMaterial(p.PlayerIndex, m, mats);
                    lines.Add(new Line($"+{mats}× {MaterialCatalog.Name(m)}", MaterialCatalog.Glow(m)));
                }
            }

            // Gegenstände: Chance und Mindestseltenheit je Stufe
            float itemChance = tier switch { CacheTier.Versteck => 0.20f, CacheTier.Vorrat => 0.50f, _ => 1f };
            var minRarity = tier == CacheTier.Schatz ? ItemRarity.Magic : ItemRarity.Normal;
            int items = Rng.Randf() < itemChance ? 1 : 0;
            if (tier == CacheTier.Schatz && Rng.Randf() < 0.25f) items++;
            var kinds = (Villages.VillageServices.GambleKind[])System.Enum.GetValues(typeof(Villages.VillageServices.GambleKind));
            for (int i = 0; i < items; i++)
            {
                var item = Villages.VillageServices.RollItem(kinds[Rng.RandiRange(0, kinds.Length - 1)], minRarity);
                if (item == null || p.SetManager == null) continue;
                if (source != null) { ItemDrop.Drop(source, source.GlobalPosition, item); continue; } // liegt am Boden
                p.SetManager.AddItem(item);
                lines.Add(new Line(item.Name, item.RarityColor));
            }

            // Schätze bergen ganz selten ein Bruchstück einer legendären Waffe
            if (tier == CacheTier.Schatz)
                Legendary.LegendaryManager.Instance?.TryDropAny((source ?? (Node2D)p).GlobalPosition, Legendary.LegendaryManager.TreasureChance);
            return lines;
        }
    }

    /// <summary>Turm, von dem aus man die Umgebung überblickt. Hinaufsteigen deckt die Karte im Umkreis auf.</summary>
    public partial class Watchtower : WorldInteractable
    {
        public Vector2I  Cell { get; set; }
        public TowerKind Kind { get; set; }

        private float _revealRadius = -1f;   // läuft beim Aufdecken von 0 bis RevealTiles
        private float _time;
        private bool Used => PoiManager.Instance?.IsTowerUsed(Cell) ?? false;

        protected override float  InteractRadius => 80f;
        protected override string PromptText     => Kind == TowerKind.Aussichtspunkt ? "[Aktiv-Taste] Umschauen" : "[Aktiv-Taste] Hinaufsteigen";
        protected override bool   CanInteract    => !Used;

        public static string KindName(TowerKind k) => k switch
        {
            TowerKind.Leuchtturm     => "Leuchtturm",
            TowerKind.Aussichtspunkt => "Aussichtspunkt",
            _                        => "Wachturm",
        };

        /// <summary>Aufdeck-Radius in Kacheln.</summary>
        public int RevealTiles => Kind switch
        {
            TowerKind.Leuchtturm     => 110,
            TowerKind.Aussichtspunkt => 90,
            _                        => 72,
        };

        private bool _art;   // Sprite der neuen Weltgrafik statt der gezeichneten Form

        public override void _Ready()
        {
            base._Ready();
            AddToGroup("watchtower");
            string sprite = Kind switch
            {
                TowerKind.Leuchtturm     => "Tower_Light",
                TowerKind.Aussichtspunkt => "Tower_Lookout",
                _                        => "Tower_Watch",
            };
            if (World.PlaceArt.Get(sprite) is { } def)
            {
                World.PlaceArt.Attach(this, def, Vector2.Zero);
                _art = true;
            }
        }

        public bool IsUsed => Used;

        protected override void Interact(Player p)
        {
            if (Used) return;
            PoiManager.Instance?.MarkTowerUsed(Cell);
            _revealRadius = 0f;
            UI.DiscoveryBanner.Show(KindName(Kind), Kind switch
            {
                TowerKind.Leuchtturm     => "Die Küste liegt offen vor dir",
                TowerKind.Aussichtspunkt => "Weit reicht der Blick über das Land",
                _                        => "Die Umgebung liegt dir zu Füßen",
            }, new Color("FDCA3A"));
        }

        public override void _Process(double delta)
        {
            base._Process(delta);
            _time += (float)delta;
            if (Kind != TowerKind.Wachturm) QueueRedraw(); // Lichtkegel bzw. Wimpel
            Modulate = Used ? new Color(0.82f, 0.82f, 0.88f) : Colors.White;

            // Aufdecken als wachsender Ring (verteilt auf mehrere Bilder, kein Ruckeln)
            if (_revealRadius < 0f) return;
            var fog = GameWorld.Instance?.Fog;
            var map = GameWorld.Instance?.Map;
            if (fog == null || map == null) { _revealRadius = -1f; return; }
            float r0 = _revealRadius;
            _revealRadius = Mathf.Min(RevealTiles, _revealRadius + RevealTiles * (float)delta / 2.5f);
            fog.RevealRing(map.WorldToTile(GlobalPosition), Mathf.FloorToInt(r0), Mathf.CeilToInt(_revealRadius));
            if (_revealRadius >= RevealTiles) _revealRadius = -1f;
        }

        // ─── Grafik (Palette, Licht von oben links) ───────────────────────

        private static readonly Color Stone1 = new("4E415B"), Stone2 = new("6A657D"), Stone3 = new("9D8B7D"), Stone4 = new("C9BCA7");
        private static readonly Color Wood1 = new("5F3029"), Wood2 = new("814530"), Wood3 = new("9F5F3A");
        private static readonly Color White1 = new("C9BCA7"), White2 = new("FCF3D9"), Red1 = new("AD3202"), Red2 = new("CB5204");
        private static readonly Color Lamp = new("FDCA3A"), LampHi = new("FFEC95");
        private static readonly Color Flag = new("1A51BD");

        public override void _Draw()
        {
            if (_art) { DrawArtOverlay(); return; }
            DrawColoredPolygon(Rect(-30, -8, 60, 16, 0), new Color(0.04f, 0.03f, 0.06f, 0.35f)); // Bodenschatten
            switch (Kind)
            {
                case TowerKind.Leuchtturm:     DrawLighthouse(); break;
                case TowerKind.Aussichtspunkt: DrawLookout();    break;
                default:                       DrawTower();      break;
            }
        }

        /// <summary>Über dem Sprite: Licht des Leuchtturms bzw. Wimpel am Aussichtspunkt.</summary>
        private void DrawArtOverlay()
        {
            switch (Kind)
            {
                case TowerKind.Leuchtturm:
                {
                    if (!Used) return;
                    Vector2 lamp = new(0, -179);
                    DrawRect(new Rect2(-8, -186, 16, 16), new Color(Lamp, 0.85f));
                    DrawRect(new Rect2(-5, -184, 6, 10), LampHi);
                    DrawCircle(lamp, 22f, new Color(LampHi, 0.15f));
                    float a = _time * 1.4f;
                    for (int side = 0; side < 2; side++)
                    {
                        Vector2 d = Vector2.FromAngle(a + side * Mathf.Pi), n = new(-d.Y, d.X);
                        DrawColoredPolygon(new[] { lamp, lamp + d * 260f + n * 40f, lamp + d * 260f - n * 40f }, new Color(LampHi, 0.12f));
                    }
                    break;
                }
                case TowerKind.Aussichtspunkt:
                {
                    DrawLine(new Vector2(18, -52), new Vector2(18, -112), Outline, 4f);
                    DrawLine(new Vector2(18, -52), new Vector2(18, -112), Wood2, 2f);
                    float wave = Mathf.Sin(_time * 3f) * 2f;
                    var flag = new[] { new Vector2(19, -112), new Vector2(40, -106 + wave), new Vector2(19, -98) };
                    DrawColoredPolygon(new[] { flag[0] + new Vector2(0, -1), flag[1] + new Vector2(2, 0), flag[2] + new Vector2(0, 1) }, Outline);
                    DrawColoredPolygon(flag, Used ? Lamp : Flag);
                    break;
                }
            }
        }

        private void Box(float x, float y, float w, float h, Color fill)
        {
            DrawRect(new Rect2(x - 2, y - 2, w + 4, h + 4), Outline);
            DrawRect(new Rect2(x, y, w, h), fill);
        }

        private void DrawTower()
        {
            // Steinsockel, Holzaufbau, Plattform mit Dach
            Box(-20, -60, 40, 60, Stone1);
            DrawRect(new Rect2(-20, -60, 14, 60), Stone2);
            for (int y = -52; y < 0; y += 12) DrawLine(new Vector2(-20, y), new Vector2(20, y), Stone1.Darkened(0.2f), 1f);
            Box(-16, -120, 32, 60, Wood2);
            DrawRect(new Rect2(-16, -120, 10, 60), Wood3);
            DrawLine(new Vector2(-16, -60), new Vector2(16, -120), Wood1, 2f);
            DrawLine(new Vector2(16, -60), new Vector2(-16, -120), Wood1, 2f);
            Box(-28, -132, 56, 12, Wood1);
            DrawRect(new Rect2(-28, -132, 56, 4), Wood3);
            var roof = new[] { new Vector2(-32, -134), new Vector2(0, -160), new Vector2(32, -134) };
            DrawColoredPolygon(new[] { new Vector2(-35, -132), new Vector2(0, -163), new Vector2(35, -132) }, Outline);
            DrawColoredPolygon(roof, Red1);
            DrawColoredPolygon(new[] { new Vector2(-32, -134), new Vector2(0, -160), new Vector2(0, -134) }, Red2);
            DrawRect(new Rect2(-6, -20, 12, 20), new Color("221810")); // Tür
        }

        private void DrawLighthouse()
        {
            // Weiß-roter Turm, oben die Laterne; benutzt: Lichtkegel kreist
            var body = new[] { new Vector2(-22, 0), new Vector2(-14, -150), new Vector2(14, -150), new Vector2(22, 0) };
            DrawColoredPolygon(new[] { new Vector2(-25, 2), new Vector2(-16, -152), new Vector2(16, -152), new Vector2(25, 2) }, Outline);
            DrawColoredPolygon(body, White1);
            for (int i = 0; i < 3; i++)
            {
                float y0 = -30 - i * 44, y1 = y0 - 20;
                float w0 = Mathf.Lerp(22, 14, -y0 / 150f), w1 = Mathf.Lerp(22, 14, -y1 / 150f);
                DrawColoredPolygon(new[] { new Vector2(-w0, y0), new Vector2(-w1, y1), new Vector2(w1, y1), new Vector2(w0, y0) }, Red1);
                DrawColoredPolygon(new[] { new Vector2(-w0, y0), new Vector2(-w1, y1), new Vector2(-w1 + 8, y1), new Vector2(-w0 + 8, y0) }, Red2);
            }
            DrawColoredPolygon(new[] { new Vector2(-20, 0), new Vector2(-13, -150), new Vector2(-7, -150), new Vector2(-12, 0) }, new Color(White2, 0.5f));
            Box(-20, -158, 40, 8, Stone1);
            Box(-12, -180, 24, 22, Used ? Lamp : Stone2);
            if (Used) DrawRect(new Rect2(-8, -176, 8, 14), LampHi);
            DrawColoredPolygon(new[] { new Vector2(-16, -182), new Vector2(0, -198), new Vector2(16, -182) }, Red1);
            DrawRect(new Rect2(-6, -22, 12, 22), new Color("221810"));

            if (!Used) return;
            float a = _time * 1.4f;
            Vector2 lamp = new(0, -170);
            for (int side = 0; side < 2; side++)
            {
                float ang = a + side * Mathf.Pi;
                Vector2 d = Vector2.FromAngle(ang), n = new(-d.Y, d.X);
                var beam = new[] { lamp, lamp + d * 260f + n * 40f, lamp + d * 260f - n * 40f };
                DrawColoredPolygon(beam, new Color(LampHi, 0.12f));
            }
        }

        private void DrawLookout()
        {
            // Felsnase mit Steinmännchen und Wimpel
            var rock = new[] { new Vector2(-40, 0), new Vector2(-34, -30), new Vector2(-12, -52), new Vector2(14, -50), new Vector2(36, -26), new Vector2(42, 0) };
            DrawColoredPolygon(new[] { new Vector2(-43, 2), new Vector2(-37, -32), new Vector2(-13, -55), new Vector2(15, -53), new Vector2(39, -27), new Vector2(45, 2) }, Outline);
            DrawColoredPolygon(rock, Stone1);
            DrawColoredPolygon(new[] { new Vector2(-34, -30), new Vector2(-12, -52), new Vector2(14, -50), new Vector2(0, -32), new Vector2(-26, -20) }, Stone2);
            DrawColoredPolygon(new[] { new Vector2(-14, -48), new Vector2(6, -48), new Vector2(-4, -40) }, Stone3);
            // Steinmännchen
            float y = -52;
            foreach (var (w, h) in new[] { (14f, 7f), (11f, 6f), (8f, 5f), (5f, 4f) })
            {
                DrawColoredPolygon(new[] { new Vector2(-w - 1, y + 1), new Vector2(-w - 1, y - h - 1), new Vector2(w + 1, y - h - 1), new Vector2(w + 1, y + 1) }, Outline);
                DrawRect(new Rect2(-w, y - h, w * 2, h), Stone3);
                DrawRect(new Rect2(-w, y - h, w, 2), Stone4);
                y -= h + 1;
            }
            // Wimpel
            DrawLine(new Vector2(18, -50), new Vector2(18, -104), Wood1, 2f);
            float wave = Mathf.Sin(_time * 3f) * 2f;
            DrawColoredPolygon(new[] { new Vector2(19, -104), new Vector2(40, -98 + wave), new Vector2(19, -90) }, Used ? Lamp : Flag);
        }

        private static Vector2[] Rect(float x, float y, float w, float h, float _) =>
            new[] { new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h) };
    }
}
