using Godot;
using System.Collections.Generic;
using SurvivorGame.Abilities;
using SurvivorGame.Characters;

namespace SurvivorGame.Combat
{
    public enum OfferKind { LearnAbility, UpgradeAbility, MasteryChoice, ReplaceSlot, Attribute, Back, AttributesInstead, Reroll }

    /// <summary>Eine Karte in der Level-Up-Auswahl.</summary>
    public class LevelUpOffer
    {
        public OfferKind     Kind;
        public string        Tag;          // z. B. „NEU", „Stufe 2 → 3", „Attribut"
        public string        Title;
        public string        Description;
        public string        Summary;      // Was die Fähigkeit grundsätzlich macht (Karte zeigt es immer an)
        public Ability       Ability;
        public int           Slot    = -1;
        public int           Variant;      // Meisterschaft 1/2
        public StatAttribute Attribute;
    }

    /// <summary>
    /// Verwaltet die Auswahl beim Level-Up.
    ///
    /// Jeder Spieler hat eine eigene Warteschlange; alle wählen gleichzeitig. Abwechselnd:
    ///   - gerade Stufe   → Fähigkeit: neue lernen (freier Platz) bzw. eine alte ersetzen,
    ///                      oder eine vorhandene aufwerten. Bei vollen Plätzen ist immer
    ///                      mindestens eine Aufwertung dabei (sofern möglich).
    ///   - ungerade Stufe → Attribut (+4, Ausdauer +2), gewichtet nach Charakter.
    ///
    /// Eine Aufwertung hebt eine Fähigkeit um UpgradeSteps (2) Stufen; erreicht sie dabei Stufe 8,
    /// folgt direkt die Meisterschaftswahl.
    ///
    /// Ersetzen: Die neue Fähigkeit übernimmt Stufe und – falls vorhanden – den Rang der
    /// Meisterschaft der alten (die Variante wird dann neu gewählt). Stufe 7 → 8 öffnet die
    /// Meisterschaftswahl (eine von zwei Varianten).
    ///
    /// Checkbox „Volle Plätze: direkt Attribute" (pro Spieler, Core.GameplaySettings): Sind alle
    /// Plätze belegt, zeigt eine Fähigkeitenwahl gleich die Attribute (wie „Stattdessen Attribut
    /// steigern"); „Doch Fähigkeit wählen" führt zurück.
    /// </summary>
    public partial class LevelUpSystem : Node
    {
        /// <summary>Neue Optionen für einen Spieler liegen bereit (UI zeigt sie an).</summary>
        [Signal] public delegate void SkillOptionsReadyEventHandler(int playerIndex);
        /// <summary>Dieser Spieler hat alle seine Auswahlen getroffen (andere wählen evtl. noch).</summary>
        [Signal] public delegate void PlayerDoneEventHandler(int playerIndex);
        /// <summary>Alle Warteschlangen leer – Spiel kann weiterlaufen.</summary>
        [Signal] public delegate void SelectionFinishedEventHandler();

        private enum PendingKind { AbilityPick, AttributePick, Mastery, Replace }

        private class Pending
        {
            public int                PlayerIndex;
            public PendingKind        Kind;
            public Ability            Ability;     // Meisterschaft / zu lernende Fähigkeit beim Ersetzen
            public List<LevelUpOffer> Saved;       // Angebote, zu denen „Zurück" führt
            public List<LevelUpOffer> SavedAttr;   // einmal gewürfelte Attribut-Karten dieses Level-Ups (bleiben beim Hin- und Herwechseln)
        }

        /// <summary>Auswahl-Zustand eines Spielers. Alle Spieler wählen gleichzeitig.</summary>
        private class Seat
        {
            public int PlayerIndex;
            public readonly List<Pending>      Queue   = new();
            public readonly List<LevelUpOffer> Options = new();
            public Pending Current;
            public string  Title = "";
        }

        /// <summary>Stufen pro Aufwertung. 2, weil es nur noch ~30 statt ~100 Level-Ups pro Runde gibt.</summary>
        public const int UpgradeSteps = 2;

        private readonly SortedDictionary<int, Seat> _seats = new();
        private Seat _seat; // Spieler, für den gerade Angebote gebaut bzw. angewendet werden

