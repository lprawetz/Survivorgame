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
    ///   LevelUpSystem.SkillSelected  → UpgradeApplier (nur der wählende Spieler)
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
        }

        public override void _ExitTree()
        {
            if (Instance == this) Instance = null;
            PauseController.Reset(this);
        }

        public override void _Ready()
        {
            PauseController.Reset(this);

            Map        = GetNode<MapGenerator>("Map");
            Entities   = GetNode<Node2D>("Entities");
            Experience = GetNode<ExperienceSystem>("ExperienceSystem");

            var spawner         = GetNode<EnemySpawner>("EnemySpawner");
            var levelUp         = GetNode<LevelUpSystem>("LevelUpSystem");
            var upgrades        = GetNode<UpgradeApplier>("UpgradeApplier");
            var round           = GetNode<RoundManager>("RoundManager");
            var merchantSpawner = GetNode<MerchantSpawner>("MerchantSpawner");
            var merchantUi      = GetNode<MerchantUI>("MerchantUI");
            var levelUpUi       = GetNode<LevelUpUI>("LevelUpUI");
            var gameOver        = GetNode<GameOverScreen>("GameOverScreen");
            var hud             = GetNode<HUD>("HUD/HUDControl");

            Spawner = spawner;

            SpawnPlayers();

            // Fog of War (Minikarte) und Grab der Helden werden im Code ergänzt
            Fog = new FogOfWar { Name = "FogOfWar" };
            AddChild(Fog);
            Fog.Setup(Map);
            HeroTombs = new Tombs.TombManager { Name = "TombManager" };
            AddChild(HeroTombs);

            spawner.DropCollected += Experience.OnDropCollected;
            spawner.BossDefeated  += round.OnBossDefeated;
            Experience.LevelUp    += levelUp.OnPlayerLevelUp;
            upgrades.ConnectTo(levelUp);
            levelUpUi.ConnectTo(levelUp);
            gameOver.ConnectTo(round);
            hud.Setup(Experience, spawner, HeroTombs, Fog, Map);

            merchantSpawner.MerchantSpawned += m => m.ShopRequested += merchantUi.Open;
        }

        private void SpawnPlayers()
        {
            if (PlayerScene == null)
            {
                GD.PushError("[GameWorld] PlayerScene ist nicht gesetzt.");
                return;
            }

            Vector2 spawn = Map.FindSpawnPoint();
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
                player.GlobalPosition = spawn + Vector2.FromAngle(Mathf.Tau * i / selections.Count) *
                                        (selections.Count > 1 ? 60f : 0f);
                Entities.AddChild(player);
            }
        }
    }
}
