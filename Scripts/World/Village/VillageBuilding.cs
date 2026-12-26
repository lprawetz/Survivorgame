using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Villages
{
    /// <summary>
    /// Gebäude im Dorf. Steht ein Spieler in Reichweite, öffnet seine Aktiv-Taste das Fenster
    /// des Gebäudes (VillageUI). Gezeichnet als Platzhalter, bis es Gebäude-Grafiken gibt.
    /// </summary>
    public partial class VillageBuilding : Area2D
    {
        public enum Kind { Schmied, Materialhaendler, Gluecksspiel, Verzauberer, Wirt, Truhe, Esse, Schrein }

        /// <summary>Eigener Titel (z. B. Name der Legendären Schmiede), sonst <see cref="Title(Kind)"/>.</summary>
        public string CustomTitle { get; set; }
        public string DisplayTitle => CustomTitle ?? Title(BuildingKind);

        public Kind    BuildingKind { get; set; }
        public Village Village      { get; set; }

        /// <summary>
        /// Versatz zwischen Knoten und Boden (Türpunkt). Im Dorf liegt der Knoten 40 px über der Tür,
        /// damit er mit den Figuren richtig sortiert (deren Ursprung liegt 40 px über den Füßen).
        /// </summary>
        public float Lift { get; set; }

        /// <summary>Hausgrafik (Dorf-Sprites); null = Platzhalter zeichnen.</summary>
        public VillageDef HouseDef { get; set; }
        /// <summary>Hausmitte relativ zur Tür (Türen sitzen bei mittleren Häusern seitlich).</summary>
        public Vector2 SignOffset { get; set; }
        public Sprite2D HouseSprite { get; private set; }

        /// <summary>Wird vom VillageManager gesetzt: wer das Fenster öffnet.</summary>
        public static System.Action<VillageBuilding, int> Opener;

        private readonly List<Player> _playersInRange = new();
        private Label _prompt;

        public static string Title(Kind k) => k switch
        {
            Kind.Schmied          => "Schmied",
            Kind.Materialhaendler => "Materialhändler",
            Kind.Gluecksspiel     => "Glücksspieler",
            Kind.Verzauberer      => "Verzauberer",
            Kind.Wirt             => "Wirtshaus",
            Kind.Truhe            => "Dorftruhe",
            Kind.Esse             => "Legendäre Schmiede",
            Kind.Schrein          => "Schrein",
            _                     => k.ToString(),
        };

        public override void _Ready()
        {
            CollisionLayer = 16; // interactable
            CollisionMask  = 1;  // player_body
            Monitorable    = false;
            float radius = BuildingKind switch { Kind.Esse => 150f, Kind.Truhe => 50f, _ => 70f };
            AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = radius }, Position = new Vector2(0, Lift) });
            BodyEntered += OnBodyEntered;
            BodyExited  += OnBodyExited;

            if (HouseDef != null)
            {
                // Haus hinter dem Schild: Fußpunkt = Hausmitte an der Vorderkante
                HouseSprite = new Sprite2D
                {
                    Texture          = HouseDef.Tex,
                    Centered         = false,
                    Offset           = SignOffset + new Vector2(-HouseDef.Base.X, -HouseDef.Base.Y + Lift),
                    TextureFilter    = TextureFilterEnum.Nearest,
                    ShowBehindParent = true,
                };
                AddChild(HouseSprite);
            }

            string action = BuildingKind switch
            {
                Kind.Esse    => "[Aktiv-Taste] An die Esse treten",
                Kind.Truhe   => "[Aktiv-Taste] Öffnen",
                Kind.Schrein => "[Aktiv-Taste] Vor den Schrein treten",
                _            => "[Aktiv-Taste] Betreten",
            };
            Vector2 promptPos = BuildingKind switch
            {
                Kind.Esse    => new Vector2(-90, 190),
                Kind.Truhe   => new Vector2(-90, -52),
                Kind.Schrein => new Vector2(-90, -100),
                _            => HouseDef != null ? new Vector2(-90, 34) : new Vector2(-90, -96),
            };
            _prompt = MakeLabel(action, promptPos + new Vector2(0, Lift), 12, UI.MenuStyle.Accent);
            _prompt.Visible = false;
            AddChild(_prompt);
            // Die Legendäre Schmiede zeigt ihren Namen selbst
            if (BuildingKind != Kind.Esse)
                AddChild(MakeLabel(DisplayTitle, new Vector2(-90, (BuildingKind == Kind.Truhe ? 14 : HouseDef != null ? 14 : 28) + Lift), 12, UI.MenuStyle.TitleColor));
        }

        private static Label MakeLabel(string text, Vector2 pos, int size, Color color)
        {
            var l = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center };
            l.AddThemeFontSizeOverride("font_size", size);
            l.AddThemeConstantOverride("outline_size", 4);
            l.AddThemeColorOverride("font_outline_color", UI.MenuStyle.Outline);
            l.AddThemeColorOverride("font_color", color);
            // breiter als jeder Text: Zu schmale Felder wachsen nur nach rechts, der Text säße dann nicht mittig
            l.Position = pos - new Vector2(60, 0); l.Size = new Vector2(300, 20);
            return l;
        }

        public override void _Process(double delta)
        {
            if (BuildingKind == Kind.Schrein)
            {
                _time += (float)delta;
                if (_celebrate > 0f) _celebrate = Mathf.Max(0f, _celebrate - (float)delta);
                QueueRedraw();
            }

            var input = PlayerInputManager.Instance;
            if (input == null) return;
            foreach (var p in _playersInRange)
                if (IsInstanceValid(p) && !p.IsDead && (p.NearbyItem == null || !IsInstanceValid(p.NearbyItem)) && input.IsActiveAbilityJustPressed(p.PlayerIndex))
                {
                    Opener?.Invoke(this, p.PlayerIndex);
                    break;
                }
        }

        public override void _ExitTree()
        {
            foreach (var p in _playersInRange)
                if (IsInstanceValid(p) && p.NearbyBuilding == this) p.NearbyBuilding = null;
            _playersInRange.Clear();
        }

        private void OnBodyEntered(Node2D body)
        {
            if (body is not Player p) return;
            if (!_playersInRange.Contains(p)) _playersInRange.Add(p);
            p.NearbyBuilding = this;
            _prompt.Visible  = true;
        }

        private void OnBodyExited(Node2D body)
        {
            if (body is not Player p) return;
            _playersInRange.Remove(p);
            if (p.NearbyBuilding == this) p.NearbyBuilding = null;
            _prompt.Visible = _playersInRange.Count > 0;
        }

        // ─── Platzhalter-Grafik (Palette) ─────────────────────────────────

        private static readonly Color Outline = new("1B051C");

        public override void _Draw()
        {
            if (BuildingKind == Kind.Esse) return; // zeichnet die Legendäre Schmiede
            DrawSetTransform(new Vector2(0, Lift));   // ab hier: Boden = Türpunkt
            if (BuildingKind == Kind.Truhe) { DrawChest(); return; }
            if (BuildingKind == Kind.Schrein) { DrawShrine(); return; }
            if (HouseDef != null) { DrawSign(); return; }

            // Haus: Wand, Dach in Gebäudefarbe, Tür, Schild mit Symbol
            Color roof = BuildingKind switch
            {
                Kind.Schmied          => new Color("55543E"), // Stein_2
                Kind.Materialhaendler => new Color("9F5F3A"), // Erde_3
                Kind.Gluecksspiel     => new Color("711883"), // Tod_3
                Kind.Verzauberer      => new Color("1F348D"), // Wasser_2
                _                     => new Color("AD3202"), // Feuer_1
            };
            var wall = new Rect2(-44, -40, 88, 58);
            DrawRect(wall.Grow(3f), Outline);
            DrawRect(wall, new Color("C9BCA7"));
            DrawColoredPolygon(new[] { new Vector2(-58, -38), new Vector2(0, -84), new Vector2(58, -38) }, Outline);
            DrawColoredPolygon(new[] { new Vector2(-52, -40), new Vector2(0, -79), new Vector2(52, -40) }, roof);
            DrawRect(new Rect2(-11, -12, 22, 30), new Color("5F3029"));

            DrawSymbol(new Vector2(0, -26));
        }

        /// <summary>Holzschild an zwei Ketten über der Tür, darauf das Zeichen des Gebäudes.</summary>
        private void DrawSign()
        {
            float y = HouseDef.Foot.Y > 100 ? -84f : -78f;
            Vector2 s = new(0, y);
            foreach (float x in new[] { -11f, 11f }) DrawLine(s + new Vector2(x, -16), s + new Vector2(x, -10), new Color("4E415B"), 2f);
            var board = new Rect2(s + new Vector2(-16, -11), new Vector2(32, 22));
            DrawRect(board.Grow(2f), Outline);
            DrawRect(board, new Color("9F5F3A"));
            DrawRect(new Rect2(board.Position, new Vector2(32, 3)), new Color("BA8150"));
            DrawRect(new Rect2(board.Position + new Vector2(0, 19), new Vector2(32, 3)), new Color("814530"));
            DrawSetTransform(new Vector2(0, Lift) + s * 0.25f, 0f, new Vector2(0.75f, 0.75f));
            DrawSymbol(s);
        }

        private void DrawSymbol(Vector2 s)
        {
            switch (BuildingKind)
            {
                case Kind.Schmied: // Amboss
                    DrawRect(new Rect2(s + new Vector2(-12, -6), new Vector2(24, 6)), new Color("393929"));
                    DrawRect(new Rect2(s + new Vector2(-5, 0), new Vector2(10, 6)), new Color("393929"));
                    DrawCircle(s + new Vector2(14, -9), 3f, new Color("FE9730"));
                    break;
                case Kind.Materialhaendler: // Kiste mit Erz
                    DrawRect(new Rect2(s + new Vector2(-10, -6), new Vector2(20, 12)), new Color("814530"));
                    DrawCircle(s + new Vector2(-3, -8), 4f, new Color("737058"));
                    DrawCircle(s + new Vector2(5, -8), 3f, new Color("86CAF4"));
                    break;
                case Kind.Gluecksspiel: // Würfel
                    DrawRect(new Rect2(s + new Vector2(-8, -8), new Vector2(16, 16)), new Color("FCF3D9"));
                    DrawCircle(s + new Vector2(-3, -3), 2f, Outline);
                    DrawCircle(s + new Vector2(3, 3), 2f, Outline);
                    break;
                case Kind.Verzauberer: // Stern
                    DrawColoredPolygon(new[] { s + new Vector2(0, -11), s + new Vector2(3, -3), s + new Vector2(11, 0), s + new Vector2(3, 3),
                                               s + new Vector2(0, 11), s + new Vector2(-3, 3), s + new Vector2(-11, 0), s + new Vector2(-3, -3) },
                        new Color("C95BBA"));
                    break;
                default: // Krug
                    DrawRect(new Rect2(s + new Vector2(-7, -8), new Vector2(14, 16)), new Color("CA7F08"));
                    DrawRect(new Rect2(s + new Vector2(-7, -10), new Vector2(14, 4)), new Color("FCF3D9"));
                    break;
            }
        }

        // ─── Schrein ──────────────────────────────────────────────────────

        private float _time;
        private float _celebrate;
        private Color _celebrateColor = Colors.White;
        private const float CelebrateTime = 3.2f;

        private static readonly Color ShrineGlow = new("86CAF4");   // Wasser_6, Ruhe-Leuchten

        /// <summary>
        /// Ritual-Effekt: Die Essenz steigt als Lichtsäule auf, Druckwellen in der Elementfarbe,
        /// Funken wirbeln in die Schale. Läuft auch, während die Zeit steht.
        /// </summary>
        public void Celebrate(Color color)
        {
            _celebrate = CelebrateTime;
            _celebrateColor = color;
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                GetTree().CreateTimer(k * 0.3f, processAlways: true).Timeout += () =>
                {
                    if (IsInstanceValid(this))
                        GameWorld.AddToWorld(this, Combat.AbilityEffect.Ring(GlobalPosition + new Vector2(0, Lift - 30), 90f + 70f * k, color, 0.7f));
                };
            }
        }

        /// <summary>Schrein: Steinsockel mit Stufen, zwei Runensäulen und einer Schale mit schwebendem Licht.</summary>
        private void DrawShrine()
        {
            Color stone = new("737058"), stoneDark = new("55543E"), stoneLite = new("9D8B7D");
            float pulse = 0.5f + 0.5f * Mathf.Sin(_time * 1.8f);
            float c = _celebrate / CelebrateTime;                       // 1 → 0
            float ca = c > 0f ? Mathf.Min(1f, (1f - c) * 6f) * c : 0f;  // schnell an, langsam aus
            Color glow = ca > 0f ? ShrineGlow.Lerp(_celebrateColor, Mathf.Min(1f, ca * 2f)) : ShrineGlow;

            if (HouseDef != null) { DrawShrineLights(pulse, ca, glow); return; }

            // Bodenschein
            DrawCircle(new Vector2(0, 6), 46f + 30f * ca, new Color(glow, 0.10f + 0.06f * pulse + 0.2f * ca));

            // Stufen
            DrawRect(new Rect2(-46, -2, 92, 16).Grow(2f), Outline);
            DrawRect(new Rect2(-46, -2, 92, 16), stoneDark);
            DrawRect(new Rect2(-36, -14, 72, 13).Grow(2f), Outline);
            DrawRect(new Rect2(-36, -14, 72, 13), stone);
            DrawRect(new Rect2(-36, -14, 72, 2), stoneLite);

            // Runensäulen links und rechts
            foreach (float x in new[] { -30f, 22f })
            {
                var col = new Rect2(x, -62, 8, 48);
                DrawRect(col.Grow(2f), Outline);
                DrawRect(col, stone);
                DrawRect(new Rect2(x, -62, 2, 48), stoneLite);
                DrawRect(new Rect2(x - 2, -66, 12, 5), stoneDark);
                for (int r = 0; r < 3; r++)
                    DrawRect(new Rect2(x + 3, -54 + r * 13, 2, 6), new Color(glow, 0.45f + 0.35f * pulse + 0.2f * ca));
            }

            // Altar mit Schale
            DrawRect(new Rect2(-10, -34, 20, 20).Grow(2f), Outline);
            DrawRect(new Rect2(-10, -34, 20, 20), stoneDark);
            DrawColoredPolygon(new[] { new Vector2(-18, -40), new Vector2(18, -40), new Vector2(11, -32), new Vector2(-11, -32) }, Outline);
            DrawColoredPolygon(new[] { new Vector2(-16, -39), new Vector2(16, -39), new Vector2(10, -33), new Vector2(-10, -33) }, stone);

            // Schwebendes Licht über der Schale
            Vector2 orb = new(0, -52 + Mathf.Sin(_time * 2.2f) * 3f);
            DrawOrbAndRitual(orb, pulse, c, ca, glow);
        }

        /// <summary>
        /// Schrein mit Sprite (Tools/WorldArt/PlaceGen.cs): nur das Leuchtende – Runen in den Säulenrillen,
        /// Licht über der Schale und das Ritual. Koordinaten passen zur Geometrie des Sprites.
        /// </summary>
        private void DrawShrineLights(float pulse, float ca, Color glow)
        {
            float c = _celebrate / CelebrateTime;
            DrawSetTransform(new Vector2(SignOffset.X, Lift));
            Color rune = new(glow, 0.45f + 0.35f * pulse + 0.2f * ca);
            foreach (float xc in new[] { -28f, 28f })
                foreach (float h in new[] { 28f, 41f, 54f })
                    DrawRect(new Rect2(xc - 1f, -17.5f - h - 6f, 2f, 6f), rune);
            DrawCircle(new Vector2(0, -58), 10f, new Color(glow, 0.12f + 0.08f * pulse));   // Schein in der Schale
            DrawOrbAndRitual(new Vector2(0, -74 + Mathf.Sin(_time * 2.2f) * 3f), pulse, c, ca, glow);
        }

        private void DrawOrbAndRitual(Vector2 orb, float pulse, float c, float ca, Color glow)
        {
            DrawCircle(orb, 12f + 8f * ca, new Color(glow, 0.18f + 0.1f * pulse));
            DrawCircle(orb, 6f + 3f * ca, new Color(glow, 0.7f));
            DrawCircle(orb, 3f, new Color("FCF3D9"));

            if (ca <= 0f) return;

            // Ritual: Lichtsäule, aufsteigende und einwirbelnde Funken
            DrawRect(new Rect2(-26, -900, 52, 860), new Color(_celebrateColor, 0.20f * ca));
            DrawRect(new Rect2(-10, -900, 20, 860), new Color(_celebrateColor, 0.40f * ca));
            DrawRect(new Rect2(-3, -900, 6, 860), new Color("FCF3D9", 0.7f * ca));
            for (int i = 0; i < 20; i++)
            {
                float t = ((1f - c) * 1.4f + i * 0.11f) % 1f;
                float ang = i * 2.4f + t * 4f;
                Vector2 s = i % 2 == 0
                    ? new Vector2(Mathf.Sin(i * 1.7f) * (18f + 50f * t), -50f - t * 240f)          // steigt auf
                    : orb + Vector2.FromAngle(ang) * (90f * (1f - t));                            // wirbelt in die Schale
                DrawRect(new Rect2(s, new Vector2(3, 3)), new Color(i % 3 == 0 ? new Color("FCF3D9") : _celebrateColor, (1f - t) * ca));
            }
        }

        /// <summary>Dorftruhe: beschlagene Holzkiste mit Bernstein-Schloss (Palette).</summary>
        private void DrawChest()
        {
            var body = new Rect2(-22, -14, 44, 24);
            var lid  = new Rect2(-22, -26, 44, 13);
            DrawRect(new Rect2(-25, -29, 50, 42), Outline);
            DrawRect(body, new Color("814530"));                       // Erde_2
            DrawRect(lid, new Color("9F5F3A"));                        // Erde_3
            DrawRect(new Rect2(-22, -26, 44, 3), new Color("BA8150"));  // Erde_4, Lichtkante
            DrawRect(new Rect2(-22, -14, 44, 2), Outline);
            foreach (float x in new[] { -16f, 13f })
                DrawRect(new Rect2(x, -26, 3, 36), new Color("4E415B"));  // Neutral_3, Beschlag
            DrawRect(new Rect2(-4, -17, 8, 9), Outline);
            DrawRect(new Rect2(-3, -16, 6, 7), new Color("E7A203"));     // Bernstein_3, Schloss
            DrawRect(new Rect2(-1, -14, 2, 3), Outline);
        }
    }
}
