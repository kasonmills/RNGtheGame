using System;
using System.Collections.Generic;
using System.Linq;
using GameLogic.Abilities;
using GameLogic.Systems;

namespace GameLogic.Entities
{
    /// <summary>
    /// Base class for all entities (Player, Enemies, NPCs)
    /// </summary>
    public abstract class Entity
    {
        // Basic Attributes
        public string Name { get; set; }
        public string Description { get; set; }
        public int Level { get; set; }
        public int Health { get; set; }
        public int MaxHealth { get; set; }

        // Combat Stats
        public int Speed { get; set; }  // Base speed - determines turn order (higher = acts first)
        public int SpeedModifier { get; set; }  // Temporary speed adjustment from last action (resets each round)
        public double CritMultiplier { get; set; } = 1.5;  // Damage multiplier on a critical hit - change only for attackers with a reason to differ

        // Action Tracking
        public SpeedActionKind LastAction { get; set; }  // Track what entity did last turn

        // The party formation slot (0-1 front, 2-3 back; -1 = none yet) - set through
        // PartyManager, saved, copied by each fight (GameLogic.Combat.Formation). Unused by enemies.
        public int FormationSlot { get; set; } = -1;

        // Active Effects (buffs, debuffs, status effects)
        public List<AbilityEffect> ActiveEffects { get; set; }

        /// <summary>
        /// Constructor
        /// </summary>
        protected Entity()
        {
            ActiveEffects = new List<AbilityEffect>();
            SpeedModifier = 0;
            LastAction = SpeedActionKind.None;
        }

        /// <summary>
        /// The speed cost of the armor worn (0 to -0.20 - Items.Armor.GetSpeedCost). The player
        /// and NPCs give their armor's; enemies wear none.
        /// </summary>
        public virtual double ArmorSpeedCost => 0.0;

        /// <summary>
        /// Speed after the armor's cost, rounded down (2026-12-02). A chicken (Polymorph) has
        /// the chicken's own speed instead, and its armor does nothing.
        /// </summary>
        public int GetSpeedWithArmor()
        {
            if (HasEffect<PolymorphEffect>()) return PolymorphEffect.ChickenSpeed;
            // Swiftness Draughts add to the base speed (Phase 6 stat potions)
            return (int)((Speed + PotionsDrunk.SpeedBonus) * (1.0 + ArmorSpeedCost));
        }

        /// <summary>
        /// The permanent stat potions this character has drunk, and their bonuses (Phase 6 - only
        /// the player and companions ever have any). Saved per character.
        /// </summary>
        public Magic.StatPotionRecord PotionsDrunk { get; } = new Magic.StatPotionRecord();

        /// <summary>
        /// Get effective speed for turn order (speed after armor + temporary modifier)
        /// </summary>
        public int GetEffectiveSpeed()
        {
            return Math.Max(1, GetSpeedWithArmor() + SpeedModifier);  // Minimum speed of 1
        }

        /// <summary>
        /// Reset speed modifier to 0 (called at start of each round)
        /// </summary>
        public void ResetSpeedModifier()
        {
            SpeedModifier = 0;
        }

        /// <summary>
        /// Take damage from an attack or effect
        /// </summary>
        public virtual void TakeDamage(int damage)
        {
            Health -= damage;

            if (Health < 0)
            {
                Health = 0;
            }
        }

        /// <summary>
        /// False while an effect on this entity blocks healing (Hellfire).
        /// </summary>
        public bool CanBeHealed => !ActiveEffects.Any(effect => effect.BlocksHealing);

        /// <summary>
        /// The one heal path (2026-12-02): every heal - potions and sweets, regeneration,
        /// healing abilities, resting, a boss's drain - goes through here. Returns the HP
        /// actually restored (0 when blocked or already full). Nothing heals while an effect
        /// blocks it (Hellfire). The passive healing bonus will be added here (Phase 5).
        /// Revives aren't heals - they bring back the fallen and clear every effect.
        /// </summary>
        public virtual int Heal(int amount)
        {
            if (amount <= 0) return 0;

            if (!CanBeHealed)
            {
                var blocker = ActiveEffects.First(effect => effect.BlocksHealing);
                GameLog.Write($"{Name} can't be healed while {blocker.Name} lasts!");
                return 0;
            }

            int before = Health;
            Health = Math.Min(MaxHealth, Health + amount);
            return Math.Max(0, Health - before);
        }

