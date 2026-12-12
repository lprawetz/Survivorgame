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

        private static readonly BiomeType[] CalmBiomes = { BiomeType.Meadow, BiomeType.Highland, BiomeType.WetMeadow, BiomeType.Forest };
        private static readonly BiomeType[] Blocked =
        {
            BiomeType.Water, BiomeType.FrozenWater, BiomeType.Mountains, BiomeType.IceMountain,
            BiomeType.Volcano, BiomeType.HeroTomb, BiomeType.Island, BiomeType.DragonGraveyard,
        };
        private static readonly string[] Cultures = { "Berg/Erde", "Wasser", "Wind", "Tod", "Feuer", "Überregional" };

        public override void _EnterTree() => Instance = this;
        public override void _ExitTree() { if (Instance == this) Instance = null; }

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
                    if (!TryCandidate(map, cell, cellPx, out Vector2 pos)) continue;
                    if (pos.DistanceTo(center) > LoadRange) continue;
                    _loaded[cell] = CreateVillage(cell, pos);
                }

            foreach (var (cell, v) in new List<KeyValuePair<Vector2I, Village>>(_loaded))
                if (!IsInstanceValid(v) || v.GlobalPosition.DistanceTo(center) > UnloadRange)
                {
                    if (IsInstanceValid(v)) v.QueueFree();
                    _loaded.Remove(cell);
                }
        }

        // Kandidaten je Zelle (gecacht) – für Abfragen wie „Wächst hier ein Baum?“
        private readonly Dictionary<Vector2I, Vector2?> _siteCache = new();

        /// <summary>true, wenn an dieser Stelle ein Dorf steht oder stehen wird (auch wenn es noch nicht geladen ist).</summary>
        public bool IsVillageSite(Vector2 pos, float margin)
        {
            var map = GameWorld.Instance?.Map;
            if (map == null) return false;
            float cellPx = CellTiles * map.TileSizePx;
            int cx = Mathf.FloorToInt(pos.X / cellPx), cy = Mathf.FloorToInt(pos.Y / cellPx);
            float r = Village.Radius + margin;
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

        private int CellHash(Vector2I cell) => (int)((uint)(cell.X * 73856093) ^ (uint)(cell.Y * 19349663) ^ (uint)(_seed * 83492791));

        /// <summary>Kandidatenpunkt einer Zelle (deterministisch) – true, wenn dort ein Dorf stehen kann.</summary>
        private bool TryCandidate(MapGenerator map, Vector2I cell, float cellPx, out Vector2 pos)
        {
            var rng = new RandomNumberGenerator { Seed = (ulong)(uint)CellHash(cell) };
            pos = new Vector2((cell.X + rng.RandfRange(0.2f, 0.8f)) * cellPx, (cell.Y + rng.RandfRange(0.2f, 0.8f)) * cellPx);
            if (rng.Randf() > 0.75f) return false;                    // nicht jede Zelle hat ein Dorf
            if (pos.Length() < StartClearance) return false;
            if (System.Array.IndexOf(CalmBiomes, map.GetBiomeAt(pos)) < 0) return false;
            for (int i = 0; i < 8; i++)                                // rundherum begehbar?
            {
                var b = map.GetBiomeAt(pos + Vector2.FromAngle(Mathf.Tau * i / 8f) * (Village.Radius + 80f));
                if (System.Array.IndexOf(Blocked, b) >= 0) return false;
            }
            return true;
        }

        private Village CreateVillage(Vector2I cell, Vector2 pos)
        {
            int h = CellHash(cell);
            var v = new Village
            {
                Cell           = cell,
                Seed           = h,
                VillageName    = Core.WorldAtlas.ForRun(this).FindVillage(cell)?.Name ?? UnknownName,
                Culture        = Cultures[Mathf.PosMod(h / 7, Cultures.Length)],
                GlobalPosition = pos,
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
                    if (node is not Player p || p.IsDead || p.GlobalPosition.DistanceTo(v.GlobalPosition) > Village.Radius + 60f) continue;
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

        private static string Direction(Vector2 d)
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
