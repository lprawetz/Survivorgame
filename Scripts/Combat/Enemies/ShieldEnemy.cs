using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Combat.Enemies
{
    /// <summary>
    /// Borkenwächter: langsamer, zäher Käfer. Legt in regelmäßigen Abständen einen Borkenschild
    /// um die nächsten Gegner (fängt einen Teil ihrer LP an Schaden ab). Der Schild verfällt nach
    /// einigen Sekunden; Hinrichtungen gehen hindurch.
    /// </summary>
    public partial class ShieldEnemy : EnemyBase
    {
        [Export] public float ShieldRadius   { get; set; } = 160f;
        [Export] public float ShieldInterval { get; set; } = 6f;
        /// <summary>Schildstärke als Anteil der maximalen LP des Empfängers.</summary>
        [Export] public float ShieldFraction { get; set; } = 0.3f;
        [Export] public float ShieldDuration { get; set; } = 6.5f;
        [Export] public int   MaxTargets     { get; set; } = 8;

        private float _cooldown = 1f;
        private float _pulse;
        private readonly List<EnemyBase> _candidates = new();

        // Bernstein_3 wie die Harzfugen im Panzer
        private static readonly Color PulseColor = new(0.906f, 0.635f, 0.012f);

        protected override void Behave(float dt)
        {
            if (_pulse > 0f) { _pulse = Mathf.Max(0f, _pulse - dt * 1.8f); QueueRedraw(); }
            _cooldown -= dt;
            if (_cooldown > 0f) return;
            _cooldown = ShieldInterval;

            _candidates.Clear();
            var list = _candidates;
            ForEachInRange(GlobalPosition, ShieldRadius, this, e => { if (!e.IsBoss && !e.Stationary) list.Add(e); });
            if (_candidates.Count == 0) { _cooldown = 1f; return; }

            Vector2 pos = GlobalPosition;
            _candidates.Sort((a, b) => a.GlobalPosition.DistanceSquaredTo(pos).CompareTo(b.GlobalPosition.DistanceSquaredTo(pos)));
            for (int i = 0; i < _candidates.Count && i < MaxTargets; i++)
                _candidates[i].GrantShield(_candidates[i].MaxHp * ShieldFraction, ShieldDuration);
            _candidates.Clear();
            _pulse = 1f;
        }

        public override void _Draw()
        {
            base._Draw();
            if (_pulse <= 0f) return;
            float r = Mathf.Lerp(ShieldRadius, 24f, 1f - _pulse); // zieht sich zusammen: Schilde „fliegen“ zu den Verbündeten
            DrawSetTransform(new Vector2(0, 20), 0f, new Vector2(1f, 0.55f) / Scale);
            DrawArc(Vector2.Zero, r, 0f, Mathf.Tau, 48, new Color(PulseColor, 0.65f * _pulse), 2.5f);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
    }
}
