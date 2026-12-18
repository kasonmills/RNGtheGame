using System.Collections.Generic;
using Xunit;
using GameLogic.Entities.NPCs;
using GameLogic.Entities.Player;
using GameLogic.Items;
using GameLogic.Progression;
using GameLogic.Systems;

namespace GameLogic.Tests
{
    /// <summary>
    /// Weapon and armor upgrades (2026-12-18, the to-do's "new tests: weapon/armor upgrades"):
    /// gear XP, the upgrade cost, the blacksmith's prices (GetWeaponUpgradeCost /
    /// GetArmorUpgradeCost), refusals, payment, the level cap, and each weapon path. The
    /// three-way choice's options are in EconomyTests, gear XP from fights in GearXPTests, the
    /// free upgrade's quest in NpcUnlockQuestTests, companions' gear in BoonTests.
    /// </summary>
    public class UpgradeTests
    {
        private static Weapon Sword(ItemRarity rarity = ItemRarity.Common)
        {
            var weapon = ItemDatabase.GetWeapon("iron sword");
            weapon.Rarity = rarity;
            return weapon;
        }

        private static Weapon ReadySword(ItemRarity rarity = ItemRarity.Common)
        {
            var weapon = Sword(rarity);
            weapon.GainExperience(weapon.ExperienceToNextLevel);
            Assert.True(weapon.ReadyForUpgrade);
            return weapon;
        }

        private static Armor ReadyArmor(ItemRarity rarity = ItemRarity.Common)
        {
            var armor = ItemDatabase.GetArmor("tattered cloth set");
            armor.Rarity = rarity;
            armor.GainExperience(armor.ExperienceToNextLevel);
            Assert.True(armor.ReadyForUpgrade);
            return armor;
        }

        private static Player PlayerWithGold(int gold)
        {
            var player = new Player("TestHero");
            player.SpendGold(player.Gold);
            player.AddGold(gold);
            return player;
        }

        #region Gear XP

        [Fact]
        public void Weapon_IsReady_OnceItHasALevelsWorthOfXP()
        {
            var weapon = Sword();

            weapon.GainExperience(LevelingSystem.GearXPPerLevel - 1);
            Assert.False(weapon.ReadyForUpgrade);

            weapon.GainExperience(1);
            Assert.True(weapon.ReadyForUpgrade);
        }

        [Fact]
        public void Weapon_WhileReady_GainsNoMoreXP()
        {
            var weapon = ReadySword();
            int xp = weapon.Experience;

            weapon.GainExperience(30);

            Assert.Equal(xp, weapon.Experience);
        }

        [Fact]
        public void Weapon_ZeroOrNegativeXP_IsIgnored()
        {
            var weapon = Sword();

            weapon.GainExperience(0);
            weapon.GainExperience(-10);

            Assert.Equal(0, weapon.Experience);
        }

        [Fact]
        public void AnUpgrade_KeepsTheXPOverTheLevel()
        {
            var weapon = Sword();
            weapon.GainExperience(LevelingSystem.GearXPPerLevel + 20);

            Assert.True(weapon.CompleteUpgrade(WeaponUpgradePath.Balanced, new RNGManager(seed: 1)));

            Assert.Equal(2, weapon.Level);
            Assert.Equal(20, weapon.Experience);
            Assert.False(weapon.ReadyForUpgrade);
        }

        [Fact]
        public void Armor_IsReady_OnceItHasALevelsWorthOfXP()
        {
            var armor = ItemDatabase.GetArmor("tattered cloth set");

            armor.GainExperience(LevelingSystem.GearXPPerLevel - 1);
            Assert.False(armor.ReadyForUpgrade);

            armor.GainExperience(1);
            Assert.True(armor.ReadyForUpgrade);
        }

        [Fact]
        public void ALoadedWeapon_WithEnoughXP_IsReadyAgain()
        {
            var weapon = Sword();
            weapon.Experience = LevelingSystem.GearXPPerLevel; // As a save restores it

            weapon.RestoreUpgradeReadyState();

            Assert.True(weapon.ReadyForUpgrade);
        }

        #endregion

        #region The level cap

        [Fact]
        public void AWeaponAtItsCap_GainsNoXP_CostsNothing_AndCannotBeUpgraded()
        {
            var weapon = Sword();
            weapon.Level = weapon.MaxLevel;

            weapon.GainExperience(1000);

            Assert.False(weapon.ReadyForUpgrade);
            Assert.Equal(0, weapon.ExperienceToNextLevel);
            Assert.Equal(0, weapon.GetUpgradeCost());
            Assert.False(weapon.CompleteUpgrade());
            Assert.False(weapon.CanLevelUp());
        }

        [Fact]
        public void ALoadedWeaponAtItsCap_IsNotMadeReady()
        {
            var weapon = Sword();
            weapon.Level = weapon.MaxLevel;
            weapon.Experience = 1000;

            weapon.RestoreUpgradeReadyState();

            Assert.False(weapon.ReadyForUpgrade);
        }

