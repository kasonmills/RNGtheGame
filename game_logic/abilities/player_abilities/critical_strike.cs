using GameLogic.Entities;
using GameLogic.Systems;

namespace GameLogic.Abilities.PlayerAbilities
{
    /// <summary>
    /// Critical Strike - Increases critical hit chance
    /// Scalable: Level 1 = +1% crit chance, max level = +50% crit chance
    /// Applies a temporary buff effect
    /// </summary>
    public class CriticalStrike : Ability
    {
        // Level 1 / max values (ability_rescale.md - approved 2026-12-04; placeholders)
        public const double MinCritBonus = 10, MaxCritBonus = 30;   // % crit while active
        public const int MinSideAccuracy = 1, MaxSideAccuracy = 4;   // hit chance, always on

        public CriticalStrike()
        {
            Name = "Critical Strike";
            Description = "Sharpen your focus, increasing critical hit chance";
            TargetType = AbilityTarget.Self;
            Rarity = AbilityRarity.Uncommon;

            Cooldown = 4;  // 4 turn cooldown after use
        }

        /// <summary>
        /// Execute the ability - applies CriticalStrikeEffect to the user
        /// </summary>
        public override void Execute(Entity user, Entity target, RNGManager rng)
        {

            // Get scaled crit chance percentage based on ability level
            double critChanceBonus = GetScaledValue(MinCritBonus, MaxCritBonus);

            // Create and apply the effect
            var effect = new CriticalStrikeEffect(
                duration: 3,  // Lasts 3 turns
                potency: (int)critChanceBonus  // Store as integer percentage
            );

            user.AddEffect(effect);

            GameLog.Write($"Critical hit chance increased by {critChanceBonus:F1}% for 3 turns!");

            // Set cooldown (uses level-based reduction)
            CurrentCooldown = GetEffectiveCooldown();

            // Gain scaled combat experience
            GainCombatExperience();
        }

        /// <summary>
        /// Get the current critical chance bonus (for external calculations)
        /// </summary>
        public double GetCriticalChance()
        {
            return GetScaledValue(MinCritBonus, MaxCritBonus);
        }

        /// <summary>The small always-on hit chance bonus while this is the chosen ability
        /// (+1 → +4). Read by the damage calculation.</summary>
        public int GetSideAccuracyBonus() => GetScaledValueInt(MinSideAccuracy, MaxSideAccuracy);

        /// <summary>
        /// Get info including current crit chance
        /// </summary>
        public override string GetInfo()
        {
            double critChance = GetScaledValue(MinCritBonus, MaxCritBonus);
            string cooldownInfo = CurrentCooldown > 0 ? $" (Cooldown: {CurrentCooldown})" : "";

            return $"{Name} (Lv.{Level}/{MaxLevel}){cooldownInfo}\n" +
                   $"{Description}\n" +
                   $"Current Bonus: +{critChance:F1}% crit chance for 3 turns";
        }

        /// <summary>
        /// Called when ability levels up
        /// </summary>
        protected override void OnLevelUp()
        {
            GameLog.Write($"Critical strike chance increased to +{GetScaledValue(MinCritBonus, MaxCritBonus):F1}%!");
        }
    }

    /// <summary>
    /// Status effect applied by Critical Strike ability
    /// </summary>
    public class CriticalStrikeEffect : AbilityEffect
    {
        public CriticalStrikeEffect(int duration, int potency) : base(duration, potency)
        {
            Name = "Critical Strike";
            Description = $"Critical hit chance increased by {potency}%";
            Type = EffectType.Buff;
            CanStack = false;  // Cannot stack multiple crit buffs
        }

        /// <summary>
        /// Apply effect each turn (this is passive, no per-turn action)
        /// The crit bonus is applied during damage calculation
        /// </summary>
        public override void ApplyEffect(Entity target, RNGManager rng)
        {
            // This effect is passive - the bonus is checked during damage calculation
            // No per-turn action needed
            GameLog.Write($"  {Name}: +{Potency}% crit chance ({Duration} turns left)");
        }

        /// <summary>
        /// Get the critical chance bonus from this effect
        /// </summary>
        public int GetCritChanceBonus()
        {
            return Potency;
        }

        public override void OnApplied(Entity target)
        {
            GameLog.Write($"⚡ {target.Name}'s strikes are deadly precise!");
        }

        public override void OnExpired(Entity target)
        {
            GameLog.Write($"⚡ {target.Name}'s critical strike focus faded.");
        }
    }
}