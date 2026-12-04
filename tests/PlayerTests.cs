using System;
using Xunit;
using GameLogic.Entities.Player;
using GameLogic.Items;
using GameLogic.Data;
using GameLogic.Entities.NPCs.Companions;
using GameLogic.Progression;

namespace GameLogic.Tests
{
    /// <summary>
    /// Unit tests for Player class
    /// Tests player initialization, leveling, combat, inventory, and equipment
    /// </summary>
    public class PlayerTests
    {
        #region Test Helper Methods

        private Player CreateTestPlayer(string name = "TestHero")
        {
            return new Player(name);
        }

        private Weapon CreateTestWeapon(string name = "Test Sword")
        {
            return new Weapon(
                name: name,
                description: "A test weapon",
                type: WeaponType.Sword,
                minDamage: 10,
                maxDamage: 15,
                critChance: 10,
                accuracy: 85,
                rarity: ItemRarity.Common,
                level: 1,
                value: 100,
                minDamageUpgradeRange: (1, 5),
                damageShiftRange: (0, 0),
                maxDamageUpgradeRange: (1, 5)
            );
        }

        private Armor CreateTestArmor(string name = "Test Armor")
        {
            return new Armor(
                name: name,
                description: "A test armor",
                type: ArmorType.Leather,
                defense: 5,
                rarity: ItemRarity.Common,
                level: 1,
                value: 100
            );
        }

        /// <summary>
        /// Item is abstract - a Weapon stands in as "any item" for generic inventory tests.
        /// </summary>
        private Item CreateTestItem(string name = "Test Item")
        {
            return CreateTestWeapon(name);
        }

        #endregion

        #region Initialization Tests

        [Fact]
        public void Constructor_SetsName()
        {
            // Act
            var player = new Player("Hero");

            // Assert
            Assert.Equal("Hero", player.Name);
        }

        [Fact]
        public void Constructor_StartsAtLevelOne()
        {
            // Act
            var player = CreateTestPlayer();

            // Assert
            Assert.Equal(1, player.Level);
        }

        [Fact]
        public void Constructor_StartsWithZeroExperience()
        {
            // Act
            var player = CreateTestPlayer();

            // Assert
            Assert.Equal(0, player.Experience);
        }

        [Fact]
        public void Constructor_StartsWithFullHealth()
        {
            // Act
            var player = CreateTestPlayer();

            // Assert
            Assert.Equal(player.MaxHealth, player.Health);
            Assert.True(player.Health > 0);
        }

        [Fact]
        public void Constructor_StartsWithZeroGold()
        {
            // Act
            var player = CreateTestPlayer();

            // Assert
            Assert.Equal(0, player.Gold);
        }

        [Fact]
        public void Constructor_InitializesEmptyInventory()
        {
            // Act
            var player = CreateTestPlayer();

            // Assert
            Assert.NotNull(player.Inventory);
            Assert.Empty(player.Inventory.Items);
        }

        [Fact]
        public void Constructor_StartsWithNoAbility()
        {
            // Act
            var player = CreateTestPlayer();

            // Assert
            Assert.Null(player.SelectedAbility);
        }

        [Fact]
        public void Constructor_StartsWithNoEquipment()
        {
            // Act
            var player = CreateTestPlayer();

            // Assert
            Assert.Null(player.EquippedWeapon);
            Assert.Null(player.EquippedArmor);
        }

        [Fact]
        public void Constructor_InheritsFromEntity()
        {
            // Act
            var player = CreateTestPlayer();

            // Assert - Should have Entity properties
            Assert.NotNull(player.ActiveEffects);
            Assert.IsAssignableFrom<GameLogic.Entities.Entity>(player);
        }

        #endregion

        #region Health and Damage Tests

        [Fact]
        public void TakeDamage_ReducesHealth()
        {
            // Arrange
            var player = CreateTestPlayer();
            int initialHealth = player.Health;

            // Act
            player.TakeDamage(10);

            // Assert
            Assert.Equal(initialHealth - 10, player.Health);
        }

        [Fact]
        public void TakeDamage_CannotGoNegative()
        {
            // Arrange
            var player = CreateTestPlayer();

            // Act
            player.TakeDamage(9999);

            // Assert
            Assert.Equal(0, player.Health);
        }

