using System;
using System.Collections.Generic;
using System.Linq;

namespace GameLogic.Items
{
    /// <summary>
    /// Every spell component (41 - docs/spell_list.md). Spells (not built yet) will spend
    /// these when cast. Each belongs to a SpellComponentGroup.
    /// </summary>
    public enum SpellComponentType
    {
        // Rare (the crystal group)
        NegativityCrystal,
        PhoenixEmber,       // Added 2026-11-24 for Rekindle - drops only

        // Lucky components
        Ladybug,
        Horseshoe,
        Bamboo,
        Acorns,
        Fish,
        Jade,

        // Unlucky components
        BlackCatFur,
        BrokenMirror,
        RavenFeather,

        // Mushrooms
        Spotshroom,
        Poisonshroom,
        Fairyshroom,
        Haleshroom,
        Flatshroom,
        Shieldshroom,
        Strengthshroom,

        // Fruits
        Blackberries,
        Blueberries,
        Roseberries,
        Nanaberries,
        Melonberries,
        Appleberries,
        Honeyberries,

        // Bugs
        Berylflies,
        Crystacricket,
        Rubeetles,
        Draviteflies,
        Amberbees,
        Sapphider,
        Opalant,

        // Herbs
        ForestFern,
        EmeraldFronds,
        Lavenjade,
        Kellycones,
        Kombuthyme,
        LaurelScales,
        Mossmary,
        MyrtleNeedles,
        Min
    }

    /// <summary>
    /// The 7 component groups (decided 2026-11-23). A spell's 4th slot can ask for "any" of a
    /// group (e.g. any bug). Rare is the crystal group - the Negativity Crystal and the
    /// Phoenix Ember.
    /// </summary>
    public enum SpellComponentGroup
    {
        Rare,
        Lucky,
        Unlucky,
        Mushrooms,
        Berries,
        Bugs,
        Herbs
    }

    /// <summary>
    /// Who sells a component (decided 2026-11-23): the Shop Keeper sells the Commons
    /// (mushrooms, berries, herbs - 5 gold), the magic component seller the Uncommons (bugs,
    /// lucky and unlucky charms - 20 gold), and the Rares are never sold. Everything can drop.
    /// </summary>
    public enum ComponentTrader
    {
        NotSold,
        ShopKeeper,
        MagicComponentSeller
    }

