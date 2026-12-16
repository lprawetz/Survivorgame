using Godot;

namespace SurvivorGame.Combat.Enemies
{
    /// <summary>
    /// Sprengkäfer: kleiner, schneller Käfer mit glühendem Hinterleib – Partner des Blutpfahls.
    ///   • Steht ein Blutpfahl (TotemEnemy) in der Nähe, bewacht er ihn: Er kreist dicht am Pfahl
    ///     und wartet, bis ein Held den Pfahlkreis betritt. Ohne Pfahl jagt er direkt.
    ///   • Neben einem Helden zündet er (kurze Lunte: blinkt und bläht sich auf) und explodiert.
    ///   • Innerhalb eines Pfahlkreises ist die Explosion deutlich größer und stärker – wer den
    ///     Pfahl zuerst umwirft, entschärft das Minenfeld.
    /// Kein Kontaktschaden; wer ihn vor dem Zünden erlegt, ist sicher. Eine Selbstsprengung gibt
    /// keine Belohnung.
    /// </summary>
    public partial class BlastBeetleEnemy : EnemyBase
    {
        [Export] public float FuseRange       { get; set; } = 46f;
        [Export] public float FuseTime        { get; set; } = 0.6f;
        [Export] public float BlastRadius     { get; set; } = 70f;
        [Export] public float BlastDamageMul  { get; set; } = 3f;     // × Kontaktschaden
        [Export] public float TotemRadiusMul  { get; set; } = 1.6f;
        [Export] public float TotemDamageMul  { get; set; } = 1.6f;
        [Export] public float GuardRange      { get; set; } = 650f;   // so weit sucht er einen Pfahl
        [Export] public float GuardDistance   { get; set; } = 70f;    // Abstand, in dem er am Pfahl kreist

        private float _fuse = -1f;
        private float _orbit;
        private TotemEnemy _totem;
        private TotemCarrierEnemy _carrier;
        private float _scanTimer;

        // Glut wie der Hinterleib (Feuer_4)
        private static readonly Color GlowColor = new("FE9730");

        public override void _Ready()
        {
            base._Ready();
            _orbit = GD.Randf() * Mathf.Tau;
        }

        protected override Vector2 Steer(Vector2 toGoal)
        {
            if (_fuse >= 0f) return Vector2.Zero; // Lunte brennt: stehen bleiben
            if (_totem == null && _carrier != null && IsInstanceValid(_carrier) && _carrier.IsCarrying)
            {
                // Der Pfahl ist noch unterwegs: dicht beim Träger bleiben
                Vector2 to = _carrier.GlobalPosition + Vector2.FromAngle(_orbit) * 50f - GlobalPosition;
                return to.LengthSquared() < 100f ? Vector2.Zero : to.Normalized() * EffectiveSpeed * 0.8f;
            }
            if (_totem != null && IsInstanceValid(_totem) && !_totem.IsDead && !PlayerInTotemCircle(_totem))
            {
                // Pfahl bewachen: langsam um ihn kreisen
                _orbit += 0.6f * (float)GetPhysicsProcessDeltaTime();
                Vector2 spot = _totem.GlobalPosition + new Vector2(0, 30) + Vector2.FromAngle(_orbit) * GuardDistance;
                Vector2 to = spot - GlobalPosition;
                return to.LengthSquared() < 64f ? Vector2.Zero : to.Normalized() * EffectiveSpeed * 0.5f;
            }
            return base.Steer(toGoal);
        }

        protected override void Behave(float dt)
        {
            _scanTimer -= dt;
            if (_scanTimer <= 0f)
            {
                _scanTimer = 0.5f;
                _totem = NearestTotem(GlobalPosition, GuardRange);
                if (_totem == null && (_carrier == null || !IsInstanceValid(_carrier) || !_carrier.IsCarrying))
                    _carrier = NearestCarrier(GlobalPosition, GuardRange);
            }

            if (_fuse >= 0f)
            {
                _fuse += dt;
                float k = Mathf.Clamp(_fuse / FuseTime, 0f, 1f);
                if (Sprite != null)
                {
                    Sprite.Scale = Vector2.One * (1f + 0.35f * k);
                    Sprite.SelfModulate = Mathf.PosMod(_fuse, 0.12f) < 0.06f ? new Color(2f, 1.4f, 0.8f) : Colors.White;
                }
                QueueRedraw();
                if (_fuse >= FuseTime) Explode();
                return;
            }

            if (Target != null && GlobalPosition.DistanceTo(Target.GlobalPosition) <= FuseRange * Scale.X)
                _fuse = 0f;
        }

