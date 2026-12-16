using System;
using System.Collections.Generic;
using System.Linq;
using GameLogic.Items;

namespace GameLogic.Progression
{
    /// <summary>
    /// Types of loot sources
    /// </summary>
    public enum LootSourceType
    {
        Enemy,          // Dropped by enemies
        Chest,          // Found in chests
        Boss,           // Boss-specific loot
        Quest,          // Quest rewards
        Shop,           // Merchant inventory
        Crafting        // Crafting results
    }

    /// <summary>
    /// Represents a single loot entry with weight and conditions
    /// </summary>
    public class LootEntry
    {
        public ItemCategory Category { get; set; }
        public ItemRarity MinRarity { get; set; }
        public ItemRarity MaxRarity { get; set; }
        public int Weight { get; set; }              // Higher weight = more common
        public int MinLevel { get; set; }            // Minimum item level
        public int MaxLevel { get; set; }            // Maximum item level
        public int MinQuantity { get; set; }         // For stackable items
        public int MaxQuantity { get; set; }
        public string SpecificItem { get; set; }     // For guaranteed specific items

        public LootEntry(
            ItemCategory category,
            int weight,
            ItemRarity minRarity = ItemRarity.Common,
            ItemRarity maxRarity = ItemRarity.Legendary,
            int minLevel = 1,
            int maxLevel = LevelCaps.MaxLevel,
            int minQuantity = 1,
            int maxQuantity = 1,
            string specificItem = null)
        {
            Category = category;
            Weight = weight;
            MinRarity = minRarity;
            MaxRarity = maxRarity;
            MinLevel = minLevel;
            MaxLevel = maxLevel;
            MinQuantity = minQuantity;
            MaxQuantity = maxQuantity;
            SpecificItem = specificItem;
        }
    }

    /// <summary>
    /// Loot table configuration for a specific source
    /// </summary>
    public class LootTable
    {
        public string Name { get; set; }
        public LootSourceType SourceType { get; set; }
        public List<LootEntry> Entries { get; set; }

        // Gold drop range
        public int MinGold { get; set; }
        public int MaxGold { get; set; }

        // Rarity probability modifiers (0.0 - 1.0)
        public float CommonChance { get; set; } = 0.60f;    // 60%
        public float UncommonChance { get; set; } = 0.25f;  // 25%
        public float RareChance { get; set; } = 0.14f;      // 14% (took Epic's 4% when Epic was removed, 2026-10-22)
        public float LegendaryChance { get; set; } = 0.01f; // 1%

        // Drop settings
        public int MinDrops { get; set; } = 1;
        public int MaxDrops { get; set; } = 1;
        public float NothingDropChance { get; set; } = 0.0f; // Chance to drop nothing

        /// <summary>
        /// A component group this source drops at FavouredComponentWeight (2x) - set from the
        /// enemy for a fight (EnemyProfile.FavouredComponentGroup, 2026-12-16). Null = none.
        /// </summary>
        public SpellComponentGroup? FavouredComponentGroup { get; set; }

        public LootTable(string name, LootSourceType sourceType)
        {
            Name = name;
            SourceType = sourceType;
            Entries = new List<LootEntry>();
        }

        public void AddEntry(LootEntry entry)
        {
            Entries.Add(entry);
        }
    }

    /// <summary>
    /// Result of a loot roll
    /// </summary>
    public class LootResult
    {
        public List<Item> Items { get; set; }
        public int Gold { get; set; }

        // Items that didn't fit in the bag (chests leave them behind)
        public List<Item> ItemsLeftBehind { get; set; }

        public LootResult()
        {
            Items = new List<Item>();
            Gold = 0;
            ItemsLeftBehind = new List<Item>();
        }

        public void AddItem(Item item)
        {
            Items.Add(item);
        }
    }

    /// <summary>
    /// Loot generation system
    /// Generates loot based on context (player level, area, difficulty)
    /// </summary>
    public class LootGenerator
    {
        private Random _rng;

        public LootGenerator(Random rng = null)
        {
            _rng = rng ?? new Random();
        }

        /// <summary>
        /// Generate loot from a loot table
        /// </summary>
        public LootResult GenerateLoot(
            LootTable table,
            int playerLevel,
            float luckModifier = 1.0f,
            int areaLevel = 0)
        {
            var result = new LootResult();

            // Check if nothing drops
            if (_rng.NextDouble() < table.NothingDropChance)
            {
                return result; // Empty result
            }

            // Generate gold
            if (table.MaxGold > 0)
            {
                // Scale gold to player/area level
                int levelMultiplier = Math.Max(playerLevel, areaLevel);
                int scaledMinGold = table.MinGold + (levelMultiplier / 2);
                int scaledMaxGold = table.MaxGold + levelMultiplier;

                result.Gold = _rng.Next(scaledMinGold, scaledMaxGold + 1);
            }

            // Determine number of item drops
            int numDrops = _rng.Next(table.MinDrops, table.MaxDrops + 1);

            // Generate each item drop
            for (int i = 0; i < numDrops; i++)
            {
                var item = GenerateSingleItem(table, playerLevel, luckModifier, areaLevel);
                if (item != null)
                {
                    result.AddItem(item);
                }
            }

            return result;
        }