        [Fact]
        public void Heal_IncreasesHealth()
        {
            // Arrange
            var player = CreateTestPlayer();
            player.Health = player.MaxHealth / 2;

            // Act
            player.Heal(10);

            // Assert
            Assert.Equal((player.MaxHealth / 2) + 10, player.Health);
        }

        [Fact]
        public void Heal_CannotExceedMaxHealth()
        {
            // Arrange
            var player = CreateTestPlayer();

            // Act
            player.Heal(9999);

            // Assert
            Assert.Equal(player.MaxHealth, player.Health);
        }

        [Fact]
        public void IsAlive_HealthAboveZero_ReturnsTrue()
        {
            // Arrange
            var player = CreateTestPlayer();
            player.Health = 1;

            // Act
            bool isAlive = player.IsAlive();

            // Assert
            Assert.True(isAlive);
        }

        [Fact]
        public void IsAlive_HealthZero_ReturnsFalse()
        {
            // Arrange
            var player = CreateTestPlayer();
            player.Health = 0;

            // Act
            bool isAlive = player.IsAlive();

            // Assert
            Assert.False(isAlive);
        }

        #endregion

        #region Experience and Leveling Tests

        [Fact]
        public void AddExperience_IncreasesExperience()
        {
            // Arrange
            var player = CreateTestPlayer();

            // Act
            player.AddExperience(50);

            // Assert
            Assert.Equal(50, player.Experience);
        }

        [Fact]
        public void AddExperience_EnoughXP_LevelsUp()
        {
            // Arrange
            var player = CreateTestPlayer();
            int initialLevel = player.Level;

            // Act - Add enough XP to level up (69 for level 1->2 since 2026-12-04, was 120)
            player.AddExperience(LevelingSystem.XPToNextLevel(1));

            // Assert
            Assert.Equal(initialLevel + 1, player.Level);
        }

        [Fact]
        public void AddExperience_LevelUp_IncreasesMaxHealth()
        {
            // Arrange
            var player = CreateTestPlayer();
            int initialMaxHealth = player.MaxHealth;

            // Act
            player.AddExperience(LevelingSystem.XPToNextLevel(1)); // Level up

            // Assert
            Assert.True(player.MaxHealth > initialMaxHealth);
        }

        [Fact]
        public void AddExperience_LevelUp_FullHealsPlayer()
        {
            // Arrange
            var player = CreateTestPlayer();
            player.Health = 1; // Near death

            // Act
            player.AddExperience(LevelingSystem.XPToNextLevel(1)); // Level up

            // Assert
            Assert.Equal(player.MaxHealth, player.Health);
        }

        [Fact]
        public void AddExperience_MultipleLevelUps_LevelsUpMultipleTimes()
        {
            // Arrange
            var player = CreateTestPlayer();

            // Act - Add massive XP
            player.AddExperience(10000);

            // Assert - Should be much higher level
            Assert.True(player.Level > 5);
        }

        [Fact]
        public void AddExperience_ReducesExcessXP()
        {
            // Arrange
            var player = CreateTestPlayer();

            // Act
            player.AddExperience(LevelingSystem.XPToNextLevel(1) + 30); // 30 more than level 2 needs

            // Assert - the 30 is kept toward level 3
            Assert.Equal(30, player.Experience);
            Assert.Equal(2, player.Level);
        }

        [Fact]
        public void ExperienceToNextLevel_FollowsTheOneCurve()
        {
            var player = CreateTestPlayer();
            Assert.Equal(LevelingSystem.XPToNextLevel(1), player.ExperienceToNextLevel);

            player.AddExperience(LevelingSystem.XPToNextLevel(1));
            Assert.Equal(LevelingSystem.XPToNextLevel(2), player.ExperienceToNextLevel);
        }

        [Fact]
        public void AddExperience_PastTheLevelCap_IsLost()
        {
            var player = CreateTestPlayer();

            player.AddExperience(1_000_000);

            Assert.Equal(Player.MaxLevel, player.Level);
            Assert.Equal(0, player.Experience);
            Assert.Equal(0, player.ExperienceToNextLevel);
        }

