using System;
using System.Linq;
using Xunit;
using GameLogic.Entities.NPCs;
using GameLogic.Entities.Player;
using GameLogic.Items;
using GameLogic.Systems;

namespace GameLogic.Tests
{
    /// <summary>
    /// The shop keeper (2026-12-18, the to-do's "new tests: shop"): tier prices, the price
    /// layers, buying and selling with their refusals and events, and the restock counters
    /// (combats, and the flee penalty). Selling components is in EconomyTests; the shop's
    /// statistics in StatisticsWiringTests; opening hours in DayNightTests.
    /// </summary>
    public class ShopTests : IDisposable
    {
        public ShopTests()
        {
            ShopKeeper.ClearAllShops(); // Shops register in a static list - start each test clean
        }

        public void Dispose()
        {
            ShopKeeper.ClearAllShops();
        }

        /// <summary>A shop with its personality and market set to 1, so prices are exact.</summary>
        private static ShopKeeper NeutralShop(int tier = 5, int seed = 1)
        {
            var shop = new ShopKeeper("Shop", new RNGManager(seed: seed), shopTier: tier);
            shop.ShopPersonalityModifier = 1.0;
            shop.MarketConditionsModifier = 1.0;
            return shop;
        }

        /// <summary>An item the shop doesn't stock (so no per-item price change), worth this much.</summary>
        private static Weapon ItemWorth(int value)
        {
            var weapon = ItemDatabase.GetWeapon("iron sword");
            weapon.Value = value;
            return weapon;
        }

        private static Player PlayerWithGold(int gold)
        {
            var player = new Player("TestHero");
            player.SpendGold(player.Gold);
            player.AddGold(gold);
            Assert.Equal(gold, player.Gold);
            return player;
        }

        private static int Remaining(string untilRestock) => int.Parse(untilRestock.Split(' ')[0]);

        #region Tiers and price layers

        [Theory]
        [InlineData(1, 140, 30)]
        [InlineData(3, 120, 40)]
        [InlineData(5, 100, 50)]
        public void Tier_SetsTheBuyAndSellPercent(int tier, int buyPercent, int sellPercent)
        {
            var shop = new ShopKeeper("Shop", new RNGManager(seed: 1), shopTier: tier);

            Assert.Equal(buyPercent, shop.BuyPriceMultiplier);
            Assert.Equal(sellPercent, shop.SellPriceMultiplier);
        }

        [Theory]
        [InlineData(0, 1)]
        [InlineData(-3, 1)]
        [InlineData(9, 5)]
        public void Tier_IsKeptFrom1To5(int asked, int expected)
        {
            Assert.Equal(expected, new ShopKeeper("Shop", new RNGManager(seed: 1), shopTier: asked).ShopTier);
        }

        [Fact]
        public void PersonalityAndMarket_StayInTheirRanges()
        {
            for (int seed = 1; seed <= 25; seed++)
            {
                var shop = new ShopKeeper("Shop", new RNGManager(seed: seed));
                Assert.InRange(shop.ShopPersonalityModifier, 0.85, 1.15);
                Assert.InRange(shop.MarketConditionsModifier, 0.95, 1.05);
            }
        }

        [Theory]
        [InlineData(5, 100, 100)]
        [InlineData(1, 100, 140)]
        [InlineData(3, 50, 60)]
        public void BuyPrice_IsTheValueTimesTheTierPercent(int tier, int value, int expected)
        {
            Assert.Equal(expected, NeutralShop(tier).CalculateBuyPrice(ItemWorth(value)));
        }

        [Theory]
        [InlineData(5, 100, 50)]
        [InlineData(1, 100, 30)]
        [InlineData(3, 50, 20)]
        public void SellPrice_IsTheValueTimesTheTierPercent(int tier, int value, int expected)
        {
            Assert.Equal(expected, NeutralShop(tier).CalculateSellPrice(ItemWorth(value)));
        }

        [Fact]
        public void SellPrice_WithATransactionRoll_MovesAtMostTwoPercent()
        {
            var shop = NeutralShop();
            var rng = new Random(7);

            for (int i = 0; i < 50; i++)
            {
                Assert.InRange(shop.CalculateSellPrice(ItemWorth(1000), rng), 490, 510);
            }
        }

        [Fact]
        public void Prices_AreNeverBelowOneGold()
        {
            var shop = NeutralShop(tier: 1);

            Assert.Equal(1, shop.CalculateBuyPrice(ItemWorth(0)));
            Assert.Equal(1, shop.CalculateSellPrice(ItemWorth(0)));
        }

