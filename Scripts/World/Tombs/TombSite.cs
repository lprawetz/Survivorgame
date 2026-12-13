using Godot;
using System.Collections.Generic;
using SurvivorGame.Characters;
using SurvivorGame.Combat;
using SurvivorGame.Core;
using SurvivorGame.UI;

namespace SurvivorGame.Tombs
{
    /// <summary>
    /// Ein erwachtes Grab der Helden: Eingang → Prüfung in einer Runenbarriere → Sarkophag.
    ///
    /// ABLAUF
    ///   Bereit     Spieler drücken am Eingang die Aktiv-Taste. Im Coop müssen alle lebenden
    ///              Spieler in der Nähe stehen.
    ///   Prüfung    „Prüfung der Ausdauer": Eine Barriere (BarrierRadius) hält alle normalen
    ///              Gegner draußen, drinnen erscheinen nur wenige, langsame Grabwächter.
    ///              Steht mindestens ein Spieler im Runenkreis, füllt sich der Fortschritt.
    ///              Draußen schwindet er nur langsam (DecayFactor) – kein harter Reset.
    ///              Verlassen alle Spieler die Barriere, scheitert die Prüfung und das Grab
    ///              versiegelt sich für ResealTime Sekunden.
    ///   Bestanden  Die Wächter zerfallen (mit Beute), der Sarkophag erhebt sich. Die Barriere
    ///              hält noch bis zum Öffnen (höchstens BarrierLingerTime Sekunden).
    ///   Geöffnet   Zwischensequenz (TombCutscene), der Charakter wird freigeschaltet. Danach
    ///              fällt die Barriere mit einer Druckwelle, die gestaute Gegner zurückwirft.
    ///
    /// Die Runenfarbe verrät schon am Eingang das Element des Helden im Grab.
    /// Gezeichnet wird alles im Code (Platzhalter, bis es Grafiken gibt): das Monument hier,
    /// Barriere und Runenkreis auf einem Boden-Node unterhalb der Figuren.
    /// </summary>
    public partial class TombSite : Node2D
    {
        public enum TombState { Ready, Trial, Cleared, Opened, Sealed }

        [Export] public float InteractRadius   { get; set; } = 90f;
        [Export] public float GatherRadius     { get; set; } = 320f;
        [Export] public float BarrierRadius    { get; set; } = 460f;
        [Export] public float CircleRadius     { get; set; } = 120f;
        [Export] public float TrialDuration    { get; set; } = 35f;
        [Export] public float DecayFactor      { get; set; } = 0.35f;
        [Export] public float GuardianInterval { get; set; } = 2.6f;
        [Export] public int   GuardiansBase    { get; set; } = 4;
        [Export] public int   GuardiansPerExtraPlayer { get; set; } = 2;
        [Export] public float ResealTime       { get; set; } = 120f;
        [Export] public int   EmptyTombGold    { get; set; } = 150;
        [Export] public float BarrierLingerTime { get; set; } = 20f; // s nach bestandener Prüfung

        /// <summary>Charakter im Grab (null = alle frei, das Grab enthält eine Gabe).</summary>
        public string CharacterId { get; set; }

        /// <summary>Grab eines bereits befreiten Helden: enthält das Griff-Bruchstück seiner legendären Waffe (sonst null).</summary>
        public string FragmentId { get; set; }

        [Signal] public delegate void AnnouncementEventHandler(string text, float seconds);

        public TombState State    { get; private set; } = TombState.Ready;
        public float     Progress => TrialDuration > 0f ? Mathf.Clamp(_progress / TrialDuration, 0f, 1f) : 0f;
        public bool      IsFinished => State == TombState.Opened;
        public Color     RuneColor  { get; private set; } = ObeliskCyan;

        /// <summary>Die Aktiv-Taste gehört dem Grab nur, wenn es gerade etwas zu tun gibt.</summary>
        public bool WantsActiveKey => State is TombState.Ready or TombState.Cleared;

        public static readonly Color ObeliskCyan = new("#00CFDF");

        private CharacterData _character;
        private readonly List<Player>       _playersInRange = new();
        private readonly HashSet<EnemyBase> _guardians      = new();

        private Node2D _ground;
        private Label  _prompt;
        private float  _progress;
        private float  _guardianTimer;
        private float  _sealTimer;
        private float  _time;
        private float  _rise;          // Sarkophag 0 → 1
        private bool   _circleOccupied;
        private bool   _barrierUp;     // steht von Prüfungsbeginn bis nach dem Öffnen des Sarkophags
        private float  _barrierTimer;

