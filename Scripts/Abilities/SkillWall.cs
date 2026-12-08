using Godot;
using System;

namespace SurvivorGame.Abilities
{
    /// <summary>
    /// Steinsäule (Rusks Steinwall): blockiert Gegner physisch. Liegt auf der Ebene
    /// „player_body", die Gegner abfragen – Spieler selbst kollidieren mit nichts und laufen
    /// hindurch. Nach Lifetime zerbricht sie (OnShatter).
    /// </summary>
    public partial class SkillWall : StaticBody2D
    {
        public float Radius   = 22f;
        public float Lifetime = 4f;
        public Color Color    = new(0.6f, 0.52f, 0.4f);

        public Action<SkillWall>        OnShatter;
        public Action<SkillWall, float> OnUpdate;

        private float _age;

        public override void _Ready()
        {
            CollisionLayer = 1;
            CollisionMask  = 0;
            AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = Radius } });
            ZIndex = 1;
        }

        public override void _PhysicsProcess(double delta)
        {
            float dt = (float)delta;
            _age += dt;
            OnUpdate?.Invoke(this, dt);
            if (_age >= Lifetime) { OnShatter?.Invoke(this); QueueFree(); return; }
            QueueRedraw();
        }

        public override void _Draw()
        {
            float rise = Mathf.Clamp(_age / 0.2f, 0f, 1f);
            float h    = 34f * rise;
            DrawCircle(new Vector2(0, 6), Radius, new Color(0, 0, 0, 0.25f));
            DrawRect(new Rect2(-Radius * 0.8f, 6 - h, Radius * 1.6f, h), Color);
            DrawRect(new Rect2(-Radius * 0.8f, 6 - h, Radius * 1.6f, h), Color.Darkened(0.45f), false, 2f);
            DrawLine(new Vector2(-Radius * 0.3f, 6 - h * 0.8f), new Vector2(Radius * 0.1f, 6 - h * 0.4f), Color.Darkened(0.35f), 1.5f);
        }
    }
}
