using Godot;
using System.Collections.Generic;
using SurvivorGame.Abilities;
using SurvivorGame.Characters;

namespace SurvivorGame.Combat
{
    public enum OfferKind { LearnAbility, UpgradeAbility, MasteryChoice, ReplaceSlot, Upgrade, Back, UpgradesInstead, Reroll }

    /// <summary>Eine Karte in der Level-Up-Auswahl.</summary>
    public class LevelUpOffer
    {
        public OfferKind     Kind;
        public string        Tag;          // z. B. „NEU", „Stufe 2 → 3", „Selten"
        public string        Title;
        public string        Description;
        public string        Summary;      // Was die Fähigkeit grundsätzlich macht (Karte zeigt es immer an)
        public Ability       Ability;
        public int           Slot    = -1;
        public int           Variant;      // Meisterschaft 1/2
        public UpgradeStat   Stat;         // Upgrade-Karte: welcher Wert
        public UpgradeGrade  Grade;        // Upgrade-Karte: Seltenheitsgrad
    }

    /// <summary>
    /// Verwaltet die Auswahl beim Level-Up.
    ///
    /// Jede Stufe steigert die Attribute fest nach der Gewichtung des Charakters
    /// (LevelUpgrades.AttributePointsAt). Gewählt wird abwechselnd:
    ///   - gerade Stufe   → Fähigkeit: neue lernen (freier Platz) bzw. eine alte ersetzen,
    ///                      oder eine vorhandene aufwerten. Bei vollen Plätzen ist immer
    ///                      mindestens eine Aufwertung dabei (sofern möglich).
    ///   - ungerade Stufe → Upgrade: Schaden, Fläche, Abklingzeit, Geschwindigkeit oder Geschosse,
    ///                      je Karte in einem ausgewürfelten Grad (normal, magisch, selten, heilig).
    ///
    /// Jeder Spieler hat eine eigene Warteschlange; alle wählen gleichzeitig.
    ///
    /// Eine Aufwertung hebt eine Fähigkeit um UpgradeSteps (2) Stufen; erreicht sie dabei Stufe 8,
    /// folgt direkt die Meisterschaftswahl.
    ///
    /// Ersetzen: Die neue Fähigkeit übernimmt Stufe und – falls vorhanden – den Rang der
    /// Meisterschaft der alten (die Variante wird dann neu gewählt). Stufe 7 → 8 öffnet die
    /// Meisterschaftswahl (eine von zwei Varianten).
    ///
    /// Checkbox „Volle Plätze: Upgrades direkt zeigen" (pro Spieler, Core.GameplaySettings): Sind alle
    /// Plätze belegt, zeigt eine Fähigkeitenwahl gleich die Upgrades (wie „Stattdessen Upgrade
    /// wählen"); „Doch Fähigkeit wählen" führt zurück.
    /// </summary>
    public partial class LevelUpSystem : Node
    {
        /// <summary>Neue Optionen für einen Spieler liegen bereit (UI zeigt sie an).</summary>
        [Signal] public delegate void SkillOptionsReadyEventHandler(int playerIndex);
        /// <summary>Dieser Spieler hat alle seine Auswahlen getroffen (andere wählen evtl. noch).</summary>
        [Signal] public delegate void PlayerDoneEventHandler(int playerIndex);
        /// <summary>Alle Warteschlangen leer – Spiel kann weiterlaufen.</summary>
        [Signal] public delegate void SelectionFinishedEventHandler();

        private enum PendingKind { AbilityPick, UpgradePick, Mastery, Replace }

        private class Pending
        {
            public int                PlayerIndex;
            public PendingKind        Kind;
            public Ability            Ability;     // Meisterschaft / zu lernende Fähigkeit beim Ersetzen
            public List<LevelUpOffer> Saved;       // Angebote, zu denen „Zurück" führt
            public List<LevelUpOffer> SavedUp;     // einmal gewürfelte Upgrade-Karten dieses Level-Ups (bleiben beim Hin- und Herwechseln)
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
            var kind = newLevel % 2 == 0 ? PendingKind.AbilityPick : PendingKind.UpgradePick;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p)
                {
                    GrantLevelAttributes(p, newLevel);
                    SeatFor(p.PlayerIndex).Queue.Add(new Pending { PlayerIndex = p.PlayerIndex, Kind = kind });
                }
            foreach (var s in new List<Seat>(_seats.Values))
                if (s.Current == null) ShowNext(s);
        }

