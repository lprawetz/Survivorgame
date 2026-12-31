using Godot;
using System.Collections.Generic;
using SurvivorGame.Combat;
using SurvivorGame.Core;

namespace SurvivorGame.Legendary
{
    /// <summary>
    /// Legendäre Waffen und Legendäre Gegner während einer Runde:
    ///
    ///   - Rucksack: gemeinsamer Bruchstück-Beutel der Gruppe. Er gilt nur für diese Runde – was nicht
    ///     in einer Dorftruhe (SaveSystem, sofort gespeichert) liegt, ist am Rundenende verloren.
    ///   - Drops: Es fallen nur Bruchstücke, die noch fehlen (gezählt über Rucksack, Truhe, Boden und
    ///     bereits geschmiedete Waffen).
    ///   - Horte: Legendäre Gegner haben feste Orte (deterministisch aus dem Weltseed, wie die
    ///     Legendären Schmieden). In jeder großen Zelle liegt höchstens ein Hort, im Biom seines Gegners.
    ///     In der Nähe der Gruppe erscheint der Gegner samt Gefolge. Besiegt bleibt er einige geschaffte
    ///     Runden weg (WorldAtlas.FoeReturns – zählt wie die Karte nur, wenn die Runde geschafft wird).
    /// </summary>
    public partial class LegendaryManager : Node
    {
        public static LegendaryManager Instance { get; private set; }

        // ─── Dropchancen (Richtwert: ein Bruchstück alle 2–3 Runden) ──────
        public const float FoeBodyChance  = 0.20f;   // eines seiner Leib-Bruchstücke
        public const float FoeAnyChance   = 0.05f;   // sonst ein beliebiges fehlendes
        public const float BossChance     = 0.06f;
        public const float EliteChance    = 0.003f;
        public const float TreasureChance = 0.015f;  // Schatz-Caches
        public const int   FoeMemories    = 3;

        // ─── Horte ────────────────────────────────────────────────────────
        [Export] public int   CellTiles      { get; set; } = 150;     // 150 × 64 px = 9600 px
        [Export] public float CellChance     { get; set; } = 0.55f;
        [Export] public float StartClearance { get; set; } = 3500f;
        [Export] public float SpawnRange     { get; set; } = 1400f;
        [Export] public float DiscoverRange  { get; set; } = 900f;
        [Export] public float UnloadRange    { get; set; } = 4200f;
        [Export] public int   Guards         { get; set; } = 6;

        public static readonly Color FoeColor      = new("C50520");  // Gefahr_3
        public static readonly Color FragmentColor = new("FDCA3A");  // Bernstein_4

        /// <summary>Bruchstücke im Rucksack der Gruppe (nur diese Runde).</summary>
        public List<string> Bag { get; } = new();

        /// <summary>Rucksack hat sich geändert (UI aktualisieren).</summary>
        public event System.Action BagChanged;

        private readonly HashSet<string> _onGround = new();
        private readonly Dictionary<string, EnemyBase> _foes = new();   // Hort-Schlüssel → lebender Gegner
        private readonly Dictionary<Vector2I, Lair?> _lairCache = new();
        private readonly RandomNumberGenerator _rng = new();
        private SaveSystem _save;
        private int   _seed;
        private float _scanTimer;

        public readonly record struct Lair(string Key, Foe Foe, Vector2I Cell, Vector2 Position);

        public override void _EnterTree() => Instance = this;

        public override void _ExitTree()
        {
            if (Instance == this) Instance = null;
            EnemyBase.Killed -= OnAnyKilled;
            EnemyBase.WetVulnerability = 0f;
        }

        public override void _Ready()
        {
            _rng.Randomize();
            _save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            _seed = _save?.WorldSeed ?? 1;
            EnemyBase.Killed += OnAnyKilled;
            // Gruppenweite Waffenboni (Spieler sind zu diesem Zeitpunkt schon gespawnt)
            float wet = 0f;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p) wet = Mathf.Max(wet, p.Tree.Get("w:wet_vuln"));
            EnemyBase.WetVulnerability = wet;
        }

