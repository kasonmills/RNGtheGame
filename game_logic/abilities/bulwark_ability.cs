using GameLogic.Entities;
using GameLogic.Systems;

namespace GameLogic.Abilities
{
    /// <summary>
    /// Bulwark (the user's idea, designed 2026-11-19; built 2026-12-04 - ability_rescale.md):
    /// the whole party - the player and every companion - takes 8% → 25% less damage, all fight.
    /// It multiplies with armor, Defend and Defense Boost (each applies to what's left) and the
    /// total reduction is still capped at 75%. Like Defend, a piercing hit doesn't skip it.
    /// Legendary. Placeholder name and numbers (designed 10% → 60%, set to 8% → 25% 2026-12-04).
    /// </summary>
    public class BulwarkAbility : Ability
    {
        // Level 1 / max values (ability_rescale.md - approved 2026-12-04; placeholders)
        public const int MinReduction = 8, MaxReduction = 25;  // % less damage, party-wide

        /// <summary>XP each hit on the party - about 2 fights a level (tools/xp_estimate.py).</summary>
        public override int TriggerXP => 2;

        public BulwarkAbility()
        {
            Name = "Bulwark";
            Description = "You hold the line for everyone - the whole party takes less damage.";
            IsPassive = true;
            Rarity = AbilityRarity.Legendary;
            Cooldown = 0;
            TargetType = AbilityTarget.Self;
        }

        /// <summary>How much less damage (%) the party takes.</summary>
        public override int GetPassiveBonusValue() => GetScaledValueInt(MinReduction, MaxReduction);

        /// <summary>What a hit on a party member is multiplied by (0.92 at level 1).</summary>
        public double GetDamageMultiplier() => 1.0 - GetPassiveBonusValue() / 100.0;

        public override string GetInfo()
        {
            return $"{Name} (Lv.{Level}/{MaxLevel}) [PASSIVE]\n" +
                   $"{Description}\n\n" +
                   $"The party takes {GetPassiveBonusValue()}% less damage (all damage cuts together stop at 75%)\n" +
                   $"Affects: You and all companions in your party\n" +
                   $"\nXP: {Experience}/{ExperienceToNextLevel}";
        }

        public override void Execute(Entity user, Entity target, RNGManager rng)
        {
            GameLog.Write($"{Name} is a passive ability - it is always active and cannot be manually used.");
        }
    }
}
