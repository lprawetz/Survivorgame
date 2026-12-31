using Godot;
using System.Collections.Generic;
using SurvivorGame.Characters;
using SurvivorGame.Core;

namespace SurvivorGame.Tombs
{
    /// <summary>
    /// Feste Grabplätze der Helden – mehrere pro Runde, von Beginn an.
    ///
    ///   • Die Welt ist in Zellen (CellTiles × CellTiles) geteilt. Jede Zelle hat höchstens einen
    ///     festen Grabplatz: ein natürliches Grab der Helden, das in ihr liegt
    ///     (MapGenerator.IsNaturalHeroTomb), sonst mit <see cref="ForcedChance"/> eine Grabinsel mitten
    ///     in einem See. Gräber liegen immer in offenem Wasser; jede Grabstelle bekommt eine Insel in
    ///     Friedhofsgröße (MapGenerator.AddForcedTomb). Lage = f(Weltseed, Zelle) – in jeder Runde derselbe Ort.
    ///   • Zu jedem Grab gehört ein Fährdorf am Seeufer mit einer Fähre zur Insel (<see cref="FerryRoute"/>).
    ///     Lässt sich keins anlegen, gibt es dort kein Grab. Ab Generation 4 ist es ein gewöhnliches Seedorf
    ///     derselben Zelle, und die Insel liegt vor dessen Steg (<see cref="ComputeAtVillage"/>).
    ///   • Was im Grab liegt, wird pro Runde vergeben, sobald der Platz zum ersten Mal in Reichweite
    ///     kommt: ein gefangener Held (jeder höchstens in einem Grab), manchmal ein Griff-Bruchstück,
    ///     sonst eine Gabe (Gold + Erfahrung).
    ///   • Die TombSite (Eingang, Prüfung, Sarkophag) entsteht, wenn eine Gruppe in LoadRange kommt,
    ///     und bleibt danach bis Rundenende stehen.
    ///
    /// Es gibt keinen Richtungspfeil: Das HUD lässt nur ab und zu ein Leuchten am Bildschirmrand
    /// aufblitzen (TombGlowHint, nächstes Grab mit totem Helden), die Minikarte zeigt ein Grab erst,
    /// wenn es aufgedeckt ist.
    /// </summary>
    public partial class TombManager : Node
    {
        [Export] public int   CellTiles      { get; set; } = 220;
        [Export] public float ForcedChance   { get; set; } = 0.8f;   // viele Zellen haben keinen passenden See
        [Export] public int   StartClearTiles { get; set; } = 60;   // kein Grab direkt am Start
        [Export] public float LoadRange      { get; set; } = 6500f; // px – ab hier steht die TombSite
        [Export] public int   ScanCells      { get; set; } = 2;     // Zellen rund um die Spieler, die vorab berechnet werden
        /// <summary>Reichweite des Randleuchtens in Kacheln (so weit wie früher ein Grab höchstens entfernt erschien).</summary>
        [Export] public int   ForcedMaxTiles { get; set; } = 170;
        [Export] public float DiscoverRange  { get; set; } = 750f;  // px – ab hier gilt ein Grab als gefunden

        [Signal] public delegate void AnnouncementEventHandler(string text, float seconds);

        /// <summary>Ein fester Grabplatz und sein Inhalt in dieser Runde.</summary>
        public sealed class Place
        {
            public Vector2I Cell;
            public Vector2I Tile;
            public Vector2  Position;
            public bool     Forced;
            public string   Character;   // gefangener Held (null = keiner)
            public string   Fragment;    // Griff-Bruchstück (null = keins)
            public bool     Opened;
            public bool     Discovered;
            public TombSite Site;
            public FerryRoute Route;     // Fährdorf, Stege und Überfahrt
            public Ferry    Boat;

            public bool HasHero => Character != null && !Opened;
            public bool Calling => !Opened && (Site == null || !GodotObject.IsInstanceValid(Site) || !Site.IsFinished);
        }