        /// <summary>
        /// Generate a single item from the loot table
        /// </summary>
        private Item GenerateSingleItem(
            LootTable table,
            int playerLevel,
            float luckModifier,
            int areaLevel)
        {
            if (table.Entries.Count == 0)
                return null;

            // Select a loot entry based on weights
            var selectedEntry = SelectWeightedEntry(table.Entries);
            if (selectedEntry == null)
                return null;

            // Determine item level (based on player level and area level)
            int itemLevel = CalculateItemLevel(
                playerLevel,
                areaLevel,
                selectedEntry.MinLevel,
                selectedEntry.MaxLevel);

            // Determine item rarity (affected by luck)
            ItemRarity rarity = DetermineRarity(
                table,
                luckModifier,
                selectedEntry.MinRarity,
                selectedEntry.MaxRarity);

            // Generate the specific item
            Item item = null;

            try
            {
                // Check for specific item override
                if (!string.IsNullOrEmpty(selectedEntry.SpecificItem))
                {
                    item = ItemDatabase.GetItemByName(selectedEntry.SpecificItem, itemLevel);
                    if (item is Weapon namedWeapon) namedWeapon.PreRollUpgrades(_rng); // Like any dropped weapon
                }
                else if (selectedEntry.Category == ItemCategory.SpellComponent)
                {
                    // Components keep their fixed rarity - the roll picks which one drops.
                    // A shop (the Shop Keeper) only stocks the components he sells.
                    item = ItemDatabase.GetRandomSpellComponent(_rng, rarity,
                        soldBy: table.SourceType == LootSourceType.Shop ? ComponentTrader.ShopKeeper : (ComponentTrader?)null,
                        favoured: table.FavouredComponentGroup);
                }
                else if (selectedEntry.Category == ItemCategory.Ammunition)
                {
                    // Boon's special bolts (decided 2026-11-19): shops sell Piercing and Pinning;
                    // Fire, Ice and Acid only come from chests and drops
                    var bolts = table.SourceType == LootSourceType.Shop ? Ammunition.SoldInShops : Ammunition.FoundOnly;
                    item = new Ammunition(bolts[_rng.Next(bolts.Count)]);
                }
                else
                {
                    // An item that really has the rolled rarity (2026-12-02 - it used to be a
                    // random item relabelled, so a "Legendary" Rusty Sword could drop).
                    // A named item (SpecificItem) keeps its own rarity.
                    item = ItemDatabase.GetRandomItem(selectedEntry.Category, _rng, itemLevel, rarity, shopStock: table.SourceType == LootSourceType.Shop);
                }

                // A low-rarity item's level cap can be below the rolled level
                if (item is Weapon weapon && weapon.Level > weapon.MaxLevel)
                    weapon.Level = weapon.MaxLevel;
                else if (item is Armor armor && armor.Level > armor.MaxLevel)
                    armor.Level = armor.MaxLevel;

                // Set quantity for stackable items. A dropped component gives 1-3 of a Common
                // or 1 of anything rarer (decided 2026-11-23); shop stock keeps the entry's amounts.
                if (item is SpellComponent droppedComponent && table.SourceType != LootSourceType.Shop)
                {
                    item.Quantity = SpellComponent.RollDropAmount(droppedComponent.Type, _rng);
                }
                else if (item.IsStackable)
                {
                    int quantity = _rng.Next(selectedEntry.MinQuantity, selectedEntry.MaxQuantity + 1);
                    item.Quantity = quantity;
                }
            }
            catch (Exception)
            {
                // If item generation fails, return null
                return null;
            }

            return item;
        }

        /// <summary>
        /// Select a weighted entry from the list
        /// </summary>
        private LootEntry SelectWeightedEntry(List<LootEntry> entries)
        {
            int totalWeight = entries.Sum(e => e.Weight);
            if (totalWeight <= 0)
                return null;

            int roll = _rng.Next(0, totalWeight);
            int currentWeight = 0;

            foreach (var entry in entries)
            {
                currentWeight += entry.Weight;
                if (roll < currentWeight)
                {
                    return entry;
                }
            }

            return entries.Last(); // Fallback
        }

