using Godot;
using System.Collections.Generic;
using SurvivorGame.Characters;
using SurvivorGame.Core;

namespace SurvivorGame.Tombs
{
    /// <summary>
    /// Lässt im Laufe einer Runde ein Grab der Helden „erwachen".
    ///
    ///   1. Nach AwakenTime sucht der Manager das nächste natürliche Grab der Helden im
    ///      Abstand SearchMinTiles–SearchMaxTiles von der Gruppe (MapGenerator.IsNaturalHeroTomb).
    ///   2. Gibt es dort keins, wird eine kleine Grabinsel erzeugt (MapGenerator.AddForcedTomb).
    ///   3. An der Stelle entsteht eine TombSite (Eingang, Prüfung, Sarkophag).
    ///
    /// Im Grab liegt ein zufälliger, noch nicht befreiter Charakter. Charaktere, die schon einmal
    /// frei waren und ins Grab zurückgekehrt sind, werden bevorzugt. Sind alle frei, enthält das
    /// Grab stattdessen eine Gabe (Gold + Erfahrung).
    ///
    /// Es gibt keinen Richtungspfeil: Das HUD lässt nur ab und zu ein Leuchten am Bildschirmrand
    /// aufblitzen (TombGlowHint), und die Minikarte zeigt das Grab erst, wenn es aufgedeckt ist.
    /// </summary>
    public partial class TombManager : Node
    {
        [Export] public float AwakenTime     { get; set; } = 480f; // 8 Minuten
        [Export] public int   SearchMinTiles { get; set; } = 60;
        [Export] public int   SearchMaxTiles { get; set; } = 260;
        [Export] public int   SearchStep     { get; set; } = 2;
        [Export] public int   ForcedMinTiles { get; set; } = 110;
        [Export] public int   ForcedMaxTiles { get; set; } = 170;
        [Export] public float DiscoverRange  { get; set; } = 750f; // px – ab hier gilt das Grab als gefunden

        [Signal] public delegate void AnnouncementEventHandler(string text, float seconds);

        public TombSite Site       { get; private set; }
        public bool     Discovered { get; private set; }

        /// <summary>True solange das Grab noch etwas zu bieten hat (Hinweise sinnvoll).</summary>
        public bool IsCalling => Site != null && IsInstanceValid(Site) && !Site.IsFinished;

        private readonly RandomNumberGenerator _rng = new();
        private float _timer;
        private bool  _awakened;

        public override void _Ready()
        {
            AddToGroup("tomb_manager");
            _rng.Randomize();
            _timer = AwakenTime;
        }

        public override void _Process(double delta)
        {
            if (!_awakened)
            {
                _timer -= (float)delta;
                if (_timer <= 0f) Awaken();
                return;
            }

            if (!Discovered && IsCalling)
            {
                foreach (Node node in GetTree().GetNodesInGroup("player"))
                    if (node is Player p && !p.IsDead &&
                        p.GlobalPosition.DistanceTo(Site.GlobalPosition) <= DiscoverRange)
                    {
                        Discovered = true;
                        EmitSignal(SignalName.Announcement, "Ein Grab der Helden!", 3f);
                        break;
                    }
            }
        }

        // Testhilfe (nur in Debug-Builds, also beim Start aus dem Editor): F9 weckt das Grab sofort
        public override void _UnhandledInput(InputEvent e)
        {
            if (OS.IsDebugBuild() && !_awakened && e is InputEventKey k && k.Pressed && !k.Echo &&
                k.PhysicalKeycode == Key.F9)
            {
                Awaken();
                GetViewport().SetInputAsHandled();
            }
        }

        /// <summary>Lässt das Grab sofort erwachen (zum Testen oder für Ereignisse).</summary>
        public void Awaken()
        {
            if (_awakened) return;
            var world = GameWorld.Instance;
            if (world?.Map == null) return;

            Vector2 groupCenter = GroupCenter();
            if (groupCenter == Vector2.Inf) return; // keine Spieler – später erneut versuchen
            _awakened = true;

            var map  = world.Map;
            var from = map.WorldToTile(groupCenter);

            _forced = !TryFindNaturalTomb(map, from, out var tile);
            if (_forced)
            {
                tile = PickForcedTombTile(from);
                map.AddForcedTomb(tile);
                world.Fog?.RefreshArea(tile, MapGenerator.ForcedTombLake + 3);
            }

            _siteTile = tile;
            string hero = PickCharacter();
            string fragment = PickFragment(hero != null);
            CreateSite(map, tile, fragment != null ? null : hero, fragment);
            EmitSignal(SignalName.Announcement, "Ein Grab der Helden ruft…", 4f);
        }

        private Vector2I _siteTile;
        private bool     _forced;

        private void CreateSite(MapGenerator map, Vector2I tile, string characterId, string fragmentId = null)
        {
            Site = new TombSite
            {
                CharacterId    = characterId,
                FragmentId     = fragmentId,
                GlobalPosition = map.TileToWorld(tile),
                Name           = "TombSite",
            };
            Site.Announcement += (text, seconds) => EmitSignal(SignalName.Announcement, text, seconds);
            GameWorld.AddToWorld(this, Site);
        }

        // ─── Spielstand ───────────────────────────────────────────────────

        public Godot.Collections.Dictionary CaptureState()
        {
            bool hasSite = Site != null && IsInstanceValid(Site);
            return new Godot.Collections.Dictionary
            {
                ["timer"]      = _timer,
                ["awakened"]   = _awakened,
                ["discovered"] = Discovered,
                ["tileX"]      = _siteTile.X,
                ["tileY"]      = _siteTile.Y,
                ["forced"]     = _forced,
                ["character"]  = hasSite ? Site.CharacterId ?? "" : "",
                ["fragment"]   = hasSite ? Site.FragmentId ?? "" : "",
                ["finished"]   = !hasSite || Site.IsFinished,
            };
        }