        private readonly Dictionary<Vector2I, Place> _places = new(); // null = Zelle ohne Grab
        private readonly Dictionary<Vector2I, Godot.Collections.Dictionary> _restored = new();
        private readonly RandomNumberGenerator _rng = new();
        private float _scanTimer;
        private int   _seed;

        public IEnumerable<Place> Places { get { foreach (var p in _places.Values) if (p != null) yield return p; } }

        public override void _Ready()
        {
            AddToGroup("tomb_manager");
            _rng.Randomize();
            _seed = GetNodeOrNull<SaveSystem>("/root/SaveSystem")?.WorldSeed ?? 1;
        }

        public override void _Process(double delta)
        {
            _scanTimer -= (float)delta;
            if (_scanTimer > 0f) return;
            _scanTimer = 0.5f;
            var map = GameWorld.Instance?.Map;
            if (map == null) return;

            // Eine neue Zelle kostet mit Fährsuche bis zu ~60 ms: Sie wird in Schritten über mehrere Bilder
            // berechnet (höchstens StepBudgetMs je Bild), eine nach der anderen; bis dahin gilt sie als offen.
            bool busy = false;
            if (_job != null) { busy = true; _scanTimer = 0f; Advance(map, _jobCell); }

            foreach (Node node in GetTree().GetNodesInGroup("player"))
            {
                if (node is not Player p || p.IsDead) continue;
                Vector2I tile = map.WorldToTile(p.GlobalPosition);
                Vector2I cell = new(Mathf.FloorToInt((float)tile.X / CellTiles), Mathf.FloorToInt((float)tile.Y / CellTiles));
                for (int dy = -ScanCells; dy <= ScanCells; dy++)
                    for (int dx = -ScanCells; dx <= ScanCells; dx++)
                    {
                        var c = cell + new Vector2I(dx, dy);
                        if (!_places.ContainsKey(c))
                        {
                            _scanTimer = 0f;   // gleich weiter
                            if (busy) continue;
                            busy = true;
                            if (!Advance(map, c)) continue;
                        }
                        var place = GetPlace(map, c);
                        if (place == null || place.Opened) continue;
                        float dist = p.GlobalPosition.DistanceTo(place.Position);
                        if (place.Site == null && dist <= LoadRange) CreateSite(place);
                        if (!place.Discovered && dist <= DiscoverRange)
                        {
                            place.Discovered = true;
                            EmitSignal(SignalName.Announcement, "Ein Grab der Helden!", 3f);
                        }
                    }
            }
        }

        // ─── Plätze ───────────────────────────────────────────────────────

        private int CellHash(Vector2I cell) =>
            (int)((uint)(cell.X * 83492791) ^ (uint)(cell.Y * 19349663) ^ (uint)(_seed * 73856093) ^ 0x5bd1e995u);

        /// <summary>Halbmesser einer Grabinsel in px.</summary>
        public const float IslandPx = MapGenerator.ForcedTombIsland * 64f;

        private const double StepBudgetMs = 4.0;
        private IEnumerator<bool> _job;              // Zelle, die gerade schrittweise berechnet wird
        private Vector2I _jobCell;
        private readonly Place[] _jobResult = new Place[1];
        private bool _advancing;

        /// <summary>Grabplatz einer Zelle (deterministisch, gecacht; null = keiner). Wird sofort gebraucht: rechnet zu Ende.</summary>
        private Place GetPlace(MapGenerator map, Vector2I cell)
        {
            if (_places.TryGetValue(cell, out var cached)) return cached;
            if (_advancing && _jobCell == cell) return null;   // Rückfrage aus der laufenden Berechnung selbst
            IEnumerator<bool> job;
            Place[] result;
            if (_job != null && _jobCell == cell) { job = _job; result = _jobResult; _job = null; }
            else { result = new Place[1]; job = ComputeSteps(map, cell, result).GetEnumerator(); }
            while (job.MoveNext()) { }
            return Finish(map, cell, result[0]);
        }

