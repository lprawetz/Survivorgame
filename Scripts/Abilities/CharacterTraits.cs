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

        /// <summary>Skilltree-Boni des Besitzers.</summary>
        protected Progression.SkillTreeBonuses Tree => Owner?.Tree ?? Progression.SkillTreeBonuses.Empty;
        public virtual void Update(float dt) { }
        public virtual void OnEnemyKilled(EnemyBase enemy) { }
        public virtual void OnAbilityHit(EnemyBase enemy) { }

        public static CharacterTrait Create(string characterId) => characterId switch
        {
            "Esmeralda" => new GlutTrait(),
            "Rusk"      => new StoneSkinTrait(),
            "Thalira"   => new TidesTrait(),
            "Vehyr"     => new TailwindTrait(),
            "Morvaine"   => new SoulsTrait(),
            _           => null,
        };
    }

    /// <summary>Esmeralda – Glut: Bei 5 Brand-Stapeln explodiert der Gegner und steckt Nachbarn an.</summary>
    public class GlutTrait : CharacterTrait
    {
        public override string Name        => "Glut";
        public override string Description => "Brand stapelt sich bis 5. Bei 5 Stapeln explodiert der Gegner und steckt Nachbarn an.";

        public float ExplosionRadius = 90f;

        /// <summary>Stapel, ab denen ein Gegner explodiert (Feuersbrunst: 4).</summary>
        public int Threshold => Mathf.Max(2, (Tree.Has("ks:feuersbrunst") ? 4 : EnemyBase.MaxBurnStacks) - Mathf.RoundToInt(Tree.Get("w:glut_early")));

        public void Ignite(EnemyBase enemy)
        {
            if (Owner == null || !GodotObject.IsInstanceValid(Owner)) return;
            Explode(enemy.GlobalPosition, 1f, enemy);
        }

        /// <summary>Große Glut-Explosion um einen Punkt (Phönixglut).</summary>
        public void Eruption(Vector2 at, float scale) => Explode(at, scale, null);

        private void Explode(Vector2 pos, float scale, EnemyBase source)
        {
            float damage = 18f * scale * (1f + Tree.Get("t:glut_dmg")) * Owner.Stats.MagicScale * Manager.DamageMultiplier;
            float radius = ExplosionRadius * scale * (1f + Tree.Get("t:glut_rad")) * Owner.Stats.AbilityArea;
            int   spread = 1 + Mathf.RoundToInt(Tree.Get("t:glut_spread"));

            GameWorld.AddToWorld(Owner, AbilityEffect.Ring(pos, radius, new Color(1f, 0.5f, 0.15f), 0.3f));
            foreach (var e in Targeting.EnemiesInRadius(pos, radius))
            {
                e.TakeHit(damage, DamageElement.Fire, Owner, Name);
                if (e != source) e.AddBurnStacks(spread, 2.5f * Owner.Stats.MagicScale, 4f, Owner, Name);
            }
        }
    }

    /// <summary>
    /// Rusk – Steinhaut: Stillstehen baut bis zu 40 % Schadensreduktion auf. Mit der Spezial-Taste löst er sie
    /// in ein Sperrfeuer auf: je Punkt Steinhaut (= 1 % Schadensreduktion) ein Splitter (StoneBarrage).
    /// </summary>
    public class StoneSkinTrait : CharacterTrait
    {
        public override string Name        => "Steinhaut";
        public override string Description => "Steht Rusk still, baut er bis zu 40 % Schadensreduktion auf. Bewegung baut sie langsam ab. " +
            "Die Spezial-Taste löst die Steinhaut in Steinsplitter auf: je Prozent einer, der auf den nächsten Gegner zuschießt (skaliert mit Konstitution).";

        public float Amount { get; private set; } // 0–1
        private float _quakeTimer;

        /// <summary>Punkte Steinhaut: volle Prozent Schadensreduktion, zugleich die Zahl der Splitter.</summary>
        public int Points => Mathf.RoundToInt(100f * MaxReduction * Amount);

        public override float? Meter      => Amount;
        public override Color  MeterColor => new("BA8150"); // Erde_4

        /// <summary>Grundschaden eines Splitters vor Konstitution und Boni.</summary>
        public const float SplinterDamage = 6f;

        public float SplinterHitDamage => SplinterDamage * Owner.Stats.ScaleFor(Characters.StatAttribute.Constitution) * Manager.DamageMultiplier;

        /// <summary>Verbraucht die ganze Steinhaut und gibt ihre Punkte zurück.</summary>
        public int Shatter()
        {
            int points = Points;
            Amount = 0f;
            return points;
        }

        private float MaxReduction => 0.4f + Tree.Get("t:stone_max");

        public override float DamageReductionBonus => MaxReduction * Amount + (Amount >= 0.999f ? Tree.Get("w:stone_full_dr") : 0f); // Grollmund: Bonus bei voller Steinhaut
        public override string StatusText => $"Steinhaut {Mathf.RoundToInt(100f * MaxReduction * Amount)} %";

        public override void Update(float dt)
        {
            bool berg = Tree.Has("ks:berg");
            float build = 1f + Tree.Get("t:stone_build");
            Amount = Owner.IsMoving
                ? Mathf.Max(0f, Amount - dt / (berg ? 2f : 4f))
                : Mathf.Min(1f, Amount + dt * build / 2.5f);

            // Berg: bei voller Steinhaut bebt alle 4 s die Erde
            if (!berg || Owner.IsDead) return;
            if (Amount < 1f) { _quakeTimer = Mathf.Min(_quakeTimer, 1f); return; }
            _quakeTimer -= dt;
            if (_quakeTimer > 0f) return;
            _quakeTimer = 4f;
            Vector2 at = Owner.GlobalPosition;
            float radius = 150f * Owner.Stats.AbilityArea;
            float damage = 30f * Owner.Stats.ScaleFor(Owner.Data?.PhysicalAttribute ?? Characters.StatAttribute.Strength) * Manager.DamageMultiplier;
            GameWorld.AddToWorld(Owner, AbilityEffect.Ring(at, radius, new Color(0.75f, 0.55f, 0.3f), 0.35f));
            foreach (var e in Targeting.EnemiesInRadius(at, radius))
            {
                Vector2 dir = e.GlobalPosition - at;
                e.ApplyKnockback((dir == Vector2.Zero ? Vector2.Right : dir.Normalized()) * 180f);
                e.TakeHit(damage, DamageElement.Earth, Owner, "Berg");
            }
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

        private bool  Eternal  => Tree.Has("ks:ewigeflut");
        /// <summary>Dauer der Flut (Nerys: länger), die Ebbe bleibt bei <see cref="Phase"/>.</summary>
        private float FloodTime => Phase * (1f + Tree.Get("w:flood_dur"));
        public bool  IsFlood   => Eternal || _time % (FloodTime + Phase) < FloodTime;
        public float PhaseLeft
        {
            get
            {
                float t = _time % (FloodTime + Phase);
                return t < FloodTime ? FloodTime - t : FloodTime + Phase - t;
            }
        }

        public override float  DamageMultiplier => IsFlood ? 1.25f + Tree.Get("t:flood_dmg") : 1f;
        public override string StatusText => Eternal ? "Ewige Flut" : $"{(IsFlood ? "Flut" : "Ebbe")} {Mathf.CeilToInt(PhaseLeft)} s";

        public override void Update(float dt)
        {
            _time += dt;
            if (IsFlood) return;
            _healTick -= dt;
            if (_healTick > 0f) return;
            _healTick = 1f;
            float heal = 0.015f * (1f + Tree.Get("t:ebb_heal"));
            foreach (Node node in Owner.GetTree().GetNodesInGroup("player"))
                if (node is Player p && !p.IsDead && p.GlobalPosition.DistanceTo(Owner.GlobalPosition) <= 260f)
                    p.Heal(p.MaxHp * heal);
        }

        public override void OnAbilityHit(EnemyBase enemy)
        {
            if (IsFlood) return;
            if (!Tree.Has("ks:sog")) { enemy.ApplySlow(0.8f, 1.5f); return; }
            // Sog: stärker verlangsamen und zu Thalira ziehen
            enemy.ApplySlow(0.6f, 1.5f);
            Vector2 dir = Owner.GlobalPosition - enemy.GlobalPosition;
            if (dir.LengthSquared() > 60f * 60f) enemy.ApplyKnockback(dir.Normalized() * 160f);
        }
    }

    /// <summary>Vehyr – Rückenwind: Dauerbewegung baut Tempo und Krit auf, Stillstand verliert alles.</summary>
    public class TailwindTrait : CharacterTrait
    {
        public override string Name        => "Rückenwind";
        public override string Description => "Ständige Bewegung baut bis zu +25 % Tempo und +15 % Krit-Chance auf. Stillstand verliert den Rückenwind schnell.";

        public float Momentum { get; private set; }
        private float _still; // Sekunden ohne Bewegung (Ewiger Wind)

        public override float  MoveSpeedMultiplier => 1f + (0.25f + Tree.Get("t:wind_speed")) * Momentum;
        public override float  CritBonus           => 0.15f * Momentum;
        /// <summary>Himmelsriss: bei vollem Rückenwind laufen Abklingzeiten schneller ab.</summary>
        public override float  HasteMultiplier     => Momentum >= 0.99f ? 1f + Tree.Get("w:wind_haste") : 1f;
        public override string StatusText          => $"Rückenwind {Mathf.RoundToInt(100f * Momentum)} %";

        public override void Update(float dt)
        {
            bool eternal = Tree.Has("ks:ewigerwind");
            float build = (1f + Tree.Get("t:wind_build")) * (eternal ? 0.7f : 1f);
            _still = Owner.IsMoving ? 0f : _still + dt;
            if (Owner.IsMoving)               Momentum = Mathf.Min(1f, Momentum + dt * build / 3f);
            else if (!eternal || _still > 2f) Momentum = Mathf.Max(0f, Momentum - dt * 2f);
        }
    }

    /// <summary>
    /// Morvaine – Seelen: Seelen sammeln sich bis zu einer Schwelle und entladen sich dann
    /// per Spezial-Taste als Seelensturm (Todesnova + Verdammnis + kurzer Seelenrausch).
    /// Danach beginnt das Sammeln von vorn; jede Entladung erhöht Schwelle und Stärke.
    /// </summary>
    public class SoulsTrait : CharacterTrait
    {
        public override string Name        => "Seelen";
        public override string Description =>
            "Sterbende Gegner in Morvaines Nähe geben Seelen (Champions und Bosse viele). Jede Seele stärkt Diener und Flüche um 2 %. " +
            "Ist der Vorrat voll, kreisen die Seelen hell um Morvaine – mit der Spezial-Taste entlädt er sie als Seelensturm: eine Todesnova, die Gegner verdammt, und 6 s Seelenrausch. " +
            "Jeder Sturm braucht mehr Seelen und wird stärker (bis zum 9. Sturm).";

        public const float CollectRange  = 450f;
        public const int   BaseThreshold = 20;
        public const int   ThresholdStep = 15;
        public const int   MaxThreshold  = 110;
        public const float RushDuration  = 6f;
        public const float RushHaste     = 1.3f;
        public const float NormalChance  = 0.25f;
        // Wachstum je Sturm begrenzt: früher wuchsen Radius und Schaden endlos und leerten später das ganze Feld
        public const int   MaxGrowthStorms = 8;
        public const float MaxRadius       = 420f;

        public float Souls      { get; private set; }
        public int   StormCount { get; private set; }
        private bool HalfHarvest => Tree.Has("ks:ewigeernte");
        public int   Threshold  => Mathf.Max(5, Mathf.RoundToInt(
            Mathf.Min(MaxThreshold, BaseThreshold + StormCount * ThresholdStep)
            * (1f - Tree.Get("t:soul_thr")) * (HalfHarvest ? 0.5f : 1f)));

        /// <summary>Löst sofort einen Seelensturm aus (Untot).</summary>
        public void ForceStorm() { if (!_storming && Owner != null && !Owner.IsDead) Storm(); }
        public bool  InRush     => _rush > 0f;
        /// <summary>Vorrat voll: Seelensturm kann per Spezial-Taste ausgelöst werden.</summary>
        public bool  Ready      => Souls >= Threshold;

        /// <summary>Spezial-Taste: Seelensturm, wenn der Vorrat voll ist.</summary>
        public bool TryStorm()
        {
            if (!Ready || _storming || Owner == null || Owner.IsDead) return false;
            Storm();
            return true;
        }

        private float _sinceGain;
        private float _decay;
        private float _rush;
        private bool  _storming;

        /// <summary>Verstärkung für Diener und Flüche (1 + 2 % je Seele).</summary>
        public float SoulFactor => 1f + Souls * 0.02f;

        public override float  HasteMultiplier => InRush ? RushHaste : 1f;
        public override float? Meter           => Souls / Threshold;
        public override Color  MeterColor      => InRush ? new Color(0.85f, 0.6f, 1f) : new Color(0.55f, 0.35f, 0.85f);
        public override string StatusText      => Ready && !InRush
            ? $"Seelensturm bereit! ({PlayerInputManager.Instance?.SpecialLabel(Owner.PlayerIndex) ?? "Spezial"})"
            : InRush
            ? $"Seelenrausch {_rush:0} s · Seelen {Mathf.FloorToInt(Souls)}/{Threshold}"
            : $"Seelen {Mathf.FloorToInt(Souls)}/{Threshold}";

        public void AddSouls(float amount)
        {
            if (amount <= 0f || Owner == null || Owner.IsDead) return;
            Souls = Mathf.Min(Threshold, Souls + amount); // voll = bereit, mehr passt nicht hinein
            _sinceGain = 0f;
        }

        public override void Update(float dt)
        {
            if (_rush > 0f) _rush -= dt;

            // Ohne neue Seelen verfallen sie langsam (1 Seele alle 2 s nach 5 s Pause)
            _sinceGain += dt;
            if (_sinceGain < 5f || Souls <= 0f || Ready) return; // ein voller Vorrat verfällt nicht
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
            else if (GD.Randf() < NormalChance + Tree.Get("t:soul_chance")) AddSouls(1f);
        }

        /// <summary>Entladung (Spezial-Taste oder Untot): Todesnova um Morvaine, Verdammnis, Seelenrausch. Danach von vorn.</summary>
        private void Storm()
        {
            // Erst zurücksetzen: Gegner, die durch den Sturm sterben, zählen schon für den nächsten
            int n = StormCount;
            Souls = 0f;
            StormCount++;
            _rush = RushDuration;
            _storming = true;

            int   g      = Mathf.Min(n, MaxGrowthStorms);
            // Willenskraft vergrößert nur gedämpft (Wurzel), und nie über MaxRadius hinaus
            float radius = Mathf.Min(MaxRadius, (220f + 12f * g) * Mathf.Sqrt(Owner.Stats.AbilityArea));
            float mult   = Mathf.Max(0.1f, 1f + Tree.Get("t:soul_storm")) * (HalfHarvest ? 0.5f : 1f);
            float damage = (45f + 12f * g) * Owner.Stats.MagicScale * Manager.DamageMultiplier * mult;
            // Dazu ein Anteil der max. LP jedes Gegners: wächst mit der Rundenzeit mit (Gegner-LP steigen stark),
            // bleibt aber unter einem Viertel – kein Feldleeren wie früher. Bosse nehmen nur ein Viertel davon.
            float hpShare = Mathf.Min(0.22f, 0.10f + 0.015f * g) * mult;
            Vector2 at   = Owner.GlobalPosition;

            foreach (var e in Targeting.EnemiesInRadius(at, radius))
            {
                Vector2 dir = e.GlobalPosition - at;
                e.ApplyKnockback((dir == Vector2.Zero ? Vector2.Right : dir.Normalized()) * 250f);
                e.TakeHit(damage + e.MaxHp * hpShare * (e.IsBoss ? 0.25f : 1f), DamageElement.Death, Owner, "Seelensturm");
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
