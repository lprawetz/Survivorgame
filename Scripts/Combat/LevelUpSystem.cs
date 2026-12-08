using Godot;
using System.Collections.Generic;
using SurvivorGame.Abilities;
using SurvivorGame.Characters;

namespace SurvivorGame.Combat
{
    public enum OfferKind { LearnAbility, UpgradeAbility, MasteryChoice, ReplaceSlot, Attribute, Back, AttributesInstead }

    /// <summary>Eine Karte in der Level-Up-Auswahl.</summary>
    public class LevelUpOffer
    {
        public OfferKind     Kind;
        public string        Tag;          // z. B. „NEU", „Stufe 2 → 3", „Attribut"
        public string        Title;
        public string        Description;
        public Ability       Ability;
        public int           Slot    = -1;
        public int           Variant;      // Meisterschaft 1/2
        public StatAttribute Attribute;
    }

    /// <summary>
    /// Verwaltet die Auswahl beim Level-Up.
    ///
    /// Jeder Spieler wählt separat (Warteschlange, reihum). Abwechselnd:
    ///   - gerade Stufe   → Fähigkeit: neue lernen (freier Platz) bzw. eine alte ersetzen,
    ///                      oder eine vorhandene aufwerten. Bei vollen Plätzen ist immer
    ///                      mindestens eine Aufwertung dabei (sofern möglich).
    ///   - ungerade Stufe → Attribut (+2, Ausdauer +1), gewichtet nach Charakter.
    ///
    /// Ersetzen: Die neue Fähigkeit übernimmt Stufe und – falls vorhanden – den Rang der
    /// Meisterschaft der alten (die Variante wird dann neu gewählt). Stufe 7 → 8 öffnet die
    /// Meisterschaftswahl (eine von zwei Varianten).
    /// </summary>
    public partial class LevelUpSystem : Node
    {
        /// <summary>Neue Optionen für einen Spieler liegen bereit (UI zeigt sie an).</summary>
        [Signal] public delegate void SkillOptionsReadyEventHandler(int playerIndex);
        /// <summary>Warteschlange leer – Spiel kann weiterlaufen.</summary>
        [Signal] public delegate void SelectionFinishedEventHandler();

        private enum PendingKind { AbilityPick, AttributePick, Mastery, Replace }

        private class Pending
        {
            public int                PlayerIndex;
            public PendingKind        Kind;
            public Ability            Ability;     // Meisterschaft / zu lernende Fähigkeit beim Ersetzen
            public List<LevelUpOffer> Saved;       // Angebote, zu denen „Zurück" führt
        }

        public List<LevelUpOffer> CurrentOptions { get; } = new();
        public string Title { get; private set; } = "";
        public int  CurrentPlayerIndex { get; private set; } = -1;
        public bool IsSelecting => CurrentPlayerIndex >= 0;

        private readonly List<Pending> _pending = new();
        private Pending _current;
        private readonly RandomNumberGenerator _rng = new();

        public override void _Ready()
        {
            _rng.Randomize();
            AddToGroup("level_up_system");
        }

        /// <summary>Wird mit ExperienceSystem.LevelUp verbunden.</summary>
        public void OnPlayerLevelUp(int newLevel)
        {
            var players = new List<Player>();
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p) players.Add(p);
            players.Sort((a, b) => a.PlayerIndex.CompareTo(b.PlayerIndex));

            var kind = newLevel % 2 == 0 ? PendingKind.AbilityPick : PendingKind.AttributePick;
            foreach (var p in players)
                _pending.Add(new Pending { PlayerIndex = p.PlayerIndex, Kind = kind });

            if (!IsSelecting)
                ShowNext();
        }

        private void ShowNext()
        {
            CurrentOptions.Clear();
            CurrentPlayerIndex = -1;
            _current = null;

            while (_pending.Count > 0)
            {
                var entry = _pending[0];
                _pending.RemoveAt(0);
                var player = FindPlayer(entry.PlayerIndex);
                if (player == null) continue;

                BuildOffers(player, entry);
                if (CurrentOptions.Count == 0) continue;

                _current = entry;
                CurrentPlayerIndex = entry.PlayerIndex;
                EmitSignal(SignalName.SkillOptionsReady, entry.PlayerIndex);
                return;
            }

            EmitSignal(SignalName.SelectionFinished);
        }

        /// <summary>Folgeauswahl direkt als nächstes zeigen (vor anderen Spielern).</summary>
        private void PushFront(Pending p) => _pending.Insert(0, p);

        // ─── Angebote ─────────────────────────────────────────────────────