        /// <summary>Rechnet an einer Zelle weiter, höchstens StepBudgetMs lang. true = fertig (Platz steht fest).</summary>
        private bool Advance(MapGenerator map, Vector2I cell)
        {
            if (_places.ContainsKey(cell)) return true;
            if (_job == null || _jobCell != cell)
            {
                _jobCell = cell; _jobResult[0] = null;
                _job = ComputeSteps(map, cell, _jobResult).GetEnumerator();
            }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            bool done = false;
            _advancing = true;
            try { while (!done && sw.Elapsed.TotalMilliseconds < StepBudgetMs) done = !_job.MoveNext(); }
            finally { _advancing = false; }
            if (!done) return false;
            _job = null;
            Finish(map, cell, _jobResult[0]);
            return true;
        }

        private Place Finish(MapGenerator map, Vector2I cell, Place place)
        {
            _places[cell] = place;
            if (place == null) return null;
            // Jede Grabstelle bekommt eine Insel in Friedhofsgröße, auch natürliche (deren Fläche kann kleiner sein)
            map.AddForcedTomb(place.Tile);
            GameWorld.Instance?.Fog?.RefreshArea(place.Tile, MapGenerator.ForcedTombIsland + 3);
            if (map.Basins != null) place.Route.Village.Ferry = true;   // steht schon im Raster der Dörfer
            else Villages.VillageManager.Instance?.RegisterFerryVillage(place.Route.Village);
            AssignContents(place);
            return place;
        }

        /// <summary>Sucht den Grabplatz einer Zelle in Schritten (yield nach jedem teuren Teil); Ergebnis in result[0].</summary>
        private IEnumerable<bool> ComputeSteps(MapGenerator map, Vector2I cell, Place[] result)
        {
            result[0] = null;
            if (map.Basins != null)
            {
                foreach (var step in ComputeAtVillage(map, cell, result)) yield return step;
                yield break;
            }
            int ox = cell.X * CellTiles, oy = cell.Y * CellTiles;
            var center = new Vector2I(ox + CellTiles / 2, oy + CellTiles / 2);

            // 1. Natürliches Grab in der Zelle (das der Zellmitte nächste; nur, wenn seine Mitte in der Zelle liegt)
            Vector2I? best = null; int bestD = int.MaxValue;
            for (int y = oy; y < oy + CellTiles; y += 4)
                for (int x = ox; x < ox + CellTiles; x += 4)
                {
                    if (!map.IsNaturalHeroTomb(x, y)) continue;
                    int d = (x - center.X) * (x - center.X) + (y - center.Y) * (y - center.Y);
                    if (d < bestD) { bestD = d; best = new Vector2I(x, y); }
                }
            yield return true;
            var route = new FerryRoute[1];
            if (best is Vector2I hit && Refine(map, hit, out var tile) && InCell(tile, ox, oy) && FarFromStart(tile))
            {
                var natural = NewPlace(map, cell, tile, forced: false);
                foreach (var step in FerryRoute.PlanSteps(map, natural.Position, cell, route)) yield return step;
                if ((natural.Route = route[0]) != null) { result[0] = natural; yield break; }
            }

            // 2. Sonst manchmal eine Grabinsel mitten in einem See
            var rng = new RandomNumberGenerator { Seed = (ulong)(uint)CellHash(cell) };
            if (rng.Randf() >= ForcedChance) yield break;
            int margin = MapGenerator.ForcedTombIsland + 8;
            for (int tries = 0; tries < 24; tries++)
            {
                var t = new Vector2I(ox + rng.RandiRange(margin, CellTiles - margin), oy + rng.RandiRange(margin, CellTiles - margin));
                // Rundum mindestens ForcedTombIsland + 5 Kacheln offenes Wasser: Dort liegt nie ein Dorf, eine Schmiede,
                // ein Ort oder ein Hort (alle meiden Wasser) – das eigens zu prüfen, hieße deren Plätze teuer vorab zu berechnen.
                bool open = FarFromStart(t) && OpenWater(map, t);
                yield return true;
                if (!open) continue;
                Vector2 pos = map.TileToWorld(t);
                var place = NewPlace(map, cell, t, forced: true);
                foreach (var step in FerryRoute.PlanSteps(map, pos, cell, route)) yield return step;
                if ((place.Route = route[0]) != null) { result[0] = place; yield break; }
            }
        }

