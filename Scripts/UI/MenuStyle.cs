using Godot;

namespace SurvivorGame.UI
{
    /// <summary>
    /// Gemeinsamer Menü-Stil im Look des Obelisk-Lichts: dunkles, halbtransparentes Glas
    /// mit türkisem Rand. Wird von Hauptmenü, Charakterauswahl und Optionen genutzt.
    /// </summary>
    public static class MenuStyle
    {
        // Alle Grundfarben aus der Spielpalette (Assets/Palette/Survivorgame_Palette.gpl).
        // Mischfarben durch Transparenz sind erlaubt (wie Leuchten/Modulate).
        public static readonly Color Accent     = new("#3DE2DD"); // Tuerkis_4
        public static readonly Color AccentDim  = new("#07697B"); // Tuerkis_1
        public static readonly Color TextNormal = new("#D6EDEE"); // Wind_4
        public static readonly Color TitleColor = new("#FCF3D9"); // Neutral_7 (Creme)
        /// <summary>Hellste Schrift (Hover/Fokus) – Creme statt Reinweiß.</summary>
        public static readonly Color Bright     = new("#FCF3D9"); // Neutral_7
        /// <summary>Grundton aller Glasflächen, Panels und Abdunklungen.</summary>
        public static readonly Color Deep       = new("#161F30"); // Kuehlgrau_1
        public static readonly Color DeepHover  = new("#2E3E53"); // Kuehlgrau_2
        public static readonly Color Glass      = new(Deep, 0.78f);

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
            theme.SetStylebox("hover",    "Button", Box(new Color(DeepHover, 0.92f), Accent, 1, 6));
            theme.SetStylebox("pressed",  "Button", Box(new Color(AccentDim, 0.95f), Accent, 2, 6));
            theme.SetStylebox("focus",    "Button", focus);
            theme.SetStylebox("disabled", "Button", Box(new Color(Deep, 0.5f), new Color(AccentDim, 0.4f), 1, 3));
            theme.SetColor("font_color",          "Button", TextNormal);
            theme.SetColor("font_hover_color",    "Button", Bright);
            theme.SetColor("font_focus_color",    "Button", Bright);
            theme.SetColor("font_pressed_color",  "Button", Accent);
            theme.SetColor("font_disabled_color", "Button", new Color(TextNormal, 0.4f));
            theme.SetColor("font_outline_color",  "Button", Outline);
            theme.SetConstant("outline_size", "Button", 3);
            theme.SetFontSize("font_size", "Button", 18);

            // Labels
            theme.SetColor("font_color", "Label", TextNormal);
            theme.SetColor("font_outline_color", "Label", Outline);
            theme.SetConstant("outline_size", "Label", 2);

            // Panels (Infofeld, Auswahlleiste)
            var panel = Box(new Color(Deep, 0.80f), new Color(AccentDim, 0.9f), 1, 1, 12, 10);
            panel.SetCornerRadiusAll(6);
            theme.SetStylebox("panel", "Panel", panel);
            theme.SetStylebox("panel", "PanelContainer", panel);

            // Textfeld (Seed)
            theme.SetStylebox("normal", "LineEdit", Box(new Color(Deep, 0.85f), new Color(AccentDim, 0.9f), 1, 1, 10, 6));
            theme.SetStylebox("focus",  "LineEdit", Box(new Color(0, 0, 0, 0), Accent, 2, 2, 10, 6));
            theme.SetColor("font_color",           "LineEdit", Bright);
            theme.SetColor("caret_color",          "LineEdit", Accent);
            theme.SetColor("selection_color",      "LineEdit", new Color(Accent, 0.35f));
            theme.SetColor("font_placeholder_color", "LineEdit", new Color(TextNormal, 0.4f));

            // Schieberegler (Lautstärke)
            var track = Box(new Color(Deep, 0.9f), new Color(AccentDim, 0.9f), 1, 1, 0, 3);
            var fill  = Box(new Color(Accent, 0.75f), new Color(Accent, 0.9f), 0, 0, 0, 3);
            var fillFocus = Box(Accent, Bright, 0, 0, 0, 3);
            theme.SetStylebox("slider",                 "HSlider", track);
            theme.SetStylebox("grabber_area",           "HSlider", fill);
            theme.SetStylebox("grabber_area_highlight", "HSlider", fillFocus);
            var sliderFocus = Box(new Color(0, 0, 0, 0), Accent, 1, 1, 0, 0);
            sliderFocus.DrawCenter  = false;
            sliderFocus.ShadowColor = new Color(Accent, 0.3f);
            sliderFocus.ShadowSize  = 4;
            theme.SetStylebox("focus", "HSlider", sliderFocus);
            theme.SetIcon("grabber",           "HSlider", Grabber(TextNormal));
            theme.SetIcon("grabber_highlight", "HSlider", Grabber(Bright));