        public static Color ElementColor(CharacterElement element) => element switch
        {
            CharacterElement.Fire  => new Color("#FF7A2E"),
            CharacterElement.Earth => new Color("#D0A060"),
            CharacterElement.Water => new Color("#4FB4FF"),
            CharacterElement.Wind  => new Color("#A8F0D0"),
            CharacterElement.Death => new Color("#B07CFF"),
            _                      => ObeliskCyan,
        };

        public override void _Ready()
        {
            AddToGroup("hero_tomb");

            if (CharacterId != null && CharacterDatabase.All.TryGetValue(CharacterId, out _character))
                RuneColor = ElementColor(_character.Element);
            else if (Legendary.LegendaryCatalog.Fragment(FragmentId) is { } frag
                     && CharacterDatabase.All.TryGetValue(frag.Weapon.CharacterId, out var owner))
                RuneColor = ElementColor(owner.Element);

            // Boden-Ebene (unter den Figuren): Barriere, Runenkreis, Fortschritt
            _ground = new Node2D { ZIndex = -5, Name = "Ground" };
            _ground.Draw += DrawGround;
            AddChild(_ground);

            var area = new Area2D { CollisionLayer = 16, CollisionMask = 1, Monitorable = false, Name = "Interaction" };
            area.AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = InteractRadius } });
            area.BodyEntered += OnBodyEntered;
            area.BodyExited  += OnBodyExited;
            AddChild(area);

            _prompt = MakeLabel(new Vector2(-110, -104), 12);
            _prompt.Visible = false;
            AddChild(_prompt);

            var name = MakeLabel(new Vector2(-110, 30), 11);
            name.Text = "Grab der Helden";
            name.Modulate = RuneColor.Lerp(Colors.White, 0.4f);
            AddChild(name);
        }

        public override void _ExitTree()
        {
            foreach (var p in _playersInRange)
                if (IsInstanceValid(p) && p.NearbyTomb == this) p.NearbyTomb = null;
        }

        // ─── Ablauf ───────────────────────────────────────────────────────

        public override void _Process(double delta)
        {
            float dt = (float)delta;
            _time += dt;

            switch (State)
            {
                case TombState.Sealed:
                    _sealTimer -= dt;
                    if (_sealTimer <= 0f)
                    {
                        State = TombState.Ready;
                        Announce("Das Grab der Helden öffnet sich wieder.", 3f);
                    }
                    break;
                case TombState.Trial:
                    UpdateTrial(dt);
                    break;
                case TombState.Cleared:
                case TombState.Opened:
                    _rise = Mathf.Min(1f, _rise + dt / 1.2f);
                    // Kein Dauer-Schutzraum: Nach der Prüfung verblasst die Barriere von selbst
                    if (State == TombState.Cleared && _barrierUp)
                    {
                        _barrierTimer -= dt;
                        if (_barrierTimer <= 0f)
                        {
                            DropBarrier();
                            Announce("Die Barriere verblasst …", 2.5f);
                        }
                    }
                    break;
            }

            HandleInput();
            UpdatePrompt();
            QueueRedraw();
            _ground.QueueRedraw();
        }

        public override void _PhysicsProcess(double delta)
        {
            if (_barrierUp) EnforceBarrier();
        }

        private void HandleInput()
        {
            if (!WantsActiveKey) return;
            var input = PlayerInputManager.Instance;
            if (input == null) return;

            foreach (var p in _playersInRange)
            {
                if (!IsInstanceValid(p) || p.IsDead || (p.NearbyItem != null && IsInstanceValid(p.NearbyItem)) || !input.IsActiveAbilityJustPressed(p.PlayerIndex)) continue;
                if (State == TombState.Ready) TryStartTrial();
                else if (State == TombState.Cleared) OpenSarcophagus();
                break;
            }
        }

        private void TryStartTrial()
        {
            foreach (var p in LivingPlayers())
                if (p.GlobalPosition.DistanceTo(GlobalPosition) > GatherRadius)
                {
                    Announce("Alle Spieler müssen sich am Grab versammeln.", 2.5f);
                    return;
                }

            State          = TombState.Trial;
            _barrierUp     = true;
            _progress      = 0f;
            _guardianTimer = 1.5f;
            Announce("Prüfung der Ausdauer – halte den Runenkreis!", 4f);
            GameWorld.AddToWorld(this, AbilityEffect.Ring(GlobalPosition, BarrierRadius, RuneColor, 0.6f));
        }

        private void UpdateTrial(float dt)
        {
            _guardians.RemoveWhere(g => !IsInstanceValid(g));

            bool inArena = false;
            _circleOccupied = false;
            int living = 0;
            foreach (var p in LivingPlayers())
            {
                living++;
                float d = p.GlobalPosition.DistanceTo(GlobalPosition);
                if (d <= CircleRadius)       _circleOccupied = true;
                if (d <= BarrierRadius + 40) inArena = true;
            }

            if (living > 0 && !inArena) { FailTrial(); return; }

            _progress = _circleOccupied
                ? _progress + dt
                : Mathf.Max(0f, _progress - dt * DecayFactor);

            if (_progress >= TrialDuration) { CompleteTrial(); return; }

            _guardianTimer -= dt;
            int maxGuardians = GuardiansBase + GuardiansPerExtraPlayer * Mathf.Max(0, living - 1);
            if (_guardianTimer <= 0f && _guardians.Count < maxGuardians)
            {
                _guardianTimer = GuardianInterval;
                SpawnGuardian();
            }
        }

        private void SpawnGuardian()
        {
            var spawner = GameWorld.Instance?.Spawner;
            if (spawner == null) return;

            float   angle = (float)GD.RandRange(0.0, Mathf.Tau);
            Vector2 pos   = GlobalPosition + Vector2.FromAngle(angle) * (BarrierRadius - 40f);
            Color   tint  = new Color(0.55f, 0.55f, 0.6f).Lerp(RuneColor, 0.35f);

            // Grabwächter: zäh, aber träge – man kann ihnen im Kreis ausweichen
            var guardian = spawner.SpawnCustom(pos, e =>
            {
                e.ApplyModifiers(hpMul: 1.6f, damageMul: 1f, speedMul: 0.7f, scaleMul: 1.25f, tint: tint);
                e.Hunting = true; // Grabwächter greifen die Prüflinge sofort an
            });
            if (guardian != null) _guardians.Add(guardian);
        }

        private void FailTrial()
        {
            foreach (var g in _guardians)
                if (IsInstanceValid(g)) g.QueueFree();
            _guardians.Clear();

            State      = TombState.Sealed;
            _barrierUp = false;
            _sealTimer = ResealTime;
            _progress  = 0f;
            Announce($"Die Prüfung ist gescheitert – das Grab versiegelt sich für {Mathf.RoundToInt(ResealTime)} Sekunden.", 4f);
        }

        private void CompleteTrial()
        {
            // Wächter zerfallen – mit ihrer normalen Beute
            foreach (var g in new List<EnemyBase>(_guardians))
                if (IsInstanceValid(g)) g.TakeDamage(float.MaxValue);
            _guardians.Clear();

            State         = TombState.Cleared;
            _rise         = 0f;
            _barrierTimer = BarrierLingerTime;
            GameWorld.AddToWorld(this, AbilityEffect.Ring(GlobalPosition, BarrierRadius, RuneColor, 0.8f));
            Announce("Prüfung bestanden! Öffne den Sarkophag.", 4f);
        }

        private void OpenSarcophagus()
        {
            State = TombState.Opened;
            var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");

            // Grab eines befreiten Helden: ein Bruchstück seiner Waffe
            if (_character == null && Legendary.LegendaryCatalog.Fragment(FragmentId) is { } fragment)
            {
                Legendary.LegendaryManager.Instance?.Drop(GlobalPosition + new Vector2(0, 30), fragment.Id);
                Progression.MemoryTracker.Instance?.AwardAll(Progression.MemoryTracker.TombReward, null);
                Announce($"Im Grab ruht ein Bruchstück: {fragment.Name} – Teil von {fragment.Weapon.FullName}.", 6f);
                DropBarrier();
                return;
            }

            if (_character == null)
            {
                var economy = GameWorld.Instance?.Experience;
                economy?.AddGoldToAll(EmptyTombGold);
                if (economy != null) economy.AddExperience(economy.XpRequired - economy.CurrentXp);
                Announce($"Das Grab ist leer – die Helden hinterließen eine Gabe: +{EmptyTombGold} Gold.", 5f);
                DropBarrier();
                return;
            }

            // Sofort speichern, damit die Befreiung auch bei einem Absturz erhalten bleibt
            save?.UnlockCharacter(_character.Id);
            Progression.MemoryTracker.Instance?.AwardAll(Progression.MemoryTracker.TombReward, null);

            string name = _character.DisplayName;
            TombCutscene.Play(this, _character, RuneColor, () =>
            {
                if (IsInstanceValid(this)) DropBarrier();
                Announce($"{name} ist befreit! Ab jetzt in der Charakterauswahl spielbar.", 5f);
            });
        }

        /// <summary>
        /// Die Barriere fällt mit einer Druckwelle: Gegner, die sich draußen gestaut haben,
        /// werden zurückgeschleudert, statt alle gleichzeitig hereinzustürmen.
        /// </summary>
        private void DropBarrier()
        {
            if (!_barrierUp) return;
            _barrierUp = false;
            float reach = BarrierRadius + 260f;
            foreach (Node node in GetTree().GetNodesInGroup("enemy"))
            {
                if (node is not EnemyBase e || !IsInstanceValid(e)) continue;
                Vector2 off = e.GlobalPosition - GlobalPosition;
                if (off.Length() > reach) continue;
                Vector2 dir = off.Length() > 0.01f ? off.Normalized() : Vector2.Right;
                e.ApplyKnockback(dir * 1100f);
                e.ApplySlow(0.5f, 2.5f);
            }
            GameWorld.AddToWorld(this, AbilityEffect.Ring(GlobalPosition, reach, RuneColor, 0.7f));
        }

        // ─── Barriere ─────────────────────────────────────────────────────

        // Normale Gegner bleiben draußen, Wächter drinnen. Positionskorrektur statt Kollision,
        // damit keine Physik-Ebenen geändert werden müssen.
        private void EnforceBarrier()
        {
            Vector2 center = GlobalPosition;
            float outside = BarrierRadius + 18f;
            float inside  = BarrierRadius - 14f;

            foreach (Node node in GetTree().GetNodesInGroup("enemy"))
            {
                if (node is not EnemyBase e || !IsInstanceValid(e)) continue;
                Vector2 off = e.GlobalPosition - center;
                float   d   = off.Length();
                Vector2 dir = d > 0.01f ? off / d : Vector2.Right;

                if (_guardians.Contains(e))
                {
                    if (d > inside) e.GlobalPosition = center + dir * inside;
                }
                else if (d < outside)
                {
                    e.GlobalPosition = center + dir * outside;
                }
            }
        }

        // ─── Interaktion ──────────────────────────────────────────────────

        private void OnBodyEntered(Node2D body)
        {
            if (body is not Player p) return;
            if (!_playersInRange.Contains(p)) _playersInRange.Add(p);
            p.NearbyTomb = this;
        }

        private void OnBodyExited(Node2D body)
        {
            if (body is not Player p) return;
            _playersInRange.Remove(p);
            if (p.NearbyTomb == this) p.NearbyTomb = null;
        }

        private void UpdatePrompt()
        {
            string text = State switch
            {
                TombState.Ready   => "[Aktiv-Taste] Prüfung beginnen",
                TombState.Cleared => "[Aktiv-Taste] Sarkophag öffnen",
                TombState.Sealed  => $"Versiegelt – {Mathf.CeilToInt(_sealTimer)} s",
                _                 => "",
            };
            _prompt.Text    = text;
            _prompt.Visible = text != "" && _playersInRange.Count > 0;
        }

        private IEnumerable<Player> LivingPlayers()
        {
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && IsInstanceValid(p) && !p.IsDead)
                    yield return p;
        }

        private void Announce(string text, float seconds) =>
            EmitSignal(SignalName.Announcement, text, seconds);

        private static Label MakeLabel(Vector2 position, int size)
        {
            var label = new Label
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Position            = position,
                Size                = new Vector2(220, 20),
            };
            label.AddThemeFontSizeOverride("font_size", size);
            label.AddThemeConstantOverride("outline_size", 4);
            label.AddThemeColorOverride("font_outline_color", SurvivorGame.UI.MenuStyle.Outline);
            return label;
        }

        // ─── Zeichnen ─────────────────────────────────────────────────────

        private void DrawGround()
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(_time * 2.5f);
            Color rune  = State == TombState.Sealed ? new Color(0.5f, 0.5f, 0.55f) : RuneColor;

            if (_barrierUp)
            {
                // Barriere: zarte Füllung, pulsierender Rand, wandernde Runenzeichen
                _ground.DrawCircle(Vector2.Zero, BarrierRadius, new Color(rune, 0.05f));
                _ground.DrawArc(Vector2.Zero, BarrierRadius, 0f, Mathf.Tau, 128, new Color(rune, 0.55f + 0.35f * pulse), 4f);
                for (int i = 0; i < 24; i++)
                {
                    float a = Mathf.Tau * i / 24f + _time * 0.15f;
                    Vector2 p = Vector2.FromAngle(a) * BarrierRadius;
                    _ground.DrawRect(new Rect2(p - new Vector2(4, 4), new Vector2(8, 8)), new Color(rune, 0.8f));
                }
            }

            // Runenkreis
            float fill = State == TombState.Trial ? (_circleOccupied ? 0.22f : 0.08f) : 0.06f;
            _ground.DrawCircle(Vector2.Zero, CircleRadius, new Color(rune, fill));
            _ground.DrawArc(Vector2.Zero, CircleRadius, 0f, Mathf.Tau, 64, new Color(rune, 0.45f + 0.3f * pulse), 2f);
            _ground.DrawArc(Vector2.Zero, CircleRadius - 10f, 0f, Mathf.Tau, 64, new Color(rune, 0.25f), 1f);
            for (int i = 0; i < 8; i++)
            {
                float a = Mathf.Tau * i / 8f - _time * 0.3f;
                _ground.DrawCircle(Vector2.FromAngle(a) * (CircleRadius - 5f), 3f, new Color(rune, 0.7f));
            }

            // Fortschritt als Bogen um den Kreis
            if (State == TombState.Trial && _progress > 0f)
            {
                float start = -Mathf.Pi / 2f;
                _ground.DrawArc(Vector2.Zero, CircleRadius + 10f, start, start + Mathf.Tau * Progress,
                    64, new Color(rune.Lerp(Colors.White, 0.3f), 0.95f), 8f);
            }
        }

        public override void _Draw()
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(_time * 3f);
            Color stone = new(0.42f, 0.43f, 0.46f);
            Color dark  = new(0.18f, 0.19f, 0.22f);
            Color rune  = State == TombState.Sealed ? new Color(0.5f, 0.5f, 0.55f) : RuneColor;

            // Torbogen
            DrawRect(new Rect2(-24, -54, 48, 72), new Color(0.05f, 0.06f, 0.08f));                // Durchgang
            if (State == TombState.Trial)
                DrawRect(new Rect2(-24, -54, 48, 72), new Color(rune, 0.25f + 0.25f * pulse));
            DrawRect(new Rect2(-38, -60, 14, 78), stone);
            DrawRect(new Rect2(24, -60, 14, 78), stone);
            DrawRect(new Rect2(-44, -74, 88, 16), stone);
            DrawRect(new Rect2(-44, -74, 88, 16), dark, false, 2f);

            Color glow = new(rune, 0.55f + 0.45f * pulse);
            for (int i = 0; i < 3; i++)
            {
                DrawRune(new Vector2(-31, -44 + i * 20), glow);
                DrawRune(new Vector2(31, -44 + i * 20), glow);
            }
            DrawRune(new Vector2(0, -66), glow);

            if (State is TombState.Cleared or TombState.Opened)
                DrawSarcophagus(rune, pulse);
        }

        private void DrawRune(Vector2 at, Color color)
        {
            DrawColoredPolygon(new[] { at + new Vector2(0, -5), at + new Vector2(4, 0), at + new Vector2(0, 5), at + new Vector2(-4, 0) }, color);
        }

        private void DrawSarcophagus(Color rune, float pulse)
        {
            float   t      = Mathf.SmoothStep(0f, 1f, _rise);
            Vector2 offset = new(0, 34 + (1f - t) * 18f);
            Color   stone  = new(0.5f, 0.5f, 0.54f, t);
            Color   edge   = new(0.2f, 0.2f, 0.24f, t);

            DrawSetTransform(offset, 0f, Vector2.One);
            DrawRect(new Rect2(-30, -12, 60, 30), stone);
            DrawRect(new Rect2(-30, -12, 60, 30), edge, false, 2f);

            if (State == TombState.Cleared)
            {
                // Geschlossener Deckel mit leuchtender Runenlinie
                DrawRect(new Rect2(-33, -20, 66, 10), stone);
                DrawLine(new Vector2(-22, -15), new Vector2(22, -15), new Color(rune, (0.5f + 0.5f * pulse) * t), 3f);
                DrawCircle(new Vector2(0, -15), 4f, new Color(rune, t));
            }
            else
            {
                // Geöffnet: Deckel verschoben, schwaches Restleuchten
                DrawSetTransform(offset + new Vector2(26, -22), 0.35f, Vector2.One);
                DrawRect(new Rect2(-33, -5, 66, 10), stone);
                DrawSetTransform(offset, 0f, Vector2.One);
                DrawRect(new Rect2(-26, -10, 52, 6), new Color(rune, 0.35f * t));
            }
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
    }
}
