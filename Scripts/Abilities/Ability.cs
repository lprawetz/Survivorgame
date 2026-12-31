using Godot;
using System.Collections.Generic;
using SurvivorGame.Combat;

namespace SurvivorGame.Abilities
{
    /// <summary>Magische Fähigkeiten skalieren mit Intelligenz, physische mit Stärke.</summary>
    public enum DamageKind { Magic, Physical }

    /// <summary>Werte einer Fähigkeit auf einer Stufe. Nicht jede Fähigkeit nutzt jedes Feld.</summary>
    public struct AbilityStats
    {
        public float Damage;    // Grundschaden (vor Attributen)
        public float Cooldown;  // Sekunden (0 = passiv / dauerhaft)
        public float Count;     // Anzahl (Projektile, Säulen, Diener …)
        public float Radius;    // Fläche / Reichweite in px
        public float Duration;  // Sekunden
        public float Pierce;    // Durchschlag / Sprünge / Abpraller
        public float Extra;     // fähigkeitsspezifisch (siehe Ability.ExtraLabel)
    }

    /// <summary>
    /// Basisklasse aller Charakter-Fähigkeiten (reine C#-Klasse, kein Node).
    ///
    /// Eine Fähigkeit hat eine Stufe (1–8). Auf Stufe 8 wird eine von zwei Meisterschaften
    /// gewählt (MasteryA/B), die ihre Werte oder ihr Verhalten verändert.
    ///
    /// Der AbilityManager des Spielers ruft Update() auf; nach Ablauf der Abklingzeit löst
    /// Trigger() die Fähigkeit aus (false = gerade kein Ziel, kurz danach erneut versuchen).
    /// Dauerhafte Effekte (kreisende Flammen, Auren) bauen sich in Rebuild() auf und in
    /// Detach() wieder ab.
    ///
    /// Attribute des Besitzers:
    ///   Intelligenz/Stärke → Schaden (je nach Kind)     Beweglichkeit → Abklingzeit, Krit
    ///   Willenskraft       → Wirkungsbereich und Dauer
    /// </summary>
    public abstract class Ability
    {
        public const int MaxLevel = 8;

        public abstract string Id          { get; }
        public abstract string Name        { get; }
        public abstract string Description { get; }
        public abstract (string Name, string Description) MasteryA { get; }
        public abstract (string Name, string Description) MasteryB { get; }
        public virtual DamageKind    Kind     => DamageKind.Magic;
        public virtual DamageElement Element  => Owner != null ? ElementReactions.FromCharacter(Owner.Data?.Element ?? Characters.CharacterElement.Fire) : DamageElement.None;
        public virtual bool          IsStarter => false;
        /// <summary>Bezeichnung für AbilityStats.Extra in Upgrade-Texten (null = nicht anzeigen).</summary>
        public virtual string        ExtraLabel => null;
        public virtual bool          ExtraIsPercent => false;

        public int  Level   { get; set; } = 1;
        public int  Mastery { get; set; }  // 0 = keine, 1 = A, 2 = B
        public bool IsMaxed => Level >= MaxLevel;

        /// <summary>Attribut, mit dem der Schaden dieser Fähigkeit wächst.</summary>
        public Characters.StatAttribute ScalingAttribute => ScalingFor(Kind, Owner?.Data ?? Character);

        /// <summary>Charakter, zu dessen Pool die Fähigkeit gehört (für die Skalierung vor dem Erlernen).</summary>
        public Characters.CharacterData Character { get; set; }

        /// <summary>Magisch: Intelligenz; physisch: Stärke bzw. das Kampfattribut des Charakters (Vehyr: Geschick, Rusk: Konstitution).</summary>
        public static Characters.StatAttribute ScalingFor(DamageKind kind, Characters.CharacterData character) =>
            kind == DamageKind.Magic ? Characters.StatAttribute.Intelligence
                                     : character?.PhysicalAttribute ?? Characters.StatAttribute.Strength;

