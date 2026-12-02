using Godot;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// Verwaltet Erfahrung, Level und Gold.
    ///
    /// Coop-Regeln (GamesPlan 13.6):
    ///   - XP ist geteilt: alle Spieler leveln gleichzeitig mit derselben XP-Kurve.
    ///     Deshalb gibt es genau einen XP-Stand für die Gruppe.
    ///   - Gold wird pro Spieler getrennt geführt; jeder erhält den vollen Drop-Betrag.
    /// </summary>
    public partial class ExperienceSystem : Node
    {
        [Signal] public delegate void LevelUpEventHandler(int newLevel);
        [Signal] public delegate void ExperienceChangedEventHandler(int current, int required);
        [Signal] public delegate void GoldChangedEventHandler(int playerIndex, int gold);

        private int _level     = 1;
        private int _currentXp = 0;
        private readonly int[]   _gold           = new int[PlayerInputManager.MaxPlayers];
        private readonly float[] _goldMultiplier = { 1f, 1f, 1f, 1f };
        private readonly float[] _goldBoostTime  = new float[PlayerInputManager.MaxPlayers];

        public int Level      => _level;
        public int CurrentXp  => _currentXp;
        public int XpRequired => ComputeXpRequired(_level);

        public int GetGold(int playerIndex) => IsValid(playerIndex) ? _gold[playerIndex] : 0;

        public override void _Ready() => AddToGroup("experience_system");

        public override void _Process(double delta)
        {
            for (int i = 0; i < _goldBoostTime.Length; i++)
            {
                if (_goldBoostTime[i] <= 0f) continue;
                _goldBoostTime[i] -= (float)delta;
                if (_goldBoostTime[i] <= 0f) _goldMultiplier[i] = 1f;
            }
        }

        // XP-Kurve: steigt quadratisch mit dem Level
        private static int ComputeXpRequired(int level) => 50 + level * 30 + level * level * 5;

        /// <summary>Wird mit EnemySpawner.DropCollected verbunden.</summary>
        public void OnDropCollected(int experience, int gold)
        {
            AddExperience(experience);
            AddGoldToAll(gold);
        }

        public void AddExperience(int amount)
        {
            _currentXp += amount;

            // Mehrfaches Level-Up in einem Frame möglich (z. B. Boss-Drop) – jedes wird
            // einzeln gemeldet und vom LevelUpSystem in eine Warteschlange gestellt.
            while (_currentXp >= ComputeXpRequired(_level))
            {
                _currentXp -= ComputeXpRequired(_level);
                _level++;
                EmitSignal(SignalName.LevelUp, _level);
            }

            EmitSignal(SignalName.ExperienceChanged, _currentXp, ComputeXpRequired(_level));
        }

        /// <summary>Jeder Spieler erhält den vollen Betrag (kein Teilen).</summary>
        public void AddGoldToAll(int amount)
        {
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p)
                    AddGold(p.PlayerIndex, amount);
        }

        public void AddGold(int playerIndex, int amount)
        {
            if (!IsValid(playerIndex)) return;
            _gold[playerIndex] += Mathf.RoundToInt(amount * _goldMultiplier[playerIndex]);
            EmitSignal(SignalName.GoldChanged, playerIndex, _gold[playerIndex]);
        }

        /// <returns>true wenn Gold abgezogen werden konnte, false bei zu wenig Gold.</returns>
        public bool SpendGold(int playerIndex, int amount)
        {
            if (!IsValid(playerIndex) || _gold[playerIndex] < amount) return false;
            _gold[playerIndex] -= amount;
            EmitSignal(SignalName.GoldChanged, playerIndex, _gold[playerIndex]);
            return true;
        }

        /// <summary>Gold-Multiplikator für einen Spieler für eine Dauer (z. B. Goldene Gelegenheit).</summary>
        public void SetGoldBoost(int playerIndex, float multiplier, float duration)
        {
            if (!IsValid(playerIndex)) return;
            _goldMultiplier[playerIndex] = multiplier;
            _goldBoostTime[playerIndex]  = duration;
        }

        public bool HasGoldBoost(int playerIndex) => IsValid(playerIndex) && _goldBoostTime[playerIndex] > 0f;

        private static bool IsValid(int playerIndex) =>
            playerIndex >= 0 && playerIndex < PlayerInputManager.MaxPlayers;
    }
}
