using Godot;
using System.Collections.Generic;
using SurvivorGame.Characters;
using SurvivorGame.Combat;
using SurvivorGame.Core;
using SurvivorGame.UI;
using SurvivorGame.Villages;

namespace SurvivorGame.Tombs
{
    /// <summary>
    /// Grab der Helden: ein rechteckiger, eingezäunter Friedhof mit einer Krypta im Norden.
    ///
    /// ABLAUF
    ///   Bereit/Bann  In den vier Ecken stehen Bannstelen (<see cref="BanStele"/>); jede ist über einen dunklen
    ///                Strahl mit einem Siegel der Krypta verbunden. Steht ein Spieler in einem Bannkreis, erhebt
    ///                sich jede Sekunde ein Untoter. Die Lebensenergie besiegter Untoter fliegt als rotes Licht
    ///                (<see cref="LifeOrb"/>) zu ihrem Kreis. Nach <see cref="BanStele.Capacity"/> Lichtern
    ///                explodiert er, die Stele zerbirst, der Strahl reißt ab.
    ///   Tor          Sind alle vier Stelen gefallen, kippt die Kryptatür nach vorn auf den Boden.
    ///   Kryptalord   Aus der Krypta tritt der Kryptalord (<see cref="CryptLordEnemy"/>). Besiegt, kann er Beute
    ///                aus dem Pool der legendären Bosse fallen lassen.
    ///   Offen        Mit der Aktiv-Taste an der Tür öffnet man die Krypta: Held, Bruchstück oder Gabe.
    ///
    /// Die Farbe des Lichts im Türspalt verrät das Element des Helden im Grab.
    /// </summary>
    public partial class TombSite : Node2D
    {
        public enum TombState { Ready, Trial, Gate, Lord, Cleared, Opened }

        [Export] public float InteractRadius { get; set; } = 110f;
        [Export] public int   EmptyTombGold  { get; set; } = 150;
        [Export] public int   UndeadCapBase  { get; set; } = 45;
        [Export] public int   UndeadCapPerExtraPlayer { get; set; } = 15;
        [Export] public float SpawnInterval  { get; set; } = 0.4f;   // je besetztem Bannkreis

        /// <summary>Halbe Größe der Grabfläche.</summary>
        public static readonly Vector2 HalfSize  = new(700f, 500f);
        /// <summary>Fußpunkt der Krypta relativ zur Mitte.</summary>
        public static readonly Vector2 CryptFoot = new(0f, -330f);

        /// <summary>Charakter im Grab (null = alle frei, das Grab enthält eine Gabe).</summary>
        public string CharacterId { get; set; }

        /// <summary>Grab eines bereits befreiten Helden: enthält das Griff-Bruchstück seiner legendären Waffe (sonst null).</summary>
        public string FragmentId { get; set; }

        [Signal] public delegate void AnnouncementEventHandler(string text, float seconds);

        public TombState State     { get; private set; } = TombState.Ready;
        public bool      IsFinished => State == TombState.Opened;
        public Color     RuneColor  { get; private set; } = ObeliskCyan;
        public IReadOnlyList<BanStele> Steles => _steles;

        /// <summary>Die Aktiv-Taste gehört dem Grab nur, wenn die Krypta geöffnet werden kann.</summary>
        public bool WantsActiveKey => State == TombState.Cleared;

        public static readonly Color ObeliskCyan = new("#00CFDF");

        private static readonly PackedScene SchlurferScene = GD.Load<PackedScene>("res://Scenes/World/Enemies/Grabschlurfer.tscn");
        private static readonly PackedScene GerippeScene   = GD.Load<PackedScene>("res://Scenes/World/Enemies/Gerippe.tscn");
        private static readonly PackedScene LordScene      = GD.Load<PackedScene>("res://Scenes/World/Enemies/Kryptalord.tscn");

        // Stelen in den Ecken und die Siegel an der Krypta (relativ zum Kryptafuß, Bildschirm), an denen ihre Strahlen enden
        private static readonly Vector2[] StelePos =
        {
            new(-585f, -365f), new(585f, -365f), new(-585f, 350f), new(585f, 350f),
        };
        private static readonly Vector2[] Sockets =
        {
            new(-120f, -151f), new(120f, -151f), new(-40f, -104f), new(40f, -104f),
        };

