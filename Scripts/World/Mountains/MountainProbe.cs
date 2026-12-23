using Godot;
using System;
using System.Collections.Generic;

namespace SurvivorGame.World.Mountains
{
    /// <summary>
    /// Stilprobe „Gebirge als Kulisse mit Pässen“ (eigene Szene: Scenes/Probe/MountainProbe.tscn).
    ///
    /// Aus dem Seed entsteht ein großes Gebirgsmassiv in der Mitte, umgeben von Tiefland mit
    /// Einzelbergen (man kann um alles herumlaufen) und Randgebirgen. Im Massiv liegen bis zu vier
    /// Bereiche auf eigener Höhe – Plateau mit Legendärer Schmiede, Kessel-Arena, Hochtal, Bergsee –,
    /// verbunden durch schmale Pässe (Schlauch) mit mehreren Eingängen. Der Plan ist gesteuerter Zufall:
    /// Bodenhöhen und Wegsteigungen werden festgelegt, nicht gewürfelt, und eine Wegsuche prüft beim
    /// Erzeugen, ob jeder Bereich erreichbar ist (sonst nächster Seed). Aussichtspunkte werden gesucht:
    /// hohe Wegstellen, von denen ein besonderer Ort tatsächlich im Bild zu sehen ist.
    ///
    /// Gezeichnet wird alles von Shaders/MountainTerrain.gdshader (Höhenkarte schräg von oben ohne Parallaxe,
    /// Sichtbereich um die Figur mit Schnitt auf Figurenhöhe; Absinken nur noch zum Vergleich); Figuren und
    /// Objekte nutzen Shaders/MountainSprite.gdshader. Begehbar ist, wo das Gelände flach genug ist.
    ///
    /// Übergabe, Entscheidungen, offene Punkte: Docs/Gebirge_Technik.md · Regeln: Docs/Generierungsregeln.md
    ///
    /// Tasten: WASD/Pfeile/Stick laufen · R neue Welt · T Absinken an/aus · C Sichtbereich an/aus.
    /// Start mit „-- --shots=Ordner“ läuft mehrere Seeds automatisch ab und macht Testbilder.
    /// </summary>
    public partial class MountainProbe : Node2D
    {
        // ─── Maße ─────────────────────────────────────────────────────────
        public const float World = 6144f, Cell = 8f, HMax = 1200f, Lift = 1f, Persp = 0f; // Persp > 0: Hohes rückt schneller als der Boden (Parallaxe) – wirkte unruhig
        public const int   N = 768;
        private const float WalkSlope = 0.75f;   // steiler ist Fels
        private const float Speed     = 230f;
        private const float MaxRise   = 0.34f;   // höchste mittlere Steigung eines Passes
        private const float SinkFrom  = 0.25f, SinkTo = 1.2f; // Absinken: ab ¼ bis 1,2 halbe Bildhöhen südlich

        [Export] public int Seed = 4242;

        private readonly float[] _h     = new float[N * N];
        private readonly float[] _path  = new float[N * N];
        private readonly float[] _water = new float[N * N];
        private readonly float[] _cold  = new float[N * N]; // um so viel px liegen Baum- und Schneegrenze tiefer (Nordhänge)
        private FastNoiseLite _ridge, _warp, _detail;
        private RandomNumberGenerator _rng;

        private enum Kind { Eingang, Schmiede, Arena, Hochtal, Bergsee, Moor } // Moor: Bergsee, für den kein Platz abseits der Wege war

        /// <summary>Zufällige Umrissform: Radius je Richtung als Summe weniger Wellen (Buchten, Ausbuchtungen).</summary>
        private sealed class Blob
        {
            private readonly float[] _a = new float[6], _p = new float[6];
            public Blob(RandomNumberGenerator rng, float strength)
            {
                float sum = 0f;
                for (int k = 1; k < 6; k++)
                {
                    _a[k] = rng.RandfRange(0.3f, 1f) * strength / k; // tiefe Wellen stärker
                    _p[k] = rng.RandfRange(0f, Mathf.Tau);
                    sum += _a[k];
                }
                float max = 0.38f;                                    // nie zu dünn oder zu ausgefranst
                if (sum > max) for (int k = 1; k < 6; k++) _a[k] *= max / sum;
            }
            public float Radius(float ang)
            {
                float r = 1f;
                for (int k = 1; k < 6; k++) r += _a[k] * Mathf.Cos(k * ang + _p[k]);
                return r;
            }
        }

        private class Area
        {
            public Kind Kind; public Vector2 C, R; public float Rot, Floor;
            public Blob Shape;
            // Bergsee: eigener See mit eigener Form, nicht unbedingt mittig
            public Vector2 LakeC, LakeR; public float LakeRot; public Blob LakeShape;
            public Vector2 WallDir; // Richtung zur Felswand, unter der der See liegt (Kar)
            public bool IsEntrance => Kind == Kind.Eingang;

            /// <summary>Wie weit außen liegt p (1 = Rand)? Mit Form, ohne Rauschen.</summary>
            public float Rel(Vector2 p)
            {
                var q = (p - C).Rotated(-Rot) / R;
                return q.Length() / Shape.Radius(Mathf.Atan2(q.Y, q.X));
            }
            public float LakeRel(Vector2 p)
            {
                var q = (p - LakeC).Rotated(-LakeRot) / LakeR;
                return q.Length() / LakeShape.Radius(Mathf.Atan2(q.Y, q.X));
            }
            /// <summary>Punkt in Richtung ang bei r-fachem Formradius.</summary>
            public Vector2 At(float ang, float r)
            {
                r *= Shape.Radius(ang);
                return C + new Vector2(Mathf.Cos(ang) * R.X * r, Mathf.Sin(ang) * R.Y * r).Rotated(Rot);
            }
            public Vector2 LakeAt(float ang, float r)
            {
                r *= LakeShape.Radius(ang);
                return LakeC + new Vector2(Mathf.Cos(ang) * LakeR.X * r, Mathf.Sin(ang) * LakeR.Y * r).Rotated(LakeRot);
            }
            /// <summary>Prüfpunkte, von denen einer erreichbar sein muss (See: rund ums Ufer).</summary>
            public IEnumerable<Vector2> Probes()
            {
                if (Kind != Kind.Bergsee) { yield return C; yield break; }
                for (int i = 0; i < 16; i++) { var p = LakeAt(Mathf.Tau * i / 16f, 1.25f); if (Rel(p) < 0.9f) yield return p; } // Ufer im Bereich
            }
        }

        private class Corridor
        {
            public Vector2[] Pts; public float H0, H1, Width, Len; public Vector2 Lo, Hi; // Lo/Hi: Umriss der Wegpunkte
        }

