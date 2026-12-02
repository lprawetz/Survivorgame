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
            if (_player.NearbyMerchant != null) return; // Aktiv-Taste gehört dem Händler

            var input = PlayerInputManager.Instance;
            if (input != null && input.IsActiveAbilityJustPressed(_player.PlayerIndex))
                UseAbility();
        }

        /// <summary>Legt ein Ausrüstungsteil an (ersetzt das Teil im selben Slot).</summary>
        public void EquipPiece(string setId, EquipmentSlot slot)
        {
            _worn[slot] = setId;
            RecalculateActiveSet();
            EmitSignal(SignalName.EquipmentChanged);
        }

        public void UnequipPiece(EquipmentSlot slot)
        {
            _worn.Remove(slot);
            RecalculateActiveSet();
            EmitSignal(SignalName.EquipmentChanged);
        }

        public bool IsWearing(string setId, EquipmentSlot slot) =>
            _worn.TryGetValue(slot, out var id) && id == setId;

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
                e.TakeDamage(35f * Power);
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
                e.ApplySlow(0.5f, 4f);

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
                e.TakeDamage(20f * Power);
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