        /// <summary>
        /// Calculate item level based on player/area level
        /// </summary>
        private int CalculateItemLevel(int playerLevel, int areaLevel, int minLevel, int maxLevel)
        {
            // Use the higher of player level or area level
            int baseLevel = Math.Max(playerLevel, areaLevel);

            // Add some variance (±3 levels)
            int variance = _rng.Next(-3, 4);
            int itemLevel = baseLevel + variance;

            // Clamp to min/max bounds
            itemLevel = Math.Clamp(itemLevel, minLevel, maxLevel);

            return itemLevel;
        }

        /// <summary>
        /// Determine item rarity based on loot table probabilities and luck
        /// </summary>
        private ItemRarity DetermineRarity(
            LootTable table,
            float luckModifier,
            ItemRarity minRarity,
            ItemRarity maxRarity)
        {
            // Apply luck modifier to rarity chances (higher luck = better odds)
            float legendaryChance = table.LegendaryChance * luckModifier;
            float rareChance = table.RareChance * luckModifier;
            float uncommonChance = table.UncommonChance * luckModifier;
            float commonChance = table.CommonChance;

            // Normalize if luck pushed total over 1.0
            float total = legendaryChance + rareChance + uncommonChance + commonChance;
            if (total > 1.0f)
            {
                legendaryChance /= total;
                rareChance /= total;
                uncommonChance /= total;
                commonChance /= total;
            }

            // Roll for rarity
            double roll = _rng.NextDouble();
            ItemRarity rarity;

            if (roll < legendaryChance)
                rarity = ItemRarity.Legendary;
            else if (roll < legendaryChance + rareChance)
                rarity = ItemRarity.Rare;
            else if (roll < legendaryChance + rareChance + uncommonChance)
                rarity = ItemRarity.Uncommon;
            else
                rarity = ItemRarity.Common;

            // Clamp to min/max bounds
            if (rarity < minRarity)
                rarity = minRarity;
            if (rarity > maxRarity)
                rarity = maxRarity;

            return rarity;
        }
    }

    /// <summary>
    /// Predefined loot table templates
    /// </summary>
    public static class LootTableTemplates
    {
        /// <summary>
        /// Basic enemy loot table (low-level mobs)
        /// </summary>
        public static LootTable CreateBasicEnemyLoot()
        {
            var table = new LootTable("Basic Enemy", LootSourceType.Enemy)
            {
                MinGold = 5,
                MaxGold = 15,
                MinDrops = 0,
                MaxDrops = 1,
                NothingDropChance = 0.3f, // 30% chance to drop nothing
                CommonChance = 0.70f,
                UncommonChance = 0.25f,
                RareChance = 0.05f,
                LegendaryChance = 0.0f
            };

            table.AddEntry(new LootEntry(ItemCategory.Consumable, weight: 50, maxLevel: 10));
            table.AddEntry(new LootEntry(ItemCategory.Weapon, weight: 20, maxRarity: ItemRarity.Uncommon));
            table.AddEntry(new LootEntry(ItemCategory.Armor, weight: 20, maxRarity: ItemRarity.Uncommon));
            table.AddEntry(new LootEntry(ItemCategory.SpellComponent, weight: 30)); // placeholder weight; the amount comes from the rarity (SpellComponent.RollDropAmount)
            table.AddEntry(new LootEntry(ItemCategory.Ammunition, weight: 8, minQuantity: 1, maxQuantity: 2)); // Fire/Ice/Acid bolts - placeholder weight

            return table;
        }

        /// <summary>
        /// Elite enemy loot table (stronger enemies)
        /// </summary>
        public static LootTable CreateEliteEnemyLoot()
        {
            var table = new LootTable("Elite Enemy", LootSourceType.Enemy)
            {
                MinGold = 20,
                MaxGold = 50,
                MinDrops = 1,
                MaxDrops = 2,
                NothingDropChance = 0.0f,
                CommonChance = 0.40f,
                UncommonChance = 0.35f,
                RareChance = 0.25f,     // includes the old Epic 5%
                LegendaryChance = 0.0f
            };

            table.AddEntry(new LootEntry(ItemCategory.Weapon, weight: 35, maxRarity: ItemRarity.Rare));
            table.AddEntry(new LootEntry(ItemCategory.Armor, weight: 35, maxRarity: ItemRarity.Rare));
            table.AddEntry(new LootEntry(ItemCategory.Consumable, weight: 30, maxLevel: 10, minQuantity: 1, maxQuantity: 3));
            table.AddEntry(new LootEntry(ItemCategory.SpellComponent, weight: 25)); // placeholder weight; the amount comes from the rarity (SpellComponent.RollDropAmount)
            table.AddEntry(new LootEntry(ItemCategory.Ammunition, weight: 10, minQuantity: 1, maxQuantity: 3)); // Fire/Ice/Acid bolts - placeholder weight

            return table;
        }

