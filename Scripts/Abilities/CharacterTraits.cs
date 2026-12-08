using Godot;
using SurvivorGame.Combat;

namespace SurvivorGame.Abilities
{
    /// <summary>
    /// Festes Merkmal eines Charakters (wird nicht gelevelt). Bestimmt, WIE man ihn spielt;
    /// die Fähigkeiten bauen darauf auf.
    /// </summary>
    public abstract class CharacterTrait
    {
        public abstract string Name        { get; }
        public abstract string Description { get; }

        protected Player         Owner   { get; private set; }
        protected AbilityManager Manager { get; private set; }

        public virtual float DamageMultiplier     => 1f;
        public virtual float DamageReductionBonus => 0f;
        public virtual float MoveSpeedMultiplier  => 1f;
        public virtual float CritBonus            => 0f;
        /// <summary>Kurzer Status für das HUD (leer = nichts anzeigen).</summary>
        public virtual string StatusText          => "";
        /// <summary>Teiler für Abklingzeiten (> 1 = schneller).</summary>
        public virtual float  HasteMultiplier     => 1f;
        /// <summary>Optionale Leiste im HUD (0–1), null = keine.</summary>
        public virtual float? Meter               => null;
        public virtual Color  MeterColor          => Colors.White;

        public void Attach(Player owner, AbilityManager manager) { Owner = owner; Manager = manager; }
        public virtual void Update(float dt) { }
        public virtual void OnEnemyKilled(EnemyBase enemy) { }
        public virtual void OnAbilityHit(EnemyBase enemy) { }

        public static CharacterTrait Create(string characterId) => characterId switch
        {
            "Esmeralda" => new GlutTrait(),
            "Rusk"      => new StoneSkinTrait(),
            "Thalira"   => new TidesTrait(),
            "Vehyr"     => new TailwindTrait(),
            "Morvane"   => new SoulsTrait(),
            _           => null,
        };
    }

    /// <summary>Esmeralda – Glut: Bei 5 Brand-Stapeln explodiert der Gegner und steckt Nachbarn an.</summary>
    public class GlutTrait : CharacterTrait
    {
        public override string Name        => "Glut";
        public override string Description => "Brand stapelt sich bis 5. Bei 5 Stapeln explodiert der Gegner und steckt Nachbarn an.";

        public float ExplosionRadius = 90f;

        public void Ignite(EnemyBase enemy)
        {
            if (Owner == null || !GodotObject.IsInstanceValid(Owner)) return;
            Vector2 pos    = enemy.GlobalPosition;
            float   damage = 18f * Owner.Stats.MagicScale * Manager.DamageMultiplier;
            float   radius = ExplosionRadius * Owner.Stats.AbilityArea;

            GameWorld.AddToWorld(Owner, AbilityEffect.Ring(pos, radius, new Color(1f, 0.5f, 0.15f), 0.3f));
            foreach (var e in Targeting.EnemiesInRadius(pos, radius))
            {
                e.TakeHit(damage, DamageElement.Fire, Owner);
                if (e != enemy) e.AddBurnStacks(1, 2.5f * Owner.Stats.MagicScale, 4f, Owner);
            }
        }
    }

    /// <summary>Rusk – Steinhaut: Stillstehen baut bis zu 40 % Schadensreduktion auf.</summary>
    public class StoneSkinTrait : CharacterTrait
    {
        public override string Name        => "Steinhaut";
        public override string Description => "Steht Rusk still, baut er bis zu 40 % Schadensreduktion auf. Bewegung baut sie langsam ab.";

        public float Amount { get; private set; } // 0–1

        public override float DamageReductionBonus => 0.4f * Amount;
        public override string StatusText => $"Steinhaut {Mathf.RoundToInt(40f * Amount)} %";

        public override void Update(float dt)
        {
            Amount = Owner.IsMoving
                ? Mathf.Max(0f, Amount - dt / 4f)
                : Mathf.Min(1f, Amount + dt / 2.5f);
        }
    }

    /// <summary>Thalira – Gezeiten: 8 s Flut (mehr Schaden), 8 s Ebbe (Heilung, Verlangsamung).</summary>
    public class TidesTrait : CharacterTrait
    {
        public override string Name        => "Gezeiten";
        public override string Description => "Alle 8 s wechselt Thalira zwischen Flut (+25 % Schaden) und Ebbe (heilt Gruppe in der Nähe, Treffer verlangsamen).";

        public const float Phase = 8f;
        private float _time;
        private float _healTick;

        public bool  IsFlood   => _time % (Phase * 2f) < Phase;
        public float PhaseLeft => Phase - _time % Phase;

        public override float  DamageMultiplier => IsFlood ? 1.25f : 1f;
        public override string StatusText => $"{(IsFlood ? "Flut" : "Ebbe")} {Mathf.CeilToInt(PhaseLeft)} s";

        public override void Update(float dt)
        {
            _time += dt;
            if (IsFlood) return;
            _healTick -= dt;
            if (_healTick > 0f) return;
            _healTick = 1f;
            foreach (Node node in Owner.GetTree().GetNodesInGroup("player"))
                if (node is Player p && !p.IsDead && p.GlobalPosition.DistanceTo(Owner.GlobalPosition) <= 260f)
                    p.Heal(p.MaxHp * 0.015f);
        }

        public override void OnAbilityHit(EnemyBase enemy)
        {
            if (!IsFlood) enemy.ApplySlow(0.8f, 1.5f);
        }
    }

    /// <summary>Vehyr – Rückenwind: Dauerbewegung baut Tempo und Krit auf, Stillstand verliert alles.</summary>
    public class TailwindTrait : CharacterTrait
    {
        public override string Name        => "Rückenwind";
        public override string Description => "Ständige Bewegung baut bis zu +25 % Tempo und +15 % Krit-Chance auf. Stillstand verliert den Rückenwind schnell.";