        public override void _Process(double delta)
        {
            _scanTimer -= (float)delta;
            if (_scanTimer > 0f) return;
            _scanTimer = 0.5f;
            ScanLairs();
        }

        // ═══ Bruchstücke ══════════════════════════════════════════════════

        /// <summary>Hat die Gruppe dieses Bruchstück schon (Rucksack, Truhe, Boden, geschmiedete Waffe)?</summary>
        public bool IsKnown(string fragmentId)
        {
            var f = LegendaryCatalog.Fragment(fragmentId);
            if (f == null) return true;
            return Bag.Contains(fragmentId) || _onGround.Contains(fragmentId)
                || (_save?.ChestContains(fragmentId) ?? false) || (_save?.HasWeapon(f.WeaponId) ?? false);
        }

        public List<Fragment> Missing()
        {
            var list = new List<Fragment>();
            foreach (var f in LegendaryCatalog.AllFragments)
                if (!IsKnown(f.Id)) list.Add(f);
            return list;
        }

        /// <summary>Würfelt auf ein fehlendes Bruchstück und lässt es an der Stelle fallen.</summary>
        public bool TryDropAny(Vector2 position, float chance, bool fromBoss = false)
        {
            if (_rng.Randf() >= chance) return false;
            var missing = Missing();
            if (missing.Count == 0) return false;
            string id = missing[_rng.RandiRange(0, missing.Count - 1)].Id;
            Drop(position, id);
            if (fromBoss) _bossDrops.Add(id);
            return true;
        }

        // Bruchstücke, die der Endboss fallen gelassen hat
        private readonly HashSet<string> _bossDrops = new();

        /// <summary>
        /// Nach dem Sieg beim Verlassen der Runde: Boss-Bruchstücke, die noch am Boden liegen oder im
        /// Rucksack stecken, wandern in die Dorftruhe (sonst gingen sie mit dem Rundenende verloren).
        /// Gibt die Anzahl zurück.
        /// </summary>
        public int SecureBossDrops()
        {
            int n = 0;
            foreach (var id in _bossDrops)
            {
                bool loose = Bag.Remove(id) | _onGround.Remove(id);
                if (!loose || _save == null) continue;
                _save.ChestAdd(id);
                n++;
            }
            _bossDrops.Clear();
            if (n > 0) BagChanged?.Invoke();
            return n;
        }

        /// <summary>Bruchstück sichtbar zu Boden fallen lassen (wird bei Berührung eingesammelt).</summary>
        public void Drop(Vector2 position, string fragmentId)
        {
            if (LegendaryCatalog.Fragment(fragmentId) == null || IsKnown(fragmentId)) return;
            _onGround.Add(fragmentId);
            var drop = new FragmentDrop { FragmentId = fragmentId, GlobalPosition = position };
            Callable.From(() => GameWorld.AddToWorld(this, drop)).CallDeferred();
        }

        /// <summary>Von FragmentDrop beim Einsammeln aufgerufen.</summary>
        public void Collect(string fragmentId)
        {
            _onGround.Remove(fragmentId);
            var f = LegendaryCatalog.Fragment(fragmentId);
            if (f == null || Bag.Contains(fragmentId)) return;
            Bag.Add(fragmentId);
            BagChanged?.Invoke();
            UI.DiscoveryBanner.Show($"{f.Weapon.Name} · {ProgressText(f.Weapon)}", f.Name, f.Weapon.Accent);
            if (CountInBag(f.Weapon) == 3)
                (GameWorld.Instance?.VillageSystem)?.EmitSignal(Villages.VillageManager.SignalName.Announcement,
                    $"Alle Bruchstücke von {f.Weapon.Name} gefunden! Bringt sie zu einer Legendären Schmiede.", 6f);
        }

