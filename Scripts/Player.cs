using Godot;
using SurvivorGame.Characters;
using SurvivorGame.Combat;
using SurvivorGame.Core;
using AbilityManager = SurvivorGame.Abilities.AbilityManager;

namespace SurvivorGame
{
    /// <summary>
    /// Steuert die Spielfigur. Liest Input über PlayerInputManager (Coop-kompatibel).
    /// PlayerIndex 0 = P1 (WASD), weitere Slots je nach beigetretenem Gerät.
    /// Die Spielfigur gehört zur Gruppe "player", damit Gegner und Kamera sie finden.
    ///
    /// CharacterId, PlayerIndex und VariantIndex müssen VOR dem Hinzufügen zur Szene
    /// gesetzt werden (macht GameWorld beim Spawnen).
    /// </summary>
    public partial class Player : CharacterBody2D
    {
        [Export] public string CharacterId  { get; set; } = SaveSystem.MainCharacterId;
        [Export] public int    PlayerIndex  { get; set; } = 0;
        [Export] public int    VariantIndex { get; set; } = 0; // 0–3, bestimmt Tint + Variantenname

        [Export] public float ReviveRange    { get; set; } = 40f;
        [Export] public float ReviveDuration { get; set; } = 3.0f;

        [Signal] public delegate void HpChangedEventHandler(float current, float max);
        [Signal] public delegate void PlayerDiedEventHandler();
        [Signal] public delegate void PlayerRevivedEventHandler();

        private Sprite2D      _sprite;
        private CharacterData _data;
        private CharacterStats _stats = new();
        private float         _currentHp;
        private float         _maxHp;
        private float         _baseMoveSpeed;
        private float         _moveSpeedMultiplier = 1f;
        private float         _hpRegen;
        private float         _regenAccumulator;
        private float         _invulnerableTime;

        // Dash (Windstoß)
        private Vector2 _dashVelocity;
        private float   _dashTimeLeft;

        // Wiederbelebung
        private float  _reviveProgress;
        private ulong  _lastReviveFrame;

        public CharacterData  Data        => _data;
        public CharacterStats Stats       => _stats;
        public float          CurrentHp   => _currentHp;
        public float          MaxHp       => _maxHp;
        public bool           IsDead      { get; private set; }
        public float          ReviveRatio => ReviveDuration > 0f ? _reviveProgress / ReviveDuration : 0f;
        public string         DisplayName => _data?.GetVariantName(VariantIndex) ?? CharacterId;
        public Color          PlayerColor => CoopCamera.GetPlayerColor(PlayerIndex);
        public Vector2        LastMoveDirection { get; private set; } = Vector2.Right;

        /// <summary>Zusätzliche Bewegung von außen (Gummiband der Coop-Kamera), in px/s.</summary>
        public Vector2 ExternalPull { get; set; }

        /// <summary>Händler in Interaktionsreichweite (gesetzt vom Merchant).</summary>
        public Merchant NearbyMerchant { get; set; }

        /// <summary>Grab der Helden in Interaktionsreichweite (gesetzt von der TombSite).</summary>
        public Tombs.TombSite NearbyTomb { get; set; }

        /// <summary>True, wenn die Aktiv-Taste gerade einem Objekt (Händler, Grab) gehört.</summary>
        public bool HasInteractionNearby =>
            (NearbyMerchant != null && IsInstanceValid(NearbyMerchant)) ||
            (NearbyTomb != null && IsInstanceValid(NearbyTomb) && NearbyTomb.WantsActiveKey);

        public AbilityManager Abilities { get; private set; }
        public SetManager SetManager { get; private set; }

        /// <summary>Bewegt sich die Figur gerade aktiv (Eingabe vorhanden)?</summary>
        public bool      IsMoving      { get; private set; }
        public Texture2D SpriteTexture => _sprite?.Texture;
        /// <summary>Schild, der Schaden vor den LP abfängt.</summary>
        public float     Shield        { get; private set; }

