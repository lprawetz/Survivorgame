using Godot;
using System.Collections.Generic;
using SurvivorGame.Villages;

namespace SurvivorGame.Tombs
{
    /// <summary>
    /// Fährverbindung zu einer Insel: ein Steg am Seeufer (bei Grabinseln mit Fährdorf), ein Steg an der Insel
    /// und die gerade Wasserstrecke dazwischen. Deterministisch aus der Karte (TombManager, IslandManager).
    ///
    /// Grabinseln (<see cref="Plan"/>): Gesucht wird in den vier Himmelsrichtungen (und je zwei seitlich
    /// versetzten Bahnen): hinter der Insel das erste Ufer, dahinter ein Platz für ein Seedorf, dessen Steg
    /// genau auf die Insel zeigt. Beide Stege liegen auf derselben Bahn, die Fähre fährt geradeaus hin und
    /// her. Gewählt wird die kürzeste Überfahrt. Findet sich keine, gibt es an dieser Stelle kein Grab.
    /// Natürliche Inseln (ohne Dorf, nur mit Ufersteg) plant der IslandManager.
    /// </summary>
    public sealed class FerryRoute
    {
        /// <summary>Halbe Decklänge und -breite der Fähre (Tools/WorldArt/VillageGen.cs: FerryLen, FerryWid).</summary>
        public const float HalfLen = 150f, HalfWid = 58f;
        public const float MaxCrossing = 3000f;   // längste Überfahrt (px)
        public const int   IslandSegments = 6;

        public VillageSite Village;               // Fährdorf (null: nur ein Ufersteg, den die Fähre selbst zeichnet)
        public Vector2 ShorePierStart;            // ohne Fährdorf: Mitte des ersten Uferstegstücks (an Land)
        public int     ShoreSegments, IslandSegs = IslandSegments;
        /// <summary>Fahrtrichtung vom Dorf zur Insel (Himmelsrichtung).</summary>
        public Vector2 Axis;
        public Vector2 IslandPierStart;           // Mitte des ersten Stegstücks auf der Insel
        public Rect2   VillagePier, IslandPier;   // begehbare Flächen (Weltkoordinaten, Fußpunkte)
        public Vector2 VillageDock, IslandDock;   // Bootsmitte beim Anlegen
        public float   Crossing;                  // Fahrstrecke

        public bool Vertical => Mathf.Abs(Axis.Y) > 0.5f;

        public static FerryRoute Plan(MapGenerator map, Vector2 tomb, Vector2I tombCell)
        {
            var best = new FerryRoute[1];
            foreach (var _ in PlanSteps(map, tomb, tombCell, best)) { }
            return best[0];
        }

        /// <summary>
        /// Wie <see cref="Plan"/>, aber in Schritten (ein Dorfplatz je Schritt: jeder kann Dörfer in Nachbarzellen
        /// berechnen), damit sich die Suche über mehrere Bilder verteilen lässt. Ergebnis in best[0].
        /// </summary>
        public static IEnumerable<bool> PlanSteps(MapGenerator map, Vector2 tomb, Vector2I tombCell, FerryRoute[] best)
        {
            best[0] = null;
            var vm = VillageManager.Instance;
            if (vm == null || map == null) yield break;
            float island = MapGenerator.ForcedTombIsland * map.TileSizePx;
            var found = new FerryRoute[1];
            for (int d = 0; d < 4; d++)
                foreach (float lane in new[] { 0f, 320f, -320f })
                {
                    foreach (var step in TryLane(map, vm, tomb, tombCell, d, lane, island, found)) yield return step;
                    if (found[0] is { } r && (best[0] == null || r.Crossing < best[0].Crossing))
                        best[0] = r;
                    yield return true;
                }
        }

        /// <summary>
        /// Ab Generation 4 umgekehrt: Das Seedorf steht schon (VillageManager, mit Mindestabstand), gesucht wird die
        /// Grabinsel vor seinem Steg – die nächste Stelle, für die <paramref name="fits"/> gilt. null = kein Platz.
        /// </summary>
        public static FerryRoute PlanFrom(MapGenerator map, VillageSite site, System.Func<Vector2I, bool> fits, out Vector2I tile)
        {
            tile = default;
            if (!site.IsLake) return null;
            Vector2 axis = VillageSite.Cardinal(site.LakeDir), side = new(-axis.Y, axis.X);
            float island = MapGenerator.ForcedTombIsland * map.TileSizePx;
            Vector2 villageEnd  = site.Position + VillageLayout.PierEnd(axis * (site.Radius + 30f), axis, VillageLayout.PierSegmentsFor(site));
            Vector2 villageDock = villageEnd + axis * (HalfLen + 6f);
            for (float gap = 300f; gap <= MaxCrossing; gap += 192f)
                foreach (float shift in new[] { 0f, 400f, -400f, 800f, -800f })
                {
                    var t = map.WorldToTile(villageDock + axis * (gap + island + 360f) + side * shift);
                    if (!fits(t)) continue;
                    Vector2 tomb = map.TileToWorld(t);
                    float lane = (site.Position - tomb).Dot(side), edge = Mathf.Sqrt(island * island - lane * lane);
                    Vector2 islandStart = tomb + side * lane - axis * (edge - 150f);
                    Vector2 islandDock  = VillageLayout.PierEnd(islandStart, -axis, IslandSegments) - axis * (HalfLen + 6f);
                    float crossing = (islandDock - villageDock).Dot(axis);
                    if (crossing < 80f || crossing > MaxCrossing) continue;
                    if (!RouteClear(map, tomb, island, villageDock - axis * HalfLen, islandDock + axis * HalfLen, side)) continue;
                    var villagePier = VillageLayout.PierRectFor(site);
                    villagePier.Position += site.Position;
                    tile = t;
                    return new FerryRoute
                    {
                        Village = site, Axis = axis, IslandPierStart = islandStart,
                        VillagePier = villagePier, IslandPier = VillageLayout.PierRect(islandStart, -axis, IslandSegments),
                        VillageDock = villageDock, IslandDock = islandDock, Crossing = crossing,
                    };
                }
            return null;
        }

