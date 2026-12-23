using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Villages
{
    /// <summary>
    /// Ein Dorf: Ruhezone. Gegner kommen nicht hinein und verlieren Spieler darin
    /// aus den Augen, Spieler nehmen drinnen keinen Schaden und heilen langsam. Sind ALLE Spieler im
    /// Dorf, ist Rast (AllPlayersInside): Zeit steht, keine Angriffe, keine Beute.
    ///
    /// Aufbau aus <see cref="VillageSite"/> (Größe, Baustil, Grundriss, Seeseite) und
    /// <see cref="VillageLayout"/> (Tore, Häuser, Wege, Requisiten):
    ///   • Boden: Platz, Wege und Gärten als Textur unter allem (VillageArt.BuildGround)
    ///   • Mauer aus einzelnen Stücken mit Toren, Häuser, Brunnen, Requisiten – y-sortiert mit den Figuren
    ///   • Kollision: Mauer (offen an den Toren), Häuser, Brunnen und Requisiten (Ebene 6 wie Bäume)
    ///   • Seedorf: Steg vom Tor ins Wasser und ein vertäutes Boot
    /// Platzierung: VillageManager.
    /// </summary>
    public partial class Village : Node2D
    {
        /// <summary>Größtmöglicher Radius (für Abfragen ohne geladenes Dorf).</summary>
        public const float MaxRadius = 720f;
        public const float GateWidthDeg = 22f;

        /// <summary>Alle geladenen Dörfer (für schnelle Abfragen durch Gegner und Spieler).</summary>
        public static readonly List<Village> All = new();

        public VillageSite Site        { get; set; }
        public Vector2I    Cell        { get; set; }
        public string      VillageName { get; set; } = "Dorf";
        public string      Culture     { get; set; } = "Überregional";
        public int         Seed        { get; set; }
        public float       Radius => Site?.Radius ?? 430f;

        private readonly List<VillageBuilding> _buildings = new();
        private readonly List<(Sprite2D Sprite, Rect2 Screen, float FootY)> _fadeable = new();
        private Node2D _objects, _shadows;
        private Sprite2D _boat;
        private Vector2 _boatBase;
        private VillageLayout _layout;
        private Rect2? _pierRect;
        private bool _hasArt;
        private float _time;

        // ─── Abfragen ─────────────────────────────────────────────────────

        public static Village At(Vector2 pos, float margin = 0f)
        {
            foreach (var v in All)
            {
                if (!IsInstanceValid(v)) continue;
                float r = v.Radius + margin;
                if (v.GlobalPosition.DistanceSquaredTo(pos) <= r * r) return v;
            }
            return null;
        }

        public static bool IsInside(Vector2 pos) => At(pos) != null;

        /// <summary>
        /// Rast: ALLE lebenden Spieler sind in einem Dorf. Dann steht die Zeit (Rundenzeit, Schwierigkeit,
        /// Spawns, Abklingzeiten), Fähigkeiten lösen nicht aus und Kills geben keine Belohnung.
        /// Ist auch nur einer draußen, läuft alles normal – auch Kills aus dem Dorf heraus zählen.
        /// Wird jedes Bild vom VillageManager aktualisiert.
        /// </summary>
        public static bool AllPlayersInside { get; private set; }

        public static void UpdateRest(SceneTree tree)
        {
            int alive = 0;
            bool all = true;
            foreach (Node n in tree.GetNodesInGroup("player"))
            {
                if (n is not Player p || !IsInstanceValid(p) || p.IsDead) continue;
                alive++;
                if (!IsInside(p.GlobalPosition)) { all = false; break; }
            }
            AllPlayersInside = alive > 0 && all;
        }

        /// <summary>Beim Verlassen der Spielwelt zurücksetzen.</summary>
        public static void ResetRest() => AllPlayersInside = false;

        /// <summary>Schiebt eine Position aus allen Dörfern hinaus (für Gegner). True = wurde verschoben.</summary>
        public static bool PushOut(ref Vector2 pos, float margin)
        {
            foreach (var v in All)
            {
                if (!IsInstanceValid(v)) continue;
                float r = v.Radius + margin;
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
            ZIndex = -7; ZAsRelative = false;   // Torzeichen am Boden: über Boden und Schatten, unter den Figuren
            Site ??= new VillageSite { Position = GlobalPosition, Radius = 480f, Seed = Seed, Cell = Cell };
            _layout = new VillageLayout(Site);
            _hasArt = VillageArt.Available;

            // Rauch über dem Wirtshaus: subtiler Hinweis aus der Ferne
            if (!_hasArt) AddChild(new VillageSmoke { Position = new Vector2(-150, -150), ZAsRelative = false, ZIndex = 30 });

            _shadows = new Node2D { Name = "Shadows", ZIndex = -7, ZAsRelative = false };
            // Frische Bildschirmkopie für den Schatten-Shader: Die automatische Kopie entsteht schon beim
            // ersten Weltgrafik-Schatten (Ebene −8), also bevor der Boden hier gezeichnet ist – ohne diese
            // Kopie lesen die Schatten veralteten Boden (dunkle Rechtecke, fremde Streifen).
            _shadows.AddChild(new BackBufferCopy { CopyMode = BackBufferCopy.CopyModeEnum.Viewport });
            AddChild(_shadows);
            if (_hasArt) AddChild(VillageArt.BuildGround(_layout, Site));

            _objects = new Node2D { Name = $"Village_{Cell.X}_{Cell.Y}", YSortEnabled = true };
            GameWorld.Instance?.Entities?.AddChild(_objects);
            if (_objects.GetParent() == null) AddChild(_objects);
            _objects.GlobalPosition = GlobalPosition;

            var body = new StaticBody2D { Name = "Solid", CollisionLayer = WorldArt.WorldArtLayer.SolidLayer, CollisionMask = 0 };
            AddChild(body);

            BuildWall(body);
            BuildHouses(body);
            BuildProps(body);
            if (Site.IsLake)
            {
                BuildPier();
                // Der Steg führt über das Wasser: dort ist die Uferkante offen
                var pier = VillageLayout.PierRectFor(Site);
                pier.Position += GlobalPosition;
                _pierRect = pier;
                WaterMap.AddPassage(pier);
            }

            // Lichtung im Wald: Waldboden wird zur Wiese
            if (GameWorld.Instance?.GetNodeOrNull("WorldArt") is WorldArt.WorldArtLayer art)
                Callable.From(() => { if (IsInstanceValid(art)) art.AddClearing(GlobalPosition, Radius + 30f); }).CallDeferred();
        }

        private void BuildWall(StaticBody2D body)
        {
            string style = Site.Style.ToString();
            float R = Radius;
            float gateHalf = VillageLayout.GateHalfWidth / R;
            float step = Site.Style is VillageStyle.Holz or VillageStyle.Frost or VillageStyle.Schilf ? 15f : 26f;
            int count = Mathf.CeilToInt(Mathf.Tau * R / step);
            var arc = new List<Vector2>();
            var rng = new RandomNumberGenerator { Seed = (ulong)(uint)(Seed ^ 0x3C1) };

            void FlushArc()
            {
                for (int i = 0; i + 1 < arc.Count; i++)
                    body.AddChild(new CollisionShape2D { Shape = new SegmentShape2D { A = arc[i] - new Vector2(0, VillageArt.CollisionLift), B = arc[i + 1] - new Vector2(0, VillageArt.CollisionLift) } });
                arc.Clear();
            }

            // Bei einem Tor beginnen, damit kein Bogen über die Lücke springt
            float start = _layout.Gates.Count > 0 ? _layout.Gates[0] : 0f;
            for (int i = 0; i <= count; i++)
            {
                float a = start + Mathf.Tau * i / count;
                bool gap = false;
                foreach (float g in _layout.Gates) if (Mathf.Abs(Mathf.AngleDifference(a, g)) < gateHalf) gap = true;
                Vector2 p = Vector2.FromAngle(a) * R;
                if (gap) { FlushArc(); continue; }
                if (i % 2 == 0 || i == count) arc.Add(p);
                if (i == count) break;
                if (_hasArt)
                {
                    var def = VillageArt.Get($"Wall_{style}_{rng.RandiRange(1, 3)}");
                    if (def != null) AddArt(def, p, shadow: true);
                }
            }
            FlushArc();

            // Torpfosten links und rechts jeder Lücke
            foreach (float g in _layout.Gates)
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector2 p = Vector2.FromAngle(g + side * (gateHalf + 10f / R)) * R;
                    body.AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = 20f }, Position = p - new Vector2(0, VillageArt.CollisionLift) });
                    if (_hasArt && VillageArt.Get($"Gate_{style}") is { } gd) AddArt(gd, p, shadow: true);
                }
        }

        private void BuildHouses(StaticBody2D body)
        {
            foreach (var h in _layout.Houses)
            {
                // Kollision: Grundfläche, um den Körperversatz nach oben geschoben
                var rect = h.Foot;
                float top = rect.Position.Y - 18f, bottom = rect.End.Y - VillageArt.CollisionLift - 6f;
                if (h.Kind == VillageBuilding.Kind.Schrein) { top = rect.Position.Y - 10f; bottom = rect.End.Y - 22f; }
                body.AddChild(new CollisionShape2D
                {
                    Shape    = new RectangleShape2D { Size = new Vector2(rect.Size.X, Mathf.Max(10f, bottom - top)) },
                    Position = new Vector2(rect.GetCenter().X, (top + bottom) * 0.5f),
                });

                var def = VillageArt.Get(h.Def);
                if (h.Kind == VillageBuilding.Kind.Schrein && _hasArt) def = World.PlaceArt.GetAlways("Shrine");
                if (h.Kind is VillageBuilding.Kind kind)
                {
                    var b = new VillageBuilding
                    {
                        BuildingKind = kind,
                        Village      = this,
                        Lift         = VillageArt.SortLift,
                        HouseDef     = def,
                        SignOffset   = new Vector2(rect.GetCenter().X - h.Door.X, 0f),
                        Position     = h.Door - new Vector2(0f, VillageArt.SortLift),
                    };
                    _buildings.Add(b);
                    _objects.AddChild(b);
                    if (def?.Shadow != null) _shadows.AddChild(VillageArt.MakeShadow(def, h.Door + new Vector2(rect.GetCenter().X - h.Door.X, 0f)));
                    if (def != null) RegisterFade(b.HouseSprite, def, new Vector2(rect.GetCenter().X, rect.End.Y));
                }
                else if (def != null)
                {
                    Vector2 foot = new(rect.GetCenter().X, rect.End.Y);
                    var s = AddArt(def, foot, shadow: true);
                    RegisterFade(s, def, foot);
                }
                if (def != null)
                    foreach (var sm in def.Smoke)
                        AddChild(new VillageSmoke { Position = new Vector2(rect.GetCenter().X, rect.End.Y) + sm, ZAsRelative = false, ZIndex = 30, Scale = new Vector2(0.45f, 0.45f), Phase = (float)GD.Randf() });
            }

            // Dorftruhe am Platz: alle Truhen einer Welt teilen sich einen Speicher für Bruchstücke
            var chest = new VillageBuilding
            {
                BuildingKind = VillageBuilding.Kind.Truhe,
                Village      = this,
                Lift         = VillageArt.SortLift,
                Position     = _layout.Chest - new Vector2(0f, VillageArt.SortLift),
            };
            _buildings.Add(chest);
            _objects.AddChild(chest);
            body.AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = 16f }, Position = _layout.Chest - new Vector2(0, VillageArt.CollisionLift) });
        }

        private void BuildProps(StaticBody2D body)
        {
            foreach (var p in _layout.Props)
            {
                var def = VillageArt.Get(p.Def);
                if (def == null) continue;
                AddArt(def, p.Pos, shadow: true);
                if (p.Radius > 0f)
                    body.AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = p.Radius }, Position = p.Pos - new Vector2(0, VillageArt.CollisionLift - 4f) });
                else if (p.Radius < 0f)   // Marktstand: Theke
                    body.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(112f, 14f) }, Position = p.Pos - new Vector2(0, VillageArt.CollisionLift + 6f) });
            }
        }

        private void BuildPier()
        {
            if (!_hasArt) return;
            bool vertical = Mathf.Abs(_layout.PierDir.Y) > 0.5f;
            var seg = VillageArt.Get(vertical ? "Pier_V" : "Pier_H");
            var boat = VillageArt.Get(vertical ? "Boat_V" : "Boat_H");   // Boot liegt längs am Steg
            if (seg != null)
            {
                // Von außen nach innen zeichnen: Stücke nahe der Kamera (größeres y) zuletzt
                var order = new List<int>();
                for (int i = 0; i < _layout.PierSegments; i++) order.Add(i);
                if (_layout.PierDir.Y < 0f) order.Reverse();
                foreach (int i in order)
                {
                    Vector2 p = _layout.PierStart + _layout.PierDir * (64f * i);
                    var s = VillageArt.MakeFlat(seg, p);
                    s.ZIndex = -7; s.ZAsRelative = false;
                    AddChild(s);
                }
            }
            if (boat != null && !Site.Ferry)   // am Fährdorf legt stattdessen die Fähre an (Tombs.Ferry)
            {
                Vector2 side = new(-_layout.PierDir.Y, _layout.PierDir.X);
                _boatBase = _layout.Boat - side * 18f;
                _boat = VillageArt.MakeFlat(boat, _boatBase);
                _boat.ZIndex = -7; _boat.ZAsRelative = false;
                AddChild(_boat);
            }
        }

        private Sprite2D AddArt(VillageDef def, Vector2 ground, bool shadow)
        {
            var s = VillageArt.MakeSprite(def, ground);
            _objects.AddChild(s);
            if (shadow && VillageArt.MakeShadow(def, ground) is { } sh) _shadows.AddChild(sh);
            return s;
        }

        /// <summary>Häuser werden durchsichtig, wenn jemand dahinter steht.</summary>
        private void RegisterFade(Sprite2D s, VillageDef def, Vector2 foot)
        {
            if (s == null) return;
            var screen = new Rect2(foot - def.Base, def.Tex.GetSize());
            _fadeable.Add((s, screen, foot.Y));
        }

        public override void _ExitTree()
        {
            All.Remove(this);
            if (_pierRect is Rect2 pier) WaterMap.RemovePassage(pier);
            if (_objects != null && IsInstanceValid(_objects) && _objects.GetParent() != this) _objects.QueueFree();
            _buildings.Clear();
        }

        public override void _Process(double delta)
        {
            _time += (float)delta;
            QueueRedraw();

            // Boot schaukelt
            if (_boat != null) _boat.Position = _boatBase + new Vector2(0f, Mathf.Sin(_time * 1.6f) * 1.5f);

            // Durchsichtig, wenn ein Spieler dahinter steht (Füße hinter der Vorderkante, im Bild des Hauses)
            if (_fadeable.Count == 0) return;
            var feet = new List<Vector2>();
            foreach (Node n in GetTree().GetNodesInGroup("player"))
                if (n is Node2D p) feet.Add(p.GlobalPosition + new Vector2(0f, VillageArt.SortLift) - GlobalPosition);
            float k = Mathf.Min(1f, (float)delta * 8f);
            foreach (var (s, r, footY) in _fadeable)
            {
                if (!IsInstanceValid(s)) continue;
                bool behind = false;
                foreach (var f in feet)
                    if (f.Y < footY - 4f && r.Grow(-10f).HasPoint(f + new Vector2(0f, -30f))) { behind = true; break; }
                var m = s.Modulate;
                m.A = Mathf.Lerp(m.A, behind ? 0.45f : 1f, k);
                s.Modulate = m;
            }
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
            float pulse = 0.5f + 0.5f * Mathf.Sin(_time * 2f);
            if (_hasArt)
            {
                // Bannkreis im Tor: zeigt die Ruhezone an
                foreach (float g in _layout.Gates)
                {
                    Vector2 p = Vector2.FromAngle(g) * (Radius - 4f);
                    Vector2 t = new(-Mathf.Sin(g), Mathf.Cos(g));
                    for (int k = -3; k <= 3; k++)
                        DrawRect(new Rect2(p + t * (k * 18f) - new Vector2(3, 3), new Vector2(6, 6)), new Color(RuneGlow, 0.25f + 0.35f * pulse * (1f - Mathf.Abs(k) / 4f)));
                }
                return;
            }

            // Ohne Dorf-Sprites: einfacher Platz mit Palisade
            float R = Radius;
            DrawCircle(Vector2.Zero, R, new Color(GroundEdge, 0.55f));
            DrawCircle(Vector2.Zero, R - 24f, new Color(Ground, 0.55f));
            float gate = Mathf.DegToRad(GateWidthDeg) * 0.5f;
            int posts = Mathf.RoundToInt(R / 6f);
            for (int i = 0; i < posts; i++)
            {
                float a = Mathf.Tau * i / posts;
                bool isGate = false;
                foreach (float g in _layout.Gates) if (Mathf.Abs(Mathf.AngleDifference(a, g)) < VillageLayout.GateHalfWidth / R) isGate = true;
                if (isGate) continue;
                Vector2 p = Vector2.FromAngle(a) * R;
                var r = new Rect2(p - new Vector2(7, 18), new Vector2(14, 22));
                DrawRect(r.Grow(2f), Outline);
                DrawRect(r, i % 2 == 0 ? Wood : WoodLight);
            }
        }
    }

    /// <summary>Rauchsäule (weiche, aufsteigende Kreise) – über dem Dorf bzw. aus den Kaminen.</summary>
    public partial class VillageSmoke : Node2D
    {
        public float Phase { get; set; }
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
                float t = Mathf.PosMod(_time * 0.25f + i / 7f + Phase, 1f);
                Vector2 p = new(Mathf.Sin(t * 5f + i) * 12f * t, -t * 260f);
                float r = 10f + 26f * t;
                DrawCircle(p, r, new Color("9D8B7D", 0.22f * (1f - t))); // Neutral_5
            }
        }
    }
}
