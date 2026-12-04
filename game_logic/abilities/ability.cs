using GameLogic.Entities;
using GameLogic.Systems;

namespace GameLogic.Abilities
{
    /// <summary>
    /// Base class for all abilities (both active combat skills and passive bonuses)
    /// Abilities are SCALABLE - they level up independently and get stronger
    /// </summary>
    public abstract class Ability
    {
        // Basic Info
        public string Name { get; protected set; }
        public string Description { get; protected set; }

        // Ability Type
        public bool IsPassive { get; protected set; } = false;  // True for passive abilities, false for active

        // Leveling System - the cap depends on rarity (Common 10, Uncommon 20, Rare 30, Legendary 40)
        public int Level { get; set; }
        public int MaxLevel => GameLogic.Items.LevelCaps.ForRarity(Rarity);
        public int Experience { get; set; }

        /// <summary>
        /// The XP for the next level - the same flat cost for every level and every rarity
        /// (decided 2026-11-19, built 2026-12-04: LevelingSystem.AbilityXPPerLevel). A rarer
        /// ability only goes further (cap 10/20/30/40). 0 at the cap.
        /// </summary>
        public int ExperienceToNextLevel => Level >= MaxLevel ? 0 : GameLogic.Progression.LevelingSystem.AbilityXPPerLevel;

        /// <summary>
        /// The XP a passive earns each time its trigger comes up - every chance, not just when it
        /// works (decided 2026-11-19). Set per passive so each takes about 2 fights a level
        /// (decided 2026-12-04, values from tools/xp_estimate.py). 0 for actives - they earn
        /// LevelingSystem.ActiveUseXP per use instead.
        /// </summary>
        public virtual int TriggerXP => 0;

        /// <summary>The XP this ability earned in the current fight (for the companions' half
        /// share - downed and benched companions get half of what the player's ability earned).</summary>
        public int ExperienceThisFight { get; private set; }

        // Cooldown System (only for active abilities)
        public int Cooldown { get; protected set; }  // Turns until can use again
        public int CurrentCooldown { get; set; }     // Current cooldown remaining

        // Targeting (only relevant for active abilities)
        public AbilityTarget TargetType { get; protected set; }

        // Rarity (affects how powerful the ability can become)
        public AbilityRarity Rarity { get; protected set; }

        /// <summary>
        /// Constructor - abilities start at level 1
        /// </summary>
        protected Ability()
        {
            Level = 1;
            Experience = 0;
            CurrentCooldown = 0;
        }

        /// <summary>
        /// Execute the ability's effect (only for active abilities)
        /// Passive abilities don't execute - they provide permanent bonuses
        /// Child classes implement this with their specific logic
        /// </summary>
        public virtual void Execute(Entity user, Entity target, RNGManager rng)
        {
            if (IsPassive)
            {
                GameLog.Write($"{Name} is a passive ability and cannot be activated.");
                return;
            }
        }

        /// <summary>
        /// Execute a whole-party ability (TargetType AllAllies) on every standing ally at once.
        /// By default it runs Execute on the user; abilities that affect the group override this.
        /// </summary>
        public virtual void ExecuteOnGroup(Entity user, System.Collections.Generic.List<Entity> targets, RNGManager rng)
        {
            Execute(user, user, rng);
        }

        /// <summary>
        /// Get the current passive bonus value (only for passive abilities)
        /// Override this in passive ability implementations
        /// </summary>
        public virtual int GetPassiveBonusValue()
        {
            if (!IsPassive)
            {
                return 0;
            }
            // Override in child classes
            return 0;
        }

        /// <summary>
        /// Check if ability can be used right now
        /// </summary>
        public virtual bool CanUse(Entity user)
        {
            // Check cooldown
            if (CurrentCooldown > 0)
            {
                return false;
            }

            return true;
        }

        /// <summary>
        /// Check if ability is on cooldown
        /// </summary>
        public bool IsOnCooldown()
        {
            return CurrentCooldown > 0;
        }

        /// <summary>
        /// Tick cooldown (reduce by 1)
        /// </summary>
        public void TickCooldown()
        {
            if (CurrentCooldown > 0)
            {
                CurrentCooldown--;
            }
        }

        /// <summary>
        /// The rank shown on the ability screen, by share of the cap so every rarity reaches every
        /// rank (ability_rescale.md, 2026-12-04): Novice below 1/4, Adept from 1/4, Expert from
        /// 1/2, Master from 3/4, Grandmaster at the cap.
        /// </summary>
        public string RankName
        {
            get
            {
                if (Level >= MaxLevel) return "Grandmaster";
                double share = (double)Level / MaxLevel;
                if (share >= 0.75) return "Master";
                if (share >= 0.5) return "Expert";
                if (share >= 0.25) return "Adept";
                return "Novice";
            }
        }

        /// <summary>
        /// Level up the ability straight away, increasing its power (its XP starts again at 0)
        /// </summary>
        public void LevelUp()
        {
            if (Level >= MaxLevel)
            {
                GameLog.Write($"{Name} is already at max level!");
                return;
            }

            AdvanceLevel();
            Experience = 0;
        }