        /// <summary>Feste Attributpunkte dieser Stufe (nach Gewichtung des Charakters) vergeben und kurz anzeigen.</summary>
        private static void GrantLevelAttributes(Player p, int level)
        {
            var gained = new List<string>();
            foreach (StatAttribute a in System.Enum.GetValues(typeof(StatAttribute)))
            {
                int add = LevelUpgrades.AttributePointsAt(p.Data, a, level) - LevelUpgrades.AttributePointsAt(p.Data, a, level - 1);
                if (add <= 0) continue;
                p.AddAttribute(a, add);
                gained.Add($"{a.ToGerman()} +{add}");
            }
            if (gained.Count > 0)
                FloatingText.Spawn(p, p.GlobalPosition + new Vector2(0f, -70f), string.Join("  ", gained), new Color(0.75f, 0.9f, 1f));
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
        /// werden auf ihren Ursprung zurückgeführt: Ersetzen bzw. „Stattdessen Upgrade" →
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
                    PendingKind.Mastery     => "mastery",
                    PendingKind.UpgradePick => p.Saved != null ? "ability" : "attribute",
                    _                       => "ability",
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
                    case "attribute": entry.Kind = PendingKind.UpgradePick; break;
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
            if (entry.Kind is not (PendingKind.AbilityPick or PendingKind.UpgradePick)) return;
            if (!CurrentOptions.Exists(o => o.Kind is OfferKind.LearnAbility or OfferKind.UpgradeAbility or OfferKind.Upgrade)) return;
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
                    if (CurrentOptions.Count == 0) { BuildUpgradeOffers(player); break; } // nichts mehr zu lernen

                    // Checkbox „Volle Plätze: Upgrades direkt zeigen" – wie „Stattdessen Upgrade wählen",
                    // die Fähigkeitenwahl bleibt über „Doch Fähigkeit wählen" erreichbar
                    if (mgr != null && mgr.FreeSlot() < 0 && Core.GameplaySettings.GetLevelUpAttributes(player.PlayerIndex))
                    {
                        entry.Kind  = PendingKind.UpgradePick;
                        entry.Saved = new List<LevelUpOffer>(CurrentOptions);
                        CurrentOptions.Clear();
                        CachedUpgradeOffers(player, entry);
                        CurrentOptions.Add(new LevelUpOffer { Kind = OfferKind.Back, Title = "Doch Fähigkeit wählen", Description = "Die Fähigkeiten dieses Level-Ups anzeigen." });
                    }
                    break;

                case PendingKind.UpgradePick:
                    // Saved != null: kam per „Stattdessen Upgrade" aus der Fähigkeitenwahl
                    // → plus „Zurück" zur Fähigkeitenwahl
                    if (entry.Saved != null) CachedUpgradeOffers(player, entry);
                    else                     BuildUpgradeOffers(player);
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

            // Volle Plätze: per Button stattdessen ein Upgrade wählen können
            if (full)
                CurrentOptions.Add(new LevelUpOffer
                {
                    Kind = OfferKind.UpgradesInstead, Title = "Stattdessen Upgrade wählen",
                    Description = "3 Upgrades (Schaden, Fläche, Abklingzeit, Tempo, Geschosse) zur Auswahl",
                });
        }

        /// <summary>
        /// Upgrade-Karten, die beim Wechsel zwischen Fähigkeiten und Upgrades gleich bleiben:
        /// beim ersten Mal würfeln und am Level-Up merken, danach wiederverwenden.
        /// </summary>
        private void CachedUpgradeOffers(Player player, Pending entry)
        {
            if (entry.SavedUp != null)
            {
                Title = "Upgrade wählen";
                CurrentOptions.AddRange(entry.SavedUp);
                return;
            }
            int start = CurrentOptions.Count;
            BuildUpgradeOffers(player);
            entry.SavedUp = CurrentOptions.GetRange(start, CurrentOptions.Count - start);
        }

