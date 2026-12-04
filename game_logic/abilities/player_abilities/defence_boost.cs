using GameLogic.Entities;
using GameLogic.Systems;

namespace GameLogic.Abilities.PlayerAbilities
{
    /// <summary>
    /// Defense Boost - Reduces incoming damage
    /// Scalable: Level 1 = -1% damage taken, max level = -60% damage taken
    /// Applies a temporary defensive buff effect
    /// </summary>
    public class DefenseBoost : Ability
    {
        // Level 1 / max values (ability_rescale.md - approved 2026-12-04; placeholders)
        public const double MinReduction = 12, MaxReduction = 35;    // % less damage while active
        public const double MinHealingBonus = 3, MaxHealingBonus = 8; // % more healing received, always on

        public DefenseBoost()
        {
            Name = "Defense Boost";
            Description = "Harden your defenses, reducing incoming damage";
            TargetType = AbilityTarget.Self;
            Rarity = AbilityRarity.Common;

            Cooldown = 5;  // 5 turn cooldown after use
        }

        /// <summary>
        /// Execute the ability - applies DefenseBoostEffect to the user
        /// </summary>
        public override void Execute(Entity user, Entity target, RNGManager rng)
        {

            // Get scaled defense percentage based on ability level
            double defensePercentage = GetScaledValue(MinReduction, MaxReduction);

            // Create and apply the effect
            var effect = new DefenseBoostEffect(
                duration: 3,  // Lasts 3 turns
                potency: (int)defensePercentage  // Store as integer percentage
            );

            user.AddEffect(effect);

            GameLog.Write($"Damage taken reduced by {defensePercentage:F1}% for 3 turns!");

            // Set cooldown (uses level-based reduction)
            CurrentCooldown = GetEffectiveCooldown();

            // Gain scaled combat experience
            GainCombatExperience();
        }

        /// <summary>
        /// Get the current defense reduction percentage (for external calculations)
        /// </summary>
        public double GetDefenseReduction()
        {
            return GetScaledValue(MinReduction, MaxReduction);
        }

        /// <summary>The small always-on bonus to healing received while this is the chosen
        /// ability, in % (+3% → +8%). Applied in Player.Heal.</summary>
        public double GetHealingReceivedBonus() => GetScaledValue(MinHealingBonus, MaxHealingBonus);

        /// <summary>
        /// Get the damage multiplier (for damage calculations)
        /// At 1%: multiplier = 0.99 (take 99% damage)
        /// At 60%: multiplier = 0.40 (take 40% damage)
        /// </summary>
        public double GetDamageMultiplier()
        {
            double reduction = GetScaledValue(MinReduction, MaxReduction);
            return 1.0 - (reduction / 100.0);  // e.g., 0.99 to 0.40
        }

        /// <summary>
        /// Get info including current defense amount
        /// </summary>
        public override string GetInfo()
        {
            double defensePercentage = GetScaledValue(MinReduction, MaxReduction);
            string cooldownInfo = CurrentCooldown > 0 ? $" (Cooldown: {CurrentCooldown})" : "";

            return $"{Name} (Lv.{Level}/{MaxLevel}){cooldownInfo}\n" +
                   $"{Description}\n" +
                   $"Current Reduction: -{defensePercentage:F1}% damage taken for 3 turns";
        }

        /// <summary>
        /// Called when ability levels up
        /// </summary>
        protected override void OnLevelUp()
        {
            GameLog.Write($"Defense reduction increased to -{GetScaledValue(MinReduction, MaxReduction):F1}%!");
        }
    }

    /// <summary>
    /// Status effect applied by Defense Boost ability
    /// </summary>
    public class DefenseBoostEffect : AbilityEffect
    {
        public DefenseBoostEffect(int duration, int potency) : base(duration, potency)
        {
            Name = "Defense Boost";
            Description = $"Damage taken reduced by {potency}%";
            Type = EffectType.Buff;
            CanStack = false;  // Cannot stack multiple defense boosts
        }

        /// <summary>
        /// Apply effect each turn (this is passive, no per-turn action)
        /// The damage reduction is applied during damage calculation
        /// </summary>
        public override void ApplyEffect(Entity target, RNGManager rng)
        {
            // This effect is passive - the reduction is checked during damage calculation
            // No per-turn action needed
            GameLog.Write($"  {Name}: -{Potency}% damage taken ({Duration} turns left)");
        }

        /// <summary>
        /// Get the damage multiplier for this effect
        /// If potency is 20%, multiplier is 0.80 (take 80% damage)
        /// </summary>
        public double GetDamageMultiplier()
        {
            return 1.0 - (Potency / 100.0);
        }

        public override void OnApplied(Entity target)
        {
            GameLog.Write($"🛡 {target.Name} is fortified with defensive energy!");
        }

        public override void OnExpired(Entity target)
        {
            GameLog.Write($"🛡 {target.Name}'s defense boost faded.");
        }
    }
}