        /// <summary>
        /// Boss loot table (guaranteed good loot)
        /// </summary>
        public static LootTable CreateBossLoot()
        {
            var table = new LootTable("Boss", LootSourceType.Boss)
            {
                MinGold = 100,
                MaxGold = 300,
                MinDrops = 2,
                MaxDrops = 4,
                NothingDropChance = 0.0f,
                CommonChance = 0.10f,
                UncommonChance = 0.30f,
                RareChance = 0.55f,     // includes the old Epic 20%
                LegendaryChance = 0.05f
            };

            table.AddEntry(new LootEntry(ItemCategory.Weapon, weight: 40, minRarity: ItemRarity.Uncommon));
            table.AddEntry(new LootEntry(ItemCategory.Armor, weight: 40, minRarity: ItemRarity.Uncommon));
            table.AddEntry(new LootEntry(ItemCategory.Consumable, weight: 20, minLevel: 5, maxLevel: 10, minQuantity: 2, maxQuantity: 5));
            table.AddEntry(new LootEntry(ItemCategory.SpellComponent, weight: 15)); // placeholder weight; the amount comes from the rarity (SpellComponent.RollDropAmount)
            table.AddEntry(new LootEntry(ItemCategory.Ammunition, weight: 10, minQuantity: 2, maxQuantity: 4)); // Fire/Ice/Acid bolts - placeholder weight

            return table;
        }

        /// <summary>
        /// Chest loot table
        /// </summary>
        public static LootTable CreateChestLoot()
        {
            var table = new LootTable("Chest", LootSourceType.Chest)
            {
                MinGold = 30,
                MaxGold = 100,
                MinDrops = 1,
                MaxDrops = 3,
                NothingDropChance = 0.05f,
                CommonChance = 0.50f,
                UncommonChance = 0.30f,
                RareChance = 0.19f,     // includes the old Epic 4%
                LegendaryChance = 0.01f
            };

            table.AddEntry(new LootEntry(ItemCategory.Weapon, weight: 30));
            table.AddEntry(new LootEntry(ItemCategory.Armor, weight: 30));
            table.AddEntry(new LootEntry(ItemCategory.Consumable, weight: 40, minQuantity: 1, maxQuantity: 5));
            table.AddEntry(new LootEntry(ItemCategory.SpellComponent, weight: 30)); // placeholder weight; the amount comes from the rarity (SpellComponent.RollDropAmount)
            table.AddEntry(new LootEntry(ItemCategory.Ammunition, weight: 15, minQuantity: 1, maxQuantity: 3)); // Fire/Ice/Acid bolts - placeholder weight

            return table;
        }

        /// <summary>
        /// Pick the right enemy loot table for a given enemy classification
        /// </summary>
        public static LootTable CreateForEnemyType(Entities.Enemies.EnemyType type)
        {
            return type switch
            {
                Entities.Enemies.EnemyType.Elite => CreateEliteEnemyLoot(),
                Entities.Enemies.EnemyType.Miniboss => CreateEliteEnemyLoot(),
                Entities.Enemies.EnemyType.Boss => CreateBossLoot(),
                _ => CreateBasicEnemyLoot()
            };
        }

        /// <summary>
        /// Shop inventory loot table - no gold or "nothing" entries since every roll
        /// must produce a sellable item. Rarity odds scale up with shop tier (1-5).
        /// </summary>
        public static LootTable CreateShopInventory(int shopTier)
        {
            shopTier = Math.Clamp(shopTier, 1, 5);
            float t = (shopTier - 1) / 4f; // 0.0 at tier 1, 1.0 at tier 5

            var table = new LootTable($"Shop Tier {shopTier}", LootSourceType.Shop)
            {
                MinGold = 0,
                MaxGold = 0,
                NothingDropChance = 0.0f,
                CommonChance = Lerp(0.70f, 0.20f, t),
                UncommonChance = Lerp(0.25f, 0.35f, t),
                RareChance = Lerp(0.05f, 0.42f, t),    // includes the old Epic 0-12%
                LegendaryChance = Lerp(0.0f, 0.03f, t)
            };

            table.AddEntry(new LootEntry(ItemCategory.Weapon, weight: 35));
            table.AddEntry(new LootEntry(ItemCategory.Armor, weight: 35));
            table.AddEntry(new LootEntry(ItemCategory.Consumable, weight: 30, minQuantity: 1, maxQuantity: 5));
            // Only the components the Shop Keeper sells - LootGenerator filters on the Shop source type
            table.AddEntry(new LootEntry(ItemCategory.SpellComponent, weight: 20, minQuantity: 1, maxQuantity: 5)); // placeholder weight
            table.AddEntry(new LootEntry(ItemCategory.Ammunition, weight: 15, minQuantity: 3, maxQuantity: 5)); // Piercing/Pinning bolts only - placeholder weight

            return table;
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}