        /// <summary>
        /// Ab Generation 4: eine Grabinsel vor dem Steg eines Seedorfs, das in dieser Zelle liegt; die kürzeste Überfahrt
        /// gewinnt. Dorf, Fahrrinne und Insel liegen ganz in der Zelle, darum stören sich die Gräber benachbarter Zellen nie.
        /// </summary>
        private IEnumerable<bool> ComputeAtVillage(MapGenerator map, Vector2I cell, Place[] result)
        {
            var vm = Villages.VillageManager.Instance;
            var rng = new RandomNumberGenerator { Seed = (ulong)(uint)CellHash(cell) };
            if (vm == null || rng.Randf() >= ForcedChance) yield break;
            int ox = cell.X * CellTiles, oy = cell.Y * CellTiles, margin = MapGenerator.ForcedTombIsland + 8;
            bool Fits(Vector2I t) => t.X >= ox + margin && t.Y >= oy + margin && t.X < ox + CellTiles - margin && t.Y < oy + CellTiles - margin
                                     && FarFromStart(t) && OpenWater(map, t);
            int Village(int tile) => Mathf.FloorToInt((float)tile / vm.CellTiles);
            for (int y = Village(oy); y <= Village(oy + CellTiles - 1); y++)
                for (int x = Village(ox); x <= Village(ox + CellTiles - 1); x++)
                {
                    var site = vm.SiteAt(new Vector2I(x, y));
                    yield return true;
                    if (site is not { IsLake: true } || !InCell(map.WorldToTile(site.Position), ox, oy)) continue;
                    var route = FerryRoute.PlanFrom(map, site, Fits, out var tile);
                    if (route != null && (result[0] == null || route.Crossing < result[0].Route.Crossing))
                    {
                        result[0] = NewPlace(map, cell, tile, forced: true);
                        result[0].Route = route;
                    }
                    yield return true;
                }
        }

        /// <summary>Grabplatz der Zelle, in der diese Stelle liegt, sofort festlegen (null = keiner).</summary>
        public Place Settle(Vector2 pos)
        {
            var map = GameWorld.Instance?.Map;
            if (map == null) return null;
            Vector2I t = map.WorldToTile(pos);
            return GetPlace(map, new Vector2I(Mathf.FloorToInt((float)t.X / CellTiles), Mathf.FloorToInt((float)t.Y / CellTiles)));
        }

        /// <summary>Rund um dieses Tile offenes Wasser, mit Platz für die ganze Insel und etwas See drumherum?</summary>
        private static bool OpenWater(MapGenerator map, Vector2I t)
        {
            // Erst die billige Höhenprüfung an allen Punkten, dann erst die teure Biomabfrage
            var points = new List<Vector2I> { t };
            // Außen zuerst: Dort scheitert es meist
            foreach (int r in new[] { MapGenerator.ForcedTombIsland + 5, MapGenerator.ForcedTombIsland, 9 })
                for (int i = 0; i < 10; i++)
                {
                    Vector2 d = Vector2.FromAngle(Mathf.Tau * i / 10f) * r;
                    points.Add(t + new Vector2I(Mathf.RoundToInt(d.X), Mathf.RoundToInt(d.Y)));
                }
            foreach (var p in points) if (!map.MaybeWater(p.X, p.Y)) return false;
            foreach (var p in points) if (!WaterMap.IsOpenWater(map.GetBiomeAtTile(p))) return false;
            return true;
        }

        private Place NewPlace(MapGenerator map, Vector2I cell, Vector2I tile, bool forced) =>
            new() { Cell = cell, Tile = tile, Position = map.TileToWorld(tile), Forced = forced };

        private bool InCell(Vector2I t, int ox, int oy) => t.X >= ox && t.Y >= oy && t.X < ox + CellTiles && t.Y < oy + CellTiles;
        private bool FarFromStart(Vector2I t) => t.X * t.X + t.Y * t.Y >= StartClearTiles * StartClearTiles;