        // Intern: Angebote/Titel des gerade bearbeiteten Spielers
        private List<LevelUpOffer> CurrentOptions => _seat.Options;
        private string Title { set => _seat.Title = value; }
        private Pending _current => _seat.Current;

        private readonly RandomNumberGenerator _rng = new();

        // ─── Öffentliche Abfragen (UI) ────────────────────────────────────

        /// <summary>Wählt irgendein Spieler gerade?</summary>
        public bool IsSelecting
        {
            get { foreach (var s in _seats.Values) if (s.Current != null) return true; return false; }
        }

        public bool IsSelectingFor(int playerIndex) => _seats.TryGetValue(playerIndex, out var s) && s.Current != null;

        /// <summary>Spieler, die gerade eine offene Auswahl haben (aufsteigend).</summary>
        public List<int> SelectingPlayers()
        {
            var list = new List<int>();
            foreach (var s in _seats.Values) if (s.Current != null) list.Add(s.PlayerIndex);
            return list;
        }

        public IReadOnlyList<LevelUpOffer> OptionsFor(int playerIndex) =>
            _seats.TryGetValue(playerIndex, out var s) ? s.Options : new List<LevelUpOffer>();

        public string TitleFor(int playerIndex) => _seats.TryGetValue(playerIndex, out var s) ? s.Title : "";

        /// <summary>Wie viele Auswahlen nach der aktuellen noch warten.</summary>
        public int QueuedFor(int playerIndex) => _seats.TryGetValue(playerIndex, out var s) ? s.Queue.Count : 0;

        public override void _Ready()
        {
            _rng.Randomize();
            AddToGroup("level_up_system");
        }

        private Seat SeatFor(int playerIndex)
        {
            if (!_seats.TryGetValue(playerIndex, out var s)) _seats[playerIndex] = s = new Seat { PlayerIndex = playerIndex };
            return s;
        }

        /// <summary>Wird mit ExperienceSystem.LevelUp verbunden.</summary>
        public void OnPlayerLevelUp(int newLevel)
        {
            var kind = newLevel % 2 == 0 ? PendingKind.AbilityPick : PendingKind.AttributePick;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p) SeatFor(p.PlayerIndex).Queue.Add(new Pending { PlayerIndex = p.PlayerIndex, Kind = kind });
            foreach (var s in new List<Seat>(_seats.Values))
                if (s.Current == null) ShowNext(s);
        }

        private void ShowNext(Seat seat)
        {
            _seat = seat;
            seat.Options.Clear();
            seat.Current = null;

            while (seat.Queue.Count > 0)
            {
                var entry = seat.Queue[0];
                seat.Queue.RemoveAt(0);
                var player = FindPlayer(entry.PlayerIndex);
                if (player == null) continue;

                BuildOffers(player, entry);
                if (seat.Options.Count == 0) continue;

                seat.Current = entry;
                EmitSignal(SignalName.SkillOptionsReady, entry.PlayerIndex);
                return;
            }

            EmitSignal(SignalName.PlayerDone, seat.PlayerIndex);
            if (!IsSelecting) EmitSignal(SignalName.SelectionFinished);
        }

        // ─── Spielstand ───────────────────────────────────────────────────

        /// <summary>
        /// Offene Auswahlen (inkl. der gerade angezeigten) für den Spielstand. Zwischenschritte
        /// werden auf ihren Ursprung zurückgeführt: Ersetzen bzw. „Stattdessen Attribut" →
        /// erneute Fähigkeitenwahl; Meisterschaft bleibt Meisterschaft der jeweiligen Fähigkeit.
        /// </summary>
        public Godot.Collections.Array CaptureState()
        {
            var list = new Godot.Collections.Array();
            var all  = new List<Pending>();
            foreach (var s in _seats.Values)
            {
                if (s.Current != null) all.Add(s.Current);
                all.AddRange(s.Queue);
            }
            foreach (var p in all)
            {
                string kind = p.Kind switch
                {
                    PendingKind.Mastery       => "mastery",
                    PendingKind.AttributePick => p.Saved != null ? "ability" : "attribute",
                    _                         => "ability",
                };
                list.Add(new Godot.Collections.Dictionary
                {
                    ["player"] = p.PlayerIndex, ["kind"] = kind, ["ability"] = p.Ability?.Id ?? "",
                });
            }
            return list;
        }

