using Godot;

namespace SurvivorGame.Combat.Enemies
{
    /// <summary>
    /// Gegnergeschoss (Stachel des Stachelspuckers). Fliegt geradeaus, trifft den ersten lebenden
    /// Spieler in Reichweite und verschwindet in Dörfern (Ruhezone). Gezeichnet statt Sprite:
    /// dunkler Umriss, brauner Schaft, helle Spitze (Palettenfarben).
    /// </summary>
    public partial class EnemyProjectile : Node2D
    {
        public Vector2   Velocity  { get; set; }
        public float     Damage    { get; set; } = 5f;
        public EnemyBase Source    { get; set; }
        public float     Lifetime  { get; set; } = 3f;
        public float     HitRadius { get; set; } = 12f;

        private static readonly Color Outline = new("1B051C"); // Neutral_1
        private static readonly Color Shaft   = new("814530"); // Erde_2
        private static readonly Color Light   = new("C9BCA7"); // Neutral_6
        private static readonly Color Tip     = new("FCF3D9"); // Neutral_7

        public override void _Ready()
        {
            ZIndex   = 5;
            Rotation = Velocity.Angle();
        }

        public override void _PhysicsProcess(double delta)
        {
            float dt = (float)delta;
            GlobalPosition += Velocity * dt;
            Lifetime -= dt;
            if (Lifetime <= 0f || Villages.Village.IsInside(GlobalPosition) || Terrain.Elevation.Blocks(GlobalPosition)) { QueueFree(); return; }

            float r2 = HitRadius * HitRadius;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
            {
                if (node is not Player p || p.IsDead) continue;
                // Trefferpunkt etwas über den Füßen (Körpermitte)
                if (p.GlobalPosition.DistanceSquaredTo(GlobalPosition) > r2 * 2.2f) continue;
                p.TakeDamage(Damage, Source != null && IsInstanceValid(Source) ? Source : null);
                QueueFree();
                return;
            }
        }

        public override void _Draw()
        {
            DrawLine(new Vector2(-9, 0), new Vector2(8, 0), Outline, 5f);
            DrawLine(new Vector2(-8, 0), new Vector2(3, 0), Shaft, 3f);
            DrawLine(new Vector2(-6, -0.5f), new Vector2(3, -0.5f), Light, 1f);
            DrawColoredPolygon(new[] { new Vector2(3, -1.6f), new Vector2(8, 0), new Vector2(3, 1.6f) }, Tip);
        }
    }
}