        private void BuildOffers(Player player, Pending entry)
        {
            var mgr = player.Abilities;
            switch (entry.Kind)
            {
                case PendingKind.AbilityPick:
                    if (entry.Saved != null) { CurrentOptions.AddRange(entry.Saved); Title = "Fähigkeit wählen"; break; }
                    if (mgr != null) BuildAbilityOffers(mgr);
                    if (CurrentOptions.Count == 0) BuildAttributeOffers(player); // nichts mehr zu lernen
                    break;

                case PendingKind.AttributePick:
                    // Saved != null: kam per „Stattdessen Attribut" aus der Fähigkeitenwahl
                    // → 3 rein zufällige Attribute, plus „Zurück" zur Fähigkeitenwahl
                    BuildAttributeOffers(player, uniform: entry.Saved != null);
                    if (entry.Saved != null)
                        CurrentOptions.Add(new LevelUpOffer { Kind = OfferKind.Back, Title = "Zurück", Description = "Doch eine Fähigkeit wählen." });
                    break;

                case PendingKind.Mastery:
                    Title = $"Meisterschaft: {entry.Ability.Name}";
                    var (aName, aDesc) = entry.Ability.MasteryA;
                    var (bName, bDesc) = entry.Ability.MasteryB;
                    CurrentOptions.Add(new LevelUpOffer { Kind = OfferKind.MasteryChoice, Tag = "Meisterschaft", Title = aName, Description = aDesc, Ability = entry.Ability, Variant = 1 });
                    CurrentOptions.Add(new LevelUpOffer { Kind = OfferKind.MasteryChoice, Tag = "Meisterschaft", Title = bName, Description = bDesc, Ability = entry.Ability, Variant = 2 });
                    break;

                case PendingKind.Replace:
                    Title = $"{entry.Ability.Name}: welche Fähigkeit ersetzen?";
                    if (mgr == null) break;
                    for (int i = 0; i < AbilityManager.SlotCount; i++)
                    {
                        var old = mgr.Slots[i];
                        if (old == null) continue;
                        string level = old.Mastery > 0 ? $"Stufe {old.Level} · {old.MasteryName}" : $"Stufe {old.Level}";
                        CurrentOptions.Add(new LevelUpOffer
                        {
                            Kind = OfferKind.ReplaceSlot, Tag = $"ersetzt {old.Name}", Title = old.Name, Slot = i, Ability = entry.Ability,
                            Description = $"{level}\n{entry.Ability.Name} übernimmt Stufe {old.Level}" +
                                          (old.Mastery > 0 ? " und erhält eine Meisterschaft." : "."),
                        });
                    }
                    CurrentOptions.Add(new LevelUpOffer { Kind = OfferKind.Back, Tag = "", Title = "Zurück", Description = "Andere Wahl treffen." });
                    break;
            }
        }

        private void BuildAbilityOffers(AbilityManager mgr)
        {
            Title = "Fähigkeit wählen";
            bool full = mgr.FreeSlot() < 0;

            var upgrades = new List<LevelUpOffer>();
            foreach (var a in mgr.Slots)
            {
                if (a == null || a.IsMaxed) continue;
                bool toMastery = a.Level + 1 >= Ability.MaxLevel;
                upgrades.Add(new LevelUpOffer
                {
                    Kind = OfferKind.UpgradeAbility, Ability = a, Title = a.Name,
                    Tag = $"Stufe {a.Level} → {a.Level + 1}",
                    Description = a.DescribeUpgrade(a.Level, a.Level + 1) + (toMastery ? "\nDanach: Meisterschaft wählen!" : ""),
                });
            }

            var learn = new List<LevelUpOffer>();
            foreach (var a in mgr.Pool)
            {
                if (mgr.Owns(a)) continue;
                learn.Add(new LevelUpOffer
                {
                    Kind = OfferKind.LearnAbility, Ability = a, Title = a.Name, Description = a.Description,
                    Tag = full ? "NEU · ersetzt eine Fähigkeit" : "NEU",
                });
            }

            var all = new List<LevelUpOffer>(upgrades);
            all.AddRange(learn);
            Shuffle(all);
            for (int i = 0; i < 3 && i < all.Count; i++) CurrentOptions.Add(all[i]);

            // Volle Plätze: mindestens eine Aufwertung garantieren
            if (full && upgrades.Count > 0 && !CurrentOptions.Exists(o => o.Kind == OfferKind.UpgradeAbility))
                CurrentOptions[^1] = upgrades[_rng.RandiRange(0, upgrades.Count - 1)];

            // Volle Plätze: per Button stattdessen ein Attribut steigern können
            if (full)
                CurrentOptions.Add(new LevelUpOffer
                {
                    Kind = OfferKind.AttributesInstead, Title = "Stattdessen Attribut steigern",
                    Description = "3 zufällige Attribute zur Auswahl",
                });
        }

