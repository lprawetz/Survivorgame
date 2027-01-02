using Godot;
using SurvivorGame.Characters;
using SurvivorGame.Combat;
using SurvivorGame.Core;
using AbilityManager = SurvivorGame.Abilities.AbilityManager;
using DodgeMove = SurvivorGame.Abilities.DodgeMove;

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
        /// <summary>Ausgerüstete legendäre Waffe (null = keine). Nur gültig, wenn geschmiedet und passend zum Charakter.</summary>
        [Export] public string WeaponId     { get; set; }

        public Legendary.Weapon Weapon { get; private set; }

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

        private Vector2 _aim;
        /// <summary>Wird gerade mit dem rechten Stick gezielt?</summary>
        public bool    IsAiming      => _aim != Vector2.Zero;
        /// <summary>Richtung für gerichtete Attacken: rechter Stick, sonst Laufrichtung.</summary>
        public Vector2 AimDirection  => _aim != Vector2.Zero ? _aim : LastMoveDirection;

        /// <summary>Zusätzliche Bewegung von außen (Gummiband der Coop-Kamera), in px/s.</summary>
        public Vector2 ExternalPull { get; set; }

        // Verlangsamung durch Gegner (z. B. Frost Legendärer Gegner): stärkste zählt, läuft ab
        private float _slowFactor = 1f, _slowTime;
        private float SlowFactor => _slowTime > 0f ? _slowFactor : 1f;

        /// <summary>Verlangsamt den Spieler (factor 0.6 = 60 % Tempo) für duration Sekunden.</summary>
        public void ApplySlow(float factor, float duration)
        {
            if (_slowTime <= 0f || factor < _slowFactor) _slowFactor = Mathf.Clamp(factor, 0.2f, 1f);
            _slowTime = Mathf.Max(_slowTime, duration);
        }

        /// <summary>Händler in Interaktionsreichweite (gesetzt vom Merchant).</summary>
        public Merchant NearbyMerchant { get; set; }

        /// <summary>Grab der Helden in Interaktionsreichweite (gesetzt von der TombSite).</summary>
        public Tombs.TombSite NearbyTomb { get; set; }

        /// <summary>Dorfgebäude in Interaktionsreichweite (gesetzt vom VillageBuilding).</summary>
        public Villages.VillageBuilding NearbyBuilding { get; set; }

        /// <summary>Cache oder Turm in Reichweite (gesetzt vom WorldInteractable).</summary>
        public Poi.WorldInteractable NearbyInteractable { get; set; }

        /// <summary>Gegenstand am Boden unter den Füßen (gesetzt vom ItemDropManager). Hat Vorrang vor allem anderen.</summary>
        public ItemDrop NearbyItem { get; set; }

        /// <summary>True, wenn die Aktiv-Taste gerade einem Objekt (Händler, Grab, Dorfgebäude) gehört.</summary>
        public bool HasInteractionNearby =>
            (NearbyItem != null && IsInstanceValid(NearbyItem)) ||
            (NearbyMerchant != null && IsInstanceValid(NearbyMerchant)) ||
            (NearbyBuilding != null && IsInstanceValid(NearbyBuilding)) ||
            (NearbyInteractable != null && IsInstanceValid(NearbyInteractable)) ||
            (NearbyTomb != null && IsInstanceValid(NearbyTomb) && NearbyTomb.WantsActiveKey);

        public AbilityManager Abilities { get; private set; }
        /// <summary>Schaden dieser Runde je Fähigkeit (Pausenmenü, End-Bildschirm).</summary>
        public DamageStats Damage { get; } = new();
        /// <summary>Ausweich-Move (B / Strg) mit eigener Abklingzeit, je Charakter verschieden.</summary>
        public DodgeMove Dodge { get; private set; }
        public SetManager SetManager { get; private set; }

        /// <summary>Bewegt sich die Figur gerade aktiv (Eingabe vorhanden)?</summary>
        public bool      IsMoving      { get; private set; }
        /// <summary>Einzelbild der Figur (für Inventar/HUD) – auch wenn im Spiel das Animations-Sheet läuft.</summary>
        public Texture2D SpriteTexture => _baseTexture ?? _sprite?.Texture;

        // ─── Animation (Sheet aus Tools/WorldArt/New-SpriteAnim.ps1: Stand 0–3, Laufen 4–9, Treffer 10–11) ───
        private const int AnimFrames = 12, WalkStart = 4, WalkCount = 6, HitStart = 10;
        private Texture2D _baseTexture;
        private bool      _animated;
        private float     _animTime, _hitAnim;

        /// <summary>Lädt &lt;Sprite&gt;_anim.png, falls vorhanden (importiert oder direkt aus der PNG).</summary>
        private void SetupAnimation()
        {
            if (_sprite?.Texture == null || _data == null) return;
            string path = _data.SpritePath.Replace(".png", "_anim.png");
            Texture2D sheet = null;
            if (ResourceLoader.Exists(path)) sheet = GD.Load<Texture2D>(path);
            else if (FileAccess.FileExists(path))
            {
                var img = Image.LoadFromFile(ProjectSettings.GlobalizePath(path));
                if (img != null && !img.IsEmpty()) sheet = ImageTexture.CreateFromImage(img);
            }
            if (sheet == null || sheet.GetWidth() != _sprite.Texture.GetWidth() * AnimFrames) return;
            _baseTexture    = _sprite.Texture;
            _sprite.Texture = sheet;
            _sprite.Hframes = AnimFrames;
            _sprite.Frame   = 0;
            _animated       = true;
        }

        private float _hop;   // so hoch steht das Bild gerade über dem Boden (Trittsteine)

        /// <summary>Über Trittsteine springt die Figur von Fels zu Fels; wer stehen bleibt, steht immer auf einem Stein.</summary>
        private void UpdateHop(float dt)
        {
            float lift = 0f;
            if (!IsDead && Crossing.Hop(GlobalPosition + new Vector2(0f, Villages.VillageArt.SortLift), out lift, out Vector2 toStone) && !IsMoving && toStone.Length() > 10f)
                MoveAndCollide(toStone.LimitLength(150f * dt));
            lift = Mathf.Round(lift);
            if (_sprite == null || lift == _hop) return;
            _sprite.Position -= new Vector2(0f, lift - _hop);
            _hop = lift;
        }

        private void UpdateAnimation(float dt)
        {
            UpdateHop(dt);
            if (!_animated || _sprite == null) return;
            _animTime += dt;
            if (_hitAnim > 0f) _hitAnim -= dt;
            int frame;
            if (IsDead)            frame = 0;
            else if (_hitAnim > 0f) frame = HitStart + (_hitAnim > 0.1f ? 0 : 1);
            else if (IsMoving)     frame = WalkStart + (int)(_animTime * 10f) % WalkCount;   // 10 Bilder/s
            else                   frame = (int)(_animTime * 2.5f) % 4;                     // Atmen, ~1,6 s
            _sprite.Frame = frame;
        }
        /// <summary>Schild, der Schaden vor den LP abfängt.</summary>
        public float     Shield        { get; private set; }

        public override void _Ready()
        {
            AddToGroup("player");
            CollisionMask |= WorldArt.WorldArtLayer.SolidLayer | WaterMap.Layer;   // Dorfmauern, Häuser, Bäume, Felsen, Ufer
            _sprite    = GetNodeOrNull<Sprite2D>("Sprite2D");
            SetManager = GetNodeOrNull<SetManager>("SetManager");
            // Set-Fähigkeit wieder bereit → kurzes Aufblitzen in der Set-Farbe direkt am Charakter
            if (SetManager != null)
                SetManager.SetAbilityReady += () =>
                {
                    if (IsDead || SetManager.ActiveSet == null) return;
                    SetReadyFlash.Play(this, _sprite, SetManager.ActiveSet.Color);
                };

            LoadCharacterData();
            LoadSkillTree();
            CreatePlayerLabel();

            // Fähigkeiten erst nach dem Laden der Charakterdaten anlegen (Pool hängt vom Charakter ab)
            Abilities = new AbilityManager { Name = "Abilities" };
            AddChild(Abilities);
            Abilities.Setup(this);
            Dodge = new DodgeMove { Name = "Dodge", Caster = this };
            AddChild(Dodge);
            // Morvaine: kreisende Seelen + Spezial-Taste für den Seelensturm
            if (Abilities.Trait is SurvivorGame.Abilities.SoulsTrait)
                AddChild(new SurvivorGame.Abilities.SoulOrbit { Name = "SoulOrbit", Caster = this });
            // Rusk: Spezial-Taste für das Steinsplitter-Sperrfeuer aus der Steinhaut
            if (Abilities.Trait is SurvivorGame.Abilities.StoneSkinTrait)
                AddChild(new SurvivorGame.Abilities.StoneBarrage { Name = "StoneBarrage", Caster = this });
        }

        private void LoadCharacterData()
        {
            if (CharacterDatabase.All.TryGetValue(CharacterId, out _data))
            {
                _stats = _data.BaseStats.Clone();
                if (_sprite != null && ResourceLoader.Exists(_data.SpritePath))
                    _sprite.Texture = GD.Load<Texture2D>(_data.SpritePath);
                SetupAnimation();
                FigureReadability.Apply(this, _sprite); // Umriss + gedämpfter Boden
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

        // ─── Skilltree ────────────────────────────────────────────────────

        /// <summary>Boni aus dem Skilltree dieses Charakters (fest für die ganze Runde).</summary>
        public Progression.SkillTreeBonuses Tree { get; private set; } = Progression.SkillTreeBonuses.Empty;

        private bool  _phoenixUsed;   // Phönixglut: einmal pro Runde
        private float _undeadCooldown; // Untot: alle 90 s

        private void LoadSkillTree()
        {
            var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            if (save == null) return;
            Tree = Progression.SkillTreeBonuses.Build(CharacterId, save.GetTreeRanks(CharacterId));
            // Legendäre Waffe: nur, wenn geschmiedet und für diesen Charakter
            var weapon = Legendary.LegendaryCatalog.Weapon(WeaponId);
            if (weapon != null && weapon.CharacterId == CharacterId && save.HasWeapon(weapon.Id))
            {
                Weapon = weapon;
                Tree   = Tree.With(weapon.Bonuses);
            }
            else WeaponId = null;
            // Startattribute: wie Ausrüstung nicht als Level-Punkte speichern (kommen beim Laden neu)
            foreach (var (attr, amount) in Tree.Attributes()) ChangeAttribute(attr, amount);
            _currentHp = _maxHp;
        }

        /// <summary>Schlusssteine, die einen tödlichen Treffer abfangen. true = überlebt.</summary>
        private bool TryCheatDeath()
        {
            if (Tree.Has("ks:phoenixglut") && !_phoenixUsed)
            {
                _phoenixUsed      = true;
                _currentHp        = _maxHp * 0.4f;
                _invulnerableTime = 2f;
                (Abilities?.Trait as Abilities.GlutTrait)?.Eruption(GlobalPosition, 2.5f);
                FloatingText.Spawn(this, GlobalPosition + new Vector2(0, -60), "Phönixglut!", new Color(1f, 0.6f, 0.2f));
                EmitSignal(SignalName.HpChanged, _currentHp, _maxHp);
                return true;
            }
            if (Tree.Has("ks:untot") && _undeadCooldown <= 0f)
            {
                _undeadCooldown   = 90f;
                _currentHp        = 1f;
                _invulnerableTime = 1f;
                (Abilities?.Trait as Abilities.SoulsTrait)?.ForceStorm();
                FloatingText.Spawn(this, GlobalPosition + new Vector2(0, -60), "Untot!", new Color(0.75f, 0.55f, 1f));
                EmitSignal(SignalName.HpChanged, _currentHp, _maxHp);
                return true;
            }
            return false;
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

        // ─── Folgen (Spieler im Menü, während die Zeit weiterläuft) ───────

        private const float FollowStart = 110f; // ab diesem Abstand loslaufen …
        private const float FollowStop  = 70f;  // … und hier wieder stehen bleiben
        private bool _following;

        /// <summary>
        /// Richtung zum nächsten lebenden Mitspieler, der nicht im Menü ist (Länge 0 oder 1).
        /// Gelaufen wird mit normaler Laufgeschwindigkeit; steht der Anführer, bleibt man neben ihm stehen.
        /// </summary>
        private Vector2 FollowLeaderDirection()
        {
            // Im Dorf bleibt man vor seinem Gebäude stehen (jeder kauft unabhängig ein, keine Gefahr)
            if (Villages.Village.IsInside(GlobalPosition)) { _following = false; return Vector2.Zero; }
            Player leader = null; float best = float.MaxValue;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
            {
                if (node is not Player p || p == this || !IsInstanceValid(p) || p.IsDead) continue;
                if (PauseController.IsInMenu(p.PlayerIndex)) continue;
                float d = GlobalPosition.DistanceSquaredTo(p.GlobalPosition);
                if (d < best) { best = d; leader = p; }
            }
            if (leader == null) { _following = false; return Vector2.Zero; }
            Vector2 to = leader.GlobalPosition - GlobalPosition;
            float dist = to.Length();
            if (dist > FollowStart) _following = true;
            else if (dist < FollowStop) _following = false;
            return _following ? to / dist : Vector2.Zero;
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

            UpdateAnimation(dt);
            if (_slowTime > 0f) _slowTime -= dt;
            if (_invulnerableTime > 0f) _invulnerableTime -= dt;
            if (_undeadCooldown > 0f) _undeadCooldown -= dt;

            Vector2 direction = PlayerInputManager.Instance?.GetMovement(PlayerIndex)
                                ?? Input.GetVector("left_p1", "right_p1", "up_p1", "down_p1");
            // Im Menü, während die anderen weiterspielen: dem nächsten freien Mitspieler hinterherlaufen
            if (PauseController.IsInMenu(PlayerIndex)) direction = FollowLeaderDirection();
            else _following = false;

            IsMoving = direction != Vector2.Zero;
            if (IsMoving)
                LastMoveDirection = direction.Normalized();

            // Rechter Stick zielt; losgelassen gilt wieder die Laufrichtung
            _aim = PlayerInputManager.Instance?.GetAim(PlayerIndex) ?? Vector2.Zero;

            if (_sprite != null)
            {
                // Beim Zielen schaut die Figur in Zielrichtung, sonst in Laufrichtung
                float faceX = _aim != Vector2.Zero ? _aim.X : direction.X;
                if (faceX > 0)      _sprite.FlipH = false;
                else if (faceX < 0) _sprite.FlipH = true;
            }

            if (_dashTimeLeft > 0f)
            {
                _dashTimeLeft -= dt;
                Velocity = _dashVelocity;
            }
            else
            {
                Velocity = direction * _baseMoveSpeed * _moveSpeedMultiplier * (Abilities?.MoveSpeedMultiplier ?? 1f) * SlowFactor
                         * Terrain.Elevation.SlopeFactor(GlobalPosition, direction) + ExternalPull;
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
        public void TakeDamage(float damage, EnemyBase attacker) => TakeDamage(damage, attacker, false);

        /// <summary>
        /// Schaden; <paramref name="ignoreReduction"/> umgeht Rüstung und Schadensminderung (z. B. der Sturmangriff
        /// des Kryptalords, der einen festen Anteil des Lebens nimmt). Ausweichen schützt weiterhin.
        /// </summary>
        public void TakeDamage(float damage, EnemyBase attacker, bool ignoreReduction)
        {
            if (IsDead || _invulnerableTime > 0f) return;
            if (Villages.Village.IsInside(GlobalPosition)) return; // Ruhezone: im Dorf kein Schaden

            // Beweglichkeit: Chance, dem Treffer ganz auszuweichen (zusätzlich zu Fähigkeiten wie dem Böenschild)
            if (_stats.DodgeChance > 0f && GD.Randf() < _stats.DodgeChance)
            {
                FloatingText.Spawn(this, GlobalPosition, "Ausgewichen", new Color("D6EDEE"));
                return;
            }

            bool dodged = false;
            Abilities?.ModifyIncomingDamage(ref damage, attacker, out dodged);
            if (dodged || damage <= 0f) return;

            float reduction = ignoreReduction ? 0f : Mathf.Min(0.75f, _stats.DamageReduction + (Abilities?.DamageReductionBonus ?? 0f) + Tree.Get("g:dr"));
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
            _hitAnim = 0.2f;

            // Nur das eigene Gamepad vibriert – stärker bei großem Treffer, kräftig beim Tod
            float k = Mathf.Clamp(damage / Mathf.Max(1f, _maxHp) * 5f, 0.25f, 1f);
            if (_currentHp <= 0f) PlayerInputManager.Instance?.Rumble(PlayerIndex, 1f, 1f, 0.5f);
            else                  PlayerInputManager.Instance?.Rumble(PlayerIndex, 0.5f * k, 0.6f * k, 0.1f + 0.12f * k);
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
        // Durch Level-Ups vergebene Attributpunkte (für den Spielstand)
        private readonly System.Collections.Generic.Dictionary<StatAttribute, int> _attributePoints = new();

        public void AddAttribute(StatAttribute attribute, int amount)
        {
            _attributePoints.TryGetValue(attribute, out int had);
            _attributePoints[attribute] = had + amount;
            ChangeAttribute(attribute, amount);
        }

        /// <summary>
        /// Attributbonus von Ausrüstung (negativ beim Ablegen). Wird nicht als Level-Up-Punkt
        /// gespeichert – die Ausrüstung bringt ihn beim Laden selbst wieder mit.
        /// </summary>
        public void ApplyItemBonus(StatAttribute attribute, int amount)
        {
            if (amount != 0) ChangeAttribute(attribute, amount);
        }

        /// <summary>Level-Up-Upgrade (Schaden, Fläche, Abklingzeit, Tempo, Geschosse) anwenden.</summary>
        public void AddUpgrade(UpgradeStat stat, float amount) => ChangeStats(() => _stats.AddUpgrade(stat, amount));

        private void ChangeAttribute(StatAttribute attribute, int amount) => ChangeStats(() => _stats.Add(attribute, amount));

        /// <summary>Werte ändern und abgeleitete Werte (LP, Tempo, Regeneration) nachziehen.</summary>
        private void ChangeStats(System.Action change)
        {
            float oldMax = _stats.MaxHp, oldSpeed = _stats.MoveSpeed, oldRegen = _stats.HpRegen;
            change();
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
            if (TryCheatDeath()) return;

            // Nach dem Sieg über den Endboss zählt ein Tod nicht mehr: kein Extraleben wird verbraucht,
            // niemand kehrt ins Grab der Helden zurück – die Figur fällt nur bis zur Wiederbelebung.
            if (GameWorld.Instance?.RunWon == true) { EnterDeadState(); return; }

            // Nebencharaktere verbrauchen zuerst ein Extraleben (Lore). Die Hauptfigur hat keine.
            var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            if (save != null && save.ConsumeExtraLife(CharacterId))
            {
                _currentHp        = _maxHp * 0.5f;
                _invulnerableTime = 2f;
                EmitSignal(SignalName.HpChanged, _currentHp, _maxHp);
                return;
            }

            EnterDeadState();
        }

        private void EnterDeadState()
        {
            IsDead          = true;
            Velocity        = Vector2.Zero;
            _dashTimeLeft   = 0f;
            _reviveProgress = 0f;
            if (_sprite != null)
                _sprite.Modulate = new Color(0.8f, 0.9f, 1f, 0.35f); // geisterhaft
            QueueRedraw();
            EmitSignal(SignalName.PlayerDied);
        }

        // ─── Spielstand ───────────────────────────────────────────────────

        /// <summary>Zustand dieses Spielers für den Spielstand (SessionSave).</summary>
        public Godot.Collections.Dictionary CaptureState()
        {
            var attributes = new Godot.Collections.Dictionary();
            foreach (var (attr, points) in _attributePoints) attributes[((int)attr).ToString()] = points;

            var abilities = new Godot.Collections.Array();
            if (Abilities != null)
                for (int i = 0; i < AbilityManager.SlotCount; i++)
                    if (Abilities.Slots[i] is { } a)
                        abilities.Add(new Godot.Collections.Dictionary
                        {
                            ["slot"] = i, ["id"] = a.Id, ["level"] = a.Level, ["mastery"] = a.Mastery,
                        });

            return new Godot.Collections.Dictionary
            {
                ["index"]      = PlayerIndex,
                ["damage"]     = Damage.Capture(),
                ["character"]  = CharacterId,
                ["variant"]    = VariantIndex,
                ["weapon"]     = WeaponId ?? "",
                ["x"]          = GlobalPosition.X,
                ["y"]          = GlobalPosition.Y,
                ["hp"]         = _currentHp,
                ["dead"]       = IsDead,
                ["attributes"] = attributes,
                ["upgrades"]   = CaptureUpgrades(),
                ["abilities"]  = abilities,
                ["equipment"]  = SetManager?.CaptureState() ?? new Godot.Collections.Dictionary(),
                ["phoenixUsed"] = _phoenixUsed,
            };
        }

        private Godot.Collections.Dictionary CaptureUpgrades()
        {
            var d = new Godot.Collections.Dictionary();
            foreach (var s in LevelUpgrades.All)
                if (_stats.UpgradeTotal(s) != 0f) d[((int)s).ToString()] = _stats.UpgradeTotal(s);
            return d;
        }

        /// <summary>Gespeicherten Zustand anwenden (nach _Ready, Position setzt GameWorld).</summary>
        public void RestoreState(Godot.Collections.Dictionary d)
        {
            // Attribute über den normalen Weg (Werte, LP-Maximum, Tempo, Regeneration)
            foreach (var (key, value) in SessionSave.Dict(d, "attributes"))
                if (int.TryParse(key.AsString(), out int attr) && System.Enum.IsDefined(typeof(StatAttribute), attr))
                    AddAttribute((StatAttribute)attr, (int)value.AsDouble());
            // Level-Up-Upgrades (Summen je Wert)
            foreach (var (key, value) in SessionSave.Dict(d, "upgrades"))
                if (int.TryParse(key.AsString(), out int up) && System.Enum.IsDefined(typeof(UpgradeStat), up))
                    AddUpgrade((UpgradeStat)up, (float)value.AsDouble());

            var slots = new System.Collections.Generic.List<(int Slot, string Id, int Level, int Mastery)>();
            foreach (var v in SessionSave.Arr(d, "abilities"))
            {
                var a = v.AsGodotDictionary();
                slots.Add((SessionSave.Int(a, "slot"), SessionSave.Str(a, "id"),
                           SessionSave.Int(a, "level", 1), SessionSave.Int(a, "mastery")));
            }
            if (slots.Count > 0) Abilities?.RestoreSlots(slots);

            if (SetManager != null && d.ContainsKey("equipment"))
                SetManager.RestoreState(SessionSave.Dict(d, "equipment"));
            else if (SetManager != null)
            {
                // Spielstand von vor dem 8-Platz-Inventar: nur Set-Teile
                var worn = new System.Collections.Generic.List<(Equipment.EquipmentSlot, string)>();
                foreach (var (key, value) in SessionSave.Dict(d, "worn"))
                    if (int.TryParse(key.AsString(), out int slot))
                        worn.Add(((Equipment.EquipmentSlot)slot, value.AsString()));
                var bag = new System.Collections.Generic.List<(Equipment.EquipmentSlot, string)>();
                foreach (var v in SessionSave.Arr(d, "bag"))
                {
                    var b = v.AsGodotDictionary();
                    bag.Add(((Equipment.EquipmentSlot)SessionSave.Int(b, "slot"), SessionSave.Str(b, "set")));
                }
                SetManager.RestoreLegacy(worn, bag);
            }

            _phoenixUsed = SessionSave.Bool(d, "phoenixUsed");
            Damage.Restore(SessionSave.Dict(d, "damage"));

            // LP zuletzt (Attribute haben das Maximum verändert)
            if (SessionSave.Bool(d, "dead"))
            {
                _currentHp = 0f;
                EnterDeadState();
            }
            else
            {
                _currentHp = Mathf.Clamp(SessionSave.Float(d, "hp", _maxHp), 1f, _maxHp);
            }
            EmitSignal(SignalName.HpChanged, _currentHp, _maxHp);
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
            // Quellherz: Überheilung wird zu Schild
            float overflow = _currentHp + amount - _maxHp;
            if (overflow > 0f && Tree.Has("ks:quellherz")) AddShield(overflow, _maxHp * 0.3f);
            _currentHp = Mathf.Min(_maxHp, _currentHp + amount);
            EmitSignal(SignalName.HpChanged, _currentHp, _maxHp);
        }

        /// <summary>Für eine Weile keinen Schaden nehmen (z. B. beim Ausweichen).</summary>
        public void GrantInvulnerability(float seconds) => _invulnerableTime = Mathf.Max(_invulnerableTime, seconds);

        private Color? _dodgeTint;
        /// <summary>Färbung während eines Ausweich-Moves (Stein, Schatten); null = normal.</summary>
        public void SetDodgeTint(Color? tint)
        {
            _dodgeTint = tint;
            if (!IsDead) ApplyAliveTint();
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
                _sprite.Modulate = _dodgeTint ?? CharacterData.GetVariantTint(VariantIndex);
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
