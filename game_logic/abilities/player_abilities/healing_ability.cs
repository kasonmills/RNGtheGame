using System;
using GameLogic.Entities;
using GameLogic.Systems;

namespace GameLogic.Abilities.PlayerAbilities
{
    /// <summary>
    /// Healing Ability - Restores health to the user
    /// Scalable: Level 1 = 10-20 HP, max level = 100-150 HP
    /// Uses RNG to determine exact healing amount within range
    /// </summary>
    public class HealingAbility : Ability
    {
        // Level 1 / max values (ability_rescale.md - approved 2026-12-04; placeholders)
        public const double MinHealPercent = 10, MaxHealPercent = 30;  // % of max HP (was 10-20 → 100-150 HP)
        public const double MinHealingBonus = 5, MaxHealingBonus = 15; // % more healing received, always on

        public HealingAbility()
        {
            Name = "Heal";
            Description = "Restore health with a burst of healing energy";
            TargetType = AbilityTarget.Self;
            Rarity = AbilityRarity.Common;

            Cooldown = 4;  // 4 turn cooldown
        }

        /// <summary>
        /// Execute the ability - heals the user
        /// </summary>
        public override void Execute(Entity user, Entity target, RNGManager rng)
        {

            // A share of max HP (rescaled 2026-12-04 - flat HP stopped mattering as max HP grew)
            int healAmount = GetHealAmount(user);

            // Through the one heal path (Hellfire blocks it; Player.Heal adds the healing bonus)
            int actualHealing = user.Heal(healAmount);

            GameLog.Write($"Restored {actualHealing} HP! ({user.Health}/{user.MaxHealth})");

            if (actualHealing > 0 && actualHealing < healAmount) // 0 = blocked (Hellfire) or already full
            {
                GameLog.Write($"(Healed to full health!)");
            }

            // Set cooldown (uses level-based reduction)
            CurrentCooldown = GetEffectiveCooldown();

            // Gain scaled combat experience
            GainCombatExperience();
        }

        /// <summary>The share of max HP this heals, in % (10% → 30%).</summary>
        public double GetHealPercent() => GetScaledValue(MinHealPercent, MaxHealPercent);

        /// <summary>What this heals on the given user before bonuses (at least 1).</summary>
        public int GetHealAmount(Entity user) =>
            Math.Max(1, (int)Math.Round(user.MaxHealth * GetHealPercent() / 100.0));

        /// <summary>The small always-on bonus to healing received while this is the chosen
        /// ability, in % (+5% → +15%). Applied in Player.Heal.</summary>
        public double GetHealingReceivedBonus() => GetScaledValue(MinHealingBonus, MaxHealingBonus);

        /// <summary>
        /// Get info including the current heal
        /// </summary>
        public override string GetInfo()
        {
            string cooldownInfo = CurrentCooldown > 0 ? $" (Cooldown: {CurrentCooldown})" : "";

            return $"{Name} (Lv.{Level}/{MaxLevel}){cooldownInfo}\n" +
                   $"{Description}\n" +
                   $"Heals: {GetHealPercent():0}% of max HP\n" +
                   $"Always: +{GetHealingReceivedBonus():0}% healing received";
        }

        /// <summary>
        /// Called when ability levels up
        /// </summary>
        protected override void OnLevelUp()
        {
            GameLog.Write($"Healing power increased to {GetHealPercent():0}% of max HP!");
        }
    }
}