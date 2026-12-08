using Godot;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Bildschirmfüllender Menü-Hintergrund (Obelisk-Bild). Das Bild behält sein
    /// Seitenverhältnis und wird beschnitten; über der Obeliskspitze pulsiert ein Leuchten.
    ///   Layout.LeftPanel – dunkler Verlauf links (Hauptmenü: Titel + Buttons links)
    ///   Layout.Dimmed    – gleichmäßig abgedunkelt (Menüs mit viel Inhalt)
    /// </summary>
    public partial class MenuBackground : Control
    {
        public enum Layout { LeftPanel, Dimmed }

        public const string BackgroundPath = "res://Assets/UI/MainMenu_Background.jpg";

        // Position der Obeliskspitze im Bild (Bildkoordinaten 0–1)
        private static readonly Vector2 ObeliskTip = new(0.5f, 0.245f);

        public Layout Mode = Layout.LeftPanel;

        private Texture2D _texture;
        private float     _time;

        public override void _Ready()
        {
            SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            MouseFilter   = MouseFilterEnum.Ignore;
            TextureFilter = TextureFilterEnum.Nearest; // Pixel-Art scharf halten
            if (ResourceLoader.Exists(BackgroundPath))
                _texture = GD.Load<Texture2D>(BackgroundPath);
        }

        public override void _Process(double delta)
        {
            _time += (float)delta;
            QueueRedraw();
        }

        public override void _Draw()
        {
            Vector2 size = Size;
            DrawRect(new Rect2(Vector2.Zero, size), new Color("#05101A"));

            Rect2 imageRect = CoverRect(size);
            if (_texture != null)
                DrawTextureRect(_texture, imageRect, false);

            // Sanftes Pulsieren über der Obeliskspitze
            Vector2 tip   = imageRect.Position + imageRect.Size * ObeliskTip;
            float   pulse = 0.5f + 0.5f * Mathf.Sin(_time * 1.6f);
            float   scale = imageRect.Size.X / 1024f;
            for (int i = 6; i >= 1; i--)
            {
                float r = (10f + i * 9f) * scale * (0.9f + 0.2f * pulse);
                DrawCircle(tip, r, new Color(MenuStyle.Accent, (0.02f + 0.02f * pulse) * (1.2f - i * 0.12f)));
            }

            var dark = new Color(0.01f, 0.03f, 0.05f);
            if (Mode == Layout.LeftPanel)
            {
                // Dunkler Verlauf links (Lesbarkeit von Titel und Buttons)
                float width = size.X * 0.48f;
                DrawPolygon(new[] { Vector2.Zero, new Vector2(width, 0), new Vector2(width, size.Y), new Vector2(0, size.Y) },
                    new[] { new Color(dark, 0.82f), new Color(dark, 0f), new Color(dark, 0f), new Color(dark, 0.82f) });
            }
            else
            {
                DrawRect(new Rect2(Vector2.Zero, size), new Color(dark, 0.55f));
            }

            // Leichte Vignette oben und unten
            DrawPolygon(new[] { Vector2.Zero, new Vector2(size.X, 0), new Vector2(size.X, size.Y * 0.18f), new Vector2(0, size.Y * 0.18f) },
                new[] { new Color(0, 0, 0, 0.45f), new Color(0, 0, 0, 0.45f), new Color(0, 0, 0, 0f), new Color(0, 0, 0, 0f) });
            DrawPolygon(new[] { new Vector2(0, size.Y * 0.8f), new Vector2(size.X, size.Y * 0.8f), size, new Vector2(0, size.Y) },
                new[] { new Color(0, 0, 0, 0f), new Color(0, 0, 0, 0f), new Color(0, 0, 0, 0.5f), new Color(0, 0, 0, 0.5f) });
        }

        /// <summary>Bild bildschirmfüllend (Seitenverhältnis erhalten), leicht nach unten versetzt,
        /// damit Spitze und Lichtschein sichtbar bleiben.</summary>
        private Rect2 CoverRect(Vector2 size)
        {
            if (_texture == null) return new Rect2(Vector2.Zero, size);
            Vector2 tex    = _texture.GetSize();
            float   scale  = Mathf.Max(size.X / tex.X, size.Y / tex.Y);
            Vector2 drawn  = tex * scale;
            Vector2 offset = (size - drawn) / 2f;
            offset.Y = Mathf.Min(0f, offset.Y + drawn.Y * 0.06f);
            return new Rect2(offset, drawn);
        }
    }
}
