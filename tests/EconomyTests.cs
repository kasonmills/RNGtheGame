using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using GameLogic.Combat;
using GameLogic.Entities.Enemies;
using GameLogic.Entities.Enemies.Bosses;
using GameLogic.Entities.Enemies.EnemyTypes;
using GameLogic.Entities.NPCs;
using GameLogic.Entities.Player;
using GameLogic.Items;
using GameLogic.Systems;

namespace GameLogic.Tests
{
    /// <summary>
    /// Fight rewards and the economy (built 2026-12-16): guaranteed enemy gold with the fight's
    /// bonus tier on top, component favour by enemy, selling pouch components, and the
    /// blacksmith's three-way weapon upgrade choice.
    /// </summary>
    public class EconomyTests
    {
        // ----- Guaranteed gold -----

        [Fact]
        public void StandardGold_IsTheOldLootAverage()
        {
            Assert.Equal(7, StandardEnemy.StandardGoldAtLevel(1));
            Assert.Equal(17, StandardEnemy.StandardGoldAtLevel(20));
            Assert.Equal((int)Math.Round(StandardEnemy.StandardGoldAtLevel(10) * EnemyRoster.Goblin.XPWeight), new Goblin(10).GoldValue); // (7 + 10 / 2) x weight
            Assert.Equal((int)Math.Round(StandardEnemy.StandardGoldAtLevel(10) * EnemyRoster.Fungusoar.XPWeight), new Fungusoar(10).GoldValue);
            Assert.Equal(StandardEnemy.StandardGoldAtLevel(21), new Dragling(21).GoldValue);
        }

        [Fact]
        public void BossGold_Is200PlusThreeQuartersOfTheLevel()
        {
            var skarn = BossDefinitions.GetAllBosses().Single(b => b.BossId == BossStatSheet.Skarn);
            Assert.Equal(200 + (3 * skarn.Level) / 4, skarn.GoldValue);
        }

        [Fact]
        public void AWonFight_PaysTheEnemysGold_PlusTheBonusTier()
        {
            var combat = new CombatManager(new RNGManager(seed: 8));
            var player = new Player("TestHero") { Level = 20, MaxHealth = 100000, Health = 100000 };
            player.EquippedWeapon = ItemDatabase.GetWeapon("iron sword");
            var fungusoar = new Fungusoar(1); // Never flees
            int gold = fungusoar.GoldValue;

            combat.StartCombat(player, new List<EnemyBase> { fungusoar });
            for (int i = 0; i < 200 && combat.IsCombatActive; i++)
            {
                if (combat.IsWaitingForPlayerAction)
                {
                    combat.SubmitPlayerAction(CombatAction.Attack(player, fungusoar));
                }
            }

            var result = combat.LastResult;
            Assert.Equal(CombatOutcome.Won, result.Outcome);
            int expected = (int)Math.Round(gold * (1 + result.ExperienceBonusPercent / 100.0)); // Normal: gold x1
            Assert.Equal(expected, result.GoldGained);
        }

        // ----- Component favour -----

        private static double BugShare(SpellComponentGroup? favoured)
        {
            var rng = new Random(12);
            int bugs = 0;
            const int picks = 4000;
            for (int i = 0; i < picks; i++)
            {
                var component = ItemDatabase.GetRandomSpellComponent(rng, ItemRarity.Uncommon, favoured: favoured);
                if (SpellComponent.GetGroup(component.Type) == SpellComponentGroup.Bugs) bugs++;
            }
            return bugs / (double)picks;
        }

        [Fact]
        public void AFavouredGroup_DropsMoreOften()
        {
            double plain = BugShare(null);
            double favoured = BugShare(SpellComponentGroup.Bugs);

            Assert.True(favoured > plain + 0.1, $"favoured {favoured:0.00} vs plain {plain:0.00}");
        }

        [Fact]
        public void AFavouredGroupNotInTheRolledRarity_ChangesNothing()
        {
            // Mushrooms are Common - an Uncommon pick is the same with or without the favour
            var plain = new Random(5);
            var favoured = new Random(5);
            for (int i = 0; i < 50; i++)
            {
                Assert.Equal(
                    ItemDatabase.GetRandomSpellComponent(plain, ItemRarity.Uncommon).Type,
                    ItemDatabase.GetRandomSpellComponent(favoured, ItemRarity.Uncommon, favoured: SpellComponentGroup.Mushrooms).Type);
            }
        }

