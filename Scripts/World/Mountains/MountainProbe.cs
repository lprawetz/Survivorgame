using Godot;
using System;
using System.Collections.Generic;

namespace SurvivorGame.World.Mountains
{
    /// <summary>
    /// Geländeprobe „Dorfwege über den Berg“ (eigene Szene: Scenes/Probe/MountainProbe.tscn).
    ///
    /// Aus dem Seed entsteht ein breiter Bergrücken zwischen drei Dörfern: unten dichter Wald, dann Sträucher, oben
    /// karges Geröll. Die Hänge sind fast überall begehbar, aber zugewachsen; gebahnte Wege verbinden die Dörfer und
    /// folgen dem Gelände über Sättel und Kehren. Schroffen Fels gibt es nur vereinzelt: Felsstufen und das Massiv um
    /// die Legendäre Schmiede. Arena und Bergsee liegen an Abzweigungen.
    ///
    /// Aufteilung: diese Datei = Ablauf, Bewegung, Kamera, Tests · MountainProbe.Terrain.cs = Höhe, Orte, Wasser, Wege ·
    /// MountainProbe.Growth.cs = Bewuchs, Häuser, Hindernisse. Gezeichnet wird von Shaders/MountainTerrain.gdshader und
    /// Shaders/MountainSprite.gdshader.
    ///
    /// Übergabe, Entscheidungen, offene Punkte: Docs/Gebirge_Technik.md · Regeln: Docs/Generierungsregeln.md
    ///
    /// Tasten: WASD/Pfeile/Stick laufen · R neue Welt · T Absinken an/aus · C Sichtbereich an/aus.
    /// Start mit „-- --shots=Ordner [--seeds=1,2]“ macht Testbilder, „-- --check=100,200“ prüft nur (headless).
    /// </summary>
    public partial class MountainProbe : Node2D
    {
        // ─── Maße ─────────────────────────────────────────────────────────
        public const float World = 6144f, Cell = 8f, HMax = 1200f, Lift = 1f, Persp = 0f; // Persp > 0: Hohes rückt schneller als der Boden (Parallaxe) – wirkte unruhig
        public const int   N = 768;
        private const float WalkSlope = 0.75f;   // steiler ist Fels
        private const float Speed     = 230f;
        private const float SinkFrom  = 0.25f, SinkTo = 1.2f; // Absinken: ab ¼ bis 1,2 halbe Bildhöhen südlich

        [Export] public int Seed = 4242;

        private readonly float[] _h     = new float[N * N];
        private readonly float[] _path  = new float[N * N];
        private readonly float[] _water = new float[N * N];
        private readonly float[] _cold  = new float[N * N]; // um so viel px liegen Baum- und Schneegrenze tiefer (Nordhänge)
        private FastNoiseLite _ridge, _warp, _detail;
        private RandomNumberGenerator _rng;

        private readonly List<(Vector2 At, Area Target)> _vistas = new();
        private Vector2 _start;

        // ─── Laufzeit ─────────────────────────────────────────────────────
        private Vector2 _pp;   // Spieler am Boden
        private float   _ph;   // Spielerhöhe (Gelände)
        private Camera2D _cam;
        private ShaderMaterial _terrainMat;
        private ImageTexture _tex;
        private Node2D _sorted;
        private Shader _spriteShader;
        private readonly List<Entity> _entities = new();
        private Entity _player;
        private Sprite2D _beam, _glow;
        private Label _hud;
        private bool _sinkOn = false, _cutOn = true;
        private float _sinkA = 1e9f, _sinkB = 2e9f;
        private readonly Dictionary<string, Vector2> _bases = new(), _feet = new(); // Fußpunkt im Bild, Grundfläche der Häuser

        private class Entity
        {
            public Node2D Root; public Sprite2D Sprite; public ShaderMaterial Mat;
            public Vector2 Foot; public float HTrue, H;
        }

        // ─── Aufbau ───────────────────────────────────────────────────────

        public override void _Ready()
        {
            LoadBases("res://Assets/World/Objects/objects.json");
            LoadBases("res://Assets/World/Places/places.json");
            LoadBases("res://Assets/World/Village/village.json");
            _spriteShader = GD.Load<Shader>("res://Shaders/MountainSprite.gdshader");
            _terrainMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/MountainTerrain.gdshader") };
            _terrainMat.SetShaderParameter("mt_treeline", TreeLineBase);
            _terrainMat.SetShaderParameter("mt_snowline", SnowLineBase);
            _terrainMat.SetShaderParameter("mt_shrubs", ShrubBand);
            AddChild(new ColorRect
            {
                Position = new Vector2(-2500, -2500), Size = new Vector2(World + 5000, World + 5000),
                Material = _terrainMat, ZIndex = -10, MouseFilter = Control.MouseFilterEnum.Ignore,
            });
            _sorted = new Node2D { YSortEnabled = true, Name = "Entities" };
            AddChild(_sorted);
            _cam = new Camera2D();
            AddChild(_cam);
            _cam.MakeCurrent();

            var layer = new CanvasLayer();
            AddChild(layer);
            _hud = new Label { Position = new Vector2(16, 12) };
            _hud.AddThemeFontSizeOverride("font_size", 14);
            _hud.AddThemeColorOverride("font_color", new Color(1f, 1f, 1f, 0.85f));
            _hud.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.8f));
            _hud.AddThemeConstantOverride("outline_size", 4);
            layer.AddChild(_hud);