        /// <summary>In der Umgebung eines Grab-Tiles das mit den meisten Grab-Nachbarn (Mitte der Fläche).</summary>
        private static bool Refine(MapGenerator map, Vector2I at, out Vector2I result)
        {
            result = at;
            if (!map.IsNaturalHeroTomb(at.X, at.Y)) return false;
            int best = -1;
            for (int dy = -3; dy <= 3; dy++)
                for (int dx = -3; dx <= 3; dx++)
                {
                    if (!map.IsNaturalHeroTomb(at.X + dx, at.Y + dy)) continue;
                    int score = 0;
                    for (int ny = -2; ny <= 2; ny++)
                        for (int nx = -2; nx <= 2; nx++)
                            if (map.IsNaturalHeroTomb(at.X + dx + nx, at.Y + dy + ny)) score++;
                    if (score > best) { best = score; result = new Vector2I(at.X + dx, at.Y + dy); }
                }
            return true;
        }

        /// <summary>Liegt an dieser Stelle (± margin) ein Grabplatz? Für Weltgrafik und Händler – berechnet bei Bedarf.</summary>
        public bool IsTombSite(Vector2 pos, float margin)
        {
            var map = GameWorld.Instance?.Map;
            if (map == null) return false;
            Vector2I tile = map.WorldToTile(pos);
            Vector2I cell = new(Mathf.FloorToInt((float)tile.X / CellTiles), Mathf.FloorToInt((float)tile.Y / CellTiles));
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (GetPlace(map, cell + new Vector2I(dx, dy)) is { } p && p.Position.DistanceTo(pos) < margin) return true;
            return false;
        }

