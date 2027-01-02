using Godot;
using System.Collections.Generic;
using SurvivorGame.Combat;
using SurvivorGame.Equipment;

namespace SurvivorGame.Villages
{
    /// <summary>
    /// Platziert Dörfer und verwaltet die Jagdaufträge des Wirts.
    ///
    /// Platzierung: Die Welt ist in Zellen (CellTiles × CellTiles) geteilt. Jede Zelle hat aus dem
    /// Weltseed genau einen Kandidatenpunkt; liegt er in einem ruhigen Biom (Wiese, Hochweide,
    /// Nasswiese, Wald) und ist rundherum begehbar, steht dort ein Dorf. Dörfer in der Nähe der
    /// Gruppe werden geladen, weit entfernte wieder entfernt – bei gleichem Seed immer am selben Ort.
    /// Zwischen zwei Dorfmitten liegen mindestens <see cref="MinSpacingTiles"/> Kacheln (<see cref="ComputeSpaced"/>);
    /// Fährdörfer sind gewöhnliche Seedörfer (Tombs.TombManager).
    ///
    /// Ruhezone (Variante B): Spieler im Dorf heilen langsam. Gegner kommen nicht hinein
    /// (EnemyBase), Schaden und Belohnungen sind dort aus (Player, EnemyBase, EnemySpawner).
    ///
    /// Jagdaufträge: Der Wirt bietet drei Ziele an. Angenommen wird eins zur Zeit; das Ziel
    /// erscheint, sobald jemand in seine Nähe kommt. Der Wirt nennt nur Himmelsrichtung und Gegend,
    /// die Minikarte zeigt es erst, wenn es aufgedeckt ist (keine Pfeile).
    /// </summary>
    public partial class VillageManager : Node
    {
        [Export] public int   CellTiles        { get; set; } = 90;     // 90 × 64 px ≈ 5800 px
        [Export] public float LoadRange        { get; set; } = 4200f;
        [Export] public float UnloadRange      { get; set; } = 7000f;
        [Export] public float StartClearance   { get; set; } = 1500f;  // kein Dorf direkt am Start
        [Export] public float HealPerSecond    { get; set; } = 0.03f;  // Anteil der max. LP
        [Export] public float HuntMinDistance  { get; set; } = 3500f;
        [Export] public float HuntMaxDistance  { get; set; } = 5500f;
        [Export] public float HuntSpawnRange   { get; set; } = 1300f;

        [Signal] public delegate void AnnouncementEventHandler(string text, float seconds);

        public static VillageManager Instance { get; private set; }

        private readonly Dictionary<Vector2I, Village> _loaded = new();
        private float _scanTimer;
        private int   _seed;

        private static readonly BiomeType[] CalmBiomes = { BiomeType.Meadow, BiomeType.Highland, BiomeType.WetMeadow, BiomeType.Forest, BiomeType.SemiDesert, BiomeType.ColdSteppe };
        private static readonly BiomeType[] Blocked =
        {
            BiomeType.Water, BiomeType.FrozenWater, BiomeType.Mountains, BiomeType.IceMountain,
            BiomeType.Volcano, BiomeType.HeroTomb, BiomeType.Island, BiomeType.DragonGraveyard, BiomeType.Shallows, BiomeType.Lava,
        };
        private static readonly string[] Cultures = { "Berg/Erde", "Wasser", "Wind", "Tod", "Feuer", "Überregional" };

        /// <summary>
        /// Dörfer gibt es in allen Landbiomen; in ruhigen Biomen immer, in rauen deutlich seltener, im Gebirge/Vulkan am seltensten.
        /// Wasser und die Sonderinseln (Heldengrab, Drachenfriedhof) bleiben frei.
        /// </summary>
        internal static float BiomeVillageWeight(BiomeType b) => b switch
        {
            _ when System.Array.IndexOf(CalmBiomes, b) >= 0 => 1f,
            BiomeType.Water or BiomeType.FrozenWater or BiomeType.HeroTomb or BiomeType.DragonGraveyard
                or BiomeType.Shallows or BiomeType.Lava or BiomeType.CooledLava => 0f,
            BiomeType.Mountains or BiomeType.IceMountain or BiomeType.Volcano => 0.15f,
            _ => 0.3f, // Sumpf, Wüste, Eiswüste, Küsten, Asche, Lavahänge, Inseln
        };

        private static bool IsRough(BiomeType b) => b is BiomeType.Mountains or BiomeType.IceMountain or BiomeType.Volcano;

        /// <summary>Während ein Bergdorf geprüft wird, zählen Fels und Vulkan nicht als Hindernis.</summary>
        private static bool _roughSite;

