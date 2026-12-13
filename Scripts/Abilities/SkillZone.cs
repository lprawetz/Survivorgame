using Godot;
using System;
using System.Collections.Generic;
using SurvivorGame.Combat;

namespace SurvivorGame.Abilities
{
    public enum ZoneShape { Circle, Ring, Cone, Line }

    /// <summary>
    /// Allgemeine Wirkungsfläche: Explosion, brennender Boden, Pfütze, Aura, Strudel, Mine …
    ///   - TickInterval &gt; 0: OnTick(Zone, Gegner darin) in diesem Takt; 0 = einmal beim Start
    ///   - OnPlayerTick: dasselbe für Spieler (Heilung, Schilde)
    ///   - Follow: bleibt an einem Node (Aura); Velocity: wandert (Tornado)
    ///   - TriggerOnEnter: wartet, bis ein Gegner hineinläuft (Mine), ruft OnTrigger und endet
    ///   - Duration &lt; 0: bleibt bis Close() (dauerhafte Auren)
    /// Form: Kreis, Ring (Welle), Kegel oder Linie – nur für die Darstellung und EnemiesInside().
    /// </summary>
    public partial class SkillZone : Node2D
    {
        public new Player Owner;
        public ZoneShape Shape        = ZoneShape.Circle;
        public Color     Color        = Colors.White;
        public float     Radius       = 60f;
        public float     Duration     = 0.3f;
        public float     TickInterval = 0f;
        public float     GrowTime     = 0f;    // Radius wächst von 0 auf Radius
        public Vector2   Direction    = Vector2.Right;
        public float     HalfAngle    = 0.45f; // Kegel
        public float     Width        = 30f;   // Linie (volle Breite)
        public Node2D    Follow;
        public Vector2   Velocity;
        public bool      TriggerOnEnter;
        public bool      Subtle;               // dezent zeichnen (Auren)
        public bool      AboveEntities;
        /// <summary>Element der Bending-Effekte (null = Element des Besitzers).</summary>
        public DamageElement? FxElement;

        private DamageElement _el;
        private float _ambientTimer;
        private bool  Instant => Duration >= 0f && Duration <= 0.5f && TickInterval <= 0f && !TriggerOnEnter;

        public Action<SkillZone, List<EnemyBase>> OnTick;
        public Action<SkillZone, List<Player>>    OnPlayerTick;
        public Action<SkillZone>                  OnTrigger;
        public Action<SkillZone>                  OnEnd;
        public Action<SkillZone, float>           OnUpdate;

        public float Age { get; private set; }
        public float CurrentRadius => GrowTime > 0f ? Radius * Mathf.Clamp(Age / GrowTime, 0f, 1f) : Radius;

        private float _tickTimer;
        private bool  _closed;

        public override void _Ready()
        {
            ZIndex = AboveEntities ? 4 : -4;
            if (Follow != null && GodotObject.IsInstanceValid(Follow)) GlobalPosition = Follow.GlobalPosition;
            if (!TriggerOnEnter && TickInterval <= 0f) Tick(); // Sofortwirkung (Explosion)
            _tickTimer = TickInterval;

            // Elementarbending: Einschläge zerstieben nach außen, bleibende Flächen sammeln ihr Element erst ein.
            _el = ElementFx.Resolve(FxElement, Owner);
            if (Instant)
                ElementFx.Dissolve(this, GlobalPosition, _el, Radius * 0.4f, Mathf.Clamp((int)(Radius / 3f), 10, 36), Radius * 2.2f);
            else if (!Subtle && Shape == ZoneShape.Circle)
                ElementFx.Gather(this, GlobalPosition, _el, Radius * 1.2f, Mathf.Clamp((int)(Radius / 6f), 6, 20), 0.25f);
        }

        public void Close()
        {
            if (_closed) return;
            _closed = true;
            if (!Instant && Duration > 0.5f && IsInsideTree() && Shape == ZoneShape.Circle)
                ElementFx.Scatter(this, GlobalPosition, _el, CurrentRadius, Mathf.Clamp((int)(CurrentRadius / 5f), 6, 24));
            OnEnd?.Invoke(this);
            QueueFree();
        }

        public override void _PhysicsProcess(double delta)
        {
            if (_closed) return;
            float dt = (float)delta;
            Age += dt;

            if (Follow != null)
            {
                if (!GodotObject.IsInstanceValid(Follow)) { Close(); return; }
                GlobalPosition = Follow.GlobalPosition;
            }
            GlobalPosition += Velocity * dt;
            OnUpdate?.Invoke(this, dt);

            if (TriggerOnEnter)
            {
                if (EnemiesInside().Count > 0) { OnTrigger?.Invoke(this); Close(); return; }
            }
            else if (TickInterval > 0f)
            {
                _tickTimer -= dt;
                while (_tickTimer <= 0f && !_closed)
                {
                    _tickTimer += TickInterval;
                    Tick();
                }
            }

            if (Duration >= 0f && Age >= Duration) { Close(); return; }
            UpdateAmbient(dt);
            QueueRedraw();
        }