        /// <summary>Kurzform für den HUD (INT / STR / GES / KON).</summary>
        public string ScalingShort => ScalingAttribute switch
        {
            Characters.StatAttribute.Intelligence => "INT",
            Characters.StatAttribute.Agility      => "GES",
            Characters.StatAttribute.Constitution => "KON",
            _                                     => "STR",
        };

        /// <summary>z. B. „Magisch · skaliert mit Intelligenz".</summary>
        public string ScalingLabel => $"{(Kind == DamageKind.Magic ? "Magisch" : "Physisch")} · skaliert mit {Characters.AttributeExtensions.ToGerman(ScalingAttribute)}";

        public static Color ScalingColor(Characters.StatAttribute a) => a switch
        {
            Characters.StatAttribute.Intelligence => new Color(0.55f, 0.75f, 1f),
            Characters.StatAttribute.Agility      => new Color("FDCA3A"),
            _                                     => new Color(1f, 0.65f, 0.4f),
        };

        public string MasteryName => Mastery switch { 1 => MasteryA.Name, 2 => MasteryB.Name, _ => null };

        protected Player         Owner   { get; private set; }
        protected AbilityManager Manager { get; private set; }
        /// <summary>Aktuelle Werte inkl. Skilltree-Boni des Besitzers.</summary>
        protected AbilityStats   S
        {
            get
            {
                if (Owner == null) return GetStats(Level, Mastery);
                var s = Owner.Tree.Apply(Id, GetStats(Level, Mastery));
                if (FiresProjectiles && s.Count > 0f) s.Count += Owner.Stats.ExtraProjectiles; // Ausdauer: +1 je 15 Punkte
                return s;
            }
        }

        /// <summary>Feuert die Fähigkeit Geschosse ab, deren Anzahl in Count steht? Dann zählen die Zusatzgeschosse der Ausdauer.</summary>
        public virtual bool FiresProjectiles => false;

        private float _cooldownLeft = 0.5f;
        private float _cooldownTotal;     // Länge der laufenden Abklingzeit (0 = bereit / wartet auf ein Ziel)

        /// <summary>Anteil der verbleibenden Abklingzeit (1 = gerade ausgelöst, 0 = bereit) – für die HUD-Uhr.</summary>
        public float CooldownRatio => _cooldownTotal > 0f ? Mathf.Clamp(_cooldownLeft / _cooldownTotal, 0f, 1f) : 0f;

        /// <summary>Werte für eine Stufe und Meisterschaft.</summary>
        public abstract AbilityStats GetStats(int level, int mastery);

        protected abstract bool Trigger();

        // ─── Lebenszyklus ─────────────────────────────────────────────────

        public void Attach(Player owner, AbilityManager manager)
        {
            Owner   = owner;
            Manager = manager;
            _cooldownLeft = 0.3f;
            Rebuild();
        }

        public virtual void Detach() { }

        /// <summary>Nach Stufen-/Meisterschaftswechsel und beim Anlegen (dauerhafte Effekte).</summary>
        public virtual void Rebuild() { }

        public virtual void Update(float dt)
        {
            var s = S;
            if (s.Cooldown <= 0f) return;
            _cooldownLeft -= dt;
            if (_cooldownLeft > 0f) return;
            if (Trigger()) { _cooldownLeft = _cooldownTotal = EffectiveCooldown(s.Cooldown); }
            else { _cooldownLeft = 0.25f; _cooldownTotal = 0f; } // kein Ziel: bereit, nur kurz warten
        }

        // Hooks (vom AbilityManager weitergereicht)
        public virtual void OnOwnerHit(ref float damage, EnemyBase attacker, ref bool dodged) { }
        public virtual void OnEnemyKilled(EnemyBase enemy) { }
        public virtual void OnDamageDealt(float amount) { }
        public virtual float DamageBonus => 0f;       // additiver Bonus auf allen Fähigkeitsschaden
        public virtual float DamageReductionBonus => 0f;

