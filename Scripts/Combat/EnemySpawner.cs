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
    ///
    /// Synergie-Gegner (Enemies/SynergyCatalog): ab Minute 5 kommen Trupps aus einem Unterstützer
    /// (Heilerin, Spucker, Schildträger, Totemträger, Knochenrufer) und einer Eskorte – anfangs alle
    /// 55 s, ab Minute 25 alle 18 s, spät auch mit zwei Unterstützern. Dazu vereinzelt Unterstützer
    /// zwischen den normalen Gegnern, gedeckelt über MaxSupportsAlive. Testtaste F8 (nur Debug).
    /// </summary>
    public partial class EnemySpawner : Node
    {
        [Export] public PackedScene[] GenericEnemies { get; set; } = Array.Empty<PackedScene>();
        [Export] public PackedScene[] FrostEnemies   { get; set; } = Array.Empty<PackedScene>();
        [Export] public PackedScene[] FireEnemies    { get; set; } = Array.Empty<PackedScene>();
        [Export] public PackedScene[] DesertEnemies  { get; set; } = Array.Empty<PackedScene>();
        [Export] public PackedScene[] SwampEnemies   { get; set; } = Array.Empty<PackedScene>();
        [Export] public PackedScene[] ForestEnemies     { get; set; } = Array.Empty<PackedScene>();
        [Export] public PackedScene[] MountainEnemies   { get; set; } = Array.Empty<PackedScene>();
        [Export] public PackedScene[] IslandEnemies     { get; set; } = Array.Empty<PackedScene>();
        [Export] public PackedScene[] GraveyardEnemies  { get; set; } = Array.Empty<PackedScene>();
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

        // Synergie-Trupps (Enemies/SynergyCatalog): ein Unterstützer plus Eskorte aus dem Biom.
        // Der erste Trupp kommt mit der ersten Freischaltung, danach immer häufiger. Ab SecondSupportTime
        // können zwei verschiedene Unterstützer zusammen kommen (z. B. Heilerin + Schildträger).
        [Export] public float SquadIntervalStart         { get; set; } = 55f;
        [Export] public float SquadIntervalEnd           { get; set; } = 18f;   // ab Minute 25
        [Export] public float SecondSupportTime          { get; set; } = 1200f;
        [Export] public float SecondSupportChance        { get; set; } = 0.4f;
        // Einzelne Unterstützer zwischen den normalen Gegnern (gedeckelt über MaxSupportsAlive):
        // Grundchance + Zuwachs je Schwierigkeitsstufe, Höchstwert etwa ab Minute 25
        [Export] public float SupportSingleChance        { get; set; } = 0.02f;
        [Export] public float SupportChancePerLevel      { get; set; } = 0.002f;
        [Export] public float SupportSingleMax           { get; set; } = 0.12f;

        // Materialien: seltene Chance je normalem Gegner; Champions 1, der Boss je Sorte 1
        [Export] public float MaterialDropChance         { get; set; } = 0.008f; // vorher 0,04 – ergab über 1000 Material pro Runde
        /// <summary>Anteil der Material-Drops, die aus einem anderen Gebiet stammen (statt dem Biom-Material).</summary>
        [Export] public float ForeignMaterialChance      { get; set; } = 0.2f;
        /// <summary>Chance, dass ein normaler Gegner als Goldträger erscheint (deutlich mehr Gold, siehe EnemyBase.MakeGoldCarrier); steigt bis GoldCarrierMaxChance.</summary>
        [Export] public float GoldCarrierChance          { get; set; } = 0.025f;
        [Export] public float GoldCarrierMaxChance       { get; set; } = 0.05f;   // ab Minute 25
        [Export] public int   MaxMaterialDrops           { get; set; } = 80;

        [Signal] public delegate void DropCollectedEventHandler(int experience, int gold);
        [Signal] public delegate void BossSpawnedEventHandler();
        [Signal] public delegate void BossDefeatedEventHandler();
        [Signal] public delegate void AnnouncementEventHandler(string text, float seconds);

        // Gegnerwellen: rennen ohne Umweg auf die Spieler zu (alle anderen Gegner streifen umher, siehe EnemyBase-Aggro)
        [Export] public float FirstWaveTime     { get; set; } = 60f;
        [Export] public float WaveIntervalStart { get; set; } = 70f;
        [Export] public float WaveIntervalEnd   { get; set; } = 35f;   // ab Minute 25
        [Export] public int   WaveBaseSize      { get; set; } = 10;
        /// <summary>Höchstzahl umherstreifender Gegner (Wellen zählen nicht mit).</summary>
        private int MaxRoaming => Mathf.Min(200, 70 + 3 * _difficultyLevel);

        private Timer _spawnTimer;
        private Timer _difficultyTimer;
        private Timer _bossTimer;
        private Timer _swarmTimer;
        private Timer _squadTimer;
        private Timer _waveTimer;
        private int   _waveCount;
        private int   _difficultyLevel = 1;

        /// <summary>Der Spawner der laufenden Runde (für Gegner, die selbst Gegner erzeugen).</summary>
        public static EnemySpawner Instance { get; private set; }

        /// <summary>Gespielte Zeit der Runde, abgeleitet aus der Schwierigkeitsstufe (wird mitgespeichert).</summary>
        public float RunTime =>
            (_difficultyLevel - 1) * DifficultyIncreaseInterval +
            (_difficultyTimer != null ? DifficultyIncreaseInterval - (float)_difficultyTimer.TimeLeft : 0f);

        /// <summary>Höchstzahl gleichzeitiger Unterstützer: wächst langsam mit der Schwierigkeit.</summary>
        private int MaxSupportsAlive => Mathf.Min(14, 3 + _difficultyLevel / 5);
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

            // Prüft alle paar Sekunden, ob ein Synergie-Trupp fällig ist (passt sich nach Laden an)
            _squadTimer = new Timer { WaitTime = 5f, Autostart = true };
            _squadTimer.Timeout += OnSquadTimer;
            AddChild(_squadTimer);

            _waveTimer = new Timer { WaitTime = FirstWaveTime, OneShot = true, Autostart = true };
            _waveTimer.Timeout += OnWaveTimer;
            AddChild(_waveTimer);

            Instance = this;
            EnemyBase.Killed += OnAnyEnemyKilled;

            // Spieler werden erst nach diesem _Ready gespawnt → Intervall danach berechnen
            CallDeferred(MethodName.UpdateSpawnInterval);
        }

        /// <summary>Rast im Dorf (alle Spieler drinnen): Rundenzeit, Schwierigkeit und alle Spawns stehen still.</summary>
        public override void _Process(double delta)
        {
            bool rest = Villages.Village.AllPlayersInside;
            foreach (var t in new[] { _spawnTimer, _difficultyTimer, _bossTimer, _swarmTimer, _squadTimer, _waveTimer })
                if (t != null && IsInstanceValid(t) && t.Paused != rest) t.Paused = rest;
        }

        public override void _ExitTree()
        {
            EnemyBase.Killed -= OnAnyEnemyKilled;
            if (Instance == this) Instance = null;
        }

        // ─── Synergie-Trupps ──────────────────────────────────────────────

        private float _nextSquadAt = -1f;

        private void OnSquadTimer()
        {
            float t = RunTime;
            if (t < Enemies.SynergyCatalog.FirstUnlock) return;
            if (_nextSquadAt < 0f) _nextSquadAt = t; // erster Trupp direkt mit der Freischaltung
            if (t < _nextSquadAt) return;
            float late = Mathf.Clamp((t - Enemies.SynergyCatalog.FirstUnlock) / (1500f - Enemies.SynergyCatalog.FirstUnlock), 0f, 1f);
            _nextSquadAt = t + Mathf.Lerp(SquadIntervalStart, SquadIntervalEnd, late);
            SpawnSquad();
        }

        // Testhilfe (nur in Debug-Builds, also beim Start aus dem Editor): F8 ruft sofort einen Trupp,
        // reihum mit jedem Unterstützer-Typ – unabhängig von Freischaltung und Obergrenze
        private int _debugSquadIndex;

        public override void _UnhandledInput(InputEvent e)
        {
            if (!OS.IsDebugBuild() || e is not InputEventKey k || !k.Pressed || k.Echo) return;
            if (k.PhysicalKeycode == Key.F9) { SpawnWave(); GetViewport().SetInputAsHandled(); return; } // Testhilfe: sofort eine Welle
            if (k.PhysicalKeycode != Key.F8) return;
            var all = Enemies.SynergyCatalog.Supports;
            var entry = all[_debugSquadIndex++ % all.Length];
            SpawnSquad(new System.Collections.Generic.List<Enemies.SynergyCatalog.Entry> { entry }, ignoreLimit: true);
            FloatingText.Spawn(this, PickLivingPlayer()?.GlobalPosition ?? Vector2.Zero, "Trupp: " + entry.Name, new Color("FDCA3A"));
            GetViewport().SetInputAsHandled();
        }

        private void SpawnSquad() => SpawnSquad(Enemies.SynergyCatalog.Unlocked(RunTime), ignoreLimit: false);

        /// <summary>
        /// Ein Unterstützer (manchmal zwei verschiedene) mit einer Eskorte normaler Gegner, eng
        /// beieinander knapp außerhalb des Bildes. Im Bosskampf keine Trupps.
        /// </summary>
        private void SpawnSquad(System.Collections.Generic.List<Enemies.SynergyCatalog.Entry> unlocked, bool ignoreLimit)
        {
            if (BossFightActive && !ignoreLimit) return;
            if (unlocked.Count == 0) return;
            if (!ignoreLimit && Enemies.SynergyCatalog.CountAlive() >= MaxSupportsAlive + 2) return;
            var anchor = PickLivingPlayer();
            if (anchor == null) return;
            int escorts = 4 + _difficultyLevel / 4;
            if (MaxEnemies - GetTree().GetNodesInGroup("enemy").Count < escorts + 2) return;

            Vector2 center = RandomOffscreenPosition(anchor.GlobalPosition);
            int first = _rng.RandiRange(0, unlocked.Count - 1);
            SpawnEnemyAt(center, Enemies.SynergyCatalog.Load(unlocked[first].ScenePath), allowElite: true);
            if (RunTime >= SecondSupportTime && unlocked.Count > 1 && _rng.Randf() < SecondSupportChance)
            {
                int second = (first + _rng.RandiRange(1, unlocked.Count - 1)) % unlocked.Count;
                SpawnEnemyAt(center + Vector2.FromAngle(_rng.RandfRange(0f, Mathf.Tau)) * 40f,
                             Enemies.SynergyCatalog.Load(unlocked[second].ScenePath), allowElite: true);
            }
            // Pfahlträger bringen ab Minute 14 Sprengkäfer mit (bewachen später den Blutpfahl)
            if (unlocked[first].Id == "pfahltraeger" && (ignoreLimit || RunTime >= Enemies.SynergyCatalog.SprengkaeferUnlock))
            {
                var beetle = Enemies.SynergyCatalog.Load(Enemies.SynergyCatalog.SprengkaeferScene);
                for (int i = 0; i < Enemies.SynergyCatalog.SprengkaeferPerSquad; i++)
                    SpawnEnemyAt(center + Vector2.FromAngle(Mathf.Tau * i / Enemies.SynergyCatalog.SprengkaeferPerSquad) * 45f, beetle, allowElite: false);
                escorts = Mathf.Max(1, escorts - Enemies.SynergyCatalog.SprengkaeferPerSquad);
            }
            var escortScene = PickScene(center); // einheitliche Eskorte
            for (int i = 0; i < escorts; i++)
            {
                Vector2 offset = Vector2.FromAngle(_rng.RandfRange(0f, Mathf.Tau)) * _rng.RandfRange(30f, 80f);
                SpawnEnemyAt(center + offset, escortScene, allowElite: true);
            }
        }

        /// <summary>Gelegentlich ein einzelner Unterstützer statt eines normalen Gegners (gedeckelt).</summary>
        private PackedScene MaybeSupportScene()
        {
            float t = RunTime;
            if (t < Enemies.SynergyCatalog.FirstUnlock) return null;
            float chance = Mathf.Min(SupportSingleMax, SupportSingleChance + SupportChancePerLevel * _difficultyLevel);
            if (_rng.Randf() >= chance) return null;
            if (Enemies.SynergyCatalog.CountAlive() >= MaxSupportsAlive) return null;
            var unlocked = Enemies.SynergyCatalog.Unlocked(t);
            return Enemies.SynergyCatalog.Load(unlocked[_rng.RandiRange(0, unlocked.Count - 1)].ScenePath);
        }

        /// <summary>
        /// Gegner aus einer bestimmten Szene mit aktueller Skalierung (Totems, erweckte Knechte …).
        /// configure läuft vor der Skalierung (z. B. MakeElite).
        /// </summary>
        public EnemyBase SpawnSupport(PackedScene scene, Vector2 position, System.Action<EnemyBase> configure = null, bool ignoreLimit = false)
        {
            if (scene == null) return null;
            if (!ignoreLimit && GetTree().GetNodesInGroup("enemy").Count >= MaxEnemies) return null;
            if (InWater(position)) position = NavField.Instance?.ReachableNear(position) ?? position;
            if (InWater(position)) return null;
            var enemy = scene.Instantiate<EnemyBase>();
            enemy.GlobalPosition = position;
            configure?.Invoke(enemy);
            enemy.ApplyScaling(_difficultyLevel, PlayerCount(GetTree()));
            enemy.EnemyDied += OnEnemyDied;
            GameWorld.AddToWorld(this, enemy);
            return enemy;
        }

        // ─── Gegnerwellen ─────────────────────────────────────────────────

        private int RoamingCount()
        {
            int n = 0;
            foreach (var e in EnemyBase.Active)
                if (IsInstanceValid(e) && !e.Hunting && !e.IsBoss && !e.Persistent && !e.Stationary) n++;
            return n;
        }

        /// <summary>
        /// Eine Welle rennt aus einer Richtung (später aus zwei) direkt auf die Spieler zu. Größe wächst
        /// mit der Schwierigkeit und der Spielerzahl, die Abstände werden gegen Ende kürzer.
        /// </summary>
        private void OnWaveTimer()
        {
            float late = Mathf.Clamp(RunTime / 1500f, 0f, 1f);
            _waveTimer.Start(Mathf.Lerp(WaveIntervalStart, WaveIntervalEnd, late));
            if (BossFightActive) return; // im Bosskampf greift ohnehin alles an
            SpawnWave();
        }

        public void SpawnWave()
        {
            var anchor = PickLivingPlayer();
            if (anchor == null) return;
            int players = PlayerCount(GetTree());
            int room  = MaxEnemies - GetTree().GetNodesInGroup("enemy").Count;
            int count = Mathf.Min(room, Mathf.RoundToInt((WaveBaseSize + 1.5f * _difficultyLevel) * (1f + 0.4f * (players - 1))));
            if (count < 4) return;
            _waveCount++;

            var     camera = GetViewport().GetCamera2D();
            Vector2 center = PlaneCenter(anchor.GlobalPosition);
            float   radius = GetViewport().GetVisibleRect().Size.Length() * 0.5f / Mathf.Max(0.1f, camera?.Zoom.X ?? 1f) + SpawnMargin;

            int fronts = RunTime >= 900f ? 2 : 1;
            float start = _rng.RandfRange(0f, Mathf.Tau);
            for (int i = 0; i < count; i++)
            {
                int front = i % fronts;
                float baseAngle = start + front * Mathf.Pi; // zweite Front gegenüber
                float angle = baseAngle + _rng.RandfRange(-0.45f, 0.45f);
                float dist  = radius * _rng.RandfRange(1f, 1.3f);
                Vector2 pos = center + Vector2.FromAngle(angle) * dist;
                SpawnEnemyAt(pos, PickScene(pos), allowElite: true, hunting: true);
            }
            EmitSignal(SignalName.Announcement, _waveCount == 1 ? "Eine Gegnerwelle naht!" : $"Welle {_waveCount} naht!", 3f);
        }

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
            Vector2 center = PlaneCenter(anchor.GlobalPosition);
            float   radius = GetViewport().GetVisibleRect().Size.Length() * 0.5f / Mathf.Max(0.1f, camera?.Zoom.X ?? 1f) + SpawnMargin * 0.5f;

            // Alle aus einem Biom-Pool, damit der Ring einheitlich aussieht
            var     scene = PickScene(center);
            float   gap   = Mathf.DegToRad(SwarmGapDegrees);
            float   start = _rng.RandfRange(0f, Mathf.Tau);
            for (int i = 0; i < count; i++)
            {
                float angle = start + gap * 0.5f + (Mathf.Tau - gap) * i / (count - 1);
                SpawnEnemyAt(center + Vector2.FromAngle(angle) * radius, scene, allowElite: false, hunting: true);
            }
        }

        // ─── Material-Drops ───────────────────────────────────────────────

        private void OnAnyEnemyKilled(EnemyBase e)
        {
            if (!IsInstanceValid(e) || e.Summoned) return; // Beschworene tragen keine Beute
            if (Villages.Village.AllPlayersInside) return; // Rast im Dorf: keine Beute (sonst zählen auch Kills aus dem Dorf)
            // Skilltree „Sammler“: der beste Wert der Gruppe zählt (Material geht an alle)
            float matBonus = 0f;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p) matBonus = Mathf.Max(matBonus, p.Tree.Get("g:mat"));
            DropItems(e);
            int drops = e.IsBoss ? 6 : e.IsElite ? 1 : _rng.Randf() < MaterialDropChance * (1f + matBonus) ? 1 : 0;
            if (e.IsElite && _rng.Randf() < matBonus * 0.5f) drops++;
            if (drops == 0) return;
            if (!e.IsBoss && GetTree().GetNodesInGroup("material_drop").Count >= MaxMaterialDrops) return;

            var map = GameWorld.Instance?.Map;
            var material = map != null ? Equipment.MaterialCatalog.ForBiome(map.GetBiomeAt(e.GlobalPosition))
                                       : Equipment.MaterialType.Erz;
            for (int i = 0; i < drops; i++)
            {
                // Der Boss lässt alle Sorten fallen, die anderen meist das Material ihres Bioms –
                // seltener eins aus einem anderen Gebiet (ForeignMaterialChance)
                var type = e.IsBoss ? Equipment.MaterialCatalog.Base[i % Equipment.MaterialCatalog.BaseCount]
                         : _rng.Randf() < ForeignMaterialChance ? ForeignMaterial(material) : material;
                var drop = new MaterialDrop { Kind = type, Amount = 1, GlobalPosition = e.GlobalPosition };
                CallDeferred(MethodName.AddDrop, drop);
            }
        }

        /// <summary>Zufälliges Grundmaterial aus einem anderen Gebiet als <paramref name="local"/>.</summary>
        private Equipment.MaterialType ForeignMaterial(Equipment.MaterialType local)
        {
            var all = Equipment.MaterialCatalog.Base;
            int n = Equipment.MaterialCatalog.BaseCount;
            for (int tries = 0; tries < 8; tries++)
            {
                var m = all[_rng.RandiRange(0, n - 1)];
                if (m != local) return m;
            }
            return local;
        }

        private void AddDrop(MaterialDrop drop) => GameWorld.AddToWorld(this, drop);

        // ─── Gegenstands-Drops ───────────────────────────────────────────
        // Gegenstände fallen sichtbar zu Boden (ItemDrop) und werden per Aktiv-Taste aufgehoben.

        [Export] public float ItemDropChance      { get; set; } = 0.002f; // normale Gegner
        [Export] public float EliteItemDropChance { get; set; } = 0.12f;  // Champions
        // Set-Teile fallen nur ganz selten (sonst gibt es sie nur beim Schmied)
        [Export] public float BossSetDropChance   { get; set; } = 0.08f;  // je Boss
        [Export] public float EliteSetDropChance  { get; set; } = 0.003f; // je Champion
        [Export] public float HuntSetDropChance   { get; set; } = 0.02f;  // Ziel eines Jagdauftrags

        private void DropItems(EnemyBase e)
        {
            float setChance = e.IsBoss ? BossSetDropChance
                            : e.IsInGroup("hunt_target") ? HuntSetDropChance
                            : e.IsElite ? EliteSetDropChance : 0f;
            if (setChance > 0f && _rng.Randf() < setChance && Villages.VillageServices.RollSetPiece() is { } piece)
                ItemDrop.Drop(this, e.GlobalPosition, piece, e.IsBoss ? 1.6f : 1f);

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
            if (!BossFightActive && RoamingCount() >= MaxRoaming) return;
            var anchor = PickLivingPlayer();
            if (anchor == null) return;

            // Mit steigendem Schwierigkeitsgrad mehr Gegner pro Welle (im Bosskampf immer nur einer)
            int spawnCount = BossFightActive ? 1 : 1 + (_difficultyLevel - 1) / 3;
            for (int i = 0; i < spawnCount; i++)
                SpawnEnemy(anchor);
        }

        private void SpawnEnemy(Player anchor)
        {
            // Umherstreifende Gegner etwas weiter draußen verteilt; im Bosskampf greifen alle direkt an
            Vector2 pos = RandomOffscreenPosition(anchor.GlobalPosition, BossFightActive ? 1.15f : 1.6f);
            SpawnEnemyAt(pos, MaybeSupportScene() ?? PickScene(pos), allowElite: true, hunting: BossFightActive);
        }

        private EnemyBase SpawnEnemyAt(Vector2 pos, PackedScene scene, bool allowElite, bool hunting = false)
        {
            if (scene == null) return null;
            pos = NavField.Instance?.ReachableNear(pos) ?? pos; // nicht in Felsen oder auf abgeschnittenen Höhen
            if (Terrain.Elevation.Active)
            {
                // Schrägsicht: erreichbar, kurzer Weg, nicht im Bild (auch nicht sichtbar hinter einem Kamm)
                if (FindSpawn(pos, PlaneCenter(pos)) is not Vector2 ok) return null;
                pos = ok;
            }
            if (InWater(pos)) return null;                      // Wasser ist nicht begehbar

            var enemy = scene.Instantiate<EnemyBase>();
            enemy.GlobalPosition = pos;
            enemy.Hunting = hunting;
            float eliteChance = Mathf.Min(EliteMaxChance, EliteBaseChance + EliteChancePerLevel * _difficultyLevel);
            if (allowElite && _rng.Randf() < eliteChance) enemy.MakeElite();
            else if (!enemy.IsSupport && !BossFightActive && _rng.Randf() < Mathf.Lerp(GoldCarrierChance, GoldCarrierMaxChance, Mathf.Clamp(RunTime / 1500f, 0f, 1f))) enemy.MakeGoldCarrier(_rng.Randf());
            enemy.ApplyScaling(_difficultyLevel, PlayerCount(GetTree()));
            enemy.EnemyDied += OnEnemyDied;
            GameWorld.AddToWorld(this, enemy);
            return enemy;
        }

        /// <summary>Stünde ein Gegner hier im offenen Wasser (Fußpunkt)?</summary>
        private static bool InWater(Vector2 pos) =>
            WorldArt.WorldArtLayer.Water?.IsWater(pos + new Vector2(0f, Villages.VillageArt.SortLift)) == true;

        /// <summary>Gegner aus dem Biom-Pool dieser Stelle (z. B. Gefolge eines Legendären Gegners).</summary>
        public EnemyBase SpawnBiomeEnemy(Vector2 position, System.Action<EnemyBase> configure = null) =>
            SpawnSupport(PickScene(position), position, configure, ignoreLimit: true);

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

            BiomeType.Volcano or BiomeType.AshPlain or BiomeType.ScarredSlope or BiomeType.Lava or BiomeType.CooledLava => FireEnemies,

            BiomeType.Desert or BiomeType.SemiDesert or BiomeType.ColdSteppe => DesertEnemies,

            BiomeType.Swamp or BiomeType.WetMeadow => SwampEnemies,

            BiomeType.Forest => ForestEnemies,

            BiomeType.Mountains or BiomeType.Highland => MountainEnemies,

            BiomeType.Island or BiomeType.Water => IslandEnemies,

            BiomeType.DragonGraveyard or BiomeType.HeroTomb => GraveyardEnemies,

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

        public Godot.Collections.Dictionary CaptureState()
        {
            var d = new Godot.Collections.Dictionary
            {
                ["difficulty"]  = _difficultyLevel,
                ["difficultyIn"] = _difficultyTimer?.TimeLeft ?? DifficultyIncreaseInterval,
                ["bossIn"]      = BossTimeLeft,
                ["bossSpawned"] = _bossSpawned,
                ["bossDefeated"] = _bossDefeated,
                ["waveIn"]      = _waveTimer?.TimeLeft ?? FirstWaveTime,
                ["waves"]       = _waveCount,
            };
            // Lebender Boss: Ort und Lebenspunkte, damit er nach dem Laden dort weiterkämpft
            if (GetTree().GetFirstNodeInGroup("boss") is EnemyBase boss && IsInstanceValid(boss))
            {
                d["bossX"]  = boss.GlobalPosition.X;
                d["bossY"]  = boss.GlobalPosition.Y;
                d["bossHp"] = boss.HpRatio;
            }
            return d;
        }

        private Vector2? _restoreBossPos;
        private float    _restoreBossHp = 1f;

        /// <summary>Schwierigkeit und Boss-Timer setzen. War der Boss schon da, erscheint er neu.</summary>
        public void RestoreState(Godot.Collections.Dictionary d)
        {
            _difficultyLevel = Mathf.Max(1, Core.SessionSave.Int(d, "difficulty", 1));
            float diffIn = Core.SessionSave.Float(d, "difficultyIn", DifficultyIncreaseInterval);
            _difficultyTimer.Start(Mathf.Clamp(diffIn, 0.1f, DifficultyIncreaseInterval));
            _difficultyTimer.WaitTime = DifficultyIncreaseInterval; // Folgeintervalle wieder normal

            _waveCount = Core.SessionSave.Int(d, "waves");
            _waveTimer.Start(Mathf.Max(1f, Core.SessionSave.Float(d, "waveIn", FirstWaveTime)));
            _bossDefeated = Core.SessionSave.Bool(d, "bossDefeated");
            if (_bossDefeated)
            {
                _bossSpawned = true; // Endboss besiegt – kommt nicht wieder
                _bossTimer.Stop();
            }
            else if (Core.SessionSave.Bool(d, "bossSpawned"))
            {
                _bossTimer.Stop();
                if (d.ContainsKey("bossX"))
                    _restoreBossPos = new Vector2(Core.SessionSave.Float(d, "bossX"), Core.SessionSave.Float(d, "bossY"));
                _restoreBossHp = Core.SessionSave.Float(d, "bossHp", 1f);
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
            // Nach dem Laden am gespeicherten Ort; sonst knapp außerhalb des Bildes. Die Kamera kann
            // direkt nach dem Laden noch am alten Startpunkt stehen – dann zählt der Spieler als Mitte.
            Vector2 pos = RandomOffscreenPosition(anchor.GlobalPosition);
            if (_restoreBossPos.HasValue) pos = _restoreBossPos.Value;
            else if (pos.DistanceTo(anchor.GlobalPosition) > 3000f)
                pos = anchor.GlobalPosition + (pos - (GetViewport().GetCamera2D()?.GetScreenCenterPosition() ?? anchor.GlobalPosition));
            boss.GlobalPosition = pos;
            boss.ApplyScaling(_difficultyLevel, PlayerCount(GetTree()));
            boss.EnemyDied += OnEnemyDied;
            GameWorld.AddToWorld(this, boss);
            if (_restoreBossHp < 1f) boss.SetHpRatio(_restoreBossHp);
            _restoreBossPos = null; _restoreBossHp = 1f;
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
        private Vector2 RandomOffscreenPosition(Vector2 around, float maxFactor = 1.15f)
        {
            Vector2 viewport = GetViewport().GetVisibleRect().Size;
            var     camera   = GetViewport().GetCamera2D();
            float   zoom     = camera?.Zoom.X ?? 1f;
            float   radius   = viewport.Length() * 0.5f / Mathf.Max(0.1f, zoom) + SpawnMargin;
            Vector2 center   = PlaneCenter(around);

            float angle = _rng.RandfRange(0f, Mathf.Tau);
            float dist  = radius * _rng.RandfRange(1f, maxFactor);
            // Um die Kameramitte spawnen, damit es für alle Spieler außerhalb des Bildes ist
            return center + Vector2.FromAngle(angle) * dist;
        }

        // ─── Schrägsicht ──────────────────────────────────────────────────

        [Export] public float MaxSpawnPath { get; set; } = 2000f;   // so lang darf der Weg zum Spieler höchstens sein

        /// <summary>
        /// Bildmitte auf der Spielebene: Die Kamera zeigt die angehobenen Figuren, gespawnt wird aber auf der flachen Ebene
        /// (Terrain.Elevation). Ohne Schrägsicht die Bildmitte selbst.
        /// </summary>
        private Vector2 PlaneCenter(Vector2 fallback)
        {
            var camera = GetViewport().GetCamera2D();
            Vector2 center = camera?.GetScreenCenterPosition() ?? fallback;
            if (!Terrain.Elevation.Active) return center;
            Vector2 sum = Vector2.Zero; int n = 0;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && !p.IsDead) { sum += new Vector2(0f, Terrain.Elevation.LiftAt(p.GlobalPosition)); n++; }
            return n == 0 ? center : center + sum / n;
        }

        /// <summary>
        /// Darf hier ein Gegner entstehen? Nur auf freiem Boden, der über das Gelände höchstens MaxSpawnPath px vom Spieler
        /// entfernt ist (Combat.TerrainNav), und nur außerhalb des Bildes – gemessen an der angehobenen Figur.
        /// </summary>
        private bool SpawnOk(Vector2 pos)
        {
            if (!Terrain.Elevation.Active) return true;
            var foot = pos + new Vector2(0f, Terrain.Elevation.FootLift);
            if (GameWorld.Instance.Terrain.IsWall(foot)) return false;
            if ((TerrainNav.Instance?.PathLength(foot) ?? 0f) > MaxSpawnPath) return false;
            var drawn = pos - new Vector2(0f, Terrain.Elevation.LiftAt(pos));
            var view = GetViewport().GetCanvasTransform().AffineInverse() * GetViewport().GetVisibleRect();
            return !view.Grow(80f).HasPoint(drawn);
        }

        /// <summary>Spawnpunkt prüfen, sonst vom Mittelpunkt aus weiter nach außen und seitlich suchen. null = keiner.</summary>
        private Vector2? FindSpawn(Vector2 pos, Vector2 center)
        {
            if (SpawnOk(pos)) return pos;
            Vector2 d = pos - center;
            for (int k = 1; k <= 8; k++)
            {
                var c = center + d.Rotated((k % 2 == 0 ? 1f : -1f) * 0.12f * k) * (1f + 0.08f * k);
                c = NavField.Instance?.ReachableNear(c) ?? c;
                if (SpawnOk(c) && !InWater(c)) return c;
            }
            return null;
        }
    }
}
