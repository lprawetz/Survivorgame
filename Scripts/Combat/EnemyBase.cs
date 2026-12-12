using Godot;
using System;
using System.Collections.Generic;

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

        /// <summary>Gegner weiter als diese Distanz von allen Spielern werden entfernt.</summary>
        [Export] public float DespawnDistance  { get; set; } = 2600f;

        [Signal] public delegate void EnemyDiedEventHandler(Vector2 position, int experience, int gold, bool isBoss);

        /// <summary>Alle lebenden Gegner (Reihenfolge beliebig).</summary>
        public static readonly List<EnemyBase> Active = new();

        /// <summary>Wird bei jedem Tod eines Gegners ausgelöst (vor dem Entfernen).</summary>
        public static event Action<EnemyBase> Killed;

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

        // Schadenszahlen: Schaden über Zeit (Brand) wird gesammelt und gebündelt angezeigt
        private float   _dotDamage;
        private float   _dotFlush;
        private const float DotFlushInterval = 0.5f;

        /// <summary>Endboss: zusätzliche Lebenspunkte je Schwierigkeitsstufe (0,08 = +8 % pro Stufe).</summary>
        public const float BossHpPerLevel = 0.08f;

        public float  HpRatio     => MaxHp > 0 ? CurrentHp / MaxHp : 0f;
        public float  CurrentHealth => CurrentHp;
        public bool   IsDead      => _dead;
        public int    BurnStacks  => _burnStacks;
        public bool   IsBurning   => _burnStacks > 0 || _burnTime > 0f;
        public bool   IsDoomed    => _doomTime > 0f;
        public bool   CanReact    => _reactionCooldown <= 0f;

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

            _sprite = GetNodeOrNull<Sprite2D>("Sprite2D");
            if (_sprite != null) _sprite.Modulate = Tint;

            _hurtBox = GetNodeOrNull<HurtBox>("HurtBox");
            if (_hurtBox != null)
                _hurtBox.Hurt += damage => TakeDamage(damage);
        }

        public override void _ExitTree() => Active.Remove(this);

        public override void _PhysicsProcess(double delta)
        {
            float dt = (float)delta;
            UpdateStatusEffects(dt);
            if (_dead) return;

            Target = FindNearestLivingPlayer(out float distSq);
            Vector2? goal = Abilities.SkillDecoy.FindLure(GlobalPosition) ?? Target?.GlobalPosition;

            if (goal == null)
            {
                Velocity = _knockback;
            }
            else
            {
                if (!IsBoss && !Persistent && Target != null && distSq > DespawnDistance * DespawnDistance)
                {
                    QueueFree(); // zu weit weg – Spawner erzeugt neue Gegner in Spielernähe
                    return;
                }
                Vector2 direction = (goal.Value - GlobalPosition).Normalized();
                Velocity = direction * MovementSpeed * _slowFactor + _knockback;
                if (_sprite != null && Mathf.Abs(direction.X) > 0.1f) _sprite.FlipH = direction.X < 0;
            }
            MoveAndSlide();

            // Dörfer sind tabu: Gegner werden aus dem Bannkreis geschoben
            Vector2 pos = GlobalPosition;
            if (Villages.Village.PushOut(ref pos, 20f)) GlobalPosition = pos;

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
                Target.TakeDamage(ContactDamage * _weakenFactor, this);
            }
        }

        // ─── Schaden ──────────────────────────────────────────────────────

        /// <summary>Treffer einer Fähigkeit: Element-Reaktionen, Anfälligkeit, Lebensraub.</summary>
        public void TakeHit(float damage, DamageElement element, Player source)
        {
            if (_dead || damage < 0f) return;
            ElementReactions.Process(this, element, source, ref damage);
            damage *= _vulnerability;
            if (source != null && IsInstanceValid(source))
            {
                LastHitBy = source;
                source.Abilities?.NotifyDamageDealt(Mathf.Min(damage, Mathf.Max(0f, CurrentHp)));
            }
            TakeDamage(damage);
        }

        public void TakeDamage(float damage) => ApplyDamage(damage, flash: true);

        private void ApplyDamage(float damage, bool flash)
        {
            if (_dead || damage <= 0f) return;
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
        public void Execute(Player source)
        {
            if (_dead) return;
            if (source != null) LastHitBy = source;
            ApplyDamage(CurrentHp + 1f, flash: true);
        }

        // ─── Statuseffekte ────────────────────────────────────────────────

        /// <summary>Verlangsamt den Gegner (factor 0.5 = halbe Geschwindigkeit).</summary>
        public void ApplySlow(float factor, float duration)
        {
            _slowFactor = Mathf.Min(_slowFactor, Mathf.Clamp(factor, 0.05f, 1f));
            _slowTime   = Mathf.Max(_slowTime, duration);
        }

        /// <summary>Brand: Schaden pro Sekunde über eine Dauer (nicht stapelnd).</summary>
        public void ApplyBurn(float damagePerSecond, float duration)
        {
            _burnDps  = Mathf.Max(_burnDps, damagePerSecond);
            _burnTime = Mathf.Max(_burnTime, duration);
        }

        /// <summary>
        /// Stapelbarer Brand (max. 5). Gehört die Quelle zu einem Charakter mit „Glut",
        /// explodiert der Gegner bei 5 Stapeln (siehe GlutTrait).
        /// </summary>
        public void AddBurnStacks(int stacks, float dpsPerStack, float duration, Player source)
        {
            if (_dead || stacks <= 0) return;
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

        /// <summary>Rückstoß als abklingende Geschwindigkeit (respektiert Kollisionen).</summary>
        public void ApplyKnockback(Vector2 velocity)
        {
            if (IsBoss) velocity *= 0.2f;
            _knockback += velocity;
        }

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
                ApplyDamage(_burnDps * dt, flash: false);
            }
            if (_burnStacks > 0)
            {
                _burnStackTime -= dt;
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

            // Statusanzeige nur gelegentlich neu zeichnen
            _statusRedraw -= dt;
            if (_statusRedraw <= 0f)
            {
                _statusRedraw = 0.2f;
                QueueRedraw();
            }
        }

        private void Flash()
        {
            if (_sprite == null || _flashTime > 0f) return;
            _sprite.Modulate = new Color(3f, 3f, 3f);
            _flashTime = 0.06f;
        }

        protected virtual void Die()
        {
            if (_dead) return;
            _dead = true;
            int xp = IsDoomed ? Mathf.RoundToInt(ExperienceReward * 1.5f) : ExperienceReward;
            int gold = GoldReward;
            // Nicht jeder normale Gegner trägt Gold (Champions und Bosse immer) – sonst explodiert das Gold
            if (!IsElite && !IsBoss && GD.Randf() >= GoldDropChance) gold = 0;
            // Kein Farmen aus der Ruhezone heraus
            if (LastHitBy != null && IsInstanceValid(LastHitBy) && Villages.Village.IsInside(LastHitBy.GlobalPosition))
            { xp = 0; gold = 0; }
            // Intelligenz des Spielers mit dem letzten Treffer: mehr Erfahrung (zufällig gerundet)
            else if (xp > 0 && LastHitBy != null && IsInstanceValid(LastHitBy) && LastHitBy.Stats.XpBonus > 0f)
            {
                float bonus = xp * LastHitBy.Stats.XpBonus;
                xp += Mathf.FloorToInt(bonus) + (GD.Randf() < bonus - Mathf.Floor(bonus) ? 1 : 0);
            }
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

            MovementSpeed *= 1f + lvl * 0.05f;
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

            // Kleine Statusanzeige über dem Gegner: Brand-Stapel, nass, verdammt
            float x = -10f;
            for (int i = 0; i < _burnStacks; i++, x += 5f)
                DrawCircle(new Vector2(x, -26), 2.2f, new Color(1f, 0.5f, 0.1f));
            if (HasMarker(DamageElement.Water))
                DrawCircle(new Vector2(14, -26), 3f, new Color(0.35f, 0.7f, 1f, 0.9f));
            if (IsDoomed)
                DrawArc(new Vector2(0, -2), 18f, 0f, Mathf.Tau, 20, new Color(0.7f, 0.45f, 1f, 0.8f), 1.5f);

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
