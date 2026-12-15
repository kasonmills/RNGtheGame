using System;
using Xunit;
using GameLogic.Entities.NPCs.Companions;
using GameLogic.Entities.Player;
using GameLogic.Items;

namespace GameLogic.Tests
{
    /// <summary>
    /// Phase 7 step 2 (built 2026-12-14): companion gear rules - equipping from the bag, signature
    /// item warnings, starting gear at the join level, Chance in cat form, Risk's armor rarity bonus.
    /// </summary>
    public class CompanionGearTests
    {
        private static (Player player, PartyManager party) NewParty() => (new Player("TestHero"), new PartyManager());

        // ----- Equipping from the bag -----

        [Fact]
        public void EquipFromBag_SwapsAndPutsTheOldPieceInTheBag()
        {
            var (player, party) = NewParty();
            var mage = new CompanionMage(1);
            party.RecruitCompanion(player, mage);
            var wand = ItemDatabase.GetWeapon("apprentice wand");
            player.Inventory.AddItem(wand);

            Assert.True(party.EquipFromBag(player, mage, wand, out _, out string warning));

            Assert.Same(wand, mage.EquippedWeapon);
            Assert.DoesNotContain(wand, player.Inventory.Items);
            Assert.Contains(player.Inventory.Items, i => i.Name == "Wooden Staff");
            Assert.Null(warning);
        }

        [Fact]
        public void EquipFromBag_WorksForThePlayerToo()
        {
            var (player, party) = NewParty();
            var sword = ItemDatabase.GetWeapon("iron sword");
            player.Inventory.AddItem(sword);

            Assert.True(party.EquipFromBag(player, player, sword, out _, out _));
            Assert.Same(sword, player.EquippedWeapon);
        }

        [Fact]
        public void EquipFromBag_Refuses_ItemsNotInTheBag_AndStrangers()
        {
            var (player, party) = NewParty();
            var sword = ItemDatabase.GetWeapon("iron sword");

            Assert.False(party.EquipFromBag(player, player, sword, out _, out _));         // Not in the bag
            player.Inventory.AddItem(sword);
            Assert.False(party.EquipFromBag(player, new CompanionMage(1), sword, out _, out _)); // Not recruited
            Assert.Contains(sword, player.Inventory.Items);
        }

        [Fact]
        public void SignatureItem_MovedOffItsOwner_GivesTheWarning_ButStillMoves()
        {
            var (player, party) = NewParty();
            var boon = new CompanionBoon(1);
            var risk = new CompanionRisk(1);
            party.RecruitCompanion(player, boon);
            party.RecruitCompanion(player, risk);
            var crossbow = boon.EquippedWeapon;

            Assert.True(party.Unequip(player, boon, weaponSlot: true, out _, out string offWarning));
            Assert.Contains("may not be as effective", offWarning);

            Assert.True(party.EquipFromBag(player, risk, crossbow, out _, out string onWarning));
            Assert.Contains("Boon", onWarning);
            Assert.Same(crossbow, risk.EquippedWeapon);
        }

        [Fact]
        public void SignatureItem_BackOnItsOwner_NoWarning()
        {
            var (player, party) = NewParty();
            var boon = new CompanionBoon(1);
            party.RecruitCompanion(player, boon);
            var crossbow = boon.EquippedWeapon;
            party.Unequip(player, boon, weaponSlot: true, out _, out _);

            Assert.True(party.EquipFromBag(player, boon, crossbow, out _, out string warning));
            Assert.Null(warning);
        }

        [Fact]
        public void Chance_CantWearGear_UntilHisHumanForm()
        {
            var (player, party) = NewParty();
            var chance = new CompanionChance();
            party.RecruitCompanion(player, chance);
            var sword = ItemDatabase.GetWeapon("iron sword");
            player.Inventory.AddItem(sword);

            Assert.False(party.EquipFromBag(player, chance, sword, out _, out _));

            chance.UnlockHumanForm();
            Assert.True(party.EquipFromBag(player, chance, sword, out _, out _));
        }

        // ----- Starting gear at the join level -----

        [Fact]
        public void LateRecruit_GetsTheirGearAtTheirLevel_WeaponPreRolled()
        {
            var player = new Player("TestHero") { Level = 11 };
            var party = new PartyManager();
            var boon = new CompanionBoon(1);

            party.RecruitCompanion(player, boon, new Random(7));

            Assert.Equal(10, boon.Level);
            Assert.Equal(10, boon.EquippedWeapon.Level);
            Assert.Equal(10, boon.EquippedArmor.Level);
            var plain = ItemDatabase.GetWeapon("boon's crossbow", 10);
            Assert.True(boon.EquippedWeapon.MinDamage + boon.EquippedWeapon.MaxDamage > plain.MinDamage + plain.MaxDamage);
        }

        [Fact]
        public void Recruit_WithoutAnRng_LeavesTheGearAlone()
        {
            var player = new Player("TestHero") { Level = 11 };
            var party = new PartyManager();
            var boon = new CompanionBoon(1);

            party.RecruitCompanion(player, boon);

            Assert.Equal(1, boon.EquippedWeapon.Level);
        }

        // ----- Risk -----

        [Theory]
        [InlineData(ItemRarity.Common, 0)]
        [InlineData(ItemRarity.Uncommon, 3)]
        [InlineData(ItemRarity.Rare, 6)]
        [InlineData(ItemRarity.Legendary, 10)]
        public void Risk_ArmorRarity_AddsToHisBlockChance(ItemRarity rarity, int bonus)
        {
            Assert.Equal(bonus, RoyalGuardArmorAbility.GetArmorRarityBonus(rarity));
        }

        [Fact]
        public void Risk_BlockChance_InHisUncommonMail_AtLevel1()
        {
            var risk = new CompanionRisk(1); // Royal Guard Mail is Uncommon
            Assert.Equal(15 + 3, risk.ArmorAbility.GetNoDamageChance(isDefending: false));
            Assert.Equal(30 + 3, risk.ArmorAbility.GetNoDamageChance(isDefending: true));
        }

        [Fact]
        public void Risk_BlockChance_StillCapsAt70()
        {
            var risk = new CompanionRisk(1);
            risk.RaiseToLevel(40);
            risk.EquippedArmor = ItemDatabase.GetArmor("dreadnought plate"); // Legendary
            Assert.Equal(70, risk.ArmorAbility.GetNoDamageChance(isDefending: true));
        }
    }
}
