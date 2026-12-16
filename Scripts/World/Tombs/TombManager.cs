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
    ///     (MapGenerator.IsNaturalHeroTomb), sonst mit <see cref="ForcedChance"/> eine kleine Grabinsel
    ///     an einer festen Stelle (MapGenerator.AddForcedTomb). Lage = f(Weltseed, Zelle) – in jeder
    ///     Runde derselbe Ort.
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
        [Export] public float ForcedChance   { get; set; } = 0.5f;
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

            foreach (Node node in GetTree().GetNodesInGroup("player"))
            {
                if (node is not Player p || p.IsDead) continue;
                Vector2I tile = map.WorldToTile(p.GlobalPosition);
                Vector2I cell = new(Mathf.FloorToInt((float)tile.X / CellTiles), Mathf.FloorToInt((float)tile.Y / CellTiles));
                for (int dy = -ScanCells; dy <= ScanCells; dy++)
                    for (int dx = -ScanCells; dx <= ScanCells; dx++)
                    {
                        var place = GetPlace(map, cell + new Vector2I(dx, dy));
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

        /// <summary>Grabplatz einer Zelle (deterministisch, gecacht; null = keiner).</summary>
        private Place GetPlace(MapGenerator map, Vector2I cell)
        {
            if (_places.TryGetValue(cell, out var cached)) return cached;
            var place = ComputePlace(map, cell);
            _places[cell] = place;
            if (place == null) return null;
            if (place.Forced)
            {
                map.AddForcedTomb(place.Tile);
                GameWorld.Instance?.Fog?.RefreshArea(place.Tile, MapGenerator.ForcedTombLake + 3);
            }
            AssignContents(place);
            return place;
        }

        private Place ComputePlace(MapGenerator map, Vector2I cell)
        {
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
            if (best is Vector2I hit && Refine(map, hit, out var tile) && InCell(tile, ox, oy) && FarFromStart(tile))
                return NewPlace(map, cell, tile, forced: false);

            // 2. Sonst manchmal eine Grabinsel an fester Stelle
            var rng = new RandomNumberGenerator { Seed = (ulong)(uint)CellHash(cell) };
            if (rng.Randf() >= ForcedChance) return null;
            int margin = MapGenerator.ForcedTombLake + 20;
            for (int tries = 0; tries < 8; tries++)
            {
                var t = new Vector2I(ox + rng.RandiRange(margin, CellTiles - margin), oy + rng.RandiRange(margin, CellTiles - margin));
                if (!FarFromStart(t)) continue;
                Vector2 pos = map.TileToWorld(t);
                if (!PlaceFree(pos)) continue;
                return NewPlace(map, cell, t, forced: true);
            }
            return null;
        }

        private Place NewPlace(MapGenerator map, Vector2I cell, Vector2I tile, bool forced) =>
            new() { Cell = cell, Tile = tile, Position = map.TileToWorld(tile), Forced = forced };

        private bool InCell(Vector2I t, int ox, int oy) => t.X >= ox && t.Y >= oy && t.X < ox + CellTiles && t.Y < oy + CellTiles;
        private bool FarFromStart(Vector2I t) => t.X * t.X + t.Y * t.Y >= StartClearTiles * StartClearTiles;

        /// <summary>Grabinsel nicht auf Dörfer, Schmieden, Orte oder Horte legen.</summary>
        private static bool PlaceFree(Vector2 pos)
        {
            const float clear = 1500f;
            if (Villages.VillageManager.Instance?.IsVillageSite(pos, clear) == true) return false;
            if (GameWorld.Instance?.Forges?.IsForgeSite(pos, clear) == true) return false;
            if (Poi.PoiManager.Instance?.IsPoiSite(pos, clear) == true) return false;
            if (Legendary.LegendaryManager.Instance?.IsLairSite(pos, clear) == true) return false;
            return true;
        }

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