        public override void _Ready()
        {
            AddToGroup("player");
            _sprite    = GetNodeOrNull<Sprite2D>("Sprite2D");
            SetManager = GetNodeOrNull<SetManager>("SetManager");

            LoadCharacterData();
            CreatePlayerLabel();

            // Fähigkeiten erst nach dem Laden der Charakterdaten anlegen (Pool hängt vom Charakter ab)
            Abilities = new AbilityManager { Name = "Abilities" };
            AddChild(Abilities);
            Abilities.Setup(this);
        }

        private void LoadCharacterData()
        {
            if (CharacterDatabase.All.TryGetValue(CharacterId, out _data))
            {
                _stats = _data.BaseStats.Clone();
                if (_sprite != null && ResourceLoader.Exists(_data.SpritePath))
                    _sprite.Texture = GD.Load<Texture2D>(_data.SpritePath);
                Name = $"P{PlayerIndex + 1}_{_data.GetVariantName(VariantIndex)}";
            }
            else
            {
                GD.PushWarning($"[Player] Unbekannte CharacterId '{CharacterId}', nutze Standardwerte.");
            }

            _maxHp         = _stats.MaxHp;
            _baseMoveSpeed = _stats.MoveSpeed;
            _hpRegen       = _stats.HpRegen;
            _currentHp     = _maxHp;
            ApplyAliveTint();
            EmitSignal(SignalName.HpChanged, _currentHp, _maxHp);
        }

        /// <summary>Kleines „P1/P2/…"-Label über dem Kopf (Coop-Unterscheidung).</summary>
        private void CreatePlayerLabel()
        {
            var label = new Label
            {
                Text                = $"P{PlayerIndex + 1}",
                HorizontalAlignment = HorizontalAlignment.Center,
                Position            = new Vector2(-20, -58),
                Size                = new Vector2(40, 16),
                Modulate            = PlayerColor,
            };
            label.AddThemeFontSizeOverride("font_size", 12);
            label.AddThemeConstantOverride("outline_size", 4);
            label.AddThemeColorOverride("font_outline_color", SurvivorGame.UI.MenuStyle.Outline);
            AddChild(label);
        }

        public override void _Draw()
        {
            // Farbiger Leuchtkreis unter der Figur
            Color c = PlayerColor;
            DrawSetTransform(new Vector2(0, 22), 0f, new Vector2(1f, 0.45f));
            DrawCircle(Vector2.Zero, 20f, new Color(c, IsDead ? 0.2f : 0.45f));
            DrawArc(Vector2.Zero, 20f, 0f, Mathf.Tau, 32, new Color(c, 0.9f), 2f);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

            // Fortschrittsring beim Wiederbeleben
            if (IsDead && _reviveProgress > 0f)
                DrawArc(Vector2.Zero, 34f, -Mathf.Pi / 2f, -Mathf.Pi / 2f + Mathf.Tau * ReviveRatio,
                    48, Colors.White, 4f);
        }

        public override void _PhysicsProcess(double delta)
        {
            float dt = (float)delta;

            if (IsDead)
            {
                // Fortschritt verfällt, sobald niemand mehr in Reichweite ist
                if (Engine.GetPhysicsFrames() > _lastReviveFrame + 1 && _reviveProgress > 0f)
                    _reviveProgress = 0f;
                Velocity = ExternalPull;
                MoveAndSlide();
                QueueRedraw();
                return;
            }

            if (_invulnerableTime > 0f) _invulnerableTime -= dt;

            Vector2 direction = PlayerInputManager.Instance?.GetMovement(PlayerIndex)
                                ?? Input.GetVector("left_p1", "right_p1", "up_p1", "down_p1");

            IsMoving = direction != Vector2.Zero;
            if (IsMoving)
                LastMoveDirection = direction.Normalized();

            if (_sprite != null)
            {
                if (direction.X > 0)      _sprite.FlipH = false;
                else if (direction.X < 0) _sprite.FlipH = true;
            }

            if (_dashTimeLeft > 0f)
            {
                _dashTimeLeft -= dt;
                Velocity = _dashVelocity;
            }
            else
            {
                Velocity = direction * _baseMoveSpeed * _moveSpeedMultiplier * (Abilities?.MoveSpeedMultiplier ?? 1f) + ExternalPull;
            }
            MoveAndSlide();

            // HP-Regeneration (1x pro Sekunde)
            _regenAccumulator += dt;
            if (_regenAccumulator >= 1.0f)
            {
                _regenAccumulator -= 1.0f;
                if (_currentHp < _maxHp) Heal(_hpRegen);
            }

            TryReviveNearbyGhost(dt);
        }

