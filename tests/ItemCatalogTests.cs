using System;
using System.Linq;
using Xunit;
using GameLogic.Core;
using GameLogic.Items;
using GameLogic.Abilities.WeaponMasteries;
using GameLogic.Entities.Player;
using GameLogic.Entities.NPCs.Companions;
using GameLogic.Systems;

namespace GameLogic.Tests
{
    /// <summary>
    /// The catalog trim (built 2026-12-02 - docs/catalog_trim.md): only the keep-list drops or
    /// is stocked, read from the items' own definitions; everything else stays dormant but can
    /// still be made by name. Staves and wands are dormant until after the MVP.
    /// </summary>
    public class ItemCatalogTests
    {
        [Fact]
        public void WeaponsInPlay_Are54_SixPerType_StavesAndWandsIncluded()
        {
            var weapons = ItemDatabase.GetAllWeapons();

            Assert.Equal(54, weapons.Count);
            Assert.Equal(54, weapons.Select(w => w.Name).Distinct().Count());
            Assert.Equal(9, weapons.Select(w => w.Type).Distinct().Count());
            Assert.Contains(weapons, w => w.Type == WeaponType.Staff);
            Assert.Contains(weapons, w => w.Type == WeaponType.Wand);

            foreach (var group in weapons.GroupBy(w => w.Type))
            {
                Assert.Equal(6, group.Count());
                Assert.Equal(2, group.Count(w => w.Rarity == ItemRarity.Common));
                Assert.Equal(2, group.Count(w => w.Rarity == ItemRarity.Uncommon));
                Assert.Equal(1, group.Count(w => w.Rarity == ItemRarity.Rare));
                Assert.Equal(1, group.Count(w => w.Rarity == ItemRarity.Legendary));
            }
        }

        [Fact]
        public void ArmorInPlay_Is24_SixPerWeight_NoRobesOrShields()
        {
            var armor = ItemDatabase.GetAllArmor();

            Assert.Equal(24, armor.Count);
            Assert.Equal(24, armor.Select(a => a.Name).Distinct().Count());
            Assert.DoesNotContain(armor, a => a.Type == ArmorType.Robe || a.Type == ArmorType.Shield);

            foreach (var group in armor.GroupBy(a => a.Type))
            {
                Assert.Equal(6, group.Count());
                Assert.Equal(2, group.Count(a => a.Rarity == ItemRarity.Common));
                Assert.Equal(2, group.Count(a => a.Rarity == ItemRarity.Uncommon));
                Assert.Equal(1, group.Count(a => a.Rarity == ItemRarity.Rare));
                Assert.Equal(1, group.Count(a => a.Rarity == ItemRarity.Legendary));
            }
        }

        [Fact]
        public void SignatureItems_NeverDrop_ButCanBeMade()
        {
            Assert.False(ItemDatabase.IsWeaponInPlay("Boon's Crossbow"));
            Assert.False(ItemDatabase.IsArmorInPlay("Royal Guard Mail"));

            var crossbow = ItemDatabase.GetWeapon("boon's crossbow");
            Assert.Equal(10, crossbow.MinDamage);
            Assert.Equal(20, crossbow.MaxDamage);
            Assert.Equal(95, crossbow.Accuracy);

            var mail = ItemDatabase.GetArmor("royal guard mail");
            Assert.Equal(ArmorType.Chainmail, mail.Type);
            Assert.Equal(ItemRarity.Uncommon, mail.Rarity);
            Assert.Equal(30, mail.Defense);
        }

        [Fact]
        public void DormantItems_StillLoadByName()
        {
            Assert.False(ItemDatabase.IsWeaponInPlay("Oak Staff"));
            Assert.Equal(WeaponType.Staff, ItemDatabase.GetWeapon("oak staff").Type);
            Assert.False(ItemDatabase.IsWeaponInPlay("Maple Wand"));
            Assert.Equal(WeaponType.Wand, ItemDatabase.GetWeapon("maple wand").Type);
        }

        [Fact]
        public void RandomWeaponsAndArmor_ComeFromTheKeepList()
        {
            var rng = new Random(11);
            for (int i = 0; i < 300; i++)
            {
                var weapon = ItemDatabase.GetRandomItem(ItemCategory.Weapon, rng);
                Assert.True(ItemDatabase.IsWeaponInPlay(weapon.Name), weapon.Name);
                var armor = ItemDatabase.GetRandomItem(ItemCategory.Armor, rng);
                Assert.True(ItemDatabase.IsArmorInPlay(armor.Name), armor.Name);
            }
        }

