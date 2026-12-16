using Godot;
using System.Collections.Generic;
using SurvivorGame.Abilities;
using SurvivorGame.Characters;

namespace SurvivorGame.Progression
{
    /// <summary>
    /// Zusammengerechnete Boni aus dem Skilltree eines Spielers (zu Rundenbeginn aus dem
    /// Spielstand gebaut, danach unveränderlich). Wird über <c>Player.Tree</c> abgefragt.
    /// </summary>
    public class SkillTreeBonuses
    {
        public static readonly SkillTreeBonuses Empty = new();

        private readonly Dictionary<string, float> _values = new();
        private readonly Dictionary<string, AbilityMod> _abilityCache = new();

        private struct AbilityMod
        {
            public float Dmg, Cnt, Rad, Dur, Prc, Cd, Ext;
            public bool IsZero => Dmg == 0 && Cnt == 0 && Rad == 0 && Dur == 0 && Prc == 0 && Cd == 0 && Ext == 0;
        }

        public static SkillTreeBonuses Build(string characterId, IReadOnlyDictionary<string, int> ranks)
        {
            var b = new SkillTreeBonuses();
            var tree = SkillTreeCatalog.For(characterId);
            if (tree == null || ranks == null) return b;
            string main = MainAttribute(characterId).ToString();
            foreach (var node in tree.Nodes)
            {
                if (!ranks.TryGetValue(node.Id, out int rank) || rank <= 0) continue;
                rank = Mathf.Min(rank, node.MaxRank);
                foreach (var (key, per) in node.Effects)
                {
                    string k = key == "attr:main" ? "attr:" + main : key;
                    b._values.TryGetValue(k, out float had);
                    b._values[k] = had + per * rank;
                }
            }
            return b;
        }

        public static StatAttribute MainAttribute(string characterId) =>
            characterId switch
            {
                "Rusk"  => StatAttribute.Constitution,
                "Vehyr" => StatAttribute.Strength,
                _       => StatAttribute.Intelligence,
            };

        /// <summary>Kopie mit zusätzlichen Boni (z. B. einer legendären Waffe).</summary>
        public SkillTreeBonuses With(IEnumerable<(string Key, float Value)> extra)
        {
            var b = new SkillTreeBonuses();
            foreach (var (k, v) in _values) b._values[k] = v;
            foreach (var (k, v) in extra)
            {
                b._values.TryGetValue(k, out float had);
                b._values[k] = had + v;
            }
            return b;
        }

        public float Get(string key) => _values.TryGetValue(key, out float v) ? v : 0f;
        public bool  Has(string key) => Get(key) > 0f;
        public bool  IsEmpty => _values.Count == 0;

        /// <summary>Attributpunkte, die der Baum zu Rundenbeginn gibt.</summary>
        public IEnumerable<(StatAttribute Attr, int Amount)> Attributes()
        {
            foreach (StatAttribute a in System.Enum.GetValues(typeof(StatAttribute)))
            {
                int n = Mathf.RoundToInt(Get("attr:" + a));
                if (n != 0) yield return (a, n);
            }
        }

        /// <summary>Baum-Boni auf die Werte einer Fähigkeit anwenden.</summary>
        public AbilityStats Apply(string abilityId, AbilityStats s)
        {
            if (!_abilityCache.TryGetValue(abilityId, out var m))
            {
                m = new AbilityMod
                {
                    Dmg = Get($"ab:{abilityId}:dmg") + Get("ab:*:dmg"),
                    Cnt = Get($"ab:{abilityId}:cnt") + Get("ab:*:cnt"),
                    Rad = Get($"ab:{abilityId}:rad") + Get("ab:*:rad"),
                    Dur = Get($"ab:{abilityId}:dur") + Get("ab:*:dur"),
                    Prc = Get($"ab:{abilityId}:prc") + Get("ab:*:prc"),
                    Cd  = Get($"ab:{abilityId}:cd")  + Get("ab:*:cd"),
                    Ext = Get($"ab:{abilityId}:ext") + Get("ab:*:ext"),
                };
                _abilityCache[abilityId] = m;
            }
            if (m.IsZero) return s;

            s.Damage   *= Mathf.Max(0.1f, 1f + m.Dmg);
            if (s.Count > 0f) s.Count += m.Cnt;
            s.Radius   *= 1f + m.Rad;
            s.Duration *= 1f + m.Dur;
            // Durchschlag nur bei Fähigkeiten, die ihn nutzen (-1 = unbegrenzt bleibt unbegrenzt)
            if (s.Pierce > 0f) s.Pierce += m.Prc;
            s.Cooldown *= Mathf.Max(0.4f, 1f - m.Cd);
            s.Extra    *= 1f + m.Ext;
            return s;
        }
    }
}