        /// <summary>
        /// Erwachtes Grab an derselben Stelle mit demselben Helden wiederherstellen. Eine
        /// begonnene Prüfung startet von vorn; ein geöffnetes Grab erscheint nicht erneut.
        /// </summary>
        public void RestoreState(Godot.Collections.Dictionary d)
        {
            _timer     = Core.SessionSave.Float(d, "timer", AwakenTime);
            _awakened  = Core.SessionSave.Bool(d, "awakened");
            Discovered = Core.SessionSave.Bool(d, "discovered");
            if (!_awakened) return;

            var world = GameWorld.Instance;
            if (world?.Map == null) return;
            _siteTile = new Vector2I(Core.SessionSave.Int(d, "tileX"), Core.SessionSave.Int(d, "tileY"));
            _forced   = Core.SessionSave.Bool(d, "forced");
            if (_forced) AddForcedTombAt(world, _siteTile);

            if (Core.SessionSave.Bool(d, "finished", true)) return;
            string id = Core.SessionSave.Str(d, "character");
            // Inzwischen anderweitig befreit? Dann enthält das Grab eine Gabe.
            var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            if (id == "" || (save != null && save.IsCharacterUnlocked(id))) id = null;
            string frag = Core.SessionSave.Str(d, "fragment");
            if (frag == "" || id != null) frag = null;
            CreateSite(world.Map, _siteTile, id, frag);
        }

        private static void AddForcedTombAt(GameWorld world, Vector2I tile)
        {
            world.Map.AddForcedTomb(tile);
            world.Fog?.RefreshArea(tile, MapGenerator.ForcedTombLake + 3);
        }

        // ─── Suche ────────────────────────────────────────────────────────

        /// <summary>
        /// Sucht ringförmig (quadratische Ringe, nah → fern) nach einem natürlichen Grab-Tile und
        /// wählt in dessen Umgebung das Tile mit den meisten Grab-Nachbarn (Mitte der Fläche).
        /// </summary>
        private bool TryFindNaturalTomb(MapGenerator map, Vector2I from, out Vector2I result)
        {
            int step = Mathf.Max(1, SearchStep);
            for (int r = SearchMinTiles; r <= SearchMaxTiles; r += step)
            {
                for (int i = -r; i <= r; i += step)
                {
                    if (Check(map, from.X + i, from.Y - r, out result)) return true;
                    if (Check(map, from.X + i, from.Y + r, out result)) return true;
                    if (Check(map, from.X - r, from.Y + i, out result)) return true;
                    if (Check(map, from.X + r, from.Y + i, out result)) return true;
                }
            }
            result = default;
            return false;
        }

        private static bool Check(MapGenerator map, int x, int y, out Vector2I result)
        {
            result = default;
            if (!map.IsNaturalHeroTomb(x, y)) return false;

            int best = -1;
            for (int dy = -3; dy <= 3; dy++)
                for (int dx = -3; dx <= 3; dx++)
                {
                    if (!map.IsNaturalHeroTomb(x + dx, y + dy)) continue;
                    int score = 0;
                    for (int ny = -2; ny <= 2; ny++)
                        for (int nx = -2; nx <= 2; nx++)
                            if (map.IsNaturalHeroTomb(x + dx + nx, y + dy + ny)) score++;
                    if (score > best) { best = score; result = new Vector2I(x + dx, y + dy); }
                }
            return true;
        }

        private Vector2I PickForcedTombTile(Vector2I from)
        {
            float angle = _rng.RandfRange(0f, Mathf.Tau);
            float dist  = _rng.RandfRange(ForcedMinTiles, ForcedMaxTiles);
            return from + new Vector2I(Mathf.RoundToInt(Mathf.Cos(angle) * dist),
                                       Mathf.RoundToInt(Mathf.Sin(angle) * dist));
        }

        private Vector2 GroupCenter()
        {
            Vector2 sum = Vector2.Zero;
            int count = 0;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && !p.IsDead) { sum += p.GlobalPosition; count++; }
            return count == 0 ? Vector2.Inf : sum / count;
        }

        // ─── Welcher Held liegt im Grab? ──────────────────────────────────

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
            var pool = new List<string>();
            foreach (var id in CharacterDatabase.All.Keys)
                if (save.IsCharacterUnlocked(id) && Legendary.LegendaryCatalog.TombFragment(id) is { } f && !lm.IsKnown(f.Id))
                    pool.Add(f.Id);
            return pool.Count == 0 ? null : pool[_rng.RandiRange(0, pool.Count - 1)];
        }

        public const float FragmentTombChance        = 0.2f;
        public const float FragmentTombChanceAllFree = 0.4f;

        private string PickCharacter()
        {
            var save = GetNodeOrNull<SaveSystem>("/root/SaveSystem");
            var returned = new List<string>();
            var locked   = new List<string>();

            foreach (var id in CharacterDatabase.All.Keys)
            {
                if (save == null || save.IsCharacterUnlocked(id)) continue;
                if (save.WasReturnedToTomb(id)) returned.Add(id);
                else locked.Add(id);
            }

            var pool = returned.Count > 0 ? returned : locked;
            return pool.Count == 0 ? null : pool[_rng.RandiRange(0, pool.Count - 1)];
        }
    }
}