    /// <summary>
    /// A physical component spells need to be cast. Stackable, kept in the shared party bag.
    /// Unlike gear, a component's rarity is fixed - loot rolls pick which component drops
    /// rather than changing its rarity.
    /// </summary>
    public class SpellComponent : Item
    {
        // Rarity, group and who sells it are decided (2026-11-23); descriptions are placeholders
        // for the writing pass. Price comes from the rarity (GetValue).
        private static readonly Dictionary<SpellComponentType, (string Name, string Description, ItemRarity Rarity, SpellComponentGroup Group, ComponentTrader SoldBy)> Data = new()
        {
            [SpellComponentType.NegativityCrystal] = ("Negativity Crystal", "A crystal that increases negative probability.", ItemRarity.Rare, SpellComponentGroup.Rare, ComponentTrader.NotSold),
            [SpellComponentType.PhoenixEmber] = ("Phoenix Ember", "An ember that never goes out. Rekindle's key component.", ItemRarity.Rare, SpellComponentGroup.Rare, ComponentTrader.NotSold),

            [SpellComponentType.Ladybug] = ("Ladybug", "A lucky component.", ItemRarity.Uncommon, SpellComponentGroup.Lucky, ComponentTrader.MagicComponentSeller),
            [SpellComponentType.Horseshoe] = ("Horseshoe", "A lucky component.", ItemRarity.Uncommon, SpellComponentGroup.Lucky, ComponentTrader.MagicComponentSeller),
            [SpellComponentType.Bamboo] = ("Bamboo", "A lucky component.", ItemRarity.Uncommon, SpellComponentGroup.Lucky, ComponentTrader.MagicComponentSeller),
            [SpellComponentType.Acorns] = ("Acorns", "A lucky component.", ItemRarity.Uncommon, SpellComponentGroup.Lucky, ComponentTrader.MagicComponentSeller),
            [SpellComponentType.Fish] = ("Fish", "A lucky component.", ItemRarity.Uncommon, SpellComponentGroup.Lucky, ComponentTrader.MagicComponentSeller),
            [SpellComponentType.Jade] = ("Jade", "A lucky component.", ItemRarity.Uncommon, SpellComponentGroup.Lucky, ComponentTrader.MagicComponentSeller),

            [SpellComponentType.BlackCatFur] = ("Black Cat Fur", "An unlucky component.", ItemRarity.Uncommon, SpellComponentGroup.Unlucky, ComponentTrader.MagicComponentSeller),
            [SpellComponentType.BrokenMirror] = ("Broken Mirror", "An unlucky component.", ItemRarity.Uncommon, SpellComponentGroup.Unlucky, ComponentTrader.MagicComponentSeller),
            [SpellComponentType.RavenFeather] = ("Raven Feather", "An unlucky component.", ItemRarity.Uncommon, SpellComponentGroup.Unlucky, ComponentTrader.MagicComponentSeller),

            [SpellComponentType.Spotshroom] = ("Spotshroom", "A mushroom.", ItemRarity.Common, SpellComponentGroup.Mushrooms, ComponentTrader.ShopKeeper),
            [SpellComponentType.Poisonshroom] = ("Poisonshroom", "A mushroom.", ItemRarity.Common, SpellComponentGroup.Mushrooms, ComponentTrader.ShopKeeper),
            [SpellComponentType.Fairyshroom] = ("Fairyshroom", "A mushroom.", ItemRarity.Common, SpellComponentGroup.Mushrooms, ComponentTrader.ShopKeeper),
            [SpellComponentType.Haleshroom] = ("Haleshroom", "A mushroom.", ItemRarity.Common, SpellComponentGroup.Mushrooms, ComponentTrader.ShopKeeper),
            [SpellComponentType.Flatshroom] = ("Flatshroom", "A mushroom.", ItemRarity.Common, SpellComponentGroup.Mushrooms, ComponentTrader.ShopKeeper),
            [SpellComponentType.Shieldshroom] = ("Shieldshroom", "A mushroom.", ItemRarity.Common, SpellComponentGroup.Mushrooms, ComponentTrader.ShopKeeper),
            [SpellComponentType.Strengthshroom] = ("Strengthshroom", "A mushroom.", ItemRarity.Common, SpellComponentGroup.Mushrooms, ComponentTrader.ShopKeeper),

            [SpellComponentType.Blackberries] = ("Blackberries", "A fruit.", ItemRarity.Common, SpellComponentGroup.Berries, ComponentTrader.ShopKeeper),
            [SpellComponentType.Blueberries] = ("Blueberries", "A fruit.", ItemRarity.Common, SpellComponentGroup.Berries, ComponentTrader.ShopKeeper),
            [SpellComponentType.Roseberries] = ("Roseberries", "A fruit.", ItemRarity.Common, SpellComponentGroup.Berries, ComponentTrader.ShopKeeper),
            [SpellComponentType.Nanaberries] = ("Nanaberries", "A fruit.", ItemRarity.Common, SpellComponentGroup.Berries, ComponentTrader.ShopKeeper),
            [SpellComponentType.Melonberries] = ("Melonberries", "A fruit.", ItemRarity.Common, SpellComponentGroup.Berries, ComponentTrader.ShopKeeper),
            [SpellComponentType.Appleberries] = ("Appleberries", "A fruit.", ItemRarity.Common, SpellComponentGroup.Berries, ComponentTrader.ShopKeeper),
            [SpellComponentType.Honeyberries] = ("Honeyberries", "A fruit.", ItemRarity.Common, SpellComponentGroup.Berries, ComponentTrader.ShopKeeper),

            [SpellComponentType.Berylflies] = ("Berylflies", "A bug.", ItemRarity.Uncommon, SpellComponentGroup.Bugs, ComponentTrader.MagicComponentSeller),
            [SpellComponentType.Crystacricket] = ("Crystacricket", "A bug.", ItemRarity.Uncommon, SpellComponentGroup.Bugs, ComponentTrader.MagicComponentSeller),
            [SpellComponentType.Rubeetles] = ("Rubeetles", "A bug.", ItemRarity.Uncommon, SpellComponentGroup.Bugs, ComponentTrader.MagicComponentSeller),
            [SpellComponentType.Draviteflies] = ("Draviteflies", "A bug.", ItemRarity.Uncommon, SpellComponentGroup.Bugs, ComponentTrader.MagicComponentSeller),
            [SpellComponentType.Amberbees] = ("Amberbees", "A bug.", ItemRarity.Uncommon, SpellComponentGroup.Bugs, ComponentTrader.MagicComponentSeller),
            [SpellComponentType.Sapphider] = ("Sapphider", "A bug.", ItemRarity.Uncommon, SpellComponentGroup.Bugs, ComponentTrader.MagicComponentSeller),
            [SpellComponentType.Opalant] = ("Opalant", "A bug.", ItemRarity.Uncommon, SpellComponentGroup.Bugs, ComponentTrader.MagicComponentSeller),

            [SpellComponentType.ForestFern] = ("Forest Fern", "An herb.", ItemRarity.Common, SpellComponentGroup.Herbs, ComponentTrader.ShopKeeper),
            [SpellComponentType.EmeraldFronds] = ("Emerald Fronds", "An herb.", ItemRarity.Common, SpellComponentGroup.Herbs, ComponentTrader.ShopKeeper),
            [SpellComponentType.Lavenjade] = ("Lavenjade", "An herb.", ItemRarity.Common, SpellComponentGroup.Herbs, ComponentTrader.ShopKeeper),
            [SpellComponentType.Kellycones] = ("Kellycones", "An herb.", ItemRarity.Common, SpellComponentGroup.Herbs, ComponentTrader.ShopKeeper),
            [SpellComponentType.Kombuthyme] = ("Kombuthyme", "An herb.", ItemRarity.Common, SpellComponentGroup.Herbs, ComponentTrader.ShopKeeper),
            [SpellComponentType.LaurelScales] = ("Laurel Scales", "An herb.", ItemRarity.Common, SpellComponentGroup.Herbs, ComponentTrader.ShopKeeper),
            [SpellComponentType.Mossmary] = ("Mossmary", "An herb.", ItemRarity.Common, SpellComponentGroup.Herbs, ComponentTrader.ShopKeeper),
            [SpellComponentType.MyrtleNeedles] = ("Myrtle Needles", "An herb.", ItemRarity.Common, SpellComponentGroup.Herbs, ComponentTrader.ShopKeeper),
            [SpellComponentType.Min] = ("Min", "An herb.", ItemRarity.Common, SpellComponentGroup.Herbs, ComponentTrader.ShopKeeper),
        };

