using Godot;
using SurvivorGame.Combat;

namespace SurvivorGame.Abilities
{
    /// <summary>
    /// Rusks Spezial-Taste: Die aufgebaute Steinhaut zerspringt in ein Sperrfeuer. Jeder Punkt Steinhaut wird
    /// zu einem Splitter, der schnell auf den nächstgelegenen Gegner zuschießt. Stirbt dieser unterwegs, sucht
    /// der Splitter sich den nächsten. Ohne Gegner in Reichweite bleibt die Steinhaut erhalten.
    /// </summary>
    public partial class StoneBarrage : Node2D
    {
        public const float Range = 620f;

        private const float ShotInterval = 0.018f;  // 40 Splitter in gut 0,7 s
        private const float SplinterSpeed = 900f;
        private const string Source = "Steinsplitter";

        public Player Caster { get; set; }

        private int   _left;
        private float _timer, _damage;
        private readonly RandomNumberGenerator _rng = new();

        private StoneSkinTrait Trait => Caster?.Abilities?.Trait as StoneSkinTrait;

        // Tastendrücke gelten genau ein Bild lang – darum im Bild-Takt abfragen
        public override void _Process(double delta)
        {
            if (Caster == null || !IsInstanceValid(Caster)) return;
            if (Caster.IsDead) { _left = 0; return; }
            if (PlayerInputManager.Instance?.IsSpecialJustPressed(Caster.PlayerIndex) == true) TryFire();

            if (_left <= 0) return;
            _timer -= (float)delta;
            while (_timer <= 0f && _left > 0)
            {
                _timer += ShotInterval;
                Shoot();
            }
        }

        /// <summary>Löst die Steinhaut auf. false, wenn nichts aufgebaut ist oder kein Gegner in Reichweite steht.</summary>
        public bool TryFire()
        {
            var trait = Trait;
            if (trait == null || Caster.IsDead || _left > 0 || trait.Points <= 0) return false;
            if (Targeting.Nearest(Caster.GlobalPosition, Range) == null) return false;
            _damage = trait.SplinterHitDamage;
            _left   = trait.Shatter();
            _timer  = 0f;
            Vector2 at = Caster.GlobalPosition;
            GameWorld.AddToWorld(Caster, AbilityEffect.Ring(at, 46f, new Color("BA8150"), 0.3f));
            ElementFx.Dissolve(Caster, at, DamageElement.Earth, 22f, 16, 120f);
            Core.Sfx.PlayAt(Caster, "dodge_earth_rise", at, -3f);
            return true;
        }

        private void Shoot()
        {
            Vector2 from = Caster.GlobalPosition;
            var target = Targeting.Nearest(from, Range);
            if (target == null) { _left = 0; return; } // alles besiegt: der Rest zerfällt
            _left--;

            float damage = _damage;
            var owner = Caster;
            Vector2 start = from + Vector2.FromAngle(_rng.RandfRange(0f, Mathf.Tau)) * 20f;
            GameWorld.AddToWorld(Caster, new SkillProjectile
            {
                Owner = owner, GlobalPosition = start, FxElement = DamageElement.Earth, Shape = ProjectileShape.Rock,
                Color = new Color("9F5F3A"), Radius = 5f, Speed = SplinterSpeed, Lifetime = 1.4f, HomingTarget = target,
                Mover = Fly,
                OnHit = (_, e) => e.TakeHit(damage, DamageElement.Earth, owner, Source),
            });
        }

        private static bool Fly(SkillProjectile p, float dt)
        {
            if (!Targeting.Valid(p.HomingTarget)) p.HomingTarget = Targeting.Nearest(p.GlobalPosition, Range);
            if (p.HomingTarget == null) return false;
            Vector2 to = p.HomingTarget.GlobalPosition - p.GlobalPosition;
            if (to != Vector2.Zero) p.Direction = to.Normalized();
            p.GlobalPosition += to.LimitLength(p.Speed * dt);
            return true;
        }
    }
}
