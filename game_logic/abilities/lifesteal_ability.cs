using System;
using GameLogic.Entities;
using GameLogic.Systems;

namespace GameLogic.Abilities
{
    /// <summary>
    /// Lifesteal (designed 2026-11-19, built 2026-12-04 - ability_rescale.md): the player heals
    /// 7% → 20% of the damage their hits deal, through the one heal path (Player.Heal - Hellfire
    /// blocks it). Rare. Placeholder numbers (designed 5% → 20%; 7% keeps the 1/3 rule).
    /// </summary>
    public class LifestealAbility : Ability
    {
        // Level 1 / max values (ability_rescale.md - approved 2026-12-04; placeholders)
        public const int MinPercent = 7, MaxPercent = 20;  // % of damage dealt healed

        /// <summary>XP each player hit that lands - about 2 fights a level (tools/xp_estimate.py).</summary>
        public override int TriggerXP => 5;

        public LifestealAbility()
        {
            Name = "Lifesteal";
            Description = "Every blow you land feeds a little of your foe's life back to you.";
            IsPassive = true;
            Rarity = AbilityRarity.Rare;
            Cooldown = 0;
            TargetType = AbilityTarget.Self;
        }

        /// <summary>The share (%) of damage dealt that is healed.</summary>
        public override int GetPassiveBonusValue() => GetScaledValueInt(MinPercent, MaxPercent);

        /// <summary>What a hit for this much damage heals, before healing bonuses (0 for no damage).</summary>
        public int GetHealFor(int damageDealt) =>
            damageDealt <= 0 ? 0 : Math.Max(1, (int)Math.Round(damageDealt * GetPassiveBonusValue() / 100.0));

        public override string GetInfo()
        {
            return $"{Name} (Lv.{Level}/{MaxLevel}) [PASSIVE]\n" +
                   $"{Description}\n\n" +
                   $"Heals: {GetPassiveBonusValue()}% of the damage you deal\n" +
                   $"\nXP: {Experience}/{ExperienceToNextLevel}";
        }

        public override void Execute(Entity user, Entity target, RNGManager rng)
        {
            GameLog.Write($"{Name} is a passive ability - it is always active and cannot be manually used.");
        }
    }
}