        [Theory]
        [InlineData(ItemRarity.Common)]
        [InlineData(ItemRarity.Uncommon)]
        [InlineData(ItemRarity.Rare)]
        [InlineData(ItemRarity.Legendary)]
        public void RandomItem_OfARarity_HasThatRarity(ItemRarity rarity)
        {
            var rng = new Random(3);
            for (int i = 0; i < 50; i++)
            {
                Assert.Equal(rarity, ItemDatabase.GetRandomItem(ItemCategory.Weapon, rng, rarity: rarity).Rarity);
                Assert.Equal(rarity, ItemDatabase.GetRandomItem(ItemCategory.Armor, rng, rarity: rarity).Rarity);
                Assert.Equal(rarity, ItemDatabase.GetRandomItem(ItemCategory.Consumable, rng, rarity: rarity).Rarity);
            }
        }

        [Fact]
        public void NearestRarity_FallsBackLowerFirst_ThenHigher()
        {
            var pool = new System.Collections.Generic.List<(string Name, ItemRarity Rarity)>
            {
                ("a", ItemRarity.Common),
                ("b", ItemRarity.Rare)
            };

            Assert.Equal("a", ItemDatabase.NearestRarity(pool, p => p.Rarity, ItemRarity.Uncommon).Single().Name); // Lower first
            Assert.Equal("b", ItemDatabase.NearestRarity(pool, p => p.Rarity, ItemRarity.Legendary).Single().Name);
            Assert.Equal(2, ItemDatabase.NearestRarity(pool, p => p.Rarity, null).Count);

            var rareOnly = pool.Where(p => p.Rarity == ItemRarity.Rare).ToList();
            Assert.Equal("b", ItemDatabase.NearestRarity(rareOnly, p => p.Rarity, ItemRarity.Common).Single().Name); // Then higher
        }

        [Fact]
        public void PreRolledUpgrades_LevelOneHasNone()
        {
            var sword = ItemDatabase.GetWeapon("iron sword", level: 1);
            sword.PreRollUpgrades(new Random(1));

            Assert.Equal(5, sword.MinDamage);
            Assert.Equal(12, sword.MaxDamage);
        }

        [Fact]
        public void PreRolledUpgrades_LevelNHasNMinus1_AndLevelAndXpStay()
        {
            // Level 10 - a Common's level cap
            var plain = ItemDatabase.GetWeapon("iron sword", level: 10);
            var sword = ItemDatabase.GetWeapon("iron sword", level: 10);
            sword.PreRollUpgrades(new Random(4));

            // An Iron Sword path adds at most 3 (min +1-2, shift +1/+1, max +1-3), so 9 upgrades
            // add up to 27 (less if min catches up with max and is held there)
            int gained = (sword.MinDamage + sword.MaxDamage) - (plain.MinDamage + plain.MaxDamage);
            Assert.InRange(gained, 1, 27);
            Assert.True(sword.MinDamage <= sword.MaxDamage);
            Assert.Equal(10, sword.Level);
            Assert.Equal(0, sword.Experience);
            Assert.False(sword.ReadyForUpgrade);
        }

        [Fact]
        public void PreRolledUpgrades_SameSeed_SameWeapon()
        {
            var a = ItemDatabase.GetWeapon("battle axe", level: 15);
            var b = ItemDatabase.GetWeapon("battle axe", level: 15);
            a.PreRollUpgrades(new Random(9));
            b.PreRollUpgrades(new Random(9));

            Assert.Equal(a.MinDamage, b.MinDamage);
            Assert.Equal(a.MaxDamage, b.MaxDamage);
        }

        [Fact]
        public void RandomWeapons_ComePreRolled()
        {
            var rng = new Random(21);
            for (int i = 0; i < 50; i++)
            {
                var weapon = (Weapon)ItemDatabase.GetRandomItem(ItemCategory.Weapon, rng, level: 10);
                var plain = ItemDatabase.GetWeapon(weapon.Name, weapon.Level);
                Assert.True(weapon.MinDamage + weapon.MaxDamage > plain.MinDamage + plain.MaxDamage, weapon.Name);
            }
        }

