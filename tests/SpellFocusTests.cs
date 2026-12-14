using System;
using System.Collections.Generic;
using Xunit;
using GameLogic.Abilities.WeaponMasteries;
using GameLogic.Combat;
using GameLogic.Entities;
using GameLogic.Entities.Enemies;
using GameLogic.Entities.Enemies.EnemyTypes;
using GameLogic.Entities.NPCs.Companions;
using GameLogic.Entities.Player;
using GameLogic.Items;
using GameLogic.Magic;
using GameLogic.Systems;

namespace GameLogic.Tests
{
    /// <summary>
    /// Staves and wands as spell foci and the Arcane Mastery (Phase 6 step 3, built 2026-12-14).
    /// </summary>
    public class SpellFocusTests
    {
        // ----- The numbers -----

        [Theory]
        [InlineData(ItemRarity.Common, 5, 3, 2)]
        [InlineData(ItemRarity.Uncommon, 10, 5, 3)]
        [InlineData(ItemRarity.Rare, 15, 8, 5)]
        [InlineData(ItemRarity.Legendary, 25, 12, 8)]
        public void FocusBonus_GrowsWithRarity(ItemRarity rarity, int staffDamage, int wandHit, int wandCrit)
        {
            Assert.Equal(staffDamage, SpellFocus.GetStaffDamagePercent(rarity));
            Assert.Equal(wandHit, SpellFocus.GetWandHitBonus(rarity));
            Assert.Equal(wandCrit, SpellFocus.GetWandCritBonus(rarity));
        }

        [Fact]
        public void Staff_GivesSpellDamageOnly()
        {
            var player = new Player("TestHero") { EquippedWeapon = ItemDatabase.GetWeapon("cosmos staff") };

            Assert.Equal(25, SpellFocus.GetSpellDamagePercent(player));
            Assert.Equal(0, SpellFocus.GetSpellHitBonus(player));
            Assert.Equal(0, SpellFocus.GetSpellCritBonus(player));
        }

        [Fact]
        public void Wand_GivesSpellHitAndCritOnly()
        {
            var player = new Player("TestHero") { EquippedWeapon = ItemDatabase.GetWeapon("reality warp wand") };

            Assert.Equal(0, SpellFocus.GetSpellDamagePercent(player));
            Assert.Equal(12, SpellFocus.GetSpellHitBonus(player));
            Assert.Equal(8, SpellFocus.GetSpellCritBonus(player));
        }

        [Fact]
        public void OtherWeapons_GiveNoSpellBonus()
        {
            var player = new Player("TestHero") { EquippedWeapon = ItemDatabase.GetWeapon("woodcutter's axe") };

            Assert.Equal(0, SpellFocus.GetSpellDamagePercent(player));
            Assert.Equal(0, SpellFocus.GetSpellHitBonus(player));
            Assert.Equal(0, SpellFocus.GetSpellCritBonus(player));
            Assert.Equal(0, SpellFocus.GetSpellDamagePercent(new Player("Unarmed")));
        }

        [Fact]
        public void CompanionsGetTheirFocusBonusToo()
        {
            Assert.Equal(5, SpellFocus.GetSpellDamagePercent(new CompanionMage(1))); // Wooden Staff, Common
        }

        // ----- The Arcane Mastery -----

        [Fact]
        public void ArcaneMastery_MultipliesTheFocusBonus_1xToDoubled()
        {
            var mastery = new WeaponMasteryAbility(WeaponFamily.Arcane);
            var player = new Player("TestHero") { EquippedWeapon = ItemDatabase.GetWeapon("wooden staff") };
            player.SetAbility(mastery);

            Assert.Equal(1.0, mastery.GetFocusBonusMultiplier());
            Assert.Equal(5, SpellFocus.GetSpellDamagePercent(player));

            mastery.Level = mastery.MaxLevel;
            Assert.Equal(2.0, mastery.GetFocusBonusMultiplier(), 6);
            Assert.Equal(10, SpellFocus.GetSpellDamagePercent(player), 6);

            player.EquippedWeapon = ItemDatabase.GetWeapon("apprentice wand");
            Assert.Equal(6, SpellFocus.GetSpellHitBonus(player));
            Assert.Equal(4, SpellFocus.GetSpellCritBonus(player));
        }

