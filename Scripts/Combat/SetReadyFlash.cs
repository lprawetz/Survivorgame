using Godot;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// Aufblitzen direkt an der Spielfigur, wenn die Set-Fähigkeit wieder bereit ist:
    /// Die Silhouette leuchtet kurz in der Set-Farbe auf (Überlagerung mit demselben Animationsbild)
    /// und ein schmaler Ring läuft vom Charakter weg. Löscht sich danach selbst.
    /// </summary>
    public partial class SetReadyFlash : Node2D
    {
        private const float Duration   = 0.55f;
        private const float RingRadius = 34f;

        private static Shader _shader;

        private Sprite2D _source;
        private Sprite2D _overlay;
        private Color    _color;
        private float    _t;

        public static void Play(Node2D owner, Sprite2D source, Color color)
        {
            if (owner == null || !IsInstanceValid(owner)) return;
            // Kommt das Signal doppelt, nicht stapeln
            foreach (Node c in owner.GetChildren()) if (c is SetReadyFlash old) old.QueueFree();
            owner.AddChild(new SetReadyFlash { _source = source, _color = color, Name = "SetReadyFlash" });
        }

        public override void _Ready()
        {
            ZIndex = 1;
            if (_source != null && IsInstanceValid(_source) && _source.Texture != null)
            {
                _shader ??= new Shader
                {
                    Code = @"shader_type canvas_item;
uniform vec4 flash : source_color = vec4(1.0);
uniform float strength = 1.0;
void fragment() {
    float a = texture(TEXTURE, UV).a;
    COLOR = vec4(flash.rgb, a * strength);
}",
                };
                _overlay = new Sprite2D
                {
                    Texture        = _source.Texture,
                    Hframes        = _source.Hframes,
                    Vframes        = _source.Vframes,
                    TextureFilter  = TextureFilterEnum.Nearest,
                    Material       = new ShaderMaterial { Shader = _shader },
                };
                AddChild(_overlay);
                Sync();
            }
        }

        private void Sync()
        {
            if (_overlay == null || !IsInstanceValid(_source)) return;
            _overlay.Position = _source.Position;
            _overlay.Offset   = _source.Offset;
            _overlay.Scale    = _source.Scale;
            _overlay.FlipH    = _source.FlipH;
            _overlay.Centered = _source.Centered;
            _overlay.Frame    = Mathf.Min(_source.Frame, _overlay.Hframes * _overlay.Vframes - 1);
        }

        public override void _Process(double delta)
        {
            _t += (float)delta;
            if (_t >= Duration) { QueueFree(); return; }
            float k = _t / Duration;
            // Silhouette: zwei kurze Pulse, schnell hell, sanft aus
            float pulse = k < 0.35f ? 1f - k / 0.35f * 0.6f : (1f - k) / 0.65f * 0.4f;
            if (_overlay != null)
            {
                Sync();
                var mat = (ShaderMaterial)_overlay.Material;
                mat.SetShaderParameter("flash", _color.Lerp(Colors.White, 0.35f * (1f - k)));
                mat.SetShaderParameter("strength", Mathf.Clamp(pulse, 0f, 1f) * 0.85f);
            }
            QueueRedraw();
        }

        public override void _Draw()
        {
            float k = _t / Duration;
            float ease = 1f - (1f - k) * (1f - k);
            float r = Mathf.Round(8f + RingRadius * ease);
            float a = 1f - k;
            Vector2 c = _source != null && IsInstanceValid(_source) ? _source.Position : Vector2.Zero;
            DrawArc(c, r, 0f, Mathf.Tau, 48, new Color(_color, 0.9f * a), 2f);
            DrawArc(c, r - 3f, 0f, Mathf.Tau, 48, new Color(_color, 0.3f * a), 1f);
        }
    }
}
