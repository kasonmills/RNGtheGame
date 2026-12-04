using System;
using GameLogic.Entities;
using GameLogic.Systems;

namespace GameLogic.Abilities.PlayerAbilities
{
    /// <summary>
    /// Gambler's Strike (designed 2026-11-19, built 2026-12-04 - ability_rescale.md): an attack on
    /// one enemy with a rolled damage multiplier - 0x / 0.5x / 1x / 1.5x / 2x / 3x. It averages
    /// about 1.1x at level 1, and levels shift the odds toward the top end (about 1.6x at the cap).
    /// The attack itself is a normal one (hit roll, crits, defense) - the combat manager runs it
    /// and applies the multiplier. Placeholder numbers, to retune after playtesting.
    /// </summary>
    public class GamblersStrikeAbility : Ability
    {
        /// <summary>The multipliers that can come up.</summary>
        public static readonly double[] Multipliers = { 0.0, 0.5, 1.0, 1.5, 2.0, 3.0 };

        /// <summary>The odds (out of 100) of each multiplier at level 1 - about 1.13x on average.</summary>
        private static readonly double[] Level1Weights = { 15, 20, 25, 20, 12, 8 };

        /// <summary>The odds (out of 100) at the cap - about 1.63x on average.</summary>
        private static readonly double[] MaxLevelWeights = { 5, 10, 20, 25, 20, 20 };

        public GamblersStrikeAbility()
        {
            Name = "Gambler's Strike";
            Description = "Bet everything on one swing - it might do nothing, or three times the damage.";
            TargetType = AbilityTarget.SingleEnemy;
            Rarity = AbilityRarity.Uncommon;
            Cooldown = 3;
        }

        /// <summary>The odds (out of 100) of each multiplier at this level - level 1's moving
        /// evenly to the cap's.</summary>
        public double[] GetWeights()
        {
            var weights = new double[Multipliers.Length];
            for (int i = 0; i < weights.Length; i++)
            {
                weights[i] = GetScaledValue(Level1Weights[i], MaxLevelWeights[i]);
            }
            return weights;
        }

        /// <summary>The average multiplier at this level.</summary>
        public double GetAverageMultiplier()
        {
            var weights = GetWeights();
            double total = 0, sum = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                total += weights[i];
                sum += weights[i] * Multipliers[i];
            }
            return sum / total;
        }

        /// <summary>Roll this swing's multiplier.</summary>
        public double RollMultiplier(RNGManager rng)
        {
            var weights = GetWeights();
            double total = 0;
            foreach (var w in weights) total += w;

            double roll = rng.Roll(1, 1000) / 1000.0 * total;
            double running = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                running += weights[i];
                if (roll <= running) return Multipliers[i];
            }
            return Multipliers[Multipliers.Length - 1];
        }

        /// <summary>
        /// Used in combat: starts the cooldown, earns the active-use XP and rolls the multiplier
        /// (the combat manager then runs the attack with it).
        /// </summary>
        public double Use(RNGManager rng)
        {
            CurrentCooldown = GetEffectiveCooldown();
            GainCombatExperience();
            return RollMultiplier(rng);
        }

        /// <summary>
        /// Outside the combat manager there is no attack to run - only the roll is reported.
        /// </summary>
        public override void Execute(Entity user, Entity target, RNGManager rng)
        {
            double multiplier = Use(rng);
            GameLog.Write($"{user.Name}'s gamble comes up {multiplier:0.#}x!");
        }

        public override string GetInfo()
        {
            int effectiveCooldown = GetEffectiveCooldown();
            return $"{Name} (Lv.{Level}/{MaxLevel}) (Cooldown: {effectiveCooldown} turns)\n" +
                   $"{Description}\n" +
                   $"Damage: 0x to 3x, about {GetAverageMultiplier():0.00}x on average\n" +
                   $"\nXP: {Experience}/{ExperienceToNextLevel}";
        }
    }
}
