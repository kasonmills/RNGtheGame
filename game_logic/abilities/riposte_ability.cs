using GameLogic.Entities;
using GameLogic.Systems;

namespace GameLogic.Abilities
{
    /// <summary>
    /// Riposte (designed 2026-11-19, built 2026-12-04 - ability_rescale.md): when the player is
    /// hit while defending, a 25% → 60% chance to counter straight away with a normal attack on
    /// the attacker. The counter isn't a turn - the player keeps defending and their speed next
    /// round isn't changed by it. Uncommon. Placeholder numbers.
    /// </summary>
    public class RiposteAbility : Ability
    {
        // Level 1 / max values (ability_rescale.md - approved 2026-12-04; placeholders)
        public const int MinChance = 25, MaxChance = 60;  // % chance to counter

        /// <summary>XP each hit taken while defending - about 2 fights a level (tools/xp_estimate.py).</summary>
        public override int TriggerXP => 30;

        public RiposteAbility()
        {
            Name = "Riposte";
            Description = "While you defend, a blow that reaches you may be answered with one of your own.";
            IsPassive = true;
            Rarity = AbilityRarity.Uncommon;
            Cooldown = 0;
            TargetType = AbilityTarget.Self;
        }

        /// <summary>The chance (%) to counter.</summary>
        public override int GetPassiveBonusValue() => GetScaledValueInt(MinChance, MaxChance);

        /// <summary>Roll whether this hit is countered.</summary>
        public bool RollCounter(RNGManager rng) => rng.Roll(1, 100) <= GetPassiveBonusValue();

        public override string GetInfo()
        {
            return $"{Name} (Lv.{Level}/{MaxLevel}) [PASSIVE]\n" +
                   $"{Description}\n\n" +
                   $"Chance to counter when hit while defending: {GetPassiveBonusValue()}%\n" +
                   $"\nXP: {Experience}/{ExperienceToNextLevel}";
        }

        public override void Execute(Entity user, Entity target, RNGManager rng)
        {
            GameLog.Write($"{Name} is a passive ability - it is always active and cannot be manually used.");
        }
    }
}
