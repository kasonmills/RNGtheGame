using GameLogic.Entities;
using GameLogic.Systems;

namespace GameLogic.Abilities
{
    /// <summary>
    /// Evasion - Passive ability that gives a chance to completely avoid damage
    /// Level 1: 7% chance to evade
    /// Max level: 20% chance to evade (rescaled 2026-12-04)
    /// Scales linearly between levels
    /// Does NOT work when defending (defending already reduces damage)
    /// </summary>
    public class EvasionAbility : Ability
    {
        // Level 1 / max values (ability_rescale.md - approved 2026-12-04; placeholders)
        public const int MinChance = 7, MaxChance = 20;   // % chance to dodge (was 1 → 60)

        /// <summary>XP each time the player is attacked - about 2 fights a level (decided 2026-12-04,
        /// tools/xp_estimate.py).</summary>
        public override int TriggerXP => 8;

        public EvasionAbility()
        {
            Name = "Evasion";
            Description = "Your reflexes and agility allow you to dodge incoming attacks, taking no damage. Does not work while defending.";
            IsPassive = true;
            Rarity = AbilityRarity.Rare;  // Was Epic - stays Rare (decided 2026-11-24)

            // Passive abilities don't have cooldown or targeting
            Cooldown = 0;
            TargetType = AbilityTarget.Self;
        }

        /// <summary>
        /// Get the evasion chance percentage based on level
        /// Scales linearly from 1% (level 1) to 60% (max level)
        /// </summary>
        public override int GetPassiveBonusValue()
        {
            // Linear scaling: 1 + ((Level - 1) * 59 / (MaxLevel - 1))
            return GetScaledValueInt(MinChance, MaxChance);
        }

        /// <summary>
        /// Check if an attack should be evaded
        /// Returns true if the attack is evaded (no damage taken)
        /// </summary>
        public bool ShouldEvade(RNGManager rng, bool isDefending)
        {
            // Evasion doesn't work while defending
            if (isDefending)
            {
                return false;
            }

            int evasionChance = GetPassiveBonusValue();
            int roll = rng.Roll(1, 100);

            return roll <= evasionChance;
        }

        /// <summary>
        /// Called when evasion levels up
        /// </summary>
        protected override void OnLevelUp()
        {
            int newChance = GetPassiveBonusValue();

            // Notify at milestone levels
            if (Level % 10 == 0)
            {
                GameLog.Write($"Your evasion has improved! Evasion chance is now {newChance}%!");
            }
        }

        /// <summary>
        /// Get detailed info about evasion ability
        /// </summary>
        public override string GetInfo()
        {
            int evasionChance = GetPassiveBonusValue();
            int nextLevelChance = Level < MaxLevel ? GetScaledValueInt(MinChance, MaxChance) + 1 : evasionChance;

            string info = $"{Name} (Lv.{Level}/{MaxLevel}) [PASSIVE]\n" +
                         $"{Description}\n\n" +
                         $"Current Evasion Chance: {evasionChance}%\n" +
                         $"When triggered: Take 0 damage instead of incoming damage\n" +
                         $"Restriction: Does not work while defending";

            if (Level < MaxLevel)
            {
                // Calculate approximate level for next 5% milestone
                int currentChance = evasionChance;
                int nextMilestone = ((currentChance / 5) + 1) * 5; // Round up to next multiple of 5
                if (nextMilestone > MaxChance) nextMilestone = MaxChance;

                // Calculate level needed for next milestone
                int levelsNeeded = nextMilestone - currentChance;
                double levelsPerPercent = (MaxLevel - 1) / (double)(MaxChance - MinChance);
                int approxLevelForMilestone = Level + (int)Math.Ceiling(levelsNeeded * levelsPerPercent);

                if (approxLevelForMilestone > MaxLevel) approxLevelForMilestone = MaxLevel;

                info += $"\n\nNext Milestone: {nextMilestone}% (around Level {approxLevelForMilestone})";
            }
            else
            {
                info += $"\n\nMax level reached! Evasion chance at maximum ({evasionChance}%).";
            }

            info += $"\n\nXP: {Experience}/{ExperienceToNextLevel}";

            return info;
        }

        /// <summary>
        /// Passive abilities can't be executed in combat
        /// </summary>
        public override void Execute(Entity user, Entity target, RNGManager rng)
        {
            GameLog.Write($"{Name} is a passive ability providing a {GetPassiveBonusValue()}% chance to evade incoming damage.");
            GameLog.Write("It is always active and cannot be used manually.");
            GameLog.Write("Note: Evasion does not work while defending.");
        }
    }
}