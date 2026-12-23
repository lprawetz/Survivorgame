using Godot;
using System.Collections.Generic;
using SurvivorGame.Combat;

namespace SurvivorGame.Abilities
{
    /// <summary>
    /// Fähigkeiten eines Spielers (Kind-Node des Players, wird im Code angelegt).
    ///
    ///   - 3 Plätze. Zu Beginn liegt die charaktereigene Startattacke auf Platz 1 (Stufe 1).
    ///   - Pool: alle 7 Fähigkeiten des Charakters (Startattacke + 6). Beim Level-Up werden
    ///     daraus neue Fähigkeiten oder Aufwertungen angeboten (LevelUpSystem).
    ///   - Ersetzt eine neue Fähigkeit eine alte, übernimmt sie deren Stufe (kein Stufenverlust).
    ///   - Das Charakter-Merkmal (Trait) läuft immer mit.
    /// </summary>
    public partial class AbilityManager : Node
    {
        public const int SlotCount = 3;

        public new Player      Owner { get; private set; }
        public CharacterTrait  Trait { get; private set; }
        /// <summary>Effekte angelegter Unique-Gegenstände (verändern Startattacke, Ausweichen, Gegenschlag).</summary>
        public UniqueEffects   Uniques { get; private set; }
        public readonly Ability[] Slots = new Ability[SlotCount];
        public readonly List<Ability> Pool = new();

        [Signal] public delegate void AbilitiesChangedEventHandler();

        public void Setup(Player owner)
        {
            Owner = owner;
            Trait = CharacterTrait.Create(owner.CharacterId);
            Trait?.Attach(owner, this);
            Uniques = new UniqueEffects(this);

            Pool.AddRange(AbilityCatalog.CreatePool(owner.CharacterId, owner.WeaponId));
            if (Pool.Count > 0) Learn(Pool[0], 0, 1, 0);

            EnemyBase.Killed += OnEnemyKilled;
        }

        public override void _ExitTree()
        {
            EnemyBase.Killed -= OnEnemyKilled;
            Uniques?.Detach();
            foreach (var a in Slots) a?.Detach();
        }

        public override void _PhysicsProcess(double delta)
        {
            if (Owner == null || !IsInstanceValid(Owner)) return;
            float dt = (float)delta;
            Trait?.Update(dt);
            if (Owner.IsDead) return;
            if (Villages.Village.AllPlayersInside) return; // Rast im Dorf: keine Angriffe, Abklingzeiten ruhen
            foreach (var a in Slots) a?.Update(dt);
        }

        // ─── Werte für Fähigkeiten und Spieler ────────────────────────────

        public float DamageMultiplier
        {
            get
            {
                float bonus = Progression.SkillTreeHooks.DamageBonus(Owner) + Owner.Stats.UpDamage; // + Level-Up-Upgrades
                foreach (var a in Slots) if (a != null) bonus += a.DamageBonus;
                return (Trait?.DamageMultiplier ?? 1f) * (1f + bonus);
            }
        }

        public float CritChance => Mathf.Clamp(Owner.Stats.CritChance + (Trait?.CritBonus ?? 0f) + Owner.Tree.Get("g:crit"), 0f, 0.9f);

        public float DamageReductionBonus
        {
            get
            {
                float bonus = Trait?.DamageReductionBonus ?? 0f;
                foreach (var a in Slots) if (a != null) bonus += a.DamageReductionBonus;
                return bonus;
            }
        }

        public float MoveSpeedMultiplier => Trait?.MoveSpeedMultiplier ?? 1f;

        // ─── Verwaltung ───────────────────────────────────────────────────

        public bool Owns(Ability a) => System.Array.IndexOf(Slots, a) >= 0;
        public int  FreeSlot() => System.Array.IndexOf(Slots, null);

        /// <summary>Legt eine Fähigkeit auf einen Platz (die bisherige wird entfernt).</summary>
        public void Learn(Ability ability, int slot, int level, int mastery)
        {
            if (slot < 0 || slot >= SlotCount) return;
            Slots[slot]?.Detach();
            ability.Level   = Mathf.Clamp(level, 1, Ability.MaxLevel);
            ability.Mastery = mastery;
            Slots[slot] = ability;
            ability.Attach(Owner, this);
            EmitSignal(SignalName.AbilitiesChanged);
        }

        /// <summary>Spielstand: Plätze leeren und mit gespeicherten Fähigkeiten aus dem Pool belegen.</summary>
        public void RestoreSlots(IEnumerable<(int Slot, string Id, int Level, int Mastery)> entries)
        {
            for (int i = 0; i < SlotCount; i++)
            {
                Slots[i]?.Detach();
                Slots[i] = null;
            }
            foreach (var (slot, id, level, mastery) in entries)
            {
                var ability = Pool.Find(a => a.Id == id);
                if (ability == null || Owns(ability)) continue;
                Learn(ability, slot, level, mastery);
            }
            EmitSignal(SignalName.AbilitiesChanged);
        }

        public void Upgrade(Ability ability)
        {
            if (!Owns(ability) || ability.IsMaxed) return;
            ability.Level++;
            ability.Rebuild();
            EmitSignal(SignalName.AbilitiesChanged);
        }

        /// <summary>Nach Attributänderungen: dauerhafte Effekte (Auren usw.) neu aufbauen.</summary>
        public void Refresh()
        {
            foreach (var a in Slots) a?.Rebuild();
            EmitSignal(SignalName.AbilitiesChanged);
        }

        public void SetMastery(Ability ability, int variant)
        {
            if (!Owns(ability)) return;
            ability.Level   = Ability.MaxLevel;
            ability.Mastery = variant;
            ability.Rebuild();
            EmitSignal(SignalName.AbilitiesChanged);
        }

        // ─── Ereignisse weiterreichen ─────────────────────────────────────

        /// <summary>Vom Player vor dem Verrechnen von Schaden aufgerufen.</summary>
        public void ModifyIncomingDamage(ref float damage, EnemyBase attacker, out bool dodged)
        {
            dodged = false;
            foreach (var a in Slots)
            {
                if (a == null) continue;
                a.OnOwnerHit(ref damage, attacker, ref dodged);
                if (dodged) return;
            }
            if (damage > 0f) Uniques?.OnOwnerHit(attacker);
        }

        public void NotifyDamageDealt(float amount)
        {
            foreach (var a in Slots) a?.OnDamageDealt(amount);
        }

        private void OnEnemyKilled(EnemyBase enemy)
        {
            if (Owner == null || !IsInstanceValid(Owner)) return;
            Trait?.OnEnemyKilled(enemy);
            foreach (var a in Slots) a?.OnEnemyKilled(enemy);
        }
    }
}
