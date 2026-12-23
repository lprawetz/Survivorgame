using Godot;
using System.Collections.Generic;
using SurvivorGame.Core;
using SurvivorGame.Equipment;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// Verwaltet die Ausrüstung eines Spielers: 8 Plätze (Kopf, Amulett, Brust, Gürtel, Hände,
    /// Füße, 2 Ringe) und den Rucksack. Jeder getragene Gegenstand gibt seine Werte (inkl.
    /// Aufwertung beim Schmied und Verzauberung). Sind alle 4 Set-Plätze mit demselben Set belegt,
    /// wird die Set-Fähigkeit frei. Als Kind-Node des Spielers einfügen.
    ///
    /// Die aktive Fähigkeit wird über die Aktiv-Taste des Spielers ausgelöst
    /// (außer ein Händler ist in Reichweite – dann öffnet die Taste den Laden).
    /// Willenskraft verstärkt die Fähigkeiten und verkürzt die Abklingzeit.
    /// Ein vollständiges Set wird im Spielstand als „entdeckt" gespeichert (Fortschrittsmenü).
    /// </summary>
    public partial class SetManager : Node
    {
        // Getragene Gegenstände je Platz (8 Plätze, Diablo-Stil) und Rucksack
        private readonly Dictionary<EquipSlot, ItemInstance> _worn = new();
        private readonly List<ItemInstance> _bag = new();

        private EquipmentSetData _activeSet;   // Vollständig getragenes Set (falls vorhanden)
        private float            _cooldownLeft;
        private Player           _player;

        public bool   HasActiveSet  => _activeSet != null;
        public float  CooldownLeft  => Mathf.Max(0f, _cooldownLeft);
        public string ActiveSetName => _activeSet?.DisplayName ?? "–";
        public EquipmentSetData ActiveSet => _activeSet;

        public IReadOnlyDictionary<EquipSlot, ItemInstance> Worn => _worn;
        public IReadOnlyList<ItemInstance> Bag => _bag;

        /// <summary>Getragene Set-Teile (nur die 4 Set-Plätze) als SetId je Platz – für HUD und Set-Anzeige.</summary>
        public Dictionary<EquipmentSlot, string> WornPieces
        {
            get
            {
                var d = new Dictionary<EquipmentSlot, string>();
                for (int i = 0; i < EquipmentSetData.SlotCount; i++)
                    if (_worn.TryGetValue((EquipSlot)i, out var it) && it.Def?.SetId is string set)
                        d[(EquipmentSlot)i] = set;
                return d;
            }
        }

        [Signal] public delegate void SetAbilityReadyEventHandler();
        [Signal] public delegate void SetAbilityUsedEventHandler(string abilityName);
        [Signal] public delegate void EquipmentChangedEventHandler();

        private float Power => _player?.Stats.AbilityPower ?? 1f;

        public override void _Ready()
        {
            _player = GetParent<Player>();
        }

        public override void _Process(double delta)
        {
            if (_cooldownLeft > 0f)
            {
                _cooldownLeft -= (float)delta;
                if (_cooldownLeft <= 0f)
                    EmitSignal(SignalName.SetAbilityReady);
            }

            if (_activeSet == null || _cooldownLeft > 0f || _player == null || _player.IsDead) return;
            if (_player.HasInteractionNearby) return; // Aktiv-Taste gehört Händler/Grab/Dorf
            if (Villages.Village.AllPlayersInside) return; // Rast im Dorf: keine Angriffe

            var input = PlayerInputManager.Instance;
            if (input != null && input.IsActiveAbilityJustPressed(_player.PlayerIndex))
                UseAbility();
        }

        // ─── Inventar ─────────────────────────────────────────────────────
        // Neue Gegenstände werden angelegt, wenn ein passender Platz frei ist, sonst wandern sie in
        // den Rucksack. Getragenes wird nie überschrieben: Anlegen tauscht das alte Teil in den Rucksack.

        /// <summary>Neuer Gegenstand (Kauf, Fund, Glücksspiel). True = direkt angelegt.</summary>
        public bool AddItem(ItemInstance item)
        {
            if (item == null || !item.IsValid) return false;
            foreach (var slot in EquipSlots.For(item.Def.Slot))
                if (!_worn.ContainsKey(slot))
                {
                    _worn[slot] = item;
                    Changed();
                    return true;
                }
            _bag.Add(item);
            Changed();
            return false;
        }

        /// <summary>Set-Teil (Händler). True = angelegt.</summary>
        public bool AddPiece(string setId, EquipmentSlot slot) => AddItem(new ItemInstance($"{setId}_{slot}"));

        /// <summary>Besitzt der Spieler dieses Set-Teil schon (getragen oder im Rucksack)?</summary>
        public bool Owns(string setId, EquipmentSlot slot) => OwnsDef($"{setId}_{slot}");

        public bool OwnsDef(string defId)
        {
            foreach (var it in _worn.Values) if (it.DefId == defId) return true;
            return _bag.Exists(it => it.DefId == defId);
        }

        /// <summary>
        /// Legt einen Gegenstand aus dem Rucksack an. target = gewünschter Platz (bei Ringen),
        /// sonst ein freier passender Platz bzw. der erste. Das bisherige Teil kommt an dieselbe Stelle im Rucksack.
        /// </summary>
        public void EquipFromBag(int bagIndex, EquipSlot? target = null)
        {
            if (bagIndex < 0 || bagIndex >= _bag.Count) return;
            var item  = _bag[bagIndex];
            var slots = EquipSlots.For(item.Def.Slot);
            EquipSlot slot = slots[0];
            if (target is EquipSlot t && System.Array.IndexOf(slots, t) >= 0) slot = t;
            else foreach (var s in slots) if (!_worn.ContainsKey(s)) { slot = s; break; }

            _bag.RemoveAt(bagIndex);
            if (_worn.TryGetValue(slot, out var old)) _bag.Insert(bagIndex, old);
            _worn[slot] = item;
            Changed();
        }

        /// <summary>Legt ein getragenes Teil ab (in den Rucksack).</summary>
        public void UnequipToBag(EquipSlot slot)
        {
            if (!_worn.Remove(slot, out var item)) return;
            _bag.Add(item);
            Changed();
        }

        public void UnequipToBag(EquipmentSlot slot) => UnequipToBag((EquipSlot)(int)slot);

        public bool IsWearing(string setId, EquipmentSlot slot) =>
            _worn.TryGetValue((EquipSlot)(int)slot, out var it) && it.Def?.SetId == setId;

        /// <summary>Wie viele Teile eines Sets werden gerade getragen?</summary>
        public int WornCountOf(string setId)
        {
            int n = 0;
            for (int i = 0; i < EquipmentSetData.SlotCount; i++)
                if (IsWearing(setId, (EquipmentSlot)i)) n++;
            return n;
        }

        /// <summary>Wie viele verschiedene Teile eines Sets besitzt der Spieler (getragen + Rucksack)?</summary>
        public int OwnedCountOf(string setId)
        {
            int n = 0;
            for (int i = 0; i < EquipmentSetData.SlotCount; i++)
                if (Owns(setId, (EquipmentSlot)i)) n++;
            return n;
        }

        /// <summary>Alle 4 Teile vorhanden, aber noch nicht alle angelegt?</summary>
        public bool CanEquipFullSet(string setId) =>
            OwnedCountOf(setId) == EquipmentSetData.SlotCount && WornCountOf(setId) < EquipmentSetData.SlotCount;

        /// <summary>Legt alle Teile eines Sets an (je Platz das am höchsten aufgewertete); bisher Getragenes wandert in den Rucksack.</summary>
        public void EquipFullSet(string setId)
        {
            if (!CanEquipFullSet(setId)) return;
            for (int i = 0; i < EquipmentSetData.SlotCount; i++)
            {
                var slot = (EquipmentSlot)i;
                if (IsWearing(setId, slot)) continue;
                string defId = $"{setId}_{slot}";
                int best = -1;
                for (int b = 0; b < _bag.Count; b++)
                    if (_bag[b].DefId == defId && (best < 0 || _bag[b].Upgrade > _bag[best].Upgrade)) best = b;
                if (best >= 0) EquipFromBag(best, (EquipSlot)i);
            }
        }

        /// <summary>Entfernt einen Gegenstand aus dem Rucksack (z. B. Verkauf).</summary>
        public bool RemoveFromBag(ItemInstance item)
        {
            bool removed = _bag.Remove(item);
            if (removed) Changed();
            return removed;
        }

        /// <summary>Gibt einen Gegenstand ab, egal ob angelegt oder im Rucksack (z. B. Fallenlassen).</summary>
        public bool Discard(ItemInstance item)
        {
            if (item == null) return false;
            foreach (var (slot, it) in _worn)
                if (it == item) { _worn.Remove(slot); Changed(); return true; }
            return RemoveFromBag(item);
        }

        /// <summary>Alle Gegenstände (getragen zuerst) – für Schmied und Verzauberer.</summary>
        public IEnumerable<ItemInstance> AllItems()
        {
            for (int i = 0; i < EquipSlots.Count; i++)
                if (_worn.TryGetValue((EquipSlot)i, out var it)) yield return it;
            foreach (var it in _bag) yield return it;
        }

        public bool IsWorn(ItemInstance item) => _worn.ContainsValue(item);

        /// <summary>Werte eines Gegenstands haben sich geändert (Schmied, Verzauberer).</summary>
        public void NotifyItemChanged() => Changed();

        private void Changed()
        {
            RecalculateActiveSet();
            EmitSignal(SignalName.EquipmentChanged);
        }

        // ─── Spielstand ───────────────────────────────────────────────────

        public Godot.Collections.Dictionary CaptureState()
        {
            var worn = new Godot.Collections.Dictionary();
            foreach (var (slot, it) in _worn) worn[((int)slot).ToString()] = it.Capture();
            var bag = new Godot.Collections.Array();
            foreach (var it in _bag) bag.Add(it.Capture());
            return new Godot.Collections.Dictionary { ["worn"] = worn, ["bag"] = bag };
        }

        public void RestoreState(Godot.Collections.Dictionary d)
        {
            _worn.Clear();
            _bag.Clear();
            foreach (var (key, value) in SessionSave.Dict(d, "worn"))
                if (int.TryParse(key.AsString(), out int slot) && slot >= 0 && slot < EquipSlots.Count &&
                    ItemInstance.FromDict(value.AsGodotDictionary()) is { } it)
                    _worn[(EquipSlot)slot] = it;
            foreach (var v in SessionSave.Arr(d, "bag"))
                if (ItemInstance.FromDict(v.AsGodotDictionary()) is { } it) _bag.Add(it);
            Changed();
        }

        /// <summary>Älterer Spielstand: nur Set-Teile als (Platz, SetId).</summary>
        public void RestoreLegacy(IEnumerable<(EquipmentSlot Slot, string SetId)> worn,
                                  IEnumerable<(EquipmentSlot Slot, string SetId)> bag)
        {
            _worn.Clear();
            _bag.Clear();
            foreach (var (slot, id) in worn)
                if (EquipmentSetDatabase.All.ContainsKey(id)) _worn[(EquipSlot)(int)slot] = new ItemInstance($"{id}_{slot}");
            foreach (var (slot, id) in bag)
                if (EquipmentSetDatabase.All.ContainsKey(id)) _bag.Add(new ItemInstance($"{id}_{slot}"));
            Changed();
        }

        // ─── Werte ────────────────────────────────────────────────────────

        // Aktuell auf den Spieler angewandte Gegenstandswerte (für den Abgleich beim Wechseln)
        private readonly Dictionary<Characters.StatAttribute, int> _appliedBonuses = new();

        /// <summary>Summe der Werte aller getragenen Gegenstände (inkl. Aufwertung und Verzauberung).</summary>
        public Dictionary<Characters.StatAttribute, int> WornBonuses()
        {
            var sum = new Dictionary<Characters.StatAttribute, int>();
            foreach (var it in _worn.Values)
                foreach (var b in it.Bonuses())
                {
                    sum.TryGetValue(b.Attribute, out int n);
                    sum[b.Attribute] = n + b.Amount;
                }
            return sum;
        }

        /// <summary>Gleicht die Attributboni des Spielers an die getragenen Teile an.</summary>
        private void ApplyItemBonuses()
        {
            if (_player == null) return;
            var target = WornBonuses();
            foreach (Characters.StatAttribute a in System.Enum.GetValues(typeof(Characters.StatAttribute)))
            {
                target.TryGetValue(a, out int want);
                _appliedBonuses.TryGetValue(a, out int have);
                if (want == have) continue;
                _player.ApplyItemBonus(a, want - have);
                _appliedBonuses[a] = want;
            }
        }

        private void RecalculateActiveSet()
        {
            ApplyItemBonuses();
            var previous = _activeSet;
            _activeSet = null;

            // Aktives Set: alle 4 Set-Plätze mit Teilen desselben Sets
            string first = null;
            bool   same  = true;
            for (int i = 0; i < EquipmentSetData.SlotCount && same; i++)
            {
                string id = _worn.TryGetValue((EquipSlot)i, out var it) ? it.Def?.SetId : null;
                if (id == null) same = false;
                else if (first == null) first = id;
                else if (id != first) same = false;
            }
            if (same && first != null && EquipmentSetDatabase.All.TryGetValue(first, out var data))
                _activeSet = data;

            if (_activeSet != null && _activeSet != previous)
            {
                _cooldownLeft = 0f;
                GetNodeOrNull<SaveSystem>("/root/SaveSystem")?.UnlockSet(_activeSet.Id);
                EmitSignal(SignalName.SetAbilityReady);
            }
        }

        private void UseAbility()
        {
            float cdr = _player.Stats.AbilityCooldownReduction;
            _cooldownLeft = _activeSet.Cooldown * (1f - cdr);
            EmitSignal(SignalName.SetAbilityUsed, _activeSet.DisplayName);

            switch (_activeSet.Ability)
            {
                case SetAbility.Erdspalte:          Erdspalte(220f);          break;
                case SetAbility.HeilendeFlut:       HeilendeFlut(0.3f, 300f); break;
                case SetAbility.Windstoss:          Windstoss(400f);          break;
                case SetAbility.Totenruf:           Totenruf(3);              break;
                case SetAbility.Feuersturm:         Feuersturm(350f);         break;
                case SetAbility.GoldeneGelegenheit: GoldeneGelegenheit(20f);  break;
            }
        }

        // ─── Fähigkeits-Effekte ───────────────────────────────────────────

        private IEnumerable<EnemyBase> EnemiesInRadius(Vector2 center, float radius)
        {
            float r2 = radius * radius;
            foreach (Node node in GetTree().GetNodesInGroup("enemy"))
                if (node is EnemyBase e && IsInstanceValid(e) && e.GlobalPosition.DistanceSquaredTo(center) <= r2)
                    yield return e;
        }

        // Steinpfeiler: Schaden + starker Rückstoß im Umkreis
        private void Erdspalte(float radius)
        {
            Vector2 origin = _player.GlobalPosition;
            foreach (var e in new List<EnemyBase>(EnemiesInRadius(origin, radius)))
            {
                Vector2 dir = (e.GlobalPosition - origin).Normalized();
                e.ApplyKnockback(dir * 700f);
                e.TakeHit(35f * Power, DamageElement.Earth, _player, ActiveSetName);
            }
            GameWorld.AddToWorld(this, AbilityEffect.Ring(origin, radius, new Color(0.65f, 0.5f, 0.3f), 0.35f));
        }

        // Heilt sich und Verbündete in Reichweite, verlangsamt Gegner
        private void HeilendeFlut(float healPct, float radius)
        {
            Vector2 origin = _player.GlobalPosition;
            foreach (Node node in GetTree().GetNodesInGroup("player"))
                if (node is Player p && !p.IsDead && p.GlobalPosition.DistanceTo(origin) <= radius)
                    p.Heal(p.MaxHp * healPct * Power);

            foreach (var e in EnemiesInRadius(origin, radius))
                { e.ApplySlow(0.5f, 4f); e.SetMarker(DamageElement.Water, 4f); }

            GameWorld.AddToWorld(this, AbilityEffect.Ring(origin, radius, new Color(0.3f, 0.7f, 1f), 0.5f));
        }

        // Rast als Windwirbel vorwärts und schleudert Gegner auf dem Weg weg
        private void Windstoss(float distance)
        {
            Vector2 dir = PlayerInputManager.Instance?.GetMovement(_player.PlayerIndex) ?? Vector2.Zero;
            if (dir == Vector2.Zero) dir = _player.LastMoveDirection;

            Vector2 start = _player.GlobalPosition;
            Vector2 end   = start + dir.Normalized() * distance;
            _player.StartDash(dir, distance, 0.3f);

            foreach (Node node in GetTree().GetNodesInGroup("enemy"))
            {
                if (node is not EnemyBase e) continue;
                Vector2 closest = Geometry2D.GetClosestPointToSegment(e.GlobalPosition, start, end);
                if (closest.DistanceTo(e.GlobalPosition) > 70f) continue;
                Vector2 away = (e.GlobalPosition - closest).Normalized();
                if (away == Vector2.Zero) away = dir.Orthogonal();
                e.ApplyKnockback(away * 600f + dir * 200f);
                e.TakeHit(20f * Power, DamageElement.Wind, _player, ActiveSetName);
            }
        }

        // Beschwört Schattengeister, die Gegner jagen
        private void Totenruf(int count)
        {
            for (int i = 0; i < count; i++)
            {
                var spirit = new SpiritMinion
                {
                    Damage         = 18f * Power,
                    Source         = _player,
                Label          = ActiveSetName,
                    GlobalPosition = _player.GlobalPosition + Vector2.FromAngle(Mathf.Tau * i / count) * 40f,
                };
                GameWorld.AddToWorld(this, spirit);
            }
        }

        // Expandierender Feuerring mit Brandschaden
        private void Feuersturm(float radius)
        {
            var ring = new FireRing
            {
                MaxRadius      = radius,
                Damage         = 30f * Power,
                BurnDps        = 6f * Power,
                Source         = _player,
                Label          = ActiveSetName,
                GlobalPosition = _player.GlobalPosition,
            };
            GameWorld.AddToWorld(this, ring);
        }

        // Doppeltes Gold für eine Weile und ein Händler erscheint in der Nähe
        private void GoldeneGelegenheit(float duration)
        {
            var xp = GetTree().GetFirstNodeInGroup("experience_system") as ExperienceSystem;
            xp?.SetGoldBoost(_player.PlayerIndex, 2f, duration);

            var spawner = GetTree().GetFirstNodeInGroup("merchant_spawner") as MerchantSpawner;
            spawner?.SpawnMerchantNear(_player.GlobalPosition, 160f);
        }
    }
}
