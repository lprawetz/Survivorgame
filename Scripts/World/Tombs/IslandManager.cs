using Godot;
using System.Collections.Generic;
using SurvivorGame.Villages;

namespace SurvivorGame.Tombs
{
    /// <summary>
    /// Macht natürliche Inseln (auch Drachenfriedhöfe) erreichbar, seit offenes Wasser sperrt:
    ///
    ///   • Schmale Wasserstraße (bis <see cref="BridgeMaxGap"/>): ein langer Steg vom Ufer bis auf die Insel.
    ///   • Breiterer See: eine Fähre wie bei den Grabinseln, nur ohne Fährdorf – am Ufer liegt ein bloßer Steg.
    ///   • Insel in Eis (FrozenWater ist begehbar) oder mit einem Grab samt eigener Fähre: nichts zu tun.
    ///
    /// Inseln werden über eine billige Rauschabfrage gefunden (MapGenerator.IsNaturalIsland) und auf einem
    /// groben Raster (<see cref="Grid"/> Kacheln) ausgefüllt; Schlüssel einer Insel ist ihr erster Rasterpunkt.
    /// Gesucht wird in den vier Himmelsrichtungen (je drei Bahnen), gewählt der kürzeste Steg, sonst die
    /// kürzeste Überfahrt. Alles folgt aus der Karte – in jeder Runde dieselben Stege.
    /// Steg bzw. Fähre stehen, solange ein Spieler in der Nähe ist.
    /// </summary>
    public partial class IslandManager : Node
    {
        public static IslandManager Instance { get; private set; }

        public const int   CellTiles   = 120;
        public const int   Grid        = 3;        // Raster der Inselsuche (Kacheln)
        public const float BridgeMaxGap = 1100f;   // px Wasser – bis hierhin ein Steg statt einer Fähre
        private const int   ScanCells   = 2;
        private const int   MaxNodes    = 4000;     // größte ausgefüllte Insel (Rasterpunkte)
        private const float LoadRange   = 6000f, UnloadRange = 9000f;
        private const float LandIn      = 128f;     // so weit reichen Stege aufs Land (Ufer ist verschoben gezeichnet)

        /// <summary>Verbindung einer Insel zum Ufer.</summary>
        public sealed class Link
        {
            public Vector2I   Key;
            public Vector2    Center;
            public float      Radius;
            public FerryRoute Route;                 // Fähre (oder null)
            public bool       Bridge;                // langer Steg
            public Vector2    BridgeStart, BridgeDir;
            public int        BridgeSegments;
            public Rect2      BridgeRect;
            public bool       Other;                 // anders erreichbar (Eis, Grab mit eigener Fähre)
            public bool       TombCandidate;         // enthält ein natürliches Grab der Helden
            public bool       Planned;
            public Node       Node;

            public bool Reachable => Route != null || Bridge || Other;
        }

        private readonly Dictionary<Vector2I, List<Vector2I>> _cells = new();   // Zelle → Inselschlüssel
        private readonly Dictionary<Vector2I, Link> _links = new();
        private readonly Dictionary<Vector2I, Vector2I> _keyOf = new();         // Rasterpunkt → Inselschlüssel
        private float _scanTimer;

        public IEnumerable<Link> Links => _links.Values;

        public override void _EnterTree() => Instance = this;

        public override void _ExitTree()
        {
            if (Instance == this) Instance = null;
        }

