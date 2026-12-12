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
        public enum Kind { Schmied, Materialhaendler, Gluecksspiel, Verzauberer, Wirt }

        public Kind    BuildingKind { get; set; }
        public Village Village      { get; set; }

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
            _                     => k.ToString(),
        };

        public override void _Ready()
        {
            CollisionLayer = 16; // interactable
            CollisionMask  = 1;  // player_body
            Monitorable    = false;
            AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = 70f } });
            BodyEntered += OnBodyEntered;
            BodyExited  += OnBodyExited;

            _prompt = MakeLabel("[Aktiv-Taste] Betreten", new Vector2(-90, -96), 12, UI.MenuStyle.Accent);
            _prompt.Visible = false;
            AddChild(_prompt);
            AddChild(MakeLabel(Title(BuildingKind), new Vector2(-90, 28), 12, UI.MenuStyle.TitleColor));
        }

        private static Label MakeLabel(string text, Vector2 pos, int size, Color color)
        {
            var l = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center, Position = pos, Size = new Vector2(180, 20) };
            l.AddThemeFontSizeOverride("font_size", size);
            l.AddThemeConstantOverride("outline_size", 4);
            l.AddThemeColorOverride("font_outline_color", UI.MenuStyle.Outline);
            l.AddThemeColorOverride("font_color", color);
            return l;
        }

        public override void _Process(double delta)
        {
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

            // Symbol über der Tür
            Vector2 s = new(0, -26);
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
    }
}