        /// <summary>Nächstes Grab mit gefangenem Held, das noch ruft (für das Randleuchten).</summary>
        public Place NearestHeroTomb(Vector2 from)
        {
            Place best = null; float bd = float.MaxValue;
            foreach (var p in Places)
            {
                if (!p.HasHero || !p.Calling) continue;
                float d = p.Position.DistanceSquaredTo(from);
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }

        // ─── Inhalt (pro Runde) ───────────────────────────────────────────

        private void AssignContents(Place place)
        {
            if (_restored.Remove(place.Cell, out var d))
            {
                place.Opened     = SessionSave.Bool(d, "opened");
                place.Discovered = SessionSave.Bool(d, "discovered");
                string id = SessionSave.Str(d, "character");
                var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
                // Inzwischen anderweitig befreit? Dann enthält das Grab eine Gabe.
                place.Character = id == "" || (save != null && save.IsCharacterUnlocked(id)) ? null : id;
                string frag = SessionSave.Str(d, "fragment");
                place.Fragment = frag == "" || place.Character != null ? null : frag;
                return;
            }
            string hero = PickCharacter();
            string fragment = PickFragment(hero != null);
            place.Character = fragment != null ? null : hero;
            place.Fragment  = fragment;
        }

        private void CreateSite(Place place)
        {
            var site = new TombSite
            {
                CharacterId    = place.Character,
                FragmentId     = place.Fragment,
                GlobalPosition = place.Position,
                Name           = $"TombSite_{place.Cell.X}_{place.Cell.Y}",
            };
            site.Announcement += (text, seconds) => EmitSignal(SignalName.Announcement, text, seconds);
            site.TreeExiting  += () => { if (site.IsFinished) place.Opened = true; };
            place.Site = site;
            GameWorld.AddToWorld(this, site);

            // Fähre zur Insel (bleibt wie das Grab bis Rundenende)
            if (place.Route != null && (place.Boat == null || !IsInstanceValid(place.Boat)))
            {
                place.Boat = new Ferry { Route = place.Route, Name = $"Ferry_{place.Cell.X}_{place.Cell.Y}" };
                GameWorld.AddToWorld(this, place.Boat);
            }
        }

        public override void _ExitTree()
        {
            foreach (var p in Places)
                if (p.Site != null && IsInstanceValid(p.Site) && p.Site.IsFinished) p.Opened = true;
        }

        // ─── Spielstand ───────────────────────────────────────────────────

        public Godot.Collections.Dictionary CaptureState()
        {
            var list = new Godot.Collections.Array();
            foreach (var p in Places)
            {
                bool opened = p.Opened || (p.Site != null && IsInstanceValid(p.Site) && p.Site.IsFinished);
                list.Add(new Godot.Collections.Dictionary
                {
                    ["cx"] = p.Cell.X, ["cy"] = p.Cell.Y,
                    ["character"] = p.Character ?? "", ["fragment"] = p.Fragment ?? "",
                    ["opened"] = opened, ["discovered"] = p.Discovered,
                });
            }
            // Noch nicht wieder berechnete Plätze aus einem geladenen Stand nicht verlieren
            foreach (var d in _restored.Values) list.Add(d);
            return new Godot.Collections.Dictionary { ["places"] = list };
        }

        /// <summary>
        /// Inhalte der Plätze dieser Runde wiederherstellen (die Lage ergibt sich aus dem Seed).
        /// Eine begonnene Prüfung startet von vorn; ein geöffnetes Grab bleibt offen.
        /// Ältere Spielstände (ein einzelnes erwachtes Grab) werden ignoriert.
        /// </summary>
        public void RestoreState(Godot.Collections.Dictionary d)
        {
            _restored.Clear();
            foreach (var v in SessionSave.Arr(d, "places"))
            {
                var e = v.AsGodotDictionary();
                _restored[new Vector2I(SessionSave.Int(e, "cx"), SessionSave.Int(e, "cy"))] = e;
            }
        }

        // ─── Welcher Held liegt im Grab? ──────────────────────────────────

        private HashSet<string> Assigned(bool fragments)
        {
            var set = new HashSet<string>();
            foreach (var p in Places)
            {
                string v = fragments ? p.Fragment : p.Character;
                if (v != null && !p.Opened) set.Add(v);
            }
            foreach (var d in _restored.Values)
            {
                string v = SessionSave.Str(d, fragments ? "fragment" : "character");
                if (v != "") set.Add(v);
            }
            return set;
        }

        /// <summary>
        /// Manchmal ruft statt eines gefangenen Helden das Grab eines bereits befreiten: Es enthält das
        /// Griff-Bruchstück seiner Waffe (nur, wenn es noch fehlt). Seltener, solange noch Helden gefangen sind.
        /// </summary>
        private string PickFragment(bool heroesLocked)
        {
            var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            var lm   = Legendary.LegendaryManager.Instance;
            if (save == null || lm == null) return null;
            if (_rng.Randf() >= (heroesLocked ? FragmentTombChance : FragmentTombChanceAllFree)) return null;
            var taken = Assigned(fragments: true);
            var pool = new List<string>();
            foreach (var id in CharacterDatabase.All.Keys)
                if (save.IsCharacterUnlocked(id) && Legendary.LegendaryCatalog.TombFragment(id) is { } f && !lm.IsKnown(f.Id) && !taken.Contains(f.Id))
                    pool.Add(f.Id);
            return pool.Count == 0 ? null : pool[_rng.RandiRange(0, pool.Count - 1)];
        }

        public const float FragmentTombChance        = 0.2f;
        public const float FragmentTombChanceAllFree = 0.4f;

        /// <summary>Gefangener Held, der noch in keinem anderen Grab dieser Runde liegt (Zurückgekehrte zuerst).</summary>
        private string PickCharacter()
        {
            var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            var taken = Assigned(fragments: false);
            var returned = new List<string>();
            var locked   = new List<string>();

            foreach (var id in CharacterDatabase.All.Keys)
            {
                if (save == null || save.IsCharacterUnlocked(id) || taken.Contains(id)) continue;
                if (save.WasReturnedToTomb(id)) returned.Add(id);
                else locked.Add(id);
            }

            var pool = returned.Count > 0 ? returned : locked;
            return pool.Count == 0 ? null : pool[_rng.RandiRange(0, pool.Count - 1)];
        }
    }
}
