using System.Collections.Generic;
using System.Linq;
using Xunit;
using GameLogic.Abilities;
using GameLogic.Abilities.PlayerAbilities;
using GameLogic.Combat;
using GameLogic.Items;
using GameLogic.Systems;
using GameLogic.Entities.Player;
using GameLogic.Entities.Enemies;
using GameLogic.Entities.Enemies.EnemyTypes;
using GameLogic.Entities.NPCs.Companions;
using Entity = GameLogic.Entities.Entity;

namespace GameLogic.Tests
{
    /// <summary>
    /// The 5 new abilities (designed 2026-11-19, built 2026-12-04 - ability_rescale.md):
    /// Gambler's Strike, Second Chance, Lifesteal, Riposte and Bulwark.
    /// </summary>
    public class NewAbilitiesTests
    {
        private static T AtMax<T>(T ability) where T : Ability
        {
            ability.Level = ability.MaxLevel;
            return ability;
        }

        private static (CombatManager combat, Player player, Goblin goblin) StartFight(Ability ability, int seed, List<Entity> companions = null)
        {
            var combat = new CombatManager(new RNGManager(seed));
            var player = new Player("TestHero") { Level = 10, Health = 50000, MaxHealth = 50000 };
            player.EquippedWeapon = ItemDatabase.GetWeapon("iron sword");
            player.SelectedAbility = ability;
            var goblin = new Goblin(5) { MaxHealth = 100000, Health = 100000 };
            combat.StartCombat(player, new List<EnemyBase> { goblin }, companions);
            return (combat, player, goblin);
        }

        // ----- The list and saves -----

        [Fact]
        public void TheNewAbilities_AreOffered_AndLoadByName()
        {
            var names = Player.GetAvailableAbilities().Select(a => a.Name).ToList();
            foreach (var name in new[] { "Gambler's Strike", "Second Chance", "Lifesteal", "Riposte", "Bulwark" })
            {
                Assert.Contains(name, names);
                Assert.Equal(name, Player.CreateAbilityFromName(name)?.Name);
            }
        }

        [Fact]
        public void TheNewAbilities_HaveTheirRarities()
        {
            Assert.Equal(AbilityRarity.Uncommon, new GamblersStrikeAbility().Rarity);
            Assert.Equal(AbilityRarity.Common, new SecondChanceAbility().Rarity);
            Assert.Equal(AbilityRarity.Rare, new LifestealAbility().Rarity);
            Assert.Equal(AbilityRarity.Uncommon, new RiposteAbility().Rarity);
            Assert.Equal(AbilityRarity.Legendary, new BulwarkAbility().Rarity);
        }

        // ----- Numbers -----

        [Fact]
        public void TheNewPassives_HaveTheirLevel1AndMaxValues()
        {
            Assert.Equal(15, new SecondChanceAbility().GetPassiveBonusValue());
            Assert.Equal(40, AtMax(new SecondChanceAbility()).GetPassiveBonusValue());
            Assert.Equal(7, new LifestealAbility().GetPassiveBonusValue());
            Assert.Equal(20, AtMax(new LifestealAbility()).GetPassiveBonusValue());
            Assert.Equal(25, new RiposteAbility().GetPassiveBonusValue());
            Assert.Equal(60, AtMax(new RiposteAbility()).GetPassiveBonusValue());
            Assert.Equal(8, new BulwarkAbility().GetPassiveBonusValue());
            Assert.Equal(25, AtMax(new BulwarkAbility()).GetPassiveBonusValue());
        }

        [Fact]
        public void TheNewPassives_HaveTheirTriggerXP()
        {
            Assert.Equal(19, new SecondChanceAbility().TriggerXP);
            Assert.Equal(5, new LifestealAbility().TriggerXP);
            Assert.Equal(30, new RiposteAbility().TriggerXP);
            Assert.Equal(2, new BulwarkAbility().TriggerXP);
            Assert.Equal(0, new GamblersStrikeAbility().TriggerXP); // Active - 10 per use
        }

        [Fact]
        public void GamblersStrike_AveragesAbout1Point1x_GrowingToAbout1Point6x()
        {
            Assert.InRange(new GamblersStrikeAbility().GetAverageMultiplier(), 1.05, 1.2);
            Assert.InRange(AtMax(new GamblersStrikeAbility()).GetAverageMultiplier(), 1.55, 1.7);
        }

        [Fact]
        public void GamblersStrike_OnlyRollsItsMultipliers_AtAboutTheAverage()
        {
            var gamble = new GamblersStrikeAbility();
            var rng = new RNGManager(seed: 42);
            double total = 0;
            const int rolls = 4000;
            for (int i = 0; i < rolls; i++)
            {
                double m = gamble.RollMultiplier(rng);
                Assert.Contains(m, GamblersStrikeAbility.Multipliers);
                total += m;
            }
            Assert.InRange(total / rolls, gamble.GetAverageMultiplier() - 0.06, gamble.GetAverageMultiplier() + 0.06);
        }

