using Godot;
using SurvivorGame.Combat;
using SurvivorGame.Villages;

namespace SurvivorGame
{
    /// <summary>
    /// Sicherheitsnetz zur Ufersperre (<see cref="WaterMap"/>): Wer trotzdem im offenen Wasser steht – nach dem
    /// Laden, nach einem Teleport, durch einen Stoß oder weil ein Steg verschwunden ist –, kommt ans nächste
    /// freie Ufer. Gegner, für die sich keins findet, verschwinden (ohne Beute).
    ///
    /// Spieler ohne Uferkante (gerade an Deck einer Fähre, siehe Ferry) und fliegende Gegner (EnemyBase.Flying) bleiben unberührt.
    /// Hängt an der neuen Weltgrafik, denn nur mit ihr sperrt das Wasser.
    /// </summary>
    public partial class WaterGuard : Node
    {
        private const float Interval = 0.5f;
        private const float MaxSearch = 12000f;  // px – so weit wird nach Land gesucht (große Seen)

        private float _timer;
        private CircleShape2D _body;

        public override void _Ready()
        {
            ProcessPhysicsPriority = 110;   // nach Spielern und Fähren
            _body = new CircleShape2D { Radius = 15f };
        }

        public override void _PhysicsProcess(double delta)
        {
            _timer -= (float)delta;
            if (_timer > 0f) return;
            _timer = Interval;
            var water = WorldArt.WorldArtLayer.Water;
            if (water == null) return;

            foreach (Node n in GetTree().GetNodesInGroup("player"))
                if (n is Player p && IsInstanceValid(p) && Stuck(water, p)) Rescue(water, p, removeIfLost: false);

            foreach (var e in EnemyBase.Active.ToArray())
                if (IsInstanceValid(e) && !e.Flying && Stuck(water, e)) Rescue(water, e, removeIfLost: true);
        }

        private static bool Stuck(WaterMap water, CharacterBody2D body) =>
            (body.CollisionMask & WaterMap.Layer) != 0 && water.IsWater(body.GlobalPosition + new Vector2(0f, VillageArt.SortLift));

        private void Rescue(WaterMap water, CharacterBody2D body, bool removeIfLost)
        {
            Vector2 feet = body.GlobalPosition + new Vector2(0f, VillageArt.SortLift);
            if (NearestDry(water, feet) is Vector2 dry)
            {
                body.GlobalPosition = dry - new Vector2(0f, VillageArt.SortLift);
                body.Velocity = Vector2.Zero;
            }
            else if (removeIfLost) body.QueueFree();
        }

        /// <summary>Nächster Fußpunkt an Land (oder auf einem Steg), an dem der Körper frei steht; null = keiner in Reichweite.</summary>
        public Vector2? NearestDry(WaterMap water, Vector2 feet)
        {
            var space = GetViewport()?.World2D?.DirectSpaceState;
            for (float r = 32f; r <= MaxSearch; r += Mathf.Max(32f, r * 0.08f))   // weiter draußen gröber
            {
                int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Tau * r / 40f), 8, 64);
                for (int i = 0; i < n; i++)
                {
                    Vector2 p = feet + Vector2.FromAngle(Mathf.Tau * i / n) * r;
                    if (water.IsWater(p)) continue;
                    // Ein Stück weiter landeinwärts auch kein Wasser: nicht genau auf die Uferlinie setzen
                    Vector2 inland = p + (p - feet).Normalized() * 24f;
                    if (water.IsWater(inland)) continue;
                    if (space != null && Blocked(space, inland)) continue;
                    return inland;
                }
            }
            return null;
        }

        /// <summary>Steht der Körper (Kreis wie beim Spieler, 32 px über den Füßen) dort in Wand, Baum oder Uferkante?</summary>
        private bool Blocked(PhysicsDirectSpaceState2D space, Vector2 feet)
        {
            var q = new PhysicsShapeQueryParameters2D
            {
                Shape = _body,
                Transform = new Transform2D(0f, feet - new Vector2(0f, VillageArt.CollisionLift)),
                CollisionMask = WorldArt.WorldArtLayer.SolidLayer | WaterMap.Layer,
                CollideWithAreas = false,
            };
            return space.IntersectShape(q, 1).Count > 0;
        }
    }
}
