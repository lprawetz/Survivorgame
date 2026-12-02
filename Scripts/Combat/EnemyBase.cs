using Godot;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// Basisklasse für alle Gegner. Verfolgt den nächsten LEBENDEN Spieler (Gruppe "player").
    /// Empfängt Schaden über die HurtBox (Projektile) oder direkt über TakeDamage (Fähigkeiten).
    ///
    /// Biom-Varianten (Frost, Feuer, Wüste, Sumpf) und der Endboss sind eigene Szenen, die
    /// Enemy.tscn erben und nur die exportierten Werte und den Tint überschreiben.
    /// </summary>
    public partial class EnemyBase : CharacterBody2D
    {
        [Export] public float MaxHp            { get; set; } = 30f;
        [Export] public float MovementSpeed    { get; set; } = 50f;
        [Export] public float ContactDamage    { get; set; } = 5f;
        [Export] public float ContactRange     { get; set; } = 30f;
        [Export] public int   ExperienceReward { get; set; } = 10;
        [Export] public int   GoldReward       { get; set; } = 2;
        [Export] public Color Tint             { get; set; } = Colors.White;
        [Export] public bool  IsBoss           { get; set; } = false;

        /// <summary>Gegner weiter als diese Distanz von allen Spielern werden entfernt.</summary>
        [Export] public float DespawnDistance  { get; set; } = 2600f;

        [Signal] public delegate void EnemyDiedEventHandler(Vector2 position, int experience, int gold, bool isBoss);

        protected float  CurrentHp;
        protected Player Target;

        private HurtBox  _hurtBox;
        private Sprite2D _sprite;
        private float    _contactCooldown;
        private bool     _dead;

        // Statuseffekte
        private float   _slowFactor = 1f;
        private float   _slowTime;
        private float   _burnDps;
        private float   _burnTime;
        private Vector2 _knockback;

        public float HpRatio => MaxHp > 0 ? CurrentHp / MaxHp : 0f;

        public override void _Ready()
        {
            CurrentHp = MaxHp;
            AddToGroup("enemy");
            if (IsBoss) AddToGroup("boss");

            _sprite = GetNodeOrNull<Sprite2D>("Sprite2D");
            if (_sprite != null) _sprite.Modulate = Tint;

            _hurtBox = GetNodeOrNull<HurtBox>("HurtBox");
            if (_hurtBox != null)
                _hurtBox.Hurt += damage => TakeDamage(damage);
        }

        public override void _PhysicsProcess(double delta)
        {
            float dt = (float)delta;
            UpdateStatusEffects(dt);
            if (_dead) return;

            Target = FindNearestLivingPlayer(out float distSq);
            if (Target == null)
            {
                Velocity = _knockback;
            }
            else
            {
                if (!IsBoss && distSq > DespawnDistance * DespawnDistance)
                {
                    QueueFree(); // zu weit weg – Spawner erzeugt neue Gegner in Spielernähe
                    return;
                }
                Vector2 direction = (Target.GlobalPosition - GlobalPosition).Normalized();
                Velocity = direction * MovementSpeed * _slowFactor + _knockback;
                if (_sprite != null && Mathf.Abs(direction.X) > 0.1f) _sprite.FlipH = direction.X < 0;
            }
            MoveAndSlide();

            _knockback = _knockback.MoveToward(Vector2.Zero, 1400f * dt);

            if (Target != null)
                ApplyContactDamage(dt);
        }

        // Zielt auf den nächsten lebenden Spieler (Coop-fähig, Geister werden ignoriert)
        private Player FindNearestLivingPlayer(out float minDist)
        {
            Player nearest = null;
            minDist = float.MaxValue;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
            {
                if (node is not Player p || !IsInstanceValid(p) || p.IsDead) continue;
                float dist = GlobalPosition.DistanceSquaredTo(p.GlobalPosition);
                if (dist < minDist) { minDist = dist; nearest = p; }
            }
            return nearest;
        }

        private void ApplyContactDamage(float delta)
        {
            _contactCooldown -= delta;
            if (_contactCooldown > 0f) return;

            float range = ContactRange * Scale.X;
            if (GlobalPosition.DistanceTo(Target.GlobalPosition) <= range)
            {
                Target.TakeDamage(ContactDamage);
                _contactCooldown = 1.0f; // 1 Treffer pro Sekunde
            }
        }

        // ─── Schaden & Statuseffekte ──────────────────────────────────────

        public void TakeDamage(float damage)
        {
            if (_dead || damage <= 0f) return;
            CurrentHp -= damage;
            Flash();
            if (CurrentHp <= 0f)
                Die();
        }

        /// <summary>Verlangsamt den Gegner (factor 0.5 = halbe Geschwindigkeit).</summary>
        public void ApplySlow(float factor, float duration)
        {
            _slowFactor = Mathf.Min(_slowFactor, Mathf.Clamp(factor, 0.05f, 1f));
            _slowTime   = Mathf.Max(_slowTime, duration);
        }

        /// <summary>Brand: Schaden pro Sekunde über eine Dauer.</summary>
        public void ApplyBurn(float damagePerSecond, float duration)
        {
            _burnDps  = Mathf.Max(_burnDps, damagePerSecond);
            _burnTime = Mathf.Max(_burnTime, duration);
        }

        /// <summary>Rückstoß als abklingende Geschwindigkeit (respektiert Kollisionen).</summary>
        public void ApplyKnockback(Vector2 velocity)
        {
            if (IsBoss) velocity *= 0.2f;
            _knockback += velocity;
        }

        private void UpdateStatusEffects(float dt)
        {
            if (_slowTime > 0f)
            {
                _slowTime -= dt;
                if (_slowTime <= 0f) _slowFactor = 1f;
            }
            if (_burnTime > 0f)
            {
                _burnTime -= dt;
                TakeDamage(_burnDps * dt);
            }
        }

        private void Flash()
        {
            if (_sprite == null) return;
            _sprite.Modulate = new Color(3f, 3f, 3f);
            GetTree().CreateTimer(0.06f).Timeout += () =>
            {
                if (IsInstanceValid(_sprite)) _sprite.Modulate = Tint;
            };
        }

        protected virtual void Die()
        {
            if (_dead) return;
            _dead = true;
            EmitSignal(SignalName.EnemyDied, GlobalPosition, ExperienceReward, GoldReward, IsBoss);
            QueueFree();
        }

        /// <summary>
        /// Skaliert Werte mit Schwierigkeitsgrad und Spieleranzahl (aufgerufen vom Spawner
        /// vor dem Hinzufügen zur Szene). Coop: +40 % HP pro zusätzlichem Spieler.
        /// </summary>
        public void ApplyScaling(int difficultyLevel, int playerCount)
        {
            int   lvl       = Mathf.Max(0, difficultyLevel - 1);
            float coopHp    = 1f + 0.4f * Mathf.Max(0, playerCount - 1);
            float hpScale   = IsBoss ? 1f : 1f + lvl * 0.15f;

            MaxHp         *= hpScale * coopHp;
            CurrentHp      = MaxHp;
            if (IsBoss) return;

            MovementSpeed *= 1f + lvl * 0.05f;
            ContactDamage *= 1f + lvl * 0.08f;
            ExperienceReward = (int)(ExperienceReward * (1f + lvl * 0.1f));
            GoldReward       = (int)Mathf.Ceil(GoldReward * (1f + lvl * 0.05f));
        }
    }
}