        public override void _Process(double delta)
        {
            _scanTimer -= (float)delta;
            if (_scanTimer > 0f) return;
            _scanTimer = 0.5f;
            var map = GameWorld.Instance?.Map;
            if (map == null) return;

            var players = new List<Vector2>();
            foreach (Node n in GetTree().GetNodesInGroup("player"))
                if (n is Player p && !p.IsDead) players.Add(p.GlobalPosition);
            if (players.Count == 0) return;

            // Neue Zellen: höchstens eine je Durchlauf (die Wegsuche fragt viel unerforschtes Gelände ab)
            bool computed = false;
            foreach (var pos in players)
            {
                Vector2I tile = map.WorldToTile(pos);
                Vector2I cell = new(Mathf.FloorToInt((float)tile.X / CellTiles), Mathf.FloorToInt((float)tile.Y / CellTiles));
                for (int dy = -ScanCells; dy <= ScanCells && !computed; dy++)
                    for (int dx = -ScanCells; dx <= ScanCells; dx++)
                    {
                        var c = cell + new Vector2I(dx, dy);
                        if (_cells.ContainsKey(c)) continue;
                        ScanCell(map, c);
                        computed = true;
                        _scanTimer = 0.05f;   // gleich weiter
                        break;
                    }
            }

            // Stege und Fähren in der Nähe aufbauen, weit entfernte abbauen
            foreach (var link in _links.Values)
            {
                if (link.Route == null && !link.Bridge) continue;
                float nearest = float.MaxValue;
                foreach (var pos in players) nearest = Mathf.Min(nearest, pos.DistanceTo(link.Center) - link.Radius);
                bool alive = link.Node != null && IsInstanceValid(link.Node);
                if (!alive && nearest < LoadRange) Spawn(link);
                else if (alive && nearest > UnloadRange) { link.Node.QueueFree(); link.Node = null; }
            }
        }

        private void Spawn(Link link)
        {
            string name = $"Island_{link.Key.X}_{link.Key.Y}";
            if (link.Bridge)
                link.Node = new Boardwalk { Start = link.BridgeStart, Dir = link.BridgeDir, Segments = link.BridgeSegments, Rect = link.BridgeRect, Name = name };
            else
                link.Node = new Ferry { Route = link.Route, Name = name };
            GameWorld.AddToWorld(this, link.Node);
        }

        // ─── Inseln finden ────────────────────────────────────────────────

        private void ScanCell(MapGenerator map, Vector2I cell)
        {
            var keys = new List<Vector2I>();
            _cells[cell] = keys;
            int ox = cell.X * CellTiles, oy = cell.Y * CellTiles;
            for (int y = oy; y < oy + CellTiles; y += Grid * 2)
                for (int x = ox; x < ox + CellTiles; x += Grid * 2)
                {
                    var node = new Vector2I(Mathf.FloorToInt((float)x / Grid), Mathf.FloorToInt((float)y / Grid));
                    if (!IsIsland(map, node)) continue;
                    var key = KeyOf(map, node);
                    if (!keys.Contains(key)) keys.Add(key);
                    LinkOf(map, key);
                }
        }

        private static bool IsIsland(MapGenerator map, Vector2I node) => map.IsNaturalIsland(node.X * Grid, node.Y * Grid);

        /// <summary>Schlüssel der Insel, zu der dieser Rasterpunkt gehört (füllt die Insel beim ersten Mal aus).</summary>
        private Vector2I KeyOf(MapGenerator map, Vector2I start)
        {
            if (_keyOf.TryGetValue(start, out var known)) return known;
            var nodes = Fill(map, start);
            Vector2I key = nodes[0];
            foreach (var n in nodes) if (n.Y < key.Y || (n.Y == key.Y && n.X < key.X)) key = n;
            foreach (var n in nodes) _keyOf[n] = key;
            if (!_links.ContainsKey(key)) _links[key] = Describe(map, key, nodes);
            return key;
        }

        private static List<Vector2I> Fill(MapGenerator map, Vector2I start)
        {
            var seen = new HashSet<Vector2I> { start };
            var list = new List<Vector2I>();
            var queue = new Queue<Vector2I>();
            queue.Enqueue(start);
            while (queue.Count > 0 && list.Count < MaxNodes)
            {
                var c = queue.Dequeue();
                list.Add(c);
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        var n = c + new Vector2I(dx, dy);
                        if (seen.Add(n) && IsIsland(map, n)) queue.Enqueue(n);
                    }
            }
            return list;
        }