        /// <summary>Bleibende Flächen halten ihr Element sichtbar in Bewegung (Glut, Tropfen, Schlieren, Irrlichter).</summary>
        private void UpdateAmbient(float dt)
        {
            if (Instant || _el == DamageElement.None) return;
            _ambientTimer -= dt;
            if (_ambientTimer > 0f) return;
            _ambientTimer = Subtle ? 0.2f : 0.05f;

            float r = CurrentRadius;
            if (r < 4f) return;
            int n = 1 + (int)(r / 60f);
            for (int i = 0; i < n; i++)
            {
                Vector2 at = Shape switch
                {
                    ZoneShape.Ring => Vector2.FromAngle(GD.Randf() * Mathf.Tau) * r,                   // auf der Wellenfront
                    ZoneShape.Cone => Vector2.FromAngle(Direction.Angle() + (GD.Randf() * 2f - 1f) * HalfAngle) * r * GD.Randf(),
                    ZoneShape.Line => Direction.Normalized() * r * GD.Randf() + Direction.Orthogonal().Normalized() * Width * (GD.Randf() - 0.5f),
                    _              => Vector2.FromAngle(GD.Randf() * Mathf.Tau) * r * Mathf.Sqrt(GD.Randf()),
                };
                ElementFx.Scatter(this, GlobalPosition + at, _el, 0f, 1);
            }
        }

        private void Tick()
        {
            if (OnTick != null) OnTick(this, EnemiesInside());
            if (OnPlayerTick != null) OnPlayerTick(this, PlayersInside());
        }

        public List<EnemyBase> EnemiesInside()
        {
            float r = CurrentRadius;
            return Shape switch
            {
                ZoneShape.Cone => Targeting.EnemiesInCone(GlobalPosition, Direction, r, HalfAngle),
                ZoneShape.Line => Targeting.EnemiesInLine(GlobalPosition, GlobalPosition + Direction.Normalized() * r, Width / 2f),
                _              => Targeting.EnemiesInRadius(GlobalPosition, r),
            };
        }

        public List<Player> PlayersInside()
        {
            var list = new List<Player>();
            float r2 = CurrentRadius * CurrentRadius;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && !p.IsDead && p.GlobalPosition.DistanceSquaredTo(GlobalPosition) <= r2)
                    list.Add(p);
            return list;
        }

        public override void _Draw()
        {
            float r     = CurrentRadius;
            float fade  = Duration > 0f ? Mathf.Clamp((Duration - Age) / Mathf.Min(0.3f, Duration), 0f, 1f) : 1f;
            float pulse = 0.85f + 0.15f * Mathf.Sin(Age * 6f);
            float fillA = (Subtle ? 0.08f : 0.22f) * fade;
            float lineA = (Subtle ? 0.35f : 0.8f) * fade * pulse;

            switch (Shape)
            {
                case ZoneShape.Circle:
                    DrawCircle(Vector2.Zero, r, new Color(Color, fillA));
                    DrawArc(Vector2.Zero, r, 0f, Mathf.Tau, 48, new Color(Color, lineA), 2f);
                    break;
                case ZoneShape.Ring:
                    DrawArc(Vector2.Zero, r, 0f, Mathf.Tau, 64, new Color(Color, 0.85f * fade), 10f);
                    DrawArc(Vector2.Zero, Mathf.Max(1f, r - 8f), 0f, Mathf.Tau, 64, new Color(Color.Lerp(Colors.White, 0.5f), 0.5f * fade), 3f);
                    break;
                case ZoneShape.Cone:
                {
                    var pts = new List<Vector2> { Vector2.Zero };
                    float a0 = Direction.Angle() - HalfAngle;
                    for (int i = 0; i <= 12; i++)
                        pts.Add(Vector2.FromAngle(a0 + 2f * HalfAngle * i / 12f) * r);
                    DrawColoredPolygon(pts.ToArray(), new Color(Color, 0.35f * fade));
                    break;
                }
                case ZoneShape.Line:
                {
                    Vector2 d = Direction.Normalized();
                    Vector2 n = d.Orthogonal() * Width / 2f;
                    DrawColoredPolygon(new[] { n, d * r + n, d * r - n, -n }, new Color(Color, 0.45f * fade));
                    DrawLine(Vector2.Zero, d * r, new Color(Color.Lerp(Colors.White, 0.5f), 0.8f * fade), 2f);
                    break;
                }
            }
        }
    }
}
