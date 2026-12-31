using Godot;
using System.Collections.Generic;
using SurvivorGame.Villages;

namespace SurvivorGame
{
    /// <summary>
    /// Geplanter Übergang über Fluss oder Lava: gerade Linie von Land zu Land, waagerecht oder senkrecht (Weltkoordinaten).
    /// JointA, JointB: Dieses Ende schließt mitten in der Lava an ein anderes Teilstück an (geknickte Reihe aus Trittsteinen).
    /// Big: großer Lavastrom, bekommt immer eine Steinbrücke.
    /// </summary>
    public readonly record struct CrossingPlan(Vector2 A, Vector2 B, bool JointA = false, bool JointB = false, bool Big = false)
    {
        public bool Joint => JointA || JointB;
        public Vector2 Mid => (A + B) * 0.5f;
        public float DistanceTo(Vector2 p) => Geometry2D.GetClosestPointToSegment(p, A, B).DistanceTo(p);
    }

    /// <summary>
    /// Übergänge der Welt aus Flussgebieten (ab Generation 4), je Chunk von WorldArtLayer aufgebaut:
    ///   • gemauerte Brücke, wo ein Weg einen Fluss quert,
    ///   • behelfsmäßige Steinbrücke über große Lavaströme,
    ///   • Trittsteine über kleine Lavaläufe. Figuren hüpfen von Stein zu Stein (<see cref="Hop"/>) und treten nie in die Lava.
    /// Wege planen ihre Übergänge in Terrain.RoadMap, die übrigen Lavaübergänge kommen aus Generation.BasinMap.
    /// </summary>
    public sealed class Crossing
    {
        public enum Kind { Bridge, Rough, Stones }

        public Kind    Type;
        public Rect2   Rect;       // begehbare Fläche (Fußpunkte)
        public Vector2 From, To;   // erster und letzter Punkt des Übergangs
        public bool    Vertical;

        private const float Piece = 64f;        // Länge eines Brückenstücks, Abstand der Trittsteine
        private const float BigGap = 280f;      // breitere Lavaströme bekommen eine Steinbrücke
        private const float DeckHalf = 40f, RoughHalf = 40f, StoneHalf = 36f;

        private static Dictionary<string, VillageDef> _defs;
        private static VillageDef Def(string name) =>
            (_defs ??= VillageArt.LoadSet("res://Assets/World/Crossings/", "crossings.json")).GetValueOrDefault(name);

        /// <summary>Genaue Lage am gezeichneten Ufer bestimmen; null = hier ist gar nichts zu überqueren.</summary>
        public static Crossing Resolve(WaterMap water, CrossingPlan plan)
        {
            Vector2 d = plan.B - plan.A;
            float len = d.Length();
            if (len < 1f) return null;
            Vector2 dir = d / len, side = new(-dir.Y, dir.X);
            float first = -1f, last = -1f;
            bool lava = false;
            bool Wet(float t)
            {
                bool wet = false;
                foreach (float s in new[] { -36f, 0f, 36f })
                {
                    var b = water.Drawn(plan.A + dir * t + side * s);
                    if (!WaterMap.Blocks(b)) continue;
                    wet = true; lava |= b == BiomeType.Lava;
                }
                return wet;
            }
            // Letzte nasse Stelle vor 88 px trockenem Land; gibt es das bis zur Grenze nicht, vor dem breitesten trockenen Streifen
            float Shore(float wet, float step, float limit)
            {
                float best = wet, widest = 0f;
                for (float t = wet + step; ; t += step)
                {
                    float dry = Mathf.Abs(t - wet);
                    if (dry >= 88f) return wet;
                    bool end = (limit - t) * step <= 0f;
                    if (!end && !Wet(t)) continue;
                    if (dry > widest) { widest = dry; best = wet; }
                    if (end) return best;
                    wet = t;
                }
            }
            for (float t = 0f; t <= len; t += 8f)
                if (Wet(t)) { if (first < 0f) first = t; last = t; }
            if (first < 0f) return null;
            // Reicht der Strom über die Enden hinaus (breit, oder ein zweiter dicht daneben), bis ans trockene Land verlängern
            if (!plan.JointA) first = Shore(first, -8f, -200f);
            if (!plan.JointB) last = Shore(last, 8f, len + 200f);
            var c = new Crossing { Vertical = Mathf.Abs(dir.Y) > 0.5f };
            c.Type = !lava ? Kind.Bridge : plan.Joint || (!plan.Big && last - first <= BigGap) ? Kind.Stones : Kind.Rough;
            float from = first - (plan.JointA ? StoneHalf : 40f), to = last + (plan.JointB ? StoneHalf : 40f);
            if (c.Type != Kind.Stones)
            {
                // ganze Stücke, mittig über dem Strom
                float mid = (from + to) * 0.5f, half = Mathf.Ceil((to - from) / Piece) * Piece * 0.5f;
                from = mid - half; to = mid + half;
            }
            c.From = plan.A + dir * from; c.To = plan.A + dir * to;
            float wide = c.Type == Kind.Bridge ? DeckHalf : c.Type == Kind.Rough ? RoughHalf : StoneHalf;
            c.Rect = new Rect2(c.From, Vector2.Zero).Expand(c.To).GrowIndividual(c.Vertical ? wide : 0f, c.Vertical ? 0f : wide, c.Vertical ? wide : 0f, c.Vertical ? 0f : wide);
            return c;
        }