        [Fact]
        public void SpidersBeetlesAndFungusoars_HaveTheirFavour()
        {
            Assert.Equal(SpellComponentGroup.Bugs, EnemyRoster.Spider.FavouredComponentGroup);
            Assert.Equal(SpellComponentGroup.Bugs, EnemyRoster.GiantBeetle.FavouredComponentGroup);
            Assert.Equal(SpellComponentGroup.Mushrooms, EnemyRoster.Fungusoar.FavouredComponentGroup);
            Assert.Null(EnemyRoster.Goblin.FavouredComponentGroup);
        }

        // ----- Selling components -----

        [Fact]
        public void SellComponent_PaysForEachOne_AndTakesThemFromThePouch()
        {
            var shop = new ShopKeeper("Shop", new RNGManager(seed: 2));
            var player = new Player("TestHero");
            player.Inventory.Pouch.Add(new SpellComponent(SpellComponentType.Kellycones, 5));
            int goldBefore = player.Gold;

            Assert.True(shop.SellComponent(player, SpellComponentType.Kellycones, 3, out string message));

            Assert.Equal(2, player.Inventory.Pouch.GetCount(SpellComponentType.Kellycones));
            Assert.True(player.Gold > goldBefore);
            Assert.Equal(0, (player.Gold - goldBefore) % 3); // The same price for each one
            Assert.Contains("Sold 3", message);
        }

        [Fact]
        public void SellComponent_RefusesTooMany_OrNone()
        {
            var shop = new ShopKeeper("Shop", new RNGManager(seed: 2));
            var player = new Player("TestHero");
            player.Inventory.Pouch.Add(new SpellComponent(SpellComponentType.Kellycones, 2));

            Assert.False(shop.SellComponent(player, SpellComponentType.Kellycones, 3, out _));
            Assert.False(shop.SellComponent(player, SpellComponentType.Kellycones, 0, out _));
            Assert.Equal(2, player.Inventory.Pouch.GetCount(SpellComponentType.Kellycones));
        }

        // ----- The three-way upgrade choice -----

        private static Weapon ReadyWeapon()
        {
            var weapon = ItemDatabase.GetWeapon("iron sword");
            weapon.GainExperience(weapon.ExperienceToNextLevel);
            Assert.True(weapon.ReadyForUpgrade);
            return weapon;
        }

        [Fact]
        public void GetUpgradeOptions_OffersTheThreePaths()
        {
            var weapon = ItemDatabase.GetWeapon("iron sword");
            var options = weapon.GetUpgradeOptions();

            Assert.Equal(new[] { WeaponUpgradePath.IncreaseMinDamage, WeaponUpgradePath.ShiftDamageRange, WeaponUpgradePath.IncreaseMaxDamage },
                options.Select(o => o.Path));
            Assert.All(options, o => Assert.False(string.IsNullOrEmpty(o.ResultText)));
            Assert.Equal(weapon.MaxDamage, options[0].MaxLow); // Raising the minimum leaves the maximum
            Assert.Equal(weapon.MinDamage, options[2].MinLow); // and the other way round
        }

        [Fact]
        public void UpgradeWeapon_UsesTheChosenPath()
        {
            var smith = new Blacksmith("Smith");
            var player = new Player("TestHero");
            player.AddGold(100000);
            var weapon = ReadyWeapon();
            var option = weapon.GetUpgradeOptions().Single(o => o.Path == WeaponUpgradePath.IncreaseMaxDamage);
            int minBefore = weapon.MinDamage;

            Assert.True(smith.UpgradeWeapon(player, weapon, WeaponUpgradePath.IncreaseMaxDamage, new RNGManager(seed: 1)));

            Assert.Equal(minBefore, weapon.MinDamage);
            Assert.InRange(weapon.MaxDamage, option.MaxLow, option.MaxHigh);
        }
    }
}