            // Fortschrittsbalken (HP, XP, Boss): dunkle Glasrinne mit türkisem Rand
            theme.SetStylebox("background", "ProgressBar", BarTrack());
            theme.SetStylebox("fill",       "ProgressBar", BarFill(Accent));
            theme.SetColor("font_color",         "ProgressBar", TextNormal);
            theme.SetColor("font_outline_color", "ProgressBar", Outline);

            // Scrollleisten (Inventar)
            var scroll     = Box(new Color(Deep, 0.6f), new Color(AccentDim, 0.6f), 1, 1, 3, 3);
            var grab       = Box(new Color(AccentDim, 0.9f), new Color(AccentDim, 0.9f), 0, 0, 3, 3);
            var grabActive = Box(new Color(Accent, 0.8f), Accent, 0, 0, 3, 3);
            theme.SetStylebox("scroll",              "VScrollBar", scroll);
            theme.SetStylebox("grabber",             "VScrollBar", grab);
            theme.SetStylebox("grabber_highlight",   "VScrollBar", grabActive);
            theme.SetStylebox("grabber_pressed",     "VScrollBar", grabActive);

            // Aufklapplisten (OptionButton im Optionsmenü)
            theme.SetStylebox("panel", "PopupMenu", Box(new Color(Deep, 0.97f), Accent, 1, 1, 6, 6));
            theme.SetStylebox("hover", "PopupMenu", Box(new Color(Accent, 0.22f), Accent, 0, 3, 8, 4));
            theme.SetColor("font_color",          "PopupMenu", TextNormal);
            theme.SetColor("font_hover_color",    "PopupMenu", Bright);
            theme.SetColor("font_disabled_color", "PopupMenu", new Color(TextNormal, 0.4f));
            theme.SetFontSize("font_size",        "PopupMenu", 16);

            // Tooltips
            theme.SetStylebox("panel", "TooltipPanel", Box(new Color(Deep, 0.95f), Accent, 1, 1, 10, 6));
            theme.SetColor("font_color", "TooltipLabel", TextNormal);
            theme.SetFontSize("font_size", "TooltipLabel", 13);

            // Icon-Größe in Buttons (Set-Icons sind 16 px Pixel-Art → doppelt)
            theme.SetConstant("icon_max_width", "Button", 32);
            theme.SetConstant("h_separation",   "Button", 10);

            return theme;
        }

        public static readonly Color Outline = new("#1B051C"); // Neutral_1 (Umrissfarbe der Palette)

        /// <summary>Rinne eines Fortschrittsbalkens.</summary>
        public static StyleBoxFlat BarTrack()
        {
            var s = Box(new Color(Deep, 0.85f), new Color(AccentDim, 0.9f), 1, 1, 0, 0);
            s.SetCornerRadiusAll(3);
            return s;
        }

        /// <summary>Füllung eines Fortschrittsbalkens in beliebiger Farbe (oben leicht aufgehellt).</summary>
        public static StyleBoxFlat BarFill(Color color)
        {
            var s = Box(color, color.Lightened(0.35f), 0, 0, 0, 0);
            s.BorderWidthTop = 1;
            s.SetCornerRadiusAll(3);
            return s;
        }

        /// <summary>Glasfenster (Inventar, Laden, Level-Up-Karten) mit türkiser Kopfkante.</summary>
        /// <summary>Hintergrund angelegter Gegenstände in allen Menüs (sattes Waldgrün, Palette Gras_2 #03532F).</summary>
        public static readonly Color WornBg = new(0.012f, 0.325f, 0.184f, 0.88f);