        [Fact]
        public void AnArmorAtItsCap_CannotBeUpgraded()
        {
            var armor = ItemDatabase.GetArmor("tattered cloth set");
            armor.Level = armor.MaxLevel;

            armor.GainExperience(1000);

            Assert.False(armor.ReadyForUpgrade);
            Assert.False(armor.CompleteUpgrade());
        }

        #endregion

        #region The cost

        [Theory]
        [InlineData(ItemRarity.Common, 60)]     // 30 x (1 + 1)
        [InlineData(ItemRarity.Uncommon, 90)]   // x1.5
        [InlineData(ItemRarity.Rare, 120)]      // x2
        [InlineData(ItemRarity.Legendary, 300)] // x5
        public void UpgradeCost_At1_ByRarity(ItemRarity rarity, int expected)
        {
            Assert.Equal(expected, ReadySword(rarity).GetUpgradeCost());
            Assert.Equal(expected, ReadyArmor(rarity).GetUpgradeCost());
        }

        [Fact]
        public void UpgradeCost_GrowsWithTheLevel()
        {
            var weapon = Sword();
            weapon.Level = 5;
            weapon.GainExperience(weapon.ExperienceToNextLevel);

            Assert.Equal(180, weapon.GetUpgradeCost()); // 30 x (5 + 1)
        }

        [Fact]
        public void UpgradeCost_IsZero_UntilReady()
        {
            Assert.Equal(0, Sword().GetUpgradeCost());
            Assert.Equal(0, ItemDatabase.GetArmor("tattered cloth set").GetUpgradeCost());
        }

        [Theory]
        [InlineData(1, 57)]   // 5% off
        [InlineData(10, 30)]  // 50% off
        [InlineData(0, 57)]   // Skill is kept from 1 to 10
        [InlineData(15, 30)]
        public void TheBlacksmith_TakesFivePercentOffPerSkillLevel(int skill, int expected)
        {
            var smith = new Blacksmith("Smith", skill);

            Assert.Equal(expected, smith.GetWeaponUpgradeCost(ReadySword()));
            Assert.Equal(expected, smith.GetArmorUpgradeCost(ReadyArmor()));
        }

        [Fact]
        public void TheBlacksmith_ShowsZero_WhileAnUpgradeIsOwed()
        {
            var smith = new Blacksmith("Smith");
            var player = PlayerWithGold(0);
            player.FreeBlacksmithUpgrades = 1;

            Assert.Equal(0, smith.GetWeaponUpgradeCost(ReadySword(), player));
            Assert.Equal(0, smith.GetArmorUpgradeCost(ReadyArmor(), player));
            Assert.Equal(57, smith.GetWeaponUpgradeCost(ReadySword())); // No player given - the normal price
        }

        #endregion

        #region Upgrading a weapon at the blacksmith

        [Fact]
        public void UpgradeWeapon_TakesTheGold_RaisesTheLevel_AndRaisesWeaponUpgraded()
        {
            var smith = new Blacksmith("Smith");
            var weapon = ReadySword();
            var player = PlayerWithGold(100);
            Weapon upgraded = null;
            smith.WeaponUpgraded += w => upgraded = w;

            Assert.True(smith.UpgradeWeapon(player, weapon, WeaponUpgradePath.Balanced, new RNGManager(seed: 1)));

            Assert.Equal(43, player.Gold); // 100 - 57
            Assert.Equal(2, weapon.Level);
            Assert.False(weapon.ReadyForUpgrade);
            Assert.Same(weapon, upgraded);
        }

        [Fact]
        public void UpgradeWeapon_NotReady_IsRefused()
        {
            var smith = new Blacksmith("Smith");
            var weapon = Sword();
            var player = PlayerWithGold(1000);
            bool raised = false;
            smith.WeaponUpgraded += _ => raised = true;

            Assert.False(smith.UpgradeWeapon(player, weapon));

            Assert.Equal(1000, player.Gold);
            Assert.Equal(1, weapon.Level);
            Assert.False(raised);
        }

        [Fact]
        public void UpgradeWeapon_WithoutEnoughGold_IsRefused_AndStaysReady()
        {
            var smith = new Blacksmith("Smith");
            var weapon = ReadySword();
            var player = PlayerWithGold(56);

            Assert.False(smith.UpgradeWeapon(player, weapon));

            Assert.Equal(56, player.Gold);
            Assert.Equal(1, weapon.Level);
            Assert.True(weapon.ReadyForUpgrade);
        }

        [Theory]
        [InlineData(6, false)]
        [InlineData(7, true)]
        public void LegendaryGear_NeedsSkill7(int skill, bool allowed)
        {
            var smith = new Blacksmith("Smith", skill);
            var player = PlayerWithGold(100000);

            Assert.Equal(allowed, smith.CanUpgradeLegendary);
            Assert.Equal(allowed, smith.UpgradeWeapon(player, ReadySword(ItemRarity.Legendary)));
            Assert.Equal(allowed, smith.UpgradeArmor(player, ReadyArmor(ItemRarity.Legendary)));
        }

        #endregion

        #region The weapon paths

