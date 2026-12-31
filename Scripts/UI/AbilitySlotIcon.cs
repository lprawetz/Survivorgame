using Godot;
using SurvivorGame.Abilities;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Ein Fähigkeitsplatz im Spieler-HUD: Icon der Fähigkeit, Abklingzeit als grauer Uhr-Overlay
    /// (läuft im Uhrzeigersinn ab), unten rechts klein die Stufe bzw. ★ bei Meisterschaft.
    /// Leerer Platz: nur ein dezenter Rahmen.
    /// </summary>
    public partial class AbilitySlotIcon : Control
    {
        public Ability Ability;
        private Texture2D _icon;
        private Ability   _shownFor;
        private Font      _font;

        private static readonly Color Clock  = new(0.08f, 0.06f, 0.1f, 0.68f);
        private static readonly Color Empty  = new(1f, 1f, 1f, 0.18f);
        private static readonly Color Text   = new("FCF3D9");
        private static readonly Color Master = new("EEA2D4");

        public AbilitySlotIcon(float size)
        {
            CustomMinimumSize = new Vector2(size, size);
            MouseFilter   = MouseFilterEnum.Ignore;
            TextureFilter = TextureFilterEnum.Nearest;
        }

        public override void _Ready() => _font = ThemeDB.FallbackFont;

        public override void _Process(double delta) => QueueRedraw();

        public override void _Draw()
        {
            var rect = new Rect2(Vector2.Zero, Size);
            if (Ability == null)
            {
                DrawRect(rect.Grow(-1f), Empty, false, 1f);
                return;
            }
            if (_shownFor != Ability) { _shownFor = Ability; _icon = ItemIcons.ForAbility(Ability); }
            if (_icon != null) DrawTextureRect(_icon, rect, false);
            else DrawRect(rect, new Color(0.2f, 0.2f, 0.25f));

            // Abklingzeit: grauer Sektor, der im Uhrzeigersinn kleiner wird
            float ratio = Ability.CooldownRatio;
            if (ratio > 0.995f) DrawRect(rect, Clock);   // voller Kreis: Anfang und Ende fielen zusammen, kein gültiges Vieleck
            else if (ratio > 0.001f)
            {
                Vector2 c = Size / 2f;
                int steps = Mathf.Max(3, (int)(64 * ratio));
                var pts = new Vector2[steps + 2];
                pts[0] = c;
                float start = -Mathf.Pi / 2f + Mathf.Tau * (1f - ratio);
                for (int i = 0; i <= steps; i++)
                {
                    // Strahl vom Mittelpunkt bis an den Rand des Icons (Quadrat statt Kreis)
                    Vector2 d = Vector2.FromAngle(start + Mathf.Tau * ratio * i / steps);
                    float t = Mathf.Min(c.X / Mathf.Max(0.0001f, Mathf.Abs(d.X)), c.Y / Mathf.Max(0.0001f, Mathf.Abs(d.Y)));
                    pts[i + 1] = c + d * t;
                }
                DrawColoredPolygon(pts, Clock);
            }

            // Stufe unten rechts (Meisterschaft: ★)
            if (_font == null) return;
            int fs = Mathf.Max(9, (int)(Size.Y * 0.32f));
            string label = Ability.Mastery > 0 ? "★" : Ability.Level.ToString();
            Vector2 ts = _font.GetStringSize(label, HorizontalAlignment.Left, -1, fs);
            Vector2 pos = new(Size.X - ts.X - 1f, Size.Y - 2f);
            DrawStringOutline(_font, pos, label, HorizontalAlignment.Left, -1, fs, 3, new Color(0.05f, 0.02f, 0.06f));
            DrawString(_font, pos, label, HorizontalAlignment.Left, -1, fs, Ability.Mastery > 0 ? Master : Text);
        }
    }
}