        /// <summary>Bilder erzeugen: flache Teile in ground, Brückenpfeiler zwischen die Figuren in objects.</summary>
        public void Build(Node ground, Node objects)
        {
            Vector2 lo = From.Min(To), hi = From.Max(To), step = Vertical ? new Vector2(0f, Piece) : new Vector2(Piece, 0f);
            void Put(string name, Vector2 at)
            {
                if (Def(name) is not { } def) return;
                var s = VillageArt.MakeFlat(def, at.Round());
                s.ZIndex = -7; s.ZAsRelative = false;
                ground.AddChild(s);
            }
            int Pick(Vector2 p, int n) => 1 + Mathf.PosMod(Mathf.FloorToInt(p.X / 8f) * 7 + Mathf.FloorToInt(p.Y / 8f) * 13, n);
            if (Type == Kind.Stones)
            {
                // Steine liegen auf einem festen Raster: Teilstücke, die sich treffen, teilen sich den Stein
                float a = Vertical ? lo.Y : lo.X, b = Vertical ? hi.Y : hi.X;
                for (int k = Mathf.CeilToInt((a - 8f) / Piece); k * Piece <= b + 8f; k++)
                {
                    Vector2 at = Vertical ? new Vector2(lo.X, k * Piece) : new Vector2(k * Piece, lo.Y);
                    Put($"Stone_{Pick(at / 8f, 4)}", at);
                }
                return;
            }
            string kind = (Type == Kind.Bridge ? "Bridge_" : "Rough_") + (Vertical ? "V" : "H");
            for (Vector2 at = lo + step * 0.5f; Vertical ? at.Y < hi.Y : at.X < hi.X; at += step) Put(kind + Pick(at, Type == Kind.Bridge ? 2 : 3), at);
            if (Type != Kind.Bridge || Def("Bridge_Post") is not { } post) return;
            Vector2 across = Vertical ? new Vector2(DeckHalf + 8f, 0f) : new Vector2(0f, DeckHalf + 8f);
            foreach (var end in new[] { lo, hi })
                foreach (float s in new[] { -1f, 1f }) objects.AddChild(VillageArt.MakeSprite(post, end + across * s));
        }

        // ─── Von Stein zu Stein ───────────────────────────────────────────

        private static readonly List<Crossing> _stones = new();
        public static void Add(Crossing c)    { if (c.Type == Kind.Stones) _stones.Add(c); WaterMap.AddPassage(c.Rect); }
        public static void Remove(Crossing c) { _stones.Remove(c); WaterMap.RemovePassage(c.Rect); }
        /// <summary>Beim Verlassen der Spielwelt.</summary>
        public static void Reset() => _stones.Clear();

        /// <summary>
        /// Steht dieser Fußpunkt auf Trittsteinen? lift = wie hoch die Figur gerade springt (0 mitten auf einem Stein, am höchsten
        /// über der Lücke), toStone = Weg zum nächsten Stein.
        /// </summary>
        public static bool Hop(Vector2 feet, out float lift, out Vector2 toStone)
        {
            lift = 0f; toStone = Vector2.Zero;
            foreach (var c in _stones)
            {
                if (!c.Rect.HasPoint(feet)) continue;
                float a = c.Vertical ? feet.Y : feet.X, off = Mathf.Round(a / Piece) * Piece - a;
                float l = 13f * Mathf.Abs(Mathf.Sin(Mathf.Pi * a / Piece));
                // Wo sich zwei Reihen treffen, zählt der nähere Stein
                if (toStone != Vector2.Zero && l >= lift) continue;
                lift = l;
                toStone = c.Vertical ? new Vector2(0f, off) : new Vector2(off, 0f);
            }
            return toStone != Vector2.Zero || lift > 0f;
        }
    }
}