        public SpellComponentType Type { get; }

        /// <summary>The component's group (for "any bug" spell slots).</summary>
        public SpellComponentGroup Group { get; }

        /// <summary>Who sells it - NotSold for the drops-only Rares.</summary>
        public ComponentTrader SoldBy { get; }

        /// <summary>
        /// Whether any trader sells this component (SoldBy isn't NotSold).
        /// (Every item in the bag can still be sold back to a trader - that's IsSellable.)
        /// </summary>
        public bool IsPurchasable => SoldBy != ComponentTrader.NotSold;

        public SpellComponent(SpellComponentType type, int quantity = 1)
            : base(Data[type].Name, Data[type].Description, Data[type].Rarity, ItemCategory.SpellComponent, GetValue(Data[type].Rarity))
        {
            Type = type;
            Group = Data[type].Group;
            SoldBy = Data[type].SoldBy;
            IsStackable = true;
            MaxStackSize = 99;
            Quantity = quantity;
        }

        public static string GetName(SpellComponentType type) => Data[type].Name;

        public static ItemRarity GetRarity(SpellComponentType type) => Data[type].Rarity;

        public static SpellComponentGroup GetGroup(SpellComponentType type) => Data[type].Group;

        public static ComponentTrader GetSoldBy(SpellComponentType type) => Data[type].SoldBy;

        /// <summary>
        /// Every component type, or only the ones this trader sells
        /// </summary>
        public static List<SpellComponentType> GetAllTypes(ComponentTrader? soldBy = null)
        {
            return Data.Keys.Where(t => soldBy == null || Data[t].SoldBy == soldBy.Value).ToList();
        }

        /// <summary>Every component in a group.</summary>
        public static List<SpellComponentType> GetGroupTypes(SpellComponentGroup group)
        {
            return Data.Keys.Where(t => Data[t].Group == group).ToList();
        }

        /// <summary>
        /// How many of a component one drop gives (decided 2026-11-23): 1-3 of a Common, 1 of
        /// anything rarer. Shop stock isn't a drop - it keeps its own amounts.
        /// </summary>
        public static int RollDropAmount(SpellComponentType type, Random rng)
        {
            return Data[type].Rarity == ItemRarity.Common ? rng.Next(1, 4) : 1;
        }

        /// <summary>
        /// Find a component type by its display name (case-insensitive)
        /// </summary>
        public static SpellComponentType? FindByName(string name)
        {
            foreach (var entry in Data)
            {
                if (entry.Value.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                    return entry.Key;
            }
            return null;
        }

        // Prices (decided 2026-11-23): Common 5, Uncommon 20. Rares are never sold - their
        // value only sets what they sell back for.
        private static int GetValue(ItemRarity rarity) => rarity switch
        {
            ItemRarity.Common => 5,
            ItemRarity.Uncommon => 20,
            ItemRarity.Rare => 40,
            ItemRarity.Legendary => 100,
            _ => 5
        };

        /// <summary>
        /// Components change no stats - they are spent by casting spells
        /// </summary>
        public override void ModifyStat(Entities.Player.Player player)
        {
        }

        public override string GetInfo()
        {
            string seller = SoldBy switch
            {
                ComponentTrader.ShopKeeper => "Sold by: the Shop Keeper\n",
                ComponentTrader.MagicComponentSeller => "Sold by: the magic component seller\n",
                _ => "Not sold by traders\n"
            };
            return base.GetInfo() + $"Group: {Group}\nUsed by: spells\n" + seller;
        }
    }
}
