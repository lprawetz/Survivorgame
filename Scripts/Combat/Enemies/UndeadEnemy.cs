using Godot;

namespace SurvivorGame.Combat.Enemies
{
    /// <summary>
    /// Untoter aus den Heldengräbern (Grabschlurfer, Gerippe). Das Sprite ist ein Animationsstreifen
    /// (Tools/EnemyArt/Export-UndeadEnemies.ps1): Bildbreite = Bildhöhe, beim Laufen wechseln die Bilder.
    /// Beim Erscheinen steigt er aus dem Boden (wächst von den Füßen nach oben, Erdkrümel) und ist
    /// währenddessen harmlos und regungslos.
    /// </summary>
    public partial class UndeadEnemy : EnemyBase
    {
        [Export] public float WalkFps  { get; set; } = 7f;
        [Export] public float RiseTime { get; set; } = 0.7f;

        private float _rise;
        private float _anim;
        private float _contact;

        public bool Rising => _rise < RiseTime;

        public override void _Ready()
        {
            base._Ready();
            if (Sprite?.Texture is { } tex)
                Sprite.Hframes = Mathf.Max(1, tex.GetWidth() / Mathf.Max(1, tex.GetHeight()));
            _contact = ContactDamage;
            ContactDamage = 0f;
            _anim = GD.Randf() * 4f;
            if (Sprite != null) Sprite.Scale = new Vector2(1f, 0.05f);
        }

        protected override Vector2 Steer(Vector2 toGoal) => Rising ? Vector2.Zero : base.Steer(toGoal);

        protected override void Behave(float dt)
        {
            if (Sprite == null) return;
            if (Rising)
            {
                _rise += dt;
                float k = Mathf.Clamp(_rise / RiseTime, 0f, 1f);
                float e = 1f - (1f - k) * (1f - k);
                // Von den Füßen aus nach oben wachsen (Füße = untere Bildkante)
                float h = Sprite.Texture != null ? Sprite.Texture.GetHeight() : 64f;
                Sprite.Scale  = new Vector2(1f, Mathf.Max(0.05f, e));
                Sprite.Offset = new Vector2(0f, h * 0.5f * (1f - Sprite.Scale.Y) / Sprite.Scale.Y);
                if (!Rising) { ContactDamage = _contact; Sprite.Scale = Vector2.One; Sprite.Offset = Vector2.Zero; }
                QueueRedraw();
                return;
            }
            if (Sprite.Hframes <= 1) return;
            bool moving = Velocity.LengthSquared() > 25f;
            _anim += dt * (moving ? WalkFps : 1.5f);
            Sprite.Frame = moving ? (int)_anim % Sprite.Hframes : (int)_anim % 2 * 2;
        }

        public override void _Draw()
        {
            base._Draw();
            if (!Rising) return;
            // Aufgewühlte Erde um die Füße
            float k = Mathf.Clamp(_rise / RiseTime, 0f, 1f);
            var dirt = new Color("332039");
            for (int i = 0; i < 9; i++)
            {
                float a = i * 0.7f + 0.3f;
                Vector2 p = new Vector2(Mathf.Cos(a) * (8f + 16f * k), 26f + Mathf.Sin(a) * 4f - Mathf.Sin(k * Mathf.Pi) * (6f + i % 3 * 4f));
                DrawRect(new Rect2(p, new Vector2(3, 3)), new Color(dirt, 1f - k * 0.6f));
            }
        }
    }
}
