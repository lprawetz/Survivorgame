using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Combat.Enemies
{
    /// <summary>
    /// Seelenband des Seelenbinders: Jeder Treffer auf einen Gebundenen wird gleichmäßig auf alle
    /// lebenden Gebundenen verteilt. Einzelne starke Treffer verpuffen so, Flächenschaden trifft
    /// die Gruppe dagegen voll (jeder bekommt seinen Anteil von jedem Treffer).
    /// Hinrichtungen gehen nicht durch das Band.
    /// </summary>
    public sealed class SoulBond
    {
        public readonly List<EnemyBase> Members = new();
        private readonly List<EnemyBase> _scratch = new();
        private bool _sharing;

        public bool Active => Members.Count >= 2;

        public void Add(EnemyBase e)
        {
            if (e == null || e.IsDead || Members.Contains(e)) return;
            e.Bond?.Remove(e); // nur ein Band zur Zeit
            Members.Add(e);
            e.Bond = this;
        }

        public void Remove(EnemyBase e)
        {
            if (e == null) return;
            Members.Remove(e);
            if (e.Bond == this) e.Bond = null;
        }

        public void Dissolve()
        {
            for (int i = Members.Count - 1; i >= 0; i--)
            {
                var e = Members[i];
                if (GodotObject.IsInstanceValid(e) && e.Bond == this) e.Bond = null;
            }
            Members.Clear();
        }

        /// <summary>Verteilt den Schaden. false = nicht geteilt (Band zu klein), Ziel nimmt ihn selbst.</summary>
        public bool Share(EnemyBase hit, float damage, bool flash)
        {
            if (_sharing) return false;
            _scratch.Clear();
            foreach (var m in Members)
                if (GodotObject.IsInstanceValid(m) && !m.IsDead) _scratch.Add(m);
            if (_scratch.Count < 2) { _scratch.Clear(); return false; }

            _sharing = true;
            float part = damage / _scratch.Count;
            var source = hit.LastHitBy;
            foreach (var m in _scratch)
                m.TakeBondShare(part, flash, source); // alle blitzen kurz auf: man sieht, wohin der Treffer ging
            _sharing = false;
            _scratch.Clear();
            return true;
        }
    }
}
