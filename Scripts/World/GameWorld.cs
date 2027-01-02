using Godot;
using SurvivorGame.Characters;
using SurvivorGame.Combat;
using SurvivorGame.Core;
using SurvivorGame.UI;

namespace SurvivorGame
{
    /// <summary>
    /// Wurzel der Spielszene (GameWorld.tscn). Spawnt die Spieler aus GameState
    /// (Charakterauswahl) und verbindet alle Systeme miteinander:
    ///
    ///   EnemySpawner.DropCollected   → ExperienceSystem.OnDropCollected
    ///   EnemySpawner.BossDefeated    → RoundManager.OnBossDefeated
    ///   ExperienceSystem.LevelUp     → LevelUpSystem.OnPlayerLevelUp
    ///   LevelUpSystem → Player.Abilities / Player.AddAttribute (nur der wählende Spieler)
    ///   MerchantSpawner / Merchant   → MerchantUI
    ///   RoundManager                 → GameOverScreen
    ///
    /// Alle Spielobjekte (Spieler, Gegner, Projektile, Effekte) landen unter "Entities"
    /// (Y-Sortierung), damit sie über der Karte liegen.
    /// </summary>
    public partial class GameWorld : Node2D
    {
        public static GameWorld Instance { get; private set; }

        [Export] public PackedScene PlayerScene { get; set; }

        public MapGenerator     Map        { get; private set; }
        public Node2D           Entities   { get; private set; }
        public ExperienceSystem Experience { get; private set; }
        public EnemySpawner     Spawner    { get; private set; }
        public FogOfWar         Fog        { get; private set; }
        public Tombs.TombManager HeroTombs { get; private set; }
        public Tombs.IslandManager Islands { get; private set; }
        public SurvivorGame.Villages.VillageManager VillageSystem { get; private set; }
        public Progression.MemoryTracker Memories { get; private set; }
        public SurvivorGame.Forge.ForgeManager Forges { get; private set; }
        public SurvivorGame.Poi.PoiManager     Pois   { get; private set; }
        public SurvivorGame.Legendary.LegendaryManager Legendary { get; private set; }

        /// <summary>Dauerhaftes Wissen über diese Welt (aufgedeckte Karte, entdeckte Orte).</summary>
        public WorldAtlas Atlas { get; private set; }

        /// <summary>Fügt ein Objekt der Spielwelt hinzu (Fallback: aktuelle Szene).</summary>
        public static void AddToWorld(Node caller, Node node)
        {
            if (Instance != null && IsInstanceValid(Instance.Entities))
                Instance.Entities.AddChild(node);
            else
                caller.GetTree().CurrentScene.AddChild(node);
        }

        public override void _EnterTree()
        {
            Instance = this;
            if (SurvivorGame.Terrain.TerrainCheck.Active) SurvivorGame.Terrain.TerrainCheck.Prepare(this);   // vor MapGenerator._Ready
        }

        public override void _ExitTree()
        {
            if (Instance == this) Instance = null;
            if (_runWon) WorldAtlas.CommitRun(Atlas); // nach einem Sieg zählt auch das danach Erkundete
            SecureVictoryLoot();
            PauseController.Reset(this);
            GetTree().AutoAcceptQuit = true; // außerhalb der Runde schließt das Fenster normal
        }