        // Lebende Spieler beleben nahe Geister durch Aufenthalt in Reichweite.
        private void TryReviveNearbyGhost(float delta)
        {
            foreach (Node node in GetTree().GetNodesInGroup("player"))
            {
                if (node is not Player other || other == this || !other.IsDead) continue;
                if (GlobalPosition.DistanceTo(other.GlobalPosition) <= ReviveRange)
                {
                    other.AdvanceRevive(delta, ReviveDuration);
                    return; // Immer nur einen Geist gleichzeitig beleben
                }
            }
        }

        // ─── Schaden, Tod, Wiederbelebung ─────────────────────────────────

        public void TakeDamage(float damage) => TakeDamage(damage, null);

        /// <summary>Schaden von einem Gegner (Fähigkeiten können ausweichen/zurückschlagen).</summary>
        public void TakeDamage(float damage, EnemyBase attacker)
        {
            if (IsDead || _invulnerableTime > 0f) return;

            bool dodged = false;
            Abilities?.ModifyIncomingDamage(ref damage, attacker, out dodged);
            if (dodged || damage <= 0f) return;

            float reduction = Mathf.Min(0.75f, _stats.DamageReduction + (Abilities?.DamageReductionBonus ?? 0f));
            damage *= 1f - reduction;

            if (Shield > 0f)
            {
                float absorbed = Mathf.Min(Shield, damage);
                Shield -= absorbed;
                damage -= absorbed;
                if (damage <= 0f)
                {
                    EmitSignal(SignalName.HpChanged, _currentHp, _maxHp);
                    FlashSprite(new Color(0.6f, 0.85f, 1f));
                    return;
                }
            }

            _currentHp = Mathf.Max(0f, _currentHp - damage);
            EmitSignal(SignalName.HpChanged, _currentHp, _maxHp);
            FlashSprite(new Color(1f, 0.4f, 0.4f));
            if (_currentHp <= 0f)
                HandleDeath();
        }

        /// <summary>Opfert Leben (Blutpakt); fällt nie unter minRatio der max. LP und tötet nie.</summary>
        public void SacrificeHp(float amount, float minRatio)
        {
            if (IsDead) return;
            float floor = _maxHp * minRatio;
            if (_currentHp <= floor) return;
            _currentHp = Mathf.Max(floor, _currentHp - amount);
            EmitSignal(SignalName.HpChanged, _currentHp, _maxHp);
        }

        /// <summary>Fügt Schild hinzu (gedeckelt auf max).</summary>
        public void AddShield(float amount, float max)
        {
            if (IsDead || amount <= 0f) return;
            Shield = Mathf.Max(Shield, Mathf.Min(max, Shield + amount));
            EmitSignal(SignalName.HpChanged, _currentHp, _maxHp);
        }

        /// <summary>Heilt und gibt den Teil zurück, der über die max. LP hinausging.</summary>
        public float HealWithOverflow(float amount)
        {
            if (IsDead) return 0f;
            float missing = _maxHp - _currentHp;
            Heal(amount);
            return Mathf.Max(0f, amount - missing);
        }

