using Godot;
using System.Collections.Generic;
using SurvivorGame.Villages;

namespace SurvivorGame.Tombs
{
    /// <summary>
    /// Fährverbindung zu einer Insel: ein Steg am Seeufer (bei Grabinseln mit Fährdorf), ein Steg an der Insel
    /// und die gerade Wasserstrecke dazwischen. Deterministisch aus der Karte (TombManager, IslandManager).
    ///
    /// Grabinseln (<see cref="PlanFrom"/>): Das Seedorf steht schon, die Insel liegt vor seinem Steg; beide Stege liegen
    /// auf derselben Bahn, die Fähre fährt geradeaus hin und her. Findet sich keine, gibt es an dieser Stelle kein Grab.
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

        /// <summary>
        /// Das Seedorf steht schon (VillageManager, mit Mindestabstand), gesucht wird die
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
