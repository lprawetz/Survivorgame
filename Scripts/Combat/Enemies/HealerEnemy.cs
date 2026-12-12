using Godot;

namespace SurvivorGame.Combat.Enemies
{
    /// <summary>
    /// Moosmutter: hält Abstand zu den Helden und heilt regelmäßig verletzte Gegner im Umkreis
    /// (nicht den Endboss). Eine grüne Welle zeigt jede Heilung an – wer sie zuerst ausschaltet,
    /// hat es mit dem Rest des Trupps leichter.
    /// </summary>
    public partial class HealerEnemy : EnemyBase
    {
        [Export] public float HealRadius   { get; set; } = 170f;
        [Export] public float HealInterval { get; set; } = 3.5f;
        /// <summary>Anteil der maximalen LP, den jeder Verbündete pro Welle erhält.</summary>
        [Export] public float HealFraction { get; set; } = 0.15f;
        [Export] public float MinDistance  { get; set; } = 170f;
        [Export] public float MaxDistance  { get; set; } = 260f;

        private float _cooldown = 1.5f;
        private float _pulse; // 1 → 0 nach einer Heilung

        // Gras_6 – Heilung bleibt grün (Türkis ist für Erfahrung reserviert)
        private static readonly Color PulseColor = new(0.616f, 0.69f, 0.2f);

        protected override Vector2 Steer(Vector2 toGoal) => KeepDistance(toGoal, MinDistance, MaxDistance);

        protected override void Behave(float dt)
        {
            if (_pulse > 0f) { _pulse = Mathf.Max(0f, _pulse - dt * 1.6f); QueueRedraw(); }
            _cooldown -= dt;
            if (_cooldown > 0f) return;

            bool healed = false;
            float fraction = HealFraction;
            ForEachInRange(GlobalPosition, HealRadius, this, e =>
            {
                if (e.IsBoss || e.HpRatio >= 0.999f) return;
                if (e.Heal(e.MaxHp * fraction) > 0f) healed = true;
            });
            if (HpRatio < 0.999f && Heal(MaxHp * fraction * 0.5f) > 0f) healed = true;

            // Niemand verletzt: bald erneut prüfen statt die volle Abklingzeit zu warten
            _cooldown = healed ? HealInterval : 0.5f;
            if (healed) _pulse = 1f;
        }

        public override void _Draw()
        {
            base._Draw();
            if (_pulse <= 0f) return;
            float t = 1f - _pulse;
            float r = Mathf.Lerp(18f, HealRadius, Mathf.Sqrt(t));
            var c = PulseColor;
            DrawSetTransform(new Vector2(0, 20), 0f, new Vector2(1f, 0.55f) / Scale);
            DrawCircle(Vector2.Zero, r, new Color(c, 0.08f * _pulse));
            DrawArc(Vector2.Zero, r, 0f, Mathf.Tau, 48, new Color(c, 0.7f * _pulse), 2.5f);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
    }
}