        /// <summary>Steigert ein Attribut und berechnet abgeleitete Werte (LP, Tempo, Regeneration) neu.</summary>
        public void AddAttribute(StatAttribute attribute, int amount)
        {
            float oldMax = _stats.MaxHp, oldSpeed = _stats.MoveSpeed, oldRegen = _stats.HpRegen;
            _stats.Add(attribute, amount);
            float hpGain = _stats.MaxHp - oldMax;
            _maxHp         += hpGain;
            _currentHp      = Mathf.Min(_maxHp, _currentHp + Mathf.Max(0f, hpGain));
            _baseMoveSpeed += _stats.MoveSpeed - oldSpeed;
            _hpRegen       += _stats.HpRegen - oldRegen;
            EmitSignal(SignalName.HpChanged, _currentHp, _maxHp);
            Abilities?.Refresh();
        }

        private void HandleDeath()
        {
            // Nebencharaktere verbrauchen zuerst ein Extraleben (Lore). Die Hauptfigur hat keine.
            var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            if (save != null && save.ConsumeExtraLife(CharacterId))
            {
                _currentHp        = _maxHp * 0.5f;
                _invulnerableTime = 2f;
                EmitSignal(SignalName.HpChanged, _currentHp, _maxHp);
                return;
            }

            IsDead          = true;
            Velocity        = Vector2.Zero;
            _dashTimeLeft   = 0f;
            _reviveProgress = 0f;
            if (_sprite != null)
                _sprite.Modulate = new Color(0.8f, 0.9f, 1f, 0.35f); // geisterhaft
            QueueRedraw();
            EmitSignal(SignalName.PlayerDied);
        }

        // Von lebenden Mitspielern aufgerufen; belebt bei Erreichen der Dauer wieder.
        public void AdvanceRevive(float delta, float duration)
        {
            if (!IsDead) return;
            _lastReviveFrame = Engine.GetPhysicsFrames();
            _reviveProgress += delta;
            if (_reviveProgress >= duration)
                Revive(0.5f);
        }

        /// <summary>Belebt den Spieler mit einem Anteil seiner max. HP wieder.</summary>
        public void Revive(float hpRatio)
        {
            if (!IsDead) return;
            IsDead            = false;
            _reviveProgress   = 0f;
            _currentHp        = _maxHp * Mathf.Clamp(hpRatio, 0.05f, 1f);
            _invulnerableTime = 2f;
            ApplyAliveTint();
            QueueRedraw();
            EmitSignal(SignalName.HpChanged, _currentHp, _maxHp);
            EmitSignal(SignalName.PlayerRevived);
        }

        public void Heal(float amount)
        {
            if (IsDead) return;
            _currentHp = Mathf.Min(_maxHp, _currentHp + amount);
            EmitSignal(SignalName.HpChanged, _currentHp, _maxHp);
        }

        /// <summary>Kurzer Sprint in eine Richtung (Kollisionen werden respektiert).</summary>
        public void StartDash(Vector2 direction, float distance, float duration)
        {
            if (IsDead || direction == Vector2.Zero || duration <= 0f) return;
            _dashVelocity = direction.Normalized() * (distance / duration);
            _dashTimeLeft = duration;
            _invulnerableTime = Mathf.Max(_invulnerableTime, duration);
        }

        /// <param name="moveSpeedPercent">Prozentualer Bonus, z. B. 0.10 = +10 %.</param>
        public void ApplyStatModifier(float moveSpeedPercent = 0f, float maxHpBonus = 0f, float hpRegenBonus = 0f)
        {
            _moveSpeedMultiplier += moveSpeedPercent;
            _maxHp               += maxHpBonus;
            _currentHp            = Mathf.Min(_currentHp + maxHpBonus, _maxHp);
            _hpRegen             += hpRegenBonus;
            EmitSignal(SignalName.HpChanged, _currentHp, _maxHp);
        }

        private void ApplyAliveTint()
        {
            if (_sprite != null)
                _sprite.Modulate = CharacterData.GetVariantTint(VariantIndex);
        }

        private void FlashSprite(Color color)
        {
            if (_sprite == null) return;
            _sprite.Modulate = color;
            GetTree().CreateTimer(0.1f).Timeout += () =>
            {
                if (IsInstanceValid(this) && !IsDead) ApplyAliveTint();
            };
        }
    }
}
