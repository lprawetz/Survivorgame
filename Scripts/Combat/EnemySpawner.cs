using Godot;
using System;
using System.Collections.Generic;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// Spawnt Gegner außerhalb des Bildschirms um zufällige lebende Spieler.
    /// Schwierigkeit und Spawn-Rate steigen über Zeit.
    ///
    /// Gegnerwahl nach Biom an der Spawnposition (BiomeEnemyChance), sonst ein
    /// generischer Gegner. Coop: Spawnrate +15 % pro zusätzlichem Spieler,
    /// Gegner-HP +40 % pro zusätzlichem Spieler (EnemyBase.ApplyScaling).
    ///
    /// Nach BossSpawnTime (30 Minuten) erscheint der Endboss. Solange er lebt, bringt nur noch
    /// jeder vierte Spawn-Takt einen einzelnen Gegner, höchstens BossFightMaxEnemies gleichzeitig.
    ///
    /// Einkesselung: ab Minute 4 alle 2 Minuten ein Gegnerring mit einer Lücke (SpawnSwarm).
    /// Material-Drops: jeder Tod meldet sich über EnemyBase.Killed; Material je nach Biom (MaterialDrop).
    /// </summary>
    public partial class EnemySpawner : Node
    {
        [Export] public PackedScene[] GenericEnemies { get; set; } = Array.Empty<PackedScene>();
        [Export] public PackedScene[] FrostEnemies   { get; set; } = Array.Empty<PackedScene>();
        [Export] public PackedScene[] FireEnemies    { get; set; } = Array.Empty<PackedScene>();
        [Export] public PackedScene[] DesertEnemies  { get; set; } = Array.Empty<PackedScene>();
        [Export] public PackedScene[] SwampEnemies   { get; set; } = Array.Empty<PackedScene>();
        [Export] public PackedScene   BossScene      { get; set; }

        [Export] public float BaseSpawnInterval          { get; set; } = 2.0f;
        [Export] public float MinSpawnInterval           { get; set; } = 0.5f;
        [Export] public float SpawnMargin                { get; set; } = 120f;  // px außerhalb des Bildes
        [Export] public float DifficultyIncreaseInterval { get; set; } = 30f;
        [Export] public float BossSpawnTime              { get; set; } = 1800f; // 30 Minuten
        [Export] public float BiomeEnemyChance           { get; set; } = 0.75f;
        [Export] public int   MaxEnemies                 { get; set; } = 300;

        // Bosskampf: deutlich weniger normale Gegner, damit der Kampf gegen die Gewitterschwinge im Mittelpunkt steht
        [Export] public float BossFightSpawnChance       { get; set; } = 0.25f; // Anteil der Spawn-Takte, die noch Gegner bringen
        [Export] public int   BossFightMaxEnemies        { get; set; } = 40;

        // Champions: Grundchance + Zuwachs je Schwierigkeitsstufe, gedeckelt (spät jeder vierte Gegner)
        [Export] public float EliteBaseChance            { get; set; } = 0.02f;
        [Export] public float EliteChancePerLevel        { get; set; } = 0.005f;
        [Export] public float EliteMaxChance             { get; set; } = 0.25f;

        // Einkesselung: Ab FirstSwarmTime alle SwarmInterval Sekunden ein Ring aus Gegnern rund um
        // das Bild, der auf die Gruppe zuläuft. Eine Lücke im Ring lässt immer einen Ausweg.
        [Export] public float FirstSwarmTime             { get; set; } = 240f;
        [Export] public float SwarmInterval              { get; set; } = 120f;
        [Export] public float SwarmGapDegrees            { get; set; } = 50f;

        // Materialien: Chance je normalem Gegner; Champions immer, der Boss reichlich
        [Export] public float MaterialDropChance         { get; set; } = 0.04f;
        [Export] public int   MaxMaterialDrops           { get; set; } = 80;

        [Signal] public delegate void DropCollectedEventHandler(int experience, int gold);
        [Signal] public delegate void BossSpawnedEventHandler();
        [Signal] public delegate void BossDefeatedEventHandler();

        private Timer _spawnTimer;
        private Timer _difficultyTimer;
        private Timer _bossTimer;
        private Timer _swarmTimer;
        private int   _difficultyLevel = 1;
        private bool  _bossSpawned;
        private bool  _bossDefeated;
        private readonly RandomNumberGenerator _rng = new();

        public float BossTimeLeft => _bossSpawned || _bossTimer == null ? 0f : (float)_bossTimer.TimeLeft;
        public int   DifficultyLevel => _difficultyLevel;
        /// <summary>Der Endboss ist erschienen und noch nicht besiegt.</summary>
        public bool  BossFightActive => _bossSpawned && !_bossDefeated;

        public override void _Ready()
        {
            _rng.Randomize();

            _spawnTimer = new Timer { WaitTime = BaseSpawnInterval, Autostart = true };
            _spawnTimer.Timeout += OnSpawnTimerTimeout;
            AddChild(_spawnTimer);

            _difficultyTimer = new Timer { WaitTime = DifficultyIncreaseInterval, Autostart = true };
            _difficultyTimer.Timeout += OnDifficultyTimerTimeout;
            AddChild(_difficultyTimer);

            _bossTimer = new Timer { WaitTime = BossSpawnTime, OneShot = true, Autostart = true };
            _bossTimer.Timeout += SpawnBoss;
            AddChild(_bossTimer);

            _swarmTimer = new Timer { WaitTime = FirstSwarmTime, Autostart = true };
            _swarmTimer.Timeout += () => { SpawnSwarm(); _swarmTimer.Start(SwarmInterval); };
            AddChild(_swarmTimer);

            EnemyBase.Killed += OnAnyEnemyKilled;

            // Spieler werden erst nach diesem _Ready gespawnt → Intervall danach berechnen
            CallDeferred(MethodName.UpdateSpawnInterval);
        }

        public override void _ExitTree() => EnemyBase.Killed -= OnAnyEnemyKilled;

        // ─── Einkesselung ─────────────────────────────────────────────────

        /// <summary>
        /// Ring aus Gegnern knapp außerhalb des Bildes, mit einer Lücke als Ausweg. Größe wächst mit
        /// der Schwierigkeit. Im Bosskampf aus, damit die Gewitterschwinge im Mittelpunkt steht.
        /// </summary>
        private void SpawnSwarm()
        {
            if (BossFightActive) return;
            var anchor = PickLivingPlayer();
            if (anchor == null) return;
            int room  = MaxEnemies - GetTree().GetNodesInGroup("enemy").Count;
            int count = Mathf.Min(room, 16 + _difficultyLevel);
            if (count < 8) return;

            var     camera = GetViewport().GetCamera2D();
            Vector2 center = camera?.GetScreenCenterPosition() ?? anchor.GlobalPosition;
            float   radius = GetViewport().GetVisibleRect().Size.Length() * 0.5f / Mathf.Max(0.1f, camera?.Zoom.X ?? 1f) + SpawnMargin * 0.5f;

            // Alle aus einem Biom-Pool, damit der Ring einheitlich aussieht
            var     scene = PickScene(center);
            float   gap   = Mathf.DegToRad(SwarmGapDegrees);
            float   start = _rng.RandfRange(0f, Mathf.Tau);
            for (int i = 0; i < count; i++)
            {
                float angle = start + gap * 0.5f + (Mathf.Tau - gap) * i / (count - 1);
                SpawnEnemyAt(center + Vector2.FromAngle(angle) * radius, scene, allowElite: false);
            }
        }

        // ─── Material-Drops ───────────────────────────────────────────────

        private void OnAnyEnemyKilled(EnemyBase e)
        {
            if (!IsInstanceValid(e)) return;
            if (e.LastHitBy != null && IsInstanceValid(e.LastHitBy)
                && Villages.Village.IsInside(e.LastHitBy.GlobalPosition)) return; // kein Farmen aus dem Dorf
            // Skilltree „Sammler“: der beste Wert der Gruppe zählt (Material geht an alle)
            float matBonus = 0f;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p) matBonus = Mathf.Max(matBonus, p.Tree.Get("g:mat"));
            DropItems(e);
            int drops = e.IsBoss ? 8 : e.IsElite ? 2 : _rng.Randf() < MaterialDropChance * (1f + matBonus) ? 1 : 0;
            if (e.IsElite && _rng.Randf() < matBonus * 0.5f) drops++;
            if (drops == 0) return;
            if (!e.IsBoss && GetTree().GetNodesInGroup("material_drop").Count >= MaxMaterialDrops) return;

            var map = GameWorld.Instance?.Map;
            var material = map != null ? Equipment.MaterialCatalog.ForBiome(map.GetBiomeAt(e.GlobalPosition))
                                       : Equipment.MaterialType.Erz;
            for (int i = 0; i < drops; i++)
            {
                // Der Boss lässt alle Sorten fallen, Champions das Material ihres Bioms
                var type = e.IsBoss ? (Equipment.MaterialType)(i % 6) : material;
                var drop = new MaterialDrop { Kind = type, Amount = e.IsBoss ? 2 : 1, GlobalPosition = e.GlobalPosition };
                CallDeferred(MethodName.AddDrop, drop);
            }
        }

        private void AddDrop(MaterialDrop drop) => GameWorld.AddToWorld(this, drop);

        // ─── Gegenstands-Drops ───────────────────────────────────────────
        // Gegenstände fallen sichtbar zu Boden (ItemDrop) und werden per Aktiv-Taste aufgehoben.

        [Export] public float ItemDropChance      { get; set; } = 0.002f; // normale Gegner
        [Export] public float EliteItemDropChance { get; set; } = 0.12f;  // Champions

        private void DropItems(EnemyBase e)
        {
            int count = e.IsBoss ? 3 : e.IsElite ? (_rng.Randf() < EliteItemDropChance ? 1 : 0) : (_rng.Randf() < ItemDropChance ? 1 : 0);
            var minRarity = e.IsBoss ? Equipment.ItemRarity.Magic : Equipment.ItemRarity.Normal;
            var kinds = (Villages.VillageServices.GambleKind[])System.Enum.GetValues(typeof(Villages.VillageServices.GambleKind));
            for (int i = 0; i < count; i++)
            {
                var item = Villages.VillageServices.RollItem(kinds[_rng.RandiRange(0, kinds.Length - 1)], minRarity);
                ItemDrop.Drop(this, e.GlobalPosition, item, e.IsBoss ? 1.6f : 1f);
            }
        }

        private static int PlayerCount(SceneTree tree) =>
            Mathf.Max(1, tree.GetNodesInGroup("player").Count);

        private void OnSpawnTimerTimeout()
        {
            int enemyCount = GetTree().GetNodesInGroup("enemy").Count;
            if (enemyCount >= MaxEnemies) return;
            if (BossFightActive && (enemyCount >= BossFightMaxEnemies || _rng.Randf() >= BossFightSpawnChance)) return;
            var anchor = PickLivingPlayer();
            if (anchor == null) return;

            // Mit steigendem Schwierigkeitsgrad mehr Gegner pro Welle (im Bosskampf immer nur einer)
            int spawnCount = BossFightActive ? 1 : 1 + (_difficultyLevel - 1) / 3;
            for (int i = 0; i < spawnCount; i++)
                SpawnEnemy(anchor);
        }

        private void SpawnEnemy(Player anchor)
        {
            Vector2 pos = RandomOffscreenPosition(anchor.GlobalPosition);
            SpawnEnemyAt(pos, PickScene(pos), allowElite: true);
        }

        private void SpawnEnemyAt(Vector2 pos, PackedScene scene, bool allowElite)
        {
            if (scene == null) return;

            var enemy = scene.Instantiate<EnemyBase>();
            enemy.GlobalPosition = pos;
            float eliteChance = Mathf.Min(EliteMaxChance, EliteBaseChance + EliteChancePerLevel * _difficultyLevel);
            if (allowElite && _rng.Randf() < eliteChance) enemy.MakeElite();
            enemy.ApplyScaling(_difficultyLevel, PlayerCount(GetTree()));
            enemy.EnemyDied += OnEnemyDied;
            GameWorld.AddToWorld(this, enemy);
        }

        /// <summary>
        /// Spawnt einen Gegner an einer festen Position (z. B. Grabwächter). configure wird vor
        /// der Schwierigkeits-Skalierung aufgerufen; Drops laufen wie bei normalen Gegnern.
        /// </summary>
        public EnemyBase SpawnCustom(Vector2 position, System.Action<EnemyBase> configure = null)
        {
            if (GenericEnemies.Length == 0) return null;
            var enemy = GenericEnemies[0].Instantiate<EnemyBase>();
            enemy.GlobalPosition = position;
            configure?.Invoke(enemy);
            enemy.ApplyScaling(_difficultyLevel, PlayerCount(GetTree()));
            enemy.EnemyDied += OnEnemyDied;
            GameWorld.AddToWorld(this, enemy);
            return enemy;
        }

        private PackedScene PickScene(Vector2 worldPos)
        {
            PackedScene[] pool = GenericEnemies;
            var map = GameWorld.Instance?.Map;
            if (map != null && _rng.Randf() < BiomeEnemyChance)
            {
                var biomePool = BiomePool(map.GetBiomeAt(worldPos));
                if (biomePool.Length > 0) pool = biomePool;
            }
            if (pool.Length == 0) pool = GenericEnemies;
            if (pool.Length == 0) return null;
            return pool[_rng.RandiRange(0, pool.Length - 1)];
        }

        private PackedScene[] BiomePool(BiomeType biome) => biome switch
        {
            BiomeType.IceWaste or BiomeType.IceMountain or BiomeType.FrozenWater or
            BiomeType.FrostCoast or BiomeType.GlacierShore or BiomeType.AshSnowSlope => FrostEnemies,

            BiomeType.Volcano or BiomeType.AshPlain or BiomeType.ScarredSlope => FireEnemies,

            BiomeType.Desert or BiomeType.SemiDesert or BiomeType.ColdSteppe => DesertEnemies,

            BiomeType.Swamp or BiomeType.WetMeadow => SwampEnemies,

            _ => Array.Empty<PackedScene>()
        };

        private void OnEnemyDied(Vector2 position, int experience, int gold, bool isBoss)
        {
            EmitSignal(SignalName.DropCollected, experience, gold);
            if (isBoss) _bossDefeated = true;
            if (isBoss)
                EmitSignal(SignalName.BossDefeated);
        }

        private void OnDifficultyTimerTimeout()
        {
            _difficultyLevel++;
            UpdateSpawnInterval();
        }

        private void UpdateSpawnInterval()
        {
            float interval = Mathf.Max(MinSpawnInterval, BaseSpawnInterval - _difficultyLevel * 0.08f);
            // Coop: mehr Ziele = mehr Action (+15 % Spawnrate je zusätzlichem Spieler)
            interval /= 1f + 0.15f * (PlayerCount(GetTree()) - 1);
            _spawnTimer.WaitTime = interval;
        }

        // ─── Spielstand ───────────────────────────────────────────────────

        public Godot.Collections.Dictionary CaptureState() => new()
        {
            ["difficulty"]  = _difficultyLevel,
            ["difficultyIn"] = _difficultyTimer?.TimeLeft ?? DifficultyIncreaseInterval,
            ["bossIn"]      = BossTimeLeft,
            ["bossSpawned"] = _bossSpawned,
            ["bossDefeated"] = _bossDefeated,
        };

        /// <summary>Schwierigkeit und Boss-Timer setzen. War der Boss schon da, erscheint er neu.</summary>
        public void RestoreState(Godot.Collections.Dictionary d)
        {
            _difficultyLevel = Mathf.Max(1, Core.SessionSave.Int(d, "difficulty", 1));
            float diffIn = Core.SessionSave.Float(d, "difficultyIn", DifficultyIncreaseInterval);
            _difficultyTimer.Start(Mathf.Clamp(diffIn, 0.1f, DifficultyIncreaseInterval));
            _difficultyTimer.WaitTime = DifficultyIncreaseInterval; // Folgeintervalle wieder normal

            _bossDefeated = Core.SessionSave.Bool(d, "bossDefeated");
            if (_bossDefeated)
            {
                _bossSpawned = true; // Endboss besiegt – kommt nicht wieder
                _bossTimer.Stop();
            }
            else if (Core.SessionSave.Bool(d, "bossSpawned"))
            {
                _bossTimer.Stop();
                CallDeferred(MethodName.SpawnBoss); // nach dem Spawnen der Spieler
            }
            else
            {
                _bossTimer.Start(Mathf.Max(1f, Core.SessionSave.Float(d, "bossIn", BossSpawnTime)));
            }
            CallDeferred(MethodName.UpdateSpawnInterval);
        }

        public void SpawnBoss()
        {
            if (_bossSpawned || BossScene == null) return;
            var anchor = PickLivingPlayer();
            if (anchor == null) return;
            _bossSpawned = true;

            var boss = BossScene.Instantiate<EnemyBase>();
            boss.GlobalPosition = RandomOffscreenPosition(anchor.GlobalPosition);
            boss.ApplyScaling(_difficultyLevel, PlayerCount(GetTree()));
            boss.EnemyDied += OnEnemyDied;
            GameWorld.AddToWorld(this, boss);
            EmitSignal(SignalName.BossSpawned);
        }

        private Player PickLivingPlayer()
        {
            var alive = new List<Player>();
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && !p.IsDead) alive.Add(p);
            return alive.Count == 0 ? null : alive[_rng.RandiRange(0, alive.Count - 1)];
        }

        /// <summary>Position knapp außerhalb des sichtbaren Bereichs (abhängig vom Kamera-Zoom).</summary>
        private Vector2 RandomOffscreenPosition(Vector2 around)
        {
            Vector2 viewport = GetViewport().GetVisibleRect().Size;
            var     camera   = GetViewport().GetCamera2D();
            float   zoom     = camera?.Zoom.X ?? 1f;
            float   radius   = viewport.Length() * 0.5f / Mathf.Max(0.1f, zoom) + SpawnMargin;
            Vector2 center   = camera?.GetScreenCenterPosition() ?? around;

            float angle = _rng.RandfRange(0f, Mathf.Tau);
            float dist  = radius * _rng.RandfRange(1f, 1.15f);
            // Um die Kameramitte spawnen, damit es für alle Spieler außerhalb des Bildes ist
            return center + Vector2.FromAngle(angle) * dist;
        }
    }
}
