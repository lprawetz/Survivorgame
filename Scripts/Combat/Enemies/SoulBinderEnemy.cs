using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Combat.Enemies
{
    /// <summary>
    /// Seelenbinder: hält Abstand und bindet sich mit den nächsten Gegnern zu einem Seelenband.
    /// Solange das Band hält, wird jeder Treffer auf einen Gebundenen gleichmäßig auf alle verteilt
    /// – der Binder selbst trägt seinen Anteil mit. Fällt der Binder, reißt das Band.
    /// Gegenmittel: Flächenschaden, Hinrichtungen oder den Binder zuerst ausschalten.
    /// </summary>
    public partial class SoulBinderEnemy : EnemyBase
    {
        [Export] public float BindRadius   { get; set; } = 190f;
        [Export] public float BindInterval { get; set; } = 9f;
        [Export] public float BindDuration { get; set; } = 7f;
        [Export] public int   MaxTargets   { get; set; } = 5;
        [Export] public float MinDistance  { get; set; } = 160f;
        [Export] public float MaxDistance  { get; set; } = 250f;
        /// <summary>Band reißt, wenn ein Gebundener sich weiter als das vom Binder entfernt.</summary>
        [Export] public float BreakDistance { get; set; } = 420f;

        private float _cooldown = 2f;
        private float _bondTime;
        private float _pulse;
        private SoulBond _own;
        private readonly List<EnemyBase> _candidates = new();

        // kühles Violett: hebt sich von Heilung (grün), Schild (Bernstein) und Antreiben (rot) ab
        private static readonly Color BondColor = new(0.72f, 0.5f, 1f);

        protected override Vector2 Steer(Vector2 toGoal) => KeepDistance(toGoal, MinDistance, MaxDistance);

        protected override void Behave(float dt)
        {
            if (_pulse > 0f) _pulse = Mathf.Max(0f, _pulse - dt * 1.6f);
            if (_own != null)
            {
                _bondTime -= dt;
                // zu weit weggelaufene Gebundene fallen heraus
                for (int i = _own.Members.Count - 1; i >= 0; i--)
                {
                    var m = _own.Members[i];
                    if (m != this && (!IsInstanceValid(m) || m.IsDead ||
                        m.GlobalPosition.DistanceSquaredTo(GlobalPosition) > BreakDistance * BreakDistance))
                        _own.Remove(m);
                }
                if (_bondTime <= 0f || !_own.Active) Release();
                QueueRedraw();
                return;
            }
            if (_pulse > 0f) QueueRedraw();

            _cooldown -= dt;
            if (_cooldown > 0f) return;

            _candidates.Clear();
            var list = _candidates;
            ForEachInRange(GlobalPosition, BindRadius, this, e =>
            {
                if (!e.IsBoss && !e.Stationary && e.Bond == null && e is not SoulBinderEnemy) list.Add(e);
            });
            if (_candidates.Count == 0) { _cooldown = 1f; return; }

            Vector2 pos = GlobalPosition;
            _candidates.Sort((a, b) => a.GlobalPosition.DistanceSquaredTo(pos).CompareTo(b.GlobalPosition.DistanceSquaredTo(pos)));
            _own = new SoulBond();
            _own.Add(this);
            for (int i = 0; i < _candidates.Count && i < MaxTargets; i++) _own.Add(_candidates[i]);
            _candidates.Clear();
            _bondTime = BindDuration;
            _pulse = 1f;
        }

        private void Release()
        {
            _own?.Dissolve();
            _own = null;
            _cooldown = BindInterval;
            QueueRedraw();
        }

        protected override void Die()
        {
            Release();
            base.Die();
        }

        public override void _ExitTree()
        {
            Release();
            base._ExitTree();
        }

        public override void _Draw()
        {
            base._Draw();
            if (_own != null)
            {
                // flackernde Seelenfäden vom Binder zu jedem Gebundenen
                float t = Time.GetTicksMsec() / 1000f;
                float fade = Mathf.Clamp(_bondTime / 0.8f, 0f, 1f);
                Vector2 from = new(0, -6f);
                foreach (var m in _own.Members)
                {
                    if (m == this || !IsInstanceValid(m)) continue;
                    Vector2 to = ToLocal(m.GlobalPosition);
                    float a = (0.45f + 0.2f * Mathf.Sin(t * 7f + to.X * 0.05f)) * fade;
                    DrawLine(from, to, new Color(BondColor, a * 0.45f), 4f / Scale.X);
                    DrawLine(from, to, new Color(BondColor.Lightened(0.4f), a), 1.5f / Scale.X);
                    DrawCircle(to, 3f / Scale.X, new Color(BondColor, a));
                }
            }
            if (_pulse > 0f)
            {
                float r = Mathf.Lerp(24f, BindRadius, 1f - _pulse); // breitet sich aus: das Band greift nach den Nachbarn
                DrawSetTransform(new Vector2(0, 20), 0f, new Vector2(1f, 0.55f) / Scale);
                DrawArc(Vector2.Zero, r, 0f, Mathf.Tau, 48, new Color(BondColor, 0.6f * _pulse), 2.5f);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            }
        }
    }
}
