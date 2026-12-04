using System.Collections.Generic;
using System.Linq;
using Xunit;
using GameLogic.Abilities;
using GameLogic.Abilities.PlayerAbilities;
using GameLogic.Abilities.WeaponMasteries;
using GameLogic.Combat;
using GameLogic.Items;
using GameLogic.Progression;
using GameLogic.Systems;
using GameLogic.Entities.Player;
using GameLogic.Entities.Enemies;
using GameLogic.Entities.Enemies.EnemyTypes;
using GameLogic.Entities.NPCs.Companions;
using Entity = GameLogic.Entities.Entity;

namespace GameLogic.Tests
{
    /// <summary>
    /// Ability XP (Phase 5 step 4, built 2026-12-04): one flat cost per level for every rarity,
    /// a flat 10 XP per active use, each passive's own XP per trigger, and the companions' half
    /// share of the player's ability XP.
    /// </summary>
    public class AbilityXPTests
    {
        private static int TotalXP(Ability ability) =>
            (ability.Level - 1) * LevelingSystem.AbilityXPPerLevel + ability.Experience;

        [Fact]
        public void EveryRarity_CostsTheSamePerLevel()
        {
            Assert.Equal(LevelingSystem.AbilityXPPerLevel, new AttackBoost().ExperienceToNextLevel);       // Common
            Assert.Equal(LevelingSystem.AbilityXPPerLevel, new CriticalStrike().ExperienceToNextLevel);    // Uncommon
            Assert.Equal(LevelingSystem.AbilityXPPerLevel, new EvasionAbility().ExperienceToNextLevel);    // Rare
            Assert.Equal(LevelingSystem.AbilityXPPerLevel, new ExecutionerAbility().ExperienceToNextLevel); // Legendary
        }

        [Fact]
        public void AnActiveUse_IsAFlat10XP_EveryTime()
        {
            var boost = new AttackBoost();

            boost.GainCombatExperience();
            boost.GainCombatExperience();
            Assert.Equal(2 * LevelingSystem.ActiveUseXP, boost.Experience); // No climb for repeat uses

            boost.GainCombatExperience(); // 30 - a level
            Assert.Equal(2, boost.Level);
            Assert.Equal(0, boost.Experience);
        }

        [Fact]
        public void XPLeftOverAfterALevel_IsKept()
        {
            var evasion = new EvasionAbility();

            evasion.GainExperience(LevelingSystem.AbilityXPPerLevel + 15);

            Assert.Equal(2, evasion.Level);
            Assert.Equal(15, evasion.Experience);
        }

        [Fact]
        public void XPPastTheCap_IsLost()
        {
            var boost = new AttackBoost(); // Common - cap 10

            boost.GainExperience(100_000);

            Assert.Equal(boost.MaxLevel, boost.Level);
            Assert.Equal(0, boost.Experience);
            Assert.Equal(0, boost.ExperienceToNextLevel);
        }

        [Fact]
        public void Passives_HaveTheirOwnTriggerXP_ActivesNone()
        {
            Assert.Equal(8, new EvasionAbility().TriggerXP);
            Assert.Equal(15, new IronWillAbility().TriggerXP);
            Assert.Equal(4, new ExecutionerAbility().TriggerXP);
            Assert.Equal(4, new WeaponMasteryAbility(WeaponFamily.Blades).TriggerXP);
            Assert.Equal(1, new PrecisionTrainingAbility().TriggerXP);
            Assert.Equal(1, new RallyingCryAbility().TriggerXP);
            Assert.Equal(1, new SwiftTacticsAbility().TriggerXP);
            Assert.Equal(0, new AttackBoost().TriggerXP);
        }

        [Fact]
        public void ExperienceThisFight_CountsUntilReset()
        {
            var evasion = new EvasionAbility();

            evasion.GainTriggerExperience();
            evasion.GainTriggerExperience();
            Assert.Equal(16, evasion.ExperienceThisFight);

            evasion.ResetCombatUsage();
            Assert.Equal(0, evasion.ExperienceThisFight);
        }

        [Fact]
        public void Evasion_EarnsWhenThePlayerIsAttacked()
        {
            var combat = new CombatManager(new RNGManager(seed: 5));
            var player = new Player("TestHero") { Level = 10, Health = 50000, MaxHealth = 50000 };
            player.SelectedAbility = new EvasionAbility();
            var goblin = new Goblin(1) { MaxHealth = 100000, Health = 100000 };

            combat.StartCombat(player, new List<EnemyBase> { goblin });
            for (int i = 0; i < 40 && combat.IsCombatActive; i++)
            {
                if (combat.IsWaitingForPlayerAction)
                {
                    combat.SubmitPlayerAction(CombatAction.Defend(player));
                }
            }

            Assert.True(TotalXP(player.SelectedAbility) > 0);
            Assert.Equal(0, TotalXP(player.SelectedAbility) % 8); // Only Evasion's triggers
        }

        [Fact]
        public void RallyingCry_EarnsOnPartyAttacks()
        {
            var combat = new CombatManager(new RNGManager(seed: 7));
            var player = new Player("TestHero") { Level = 10, Health = 50000, MaxHealth = 50000 };
            player.EquippedWeapon = ItemDatabase.GetWeapon("iron sword");
            var rally = new RallyingCryAbility();
            player.SelectedAbility = rally;
            var risk = new CompanionRisk(5) { MaxHealth = 50000, Health = 50000 };
            risk.JoinParty();
            var goblin = new Goblin(1) { MaxHealth = 100000, Health = 100000 };

            combat.StartCombat(player, new List<EnemyBase> { goblin }, new List<Entity> { risk });
            int playerAttacks = 0;
            for (int i = 0; i < 40 && combat.IsCombatActive && playerAttacks < 3; i++)
            {
                if (combat.IsWaitingForPlayerAction)
                {
                    combat.SubmitPlayerAction(CombatAction.Attack(player, goblin));
                    playerAttacks++;
                }
            }

            // At least 1 XP for each of the player's attacks (plus any of Risk's)
            Assert.True(TotalXP(rally) >= playerAttacks);
        }

        [Fact]
        public void ABenchedCompanionsAbilities_GetHalfThePlayersAbilityXP()
        {
            var combat = new CombatManager(new RNGManager(seed: 11));
            var player = new Player("TestHero") { Level = 10, Health = 50000, MaxHealth = 50000 };
            player.EquippedWeapon = ItemDatabase.GetWeapon("iron sword");
            var evasion = new EvasionAbility();
            player.SelectedAbility = evasion;
            var felicity = new CompanionFelicity(1); // Recruited, not in the fighting party - benched
            var divineLight = felicity.GetCombatAbilities().Single();
            var slimes = new List<EnemyBase> { new Slime(1), new Slime(1) };

            combat.StartCombat(player, slimes, new List<Entity> { felicity });
            for (int i = 0; i < 300 && combat.IsCombatActive; i++)
            {
                if (combat.IsWaitingForPlayerAction)
                {
                    var target = slimes.FirstOrDefault(s => s.IsAlive());
                    if (target == null) break;
                    combat.SubmitPlayerAction(CombatAction.Attack(player, target));
                }
            }

            Assert.False(combat.IsCombatActive);
            Assert.Equal(TotalXP(evasion) / 2, TotalXP(divineLight));
        }
    }
}
