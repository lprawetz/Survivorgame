using Godot;

namespace SurvivorGame.Combat.Enemies
{
    /// <summary>
    /// Stachelspucker: hält Abstand, bleibt zum Spucken stehen und bläht sich kurz auf (Warnzeichen),
    /// dann fliegt ein Stachel dorthin, wo das Ziel gerade steht – seitlich ausweichen hilft.
    /// Hinter einem Borkenwächter oder im Umkreis eines Blutpfahls wird er richtig unangenehm.
    /// </summary>
    public partial class SpitterEnemy : EnemyBase
    {
        [Export] public float FireInterval    { get; set; } = 2.8f;
        [Export] public float WindUp          { get; set; } = 0.55f;
        [Export] public float FireRange       { get; set; } = 420f;
        [Export] public float ProjectileSpeed { get; set; } = 240f;
        /// <summary>Geschossschaden relativ zum Kontaktschaden.</summary>
        [Export] public float ProjectileDamageMul { get; set; } = 1.3f;
        [Export] public float MinDistance     { get; set; } = 200f;
        [Export] public float MaxDistance     { get; set; } = 300f;

        private float _cooldown = 1.5f;
        private float _windup;

        protected override Vector2 Steer(Vector2 toGoal) =>
            _windup > 0f ? Vector2.Zero : KeepDistance(toGoal, MinDistance, MaxDistance);

        protected override void Behave(float dt)
        {
            if (_windup > 0f)
            {
                _windup -= dt;
                float k = 1f - Mathf.Clamp(_windup / WindUp, 0f, 1f);
                if (Sprite != null) Sprite.Scale = Vector2.One * (1f + 0.12f * k);
                if (_windup <= 0f)
                {
                    if (Sprite != null) Sprite.Scale = Vector2.One;
                    Fire();
                }
                return;
            }

            _cooldown -= dt;
            if (_cooldown > 0f || Target == null || !IsInstanceValid(Target)) return;
            if (GlobalPosition.DistanceSquaredTo(Target.GlobalPosition) > FireRange * FireRange) return;
            _windup   = WindUp;
            _cooldown = FireInterval;
        }

        private void Fire()
        {
            if (Target == null || !IsInstanceValid(Target) || Target.IsDead) return;
            Vector2 from = GlobalPosition + new Vector2(0, -6);
            Vector2 dir  = (Target.GlobalPosition - from).Normalized();
            var spike = new EnemyProjectile
            {
                Velocity = dir * ProjectileSpeed,
                Damage   = ContactDamage * ProjectileDamageMul * DamageMultiplier,
                Source   = this,
                GlobalPosition = from + dir * 18f,
            };
            GameWorld.AddToWorld(this, spike);
        }
    }
}