        [Fact]
        public void Companions_LevelOnThePlayersCurve()
        {
            var companion = new CompanionRisk();
            Assert.Equal(LevelingSystem.XPToNextLevel(companion.Level), companion.ExperienceToNextLevel);

            companion.GainExperience(LevelingSystem.XPToNextLevel(companion.Level) + 5);

            Assert.Equal(2, companion.Level);
            Assert.Equal(5, companion.Experience);
            Assert.Equal(LevelingSystem.XPToNextLevel(2), companion.ExperienceToNextLevel);
        }

        [Fact]
        public void Companions_XPPastTheLevelCap_IsLost()
        {
            var companion = new CompanionRisk();

            companion.GainExperience(1_000_000);

            Assert.Equal(CompanionBase.MaxLevel, companion.Level);
            Assert.Equal(0, companion.Experience);
        }

        #endregion

        #region Inventory Tests

        [Fact]
        public void AddToInventory_AddsItem()
        {
            // Arrange
            var player = CreateTestPlayer();
            var item = CreateTestItem();

            // Act
            player.AddToInventory(item);

            // Assert
            Assert.Contains(item, player.Inventory.Items);
            Assert.Single(player.Inventory.Items);
        }

        [Fact]
        public void AddToInventory_MultipleItems_AddsAll()
        {
            // Arrange
            var player = CreateTestPlayer();
            var item1 = CreateTestItem("Item 1");
            var item2 = CreateTestItem("Item 2");
            var item3 = CreateTestItem("Item 3");

            // Act
            player.AddToInventory(item1);
            player.AddToInventory(item2);
            player.AddToInventory(item3);

            // Assert
            Assert.Equal(3, player.Inventory.Items.Count);
            Assert.Contains(item1, player.Inventory.Items);
            Assert.Contains(item2, player.Inventory.Items);
            Assert.Contains(item3, player.Inventory.Items);
        }

        [Fact]
        public void Gear_NeverStacks_EachPieceTakesASlot()
        {
            var player = CreateTestPlayer();

            player.AddToInventory(ItemDatabase.GetWeapon("iron sword"));
            player.AddToInventory(ItemDatabase.GetWeapon("iron sword"));
            player.AddToInventory(ItemDatabase.GetArmor("worn leather armor"));
            player.AddToInventory(ItemDatabase.GetArmor("worn leather armor"));

            Assert.Equal(4, player.Inventory.Items.Count);
            Assert.All(player.Inventory.Items, i => Assert.Equal(1, i.Quantity));
        }

        [Fact]
        public void OldSave_StackOfSwords_LoadsAsSeparateSwords()
        {
            var player = CreateTestPlayer();
            player.AddToInventory(ItemDatabase.GetWeapon("iron sword"));
            var save = SaveManager.CreateSaveData(player);
            save.InventoryItems[0].Quantity = 3; // Saved before gear stopped stacking

            var loaded = CreateTestPlayer();
            SaveManager.ApplySaveDataToPlayer(save, loaded);

            Assert.Equal(3, loaded.Inventory.Items.Count);
            Assert.All(loaded.Inventory.Items, i =>
            {
                Assert.Equal("Iron Sword", i.Name);
                Assert.Equal(1, i.Quantity);
            });
        }

        #endregion

        #region Equipment Tests

        [Theory]
        [InlineData("tattered cloth set", 10)]   // Cloth 0%
        [InlineData("worn leather armor", 9)]    // Leather -5%: 9.5, rounded down
        [InlineData("rusty chainmail set", 9)]   // Chainmail -10%
        [InlineData("battered plate set", 8)]    // Plate -20%
        public void Armor_CostsSpeed_ByItsWeight(string armorName, int expectedSpeed)
        {
            var player = new Player("TestHero"); // Speed 10
            Assert.Equal(10, player.GetEffectiveSpeed());

            player.EquipArmor(ItemDatabase.GetArmor(armorName));

            Assert.Equal(expectedSpeed, player.GetEffectiveSpeed());
            Assert.Equal(10, player.Speed); // The stat itself doesn't change
        }

        [Fact]
        public void ArmorSpeedCost_IsTheSameForCompanions()
        {
            var risk = new CompanionRisk(1);   // Speed 7, Royal Guard Mail (chainmail)
            Assert.Equal(6, risk.GetEffectiveSpeed());      // 6.3, rounded down
            Assert.Equal(6, risk.GetEffectiveSpeed(null));  // The companion version too

            var boon = new CompanionBoon(1);   // Speed 13, leather
            Assert.Equal(12, boon.GetEffectiveSpeed(null)); // 12.35, rounded down

            risk.EquippedArmor = null;
            Assert.Equal(7, risk.GetEffectiveSpeed());
        }