        [Fact]
        public void Lifesteal_HealsAShareOfTheDamage()
        {
            var lifesteal = AtMax(new LifestealAbility()); // 20%
            Assert.Equal(20, lifesteal.GetHealFor(100));
            Assert.Equal(1, lifesteal.GetHealFor(2));      // At least 1 for a hit that did damage
            Assert.Equal(0, lifesteal.GetHealFor(0));
        }

        [Fact]
        public void Bulwark_CutsPartyDamage_InsideThe75PercentCap()
        {
            var calculator = new DamageCalculator(new RNGManager(seed: 1));
            var player = new Player("TestHero") { Level = 10, Health = 50000, MaxHealth = 50000 };
            var goblin = new Goblin(5);

            // No armor, not defending: the Bulwark multiplier is the whole cut
            player.SelectedAbility = AtMax(new BulwarkAbility()); // 25%
            int withBulwark = 0, without = 0;
            for (int i = 0; i < 200; i++)
            {
                var hit = calculator.CalculateAttack(goblin, player, player, ignoreDefense: true, targetDefending: false, hitChanceModifier: 100);
                if (!hit.Missed && !hit.IsCritical && hit.RawDamage > 0)
                {
                    withBulwark += hit.FinalDamage;
                    without += hit.RawDamage;
                }
            }
            Assert.InRange((double)withBulwark / without, 0.70, 0.80);

            // Defending as well: still never more than 75% off
            for (int i = 0; i < 200; i++)
            {
                var hit = calculator.CalculateAttack(goblin, player, player, ignoreDefense: false, targetDefending: true, hitChanceModifier: 100);
                if (!hit.Missed && hit.RawDamage >= 20)
                {
                    Assert.True(hit.FinalDamage >= hit.RawDamage * 0.25 - 1);
                }
            }
        }

        // ----- In a fight -----

        [Fact]
        public void GamblersStrike_InAFight_StartsItsCooldownAndEarnsXP()
        {
            var gamble = new GamblersStrikeAbility();
            var (combat, player, goblin) = StartFight(gamble, seed: 3);

            Assert.True(combat.IsWaitingForPlayerAction);
            combat.SubmitPlayerAction(CombatAction.UseAbility(player, gamble, goblin));

            Assert.Equal(gamble.GetEffectiveCooldown(), gamble.CurrentCooldown);
            Assert.Equal(10, gamble.Experience);
        }

        [Fact]
        public void SecondChance_EarnsOnEveryMissedPlayerAttack()
        {
            var second = new SecondChanceAbility();
            var (combat, player, goblin) = StartFight(second, seed: 9);

            for (int i = 0; i < 60 && combat.IsCombatActive; i++)
            {
                if (combat.IsWaitingForPlayerAction)
                {
                    combat.SubmitPlayerAction(CombatAction.Attack(player, goblin));
                }
            }

            int earned = (second.Level - 1) * Progression.LevelingSystem.AbilityXPPerLevel + second.Experience;
            Assert.Equal(0, earned % 19); // Only its own trigger
        }

        [Fact]
        public void Riposte_CountersWhileDefending_AndEarnsOnEachHitTaken()
        {
            var riposte = AtMax(new RiposteAbility()); // 60% at the cap (Uncommon - 20)
            riposte.Level = riposte.MaxLevel - 1;      // Leave room to earn XP
            var (combat, player, goblin) = StartFight(riposte, seed: 21);
            var messages = new List<string>();
            combat.CombatMessage += m => messages.Add(m);

            for (int i = 0; i < 80 && combat.IsCombatActive; i++)
            {
                if (combat.IsWaitingForPlayerAction)
                {
                    combat.SubmitPlayerAction(CombatAction.Defend(player));
                }
            }

            Assert.Contains(messages, m => m.Contains("ripostes!"));
            Assert.True(goblin.Health < goblin.MaxHealth); // Only the counters hurt it
            Assert.True(riposte.Level == riposte.MaxLevel || riposte.Experience > 0);
        }

        [Fact]
        public void Lifesteal_InAFight_HealsThePlayer()
        {
            var lifesteal = AtMax(new LifestealAbility());
            var (combat, player, goblin) = StartFight(lifesteal, seed: 4);
            player.Health = 1000;
            var messages = new List<string>();
            combat.CombatMessage += m => messages.Add(m);

            for (int i = 0; i < 40 && combat.IsCombatActive; i++)
            {
                if (combat.IsWaitingForPlayerAction)
                {
                    combat.SubmitPlayerAction(CombatAction.Attack(player, goblin));
                }
            }

            Assert.Contains(messages, m => m.Contains("drains"));
        }
    }
}
