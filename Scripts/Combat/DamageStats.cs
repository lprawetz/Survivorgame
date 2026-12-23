using Godot;
using System.Collections.Generic;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// Schadenszähler eines Spielers: wie viel Schaden jede Quelle in dieser Runde angerichtet hat
    /// (Fähigkeiten, Merkmal, Set-Fähigkeit, Element-Reaktionen …). Gezählt wird, was der Gegner noch
    /// an Leben hatte – Überschuss beim letzten Treffer zählt nicht. Anzeige: UI/DamageSummary.
    /// </summary>
    public sealed class DamageStats
    {
        public const string Reactions = "Element-Reaktionen";
        public const string Other     = "Sonstiges";

        private readonly Dictionary<string, float> _bySource = new();

        public float Total { get; private set; }

        public void Add(string source, float amount)
        {
            if (amount <= 0f || !float.IsFinite(amount)) return;
            source = string.IsNullOrEmpty(source) ? Other : source;
            _bySource[source] = (_bySource.TryGetValue(source, out float v) ? v : 0f) + amount;
            Total += amount;
        }

        /// <summary>Quellen nach Schaden, stärkste zuerst.</summary>
        public List<(string Source, float Amount)> Sorted()
        {
            var list = new List<(string Source, float Amount)>();
            foreach (var (k, v) in _bySource) list.Add((k, v));
            list.Sort((a, b) => b.Amount.CompareTo(a.Amount));
            return list;
        }

        public Godot.Collections.Dictionary Capture()
        {
            var d = new Godot.Collections.Dictionary();
            foreach (var (k, v) in _bySource) d[k] = v;
            return d;
        }

        public void Restore(Godot.Collections.Dictionary d)
        {
            _bySource.Clear();
            Total = 0f;
            foreach (var (k, v) in d) Add(k.AsString(), (float)v.AsDouble());
        }
    }
}
