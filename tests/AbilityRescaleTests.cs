using Xunit;
using GameLogic.Abilities;
using GameLogic.Abilities.PlayerAbilities;
using GameLogic.Abilities.WeaponMasteries;
using GameLogic.Entities.Player;

namespace GameLogic.Tests
{
    /// <summary>
    /// The ability rescale for the 10-40 caps (ability_rescale.md, approved 2026-12-04): level 1
    /// is about 1/3 of the max, the side bonuses, Heal as a share of max HP, the healing bonus in
    /// Player.Heal, and rank names by share of the cap.
    /// </summary>
    public class AbilityRescaleTests
    {
        private static T AtMax<T>(T ability) where T : Ability
        {
            ability.Level = ability.MaxLevel;
            return ability;
        }

        [Fact]
        public void Actives_HaveTheirLevel1AndMaxValues()
        {
            Assert.Equal(1.15, new AttackBoost().GetAttackMultiplier(), 3);
            Assert.Equal(1.50, AtMax(new AttackBoost()).GetAttackMultiplier(), 3);
            Assert.Equal(12, new DefenseBoost().GetDefenseReduction(), 3);
            Assert.Equal(35, AtMax(new DefenseBoost()).GetDefenseReduction(), 3);
            Assert.Equal(10, new CriticalStrike().GetCriticalChance(), 3);
            Assert.Equal(30, AtMax(new CriticalStrike()).GetCriticalChance(), 3);
            Assert.Equal(10, new HealingAbility().GetHealPercent(), 3);
            Assert.Equal(30, AtMax(new HealingAbility()).GetHealPercent(), 3);
        }

        [Fact]
        public void Passives_HaveTheirLevel1AndMaxValues()
        {
            Assert.Equal(7, new EvasionAbility().GetPassiveBonusValue());
            Assert.Equal(20, AtMax(new EvasionAbility()).GetPassiveBonusValue());
            Assert.Equal(10, new IronWillAbility().GetPassiveBonusValue());
            Assert.Equal(30, AtMax(new IronWillAbility()).GetPassiveBonusValue());
            Assert.Equal(3, new PrecisionTrainingAbility().GetPassiveBonusValue());
            Assert.Equal(10, AtMax(new PrecisionTrainingAbility()).GetPassiveBonusValue());
            Assert.Equal(5, new RallyingCryAbility().GetPassiveBonusValue());
            Assert.Equal(15, AtMax(new RallyingCryAbility()).GetPassiveBonusValue());
            Assert.Equal(5, new SwiftTacticsAbility().GetPassiveBonusValue());
            Assert.Equal(15, AtMax(new SwiftTacticsAbility()).GetPassiveBonusValue());

            var mastery = new WeaponMasteryAbility(WeaponFamily.Blades);
            Assert.Equal((3, 7, 2), (mastery.GetAccuracyBonus(), mastery.GetAttackDamageBonus(), mastery.GetCritChanceBonus()));
            AtMax(mastery);
            Assert.Equal((10, 20, 6), (mastery.GetAccuracyBonus(), mastery.GetAttackDamageBonus(), mastery.GetCritChanceBonus()));
        }

        [Fact]
        public void Executioner_StartsWithABonus()
        {
            var executioner = new ExecutionerAbility();
            Assert.Equal(3, executioner.GetCritChanceModifier());
            Assert.Equal(1.8, executioner.GetCritMultiplier(), 3);

            AtMax(executioner);
            Assert.Equal(10, executioner.GetCritChanceModifier());
            Assert.Equal(2.5, executioner.GetCritMultiplier(), 3);
        }

        [Fact]
        public void SideBonuses_HaveTheirLevel1AndMaxValues()
        {
            Assert.Equal(2, new AttackBoost().GetSideDamageBonus(), 3);
            Assert.Equal(5, AtMax(new AttackBoost()).GetSideDamageBonus(), 3);
            Assert.Equal(1, new CriticalStrike().GetSideAccuracyBonus());
            Assert.Equal(4, AtMax(new CriticalStrike()).GetSideAccuracyBonus());
            Assert.Equal(5, new HealingAbility().GetHealingReceivedBonus(), 3);
            Assert.Equal(15, AtMax(new HealingAbility()).GetHealingReceivedBonus(), 3);
            Assert.Equal(3, new DefenseBoost().GetHealingReceivedBonus(), 3);
            Assert.Equal(8, AtMax(new DefenseBoost()).GetHealingReceivedBonus(), 3);
        }

        [Fact]
        public void Heal_RestoresAShareOfMaxHP()
        {
            var player = new Player("TestHero") { MaxHealth = 400, Health = 100 };
            Assert.Equal(40, new HealingAbility().GetHealAmount(player));               // 10%
            Assert.Equal(120, AtMax(new HealingAbility()).GetHealAmount(player));       // 30%
        }

        [Fact]
        public void PlayerHeal_WithNoBonus_HealsTheAmount_UpToMax()
        {
            var player = new Player("TestHero") { MaxHealth = 100, Health = 50 };
            Assert.Equal(30, player.Heal(30));

            player.Health = 95;
            Assert.Equal(5, player.Heal(30)); // Only 5 to reach max

            Assert.Equal(0, player.Heal(50)); // Already full
        }

        [Fact]
        public void PlayerHeal_AddsTheChosenAbilitysHealingBonus()
        {
            var player = new Player("TestHero") { MaxHealth = 1000, Health = 100 };
            player.SelectedAbility = AtMax(new HealingAbility()); // +15%

            Assert.Equal(115, player.Heal(100));

            player.SelectedAbility = AtMax(new DefenseBoost());   // +8%
            Assert.Equal(108, player.Heal(100));
        }

        [Theory]
        [InlineData(1, "Novice")]
        [InlineData(3, "Adept")]       // 3/10 = 30%
        [InlineData(5, "Expert")]
        [InlineData(8, "Master")]
        [InlineData(10, "Grandmaster")]
        public void RankNames_FollowTheShareOfTheCap(int level, string rank)
        {
            var boost = new AttackBoost { Level = level }; // Common - cap 10
            Assert.Equal(rank, boost.RankName);
        }
    }
}