        /// <summary>
        /// Markiert einen angelegten Gegenstand farblich (Button oder PanelContainer): Hintergrund in
        /// <see cref="WornBg"/>, Rand und Rest bleiben. Ersetzt Hinweise wie „(getragen)“.
        /// </summary>
        public static void MarkWorn(Control c)
        {
            if (c is PanelContainer pc)
            {
                if (pc.GetThemeStylebox("panel").Duplicate() is StyleBoxFlat p)
                {
                    p.BgColor = WornBg;
                    pc.AddThemeStyleboxOverride("panel", p);
                }
                return;
            }
            foreach (var state in new[] { "normal", "hover", "pressed", "disabled" })
                if ((c.HasThemeStyleboxOverride(state) ? c.GetThemeStylebox(state) : Theme.GetStylebox(state, "Button")).Duplicate() is StyleBoxFlat box)
                {
                    box.BgColor = state switch
                    {
                        "hover"    => WornBg.Lightened(0.15f),
                        "pressed"  => WornBg.Lightened(0.25f),
                        "disabled" => new Color(WornBg, 0.5f),
                        _          => WornBg,
                    };
                    c.AddThemeStyleboxOverride(state, box);
                }
        }

        public static StyleBoxFlat WindowBox(Color? accent = null)
        {
            Color a = accent ?? Accent;
            var s = Box(new Color(Deep, 0.90f), new Color(a.Lerp(AccentDim, 0.35f), 0.95f), 1, 1, 22, 18);
            s.BorderWidthTop = 3;   // kräftigere Kopfkante
            s.SetCornerRadiusAll(6);
            s.ShadowColor    = new Color(a, 0.18f);
            s.ShadowSize     = 10;
            return s;
        }

        /// <summary>Halbtransparente HUD-Box (Spielerfelder) – dezenter als ein Fenster.</summary>
        public static StyleBoxFlat HudBox(Color accent)
        {
            var s = Box(new Color(Deep, 0.55f), new Color(AccentDim, 0.6f), 1, 3, 10, 8);
            s.BorderColor = new Color(accent, 0.85f);
            s.BorderWidthTop = s.BorderWidthRight = s.BorderWidthBottom = 0;
            s.SetCornerRadiusAll(4);
            return s;
        }

        /// <summary>Vollbild-Abdunklung hinter Pause-, Level-Up- und End-Bildschirm.</summary>
        public static void StyleOverlay(Panel backdrop, float alpha = 0.72f)
        {
            backdrop.Theme        = Theme;
            backdrop.SelfModulate = Colors.White; // Filter, keine Farbe
            backdrop.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color(Deep, alpha) });
        }

        public static readonly Color GoldColor = new("#FFCC44");

        /// <summary>Anzeige des eigenen Golds (rechts im Kopf eines Menüs). Text mit <see cref="GoldText"/> setzen.</summary>
        public static Label GoldLabel(int fontSize = 18)
        {
            var l = new Label
            {
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            l.AddThemeFontSizeOverride("font_size", fontSize);
            l.AddThemeColorOverride("font_color", GoldColor);
            return l;
        }

        public static string GoldText(int playerIndex) => $"{GameWorld.Instance?.Experience?.GetGold(playerIndex) ?? 0} Gold";

        /// <summary>
        /// Kopfzeile mit mittigem Titel und Gold rechts: links ein gleich breiter Platzhalter,
        /// damit der Titel genau in der Mitte bleibt.
        /// </summary>
        public static HBoxContainer TitleWithGold(Label title, Label gold)
        {
            var head = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            head.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });
            title.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
            head.AddChild(title);
            head.AddChild(gold);
            return head;
        }

        /// <summary>Abschnittsüberschrift (türkis, wie im Fortschrittsmenü).</summary>
        public static Label Header(string text, int fontSize = 16)
        {
            var l = new Label { Text = text };
            l.AddThemeFontSizeOverride("font_size", fontSize);
            l.AddThemeColorOverride("font_color", Accent);
            return l;
        }

        /// <summary>Feine türkise Trennlinie unter Titeln.</summary>
        public static ColorRect Divider(float width = 220f) => new()
        {
            Color               = new Color(Accent, 0.6f),
            CustomMinimumSize   = new Vector2(width, 2),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            MouseFilter         = Control.MouseFilterEnum.Ignore,
        };

        /// <summary>Label mit kräftiger Kontur für HUD und Spielwelt (lesbar auf jedem Untergrund).</summary>
        public static void StyleOutlined(Label label, int fontSize, Color? color = null)
        {
            label.AddThemeFontSizeOverride("font_size", fontSize);
            label.AddThemeConstantOverride("outline_size", 4);
            label.AddThemeColorOverride("font_outline_color", Outline);
            label.AddThemeColorOverride("font_color", color ?? TextNormal);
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
            title.AddThemeColorOverride("font_outline_color", Outline);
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
