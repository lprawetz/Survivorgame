using Godot;
using System.Collections.Generic;
using SurvivorGame.Villages;

namespace SurvivorGame.Combat
{
    /// <summary>Art des Händlerlagers – richtet sich nach der Umgebung, in der der Händler auftaucht.</summary>
    public enum CampStyle { Wagen, Wueste, Wald, Frost, Sumpf, Berg }

    /// <summary>
    /// Händlerlager in der Welt (Grafik: Tools/WorldArt/CampGen.cs → Assets/World/Camps).
    /// Der Händler steht im Ursprung hinter seinem Tisch, dahinter Zelt, Wagen oder Sonnensegel,
    /// daneben ein Reit- oder Lasttier, Feuer, Laterne und Waren.
    ///
    /// Kleine Bewegungen: Tiere schlagen mit dem Schweif und grasen, der Händler atmet und winkt,
    /// wenn jemand herankommt, Flammen flackern (mit Lichtschein, Funken und Rauch), Fähnchen wehen,
    /// Laternen pendeln, im Kessel blubbert es.
    ///
    /// Die Teile sind Kinder dieses Knotens; der Händler (Merchant) ist y-sortiert, daher laufen
    /// Figuren vor und hinter den Teilen. Bauten, Tiere und Requisiten sind fest (SolidLayer).
    /// </summary>
    public partial class MerchantCamp : Node2D
    {
        private const string Dir = "res://Assets/World/Camps/";
        private static Dictionary<string, VillageDef> _defs;

        public static bool Available { get { Load(); return _defs.Count > 0; } }

        private static void Load() => _defs ??= VillageArt.LoadSet(Dir, "camps.json");

        /// <summary>Lager-Sprite oder, falls es keins gibt, ein Dorf-Requisit (Fass, Kisten, Holzstapel …).</summary>
        internal static VillageDef Def(string name)
        {
            Load();
            return _defs.TryGetValue(name, out var d) ? d : VillageArt.Get(name);
        }

        public static CampStyle StyleFor(BiomeType biome) => biome switch
        {
            BiomeType.Desert                                                     => CampStyle.Wueste,
            BiomeType.Forest                                                     => CampStyle.Wald,
            BiomeType.IceWaste or BiomeType.IceMountain or BiomeType.FrostCoast
                or BiomeType.GlacierShore or BiomeType.FrozenWater
                or BiomeType.AshSnowSlope                                        => CampStyle.Frost,
            BiomeType.Swamp or BiomeType.WetMeadow or BiomeType.Island
                or BiomeType.Water                                               => CampStyle.Sumpf,
            BiomeType.Mountains or BiomeType.Volcano or BiomeType.ScarredSlope
                or BiomeType.AshPlain                                            => CampStyle.Berg,
            _                                                                    => CampStyle.Wagen,   // Wiese, Hochweide, Steppen …
        };

        public CampStyle Style { get; set; }
        public uint      Seed  { get; set; }

        /// <summary>Wie weit das Lager über den Ursprung hinausreicht (Lichtung, Sichtbarkeit).</summary>
        public static readonly Rect2 Bounds = new(-250, -200, 500, 290);

        // ─── Bewegte Teile ────────────────────────────────────────────────

        private enum Motion { Loop, Swing, Animal, Trader }

        private sealed class Anim
        {
            public Sprite2D Sprite;
            public Motion   Kind;
            public float    Fps, Time, Wait;
            public int[]    Sequence;     // laufende Bildfolge (Tier/Händler), null = Ruhe
            public int      Step;
            public bool     Grazing;
            public float    GrazeLeft;
        }

        private readonly List<Anim> _anims = new();
        private readonly List<(Sprite2D Glow, float Base, float Phase)> _glows = new();
        private Anim _trader;
        private float _time, _lastGreet = -100f;
        private readonly RandomNumberGenerator _rng = new();
        private Node2D _shadows;
        private StaticBody2D _solid;