        public float Momentum { get; private set; }

        public override float  MoveSpeedMultiplier => 1f + 0.25f * Momentum;
        public override float  CritBonus           => 0.15f * Momentum;
        public override string StatusText          => $"Rückenwind {Mathf.RoundToInt(100f * Momentum)} %";

        public override void Update(float dt)
        {
            Momentum = Owner.IsMoving
                ? Mathf.Min(1f, Momentum + dt / 3f)
                : Mathf.Max(0f, Momentum - dt * 2f);
        }
    }

    /// <summary>
    /// Morvane – Seelen: Seelen sammeln sich bis zu einer Schwelle und entladen sich dann
    /// automatisch als Seelensturm (Todesnova + Verdammnis + kurzer Seelenrausch).
    /// Danach beginnt das Sammeln von vorn; jede Entladung erhöht Schwelle und Stärke.
    /// </summary>
    public class SoulsTrait : CharacterTrait
    {
        public override string Name        => "Seelen";
        public override string Description =>
            "Sterbende Gegner in Morvanes Nähe geben Seelen (Champions und Bosse viele). Jede Seele stärkt Diener und Flüche um 2 %. " +
            "Ist der Vorrat voll, entlädt er sich als Seelensturm: eine Todesnova, die Gegner verdammt, und 6 s Seelenrausch. " +
            "Jeder Sturm braucht mehr Seelen und wird stärker.";

        public const float CollectRange  = 450f;
        public const int   BaseThreshold = 20;
        public const int   ThresholdStep = 10;
        public const int   MaxThreshold  = 80;
        public const float RushDuration  = 6f;
        public const float RushHaste     = 1.3f;
        public const float NormalChance  = 0.35f;

        public float Souls      { get; private set; }
        public int   StormCount { get; private set; }
        public int   Threshold  => Mathf.Min(MaxThreshold, BaseThreshold + StormCount * ThresholdStep);
        public bool  InRush     => _rush > 0f;

        private float _sinceGain;
        private float _decay;
        private float _rush;
        private bool  _storming;

        /// <summary>Verstärkung für Diener und Flüche (1 + 2 % je Seele).</summary>
        public float SoulFactor => 1f + Souls * 0.02f;

        public override float  HasteMultiplier => InRush ? RushHaste : 1f;
        public override float? Meter           => Souls / Threshold;
        public override Color  MeterColor      => InRush ? new Color(0.85f, 0.6f, 1f) : new Color(0.55f, 0.35f, 0.85f);
        public override string StatusText      => InRush
            ? $"Seelenrausch {_rush:0} s · Seelen {Mathf.FloorToInt(Souls)}/{Threshold}"
            : $"Seelen {Mathf.FloorToInt(Souls)}/{Threshold}";

        public void AddSouls(float amount)
        {
            if (amount <= 0f || Owner == null || Owner.IsDead) return;
            Souls += amount;
            _sinceGain = 0f;
            if (Souls >= Threshold && !_storming) Storm();
        }

        public override void Update(float dt)
        {
            if (_rush > 0f) _rush -= dt;

            // Ohne neue Seelen verfallen sie langsam (1 Seele alle 2 s nach 5 s Pause)
            _sinceGain += dt;
            if (_sinceGain < 5f || Souls <= 0f) return;
            _decay -= dt;
            if (_decay > 0f) return;
            _decay = 2f;
            Souls = Mathf.Max(0f, Souls - 1f);
        }

        public override void OnEnemyKilled(EnemyBase enemy)
        {
            if (Owner == null || enemy.GlobalPosition.DistanceTo(Owner.GlobalPosition) > CollectRange) return;
            if (enemy.IsBoss)          AddSouls(15f);
            else if (enemy.IsElite)    AddSouls(5f);
            else if (enemy.IsDoomed)   AddSouls(2f);
            else if (GD.Randf() < NormalChance) AddSouls(1f);
        }

        /// <summary>Entladung: Todesnova um Morvane, Verdammnis, Seelenrausch. Danach von vorn.</summary>
        private void Storm()
        {
            // Erst zurücksetzen: Gegner, die durch den Sturm sterben, zählen schon für den nächsten
            int n = StormCount;
            Souls = 0f;
            StormCount++;
            _rush = RushDuration;
            _storming = true;

            float radius = (260f + 20f * n) * Owner.Stats.AbilityArea;
            float damage = (40f + 15f * n) * Owner.Stats.MagicScale * Manager.DamageMultiplier;
            Vector2 at   = Owner.GlobalPosition;

            foreach (var e in Targeting.EnemiesInRadius(at, radius))
            {
                Vector2 dir = e.GlobalPosition - at;
                e.ApplyKnockback((dir == Vector2.Zero ? Vector2.Right : dir.Normalized()) * 250f);
                e.TakeHit(damage, DamageElement.Death, Owner);
                if (!e.IsDead) e.ApplyDoom(6f); // nur Überlebende verdammen (sonst Seelen-Kettenreaktion)
            }

            var color = ElementReactions.ElementColor(DamageElement.Death);
            GameWorld.AddToWorld(Owner, new SkillZone
            {
                Owner = Owner, GlobalPosition = at, Shape = ZoneShape.Ring, Radius = radius,
                GrowTime = 0.35f, Duration = 0.6f, Color = color, AboveEntities = true,
            });
            FloatingText.Spawn(Owner, at + new Vector2(0, -50), $"Seelensturm {n + 1}!", color);
            _storming = false;
        }
    }
}