        private static Link Describe(MapGenerator map, Vector2I key, List<Vector2I> nodes)
        {
            Vector2 sum = Vector2.Zero;
            foreach (var n in nodes) sum += map.TileToWorld(n * Grid);
            Vector2 center = sum / nodes.Count;
            float radius = 0f;
            foreach (var n in nodes) radius = Mathf.Max(radius, map.TileToWorld(n * Grid).DistanceTo(center));
            radius += Grid * map.TileSizePx;
            return new Link { Key = key, Center = center, Radius = radius, TombCandidate = HasTomb(map, nodes) };
        }

        private static bool HasTomb(MapGenerator map, List<Vector2I> nodes)
        {
            foreach (var n in nodes) if (map.IsNaturalHeroTomb(n.X * Grid, n.Y * Grid)) return true;
            return false;
        }

        /// <summary>Verbindung einer Insel (beim ersten Mal geplant).</summary>
        private Link LinkOf(MapGenerator map, Vector2I key)
        {
            var link = _links[key];
            if (link.Planned) return link;
            link.Planned = true;
            // Ein natürliches Grab bringt seine eigene Fähre mit – sonst braucht die Insel eine Verbindung
            if (link.TombCandidate && GameWorld.Instance?.HeroTombs?.IsTombSite(link.Center, link.Radius + 1500f) == true) { link.Other = true; return link; }
            Plan(map, link);
            return link;
        }