        public override void _Ready()
        {
            PauseController.Reset(this);
            if (SurvivorGame.Terrain.TerrainCheck.Active) AddChild(new SurvivorGame.Terrain.TerrainCheck { Name = "TerrainCheck" });

            Map        = GetNode<MapGenerator>("Map");
            Entities   = GetNode<Node2D>("Entities");
            Experience = GetNode<ExperienceSystem>("ExperienceSystem");

            var spawner         = GetNode<EnemySpawner>("EnemySpawner");
            var levelUp         = GetNode<LevelUpSystem>("LevelUpSystem");
            var round           = GetNode<RoundManager>("RoundManager");
            var merchantSpawner = GetNode<MerchantSpawner>("MerchantSpawner");
            var merchantUi      = GetNode<MerchantUI>("MerchantUI");
            var levelUpUi       = GetNode<LevelUpUI>("LevelUpUI");
            var gameOver        = GetNode<GameOverScreen>("GameOverScreen");
            var hud             = GetNode<HUD>("HUD/HUDControl");

            Spawner = spawner;
            _merchants = merchantSpawner;

            Terrain = new SurvivorGame.Terrain.TerrainMap(Map);

            // Wegfindung der Gegner: vor allem anderen, damit sie jedes Hindernis mitbekommt
            AddChild(new NavField { Name = "NavField" });
            AddChild(new TerrainNav { Name = "TerrainNav" });   // grobe Wegfindung über das Gelände
            AddChild(new EnemyMotionLog { Name = "EnemyMotionLog" });   // Fehlersuche: fliegende Gegner

            // Arbeitskopie: Aufgedecktes wird nur übernommen, wenn die Runde geschafft wird
            Atlas = WorldAtlas.Current(this).RunCopy();
            SpawnPlayers();

            // Fog of War (Minikarte) und Grab der Helden werden im Code ergänzt
            Fog = new FogOfWar { Name = "FogOfWar" };
            AddChild(Fog);
            Fog.Setup(Map, Atlas);
            HeroTombs = new Tombs.TombManager { Name = "TombManager" };
            AddChild(HeroTombs);
            // Stege und Fähren zu natürlichen Inseln
            Islands = new Tombs.IslandManager { Name = "IslandManager" };
            AddChild(Islands);

            // Dörfer (Ruhezonen mit Schmied, Händler, Glücksspiel, Verzauberer, Wirt)
            VillageSystem = new SurvivorGame.Villages.VillageManager { Name = "VillageManager" };
            AddChild(VillageSystem);
            AddChild(new VillageUI { Name = "VillageUI" });
            AddChild(new InventoryUI { Name = "InventoryUI" });
            AddChild(new GroupMenu { Name = "GroupMenu" });
            VillageSystem.Announcement += hud.ShowMessage;

            // Legendäre Schmieden und Einblendung beim Entdecken von Orten
            Forges = new SurvivorGame.Forge.ForgeManager { Name = "ForgeManager" };
            AddChild(Forges);
            AddChild(new DiscoveryBanner { Name = "DiscoveryBanner" });
            AddChild(new WorldMapScreen { Name = "WorldMapScreen" }); // M / Back: Weltkarte, Zeit steht

            // Caches (Verstecke mit Beute) und Türme (decken die Karte im Umkreis auf)
            Pois = new SurvivorGame.Poi.PoiManager { Name = "PoiManager" };
            AddChild(Pois);

            // Legendäre Gegner (Horte), Bruchstück-Rucksack und -Drops
            Legendary = new SurvivorGame.Legendary.LegendaryManager { Name = "LegendaryManager" };
            AddChild(Legendary);
            AddChild(new SurvivorGame.Legendary.FragmentBagHud { Name = "FragmentBagHud" });

            // Musik je Biom mit Überblendung beim Biomwechsel
            AddChild(new BiomeMusic { Name = "BiomeMusic" });

            // Weltgrafik (Boden, Bewuchs, Ufer) – nach Dörfern/Schmieden, damit deren Plätze frei bleiben
            AddChild(new WorldArt.WorldArtLayer { Name = "WorldArt" });

            // Erinnerungen (Währung des Skilltrees)
            Memories = new Progression.MemoryTracker { Name = "MemoryTracker" };
            AddChild(Memories);
            Memories.Announcement += hud.ShowMessage;
            spawner.BossDefeated  += () => Memories.AwardAll(Progression.MemoryTracker.BossReward, "Gewitterschwinge besiegt");

            spawner.DropCollected += Experience.OnDropCollected;
            spawner.Announcement  += hud.ShowMessage;
            spawner.BossDefeated  += round.OnBossDefeated;
            Experience.LevelUp    += levelUp.OnPlayerLevelUp;
            levelUpUi.ConnectTo(levelUp);
            gameOver.ConnectTo(round);
            round.RoundWon += OnRoundWon;
            hud.Setup(Experience, spawner, HeroTombs, Fog, Map);

            merchantSpawner.MerchantSpawned += m => m.ShopRequested += merchantUi.Open;

            _levelUp = levelUp;
            var resume = GameState.Instance?.ResumeData;
            if (resume != null)
            {
                GameState.Instance.ResumeData = null;
                ApplySession(resume);
            }
            else
            {
                SessionSave.Delete(); // neue Runde – alter Spielstand ist damit hinfällig
            }

            // Fenster schließen während der Runde = automatisch speichern
            GetTree().AutoAcceptQuit = false;
        }