        private void BuildAttributeOffers(Player player, bool uniform = false)
        {
            Title = "Attribut steigern";
            var pool = new List<AttributeWeight>();
            if (!uniform && player.Data?.AttributeWeights != null) pool.AddRange(player.Data.AttributeWeights);
            else foreach (StatAttribute a in System.Enum.GetValues(typeof(StatAttribute))) pool.Add(new AttributeWeight(a, 1));

            for (int i = 0; i < 3 && pool.Count > 0; i++)
            {
                int total = 0;
                foreach (var w in pool) total += w.Weight;
                int roll = _rng.RandiRange(0, total - 1);
                for (int j = 0; j < pool.Count; j++)
                {
                    roll -= pool[j].Weight;
                    if (roll >= 0) continue;
                    var attr = pool[j].Attribute;
                    int now = player.Stats.Get(attr), add = attr.PointsPerPick();
                    CurrentOptions.Add(new LevelUpOffer
                    {
                        Kind = OfferKind.Attribute, Attribute = attr, Tag = "Attribut",
                        Title = $"{attr.ToGerman()} +{add}",
                        Description = $"{attr.Effect()}\n({now} → {now + add})" + AffectedAbilities(player, attr),
                    });
                    pool.RemoveAt(j);
                    break;
                }
            }
        }

        /// <summary>Welche der eigenen Fähigkeiten profitieren von Intelligenz/Stärke?</summary>
        private static string AffectedAbilities(Player player, StatAttribute attr)
        {
            if (attr != StatAttribute.Intelligence && attr != StatAttribute.Strength) return "";
            var names = new List<string>();
            if (player.Abilities != null)
                foreach (var a in player.Abilities.Slots)
                    if (a != null && a.ScalingAttribute == attr) names.Add(a.Name);
            return names.Count > 0
                ? $"\nStärkt: {string.Join(", ", names)}"
                : "\nStärkt aktuell keine deiner Fähigkeiten";
        }

        // ─── Auswahl ──────────────────────────────────────────────────────

        /// <summary>Vom UI aufgerufen, wenn der aktuelle Spieler eine Option wählt.</summary>
        public void SelectSkill(int optionIndex)
        {
            if (!IsSelecting || optionIndex < 0 || optionIndex >= CurrentOptions.Count) return;
            var offer  = CurrentOptions[optionIndex];
            var entry  = _current;
            var player = FindPlayer(CurrentPlayerIndex);
            var mgr    = player?.Abilities;

            if (player != null) Apply(offer, entry, player, mgr);
            ShowNext();
        }

        private void Apply(LevelUpOffer offer, Pending entry, Player player, AbilityManager mgr)
        {
            switch (offer.Kind)
            {
                case OfferKind.Attribute:
                    player.AddAttribute(offer.Attribute, offer.Attribute.PointsPerPick());
                    break;

                case OfferKind.UpgradeAbility:
                    if (mgr == null) break;
                    if (offer.Ability.Level + 1 >= Ability.MaxLevel)
                        PushFront(new Pending { PlayerIndex = player.PlayerIndex, Kind = PendingKind.Mastery, Ability = offer.Ability });
                    else
                        mgr.Upgrade(offer.Ability);
                    break;

                case OfferKind.LearnAbility:
                    if (mgr == null) break;
                    int free = mgr.FreeSlot();
                    if (free >= 0) mgr.Learn(offer.Ability, free, 1, 0);
                    else PushFront(new Pending
                    {
                        PlayerIndex = player.PlayerIndex, Kind = PendingKind.Replace, Ability = offer.Ability,
                        Saved = new List<LevelUpOffer>(CurrentOptions),
                    });
                    break;

                case OfferKind.ReplaceSlot:
                {
                    if (mgr == null) break;
                    var old = mgr.Slots[offer.Slot];
                    int level = old?.Level ?? 1;
                    bool hadMastery = old != null && old.Mastery > 0;
                    mgr.Learn(offer.Ability, offer.Slot, hadMastery ? Ability.MaxLevel - 1 : level, 0);
                    if (hadMastery)
                        PushFront(new Pending { PlayerIndex = player.PlayerIndex, Kind = PendingKind.Mastery, Ability = offer.Ability });
                    break;
                }

                case OfferKind.MasteryChoice:
                    mgr?.SetMastery(offer.Ability, offer.Variant);
                    break;

                case OfferKind.AttributesInstead:
                    PushFront(new Pending
                    {
                        PlayerIndex = player.PlayerIndex, Kind = PendingKind.AttributePick,
                        Saved = new List<LevelUpOffer>(CurrentOptions), // für „Zurück"
                    });
                    break;

                case OfferKind.Back:
                    // Zurück zu den ursprünglichen Angeboten (aus dem Ersetzen-Dialog)
                    PushFront(new Pending { PlayerIndex = player.PlayerIndex, Kind = PendingKind.AbilityPick, Saved = entry?.Saved });
                    break;
            }
        }

        private void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = _rng.RandiRange(0, i);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        private Player FindPlayer(int index)
        {
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && p.PlayerIndex == index) return p;
            return null;
        }
    }
}