        /// <summary>Bruchstücke einer Waffe in Rucksack und Truhe zusammen.</summary>
        /// <summary>Bruchstücke dieser Waffe im Rucksack (zählt fürs Schmieden).</summary>
        public int CountInBag(Weapon w)
        {
            int n = 0;
            foreach (var f in w.Fragments) if (Bag.Contains(f.Id)) n++;
            return n;
        }

        /// <summary>Bruchstücke dieser Waffe in der Dorftruhe (ohne die, die auch im Rucksack sind).</summary>
        public int CountInChest(Weapon w)
        {
            int n = 0;
            foreach (var f in w.Fragments) if (!Bag.Contains(f.Id) && (_save?.ChestContains(f.Id) ?? false)) n++;
            return n;
        }

        /// <summary>Anzeige „2/3 im Rucksack (+1 in der Truhe)“ – Rucksack und Truhe getrennt, damit nichts zu hoch wirkt.</summary>
        public string ProgressText(Weapon w)
        {
            int chest = CountInChest(w);
            return $"{CountInBag(w)}/3 im Rucksack" + (chest > 0 ? $" (+{chest} in der Truhe)" : "");
        }

        public bool BagHasAll(Weapon w)
        {
            foreach (var f in w.Fragments) if (!Bag.Contains(f.Id)) return false;
            return true;
        }

        // ─── Truhe ────────────────────────────────────────────────────────

        public bool Deposit(string fragmentId)
        {
            if (!Bag.Remove(fragmentId)) return false;
            _save?.ChestAdd(fragmentId);
            BagChanged?.Invoke();
            return true;
        }

        public bool Withdraw(string fragmentId)
        {
            if (_save == null || !_save.ChestRemove(fragmentId)) return false;
            if (!Bag.Contains(fragmentId)) Bag.Add(fragmentId);
            BagChanged?.Invoke();
            return true;
        }

        // ─── Schmieden ────────────────────────────────────────────────────

        public const int ForgeGold = 500;

        /// <summary>Neu schmieden: verbraucht die drei Bruchstücke aus dem Rucksack, schaltet die Waffe dauerhaft frei.</summary>
        public bool Forge(Weapon w)
        {
            if (w == null || !BagHasAll(w) || (_save?.HasWeapon(w.Id) ?? true)) return false;
            foreach (var f in w.Fragments) Bag.Remove(f.Id);
            _save.UnlockWeapon(w.Id);
            if (_save.GetEquippedWeapon(w.CharacterId) == null) _save.SetEquippedWeapon(w.CharacterId, w.Id);
            BagChanged?.Invoke();
            return true;
        }

        // ═══ Drops anderer Quellen ════════════════════════════════════════

        private void OnAnyKilled(EnemyBase e)
        {
            if (!IsInstanceValid(e) || e.Summoned || e.IsInGroup("legendary_foe")) return;
            if (Villages.Village.AllPlayersInside) return; // Rast im Dorf: keine Beute
            if (e.IsBoss) TryDropAny(e.GlobalPosition, BossChance, fromBoss: true);
            else if (e.IsElite) TryDropAny(e.GlobalPosition, EliteChance);
        }

        // ═══ Horte Legendärer Gegner ══════════════════════════════════════

        private int CellHash(Vector2I cell) =>
            (int)((uint)(cell.X * 73856093) ^ (uint)(cell.Y * 19349663) ^ (uint)(_seed * 83492791) ^ 0x1E6E7Du);

        /// <summary>Hort einer Zelle (deterministisch aus dem Seed, gecacht).</summary>
        public Lair? LairInCell(Vector2I cell)
        {
            if (_lairCache.TryGetValue(cell, out var cached)) return cached;
            var map = GameWorld.Instance?.Map;
            if (map == null) return null;
            Lair? lair = FindLair(map, cell);
            _lairCache[cell] = lair;
            return lair;
        }