        /// <summary>Eine Bahn prüfen, in Schritten; Ergebnis in found[0] (null = keine Fähre auf dieser Bahn).</summary>
        private static IEnumerable<bool> TryLane(MapGenerator map, VillageManager vm, Vector2 tomb, Vector2I tombCell, int d, float lane, float island, FerryRoute[] found)
        {
            found[0] = null;
            Vector2 axis = VillageSite.Cardinal(d), side = new(-axis.Y, axis.X), line = tomb + side * lane;
            float edge = Mathf.Sqrt(island * island - lane * lane);   // Inselrand auf dieser Bahn

            // Ufer: erstes Land hinter der Insel, nur über offenes Wasser
            float shore = 0f;
            for (float t = island + 64f; t <= island + MaxCrossing; t += 64f)
            {
                var b = map.GetBiomeAt(line - axis * t);
                if (WaterMap.IsOpenWater(b)) continue;
                if (b is BiomeType.Island or BiomeType.HeroTomb or BiomeType.DragonGraveyard or BiomeType.FrozenWater) yield break;
                shore = t;
                break;
            }
            if (shore == 0f) yield break;

            // Inselsteg: beginnt auf der Insel und reicht drei Stücke übers Ufer hinaus, Richtung Dorf
            Vector2 islandStart = line - axis * (edge - 150f);
            Vector2 islandEnd   = VillageLayout.PierEnd(islandStart, -axis, IslandSegments);
            Vector2 islandDock  = islandEnd - axis * (HalfLen + 6f);

            int hash = (int)((uint)(tombCell.X * 92837111) ^ (uint)(tombCell.Y * 689287499) ^ 0x51ED27u);
            foreach (float r in new[] { 640f, 560f, 480f })
                foreach (float extra in new[] { 60f, 160f, 280f })
                {
                    yield return true;
                    Vector2 pos = line - axis * (shore + r + extra);
                    if (pos.Length() < vm.StartClearance) continue;
                    if (VillageManager.BiomeVillageWeight(map.GetBiomeAt(pos)) <= 0f) continue;
                    float shoreDist = VillageManager.ShoreAlong(map, pos, axis, r + 20f, r + 420f);
                    if (shoreDist <= 0f) continue;
                    if (!VillageManager.InnerFree(map, pos, r * 0.9f) || !VillageManager.OnlyWaterToward(map, pos, r + 60f, d)) continue;
                    if (vm.IsVillageSite(pos, r + 250f)) continue;

                    var site = new VillageSite
                    {
                        Cell = VillageManager.FerryKey(tombCell), Position = pos, Radius = r, Seed = hash,
                        LakeDir = d, ShoreDist = shoreDist, Ferry = true,
                    };
                    int segs = VillageLayout.PierSegmentsFor(site);
                    Vector2 villageEnd  = pos + VillageLayout.PierEnd(axis * (r + 30f), axis, segs);
                    Vector2 villageDock = villageEnd + axis * (HalfLen + 6f);
                    float crossing = (islandDock - villageDock).Dot(axis);
                    if (crossing < 80f) continue;
                    if (!RouteClear(map, tomb, island, villageDock - axis * HalfLen, islandDock + axis * HalfLen, side)) continue;

                    site.Style = VillageManager.StyleAt(map, pos, r);
                    site.Plan  = (VillagePlan)Mathf.PosMod(hash / 13, 3);
                    var villagePier = VillageLayout.PierRectFor(site);
                    villagePier.Position += pos;
                    var islandPier = VillageLayout.PierRect(islandStart, -axis, IslandSegments);
                    found[0] = new FerryRoute
                    {
                        Village = site, Axis = axis, IslandPierStart = islandStart,
                        VillagePier = villagePier, IslandPier = islandPier,
                        VillageDock = villageDock, IslandDock = islandDock, Crossing = crossing,
                    };
                    yield break;
                }
        }

        /// <summary>Liegt die ganze Fahrrinne (Bootsbreite) in offenem Wasser, abseits der Insel (island &lt; 0: ohne Inselprüfung)?</summary>
        internal static bool RouteClear(MapGenerator map, Vector2 tomb, float island, Vector2 from, Vector2 to, Vector2 side)
        {
            float len = from.DistanceTo(to);
            Vector2 dir = (to - from) / Mathf.Max(1f, len);
            for (float t = 0f; t <= len; t += 48f)
                foreach (float s in new[] { -HalfWid - 12f, 0f, HalfWid + 12f })
                {
                    Vector2 p = from + dir * t + side * s;
                    if (!WaterMap.IsOpenWater(map.GetBiomeAt(p)) || (island >= 0f && p.DistanceTo(tomb) < island + 24f)) return false;
                }
            return true;
        }
    }
}
