using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Villages
{
    /// <summary>
    /// Ein Dorf: freie Ruhezone (Variante B). Gegner kommen nicht hinein und verlieren Spieler darin
    /// aus den Augen, Spieler nehmen drinnen keinen Schaden und heilen langsam. Dafür gibt es für
    /// Kills aus dem Dorf heraus keine Belohnung, und der Boss-Timer läuft weiter.
    ///
    /// Dieser Node zeichnet Platz, Palisade mit vier Toren und Rauch (z-Index zwischen Karte und
    /// Figuren) und legt die Gebäude als eigene Objekte in die y-sortierten Entities.
    /// Platzierung: VillageManager.
    /// </summary>
    public partial class Village : Node2D
    {
        public const float Radius = 430f;
        public const float GateWidthDeg = 22f;

        /// <summary>Alle geladenen Dörfer (für schnelle Abfragen durch Gegner und Spieler).</summary>
        public static readonly List<Village> All = new();

        public Vector2I Cell        { get; set; }
        public string   VillageName { get; set; } = "Dorf";
        public string   Culture     { get; set; } = "Überregional";
        public int      Seed        { get; set; }

        private readonly List<VillageBuilding> _buildings = new();
        private float _time;

        // ─── Abfragen ─────────────────────────────────────────────────────

        public static Village At(Vector2 pos, float margin = 0f)
        {
            float r = Radius + margin;
            foreach (var v in All)
                if (IsInstanceValid(v) && v.GlobalPosition.DistanceSquaredTo(pos) <= r * r) return v;
            return null;
        }

        public static bool IsInside(Vector2 pos) => At(pos) != null;

        /// <summary>Schiebt eine Position aus allen Dörfern hinaus (für Gegner). True = wurde verschoben.</summary>
        public static bool PushOut(ref Vector2 pos, float margin)
        {
            float r = Radius + margin;
            foreach (var v in All)
            {
                if (!IsInstanceValid(v)) continue;
                Vector2 d = pos - v.GlobalPosition;
                if (d.LengthSquared() >= r * r) continue;
                pos = v.GlobalPosition + (d == Vector2.Zero ? Vector2.Right : d.Normalized()) * r;
                return true;
            }
            return false;
        }

        // ─── Aufbau ───────────────────────────────────────────────────────

        public override void _Ready()
        {
            All.Add(this);
            AddToGroup("village");
            ZIndex = -5; // über der Karte (-10), unter den Figuren

            // Rauch über den Dächern: subtiler Hinweis aus der Ferne (über allem gezeichnet)
            AddChild(new VillageSmoke { Position = new Vector2(-150, -150), ZAsRelative = false, ZIndex = 30 });

            var rng = new RandomNumberGenerator { Seed = (ulong)Seed };
            // Gebäude im Kreis um den Platz, Reihenfolge je Dorf etwas verschieden
            var kinds = new List<VillageBuilding.Kind>
            {
                VillageBuilding.Kind.Schmied, VillageBuilding.Kind.Materialhaendler, VillageBuilding.Kind.Gluecksspiel,
                VillageBuilding.Kind.Verzauberer, VillageBuilding.Kind.Wirt,
            };
            for (int i = kinds.Count - 1; i > 0; i--) { int j = rng.RandiRange(0, i); (kinds[i], kinds[j]) = (kinds[j], kinds[i]); }
            float start = rng.RandfRange(0f, Mathf.Tau);
            for (int i = 0; i < kinds.Count; i++)
            {
                float a = start + Mathf.Tau * i / kinds.Count;
                var b = new VillageBuilding
                {
                    BuildingKind   = kinds[i],
                    Village        = this,
                    GlobalPosition = GlobalPosition + Vector2.FromAngle(a) * 250f,
                };
                _buildings.Add(b);
                GameWorld.AddToWorld(this, b);
            }

            // Dorftruhe am Platz: alle Truhen einer Welt teilen sich einen Speicher für Bruchstücke
            var chest = new VillageBuilding
            {
                BuildingKind   = VillageBuilding.Kind.Truhe,
                Village        = this,
                GlobalPosition = GlobalPosition + new Vector2(-90, 70),
            };
            _buildings.Add(chest);
            GameWorld.AddToWorld(this, chest);
        }

        public override void _ExitTree()
        {
            All.Remove(this);
            foreach (var b in _buildings)
                if (IsInstanceValid(b)) b.QueueFree();
            _buildings.Clear();
        }

        public override void _Process(double delta)
        {
            _time += (float)delta;
            QueueRedraw();
        }

        // Farben aus der Spielpalette
        private static readonly Color Ground     = new("CFAB77");   // Erde_5
        private static readonly Color GroundEdge = new("BA8150");   // Erde_4
        private static readonly Color Wood       = new("814530");   // Erde_2
        private static readonly Color WoodLight  = new("9F5F3A");   // Erde_3
        private static readonly Color Outline    = new("1B051C");   // Neutral_1
        private static readonly Color RuneGlow   = new("FDCA3A");   // Bernstein_4

        public override void _Draw()
        {
            // Platz
            DrawCircle(Vector2.Zero, Radius, new Color(GroundEdge, 0.55f));
            DrawCircle(Vector2.Zero, Radius - 24f, new Color(Ground, 0.55f));

            // Palisade: Pfähle im Kreis, an den vier Toren ausgespart
            float gate = Mathf.DegToRad(GateWidthDeg) * 0.5f;
            int posts = 72;
            for (int i = 0; i < posts; i++)
            {
                float a = Mathf.Tau * i / posts;
                if (IsGate(a, gate)) continue;
                Vector2 p = Vector2.FromAngle(a) * Radius;
                var r = new Rect2(p - new Vector2(7, 18), new Vector2(14, 22));
                DrawRect(r.Grow(2f), Outline);
                DrawRect(r, i % 2 == 0 ? Wood : WoodLight);
                DrawColoredPolygon(new[] { p + new Vector2(-7, -18), p + new Vector2(0, -27), p + new Vector2(7, -18) }, Outline);
            }

            // Bannsteine an den Toren: leuchten sanft (zeigen, wo man hineinkommt)
            float pulse = 0.5f + 0.5f * Mathf.Sin(_time * 2f);
            for (int g = 0; g < 4; g++)
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector2 p = Vector2.FromAngle(Mathf.Pi * 0.5f * g + side * (gate + 0.05f)) * Radius;
                    DrawCircle(p, 15f, new Color(RuneGlow, 0.12f + 0.12f * pulse));
                    DrawRect(new Rect2(p - new Vector2(8, 16), new Vector2(16, 20)).Grow(2f), Outline);
                    DrawRect(new Rect2(p - new Vector2(8, 16), new Vector2(16, 20)), new Color("737058")); // Stein_3
                    DrawRect(new Rect2(p - new Vector2(2, 12), new Vector2(4, 10)), new Color(RuneGlow, 0.6f + 0.4f * pulse));
                }

            // Brunnen in der Mitte (Rast: Spieler heilen im Dorf)
            DrawCircle(Vector2.Zero, 30f, Outline);
            DrawCircle(Vector2.Zero, 27f, new Color("737058"));
            DrawCircle(Vector2.Zero, 19f, new Color("1F348D"));
            DrawCircle(new Vector2(-5, -5), 6f, new Color("45A2EC", 0.6f + 0.3f * pulse));
        }

        private static bool IsGate(float angle, float halfWidth)
        {
            for (int g = 0; g < 4; g++)
                if (Mathf.Abs(Mathf.AngleDifference(angle, Mathf.Pi * 0.5f * g)) < halfWidth) return true;
            return false;
        }
    }

    /// <summary>Rauchsäule über dem Dorf (weiche, aufsteigende Kreise).</summary>
    public partial class VillageSmoke : Node2D
    {
        private float _time;

        public override void _Process(double delta)
        {
            _time += (float)delta;
            QueueRedraw();
        }

        public override void _Draw()
        {
            for (int i = 0; i < 7; i++)
            {
                float t = Mathf.PosMod(_time * 0.25f + i / 7f, 1f);
                Vector2 p = new(Mathf.Sin(t * 5f + i) * 12f * t, -t * 260f);
                float r = 10f + 26f * t;
                DrawCircle(p, r, new Color("9D8B7D", 0.22f * (1f - t))); // Neutral_5
            }
        }
    }
}
