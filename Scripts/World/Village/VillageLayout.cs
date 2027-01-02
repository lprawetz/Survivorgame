using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Villages
{
    /// <summary>Baustil eines Dorfes – richtet sich nach der Umgebung (Tools/WorldArt/VillageGen.cs).</summary>
    public enum VillageStyle { Holz, Fachwerk, Stein, Lehm, Frost, Schilf }

    /// <summary>Grundriss: Rundling (Häuser um den Platz), Straßendorf (Hauptstraße West–Ost), Haufendorf (verstreut).</summary>
    public enum VillagePlan { Rund, Strasse, Haufen }

    /// <summary>
    /// Ein Dorfplatz in der Welt, deterministisch aus Seed und Biomen (VillageManager). Ändert sich nie
    /// für eine Welt: Position, Größe, Stil, Grundriss und die Seeseite.
    /// </summary>
    public sealed class VillageSite
    {
        public Vector2I     Cell;
        public Vector2      Position;
        public float        Radius;
        public VillageStyle Style;
        public VillagePlan  Plan;
        public int          Seed;
        /// <summary>Seeseite: 0 Osten, 1 Süden, 2 Westen, 3 Norden; −1 = kein Seedorf.</summary>
        public int          LakeDir = -1;
        /// <summary>Abstand vom Dorfmittelpunkt bis zum ersten Wasser auf der Seeseite.</summary>
        public float        ShoreDist;
        /// <summary>So weit reicht das offene Wasser vor dem Steg (nur Welten aus Flussgebieten).</summary>
        public float        Fetch;

        /// <summary>Fährdorf am Grabsee: Der Steg führt zur Fähre (Tombs.Ferry), statt des kleinen Boots.</summary>
        public bool         Ferry;

        /// <summary>Bergdorf im Talgrund neben einem Bach (VillageManager.ValleySpots).</summary>
        public bool         Valley;

        public bool IsLake => LakeDir >= 0;
        public static Vector2 Cardinal(int dir) => dir switch { 0 => Vector2.Right, 1 => Vector2.Down, 2 => Vector2.Left, _ => Vector2.Up };
    }

    /// <summary>
    /// Grundriss eines Dorfes in Bodenkoordinaten (relativ zum Mittelpunkt, y nach unten).
    /// Häuser stehen immer mit der Tür nach Süden (Blick der Kamera); die Grundrisse unterscheiden sich
    /// in Toren, Straßen und der Anordnung. Alles wird so gesetzt, dass Tore, Platz und jede Tür frei
    /// erreichbar bleiben (Abstände ≥ 60 px, Spieler-Kollision hat 14 px Radius).
    /// </summary>
    public sealed class VillageLayout
    {
        public sealed class House
        {
            public VillageBuilding.Kind? Kind;   // null = Wohnhaus
            public string Def;                   // Sprite-Name (House_Holz_M1 …), null beim Schrein
            public Rect2  Foot;                  // Grundfläche am Boden
            public Vector2 Door;                 // Türpunkt (Vorderkante)
            public Rect2  Visual;                // Bildfläche des Sprites (ragt nach oben über die Grundfläche)
        }

        public sealed class Prop
        {
            public string  Def;
            public Vector2 Pos;
            public float   Radius;               // Kollision (0 = begehbar)
        }

        public readonly List<float>   Gates     = new();   // Winkel der Tore
        public readonly List<House>   Houses    = new();
        public readonly List<Prop>    Props     = new();
        public readonly List<Vector4> Paths     = new();   // Ax, Ay, Bx, By (Breite in PathWidths)
        public readonly List<float>   PathWidths = new();
        public readonly List<Rect2>   Gardens   = new();
        public Vector2 Chest;
        public float   PlazaRadius = 150f;

        // Seedorf
        public Vector2 PierStart, PierDir;
        public int     PierSegments;

        /// <summary>Stegstücke eines Seedorfs: vom Tor bis drei Stücke über das Ufer hinaus (3–9).</summary>
        public static int PierSegmentsFor(VillageSite site)
        {
            float len = Mathf.Max(0f, site.ShoreDist - (site.Radius + 30f)) + 64f * 3f;
            return Mathf.Clamp(Mathf.CeilToInt(len / 64f), 3, 9);
        }

        /// <summary>Steg eines Seedorfs als begehbare Fläche (Fußpunkte, relativ zur Dorfmitte).</summary>
        public static Rect2 PierRectFor(VillageSite site)
        {
            var dir = VillageSite.Cardinal(site.LakeDir);
            return PierRect(dir * (site.Radius + 30f), dir, PierSegmentsFor(site));
        }

        /// <summary>
        /// Begehbare Fläche eines Stegs aus 64-px-Stücken (Mitte des ersten Stücks, Richtung, Anzahl). Die Planken
        /// liegen 10 px hoch, darum sitzt die Fläche etwas über den Mittelpunkten.
        /// </summary>
        public static Rect2 PierRect(Vector2 start, Vector2 dir, int segments)
        {
            Vector2 a = start - dir * 40f, b = start + dir * (64f * (segments - 1) + 34f);
            Vector2 across = new Vector2(Mathf.Abs(dir.Y), Mathf.Abs(dir.X)) * 26f;
            Vector2 min = a.Min(b) - across - new Vector2(0f, 8f), max = a.Max(b) + across - new Vector2(0f, 8f);
            return new Rect2(min, max - min);
        }

        /// <summary>Ende eines Stegs (äußere Kante des letzten Stücks), relativ zu seinem Ursprung.</summary>
        public static Vector2 PierEnd(Vector2 start, Vector2 dir, int segments) => start + dir * (64f * (segments - 1) + 34f);
        public Vector2 Boat;

        public const float GateHalfWidth = 78f;
        private const float CorridorHalf = 72f, StreetHalf = 84f, Gap = 62f, WallMargin = 78f;

        private readonly VillageSite _site;
        private readonly RandomNumberGenerator _rng;
        private readonly List<Rect2> _blocked = new();         // Grundflächen + Requisiten (ohne Abstand)
        private readonly List<Vector3> _corridors = new();     // Ax, Ay, Halbbreite (bis zum Mittelpunkt bzw. B)
        private readonly List<(Vector2 A, Vector2 B, float Half)> _lanes = new();

        public VillageLayout(VillageSite site)
        {
            _site = site;
            _rng = new RandomNumberGenerator { Seed = (ulong)(uint)(site.Seed ^ 0x5A17) };
            Build();
        }

        // ─── Aufbau ───────────────────────────────────────────────────────

        private void Build()
        {
            float R = _site.Radius;
            PlazaRadius = 130f + (R - 480f) * 0.15f;

            // Tore
            switch (_site.Plan)
            {
                case VillagePlan.Strasse:
                    Gates.Add(0f); Gates.Add(Mathf.Pi);
                    if (_rng.Randf() < 0.5f) Gates.Add(_rng.Randf() < 0.5f ? Mathf.Pi * 0.5f : Mathf.Pi * 1.5f);
                    break;
                case VillagePlan.Haufen:
                {
                    var all = new List<float> { 0f, Mathf.Pi * 0.5f, Mathf.Pi, Mathf.Pi * 1.5f };
                    Shuffle(all);
                    int n = 2 + _rng.RandiRange(0, 1);
                    for (int i = 0; i < n; i++) Gates.Add(all[i] + _rng.RandfRange(-0.25f, 0.25f));
                    break;
                }
                default:
                    Gates.Add(0f); Gates.Add(Mathf.Pi * 0.5f); Gates.Add(Mathf.Pi); Gates.Add(Mathf.Pi * 1.5f);
                    if (R < 560f) Gates.RemoveAt(_rng.RandiRange(0, 3));
                    break;
            }
            if (_site.IsLake)
            {
                float a = _site.LakeDir * Mathf.Pi * 0.5f;
                bool has = false;
                foreach (float g in Gates) if (Mathf.Abs(Mathf.AngleDifference(g, a)) < 0.6f) has = true;
                if (!has) Gates.Add(a);
            }

            // Wege vom Tor zur Mitte (Straßendorf: durchgehende Hauptstraße)
            foreach (float g in Gates)
            {
                Vector2 outer = Vector2.FromAngle(g) * (R + 70f);
                Lane(outer, Vector2.Zero, CorridorHalf, 92f);
            }
            if (_site.Plan == VillagePlan.Strasse)
                Lane(new Vector2(-R - 70f, 0f), new Vector2(R + 70f, 0f), StreetHalf, 110f);

            // Platz: Brunnen und Truhe
            Vector2 well = _site.Plan == VillagePlan.Strasse ? new Vector2(_rng.RandfRange(-40f, 40f), -(StreetHalf + 60f)) : new Vector2(0f, -PlazaRadius * 0.62f);
            if (_site.Plan != VillagePlan.Strasse && GateNear(Mathf.Pi * 1.5f)) well = new Vector2(PlazaRadius * 0.62f, -PlazaRadius * 0.3f);
            AddProp($"Well_{_site.Style}", well, 32f);
            Chest = _site.Plan == VillagePlan.Strasse ? new Vector2(-90f, StreetHalf + 34f) : new Vector2(-PlazaRadius * 0.6f, PlazaRadius * 0.45f);
            _blocked.Add(new Rect2(Chest - new Vector2(24, 24), new Vector2(48, 36)));

            // Seedorf: Steg vom Tor bis ins Wasser
            if (_site.IsLake)
            {
                PierDir = VillageSite.Cardinal(_site.LakeDir);
                PierStart = PierDir * (R + 30f);
                PierSegments = PierSegmentsFor(_site);
                Vector2 side = new Vector2(-PierDir.Y, PierDir.X);
                Boat = PierStart + PierDir * (64f * (PierSegments - 1)) + side * 62f;
            }

            // Häuser mit Funktion zuerst (groß vor klein), dann Wohnhäuser
            var services = new List<(VillageBuilding.Kind Kind, int Size)>
            {
                (VillageBuilding.Kind.Wirt, 2), (VillageBuilding.Kind.Schmied, 1), (VillageBuilding.Kind.Materialhaendler, 1),
                (VillageBuilding.Kind.Verzauberer, _rng.Randf() < 0.5f ? 0 : 1), (VillageBuilding.Kind.Gluecksspiel, 0),
            };
            foreach (var (kind, size) in services) PlaceHouse(kind, size, true);
            PlaceShrine();

            int dwellings = R >= 700f ? 8 : R >= 620f ? 6 : R >= 540f ? 4 : 2;
            for (int i = 0; i < dwellings; i++) PlaceHouse(null, _rng.Randf() < 0.55f ? 0 : 1, false);

            Decorate();
            DoorPaths();
        }

        // ─── Häuser ───────────────────────────────────────────────────────

        private static readonly Vector2[] DefaultFoot = { new(140, 86), new(190, 92), new(250, 108) };

        private void PlaceHouse(VillageBuilding.Kind? kind, int size, bool required)
        {
            string style = _site.Style.ToString();
            string sz = size == 0 ? "S" : size == 1 ? "M" : "L";
            int variants = size == 2 ? 1 : 2;
            string def = $"House_{style}_{sz}{_rng.RandiRange(1, variants)}";
            var d = VillageArt.Get(def);
            Vector2 foot = d != null ? d.Foot : DefaultFoot[size];
            float doorX = d?.DoorX ?? 0f;
            float visH = d != null ? d.Base.Y : foot.Y + 160f;

            foreach (Vector2 anchor in Candidates(foot))
            {
                if (!TryHouse(anchor, foot, doorX, visH, Gap, true, out var h)) continue;
                h.Kind = kind; h.Def = d != null ? def : null;
                Commit(h);
                return;
            }
            if (!required) return;
            // Notlösung: zufällig, mit kleinerem Abstand; zuletzt auch auf Wegen (nie auf anderen Häusern)
            for (int pass = 0; pass < 2; pass++)
                for (int t = 0; t < 600; t++)
                {
                    Vector2 anchor = RandomInDisk(_site.Radius - WallMargin - foot.X * 0.5f);
                    if (!TryHouse(anchor, foot, doorX, visH, pass == 0 ? 34f : 20f, pass == 0, out var h)) continue;
                    h.Kind = kind; h.Def = d != null ? def : null;
                    Commit(h);
                    return;
                }
            GD.PushWarning($"[Village] {kind} fand keinen Platz (Dorf {_site.Cell}).");
        }

        private void PlaceShrine()
        {
            var foot = new Vector2(96, 34);
            foreach (Vector2 anchor in Candidates(foot))
            {
                if (!TryHouse(anchor, foot, 0f, ShrineVisH, 50f, true, out var h)) continue;
                h.Kind = VillageBuilding.Kind.Schrein;
                Commit(h);
                return;
            }
            for (int t = 0; t < 800; t++)
                if (TryHouse(RandomInDisk(_site.Radius - WallMargin - 60f), foot, 0f, ShrineVisH, 20f, false, out var h))
                {
                    h.Kind = VillageBuilding.Kind.Schrein; Commit(h); return;
                }
        }

        private void Commit(House h)
        {
            Houses.Add(h);
            _blocked.Add(h.Foot);
        }

        /// <summary>Mögliche Mittelpunkte der Grundfläche je Grundriss (vorne die passendsten).</summary>
        private IEnumerable<Vector2> Candidates(Vector2 foot)
        {
            float R = _site.Radius;
            var list = new List<Vector2>();
            switch (_site.Plan)
            {
                case VillagePlan.Rund:
                {
                    // Ring um den Platz, innen und außen
                    foreach (float rf in new[] { 0.50f, 0.62f, 0.40f, 0.72f })
                    {
                        int n = Mathf.Max(6, Mathf.RoundToInt(Mathf.Tau * R * rf / 230f));
                        float off = _rng.Randf() * Mathf.Tau;
                        var ring = new List<Vector2>();
                        for (int i = 0; i < n; i++) ring.Add(Vector2.FromAngle(off + Mathf.Tau * i / n) * R * rf);
                        Shuffle(ring);
                        list.AddRange(ring);
                    }
                    break;
                }
                case VillagePlan.Strasse:
                {
                    // Reihen nördlich und südlich der Hauptstraße, Türen zur Straße hin
                    float north = -(StreetHalf + 26f) - foot.Y * 0.5f;
                    float south = StreetHalf + 30f + foot.Y * 0.5f;
                    foreach (float rowY in new[] { north, south, north - foot.Y - 130f, south + foot.Y + 110f })
                    {
                        var row = new List<Vector2>();
                        for (float x = -R; x <= R; x += 40f) row.Add(new Vector2(x + _rng.RandfRange(-10f, 10f), rowY));
                        Shuffle(row);
                        list.AddRange(row);
                    }
                    break;
                }
                default:
                    for (int i = 0; i < 160; i++) list.Add(RandomInDisk(R * 0.78f));
                    break;
            }
            for (int i = 0; i < 200; i++) list.Add(RandomInDisk(R * 0.8f));
            return list;
        }

        private const float ShrineVisH = 150f;

        /// <summary>Was vor einem Haus sichtbar bleiben muss: Tür, Schild darüber, Beschriftung davor.</summary>
        private static Rect2 DoorFace(Vector2 door) => new(door.X - 48f, door.Y - 130f, 96f, 168f);

        private bool TryHouse(Vector2 center, Vector2 foot, float doorX, float visH, float gap, bool keepLanes, out House h)
        {
            h = null;
            var rect = new Rect2(center - foot * 0.5f, foot);
            var door = new Vector2(center.X + doorX, rect.End.Y);
            float R = _site.Radius - WallMargin;

            // In der Mauer (auch der Platz vor der Tür)
            foreach (var c in new[] { rect.Position, new Vector2(rect.End.X, rect.Position.Y), new Vector2(rect.Position.X, rect.End.Y), rect.End, door + new Vector2(0, 70) })
                if (c.Length() > R) return false;
            // Platz frei
            if (DistRectPoint(rect, Vector2.Zero) < PlazaRadius + 10f) return false;
            // Wege frei (Haus und Türvorplatz)
            var doorZone = new Rect2(door.X - 30f, door.Y, 60f, 64f);
            if (keepLanes)
                foreach (var (a, b, half) in _lanes)
                    if (DistRectSegment(rect, a, b) < half + 8f) return false;
            // Abstand zu allem anderen
            var grown = rect.Grow(gap);
            foreach (var o in _blocked)
                if (grown.Intersects(o) || doorZone.Intersects(o)) return false;
            foreach (var hh in Houses)
                if (new Rect2(hh.Door.X - 30f, hh.Door.Y, 60f, 64f).Intersects(rect)) return false;   // fremder Türvorplatz
            // Sicht: ein Haus weiter vorne (südlich) darf Tür, Schild und Beschriftung eines Hauses
            // dahinter nicht verdecken – sein Bild ragt um visH nach oben.
            var visual = new Rect2(rect.Position.X - 26f, rect.End.Y - visH, foot.X + 52f, visH);
            var face = DoorFace(door);
            if (gap > 20f)   // im letzten Notfall-Durchgang (gap 20) zählt nur, dass überhaupt Platz ist
                foreach (var hh in Houses)
                {
                    if (rect.End.Y >= hh.Foot.End.Y) { if (visual.Intersects(DoorFace(hh.Door))) return false; }
                    else if (hh.Visual.Intersects(face)) return false;
                }
            h = new House { Foot = rect, Door = door, Visual = visual };
            return true;
        }

        // ─── Requisiten, Gärten ───────────────────────────────────────────

        private void Decorate()
        {
            var st = _site.Style;
            foreach (var h in new List<House>(Houses))
            {
                if (h.Kind == VillageBuilding.Kind.Schrein) continue;
                float dx = (h.Door.X - h.Foot.GetCenter().X) >= 0 ? -1f : 1f;   // auf der Seite ohne Tür
                Vector2 beside = new Vector2(h.Door.X + dx * 58f, h.Door.Y + 14f);
                switch (h.Kind)
                {
                    case VillageBuilding.Kind.Schmied:
                        TryProp("Anvil1", beside, 16f);
                        TryProp("Woodpile1", new Vector2(h.Foot.Position.X - 34f, h.Foot.GetCenter().Y), 26f);
                        break;
                    case VillageBuilding.Kind.Materialhaendler:
                        TryProp("Crates1", beside, 24f);
                        TryProp($"Stall_{st}", new Vector2(h.Door.X - dx * 130f, h.Door.Y + 62f), 0f, stall: true);
                        break;
                    case VillageBuilding.Kind.Wirt:
                        TryProp(_rng.Randf() < 0.5f ? "Barrel1" : "Barrel2", beside, 12f);
                        TryProp("Barrel1", beside + new Vector2(dx * 26f, 6f), 12f);
                        break;
                    case null:
                        if (_rng.Randf() < 0.5f) TryProp(_rng.Randf() < 0.5f ? "Barrel2" : "Crates1", beside, 18f);
                        if (st is VillageStyle.Holz or VillageStyle.Frost && _rng.Randf() < 0.6f)
                            TryProp("Woodpile1", new Vector2(h.Foot.End.X + 34f, h.Foot.GetCenter().Y + 10f), 26f);
                        // Garten neben dem Wohnhaus
                        if (st != VillageStyle.Frost && _rng.Randf() < 0.7f)
                        {
                            float side = _rng.Randf() < 0.5f ? -1f : 1f;
                            var g = new Rect2(side < 0 ? h.Foot.Position.X - 120f : h.Foot.End.X + 24f, h.Foot.Position.Y + 6f, 96f, 70f);
                            if (FreeArea(g)) { Gardens.Add(g); _blocked.Add(g); }
                        }
                        break;
                }
            }

            // Heuhaufen und Laternen
            if (st is VillageStyle.Holz or VillageStyle.Fachwerk or VillageStyle.Schilf)
                for (int i = 0, n = _rng.RandiRange(1, 3); i < n; i++)
                    for (int t = 0; t < 40; t++)
                        if (TryProp("Hay1", RandomInDisk(_site.Radius - WallMargin - 40f), 30f)) break;
            foreach (var (a, b, half) in _lanes)
            {
                if (b != Vector2.Zero) continue;   // nur Torwege
                Vector2 dir = (b - a).Normalized(), side = new Vector2(-dir.Y, dir.X);
                Vector2 p = a + dir * 130f + side * (half + 16f);
                if (p.Length() < _site.Radius - 40f) TryProp("Lantern1", p, 6f);
            }
        }

        private bool TryProp(string def, Vector2 pos, float radius, bool stall = false)
        {
            if (VillageArt.Get(def) == null) return false;
            var size = stall ? new Vector2(120f, 34f) : new Vector2(radius * 2f + 8f, radius * 1.6f + 8f);
            var rect = new Rect2(pos - new Vector2(size.X * 0.5f, size.Y), size);
            if (!FreeArea(rect.Grow(6f))) return false;
            if (pos.Length() > _site.Radius - WallMargin + 10f) return false;
            AddProp(def, pos, stall ? 0f : radius, rect, stall);
            return true;
        }

        private void AddProp(string def, Vector2 pos, float radius, Rect2? rect = null, bool stall = false)
        {
            Props.Add(new Prop { Def = def, Pos = pos, Radius = radius });
            _blocked.Add(rect ?? new Rect2(pos - new Vector2(radius + 10f, radius + 30f), new Vector2(radius * 2f + 20f, radius + 40f)));
            if (stall) Props[^1].Radius = -1f;   // Marktstand: Rechteck statt Kreis (VillageArt)
        }

        private bool FreeArea(Rect2 r)
        {
            foreach (var c in new[] { r.Position, r.End, new Vector2(r.Position.X, r.End.Y), new Vector2(r.End.X, r.Position.Y) })
                if (c.Length() > _site.Radius - WallMargin + 20f) return false;
            if (DistRectPoint(r, Vector2.Zero) < PlazaRadius) return false;
            foreach (var (a, b, half) in _lanes) if (DistRectSegment(r, a, b) < half) return false;
            foreach (var o in _blocked) if (r.Intersects(o)) return false;
            foreach (var h in Houses) if (new Rect2(h.Door.X - 30f, h.Door.Y, 60f, 64f).Intersects(r)) return false;
            return true;
        }

        /// <summary>Trampelpfad von jeder Tür zum nächsten Weg oder zum Platz.</summary>
        private void DoorPaths()
        {
            foreach (var h in Houses)
            {
                Vector2 from = h.Door + new Vector2(0f, 12f);
                Vector2 best = from.Normalized() * Mathf.Min(from.Length(), PlazaRadius * 0.8f);
                if (from.Length() < 1f) best = Vector2.Zero;
                float bestD = from.DistanceTo(best);
                foreach (var (a, b, _) in _lanes)
                {
                    Vector2 q = Geometry2D.GetClosestPointToSegment(from, a, b);
                    float d = from.DistanceTo(q);
                    if (d < bestD) { bestD = d; best = q; }
                }
                Vector2 mid = new Vector2(from.X, from.Y + Mathf.Min(40f, Mathf.Max(0f, best.Y - from.Y)));
                Paths.Add(new Vector4(from.X, from.Y - 10f, mid.X, mid.Y)); PathWidths.Add(46f);
                Paths.Add(new Vector4(mid.X, mid.Y, best.X, best.Y)); PathWidths.Add(46f);
            }
        }

        // ─── Hilfen ───────────────────────────────────────────────────────

        private void Lane(Vector2 a, Vector2 b, float keepHalf, float drawWidth)
        {
            _lanes.Add((a, b, keepHalf));
            Paths.Add(new Vector4(a.X, a.Y, b.X, b.Y));
            PathWidths.Add(drawWidth);
        }

        private bool GateNear(float angle)
        {
            foreach (float g in Gates) if (Mathf.Abs(Mathf.AngleDifference(g, angle)) < 0.5f) return true;
            return false;
        }

        private Vector2 RandomInDisk(float r) => Vector2.FromAngle(_rng.Randf() * Mathf.Tau) * r * Mathf.Sqrt(_rng.Randf());

        private void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--) { int j = _rng.RandiRange(0, i); (list[i], list[j]) = (list[j], list[i]); }
        }

        private static float DistRectPoint(Rect2 r, Vector2 p)
        {
            float dx = Mathf.Max(Mathf.Max(r.Position.X - p.X, 0f), p.X - r.End.X);
            float dy = Mathf.Max(Mathf.Max(r.Position.Y - p.Y, 0f), p.Y - r.End.Y);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        private static float DistRectSegment(Rect2 r, Vector2 a, Vector2 b)
        {
            if (r.HasPoint(a) || r.HasPoint(b)) return 0f;
            var c = new[] { r.Position, new Vector2(r.End.X, r.Position.Y), r.End, new Vector2(r.Position.X, r.End.Y) };
            float best = float.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                if (Geometry2D.SegmentIntersectsSegment(a, b, c[i], c[(i + 1) % 4]).VariantType != Variant.Type.Nil) return 0f;
                best = Mathf.Min(best, c[i].DistanceTo(Geometry2D.GetClosestPointToSegment(c[i], a, b)));
                best = Mathf.Min(best, DistRectPoint(r, i < 2 ? a : b));
            }
            return best;
        }
    }
}