        /// <summary>
        /// Gerücht für den Wirt: der nächste Hort im Umkreis von zwei Zellen, den die Gruppe noch nicht
        /// entdeckt hat und dessen Gegner nicht besiegt ist. Nur Richtung und Gegend – kein Kartenpunkt.
        /// </summary>
        public (Foe Foe, string Where)? Rumor(Vector2 from)
        {
            var map = GameWorld.Instance?.Map;
            var atlas = GameWorld.Instance?.Atlas;
            if (map == null || atlas == null) return null;
            float cellPx = CellTiles * map.TileSizePx;
            int cx = Mathf.FloorToInt(from.X / cellPx), cy = Mathf.FloorToInt(from.Y / cellPx);
            Lair? best = null; float bestD = float.MaxValue;
            for (int x = cx - 2; x <= cx + 2; x++)
                for (int y = cy - 2; y <= cy + 2; y++)
                {
                    if (LairInCell(new Vector2I(x, y)) is not Lair l) continue;
                    if (atlas.FindLair(l.Key) != null || atlas.IsFoeDefeated(l.Key)) continue;
                    float d = l.Position.DistanceTo(from);
                    if (d < bestD) { bestD = d; best = l; }
                }
            if (best is not Lair lair) return null;
            string far = bestD < cellPx * 0.8f ? "nicht weit" : bestD < cellPx * 1.6f ? "ein gutes Stück" : "weit";
            string area = BiomeCatalog.GetDisplayName(map.GetBiomeAt(lair.Position));
            return (lair.Foe, $"{far} im {Villages.VillageManager.Direction(lair.Position - from)}, Gegend: {area}");
        }

        /// <summary>true, wenn hier (im Abstand margin) ein Hort liegt – z. B. damit dort kein Händler lagert.</summary>
        public bool IsLairSite(Vector2 pos, float margin)
        {
            var map = GameWorld.Instance?.Map;
            if (map == null) return false;
            float cellPx = CellTiles * map.TileSizePx;
            int cx = Mathf.FloorToInt(pos.X / cellPx), cy = Mathf.FloorToInt(pos.Y / cellPx);
            for (int x = cx - 1; x <= cx + 1; x++)
                for (int y = cy - 1; y <= cy + 1; y++)
                    if (LairInCell(new Vector2I(x, y)) is Lair l && l.Position.DistanceTo(pos) < margin) return true;
            return false;
        }

        /// <summary>Alle Horte in einem Bereich als Kreise (x, y, Radius).</summary>
        public void CollectSites(Rect2 area, List<Vector3> into)
        {
            var map = GameWorld.Instance?.Map;
            if (map == null) return;
            float cellPx = CellTiles * map.TileSizePx;
            for (int x = Mathf.FloorToInt(area.Position.X / cellPx); x <= Mathf.FloorToInt(area.End.X / cellPx); x++)
                for (int y = Mathf.FloorToInt(area.Position.Y / cellPx); y <= Mathf.FloorToInt(area.End.Y / cellPx); y++)
                    if (LairInCell(new Vector2I(x, y)) is Lair l) into.Add(new Vector3(l.Position.X, l.Position.Y, 300f));
        }

        private Lair? FindLair(MapGenerator map, Vector2I cell)
        {
            float cellPx = CellTiles * map.TileSizePx;
            var rng = new RandomNumberGenerator { Seed = (ulong)(uint)CellHash(cell) };
            if (rng.Randf() > CellChance) return null;
            for (int attempt = 0; attempt < 16; attempt++)
            {
                var p = new Vector2((cell.X + rng.RandfRange(0.12f, 0.88f)) * cellPx, (cell.Y + rng.RandfRange(0.12f, 0.88f)) * cellPx);
                if (p.Length() < StartClearance) continue;
                if (map.Basins != null)
                {
                    if (BasinFoe(map, ref p, rng) is { } here) return new Lair($"{here.Id}@{cell.X},{cell.Y}", here, cell, p);
                    continue;
                }
                var foe = LegendaryCatalog.FoeForBiome(map.GetBiomeAt(p));
                if (foe == null) continue;
                // Gebirge, Eisberge und Wasser sind nicht begehbar: der Hort liegt dann am nächsten begehbaren Rand
                if (!Walkable(map.GetBiomeAt(p)) && !TryShore(q => map.GetBiomeAt(q), ref p, rng)) continue;
                if (Tombs.IslandManager.Instance?.IsUnreachableIsland(p) == true) continue;   // Insel ohne Steg und Fähre
                if (map.NearForcedTomb(map.WorldToTile(p), 4)) continue;                         // nicht auf eine Grabinsel
                return new Lair($"{foe.Id}@{cell.X},{cell.Y}", foe, cell, p);
            }
            return null;
        }