        [Theory]
        [InlineData("honey drop", 40)]      // 20% of 200
        [InlineData("sugar plum", 80)]      // 40%
        [InlineData("rock candy", 150)]     // 75%
        [InlineData("golden toffee", 199)]  // 100% - capped at max
        public void Sweets_HealAShareOfMaxHealth(string sweet, int expectedHealed)
        {
            var player = new Player("TestHero") { MaxHealth = 200, Health = 1 };
            var item = ItemDatabase.GetConsumable(sweet);

            item.UseOn(player);

            Assert.Equal(1 + expectedHealed, player.Health);
        }

        [Theory]
        [InlineData("minor health potion", "Honey Drop")]
        [InlineData("health potion", "Sugar Plum")]
        [InlineData("greater health potion", "Rock Candy")]
        [InlineData("elixir of vitality", "Golden Toffee")]
        public void OldPotionNames_BecomeSweets(string oldName, string newName)
        {
            Assert.Equal(newName, ItemDatabase.GetConsumable(oldName).Name);
        }

        [Fact]
        public void Sweets_AreAlwaysLevel1_AndGoldenToffeeSellsFor125()
        {
            var drop = ItemDatabase.GetConsumable("honey drop", level: 7);
            Assert.Equal(1, drop.Level);
            Assert.Equal(20, drop.EffectPower);
            Assert.Equal(15, drop.Value);
            Assert.Equal(40, ItemDatabase.GetConsumable("sugar plum").Value);
            Assert.Equal(100, ItemDatabase.GetConsumable("rock candy").Value);

            var toffee = ItemDatabase.GetConsumable("golden toffee");
            Assert.Equal(ItemRarity.Rare, toffee.Rarity);
            Assert.Equal(125, toffee.GetSellPrice());
        }

        [Fact]
        public void GoldenToffee_DropsButIsNeverStocked()
        {
            var rng = new Random(8);
            bool dropped = false;
            for (int i = 0; i < 200; i++)
            {
                var stock = ItemDatabase.GetRandomItem(ItemCategory.Consumable, rng, rarity: ItemRarity.Rare, shopStock: true);
                Assert.NotEqual("Golden Toffee", stock.Name);
                if (ItemDatabase.GetRandomItem(ItemCategory.Consumable, rng, rarity: ItemRarity.Rare).Name == "Golden Toffee") dropped = true;
            }
            Assert.True(dropped);
        }

        [Fact]
        public void BreadAndMeat_AreDormant()
        {
            var names = ItemDatabase.GetAllConsumables().Select(c => c.Name).ToList();
            Assert.DoesNotContain("Bread", names);
            Assert.DoesNotContain("Cooked Meat", names);
            Assert.DoesNotContain("Elixir of Vitality", names);
            Assert.Equal("Bread", ItemDatabase.GetConsumable("bread").Name); // Old saves still load it
        }

        [Fact]
        public void CombatElixirPotion_IsDormant_ItsASpellNow()
        {
            var names = ItemDatabase.GetAllConsumables().Select(c => c.Name).ToList();
            Assert.DoesNotContain("Combat Elixir", names);
            Assert.Equal("Combat Elixir", ItemDatabase.GetConsumable("combat elixir").Name); // Old saves still load it
        }

        [Fact]
        public void Components_Are41_InTheirGroups_WithTheirTraders()
        {
            var all = SpellComponent.GetAllTypes();
            Assert.Equal(41, all.Count);

            Assert.Equal(2, SpellComponent.GetGroupTypes(SpellComponentGroup.Rare).Count);
            Assert.Equal(6, SpellComponent.GetGroupTypes(SpellComponentGroup.Lucky).Count);
            Assert.Equal(3, SpellComponent.GetGroupTypes(SpellComponentGroup.Unlucky).Count);
            Assert.Equal(7, SpellComponent.GetGroupTypes(SpellComponentGroup.Mushrooms).Count);
            Assert.Equal(7, SpellComponent.GetGroupTypes(SpellComponentGroup.Berries).Count);
            Assert.Equal(7, SpellComponent.GetGroupTypes(SpellComponentGroup.Bugs).Count);
            Assert.Equal(9, SpellComponent.GetGroupTypes(SpellComponentGroup.Herbs).Count);

            foreach (var type in all)
            {
                var expected = SpellComponent.GetRarity(type) switch
                {
                    ItemRarity.Common => ComponentTrader.ShopKeeper,
                    ItemRarity.Uncommon => ComponentTrader.MagicComponentSeller,
                    _ => ComponentTrader.NotSold
                };
                Assert.Equal(expected, SpellComponent.GetSoldBy(type));
            }

            var ember = new SpellComponent(SpellComponentType.PhoenixEmber);
            Assert.Equal(ItemRarity.Rare, ember.Rarity);
            Assert.False(ember.IsPurchasable);
            Assert.Equal(5, new SpellComponent(SpellComponentType.Spotshroom).Value);
            Assert.Equal(20, new SpellComponent(SpellComponentType.Ladybug).Value);
        }