        /// <summary>
        /// The difficulty's party max-health multiplier this entity's max health is built with
        /// (GameSettings.GetPartyMaxHealthMultiplier - Normal 120%, Hard 100%, Difficult 90%,
        /// Unfair 80%). 1.0 for enemies and anyone it was never applied to. Level-up health
        /// gains are scaled by it (ScaleMaxHealthGain).
        /// </summary>
        public double MaxHealthMultiplier { get; private set; } = 1.0;

        /// <summary>
        /// Build this entity's max health with a new multiplier (a new game, or a companion
        /// joining): max health is rescaled from the old multiplier to the new one, and health
        /// with it (a full-health entity stays full). Calling it again with the same multiplier
        /// does nothing. Flat bonuses already in MaxHealth (Risk's bonus on the player) are
        /// rescaled too, so apply it before those.
        /// </summary>
        public void ApplyMaxHealthMultiplier(double multiplier)
        {
            if (multiplier <= 0 || multiplier == MaxHealthMultiplier) return;

            bool atFullHealth = Health >= MaxHealth;
            double ratio = multiplier / MaxHealthMultiplier;

            MaxHealth = Math.Max(1, (int)Math.Round(MaxHealth * ratio, MidpointRounding.AwayFromZero));
            Health = atFullHealth
                ? MaxHealth
                : Math.Min(MaxHealth, (int)Math.Round(Health * ratio, MidpointRounding.AwayFromZero));
            MaxHealthMultiplier = multiplier;
        }

        /// <summary>
        /// Set the multiplier without touching max health - for a loaded save, whose saved max
        /// health already has it built in.
        /// </summary>
        public void RestoreMaxHealthMultiplier(double multiplier)
        {
            if (multiplier > 0)
            {
                MaxHealthMultiplier = multiplier;
            }
        }

        /// <summary>
        /// A level-up's max-health gain, scaled by MaxHealthMultiplier (rounded, at least 1).
        /// </summary>
        protected int ScaleMaxHealthGain(int gain)
        {
            if (gain <= 0) return gain;
            return Math.Max(1, (int)Math.Round(gain * MaxHealthMultiplier, MidpointRounding.AwayFromZero));
        }

        /// <summary>
        /// Check if entity is alive
        /// </summary>
        public bool IsAlive()
        {
            return Health > 0;
        }

        /// <summary>
        /// Add an effect to this entity
        /// </summary>
        public void AddEffect(AbilityEffect effect)
        {
            // Check if effect already exists
            var existingEffect = ActiveEffects.FirstOrDefault(e => e.GetType() == effect.GetType());

            if (existingEffect != null)
            {
                // Effect already exists - it decides: by default a stacking effect gains a
                // stack, and the duration goes back to full (AbilityEffect.OnReapplied)
                existingEffect.OnReapplied(effect, this);
                existingEffect.AppliedThisTurn = true; // Its fresh time starts after this turn
            }
            else
            {
                // New effect - add it
                effect.AppliedThisTurn = true;
                ActiveEffects.Add(effect);
                effect.OnApplied(this);
                GameLog.Write($"{Name} is affected by {effect.Name}!");
            }
        }

        /// <summary>
        /// Remove an effect from this entity
        /// </summary>
        public void RemoveEffect(AbilityEffect effect)
        {
            if (ActiveEffects.Contains(effect))
            {
                effect.OnExpired(this);
                ActiveEffects.Remove(effect);
                GameLog.Write($"{effect.Name} wore off from {Name}.");
            }
        }

        /// <summary>
        /// Process all active effects (called at start of entity's turn)
        /// Effects tick down at the end of each round, not each turn
        /// </summary>
        public void ProcessEffects(RNGManager rng)
        {
            if (ActiveEffects.Count == 0) return;

            GameLog.Write($"\n--- {Name}'s Status Effects ---");

            // Create a copy to avoid modification during iteration
            var effectsToProcess = new List<AbilityEffect>(ActiveEffects);

            foreach (var effect in effectsToProcess)
            {
                // Apply the effect (damage, healing, etc.)
                effect.ApplyEffect(this, rng);

                // NOTE: Duration is NOT reduced here
                // Duration ticks down at the END of each round (after all entities act)
                // This is handled separately in the combat manager
            }
        }

