using GameLogic.Entities;
using GameLogic.Systems;

namespace GameLogic.Abilities
{
    /// <summary>
    /// Rallying Cry - Passive ability that increases the whole party's attack damage
    /// Level 1: +5% party attack damage
    /// Max level: +15% party attack damage (rescaled 2026-12-04)
    /// Linear scaling between levels
    /// Party-wide since 2026-12-04, the player included (decided 2026-11-19)
    /// </summary>
    public class RallyingCryAbility : Ability
    {
        // Level 1 / max values (ability_rescale.md - approved 2026-12-04; placeholders)
        public const int MinBonus = 5, MaxBonus = 15;   // % damage, party-wide (was 5 → 90)

        /// <summary>XP each party attack (party-wide) - about 2 fights a level (decided 2026-12-04,
        /// tools/xp_estimate.py).</summary>
        public override int TriggerXP => 1;

        public RallyingCryAbility()
        {
            Name = "Rallying Cry";
            Description = "Your inspiring presence and battle cries embolden you and your companions, increasing the whole party's attack damage.";
            IsPassive = true;
            Rarity = AbilityRarity.Rare;

            // Passive abilities don't have cooldown or targeting
            Cooldown = 0;
            TargetType = AbilityTarget.AllAllies;
        }

        /// <summary>
        /// Get the party attack damage bonus percentage based on level
        /// Scales from 5% to 15% linearly
        /// </summary>
        public override int GetPassiveBonusValue()
        {
            // Linear scaling: 5% at level 1, 90% at max level
            return GetScaledValueInt(MinBonus, MaxBonus);
        }

        /// <summary>
        /// Get the actual damage multiplier (as a decimal)
        /// E.g., 25% bonus returns 1.25
        /// </summary>
        public double GetDamageMultiplier()
        {
            int bonusPercent = GetPassiveBonusValue();
            return 1.0 + (bonusPercent / 100.0);
        }

        /// <summary>
        /// Called when Rallying Cry levels up - notify about damage increase
        /// </summary>
        protected override void OnLevelUp()
        {
            int newBonus = GetPassiveBonusValue();

            // Notify every 10 levels about progress
            if (Level % 10 == 0)
            {
                GameLog.Write($"Your rallying cry grows stronger! Party attack bonus is now {newBonus}%!");
            }
        }

        /// <summary>
        /// Get detailed info about Rallying Cry ability
        /// </summary>
        public override string GetInfo()
        {
            int bonus = GetPassiveBonusValue();
            int nextMilestone = ((Level / 10) + 1) * 10;
            if (nextMilestone > MaxLevel) nextMilestone = MaxLevel;

            string info = $"{Name} (Lv.{Level}/{MaxLevel}) [PASSIVE]\n" +
                         $"{Description}\n\n" +
                         $"Current Party Attack Bonus: +{bonus}%\n" +
                         $"Affects: You and all companions in your party\n" +
                         $"Does NOT affect: Player damage";

            if (Level < MaxLevel)
            {
                int nextBonus = GetScaledValueInt(MinBonus, MaxBonus); // Calculate what it would be at next milestone
                // Calculate bonus at next milestone
                Ability tempAbility = new RallyingCryAbility();
                tempAbility.Level = nextMilestone;
                int milestoneBonus = tempAbility.GetPassiveBonusValue();

                info += $"\n\nNext Milestone: Level {nextMilestone}\n" +
                       $"  Party attack bonus will be {milestoneBonus}%";
            }
            else
            {
                info += $"\n\nMax level reached! Party attack bonus at maximum ({bonus}%).";
            }

            info += $"\n\nXP: {Experience}/{ExperienceToNextLevel}";

            return info;
        }

        /// <summary>
        /// Passive abilities can't be executed in combat
        /// </summary>
        public override void Execute(Entity user, Entity target, RNGManager rng)
        {
            GameLog.Write($"{Name} is a passive ability providing a permanent +{GetPassiveBonusValue()}% attack bonus to the whole party.");
            GameLog.Write("It is always active and cannot be used in combat.");
        }
    }
}