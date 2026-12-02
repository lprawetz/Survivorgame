using Godot;
using SurvivorGame.Characters;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// Automatisches Angriffssystem. Als Kind-Node des Spielers einfügen.
    /// Sucht periodisch den nächsten Gegner und spawnt ein Projektil in seine Richtung.
    ///
    /// Werte aus den Attributen (Player ruft Configure() nach dem Laden der Daten auf):
    ///   Schaden          = BaseDamage + Stärke-Anteil × DamageMultiplier + Intelligenz-Anteil × MagicDamageMultiplier
    ///   Angriffstempo    = Beweglichkeit (CharacterStats.AttackSpeed) × AttackSpeedMultiplier
    ///   Krit-Chance      = Beweglichkeit (CharacterStats.CritChance) + Upgrades
    /// Das Element des Spielers bestimmt die Projektilfarbe.
    /// </summary>
    public partial class AutoAttack : Node
    {
        [Export] public PackedScene ProjectileScene  { get; set; }
        [Export] public float       BaseInterval     { get; set; } = 1.2f; // Sekunden zwischen Angriffen
        [Export] public float       BaseDamage       { get; set; } = 4f;
        [Export] public float       AttributeDamageFactor { get; set; } = 0.15f; // Anteil von Angriffs-/Magieschaden
        [Export] public float       AttackRange      { get; set; } = 420f;

        // Multiplikatoren – werden vom UpgradeApplier verändert
        public float DamageMultiplier      { get; set; } = 1.0f;  // physischer Anteil (Stärke)
        public float MagicDamageMultiplier { get; set; } = 1.0f;  // magischer Anteil (Intelligenz)
        public float AttackSpeedMultiplier { get; private set; } = 1.0f;
        public float BonusCritChance       { get; set; } = 0.0f;
        public float AreaMultiplier        { get; set; } = 1.0f;
        public int   ExtraProjectiles      { get; set; } = 0;

        public const int   MaxExtraProjectiles = 6;
        private const float CritDamageFactor   = 2.0f;

        private readonly RandomNumberGenerator _rng = new();
        private Timer          _timer;
        private Player         _player;
        private CharacterStats _stats = new();
        private Color          _projectileColor = new Color(1f, 0.5f, 0.1f);

        public float CritChance => Mathf.Clamp(_stats.CritChance + BonusCritChance, 0f, 1f);

        public float CurrentDamage =>
            BaseDamage
            + _stats.AttackDamage * AttributeDamageFactor * DamageMultiplier
            + _stats.MagicDamage  * AttributeDamageFactor * MagicDamageMultiplier;

        public override void _Ready()
        {
            _rng.Randomize();
            _timer = new Timer { WaitTime = BaseInterval, Autostart = true };
            _timer.Timeout += TryAttack;
            AddChild(_timer);
        }

        /// <summary>Übernimmt Attribute und Element des Spielers.</summary>
        public void Configure(Player player)
        {
            _player = player;
            if (player.Data != null)
            {
                _stats           = player.Data.BaseStats;
                _projectileColor = ElementToColor(player.Data.Element);
            }
            UpdateInterval();
        }

        private void TryAttack()
        {
            if (ProjectileScene == null || _player == null || _player.IsDead) return;

            var target = FindNearestEnemy();
            if (target == null) return;

            Vector2 baseDir = (target.GlobalPosition - _player.GlobalPosition).Normalized();

            // Hauptprojektil + zusätzliche Projektile leicht fächerförmig
            int total = 1 + ExtraProjectiles;
            for (int i = 0; i < total; i++)
            {
                float angleOffset = total > 1 ? Mathf.DegToRad((i - (total - 1) / 2f) * 12f) : 0f;
                SpawnProjectile(baseDir.Rotated(angleOffset));
            }
        }

        private Node2D FindNearestEnemy()
        {
            Node2D nearest = null;
            float  minDist = AttackRange * AttackRange;

            foreach (Node node in GetTree().GetNodesInGroup("enemy"))
            {
                if (node is not Node2D enemy || !IsInstanceValid(enemy)) continue;
                float dist = _player.GlobalPosition.DistanceSquaredTo(enemy.GlobalPosition);
                if (dist < minDist) { minDist = dist; nearest = enemy; }
            }
            return nearest;
        }

        private void SpawnProjectile(Vector2 direction)
        {
            var proj = ProjectileScene.Instantiate<Projectile>();
            proj.GlobalPosition = _player.GlobalPosition;

            float damage = CurrentDamage;
            if (_rng.Randf() < CritChance) damage *= CritDamageFactor;

            proj.Initialize(direction, damage, _projectileColor, AttackRange * 1.2f);
            proj.Scale = new Vector2(AreaMultiplier, AreaMultiplier);
            GameWorld.AddToWorld(this, proj);
        }

        /// <summary>Erhöht die Angriffsgeschwindigkeit um einen additiven Prozentwert.</summary>
        public void AddAttackSpeed(float percent)
        {
            AttackSpeedMultiplier += percent;
            UpdateInterval();
        }

        private void UpdateInterval()
        {
            if (_timer == null) return;
            float speed = _stats.AttackSpeed * AttackSpeedMultiplier;
            _timer.WaitTime = BaseInterval / Mathf.Max(0.1f, speed);
        }

        private static Color ElementToColor(CharacterElement element) => element switch
        {
            CharacterElement.Fire  => new Color(1.0f, 0.40f, 0.10f),
            CharacterElement.Earth => new Color(0.6f, 0.45f, 0.20f),
            CharacterElement.Water => new Color(0.2f, 0.70f, 1.00f),
            CharacterElement.Wind  => new Color(0.8f, 0.95f, 1.00f),
            CharacterElement.Death => new Color(0.6f, 0.20f, 0.90f),
            _                      => Colors.White
        };
    }
}