        [Fact]
        public void ArcaneMastery_DoesNothingWithoutAStaffOrWand()
        {
            var mastery = new WeaponMasteryAbility(WeaponFamily.Arcane) { Level = 30 };
            var player = new Player("TestHero") { EquippedWeapon = ItemDatabase.GetWeapon("woodcutter's axe") };
            player.SetAbility(mastery);

            Assert.Equal(1.0, SpellFocus.GetMasteryMultiplier(player));
        }

        [Fact]
        public void ArcaneMastery_GivesNoAttackBonuses_TheOthersDo()
        {
            Assert.False(new WeaponMasteryAbility(WeaponFamily.Arcane).GivesAttackBonuses);
            Assert.True(new WeaponMasteryAbility(WeaponFamily.Blades).GivesAttackBonuses);
            Assert.True(new WeaponMasteryAbility(WeaponFamily.Heavy).GivesAttackBonuses);
            Assert.True(new WeaponMasteryAbility(WeaponFamily.Ranged).GivesAttackBonuses);
        }

        // ----- In a fight -----

        [Fact]
        public void MageBlast_HitsHarderWithAStaff()
        {
            // Same seed, same roll - only the staff differs (Mage Blast never misses or crits)
            int plainRaw = MageBlastRaw("iron sword");
            int staffRaw = MageBlastRaw("cosmos staff"); // +25%

            Assert.InRange(staffRaw, (int)Math.Floor(plainRaw * 1.25), (int)Math.Ceiling(plainRaw * 1.25));
            Assert.True(staffRaw > plainRaw);
        }

        private static int MageBlastRaw(string weaponName)
        {
            var calculator = new DamageCalculator(new RNGManager(seed: 42));
            var caster = new Player("TestHero") { Level = 10, EquippedWeapon = ItemDatabase.GetWeapon(weaponName) };
            var result = calculator.CalculateSpell(caster, new Goblin(5), caster, SpellEffects.MageBlastMultiplier,
                canMiss: false, canCrit: false);
            return result.RawDamage;
        }

        [Fact]
        public void ArcaneMastery_EarnsXP_FromSpellsCastWithAFocus()
        {
            var (combat, player, enemy, mastery) = StartFight("wooden staff");

            Assert.True(combat.SubmitPlayerAction(CombatAction.CastSpell(player, SpellId.MageBlast, enemy)));

            Assert.True(mastery.Experience > 0 || mastery.Level > 1);
        }

        [Fact]
        public void ArcaneMastery_EarnsNoXP_FromPlainAttacks()
        {
            var (combat, player, enemy, mastery) = StartFight("wooden staff");

            Assert.True(combat.SubmitPlayerAction(CombatAction.Attack(player, enemy)));

            Assert.Equal(0, mastery.Experience);
            Assert.Equal(1, mastery.Level);
        }

        [Fact]
        public void ArcaneMastery_EarnsNoXP_FromSpellsWithoutAFocus()
        {
            var (combat, player, enemy, mastery) = StartFight("iron sword");

            Assert.True(combat.SubmitPlayerAction(CombatAction.CastSpell(player, SpellId.MageBlast, enemy)));

            Assert.Equal(0, mastery.Experience);
            Assert.Equal(1, mastery.Level);
        }

        private static (CombatManager combat, Player player, EnemyBase enemy, WeaponMasteryAbility mastery) StartFight(string weaponName)
        {
            var combat = new CombatManager(new RNGManager(seed: 4));
            var player = new Player("TestHero") { Level = 10, Health = 50000, MaxHealth = 50000 };
            player.EquippedWeapon = ItemDatabase.GetWeapon(weaponName);
            var mastery = new WeaponMasteryAbility(WeaponFamily.Arcane);
            player.SetAbility(mastery);
            player.SpellCosts.EnsureRolled(DifficultyLevel.Normal, new RNGManager(seed: 1));
            player.Spells.Learn(SpellId.MageBlast);

            var enemy = new Goblin(5) { MaxHealth = 100000, Health = 100000 };
            combat.StartCombat(player, new List<EnemyBase> { enemy }, new List<Entity>());
            Assert.True(combat.IsWaitingForPlayerAction);
            return (combat, player, enemy, mastery);
        }
    }
}