        [Fact]
        public void Path_RaiseMinimum_LeavesTheMaximum()
        {
            var weapon = ReadySword();
            var option = weapon.GetUpgradeOptions().Find(o => o.Path == WeaponUpgradePath.IncreaseMinDamage);
            int max = weapon.MaxDamage;

            weapon.CompleteUpgrade(WeaponUpgradePath.IncreaseMinDamage, new RNGManager(seed: 2));

            Assert.Equal(max, weapon.MaxDamage);
            Assert.InRange(weapon.MinDamage, System.Math.Min(option.MinLow, max), System.Math.Min(option.MinHigh, max));
        }

        [Fact]
        public void Path_Shift_MovesTheRangeAsShown()
        {
            var weapon = ReadySword();
            var option = weapon.GetUpgradeOptions().Find(o => o.Path == WeaponUpgradePath.ShiftDamageRange);

            weapon.CompleteUpgrade(WeaponUpgradePath.ShiftDamageRange, new RNGManager(seed: 2));

            Assert.Equal(option.MaxLow, weapon.MaxDamage);
            Assert.Equal(System.Math.Min(option.MinLow, option.MaxLow), weapon.MinDamage);
        }

        [Fact]
        public void Path_Balanced_AddsOneToBoth()
        {
            var weapon = ReadySword();
            int min = weapon.MinDamage, max = weapon.MaxDamage;

            weapon.CompleteUpgrade(WeaponUpgradePath.Balanced, new RNGManager(seed: 2));

            Assert.Equal(min + 1, weapon.MinDamage);
            Assert.Equal(max + 1, weapon.MaxDamage);
        }

        [Fact]
        public void Path_RaiseMinimum_NeverGoesAboveTheMaximum()
        {
            var weapon = ReadySword();
            weapon.MinDamage = weapon.MaxDamage;

            weapon.CompleteUpgrade(WeaponUpgradePath.IncreaseMinDamage, new RNGManager(seed: 2));

            Assert.Equal(weapon.MaxDamage, weapon.MinDamage);
        }

        #endregion

        #region Upgrading armor at the blacksmith

        [Fact]
        public void UpgradeArmor_TakesTheGold_RaisesTheLevel_AndRaisesArmorUpgraded()
        {
            var smith = new Blacksmith("Smith");
            var armor = ReadyArmor();
            int defense = armor.Defense;
            var player = PlayerWithGold(100);
            Armor upgraded = null;
            smith.ArmorUpgraded += a => upgraded = a;

            Assert.True(smith.UpgradeArmor(player, armor));

            Assert.Equal(43, player.Gold);
            Assert.Equal(2, armor.Level);
            Assert.False(armor.ReadyForUpgrade);
            Assert.True(armor.Defense >= defense); // +1% a level, rounded down
            Assert.Same(armor, upgraded);
        }

        [Fact]
        public void UpgradeArmor_NotReady_OrTooPoor_IsRefused()
        {
            var smith = new Blacksmith("Smith");

            Assert.False(smith.UpgradeArmor(PlayerWithGold(1000), ItemDatabase.GetArmor("tattered cloth set")));

            var armor = ReadyArmor();
            var poor = PlayerWithGold(10);
            Assert.False(smith.UpgradeArmor(poor, armor));
            Assert.Equal(10, poor.Gold);
            Assert.Equal(1, armor.Level);
        }

        [Fact]
        public void AnOwedUpgrade_IsFree_AndUsedOnce()
        {
            var smith = new Blacksmith("Smith");
            var player = PlayerWithGold(0);
            player.FreeBlacksmithUpgrades = 1;

            Assert.True(smith.UpgradeArmor(player, ReadyArmor()));
            Assert.Equal(0, player.FreeBlacksmithUpgrades);
            Assert.Equal(0, player.Gold);

            Assert.False(smith.UpgradeArmor(player, ReadyArmor())); // The next one costs gold again
        }

        #endregion

        #region What the blacksmith lists

        [Fact]
        public void UpgradableWeapons_AreTheReadyOnes_EquippedOrInTheBag_EachOnce()
        {
            var smith = new Blacksmith("Smith");
            var player = PlayerWithGold(0);
            var equipped = ReadySword();
            var inBag = ReadySword();
            var notReady = Sword();
            player.AddToInventory(equipped);
            player.AddToInventory(inBag);
            player.AddToInventory(notReady);
            player.EquippedWeapon = equipped;

            var list = smith.GetUpgradableWeapons(player);

            Assert.Equal(2, list.Count);
            Assert.Contains(equipped, list);
            Assert.Contains(inBag, list);
        }

        [Fact]
        public void UpgradableArmor_AreTheReadyOnes()
        {
            var smith = new Blacksmith("Smith");
            var player = PlayerWithGold(0);
            var ready = ReadyArmor();
            player.EquippedArmor = ready;
            player.AddToInventory(ItemDatabase.GetArmor("tattered cloth set"));

            Assert.Equal(new List<Armor> { ready }, smith.GetUpgradableArmor(player));
        }

        #endregion
    }
}
