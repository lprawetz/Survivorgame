using Godot;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// Lesbarkeit der Figuren in der neuen Weltgrafik (Option „Neue Weltgrafik“):
    ///   • dunkler 1-Pixel-Umriss um das Sprite (Shaders/SpriteOutline.gdshader)
    ///   • gedämpfter Boden: ein weicher dunkler Fleck unter den Füßen, der die Figur erdet
    ///     und den Boden direkt um sie herum ruhiger macht.
    /// Spieler und Gegner rufen Apply() einmal in _Ready auf.
    /// </summary>
    public static class FigureReadability
    {
        private static ShaderMaterial _outline;

        public static void Apply(Node2D figure, Sprite2D sprite, float strength = 1f)
        {
            if (figure == null || sprite == null || !Core.GameplaySettings.NewWorldArt) return;
            if (figure.GetNodeOrNull("GroundShade") != null) return; // schon eingerichtet
            _outline ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/SpriteOutline.gdshader") };
            if (sprite.Material == null) sprite.Material = _outline;

            Rect2 rect = sprite.GetRect();
            Vector2 scale = sprite.Scale.Abs();
            float width = rect.Size.X * scale.X;
            float feet  = sprite.Position.Y + rect.End.Y * scale.Y - 3f * scale.Y;
            var shade = new GroundShade { Name = "GroundShade", Width = Mathf.Clamp(width * 0.55f, 10f, 60f), Strength = strength, Position = new Vector2(sprite.Position.X, feet) };
            figure.AddChild(shade);
            figure.MoveChild(shade, 0);
        }
    }

    /// <summary>Weicher, dunkler Bodenfleck unter einer Figur (liegt hinter ihr).</summary>
    public partial class GroundShade : Node2D
    {
        public float Width    = 20f;
        public float Strength = 1f;

        public override void _Ready()
        {
            ShowBehindParent = true;
            ZIndex = -1;
        }

        public override void _Draw()
        {
            // Mehrere flache Ellipsen übereinander: außen schwach, innen dichter
            DrawSetTransform(Vector2.Zero, 0f, new Vector2(1f, 0.38f));
            for (int i = 0; i < 3; i++)
            {
                float r = Width * (1f - i * 0.25f);
                DrawCircle(Vector2.Zero, r, new Color(0.05f, 0.03f, 0.07f, 0.13f * Strength));
            }
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
    }
}