        public override void _Ready()
        {
            _rng.Seed = Seed == 0 ? (ulong)GD.Randi() : Seed;
            YSortEnabled = true;

            _shadows = new Node2D { Name = "Shadows", ZIndex = -7, ZAsRelative = false };
            // Frische Bildschirmkopie für den Schatten-Shader: Die automatische Kopie entsteht schon beim
            // ersten Weltgrafik-Schatten (Ebene −8), also bevor der Boden hier gezeichnet ist – ohne diese
            // Kopie lesen die Schatten veralteten Boden (dunkle Rechtecke, fremde Streifen).
            _shadows.AddChild(new BackBufferCopy { CopyMode = BackBufferCopy.CopyModeEnum.Viewport });
            AddChild(_shadows);
            _solid = new StaticBody2D { Name = "Solid", CollisionLayer = WorldArt.WorldArtLayer.SolidLayer, CollisionMask = 0 };
            AddChild(_solid);

            switch (Style)
            {
                case CampStyle.Wueste: BuildWueste(); break;
                case CampStyle.Wald:   BuildWald();   break;
                case CampStyle.Frost:  BuildFrost();  break;
                case CampStyle.Sumpf:  BuildSumpf();  break;
                case CampStyle.Berg:   BuildBerg();   break;
                default:               BuildWagen();  break;
            }
        }


        // ─── Aufbau je Lager ──────────────────────────────────────────────

        private void BuildWagen()
        {
            Part("Wagon", new(-40, -80));
            AnimalAt("Horse_L", new(158, -36));
            Fire("FireBase", new(-160, 26), large: true);
            Part("ArmorStand", new(-84, -14));
            Part("Barrel1", new(52, -20));
            Part("Crates1", new(76, -52));
            Part("Table_0", new(0, 30));
            TraderAt("Trader_wagen");
        }

        private void BuildWueste()
        {
            var canopy = Part("Canopy", new(0, -80));
            foreach (string a in new[] { "flagL", "flagR" }) PennantAt(canopy, a, "Pennant_1");
            AnimalAt("Camel_R", new(-188, -30));
            Fire("FireBase", new(156, 26), large: true);
            Part("Sacks", new(124, -46));
            Part("Barrel2", new(-108, -30));
            Part("Table_4", new(0, 30));
            TraderAt("Trader_wueste");
        }

        private void BuildWald()
        {
            var tent = Part("Tent_Canvas", new(-112, -66));
            PennantAt(tent, "flag", "Pennant_0");
            AnimalAt("Donkey_L", new(146, -38));
            Fire("FireBase", new(-128, 26), large: true);
            Part("Woodpile1", new(-210, -24));
            LanternAt(new(64, -34));
            Part("ArmorStand", new(-44, -30));
            Part("Table_2", new(0, 30));
            TraderAt("Trader_wald");
        }

        private void BuildFrost()
        {
            var yurt = Part("Yurt", new(-118, -82));
            if (yurt.Def.Anchors.TryGetValue("smoke", out var smoke)) Smoke(yurt.Ground + smoke, 0.32f);
            Part("Sled", new(82, -40));
            AnimalAt("Reindeer_L", new(196, -26));
            Fire("FireBase_Snow", new(-140, 30), large: true);
            Part("ArmorStand", new(-36, -34));
            Part("Table_1", new(0, 30));
            TraderAt("Trader_frost");
        }

        private void BuildSumpf()
        {
            Part("LeanTo", new(-54, -72));
            Part("Punt", new(156, -6));
            var pot = Part("Cauldron", new(-170, 22));
            AddAnimated("Flame_S", pot.Ground + new Vector2(0, -1), new Vector2(0, -4), Motion.Loop, 9f);
            Glow(pot.Ground + new Vector2(0, -6), 70f, 0.22f);
            if (pot.Def.Anchors.TryGetValue("brew", out var brew))
            {
                AddChild(new CampFx { Mode = CampFx.Kind.Bubbles, Position = pot.Ground + brew, ZIndex = 2 });
                Smoke(pot.Ground + brew, 0.22f);
            }
            LanternAt(new(66, -54));
            Part("Sacks", new(-146, -44));
            Part("Table_3", new(0, 30));
            TraderAt("Trader_sumpf");
        }

        private void BuildBerg()
        {
            var tent = Part("Tent_Hide", new(-112, -66));
            PennantAt(tent, "flag", "Pennant_0");
            AnimalAt("Mule_L", new(150, -38));
            var brazier = Part("Brazier", new(-168, 24));
            if (brazier.Def.Anchors.TryGetValue("flame", out var top))
            {
                AddAnimated("Flame_S", brazier.Ground + new Vector2(0, 1), top + new Vector2(0, 1), Motion.Loop, 9f);
                Glow(brazier.Ground, 90f, 0.26f);
                AddChild(new CampFx { Mode = CampFx.Kind.Sparks, Position = brazier.Ground + top + new Vector2(0, -10), ZIndex = 2 });
                Smoke(brazier.Ground + top + new Vector2(0, -14), 0.22f);
            }
            Part("Crates1", new(64, -48));
            Part("Barrel1", new(40, -18));
            Part("ArmorStand", new(-44, -28));
            Part("Table_0", new(0, 30));
            TraderAt("Trader_berg");
        }