        [Fact]
        public void AGenerousShop_SellsCheaper_AndPaysMore_ThanAGreedyOne()
        {
            var generous = NeutralShop();
            generous.ShopPersonalityModifier = 0.85;
            var greedy = NeutralShop();
            greedy.ShopPersonalityModifier = 1.15;
            var item = ItemWorth(1000);

            Assert.True(generous.CalculateBuyPrice(item) < greedy.CalculateBuyPrice(item));
            Assert.True(generous.CalculateSellPrice(item) > greedy.CalculateSellPrice(item));
        }

        [Fact]
        public void StockedItems_GetTheirOwnPrice_WithinThreePercent()
        {
            var shop = NeutralShop(tier: 5, seed: 3);
            Assert.NotEmpty(shop.ShopInventory);

            foreach (var item in shop.ShopInventory)
            {
                double basePrice = item.Value * shop.BuyPriceMultiplier / 100.0;
                int low = Math.Max(1, (int)Math.Floor(basePrice * 0.97));
                int high = Math.Max(1, (int)Math.Ceiling(basePrice * 1.03));
                Assert.InRange(shop.CalculateBuyPrice(item), low, high);
            }
        }

        #endregion

        #region Stock

        [Theory]
        [InlineData(1)]
        [InlineData(5)]
        public void ANewShop_IsStocked_UpToItsTierSize(int tier)
        {
            var shop = new ShopKeeper("Shop", new RNGManager(seed: 4), shopTier: tier);

            Assert.NotEmpty(shop.ShopInventory);
            Assert.True(shop.ShopInventory.Count <= 5 + (tier * 2));
        }

        [Fact]
        public void Restocking_ReplacesTheStock_AndResetsTheCombatCount()
        {
            var shop = NeutralShop();
            var oldStock = shop.ShopInventory.ToList();
            ShopKeeper.NotifyAllShopsOfCombat();
            Assert.Equal(1, shop.CombatEncountersSinceRestock);

            shop.RestockShop(10, new Random(9));

            Assert.Equal(0, shop.CombatEncountersSinceRestock);
            Assert.NotEmpty(shop.ShopInventory);
            Assert.DoesNotContain(shop.ShopInventory, item => oldStock.Contains(item));
            Assert.False(shop.ShouldRestock());
        }

        #endregion

        #region Buying

        [Fact]
        public void BuyItem_TakesTheGold_MovesTheItem_AndRaisesItemBought()
        {
            var shop = NeutralShop();
            var item = ItemWorth(80); // Gear never stacks, so it stays its own object in the bag
            shop.ShopInventory.Add(item);
            int price = shop.CalculateBuyPrice(item);
            Assert.Equal(80, price);
            var player = PlayerWithGold(price + 10);
            Item boughtItem = null;
            int boughtPrice = -1;
            shop.ItemBought += (i, p) => { boughtItem = i; boughtPrice = p; };

            Assert.True(shop.BuyItem(player, item));

            Assert.Equal(10, player.Gold);
            Assert.Contains(item, player.Inventory.Items);
            Assert.DoesNotContain(item, shop.ShopInventory);
            Assert.Same(item, boughtItem);
            Assert.Equal(price, boughtPrice);
        }

        [Fact]
        public void BuyItem_WithoutEnoughGold_IsRefused_AndNothingMoves()
        {
            var shop = NeutralShop();
            var item = ItemWorth(80);
            shop.ShopInventory.Add(item);
            var player = PlayerWithGold(shop.CalculateBuyPrice(item) - 1);
            bool raised = false;
            shop.ItemBought += (_, _) => raised = true;

            Assert.False(shop.BuyItem(player, item));

            Assert.Equal(shop.CalculateBuyPrice(item) - 1, player.Gold);
            Assert.Contains(item, shop.ShopInventory);
            Assert.DoesNotContain(item, player.Inventory.Items);
            Assert.False(raised);
        }

        [Fact]
        public void BuyItem_WithAFullBag_IsRefused_AndNoGoldIsTaken()
        {
            var shop = NeutralShop();
            var item = ItemWorth(10);
            shop.ShopInventory.Add(item);
            var player = PlayerWithGold(1000);
            player.Inventory.MaxCapacity = player.Inventory.Items.Count; // Full

            Assert.False(shop.BuyItem(player, item));

            Assert.Equal(1000, player.Gold);
            Assert.Contains(item, shop.ShopInventory);
        }