        private CharacterData _character;
        private readonly List<Player>   _playersInRange = new();
        private readonly List<BanStele> _steles = new();
        private readonly Dictionary<EnemyBase, BanStele> _undead = new();
        private readonly RandomNumberGenerator _rng = new();

        private Node2D     _objects, _shadows, _seam;
        private Sprite2D   _crypt, _door;
        private Label      _prompt;
        private EnemyBase  _lord;
        private float      _time, _gateTimer;

        public static Color ElementColor(CharacterElement element) => element switch
        {
            CharacterElement.Fire  => new Color("#FF7A2E"),
            CharacterElement.Earth => new Color("#D0A060"),
            CharacterElement.Water => new Color("#4FB4FF"),
            CharacterElement.Wind  => new Color("#A8F0D0"),
            CharacterElement.Death => new Color("#B07CFF"),
            _                      => ObeliskCyan,
        };

        private Vector2 DoorFootLocal => CryptFoot + new Vector2(0, -19f);

        // ─── Aufbau ───────────────────────────────────────────────────────

        public override void _Ready()
        {
            AddToGroup("hero_tomb");
            _rng.Seed = (ulong)GlobalPosition.GetHashCode();

            if (CharacterId != null && CharacterDatabase.All.TryGetValue(CharacterId, out _character))
                RuneColor = ElementColor(_character.Element);
            else if (Legendary.LegendaryCatalog.Fragment(FragmentId) is { } frag
                     && CharacterDatabase.All.TryGetValue(frag.Weapon.CharacterId, out var owner))
                RuneColor = ElementColor(owner.Element);

            uint seed = (uint)Mathf.Abs(Mathf.RoundToInt(GlobalPosition.X * 0.37f + GlobalPosition.Y * 1.91f));

            _shadows = new Node2D { Name = "Shadows", ZIndex = -7, ZAsRelative = false };
            _shadows.AddChild(new BackBufferCopy { CopyMode = BackBufferCopy.CopyModeEnum.Viewport });
            AddChild(_shadows);

            _objects = new Node2D { Name = $"Graveyard_{Name}", YSortEnabled = true };
            GameWorld.Instance?.Entities?.AddChild(_objects);
            if (_objects.GetParent() == null) AddChild(_objects);
            _objects.GlobalPosition = GlobalPosition;

            var solid = new StaticBody2D { Name = "Solid", CollisionLayer = WorldArt.WorldArtLayer.SolidLayer, CollisionMask = 0 };
            AddChild(solid);

            var graves = PlaceGraves(seed);
            AddChild(GraveyardArt.BuildGround(HalfSize, CryptFoot, graves, seed));
            foreach (var g in graves) AddSolid(solid, g, new Vector2(28f, 12f));   // Grabsteine (der Hügel davor ist begehbar)
            BuildFence(solid);
            BuildCrypt(solid);

            for (int i = 0; i < StelePos.Length; i++)
            {
                var stele = new BanStele { Name = $"Stele{i}", Position = StelePos[i] - new Vector2(0, VillageArt.SortLift) };
                _objects.AddChild(stele);
                stele.BeamTarget = GlobalPosition + CryptFoot + Sockets[i];
                stele.Build(solid, _shadows);
                stele.Shattered += OnSteleShattered;
                _steles.Add(stele);
            }

            var area = new Area2D { CollisionLayer = 16, CollisionMask = 1, Monitorable = false, Name = "Interaction", Position = CryptFoot + new Vector2(0, 40f) };
            area.AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = InteractRadius } });
            area.BodyEntered += OnBodyEntered;
            area.BodyExited  += OnBodyExited;
            AddChild(area);

            _prompt = MakeLabel(CryptFoot + new Vector2(-110, -150), 12);
            _prompt.Visible = false;
            AddChild(_prompt);

            var name = MakeLabel(new Vector2(-110, HalfSize.Y + 16f), 11);
            name.Text = "Grab der Helden";
            name.Modulate = RuneColor.Lerp(Colors.White, 0.4f);
            AddChild(name);
        }

        public override void _ExitTree()
        {
            foreach (var p in _playersInRange)
                if (IsInstanceValid(p) && p.NearbyTomb == this) p.NearbyTomb = null;
            if (IsInstanceValid(_objects) && _objects.GetParent() != this) _objects.QueueFree();
        }

        private List<Vector2> PlaceGraves(uint seed)
        {
            var list = new List<Vector2>();
            float[] rows = { -190f, -70f, 50f, 170f, 290f };
            foreach (float y in rows)
                for (float x = -500f; x <= 500f; x += 100f)
                {
                    if (Mathf.Abs(x) < 80f) continue;                                      // Weg
                    var p = new Vector2(x + (VillageArt.Hash((int)x, (int)y, seed) - 0.5f) * 30f,
                                        y + (VillageArt.Hash((int)y, (int)x, seed + 1) - 0.5f) * 18f);
                    if (p.Y < CryptFoot.Y + 90f && Mathf.Abs(p.X) < 240f) continue;        // Kryptavorplatz
                    bool nearStele = false;
                    foreach (var s in StelePos) if (p.DistanceTo(s) < BanStele.CircleRadius + 80f) nearStele = true;
                    if (nearStele || VillageArt.Hash((int)x + 3, (int)y, seed + 2) < 0.18f) continue;   // Lücken
                    list.Add(p);

                    int kind = 1 + (int)(VillageArt.Hash((int)x, (int)y + 5, seed + 3) * 3f);
                    if (World.PlaceArt.GetAlways($"Grave_{Mathf.Clamp(kind, 1, 3)}") is { } def) AddProp(def, p);
                }
            return list;
        }

        /// <summary>Feste Grundfläche (Fußpunkt-Mitte, Größe) – wie bei Häusern um die Körperhöhe angehoben.</summary>
        private static void AddSolid(StaticBody2D solid, Vector2 foot, Vector2 size) =>
            solid.AddChild(new CollisionShape2D
            {
                Shape    = new RectangleShape2D { Size = size },
                Position = foot - new Vector2(0f, VillageArt.CollisionLift - 2f),
            });

        private void BuildFence(StaticBody2D solid)
        {
            // Zaun ist fest: Latten oben und unten (Tor im Süden offen), Pfostenreihen an den Seiten
            for (float x = -HalfSize.X + 32f; x <= HalfSize.X - 32f; x += 64f)
            {
                AddSolid(solid, new Vector2(x, -HalfSize.Y), new Vector2(66f, 12f));
                if (Mathf.Abs(x) > 90f) AddSolid(solid, new Vector2(x, HalfSize.Y), new Vector2(66f, 12f));
            }
            foreach (float sx in new[] { -HalfSize.X, HalfSize.X })
                AddSolid(solid, new Vector2(sx, 0f), new Vector2(14f, HalfSize.Y * 2f + 12f));
            AddSolid(solid, new Vector2(-70f, HalfSize.Y), new Vector2(14f, 12f));               // Torpfosten
            AddSolid(solid, new Vector2(70f, HalfSize.Y), new Vector2(14f, 12f));

            if (World.PlaceArt.GetAlways("Fence_H") is { } rail)
                for (float x = -HalfSize.X + 32f; x <= HalfSize.X - 32f; x += 64f)
                {
                    AddProp(rail, new Vector2(x, -HalfSize.Y));
                    if (Mathf.Abs(x) > 90f) AddProp(rail, new Vector2(x, HalfSize.Y));    // Tor im Süden offen
                }
            if (World.PlaceArt.GetAlways("Fence_Post") is { } post)
            {
                for (float y = -HalfSize.Y; y <= HalfSize.Y; y += 40f)
                {
                    AddProp(post, new Vector2(-HalfSize.X, y));
                    AddProp(post, new Vector2(HalfSize.X, y));
                }
                AddProp(post, new Vector2(-70f, HalfSize.Y));                                // Torpfosten
                AddProp(post, new Vector2(70f, HalfSize.Y));
            }
        }

        private void BuildCrypt(StaticBody2D solid)
        {
            // Grundfläche der Krypta: x −150…150, Tiefe 100 hinter dem Fußpunkt (PlaceGen "crypt")
            float top = CryptFoot.Y - 100f - 18f, bottom = CryptFoot.Y - VillageArt.CollisionLift - 6f;
            solid.AddChild(new CollisionShape2D
            {
                Shape    = new RectangleShape2D { Size = new Vector2(300f, bottom - top) },
                Position = new Vector2(CryptFoot.X, (top + bottom) * 0.5f),
            });

            if (World.PlaceArt.GetAlways("Crypt") is not { } def) return;
            _crypt = AddProp(def, CryptFoot);

            // Kinder der Krypta liegen darüber: Licht im Durchgang, dann die Tür, dann der leuchtende Spalt
            var glow = new Node2D { Name = "DoorLight" };
            glow.Draw += () => DrawDoorLight(glow);
            _crypt.AddChild(glow);

            if (World.PlaceArt.GetAlways("Crypt_Door") is { } door)
            {
                Vector2 bottomLocal = new(0, VillageArt.SortLift - 19f);
                _door = new Sprite2D
                {
                    Texture       = door.Tex,
                    Centered      = false,
                    Position      = bottomLocal,
                    Offset        = new Vector2(-door.Base.X, -door.Base.Y + 19f),
                    TextureFilter = TextureFilterEnum.Nearest,
                };
                _crypt.AddChild(_door);
            }

            _seam = new Node2D { Name = "Seam" };
            _seam.Draw += DrawSeam;
            _crypt.AddChild(_seam);
        }

        private Sprite2D AddProp(VillageDef def, Vector2 at)
        {
            var s = VillageArt.MakeSprite(def, at);
            _objects.AddChild(s);
            if (VillageArt.MakeShadow(def, at) is { } sh) _shadows.AddChild(sh);
            return s;
        }

        // ─── Ablauf ───────────────────────────────────────────────────────

        public override void _Process(double delta)
        {
            float dt = (float)delta;
            _time += dt;

            switch (State)
            {
                case TombState.Ready:
                case TombState.Trial:
                    UpdateSteles(dt);
                    break;
                case TombState.Gate:
                    _gateTimer -= dt;
                    if (_gateTimer <= 0f) SpawnLord();
                    break;
                case TombState.Lord:
                    if (_lord == null || !IsInstanceValid(_lord)) OnLordDefeated(GlobalPosition + CryptFoot + new Vector2(0, 60f));
                    break;
            }

            HandleInput();
            UpdatePrompt();
            _seam?.QueueRedraw();
            _crypt?.GetNodeOrNull<Node2D>("DoorLight")?.QueueRedraw();
        }

        private void UpdateSteles(float dt)
        {
            int living = 0;
            foreach (var _ in LivingPlayers()) living++;
            var stale = new List<EnemyBase>();
            foreach (var e in _undead.Keys) if (!IsInstanceValid(e) || e.IsDead) stale.Add(e);
            foreach (var e in stale) _undead.Remove(e);
            int cap = UndeadCapBase + UndeadCapPerExtraPlayer * Mathf.Max(0, living - 1);

            foreach (var stele in _steles)
            {
                if (stele.Broken) continue;
                bool occupied = false;
                foreach (var p in LivingPlayers())
                    if (stele.Contains(p.GlobalPosition + new Vector2(0, 30f))) { occupied = true; break; }   // an den Füßen messen
                if (!occupied) { stele.SpawnTimer = Mathf.Min(stele.SpawnTimer, 0.4f); continue; }

                if (State == TombState.Ready)
                {
                    State = TombState.Trial;
                    Announce("Der Bannkreis erwacht – die Toten erheben sich!", 4f);
                }
                stele.SpawnTimer -= dt;
                if (stele.SpawnTimer > 0f) continue;
                stele.SpawnTimer = SpawnInterval;
                if (_undead.Count < cap) SpawnUndead(stele);
            }
        }

        private void SpawnUndead(BanStele stele)
        {
            var spawner = GameWorld.Instance?.Spawner;
            if (spawner == null) return;

            Vector2 center = GlobalPosition;
            Vector2 pos = stele.Foot + Vector2.FromAngle(_rng.RandfRange(0f, Mathf.Tau)) * _rng.RandfRange(150f, 260f);
            Vector2 local = pos - center;
            local.X = Mathf.Clamp(local.X, -HalfSize.X + 50f, HalfSize.X - 50f);
            local.Y = Mathf.Clamp(local.Y, -HalfSize.Y + 60f, HalfSize.Y - 40f);
            if (Mathf.Abs(local.X) < 190f && local.Y < CryptFoot.Y + 30f) local.Y = CryptFoot.Y + 30f;   // nicht in der Krypta

            var scene = _rng.Randf() < 0.6f ? SchlurferScene : GerippeScene;
            var e = spawner.SpawnSupport(scene, center + local, en =>
            {
                en.Hunting    = true;
                en.Persistent = true;
            }, ignoreLimit: true);
            if (e == null) return;
            _undead[e] = stele;
            e.EnemyDied += (p, _, _, _) => OnUndeadDied(e, p);
        }

        private void OnUndeadDied(EnemyBase e, Vector2 at)
        {
            _undead.TryGetValue(e, out var home);
            _undead.Remove(e);
            var target = home != null && !home.Broken ? home : NearestIntact(at);
            if (target == null) return;
            var orb = new LifeOrb { Target = target, Retarget = NearestIntact, GlobalPosition = at + new Vector2(0, -10f) };
            GameWorld.AddToWorld(this, orb);
        }

        private BanStele NearestIntact(Vector2 from)
        {
            BanStele best = null; float bestD = float.MaxValue;
            foreach (var s in _steles)
            {
                if (s.Broken) continue;
                float d = s.Foot.DistanceSquaredTo(from);
                if (d < bestD) { bestD = d; best = s; }
            }
            return best;
        }

        private void OnSteleShattered(BanStele stele)
        {
            int broken = 0;
            foreach (var s in _steles) if (s.Broken) broken++;
            if (broken < _steles.Count)
            {
                Announce($"Ein Bannkreis ist gebrochen ({broken}/{_steles.Count}).", 3f);
                return;
            }
            Announce("Alle Banne sind gebrochen – die Krypta öffnet sich …", 4f);
            OpenGate();
        }

        /// <summary>Die Tür kippt um ihre Unterkante nach vorn und schlägt auf den Boden.</summary>
        private void OpenGate()
        {
            State      = TombState.Gate;
            _gateTimer = 1.8f;
            Vector2 doorFoot = GlobalPosition + DoorFootLocal;
            if (_door != null)
            {
                var tw = _door.CreateTween();
                tw.TweenInterval(0.5f);
                tw.TweenProperty(_door, "scale:y", -0.42f, 0.6f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
                tw.TweenCallback(Callable.From(() =>
                {
                    GameWorld.AddToWorld(this, AbilityEffect.Ring(doorFoot + new Vector2(0, 20f), 90f, new Color("6A657D"), 0.45f));
                    GameWorld.AddToWorld(this, AbilityEffect.Ring(doorFoot + new Vector2(0, 20f), 150f, new Color("4E415B"), 0.6f));
                    Sfx.PlayAt(this, "dodge_earth_rise", doorFoot, -2f);
                }));
                tw.TweenProperty(_door, "scale:y", -0.34f, 0.08f).SetEase(Tween.EaseType.Out);   // prallt kurz ab
                tw.TweenProperty(_door, "scale:y", -0.42f, 0.1f).SetEase(Tween.EaseType.In);
            }
        }

        private void SpawnLord()
        {
            State = TombState.Lord;
            Vector2 at = GlobalPosition + CryptFoot + new Vector2(0, 50f);
            var spawner = GameWorld.Instance?.Spawner;
            _lord = spawner?.SpawnSupport(LordScene, at, e =>
            {
                e.Hunting    = true;
                e.Persistent = true;
            }, ignoreLimit: true);
            if (_lord == null) { OnLordDefeated(at); return; }
            _lord.EnemyDied += (p, _, _, _) => OnLordDefeated(p);
            GameWorld.AddToWorld(this, AbilityEffect.Ring(at, 120f, new Color("9B2F9D"), 0.6f));
            Sfx.PlayAt(this, "dodge_shadow", at, 0f);
            DiscoveryBanner.Show("Hüter der Krypta", "Der Kryptalord", new Color("C95BBA"));
        }

        private void OnLordDefeated(Vector2 at)
        {
            if (State != TombState.Lord) return;
            State = TombState.Cleared;
            _lord = null;
            Legendary.LegendaryManager.Instance?.DropBossLoot(at);
            Announce("Der Kryptalord ist gefallen – die Krypta steht offen.", 4f);
        }

        private void HandleInput()
        {
            if (!WantsActiveKey) return;
            var input = PlayerInputManager.Instance;
            if (input == null) return;

            foreach (var p in _playersInRange)
            {
                if (!IsInstanceValid(p) || p.IsDead || (p.NearbyItem != null && IsInstanceValid(p.NearbyItem)) || !input.IsActiveAbilityJustPressed(p.PlayerIndex)) continue;
                OpenCrypt();
                break;
            }
        }

        private void OpenCrypt()
        {
            State = TombState.Opened;
            var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            Vector2 at = GlobalPosition + CryptFoot + new Vector2(0, 50f);

            // Grab eines befreiten Helden: ein Bruchstück seiner Waffe
            if (_character == null && Legendary.LegendaryCatalog.Fragment(FragmentId) is { } fragment)
            {
                Legendary.LegendaryManager.Instance?.Drop(at, fragment.Id);
                Progression.MemoryTracker.Instance?.AwardAll(Progression.MemoryTracker.TombReward, null);
                Announce($"Im Grab ruht ein Bruchstück: {fragment.Name} – Teil von {fragment.Weapon.FullName}.", 6f);
                return;
            }

            if (_character == null)
            {
                var economy = GameWorld.Instance?.Experience;
                economy?.AddGoldToAll(EmptyTombGold);
                if (economy != null) economy.AddExperience(economy.XpRequired - economy.CurrentXp);
                Announce($"Das Grab ist leer – die Helden hinterließen eine Gabe: +{EmptyTombGold} Gold.", 5f);
                return;
            }

            // Sofort speichern, damit die Befreiung auch bei einem Absturz erhalten bleibt
            save?.UnlockCharacter(_character.Id);
            Progression.MemoryTracker.Instance?.AwardAll(Progression.MemoryTracker.TombReward, null);

            string name = _character.DisplayName;
            TombCutscene.Play(this, _character, RuneColor, () =>
                Announce($"{name} ist befreit! Ab jetzt in der Charakterauswahl spielbar.", 5f));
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
                TombState.Ready   => "Versiegelt – die Banne halten die Tür",
                TombState.Trial   => "Versiegelt – die Banne halten die Tür",
                TombState.Cleared => "[Aktiv-Taste] Krypta öffnen",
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
                ZIndex              = 40,
                ZAsRelative         = false,
            };
            label.AddThemeFontSizeOverride("font_size", size);
            label.AddThemeConstantOverride("outline_size", 4);
            label.AddThemeColorOverride("font_outline_color", SurvivorGame.UI.MenuStyle.Outline);
            return label;
        }

        // ─── Zeichnen ─────────────────────────────────────────────────────
        // Koordinaten im Krypta-Sprite: Fußpunkt bei (0, SortLift), Durchgang x −30…30, Fuß-y −105…−19

        private void DrawSeam()
        {
            if (State is not (TombState.Ready or TombState.Trial)) return;
            // Schmaler Lichtspalt zwischen den Flügeln in der Farbe des Helden – das einzige Zeichen von innen
            float pulse = 0.5f + 0.5f * Mathf.Sin(_time * 1.6f);
            float lift  = VillageArt.SortLift;
            _seam.DrawLine(new Vector2(0, lift - 96f), new Vector2(0, lift - 20f), new Color(RuneColor, 0.35f + 0.35f * pulse), 1.5f);
            _seam.DrawCircle(new Vector2(0, lift - 58f), 3f, new Color(RuneColor, 0.15f + 0.2f * pulse));
        }

        private void DrawDoorLight(Node2D canvas)
        {
            if (State is TombState.Ready or TombState.Trial) return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(_time * 2.2f);
            float lift  = VillageArt.SortLift;
            float a = State == TombState.Opened ? 0.05f : 0.06f + 0.05f * pulse;
            // Licht aus der Tiefe: schichtweise von unten nach oben, unten am hellsten
            for (int i = 1; i <= 6; i++)
            {
                float h = 66f * i / 6f;
                canvas.DrawRect(new Rect2(-27f, lift - 20f - h, 54f, h), new Color(RuneColor, a));
            }
            // Lichtschein fällt auf die umgekippte Tür und den Vorplatz
            canvas.DrawRect(new Rect2(-24f, lift - 20f, 48f, 38f), new Color(RuneColor, a * 1.4f));
        }
    }
}