        /// <summary>Gespeicherte Auswahlen wieder einreihen und anzeigen.</summary>
        public void RestoreState(Godot.Collections.Array list)
        {
            foreach (var v in list)
            {
                var d = v.AsGodotDictionary();
                int index = Core.SessionSave.Int(d, "player");
                var entry = new Pending { PlayerIndex = index };
                switch (Core.SessionSave.Str(d, "kind"))
                {
                    case "attribute": entry.Kind = PendingKind.AttributePick; break;
                    case "mastery":
                    {
                        string id = Core.SessionSave.Str(d, "ability");
                        var player = FindPlayer(index);
                        Ability owned = null;
                        if (player?.Abilities != null)
                            foreach (var a in player.Abilities.Slots) if (a?.Id == id) owned = a;
                        if (owned == null) continue;
                        entry.Kind = PendingKind.Mastery;
                        entry.Ability = owned;
                        break;
                    }
                    default: entry.Kind = PendingKind.AbilityPick; break;
                }
                SeatFor(index).Queue.Add(entry);
            }
            foreach (var s in new List<Seat>(_seats.Values))
                if (s.Current == null && s.Queue.Count > 0) ShowNext(s);
        }

        /// <summary>Folgeauswahl dieses Spielers direkt als nächstes zeigen.</summary>
        private void PushFront(Pending p) => SeatFor(p.PlayerIndex).Queue.Insert(0, p);
        // ─── Angebote ─────────────────────────────────────────────────────

        // ─── Neu würfeln (gegen Gold, wird pro Spieler und Runde teurer) ───

        public const int RerollBaseCost = 40;
        private readonly Dictionary<int, int> _rerolls = new();

        /// <summary>Kosten des nächsten Würfelns. Skilltree „Glückspilz“: die ersten N sind kostenlos.</summary>
        public int RerollCost(int playerIndex)
        {
            int n    = _rerolls.TryGetValue(playerIndex, out int r) ? r : 0;
            int free = Mathf.RoundToInt(FindPlayer(playerIndex)?.Tree.Get("g:reroll") ?? 0f);
            int k = n - free; // 40, 90, 160, 250, … Gold
            return n < free ? 0 : RerollBaseCost * (1 + k) + 10 * k * k;
        }

        private void AddRerollOffer(Player player, Pending entry)
        {
            CurrentOptions.RemoveAll(o => o.Kind == OfferKind.Reroll); // kann aus gespeicherten Angeboten stammen
            if (entry.Kind is not (PendingKind.AbilityPick or PendingKind.AttributePick)) return;
            if (!CurrentOptions.Exists(o => o.Kind is OfferKind.LearnAbility or OfferKind.UpgradeAbility or OfferKind.Attribute)) return;
            int cost = RerollCost(player.PlayerIndex);
            int gold = GameWorld.Instance?.Experience?.GetGold(player.PlayerIndex) ?? 0;
            CurrentOptions.Add(new LevelUpOffer
            {
                Kind = OfferKind.Reroll,
                Title = cost == 0 ? "Neu würfeln (kostenlos)"
                      : gold >= cost ? $"Neu würfeln ({cost} Gold)" : $"Neu würfeln ({cost} Gold – zu wenig)",
                Description = "Drei neue Karten zur Auswahl. Jedes weitere Würfeln kostet mehr.",
            });
        }

        private void BuildOffers(Player player, Pending entry)
        {
            BuildOffersCore(player, entry);
            AddRerollOffer(player, entry);
        }