        private void AdvanceLevel()
        {
            Level++;
            GameLog.Write($"{Name} leveled up to Level {Level}!");
            OnLevelUp();
        }

        /// <summary>
        /// Add experience to the ability. What is left over after a level-up is kept (it used to
        /// be thrown away); XP past the cap is lost (decided 2026-11-19).
        /// </summary>
        public void GainExperience(int xp)
        {
            if (Level >= MaxLevel || xp <= 0) return;

            Experience += xp;
            ExperienceThisFight += xp;

            while (Level < MaxLevel && Experience >= ExperienceToNextLevel)
            {
                Experience -= ExperienceToNextLevel;
                AdvanceLevel();
            }

            if (Level >= MaxLevel) Experience = 0;
        }

        /// <summary>
        /// Called when ability levels up - child classes can override
        /// </summary>
        protected virtual void OnLevelUp()
        {
            // Child classes can implement special logic here
        }

        /// <summary>
        /// An active use in combat: a flat LevelingSystem.ActiveUseXP (10) per use (decided
        /// 2026-11-19 - the +15% climb for repeat uses in one fight is gone)
        /// </summary>
        public void GainCombatExperience()
        {
            int xpGained = GameLogic.Progression.LevelingSystem.ActiveUseXP;
            GainExperience(xpGained);
            GameLog.Write($"{Name} gained {xpGained} XP!");
        }

        /// <summary>
        /// A passive's trigger came up (whether or not it worked): earn TriggerXP. Quiet - it can
        /// happen many times a round; level-ups still log.
        /// </summary>
        public void GainTriggerExperience()
        {
            GainExperience(TriggerXP);
        }

        /// <summary>
        /// Start counting this fight's XP again (called when a fight starts and ends)
        /// </summary>
        public void ResetCombatUsage()
        {
            ExperienceThisFight = 0;
        }

        /// <summary>
        /// Reduce cooldown by 1 (called each turn)
        /// </summary>
        public void ReduceCooldown()
        {
            if (CurrentCooldown > 0)
            {
                CurrentCooldown--;
            }
        }

        /// <summary>
        /// Get the effective cooldown based on ability level, relative to its level cap
        /// (these were levels 25 and 75 when every cap was 100):
        /// Below a quarter of the cap: No reduction
        /// From a quarter of the cap: -1 turn cooldown
        /// From three quarters of the cap: -2 turns cooldown
        /// </summary>
        public int GetEffectiveCooldown()
        {
            int reduction = 0;

            if (Level >= MaxLevel * 3 / 4)
            {
                reduction = 2;
            }
            else if (Level >= MaxLevel / 4)
            {
                reduction = 1;
            }

            // Cooldown can't go below 1 turn
            return Math.Max(1, Cooldown - reduction);
        }

        /// <summary>
        /// Get ability info including level and power
        /// </summary>
        public virtual string GetInfo()
        {
            int effectiveCooldown = GetEffectiveCooldown();
            string cooldownInfo = effectiveCooldown != Cooldown
                ? $" (Cooldown: {effectiveCooldown} turns, reduced from {Cooldown})"
                : $" (Cooldown: {effectiveCooldown} turns)";

            return $"{Name} (Lv.{Level}/{MaxLevel}){cooldownInfo}\n{Description}";
        }

        /// <summary>
        /// Get the scaled value based on ability level
        /// Used by child classes to scale their effects
        /// minValue = value at level 1
        /// maxValue = value at max level (the rarity's cap)
        /// </summary>
        protected double GetScaledValue(double minValue, double maxValue)
        {
            return GetScaledValueAt(Level, minValue, maxValue);
        }

        /// <summary>
        /// The scaled value at a given level (linear from minValue at level 1 to maxValue at the cap)
        /// </summary>
        protected double GetScaledValueAt(int level, double minValue, double maxValue)
        {
            double range = maxValue - minValue;
            double progress = (double)(level - 1) / (MaxLevel - 1);
            return minValue + (range * progress);
        }

        /// <summary>
        /// Get scaled integer value (rounded)
        /// </summary>
        protected int GetScaledValueInt(int minValue, int maxValue)
        {
            return (int)Math.Round(GetScaledValue(minValue, maxValue));
        }
    }

    /// <summary>
    /// Targeting type for abilities
    /// </summary>
    public enum AbilityTarget
    {
        Self,           // Only affects the user
        SingleEnemy,    // Target one enemy
        AllEnemies,     // Affects all enemies
        SingleAlly,     // Target one ally (for team abilities)
        AllAllies,      // Affects all allies
        Area,           // Affects area (enemies and allies)
        Ally            // Alias for SingleAlly
    }

    /// <summary>
    /// Rarity affects how powerful abilities can become and their level cap
    /// (Common 10, Uncommon 20, Rare 30, Legendary 40 - see LevelCaps in item.cs).
    /// Epic was removed 2026-10-22 as out of scope for the MVP.
    /// </summary>
    public enum AbilityRarity
    {
        Common,         // Basic abilities
        Uncommon,       // Slightly better scaling
        Rare,           // Good scaling
        Legendary       // Amazing scaling, unique effects
    }
}
