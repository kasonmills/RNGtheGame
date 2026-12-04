using GameLogic.Entities;
using GameLogic.Systems;

namespace GameLogic.Abilities
{
    /// <summary>
    /// Executioner - Passive ability that modifies critical hit mechanics
    /// Level 1: +3% crit chance, 1.8x crit multiplier
    /// Max level: +10% crit chance, 2.5x crit multiplier (rescaled 2026-12-04)
    /// Linear scaling between levels - a small bonus from level 1 (no drawback since 2026-12-04)
    /// Affects PLAYER ONLY, not companions
    /// </summary>
    public class ExecutionerAbility : Ability
    {
        // Level 1 / max values (ability_rescale.md - approved 2026-12-04; placeholders)
        // Starts with a small bonus, not a penalty (decided 2026-11-19; was -10% → +10%, 1.1x → 3.0x)
        public const int MinCritChance = 3, MaxCritChance = 10;            // % crit chance
        public const double MinCritMultiplier = 1.8, MaxCritMultiplier = 2.5; // replaces the normal 1.5x

        /// <summary>XP each player attack - about 2 fights a level (decided 2026-12-04,
        /// tools/xp_estimate.py).</summary>
        public override int TriggerXP => 4;

        public ExecutionerAbility()
        {
            Name = "Executioner";
            Description = "You've mastered the art of devastating critical strikes. Your critical hits deal massive damage, though perfecting this technique initially reduces your crit frequency.";
            IsPassive = true;
            Rarity = AbilityRarity.Legendary;

            // Passive abilities don't have cooldown or targeting
            Cooldown = 0;
            TargetType = AbilityTarget.Self;
        }

        /// <summary>
        /// Get the critical hit chance modifier based on level
        /// Scales from +3% to +10% linearly
        /// Always a bonus
        /// </summary>
        public int GetCritChanceModifier()
        {
            return GetScaledValueInt(MinCritChance, MaxCritChance);
        }

        /// <summary>
        /// Get the critical hit damage multiplier based on level
        /// Scales from 1.8x to 2.5x linearly
        /// Default game crit is 1.5x, this replaces it
        /// </summary>
        public double GetCritMultiplier()
        {
            return GetScaledValue(MinCritMultiplier, MaxCritMultiplier);
        }

        /// <summary>
        /// Get the passive bonus value for display purposes
        /// Returns the crit chance modifier percentage
        /// </summary>
        public override int GetPassiveBonusValue()
        {
            return GetCritChanceModifier();
        }

        /// <summary>
        /// Called when Executioner levels up - notify about improvements
        /// </summary>
        protected override void OnLevelUp()
        {
            int critChanceMod = GetCritChanceModifier();
            double critMultiplier = GetCritMultiplier();

            // Notify every 10 levels about progress
            if (Level % 10 == 0)
            {
                string chanceText = critChanceMod >= 0 ? $"+{critChanceMod}%" : $"{critChanceMod}%";
                GameLog.Write($"Your execution technique improves! Crit chance: {chanceText}, Crit multiplier: {critMultiplier:F2}x!");
            }
        }

        /// <summary>
        /// Get detailed info about Executioner ability
        /// </summary>
        public override string GetInfo()
        {
            int critChanceMod = GetCritChanceModifier();
            double critMultiplier = GetCritMultiplier();
            int nextMilestone = ((Level / 10) + 1) * 10;
            if (nextMilestone > MaxLevel) nextMilestone = MaxLevel;

            string chanceText = critChanceMod >= 0 ? $"+{critChanceMod}%" : $"{critChanceMod}%";
            string chanceDescription = critChanceMod >= 0 ? "Bonus" : "Penalty";

            string info = $"{Name} (Lv.{Level}/{MaxLevel}) [PASSIVE]\n" +
                         $"{Description}\n\n" +
                         $"Current Critical Hit Chance: {chanceText} ({chanceDescription})\n" +
                         $"Current Critical Multiplier: {critMultiplier:F2}x (Default: 1.5x)\n" +
                         $"Affects: Player only\n" +
                         $"Does NOT affect: Companions";

            if (Level < MaxLevel)
            {
                // Calculate values at next milestone
                Ability tempAbility = new ExecutionerAbility();
                tempAbility.Level = nextMilestone;
                int milestoneCritMod = ((ExecutionerAbility)tempAbility).GetCritChanceModifier();
                double milestoneCritMult = ((ExecutionerAbility)tempAbility).GetCritMultiplier();
                string milestoneChanceText = milestoneCritMod >= 0 ? $"+{milestoneCritMod}%" : $"{milestoneCritMod}%";

                info += $"\n\nNext Milestone: Level {nextMilestone}\n" +
                       $"  Crit chance: {milestoneChanceText}\n" +
                       $"  Crit multiplier: {milestoneCritMult:F2}x";
            }
            else
            {
                info += $"\n\nMax level reached! Critical strikes at maximum power!";
            }

            // Show example damage values
            info += $"\n\nExample Damage (base 50):";
            info += $"\n  Normal hit: 50 damage";
            info += $"\n  Critical hit: {(int)(50 * critMultiplier)} damage ({critMultiplier:F2}x)";
            info += $"\n  (Default crit would be: 75 damage [1.5x])";

            info += $"\n\nXP: {Experience}/{ExperienceToNextLevel}";

            return info;
        }

        /// <summary>
        /// Passive abilities can't be executed in combat
        /// </summary>
        public override void Execute(Entity user, Entity target, RNGManager rng)
        {
            int critChanceMod = GetCritChanceModifier();
            double critMultiplier = GetCritMultiplier();
            string chanceText = critChanceMod >= 0 ? $"+{critChanceMod}%" : $"{critChanceMod}%";

            GameLog.Write($"{Name} is a passive ability modifying critical hit mechanics.");
            GameLog.Write($"Current effects: {chanceText} crit chance, {critMultiplier:F2}x crit multiplier");
            GameLog.Write("It is always active and cannot be used in combat.");
        }
    }
}