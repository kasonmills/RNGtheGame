using System.Collections.Generic;
using System.Linq;
using Xunit;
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
    /// The one combat decision-maker (CombatAI, built 2026-12-02): enemies and auto
    /// companions go through it, and companions now target by their own patterns, with the
    /// same 2:1 front-row weighting on their random picks.
    /// </summary>
    public class CombatAITests
    {
        [Fact]
        public void Companions_HaveTheirDecidedPatterns()
        {
            Assert.Equal(EnemyTargetPattern.Random, new CompanionChance().Targeting);
            Assert.Equal(EnemyTargetPattern.LastAttacker, new CompanionMage(1).Targeting);
            Assert.Equal(EnemyTargetPattern.BiggestThreat, new CompanionBoon(1).Targeting);
            Assert.Equal(EnemyTargetPattern.MostWounded, new CompanionRisk(1).Targeting);
            Assert.Equal(EnemyTargetPattern.WeakestDefense, new CompanionFelicity(1).Targeting);
        }

        [Fact]
        public void CompanionRandomPicks_FavourFrontRowEnemies_TwoToOne()
        {
            var combat = new CombatManager(new RNGManager(seed: 42));
            var player = new Player("TestHero") { Level = 10, Health = 50000, MaxHealth = 50000 };
            player.EquippedWeapon = ItemDatabase.GetWeapon("rusty sword");
            var chance = new CompanionChance { MaxHealth = 50000, Health = 50000 };
            chance.JoinParty();
            var goblin = new Goblin(1) { MaxHealth = 100000, Health = 100000 };          // Front row
            var archer = new KingdomBArcher(1) { MaxHealth = 100000, Health = 100000 };  // Back row

            combat.StartCombat(player, new List<EnemyBase> { goblin, archer }, new List<Entity> { chance });
            Assert.True(combat.IsBehindTheFrontRow(archer));

            var enemies = new List<Entity> { goblin, archer };
            int front = 0;
            const int picks = 3000;
            for (int i = 0; i < picks; i++)
            {
                if (combat.PickRandomTarget(chance, enemies) == goblin) front++;
            }

            Assert.InRange((double)front / picks, 0.60, 0.73); // About 2/3
        }

        [Fact]
        public void AFightWithAnAutoCompanion_RunsToTheEnd()
        {
            var combat = new CombatManager(new RNGManager(seed: 3));
            var player = new Player("TestHero") { Level = 10, Health = 50000, MaxHealth = 50000 };
            player.EquippedWeapon = ItemDatabase.GetWeapon("iron sword");
            var risk = new CompanionRisk(5) { MaxHealth = 50000, Health = 50000 };
            risk.JoinParty();
            var slimes = new List<EnemyBase> { new Slime(1), new Slime(1) };

            combat.StartCombat(player, slimes, new List<Entity> { risk });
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
            Assert.All(slimes, s => Assert.False(s.IsAlive()));
        }
    }
}
