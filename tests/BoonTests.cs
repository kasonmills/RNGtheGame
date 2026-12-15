using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using GameLogic.Abilities;
using GameLogic.Combat;
using GameLogic.Entities;
using GameLogic.Entities.Enemies.EnemyTypes;
using GameLogic.Entities.NPCs;
using GameLogic.Entities.NPCs.Companions;
using GameLogic.Entities.Player;
using GameLogic.Items;
using GameLogic.Progression;
using GameLogic.Systems;

namespace GameLogic.Tests
{
    /// <summary>
    /// Phase 7 step 3 (built 2026-12-14): Boon's ice and acid bolts, where bolts come from, his
    /// 95% ceiling, no passive, and his crossbow at the blacksmith.
    /// </summary>
    public class BoonTests
    {
        // ----- Acid -----

        [Fact]
        public void Acid_CutsDefenseBy30Percent()
        {
            var corroded = new CorrodedEffect(SpecialShotAbility.AcidDuration, SpecialShotAbility.AcidDefenseCutPercent);
            Assert.Equal(7, corroded.Apply(10));
            Assert.Equal(0, corroded.Apply(0));
            Assert.Equal(EffectType.Debuff, corroded.Type);
        }

        [Fact]
        public void Acid_LetsHitsThroughAnEnemysDefense()
        {
            // Same seed, same rolls - only the corrosion differs, so a landed hit does 3 more (10 -> 7 defense)
            for (int seed = 1; seed < 30; seed++)
            {
                var plain = Shoot(seed, corroded: false);
                var acid = Shoot(seed, corroded: true);
                if (plain.Missed) continue;

                Assert.Equal(plain.RawDamage, acid.RawDamage);
                Assert.Equal(plain.FinalDamage + 3, acid.FinalDamage);
                return;
            }
            Assert.Fail("No shot landed in 30 seeds.");
        }

        private static DamageResult Shoot(int seed, bool corroded)
        {
            var calculator = new DamageCalculator(new RNGManager(seed: seed));
            var boon = new CompanionBoon(10);
            var goblin = new Goblin(5) { Defense = 10 };
            if (corroded) goblin.AddEffect(new CorrodedEffect(3, 30));
            return calculator.CalculateAttack(boon, goblin);
        }

        // ----- His choice on auto -----

        [Fact]
        public void OnAuto_ArmoredTarget_NoPiercing_HeUsesAcid()
        {
            var boon = new CompanionBoon(1);
            var armored = new Goblin(5) { Defense = 10, Speed = 1 };

            Assert.Equal(BoltType.Acid, boon.ChooseBolt(armored, new List<BoltType> { BoltType.Acid, BoltType.Fire }));

            armored.AddEffect(new CorrodedEffect(3, 30));
            Assert.Equal(BoltType.Fire, boon.ChooseBolt(armored, new List<BoltType> { BoltType.Acid, BoltType.Fire }));
        }

        [Fact]
        public void OnAuto_IceIsHisLastPick_AndNotOnSomeoneAlreadyLosingATurn()
        {
            var boon = new CompanionBoon(1);
            var target = new Goblin(5) { Defense = 0, Speed = 1 };

            Assert.Equal(BoltType.Ice, boon.ChooseBolt(target, new List<BoltType> { BoltType.Ice }));

            target.AddEffect(new SkipTurnEffect());
            Assert.Null(boon.ChooseBolt(target, new List<BoltType> { BoltType.Ice }));
        }

        // ----- Where bolts come from -----

        [Fact]
        public void Shops_SellOnlyPiercingAndPinning()
        {
            foreach (var bolt in DropBolts(LootSourceType.Shop))
            {
                Assert.Contains(bolt, Ammunition.SoldInShops);
            }
        }

        [Fact]
        public void ChestsAndDrops_GiveOnlyFireIceAndAcid()
        {
            var seen = new HashSet<BoltType>();
            foreach (var source in new[] { LootSourceType.Chest, LootSourceType.Enemy })
            {
                foreach (var bolt in DropBolts(source))
                {
                    Assert.Contains(bolt, Ammunition.FoundOnly);
                    seen.Add(bolt);
                }
            }
            Assert.Equal(3, seen.Count);
        }

        [Fact]
        public void EveryRealLootTable_HasBolts()
        {
            Assert.Contains(LootTableTemplates.CreateBasicEnemyLoot().Entries, e => e.Category == ItemCategory.Ammunition);
            Assert.Contains(LootTableTemplates.CreateEliteEnemyLoot().Entries, e => e.Category == ItemCategory.Ammunition);
            Assert.Contains(LootTableTemplates.CreateBossLoot().Entries, e => e.Category == ItemCategory.Ammunition);
            Assert.Contains(LootTableTemplates.CreateChestLoot().Entries, e => e.Category == ItemCategory.Ammunition);
            Assert.Contains(LootTableTemplates.CreateShopInventory(1).Entries, e => e.Category == ItemCategory.Ammunition);
        }

        private static List<BoltType> DropBolts(LootSourceType source)
        {
            var generator = new LootGenerator(new Random(3));
            var table = new LootTable("Bolts", source);
            table.AddEntry(new LootEntry(ItemCategory.Ammunition, weight: 1, minQuantity: 1, maxQuantity: 3));

            var bolts = new List<BoltType>();
            for (int i = 0; i < 100; i++)
            {
                bolts.AddRange(generator.GenerateLoot(table, playerLevel: 5).Items.OfType<Ammunition>().Select(a => a.Type));
            }
            Assert.NotEmpty(bolts);
            return bolts;
        }

        // ----- His accuracy and passive -----

        [Fact]
        public void NothingTakesBoonAbove95()
        {
            Assert.Equal(95, DamageCalculator.CapForBoon(new CompanionBoon(1), 105));
            Assert.Equal(80, DamageCalculator.CapForBoon(new CompanionBoon(1), 80));
            Assert.Equal(105, DamageCalculator.CapForBoon(new CompanionMage(1), 105)); // Only Boon
        }

        [Fact]
        public void Boon_HasNoPassiveBonus()
        {
            Assert.Equal("None", new CompanionBoon(1).PassiveBonusDescription);
        }

        // ----- The blacksmith -----

        [Fact]
        public void Blacksmith_ListsGearTheCompanionsAreWearing()
        {
            var player = new Player("TestHero");
            var boon = new CompanionBoon(1);
            var crossbow = boon.EquippedWeapon;
            crossbow.GainExperience(100000);
            Assert.True(crossbow.ReadyForUpgrade);

            var smith = new Blacksmith("Smith");
            Assert.DoesNotContain(crossbow, smith.GetUpgradableWeapons(player));
            Assert.Contains(crossbow, smith.GetUpgradableWeapons(player, new List<Entity> { boon }));
        }
    }
}