        private readonly List<Area> _areas = new();
        private readonly List<Corridor> _corridors = new();
        private readonly List<(Vector2 At, Area Target)> _vistas = new();
        private readonly List<(Vector2 C, float R)> _peaks = new();
        private Vector2 _massC, _massR, _start, _startEntrance;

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
        private readonly Dictionary<string, Vector2> _bases = new();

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
            _spriteShader = GD.Load<Shader>("res://Shaders/MountainSprite.gdshader");
            _terrainMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/MountainTerrain.gdshader") };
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
                if (arg == "--nostreams") _noStreams = true;
            }
            foreach (var arg in OS.GetCmdlineUserArgs())
                if (arg.StartsWith("--check="))
                {
                    // nur erzeugen und prüfen, ohne Bilder (schneller Regeltest über viele Seeds)
                    foreach (var s in arg.Substring(8).Split(',')) Generate(int.Parse(s));
                    GetTree().Quit(); return;
                }

            Generate(Seed);
        }

        private void LoadBases(string path)
        {
            if (Json.ParseString(FileAccess.GetFileAsString(path)).Obj is not Godot.Collections.Array arr) return;
            foreach (var v in arr)
            {
                var d = v.AsGodotDictionary();
                _bases[d["name"].AsString()] = new Vector2((float)d["baseX"].AsDouble(), (float)d["baseY"].AsDouble());
            }
        }

        /// <summary>Ganze Welt aus einem Seed erzeugen; ist nicht alles erreichbar, den nächsten Seed nehmen.</summary>
        private void Generate(int seed)
        {
            ulong t0 = Time.GetTicksMsec();
            for (int attempt = 0; attempt < 12; attempt++, seed++)
            {
                Plan(seed);
                BuildField();
                int count = 0; foreach (var a in _areas) if (!a.IsEntrance) count++;
                string missing = count < 3 ? "dritter Bereich" : CheckReachable(); // mindestens Schmiede + 2 Bereiche
                if (missing == null) break;
                GD.Print($"[Gebirge] Seed {seed}: {missing} nicht erreichbar – nächster Seed");
            }
            Seed = seed;
            ComputeCold();
            CheckLakeRule();
            _tex = ImageTexture.CreateFromImage(FieldImage());
            _terrainMat.SetShaderParameter("mt_height", _tex);
            FindVistas();
            Populate();
            _pp = _start;
            _ph = Height(_pp);
            _snap = true;
            var kinds = new List<string>();
            foreach (var a in _areas) if (!a.IsEntrance) kinds.Add($"{a.Kind} {a.Floor:0}");
            GD.Print($"[Gebirge] Seed {Seed}: {string.Join(", ", kinds)} · {_corridors.Count} Pässe · {_vistas.Count} Aussichtspunkte · {Time.GetTicksMsec() - t0} ms");
        }

        // ─── Plan ─────────────────────────────────────────────────────────

        private void Plan(int seed)
        {
            _rng    = new RandomNumberGenerator { Seed = (ulong)seed };
            _ridge  = new FastNoiseLite { Seed = seed, NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin, FractalType = FastNoiseLite.FractalTypeEnum.Ridged, FractalOctaves = 5, Frequency = 0.0011f };
            _warp   = new FastNoiseLite { Seed = seed + 1, NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, Frequency = 0.0007f };
            _detail = new FastNoiseLite { Seed = seed + 2, NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, FractalOctaves = 3, Frequency = 0.006f };
            _areas.Clear(); _corridors.Clear(); _peaks.Clear(); _streams.Clear();

            _massC = new Vector2(World / 2f + _rng.RandfRange(-200, 200), 2900f + _rng.RandfRange(-150, 150));
            _massR = new Vector2(_rng.RandfRange(1550, 1800), _rng.RandfRange(1200, 1400));

            // Eingänge am Massivrand: einer im Süden (Start), zwei weitere zufällig
            var angles = new List<float> { Mathf.Pi / 2f + _rng.RandfRange(-0.3f, 0.3f) };
            while (angles.Count < 3)
            {
                float a = _rng.RandfRange(0f, Mathf.Tau);
                bool ok = true;
                foreach (var b in angles) if (Mathf.Abs(Mathf.AngleDifference(a, b)) < 1.3f) ok = false;
                if (ok) angles.Add(a);
            }
            foreach (float a in angles)
            {
                var dir = Vector2.FromAngle(a);
                Vector2 p = _massC;
                while (MassInside(p) > -60f && p.DistanceTo(_massC) < 4000f) p += dir * 16f;
                _areas.Add(new Area { Kind = Kind.Eingang, C = p, R = new Vector2(60, 60), Floor = 0f });
            }
            _startEntrance = _areas[0].C;
            _start = _startEntrance + Vector2.FromAngle(angles[0]) * 420f;

            // Bereiche im Massiv: Mindestabstand zueinander und zum Rand
            var kinds = new List<Kind> { Kind.Arena, Kind.Hochtal, Kind.Bergsee };
            for (int i = kinds.Count - 1; i > 0; i--) { int j = _rng.RandiRange(0, i); (kinds[i], kinds[j]) = (kinds[j], kinds[i]); }
            kinds.Insert(0, Kind.Schmiede);
            foreach (var kind in kinds)
            {
                for (int tries = 0; tries < 300; tries++)
                {
                    var p = _massC + new Vector2(_rng.RandfRange(-1, 1) * _massR.X, _rng.RandfRange(-1, 1) * _massR.Y);
                    if (MassInside(p) < 520f) continue;
                    bool free = true;
                    foreach (var o in _areas) if (!o.IsEntrance && o.C.DistanceTo(p) < 900f) free = false;
                    if (!free) continue;
                    var area = new Area { Kind = kind, C = p, Rot = _rng.RandfRange(0, Mathf.Pi) };
                    switch (kind)
                    {
                        case Kind.Schmiede: area.R = new Vector2(330, 290); area.Floor = _rng.RandfRange(480, 620); break;
                        case Kind.Arena:    area.R = new Vector2(300, 300); area.Floor = _rng.RandfRange(220, 420); break;
                        case Kind.Hochtal:  area.R = new Vector2(520, 320); area.Floor = _rng.RandfRange(260, 460); break;
                        default:            area.R = new Vector2(470, 420); area.Floor = _rng.RandfRange(200, 400); break; // Platz für See abseits der Wege
                    }
                    area.Shape = new Blob(_rng, kind == Kind.Arena ? 0.25f : 0.45f); // Arena bleibt eher rund (Ring)
                    _areas.Add(area);
                    break;
                }
            }

            // Pässe: minimaler Spannbaum (Eingänge nie direkt verbunden) plus eine Abkürzung
            int n = _areas.Count;
            float Cost(int a, int b) => _areas[a].IsEntrance && _areas[b].IsEntrance ? float.MaxValue : _areas[a].C.DistanceTo(_areas[b].C);
            var inTree = new bool[n];
            var edges = new List<(int A, int B)>();
            inTree[n - 1] = true; // bei einem Bereich beginnen
            for (int k = 1; k < n; k++)
            {
                (int A, int B) best = (-1, -1); float bestCost = float.MaxValue;
                for (int a = 0; a < n; a++) if (inTree[a])
                for (int b = 0; b < n; b++) if (!inTree[b] && Cost(a, b) < bestCost) { bestCost = Cost(a, b); best = (a, b); }
                if (best.A < 0) break;
                inTree[best.B] = true;
                edges.Add(best);
            }
            (int A, int B) extra = (-1, -1); float extraCost = float.MaxValue;
            for (int a = 3; a < n; a++)
            for (int b = a + 1; b < n; b++)
                if (!edges.Contains((a, b)) && !edges.Contains((b, a)) && Cost(a, b) < extraCost) { extraCost = Cost(a, b); extra = (a, b); }
            if (extra.A >= 0) edges.Add(extra);

            // Bodenhöhen so senken, dass kein Pass zu steil wird (Eingänge bleiben auf 0)
            for (int pass = 0; pass < 12; pass++)
                foreach (var (a, b) in edges)
                {
                    var A = _areas[a]; var B = _areas[b];
                    float len = A.C.DistanceTo(B.C) - A.R.X * 0.5f - B.R.X * 0.5f;
                    float max = MaxRise * Mathf.Max(200f, len);
                    if (A.Floor - B.Floor > max && !A.IsEntrance) A.Floor = B.Floor + max;
                    if (B.Floor - A.Floor > max && !B.IsEntrance) B.Floor = A.Floor + max;
                }


            // Einzelberge im Tiefland, um die man herumlaufen kann
            for (int tries = 0; tries < 400 && _peaks.Count < 2; tries++)
            {
                var p = new Vector2(_rng.RandfRange(900, World - 900), _rng.RandfRange(900, World - 900));
                float m = MassInside(p);
                if (m > -650f || m < -1300f) continue;
                if (p.DistanceTo(_start) < 700f || DistToSegment(p, _start, _startEntrance) < 500f) continue;
                bool free = true;
                foreach (var q in _peaks) if (q.C.DistanceTo(p) < 1400f) free = false;
                foreach (var e in _areas) if (e.IsEntrance && e.C.DistanceTo(p) < 650f) free = false;
                if (free) _peaks.Add((p, _rng.RandfRange(360, 440)));
            }

            // Pässe: dem Gelände folgend (durch Senken und Sättel), geschwungen
            foreach (var (a, b) in edges)
            {
                var A = _areas[a]; var B = _areas[b];
                var pts = RoutePass(A.C, B.C);
                float len = 0f;
                Vector2 lo = pts[0], hi = pts[0];
                for (int i = 0; i < pts.Length - 1; i++) len += pts[i].DistanceTo(pts[i + 1]);
                foreach (var q in pts) { lo = lo.Min(q); hi = hi.Max(q); }
                _corridors.Add(new Corridor { Pts = pts, H0 = A.Floor, H1 = B.Floor, Width = _rng.RandfRange(58, 80), Len = len, Lo = lo, Hi = hi });
            }

            // Seen erst, wenn die Wege feststehen: Wege haben Vorrang, die Natur weicht aus (Docs/Generierungsregeln.md)
            foreach (var a in _areas)
                if (a.Kind == Kind.Bergsee) { PlaceLake(a); if (a.Kind == Kind.Bergsee && !_noStreams) AddOutflow(a); }
        }

        // ─── Seen (Regel 1: nie über einem Weg · Regel 2: Mulde unter Felswand, mit Abfluss) ───

        private class Stream
        {
            public Vector2[] Pts; public float[] Hs, Hw; public Vector2 Lo, Hi; // Hs: Wasserhöhe, Hw: halbe Breite
        }
        private readonly List<Stream> _streams = new();
        private bool _noStreams;

        /// <summary>See in die Mulde unter der höchsten Felswand legen (Kar, Nordseiten bevorzugt), langgestreckt
        /// entlang der Wand. Kein Platz abseits der Wege → kleiner versuchen; geht gar nichts, wird es ein Moor.</summary>
        private void PlaceLake(Area a)
        {
            float wallAng = 0f, best = float.MinValue;
            for (int i = 0; i < 24; i++)
            {
                float ang = Mathf.Tau * i / 24f;
                var q = a.At(ang, 1.4f);
                float score = RawHeight(q) - 150f * (q - a.C).Normalized().Y; // Norden: schattig, kälter
                if (score > best) { best = score; wallAng = ang; }
            }
            // vom großen See zum kleinen: je Größe mehrere Lagen, zuerst an der Wand, dann überall
            for (int t = 0; t < 160; t++)
            {
                float f = (t / 16) / 9f;
                float ang = t % 16 < 10 ? wallAng + _rng.RandfRange(-0.9f, 0.9f) : _rng.RandfRange(0f, Mathf.Tau);
                float lr = Mathf.Lerp(0.5f, 0.24f, f) * Mathf.Min(a.R.X, a.R.Y);
                a.LakeR = new Vector2(lr * _rng.RandfRange(1.1f, 1.6f), lr * _rng.RandfRange(0.7f, 0.95f));
                a.LakeC = a.At(ang, _rng.RandfRange(0.25f, 0.7f));
                a.WallDir = (a.At(ang, 1f) - a.C).Normalized();
                a.LakeRot = a.WallDir.Angle() + Mathf.Pi / 2f;
                a.LakeShape = new Blob(_rng, 0.7f);
                if (LakeFits(a)) { GD.Print($"[Gebirge] Bergsee: {a.LakeR.X:0}×{a.LakeR.Y:0} px, Versuch {t}"); return; }
            }
            GD.Print($"[Gebirge] Bergsee bei {a.C}: kein Platz abseits der Wege – wird Hochmoor");
            a.Kind = Kind.Moor; a.LakeShape = null;
        }

        /// <summary>Liegt der See ganz im Bereich und mit Abstand (Wegbreite + Uferstreifen) zu jedem Weg?</summary>
        private bool LakeFits(Area a)
        {
            var rim = new Vector2[48];
            float reach = 0f;
            for (int i = 0; i < rim.Length; i++)
            {
                rim[i] = a.LakeAt(Mathf.Tau * i / rim.Length, 1.12f); // 1.12: Uferrauschen im Feld
                if (a.Rel(rim[i]) > 1.1f) return false; // darf an die Wand stoßen (Ufer wird freigeschnitten)
                reach = Mathf.Max(reach, rim[i].DistanceTo(a.LakeC));
            }
            foreach (var c in _corridors)
            {
                float clear = c.Width * 1.2f + 40f;
                for (int i = 0; i < c.Pts.Length - 1; i++)
                {
                    float len = c.Pts[i].DistanceTo(c.Pts[i + 1]);
                    int steps = Mathf.Max(1, Mathf.CeilToInt(len / 12f));
                    for (int k = 0; k < steps; k++)
                    {
                        var p = c.Pts[i].Lerp(c.Pts[i + 1], (float)k / steps);
                        if (p.DistanceTo(a.LakeC) > reach + clear + 30f) continue;
                        if (a.LakeRel(p) < 1.12f) return false;
                        foreach (var r in rim) if (r.DistanceTo(p) < clear) return false;
                    }
                }
            }
            return true;
        }

        /// <summary>Abfluss: an der Uferstelle Richtung des tiefsten Passes hinaus, dann neben dem Weg bergab
        /// (nie bergauf). Ohne tieferen Pass bleibt es ein Karsee ohne oberirdischen Abfluss.</summary>
        private void AddOutflow(Area a)
        {
            Corridor bc = null; bool rev = false; float bestH = a.Floor - 10f;
            foreach (var c in _corridors)
            {
                if (c.Pts[0].DistanceTo(a.C) < 1f && c.H1 < bestH) { bestH = c.H1; bc = c; rev = false; }
                if (c.Pts[^1].DistanceTo(a.C) < 1f && c.H0 < bestH) { bestH = c.H0; bc = c; rev = true; }
            }
            if (bc == null) { GD.Print($"[Gebirge] Bergsee bei {a.C}: kein tieferer Pass – Karsee ohne Abfluss"); return; }

            var P = new List<Vector2>(bc.Pts);
            var U = new float[P.Count];
            for (int i = 1; i < P.Count; i++) U[i] = U[i - 1] + P[i - 1].DistanceTo(P[i]);
            var Uo = new List<float>(U);
            if (rev) { P.Reverse(); Uo.Reverse(); }
            float FloorAt(int i) => Mathf.Lerp(bc.H0, bc.H1, SmoothStep(0f, 1f, Uo[i] / bc.Len));
            Area target = null;
            foreach (var o in _areas) if (o != a && o.C.DistanceTo(P[^1]) < 1f) target = o;

            int ie = P.Count - 1;
            for (int i = 0; i < P.Count; i++) if (a.Rel(P[i]) > 0.8f) { ie = i; break; }
            Vector2 Perp(int i) => (P[Math.Min(i + 1, P.Count - 1)] - P[Math.Max(i - 1, 0)]).Normalized().Orthogonal();
            float side = Mathf.Sign(Perp(ie).Dot(a.LakeC - P[ie])); if (side == 0f) side = 1f;
            const float Off = 46f;

            var pts = new List<Vector2>(); var hs = new List<float>(); var hw = new List<float>();
            Vector2 exitP = P[ie] + Perp(ie) * side * Off, src = a.LakeC; float bd = float.MaxValue;
            for (int i = 0; i < 48; i++) { var q = a.LakeAt(Mathf.Tau * i / 48f, 0.85f); float d = q.DistanceTo(exitP); if (d < bd) { bd = d; src = q; } }
            int n0 = Mathf.Max(1, Mathf.CeilToInt(src.DistanceTo(exitP) / 30f));
            for (int k = 0; k < n0; k++) { pts.Add(src.Lerp(exitP, (float)k / n0)); hs.Add(a.Floor); hw.Add(k == 0 ? 11f : 8f); }
            float prevH = a.Floor;
            for (int i = ie; i < P.Count; i++)
            {
                if (target != null && !target.IsEntrance && target.Rel(P[i]) < 0.85f) break; // mündet in den tieferen Bereich
                float h = Mathf.Min(FloorAt(i), prevH);
                if (FloorAt(i) > prevH + 3f) break;                                       // Wasser fließt nie bergauf
                pts.Add(P[i] + Perp(i) * side * Off); hs.Add(h); hw.Add(8f); prevH = h;
            }
            // im Tiefland noch ein Stück weiter und versickern
            if (target != null && target.IsEntrance && pts.Count > 1)
            {
                Vector2 last = pts[^1], dir = (pts[^1] - pts[^2]).Normalized();
                for (int k = 1; k <= 10; k++)
                {
                    dir = dir.Rotated(_rng.RandfRange(-0.25f, 0.25f));
                    last += dir * 45f;
                    pts.Add(last); hs.Add(0f); hw.Add(8f * (1f - k / 11f));
                }
            }
            else for (int k = 0; k < Math.Min(4, hw.Count); k++) hw[hw.Count - 1 - k] *= (k + 1) / 5f;

            Vector2 lo = pts[0], hi = pts[0];
            foreach (var q in pts) { lo = lo.Min(q); hi = hi.Max(q); }
            _streams.Add(new Stream { Pts = pts.ToArray(), Hs = hs.ToArray(), Hw = hw.ToArray(), Lo = lo, Hi = hi });
        }

        /// <summary>Wegführung eines Passes: an jedem Stützpunkt seitlich die tiefste Stelle suchen (Senken,
        /// Sättel), mit Rücksicht auf ruhige Richtungswechsel; danach geglättet und als Kurve abgetastet.</summary>
        private Vector2[] RoutePass(Vector2 a, Vector2 b)
        {
            Vector2 d = b - a, perp = d.Orthogonal().Normalized();
            float L = d.Length();
            int K = Mathf.Max(4, Mathf.RoundToInt(L / 150f));
            var off = new float[K + 1];
            float prev = 0f, bias = _rng.RandfRange(-0.08f, 0.08f) * L; // etwas Eigenwille je Pass
            for (int i = 1; i < K; i++)
            {
                float t = (float)i / K, env = Mathf.Sin(t * Mathf.Pi) * L * 0.32f;
                float best = float.MaxValue, bestO = 0f;
                for (int j = -8; j <= 8; j++)
                {
                    float o = env * j / 8f;
                    float cost = RawHeight(a + d * t + perp * o) + Mathf.Abs(o - prev) * 1.1f + Mathf.Abs(o - bias * Mathf.Sin(t * Mathf.Pi)) * 0.2f;
                    if (cost < best) { best = cost; bestO = o; }
                }
                off[i] = bestO; prev = bestO;
            }
            for (int it = 0; it < 3; it++)
            {
                var o2 = (float[])off.Clone();
                for (int i = 1; i < K; i++) o2[i] = (off[i - 1] + 2f * off[i] + off[i + 1]) * 0.25f;
                off = o2;
            }
            var ctrl = new Vector2[K + 1];
            for (int i = 0; i <= K; i++) ctrl[i] = a + d * ((float)i / K) + perp * off[i];
            var pts = new List<Vector2>();
            for (int i = 0; i < K; i++)
            {
                Vector2 p0 = ctrl[Math.Max(i - 1, 0)], p1 = ctrl[i], p2 = ctrl[i + 1], p3 = ctrl[Math.Min(i + 2, K)];
                for (int k = 0; k < 3; k++)
                {
                    float u = k / 3f, u2 = u * u, u3 = u2 * u;
                    pts.Add(0.5f * (2f * p1 + (p2 - p0) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u2 + (3f * p1 - p0 - 3f * p2 + p3) * u3));
                }
            }
            pts.Add(b);
            return pts.ToArray();
        }

        /// <summary>Wie weit (px) ein Punkt im Massiv liegt; negativ = draußen.</summary>
        private float MassInside(Vector2 p)
        {
            var q = (p - _massC) / _massR;
            float rN = 1f + 0.12f * _warp.GetNoise2D(p.X * 0.8f + 500f, p.Y * 0.8f);
            return (rN - q.Length()) * Mathf.Min(_massR.X, _massR.Y);
        }

        // ─── Höhenkarte ───────────────────────────────────────────────────

        private void BuildField()
        {
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                var p = new Vector2((x + 0.5f) * Cell, (y + 0.5f) * Cell);
                float h = RawHeight(p), path = 0f, water = 0f;
                float lakeFloor = 0f;

                foreach (var a in _areas)
                {
                    if (a.IsEntrance) continue;
                    if (p.DistanceSquaredTo(a.C) > Mathf.Pow(Mathf.Max(a.R.X, a.R.Y) * 3.2f, 2)) continue;
                    float rel = a.Rel(p);
                    if (a.Kind == Kind.Bergsee)
                    {
                        // Talboden umschließt den See: zur Felswand hin nur ein schmaler Saum (Kar), sonst breites Ufer
                        float toWall = SmoothStep(0.2f, 0.9f, (p - a.LakeC).Normalized().Dot(a.WallDir));
                        rel = Mathf.Min(rel, a.LakeRel(p) / Mathf.Lerp(1.6f, 1.15f, toWall));
                    }
                    if (rel > 2.6f) continue;
                    float rN = 1f + 0.08f * _warp.GetNoise2D(p.X * 3f, p.Y * 3f);
                    float outside = (rel - rN) * Mathf.Min(a.R.X, a.R.Y);
                    float floor = a.Floor + _detail.GetNoise2D(p.X, p.Y) * 5f;
                    h = Mathf.Min(h, floor + Mathf.Max(0f, outside) * (2.4f + 0.5f * _detail.GetNoise2D(p.Y, p.X)));
                    if (a.Kind == Kind.Bergsee)
                    {
                        float lN = 1f + 0.1f * _warp.GetNoise2D(p.X * 5f + 700f, p.Y * 5f);
                        water = Mathf.Max(water, 1f - SmoothStep(0.9f, 1.05f, a.LakeRel(p) / lN));
                        lakeFloor = a.Floor;
                    }
                }
                foreach (var c in _corridors)
                {
                    if (p.X < c.Lo.X - 700f || p.Y < c.Lo.Y - 700f || p.X > c.Hi.X + 700f || p.Y > c.Hi.Y + 700f) continue;
                    var (dist, u) = PolyDistance(c.Pts, p);
                    if (dist > 700f) continue;
                    float width = c.Width * (0.8f + 0.4f * (_warp.GetNoise2D(p.X * 4f, p.Y * 4f) + 1f) * 0.5f); // mal enger, mal weiter
                    float floor = Mathf.Lerp(c.H0, c.H1, SmoothStep(0f, 1f, u / c.Len)) + _detail.GetNoise2D(p.X, p.Y) * 5f;
                    h = Mathf.Min(h, Mathf.Max(0f, floor) + Mathf.Max(0f, dist - width) * (2.3f + 0.6f * _detail.GetNoise2D(p.Y, p.X)));
                    path = Mathf.Max(path, 1f - SmoothStep(22f, 34f, dist));
                }
                path = Mathf.Max(path, 1f - SmoothStep(22f, 34f, DistToSegment(p, _start, _startEntrance)));
                if (h > lakeFloor + 14f) water = 0f; // See nur auf dem Talboden, nicht an den Wänden

                // Bäche: graben sich ihr Bett, fließen bergab
                foreach (var s in _streams)
                {
                    if (p.X < s.Lo.X - 60f || p.Y < s.Lo.Y - 60f || p.X > s.Hi.X + 60f || p.Y > s.Hi.Y + 60f) continue;
                    float bd = float.MaxValue, bh = 0f, bw = 0f;
                    for (int k = 0; k < s.Pts.Length - 1; k++)
                    {
                        Vector2 a0 = s.Pts[k], ab = s.Pts[k + 1] - a0;
                        float t = Mathf.Clamp((p - a0).Dot(ab) / Mathf.Max(ab.LengthSquared(), 1e-3f), 0f, 1f);
                        float d = p.DistanceTo(a0 + ab * t);
                        if (d < bd) { bd = d; bh = Mathf.Lerp(s.Hs[k], s.Hs[k + 1], t); bw = Mathf.Lerp(s.Hw[k], s.Hw[k + 1], t); }
                    }
                    if (bd > bw + 60f || bw < 0.5f) continue;
                    h = Mathf.Min(h, bh + Mathf.Max(0f, bd - bw - 4f) * 2.4f);
                    if (h <= bh + 6f) water = Mathf.Max(water, 1f - SmoothStep(bw * 0.5f, bw, bd));
                }

                int i = y * N + x;
                _h[i] = Mathf.Clamp(h, 0f, HMax - 20f);
                _path[i] = path;
                _water[i] = path > 0.3f ? 0f : water; // Weg hat Vorrang: wo ein Bach ihn kreuzt, entsteht eine Furt
            }
        }

        /// <summary>Gebirge ohne Bereiche und Pässe: Massiv, Randgebirge, Einzelberge.</summary>
        private float RawHeight(Vector2 p)
        {
            float d = MassInside(p);
            d = Mathf.Max(d, 480f + 150f * _warp.GetNoise2D(p.Y, 901f) - p.X);
            d = Mathf.Max(d, p.X - (World - 480f - 150f * _warp.GetNoise2D(p.Y, 1201f)));
            d = Mathf.Max(d, 420f + 130f * _warp.GetNoise2D(p.X, 1501f) - p.Y);
            d = Mathf.Max(d, p.Y - (World - 420f - 130f * _warp.GetNoise2D(p.X, 1801f)));
            foreach (var (pc, pr) in _peaks)
                d = Mathf.Max(d, pr + 80f * _warp.GetNoise2D(p.X * 2f, p.Y * 2f) - p.DistanceTo(pc));

            float foot = Mathf.Clamp((d + 120f) / 120f, 0f, 1f) * 30f; // flacher Hangfuß (begehbar)
            if (d <= 0f) return foot;
            float mask = Mathf.Clamp(d / 90f, 0f, 1f);    // steile Felswand am Rand
            float core = Mathf.Clamp(d / 900f, 0f, 1f);   // nach innen höher
            float r = (_ridge.GetNoise2D(p.X, p.Y) + 1f) * 0.5f;
            // Großform: Gipfelgruppen und tiefe Sättel statt eines gleich hohen Plateaus
            float e = (_warp.GetNoise2D(p.X * 2.6f + 3000f, p.Y * 2.6f) + 1f) * 0.5f;
            e = e * e * (3f - 2f * e); // deutlicher getrennt: Gipfelgruppen, dazwischen niedrige Rücken
            return foot + mask * (60f + 520f * core * e) + mask * core * r * (280f + 640f * e) + mask * (r * 160f + _detail.GetNoise2D(p.X, p.Y) * 50f);
        }

        private static float SmoothStep(float a, float b, float x)
        {
            float t = Mathf.Clamp((x - a) / (b - a), 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        /// <summary>Abstand zu einem Linienzug und Bogenlänge des nächsten Punkts.</summary>
        private static (float Dist, float U) PolyDistance(Vector2[] pts, Vector2 p)
        {
            float best = float.MaxValue, bestU = 0f, total = 0f;
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector2 a = pts[i], ab = pts[i + 1] - a;
                float len = ab.Length();
                float t = Mathf.Clamp((p - a).Dot(ab) / (len * len), 0f, 1f);
                float d = p.DistanceTo(a + ab * t);
                if (d < best) { best = d; bestU = total + t * len; }
                total += len;
            }
            return (best, bestU);
        }

        private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp((p - a).Dot(ab) / ab.LengthSquared(), 0f, 1f);
            return p.DistanceTo(a + ab * t);
        }

        // ─── Höhenstufen (Regel 3) ───────────────────────────────────────

        public const float TreeLineBase = 430f, SnowLineBase = 820f;

        /// <summary>Nordhänge (Gelände steigt nach Süden an) liegen im Schatten: Baum- und Schneegrenze tiefer;
        /// Südhänge etwas höher. Großräumig gemessen, damit ganze Bergflanken gleich wirken.</summary>
        private void ComputeCold()
        {
            const int R = 6; // ±48 px
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float hy = (_h[Math.Min(y + R, N - 1) * N + x] - _h[Math.Max(y - R, 0) * N + x]) / (2f * R * Cell);
                float hx = (_h[y * N + Math.Min(x + R, N - 1)] - _h[y * N + Math.Max(x - R, 0)]) / (2f * R * Cell);
                float len = Mathf.Sqrt(hx * hx + hy * hy);
                float aspect = len < 0.03f ? 0f : hy / len * Mathf.Clamp(len / 0.4f, 0f, 1f); // +1 Nordhang, −1 Südhang
                float cold = aspect > 0f ? aspect * 140f : aspect * 60f;
                cold += _warp.GetNoise2D(x * Cell * 1.7f + 900f, y * Cell * 1.7f) * 40f;
                _cold[y * N + x] = cold;
            }
        }

        /// <summary>Test: liegt Seewasser auf oder direkt neben einem Weg? (Bäche zählen nicht, sie kreuzen per Furt.)</summary>
        private void CheckLakeRule()
        {
            int bad = 0; float near = float.MaxValue;
            foreach (var a in _areas)
            {
                if (a.Kind != Kind.Bergsee) continue;
                var rim = new List<Vector2>();
                for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var q = new Vector2((x + 0.5f) * Cell, (y + 0.5f) * Cell);
                    if (_water[y * N + x] > 0.45f && a.LakeRel(q) < 1.3f) rim.Add(q);
                }
                foreach (var c in _corridors)
                    for (int k = 0; k < c.Pts.Length - 1; k++)
                        foreach (var q in rim)
                        {
                            float d = DistToSegment(q, c.Pts[k], c.Pts[k + 1]);
                            near = Mathf.Min(near, d);
                            if (d < 40f) { bad++; break; }
                        }
            }
            GD.Print($"[Gebirge] Regel See/Weg: {(bad == 0 ? "ok" : $"{bad} Wegpunkte am Wasser")} · nächster Seepunkt zum Weg {near:0} px · {_streams.Count} Abflüsse");
        }

        private float TreeLine(Vector2 p) => TreeLineBase - Sample(_cold, p);
        private float SnowLine(Vector2 p) => SnowLineBase - 1.5f * Sample(_cold, p);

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
                    if (_prev[j] != -2 || _water[j] > 0.45f || !Clear(j)) continue;
                    if (!Walk(_h[i], _h[j], k < 4 ? Cell : Cell * 1.414f)) continue;
                    _prev[j] = i;
                    queue.Enqueue(j);
                }
            }
            foreach (var a in _areas)
            {
                // Bergsee: ein Uferpunkt genügt
                bool reached = false;
                foreach (var probe in a.Probes()) if (_prev[Idx(probe)] != -2) { reached = true; break; }
                if (!reached) return a.Kind.ToString();
            }
            return null;
        }

        /// <summary>Weg vom Start zu einem Ziel (Weltpunkte), aus der letzten Breitensuche.</summary>
        private List<Vector2> PathTo(Vector2 target)
        {
            var list = new List<Vector2>();
            int i = Mathf.Clamp((int)(target.Y / Cell), 0, N - 1) * N + Mathf.Clamp((int)(target.X / Cell), 0, N - 1);
            if (_prev[i] == -2) return list;
            while (i >= 0) { list.Add(new Vector2((i % N + 0.5f) * Cell, (i / N + 0.5f) * Cell)); i = _prev[i]; }
            list.Reverse();
            return list;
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
                if (target.IsEntrance) continue;
                // Kandidaten: Wegstellen auf Pässen und Punkte in anderen Bereichen
                var cands = new List<Vector2>();
                foreach (var c in _corridors)
                    for (float u = 0f; u < c.Len; u += 40f) cands.Add(PointAt(c.Pts, u));
                foreach (var o in _areas)
                    if (o != target && !o.IsEntrance)
                        for (int i = 0; i < 12; i++) cands.Add(o.C + new Vector2(o.R.X * 0.6f, 0).Rotated(o.Rot + Mathf.Tau * i / 12f));

                Vector2 best = Vector2.Zero; float bestH = -1f;
                foreach (var p in cands)
                {
                    float h = Height(p);
                    float dy = p.Y - target.C.Y, dist = p.DistanceTo(target.C);
                    if (dy < 250f || dist < 500f || dist > 1900f || h < target.Floor + 20f || h <= bestH || IsWater(p) || _prev[CellIdx(p)] == -2) continue; // Aussichtspunkt muss erreichbar sein
                    if (!VistaSees(p, h, target)) continue;
                    best = p; bestH = h;
                }
                if (bestH >= 0f) _vistas.Add((best, target));
            }
        }

        private static Vector2 PointAt(Vector2[] pts, float u)
        {
            for (int i = 0; i < pts.Length - 1; i++)
            {
                float len = pts[i].DistanceTo(pts[i + 1]);
                if (u <= len) return pts[i].Lerp(pts[i + 1], u / len);
                u -= len;
            }
            return pts[^1];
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

        private Entity Add(string name, Vector2 foot, bool silhouette = false, string folder = "Objects")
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

        private void Populate()
        {
            foreach (var e in _entities) e.Root.QueueFree();
            _entities.Clear();
            _beam = _glow = null;
            var rng = new RandomNumberGenerator { Seed = (ulong)Seed * 7919UL };

            _player = Add("Rusk", _start, silhouette: true);

            bool FreeSpot(Vector2 p, float clear)
            {
                if (IsWater(p) || IsWater(p + new Vector2(0, -40))) return false;
                foreach (var c in _corridors) if (PolyDistance(c.Pts, p).Dist < clear) return false;
                return DistToSegment(p, _start, _startEntrance) > clear && p.DistanceTo(_start) > 240f;
            }
            // Höhenstufen: Bäume nur unter der Baumgrenze, verschneit nahe der Schneegrenze; darüber Zwergsträucher
            string Tree(Vector2 p, int k)
            {
                float h = Height(p);
                if (h > TreeLine(p)) return null;
                return h > SnowLine(p) - 320f ? $"SnowPine{1 + k % 4}" : $"Pine{1 + k % 4}";
            }
            string Shrub(Vector2 p, int k) => Height(p) < TreeLine(p) + 110f ? $"Bush{1 + k % 4}" : null;
            float Flat(Vector2 p) => Mathf.Abs(Height(p + new Vector2(30, 0)) - Height(p - new Vector2(30, 0))) + Mathf.Abs(Height(p + new Vector2(0, 30)) - Height(p - new Vector2(0, 30)));

            foreach (var a in _areas)
            {
                if (a.IsEntrance) continue;
                Vector2 At(float ang, float r) => a.At(ang, r);
                switch (a.Kind)
                {
                    case Kind.Schmiede:
                        var hearth = Add("Forge_Hearth", a.C, folder: "Places");
                        Add("Forge_Anvil", a.C + new Vector2(-40, 90), folder: "Places");
                        foreach (var o in new[] { new Vector2(-170, -110), new Vector2(170, -110), new Vector2(-190, 120), new Vector2(190, 120) })
                            Add("Forge_Pillar", a.C + o, folder: "Places");
                        _beam = new Sprite2D { Texture = BeamTexture(), Centered = false, Offset = new Vector2(-28, -900), Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add } };
                        _glow = new Sprite2D { Texture = GlowTexture(), Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add }, Position = new Vector2(0, -60) };
                        hearth.Sprite.AddChild(_beam);
                        hearth.Sprite.AddChild(_glow);
                        break;
                    case Kind.Arena:
                        // Ring aus Monolithen, Knochen in der Mitte
                        for (int i = 0; i < 9; i++)
                        {
                            var p = At(Mathf.Tau * i / 9f + 0.2f, 0.74f);
                            if (FreeSpot(p, 110f)) Add($"Monolith{1 + i % 3}", p);
                        }
                        Add("Ribs1", a.C + new Vector2(-60, 20));
                        Add("BoneRock1", a.C + new Vector2(70, -30));
                        break;
                    case Kind.Bergsee:
                        for (int i = 0; i < 26; i++)
                        {
                            // ums Ufer verteilt, Schilf nah am Wasser
                            var p = a.LakeAt(rng.RandfRange(0, Mathf.Tau), i % 3 == 0 ? rng.RandfRange(1.08f, 1.2f) : rng.RandfRange(1.25f, 1.7f));
                            if (a.Rel(p) > 0.92f) continue;
                            if (!FreeSpot(p, 90f) || Flat(p) > 25f) continue;
                            if (i % 3 != 0 && (p - a.LakeC).Y > 0f && rng.Randf() < 0.7f) continue; // vorderes Ufer meist frei: See bleibt sichtbar
                            string name = i % 3 == 0 ? $"Reed{1 + i % 3}" : Tree(p, i) ?? Shrub(p, i);
                            if (name != null) Add(name, p);
                        }
                        break;
                    case Kind.Moor:
                        // Hochmoor: Schilf, Büsche, vereinzelt Krüppelbäume
                        for (int i = 0; i < 30; i++)
                        {
                            var p = At(rng.RandfRange(0, Mathf.Tau), Mathf.Sqrt(rng.Randf()) * 0.9f);
                            if (!FreeSpot(p, 90f) || Flat(p) > 25f) continue;
                            int k = rng.RandiRange(0, 9);
                            string name = k < 6 ? $"Reed{1 + k % 3}" : k < 9 ? Shrub(p, k) : Tree(p, k);
                            if (name != null) Add(name, p);
                        }
                        break;
                    case Kind.Hochtal:
                        for (int i = 0; i < 26; i++)
                        {
                            var p = At(rng.RandfRange(0, Mathf.Tau), Mathf.Sqrt(rng.Randf()) * 0.92f);
                            if (!FreeSpot(p, 110f) || Flat(p) > 25f) continue;
                            int k = rng.RandiRange(0, 9);
                            string name = k < 6 ? Tree(p, k) ?? Shrub(p, k) : k < 8 ? Shrub(p, k) : $"Rock{1 + k % 4}";
                            Add(name ?? $"Rock{1 + k % 4}", p);
                        }
                        break;
                }
            }

            // Tiefland: Laubwald im Süden, Nadelwald im Norden, Felsen
            for (int i = 0; i < 1100; i++)
            {
                var p = new Vector2(rng.RandfRange(300, World - 300), rng.RandfRange(300, World - 300));
                if (Height(p) > 0.5f || Height(p + new Vector2(0, -60)) > 0.5f || !FreeSpot(p, 130f)) continue;
                int k = rng.RandiRange(0, 99);
                string name = k < 55 ? (p.Y < _massC.Y ? $"Pine{1 + k % 4}" : $"Tree{1 + k % 6}") : k < 80 ? $"Bush{1 + k % 4}" : k < 92 ? $"Rock{1 + k % 4}" : $"Boulder{1 + k % 2}";
                Add(name, p);
            }
        }

        /// <summary>Kann Gelände vor (südlich von) diesem Punkt hoch genug aufragen, um ihn zu verdecken?</summary>
        private bool MayBeHidden(Vector2 foot, float h)
        {
            for (float dy = 0f; dy < HMax; dy += 24f)
            for (float dx = -220f; dx <= 220f; dx += 55f)
                if (Height(foot + new Vector2(dx, dy)) > h + dy * 0.5f + 10f) return true;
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
            if (IsWater(p) || SlopeAt(p) > StepSlope) return false;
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
            if (!Walkable(p)) return SlopeAt(p + step) <= SlopeAt(p) + 0.01f && !IsWater(p + step) ? p + step : p;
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

        private Vector2 InputDir()
        {
            if (_autoTarget is Vector2 target) { var d = target - _pp; return d.Length() > 1f ? d.Normalized() : d; }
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
            float dt = (float)delta;
            Vector2 dir = InputDir();
            if (dir != Vector2.Zero)
            {
                Vector2 step = dir * Speed * (_shotDir != null ? 2.5f : 1f) * dt;
                // in Teilschritten, damit schnelle Bewegung (Testlauf) nicht durch dünne Wände rutscht
                int parts = Mathf.Max(1, Mathf.CeilToInt(step.Length() / 4f));
                for (int i = 0; i < parts; i++) _pp = Move(_pp, step / parts);
                if (_shotDir != null) _maxSlope = Mathf.Max(_maxSlope, SlopeAt(_pp));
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
            float zoom = _overview > 0f ? _overview : Mathf.Lerp(1f, 0.66f, high) * Mathf.Lerp(1f, 0.7f, vista);
            if (_overview > 0f) camTarget = _massC;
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
            foreach (var e in _entities)
            {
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

            string where = "Tiefland";
            foreach (var a in _areas)
                if (!a.IsEntrance && a.Rel(_pp) < 1.1f) where = a.Kind.ToString();
            _hud.Text = $"Gebirgsprobe · Seed {Seed} · {where} · Höhe {_ph:0}" +
                        (vista > 0.3f ? $" · Aussichtspunkt: dort liegt {Describe(vistaTarget)}" : "") +
                        $"\nR neue Welt · T Absinken {(_sinkOn ? "an" : "aus")} · C Sichtbereich {(_cutOn ? "an" : "aus")}";

            ShotStep(dt);
        }

        private static string Describe(Area a) => a.Kind switch
        {
            Kind.Schmiede => "eine Legendäre Schmiede",
            Kind.Arena    => "die Arena eines Legendären Gegners",
            Kind.Bergsee  => "ein Bergsee",
            Kind.Moor     => "ein Hochmoor",
            _             => "ein Hochtal",
        };

        // ─── Testbilder (nur mit --shots=…) ───────────────────────────────

        private string _shotDir;
        private bool _snap = true;
        private float _overview;
        private Vector2? _autoTarget;
        private List<Vector2> _route;
        private int _routeIndex;
        private float _shotTimer;
        private int _seedNo, _step;
        private List<(string Name, Vector2 Goal, bool SinkCompare)> _goals;
        private static readonly int[] ShotSeeds = { 4242, 1337, 9001 };

        private void ShotStep(float dt)
        {
            if (_shotDir == null) return;
            _shotTimer += dt;
            if (HugStep(dt)) return;
            if (_goals == null)
            {
                if (_seedNo > 0 && _shotTimer < 0.1f) return;
                if (_seedNo >= ShotSeeds.Length) { GetTree().Quit(); return; }
                if (_seedNo > 0 || Seed != ShotSeeds[0]) Generate(ShotSeeds[_seedNo]);
                _goals = new() { ("uebersicht", Vector2.Zero, false) };
                // Um einen Einzelberg herum: nördlich davon (Berg „hinter der Kamera“)
                if (_peaks.Count > 0)
                {
                    var (c, r) = _peaks[0];
                    foreach (var off in new[] { new Vector2(0, -(r + 260)), new Vector2(r + 260, 0), new Vector2(-(r + 260), 0) })
                        if (Height(c + off) < 1f && PathTo(c + off).Count > 0) { _goals.Add(("einzelberg_nord", c + off, true)); break; }
                }
                foreach (var v in _vistas) _goals.Add(($"aussicht_{v.Target.Kind}", v.At, false));
                foreach (var a in _areas)
                    if (!a.IsEntrance)
                    {
                        Vector2 at = a.C;
                        foreach (var probe in a.Probes()) if (_prev[CellIdx(probe)] != -2) { at = probe; break; }
                        _goals.Add(($"bereich_{a.Kind}", at, false));
                    }
                _step = 0; _shotTimer = 0f; _route = null;
            }
            if (_step >= _goals.Count) { _goals = null; _seedNo++; _shotTimer = 0f; _overview = 0f; return; }

            var (name, goal, compare) = _goals[_step];
            string file = $"{_seedNo + 1}_{Seed}_{_step}_{name}";
            if (name == "uebersicht")
            {
                _overview = 0.13f; _sinkOn = false; _cutOn = false;
                if (_shotTimer > 1.2f) { Capture(file); _overview = 0f; _cutOn = true; _snap = true; NextGoal(); }
                return;
            }
            if (_route == null)
            {
                // Wegsuche ab aktueller Position
                var save = _start; _start = _pp; CheckReachable(); _start = save;
                _route = PathTo(goal); _routeIndex = 0; _shotTimer = 0f;
                if (_route.Count == 0) { GD.Print($"[Gebirge] FEHLER: kein Weg zu {name}"); NextGoal(); return; }
            }
            if (_routeIndex < _route.Count)
            {
                // nächsten Wegpunkt in einem Fenster voraus suchen, dann ein Stück davor anpeilen
                int best = _routeIndex; float bestD = float.MaxValue;
                for (int i = _routeIndex; i < Mathf.Min(_route.Count, _routeIndex + 40); i++)
                    if (_pp.DistanceTo(_route[i]) < bestD) { bestD = _pp.DistanceTo(_route[i]); best = i; }
                _routeIndex = best;
                // möglichst weit voraus zielen, aber nur auf frei erreichbare Punkte (keine Ecken abschneiden)
                int ahead = Mathf.Min(_routeIndex + 1, _route.Count - 1);
                for (int k = Mathf.Min(_routeIndex + 4, _route.Count - 1); k > _routeIndex + 1; k--)
                    if (LineWalkable(_pp, _route[k])) { ahead = k; break; }
                _autoTarget = _route[ahead];
                if (_pp.DistanceTo(goal) < 30f) _routeIndex = _route.Count;
                if (_shotTimer > 60f) { var nx = _route[Mathf.Min(_routeIndex + 4, _route.Count - 1)]; GD.Print($"[Gebirge]   hier begehbar {Walkable(_pp)} Steigung {SlopeAt(_pp):0.00} · Ziel {_autoTarget} begehbar {Walkable(_autoTarget ?? _pp)} · Wegpunkt {nx} begehbar {Walkable(nx)} Steigung {SlopeAt(nx):0.00} Höhe {Height(nx):0} · Abstand {_pp.DistanceTo(nx):0}"); GD.Print($"[Gebirge] FEHLER: steckt fest auf dem Weg zu {name} bei {_pp} Höhe {_ph:0}"); NextGoal(); }
                return;
            }
            _autoTarget = null;
            if (_shotTimer < 99f) _shotTimer = 99f; // Ankunft: kurz warten, bis die Kamera nachgezogen hat
            if (_shotTimer > 102.5f)
            {
                Capture(file);
                if (compare) _hugPhase = 0;
                if (compare) { _cutOn = false; _goals.Insert(_step + 1, (name + "_ohne_sichtbereich", goal, false)); NextGoal(); _route = new List<Vector2>(); _routeIndex = 1; _shotTimer = 99f; return; }
                _cutOn = true;
                NextGoal();
            }
        }

        private float _maxSlope;

        // Testlauf: schräg gegen den Hang drücken und messen, ob die Figur daran entlanggleitet
        private int _hugPhase = -1; private float _hugT; private Vector2 _hugFrom;
        private bool HugStep(float dt)
        {
            if (_hugPhase < 0) return false;
            var dirs = new[] { new Vector2(0.6f, 0.8f), new Vector2(-0.6f, 0.8f), new Vector2(0f, 1f) };
            if (_hugT == 0f) { _hugFrom = _pp; _maxSlope = 0f; }
            _cutOn = true;
            _hugT += dt;
            _autoTarget = _pp + dirs[_hugPhase] * 100f;
            if (_hugT > 2f)
            {
                GD.Print($"[Gebirge] Hang-Test {dirs[_hugPhase]}: {_hugFrom.DistanceTo(_pp):0} px gelaufen, Höhe {_ph:0}, steilster Stand {_maxSlope:0.00}");
                if (_cutOn) Capture($"{_seedNo + 1}_{Seed}_hang_{_hugPhase}");
                _hugT = 0f; _hugPhase++;
                if (_hugPhase >= dirs.Length) { _hugPhase = -1; _autoTarget = null; _cutOn = false; }
            }
            return true;
        }

        private bool LineWalkable(Vector2 a, Vector2 b)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(a.DistanceTo(b) / 4f));
            for (int i = 1; i <= n; i++) if (!Walkable(a.Lerp(b, (float)i / n))) return false;
            return true;
        }

        private void NextGoal() { _step++; _route = null; _shotTimer = 0f; _autoTarget = null; }

        private void Capture(string name)
        {
            DirAccess.MakeDirRecursiveAbsolute(_shotDir);
            GetViewport().GetTexture().GetImage().SavePng($"{_shotDir}/{name}.png");
            GD.Print($"[Gebirge] Bild {name}: Boden {_pp} Höhe {_ph:0} steilster Stand {_maxSlope:0.00} Zoom {_cam.Zoom.X:0.00} FPS {Engine.GetFramesPerSecond()}");
            _maxSlope = 0f;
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
