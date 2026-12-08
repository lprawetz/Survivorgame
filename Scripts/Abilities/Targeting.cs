using Godot;
using System.Collections.Generic;
using SurvivorGame.Combat;

namespace SurvivorGame.Abilities
{
    /// <summary>Zielsuche für Fähigkeiten (arbeitet auf EnemyBase.Active).</summary>
    public static class Targeting
    {
        public static bool Valid(EnemyBase e) => e != null && GodotObject.IsInstanceValid(e) && !e.IsDead;

        public static EnemyBase Nearest(Vector2 from, float range, EnemyBase exclude = null)
        {
            EnemyBase best = null;
            float bestD = range * range;
            foreach (var e in EnemyBase.Active)
            {
                if (!Valid(e) || e == exclude) continue;
                float d = e.GlobalPosition.DistanceSquaredTo(from);
                if (d < bestD) { bestD = d; best = e; }
            }
            return best;
        }

        public static List<EnemyBase> EnemiesInRadius(Vector2 center, float radius)
        {
            var list = new List<EnemyBase>();
            float r2 = radius * radius;
            foreach (var e in EnemyBase.Active)
                if (Valid(e) && e.GlobalPosition.DistanceSquaredTo(center) <= r2) list.Add(e);
            return list;
        }

        /// <summary>Gegner in einem Kegel (halber Öffnungswinkel in Radiant).</summary>
        public static List<EnemyBase> EnemiesInCone(Vector2 origin, Vector2 direction, float length, float halfAngle)
        {
            var list = new List<EnemyBase>();
            Vector2 dir = direction == Vector2.Zero ? Vector2.Right : direction.Normalized();
            foreach (var e in EnemyBase.Active)
            {
                if (!Valid(e)) continue;
                Vector2 to = e.GlobalPosition - origin;
                float dist = to.Length();
                if (dist > length) continue;
                if (dist < 20f || Mathf.Abs(dir.AngleTo(to)) <= halfAngle) list.Add(e);
            }
            return list;
        }

        /// <summary>Gegner auf einer Linie (Kapsel mit halber Breite).</summary>
        public static List<EnemyBase> EnemiesInLine(Vector2 from, Vector2 to, float halfWidth)
        {
            var list = new List<EnemyBase>();
            foreach (var e in EnemyBase.Active)
            {
                if (!Valid(e)) continue;
                Vector2 closest = Geometry2D.GetClosestPointToSegment(e.GlobalPosition, from, to);
                if (closest.DistanceTo(e.GlobalPosition) <= halfWidth + 12f * e.Scale.X) list.Add(e);
            }
            return list;
        }

        /// <summary>Gegner mit den meisten Lebenspunkten (Bosse und Champions zuerst).</summary>
        public static List<EnemyBase> Strongest(Vector2 from, float range, int count, ICollection<EnemyBase> exclude = null)
        {
            var list = EnemiesInRadius(from, range);
            if (exclude != null) list.RemoveAll(exclude.Contains);
            list.Sort((a, b) => Priority(b).CompareTo(Priority(a)));
            if (list.Count > count) list.RemoveRange(count, list.Count - count);
            return list;
        }

        private static float Priority(EnemyBase e) =>
            e.CurrentHealth + (e.IsBoss ? 1_000_000f : 0f) + (e.IsElite ? 100_000f : 0f);

        public static EnemyBase Random(Vector2 from, float range)
        {
            var list = EnemiesInRadius(from, range);
            return list.Count == 0 ? null : list[GD.RandRange(0, list.Count - 1)];
        }
    }
}
