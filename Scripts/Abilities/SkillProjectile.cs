using Godot;
using System;
using System.Collections.Generic;
using SurvivorGame.Combat;

namespace SurvivorGame.Abilities
{
    public enum ProjectileShape { Orb, Blade, Arrow, Rock, Feather, Paper, Bone, Flame }

    /// <summary>
    /// Allgemeines Fähigkeits-Projektil (ohne Physik: Treffer per Abstand zu EnemyBase.Active).
    ///   - fliegt gerade, folgt einem Ziel (Homing) oder bewegt sich über einen eigenen Mover
    ///   - Durchschlag: Pierce = weitere Gegner nach dem ersten (-1 = unbegrenzt)
    ///   - RehitInterval &gt; 0: darf denselben Gegner nach dieser Zeit erneut treffen
    ///     (für dauerhafte Objekte wie kreisende Flammen)
    ///   - Boomerang: kehrt nach Range zum Besitzer zurück (Treffer zählen pro Flugrichtung neu)
    /// </summary>
    public partial class SkillProjectile : Node2D
    {
        public new Player Owner;
        public Color           Color         = Colors.White;
        public ProjectileShape Shape         = ProjectileShape.Orb;
        public float           Radius        = 8f;
        public float           Speed         = 400f;
        public Vector2         Direction     = Vector2.Right;
        public float           Range         = 600f;
        public float           Lifetime      = 0f;   // 0 = nur Reichweite begrenzt
        public int             Pierce        = 0;
        public float           RehitInterval = -1f;
        public bool            Boomerang;
        public EnemyBase       HomingTarget;
        public float           HomingTurn    = 0f;   // rad/s
        public bool            SpinVisual;
        /// <summary>Element der Bending-Effekte (null = Element des Besitzers).</summary>
        public DamageElement?  FxElement;

        // Elementarbending: Das Element sammelt sich (Gather), die Form wächst in FormTime heran,
        // zieht im Flug eine Spur und löst sich am Ende wieder auf (siehe ElementFx).
        private const float FormTime = 0.14f;
        private DamageElement _el;
        private float   _trailTimer;
        private Vector2 _lastPos;

        /// <summary>Eigene Bewegung: (Projektil, dt) → false = entfernen.</summary>
        public Func<SkillProjectile, float, bool> Mover;
        public Action<SkillProjectile, EnemyBase> OnHit;
        public Action<SkillProjectile>            OnExpire;
        public Action<SkillProjectile>            OnReturn; // Boomerang wieder beim Besitzer

        public float Traveled { get; private set; }
        public float Age      { get; private set; }
        public bool  Returning { get; private set; }

        private readonly Dictionary<ulong, float> _hits = new();
        private bool _done;

        public override void _Ready()
        {
            ZIndex = 3;
            if (Direction == Vector2.Zero) Direction = Vector2.Right;
            Direction = Direction.Normalized();

            _el      = ElementFx.Resolve(FxElement, Owner);
            _lastPos = GlobalPosition;
            ElementFx.Gather(this, GlobalPosition, _el, Mathf.Max(18f, Radius * 2.5f), Mathf.Clamp((int)(Radius * 1.5f), 8, 18));
            SelfModulate = new Color(1f, 1f, 1f, 0f);
        }

        public void Finish()
        {
            if (_done) return;
            _done = true;
            if (IsInsideTree())
                ElementFx.Dissolve(this, GlobalPosition, _el, Radius, Mathf.Clamp((int)(Radius * 1.2f), 8, 20), 60f + Radius * 3f);
            OnExpire?.Invoke(this);
            QueueFree();
        }

        public override void _PhysicsProcess(double delta)
        {
            if (_done) return;
            float dt = (float)delta;
            Age += dt;
            if (Lifetime > 0f && Age >= Lifetime) { Finish(); return; }

            if (Mover != null)
            {
                if (!Mover(this, dt)) { Finish(); return; }
            }
            else
            {
                Move(dt);
                if (_done) return;
            }
            if (!Returning && Terrain.Elevation.Blocks(GlobalPosition)) { Finish(); return; }   // Felswände halten Geschosse auf

            CheckHits();
            UpdateBending(dt);
            QueueRedraw();
        }

