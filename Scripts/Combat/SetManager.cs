using Godot;
using System.Collections.Generic;
using SurvivorGame.Core;
using SurvivorGame.Equipment;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// Verwaltet getragene Ausrüstungsteile eines Spielers und schaltet bei vollständigem
    /// Set die aktive Fähigkeit frei. Als Kind-Node des Spielers einfügen.
    ///
    /// Die aktive Fähigkeit wird über die Aktiv-Taste des Spielers ausgelöst
    /// (außer ein Händler ist in Reichweite – dann öffnet die Taste den Laden).
    /// Willenskraft verstärkt die Fähigkeiten und verkürzt die Abklingzeit.
    /// Ein vollständiges Set wird im Spielstand als „entdeckt" gespeichert (Fortschrittsmenü).
    /// </summary>
    public partial class SetManager : Node
    {
        // Getragene Teile je Slot (pro Slot genau ein Teil)
        private readonly Dictionary<EquipmentSlot, string> _worn = new();

        private EquipmentSetData _activeSet;   // Vollständig getragenes Set (falls vorhanden)
        private float            _cooldownLeft;
        private Player           _player;

        public bool   HasActiveSet  => _activeSet != null;
        public float  CooldownLeft  => Mathf.Max(0f, _cooldownLeft);
        public string ActiveSetName => _activeSet?.DisplayName ?? "–";
        public EquipmentSetData ActiveSet => _activeSet;
        public IReadOnlyDictionary<EquipmentSlot, string> WornPieces => _worn;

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
            if (_player.HasInteractionNearby) return; // Aktiv-Taste gehört Händler/Grab

            var input = PlayerInputManager.Instance;
            if (input != null && input.IsActiveAbilityJustPressed(_player.PlayerIndex))
                UseAbility();
        }

        // ─── Inventar ─────────────────────────────────────────────────────
        // Gekaufte Teile landen im Inventar und werden nur angelegt, wenn der Slot frei ist.
        // Getragene Teile werden nie überschrieben: Wechseln tauscht das alte Teil ins Inventar.

        public readonly struct Piece
        {
            public string        SetId { get; }
            public EquipmentSlot Slot  { get; }
            public Piece(string setId, EquipmentSlot slot) { SetId = setId; Slot = slot; }

            public string SetName => EquipmentSetDatabase.All.TryGetValue(SetId, out var d) ? d.DisplayName : SetId;
            public string Describe() => $"{EquipmentSetData.SlotName(Slot)} – {SetName}";
        }

        private readonly List<Piece> _bag = new();
        public IReadOnlyList<Piece> Bag => _bag;

        /// <summary>Besitzt der Spieler dieses Teil schon (getragen oder im Inventar)?</summary>
        public bool Owns(string setId, EquipmentSlot slot) =>
            IsWearing(setId, slot) || _bag.Exists(p => p.SetId == setId && p.Slot == slot);

        /// <summary>Neues Teil (Kauf): bei freiem Slot direkt anlegen, sonst ins Inventar. True = angelegt.</summary>
        public bool AddPiece(string setId, EquipmentSlot slot)
        {
            if (!_worn.ContainsKey(slot))
            {
                EquipPiece(setId, slot);
                return true;
            }
            _bag.Add(new Piece(setId, slot));
            EmitSignal(SignalName.EquipmentChanged);
            return false;
        }

        /// <summary>Legt ein Teil aus dem Inventar an; ein getragenes Teil im Slot wandert ins Inventar.</summary>
        public void EquipFromBag(int bagIndex)
        {
            if (bagIndex < 0 || bagIndex >= _bag.Count) return;
            var piece = _bag[bagIndex];
            _bag.RemoveAt(bagIndex);
            if (_worn.TryGetValue(piece.Slot, out var old))
                _bag.Insert(bagIndex, new Piece(old, piece.Slot));
            EquipPiece(piece.SetId, piece.Slot);
        }

        /// <summary>Index eines Teils im Inventar, -1 wenn nicht vorhanden.</summary>
        public int BagIndexOf(string setId, EquipmentSlot slot) =>
            _bag.FindIndex(p => p.SetId == setId && p.Slot == slot);

        /// <summary>Wie viele verschiedene Teile eines Sets besitzt der Spieler (getragen + Inventar)?</summary>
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

        /// <summary>Legt alle Teile eines vollständig besessenen Sets an; bisher getragene Teile wandern ins Inventar.</summary>
        public void EquipFullSet(string setId)
        {
            if (!CanEquipFullSet(setId)) return;
            for (int i = 0; i < EquipmentSetData.SlotCount; i++)
            {
                var slot = (EquipmentSlot)i;
                if (IsWearing(setId, slot)) continue;
                int index = BagIndexOf(setId, slot);
                if (index >= 0) EquipFromBag(index);
            }
        }

        /// <summary>Legt ein getragenes Teil ab (ins Inventar).</summary>
        public void UnequipToBag(EquipmentSlot slot)
        {
            if (!_worn.TryGetValue(slot, out var id)) return;
            _bag.Add(new Piece(id, slot));
            UnequipPiece(slot);
        }

        /// <summary>Legt ein Ausrüstungsteil an (ersetzt das Teil im selben Slot).</summary>
        private void EquipPiece(string setId, EquipmentSlot slot)
        {
            _worn[slot] = setId;
            RecalculateActiveSet();
            EmitSignal(SignalName.EquipmentChanged);
        }

        private void UnequipPiece(EquipmentSlot slot)
        {
            _worn.Remove(slot);
            RecalculateActiveSet();
            EmitSignal(SignalName.EquipmentChanged);
        }

        public bool IsWearing(string setId, EquipmentSlot slot) =>
            _worn.TryGetValue(slot, out var id) && id == setId;

        /// <summary>Wie viele Teile eines Sets werden gerade getragen?</summary>
        public int WornCountOf(string setId)
        {
            int n = 0;
            foreach (var id in _worn.Values) if (id == setId) n++;
            return n;
        }

        private void RecalculateActiveSet()
        {
            var previous = _activeSet;
            _activeSet = null;

            if (_worn.Count == EquipmentSetData.SlotCount)
            {
                string first = null;
                bool   same  = true;
                foreach (var id in _worn.Values)
                {
                    first ??= id;
                    if (id != first) { same = false; break; }
                }
                if (same && first != null && EquipmentSetDatabase.All.TryGetValue(first, out var data))
                    _activeSet = data;
            }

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
                e.TakeHit(35f * Power, DamageElement.Earth, _player);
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
                e.TakeHit(20f * Power, DamageElement.Wind, _player);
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