        // ─── Bausteine ────────────────────────────────────────────────────

        private readonly struct Placed
        {
            public readonly VillageDef Def; public readonly Vector2 Ground; public readonly Sprite2D Sprite;
            public Placed(VillageDef d, Vector2 g, Sprite2D s) { Def = d; Ground = g; Sprite = s; }
        }

        /// <summary>Teil mit Fußpunkt <paramref name="ground"/> (relativ zum Händler), mit Schatten und Kollision.</summary>
        private Placed Part(string name, Vector2 ground, bool solid = true)
        {
            var def = Def(name);
            if (def == null) { GD.PushWarning($"[Camp] Sprite fehlt: {name}"); return new Placed(new VillageDef(), ground, null); }
            var spr = VillageArt.MakeSprite(def, ground);
            AddChild(spr);
            var sh = VillageArt.MakeShadow(def, ground);
            if (sh != null) _shadows.AddChild(sh);
            if (solid) Collide(def, ground);
            return new Placed(def, ground, spr);
        }

        /// <summary>Feste Fläche: Grundfläche des Teils, um den Körperversatz der Figuren nach oben geschoben.</summary>
        private void Collide(VillageDef def, Vector2 ground)
        {
            Rect2 foot = def.FootRect.HasArea() ? def.FootRect
                       : def.Radius > 0 ? new Rect2(-def.Radius, -def.Radius * 0.6f, def.Radius * 2f, def.Radius * 1.2f)
                       : new Rect2();
            if (!foot.HasArea()) return;
            Vector2 c = ground + foot.GetCenter() - new Vector2(0, VillageArt.CollisionLift);
            Vector2 size = new(Mathf.Max(8f, foot.Size.X - 10f), Mathf.Max(8f, foot.Size.Y - 10f));
            _solid.AddChild(new CollisionShape2D { Position = c, Shape = new RectangleShape2D { Size = size } });
        }

        private Anim AddAnimated(string name, Vector2 ground, Vector2 lift, Motion kind, float fps)
        {
            var def = Def(name);
            if (def == null) return null;
            var spr = VillageArt.MakeSprite(def, ground);
            spr.Offset += lift;
            spr.Frame = _rng.RandiRange(0, def.Frames - 1);
            AddChild(spr);
            var a = new Anim { Sprite = spr, Kind = kind, Fps = fps, Time = _rng.Randf() * 10f, Wait = _rng.RandfRange(1f, 4f) };
            _anims.Add(a);
            return a;
        }

        private void AnimalAt(string name, Vector2 ground)
        {
            var p = Part(name, ground);
            if (p.Sprite == null) return;
            p.Sprite.Frame = 0;
            _anims.Add(new Anim { Sprite = p.Sprite, Kind = Motion.Animal, Wait = _rng.RandfRange(0.5f, 3f) });
        }

        private void TraderAt(string name)
        {
            var p = Part(name, Vector2.Zero);
            if (p.Sprite == null) return;
            _trader = new Anim { Sprite = p.Sprite, Kind = Motion.Trader, Wait = _rng.RandfRange(0.5f, 1.5f) };
            _anims.Add(_trader);
        }

        private void PennantAt(Placed host, string anchor, string name)
        {
            if (host.Sprite == null || !host.Def.Anchors.TryGetValue(anchor, out var at)) return;
            // Fähnchen gehört zum Bau: gleicher Sortierpunkt, knapp davor
            AddAnimated(name, host.Ground + new Vector2(0, 1), at + new Vector2(0, -1), Motion.Loop, 7f);
        }

        private void LanternAt(Vector2 ground)
        {
            var post = Part("LanternPost", ground);
            if (post.Sprite == null || !post.Def.Anchors.TryGetValue("hook", out var hook)) return;
            AddAnimated("HangLantern", ground + new Vector2(0, 1), hook, Motion.Swing, 0f);
            Glow(ground + hook + new Vector2(0, 14), 60f, 0.16f);
        }

