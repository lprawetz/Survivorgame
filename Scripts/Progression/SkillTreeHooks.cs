using Godot;
using SurvivorGame.Abilities;
using SurvivorGame.Combat;

namespace SurvivorGame.Progression
{
    /// <summary>
    /// Schlusssteine, die an Treffern oder am Schaden hängen. Die übrigen sitzen dort, wo sie
    /// wirken: Merkmale (CharacterTraits), Player (Tod abfangen, Quellherz), Feuerball (Funkenspalter).
    /// </summary>
    public static class SkillTreeHooks
    {
        public const float SturmschneideChance = 0.25f;
        public const float NachhallTime = 2f;

        /// <summary>Vor dem Verrechnen eines Fähigkeitstreffers (damage = endgültiger Schaden).</summary>
        public static void OnAbilityHit(Ability ability, Player owner, EnemyBase e, float damage, bool crit)
        {
            var tree = owner.Tree;

            // Vehyr – Todesmal: Krits markieren Champions und Bosse
            if (crit && (e.IsElite || e.IsBoss) && tree.Has("ks:todesmal"))
                e.ApplyVulnerability(1.25f, 5f);

            // Rusk – Erdrutsch: Würfe verlangsamen
            if (tree.Has("ks:erdrutsch") && ability.Id is "rusk_steinwurf" or "rusk_fels")
                e.ApplySlow(0.6f, 2f);

            // Vehyr – Sturmschneide: Krits springen über (direkter Treffer, keine Kette)
            if (crit && tree.Has("ks:sturmschneide") && GD.Randf() < SturmschneideChance)
            {
                var next = Targeting.Nearest(e.GlobalPosition, 180f, e);
                if (next != null)
                {
                    GameWorld.AddToWorld(owner, AbilityEffect.Ring(next.GlobalPosition, 22f, new Color(0.75f, 1f, 0.85f), 0.2f));
                    next.TakeHit(damage * 0.6f, ability.Element, owner, ability.Name);
                }
            }
        }

        /// <summary>Zusätzlicher Schadensbonus (additiv zu den Fähigkeitsboni).</summary>
        public static float DamageBonus(Player owner)
        {
            if (owner == null) return 0f;
            float bonus = 0f;
            if (owner.Shield > 0f && owner.Tree.Has("ks:kristallherz")) bonus += 0.25f;
            // Stamm – Nachhall: kurz nach dem Ausweichen mehr Schaden
            if (owner.Dodge != null && owner.Dodge.SinceDodge < NachhallTime) bonus += owner.Tree.Get("g:dodge_dmg");
            return bonus;
        }
    }
}
