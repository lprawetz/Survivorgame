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

        // ─── Materialien (wie Gold: pro Spieler, jeder bekommt den vollen Fund) ───

        [Signal] public delegate void MaterialsChangedEventHandler(int playerIndex);

        private static readonly int MaterialCount = System.Enum.GetValues(typeof(Equipment.MaterialType)).Length;
        private readonly int[,] _materials = new int[PlayerInputManager.MaxPlayers, MaterialCount];

        public int GetMaterial(int playerIndex, Equipment.MaterialType m) =>
            IsValid(playerIndex) ? _materials[playerIndex, (int)m] : 0;

        public void AddMaterialToAll(Equipment.MaterialType m, int amount)
        {
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && IsValid(p.PlayerIndex))
                {
                    _materials[p.PlayerIndex, (int)m] += amount;
                    EmitSignal(SignalName.MaterialsChanged, p.PlayerIndex);
                }
        }

        /// <summary>Material nur für einen Spieler (z. B. Kauf beim Materialhändler).</summary>
        public void AddMaterial(int playerIndex, Equipment.MaterialType m, int amount)
        {
            if (!IsValid(playerIndex)) return;
            _materials[playerIndex, (int)m] += amount;
            EmitSignal(SignalName.MaterialsChanged, playerIndex);
        }

        /// <returns>true wenn genug vorhanden war und abgezogen wurde.</returns>
        public bool SpendMaterial(int playerIndex, Equipment.MaterialType m, int amount)
        {
            if (!IsValid(playerIndex) || _materials[playerIndex, (int)m] < amount) return false;
            _materials[playerIndex, (int)m] -= amount;
            EmitSignal(SignalName.MaterialsChanged, playerIndex);
            return true;
        }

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

        // XP-Kurve: steigt mit Level^2,3. Zusammen mit den gedämpften Gegner-EP (EnemyBase.UpdateRewards)
        // ergibt das grob Level 8 nach 5 min, 16 nach 10 min und ~34 nach 30 min (mit 25·L^2,4: 7 / 14 / 30).
        // Dafür ist jedes Level-Up stärker (LevelUpSystem: +2 Fähigkeitsstufen, Upgrades mit Seltenheitsgrad).
        private static int ComputeXpRequired(int level) => Mathf.RoundToInt(22f * Mathf.Pow(level, 2.3f) + 28f);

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
                    AddGold(p.PlayerIndex, Mathf.RoundToInt(amount * (1f + p.Tree.Get("g:gold")))); // Skilltree „Goldader“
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

        // ─── Spielstand ───────────────────────────────────────────────────

        public Godot.Collections.Dictionary CaptureState()
        {
            var gold = new Godot.Collections.Array();
            foreach (int g in _gold) gold.Add(g);
            var materials = new Godot.Collections.Array();
            for (int p = 0; p < _gold.Length; p++)
            {
                var row = new Godot.Collections.Array();
                for (int m = 0; m < MaterialCount; m++) row.Add(_materials[p, m]);
                materials.Add(row);
            }
            return new Godot.Collections.Dictionary { ["level"] = _level, ["xp"] = _currentXp, ["gold"] = gold, ["materials"] = materials };
        }

        /// <summary>Stand setzen, ohne Level-Ups auszulösen.</summary>
        public void RestoreState(Godot.Collections.Dictionary d)
        {
            _level     = Mathf.Max(1, Core.SessionSave.Int(d, "level", 1));
            _currentXp = Mathf.Max(0, Core.SessionSave.Int(d, "xp"));
            var gold = Core.SessionSave.Arr(d, "gold");
            for (int i = 0; i < _gold.Length; i++)
            {
                _gold[i] = i < gold.Count ? (int)gold[i].AsDouble() : 0;
                EmitSignal(SignalName.GoldChanged, i, _gold[i]);
            }
            var materials = Core.SessionSave.Arr(d, "materials");
            for (int p = 0; p < _gold.Length; p++)
            {
                var row = p < materials.Count ? materials[p].AsGodotArray() : new Godot.Collections.Array();
                for (int m = 0; m < MaterialCount; m++)
                    _materials[p, m] = m < row.Count ? (int)row[m].AsDouble() : 0;
                EmitSignal(SignalName.MaterialsChanged, p);
            }
            EmitSignal(SignalName.ExperienceChanged, _currentXp, ComputeXpRequired(_level));
        }

        private static bool IsValid(int playerIndex) =>
            playerIndex >= 0 && playerIndex < PlayerInputManager.MaxPlayers;
    }
}
