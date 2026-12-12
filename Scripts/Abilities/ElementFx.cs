using Godot;
using SurvivorGame.Combat;

namespace SurvivorGame.Abilities
{
    /// <summary>
    /// Elementarbending-Effekte: Das Element sammelt sich, nimmt Form an und löst sich wieder auf.
    /// Eine einzige Partikelschicht pro Welt (ein _Draw für alle), damit auch viele Geschosse günstig bleiben.
    ///
    ///   Gather   – Partikel strömen von außen zu einem Punkt (das Element sammelt sich)
    ///   Trail    – einzelne Partikel hinter einem fliegenden Geschoss (Spur)
    ///   Dissolve – Partikel lösen sich nach außen auf (Ende eines Geschosses / einer Fläche)
    ///
    /// Jedes Element verhält sich anders: Feuer steigt als Glut auf, Erde fällt als Geröll und Staub,
    /// Wasser spritzt als Tropfen, Wind zieht als Schlieren, Seelen schweben als Irrlichter nach oben.
    /// Farben stammen aus der Spielpalette (Assets/Palette/Survivorgame_Palette.gpl).
    /// </summary>
    public partial class ElementFx : Node2D
    {
        private const int Max = 2400;

        private struct P
        {
            public Vector2 Pos, Vel, Home;
            public float   Age, Life, Size, Phase;
            public Color   Col;
            public DamageElement El;
            public bool    Gather;
        }

        private static ElementFx _instance;
        private readonly P[] _ps = new P[Max];
        private int _count;

        // ─── Palettenfarben je Element ──────────────────────────────────────
        private static readonly Color[] FireCols  = { new("FDCA3A"), new("EA7105"), new("CB5204"), new("AD3202") };      // Bernstein_4, Feuer_3, Feuer_2, Feuer_1
        private static readonly Color[] EarthCols = { new("CFAB77"), new("9F5F3A"), new("737058"), new("555440") };      // Erde_5, Erde_3, Stein_3, Stein_2
        private static readonly Color[] WaterCols = { new("D6EDEE"), new("86CAF4"), new("45A2EC"), new("2279DC") };      // Wind_4 (Gischt), Wasser_6, Wasser_5, Wasser_4
        private static readonly Color[] WindCols  = { new("FCF3D9"), new("D6EDEE"), new("B5D4DB"), new("96B8C3") };      // Neutral_7, Wind_4, Wind_3, Wind_2
        private static readonly Color[] SoulCols  = { new("EEA2D4"), new("C95BBA"), new("9B2F9D"), new("D6EDEE") };      // Tod_6, Tod_5, Tod_4, Wind_4 (bleicher Kern)

        private static Color[] Cols(DamageElement el) => el switch
        {
            DamageElement.Fire  => FireCols,
            DamageElement.Earth => EarthCols,
            DamageElement.Water => WaterCols,
            DamageElement.Wind  => WindCols,
            DamageElement.Death => SoulCols,
            _                   => null,
        };

        /// <summary>Element eines Effekts: ausdrücklich gesetzt, sonst das Element des Besitzers.</summary>
        public static DamageElement Resolve(DamageElement? explicitElement, Player owner)
        {
            if (explicitElement.HasValue) return explicitElement.Value;
            if (owner != null && GodotObject.IsInstanceValid(owner) && owner.Data != null)
                return ElementReactions.FromCharacter(owner.Data.Element);
            return DamageElement.None;
        }

        private static ElementFx Get(Node caller)
        {
            if (_instance != null && GodotObject.IsInstanceValid(_instance) && _instance.IsInsideTree()) return _instance;
            if (caller == null || !caller.IsInsideTree()) return null;
            _instance = new ElementFx { ZIndex = 3, Name = "ElementFx" };
            GameWorld.AddToWorld(caller, _instance);
            return _instance;
        }

        private static float Rand(float a, float b) => a + GD.Randf() * (b - a);

        // ─── Öffentliche Effekte ─────────────────────────────────────────────

        /// <summary>Das Element sammelt sich: Partikel strömen aus dem Umkreis auf den Punkt zu.</summary>
        public static void Gather(Node caller, Vector2 at, DamageElement el, float radius, int count, float time = 0.18f)
        {
            var cols = Cols(el);
            var fx = cols == null ? null : Get(caller);
            if (fx == null) return;
            for (int i = 0; i < count; i++)
            {
                Vector2 start = at + Vector2.FromAngle(Rand(0f, Mathf.Tau)) * radius * Rand(0.7f, 1.3f);
                fx.Add(new P
                {
                    Pos = start, Vel = start, Home = at, Life = time * Rand(0.7f, 1f), Size = Rand(2f, 3.5f),
                    Phase = Rand(0f, Mathf.Tau), Col = cols[GD.Randi() % cols.Length], El = el, Gather = true,
                });
            }
        }

        /// <summary>Ein Spurpartikel hinter einem fliegenden Geschoss.</summary>
        public static void Trail(Node caller, Vector2 at, Vector2 dir, DamageElement el, float size)
        {
            var cols = Cols(el);
            var fx = cols == null ? null : Get(caller);
            if (fx == null || fx._count > Max * 3 / 4) return; // bei sehr vielen Partikeln zuerst die Spuren sparen
            Vector2 back = dir == Vector2.Zero ? Vector2.Zero : -dir.Normalized();
            Vector2 side = back.Orthogonal() * Rand(-1f, 1f) * size * 0.5f;
            float speed = el == DamageElement.Wind ? 70f : 30f;
            fx.Add(new P
            {
                Pos = at + side, Vel = back * speed * Rand(0.5f, 1f) + side, Life = Rand(0.3f, 0.55f),
                Size = Mathf.Clamp(size * 0.4f, 2f, 4f), Phase = Rand(-1f, 1f),
                Col = cols[GD.Randi() % cols.Length], El = el,
            });
        }

