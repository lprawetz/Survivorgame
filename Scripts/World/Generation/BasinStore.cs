using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SurvivorGame.Generation
{
    /// <summary>
    /// Zwischenspeicher der Flussgebiete. Weit entfernte (lange nicht gebrauchte) werden gelöscht und bei der Rückkehr
    /// exakt gleich neu berechnet. Darf aus jedem Thread benutzt werden; ein Gebiet wird nie doppelt berechnet.
    /// </summary>
    public sealed class BasinStore
    {
        public const int KeepBasins = 30;

        public readonly BasinWorld World;
        private readonly Dictionary<Vector2I, (Lazy<Basin> Basin, long Used)> _all = new();
        private long _clock;
        private Task _ahead;

        public BasinStore(int seed) => World = new BasinWorld(seed);
        public int Loaded { get { lock (_all) return _all.Count; } }

        /// <summary>Gebiet holen; fehlt es noch, wird es jetzt berechnet (rund 0,3 s).</summary>
        public Basin Get(Vector2I id)
        {
            var lazy = Entry(id, 4);
            if (!lazy.IsValueCreated) Late++;
            return lazy.Value;
        }

        /// <summary>So oft war ein Gebiet noch nicht fertig, als es gebraucht wurde (Ruckler; Terrain.TerrainCheck).</summary>
        public int Late;

        private Lazy<Basin> Entry(Vector2I id, int threads)
        {
            lock (_all)
            {
                var lazy = _all.TryGetValue(id, out var e) ? e.Basin : new Lazy<Basin>(() => new Basin(World, id, threads));
                _all[id] = (lazy, ++_clock);
                if (_all.Count > KeepBasins) _all.Remove(_all.MinBy(p => p.Value.Used).Key);
                return lazy;
            }
        }

        /// <summary>
        /// Gebiet im Hintergrund vorausberechnen, immer nur eines zugleich und mit wenigen Threads, damit das Spiel flüssig
        /// bleibt. false = gerade ist noch ein anderes in Arbeit, später noch einmal fragen.
        /// </summary>
        public bool Prepare(Vector2I id)
        {
            var lazy = Entry(id, 2);
            if (lazy.IsValueCreated) return true;
            if (_ahead is { IsCompleted: false }) return false;
            _ahead = Task.Run(() => lazy.Value);
            return true;
        }
    }
}