        private void BuildOffersCore(Player player, Pending entry)
        {
            var mgr = player.Abilities;
            switch (entry.Kind)
            {
                case PendingKind.AbilityPick:
                    if (entry.Saved != null) { CurrentOptions.AddRange(entry.Saved); Title = "Fähigkeit wählen"; break; }
                    if (mgr != null) BuildAbilityOffers(mgr);
                    if (CurrentOptions.Count == 0) { BuildAttributeOffers(player); break; } // nichts mehr zu lernen

                    // Checkbox „Volle Plätze: direkt Attribute" – wie „Stattdessen Attribut steigern",
                    // die Fähigkeitenwahl bleibt über „Doch Fähigkeit wählen" erreichbar
                    if (mgr != null && mgr.FreeSlot() < 0 && Core.GameplaySettings.GetLevelUpAttributes(player.PlayerIndex))
                    {
                        entry.Kind  = PendingKind.AttributePick;
                        entry.Saved = new List<LevelUpOffer>(CurrentOptions);
                        CurrentOptions.Clear();
                        CachedAttributeOffers(player, entry, uniform: true);
                        CurrentOptions.Add(new LevelUpOffer { Kind = OfferKind.Back, Title = "Doch Fähigkeit wählen", Description = "Die Fähigkeiten dieses Level-Ups anzeigen." });
                    }
                    break;

                case PendingKind.AttributePick:
                    // Saved != null: kam per „Stattdessen Attribut" aus der Fähigkeitenwahl
                    // → 3 rein zufällige Attribute, plus „Zurück" zur Fähigkeitenwahl
                    if (entry.Saved != null) CachedAttributeOffers(player, entry, uniform: true);
                    else                     BuildAttributeOffers(player);
                    if (entry.Saved != null)
                        CurrentOptions.Add(new LevelUpOffer { Kind = OfferKind.Back, Title = "Zurück", Description = "Doch eine Fähigkeit wählen." });
                    break;

                case PendingKind.Mastery:
                    Title = $"Meisterschaft: {entry.Ability.Name}";
                    var (aName, aDesc) = entry.Ability.MasteryA;
                    var (bName, bDesc) = entry.Ability.MasteryB;
                    CurrentOptions.Add(new LevelUpOffer { Kind = OfferKind.MasteryChoice, Tag = "Meisterschaft", Title = aName, Description = aDesc, Ability = entry.Ability, Variant = 1, Summary = entry.Ability.Description });
                    CurrentOptions.Add(new LevelUpOffer { Kind = OfferKind.MasteryChoice, Tag = "Meisterschaft", Title = bName, Description = bDesc, Ability = entry.Ability, Variant = 2, Summary = entry.Ability.Description });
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
                            Summary = old.Description,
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
                int target = UpgradeTarget(a);
                bool toMastery = target >= Ability.MaxLevel;
                upgrades.Add(new LevelUpOffer
                {
                    Kind = OfferKind.UpgradeAbility, Ability = a, Title = a.Name,
                    Tag = $"Stufe {a.Level} → {target}",
                    Summary     = a.Description,
                    Description = (toMastery ? (target - 1 > a.Level ? a.DescribeUpgrade(a.Level, target - 1) + "\n" : "") + "Meisterschaft wählen!"
                                             : a.DescribeUpgrade(a.Level, target)),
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

        /// <summary>
        /// Attribut-Karten, die beim Wechsel zwischen Fähigkeiten und Attributen gleich bleiben:
        /// beim ersten Mal würfeln und am Level-Up merken, danach wiederverwenden.
        /// </summary>
        private void CachedAttributeOffers(Player player, Pending entry, bool uniform)
        {
            if (entry.SavedAttr != null)
            {
                Title = "Attribut steigern";
                CurrentOptions.AddRange(entry.SavedAttr);
                return;
            }
            int start = CurrentOptions.Count;
            BuildAttributeOffers(player, uniform);
            entry.SavedAttr = CurrentOptions.GetRange(start, CurrentOptions.Count - start);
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
                        Description = $"{attr.Effect(player.Data)}\n({now} → {now + add})" + AffectedAbilities(player, attr),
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

        /// <summary>Alle Fähigkeitsplätze dieses Spielers sind belegt (dann gibt es die Checkbox).</summary>
        public bool SlotsFull(int playerIndex) =>
            IsSelectingFor(playerIndex) && FindPlayer(playerIndex)?.Abilities is AbilityManager m && m.FreeSlot() < 0;

        /// <summary>
        /// Checkbox „Volle Plätze: direkt Attribute" umgeschaltet: offene Fähigkeitenwahl sofort auf
        /// Attribute wechseln (an) bzw. von dort zurück zur Fähigkeitenwahl (aus).
        /// </summary>
        public void ApplyAttributePreference(int playerIndex, bool preferAttributes)
        {
            if (!IsSelectingFor(playerIndex)) return;
            _seat = _seats[playerIndex];
            int idx = preferAttributes
                ? CurrentOptions.FindIndex(o => o.Kind == OfferKind.AttributesInstead)
                : _current.Kind == PendingKind.AttributePick && _current.Saved != null
                    ? CurrentOptions.FindIndex(o => o.Kind == OfferKind.Back)
                    : -1;
            if (idx >= 0) SelectSkill(playerIndex, idx);
        }

        /// <summary>Vom UI aufgerufen, wenn ein Spieler eine seiner Optionen wählt.</summary>
        public void SelectSkill(int playerIndex, int optionIndex)
        {
            if (!IsSelectingFor(playerIndex)) return;
            var seat = _seats[playerIndex];
            if (optionIndex < 0 || optionIndex >= seat.Options.Count) return;
            _seat = seat;
            var offer  = seat.Options[optionIndex];
            var entry  = seat.Current;
            var player = FindPlayer(playerIndex);

            // Zu wenig Gold zum Neu-Würfeln: Auswahl bleibt unverändert stehen
            if (offer.Kind == OfferKind.Reroll &&
                (GameWorld.Instance?.Experience?.GetGold(playerIndex) ?? 0) < RerollCost(playerIndex))
                return;
            var mgr    = player?.Abilities;

            if (player != null) Apply(offer, entry, player, mgr);
            ShowNext(seat);
        }

        private void Apply(LevelUpOffer offer, Pending entry, Player player, AbilityManager mgr)
        {
            switch (offer.Kind)
            {
                case OfferKind.Attribute:
                    player.AddAttribute(offer.Attribute, offer.Attribute.PointsPerPick());
                    break;

                case OfferKind.UpgradeAbility:
                {
                    if (mgr == null) break;
                    int target = UpgradeTarget(offer.Ability);
                    // Bis eine Stufe vor dem Ziel aufwerten; das Ziel selbst ist eine Stufe oder die Meisterschaft
                    while (offer.Ability.Level < Mathf.Min(target, Ability.MaxLevel - 1)) mgr.Upgrade(offer.Ability);
                    if (target >= Ability.MaxLevel)
                        PushFront(new Pending { PlayerIndex = player.PlayerIndex, Kind = PendingKind.Mastery, Ability = offer.Ability });
                    break;
                }

                case OfferKind.LearnAbility:
                    if (mgr == null) break;
                    int free = mgr.FreeSlot();
                    if (free >= 0) mgr.Learn(offer.Ability, free, 1, 0);
                    else PushFront(new Pending
                    {
                        PlayerIndex = player.PlayerIndex, Kind = PendingKind.Replace, Ability = offer.Ability,
                        Saved = new List<LevelUpOffer>(CurrentOptions), SavedAttr = entry.SavedAttr,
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
                        SavedAttr = entry.SavedAttr,
                    });
                    break;

                case OfferKind.Reroll:
                {
                    var economy = GameWorld.Instance?.Experience;
                    int cost = RerollCost(player.PlayerIndex);
                    if (economy == null || !economy.SpendGold(player.PlayerIndex, cost)) break; // SelectSkill prüft vorher
                    _rerolls[player.PlayerIndex] = (_rerolls.TryGetValue(player.PlayerIndex, out int n) ? n : 0) + 1;
                    // Fähigkeitenwahl ganz neu; „Stattdessen Attribut" behält den Weg zurück
                    PushFront(new Pending
                    {
                        PlayerIndex = player.PlayerIndex, Kind = entry.Kind,
                        // Würfeln betrifft nur die gezeigte Seite: Attribute neu → Fähigkeiten bleiben, und umgekehrt
                        Saved     = entry.Kind == PendingKind.AttributePick ? entry.Saved : null,
                        SavedAttr = entry.Kind == PendingKind.AttributePick ? null : entry.SavedAttr,
                    });
                    break;
                }

                case OfferKind.Back:
                    // Zurück zu den ursprünglichen Angeboten (aus dem Ersetzen-Dialog)
                    PushFront(new Pending { PlayerIndex = player.PlayerIndex, Kind = PendingKind.AbilityPick, Saved = entry?.Saved, SavedAttr = entry?.SavedAttr });
                    break;
            }
        }

        /// <summary>Eine Aufwertung hebt um UpgradeSteps Stufen, höchstens bis zur Meisterschaft.</summary>
        private static int UpgradeTarget(Ability a) => Mathf.Min(a.Level + UpgradeSteps, Ability.MaxLevel);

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
