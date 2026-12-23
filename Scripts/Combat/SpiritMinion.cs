using Godot;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// Schattengeist aus „Totenruf": jagt den nächsten Gegner, verursacht Schaden bei
    /// Berührung und verschwindet nach Lifetime Sekunden.
    /// </summary>
    public partial class SpiritMinion : Node2D
    {
        public float Damage       { get; set; } = 18f;
        public float Speed        { get; set; } = 260f;
        public float Lifetime     { get; set; } = 10f;
        public float HitRange     { get; set; } = 22f;
        public float HitCooldown  { get; set; } = 0.4f;
        public float SearchRange  { get; set; } = 500f;
        public Player Source      { get; set; }
        public string Label       { get; set; }

        private float     _age;
        private float     _cooldown;
        private EnemyBase _target;

        public override void _Ready() => ZIndex = 4;

        public override void _PhysicsProcess(double delta)
        {
            float dt = (float)delta;
            _age      += dt;
            _cooldown -= dt;
            if (_age >= Lifetime) { QueueFree(); return; }

            if (_target == null || !IsInstanceValid(_target))
                _target = FindTarget();

            if (_target != null)
            {
                Vector2 to = _target.GlobalPosition - GlobalPosition;
                if (to.Length() <= HitRange)
                {
                    if (_cooldown <= 0f)
                    {
                        _target.TakeHit(Damage, DamageElement.Death, Source, Label);
                        _cooldown = HitCooldown;
                    }
                }
                else
                {
                    GlobalPosition += to.Normalized() * Speed * dt;
                }
            }
            QueueRedraw();
        }

        private EnemyBase FindTarget()
        {
            EnemyBase best = null;
            float bestDist = SearchRange * SearchRange;
            foreach (Node node in GetTree().GetNodesInGroup("enemy"))
            {
                if (node is not EnemyBase e || !IsInstanceValid(e)) continue;
                float d = e.GlobalPosition.DistanceSquaredTo(GlobalPosition);
                if (d < bestDist) { bestDist = d; best = e; }
            }
            return best;
        }

        public override void _Draw()
        {
            float fade = Mathf.Clamp((Lifetime - _age) / 1.5f, 0f, 1f);
            DrawCircle(Vector2.Zero, 11f, new Color(0.29f, 0f, 0.5f, 0.6f * fade));   // Tiefes Lila
            DrawCircle(Vector2.Zero, 5f,  new Color(0.85f, 0.7f, 1f, 0.9f * fade));
        }
    }
}