        private const float VillageGap = 500f;   // px zwischen Dorfrand und Hort
        private const int   MinLand    = 3000;   // Kacheln: kleinere Flecken gelten als Insel

        /// <summary>
        /// Welten aus Flussgebieten: Gegner für den Punkt p, der dabei an den nächsten begehbaren Rand rückt; null = hier keiner.
        /// Offenes Wasser gehört der Gezeitenmutter. Fragt nur das natürliche Gelände und die Dörfer, damit der Hort nicht davon
        /// abhängt, ob ein Grab schon berechnet ist (Grabinseln haben rundum offenes Wasser, ein Ufer liegt nie darauf).
        /// </summary>
        private static Foe BasinFoe(MapGenerator map, ref Vector2 p, RandomNumberGenerator rng)
        {
            BiomeType At(Vector2 q) { var t = map.WorldToTile(q); return map.Basins.Tile(t.X, t.Y); }
            var tile = map.WorldToTile(p);
            var biome = At(p);
            var foe = map.Basins.IsLakeOrSea(tile.X, tile.Y) ? LegendaryCatalog.Foe(LegendaryCatalog.ShoreFoe) : LegendaryCatalog.FoeForBiome(biome);
            if (foe == null) return null;
            if (!Walkable(biome) && !TryShore(At, ref p, rng)) return null;
            if (Villages.VillageManager.Instance?.IsVillageSite(p, VillageGap) == true) return null;
            return OnMainland(map, map.WorldToTile(p)) ? foe : null;
        }

        /// <summary>Hängt an dieser Kachel genug Land, das man zu Fuß erreicht (auch durch Furten)?</summary>
        private static bool OnMainland(MapGenerator map, Vector2I from)
        {
            var seen = new HashSet<Vector2I> { from };
            var next = new Queue<Vector2I>(seen);
            while (next.Count > 0 && seen.Count < MinLand)
            {
                var c = next.Dequeue();
                foreach (var d in new[] { Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down })
                    if (!seen.Contains(c + d) && map.Basins.Tile(c.X + d.X, c.Y + d.Y) is not (BiomeType.Water or BiomeType.Lava)) { seen.Add(c + d); next.Enqueue(c + d); }
            }
            return seen.Count >= MinLand;
        }

        private static bool Walkable(BiomeType b) =>
            b is not (BiomeType.Water or BiomeType.FrozenWater or BiomeType.Mountains or BiomeType.IceMountain or BiomeType.Volcano or BiomeType.Shallows or BiomeType.Lava);

        private static bool TryShore(System.Func<Vector2, BiomeType> biomeAt, ref Vector2 p, RandomNumberGenerator rng)
        {
            float start = rng.RandfRange(0f, Mathf.Tau);
            for (float d = 160f; d <= 1400f; d += 160f)
                for (int i = 0; i < 12; i++)
                {
                    var q = p + Vector2.FromAngle(start + Mathf.Tau * i / 12f) * d;
                    if (Walkable(biomeAt(q))) { p = q; return true; }
                }
            return false;
        }

