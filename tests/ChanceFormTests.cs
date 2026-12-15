using System.Linq;
using System.Text.Json;
using Xunit;
using GameLogic.Core;
using GameLogic.Data;
using GameLogic.Entities.NPCs.Companions;
using GameLogic.Entities.Player;
using GameLogic.Items;
using GameLogic.Systems;

namespace GameLogic.Tests
{
    /// <summary>
    /// Phase 7 step 4 (built 2026-12-14): Chance's human form and switching between forms.
    /// </summary>
    public class ChanceFormTests
    {
        [Fact]
        public void BeforeTheDemonPrince_HesAlwaysACat()
        {
            var chance = new CompanionChance();
            var rng = new RNGManager(seed: 1);

            for (int i = 0; i < 200; i++)
            {
                Assert.False(chance.RollFormSwitch(rng));
            }
            Assert.Equal(ChanceForm.Cat, chance.Form);
            Assert.False(chance.CanWearGear);
            Assert.False(chance.GearWorks);
        }

        [Fact]
        public void Unlocking_MakesHimHuman_AndLetsHimWearGear()
        {
            var chance = new CompanionChance();

            Assert.True(chance.UnlockHumanForm());

            Assert.Equal(ChanceForm.Human, chance.Form);
            Assert.True(chance.CanWearGear);
            Assert.True(chance.GearWorks);
            Assert.False(chance.UnlockHumanForm()); // Only once
        }

        [Fact]
        public void AfterEachAttack_About20PercentSwitchForm()
        {
            var chance = new CompanionChance();
            chance.UnlockHumanForm();
            var rng = new RNGManager(seed: 9);

            int switches = 0;
            for (int i = 0; i < 2000; i++)
            {
                var before = chance.Form;
                if (chance.RollFormSwitch(rng))
                {
                    switches++;
                    Assert.NotEqual(before, chance.Form);
                }
            }
            Assert.InRange(switches, 300, 500); // 20% of 2000 = 400
        }

        [Fact]
        public void AsACat_HisArmorCostsNoSpeed_AndHisGearDoesNothing()
        {
            var chance = new CompanionChance();
            chance.UnlockHumanForm();
            chance.EquippedArmor = ItemDatabase.GetArmor("dreadnought plate");
            double humanCost = chance.ArmorSpeedCost;

            chance.RestoreForm(humanFormUnlocked: true, ChanceForm.Cat);

            Assert.NotEqual(0.0, humanCost);
            Assert.Equal(0.0, chance.ArmorSpeedCost);
            Assert.False(chance.GearWorks);
        }

        [Fact]
        public void InHumanForm_HeFightsWithHisWeapon()
        {
            var chance = new CompanionChance(); // Level 1
            chance.UnlockHumanForm();
            chance.EquippedWeapon = ItemDatabase.GetWeapon("iron sword");
            var rng = new RNGManager(seed: 3);

            for (int i = 0; i < 100; i++)
            {
                int damage = chance.RollAttackDamage(rng);
                Assert.InRange(damage, chance.EquippedWeapon.MinDamage * 2, chance.EquippedWeapon.MaxDamage * 2);
            }
            Assert.Equal(chance.EquippedWeapon.Accuracy, chance.AttackAccuracy);
        }

        [Fact]
        public void Save_KeepsHisFormAndTheUnlock()
        {
            var player = new Player("TestHero");
            var party = new PartyManager();
            var chance = new CompanionChance();
            party.RecruitCompanion(player, chance);
            chance.UnlockHumanForm();
            chance.RestoreForm(true, ChanceForm.Cat); // Currently a cat, human unlocked

            var json = JsonSerializer.Serialize(SaveManager.CreateSaveData(player, party: party));
            var loaded = SaveManager.LoadCompanions(JsonSerializer.Deserialize<SaveData>(json)).OfType<CompanionChance>().Single();

            Assert.True(loaded.HumanFormUnlocked);
            Assert.Equal(ChanceForm.Cat, loaded.Form);
        }

        [Fact]
        public void OldSave_WithoutTheFields_LoadsACat()
        {
            var chance = new CompanionChance();
            chance.RestoreForm(humanFormUnlocked: false, ChanceForm.Human); // A form without the unlock is ignored

            Assert.Equal(ChanceForm.Cat, chance.Form);
            Assert.False(chance.HumanFormUnlocked);
        }

        [Fact]
        public void GameManager_UnlocksTheRecruitedChance()
        {
            var gameManager = new GameManager();
            gameManager.StartNewGame("TestHero", DifficultyLevel.Normal, Player.GetAvailableAbilities()[0]);
            gameManager.FinishIntro(); // Chance joins before the tutorial fight

            Assert.True(gameManager.UnlockChanceHumanForm());

            var chance = gameManager.Party.RecruitedCompanions.OfType<CompanionChance>().Single();
            Assert.Equal(ChanceForm.Human, chance.Form);
        }
    }
}
