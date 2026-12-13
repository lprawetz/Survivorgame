using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Combat.Enemies
{
    /// <summary>
    /// Knochenrufer: hält großen Abstand. Stirbt ein Gegner in seiner Nähe, zieht er nach kurzer
    /// Verzögerung (violetter Faden zur Leiche) einen Knochenknecht aus dem Boden. Knechte sind
    /// schwach, tragen keine Beute und werden nicht erneut erweckt. Höchstens MaxRaised gleichzeitig.
    /// </summary>
    public partial class NecromancerEnemy : EnemyBase
    {
        [Export] public float RaiseRadius   { get; set; } = 280f;
        [Export] public float RaiseCooldown { get; set; } = 2.5f;
        [Export] public float RaiseDelay    { get; set; } = 0.9f;
        [Export] public int   MaxRaised     { get; set; } = 5;
        [Export] public float MinDistance   { get; set; } = 220f;
        [Export] public float MaxDistance   { get; set; } = 320f;

        private sealed class Pending { public Vector2 Position; public float Time; }

        private readonly List<Pending>   _pending = new();
        private readonly List<EnemyBase> _raised  = new();
        private float _cooldown;

        // Tod_5 – dieselbe Magie wie in den Augen der Knochenknechte
        private static readonly Color SoulColor = new(0.788f, 0.357f, 0.729f);

        public override void _Ready()
        {
            base._Ready();
            Killed += OnEnemyKilled;
        }

        public override void _ExitTree()
        {
            Killed -= OnEnemyKilled;
            base._ExitTree();
        }

        protected override Vector2 Steer(Vector2 toGoal) => KeepDistance(toGoal, MinDistance, MaxDistance);

        private void OnEnemyKilled(EnemyBase e)
        {
            if (IsDead || e == this || !IsInstanceValid(e) || e.Summoned || e.IsBoss || e.Stationary) return;
            if (_cooldown > 0f) return;
            if (e.GlobalPosition.DistanceSquaredTo(GlobalPosition) > RaiseRadius * RaiseRadius) return;
            _raised.RemoveAll(r => !IsInstanceValid(r) || r.IsDead);
            if (_raised.Count + _pending.Count >= MaxRaised) return;
            _pending.Add(new Pending { Position = e.GlobalPosition, Time = RaiseDelay });
            _cooldown = RaiseCooldown;
        }

        protected override void Behave(float dt)
        {
            if (_cooldown > 0f) _cooldown -= dt;
            if (_pending.Count == 0) return;
            QueueRedraw();
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                _pending[i].Time -= dt;
                if (_pending[i].Time > 0f) continue;
                Vector2 pos = _pending[i].Position;
                _pending.RemoveAt(i);
                var scene = SynergyCatalog.Load(SynergyCatalog.KnochenknechtScene);
                var knecht = EnemySpawner.Instance?.SpawnSupport(scene, pos);
                if (knecht != null)
                {
                    _raised.Add(knecht);
                    if (Target != null) knecht.PullAggro(Target, alertPack: false); // erhebt sich mitten im Kampf
                }
            }
        }

        public override void _Draw()
        {
            base._Draw();
            foreach (var p in _pending)
            {
                float k = 1f - Mathf.Clamp(p.Time / RaiseDelay, 0f, 1f);
                Vector2 local = ToLocal(p.Position);
                DrawLine(new Vector2(14, -22), local, new Color(SoulColor, 0.25f + 0.5f * k), 1.5f);
                DrawSetTransform(local + new Vector2(0, 14), 0f, new Vector2(1f, 0.5f) / Scale);
                DrawCircle(Vector2.Zero, 4f + 12f * k, new Color(SoulColor, 0.15f + 0.3f * k));
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            }
        }
    }
}