        private void Fire(string baseName, Vector2 ground, bool large)
        {
            Part(baseName, ground);
            AddAnimated(large ? "Flame_L" : "Flame_S", ground + new Vector2(0, 1), new Vector2(0, -3), Motion.Loop, 10f);
            Glow(ground, large ? 120f : 80f, 0.3f);
            AddChild(new CampFx { Mode = CampFx.Kind.Sparks, Position = ground + new Vector2(0, -36), ZIndex = 2 });
            Smoke(ground + new Vector2(0, -46), 0.3f);
        }

        private void Smoke(Vector2 at, float scale)
        {
            AddChild(new VillageSmoke { Position = at, Scale = new Vector2(scale, scale), Phase = _rng.Randf(), ZIndex = 3 });
        }

        private static GradientTexture2D _glowTex;

        /// <summary>Warmer Lichtschein am Boden (additiv, flackert).</summary>
        private void Glow(Vector2 at, float radius, float strength)
        {
            _glowTex ??= new GradientTexture2D
            {
                Width = 128, Height = 128, Fill = GradientTexture2D.FillEnum.Radial,
                FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f),
                Gradient = new Gradient
                {
                    Offsets = new[] { 0f, 0.45f, 1f },
                    Colors  = new[] { new Color("FE9730", 0.9f), new Color("EA7105", 0.35f), new Color("CB5204", 0f) },
                },
            };
            var g = new Sprite2D
            {
                Texture  = _glowTex,
                Position = at,
                Scale    = new Vector2(radius * 2f / 128f, radius * 1.4f / 128f),
                Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
                ZIndex   = -6, ZAsRelative = false,
                Modulate = new Color(1, 1, 1, strength),
            };
            AddChild(g);
            _glows.Add((g, strength, _rng.Randf() * 10f));
        }

        // ─── Bewegung ─────────────────────────────────────────────────────

        /// <summary>Der Händler winkt (wenn jemand in Reichweite kommt).</summary>
        public void Greet()
        {
            if (_trader == null || _time - _lastGreet < 6f) return;
            _lastGreet = _time;
            _trader.Sequence = new[] { 2, 3, 2, 3, 2, 3, 2, 0 };
            _trader.Step = 0; _trader.Time = 0f;
        }

        public override void _Process(double delta)
        {
            float dt = (float)delta;
            _time += dt;
            foreach (var a in _anims)
            {
                a.Time += dt;
                switch (a.Kind)
                {
                    case Motion.Loop:
                        a.Sprite.Frame = (int)(a.Time * a.Fps) % a.Sprite.Hframes;
                        break;
                    case Motion.Swing:   // Pendeln: Bild aus einer Sinuskurve, Mitte = gerade
                    {
                        int n = a.Sprite.Hframes;
                        float s = Mathf.Sin(a.Time * 2.3f) * 0.6f + Mathf.Sin(a.Time * 0.9f) * 0.4f;
                        a.Sprite.Frame = Mathf.Clamp(Mathf.RoundToInt((s * 0.5f + 0.5f) * (n - 1)), 0, n - 1);
                        break;
                    }
                    case Motion.Animal: StepAnimal(a, dt); break;
                    case Motion.Trader: StepTrader(a, dt); break;
                }
            }
            foreach (var (glow, strength, phase) in _glows)
            {
                float f = 0.8f + 0.12f * Mathf.Sin(_time * 7.3f + phase) + 0.08f * Mathf.Sin(_time * 13.1f + phase * 2f);
                glow.Modulate = new Color(1, 1, 1, strength * f);
            }
        }

        // Tier: steht, schlägt ab und zu mit dem Schweif oder senkt den Kopf und grast eine Weile.
        // Bilder: 0 Kopf oben · 1/2 Schweif links/rechts · 3 Kopf halb · 4/5 grasen
        private void StepAnimal(Anim a, float dt)
        {
            if (a.Sequence != null)
            {
                if (a.Time < 0.13f) return;
                a.Time = 0f;
                a.Step++;
                if (a.Step >= a.Sequence.Length) { a.Sequence = null; a.Wait = _rng.RandfRange(1.5f, 4.5f); return; }
                a.Sprite.Frame = a.Sequence[a.Step];
                return;
            }
            if (a.Grazing)
            {
                a.GrazeLeft -= dt;
                if (a.GrazeLeft <= 0f)
                {
                    a.Grazing = false;
                    Play(a, new[] { 3, 0 }, slow: true);
                    return;
                }
                if (a.Time > 0.32f) { a.Time = 0f; a.Sprite.Frame = a.Sprite.Frame == 4 ? 5 : 4; }
                return;
            }
            a.Wait -= dt;
            if (a.Wait > 0f) return;
            if (_rng.Randf() < 0.55f) Play(a, new[] { 0, 1, 0, 2, 0, 1, 0 }, slow: false);
            else
            {
                a.Grazing = true; a.GrazeLeft = _rng.RandfRange(3f, 7f);
                a.Sprite.Frame = 3; a.Time = -0.15f;   // Kopf erst halb, dann ganz unten
            }
        }