            foreach (var arg in OS.GetCmdlineUserArgs())
            {
                if (arg.StartsWith("--shots=")) _shotDir = arg.Substring(8);
                if (arg.StartsWith("--seeds=")) _shotSeeds = Array.ConvertAll(arg.Substring(8).Split(','), int.Parse);
            }
            foreach (var arg in OS.GetCmdlineUserArgs())
                if (arg.StartsWith("--check="))
                {
                    // nur erzeugen und prüfen, ohne Bilder (schneller Regeltest über viele Seeds)
                    try { foreach (var s in arg.Substring(8).Split(',')) Check(int.Parse(s)); }
                    catch (Exception e) { GD.PrintErr($"[Gelände] FEHLER: {e}"); }
                    GetTree().Quit(); return;
                }

            Generate(_shotDir != null ? _shotSeeds[0] : Seed);
        }

        private void LoadBases(string path)
        {
            if (Json.ParseString(FileAccess.GetFileAsString(path)).Obj is not Godot.Collections.Array arr) return;
            foreach (var v in arr)
            {
                var d = v.AsGodotDictionary();
                string name = d["name"].AsString();
                _bases[name] = new Vector2((float)d["baseX"].AsDouble(), (float)d["baseY"].AsDouble());
                if (d.TryGetValue("radius", out var radius)) _radii[name] = (float)radius.AsDouble();
                if (d.TryGetValue("fw", out var fw) && fw.AsDouble() > 0) _feet[name] = new Vector2((float)fw.AsDouble(), (float)d["fd"].AsDouble());
            }
        }

        /// <summary>Ganze Welt aus einem Seed erzeugen; passt etwas nicht, den nächsten Seed nehmen.</summary>
        private void Generate(int seed)
        {
            ulong t0 = Time.GetTicksMsec();
            for (int attempt = 0; attempt < 12; attempt++, seed++)
            {
                string missing = Plan(seed);
                Seed = seed;
                if (missing == null) break;
                GD.Print($"[Gelände] Seed {seed} verworfen: {missing}");
            }
            _tex = ImageTexture.CreateFromImage(FieldImage());
            _terrainMat.SetShaderParameter("mt_height", _tex);
            FindVistas();
            Spawn();
            _pp = _start; _ph = Height(_pp); _snap = true;
            GD.Print($"[Gelände] Seed {Seed}: {_things.Count} Objekte, {_obstacleCount} Hindernisse, {_vistas.Count} Aussichtspunkte · {Time.GetTicksMsec() - t0} ms");
        }

        private Image FieldImage()
        {
            var bytes = new byte[N * N * 16];
            for (int i = 0; i < N * N; i++)
            {
                BitConverter.TryWriteBytes(new Span<byte>(bytes, i * 16, 4), _h[i]);
                BitConverter.TryWriteBytes(new Span<byte>(bytes, i * 16 + 4, 4), _path[i]);
                BitConverter.TryWriteBytes(new Span<byte>(bytes, i * 16 + 8, 4), _water[i]);
                BitConverter.TryWriteBytes(new Span<byte>(bytes, i * 16 + 12, 4), _cold[i]);
            }
            return Image.CreateFromData(N, N, false, Image.Format.Rgbaf, bytes);
        }

        private float Sample(float[] f, Vector2 p)
        {
            float fx = Mathf.Clamp(p.X / Cell - 0.5f, 0f, N - 1.001f), fy = Mathf.Clamp(p.Y / Cell - 0.5f, 0f, N - 1.001f);
            int x = (int)fx, y = (int)fy;
            float tx = fx - x, ty = fy - y;
            float a = f[y * N + x], b = f[y * N + x + 1], c = f[(y + 1) * N + x], d = f[(y + 1) * N + x + 1];
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        /// <summary>Geländehöhe (bilinear, wie der Shader die Textur liest).</summary>
        public float Height(Vector2 p) => Sample(_h, p);
        private bool IsWater(Vector2 p) => Sample(_water, p) > 0.45f;

        // ─── Erreichbarkeit (Wegsuche über das Raster) ────────────────────

        private int[] _prev;

        private static bool Walk(float ha, float hb, float len) => Mathf.Abs(ha - hb) <= WalkSlope * len * 0.85f + 1.5f;

        /// <summary>Breitensuche vom Start; gibt den ersten unerreichbaren Bereich zurück (null = alles erreichbar).</summary>
        private string CheckReachable()
        {
            _prev = new int[N * N];
            Array.Fill(_prev, -2);
            int Idx(Vector2 p) => Mathf.Clamp((int)(p.Y / Cell), 0, N - 1) * N + Mathf.Clamp((int)(p.X / Cell), 0, N - 1);
            int start = Idx(_start);
            var queue = new Queue<int>();
            queue.Enqueue(start);
            _prev[start] = -1;
            int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 }, dy = { 0, 0, 1, -1, 1, -1, 1, -1 };
            // Gleiche Regel wie für die Figur (Walkable: Steigung und Fußbreite), je Zelle einmal geprüft
            var free = new sbyte[N * N];
            bool Clear(int j)
            {
                if (free[j] == 0) free[j] = (sbyte)(Walkable(new Vector2((j % N + 0.5f) * Cell, (j / N + 0.5f) * Cell)) ? 1 : -1);
                return free[j] > 0;
            }
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                int x = i % N, y = i / N;
                for (int k = 0; k < 8; k++)
                {
                    int nx = x + dx[k], ny = y + dy[k];
                    if (nx < 13 || ny < 13 || nx >= N - 13 || ny >= N - 13) continue;
                    int j = ny * N + nx;
                    if (_prev[j] != -2 || !Clear(j)) continue;
                    if (!Walk(_h[i], _h[j], k < 4 ? Cell : Cell * 1.414f)) continue;
                    _prev[j] = i;
                    queue.Enqueue(j);
                }
            }
            foreach (var a in _areas) if (_prev[Idx(a.Goal)] == -2) return $"{a.Kind} nicht erreichbar";
            return null;
        }

        // ─── Aussichtspunkte ──────────────────────────────────────────────

        /// <summary>
        /// Für jeden besonderen Bereich die höchste Passstelle 600–1700 px südlich davon suchen, von
        /// der aus er bei herausgezoomter Kamera wirklich zu sehen ist (Strahltest wie im Shader).
        /// </summary>
        private static int CellIdx(Vector2 p) => Mathf.Clamp((int)(p.Y / Cell), 0, N - 1) * N + Mathf.Clamp((int)(p.X / Cell), 0, N - 1);

        private void FindVistas()
        {
            _vistas.Clear();
            foreach (var target in _areas)
            {
                if (target.Kind is not (Kind.Schmiede or Kind.Dorf)) continue; // nur, was weithin auffällt
                // Kandidaten: hohe Stellen an den Wegen
                var cands = new List<Vector2>();
                foreach (var r in _roads) for (int i = 0; i < r.Pts.Length; i += 2) cands.Add(r.Pts[i]);

                Vector2 best = Vector2.Zero; float bestH = -1f;
                foreach (var p in cands)
                {
                    float h = Height(p);
                    float dy = p.Y - target.C.Y, dist = p.DistanceTo(target.C);
                    if (dy < 250f || dist < 500f || dist > 1300f || h < target.Floor + (target.Kind == Kind.Dorf ? 90f : -120f) || h <= bestH || IsWater(p) || _prev[CellIdx(p)] == -2) continue; // Aussichtspunkt muss erreichbar sein
                    if (!VistaSees(p, h, target)) continue;
                    best = p; bestH = h;
                }
                if (bestH >= 0f) _vistas.Add((best, target));
            }
        }

        private bool VistaSees(Vector2 at, float h, Area target)
        {
            // Kamera wie am Aussichtspunkt: halb zwischen Figur und Ziel, herausgezoomt
            Vector2 camPos = (at + new Vector2(0, -h)).Lerp(target.C + new Vector2(0, -target.Floor), 0.5f);
            float half = 324f / 0.45f;
            float sinkA = Mathf.Max(camPos.Y, at.Y) + SinkFrom * half, sinkB = Mathf.Max(camPos.Y, at.Y) + SinkTo * half;
            int seen = 0;
            foreach (var off in new[] { Vector2.Zero, new Vector2(-120, 0), new Vector2(120, 0) })
            {
                var foot = target.C + off;
                var s = ProjectWith(foot, target.Floor, camPos);
                var hit = RayCpu(s, camPos, sinkA, sinkB);
                if (new Vector2(hit.X, hit.Y).DistanceTo(foot) < 120f) seen++;
            }
            return seen >= 2;
        }

        private Vector3 RayCpu(Vector2 s, Vector2 cam, float sinkA, float sinkB)
        {
            const int steps = 72;
            float dt = HMax / steps;
            Vector2 Ground(float t) => (s + new Vector2(0f, t * Lift) + t * Persp * cam) / (1f + t * Persp);
            float He(Vector2 p) => Height(p) * (1f - SmoothStep(sinkA, sinkB, p.Y));
            for (int i = 0; i <= steps; i++)
            {
                float t = HMax - i * dt;
                var g = Ground(t);
                if (He(g) >= t) return new Vector3(g.X, g.Y, t);
            }
            return new Vector3(s.X, s.Y, 0f);
        }

        // ─── Objekte ──────────────────────────────────────────────────────

        private Entity Add(string name, Vector2 foot, string folder, bool silhouette = false)
        {
            var mat = new ShaderMaterial { Shader = _spriteShader };
            mat.SetShaderParameter("mt_height", _tex);
            mat.SetShaderParameter("silhouette", silhouette);
            var root = new Node2D { Position = foot };
            var baseOff = _bases.TryGetValue(name, out var b) ? b : new Vector2(48, 88);
            string path = name == "Rusk" ? "res://Assets/Characters/Earth/Rusk_sprite.png" : $"res://Assets/World/{folder}/{name}.png";
            var spr = new Sprite2D { Texture = GD.Load<Texture2D>(path), Centered = false, Offset = -baseOff, Material = mat, TextureFilter = TextureFilterEnum.Nearest };
            root.AddChild(spr);
            _sorted.AddChild(root);
            float h = Height(foot);
            var e = new Entity { Root = root, Sprite = spr, Mat = mat, Foot = foot, HTrue = h, H = h };
            mat.SetShaderParameter("test_occlusion", silhouette || MayBeHidden(foot, h));
            _entities.Add(e);
            return e;
        }

        /// <summary>Geplante Objekte (PlanGrowth) als Sprites aufstellen.</summary>
        private void Spawn()
        {
            foreach (var e in _entities) e.Root.QueueFree();
            _entities.Clear();
            _beam = _glow = null;
            _player = Add("Rusk", _start, null, silhouette: true);
            foreach (var t in _things)
            {
                var e = Add(t.Name, t.Foot, t.Folder);
                if (t.Name != "Forge_Hearth") continue;
                _beam = new Sprite2D { Texture = BeamTexture(), Centered = false, Offset = new Vector2(-28, -900), Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add }, Position = new Vector2(0, -60) };
                _glow = new Sprite2D { Texture = GlowTexture(), Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add }, Position = new Vector2(0, -60) };
                e.Sprite.AddChild(_beam);
                e.Sprite.AddChild(_glow);
            }
        }

        /// <summary>Kann Gelände vor (südlich von) diesem Punkt hoch genug aufragen, um ihn zu verdecken?</summary>
        private bool MayBeHidden(Vector2 foot, float h)
        {
            for (float dy = 0f; dy < HMax; dy += 24f)
            for (float dx = -220f; dx <= 220f; dx += 55f)
                if (Height(foot + new Vector2(dx, dy)) > h + dy + 10f - 0.12f * dy) return true;
            return false;
        }

        // ─── Projektion ───────────────────────────────────────────────────

        private Vector2 CamPos => _cam?.Position ?? Vector2.Zero;

        private static Vector2 ProjectWith(Vector2 foot, float h, Vector2 cam) => foot + h * (new Vector2(0f, -Lift) + (foot - cam) * Persp);

        /// <summary>Bildschirmort eines Geländepunkts (gleiche Formel wie MountainCommon.gdshaderinc).</summary>
        public Vector2 Project(Vector2 foot, float h) => ProjectWith(foot, h, CamPos);

        private float Sink(float y) => _sinkOn ? 1f - SmoothStep(_sinkA, _sinkB, y) : 1f;

        private float Fog(Vector2 p, float t)
        {
            float fogH = SmoothStep(20f, 420f, _ph * Sink(_pp.Y) - t) * 0.55f;
            float fogD = SmoothStep(1100f, 3400f, p.DistanceTo(_pp)) * 0.6f;
            float fog = 1f - (1f - fogH) * (1f - fogD);
            return Mathf.Floor(fog * 6f + 0.5f) / 6f;
        }

        // ─── Bewegung, Kamera ─────────────────────────────────────────────

        private const float StepSlope = 0.9f;   // Figur: steiler ist Wand (Wegsuche nutzt etwas strenger 0,82)
        private const float FootR     = 8f;     // Fußbreite: so weit um den Fuß herum muss es begehbar sein

        /// <summary>Höhenänderung je px am Punkt p (über ±10 px gemessen, steilste der vier Richtungen).</summary>
        private float SlopeAt(Vector2 p)
        {
            float m = 0f;
            foreach (var d in Dirs4) m = Mathf.Max(m, Mathf.Abs(Height(p + d * 10f) - Height(p - d * 10f)));
            return m / 20f;
        }
        private static readonly Vector2[] Dirs4 = { new(1, 0), new(0, 1), new(0.7071f, 0.7071f), new(0.7071f, -0.7071f) };

        /// <summary>Kann die Figur hier stehen? Kein Wasser, nicht zu steil – am Fuß und rundum (Fußbreite).</summary>
        private bool Walkable(Vector2 p)
        {
            if (p.X < 100 || p.Y < 100 || p.X > World - 100 || p.Y > World - 100) return false;
            if (IsWater(p) || Blocked(p, out _) || SlopeAt(p) > StepSlope) return false;
            foreach (var d in Dirs4)
            {
                if (SlopeAt(p + d * FootR) > StepSlope || SlopeAt(p - d * FootR) > StepSlope) return false;
                if (IsWater(p + d * FootR) || IsWater(p - d * FootR)) return false;
            }
            return true;
        }

        /// <summary>Richtung, in der Wand bzw. Ufer verlaufen: Gefälle von Höhe und Wassermaske.</summary>
        private Vector2 WallNormal(Vector2 p)
        {
            if (Blocked(p, out var o) && p != o.C) return (o.C - p).Normalized();
            const float R = 10f;
            var gh = new Vector2(Height(p + new Vector2(R, 0)) - Height(p - new Vector2(R, 0)), Height(p + new Vector2(0, R)) - Height(p - new Vector2(0, R)));
            var gw = new Vector2(Sample(_water, p + new Vector2(R, 0)) - Sample(_water, p - new Vector2(R, 0)), Sample(_water, p + new Vector2(0, R)) - Sample(_water, p - new Vector2(0, R)));
            var g = gh + gw * 400f;
            return g.LengthSquared() > 1e-6f ? g.Normalized() : Vector2.Zero;
        }

        /// <summary>Schritt mit Gleiten: an Wänden und Ufern entlang statt hängenbleiben.</summary>
        private Vector2 Move(Vector2 p, Vector2 step)
        {
            // steckt die Figur schon im Hang (z. B. nach dem Erzeugen), darf sie hinaus
            if (Blocked(p, out var inside)) return (p + step).DistanceTo(inside.C) > p.DistanceTo(inside.C) ? p + step : p;
            if (!Walkable(p)) return !Blocked(p + step, out _) && SlopeAt(p + step) <= SlopeAt(p) + 0.01f && !IsWater(p + step) ? p + step : p;
            if (Walkable(p + step)) return p + step;
            // den Anteil gegen die Wand wegnehmen: es bleibt die Bewegung entlang der Höhenlinie
            foreach (var at in new[] { p + step, p + step * 0.5f })
            {
                var n = WallNormal(at);
                if (n == Vector2.Zero) continue;
                var slide = step - n * step.Dot(n);
                if (slide.Length() > step.Length() * 0.15f && Walkable(p + slide)) return p + slide;
            }
            // Ecken und Kanten: leicht gedrehte Richtungen versuchen
            foreach (float a in new[] { 0.4f, -0.4f, 0.8f, -0.8f, 1.2f, -1.2f })
            {
                var s = step.Rotated(a) * Mathf.Cos(a);
                if (Walkable(p + s)) return p + s;
            }
            return p;
        }

        /// <summary>Lauftempo: auf dem Weg voll, abseits bremst die Steigung.</summary>
        private float Pace(Vector2 p) => Sample(_path, p) > 0.4f ? 1f : 1f - 0.4f * Mathf.Clamp(SlopeAt(p) / StepSlope, 0f, 1f);

        private Vector2 InputDir()
        {
            var v = new Vector2(
                (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right) ? 1 : 0) - (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left) ? 1 : 0),
                (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down) ? 1 : 0) - (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up) ? 1 : 0));
            var stick = new Vector2(Input.GetJoyAxis(0, JoyAxis.LeftX), Input.GetJoyAxis(0, JoyAxis.LeftY));
            if (stick.Length() > 0.25f) v = stick;
            return v.Length() > 1f ? v.Normalized() : v;
        }

        public override void _UnhandledInput(InputEvent e)
        {
            if (e is not InputEventKey { Pressed: true, Echo: false } k) return;
            if (k.Keycode == Key.R) Generate(Seed + 1);
            if (k.Keycode == Key.T) _sinkOn = !_sinkOn;
            if (k.Keycode == Key.C) _cutOn = !_cutOn;
        }

        public override void _Process(double delta)
        {
            if (_player == null) return; // reiner Prüflauf
            float dt = (float)delta;
            Vector2 dir = InputDir();
            if (dir != Vector2.Zero)
            {
                Vector2 step = dir * Speed * Pace(_pp) * dt;
                // in Teilschritten, damit schnelle Bewegung (Testlauf) nicht durch dünne Wände rutscht
                int parts = Mathf.Max(1, Mathf.CeilToInt(step.Length() / 4f));
                for (int i = 0; i < parts; i++) _pp = Move(_pp, step / parts);
            }
            _ph = Height(_pp);

            // Kamera: mit der Höhe herauszoomen; an Aussichtspunkten zum Ziel schwenken
            float high = Mathf.Clamp(_ph / 450f, 0f, 1f);
            float vista = 0f; Area vistaTarget = null;
            foreach (var (at, target) in _vistas)
            {
                float v = SmoothStep(380f, 120f, _pp.DistanceTo(at));
                if (v > vista) { vista = v; vistaTarget = target; }
            }
            Vector2 camTarget = Project(_pp, _ph * Sink(_pp.Y));
            if (vistaTarget != null) camTarget = camTarget.Lerp(Project(vistaTarget.C, vistaTarget.Floor), 0.5f * vista);
            // schwenken, aber die Figur bleibt immer deutlich im Bild
            float zoom = _overview > 0f ? _overview : Mathf.Lerp(1f, 0.66f, high) * Mathf.Lerp(1f, 0.7f, vista);
            if (_overview > 0f) camTarget = new Vector2(World / 2f, World / 2f - 200f);
            if (_overview == 0f)
            {
                Vector2 room = GetViewportRect().Size * 0.32f / zoom, own = Project(_pp, _ph * Sink(_pp.Y));
                camTarget = camTarget.Clamp(own - room, own + room);
            }
            float k = _snap ? 1f : 1f - Mathf.Exp(-dt * 3f);
            _cam.Position = _cam.Position.Lerp(camTarget, k);
            _cam.Zoom = _cam.Zoom.Lerp(new Vector2(zoom, zoom), _snap ? 1f : 1f - Mathf.Exp(-dt * 1.5f));
            _snap = false;

            // Absinken: Gelände südlich von Kamera bzw. Figur (das Weitere gilt als „hinter der Kamera“)
            float half = GetViewportRect().Size.Y * 0.5f / _cam.Zoom.Y;
            float refY = Mathf.Max(_cam.Position.Y, _pp.Y);
            _sinkA = refY + SinkFrom * half;
            _sinkB = refY + SinkTo * half;

            float ph = _ph * Sink(_pp.Y);
            var player3 = new Vector3(_pp.X, _pp.Y, ph);
            Vector2 cutCenter = Project(_pp, ph) + new Vector2(0, -45);
            void Common(ShaderMaterial m)
            {
                m.SetShaderParameter("mt_cam", _cam.Position);
                m.SetShaderParameter("mt_player", player3);
                m.SetShaderParameter("mt_sink_on", _sinkOn ? 1f : 0f);
                m.SetShaderParameter("mt_sink_a", _sinkA);
                m.SetShaderParameter("mt_sink_b", _sinkB);
                m.SetShaderParameter("mt_cut_on", _cutOn ? 1f : 0f);
                m.SetShaderParameter("mt_cut_center", cutCenter);
            }
            Common(_terrainMat);

            _player.Foot = _pp; _player.HTrue = _ph;
            _player.Root.Position = _pp;
            // nur was im Bild ist, wird aktualisiert und gezeichnet (mehrere tausend Objekte)
            Vector2 view = GetViewportRect().Size * 0.5f / _cam.Zoom + new Vector2(220f, 380f);
            foreach (var e in _entities)
            {
                Vector2 off = Project(e.Foot, e.HTrue) - _cam.Position;
                bool visible = Mathf.Abs(off.X) < view.X && Mathf.Abs(off.Y) < view.Y;
                if (e.Root.Visible != visible) e.Root.Visible = visible;
                if (!visible) continue;
                e.H = e.HTrue * Sink(e.Foot.Y);
                e.Sprite.Position = Project(e.Foot, e.H) - e.Foot;
                e.Sprite.Scale = Vector2.One * (1f + e.H * Persp);
                Common(e.Mat);
                e.Mat.SetShaderParameter("foot", e.Foot);
                e.Mat.SetShaderParameter("foot_h", e.H);
                e.Mat.SetShaderParameter("fog_amt", e == _player ? 0f : Fog(e.Foot, e.H));
            }
            if (_beam != null)
            {
                float pulse = 0.85f + 0.15f * Mathf.Sin((float)Time.GetTicksMsec() * 0.003f);
                _beam.Modulate = new Color(1f, 1f, 1f, 0.8f * pulse);
                _glow.Modulate = new Color(1f, 1f, 1f, 0.8f * pulse);
            }

            float line = TreeLine(_pp);
            string where = Sample(_path, _pp) > 0.4f ? "Weg" : _ph < line ? "Wald" : _ph < line + ShrubBand ? "Sträucher" : "Hochlage";
            foreach (var a in _areas) if (a.Rel(_pp) < 1.1f) where = a.Kind.ToString();
            _hud.Text = $"Geländeprobe · Seed {Seed} · {where} · Höhe {_ph:0}" +
                        (vista > 0.3f ? $" · Aussichtspunkt: dort liegt {Describe(vistaTarget)}" : "") +
                        $"\nR neue Welt · T Absinken {(_sinkOn ? "an" : "aus")} · C Sichtbereich {(_cutOn ? "an" : "aus")}";

            ShotStep(dt);
        }

        private static string Describe(Area a) => a.Kind switch
        {
            Kind.Schmiede => "eine Legendäre Schmiede",
            Kind.Arena    => "die Arena eines Legendären Gegners",
            Kind.Bergsee  => "ein Bergsee",
            _             => "ein Dorf",
        };

        // ─── Prüfung ohne Bilder (--check=…) ──────────────────────────────

        /// <summary>Welt planen, jeden Weg mit der echten Bewegung ablaufen, Reisezeit mit querfeldein vergleichen.</summary>
        private void Check(int seed)
        {
            ulong t0 = Time.GetTicksMsec();
            string missing = Plan(seed);
            ulong ms = Time.GetTicksMsec() - t0;
            if (missing != null) { GD.Print($"[Prüfung] Seed {seed}: VERWORFEN – {missing} · {ms} ms"); return; }
            float steep = 0f;
            foreach (var r in _roads)
            {
                float top = 0f; foreach (float h in r.H) top = Mathf.Max(top, h);
                WalkRoad(r, out float time);
                steep = Mathf.Max(steep, r.MaxGrade);
                string cross = "";
                if (r.Main) { float wild = WildTime(r.Pts[0], r.Pts[^1]); cross = $" · {time:0} s, querfeldein {wild:0} s"; }
                GD.Print($"[Prüfung]   {r.Name}: {r.Len:0} px, höchster Punkt {top:0}, steilste Stelle {r.MaxGrade:0.00}{cross}");
            }
            int wall = 0, land = 0;
            for (int y = 16; y < N - 16; y += 4) for (int x = 16; x < N - 16; x += 4) { land++; if (SlopeAt(CellPos(x, y)) > StepSlope) wall++; }
            GD.Print($"[Prüfung] Seed {seed}: ok · {_roads.Count} Wege begehbar · steilster Weg {steep:0.00} · Fels {100f * wall / land:0.0} % · {_obstacleCount} Hindernisse · geradeaus abseits {100f * StraightRun():0} % Tempo · {ms} ms");
        }

        /// <summary>Wie flott kommt man abseits der Wege voran, wenn man stur geradeaus läuft (1 = wie auf dem Weg)?</summary>
        private float StraightRun()
        {
            var rng = new RandomNumberGenerator { Seed = 5 };
            float sum = 0f; int runs = 0;
            for (int i = 0; i < 400; i++)
            {
                var p = new Vector2(rng.RandfRange(700f, World - 700f), rng.RandfRange(700f, World - 700f));
                if (!Walkable(p) || RoadGap(p) < RoadReach - 1f || InArea(p)) continue;
                Vector2 from = p, dir = Vector2.FromAngle(rng.RandfRange(0f, Mathf.Tau));
                const int steps = 115; // zwei Sekunden Lauf
                for (int k = 0; k < steps; k++) p = Move(p, dir * 4f * Pace(p));
                sum += Mathf.Max(0f, (p - from).Dot(dir)) / (steps * 4f); runs++;
            }
            return sum / Mathf.Max(1, runs);
        }

        /// <summary>Weg mit der echten Bewegung ablaufen; gibt zurück, wie weit die Figur kommt.</summary>
        private Vector2 WalkRoad(Road r, out float time)
        {
            Vector2 p = r.Pts[0]; int next = 1; time = 0f;
            for (int guard = 0; guard < 6000 && next < r.Pts.Length; guard++)
            {
                if (p.DistanceTo(r.Pts[next]) < 20f) { next++; continue; }
                p = Move(p, (r.Pts[next] - p).Normalized() * 4f);
                time += 4f / (Speed * Pace(p));
            }
            return p;
        }

        /// <summary>Schnellste Reisezeit, ohne Wege zu benutzen (nur zum Kreuzen, dreifach bewertet).</summary>
        private float WildTime(Vector2 from, Vector2 to)
        {
            var best = new float[N * N]; Array.Fill(best, float.MaxValue);
            var free = new sbyte[N * N];
            var queue = new PriorityQueue<int, float>();
            int a = CellIdx(from), b = CellIdx(to);
            best[a] = 0f; queue.Enqueue(a, 0f);
            while (queue.TryDequeue(out int i, out float c))
            {
                if (i == b) return c;
                if (c > best[i]) continue;
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
                {
                    int x = i % N + dx, y = i / N + dy, j = y * N + x;
                    if ((dx == 0 && dy == 0) || x < 13 || y < 13 || x >= N - 13 || y >= N - 13) continue;
                    var p = CellPos(x, y);
                    if (free[j] == 0) free[j] = (sbyte)(Walkable(p) ? 1 : -1);
                    if (free[j] < 0) continue;
                    float nc = c + Cell * (dx != 0 && dy != 0 ? 1.414f : 1f) / (Speed * Pace(p)) * (_path[j] > 0.4f ? 3f : 1f);
                    if (nc < best[j]) { best[j] = nc; queue.Enqueue(j, nc); }
                }
            }
            return float.PositiveInfinity;
        }

        // ─── Testbilder (nur mit --shots=…) ───────────────────────────────

        private string _shotDir;
        private bool _snap = true;
        private float _overview, _shotTimer;
        private int[] _shotSeeds = { 4242, 1337, 9001 };
        private int _seedNo, _step;
        private List<(string Name, Vector2 At)> _goals;

        private void ShotStep(float dt)
        {
            if (_shotDir == null) return;
            if (_goals == null)
            {
                _goals = new() { ("uebersicht", _start) };
                var main = _roads[0];
                foreach (int k in new[] { 20, 35, 50, 65, 80 }) _goals.Add(($"weg_{k}", main.Pts[main.Pts.Length * k / 100]));
                foreach (int k in new[] { 25, 45 }) // abseits des Wegs, an einer begehbaren Stelle
                    for (int t = 0; t < 40; t++)
                    {
                        var p = main.Pts[main.Pts.Length * k / 100] + Vector2.FromAngle(t * 2.4f) * (300f + t * 8f);
                        if (Walkable(p) && RoadGap(p) > 150f) { _goals.Add(($"abseits_{k}", p)); break; }
                    }
                foreach (var v in _vistas) _goals.Add(($"aussicht_{v.Target.Kind}", v.At));
                foreach (var a in _areas) _goals.Add(($"ort_{a.Kind}", a.Goal));
                _step = 0; _shotTimer = -1f;
            }
            if (_shotTimer < 0f)
            {
                (_, _pp) = _goals[_step];
                _overview = _step == 0 ? 0.165f : 0f; _snap = true; _shotTimer = 0f;
                return;
            }
            _shotTimer += dt;
            if (_shotTimer < 0.9f) return;
            Capture($"{Seed}_{_step:00}_{_goals[_step].Name}");
            _shotTimer = -1f;
            if (++_step < _goals.Count) return;
            _goals = null; _overview = 0f;
            if (++_seedNo >= _shotSeeds.Length) { GetTree().Quit(); _shotDir = null; return; }
            Generate(_shotSeeds[_seedNo]);
        }

        private void Capture(string name)
        {
            DirAccess.MakeDirRecursiveAbsolute(_shotDir);
            GetViewport().GetTexture().GetImage().SavePng($"{_shotDir}/{name}.png");
            int shown = 0; foreach (var e in _entities) if (e.Root.Visible) shown++;
            GD.Print($"[Gelände] Bild {name}: {_pp} Höhe {_ph:0} · {shown} Objekte im Bild · FPS {Engine.GetFramesPerSecond()}");
        }

        // ─── Lichtsäule ───────────────────────────────────────────────────

        private static Texture2D BeamTexture()
        {
            var img = Image.CreateEmpty(56, 900, false, Image.Format.Rgba8);
            for (int y = 0; y < 900; y++)
            for (int x = 0; x < 56; x++)
            {
                float across = 1f - Mathf.Abs(x - 27.5f) / 28f;
                float up = y / 900f;                       // oben ausgeblendet
                float a = Mathf.Pow(across, 2.2f) * Mathf.Pow(up, 1.6f) * 0.8f;
                img.SetPixel(x, y, new Color(1f, 0.62f, 0.2f, Mathf.Floor(a * 6f) / 6f));
            }
            return ImageTexture.CreateFromImage(img);
        }

        private static Texture2D GlowTexture()
        {
            var img = Image.CreateEmpty(200, 140, false, Image.Format.Rgba8);
            for (int y = 0; y < 140; y++)
            for (int x = 0; x < 200; x++)
            {
                float d = new Vector2((x - 100f) / 100f, (y - 70f) / 70f).Length();
                float a = Mathf.Clamp(1f - d, 0f, 1f);
                img.SetPixel(x, y, new Color(1f, 0.55f, 0.15f, Mathf.Floor(a * a * 5f) / 5f * 0.6f));
            }
            return ImageTexture.CreateFromImage(img);
        }
    }
}