        // ─── Hilfen für Unterklassen ──────────────────────────────────────

        protected bool    Alive  => Owner != null && GodotObject.IsInstanceValid(Owner) && !Owner.IsDead;
        protected Vector2 Pos    => Owner.GlobalPosition;
        protected Color   Col    => ElementReactions.ElementColor(Element);

        protected float EffectiveCooldown(float cd) =>
            cd / Mathf.Max(0.2f, Owner.Stats.AbilityHaste * (Manager.Trait?.HasteMultiplier ?? 1f));
        protected float Area(float r)    => r * Owner.Stats.AbilityArea;
        protected float Dur(float d)     => d * Owner.Stats.AbilityDuration;
        protected int   N(float count)   => Mathf.Max(1, Mathf.FloorToInt(count));

        /// <summary>Schaden nach Attributen und Charakter-/Fähigkeitsboni (ohne Krit).</summary>
        protected float Dmg(float baseDamage)
        {
            float scale = Owner.Stats.ScaleFor(ScalingAttribute);
            return baseDamage * scale * Manager.DamageMultiplier;
        }

        /// <summary>Trifft einen Gegner mit Krit-Wurf, Element und optionalem Rückstoß.</summary>
        protected void Hit(EnemyBase e, float baseDamage, float knockback = 0f, Vector2? from = null,
                           float bonusCrit = 0f, DamageElement? element = null)
        {
            if (!Targeting.Valid(e) || Owner == null) return;
            float damage = Dmg(baseDamage);
            var tree = Owner.Tree;
            bool crit = GD.Randf() < Manager.CritChance + bonusCrit;
            float critMul = 2f + tree.Get("g:critdmg");
            if (crit) damage *= critMul;
            var uniques = IsStarter ? Manager.Uniques : null; // Unique-Effekte verändern die Startattacke
            uniques?.BeforeStarterHit(ref damage, ref crit, critMul);
            if (e.IsElite || e.IsBoss) damage *= 1f + tree.Get("g:elite");
            if (!tree.IsEmpty) Progression.SkillTreeHooks.OnAbilityHit(this, Owner, e, damage, crit);
            knockback *= Owner.Stats.KnockbackScale; // Stärke: mehr Rückstoß
            if (knockback > 0f)
            {
                Vector2 origin = from ?? Pos;
                Vector2 dir = e.GlobalPosition - origin;
                e.ApplyKnockback((dir == Vector2.Zero ? Vector2.Right : dir.Normalized()) * knockback, Name);
            }
            Manager.Trait?.OnAbilityHit(e);
            e.TakeHit(damage, element ?? Element, Owner, Name);
            uniques?.AfterStarterHit(this, e, baseDamage, crit);
        }

        // ─── Zugriffe für Unique-Effekte (UniqueEffects) ──────────────────

        /// <summary>Treffer im Namen dieser Fähigkeit (zählt Attribute, Krit und Boni mit).</summary>
        internal void EffectHit(EnemyBase e, float baseDamage, DamageElement? element = null) => Hit(e, baseDamage, 0f, null, 0f, element);
        internal void EffectBurn(EnemyBase e, int stacks) => Burn(e, stacks);
        internal float EffectBaseDamage => S.Damage;
        internal void ReduceCooldown(float seconds) => _cooldownLeft = Mathf.Max(0f, _cooldownLeft - seconds);
        internal void ResetCooldown() { _cooldownLeft = 0f; _cooldownTotal = 0f; }

        /// <summary>Sofort auslösen (Gegenschlag); bei Erfolg beginnt die Abklingzeit neu.</summary>
        internal bool ForceTrigger()
        {
            if (!Alive || S.Cooldown <= 0f) return false;
            if (!Trigger()) return false;
            _cooldownLeft = _cooldownTotal = EffectiveCooldown(S.Cooldown);
            return true;
        }

