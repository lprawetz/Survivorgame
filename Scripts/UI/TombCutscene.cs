using Godot;
using System;
using SurvivorGame.Characters;
using SurvivorGame.Core;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Kurze Zwischensequenz beim Öffnen eines Sarkophags im Grab der Helden.
    /// Das Spiel pausiert währenddessen (PauseController.Cutscene).
    ///
    /// Ablauf (ca. 6 s, ab 1,5 s mit beliebiger Taste überspringbar):
    ///   0,0 s  Bild dunkelt ab, Kinobalken fahren ein
    ///   0,4 s  Lichtsäule und Runenring in der Elementfarbe des Helden
    ///   1,3 s  Lichtblitz – der Held erscheint als Silhouette im Licht
    ///   1,9 s  Farbe kehrt zurück, „BEFREIT", Name, Element/Rolle, erster Satz der Biografie
    ///   5,6 s  Ausblenden, Spiel läuft weiter
    ///
    /// Alles wird im Code gebaut; als Bild dient das Porträt des Charakters (sonst sein Sprite).
    /// </summary>
    public partial class TombCutscene : CanvasLayer
    {
        private const float SkipAfter = 1.5f;

        private CharacterData _character;
        private Color         _color;
        private Action        _onFinished;

        private Control     _root;
        private ColorRect   _dim;
        private ColorRect   _barTop;
        private ColorRect   _barBottom;
        private ColorRect   _flash;
        private Control     _stage;     // zeichnet Lichtsäule + Runenring
        private TextureRect _portrait;
        private Label       _title;
        private Label       _name;
        private Label       _subtitle;
        private Label       _quote;
        private Label       _skipHint;

        private float _light;      // 0–1 Stärke der Lichtsäule
        private float _ring;       // 0–1 Größe des Runenrings
        private float _time;
        private bool  _closing;
        private Tween _tween;

        /// <summary>Startet die Sequenz. onFinished läuft, nachdem das Spiel wieder weiterläuft.</summary>
        public static TombCutscene Play(Node host, CharacterData character, Color color, Action onFinished = null)
        {
            var scene = new TombCutscene { _character = character, _color = color, _onFinished = onFinished };
            host.GetTree().Root.AddChild(scene);
            return scene;
        }

        public override void _Ready()
        {
            ProcessMode = ProcessModeEnum.Always;
            Layer       = 20;
            PauseController.Request(this, PauseController.Cutscene);
            Build();
            RunTimeline();
        }

        public override void _ExitTree()
        {
            if (PauseController.IsPausedFor(PauseController.Cutscene))
                PauseController.Release(this, PauseController.Cutscene);
        }

        public override void _Process(double delta)
        {
            _time += (float)delta;
            _stage.QueueRedraw();
            _skipHint.Visible = !_closing && _time >= SkipAfter;
        }

        public override void _Input(InputEvent e)
        {
            if (_closing || _time < SkipAfter) return;
            bool pressed = (e is InputEventKey k && k.Pressed && !k.Echo) ||
                           (e is InputEventJoypadButton j && j.Pressed) ||
                           (e is InputEventMouseButton m && m.Pressed);
            if (!pressed) return;
            GetViewport().SetInputAsHandled();
            Close();
        }

        // ─── Aufbau ───────────────────────────────────────────────────────

        private void Build()
        {
            _root = new Control { MouseFilter = Control.MouseFilterEnum.Stop };
            _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            AddChild(_root);

            _dim = FullRect(new Color(0.01f, 0.02f, 0.04f, 0f));

            _stage = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
            _stage.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            _stage.Draw += DrawStage;
            _root.AddChild(_stage);

            _portrait = new TextureRect
            {
                ExpandMode   = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode  = TextureRect.StretchModeEnum.KeepAspectCentered,
                AnchorLeft   = 0.5f, AnchorRight = 0.5f, AnchorTop = 0.5f, AnchorBottom = 0.5f,
                OffsetLeft   = -150f, OffsetRight = 150f, OffsetTop = -250f, OffsetBottom = 50f,
                PivotOffset  = new Vector2(150f, 150f),
                Modulate     = new Color(0f, 0f, 0f, 0f), // startet als unsichtbare Silhouette
                MouseFilter  = Control.MouseFilterEnum.Ignore,
            };
            // Porträt bevorzugt, sonst die Spielfigur
            string imagePath = _character == null ? null
                : ResourceLoader.Exists(_character.PortraitPath) ? _character.PortraitPath : _character.SpritePath;
            if (imagePath != null && ResourceLoader.Exists(imagePath))
                _portrait.Texture = GD.Load<Texture2D>(imagePath);
            _portrait.TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps;
            _root.AddChild(_portrait);

            _title    = CenteredLabel("BEFREIT", 18, 0.5f, 70f);
            _title.AddThemeColorOverride("font_color", _color.Lerp(Colors.White, 0.35f));
            _name     = CenteredLabel(_character?.DisplayName ?? "", 40, 0.5f, 92f);
            _subtitle = CenteredLabel(_character == null ? "" :
                            $"{_character.Element.ToGerman()} · {_character.Role}", 16, 0.5f, 142f);
            _subtitle.AddThemeColorOverride("font_color", _color.Lerp(Colors.White, 0.5f));
            _quote    = CenteredLabel(FirstSentence(_character?.Description), 15, 0.5f, 172f);
            _quote.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _quote.OffsetLeft  = -340f;
            _quote.OffsetRight = 340f;
            _quote.AddThemeColorOverride("font_color", new Color(0.85f, 0.87f, 0.9f));

            _barTop    = Bar(top: true);
            _barBottom = Bar(top: false);

            _skipHint = new Label
            {
                Text                = "Taste drücken zum Fortfahren",
                AnchorLeft          = 1f, AnchorRight = 1f, AnchorTop = 1f, AnchorBottom = 1f,
                OffsetLeft          = -260f, OffsetRight = -20f, OffsetTop = -40f, OffsetBottom = -16f,
                HorizontalAlignment = HorizontalAlignment.Right,
                Modulate            = new Color(1f, 1f, 1f, 0.6f),
                Visible             = false,
            };
            _skipHint.AddThemeFontSizeOverride("font_size", 12);
            _root.AddChild(_skipHint);

            _flash = FullRect(new Color(1f, 1f, 1f, 0f));

            foreach (var label in new[] { _title, _name, _subtitle, _quote })
                label.Modulate = new Color(1f, 1f, 1f, 0f);
        }

        private ColorRect FullRect(Color color)
        {
            var rect = new ColorRect { Color = color, MouseFilter = Control.MouseFilterEnum.Ignore };
            rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            _root.AddChild(rect);
            return rect;
        }

        private ColorRect Bar(bool top)
        {
            var bar = new ColorRect
            {
                Color        = Colors.Black,
                AnchorLeft   = 0f, AnchorRight = 1f,
                AnchorTop    = top ? 0f : 1f, AnchorBottom = top ? 0f : 1f,
                OffsetTop    = 0f, OffsetBottom = 0f,
                MouseFilter  = Control.MouseFilterEnum.Ignore,
            };
            _root.AddChild(bar);
            return bar;
        }

        private Label CenteredLabel(string text, int size, float anchorY, float offsetY)
        {
            var label = new Label
            {
                Text                = text,
                HorizontalAlignment = HorizontalAlignment.Center,
                AnchorLeft          = 0.5f, AnchorRight = 0.5f, AnchorTop = anchorY, AnchorBottom = anchorY,
                OffsetLeft          = -300f, OffsetRight = 300f, OffsetTop = offsetY, OffsetBottom = offsetY + size + 12f,
                MouseFilter         = Control.MouseFilterEnum.Ignore,
            };
            label.AddThemeFontSizeOverride("font_size", size);
            label.AddThemeConstantOverride("outline_size", 6);
            label.AddThemeColorOverride("font_outline_color", Colors.Black);
            _root.AddChild(label);
            return label;
        }

        private static string FirstSentence(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            int end = text.IndexOf(". ", StringComparison.Ordinal);
            return end > 0 ? $"„{text[..(end + 1)]}“" : $"„{text}“";
        }

        // ─── Zeitleiste ───────────────────────────────────────────────────

        private void RunTimeline()
        {
            const float barHeight = 80f;
            _tween = CreateTween().SetPauseMode(Tween.TweenPauseMode.Process);
            _tween.SetParallel();

            // Abdunkeln + Kinobalken
            _tween.TweenProperty(_dim, "color:a", 0.8f, 0.5f);
            _tween.TweenProperty(_barTop, "offset_bottom", barHeight, 0.5f).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
            _tween.TweenProperty(_barBottom, "offset_top", -barHeight, 0.5f).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);

            // Lichtsäule + Runenring
            _tween.TweenMethod(Callable.From<float>(v => _light = v), 0f, 1f, 0.8f).SetDelay(0.4f);
            _tween.TweenMethod(Callable.From<float>(v => _ring = v), 0f, 1f, 0.9f).SetDelay(0.4f)
                  .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);

            // Blitz, dann Silhouette
            _tween.TweenProperty(_flash, "color:a", 0.85f, 0.12f).SetDelay(1.3f);
            _tween.TweenProperty(_flash, "color:a", 0f, 0.45f).SetDelay(1.42f);
            _portrait.Scale = new Vector2(0.75f, 0.75f);
            _tween.TweenProperty(_portrait, "modulate", new Color(0f, 0f, 0f, 1f), 0.3f).SetDelay(1.3f);
            _tween.TweenProperty(_portrait, "scale", Vector2.One, 0.9f).SetDelay(1.3f)
                  .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back);
            _tween.TweenProperty(_portrait, "position:y", _portrait.Position.Y - 20f, 1.6f).SetDelay(1.3f)
                  .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Sine);

            // Farbe kehrt zurück, Texte erscheinen nacheinander
            _tween.TweenProperty(_portrait, "modulate", Colors.White, 0.7f).SetDelay(1.9f);
            _tween.TweenProperty(_title,    "modulate:a", 1f, 0.4f).SetDelay(2.0f);
            _tween.TweenProperty(_name,     "modulate:a", 1f, 0.5f).SetDelay(2.3f);
            _tween.TweenProperty(_subtitle, "modulate:a", 1f, 0.5f).SetDelay(2.7f);
            _tween.TweenProperty(_quote,    "modulate:a", 1f, 0.6f).SetDelay(3.1f);

            _tween.Chain().TweenCallback(Callable.From(Close)).SetDelay(2.4f);
        }

        private void Close()
        {
            if (_closing) return;
            _closing = true;
            _tween?.Kill();

            var fade = CreateTween().SetPauseMode(Tween.TweenPauseMode.Process);
            fade.TweenProperty(_root, "modulate:a", 0f, 0.6f);
            fade.TweenCallback(Callable.From(Finish));
        }

        private void Finish()
        {
            PauseController.Release(this, PauseController.Cutscene);
            _onFinished?.Invoke();
            QueueFree();
        }

        // ─── Lichtsäule & Runenring ───────────────────────────────────────

        private void DrawStage()
        {
            Vector2 size   = _stage.Size;
            Vector2 center = new(size.X / 2f, size.Y / 2f - 80f);

            if (_light > 0f)
            {
                // Weiche Lichtsäule aus mehreren Schichten
                for (int i = 0; i < 6; i++)
                {
                    float w = 40f + i * 38f;
                    float a = _light * (0.22f - i * 0.03f);
                    _stage.DrawRect(new Rect2(center.X - w / 2f, 0f, w, size.Y), new Color(_color, a));
                }
                _stage.DrawCircle(center + new Vector2(0, 120f), 160f * _light, new Color(_color, 0.12f * _light));
            }

            if (_ring > 0f)
            {
                Vector2 ringCenter = center + new Vector2(0, 130f);
                float r = 190f * _ring;
                DrawEllipseArc(ringCenter, r, new Color(_color, 0.9f), 3f);
                DrawEllipseArc(ringCenter, r * 0.82f, new Color(_color, 0.45f), 2f);
                for (int i = 0; i < 12; i++)
                {
                    float a = Mathf.Tau * i / 12f + _time * 0.6f;
                    Vector2 p = ringCenter + new Vector2(Mathf.Cos(a) * r * 0.91f, Mathf.Sin(a) * r * 0.91f * 0.3f);
                    _stage.DrawColoredPolygon(new[]
                    {
                        p + new Vector2(0, -6), p + new Vector2(5, 0), p + new Vector2(0, 6), p + new Vector2(-5, 0)
                    }, new Color(_color.Lerp(Colors.White, 0.4f), _ring));
                }
            }

            // Aufsteigende Lichtfunken
            if (_light > 0f)
            {
                for (int i = 0; i < 18; i++)
                {
                    float seed  = i * 12.9898f;
                    float x     = center.X + Mathf.Sin(seed) * 150f;
                    float speed = 40f + (i % 5) * 18f;
                    float y     = size.Y - Mathf.PosMod(_time * speed + i * 57f, size.Y);
                    _stage.DrawCircle(new Vector2(x, y), 2f + (i % 3), new Color(_color.Lerp(Colors.White, 0.5f), 0.6f * _light));
                }
            }
        }

        private void DrawEllipseArc(Vector2 center, float radius, Color color, float width)
        {
            const int segments = 64;
            var points = new Vector2[segments + 1];
            for (int i = 0; i <= segments; i++)
            {
                float a = Mathf.Tau * i / segments;
                points[i] = center + new Vector2(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius * 0.3f);
            }
            _stage.DrawPolyline(points, color, width, true);
        }
    }
}