        private void ScanLairs()
        {
            var map = GameWorld.Instance?.Map;
            var atlas = GameWorld.Instance?.Atlas;
            if (map == null || atlas == null) return;
            Vector2 center = GroupCenter();
            if (center == Vector2.Inf) return;

            float cellPx = CellTiles * map.TileSizePx;
            int cx = Mathf.FloorToInt(center.X / cellPx), cy = Mathf.FloorToInt(center.Y / cellPx);
            for (int x = cx - 1; x <= cx + 1; x++)
                for (int y = cy - 1; y <= cy + 1; y++)
                {
                    if (LairInCell(new Vector2I(x, y)) is not Lair lair) continue;
                    float d = NearestPlayerDistance(lair.Position);

                    if (d <= DiscoverRange && atlas.FindLair(lair.Key) == null)
                    {
                        atlas.AddLair(lair.Cell, lair.Position, lair.Foe.FullName, lair.Key);
                        UI.DiscoveryBanner.Show(atlas.IsFoeDefeated(lair.Key) ? "Verlassener Hort" : "Legendärer Gegner gesichtet",
                                                lair.Foe.FullName, FoeColor);
                    }
                    if (d <= SpawnRange && !_foes.ContainsKey(lair.Key) && !atlas.IsFoeDefeated(lair.Key))
                        SpawnFoe(lair);
                }

            // Weit zurückgelassene Gegner verschwinden (erscheinen beim nächsten Besuch erneut)
            foreach (var (key, e) in new List<KeyValuePair<string, EnemyBase>>(_foes))
            {
                if (!IsInstanceValid(e) || e.IsDead) { _foes.Remove(key); continue; }
                if (NearestPlayerDistance(e.GlobalPosition) > UnloadRange) { _foes.Remove(key); e.QueueFree(); }
            }
        }

        private void SpawnFoe(Lair lair)
        {
            var spawner = GameWorld.Instance?.Spawner;
            var scene = Combat.Enemies.SynergyCatalog.Load(lair.Foe.ScenePath);
            if (spawner == null || scene == null) return;

            // Eigenes Sprite je Gegner (Tools/EnemyArt/Export-LegendaryFoes.ps1); ohne Bild: eingefärbte Grundform
            string texPath = $"res://Assets/Characters/Enemies/Legendary/{lair.Foe.Id}.png";
            var tex = ResourceLoader.Exists(texPath) ? GD.Load<Texture2D>(texPath) : null;

            var foe = spawner.SpawnSupport(scene, lair.Position, e =>
            {
                if (tex != null && e.GetNodeOrNull<Sprite2D>("Sprite2D") is { } spr) spr.Texture = tex;
                e.ApplyModifiers(hpMul: 30f, damageMul: 2.2f, speedMul: 0.9f, scaleMul: 2f, tint: tex != null ? Colors.White : lair.Foe.Tint);
                e.Persistent   = true;
                e.Summoned     = false;
                e.DisplayTitle = lair.Foe.FullName;
                e.AggroRange   = 480f;  // bewacht seinen Hort
                e.LeashRange   = 1300f;
                e.AddToGroup("legendary_foe");
            }, ignoreLimit: true);
            if (foe == null) return;
            foe.AddChild(new LegendaryFoeBrain { Name = "FoeBrain", Data = lair.Foe }); // Spezialangriffe, zweite Phase
            _foes[lair.Key] = foe;
            string key = lair.Key;
            var data = lair.Foe;
            foe.EnemyDied += (pos, _, _, _) => OnFoeKilled(key, data, pos);

            for (int i = 0; i < Guards; i++)
            {
                var at = lair.Position + Vector2.FromAngle(Mathf.Tau * i / Guards) * 140f;
                bool elite = i % 3 == 0;
                spawner.SpawnBiomeEnemy(at, e => { if (elite) e.MakeElite(); });
            }
        }

        /// <summary>
        /// Beute aus dem Pool der Legendären Gegner (z. B. für den Kryptalord eines Heldengrabs):
        /// mit Chance ein fehlendes Bruchstück, dazu ein sicherer magischer Gegenstand.
        /// </summary>
        public void DropBossLoot(Vector2 pos)
        {
            TryDropAny(pos + new Vector2(24, 0), FoeAnyChance);
            var kinds = (Villages.VillageServices.GambleKind[])System.Enum.GetValues(typeof(Villages.VillageServices.GambleKind));
            var item = Villages.VillageServices.RollItem(kinds[_rng.RandiRange(0, kinds.Length - 1)], Equipment.ItemRarity.Magic);
            ItemDrop.Drop(this, pos, item, 1.6f);
        }

