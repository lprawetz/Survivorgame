using Godot;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// Kurzlebiger, rein visueller Effekt (ausblendender Ring) für Fähigkeiten.
    /// Platzhalter, bis es Partikel-/Sprite-Effekte gibt.
    /// </summary>
    public partial class AbilityEffect : Node2D
    {
        public float Radius   { get; set; } = 100f;
        public Color Color    { get; set; } = Colors.White;
        public float Duration { get; set; } = 0.4f;

        private float _age;

        public static AbilityEffect Ring(Vector2 position, float radius, Color color, float duration) =>
            new() { GlobalPosition = position, Radius = radius, Color = color, Duration = duration };

        public override void _Ready() => ZIndex = 5;

        public override void _Process(double delta)
        {
            _age += (float)delta;
            if (_age >= Duration) { QueueFree(); return; }
            QueueRedraw();
        }

        public override void _Draw()
        {
            float t     = Mathf.Clamp(_age / Duration, 0f, 1f);
            float alpha = 1f - t;
            DrawCircle(Vector2.Zero, Radius, new Color(Color, 0.15f * alpha));
            DrawArc(Vector2.Zero, Radius * (0.7f + 0.3f * t), 0f, Mathf.Tau, 64, new Color(Color, alpha), 4f);
        }
    }
}
