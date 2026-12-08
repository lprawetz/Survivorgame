using Godot;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Gemeinsamer Menü-Stil im Look des Obelisk-Lichts: dunkles, halbtransparentes Glas
    /// mit türkisem Rand. Wird von Hauptmenü, Charakterauswahl und Optionen genutzt.
    /// </summary>
    public static class MenuStyle
    {
        public static readonly Color Accent     = new("#6FE3F0");
        public static readonly Color AccentDim  = new("#2E6B73");
        public static readonly Color TextNormal = new("#CFE8EC");
        public static readonly Color TitleColor = new("#E6FAFC");
        public static readonly Color Glass      = new(0.03f, 0.09f, 0.12f, 0.72f);

        private static Theme _theme;

        /// <summary>Das gemeinsame Theme (einmal erzeugt, danach geteilt).</summary>
        public static Theme Theme => _theme ??= CreateTheme();

        private static StyleBoxFlat Box(Color bg, Color border, int borderWidth, int leftAccent, int marginX = 18, int marginY = 9)
        {
            var s = new StyleBoxFlat
            {
                BgColor = bg, BorderColor = border,
                BorderWidthTop = borderWidth, BorderWidthBottom = borderWidth,
                BorderWidthRight = borderWidth, BorderWidthLeft = leftAccent,
                ContentMarginLeft = marginX, ContentMarginRight = marginX, ContentMarginTop = marginY, ContentMarginBottom = marginY,
            };
            s.SetCornerRadiusAll(4);
            return s;
        }

        private static Theme CreateTheme()
        {
            var theme = new Theme();

            // Buttons
            var focus = Box(new Color(0, 0, 0, 0), Accent, 2, 6);
            focus.DrawCenter  = false;
            focus.ShadowColor = new Color(Accent, 0.35f);
            focus.ShadowSize  = 6;
            theme.SetStylebox("normal",   "Button", Box(Glass, new Color(AccentDim, 0.8f), 1, 3));
            theme.SetStylebox("hover",    "Button", Box(new Color(0.05f, 0.17f, 0.21f, 0.88f), Accent, 1, 6));
            theme.SetStylebox("pressed",  "Button", Box(new Color(0.08f, 0.25f, 0.30f, 0.95f), Accent, 2, 6));
            theme.SetStylebox("focus",    "Button", focus);
            theme.SetStylebox("disabled", "Button", Box(new Color(0.03f, 0.06f, 0.08f, 0.5f), new Color(AccentDim, 0.4f), 1, 3));
            theme.SetColor("font_color",          "Button", TextNormal);
            theme.SetColor("font_hover_color",    "Button", Colors.White);
            theme.SetColor("font_focus_color",    "Button", Colors.White);
            theme.SetColor("font_pressed_color",  "Button", Accent);
            theme.SetColor("font_disabled_color", "Button", new Color(TextNormal, 0.4f));
            theme.SetColor("font_outline_color",  "Button", new Color("#04090C"));
            theme.SetConstant("outline_size", "Button", 3);
            theme.SetFontSize("font_size", "Button", 18);

            // Labels
            theme.SetColor("font_color", "Label", TextNormal);
            theme.SetColor("font_outline_color", "Label", new Color("#04090C"));
            theme.SetConstant("outline_size", "Label", 2);

            // Panels (Infofeld, Auswahlleiste)
            var panel = Box(new Color(0.02f, 0.07f, 0.10f, 0.80f), new Color(AccentDim, 0.9f), 1, 1, 12, 10);
            panel.SetCornerRadiusAll(6);
            theme.SetStylebox("panel", "Panel", panel);
            theme.SetStylebox("panel", "PanelContainer", panel);

            // Textfeld (Seed)
            theme.SetStylebox("normal", "LineEdit", Box(new Color(0.02f, 0.06f, 0.08f, 0.85f), new Color(AccentDim, 0.9f), 1, 1, 10, 6));
            theme.SetStylebox("focus",  "LineEdit", Box(new Color(0, 0, 0, 0), Accent, 2, 2, 10, 6));
            theme.SetColor("font_color",           "LineEdit", Colors.White);
            theme.SetColor("caret_color",          "LineEdit", Accent);
            theme.SetColor("selection_color",      "LineEdit", new Color(Accent, 0.35f));
            theme.SetColor("font_placeholder_color", "LineEdit", new Color(TextNormal, 0.4f));

            // Schieberegler (Lautstärke)
            var track = Box(new Color(0.02f, 0.06f, 0.08f, 0.9f), new Color(AccentDim, 0.9f), 1, 1, 0, 3);
            var fill  = Box(new Color(Accent, 0.75f), new Color(Accent, 0.9f), 0, 0, 0, 3);
            var fillFocus = Box(Accent, Colors.White, 0, 0, 0, 3);
            theme.SetStylebox("slider",                 "HSlider", track);
            theme.SetStylebox("grabber_area",           "HSlider", fill);
            theme.SetStylebox("grabber_area_highlight", "HSlider", fillFocus);
            var sliderFocus = Box(new Color(0, 0, 0, 0), Accent, 1, 1, 0, 0);
            sliderFocus.DrawCenter  = false;
            sliderFocus.ShadowColor = new Color(Accent, 0.3f);
            sliderFocus.ShadowSize  = 4;
            theme.SetStylebox("focus", "HSlider", sliderFocus);
            theme.SetIcon("grabber",           "HSlider", Grabber(TextNormal));
            theme.SetIcon("grabber_highlight", "HSlider", Grabber(Colors.White));

            return theme;
        }

        /// <summary>Kleiner runder Schieberegler-Knopf mit türkisem Rand.</summary>
        private static Texture2D Grabber(Color fill)
        {
            const int size = 16;
            var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
            var center = new Vector2(size / 2f - 0.5f, size / 2f - 0.5f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x, y).DistanceTo(center);
                    Color c = d <= 5.5f ? fill : d <= 7.5f ? Accent : new Color(0, 0, 0, 0);
                    img.SetPixel(x, y, c);
                }
            return ImageTexture.CreateFromImage(img);
        }

        /// <summary>Großer Menütitel mit türkisem Schein.</summary>
        public static void StyleTitle(Label title, int fontSize)
        {
            title.AddThemeFontSizeOverride("font_size", fontSize);
            title.AddThemeColorOverride("font_color", TitleColor);
            title.AddThemeColorOverride("font_shadow_color", new Color(Accent, 0.55f));
            title.AddThemeConstantOverride("shadow_offset_x", 0);
            title.AddThemeConstantOverride("shadow_offset_y", 0);
            title.AddThemeConstantOverride("shadow_outline_size", 10);
            title.AddThemeColorOverride("font_outline_color", new Color("#06141C"));
            title.AddThemeConstantOverride("outline_size", 6);
        }

        /// <summary>Hintergrund + Theme auf ein Menü anwenden (Hintergrund als unterstes Kind).</summary>
        public static MenuBackground Apply(Control menu, MenuBackground.Layout layout)
        {
            menu.Theme = Theme;
            var bg = new MenuBackground { Name = "MenuBackground", Mode = layout };
            menu.AddChild(bg);
            menu.MoveChild(bg, 0);
            return bg;
        }
    }
}
