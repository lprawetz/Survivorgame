using Godot;

namespace SurvivorGame.Combat
{
    /// <summary>
    /// Verbindet die Skill-Auswahl (LevelUpSystem) mit dem Spieler, der gewählt hat.
    /// Jeder Spieler wählt separat, deshalb wirkt ein Skill nur auf diesen einen Spieler.
    /// </summary>
    public partial class UpgradeApplier : Node
    {
        public void ConnectTo(LevelUpSystem levelUpSystem)
        {
            levelUpSystem.SkillSelected += OnSkillSelected;
        }

        private void OnSkillSelected(int playerIndex, int skillTypeIndex, float value)
        {
            foreach (Node node in GetTree().GetNodesInGroup("player"))
            {
                if (node is Player player && player.PlayerIndex == playerIndex)
                {
                    ApplyToPlayer(player, player.AutoAttack, (SkillType)skillTypeIndex, value);
                    return;
                }
            }
        }

        private static void ApplyToPlayer(Player player, AutoAttack attack, SkillType type, float value)
        {
            switch (type)
            {
                case SkillType.DamageUp:
                    if (attack != null) attack.DamageMultiplier += value;
                    break;

                case SkillType.MagicDamageUp:
                    if (attack != null) attack.MagicDamageMultiplier += value;
                    break;

                case SkillType.SpeedUp:
                    player.ApplyStatModifier(moveSpeedPercent: value);
                    break;

                case SkillType.HpUp:
                    player.ApplyStatModifier(maxHpBonus: value);
                    break;

                case SkillType.HpRegen:
                    player.ApplyStatModifier(hpRegenBonus: value);
                    break;

                case SkillType.CritChance:
                    if (attack != null) attack.BonusCritChance += value;
                    break;

                case SkillType.AttackSpeed:
                    attack?.AddAttackSpeed(value);
                    break;

                case SkillType.AreaUp:
                    if (attack != null) attack.AreaMultiplier += value;
                    break;

                case SkillType.Multishot:
                    if (attack != null)
                        attack.ExtraProjectiles = Mathf.Min(AutoAttack.MaxExtraProjectiles, attack.ExtraProjectiles + (int)value);
                    break;
            }
        }
    }
}
