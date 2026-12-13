using Godot;
using System.Collections.Generic;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Kurze Einblendung beim Entdecken eines Ortes (Dorf, Legendäre Schmiede, Turm, Hort – keine einfachen Caches) in der Bildschirmmitte:
    /// kleine Überschrift, großer Name, zwei Zierlinien – dahinter eine kleine Effektanimation
    /// (Lichtblitz, Druckwelle, sich drehende Strahlen, Funken) in der Farbe der Entdeckung.
    /// Mehrere Funde hintereinander werden nacheinander gezeigt.
    /// </summary>
    public partial class DiscoveryBanner : CanvasLayer
    {
        private const float FadeIn = 0.35f, Hold = 2.3f, FadeOut = 0.8f;

        private static DiscoveryBanner _instance;

        private readonly Queue<(string Kicker, string Name, Color Color)> _queue = new();
        private Control   _root;
        private BannerFx  _fx;
        private Label     _kicker;
        private Label     _name;
        private BannerLines _lines;
        private float     _t = -1f;
        private Color     _color = Colors.White;

        /// <summary>Einblendung anfordern (ohne Banner in der Szene passiert nichts).</summary>
        public static void Show(string kicker, string name, Color color)
        {
            if (_instance == null || !IsInstanceValid(_instance)) return;
            _instance._queue.Enqueue((kicker, name, color));
        }

        public override void _EnterTree() => _instance = this;
        public override void _ExitTree() { if (_instance == this) _instance = null; }

        public override void _Ready()
        {
            Layer = 40;
            ProcessMode = ProcessModeEnum.Always;

            // Effekt füllt den ganzen Bildschirm (zeichnet um die Mitte), Text liegt darüber
            _fx = new BannerFx { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
            AddChild(_fx);
            _fx.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

            _root = new Control
            {
                AnchorLeft = 0f, AnchorRight = 1f, AnchorTop = 0.5f, AnchorBottom = 0.5f,
                OffsetTop = -50f, OffsetBottom = 50f,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Modulate = new Color(1, 1, 1, 0),
            };
            AddChild(_root);

            var box = new VBoxContainer
            {
                AnchorRight = 1f, AnchorBottom = 1f,
                Alignment = BoxContainer.AlignmentMode.Center,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            box.AddThemeConstantOverride("separation", 2);
            _root.AddChild(box);

            _kicker = new Label { HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
            MenuStyle.StyleOutlined(_kicker, 14, MenuStyle.TextNormal);
            box.AddChild(_kicker);

            _name = new Label { HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
            MenuStyle.StyleTitle(_name, 34);
            box.AddChild(_name);

            _lines = new BannerLines { CustomMinimumSize = new Vector2(0, 10), MouseFilter = Control.MouseFilterEnum.Ignore };
            box.AddChild(_lines);
        }

        public override void _Process(double delta)
        {
            if (_t < 0f)
            {
                if (_queue.Count == 0) return;
                var (kicker, name, color) = _queue.Dequeue();
                _kicker.Text = kicker.ToUpperInvariant();
                _name.Text   = name;
                _color       = color;
                _name.AddThemeColorOverride("font_color", color.Lerp(Colors.White, 0.35f));
                _fx.Start(color);
                _t = 0f;
            }

            _t += (float)delta;
            float total = FadeIn + Hold + FadeOut;
            float alpha = _t < FadeIn ? _t / FadeIn
                        : _t < FadeIn + Hold ? 1f
                        : 1f - (_t - FadeIn - Hold) / FadeOut;
            alpha = Mathf.Clamp(alpha, 0f, 1f);
            _root.Modulate = new Color(1, 1, 1, alpha);

            // Kurzer „Stempel“: Text setzt etwas zu groß ein und federt auf Normalgröße zurück
            float k = Mathf.Clamp(_t / FadeIn, 0f, 1f);
            float s = 1f + 0.35f * Mathf.Pow(1f - k, 3f) - 0.06f * Mathf.Sin(k * Mathf.Pi);
            _root.PivotOffset = _root.Size / 2f;
            _root.Scale = new Vector2(s, s);

            _fx.Time  = _t;
            _fx.Alpha = alpha;
            _fx.QueueRedraw();

            _lines.Progress  = Mathf.Clamp(_t / (FadeIn + 0.6f), 0f, 1f);
            _lines.LineColor = _color;
            _lines.QueueRedraw();

            if (_t >= total) { _t = -1f; _fx.Visible = false; }
        }
    }

    /// <summary>
    /// Effekt hinter dem Entdeckungs-Banner: dunkles Band für Lesbarkeit, Lichtblitz,
    /// Druckwelle, langsam drehende Strahlen und nach außen fliegende Funken.
    /// </summary>
    public partial class BannerFx : Control
    {
        public float Time;
        public float Alpha = 1f;
        private Color _color = Colors.White;

        private struct Spark { public float Angle, Speed, Size, Delay; }
        private readonly List<Spark> _sparks = new();
        private float _spin;
        private static readonly Color Outline = new("1B051C");

        private static GradientTexture2D _band;
        private static GradientTexture2D BandTexture => _band ??= new GradientTexture2D
        {
            Width = 128, Height = 64,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(0.5f, 0f),
            Gradient = new Gradient
            {
                Offsets = new[] { 0f, 0.45f, 1f },
                Colors  = new[] { new Color(0.02f, 0.05f, 0.07f, 0.66f), new Color(0.02f, 0.05f, 0.07f, 0.5f), new Color(0.02f, 0.05f, 0.07f, 0f) },
            },
        };

        public void Start(Color color)
        {
            _color = color;
            _sparks.Clear();
            var rng = new RandomNumberGenerator();
            int n = 18;
            for (int i = 0; i < n; i++)
                _sparks.Add(new Spark
                {
                    Angle = Mathf.Tau * i / n + rng.RandfRange(-0.15f, 0.15f),
                    Speed = rng.RandfRange(120f, 260f),
                    Size  = rng.RandfRange(2.5f, 5f),
                    Delay = rng.RandfRange(0f, 0.15f),
                });
            _spin = rng.Randf() * Mathf.Tau;
            Time = 0f;
            Visible = true;
        }

        public override void _Draw()
        {
            Vector2 c = Size / 2f;
            float t = Time;

            // Dunkles Band, an den Enden ausgeblendet – Schrift bleibt über jedem Boden lesbar
            // Weicher, elliptischer Schatten: Mitte dunkel, zu allen Rändern hin durchsichtig
            DrawTextureRect(BandTexture, new Rect2(c.X - 420f, c.Y - 66f, 840f, 132f), false, new Color(1, 1, 1, Alpha));

            // Sich langsam drehende Lichtstrahlen
            float rayA = Mathf.Clamp(t / 0.3f, 0f, 1f) * Alpha * 0.22f;
            if (rayA > 0.01f)
            {
                int rays = 10;
                float rot = _spin + t * 0.35f;
                float len = 150f + 30f * Mathf.Clamp(t / 0.5f, 0f, 1f);
                for (int i = 0; i < rays; i++)
                {
                    float a = rot + Mathf.Tau * i / rays;
                    float w = 0.09f;
                    var p1 = c + Vector2.FromAngle(a - w) * len;
                    var p2 = c + Vector2.FromAngle(a + w) * len;
                    DrawPolygon(new[] { c, p1, p2 },
                        new[] { new Color(_color, rayA), new Color(_color, 0f), new Color(_color, 0f) });
                }
            }

            // Lichtblitz am Anfang
            float flash = 1f - Mathf.Clamp(t / 0.45f, 0f, 1f);
            if (flash > 0f)
            {
                for (int i = 4; i >= 1; i--)
                    DrawCircle(c, 26f * i * (1.2f - flash * 0.4f), new Color(_color.Lerp(Colors.White, 0.5f), 0.10f * flash));
            }

            // Druckwelle: zwei Ringe, die nach außen laufen und verblassen
            for (int r = 0; r < 2; r++)
            {
                float rt = Mathf.Clamp((t - r * 0.14f) / 0.75f, 0f, 1f);
                if (rt <= 0f || rt >= 1f) continue;
                float ease = 1f - Mathf.Pow(1f - rt, 3f);
                float radius = 30f + 230f * ease;
                float a = (1f - rt) * 0.8f;
                DrawArc(c, radius, 0f, Mathf.Tau, 64, new Color(Outline, a * 0.6f), 5f - 2f * rt);
                DrawArc(c, radius, 0f, Mathf.Tau, 64, new Color(_color, a), 3f - 1.5f * rt);
            }

            // Funken: kleine Rauten fliegen nach außen, werden langsamer und verglimmen
            foreach (var s in _sparks)
            {
                float st = t - s.Delay;
                if (st <= 0f || st > 1.3f) continue;
                float life = st / 1.3f;
                float dist = 40f + s.Speed * (1f - Mathf.Exp(-st * 2.6f));
                // Breiter als hoch verteilen, damit die Funken zum Band passen
                var p = c + new Vector2(Mathf.Cos(s.Angle) * dist * 1.7f, Mathf.Sin(s.Angle) * dist * 0.75f);
                float size = s.Size * (1f - life * 0.6f);
                float a = Alpha * (1f - life);
                var col = new Color(_color.Lerp(Colors.White, 0.4f * (1f - life)), a);
                var d = new[] { p + new Vector2(0, -size), p + new Vector2(size, 0), p + new Vector2(0, size), p + new Vector2(-size, 0) };
                DrawColoredPolygon(d, col);
                DrawPolyline(new[] { d[0], d[1], d[2], d[3], d[0] }, new Color(Outline, a * 0.8f), 1f);
            }
        }
    }

    /// <summary>Zwei Linien, die von der Mitte nach außen wachsen, mit Raute in der Mitte.</summary>
    public partial class BannerLines : Control
    {
        public float Progress;
        public Color LineColor = Colors.White;

        public override void _Draw()
        {
            float cx = Size.X / 2f, cy = Size.Y / 2f;
            float len = 220f * (1f - Mathf.Pow(1f - Progress, 3f));
            var c = new Color(LineColor, 0.85f);
            DrawLine(new Vector2(cx - 12f, cy), new Vector2(cx - 12f - len, cy), new Color(0, 0, 0, 0.6f), 4f);
            DrawLine(new Vector2(cx + 12f, cy), new Vector2(cx + 12f + len, cy), new Color(0, 0, 0, 0.6f), 4f);
            DrawLine(new Vector2(cx - 12f, cy), new Vector2(cx - 12f - len, cy), c, 2f);
            DrawLine(new Vector2(cx + 12f, cy), new Vector2(cx + 12f + len, cy), c, 2f);
            var d = new[] { new Vector2(cx, cy - 6), new Vector2(cx + 6, cy), new Vector2(cx, cy + 6), new Vector2(cx - 6, cy) };
            DrawColoredPolygon(d, c);
            DrawPolyline(new[] { d[0], d[1], d[2], d[3], d[0] }, new Color("1B051C"), 1.5f);
        }
    }
}
