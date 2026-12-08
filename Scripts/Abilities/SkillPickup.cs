using Godot;
using System;

namespace SurvivorGame.Abilities
{
    /// <summary>
    /// Aufsammelbares Objekt am Boden (z. B. Thaliras Tränen). Lebende Spieler in PickupRadius
    /// lösen OnPickup aus. Verblasst nach Lifetime.
    /// </summary>
    public partial class SkillPickup : Node2D
    {
        public float Lifetime     = 10f;
        public float PickupRadius = 34f;
        public Color Color        = new(0.45f, 0.8f, 1f);

        public Action<SkillPickup, Player> OnPickup;

        private float _age;

        public override void _Ready() => ZIndex = 1;

        public override void _PhysicsProcess(double delta)
        {
            _age += (float)delta;
            if (_age >= Lifetime) { QueueFree(); return; }

            float r2 = PickupRadius * PickupRadius;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && !p.IsDead && p.GlobalPosition.DistanceSquaredTo(GlobalPosition) <= r2)
                {
                    OnPickup?.Invoke(this, p);
                    QueueFree();
                    return;
                }
            QueueRedraw();
        }

        public override void _Draw()
        {
            float fade = Mathf.Clamp((Lifetime - _age) / 1.5f, 0f, 1f);
            float bob  = Mathf.Sin(_age * 4f) * 2f;
            Vector2 c  = new(0, bob);
            DrawCircle(c + new Vector2(0, 2), 9f, new Color(Color, 0.25f * fade));
            DrawColoredPolygon(new[] { c + new Vector2(0, -9), c + new Vector2(5, 0), c + new Vector2(0, 5), c + new Vector2(-5, 0) },
                new Color(Color, 0.9f * fade));
            DrawCircle(c + new Vector2(-1.5f, -1f), 1.5f, new Color(1, 1, 1, fade));
        }
    }
}