        private void Play(Anim a, int[] seq, bool slow)
        {
            a.Sequence = seq; a.Step = 0; a.Sprite.Frame = seq[0];
            a.Time = slow ? -0.12f : 0f;
        }

        // Händler: atmet ruhig (0/1), winkt bei Begrüßung (2/3).
        private void StepTrader(Anim a, float dt)
        {
            if (a.Sequence != null)
            {
                if (a.Time < 0.16f) return;
                a.Time = 0f;
                a.Sprite.Frame = a.Sequence[a.Step];
                if (++a.Step >= a.Sequence.Length) a.Sequence = null;
                return;
            }
            a.Wait -= dt;
            if (a.Wait > 0f) return;
            a.Sprite.Frame = a.Sprite.Frame == 0 ? 1 : 0;
            a.Wait = a.Sprite.Frame == 1 ? 0.9f : _rng.RandfRange(1.1f, 1.8f);
        }
    }

    /// <summary>Kleine Effekte am Lager: Funken über dem Feuer, Blasen im Kessel.</summary>
    public partial class CampFx : Node2D
    {
        public enum Kind { Sparks, Bubbles }
        public Kind Mode { get; set; }

        private struct Particle { public Vector2 Pos, Vel; public float Life, Max; }
        private readonly List<Particle> _parts = new();
        private readonly RandomNumberGenerator _rng = new();
        private float _spawn;

        private static readonly Color[] SparkCols = { new("FFEC95"), new("FDCA3A"), new("FE9730") };
        private static readonly Color[] BubbleCols = { new("9DB033"), new("67940C") };

        public override void _Ready() => _rng.Randomize();

        public override void _Process(double delta)
        {
            float dt = (float)delta;
            _spawn -= dt;
            if (_spawn <= 0f)
            {
                if (Mode == Kind.Sparks)
                {
                    _spawn = _rng.RandfRange(0.12f, 0.45f);
                    _parts.Add(new Particle
                    {
                        Pos = new Vector2(_rng.RandfRange(-6f, 6f), 0f),
                        Vel = new Vector2(_rng.RandfRange(-10f, 10f), _rng.RandfRange(-70f, -40f)),
                        Max = _rng.RandfRange(0.6f, 1.2f),
                    });
                }
                else
                {
                    _spawn = _rng.RandfRange(0.25f, 0.6f);
                    _parts.Add(new Particle { Pos = new Vector2(_rng.RandfRange(-7f, 7f), _rng.RandfRange(-3f, 3f)), Max = _rng.RandfRange(0.4f, 0.8f) });
                }
            }
            for (int i = _parts.Count - 1; i >= 0; i--)
            {
                var p = _parts[i];
                p.Life += dt;
                if (p.Life >= p.Max) { _parts.RemoveAt(i); continue; }
                p.Vel.X += Mathf.Sin(p.Life * 9f + i) * 30f * dt;
                p.Pos += p.Vel * dt;
                _parts[i] = p;
            }
            QueueRedraw();
        }

        public override void _Draw()
        {
            for (int i = 0; i < _parts.Count; i++)
            {
                var p = _parts[i];
                float t = p.Life / p.Max;
                if (Mode == Kind.Sparks)
                {
                    var c = SparkCols[Mathf.Min(SparkCols.Length - 1, (int)(t * SparkCols.Length))];
                    DrawRect(new Rect2(p.Pos.Round(), new Vector2(2, 2)), c);
                }
                else
                {
                    float r = 1f + t * 2.5f;
                    var c = BubbleCols[i % 2];
                    DrawArc(p.Pos.Round(), r, 0, Mathf.Tau, 8, c, 1f);
                }
            }
        }
    }
}