        protected void HitAll(IEnumerable<EnemyBase> enemies, float baseDamage, float knockback = 0f, Vector2? from = null)
        {
            foreach (var e in enemies) Hit(e, baseDamage, knockback, from);
        }

        protected void Burn(EnemyBase e, int stacks, float dpsPerStack = 2.5f, float duration = 4f)
        {
            if (Targeting.Valid(e)) e.AddBurnStacks(stacks, dpsPerStack * Owner.Stats.MagicScale * Manager.DamageMultiplier * (1f + Owner.Tree.Get("w:burn_dmg")), duration, Owner, Name);
        }

        protected void Spawn(Node node) => GameWorld.AddToWorld(Owner, node);

        protected SkillZone Explosion(Vector2 at, float radius, float baseDamage, float knockback = 0f, Color? color = null)
        {
            var zone = new SkillZone
            {
                Owner = Owner, GlobalPosition = at, Radius = radius, Duration = 0.3f, Color = color ?? Col,
                AboveEntities = true,
            };
            zone.OnTick = (z, enemies) => HitAll(enemies, baseDamage, knockback, at);
            Spawn(zone);
            return zone;
        }

        /// <summary>Richtung gerichteter Attacken: rechter Stick, sonst Laufrichtung.</summary>
        protected Vector2 AimDir => Owner.AimDirection == Vector2.Zero ? Vector2.Right : Owner.AimDirection;

        /// <summary>Rechter Stick, sonst auf das Ziel (nicht in Laufrichtung – wer flieht, träfe sonst nie).</summary>
        protected Vector2 AimAt(EnemyBase target)
        {
            if (Owner.IsAiming || !Targeting.Valid(target)) return AimDir;
            Vector2 to = target.GlobalPosition - Pos;
            return to == Vector2.Zero ? AimDir : to.Normalized();
        }

        protected static float Lv(int level, float baseValue, float perLevel) => baseValue + perLevel * (level - 1);

        // ─── Texte ────────────────────────────────────────────────────────

        /// <summary>Was ein Aufwerten von „from" auf „to" verändert (automatisch aus den Werten).</summary>
        public string DescribeUpgrade(int fromLevel, int toLevel, int mastery = 0)
        {
            var a = GetStats(fromLevel, Mastery);
            var b = GetStats(toLevel, mastery == 0 ? Mastery : mastery);
            var parts = new List<string>();
            Pct(parts, "Schaden", a.Damage, b.Damage);
            if (a.Cooldown > 0f && b.Cooldown > 0f && !Mathf.IsEqualApprox(a.Cooldown, b.Cooldown))
                parts.Add($"Abklingzeit {(b.Cooldown / a.Cooldown - 1f) * 100f:+0;-0}\u00A0%");
            Abs(parts, "Anzahl", a.Count, b.Count);
            Pct(parts, "Fläche", a.Radius, b.Radius);
            Pct(parts, "Dauer", a.Duration, b.Duration);
            Abs(parts, "Durchschlag", a.Pierce, b.Pierce);
            if (ExtraLabel != null && !Mathf.IsEqualApprox(a.Extra, b.Extra))
                parts.Add(ExtraIsPercent
                    ? $"{ExtraLabel} {a.Extra * 100f:0.#} → {b.Extra * 100f:0.#}\u00A0%"
                    : $"{ExtraLabel} {a.Extra:0.#} → {b.Extra:0.#}");
            return parts.Count == 0 ? "Stärker" : string.Join(", ", parts);
        }

        private static void Pct(List<string> parts, string label, float a, float b)
        {
            if (a > 0f && !Mathf.IsEqualApprox(a, b)) parts.Add($"{label} {(b / a - 1f) * 100f:+0;-0}\u00A0%");
        }

        private static void Abs(List<string> parts, string label, float a, float b)
        {
            int ia = Mathf.FloorToInt(a), ib = Mathf.FloorToInt(b);
            if (ia != ib) parts.Add($"{label} {ib - ia:+0;-0}");
        }
    }
}