        [Fact]
        public void SpeedModifier_AddsAfterTheArmorCost()
        {
            var player = new Player("TestHero");
            player.EquipArmor(ItemDatabase.GetArmor("battered plate set")); // 8
            player.SpeedModifier = 3;

            Assert.Equal(11, player.GetEffectiveSpeed());
        }

        [Fact]
        public void EquipWeapon_SetsEquippedWeapon()
        {
            // Arrange
            var player = CreateTestPlayer();
            var weapon = CreateTestWeapon();

            // Act
            player.EquipWeapon(weapon);

            // Assert
            Assert.Equal(weapon, player.EquippedWeapon);
        }

        [Fact]
        public void EquipWeapon_ReplacesOldWeapon()
        {
            // Arrange
            var player = CreateTestPlayer();
            var weapon1 = CreateTestWeapon("Sword 1");
            var weapon2 = CreateTestWeapon("Sword 2");

            // Act
            player.EquipWeapon(weapon1);
            player.EquipWeapon(weapon2);

            // Assert
            Assert.Equal(weapon2, player.EquippedWeapon);
        }

        [Fact]
        public void EquipArmor_SetsEquippedArmor()
        {
            // Arrange
            var player = CreateTestPlayer();
            var armor = CreateTestArmor();

            // Act
            player.EquipArmor(armor);

            // Assert
            Assert.Equal(armor, player.EquippedArmor);
        }

        [Fact]
        public void EquipArmor_ReplacesOldArmor()
        {
            // Arrange
            var player = CreateTestPlayer();
            var armor1 = CreateTestArmor("Armor 1");
            var armor2 = CreateTestArmor("Armor 2");

            // Act
            player.EquipArmor(armor1);
            player.EquipArmor(armor2);

            // Assert
            Assert.Equal(armor2, player.EquippedArmor);
        }

        [Fact]
        public void EquipWeapon_CanEquipMultipleItemTypes()
        {
            // Arrange
            var player = CreateTestPlayer();
            var weapon = CreateTestWeapon();
            var armor = CreateTestArmor();

            // Act
            player.EquipWeapon(weapon);
            player.EquipArmor(armor);

            // Assert
            Assert.Equal(weapon, player.EquippedWeapon);
            Assert.Equal(armor, player.EquippedArmor);
        }

        #endregion

        #region Gold Tests

        [Fact]
        public void Gold_CanBeIncreased()
        {
            // Arrange
            var player = CreateTestPlayer();

            // Act
            player.Gold += 100;

            // Assert
            Assert.Equal(100, player.Gold);
        }

        [Fact]
        public void Gold_CanBeDecreased()
        {
            // Arrange
            var player = CreateTestPlayer();
            player.Gold = 100;

            // Act
            player.Gold -= 50;

            // Assert
            Assert.Equal(50, player.Gold);
        }

        #endregion

        #region Entity Methods Tests

        [Fact]
        public void HasEffect_NoEffects_ReturnsFalse()
        {
            // Arrange
            var player = CreateTestPlayer();

            // Act
            bool hasEffect = player.HasEffect<GameLogic.Abilities.AbilityEffect>();

            // Assert
            Assert.False(hasEffect);
        }

        [Fact]
        public void ActiveEffects_InitiallyEmpty()
        {
            // Arrange
            var player = CreateTestPlayer();

            // Act & Assert
            Assert.Empty(player.ActiveEffects);
        }

        #endregion

        #region PlayTime Tests

        [Fact]
        public void PlayTime_InitiallyZero()
        {
            // Arrange & Act
            var player = CreateTestPlayer();

            // Assert
            Assert.Equal(TimeSpan.Zero, player.PlayTime);
        }

        [Fact]
        public void PlayTime_CanBeSet()
        {
            // Arrange
            var player = CreateTestPlayer();
            var playTime = TimeSpan.FromHours(5);

            // Act
            player.PlayTime = playTime;

            // Assert
            Assert.Equal(playTime, player.PlayTime);
        }

        #endregion
    }
}