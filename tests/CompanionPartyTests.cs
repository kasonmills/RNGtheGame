using System.Linq;
using System.Text.Json;
using Xunit;
using GameLogic.Combat;
using GameLogic.Data;
using GameLogic.Entities.NPCs.Companions;
using GameLogic.Entities.Player;
using GameLogic.Items;
using GameLogic.Systems;

namespace GameLogic.Tests
{
    /// <summary>
    /// Phase 7 step 1 (built 2026-12-14): the saved direct-control toggle, and a companion
    /// leaving the party for good (Risk's leave hook).
    /// </summary>
    public class CompanionPartyTests
    {
        // ----- Direct control -----

        [Fact]
        public void DirectControl_IsKeptOnTheCompanion_AcrossFights()
        {
            var mage = new CompanionMage(1);
            new CombatManager(new RNGManager(seed: 1)).SetDirectControl(mage, true);

            Assert.True(mage.PlayerControls);
            Assert.True(new CombatManager(new RNGManager(seed: 2)).IsDirectlyControlled(mage));

            new CombatManager(new RNGManager(seed: 3)).SetDirectControl(mage, false);
            Assert.False(mage.PlayerControls);
        }

        [Fact]
        public void DirectControl_IsSaved()
        {
            var player = new Player("TestHero");
            var party = new PartyManager();
            var mage = new CompanionMage(1) { PlayerControls = true };
            party.RecruitCompanion(player, mage);

            var json = JsonSerializer.Serialize(SaveManager.CreateSaveData(player, party: party));
            var loaded = SaveManager.LoadCompanions(JsonSerializer.Deserialize<SaveData>(json));

            Assert.True(loaded.OfType<CompanionMage>().Single().PlayerControls);
        }

        // ----- Leaving for good -----

        [Fact]
        public void LeavingForGood_TakesTheSignatureArmor_ReturnsTheRest_AndTheBonus()
        {
            var player = new Player("TestHero");
            int maxHealthBefore = player.MaxHealth;
            var party = new PartyManager();
            var risk = new CompanionRisk(1);
            party.RecruitCompanion(player, risk);
            Assert.True(player.MaxHealth > maxHealthBefore); // His +10% max health

            Assert.True(party.LeaveForGood(player, risk, out var leftBehind));

            Assert.DoesNotContain(risk, party.RecruitedCompanions);
            Assert.False(risk.InParty);
            Assert.Equal(maxHealthBefore, player.MaxHealth);
            Assert.Empty(leftBehind);

            Assert.Equal(CompanionRisk.SignatureArmorName, risk.EquippedArmor.Name);               // Leaves with him
            Assert.DoesNotContain(player.Inventory.Items, i => i.Name == CompanionRisk.SignatureArmorName);
            Assert.Contains(player.Inventory.Items, i => i is Weapon && i.Name == "Rusty Sword");  // Comes back
            Assert.Null(risk.EquippedWeapon);
        }

        [Fact]
        public void LeavingForGood_GearTheBagCantHold_IsHandedBack()
        {
            var player = new Player("TestHero");
            player.Inventory.MaxCapacity = 0;
            var party = new PartyManager();
            var risk = new CompanionRisk(1);
            party.RecruitCompanion(player, risk);

            Assert.True(party.LeaveForGood(player, risk, out var leftBehind));

            Assert.Contains(leftBehind, i => i.Name == "Rusty Sword");
        }

        [Fact]
        public void LeavingForGood_SomeoneNotRecruited_ChangesNothing()
        {
            var party = new PartyManager();
            Assert.False(party.LeaveForGood(new Player("TestHero"), new CompanionRisk(1), out _));
        }

        [Fact]
        public void SignatureItems_AreBoonsCrossbowAndRisksMail()
        {
            Assert.True(new CompanionBoon(1).IsSignatureItem(ItemDatabase.GetWeapon("boon's crossbow")));
            Assert.True(new CompanionRisk(1).IsSignatureItem(ItemDatabase.GetArmor("royal guard mail")));
            Assert.False(new CompanionRisk(1).IsSignatureItem(ItemDatabase.GetWeapon("rusty sword")));
            Assert.False(new CompanionMage(1).IsSignatureItem(ItemDatabase.GetWeapon("wooden staff")));
        }
    }
}
