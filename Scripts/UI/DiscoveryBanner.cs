using Godot;
using System.Collections.Generic;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Kurze Einblendung beim Entdecken eines Ortes (Dorf, Legendäre Schmiede):
    /// kleine Überschrift, großer Name, zwei Zierlinien, die von der Mitte aus wachsen.
    /// Mehrere Funde hintereinander werden nacheinander gezeigt.
    /// Liegt im oberen Drittel, damit das Spielfeld um die Figuren frei bleibt.
    /// </summary>
    public partial class DiscoveryBanner : CanvasLayer
    {
        private const float FadeIn = 0.45f, Hold = 2.6f, FadeOut = 0.9f;

        private static DiscoveryBanner _instance;

        private readonly Queue<(string Kicker, string Name, Color Color)> _queue = new();
        private Control _root;
        private Label   _kicker;
        private Label   _name;
        private Control _lines;
        private float   _t = -1f;
        private Color   _color = Colors.White;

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

            _root = new Control
            {
                AnchorLeft = 0f, AnchorRight = 1f, AnchorTop = 0.16f, AnchorBottom = 0.16f,
                OffsetTop = -10f, OffsetBottom = 80f,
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
                _t = 0f;
            }

            _t += (float)delta;
            float total = FadeIn + Hold + FadeOut;
            float alpha = _t < FadeIn ? _t / FadeIn
                        : _t < FadeIn + Hold ? 1f
                        : 1f - (_t - FadeIn - Hold) / FadeOut;
            _root.Modulate = new Color(1, 1, 1, Mathf.Clamp(alpha, 0f, 1f));
            // Name gleitet leicht nach oben ein
            _root.Position = new Vector2(0, 10f * (1f - Mathf.Clamp(_t / FadeIn, 0f, 1f)));

            if (_lines is BannerLines bl)
            {
                bl.Progress = Mathf.Clamp(_t / (FadeIn + 0.6f), 0f, 1f);
                bl.LineColor = _color;
                bl.QueueRedraw();
            }

            if (_t >= total) _t = -1f;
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
