using GameLogic.Entities;
using GameLogic.Systems;

namespace GameLogic.Abilities
{
    /// <summary>
    /// Swift Tactics - Passive ability that increases the whole party's speed
    /// Level 1: +5% speed for the party
    /// Max level: +15% speed for the party (rescaled 2026-12-04)
    /// Percentage-based scaling - benefits everyone proportionally
    /// Party-wide since 2026-12-04, the player included (decided 2026-11-19)
    /// </summary>
    public class SwiftTacticsAbility : Ability
    {
        // Level 1 / max values (ability_rescale.md - approved 2026-12-04; placeholders)
        public const int MinBonus = 5, MaxBonus = 15;   // % speed, party-wide (was 2 → 50)

        /// <summary>XP each party turn (party-wide) - about 2 fights a level (decided 2026-12-04,
        /// tools/xp_estimate.py).</summary>
        public override int TriggerXP => 1;

        public SwiftTacticsAbility()
        {
            Name = "Swift Tactics";
            Description = "Your tactical expertise and battlefield coordination allow you and your companions to move and react faster in combat.";
            IsPassive = true;
            Rarity = AbilityRarity.Rare;  // Was Epic - stays Rare (decided 2026-11-24)

            // Passive abilities don't have cooldown or targeting
            Cooldown = 0;
            TargetType = AbilityTarget.AllAllies;
        }

        /// <summary>
        /// Get the party speed bonus percentage based on level
        /// Scales from 5% to 15% linearly
        /// </summary>
        public override int GetPassiveBonusValue()
        {
            // Linear scaling: 2% at level 1, 50% at max level
            return GetScaledValueInt(MinBonus, MaxBonus);
        }

        /// <summary>
        /// Get the actual speed multiplier (as a decimal)
        /// E.g., 25% bonus returns 1.25
        /// </summary>
        public double GetSpeedMultiplier()
        {
            int bonusPercent = GetPassiveBonusValue();
            return 1.0 + (bonusPercent / 100.0);
        }

        /// <summary>
        /// Calculate the speed bonus for a party member with given base speed
        /// Returns the bonus amount (not the total)
        /// </summary>
        public int GetSpeedBonus(int baseSpeed)
        {
            double multiplier = GetSpeedMultiplier();
            int boostedSpeed = (int)(baseSpeed * multiplier);
            return boostedSpeed - baseSpeed;
        }

        /// <summary>
        /// Called when Swift Tactics levels up - notify about speed increase
        /// </summary>
        protected override void OnLevelUp()
        {
            int newBonus = GetPassiveBonusValue();

            // Notify every 10 levels about progress
            if (Level % 10 == 0)
            {
                GameLog.Write($"Your tactical prowess improves! Party speed bonus is now {newBonus}%!");
            }
        }

        /// <summary>
        /// Get detailed info about Swift Tactics ability
        /// </summary>
        public override string GetInfo()
        {
            int bonus = GetPassiveBonusValue();
            int nextMilestone = ((Level / 10) + 1) * 10;
            if (nextMilestone > MaxLevel) nextMilestone = MaxLevel;

            string info = $"{Name} (Lv.{Level}/{MaxLevel}) [PASSIVE]\n" +
                         $"{Description}\n\n" +
                         $"Current Party Speed Bonus: +{bonus}%\n" +
                         $"Affects: You and all companions in your party\n" +
                         $"Does NOT affect: Player speed\n" +
                         $"Effect: The party acts earlier in turn order";

            if (Level < MaxLevel)
            {
                // Calculate bonus at next milestone
                Ability tempAbility = new SwiftTacticsAbility();
                tempAbility.Level = nextMilestone;
                int milestoneBonus = tempAbility.GetPassiveBonusValue();

                info += $"\n\nNext Milestone: Level {nextMilestone}\n" +
                       $"  Party speed bonus will be {milestoneBonus}%";
            }
            else
            {
                info += $"\n\nMax level reached! Party speed bonus at maximum ({bonus}%).";
            }

            // Show example speed values
            info += $"\n\nExample Speed Values (at {bonus}% bonus):";
            info += $"\n  Warrior (base 23) → {(int)(23 * GetSpeedMultiplier())}";
            info += $"\n  Healer (base 27) → {(int)(27 * GetSpeedMultiplier())}";
            info += $"\n  Ranger (base 38) → {(int)(38 * GetSpeedMultiplier())}";
            info += $"\n  Rogue (base 40) → {(int)(40 * GetSpeedMultiplier())}";

            info += $"\n\nXP: {Experience}/{ExperienceToNextLevel}";

            return info;
        }

        /// <summary>
        /// Passive abilities can't be executed in combat
        /// </summary>
        public override void Execute(Entity user, Entity target, RNGManager rng)
        {
            GameLog.Write($"{Name} is a passive ability providing a permanent +{GetPassiveBonusValue()}% speed bonus to the whole party.");
            GameLog.Write("It is always active and cannot be used in combat.");
        }
    }
}