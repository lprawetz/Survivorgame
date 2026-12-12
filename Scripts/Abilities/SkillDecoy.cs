using Godot;
using System;
using System.Collections.Generic;

namespace SurvivorGame.Abilities
{
    /// <summary>
    /// Köder (Thaliras Spiegelbild): Gegner im TauntRadius laufen auf ihn statt auf die Spieler zu.
    /// Er nimmt keinen Schaden und verschwindet nach Lifetime. OnPulse wird im Takt aufgerufen
    /// (z. B. Wasserschaden um den Köder), OnEnd am Ende (z. B. Zerspringen).
    /// </summary>
    public partial class SkillDecoy : Node2D
    {
        private static readonly List<SkillDecoy> Active = new();

        public new Player Owner;
        public float  TauntRadius   = 260f;
        public float  Lifetime      = 4f;
        public float  PulseInterval = 1f;
        public Color  Color         = new(0.45f, 0.75f, 1f);
        public Texture2D Texture;

        public Action<SkillDecoy> OnPulse;
        public Action<SkillDecoy> OnEnd;

        private float _age;
        private float _pulse;

        /// <summary>Nächster Köder in Reichweite einer Gegnerposition (oder null).</summary>
        public static Vector2? FindLure(Vector2 enemyPos)
        {
            Vector2? best = null;
            float bestD = float.MaxValue;
            foreach (var d in Active)
            {
                float dist = d.GlobalPosition.DistanceSquaredTo(enemyPos);
                if (dist <= d.TauntRadius * d.TauntRadius && dist < bestD) { bestD = dist; best = d.GlobalPosition; }
            }
            return best;
        }

        public override void _Ready()
        {
            Active.Add(this);
            ZIndex = 2;
            TextureFilter = TextureFilterEnum.Nearest; // Pixel-Sprites scharf zeichnen
            _pulse = PulseInterval;
        }

        public override void _ExitTree() => Active.Remove(this);

        public override void _PhysicsProcess(double delta)
        {
            float dt = (float)delta;
            _age += dt;
            if (_age >= Lifetime) { OnEnd?.Invoke(this); QueueFree(); return; }
            _pulse -= dt;
            if (_pulse <= 0f) { _pulse = PulseInterval; OnPulse?.Invoke(this); }
            QueueRedraw();
        }

        public override void _Draw()
        {
            float fade    = Mathf.Clamp((Lifetime - _age) / 0.5f, 0f, 1f) * Mathf.Clamp(_age / 0.3f, 0f, 1f);
            float shimmer = 0.6f + 0.4f * Mathf.Sin(_age * 9f);
            DrawCircle(new Vector2(0, 20), 16f, new Color(Color, 0.25f * fade));
            if (Texture != null)
            {
                // Gleiche Größe wie die Spielfigur (Sprite2D zeichnet 1:1)
                Vector2 size = Texture.GetSize();
                DrawTextureRect(Texture, new Rect2(-size / 2f, size), false, new Color(Color.Lerp(Colors.White, 0.4f), 0.55f * shimmer * fade));
            }
            else
            {
                DrawCircle(Vector2.Zero, 14f, new Color(Color, 0.5f * shimmer * fade));
            }
            DrawArc(Vector2.Zero, 30f, 0f, Mathf.Tau, 32, new Color(Color, 0.5f * fade), 1.5f);
        }
    }
}
