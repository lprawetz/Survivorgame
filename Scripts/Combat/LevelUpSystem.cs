using Godot;
using System.Collections.Generic;
using SurvivorGame.Characters;

namespace SurvivorGame.Combat
{
    public enum SkillType
    {
        DamageUp,
        MagicDamageUp,
        SpeedUp,
        HpUp,
        HpRegen,
        CritChance,
        AttackSpeed,
        AreaUp,
        Multishot
    }

    public class SkillOption
    {
        public SkillType Type        { get; }
        public string    DisplayName { get; }
        public string    Description { get; }
        public float     Value       { get; }

        public SkillOption(SkillType type, string displayName, string description, float value)
        {
            Type        = type;
            DisplayName = displayName;
            Description = description;
            Value       = value;
        }
    }

    /// <summary>
    /// Verwaltet die Skill-Auswahl beim Level-Up.
    ///
    /// Bei jedem Level-Up wählt JEDER Spieler separat (GamesPlan 13.6): Es wird eine
    /// Warteschlange mit einem Eintrag pro Spieler aufgebaut und reihum abgearbeitet.
    /// Mehrere Level-Ups im selben Frame landen ebenfalls in der Warteschlange,
    /// es geht also keine Auswahl verloren.
    ///
    /// Die 3 Optionen stammen aus dem Skill-Pool des jeweiligen Charakters
    /// (CharacterData.SkillPool, gewichtet).
    /// </summary>
    public partial class LevelUpSystem : Node
    {
        /// <summary>Neue Optionen für einen Spieler liegen bereit (UI zeigt sie an).</summary>
        [Signal] public delegate void SkillOptionsReadyEventHandler(int playerIndex);
        [Signal] public delegate void SkillSelectedEventHandler(int playerIndex, int skillTypeIndex, float value);
        /// <summary>Warteschlange leer – Spiel kann weiterlaufen.</summary>
        [Signal] public delegate void SelectionFinishedEventHandler();

        public static readonly Dictionary<SkillType, SkillOption> AllSkills = new()
        {
            { SkillType.DamageUp,      new SkillOption(SkillType.DamageUp,      "Schaden +",                 "+15% physischer Schaden (Stärke)",   0.15f) },
            { SkillType.MagicDamageUp, new SkillOption(SkillType.MagicDamageUp, "Magieschaden +",            "+15% Magieschaden (Intelligenz)",    0.15f) },
            { SkillType.SpeedUp,       new SkillOption(SkillType.SpeedUp,       "Bewegungsgeschwindigkeit +","+10% Bewegungsgeschwindigkeit",      0.10f) },
            { SkillType.HpUp,          new SkillOption(SkillType.HpUp,          "Leben +",                   "+20 maximale Lebenspunkte",          20f) },
            { SkillType.HpRegen,       new SkillOption(SkillType.HpRegen,       "Regeneration +",            "+1 LP/s Lebensregeneration",         1f) },
            { SkillType.CritChance,    new SkillOption(SkillType.CritChance,    "Kritischer Treffer +",      "+5% Crit-Chance",                    0.05f) },
            { SkillType.AttackSpeed,   new SkillOption(SkillType.AttackSpeed,   "Angriffsgeschwindigkeit +", "+10% Angriffsgeschwindigkeit",       0.10f) },
            { SkillType.AreaUp,        new SkillOption(SkillType.AreaUp,        "Wirkungsbereich +",         "+15% Projektilgröße",                0.15f) },
            { SkillType.Multishot,     new SkillOption(SkillType.Multishot,     "Mehrfachschuss",            "+1 Projektil pro Angriff",           1f) },
        };

        public List<SkillOption> CurrentOptions { get; } = new();
        public int  CurrentPlayerIndex { get; private set; } = -1;
        public bool IsSelecting => CurrentPlayerIndex >= 0;

        private readonly Queue<int> _pending = new();
        private readonly RandomNumberGenerator _rng = new();

        public override void _Ready()
        {
            _rng.Randomize();
            AddToGroup("level_up_system");
        }

        /// <summary>Wird mit ExperienceSystem.LevelUp verbunden.</summary>
        public void OnPlayerLevelUp(int newLevel)
        {
            var players = new List<Player>();
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p) players.Add(p);
            players.Sort((a, b) => a.PlayerIndex.CompareTo(b.PlayerIndex));

            foreach (var p in players)
                _pending.Enqueue(p.PlayerIndex);

            if (!IsSelecting)
                ShowNext();
        }

        private void ShowNext()
        {
            CurrentOptions.Clear();
            CurrentPlayerIndex = -1;

            while (_pending.Count > 0)
            {
                int index  = _pending.Dequeue();
                var player = FindPlayer(index);
                if (player == null) continue;

                GenerateOptions(player, 3);
                if (CurrentOptions.Count == 0) continue;

                CurrentPlayerIndex = index;
                EmitSignal(SignalName.SkillOptionsReady, index);
                return;
            }

            EmitSignal(SignalName.SelectionFinished);
        }

        private void GenerateOptions(Player player, int count)
        {
            // Gewichtete Auswahl ohne Zurücklegen aus dem Skill-Pool des Charakters
            var pool = new List<SkillWeight>();
            if (player.Data != null)
                pool.AddRange(player.Data.SkillPool);
            else
                foreach (var t in AllSkills.Keys) pool.Add(new SkillWeight(t, 1));

            // Ausgereizte Upgrades nicht mehr anbieten
            var attack = player.AutoAttack;
            pool.RemoveAll(w =>
                (w.Type == SkillType.Multishot  && attack != null && attack.ExtraProjectiles >= AutoAttack.MaxExtraProjectiles) ||
                (w.Type == SkillType.CritChance && attack != null && attack.CritChance >= 0.75f));

            for (int i = 0; i < count && pool.Count > 0; i++)
            {
                int total = 0;
                foreach (var w in pool) total += w.Weight;
                int roll = _rng.RandiRange(0, total - 1);

                for (int j = 0; j < pool.Count; j++)
                {
                    roll -= pool[j].Weight;
                    if (roll >= 0) continue;
                    CurrentOptions.Add(AllSkills[pool[j].Type]);
                    pool.RemoveAt(j);
                    break;
                }
            }
        }

        /// <summary>Vom UI aufgerufen, wenn der aktuelle Spieler eine Option wählt.</summary>
        public void SelectSkill(int optionIndex)
        {
            if (!IsSelecting || optionIndex < 0 || optionIndex >= CurrentOptions.Count) return;
            var skill = CurrentOptions[optionIndex];
            EmitSignal(SignalName.SkillSelected, CurrentPlayerIndex, (int)skill.Type, skill.Value);
            ShowNext();
        }

        private Player FindPlayer(int index)
        {
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && p.PlayerIndex == index) return p;
            return null;
        }
    }
}
