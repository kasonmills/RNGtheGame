using GameLogic.Entities;
using GameLogic.Systems;

namespace GameLogic.Abilities
{
    /// <summary>
    /// Second Chance (designed 2026-11-19, built 2026-12-04 - ability_rescale.md): when the
    /// player's attack misses, a 15% → 40% chance to roll it again. Common. Placeholder numbers.
    /// </summary>
    public class SecondChanceAbility : Ability
    {
        // Level 1 / max values (ability_rescale.md - approved 2026-12-04; placeholders)
        public const int MinChance = 15, MaxChance = 40;  // % chance a miss is rolled again

        /// <summary>XP each missed player attack - about 2 fights a level (tools/xp_estimate.py).</summary>
        public override int TriggerXP => 19;

        public SecondChanceAbility()
        {
            Name = "Second Chance";
            Description = "When your attack misses, you sometimes get to swing again.";
            IsPassive = true;
            Rarity = AbilityRarity.Common;
            Cooldown = 0;
            TargetType = AbilityTarget.Self;
        }

        /// <summary>The chance (%) a miss is rolled again.</summary>
        public override int GetPassiveBonusValue() => GetScaledValueInt(MinChance, MaxChance);

        /// <summary>Roll whether this miss gets a second chance.</summary>
        public bool RollReroll(RNGManager rng) => rng.Roll(1, 100) <= GetPassiveBonusValue();

        public override string GetInfo()
        {
            return $"{Name} (Lv.{Level}/{MaxLevel}) [PASSIVE]\n" +
                   $"{Description}\n\n" +
                   $"Chance to roll a miss again: {GetPassiveBonusValue()}%\n" +
                   $"\nXP: {Experience}/{ExperienceToNextLevel}";
        }

        public override void Execute(Entity user, Entity target, RNGManager rng)
        {
            GameLog.Write($"{Name} is a passive ability - it is always active and cannot be manually used.");
        }
    }
}