        // ─── Spielstand ───────────────────────────────────────────────────

        private LevelUpSystem _levelUp;
        private MerchantSpawner _merchants;
        private bool _sessionOver;

        /// <summary>Gelände: Berge, Felswände und die Wege zwischen den Dörfern.</summary>
        public SurvivorGame.Terrain.TerrainMap Terrain { get; private set; }

        /// <summary>Laufende Spielzeit dieser Runde in Sekunden (ohne Pausen).</summary>
        public float ElapsedTime { get; private set; }

        /// <summary>Runde geschafft: ab jetzt wird die Karte dieser Runde dauerhaft übernommen.</summary>
        private bool _runWon;

        public override void _Process(double delta) { if (!Villages.Village.AllPlayersInside) ElapsedTime += (float)delta; } // Rast im Dorf: Zeit steht

        private void OnRoundWon()
        {
            _runWon = true;
            WorldAtlas.CommitRun(Atlas); // Aufgedecktes und entdeckte Orte bleiben für alle weiteren Runden
            if (Legendary != null && Legendary.Bag.Count > 0)
                VillageSystem?.EmitSignal(SurvivorGame.Villages.VillageManager.SignalName.Announcement,
                    "Bruchstücke im Rucksack gehen am Rundenende verloren – legt sie in eine Dorftruhe!", 7f);
            // Boss besiegt: Man darf noch weiterspielen, aber wer die Runde verlässt, beendet sie endgültig
            // (kein „Fortsetzen“ im Hauptmenü mehr).
            EndSession();
        }

        /// <summary>Endboss besiegt (Weiterspielen erlaubt, Speichern nicht mehr).</summary>
        public bool RunWon => _runWon;

        /// <summary>Runde ist vorbei (Game Over/Sieg): nichts mehr speichern, Stand verwerfen.</summary>
        public void EndSession()
        {
            _sessionOver = true;
            SessionSave.Delete();
        }

        public bool CanSaveSession => !_sessionOver;

        /// <summary>
        /// Nach einem Sieg beim Verlassen (Hauptmenü, Fenster schließen): Bruchstücke des Endbosses
        /// automatisch in die Dorftruhe legen, auch wenn sie noch am Boden liegen. Mehrfach aufrufbar.
        /// </summary>
        public void SecureVictoryLoot()
        {
            if (_runWon) Legendary?.SecureBossDrops();
        }

        public override void _Notification(int what)
        {
            if (what != NotificationWMCloseRequest) return;
            if (CanSaveSession) SessionSave.Save(this);
            if (_runWon) WorldAtlas.CommitRun(Atlas);
            SecureVictoryLoot();
            GetTree().Quit();
        }

        /// <summary>Kompletter Zustand der Runde für SessionSave.</summary>
        public Godot.Collections.Dictionary CaptureSession()
        {
            if (!CanSaveSession) return null;
            var sorted = new System.Collections.Generic.List<Godot.Collections.Dictionary>();
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && IsInstanceValid(p)) sorted.Add(p.CaptureState());
            sorted.Sort((a, b) => SessionSave.Int(a, "index").CompareTo(SessionSave.Int(b, "index")));
            var playerArray = new Godot.Collections.Array();
            foreach (var d in sorted) playerArray.Add(d);

            var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            return new Godot.Collections.Dictionary
            {
                ["world"] = new Godot.Collections.Dictionary
                {
                    ["seed"]    = save?.WorldSeed ?? 0,
                    ["elapsed"] = ElapsedTime,
                    ["won"]     = _runWon,
                },
                ["players"]    = playerArray,
                ["experience"] = Experience.CaptureState(),
                ["spawner"]    = Spawner.CaptureState(),
                ["tomb"]       = HeroTombs.CaptureState(),
                ["fog"]        = Fog.CaptureState(),         // Aufgedecktes dieser Runde (noch nicht übernommen)
                ["places"]     = Atlas.CapturePlaces(),
                ["pois"]       = Pois?.CaptureState() ?? new Godot.Collections.Dictionary(),
                ["levelUps"]   = _levelUp?.CaptureState() ?? new Godot.Collections.Array(),
                ["memories"]   = Memories?.CaptureState() ?? new Godot.Collections.Dictionary(),
                ["legendary"]  = Legendary?.CaptureState() ?? new Godot.Collections.Dictionary(),
                ["merchants"]  = _merchants?.CaptureState() ?? new Godot.Collections.Dictionary(),
            };
        }

