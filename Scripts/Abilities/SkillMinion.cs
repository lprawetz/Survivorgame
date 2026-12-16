using Godot;
using System;
using SurvivorGame.Combat;

namespace SurvivorGame.Abilities
{
    public enum MinionLook { Skeleton, Spirit }

    /// <summary>
    /// Beschworener Helfer (z. B. Morvaines Skelett-Diener): jagt den nächsten Gegner und
    /// schlägt im Nahkampf zu. Ohne Gegner folgt er dem Besitzer. Verschwindet nach Lifetime.
    /// </summary>
    public partial class SkillMinion : Node2D
    {
        public new Player Owner;
        public float      Speed       = 170f;
        public float      Lifetime    = 10f;
        public float      HitRange    = 26f;
        public float      HitCooldown = 0.8f;
        public float      SearchRange = 450f;
        public float      Size        = 1f;
        public Color      Color       = new(0.9f, 0.88f, 0.8f);
        public MinionLook Look        = MinionLook.Skeleton;
        /// <summary>&gt; 0: Gegner in diesem Umkreis greifen den Diener an statt die Spieler (Köder, siehe SkillDecoy).</summary>
        public float      LureRadius  = 0f;

        /// <summary>Diener, die gerade Gegner auf sich ziehen.</summary>
        public static readonly System.Collections.Generic.List<SkillMinion> Lures = new();

        /// <summary>Wird bei jedem Schlag aufgerufen (Schaden verrechnet die Fähigkeit).</summary>
        public Action<SkillMinion, EnemyBase> OnStrike;

        private float     _age;
        private float     _cooldown;
        private EnemyBase _target;
        private float     _swing;

        public override void _Ready()
        {
            ZIndex = 2;
            if (LureRadius > 0f) Lures.Add(this);
        }

        public override void _ExitTree() => Lures.Remove(this);

        public override void _PhysicsProcess(double delta)
        {
            float dt = (float)delta;
            _age      += dt;
            _cooldown -= dt;
            _swing     = Mathf.Max(0f, _swing - dt * 4f);
            if (_age >= Lifetime) { QueueFree(); return; }

            if (!Targeting.Valid(_target) || _target.GlobalPosition.DistanceTo(GlobalPosition) > SearchRange * 1.5f)
                _target = Targeting.Nearest(GlobalPosition, SearchRange);

            if (_target != null)
            {
                Vector2 to = _target.GlobalPosition - GlobalPosition;
                if (to.Length() <= HitRange * Size)
                {
                    if (_cooldown <= 0f)
                    {
                        _cooldown = HitCooldown;
                        _swing    = 1f;
                        OnStrike?.Invoke(this, _target);
                    }
                }
                else GlobalPosition += to.Normalized() * Speed * dt;
            }
            else if (Owner != null && GodotObject.IsInstanceValid(Owner))
            {
                Vector2 to = Owner.GlobalPosition - GlobalPosition;
                if (to.Length() > 80f) GlobalPosition += to.Normalized() * Speed * dt;
            }
            QueueRedraw();
        }

        public override void _Draw()
        {
            float fade = Mathf.Clamp((Lifetime - _age) / 1.2f, 0f, 1f);
            DrawSetTransform(Vector2.Zero, 0f, new Vector2(Size, Size));
            if (Look == MinionLook.Skeleton)
            {
                Color bone = new(Color, fade);
                DrawCircle(new Vector2(0, 14), 9f, new Color(0, 0, 0, 0.25f * fade));
                DrawLine(new Vector2(0, -4), new Vector2(0, 10), bone, 3f);            // Wirbelsäule
                DrawLine(new Vector2(-6, 0), new Vector2(6, 0), bone, 2f);              // Rippen
                DrawLine(new Vector2(-5, 4), new Vector2(5, 4), bone, 2f);
                DrawLine(new Vector2(0, 10), new Vector2(-4, 16), bone, 2f);            // Beine
                DrawLine(new Vector2(0, 10), new Vector2(4, 16), bone, 2f);
                DrawCircle(new Vector2(0, -9), 5f, bone);                               // Schädel
                DrawCircle(new Vector2(-2, -9), 1.2f, new Color(0.5f, 0.2f, 0.8f, fade));
                DrawCircle(new Vector2(2, -9), 1.2f, new Color(0.5f, 0.2f, 0.8f, fade));
                float a = -0.6f + _swing * 1.4f;                                        // Schwert
                DrawLine(new Vector2(6, 0), new Vector2(6, 0) + Vector2.FromAngle(a) * 12f, new Color(0.75f, 0.7f, 0.9f, fade), 2f);
            }
            else
            {
                DrawCircle(Vector2.Zero, 11f, new Color(Color, 0.5f * fade));
                DrawCircle(Vector2.Zero, 5f, new Color(1f, 1f, 1f, 0.9f * fade));
            }
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
    }
}
