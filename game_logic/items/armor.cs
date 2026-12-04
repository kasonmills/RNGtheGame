using System;
using GameLogic.Systems;

namespace GameLogic.Items
{
    /// <summary>
    /// Armor type for different armor categories
    /// </summary>
    public enum ArmorType
    {
        Cloth,      // Light armor, low defense
        Leather,    // Medium armor
        Chainmail,  // Heavy armor
        Plate,      // Very heavy armor
        Robe,       // Mage armor
        Shield      // Shields
    }

    /// <summary>
    /// Armor slot - represents a complete armor set
    /// </summary>
    public enum ArmorSlot
    {
        FullSet  // Represents complete armor ensemble (helmet, chestplate, greaves, gauntlets, boots)
    }

    /// <summary>
    /// Armor class with level system (cap set by rarity: Common 10, Uncommon 20, Rare 30, Legendary 40)
    /// </summary>
    public class Armor : Item
    {
        // Armor Stats
        public int Defense { get; set; }
        public ArmorType Type { get; set; }
        public ArmorSlot Slot { get; set; }

        /// <summary>
        /// The speed this armor costs whoever wears it - the player and companions alike
        /// (decided 2026-11-19, for everyone 2026-12-02; placeholders): Cloth 0%, Leather -5%,
        /// Chainmail -10%, Plate -20%. Robes and Shields are dormant (0%).
        /// </summary>
        public static double GetSpeedCost(ArmorType type) => type switch
        {
            ArmorType.Leather => -0.05,
            ArmorType.Chainmail => -0.10,
            ArmorType.Plate => -0.20,
            _ => 0.0
        };

        /// <summary>This armor's speed cost (see GetSpeedCost).</summary>
        public double SpeedCost => GetSpeedCost(Type);

        // Level Properties - the cap depends on rarity (Common 10, Uncommon 20, Rare 30, Legendary 40)
        public int Level { get; set; }
        public int MaxLevel => LevelCaps.ForRarity(Rarity);

        // Experience System
        public int Experience { get; set; }

        /// <summary>
        /// The XP for the next level - the same flat cost at every level and every rarity
        /// (decided 2026-12-04: LevelingSystem.GearXPPerLevel - about 1 level per player level for
        /// gear used all the time). A rarer piece only goes further (cap 10/20/30/40). 0 at the cap.
        /// </summary>
        public int ExperienceToNextLevel => Level >= MaxLevel ? 0 : Progression.LevelingSystem.GearXPPerLevel;
        public bool ReadyForUpgrade { get; private set; }  // True when XP requirement is met

        // Base stats for level scaling
        private readonly int _baseDefense;

        /// <summary>
        /// Constructor for armor
        /// </summary>
        public Armor(
            string name,
            string description,
            ArmorType type,
            int defense,
            ItemRarity rarity = ItemRarity.Common,
            int level = 1,
            int value = 0
        ) : base(name, description, rarity, ItemCategory.Armor, value)
        {
            Type = type;
            Slot = ArmorSlot.FullSet;  // All armor is now full sets
            Level = Math.Clamp(level, 1, MaxLevel);

            // Store base stats for scaling calculations
            _baseDefense = defense;

            // Apply level scaling
            UpdateStatsForLevel();

            // Initialize experience system
            Experience = 0;
            ReadyForUpgrade = false;

            // Gear never stacks (decided 2026-12-02): each piece has its own slot, XP and level
            IsStackable = false;
            MaxStackSize = 1;
        }

        /// <summary>
        /// Gain experience towards the next level - in a fight, LevelingSystem.ArmorXPPerHitTaken for each
        /// hit (2026-12-04). Quiet (it happens on every hit); only "ready to upgrade" is logged.
        /// Nothing more is gained while it waits for the blacksmith or at the cap.
        /// </summary>
        public void GainExperience(int amount)
        {
            if (Level >= MaxLevel || ReadyForUpgrade || amount <= 0)
            {
                return; // Already at max level or already ready for upgrade
            }

            Experience += amount;

            // Check if ready for upgrade
            if (Experience >= ExperienceToNextLevel)
            {
                ReadyForUpgrade = true;
                GameLog.Write($"⚒️  {GetDisplayName()} has enough experience! Take it to a blacksmith to upgrade (Cost: {GetUpgradeCost()} gold)");
            }
        }