        /// <summary>
        /// Drei verschiedene Upgrades, jedes in einem eigenen ausgewürfelten Grad. Geschosse gibt es
        /// nur ab „selten“ und seltener als die übrigen Werte.
        /// </summary>
        private void BuildUpgradeOffers(Player player)
        {
            Title = "Upgrade wählen";
            int level = GameWorld.Instance?.Experience?.Level ?? 1;
            var used = new List<UpgradeStat>();
            for (int i = 0; i < 3; i++)
            {
                var grade = LevelUpgrades.RollGrade(level, _rng);
                var pool = new List<UpgradeStat>();
                foreach (var s in LevelUpgrades.All)
                    if (!used.Contains(s) && LevelUpgrades.Available(s, grade, player.Stats)) pool.Add(s);
                if (pool.Count == 0) break;

                int total = 0;
                foreach (var s in pool) total += LevelUpgrades.Weight(s);
                int roll = _rng.RandiRange(0, total - 1);
                var stat = pool[^1];
                foreach (var s in pool)
                {
                    roll -= LevelUpgrades.Weight(s);
                    if (roll < 0) { stat = s; break; }
                }
                used.Add(stat);
                CurrentOptions.Add(new LevelUpOffer
                {
                    Kind = OfferKind.Upgrade, Stat = stat, Grade = grade, Tag = LevelUpgrades.GradeName(grade),
                    Title = LevelUpgrades.Title(stat, grade),
                    Description = LevelUpgrades.Describe(stat, grade, player.Stats),
                });
            }
        }

        // ─── Auswahl ──────────────────────────────────────────────────────

        /// <summary>Alle Fähigkeitsplätze dieses Spielers sind belegt (dann gibt es die Checkbox).</summary>
        public bool SlotsFull(int playerIndex) =>
            IsSelectingFor(playerIndex) && FindPlayer(playerIndex)?.Abilities is AbilityManager m && m.FreeSlot() < 0;

        /// <summary>
        /// Checkbox „Volle Plätze: Upgrades direkt zeigen" umgeschaltet: offene Fähigkeitenwahl sofort auf
        /// Upgrades wechseln (an) bzw. von dort zurück zur Fähigkeitenwahl (aus).
        /// </summary>
        public void ApplyUpgradePreference(int playerIndex, bool preferUpgrades)
        {
            if (!IsSelectingFor(playerIndex)) return;
            _seat = _seats[playerIndex];
            int idx = preferUpgrades
                ? CurrentOptions.FindIndex(o => o.Kind == OfferKind.UpgradesInstead)
                : _current.Kind == PendingKind.UpgradePick && _current.Saved != null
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
                case OfferKind.Upgrade:
                    player.AddUpgrade(offer.Stat, LevelUpgrades.Value(offer.Stat, offer.Grade));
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
                        Saved = new List<LevelUpOffer>(CurrentOptions), SavedUp = entry.SavedUp,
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

                case OfferKind.UpgradesInstead:
                    PushFront(new Pending
                    {
                        PlayerIndex = player.PlayerIndex, Kind = PendingKind.UpgradePick,
                        Saved = new List<LevelUpOffer>(CurrentOptions), // für „Zurück"
                        SavedUp = entry.SavedUp,
                    });
                    break;

                case OfferKind.Reroll:
                {
                    var economy = GameWorld.Instance?.Experience;
                    int cost = RerollCost(player.PlayerIndex);
                    if (economy == null || !economy.SpendGold(player.PlayerIndex, cost)) break; // SelectSkill prüft vorher
                    _rerolls[player.PlayerIndex] = (_rerolls.TryGetValue(player.PlayerIndex, out int n) ? n : 0) + 1;
                    // Fähigkeitenwahl ganz neu; „Stattdessen Upgrade" behält den Weg zurück
                    PushFront(new Pending
                    {
                        PlayerIndex = player.PlayerIndex, Kind = entry.Kind,
                        // Würfeln betrifft nur die gezeigte Seite: Upgrades neu → Fähigkeiten bleiben, und umgekehrt
                        Saved     = entry.Kind == PendingKind.UpgradePick ? entry.Saved : null,
                        SavedUp = entry.Kind == PendingKind.UpgradePick ? null : entry.SavedUp,
                    });
                    break;
                }

                case OfferKind.Back:
                    // Zurück zu den ursprünglichen Angeboten (aus dem Ersetzen-Dialog)
                    PushFront(new Pending { PlayerIndex = player.PlayerIndex, Kind = PendingKind.AbilityPick, Saved = entry?.Saved, SavedUp = entry?.SavedUp });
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