        public override void _EnterTree() => Instance = this;
        public override void _ExitTree() { if (Instance == this) Instance = null; Village.ResetRest(); }

        public override void _Ready()
        {
            AddToGroup("village_manager");
            _seed = GetNodeOrNull<Core.SaveSystem>("/root/SaveSystem")?.WorldSeed ?? 1;
            VillageBuilding.Opener = (b, p) => (GetTree().GetFirstNodeInGroup("village_ui") as UI.VillageUI)?.Open(b, p);
            RefreshOffers();
        }

        public override void _Process(double delta)
        {
            float dt = (float)delta;
            Village.UpdateRest(GetTree());
            _scanTimer -= dt;
            if (_scanTimer <= 0f) { _scanTimer = 1f; ScanVillages(); }
            CheckDiscoveries();

            // Rast: Spieler im Dorf heilen langsam
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && !p.IsDead && p.CurrentHp < p.MaxHp && Village.IsInside(p.GlobalPosition))
                    p.Heal(p.MaxHp * HealPerSecond * dt);

            UpdateHunt();
        }

        // ─── Platzierung ──────────────────────────────────────────────────

        private void ScanVillages()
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
                    var site = GetSite(map, cell, cellPx);
                    if (site == null || site.Position.DistanceTo(center) > LoadRange) continue;
                    // Erst klären, ob hier die Fähre zu einem Grab ablegt: Davon hängt der Steg ab
                    if (site.IsLake) GameWorld.Instance.HeroTombs?.Settle(site.Position);
                    _loaded[cell] = CreateVillage(cell, site);
                }

            foreach (var (cell, v) in new List<KeyValuePair<Vector2I, Village>>(_loaded))
                if (!IsInstanceValid(v) || v.GlobalPosition.DistanceTo(center) > UnloadRange)
                {
                    if (IsInstanceValid(v)) v.QueueFree();
                    _loaded.Remove(cell);
                }
        }

        // Kandidaten je Zelle (gecacht) – für Abfragen wie „Wächst hier ein Baum?“
        private readonly Dictionary<Vector2I, VillageSite> _siteCache = new();

        /// <summary>true, wenn an dieser Stelle ein Dorf steht oder stehen wird (auch wenn es noch nicht geladen ist).</summary>
        public bool IsVillageSite(Vector2 pos, float margin)
        {
            var map = GameWorld.Instance?.Map;
            if (map == null) return false;
            float cellPx = CellTiles * map.TileSizePx;
            int cx = Mathf.FloorToInt(pos.X / cellPx), cy = Mathf.FloorToInt(pos.Y / cellPx);
            for (int x = cx - 1; x <= cx + 1; x++)
                for (int y = cy - 1; y <= cy + 1; y++)
                {
                    var cell = new Vector2I(x, y);
                    var site = GetSite(map, cell, cellPx);
                    if (site == null) continue;
                    float r = site.Radius + margin;
                    if (site.Position.DistanceSquaredTo(pos) < r * r) return true;
                }
            return false;
        }

        /// <summary>true, wenn hier (im Abstand margin) der Steg eines Seedorfs liegt: Dort wächst nichts.</summary>
        public bool IsPierSite(Vector2 pos, float margin)
        {
            var map = GameWorld.Instance?.Map;
            if (map == null) return false;
            bool Hit(VillageSite s) => s is { IsLake: true } && VillageLayout.PierRectFor(s).Grow(margin).HasPoint(pos - s.Position);
            float cellPx = CellTiles * map.TileSizePx;
            int cx = Mathf.FloorToInt(pos.X / cellPx), cy = Mathf.FloorToInt(pos.Y / cellPx);
            for (int x = cx - 1; x <= cx + 1; x++)
                for (int y = cy - 1; y <= cy + 1; y++)
                    if (Hit(GetSite(map, new Vector2I(x, y), cellPx))) return true;
            return false;
        }

        /// <summary>Dorf einer Zelle oder null, auch wenn es noch nicht geladen ist (für die Wege).</summary>
        public VillageSite SiteAt(Vector2I cell)
        {
            var map = GameWorld.Instance?.Map;
            return map == null ? null : GetSite(map, cell, CellTiles * map.TileSizePx);
        }

        /// <summary>Alle Dörfer in einem Bereich als Kreise (x, y, Radius).</summary>
        public void CollectSites(Rect2 area, List<Vector3> into)
        {
            var map = GameWorld.Instance?.Map;
            if (map == null) return;
            float cellPx = CellTiles * map.TileSizePx;
            for (int x = Mathf.FloorToInt(area.Position.X / cellPx); x <= Mathf.FloorToInt(area.End.X / cellPx); x++)
                for (int y = Mathf.FloorToInt(area.Position.Y / cellPx); y <= Mathf.FloorToInt(area.End.Y / cellPx); y++)
                    if (GetSite(map, new Vector2I(x, y), cellPx) is { } s) into.Add(new Vector3(s.Position.X, s.Position.Y, s.Radius));
        }

        private readonly Dictionary<Vector2I, VillageLayout> _layouts = new();

        /// <summary>Dörfer in einem Bereich mit Grundriss (Terrain.TerrainMap: Terrassen je Haus und für den Platz).</summary>
        public void CollectLayouts(Rect2 area, List<(VillageSite Site, VillageLayout Layout)> into)
        {
            var map = GameWorld.Instance?.Map;
            if (map == null) return;
            float cellPx = CellTiles * map.TileSizePx;
            for (int x = Mathf.FloorToInt(area.Position.X / cellPx); x <= Mathf.FloorToInt(area.End.X / cellPx); x++)
                for (int y = Mathf.FloorToInt(area.Position.Y / cellPx); y <= Mathf.FloorToInt(area.End.Y / cellPx); y++)
                {
                    if (GetSite(map, new Vector2I(x, y), cellPx) is not { } s || s.Radius <= 0f) continue;
                    VillageLayout layout;
                    lock (_layouts)
                        if (!_layouts.TryGetValue(s.Cell, out layout)) _layouts[s.Cell] = layout = new VillageLayout(s);
                    into.Add((s, layout));
                }
        }

        private int CellHash(Vector2I cell) => (int)((uint)(cell.X * 73856093) ^ (uint)(cell.Y * 19349663) ^ (uint)(_seed * 83492791));

        /// <summary>Dorf einer Zelle (deterministisch, gecacht) – null, wenn dort keins steht.</summary>
        private VillageSite GetSite(MapGenerator map, Vector2I cell, float cellPx)
        {
            if (_siteCache.TryGetValue(cell, out var cached)) return cached;
            var site = ComputeSpaced(map, cell, cellPx);
            _siteCache[cell] = site;
            return site;
        }

        internal static bool IsBlocked(BiomeType b) => System.Array.IndexOf(Blocked, b) >= 0 && !(_roughSite && IsRough(b));

        /// <summary>Alle Punkte eines Rings frei? (n Proben)</summary>
        internal static bool RingFree(MapGenerator map, Vector2 pos, float dist, int n)
        {
            for (int i = 0; i < n; i++)
                if (IsBlocked(map.GetBiomeAt(pos + Vector2.FromAngle(Mathf.Tau * i / n) * dist))) return false;
            return true;
        }

        /// <summary>Innen kein Wasser und kein Gebirge (Proben auf zwei Ringen).</summary>
        internal static bool InnerFree(MapGenerator map, Vector2 pos, float r) =>
            RingFree(map, pos, r * 0.5f, 8) && RingFree(map, pos, r * 0.85f, 14) && RingFree(map, pos, r + 20f, 16);

        /// <summary>Mindestabstand zweier Dorfmitten. Muss kleiner als CellTiles sein, sonst reicht die Prüfung der Nachbarzellen nicht.</summary>
        public const int MinSpacingTiles = 80;

        /// <summary>
        /// Standort eines Dorfes: der beste von mehreren Plätzen einer Zelle – flach und gern am Wasser, nie im Sumpf –
        /// mit Mindestabstand zu allen Nachbardörfern. Damit das Ergebnis nicht davon abhängt, welche Zelle zuerst gefragt
        /// wird, haben die Zellen einen festen Rang (Muster 2 × 2): Jede richtet sich nur nach Nachbarn mit kleinerem Rang.
        /// </summary>
        private VillageSite ComputeSpaced(MapGenerator map, Vector2I cell, float cellPx)
        {
            static int Rank(Vector2I c) => (c.X & 1) + 2 * (c.Y & 1);
            var rng = new RandomNumberGenerator { Seed = (ulong)(uint)CellHash(cell) };
            if (rng.Randf() > 0.8f) return null;
            float luck = rng.Randf();                                   // raue Biome: ein Wurf je Zelle, nicht je Platz

            var others = new List<Vector2>();
            for (int i = 0; i < 9; i++)
            {
                var c = cell + new Vector2I(i % 3 - 1, i / 3 - 1);
                if (Rank(c) < Rank(cell) && GetSite(map, c, cellPx) is { } s) others.Add(s.Position);
            }

            float spacing = MinSpacingTiles * map.TileSizePx, bestScore = float.MinValue;
            VillageSite best = null;
            void Try(Vector2 pos, bool valley)
            {
                if (pos.Length() < StartClearance) return;
                bool near = false;
                foreach (var o in others) near |= o.DistanceSquaredTo(pos) < spacing * spacing;
                if (near) return;
                var biome = map.GetBiomeAt(pos);
                if (biome == BiomeType.Swamp || luck > (valley ? ValleyWeight : BiomeVillageWeight(biome))) return;
                float slope = HeightRange(map, pos, 640f);
                if (slope > 150f) return;
                VillageSite site;
                _roughSite = valley || IsRough(biome);
                try { site = ComputeSiteAt(map, cell, pos, rng); }
                finally { _roughSite = false; }
                if (site == null) return;
                site.Valley = valley;
                site.Plan = PlanFromTerrain(site, site.Seed);   // im Tal: entlang des Bachs
                // Bergdörfer bevorzugt: Sonst gewänne in gemischten Zellen fast immer das flachere Tiefland
                float score = (site.IsLake ? 1f : 0f) + (site.Fetch > 4500f ? 1f : 0f) + (valley ? 1.5f : 0f) - slope / 50f;
                if (score > bestScore) { bestScore = score; best = site; }
            }
            for (int attempt = 0; attempt < 14; attempt++)
            {
                var pos = new Vector2((cell.X + rng.RandfRange(0.04f, 0.96f)) * cellPx, (cell.Y + rng.RandfRange(0.04f, 0.96f)) * cellPx);
                // Jeder zweite Versuch rückt ans nächste Seeufer, sofern es in der Zelle liegt
                int dir = rng.RandiRange(0, 3);
                if (attempt % 2 == 0)
                {
                    if (ToShore(map, ref pos, VillageSite.Cardinal(dir), 720f + rng.RandfRange(40f, 240f), cell, cellPx)) Try(pos, false);
                }
                // Wer im Gebirge landet, steigt ins Tal ab und sucht neben dem Bach einen Platz (Bergdorf)
                else if (IsRough(map.GetBiomeAt(pos)))
                {
                    foreach (var spot in ValleySpots(map, pos, cell, cellPx)) Try(spot, true);
                }
                else Try(pos, false);
            }
            return best;
        }

        /// <summary>Chance eines Bergdorfs im Talgrund; auf freiem Fels bleibt es bei BiomeVillageWeight.</summary>
        private const float ValleyWeight = 0.75f;

        /// <summary>
        /// Von einem Punkt im Gebirge dem steilsten Gefälle folgen (Zellen zu 4 Kacheln), bis daneben Wasser
        /// fließt oder steht. Die Plätze liegen von dort quer zum Tal in wachsendem Abstand, damit der Bach am Dorf vorbei
        /// und nicht hindurch läuft. Leer, wenn kein Wasser erreicht wird (Mulde ohne Abfluss) oder alles außerhalb der Zelle liegt.
        /// </summary>
        private static IEnumerable<Vector2> ValleySpots(MapGenerator map, Vector2 pos, Vector2I cell, float cellPx)
        {
            var b = map.Basins;
            float step = Generation.BasinWorld.CellTiles * map.TileSizePx;
            int x = Mathf.RoundToInt(pos.X / step), y = Mathf.RoundToInt(pos.Y / step);
            Vector2I? water = null;
            for (int n = 0; n < 60 && water == null; n++)
            {
                int bx = x, by = y; float low = b.Height(x, y);
                for (int k = 0; k < 8; k++)
                {
                    int nx = x + (k < 3 ? k - 1 : k < 5 ? (k == 3 ? -1 : 1) : k - 6), ny = y + (k < 3 ? -1 : k < 5 ? 0 : 1);
                    if (b.CellBiome(nx, ny) == BiomeType.Water) { water = new Vector2I(nx, ny); break; }
                    float h = b.Height(nx, ny);
                    if (h < low) { low = h; bx = nx; by = ny; }
                }
                if (water == null && bx == x && by == y) break;   // Mulde
                if (water == null) { x = bx; y = by; }
            }
            if (water is not { } w) yield break;
            Vector2 at = new Vector2(x, y) * step, wet = new Vector2(w.X, w.Y) * step;
            Vector2 away = (at - wet).Normalized();
            foreach (float d in new[] { 640f, 820f, 1020f })
            {
                Vector2 p = wet + away * d;
                if (Mathf.FloorToInt(p.X / cellPx) == cell.X && Mathf.FloorToInt(p.Y / cellPx) == cell.Y) yield return p;
            }
        }

        /// <summary>
        /// Schiebt einen Platz in einer Himmelsrichtung ans Ufer der nächsten größeren Wasserfläche (Steg nach dort).
        /// false = kein Ufer in Reichweite, oder der Platz läge nicht mehr in der Zelle.
        /// </summary>
        private static bool ToShore(MapGenerator map, ref Vector2 pos, Vector2 dir, float back, Vector2I cell, float cellPx)
        {
            bool Wet(Vector2 p) { var t = map.WorldToTile(p); return map.NaturalBiome(t.X, t.Y) == BiomeType.Water; }
            bool start = Wet(pos);
            for (float d = 128f; d < cellPx; d += 128f)
            {
                Vector2 p = pos + dir * (start ? -d : d);          // im Wasser rückwärts bis ans Land, sonst vorwärts bis ans Wasser
                if (Wet(p) == start) continue;
                if (Fetch(map, start ? p + dir * 128f : p, dir) < MinFetch) { if (start) return false; continue; }
                p -= dir * back;
                if (Mathf.FloorToInt(p.X / cellPx) != cell.X || Mathf.FloorToInt(p.Y / cellPx) != cell.Y) return false;
                pos = p;
                return true;
            }
            return false;
        }

        /// <summary>Höhenunterschied des Geländes auf dem Dorfplatz.</summary>
        private static float HeightRange(MapGenerator map, Vector2 pos, float r)
        {
            float lo = float.MaxValue, hi = 0f, cell = Generation.BasinWorld.CellTiles * map.TileSizePx;
            for (int i = 0; i < 9; i++)
            {
                Vector2 p = (i == 8 ? pos : pos + Vector2.FromAngle(Mathf.Tau * i / 8f) * r) / cell;
                float h = map.Basins.Height(Mathf.RoundToInt(p.X), Mathf.RoundToInt(p.Y));
                lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h);
            }
            return hi - lo;
        }

        /// <summary>So weit reicht das offene Wasser ab dem Ufer in dieser Richtung (höchstens 5000 px).</summary>
        private static float Fetch(MapGenerator map, Vector2 shore, Vector2 dir)
        {
            float d = 32f;
            for (; d < 5000f; d += 128f)
            {
                var t = map.WorldToTile(shore + dir * d);
                if (map.NaturalBiome(t.X, t.Y) != BiomeType.Water) break;
            }
            return d;
        }

        /// <summary>Kürzer ist es kein See, sondern ein Fluss: dort kein Steg.</summary>
        private const float MinFetch = 700f;

        private VillageSite ComputeSiteAt(MapGenerator map, Vector2I cell, Vector2 pos, RandomNumberGenerator rng)
        {
            int h = CellHash(cell);
            var site = new VillageSite { Cell = cell, Position = pos, Seed = h };

            foreach (float r in new[] { 720f, 640f, 560f })
                if (RingFree(map, pos, r + 60f, 16) && InnerFree(map, pos, r)) { site.Radius = r; break; }
            if (site.Radius == 0f && RingFree(map, pos, 510f, 8)) site.Radius = 480f;   // alte Prüfung (Radius 430 + 80)

            // Wasser in einer Himmelsrichtung? Dann Seedorf
            float bestShore = float.MaxValue, bestFetch = MinFetch; int bestDir = -1;
            float rr = site.Radius > 0f ? site.Radius : 480f;
            for (int d = 0; d < 4; d++)
            {
                float shore = ShoreAlong(map, pos, VillageSite.Cardinal(d), rr + 20f, rr + 420f);
                if (shore <= 0f) continue;
                // zur größten Wasserfläche hin (dort findet auch eine Grabinsel Platz)
                float fetch = Fetch(map, pos + VillageSite.Cardinal(d) * shore, VillageSite.Cardinal(d));
                if (fetch >= bestFetch) { bestFetch = fetch + 1f; bestShore = shore; bestDir = d; }
            }
            if (site.Radius == 0f)
            {
                // Nur als Seedorf möglich: innen frei, Wasser nur auf der Seeseite
                if (bestDir < 0) return null;
                foreach (float r in new[] { 640f, 560f, 480f })
                    if (bestShore > r + 20f && InnerFree(map, pos, r * 0.9f) && OnlyWaterToward(map, pos, r + 60f, bestDir)) { site.Radius = r; break; }
                if (site.Radius == 0f) return null;
            }
            if (bestDir >= 0 && bestShore > site.Radius + 20f)
            {
                site.LakeDir = bestDir; site.ShoreDist = bestShore; site.Fetch = bestFetch;
            }

            site.Style = StyleAt(map, pos, site.Radius);
            site.Plan  = PlanFromTerrain(site, h);
            return site;
        }

        /// <summary>
        /// Grundriss aus dem Gelände (Docs/Gelaende_Zielbild.md): am Hang ein Hangdorf – die Hauptstraße
        /// läuft entlang der Höhenlinie (Straßendorf, wenn der Hang nach Norden oder Süden fällt, sonst locker verstreut);
        /// im Tal langgestreckt entlang des Bachs (Straßendorf); flach und kompakt Rund- oder Haufendorf.
        /// </summary>
        private static VillagePlan PlanFromTerrain(VillageSite site, int hash)
        {
            var terrain = GameWorld.Instance?.Terrain;
            if (terrain == null) return (VillagePlan)Mathf.PosMod(hash / 13, 3);
            Vector2 p = site.Position; const float d = 320f;
            var g = new Vector2(terrain.BaseHeight(p + new Vector2(d, 0f)) - terrain.BaseHeight(p - new Vector2(d, 0f)),
                                terrain.BaseHeight(p + new Vector2(0f, d)) - terrain.BaseHeight(p - new Vector2(0f, d))) / (2f * d);
            if (g.Length() > HillSlope) return Mathf.Abs(g.Y) >= Mathf.Abs(g.X) ? VillagePlan.Strasse : VillagePlan.Haufen;
            if (site.Valley) return VillagePlan.Strasse;
            return Mathf.PosMod(hash / 13, 2) == 0 ? VillagePlan.Rund : VillagePlan.Haufen;
        }
        private const float HillSlope = 0.10f;   // ab dieser mittleren Steigung ist es ein Hangdorf

        /// <summary>Erstes offenes Wasser entlang einer Richtung (0 = keins).</summary>
        internal static float ShoreAlong(MapGenerator map, Vector2 pos, Vector2 dir, float from, float to)
        {
            for (float d = from; d <= to; d += 16f)
            {
                var b = map.GetBiomeAt(pos + dir * d);
                if (b == BiomeType.Water) return d;
                if (IsBlocked(b)) return 0f;   // Gebirge o. Ä. davor
            }
            return 0f;
        }

        /// <summary>Auf dem Ring ist nur Wasser blockiert, und nur zur Seeseite hin (±50°).</summary>
        internal static bool OnlyWaterToward(MapGenerator map, Vector2 pos, float dist, int dir)
        {
            float a = dir * Mathf.Pi * 0.5f;
            for (int i = 0; i < 16; i++)
            {
                float ang = Mathf.Tau * i / 16f;
                var b = map.GetBiomeAt(pos + Vector2.FromAngle(ang) * dist);
                if (!IsBlocked(b)) continue;
                if (b != BiomeType.Water || Mathf.Abs(Mathf.AngleDifference(ang, a)) > Mathf.DegToRad(50f)) return false;
            }
            return true;
        }

        /// <summary>
        /// Baustil aus der Umgebung: Wald → Holz, Wiese → Fachwerk, Berge/Hochweide → Stein,
        /// Wüste/Halbwüste → Lehm, Eis/Kältesteppe → Frost, Sumpf/Nasswiese → Schilf. Nahes zählt mehr.
        /// </summary>
        internal static VillageStyle StyleAt(MapGenerator map, Vector2 pos, float r)
        {
            var score = new float[6];
            float[] rings = { r * 0.6f, r + 160f, r + 450f, r + 900f };
            float[] weight = { 1.6f, 1.3f, 1.0f, 0.7f };
            for (int k = 0; k < rings.Length; k++)
                for (int i = 0; i < 20; i++)
                {
                    var b = map.GetBiomeAt(pos + Vector2.FromAngle(Mathf.Tau * (i + 0.5f * k) / 20f) * rings[k]);
                    var (style, w) = b switch
                    {
                        BiomeType.Forest                                   => (VillageStyle.Holz, 1.1f),
                        BiomeType.Meadow                                   => (VillageStyle.Fachwerk, 0.8f),
                        BiomeType.Highland                                 => (VillageStyle.Stein, 1.1f),
                        BiomeType.Mountains                                => (VillageStyle.Stein, 1.8f),
                        BiomeType.Volcano or BiomeType.ScarredSlope or BiomeType.AshPlain => (VillageStyle.Stein, 0.8f),
                        BiomeType.Desert                                   => (VillageStyle.Lehm, 1.6f),
                        BiomeType.SemiDesert                               => (VillageStyle.Lehm, 1.2f),
                        BiomeType.ColdSteppe or BiomeType.AshSnowSlope     => (VillageStyle.Frost, 1.2f),
                        BiomeType.IceWaste or BiomeType.IceMountain or BiomeType.FrostCoast
                            or BiomeType.GlacierShore or BiomeType.FrozenWater => (VillageStyle.Frost, 1.5f),
                        BiomeType.Swamp                                    => (VillageStyle.Schilf, 1.6f),
                        BiomeType.WetMeadow                                => (VillageStyle.Schilf, 1.1f),
                        _                                                  => (VillageStyle.Fachwerk, 0f),
                    };
                    score[(int)style] += w * weight[k];
                }
            int best = 1;
            for (int i = 0; i < score.Length; i++) if (score[i] > score[best]) best = i;
            return (VillageStyle)best;
        }

        private Village CreateVillage(Vector2I cell, VillageSite site)
        {
            int h = site.Seed;
            var v = new Village
            {
                Site           = site,
                Cell           = cell,
                Seed           = h,
                VillageName    = Core.WorldAtlas.ForRun(this).FindVillage(cell)?.Name ?? UnknownName,
                Culture        = Cultures[Mathf.PosMod(h / 7, Cultures.Length)],
                GlobalPosition = site.Position,
            };
            // Unter die Figuren (Entities sind y-sortiert), über die Karte
            GameWorld.Instance.AddChild(v);
            return v;
        }

        // ─── Entdecken ─────────────────────────────────────────────────────

        public const string UnknownName = "Unbekanntes Dorf";
        public static readonly Color DiscoveryColor = new("FDCA3A"); // Bernstein_4

        /// <summary>
        /// Betritt ein Spieler zum ersten Mal ein Dorf, bekommt es einen gewürfelten Namen. Der Name
        /// steht danach fest im WorldAtlas, und das Dorf ist auf dem Kartenbildschirm als Startpunkt wählbar.
        /// </summary>
        private void CheckDiscoveries()
        {
            Core.WorldAtlas atlas = null;
            foreach (var (cell, v) in _loaded)
            {
                if (!IsInstanceValid(v) || v.VillageName != UnknownName) continue;
                foreach (Node node in GetTree().GetNodesInGroup("player"))
                {
                    if (node is not Player p || p.IsDead || p.GlobalPosition.DistanceTo(v.GlobalPosition) > v.Radius + 60f) continue;
                    atlas ??= Core.WorldAtlas.ForRun(this);
                    string name = Core.PlaceNames.Village(atlas.AllNames());
                    atlas.AddVillage(cell, v.GlobalPosition, name);
                    v.VillageName = name;
                    UI.DiscoveryBanner.Show("Dorf entdeckt", name, DiscoveryColor);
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

        // ─── Jagdaufträge ─────────────────────────────────────────────────

        public class HuntContract
        {
            public string        TargetName;
            public string        Title;        // z. B. „der Rudelführer"
            public float         HpMul;
            public float         DamageMul;
            public Color         Tint;
            public int           RewardGold;
            public MaterialType  RewardMaterial;
            public int           RewardMaterialCount;
            public Vector2       Position;
            public string        Hint;         // „im Nordosten, Richtung Wüste"
            public EnemyBase     Enemy;
            public bool          Spawned;

            public string FullName => $"{TargetName}, {Title}";
            public string Reward => $"{RewardGold} Gold, {RewardMaterialCount}× {MaterialCatalog.Name(RewardMaterial)}, ein Gegenstand";
        }

        public List<HuntContract> Offers { get; } = new();
        public HuntContract Active { get; private set; }

        private static readonly (string Name, string Title, float Hp, float Dmg, string Tint)[] Targets =
        {
            ("Graufell",   "der Rudelführer",       5f, 1.4f, "9D8B7D"),
            ("Borkenzahn", "der Alte aus dem Moor", 7f, 1.2f, "67940C"),
            ("Aschmaul",   "der Glutfresser",       5f, 1.7f, "EA7105"),
            ("Frostkiefer","die Eisige",            6f, 1.4f, "86CAF4"),
            ("Knochenkrone","der Ruhelose",         6f, 1.5f, "C95BBA"),
            ("Sandläufer", "der Flinke",            4f, 1.6f, "FDCA3A"),
        };

        public void RefreshOffers()
        {
            Offers.Clear();
            var rng = new RandomNumberGenerator(); rng.Randomize();
            var pool = new List<int> { 0, 1, 2, 3, 4, 5 };
            int difficulty = GameWorld.Instance?.Spawner?.DifficultyLevel ?? 1;
            for (int i = 0; i < 3; i++)
            {
                int idx = pool[rng.RandiRange(0, pool.Count - 1)];
                pool.Remove(idx);
                var t = Targets[idx];
                Offers.Add(new HuntContract
                {
                    TargetName = t.Name, Title = t.Title, HpMul = t.Hp, DamageMul = t.Dmg, Tint = new Color(t.Tint),
                    RewardGold = 80 + 12 * difficulty + rng.RandiRange(0, 40),
                    RewardMaterial = (MaterialType)rng.RandiRange(0, 5),
                    RewardMaterialCount = 3 + difficulty / 8,
                });
            }
        }

        /// <summary>Auftrag annehmen (nur einer zur Zeit). Gibt den Hinweis des Wirts zurück.</summary>
        public string Accept(int offerIndex, Village from)
        {
            if (Active != null || offerIndex < 0 || offerIndex >= Offers.Count || from == null) return null;
            var c = Offers[offerIndex];
            Offers.RemoveAt(offerIndex);

            var map = GameWorld.Instance?.Map;
            var rng = new RandomNumberGenerator(); rng.Randomize();
            // Ziel außerhalb von Dörfern und nicht im Wasser/Gebirge
            for (int tries = 0; tries < 24; tries++)
            {
                float a = rng.RandfRange(0f, Mathf.Tau);
                Vector2 p = from.GlobalPosition + Vector2.FromAngle(a) * rng.RandfRange(HuntMinDistance, HuntMaxDistance);
                if (Village.At(p, 300f) != null) continue;
                if (map != null && System.Array.IndexOf(Blocked, map.GetBiomeAt(p)) >= 0) continue;
                c.Position = p;
                break;
            }
            if (c.Position == Vector2.Zero) c.Position = from.GlobalPosition + Vector2.Right * HuntMinDistance;

            string area = map != null ? BiomeCatalog.GetDisplayName(map.GetBiomeAt(c.Position)) : "Wildnis";
            c.Hint = $"im {Direction(c.Position - from.GlobalPosition)}, Gegend: {area}";
            Active = c;
            EmitSignal(SignalName.Announcement, $"Jagdauftrag: {c.FullName} – zuletzt gesehen {c.Hint}.", 6f);
            return c.Hint;
        }

        public void Abandon()
        {
            if (Active?.Enemy != null && IsInstanceValid(Active.Enemy)) Active.Enemy.QueueFree();
            Active = null;
        }

        public static string Direction(Vector2 d)
        {
            string[] names = { "Osten", "Südosten", "Süden", "Südwesten", "Westen", "Nordwesten", "Norden", "Nordosten" };
            int i = Mathf.PosMod(Mathf.RoundToInt(d.Angle() / (Mathf.Tau / 8f)), 8);
            return names[i];
        }

        private void UpdateHunt()
        {
            var c = Active;
            if (c == null || c.Spawned) return;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && !p.IsDead && p.GlobalPosition.DistanceTo(c.Position) <= HuntSpawnRange)
                {
                    SpawnTarget(c);
                    return;
                }
        }

        private void SpawnTarget(HuntContract c)
        {
            var spawner = GameWorld.Instance?.Spawner;
            if (spawner == null) return;
            c.Spawned = true;
            c.Enemy = spawner.SpawnCustom(c.Position, e =>
            {
                e.MakeElite();
                e.ApplyModifiers(hpMul: c.HpMul, damageMul: c.DamageMul, scaleMul: 1.25f, tint: c.Tint);
                e.Persistent = true;
                e.DisplayTitle = c.TargetName;
                e.AddToGroup("hunt_target");
            });
            if (c.Enemy == null) { c.Spawned = false; return; }
            c.Enemy.EnemyDied += (_, _, _, _) => CompleteHunt(c);
            EmitSignal(SignalName.Announcement, $"{c.FullName} ist nah!", 3f);
        }

        private void CompleteHunt(HuntContract c)
        {
            if (Active != c) return;
            Active = null;
            var economy = GameWorld.Instance?.Experience;
            economy?.AddGoldToAll(c.RewardGold);
            economy?.AddMaterialToAll(c.RewardMaterial, c.RewardMaterialCount);
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p) p.SetManager?.AddItem(VillageServices.RollItem(VillageServices.GambleKind.Schmuck, minRarity: ItemRarity.Magic));
            EmitSignal(SignalName.Announcement, $"Jagd erfolgreich: {c.FullName}! Belohnung: {c.Reward}.", 6f);
            Progression.MemoryTracker.Instance?.AwardAll(Progression.MemoryTracker.HuntReward, null);
            if (Offers.Count == 0) RefreshOffers();
        }
    }
}