        private void OnFoeKilled(string key, Foe foe, Vector2 pos)
        {
            _foes.Remove(key);
            var atlas = GameWorld.Instance?.Atlas;
            atlas?.MarkFoeDefeated(key);
            if (atlas != null && atlas.FindLair(key) == null && LairFromKey(key) is Lair lair)
                atlas.AddLair(lair.Cell, lair.Position, foe.FullName, key);

            UI.DiscoveryBanner.Show("Legendärer Gegner besiegt", foe.FullName, FoeColor);
            Progression.MemoryTracker.Instance?.AwardAll(FoeMemories, $"{foe.Name} besiegt");

            // Leib-Bruchstück mit besserer Chance, sonst ein beliebiges fehlendes
            bool dropped = false;
            if (!IsKnown(foe.BodyFragmentId) && _rng.Randf() < FoeBodyChance) { Drop(pos, foe.BodyFragmentId); dropped = true; }
            if (!dropped) TryDropAny(pos + new Vector2(24, 0), FoeAnyChance);

            // Ein sicherer magischer Gegenstand
            var kinds = (Villages.VillageServices.GambleKind[])System.Enum.GetValues(typeof(Villages.VillageServices.GambleKind));
            var item = Villages.VillageServices.RollItem(kinds[_rng.RandiRange(0, kinds.Length - 1)], Equipment.ItemRarity.Magic);
            ItemDrop.Drop(this, pos, item, 1.6f);
        }

        /// <summary>Hort aus seinem Schlüssel „foeId@x,y“ (null, wenn die Zelle keinen solchen Hort hat).</summary>
        public Lair? LairFromKey(string key)
        {
            int at = key.IndexOf('@');
            if (at < 0) return null;
            var parts = key[(at + 1)..].Split(',');
            if (parts.Length != 2 || !int.TryParse(parts[0], out int x) || !int.TryParse(parts[1], out int y)) return null;
            return LairInCell(new Vector2I(x, y)) is Lair l && l.Key == key ? l : null;
        }

        /// <summary>Lebender Legendärer Gegner (für Minikarte/HUD).</summary>
        public IEnumerable<EnemyBase> ActiveFoes
        {
            get { foreach (var e in _foes.Values) if (IsInstanceValid(e) && !e.IsDead) yield return e; }
        }

        // ═══ Spielstand ═══════════════════════════════════════════════════

        public Godot.Collections.Dictionary CaptureState()
        {
            var bag = new Godot.Collections.Array();
            foreach (var id in Bag) bag.Add(id);
            // Am Boden liegende Bruchstücke landen beim Speichern im Rucksack
            foreach (var id in _onGround) bag.Add(id);
            return new Godot.Collections.Dictionary { ["bag"] = bag };
        }

        public void RestoreState(Godot.Collections.Dictionary d)
        {
            Bag.Clear();
            foreach (var v in SessionSave.Arr(d, "bag"))
            {
                string id = v.AsString();
                if (LegendaryCatalog.Fragment(id) != null && !Bag.Contains(id) && !IsKnown(id)) Bag.Add(id);
            }
            BagChanged?.Invoke();
        }

        // ─── Hilfen ───────────────────────────────────────────────────────

        private float NearestPlayerDistance(Vector2 pos)
        {
            float best = float.MaxValue;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && !p.IsDead) best = Mathf.Min(best, p.GlobalPosition.DistanceTo(pos));
            return best;
        }

        private Vector2 GroupCenter()
        {
            Vector2 sum = Vector2.Zero; int n = 0;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && !p.IsDead) { sum += p.GlobalPosition; n++; }
            return n == 0 ? Vector2.Inf : sum / n;
        }
    }
}
