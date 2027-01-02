using Godot;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// Basisklasse für alle Gegner. Verfolgt den nächsten LEBENDEN Spieler (Gruppe "player"),
    /// lässt sich aber von Ködern (SkillDecoy, z. B. Thaliras Spiegelbild) ablenken.
    ///
    /// Schaden:
    ///   TakeHit(Schaden, Element, Quelle) – Fähigkeiten: Element-Reaktionen, Anfälligkeit,
    ///                                       Lebensraub der Quelle, Mal am Gegner
    ///   TakeDamage(Schaden)                – neutraler Schaden (Brand-Ticks, HurtBox, …)
    ///
    /// Statuseffekte: Verlangsamung, Brand (einfach + stapelbar bis 5 – Esmeraldas „Glut"
    /// lässt Gegner bei 5 Stapeln explodieren), Blendung (Dampf: verfehlt oft), Schwächung
    /// (weniger Kontaktschaden), Anfälligkeit (mehr Schaden), Verdammnis (mehr EP).
    ///
    /// Alle lebenden Gegner stehen in EnemyBase.Active (schneller als Gruppenabfragen).
    /// EnemyBase.Killed meldet jeden Tod (für Seelen, Diener, Heiltropfen …).
    ///
    /// Biom-Varianten (Frost, Feuer, Wüste, Sumpf) und der Endboss sind eigene Szenen, die
    /// Enemy.tscn erben und nur die exportierten Werte und den Tint überschreiben
    /// (der Endboss zusätzlich Sprite und Kollisionsformen).
    ///
    /// Optionen (Core.GameplaySettings): Lebensbalken über verletzten Gegnern, Schadenszahlen
    /// (Brandschaden gebündelt alle 0,5 s).
    /// </summary>
    public partial class EnemyBase : CharacterBody2D
    {
        [Export] public float MaxHp            { get; set; } = 30f;
        [Export] public float MovementSpeed    { get; set; } = 50f;
        [Export] public float ContactDamage    { get; set; } = 5f;
        [Export] public float ContactRange     { get; set; } = 30f;
        [Export] public int   ExperienceReward { get; set; } = 10;
        [Export] public int   GoldReward       { get; set; } = 2;

        /// <summary>Anteil normaler Gegner, die Gold geben (Champions/Bosse: immer).</summary>
        public const float GoldDropChance       = 0.3f;
        /// <summary>Wie stark das Gold mit der Gegnerstärke wächst (Belohnung = Basis × Stärke^x).</summary>
        public const float GoldStrengthExponent = 0.3f;
        [Export] public Color Tint             { get; set; } = Colors.White;
        [Export] public bool  IsBoss           { get; set; } = false;
        /// <summary>Fliegt: ignoriert Bäume, Felsen, Klippen und die Uferkante (z. B. die Gewitterschwinge).</summary>
        [Export] public bool  Flying           { get; set; } = false;

        /// <summary>Gegner weiter als diese Distanz von allen Spielern werden entfernt.</summary>
        [Export] public float DespawnDistance  { get; set; } = 2600f;

        /// <summary>Bewegt sich nicht (Totems). Kein Rückstoß, kein Wippen, kein Spiegeln.</summary>
        [Export] public bool  Stationary       { get; set; } = false;

        /// <summary>Beschworen (z. B. Knochenknechte): kein Gold, keine Materialien, keine Gegenstände.</summary>
        [Export] public bool  Summoned         { get; set; } = false;

        /// <summary>Unterstützer (Heiler, Schildträger, Totemträger …): der Spawner begrenzt ihre Anzahl.</summary>
        [Export] public bool  IsSupport        { get; set; } = false;

        // ─── Aggro ───────────────────────────────────────────────────────
        // Gegner streifen umher, bis ein Spieler zu nahe kommt (oder sie trifft). Dann jagen sie ihn,
        // bis er weit genug weg ist. Gegnerwellen (Hunting) und der Endboss jagen immer.
        [Export] public float AggroRange       { get; set; } = 300f;
        [Export] public float LeashRange       { get; set; } = 950f;
        [Export] public float WanderRadius     { get; set; } = 130f;
        /// <summary>Gehört zu einer Gegnerwelle: rennt ohne Umweg auf den nächsten Spieler zu.</summary>
        public bool Hunting { get; set; }

        public const float PackAlertRadius = 180f;
        public const float LeashTime       = 3f;

        private Player  _aggro;
        private float   _leash;
        private float   _tauntTime;
        private bool    _homeSet;
        private Vector2 _home, _wanderTo;
        private float   _wanderWait;

        /// <summary>Jagt gerade einen Spieler (Aggro, Welle oder Boss).</summary>
        public bool IsEngaged => _aggro != null || Hunting || IsBoss;
        public bool IsTaunted => _tauntTime > 0f;

        [Signal] public delegate void EnemyDiedEventHandler(Vector2 position, int experience, int gold, bool isBoss);

        /// <summary>Alle lebenden Gegner (Reihenfolge beliebig).</summary>
        public static readonly List<EnemyBase> Active = new();

        /// <summary>Wird bei jedem Tod eines Gegners ausgelöst (vor dem Entfernen).</summary>
        public static event Action<EnemyBase> Killed;

        /// <summary>Zusatzschaden auf nasse Gegner (legendäre Waffe Nerys, für die ganze Gruppe; pro Runde gesetzt).</summary>
        public static float WetVulnerability { get; set; }

        public const int MaxBurnStacks = 5;

        protected float  CurrentHp;
        protected Player Target;

        private HurtBox  _hurtBox;
        private Sprite2D _sprite;
        private float    _contactCooldown;
        private bool     _dead;
        private float    _flashTime;

        // Statuseffekte
        private float   _slowFactor = 1f;
        private float   _slowTime;
        private float   _burnDps;
        private float   _burnTime;
        private int     _burnStacks;
        private float   _burnStackDps;
        private float   _burnStackTime;
        private Player  _burnSource;
        private float   _blindTime;
        private float   _weakenFactor = 1f;
        private float   _weakenTime;
        private float   _vulnerability = 1f;
        private float   _vulnerabilityTime;
        private float   _doomTime;
        private float   _reactionCooldown;
        private Vector2 _knockback;
        private readonly float[] _markers = new float[6]; // je DamageElement
        private float   _statusRedraw;

        // Synergien durch Unterstützer-Gegner (siehe Scripts/Combat/Enemies)
        private float   _shield;
        private float   _shieldTime;
        private float   _rallySpeed  = 1f;
        private float   _rallyDamage = 1f;
        private float   _rallyTime;
        private float   _bobTime;
        private float   _orbitSign = 1f;

        // Rudelführer: Gefolgsleute laufen ihm nach und fliehen bei seinem Tod
        private EnemyBase _leader;
        private Vector2   _leaderOffset;
        private float     _fleeTime;
        private Vector2   _fleeFrom;
        // Seelenband: Schaden wird auf alle Gebundenen verteilt
        private Enemies.SoulBond _bond;

        // Schadenszahlen: Schaden über Zeit (Brand) wird gesammelt und gebündelt angezeigt
        private float   _dotDamage;
        private float   _dotFlush;
        private const float DotFlushInterval = 0.5f;

        /// <summary>Endboss: zusätzliche Lebenspunkte je Schwierigkeitsstufe (0,08 = +8 % pro Stufe).</summary>
        public const float BossHpPerLevel = 0.08f;

        public float  HpRatio     => MaxHp > 0 ? CurrentHp / MaxHp : 0f;
        public float  Health      => CurrentHp;

        /// <summary>Lebenspunkte als Anteil setzen (z. B. Boss beim Laden eines Spielstands).</summary>
        public void SetHpRatio(float ratio) => CurrentHp = MaxHp * Mathf.Clamp(ratio, 0.01f, 1f);
        public float  CurrentHealth => CurrentHp;
        public bool   IsDead      => _dead;
        public int    BurnStacks  => _burnStacks;
        public bool   IsBurning   => _burnStacks > 0 || _burnTime > 0f;
        public bool   IsDoomed    => _doomTime > 0f;
        public bool   CanReact    => _reactionCooldown <= 0f;
        public float  ShieldAmount => _shield;
        public bool   IsRallied   => _rallyTime > 0f;

        protected Sprite2D Sprite => _sprite;
        /// <summary>Tempo inklusive Verlangsamung und Antreiben (Blutpfahl).</summary>
        protected float EffectiveSpeed => MovementSpeed * _slowFactor * _rallySpeed * (Flying ? 1f : _slope);
        private float _slope = 1f;   // bergauf abseits der Wege langsamer (Terrain.Elevation.SlopeFactor), je Bild einmal
        /// <summary>Schadensfaktor aus Schwächung und Antreiben (für Geschosse).</summary>
        protected float DamageMultiplier => _weakenFactor * _rallyDamage;

        /// <summary>Spieler, der zuletzt getroffen hat (für Lebensraub, Seelen usw.).</summary>
        public Player LastHitBy { get; private set; }

        /// <summary>Champion: deutlich stärker, größer, goldener Schimmer – und lohnender.</summary>
        public bool IsElite { get; private set; }

        /// <summary>Wird nicht wegen Entfernung entfernt (z. B. Ziele von Jagdaufträgen).</summary>
        public bool Persistent { get; set; }

        private Label _titleLabel;
        private string _displayTitle;
        /// <summary>Name über dem Gegner (Jagdziele). Leer = kein Schild.</summary>
        public string DisplayTitle
        {
            get => _displayTitle;
            set
            {
                _displayTitle = value;
                if (string.IsNullOrEmpty(value)) { _titleLabel?.QueueFree(); _titleLabel = null; return; }
                if (_titleLabel == null)
                {
                    _titleLabel = new Label
                    {
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Size = new Vector2(220, 20),
                        Position = new Vector2(-110, -64),
                        ZIndex = 20,
                    };
                    _titleLabel.AddThemeColorOverride("font_color", new Color("F2C14E"));
                    _titleLabel.AddThemeColorOverride("font_outline_color", new Color("1B051C"));
                    _titleLabel.AddThemeConstantOverride("outline_size", 4);
                    _titleLabel.AddThemeFontSizeOverride("font_size", 13);
                    AddChild(_titleLabel);
                }
                _titleLabel.Text = value;
            }
        }

        // Werte aus der Szene, bevor Modifikatoren/Skalierung greifen (Basis für die Belohnung)
        private bool  _baseCaptured;
        private float _baseHp, _baseDamage, _baseSpeed;
        private int   _baseXp, _baseGold;
        private float _coopHpFactor = 1f;

        public override void _Ready()
        {
            CurrentHp = MaxHp;
            AddToGroup("enemy");
            if (IsBoss) AddToGroup("boss");
            Active.Add(this);
            _orbitSign = GD.Randf() < 0.5f ? -1f : 1f;
            _bobTime   = GD.Randf() * Mathf.Tau;

            _sprite = GetNodeOrNull<Sprite2D>("Sprite2D");
            if (_sprite != null) _sprite.Modulate = Tint;
            FigureReadability.Apply(this, _sprite); // Umriss + gedämpfter Boden

            _hurtBox = GetNodeOrNull<HurtBox>("HurtBox");
            if (_hurtBox != null)
                _hurtBox.Hurt += damage => TakeDamage(damage);
        }

        public override void _ExitTree()
        {
            Active.Remove(this);
            _bond?.Remove(this);
        }

        public override void _PhysicsProcess(double delta)
        {
            float dt = (float)delta;
            UpdateStatusEffects(dt);
            if (_dead) return;

            var nearest = FindNearestLivingPlayer(out float distSq);
            if (!IsBoss && !Persistent && nearest != null && distSq > DespawnDistance * DespawnDistance)
            {
                QueueFree(); // zu weit weg – Spawner erzeugt neue Gegner in Spielernähe
                return;
            }
            UpdateAggro(dt, nearest, distSq);
            Target = _aggro;
            _slope = Terrain.Elevation.SlopeFactor(GlobalPosition, Velocity - _knockback);
            Vector2? goal = Target == null ? null : Abilities.SkillDecoy.FindLure(GlobalPosition) ?? Target.GlobalPosition;

            if (_leader != null && (!IsInstanceValid(_leader) || _leader._dead)) _leader = null;

            if (_fleeTime > 0f && !Stationary)
            {
                // Rudelführer gefallen: in Panik weg vom Ort seines Todes
                _fleeTime -= dt;
                Vector2 away = GlobalPosition - _fleeFrom;
                if (away.LengthSquared() < 1f) away = Vector2.FromAngle(GD.Randf() * Mathf.Tau);
                Velocity = away.Normalized() * EffectiveSpeed * 1.15f + _knockback;
                if (_sprite != null && Mathf.Abs(away.X) > 4f) _sprite.FlipH = away.X < 0;
                if (_fleeTime <= 0f) _homeSet = false; // wo die Flucht endet, ist das neue Revier
            }
            else if (goal == null && _leader != null && !Stationary)
            {
                // Gefolgsmann ohne Ziel: dem Rudelführer hinterher (lockere Formation)
                Vector2 to = _leader.GlobalPosition + _leaderOffset - GlobalPosition;
                float d = to.Length();
                Velocity = (d < 18f ? Vector2.Zero : to / d * EffectiveSpeed * (d > 140f ? 0.9f : 0.45f)) + _knockback;
                if (_sprite != null && d >= 18f && Mathf.Abs(to.X) > 4f) _sprite.FlipH = to.X < 0;
            }
            else if (goal == null)
            {
                Velocity = Stationary ? Vector2.Zero : Wander(dt) + _knockback;
            }
            else
            {
                Vector2 toGoal = goal.Value - GlobalPosition;
                Velocity = Stationary ? Vector2.Zero : AroundObstacles(Steer(toGoal), toGoal, goal.Value) + _knockback;
                // Blick zum Ziel (auch beim Zurückweichen von Fernkämpfern und Unterstützern)
                if (_sprite != null && !Stationary && Mathf.Abs(toGoal.X) > 4f) _sprite.FlipH = toGoal.X < 0;
            }
            Vector2 from = GlobalPosition;
            MoveAndSlide();
            SeparateFromTwin(from);
            UpdateBob(dt);

            // Dörfer sind tabu: Gegner werden aus dem Bannkreis geschoben
            Vector2 pos = GlobalPosition;
            if (Villages.Village.PushOut(ref pos, 20f)) GlobalPosition = pos;

            _knockback = _knockback.MoveToward(Vector2.Zero, 1400f * dt);

            if (Target != null && ContactDamage > 0f && _fleeTime <= 0f)
                ApplyContactDamage(dt);
            Behave(dt);
        }

        /// <summary>
        /// Stehen zwei Gegner genau aufeinander (z. B. am selben freien Punkt erschienen), drückt die Kollision
        /// beide in jedem Schritt in dieselbe Richtung, nach oben: Sie trennen sich nie und schießen gemeinsam
        /// durchs Bild. Dann rückt dieser ein Stück zur Seite, und die Kollision schiebt sie normal auseinander.
        /// </summary>
        private void SeparateFromTwin(Vector2 from)
        {
            for (int i = 0; i < GetSlideCollisionCount(); i++)
            {
                if (GetSlideCollision(i).GetCollider() is not EnemyBase other || !IsInstanceValid(other)) continue;
                if (other.GlobalPosition.DistanceSquaredTo(from) > 1f) continue;
                GlobalPosition = from + Vector2.FromAngle(GD.Randf() * Mathf.Tau) * 6f;
                return;
            }
        }

        // ─── Aggro ───────────────────────────────────────────────────────

        private void UpdateAggro(float dt, Player nearest, float nearestDistSq)
        {
            if (_tauntTime > 0f)
            {
                _tauntTime -= dt;
                if (Valid(_aggro)) return;
                _tauntTime = 0f;
            }
            if (Hunting || IsBoss) { _aggro = nearest; return; }

            if (_aggro != null)
            {
                // Ziel tot, im Dorf (Ruhezone) oder abgehängt → Aggro verlieren
                if (!Valid(_aggro) || Villages.Village.IsInside(_aggro.GlobalPosition)) { DropAggro(nearest, nearestDistSq); return; }
                float d2 = GlobalPosition.DistanceSquaredTo(_aggro.GlobalPosition);
                if (d2 > LeashRange * LeashRange)
                {
                    _leash += dt;
                    if (_leash >= LeashTime) DropAggro(nearest, nearestDistSq);
                }
                else _leash = 0f;
                // Ein anderer Spieler steht viel näher: zu ihm wechseln
                if (nearest != null && nearest != _aggro && nearestDistSq < AggroRange * AggroRange && nearestDistSq < d2 * 0.25f)
                    _aggro = nearest;
                return;
            }

            float range = AggroRange * (IsElite ? 1.25f : 1f);
            if (nearest != null && nearestDistSq < range * range) PullAggro(nearest, alertPack: true, shout: true);
        }

        private static bool Valid(Player p) => p != null && IsInstanceValid(p) && !p.IsDead;

        private void DropAggro(Player nearest, float nearestDistSq)
        {
            _aggro = null; _leash = 0f;
            _homeSet = false; // neues Revier, wo die Jagd endete
            // Steht gleich ein anderer Spieler daneben, geht es mit ihm weiter
            if (Valid(nearest) && nearestDistSq < AggroRange * AggroRange) PullAggro(nearest, alertPack: false, shout: false);
        }

        /// <summary>Gegner nimmt einen Spieler ins Visier; optional ziehen Gefährten in der Nähe mit.</summary>
        public void PullAggro(Player p, bool alertPack = true, bool shout = false)
        {
            if (!Valid(p) || _dead || Stationary) return;
            bool fresh = _aggro == null;
            _aggro = p; _leash = 0f;
            if (fresh && shout && _sprite != null)
                FloatingText.Spawn(this, GlobalPosition + new Vector2(0, -(SpriteTop + 10f) * Scale.Y), "!", new Color("F90C17"));
            if (!fresh || !alertPack) return;
            ForEachInRange(GlobalPosition, PackAlertRadius, this, e =>
            {
                if (e._aggro == null && !e.Hunting && !e.IsBoss) e.PullAggro(p, alertPack: false);
            });
        }

        /// <summary>Spott: Der Gegner muss eine Weile diesen Spieler angreifen.</summary>
        public void Taunt(Player p, float duration)
        {
            if (!Valid(p) || _dead || Stationary) return;
            _aggro = p; _leash = 0f;
            _tauntTime = Mathf.Max(_tauntTime, duration);
        }

        private float _wanderStuck;

        /// <summary>Umherstreifen im eigenen Revier: kurzer Weg, Pause, nächster Punkt.</summary>
        private Vector2 Wander(float dt)
        {
            if (!_homeSet) { _homeSet = true; _home = GlobalPosition; _wanderTo = _home; _wanderWait = (float)GD.RandRange(0.0, 3.0); }
            Vector2 to = _wanderTo - GlobalPosition;
            if (to.LengthSquared() < 64f)
            {
                _wanderWait -= dt;
                if (_wanderWait > 0f) return Vector2.Zero;
                _wanderTo   = _home + Vector2.FromAngle(GD.Randf() * Mathf.Tau) * GD.Randf() * WanderRadius;
                _wanderWait = (float)GD.RandRange(1.5, 4.5);
                return Vector2.Zero;
            }
            // Steht etwas im Weg, nicht dagegen anlaufen: kurz warten und woanders hin
            _wanderStuck = GetSlideCollisionCount() > 0 ? _wanderStuck + dt : 0f;
            if (_wanderStuck > 0.5f) { _wanderStuck = 0f; _wanderTo = GlobalPosition; return Vector2.Zero; }
            if (_sprite != null && Mathf.Abs(to.X) > 4f) _sprite.FlipH = to.X < 0;
            return to.Normalized() * EffectiveSpeed * 0.35f;
        }

        // ─── Verhalten (für Unterstützer, Fernkämpfer, Totems) ───────────

        /// <summary>
        /// Darf die Wegfindung die Laufrichtung ändern? Alle Gegner, die laufen – auch Bosse (außer beim Sturmangriff,
        /// siehe CryptLordEnemy); Flieger brauchen keine.
        /// </summary>
        protected virtual bool UsesPathfinding => !Flying;

        /// <summary>
        /// Will der Gegner zu seinem Spieler, steht aber etwas im Weg, läuft er außen herum: erst das feine Feld (NavField:
        /// Häuser, Bäume, Felsen in der Nähe), sonst das grobe Geländefeld (TerrainNav: Massive, Felswände, Seen, weit).
        /// </summary>
        private Vector2 AroundObstacles(Vector2 wish, Vector2 toGoal, Vector2 goal)
        {
            if (!UsesPathfinding || wish == Vector2.Zero || Target == null || goal != Target.GlobalPosition) return wish;
            if (wish.Dot(toGoal) < 0.5f * wish.Length() * toGoal.Length()) return wish; // weicht aus oder kreist
            if (NavField.Instance?.TryDirection(Target, GlobalPosition, out Vector2 dir) == true) return dir * wish.Length();
            return TerrainNav.Instance?.TryDirection(Target, GlobalPosition, out dir) == true ? dir * wish.Length() : wish;
        }

        /// <summary>Gewünschte Geschwindigkeit Richtung Ziel (Standard: direkt drauf zu).</summary>
        protected virtual Vector2 Steer(Vector2 toGoal) =>
            toGoal.LengthSquared() < 1f ? Vector2.Zero : toGoal.Normalized() * EffectiveSpeed;

        /// <summary>Wird jeden Physik-Frame aufgerufen, solange der Gegner lebt.</summary>
        protected virtual void Behave(float dt) { }

        /// <summary>
        /// Abstand halten: weiter weg als max → annähern, näher als min → zurückweichen,
        /// dazwischen langsam seitlich kreisen.
        /// </summary>
        protected Vector2 KeepDistance(Vector2 toGoal, float min, float max)
        {
            float d = toGoal.Length();
            if (d < 1f) return Vector2.Zero;
            Vector2 dir = toGoal / d;
            if (d > max) return dir * EffectiveSpeed;
            if (d < min) return -dir * EffectiveSpeed * 0.9f;
            return dir.Orthogonal() * EffectiveSpeed * 0.35f * _orbitSign;
        }

        /// <summary>Leichtes Wippen beim Laufen, damit die Einzelbild-Sprites lebendig wirken.</summary>
        private void UpdateBob(float dt)
        {
            if (_sprite == null || IsBoss || Stationary) return;
            bool moving = Velocity.LengthSquared() > 25f;
            _bobTime += dt * (moving ? 11f : 2.5f);
            float amp = moving ? 2f : 0.6f;
            float hop = !Flying && Crossing.Hop(GlobalPosition + new Vector2(0f, Villages.VillageArt.SortLift), out float lift, out _) ? lift : 0f;
            _sprite.Position = new Vector2(0f, -Mathf.Round(Mathf.Abs(Mathf.Sin(_bobTime)) * amp + hop));
        }

        /// <summary>Alle lebenden Gegner im Umkreis (ohne den aufrufenden), rückwärts sicher iteriert.</summary>
        public static void ForEachInRange(Vector2 center, float radius, EnemyBase except, Action<EnemyBase> action)
        {
            float r2 = radius * radius;
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                if (i >= Active.Count) continue;
                var e = Active[i];
                if (e == except || e._dead || !IsInstanceValid(e)) continue;
                if (e.GlobalPosition.DistanceSquaredTo(center) <= r2) action(e);
            }
        }

        // Zielt auf den nächsten lebenden Spieler (Coop-fähig, Geister werden ignoriert)
        private Player FindNearestLivingPlayer(out float minDist)
        {
            Player nearest = null;
            minDist = float.MaxValue;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
            {
                if (node is not Player p || !IsInstanceValid(p) || p.IsDead) continue;
                if (Villages.Village.IsInside(p.GlobalPosition)) continue; // Ruhezone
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
                _contactCooldown = 1.0f; // 1 Treffer pro Sekunde
                if (_blindTime > 0f && GD.Randf() < 0.5f) return; // Dampf: verfehlt
                Target.TakeDamage(ContactDamage * _weakenFactor * _rallyDamage, this);
            }
        }

        // ─── Schaden ──────────────────────────────────────────────────────

        /// <summary>Treffer einer Fähigkeit: Element-Reaktionen, Anfälligkeit, Lebensraub.</summary>
        /// <param name="label">Quelle für den Schadenszähler (Name der Fähigkeit), siehe DamageStats.</param>
        public void TakeHit(float damage, DamageElement element, Player source, string label = null)
        {
            if (_dead || damage < 0f) return;
            // Nerys: nasse Gegner erleiden mehr Schaden von allen Spielern
            if (WetVulnerability > 0f && HasMarker(DamageElement.Water)) damage *= 1f + WetVulnerability;
            ElementReactions.Process(this, element, source, ref damage);
            damage *= _vulnerability;
            if (source != null && IsInstanceValid(source))
            {
                LastHitBy = source;
                if (_aggro == null && !Hunting) PullAggro(source, alertPack: true);
                float dealt = Mathf.Min(damage, Mathf.Max(0f, CurrentHp));
                source.Damage.Add(label, dealt);
                source.Abilities?.NotifyDamageDealt(dealt);
            }
            TakeDamage(damage);
        }

        public void TakeDamage(float damage) => ApplyDamage(damage, flash: true);

        private void ApplyDamage(float damage, bool flash, bool bypassBond = false)
        {
            if (_dead || damage <= 0f) return;
            // Seelenband: der Treffer verteilt sich gleichmäßig auf alle Gebundenen
            if (!bypassBond && _bond != null && _bond.Share(this, damage, flash)) return;
            // Borkenschild fängt Schaden ab, bevor es an die Lebenspunkte geht
            if (_shield > 0f)
            {
                float absorbed = Mathf.Min(_shield, damage);
                _shield -= absorbed;
                damage  -= absorbed;
                if (_shield <= 0f) _statusRedraw = 0f;
                if (damage <= 0f) { if (flash) Flash(new Color(1.6f, 1.25f, 0.6f)); return; }
            }
            CurrentHp -= damage;
            if (flash) Flash();
            ShowDamage(damage, direct: flash);
            if (Core.GameplaySettings.ShowEnemyHealthBars) QueueRedraw();
            if (CurrentHp <= 0f)
                Die();
        }

        // ─── Kampfanzeige (Optionen) ──────────────────────────────────────

        /// <summary>Oberkante des Sprites in lokalen Koordinaten (für Balken und Zahlen).</summary>
        private float SpriteTop =>
            _sprite?.Texture != null ? _sprite.Texture.GetHeight() * 0.5f * _sprite.Scale.Y : 32f;

        private void ShowDamage(float damage, bool direct)
        {
            if (!Core.GameplaySettings.ShowDamageNumbers) return;
            if (!direct) { _dotDamage += damage; return; } // Brand: gebündelt in UpdateStatusEffects
            FloatingText.SpawnDamage(this, GlobalPosition + new Vector2(0, -(SpriteTop + 4f) * Scale.Y),
                                     damage, IsBoss ? new Color(1f, 0.92f, 0.55f) : Colors.White, big: IsBoss);
        }

        private void FlushDotDamage(float dt)
        {
            _dotFlush -= dt;
            if (_dotFlush > 0f) return;
            _dotFlush = DotFlushInterval;
            if (_dotDamage >= 1f)
                FloatingText.SpawnDamage(this, GlobalPosition + new Vector2(0, -(SpriteTop + 4f) * Scale.Y),
                                         _dotDamage, new Color(1f, 0.6f, 0.25f), big: IsBoss);
            _dotDamage = 0f;
        }

        /// <summary>Tötet den Gegner sofort (Hinrichtung).</summary>
        public void Execute(Player source, string label = null)
        {
            if (_dead) return;
            if (source != null) { LastHitBy = source; source.Damage.Add(label, CurrentHp); }
            _shield = 0f; // Hinrichtung geht durch jeden Schild
            ApplyDamage(CurrentHp + 1f, flash: true, bypassBond: true);
        }

        // ─── Synergien ────────────────────────────────────────────────────

        /// <summary>Schild, der Schaden abfängt (stärkster Wert zählt, nicht stapelnd).</summary>
        public void GrantShield(float amount, float duration)
        {
            if (_dead || amount <= 0f) return;
            _shield     = Mathf.Max(_shield, amount);
            _shieldTime = Mathf.Max(_shieldTime, duration);
            _statusRedraw = 0f;
        }

        /// <summary>Antreiben (Blutpfahl): schneller und härter, solange es aufgefrischt wird.</summary>
        public void ApplyRally(float speedMul, float damageMul, float duration)
        {
            if (_dead) return;
            _rallySpeed  = Mathf.Max(_rallySpeed, speedMul);
            _rallyDamage = Mathf.Max(_rallyDamage, damageMul);
            _rallyTime   = Mathf.Max(_rallyTime, duration);
        }

        /// <summary>Folgt diesem Rudelführer, solange es kein eigenes Ziel hat.</summary>
        public EnemyBase Leader => _leader;

        public void JoinPack(EnemyBase leader)
        {
            if (_dead || leader == null || leader == this) return;
            _leader = leader;
            _leaderOffset = Vector2.FromAngle(GD.Randf() * Mathf.Tau) * (float)GD.RandRange(40.0, 90.0);
        }

        /// <summary>Flieht eine Weile vom Punkt weg (kein Kontaktschaden in dieser Zeit).</summary>
        public void Flee(Vector2 from, float duration)
        {
            if (_dead || Stationary || IsBoss) return;
            _leader   = null;
            _fleeFrom = from;
            _fleeTime = Mathf.Max(_fleeTime, duration);
        }

        public bool IsFleeing => _fleeTime > 0f;

        /// <summary>Anteil eines geteilten Treffers (Seelenband), ohne erneutes Verteilen.</summary>
        internal void TakeBondShare(float damage, bool flash, Player hitBy)
        {
            if (_dead) return;
            if (hitBy != null && IsInstanceValid(hitBy)) LastHitBy = hitBy;
            ApplyDamage(damage, flash, bypassBond: true);
        }

        /// <summary>Seelenband, in das der Gegner gerade eingebunden ist (oder null).</summary>
        public Enemies.SoulBond Bond
        {
            get => _bond;
            set { _bond = value; _statusRedraw = 0f; }
        }

        /// <summary>Heilt den Gegner (höchstens bis MaxHp). Gibt die tatsächliche Heilung zurück.</summary>
        public float Heal(float amount)
        {
            if (_dead || amount <= 0f) return 0f;
            float before = CurrentHp;
            CurrentHp = Mathf.Min(MaxHp, CurrentHp + amount);
            float healed = CurrentHp - before;
            if (healed >= 1f)
            {
                Flash(new Color(0.7f, 1.6f, 0.6f));
                FloatingText.SpawnDamage(this, GlobalPosition + new Vector2(0, -(SpriteTop + 4f) * Scale.Y),
                                         healed, new Color(0.62f, 0.9f, 0.3f));
                if (Core.GameplaySettings.ShowEnemyHealthBars) QueueRedraw();
            }
            return healed;
        }

        // ─── Statuseffekte ────────────────────────────────────────────────

        /// <summary>Verlangsamt den Gegner (factor 0.5 = halbe Geschwindigkeit).</summary>
        public void ApplySlow(float factor, float duration)
        {
            _slowFactor = Mathf.Min(_slowFactor, Mathf.Clamp(factor, 0.05f, 1f));
            _slowTime   = Mathf.Max(_slowTime, duration);
        }

        /// <summary>Brand: Schaden pro Sekunde über eine Dauer (nicht stapelnd).</summary>
        public void ApplyBurn(float damagePerSecond, float duration, Player source = null, string label = null)
        {
            if (source != null && damagePerSecond >= _burnDps) { _plainBurnSource = source; _plainBurnLabel = label; }
            _burnDps  = Mathf.Max(_burnDps, damagePerSecond);
            _burnTime = Mathf.Max(_burnTime, duration);
        }

        /// <summary>
        /// Stapelbarer Brand (max. 5). Gehört die Quelle zu einem Charakter mit „Glut",
        /// explodiert der Gegner bei 5 Stapeln (siehe GlutTrait).
        /// </summary>
        public void AddBurnStacks(int stacks, float dpsPerStack, float duration, Player source, string label = null)
        {
            if (_dead || stacks <= 0) return;
            if (source != null) _burnLabel = label;
            _burnStacks    = Mathf.Min(MaxBurnStacks, _burnStacks + stacks);
            _burnStackDps  = Mathf.Max(_burnStackDps, dpsPerStack);
            _burnStackTime = Mathf.Max(_burnStackTime, duration);
            if (source != null && IsInstanceValid(source)) _burnSource = source;
            SetMarker(DamageElement.Fire, ElementReactions.MarkerDuration);

            if (_burnSource?.Abilities?.Trait is Abilities.GlutTrait glut && _burnStacks >= glut.Threshold)
            {
                _burnStacks = 0;
                glut.Ignite(this);
            }
            _statusRedraw = 0f;
        }

        /// <summary>Dampf: Kontaktangriffe verfehlen zu 50 %.</summary>
        public void ApplyBlind(float duration) => _blindTime = Mathf.Max(_blindTime, duration);

        /// <summary>Schwächung: Kontaktschaden × factor.</summary>
        public void ApplyWeaken(float factor, float duration)
        {
            _weakenFactor = Mathf.Min(_weakenFactor, Mathf.Clamp(factor, 0.1f, 1f));
            _weakenTime   = Mathf.Max(_weakenTime, duration);
        }

        /// <summary>Anfälligkeit: erlittener Fähigkeitsschaden × factor (> 1).</summary>
        public void ApplyVulnerability(float factor, float duration)
        {
            _vulnerability     = Mathf.Max(_vulnerability, factor);
            _vulnerabilityTime = Mathf.Max(_vulnerabilityTime, duration);
        }

        /// <summary>Verdammnis: stirbt der Gegner in dieser Zeit, gibt er mehr EP.</summary>
        public void ApplyDoom(float duration) => _doomTime = Mathf.Max(_doomTime, duration);

        /// <summary>Obergrenze für aufaddierten Rückstoß (px/s). Ein einzelner stärkerer Stoß wirkt trotzdem voll.</summary>
        public const float MaxKnockback = 1000f;

        /// <summary>
        /// Rückstoß als abklingende Geschwindigkeit (respektiert Kollisionen). Mehrere Stöße addieren sich
        /// höchstens bis MaxKnockback. source: Auslöser fürs EnemyMotionLog (sonst die aufrufende Methode).
        /// </summary>
        public void ApplyKnockback(Vector2 velocity, string source = null,
                                   [CallerMemberName] string member = "", [CallerFilePath] string file = "")
        {
            if (IsBoss) velocity *= 0.2f;
            _knockback = (_knockback + velocity).LimitLength(Mathf.Max(MaxKnockback, velocity.Length()));
            _pushSource = source; _pushMember = member; _pushFile = file;
            _pushAt = Time.GetTicksMsec();
        }

        private string _pushSource, _pushMember, _pushFile;
        private ulong  _pushAt;

        /// <summary>Rückstoß und sein letzter Auslöser (für EnemyMotionLog).</summary>
        public string DescribePush() => _pushFile == null ? "Rückstoß nie"
            : $"Rückstoß {_knockback.Length():0} (zuletzt {_pushSource ?? $"{System.IO.Path.GetFileNameWithoutExtension(_pushFile)}.{_pushMember}"} vor {Time.GetTicksMsec() - _pushAt} ms)";

        // Element-Male (für Reaktionen)
        public bool HasMarker(DamageElement e) => _markers[(int)e] > 0f;
        public void SetMarker(DamageElement e, float duration)
        {
            if (e == DamageElement.None) return;
            _markers[(int)e] = Mathf.Max(_markers[(int)e], duration);
        }
        public void ConsumeMarker(DamageElement e) => _markers[(int)e] = 0f;
        public bool HasAnyMarkerExcept(DamageElement except)
        {
            for (int i = 1; i < _markers.Length; i++)
                if (i != (int)except && _markers[i] > 0f) return true;
            return false;
        }
        public void MarkReacted() => _reactionCooldown = ElementReactions.ReactionCooldown;

        // Schadenszähler: Brand zählt für die Quelle, die ihn zuletzt gelegt hat
        private Player _plainBurnSource;
        private string _plainBurnLabel, _burnLabel;

        private void CountBurn(Player source, string label, float damage)
        {
            if (!_dead && source != null && IsInstanceValid(source)) source.Damage.Add(label, Mathf.Min(damage, Mathf.Max(0f, CurrentHp)));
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
                CountBurn(_plainBurnSource, _plainBurnLabel, _burnDps * dt);
                ApplyDamage(_burnDps * dt, flash: false);
                if (_burnTime <= 0f) { _burnDps = 0f; _plainBurnSource = null; }
            }
            if (_burnStacks > 0)
            {
                _burnStackTime -= dt;
                CountBurn(_burnSource, _burnLabel, _burnStacks * _burnStackDps * dt);
                ApplyDamage(_burnStacks * _burnStackDps * dt, flash: false);
                if (_burnStackTime <= 0f) { _burnStacks = 0; _statusRedraw = 0f; }
            }
            if (_weakenTime > 0f)
            {
                _weakenTime -= dt;
                if (_weakenTime <= 0f) _weakenFactor = 1f;
            }
            if (_vulnerabilityTime > 0f)
            {
                _vulnerabilityTime -= dt;
                if (_vulnerabilityTime <= 0f) _vulnerability = 1f;
            }
            if (_shieldTime > 0f)
            {
                _shieldTime -= dt;
                if (_shieldTime <= 0f) { _shield = 0f; _statusRedraw = 0f; }
            }
            if (_rallyTime > 0f)
            {
                _rallyTime -= dt;
                if (_rallyTime <= 0f)
                {
                    _rallySpeed = 1f; _rallyDamage = 1f;
                    if (_sprite != null && _flashTime <= 0f) _sprite.Modulate = Tint;
                }
            }
            if (_blindTime > 0f)        _blindTime        -= dt;
            if (_doomTime > 0f)         _doomTime         -= dt;
            if (_reactionCooldown > 0f) _reactionCooldown -= dt;
            for (int i = 0; i < _markers.Length; i++)
                if (_markers[i] > 0f) _markers[i] -= dt;
            if (_dotDamage > 0f) FlushDotDamage(dt);

            if (_flashTime > 0f)
            {
                _flashTime -= dt;
                if (_flashTime <= 0f && _sprite != null) _sprite.Modulate = Tint;
            }
            if (_flashTime <= 0f && _sprite != null && _rallyTime > 0f)
                _sprite.Modulate = Tint * new Color(1.15f, 0.9f, 0.88f); // leicht gerötet, solange angetrieben

            // Statusanzeige nur gelegentlich neu zeichnen
            _statusRedraw -= dt;
            if (_statusRedraw <= 0f)
            {
                _statusRedraw = 0.2f;
                QueueRedraw();
            }
        }

        private void Flash() => Flash(new Color(3f, 3f, 3f));

        private void Flash(Color color)
        {
            if (_sprite == null || _flashTime > 0f) return;
            _sprite.Modulate = color;
            _flashTime = 0.06f;
        }

        protected virtual void Die()
        {
            if (_dead) return;
            _dead = true;
            int xp = IsDoomed ? Mathf.RoundToInt(ExperienceReward * 1.5f) : ExperienceReward;
            int gold = GoldReward;
            // Nicht jeder normale Gegner trägt Gold (Champions und Bosse immer) – sonst explodiert das Gold
            if (!IsElite && !IsBoss && GoldCarrier == 0 && GD.Randf() >= GoldDropChance) gold = 0;
            // Goldträger: ein Vielfaches – macht den Goldzuwachs einer Runde sprunghafter
            if (GoldCarrier > 0) gold = Mathf.Max(1, gold) * GoldCarrierMultiplier(GoldCarrier);
            if (Summoned) gold = 0; // Beschworene tragen nichts
            // Rast (alle Spieler im Dorf): keine Belohnung – Kills aus dem Dorf heraus zählen sonst normal
            if (Villages.Village.AllPlayersInside)
            { xp = 0; gold = 0; }
            // Intelligenz des Spielers mit dem letzten Treffer: mehr Erfahrung (zufällig gerundet)
            else if (xp > 0 && LastHitBy != null && IsInstanceValid(LastHitBy) && LastHitBy.Stats.XpBonus > 0f)
            {
                float bonus = xp * LastHitBy.Stats.XpBonus;
                xp += Mathf.FloorToInt(bonus) + (GD.Randf() < bonus - Mathf.Floor(bonus) ? 1 : 0);
            }
            _bond?.Remove(this);
            Killed?.Invoke(this);
            EmitSignal(SignalName.EnemyDied, GlobalPosition, xp, gold, IsBoss);
            QueueFree();
        }

        /// <summary>
        /// Skaliert Werte mit Schwierigkeitsgrad und Spieleranzahl (aufgerufen vom Spawner
        /// vor dem Hinzufügen zur Szene). Coop: +40 % HP pro zusätzlichem Spieler.
        /// </summary>
        public void ApplyScaling(int difficultyLevel, int playerCount)
        {
            CaptureBaseStats();
            int   lvl       = Mathf.Max(0, difficultyLevel - 1);
            float coopHp    = 1f + 0.4f * Mathf.Max(0, playerCount - 1);
            // Der Endboss wächst langsamer mit, hat dafür aber eine sehr hohe Grund-LP (Boss.tscn)
            // LP und Schaden wachsen gegen Ende schneller (quadratischer Anteil), damit es spät
            // nicht zu leicht wird: nach 30 min etwa LP ×24 und Schaden ×11 (vorher ×10 und ×6).
            float hpScale   = IsBoss ? 1f + lvl * BossHpPerLevel : 1f + lvl * 0.15f + lvl * lvl * 0.004f;

            MaxHp         *= hpScale * coopHp;
            CurrentHp      = MaxHp;
            _coopHpFactor  = coopHp;
            if (IsBoss) return; // Boss-Belohnung bleibt wie in der Szene festgelegt

            // Tempo bleibt über die ganze Runde gleich (früher +5 % je Stufe: ab ~15 min kaum noch auszuweichen)
            ContactDamage *= 1f + lvl * 0.08f + lvl * lvl * 0.0015f;
            UpdateRewards();
        }

        /// <summary>
        /// Verändert die Grundwerte (vor ApplyScaling aufrufen). Die Belohnung passt sich
        /// automatisch an die neue Stärke an.
        /// </summary>
        public void ApplyModifiers(float hpMul = 1f, float damageMul = 1f, float speedMul = 1f,
                                   float scaleMul = 1f, Color? tint = null)
        {
            CaptureBaseStats();
            MaxHp         *= hpMul;
            CurrentHp      = MaxHp;
            ContactDamage *= damageMul;
            MovementSpeed *= speedMul;
            Scale         *= scaleMul;
            if (tint is Color t) Tint = t;
            UpdateRewards();
        }

        /// <summary>Goldträger-Stufe: 0 = normal, 1 = Goldträger, 2 = reicher Goldträger, 3 = Schatzträger.</summary>
        public int GoldCarrier { get; private set; }

        /// <summary>Gold-Vielfaches je Goldträger-Stufe (der Wurf bestimmt, wie reich er ist).</summary>
        public static int GoldCarrierMultiplier(int tier) => tier switch { 1 => 6, 2 => 12, 3 => 30, _ => 1 };

        /// <summary>
        /// Macht den Gegner zum Goldträger (vor ApplyScaling aufrufen): goldener Schimmer, etwas zäher und
        /// flinker, lässt immer Gold fallen – meist ×6, manchmal ×12, selten ×30 (<paramref name="roll"/> 0–1).
        /// </summary>
        public void MakeGoldCarrier(float roll)
        {
            if (IsElite || IsBoss || Summoned || GoldCarrier > 0) return;
            GoldCarrier = roll < 0.05f ? 3 : roll < 0.3f ? 2 : 1;
            ApplyModifiers(hpMul: 1.5f + 0.5f * GoldCarrier, speedMul: 1.15f, scaleMul: 1f + 0.06f * GoldCarrier,
                           tint: Tint.Lerp(new Color(1f, 0.8f, 0.2f), 0.35f));
        }

        /// <summary>Macht den Gegner zum Champion (vor ApplyScaling aufrufen).</summary>
        public void MakeElite()
        {
            if (IsElite || IsBoss) return;
            IsElite = true;
            ApplyModifiers(hpMul: 3f, damageMul: 1.5f, speedMul: 1.1f, scaleMul: 1.35f,
                           tint: Tint.Lerp(new Color(1f, 0.85f, 0.3f), 0.55f));
        }

        private void CaptureBaseStats()
        {
            if (_baseCaptured) return;
            _baseCaptured = true;
            _baseHp     = Mathf.Max(1f, MaxHp);
            _baseDamage = Mathf.Max(0.1f, ContactDamage);
            _baseSpeed  = Mathf.Max(1f, MovementSpeed);
            _baseXp     = ExperienceReward;
            _baseGold   = GoldReward;
        }

        /// <summary>
        /// Stärke relativ zu den Szenenwerten: Mittel aus Lebenspunkten und Schaden, leicht
        /// gewichtet mit dem Tempo. Coop-HP zählt nicht (dafür sind mehr Spieler da).
        /// EP wachsen nur mit der Wurzel der Stärke (sonst levelt man gegen Ende im Sekundentakt),
        /// Gold nur schwach (Exponent 0,3: nach 30 min etwa ×2,7) – Händler- und Schmiedepreise sind fest,
        /// vorher (0,8 und Gold bei jedem Kill) kamen über 200 000 Gold pro Runde zusammen.
        /// </summary>
        public float StrengthFactor =>
            !_baseCaptured ? 1f :
            Mathf.Sqrt(MaxHp / _coopHpFactor / _baseHp * (ContactDamage / _baseDamage)) *
            (0.75f + 0.25f * MovementSpeed / _baseSpeed);

        private void UpdateRewards()
        {
            if (IsBoss) return;
            float strength   = StrengthFactor;
            ExperienceReward = Mathf.Max(1, Mathf.RoundToInt(_baseXp * Mathf.Sqrt(strength)));
            GoldReward       = Mathf.Max(1, Mathf.RoundToInt(_baseGold * Mathf.Pow(strength, GoldStrengthExponent)));
        }

        public override void _Draw()
        {
            if (IsElite)
            {
                // Goldener Ring unter Champions
                DrawSetTransform(new Vector2(0, 18), 0f, new Vector2(1f, 0.45f));
                DrawCircle(Vector2.Zero, 20f, new Color(1f, 0.8f, 0.2f, 0.35f));
                DrawArc(Vector2.Zero, 20f, 0f, Mathf.Tau, 32, new Color(1f, 0.85f, 0.3f, 0.95f), 2f);
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            }
            else if (GoldCarrier > 0)
            {
                // Goldträger: schwacher Goldschein am Boden und funkelnde Münzen um den Körper (je Stufe mehr)
                DrawSetTransform(new Vector2(0, 18), 0f, new Vector2(1f, 0.45f));
                DrawCircle(Vector2.Zero, 16f, new Color(1f, 0.8f, 0.2f, 0.18f + 0.06f * GoldCarrier));
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                float t = Time.GetTicksMsec() / 1000f;
                int coins = 1 + GoldCarrier;
                for (int i = 0; i < coins; i++)
                {
                    float a = t * 1.6f + Mathf.Tau * i / coins;
                    var p = new Vector2(Mathf.Cos(a) * 15f, -6f + Mathf.Sin(a) * 5f);
                    DrawCircle(p, 2.6f, new Color("E7A203"));
                    DrawCircle(p + new Vector2(-0.6f, -0.6f), 1.3f, new Color("FFEC95"));
                }
                // kurzes Funkeln
                if (Mathf.PosMod(t * 2.3f + GetInstanceId() % 7, 3f) < 0.6f)
                {
                    var s = new Vector2(Mathf.Sin(t * 5f) * 8f, -SpriteTop * 0.6f);
                    var c = new Color("FFEC95");
                    DrawLine(s + new Vector2(-4, 0), s + new Vector2(4, 0), c, 1.2f);
                    DrawLine(s + new Vector2(0, -4), s + new Vector2(0, 4), c, 1.2f);
                }
            }

            // Kleine Statusanzeige über dem Gegner: Brand-Stapel, nass, verdammt
            float x = -10f;
            for (int i = 0; i < _burnStacks; i++, x += 5f)
                DrawCircle(new Vector2(x, -26), 2.2f, new Color(1f, 0.5f, 0.1f));
            if (HasMarker(DamageElement.Water))
                DrawCircle(new Vector2(14, -26), 3f, new Color(0.35f, 0.7f, 1f, 0.9f));
            if (IsDoomed)
                DrawArc(new Vector2(0, -2), 18f, 0f, Mathf.Tau, 20, new Color(0.7f, 0.45f, 1f, 0.8f), 1.5f);

            // Borkenschild: bernsteinfarbene Schale um den Körper (Bernstein_3), dünner, je weniger übrig ist
            if (_shield > 0f)
            {
                float r = SpriteTop * 0.85f;
                float w = 1f + 2f * Mathf.Clamp(_shield / Mathf.Max(1f, MaxHp * 0.3f), 0f, 1f);
                DrawCircle(new Vector2(0, 2), r, new Color(0.906f, 0.635f, 0.012f, 0.10f));
                DrawArc(new Vector2(0, 2), r, 0f, Mathf.Tau, 28, new Color(0.906f, 0.635f, 0.012f, 0.75f), w);
            }

            // Lebensbalken (Option) – nur bei verletzten Gegnern; der Endboss hat seinen Balken im HUD
            if (Core.GameplaySettings.ShowEnemyHealthBars && !IsBoss && !_dead && CurrentHp < MaxHp)
            {
                const float w = 28f, h = 4f;
                var rect = new Rect2(-w / 2f, -SpriteTop - h - 2f, w, h);
                DrawRect(rect.Grow(1f), new Color(0.106f, 0.02f, 0.11f, 0.85f)); // Neutral_1 als Rahmen
                DrawRect(new Rect2(rect.Position, new Vector2(w * Mathf.Clamp(HpRatio, 0f, 1f), h)),
                         IsElite ? new Color(1f, 0.8f, 0.25f) : new Color(0.9f, 0.16f, 0.15f));
            }
        }
    }
}