        [Fact]
        public void ShopKeeper_StocksOnlyHisComponents_AndARareDropIsCrystalOrEmber()
        {
            var rng = new Random(13);
            bool crystal = false, ember = false;
            for (int i = 0; i < 200; i++)
            {
                var stock = ItemDatabase.GetRandomSpellComponent(rng, ItemRarity.Rare, ComponentTrader.ShopKeeper);
                Assert.Equal(ComponentTrader.ShopKeeper, stock.SoldBy);

                var drop = ItemDatabase.GetRandomSpellComponent(rng, ItemRarity.Rare);
                Assert.Equal(ItemRarity.Rare, drop.Rarity);
                if (drop.Type == SpellComponentType.NegativityCrystal) crystal = true;
                if (drop.Type == SpellComponentType.PhoenixEmber) ember = true;
            }
            Assert.True(crystal);
            Assert.True(ember);
        }

        [Fact]
        public void ComponentDrops_Give1To3OfACommon_1OfAnythingRarer()
        {
            var generator = new GameLogic.Progression.LootGenerator(new Random(17));
            var table = new GameLogic.Progression.LootTable("Components", GameLogic.Progression.LootSourceType.Chest);
            table.AddEntry(new GameLogic.Progression.LootEntry(ItemCategory.SpellComponent, weight: 1));

            bool sawThree = false;
            for (int i = 0; i < 300; i++)
            {
                foreach (var item in generator.GenerateLoot(table, playerLevel: 5).Items)
                {
                    if (item.Rarity == ItemRarity.Common)
                    {
                        Assert.InRange(item.Quantity, 1, 3);
                        if (item.Quantity == 3) sawThree = true;
                    }
                    else
                    {
                        Assert.Equal(1, item.Quantity);
                    }
                }
            }
            Assert.True(sawThree);
        }

        [Fact]
        public void WeaponScreen_ShowsTheDoubledRange()
        {
            var sword = ItemDatabase.GetWeapon("iron sword"); // Stored 5-12

            Assert.Equal(10, sword.ShownMinDamage);
            Assert.Equal(24, sword.ShownMaxDamage);
            Assert.Contains("Damage: 10-24", sword.GetInfo());
            Assert.Equal(5, sword.MinDamage); // The stored numbers don't change
        }

        [Fact]
        public void PromotedItems_AreLegendary()
        {
            Assert.Equal(ItemRarity.Legendary, ItemDatabase.GetArmor("voidweave vestments").Rarity);
            Assert.Equal(ItemRarity.Legendary, ItemDatabase.GetArmor("wyvern leather set").Rarity);
            Assert.Equal(ItemRarity.Legendary, ItemDatabase.GetArmor("titan's chainmail").Rarity);
            Assert.Equal(ItemRarity.Legendary, ItemDatabase.GetArmor("dreadnought plate").Rarity);
            Assert.Equal(ItemRarity.Legendary, ItemDatabase.GetConsumable("greater revival potion").Rarity);
        }

        [Fact]
        public void StartingGear_PlayerGetsTheWoodcuttersAxe_CastersGetTheirStaves()
        {
            var gameManager = new GameManager();
            gameManager.StartNewGame("TestHero", DifficultyLevel.Normal, Player.GetAvailableAbilities()[0]);
            Assert.Equal("Woodcutter's Axe", gameManager.Player.EquippedWeapon.Name);
            Assert.False(ItemDatabase.IsWeaponInPlay("Woodcutter's Axe")); // Starter only - never drops

            Assert.Equal("Wooden Staff", new CompanionMage(1).EquippedWeapon.Name);
            Assert.Equal("Quarterstaff", new CompanionFelicity(1).EquippedWeapon.Name);
            Assert.Equal("Royal Guard Mail", new CompanionRisk(1).EquippedArmor.Name);
        }

        [Fact]
        public void ArcaneMastery_IsOfferedAgain()
        {
            var masteries = Player.GetAvailableAbilities().OfType<WeaponMasteryAbility>().ToList();
            Assert.Equal(4, masteries.Count);
            Assert.Contains(masteries, m => m.Family == WeaponFamily.Arcane);
        }
    }
}