        /// <summary>Gespeicherten Stand auf die frisch aufgebaute Welt anwenden.</summary>
        private void ApplySession(Godot.Collections.Dictionary data)
        {
            ElapsedTime = SessionSave.Float(SessionSave.Dict(data, "world"), "elapsed");

            foreach (var v in SessionSave.Arr(data, "players"))
            {
                var pd = v.AsGodotDictionary();
                int index = SessionSave.Int(pd, "index");
                foreach (Node node in GetTree().GetNodesInGroup("player"))
                    if (node is Player p && p.PlayerIndex == index)
                    {
                        p.GlobalPosition = new Vector2(SessionSave.Float(pd, "x"), SessionSave.Float(pd, "y"));
                        p.RestoreState(pd);
                    }
            }

            Experience.RestoreState(SessionSave.Dict(data, "experience"));
            Spawner.RestoreState(SessionSave.Dict(data, "spawner"));
            Fog.RestoreState(SessionSave.Dict(data, "fog"));
            Atlas.RestorePlaces(SessionSave.Dict(data, "places"));
            Pois?.RestoreState(SessionSave.Dict(data, "pois"));
            _runWon = SessionSave.Bool(SessionSave.Dict(data, "world"), "won");
            HeroTombs.RestoreState(SessionSave.Dict(data, "tomb"));
            Memories?.RestoreState(SessionSave.Dict(data, "memories"));
            Legendary?.RestoreState(SessionSave.Dict(data, "legendary"));
            _merchants?.RestoreState(SessionSave.Dict(data, "merchants"));

            // Offene Level-Up-Auswahlen erst zeigen, wenn alles steht
            var levelUps = SessionSave.Arr(data, "levelUps");
            if (levelUps.Count > 0)
                Callable.From(() => _levelUp?.RestoreState(levelUps)).CallDeferred();
        }

        private void SpawnPlayers()
        {
            if (PlayerScene == null)
            {
                GD.PushError("[GameWorld] PlayerScene ist nicht gesetzt.");
                return;
            }

            // Startpunkt vom Kartenbildschirm (entdecktes Dorf) oder der zentrale Spawn.
            // Bleibt gesetzt, damit „Neuer Versuch“ am selben Ort startet.
            Vector2 spawn = GameState.Instance?.SpawnPosition ?? Map.FindSpawnPoint();

            // Fortsetzen: Karte gleich dort erzeugen, wo die Gruppe gespeichert hat
            var resume = GameState.Instance?.ResumeData;
            if (resume != null)
            {
                Vector2 sum = Vector2.Zero;
                int n = 0;
                foreach (var v in SessionSave.Arr(resume, "players"))
                {
                    var pd = v.AsGodotDictionary();
                    sum += new Vector2(SessionSave.Float(pd, "x"), SessionSave.Float(pd, "y"));
                    n++;
                }
                if (n > 0) spawn = sum / n;
            }
            Map.GenerateAround(spawn);

            var selections = GameState.Instance?.PlayerSelections;
            if (selections == null || selections.Count == 0)
                selections = new() { new PlayerSelection(SaveSystem.MainCharacterId, 0, 0) };

            for (int i = 0; i < selections.Count; i++)
            {
                var sel    = selections[i];
                var player = PlayerScene.Instantiate<Player>();
                player.CharacterId    = sel.CharacterId;
                player.VariantIndex   = sel.VariantIndex;
                player.PlayerIndex    = sel.PlayerIndex;
                player.WeaponId       = sel.WeaponId;
                player.GlobalPosition = spawn + Vector2.FromAngle(Mathf.Tau * i / selections.Count) *
                                        (selections.Count > 1 ? 60f : 0f);
                Entities.AddChild(player);
            }
        }
    }
}
