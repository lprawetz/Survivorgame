using Godot;
using SurvivorGame.Core;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// Überwacht den Rundenstatus.
    ///   - Alle Spieler tot → AllPlayersDead (Game Over). Nebencharaktere, die dabei ohne
    ///     Extraleben gefallen sind, kehren laut Lore in ein Grab der Helden zurück.
    ///   - Endboss besiegt → alle toten Spieler werden wiederbelebt, RoundWon wird gesendet.
    ///   - Fallen alle nach dem Bosssieg (Weiterspielen), zählt das nicht als Tod: Niemand kehrt
    ///     ins Grab zurück; AllPlayersDead meldet nur das Rundenende (AfterVictory = true).
    /// </summary>
    public partial class RoundManager : Node
    {
        [Signal] public delegate void AllPlayersDeadEventHandler();
        [Signal] public delegate void RoundWonEventHandler();

        private bool  _roundOver;

        /// <summary>Alle sind gefallen, nachdem der Endboss schon besiegt war – kein echter Tod.</summary>
        public bool AfterVictory { get; private set; }
        private float _checkCooldown;

        public override void _Ready() => AddToGroup("round_manager");

        public override void _Process(double delta)
        {
            if (_roundOver) return;

            // Nicht jeden Frame prüfen
            _checkCooldown -= (float)delta;
            if (_checkCooldown > 0f) return;
            _checkCooldown = 0.5f;

            if (AreAllPlayersDead())
            {
                _roundOver   = true;
                AfterVictory = GameWorld.Instance?.RunWon == true;
                if (!AfterVictory) ReturnFallenCompanionsToTomb();
                EmitSignal(SignalName.AllPlayersDead);
            }
        }

        /// <summary>Mit EnemySpawner.BossDefeated verbinden.</summary>
        public void OnBossDefeated()
        {
            if (_roundOver) return;
            ReviveAllPlayers();
            EmitSignal(SignalName.RoundWon);
        }

        public void ReviveAllPlayers()
        {
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && p.IsDead)
                    p.Revive(1f);
        }

        private void ReturnFallenCompanionsToTomb()
        {
            var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            if (save == null) return;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && p.IsDead && p.CharacterId != SaveSystem.MainCharacterId)
                    save.ReturnCharacterToTomb(p.CharacterId);
        }

        private bool AreAllPlayersDead()
        {
            var players = GetTree().GetNodesInGroup("player");
            if (players.Count == 0) return false;

            foreach (Node node in players)
                if (node is Player p && !p.IsDead)
                    return false; // Mindestens einer lebt noch

            return true;
        }
    }
}
