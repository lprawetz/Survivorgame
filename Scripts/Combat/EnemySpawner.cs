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
    /// Nach BossSpawnTime (30 Minuten) erscheint der Endboss.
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

        // Champions: Grundchance + Zuwachs je Schwierigkeitsstufe, gedeckelt
        [Export] public float EliteBaseChance            { get; set; } = 0.02f;
        [Export] public float EliteChancePerLevel        { get; set; } = 0.004f;
        [Export] public float EliteMaxChance             { get; set; } = 0.12f;

        [Signal] public delegate void DropCollectedEventHandler(int experience, int gold);
        [Signal] public delegate void BossSpawnedEventHandler();
        [Signal] public delegate void BossDefeatedEventHandler();

        private Timer _spawnTimer;
        private Timer _difficultyTimer;
        private Timer _bossTimer;
        private int   _difficultyLevel = 1;
        private bool  _bossSpawned;
        private readonly RandomNumberGenerator _rng = new();

        public float BossTimeLeft => _bossSpawned || _bossTimer == null ? 0f : (float)_bossTimer.TimeLeft;
        public int   DifficultyLevel => _difficultyLevel;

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

            // Spieler werden erst nach diesem _Ready gespawnt → Intervall danach berechnen
            CallDeferred(MethodName.UpdateSpawnInterval);
        }

        private static int PlayerCount(SceneTree tree) =>
            Mathf.Max(1, tree.GetNodesInGroup("player").Count);

        private void OnSpawnTimerTimeout()
        {
            if (GetTree().GetNodesInGroup("enemy").Count >= MaxEnemies) return;
            var anchor = PickLivingPlayer();
            if (anchor == null) return;

            // Mit steigendem Schwierigkeitsgrad mehr Gegner pro Welle
            int spawnCount = 1 + (_difficultyLevel - 1) / 3;
            for (int i = 0; i < spawnCount; i++)
                SpawnEnemy(anchor);
        }

        private void SpawnEnemy(Player anchor)
        {
            Vector2 pos   = RandomOffscreenPosition(anchor.GlobalPosition);
            var     scene = PickScene(pos);
            if (scene == null) return;

            var enemy = scene.Instantiate<EnemyBase>();
            enemy.GlobalPosition = pos;
            float eliteChance = Mathf.Min(EliteMaxChance, EliteBaseChance + EliteChancePerLevel * _difficultyLevel);
            if (_rng.Randf() < eliteChance) enemy.MakeElite();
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