        /// <summary>
        /// Restore the ReadyForUpgrade state (used by save system)
        /// </summary>
        internal void RestoreUpgradeReadyState()
        {
            if (Level < MaxLevel && Experience >= ExperienceToNextLevel)
            {
                ReadyForUpgrade = true;
            }
        }

        /// <summary>
        /// Calculate the gold cost to upgrade at blacksmith
        /// Cost scales with level and rarity
        /// </summary>
        public int GetUpgradeCost()
        {
            if (!ReadyForUpgrade || Level >= MaxLevel)
            {
                return 0;
            }

            // Base cost: 30 gold per level
            int baseCost = 30 * (Level + 1);

            // Rarity multiplier
            double rarityMultiplier = Rarity switch
            {
                ItemRarity.Common => 1.0,
                ItemRarity.Uncommon => 1.5,
                ItemRarity.Rare => 2.0,
                ItemRarity.Legendary => 5.0,
                _ => 1.0
            };

            return (int)(baseCost * rarityMultiplier);
        }

        /// <summary>
        /// Complete the upgrade at the blacksmith (requires gold payment)
        /// This should be called by the blacksmith NPC/shop after taking payment
        /// </summary>
        public bool CompleteUpgrade()
        {
            if (!ReadyForUpgrade || Level >= MaxLevel)
            {
                return false;
            }

            Experience -= ExperienceToNextLevel; // Before the level goes up (the cost is 0 at the cap)
            Level++;
            ReadyForUpgrade = false;

            UpdateStatsForLevel();
            GameLog.Write($"⚒️  {GetDisplayName()} has been upgraded! Now at +{Level}!");
            return true;
        }

        /// <summary>
        /// Update armor stats based on current level
        /// Scales defense with level
        /// </summary>
        private void UpdateStatsForLevel()
        {
            // Scale defense with level
            // Every 10 levels adds roughly 10% to base defense
            float levelScaling = 1.0f + ((Level - 1) * 0.01f);

            Defense = (int)(_baseDefense * levelScaling);
        }

        /// <summary>
        /// Check if armor can level up
        /// </summary>
        public bool CanLevelUp()
        {
            return Level < MaxLevel;
        }

        /// <summary>
        /// Get level progress percentage (for UI)
        /// </summary>
        public float GetLevelProgress()
        {
            return (float)Level / MaxLevel;
        }

        /// <summary>
        /// Override display name to include level
        /// </summary>
        public override string GetDisplayName()
        {
            string rarityPrefix = Rarity switch
            {
                ItemRarity.Common => "",
                ItemRarity.Uncommon => "[U] ",
                ItemRarity.Rare => "[R] ",
                ItemRarity.Legendary => "[L] ",
                _ => ""
            };

            return $"{rarityPrefix}{Name} +{Level}";
        }

        /// <summary>
        /// Override GetInfo to include armor-specific stats
        /// </summary>
        public override string GetInfo()
        {
            string info = $"{GetDisplayName()}\n";
            info += $"{Description}\n";
            info += $"Type: {Type}\n";
            info += $"Slot: {Slot}\n";
            if (SpeedCost < 0) info += $"Speed: {SpeedCost * 100:F0}%\n";
            info += $"Rarity: {Rarity}\n";
            info += $"Level: {Level}/{MaxLevel}\n";

            // Show experience progress
            if (Level < MaxLevel)
            {
                if (ReadyForUpgrade)
                {
                    info += $"⚒️  READY FOR UPGRADE! (Cost: {GetUpgradeCost()} gold at blacksmith)\n";
                }
                else
                {
                    info += $"Experience: {Experience}/{ExperienceToNextLevel}\n";
                }
            }

            info += $"Defense: {Defense}\n";
            info += $"Value: {Value} gold\n";

            return info;
        }

        /// <summary>
        /// Armor modifies player's defense stats when equipped
        /// </summary>
        public override void ModifyStat(Entities.Player.Player player)
        {
            // This is called when armor is equipped
            // The actual stat modification should be handled by the player's equipment system
            // This method exists to satisfy the abstract requirement from Item base class
        }
    }
}