        private bool PlayerInTotemCircle(TotemEnemy t)
        {
            foreach (Node n in GetTree().GetNodesInGroup("player"))
                if (n is Player p && !p.IsDead && p.GlobalPosition.DistanceTo(t.GlobalPosition) <= t.AuraRadius + 40f) return true;
            return false;
        }

        private static TotemEnemy NearestTotem(Vector2 from, float range)
        {
            TotemEnemy best = null; float bd = range * range;
            foreach (var e in Active)
                if (e is TotemEnemy t && !t.IsDead && IsInstanceValid(t))
                {
                    float d = t.GlobalPosition.DistanceSquaredTo(from);
                    if (d < bd) { bd = d; best = t; }
                }
            return best;
        }

        private static TotemCarrierEnemy NearestCarrier(Vector2 from, float range)
        {
            TotemCarrierEnemy best = null; float bd = range * range;
            foreach (var e in Active)
                if (e is TotemCarrierEnemy c && c.IsCarrying && IsInstanceValid(c))
                {
                    float d = c.GlobalPosition.DistanceSquaredTo(from);
                    if (d < bd) { bd = d; best = c; }
                }
            return best;
        }

        private void Explode()
        {
            if (IsDead) return;
            Vector2 pos = GlobalPosition;
            bool empowered = false;
            foreach (var e in Active)
                if (e is TotemEnemy t && !t.IsDead && t.GlobalPosition.DistanceTo(pos) <= t.AuraRadius) { empowered = true; break; }

            float radius = BlastRadius * (empowered ? TotemRadiusMul : 1f);
            float damage = ContactDamage * BlastDamageMul * DamageMultiplier * (empowered ? TotemDamageMul : 1f);
            foreach (Node n in GetTree().GetNodesInGroup("player"))
                if (n is Player p && !p.IsDead && p.GlobalPosition.DistanceTo(pos) <= radius)
                    p.TakeDamage(damage, this);

            GameWorld.AddToWorld(this, new BlastEffect { GlobalPosition = pos, Radius = radius, Empowered = empowered });
            ExperienceReward = 0; GoldReward = 0; // Selbstsprengung: keine Belohnung
            Die();
        }

        public override void _Draw()
        {
            base._Draw();
            if (_fuse < 0f) return;
            // Warnring am Boden: so weit reicht die Explosion
            float k = Mathf.Clamp(_fuse / FuseTime, 0f, 1f);
            DrawSetTransform(new Vector2(0, 8), 0f, new Vector2(1f, 0.55f) / Scale);
            DrawArc(Vector2.Zero, BlastRadius, 0f, Mathf.Tau, 40, new Color(GlowColor, 0.3f + 0.5f * k), 2f);
            DrawCircle(Vector2.Zero, BlastRadius * k, new Color(GlowColor, 0.12f));
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
    }

    /// <summary>Kurzer Explosionsblitz (Feuerball + Ring); am Blutpfahl rot und größer.</summary>
    public partial class BlastEffect : Node2D
    {
        public float Radius = 70f;
        public bool  Empowered;
        private float _t;
        private const float Duration = 0.4f;

        public override void _Ready() => ZIndex = 4;

        public override void _Process(double delta)
        {
            _t += (float)delta;
            if (_t >= Duration) { QueueFree(); return; }
            QueueRedraw();
        }

        public override void _Draw()
        {
            float k = _t / Duration;
            Color core = Empowered ? new Color("F90C17") : new Color("FE9730");
            DrawSetTransform(new Vector2(0, 8), 0f, new Vector2(1f, 0.6f));
            DrawCircle(Vector2.Zero, Radius * (0.4f + 0.6f * k), new Color(core, 0.45f * (1f - k)));
            DrawArc(Vector2.Zero, Radius * (0.6f + 0.5f * k), 0f, Mathf.Tau, 40, new Color(new Color("FFEC95"), 0.9f * (1f - k)), 3f);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            DrawCircle(new Vector2(0, -4), Radius * 0.35f * (1f - k), new Color(new Color("FFEC95"), 0.8f * (1f - k)));
        }
    }
}
