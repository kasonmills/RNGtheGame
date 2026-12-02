using System;
using GameLogic.Entities;
using GameLogic.Systems;

namespace GameLogic.Abilities
{
    /// <summary>
    /// Temporary strength boost from consumables
    /// </summary>
    public class StrengthBoostEffect : AbilityEffect
    {
        private int _damageBonus;

        public StrengthBoostEffect(int duration, int potency) : base("Strength Boost", duration, potency)
        {
            Type = EffectType.Buff;
            CanStack = false;
            _damageBonus = potency;
        }

        public override void OnApplied(Entity target)
        {
            GameLog.Write($"{target.Name} feels stronger! (+{_damageBonus} damage)");
        }

        public override void ApplyEffect(Entity target, RNGManager rng)
        {
            // Passive buff - damage bonus is applied during damage calculation
        }

        public override void OnExpired(Entity target)
        {
            GameLog.Write($"{target.Name}'s strength boost faded.");
        }

        public int GetDamageBonus()
        {
            return _damageBonus;
        }
    }

    /// <summary>
    /// Temporary resistance boost from consumables - flat damage reduction
    /// </summary>
    public class ResistanceEffect : AbilityEffect
    {
        private int _damageReduction;

        public ResistanceEffect(int duration, int potency) : base("Resistance", duration, potency)
        {
            Type = EffectType.Buff;
            CanStack = false;
            _damageReduction = potency;
        }

        public override void OnApplied(Entity target)
        {
            GameLog.Write($"{target.Name} feels more resilient! (-{_damageReduction} damage taken)");
        }

        public override void ApplyEffect(Entity target, RNGManager rng)
        {
            // Passive buff - damage reduction is applied during damage calculation
        }

        public override void OnExpired(Entity target)
        {
            GameLog.Write($"{target.Name}'s resistance faded.");
        }

        public int GetDamageReduction()
        {
            return _damageReduction;
        }
    }

    /// <summary>
    /// Regeneration over time from consumables
    /// </summary>
    public class RegenerationEffect : AbilityEffect
    {
        public RegenerationEffect(int duration, int potency) : base("Regeneration", duration, potency)
        {
            Description = $"Healing {potency} HP per turn";
            Type = EffectType.HealOverTime;
            CanStack = false;
        }

        public override void OnApplied(Entity target)
        {
            GameLog.Write($"{target.Name} begins regenerating health!");
        }

        public override string GetDisplayInfo()
        {
            return $"{Name} (+{Potency} HP, {Duration} turns)";
        }

        public override void ApplyEffect(Entity target, RNGManager rng)
        {
            int healed = target.Heal(Potency);
            if (healed > 0) GameLog.Write($"{target.Name} regenerated {healed} HP!");
        }

        public override void OnExpired(Entity target)
        {
            GameLog.Write($"{target.Name}'s regeneration ended.");
        }
    }

    /// <summary>
    /// Speed/Haste boost from consumables
    /// </summary>
    public class HasteEffect : AbilityEffect
    {
        public HasteEffect(int duration, int potency) : base("Haste", duration, potency)
        {
            Type = EffectType.Buff;
            CanStack = false;
        }

        public override void OnApplied(Entity target)
        {
            GameLog.Write($"{target.Name} feels faster!");
        }

        public override void ApplyEffect(Entity target, RNGManager rng)
        {
            // Passive buff - speed bonus could be used for turn order
        }

        public override void OnExpired(Entity target)
        {
            GameLog.Write($"{target.Name}'s haste ended.");
        }
    }

    /// <summary>
    /// Burn damage over time effect
    /// </summary>
    public class BurnEffect : AbilityEffect
    {
        private int _minDamage;
        private int _maxDamage;

        public BurnEffect(int duration, int potency) : base("Burning", duration, potency)
        {
            Type = EffectType.DamageOverTime;
            CanStack = true;
            _minDamage = Math.Max(1, potency - 2);
            _maxDamage = potency + 2;
        }

        public override void OnApplied(Entity target)
        {
            GameLog.Write($"{target.Name} is burning!");
        }

        public override void ApplyEffect(Entity target, RNGManager rng)
        {
            int damage = rng.Roll(_minDamage, _maxDamage) * StackCount;
            target.TakeDamage(damage);
            GameLog.Write($"{target.Name} takes {damage} burn damage!");
        }

        public override void OnExpired(Entity target)
        {
            GameLog.Write($"{target.Name} is no longer burning.");
        }
    }

    /// <summary>
    /// Bleed damage over time effect
    /// </summary>
    public class BleedEffect : AbilityEffect
    {
        public BleedEffect(int duration, int potency) : base("Bleeding", duration, potency)
        {
            Description = $"Taking {potency} damage per turn";
            Type = EffectType.DamageOverTime;
            CanStack = true;
        }

        public override string GetDisplayInfo()
        {
            string stackInfo = StackCount > 1 ? $" x{StackCount}" : "";
            return $"{Name}{stackInfo} ({Potency} dmg, {Duration} turns)";
        }

        public override void OnApplied(Entity target)
        {
            GameLog.Write($"{target.Name} is bleeding!");
        }

        public override void ApplyEffect(Entity target, RNGManager rng)
        {
            int damage = Potency * StackCount;
            target.TakeDamage(damage);
            GameLog.Write($"{target.Name} loses {damage} HP from bleeding!");
        }

        public override void OnExpired(Entity target)
        {
            GameLog.Write($"{target.Name}'s bleeding stopped.");
        }
    }
}