        #endregion

        #region Selling

        [Fact]
        public void SellItem_PaysTheGold_GivesTheShopTheItem_AndRaisesItemSold()
        {
            var shop = NeutralShop();
            var item = ItemWorth(100);
            var player = PlayerWithGold(0);
            player.AddToInventory(item);
            Item soldItem = null;
            int soldPrice = -1;
            shop.ItemSold += (i, p) => { soldItem = i; soldPrice = p; };

            Assert.True(shop.SellItem(player, item));

            Assert.InRange(player.Gold, 49, 51); // 50% at tier 5, with the ±2% transaction roll
            Assert.DoesNotContain(item, player.Inventory.Items);
            Assert.Contains(item, shop.ShopInventory);
            Assert.Same(item, soldItem);
            Assert.Equal(player.Gold, soldPrice);
        }

        [Fact]
        public void SellItem_TheEquippedWeapon_UnequipsItFirst()
        {
            var shop = NeutralShop();
            var weapon = ItemWorth(100);
            var player = PlayerWithGold(0);
            player.AddToInventory(weapon);
            player.EquippedWeapon = weapon;

            Assert.True(shop.SellItem(player, weapon));

            Assert.Null(player.EquippedWeapon);
        }

        [Fact]
        public void SellItem_AQuestItem_IsRefused()
        {
            var shop = NeutralShop();
            var questItem = new QuestItem("Old Letter", "For someone.");
            var player = PlayerWithGold(0);
            player.AddToInventory(questItem);

            Assert.False(shop.SellItem(player, questItem));

            Assert.Equal(0, player.Gold);
            Assert.Contains(questItem, player.Inventory.Items);
            Assert.DoesNotContain(questItem, shop.ShopInventory);
        }

        #endregion

        #region Restock counters

        [Fact]
        public void ANewShop_DoesNotWantARestock()
        {
            Assert.False(NeutralShop().ShouldRestock());
        }

        [Fact]
        public void EnoughFights_CallForARestock()
        {
            var shop = NeutralShop();

            for (int i = 0; i < 6; i++) // The most a shop ever waits is 4 + 2 fights
            {
                ShopKeeper.NotifyAllShopsOfCombat();
            }

            Assert.True(shop.ShouldRestock());
            Assert.Equal("Ready to restock!", shop.GetCombatUntilRestock());
        }

        [Fact]
        public void EveryShop_CountsAFight()
        {
            var first = NeutralShop(seed: 1);
            var second = NeutralShop(seed: 2);

            ShopKeeper.NotifyAllShopsOfCombat();

            Assert.Equal(1, first.CombatEncountersSinceRestock);
            Assert.Equal(1, second.CombatEncountersSinceRestock);
        }

        [Fact]
        public void TheFirstFlee_CountsAsAFight()
        {
            var shop = NeutralShop();

            ShopKeeper.NotifyAllShopsOfFlee();

            Assert.Equal(1, shop.CombatEncountersSinceRestock);
        }

        [Fact]
        public void ASecondFleeInARow_DoesNotCount_AndPushesTheRestockBack()
        {
            var shop = NeutralShop();
            ShopKeeper.NotifyAllShopsOfFlee();
            int remaining = Remaining(shop.GetCombatUntilRestock());

            ShopKeeper.NotifyAllShopsOfFlee();

            Assert.Equal(1, shop.CombatEncountersSinceRestock);
            Assert.Equal(remaining + 1, Remaining(shop.GetCombatUntilRestock()));
        }

        [Fact]
        public void AFightBetweenFlees_StartsTheFleeCountAgain()
        {
            var shop = NeutralShop();
            ShopKeeper.NotifyAllShopsOfFlee();
            ShopKeeper.NotifyAllShopsOfFlee();
            ShopKeeper.NotifyAllShopsOfCombat();
            Assert.Equal(2, shop.CombatEncountersSinceRestock);

            ShopKeeper.NotifyAllShopsOfFlee(); // A first flee again - it counts

            Assert.Equal(3, shop.CombatEncountersSinceRestock);
        }

        [Fact]
        public void ClearAllShops_ForgetsThem()
        {
            NeutralShop();
            Assert.Single(ShopKeeper.GetAllShops());

            ShopKeeper.ClearAllShops();

            Assert.Empty(ShopKeeper.GetAllShops());
        }

        #endregion
    }
}