        private void UpdateBending(float dt)
        {
            if (_done) return;
            float form = Mathf.Clamp(Age / FormTime, 0f, 1f);
            SelfModulate = new Color(1f, 1f, 1f, form);

            Vector2 moved = GlobalPosition - _lastPos;
            _lastPos = GlobalPosition;
            _trailTimer -= dt;
            if (_trailTimer > 0f || moved.LengthSquared() < 0.01f) return;
            _trailTimer = 0.03f;
            ElementFx.Trail(this, GlobalPosition, moved, _el, Radius);
        }

        private void Move(float dt)
        {
            if (HomingTurn > 0f && Targeting.Valid(HomingTarget) && !Returning)
            {
                Vector2 want = (HomingTarget.GlobalPosition - GlobalPosition).Normalized();
                float angle  = Direction.AngleTo(want);
                float max    = HomingTurn * dt;
                Direction    = Direction.Rotated(Mathf.Clamp(angle, -max, max));
            }

            if (Returning && Owner != null && GodotObject.IsInstanceValid(Owner))
            {
                Vector2 to = Owner.GlobalPosition - GlobalPosition;
                if (to.Length() < 24f) { OnReturn?.Invoke(this); Finish(); return; }
                Direction = to.Normalized();
            }

            Vector2 motion = Direction * Speed * dt;
            GlobalPosition += motion;
            Traveled += motion.Length();

            if (Traveled >= Range)
            {
                if (Boomerang && !Returning) { Returning = true; _hits.Clear(); }
                else if (!Returning) Finish();
            }
            if (Returning && Traveled >= Range * 3f) Finish(); // Sicherheitsnetz
        }

        private void CheckHits()
        {
            var list = EnemyBase.Active;
            for (int i = 0; i < list.Count && !_done; i++)
            {
                var e = list[i];
                if (!Targeting.Valid(e)) continue;
                float reach = Radius + 14f * e.Scale.X;
                if (e.GlobalPosition.DistanceSquaredTo(GlobalPosition) > reach * reach) continue;

                ulong id = e.GetInstanceId();
                if (_hits.TryGetValue(id, out float last) && (RehitInterval <= 0f || Age - last < RehitInterval))
                    continue;
                _hits[id] = Age;

                OnHit?.Invoke(this, e);

                if (Pierce >= 0 && RehitInterval <= 0f)
                {
                    if (Pierce == 0) { Finish(); return; }
                    Pierce--;
                }
            }
        }

        /// <summary>Vergisst bisherige Treffer (z. B. nach einem Abprall auf ein neues Ziel).</summary>
        public void ClearHits(EnemyBase keep = null)
        {
            _hits.Clear();
            if (keep != null) _hits[keep.GetInstanceId()] = Age;
        }

        private static readonly Color Silhouette = new(0.106f, 0.02f, 0.11f, 0.8f); // Neutral_1, Umriss

        public override void _Draw()
        {
            float rot = SpinVisual ? Age * 12f : Direction.Angle();
            float t = Mathf.Clamp(Age / FormTime, 0f, 1f);
            float grow = 0.35f + 0.65f * (1f - (1f - t) * (1f - t)); // Form wächst aus dem gesammelten Element heran
            float r = Radius;
            // Lesbarkeit: erst eine dunkle, etwas größere Silhouette (Umriss), dann die Form selbst
            float outline = 1f + 2.2f / Mathf.Max(3f, r);
            DrawSetTransform(Vector2.Zero, rot, Vector2.One * grow * outline);
            DrawShape(r, Silhouette, Silhouette, true);
            DrawSetTransform(Vector2.Zero, rot, Vector2.One * grow);
            DrawShape(r, Color, Color.Lerp(Colors.White, 0.55f), false);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }

        /// <summary>Die Form des Geschosses; als Silhouette ohne Leuchthof und einfarbig.</summary>
        private void DrawShape(float r, Color col, Color light, bool silhouette)
        {
            Color bone = silhouette ? col : new Color(0.92f, 0.9f, 0.82f);
            switch (Shape)
            {
                case ProjectileShape.Orb:
                    if (!silhouette) DrawCircle(Vector2.Zero, r * 1.4f, new Color(col, 0.25f));
                    DrawCircle(Vector2.Zero, r, col);
                    DrawCircle(Vector2.Zero, r * 0.45f, light);
                    break;
                case ProjectileShape.Flame:
                    if (!silhouette) DrawCircle(Vector2.Zero, r * 1.5f, new Color(col, 0.25f));
                    DrawColoredPolygon(new[] { new Vector2(r * 1.4f, 0), new Vector2(-r, r * 0.9f), new Vector2(-r * 0.4f, 0), new Vector2(-r, -r * 0.9f) }, col);
                    DrawCircle(new Vector2(r * 0.3f, 0), r * 0.45f, light);
                    break;
                case ProjectileShape.Blade:
                    DrawArc(Vector2.Zero, r, -1.2f, 1.2f, 12, col, r * 0.45f);
                    DrawArc(Vector2.Zero, r * 0.8f, -0.9f, 0.9f, 10, light, 2f);
                    break;
                case ProjectileShape.Arrow:
                    DrawLine(new Vector2(-r * 1.8f, 0), new Vector2(r, 0), col, 2.5f);
                    DrawColoredPolygon(new[] { new Vector2(r * 1.6f, 0), new Vector2(r * 0.6f, r * 0.6f), new Vector2(r * 0.6f, -r * 0.6f) }, light);
                    break;
                case ProjectileShape.Rock:
                    DrawCircle(Vector2.Zero, r, silhouette ? col : col.Darkened(0.2f));
                    DrawCircle(new Vector2(-r * 0.25f, -r * 0.25f), r * 0.7f, col);
                    DrawArc(Vector2.Zero, r, 0f, Mathf.Tau, 16, silhouette ? col : col.Darkened(0.5f), 2f);
                    break;
                case ProjectileShape.Feather:
                    DrawColoredPolygon(new[] { new Vector2(r * 1.6f, 0), new Vector2(0, r * 0.55f), new Vector2(-r * 1.4f, 0), new Vector2(0, -r * 0.55f) }, col);
                    DrawLine(new Vector2(-r * 1.4f, 0), new Vector2(r * 1.6f, 0), light, 1.5f);
                    break;
                case ProjectileShape.Paper:
                    var paper = new[] { new Vector2(r, 0), new Vector2(0, r * 0.7f), new Vector2(-r, r * 0.3f), new Vector2(-r * 0.6f, 0), new Vector2(-r, -r * 0.3f), new Vector2(0, -r * 0.7f) };
                    if (silhouette) { DrawColoredPolygon(paper, col); break; }
                    DrawColoredPolygon(paper, new Color(0.08f, 0.1f, 0.12f, 0.85f));
                    DrawPolyline(new[] { paper[0], paper[1], paper[2], paper[3], paper[4], paper[5], paper[0] }, col, 1.5f);
                    break;
                case ProjectileShape.Bone:
                    DrawLine(new Vector2(-r * 1.6f, 0), new Vector2(r * 1.6f, 0), bone, r * 0.5f);
                    DrawCircle(new Vector2(r * 1.6f, 0), r * 0.4f, bone);
                    DrawCircle(new Vector2(-r * 1.6f, 0), r * 0.4f, bone);
                    DrawCircle(Vector2.Zero, r * 0.35f, silhouette ? col : new Color(col, 0.8f));
                    break;
            }
        }
    }
}
