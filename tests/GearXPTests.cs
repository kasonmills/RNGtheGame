using System.Collections.Generic;
using Xunit;
using GameLogic.Combat;
using GameLogic.Items;
using GameLogic.Progression;
using GameLogic.Systems;
using GameLogic.Entities.Player;
using GameLogic.Entities.Enemies;
using GameLogic.Entities.Enemies.EnemyTypes;

namespace GameLogic.Tests
{
    /// <summary>
    /// Gear XP (Phase 5 step 7, built 2026-12-04): one flat cost per level for every rarity, a
    /// weapon earns on each hit it lands, armor on each hit its wearer takes, and the blacksmith
    /// flag comes up when a level is earned.
    /// </summary>
    public class GearXPTests
    {
        [Fact]
        public void EveryRarity_CostsTheSamePerLevel()
        {
            Assert.Equal(LevelingSystem.GearXPPerLevel, ItemDatabase.GetWeapon("iron sword").ExperienceToNextLevel);
            Assert.Equal(LevelingSystem.GearXPPerLevel, ItemDatabase.GetArmor("rough linen set").ExperienceToNextLevel);
        }

        [Fact]
        public void EarningALevel_FlagsItForTheBlacksmith_AndStopsThere()
        {
            var sword = ItemDatabase.GetWeapon("iron sword");

            sword.GainExperience(LevelingSystem.GearXPPerLevel - 1);
            Assert.False(sword.ReadyForUpgrade);

            sword.GainExperience(1);
            Assert.True(sword.ReadyForUpgrade);

            sword.GainExperience(100); // Nothing more while it waits
            Assert.Equal(LevelingSystem.GearXPPerLevel, sword.Experience);
        }

        [Fact]
        public void AnUpgrade_SpendsTheLevelsXP()
        {
            var armor = ItemDatabase.GetArmor("rough linen set");
            int level = armor.Level;

            armor.GainExperience(LevelingSystem.GearXPPerLevel);
            Assert.True(armor.CompleteUpgrade());

            Assert.Equal(level + 1, armor.Level);
            Assert.Equal(0, armor.Experience);
            Assert.False(armor.ReadyForUpgrade);
        }

        [Fact]
        public void AtTheCap_NoMoreXP()
        {
            var sword = ItemDatabase.GetWeapon("iron sword");
            sword.Level = sword.MaxLevel;

            sword.GainExperience(500);

            Assert.Equal(0, sword.Experience);
            Assert.Equal(0, sword.ExperienceToNextLevel);
            Assert.False(sword.ReadyForUpgrade);
        }

        [Fact]
        public void InAFight_TheWeaponEarnsOnHits_AndTheArmorOnHitsTaken()
        {
            var combat = new CombatManager(new RNGManager(seed: 8));
            var player = new Player("TestHero") { Level = 10, Health = 50000, MaxHealth = 50000 };
            player.EquippedWeapon = ItemDatabase.GetWeapon("iron sword");
            player.EquippedArmor = ItemDatabase.GetArmor("rough linen set");
            var goblin = new Goblin(5) { MaxHealth = 100000, Health = 100000 };

            combat.StartCombat(player, new List<EnemyBase> { goblin });
            for (int i = 0; i < 6 && combat.IsCombatActive; i++)
            {
                if (combat.IsWaitingForPlayerAction)
                {
                    combat.SubmitPlayerAction(CombatAction.Attack(player, goblin));
                }
            }

            int weaponXP = player.EquippedWeapon.Experience;
            int armorXP = player.EquippedArmor.Experience;
            Assert.True(weaponXP > 0 || player.EquippedWeapon.ReadyForUpgrade);
            Assert.Equal(0, weaponXP % LevelingSystem.WeaponXPPerHit);
            Assert.Equal(0, armorXP % LevelingSystem.ArmorXPPerHitTaken);
        }
    }
}
