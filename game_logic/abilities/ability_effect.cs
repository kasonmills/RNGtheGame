using GameLogic.Entities;
using GameLogic.Systems;

namespace GameLogic.Abilities
{
    /// <summary>
    /// Base class for ongoing status effects (buffs, debuffs, DoT, etc.)
    /// These are applied TO entities and persist for multiple rounds
    /// Examples: Poison, Burn, Attack Boost, Defense Boost, Stun
    /// </summary>
    public abstract class AbilityEffect
    {
        // Basic Info
        public string Name { get; protected set; }
        public string Description { get; protected set; }

        // Duration - in the target's own turns: it counts down at the end of each of their
        // turns, except the turn it was applied in (fixed 2026-11-25, so a 3-turn buff lasts
        // the target's next 3 turns)
        public int Duration { get; set; }           // Turns remaining
        public int MaxDuration { get; protected set; }   // Original duration

        /// <summary>
        /// True from when it lands (or is re-applied) until the target's next turn starts
        /// (Entity.StartOwnTurn). While true it doesn't apply or count down at the end of a turn,
        /// so an effect put on someone during their own turn isn't used up by that turn.
        /// </summary>
        public bool AppliedThisTurn { get; set; }

        // Potency (how strong the effect is)
        public int Potency { get; set; }            // Strength of effect

        // Effect Type
        public EffectType Type { get; protected set; }

        /// <summary>
        /// True for an effect that stops its target being healed while it lasts (Hellfire -
        /// 2026-12-02). Entity.Heal, the one heal path, checks it.
        /// </summary>
        public virtual bool BlocksHealing => false;

        // Stacking behavior
        public bool CanStack { get; protected set; }  // Can multiple instances exist?
        public int StackCount { get; set; }           // How many stacks?

        // One order for every effect (player, enemy, companion or boss): duration first, then
        // potency, then any extra numbers. Subclass constructors follow the same order.

        /// <summary>
        /// Constructor
        /// </summary>
        protected AbilityEffect(int duration, int potency)
        {
            Duration = duration;
            MaxDuration = duration;
            Potency = potency;
            StackCount = 1;
        }

        /// <summary>
        /// Constructor with name
        /// </summary>
        protected AbilityEffect(string name, int duration, int potency)
        {
            Name = name;
            Duration = duration;
            MaxDuration = duration;
            Potency = potency;
            StackCount = 1;
        }

        /// <summary>
        /// Apply the effect each round
        /// This is called during the entity's turn processing
        /// </summary>
        public abstract void ApplyEffect(Entity target, RNGManager rng);

        /// <summary>
        /// Called when effect is first applied to an entity
        /// </summary>
        public virtual void OnApplied(Entity target)
        {
            // Child classes can override for initial application effects
        }

        /// <summary>
        /// Called when effect expires or is removed
        /// </summary>
        public virtual void OnExpired(Entity target)
        {
            // Child classes can override for cleanup/final effects
        }

        /// <summary>
        /// Reduce duration by 1 round. Virtual so an effect that lasts until it is used up
        /// (e.g. SkipTurnEffect) can opt out of the end-of-round countdown.
        /// </summary>
        public virtual void TickDuration()
        {
            if (Duration > 0)
            {
                Duration--;
            }
        }

        /// <summary>
        /// Check if effect has expired
        /// </summary>
        public bool IsExpired()
        {
            return Duration <= 0;
        }

        /// <summary>
        /// Refresh the effect duration (for reapplication)
        /// </summary>
        public void RefreshDuration()
        {
            Duration = MaxDuration;
        }

        /// <summary>
        /// Called by Entity.AddEffect when an effect of this same type lands on a target that
        /// already has this one (`incoming` is the new copy, which is not added). The default is
        /// the long-standing rule: a stacking effect gains a stack, and either way the duration
        /// goes back to full. An effect with its own rule overrides this (the Centipede's poison
        /// only adds a little time).
        /// </summary>
        public virtual void OnReapplied(AbilityEffect incoming, Entity target)
        {
            if (CanStack)
            {
                AddStack();
            }
            RefreshDuration();
        }

        /// <summary>
        /// Add a stack to this effect
        /// </summary>
        public void AddStack()
        {
            if (CanStack)
            {
                StackCount++;
            }
        }

        /// <summary>
        /// Get display info for UI
        /// </summary>
        public virtual string GetDisplayInfo()
        {
            string stackInfo = CanStack && StackCount > 1 ? $" x{StackCount}" : "";
            return $"{Name}{stackInfo} ({Duration} turn{(Duration == 1 ? "" : "s")})";
        }

        /// <summary>
        /// Get detailed description
        /// </summary>
        public virtual string GetDetailedInfo()
        {
            return $"{Name}\n{Description}\nDuration: {Duration}/{MaxDuration} turns\nPotency: {Potency}";
        }
    }

    /// <summary>
    /// Types of effects
    /// </summary>
    public enum EffectType
    {
        Buff,           // Positive effect
        Debuff,         // Negative effect
        DamageOverTime, // DoT (poison, burn, bleed)
        HealOverTime,   // HoT (regeneration)
        CrowdControl,  // Stun, sleep, freeze
        StatModifier    // Changes stats temporarily
    }
}