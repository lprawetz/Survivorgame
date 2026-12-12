using Godot;

namespace SurvivorGame.Combat.Enemies
{
    /// <summary>
    /// Blutpfahl: steht fest im Boden und treibt alle Gegner im Umkreis an (schneller, mehr Schaden).
    /// Die Reichweite ist als pulsierender roter Ring am Boden zu sehen; angetriebene Gegner sind
    /// leicht gerötet. Greift selbst nicht an.
    /// </summary>
    public partial class TotemEnemy : EnemyBase
    {
        [Export] public float AuraRadius { get; set; } = 230f;
        [Export] public float SpeedMul   { get; set; } = 1.35f;
        [Export] public float DamageMul  { get; set; } = 1.3f;

        private float _tick;
        private float _time;

        // Gefahr_3
        private static readonly Color AuraColor = new(0.773f, 0.02f, 0.125f);

        protected override void Behave(float dt)
        {
            _time += dt;
            QueueRedraw();
            _tick -= dt;
            if (_tick > 0f) return;
            _tick = 0.25f;
            float speed = SpeedMul, damage = DamageMul;
            ForEachInRange(GlobalPosition, AuraRadius, this, e =>
            {
                if (e is TotemEnemy || e.IsBoss) return;
                e.ApplyRally(speed, damage, 0.6f);
            });
        }

        public override void _Draw()
        {
            base._Draw();
            float pulse = 0.5f + 0.5f * Mathf.Sin(_time * 3f);
            // Fußpunkt des Pfahls liegt unten im 80-px-Sprite
            DrawSetTransform(new Vector2(0, 34), 0f, new Vector2(1f, 0.55f) / Scale);
            DrawCircle(Vector2.Zero, AuraRadius, new Color(AuraColor, 0.04f + 0.03f * pulse));
            DrawArc(Vector2.Zero, AuraRadius, 0f, Mathf.Tau, 64, new Color(AuraColor, 0.25f + 0.2f * pulse), 2f);
            DrawArc(Vector2.Zero, AuraRadius * (0.3f + 0.7f * (_time * 0.5f % 1f)), 0f, Mathf.Tau, 48,
                    new Color(AuraColor, 0.18f * (1f - (_time * 0.5f % 1f))), 1.5f);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
    }
}
