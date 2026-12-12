using Godot;
using System.Collections.Generic;
using SurvivorGame.Core;

namespace SurvivorGame.Progression
{
    /// <summary>
    /// Vergibt Erinnerungen (Währung des Skilltrees) während der Runde. Jeder Spieler
    /// verdient sie für den Charakter, den er spielt. Sie werden sofort gespeichert,
    /// gehen also auch bei Absturz oder Aufgeben nicht verloren.
    ///
    ///   je 10 überlebte Minuten +1 (höchstens 6 pro Runde)
    ///   Gewitterschwinge         +5
    ///   Jagdauftrag erfüllt      +1
    ///   Held befreit             +2
    /// </summary>
    public partial class MemoryTracker : Node
    {
        public const float TimeInterval = 600f;
        public const int   TimeCap      = 6;
        public const int   BossReward   = 5;
        public const int   HuntReward   = 1;
        public const int   TombReward   = 2;

        [Signal] public delegate void AnnouncementEventHandler(string text, float seconds);

        public static MemoryTracker Instance { get; private set; }

        private int _timeAwarded;
        private readonly Dictionary<int, int> _earned = new(); // Spielerindex → in dieser Runde

        public override void _EnterTree() => Instance = this;
        public override void _ExitTree() { if (Instance == this) Instance = null; }

        public int EarnedBy(int playerIndex) => _earned.TryGetValue(playerIndex, out int v) ? v : 0;

        public override void _Process(double delta)
        {
            var world = GameWorld.Instance;
            if (world == null || _timeAwarded >= TimeCap) return;
            int due = Mathf.Min(TimeCap, Mathf.FloorToInt(world.ElapsedTime / TimeInterval));
            if (due <= _timeAwarded) return;
            int n = due - _timeAwarded;
            _timeAwarded = due;
            AwardAll(n, null);
        }

        /// <summary>Erinnerungen an alle Spieler (für ihren jeweiligen Charakter).</summary>
        public void AwardAll(int amount, string reason)
        {
            var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            if (save == null || amount <= 0) return;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
            {
                if (node is not Player p) continue;
                save.AddMemories(p.CharacterId, amount);
                _earned[p.PlayerIndex] = EarnedBy(p.PlayerIndex) + amount;
                Combat.FloatingText.Spawn(p, p.GlobalPosition + new Vector2(0, -70),
                    $"+{amount} Erinnerung{(amount == 1 ? "" : "en")}", new Color(0.78f, 0.7f, 1f));
            }
            if (reason != null)
                EmitSignal(SignalName.Announcement, $"{reason}: +{amount} Erinnerungen", 4f);
        }

        // ─── Spielstand ───────────────────────────────────────────────────

        public Godot.Collections.Dictionary CaptureState()
        {
            var earned = new Godot.Collections.Dictionary();
            foreach (var (i, n) in _earned) earned[i.ToString()] = n;
            return new Godot.Collections.Dictionary { ["time"] = _timeAwarded, ["earned"] = earned };
        }

        public void RestoreState(Godot.Collections.Dictionary d)
        {
            _timeAwarded = SessionSave.Int(d, "time");
            foreach (var (k, v) in SessionSave.Dict(d, "earned"))
                if (int.TryParse(k.AsString(), out int i)) _earned[i] = (int)v.AsDouble();
        }
    }
}