        /// <summary>Liegt hier eine Insel, zu der weder Steg noch Fähre führt? (Für Orte und Horte.)</summary>
        public bool IsUnreachableIsland(Vector2 pos)
        {
            var map = GameWorld.Instance?.Map;
            if (map == null) return false;
            Vector2I tile = map.WorldToTile(pos);
            Vector2I c = new(Mathf.FloorToInt((float)tile.X / Grid), Mathf.FloorToInt((float)tile.Y / Grid));
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    var node = c + new Vector2I(dx, dy);
                    if (!IsIsland(map, node)) continue;
                    var link = _links[KeyOf(map, node)];
                    // Grabinseln nicht hier klären: Die Grabsuche fragt selbst nach Orten und Horten (Kreis)
                    if (link.TombCandidate && !link.Planned) return false;
                    return !LinkOf(map, link.Key).Reachable;
                }
            return false;
        }

        // ─── Weg zum Ufer ─────────────────────────────────────────────────

        private static bool IslandBiome(BiomeType b) => b is BiomeType.Island or BiomeType.DragonGraveyard or BiomeType.HeroTomb;

        private static void Plan(MapGenerator map, Link link)
        {
            float bestCost = float.MaxValue;
            bool frozen = false;
            for (int d = 0; d < 4; d++)
                foreach (float f in new[] { 0f, 0.35f, -0.35f })
                {
                    var r = TryLane(map, link, d, link.Radius * f, ref frozen, out float cost);
                    if (r != null && cost < bestCost) { bestCost = cost; r(); }
                }
            // Im Eis: zu Fuß erreichbar
            if (!link.Bridge && link.Route == null && frozen) link.Other = true;
        }

        /// <summary>Prüft eine Bahn; bei Erfolg eine Aktion, die die Verbindung einträgt, und ihre Kosten (kürzer ist besser, Stege vor Fähren).</summary>
        private static System.Action TryLane(MapGenerator map, Link link, int d, float lane, ref bool frozen, out float cost)
        {
            cost = 0f;
            // axis: vom Ufer zur Insel; gesucht wird von der Insel aus in Gegenrichtung
            Vector2 axis = VillageSite.Cardinal(d), side = new(-axis.Y, axis.X), line = link.Center + side * lane;
            float step = 32f;

            // 1. Inselrand: erst Insel, dann das erste offene Wasser
            bool seen = false; float edge = -1f;
            for (float t = 0f; t <= link.Radius + 512f; t += step)
            {
                var b = map.GetBiomeAt(line - axis * t);
                if (IslandBiome(b)) { seen = true; continue; }
                if (b == BiomeType.FrozenWater) { frozen = true; return null; }
                if (!WaterMap.IsOpenWater(b)) return null;
                if (!seen) continue;            // Bahn beginnt im Wasser (Bucht): weiter bis zur Insel
                edge = t; break;
            }
            if (edge < 0f) return null;

            // 2. Ufer: das erste Land dahinter, nur über offenes Wasser
            float shore = -1f;
            for (float t = edge + step; t <= edge + FerryRoute.MaxCrossing + 800f; t += step)
            {
                var b = map.GetBiomeAt(line - axis * t);
                if (WaterMap.IsOpenWater(b)) continue;
                if (b == BiomeType.FrozenWater) { frozen = true; return null; }
                if (IslandBiome(b)) return null;
                shore = t; break;
            }
            if (shore < 0f) return null;
            // Festes, flaches Land (keine Klippe, keine Landzunge)
            foreach (float t in new[] { shore, shore + 160f, shore + 320f })
            {
                var b = map.GetBiomeAt(line - axis * t);
                if (WaterMap.IsOpenWater(b) || b is BiomeType.FrozenWater or BiomeType.Mountains or BiomeType.IceMountain || IslandBiome(b)) return null;
            }
            Vector2 landing = line - axis * shore;
            if (landing.Length() < 600f) return null;
            if (VillageManager.Instance?.IsVillageSite(landing, 500f) == true) return null;
            if (GameWorld.Instance?.Forges?.IsForgeSite(landing, 500f) == true) return null;

            float gap = shore - edge;
            Vector2 islandStart = line - axis * (edge - LandIn);

            // Schmal: ein Steg ganz hinüber
            if (gap <= BridgeMaxGap)
            {
                float span = shore + LandIn - (edge - LandIn);
                int segs = Mathf.CeilToInt((span - 34f) / 64f) + 1;
                cost = gap;
                return () =>
                {
                    link.Route = null; link.Bridge = true;
                    link.BridgeStart = islandStart; link.BridgeDir = -axis; link.BridgeSegments = segs;
                    link.BridgeRect = VillageLayout.PierRect(islandStart, -axis, segs);
                };
            }

            // Breit: Fähre zwischen zwei kurzen Stegen
            const int segsF = 4;
            Vector2 islandEnd  = VillageLayout.PierEnd(islandStart, -axis, segsF);
            Vector2 islandDock = islandEnd - axis * (FerryRoute.HalfLen + 6f);
            Vector2 shoreStart = line - axis * (shore + LandIn);
            Vector2 shoreEnd   = VillageLayout.PierEnd(shoreStart, axis, segsF);
            Vector2 shoreDock  = shoreEnd + axis * (FerryRoute.HalfLen + 6f);
            float crossing = (islandDock - shoreDock).Dot(axis);
            if (crossing < 80f || crossing > FerryRoute.MaxCrossing) return null;
            if (!FerryRoute.RouteClear(map, link.Center, -1f, shoreDock - axis * FerryRoute.HalfLen, islandDock + axis * FerryRoute.HalfLen, side)) return null;
            cost = gap + 2000f;
            return () =>
            {
                link.Bridge = false;
                link.Route = new FerryRoute
                {
                    Village = null, Axis = axis,
                    ShorePierStart = shoreStart, ShoreSegments = segsF,
                    IslandPierStart = islandStart, IslandSegs = segsF,
                    VillagePier = VillageLayout.PierRect(shoreStart, axis, segsF),
                    IslandPier  = VillageLayout.PierRect(islandStart, -axis, segsF),
                    VillageDock = shoreDock, IslandDock = islandDock, Crossing = crossing,
                };
            };
        }
    }

    /// <summary>Langer Steg vom Ufer auf eine Insel (IslandManager): Bild und begehbare Fläche über dem Wasser.</summary>
    public partial class Boardwalk : Node2D
    {
        public Vector2 Start, Dir;
        public int     Segments;
        public Rect2   Rect;

        public override void _Ready()
        {
            ZIndex = -7; ZAsRelative = false;
            Ferry.BuildPier(this, Start, Dir, Segments);
            WaterMap.AddPassage(Rect);
        }

        public override void _ExitTree() => WaterMap.RemovePassage(Rect);
    }
}