        /// <summary>Die Form löst sich auf: Partikel fliegen auseinander und verblassen.</summary>
        public static void Dissolve(Node caller, Vector2 at, DamageElement el, float radius, int count, float speed = 80f)
        {
            var cols = Cols(el);
            var fx = cols == null ? null : Get(caller);
            if (fx == null) return;
            for (int i = 0; i < count; i++)
            {
                Vector2 dir = Vector2.FromAngle(Rand(0f, Mathf.Tau));
                fx.Add(new P
                {
                    Pos = at + dir * radius * Rand(0f, 0.6f), Vel = dir * speed * Rand(0.4f, 1f),
                    Life = Rand(0.35f, 0.7f), Size = Rand(2f, 4f), Phase = Rand(-1f, 1f),
                    Col = cols[GD.Randi() % cols.Length], El = el,
                });
            }
        }

        /// <summary>Partikel verteilt über eine Fläche (z. B. wenn eine Fläche endet).</summary>
        public static void Scatter(Node caller, Vector2 at, DamageElement el, float radius, int count)
        {
            var cols = Cols(el);
            var fx = cols == null ? null : Get(caller);
            if (fx == null) return;
            for (int i = 0; i < count; i++)
            {
                Vector2 off = Vector2.FromAngle(Rand(0f, Mathf.Tau)) * radius * Mathf.Sqrt(GD.Randf());
                fx.Add(new P
                {
                    Pos = at + off, Vel = off.Normalized() * Rand(5f, 25f), Life = Rand(0.35f, 0.7f),
                    Size = Rand(2f, 3.5f), Phase = Rand(-1f, 1f), Col = cols[GD.Randi() % cols.Length], El = el,
                });
            }
        }

        // ─── Simulation & Zeichnen ──────────────────────────────────────────

        private void Add(in P p)
        {
            if (_count >= Max) { _ps[GD.Randi() % Max] = p; return; } // voll: einen zufälligen ersetzen
            _ps[_count++] = p;
        }

        public override void _Process(double delta)
        {
            float dt = (float)delta;
            for (int i = 0; i < _count; i++)
            {
                ref P p = ref _ps[i];
                p.Age += dt;
                if (p.Age >= p.Life) { _ps[i] = _ps[--_count]; i--; continue; }

                if (p.Gather)
                {
                    float t = p.Age / p.Life;
                    float e = t * t;                       // beschleunigt zum Ziel hin
                    Vector2 start = p.Vel;                 // Startpunkt steckt in Vel
                    Vector2 curl  = (start - p.Home).Orthogonal() * 0.35f * Mathf.Sin(t * Mathf.Pi);
                    p.Pos = start.Lerp(p.Home, e) + curl;
                    continue;
                }

                switch (p.El)
                {
                    case DamageElement.Fire:  p.Vel.Y -= 70f * dt;  p.Vel *= 1f - 2.5f * dt; break;   // Glut steigt auf
                    case DamageElement.Earth: p.Vel.Y += 280f * dt; p.Vel.X *= 1f - 2f * dt; break;    // Geröll fällt
                    case DamageElement.Water: p.Vel.Y += 220f * dt; break;                              // Tropfen im Bogen
                    case DamageElement.Wind:  p.Vel = p.Vel.Rotated(p.Phase * 4f * dt) * (1f - 1.5f * dt); break; // Schlieren kräuseln sich
                    case DamageElement.Death:
                        p.Vel.Y -= 30f * dt; p.Vel *= 1f - 2f * dt;
                        p.Pos.X += Mathf.Sin(p.Age * 9f + p.Phase * 3f) * 18f * dt;                   // Irrlichter schwanken
                        break;
                }
                p.Pos += p.Vel * dt;
            }
            if (_count > 0 || Visible) QueueRedraw();
        }

        public override void _Draw()
        {
            for (int i = 0; i < _count; i++)
            {
                ref P p = ref _ps[i];
                float t = p.Age / p.Life;
                float a = p.Gather ? Mathf.Min(1f, t * 3f) : 1f - t * t;
                Vector2 pos = p.Pos.Round();
                Color c = new(p.Col, a);

                switch (p.El)
                {
                    case DamageElement.Wind:
                    {
                        Vector2 v = p.Gather ? (p.Home - p.Pos) : p.Vel;
                        Vector2 d = v == Vector2.Zero ? Vector2.Right : v.Normalized();
                        float len = 4f + p.Size * 2f;
                        DrawLine(pos, pos - d * len, c, 2f);
                        break;
                    }
                    case DamageElement.Death:
                    {
                        float s = Mathf.Round(p.Size);
                        DrawRect(new Rect2(pos - new Vector2(s, s), new Vector2(s * 2f, s * 2f)), new Color(p.Col, a * 0.25f));
                        DrawRect(new Rect2(pos - new Vector2(s, s) * 0.5f, new Vector2(s, s)), c);
                        break;
                    }
                    case DamageElement.Fire:
                    {
                        float s = Mathf.Max(1f, Mathf.Round(p.Size * (1f - t * 0.6f)));
                        DrawRect(new Rect2(pos, new Vector2(s, s)), c);
                        break;
                    }
                    default:
                    {
                        float s = Mathf.Round(p.Size);
                        DrawRect(new Rect2(pos, new Vector2(s, s)), c);
                        break;
                    }
                }
            }
        }
    }
}