        /// <summary>
        /// This entity's own turn is starting: effects put on it before now count from here
        /// (AbilityEffect.AppliedThisTurn). Called by the combat manager.
        /// </summary>
        public void StartOwnTurn()
        {
            foreach (var effect in ActiveEffects)
            {
                effect.AppliedThisTurn = false;
            }
        }

        /// <summary>
        /// The end of this entity's own turn (fixed 2026-11-25): every effect it already had
        /// when the turn started is applied (damage, healing ...) and counts down by 1, and
        /// is removed when it runs out. Effects put on it during this turn wait for its next
        /// turn, so an effect lasts that many of the target's turns.
        /// </summary>
        public void ProcessTurnEndEffects(RNGManager rng)
        {
            var effectsToProcess = ActiveEffects.Where(e => !e.AppliedThisTurn).ToList();
            if (effectsToProcess.Count == 0) return;

            GameLog.Write($"\n--- {Name}'s Status Effects ---");

            foreach (var effect in effectsToProcess)
            {
                effect.ApplyEffect(this, rng);
            }

            foreach (var effect in effectsToProcess)
            {
                // A cure or an effect's own ending may already have taken it off
                if (!ActiveEffects.Contains(effect)) continue;

                effect.TickDuration();
                if (effect.IsExpired())
                {
                    RemoveEffect(effect);
                }
            }
        }

        /// <summary>
        /// Tick down all effect durations by 1. Combat no longer uses this (effects count down
        /// on the target's own turns - ProcessTurnEndEffects); kept for anything outside combat.
        /// </summary>
        public void TickEffectDurations()
        {
            if (ActiveEffects.Count == 0) return;

            // Create a copy to avoid modification during iteration
            var effectsToProcess = new List<AbilityEffect>(ActiveEffects);

            foreach (var effect in effectsToProcess)
            {
                // Reduce duration
                effect.TickDuration();

                // Remove if expired
                if (effect.IsExpired())
                {
                    RemoveEffect(effect);
                }
            }
        }

        /// <summary>
        /// Get a list of all active effect names (for UI display)
        /// </summary>
        public string GetActiveEffectsDisplay()
        {
            if (ActiveEffects.Count == 0)
            {
                return "None";
            }

            return string.Join(", ", ActiveEffects.Select(e => e.GetDisplayInfo()));
        }

        /// <summary>
        /// Check if entity has a specific effect type
        /// </summary>
        public bool HasEffect<T>() where T : AbilityEffect
        {
            return ActiveEffects.Any(e => e is T);
        }

        /// <summary>
        /// Get a specific effect if it exists
        /// </summary>
        public T GetEffect<T>() where T : AbilityEffect
        {
            return ActiveEffects.FirstOrDefault(e => e is T) as T;
        }

        /// <summary>
        /// Remove all negative status effects (used by antidotes and cleansing items)
        /// </summary>
        public void RemoveNegativeEffects()
        {
            // Find all negative effects (Debuffs, DamageOverTime, CrowdControl)
            var negativeEffects = ActiveEffects.Where(e =>
                e.Type == EffectType.Debuff ||
                e.Type == EffectType.DamageOverTime ||
                e.Type == EffectType.CrowdControl).ToList();

            if (negativeEffects.Count == 0)
            {
                GameLog.Write($"{Name} has no negative effects to remove.");
                return;
            }

            // Remove each negative effect
            foreach (var effect in negativeEffects)
            {
                effect.OnExpired(this);
                ActiveEffects.Remove(effect);
                GameLog.Write($"{effect.Name} was cured from {Name}!");
            }
        }
    }

    /// <summary>
    /// Types of combat actions that affect speed modifier for next round
    /// </summary>
    public enum SpeedActionKind
    {
        None,           // No action taken yet
        Attack,         // Basic attack (reduces speed next round: -1 to -3)
        Defend,         // Defensive action (increases speed next round: +1 to +3)
        UseAbility,     // Used special ability (variable speed: -1 to +1)
        UseItem         // Used consumable item (similar to ability: -1 to +1)
    }
}
