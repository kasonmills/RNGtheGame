using System.Collections.Generic;
using System.Linq;
using Xunit;
using GameLogic.Combat;
using GameLogic.Core;
using GameLogic.Entities.Enemies;
using GameLogic.Entities.Enemies.Bosses;
using GameLogic.Entities.Enemies.EnemyTypes;
using GameLogic.Entities.NPCs.Companions;
using GameLogic.Entities.Player;
using GameLogic.Systems;
using Entity = GameLogic.Entities.Entity;

namespace GameLogic.Tests
{
    /// <summary>
    /// The tutorial pass (built 2026-12-16, decided 2026-11-23 / 2026-12-01): Skarn's Thick Hide,
    /// Chance reviving the player once (a second fall loses), a lost tutorial replayed rather
    /// than Game Over, and the potion step waiting for Skarn's first hit.
    /// </summary>
    public class TutorialPassTests
    {
        // ----- Thick Hide -----

        private static BossEnemy Skarn() => BossDefinitions.GetAllBosses().Single(b => b.BossId == BossStatSheet.Skarn);

        [Fact]
        public void ThickHide_LeavesHitsOf20OrLess()
        {
            var mechanic = new EagleBearMechanic();
            var rng = new RNGManager(seed: 1);

            Assert.Equal(4, mechanic.ModifyHitDamage(Skarn(), 4, rng, out string message));
            Assert.Null(message);
            Assert.Equal(20, mechanic.ModifyHitDamage(Skarn(), 20, rng, out _));
        }

        [Fact]
        public void ThickHide_HalvesThePartAbove20()
        {
            var mechanic = new EagleBearMechanic();
            var rng = new RNGManager(seed: 1);

            Assert.Equal(60, mechanic.ModifyHitDamage(Skarn(), 100, rng, out string message)); // 20 + 80 / 2
            Assert.Contains("thick hide", message);
            Assert.Equal(30, mechanic.ModifyHitDamage(Skarn(), 40, rng, out _));
        }

        [Fact]
        public void ThickHide_RoundsAnOddHalfByChance()
        {
            var mechanic = new EagleBearMechanic();
            var rng = new RNGManager(seed: 3);
            var results = Enumerable.Range(0, 200).Select(_ => mechanic.ModifyHitDamage(Skarn(), 21, rng, out _)).ToList();

            Assert.All(results, damage => Assert.InRange(damage, 20, 21));
            Assert.Contains(20, results);
            Assert.Contains(21, results);
        }

        [Fact]
        public void Skarn_HasThickHide_OtherBossesDont()
        {
            Assert.IsAssignableFrom<IDamageTakenMechanic>(Skarn().Mechanic);
            Assert.All(BossDefinitions.GetAllBosses().Where(b => b.BossId != BossStatSheet.Skarn),
                boss => Assert.False(boss.Mechanic is IDamageTakenMechanic));
        }

        // ----- The one revive -----

        /// <summary>
        /// A fragile player defending against a goblin that one-shots them, with a sturdy Risk
        /// beside them. Returns the Revived events and the fight's outcome.
        /// </summary>
        private static (List<CombatEvent> revives, CombatOutcome? outcome, Player player, CompanionRisk risk) FightUntilOver(FightRules rules)
        {
            var combat = new CombatManager(new RNGManager(seed: 4));
            var player = new Player("TestHero") { MaxHealth = 40, Health = 40 };
            var risk = new CompanionRisk(5) { MaxHealth = 5000, Health = 5000 }; // Outlasts the player, but the fight still ends soon after
            risk.JoinParty();
            var goblin = new Goblin(1) { MaxHealth = 1000000, Health = 1000000, MinDamage = 500, MaxDamage = 500 };
            var revives = new List<CombatEvent>();
            combat.CombatEventOccurred += e => { if (e.Type == CombatEventType.Revived) revives.Add(e); };

            combat.StartCombat(player, new List<EnemyBase> { goblin }, new List<Entity> { risk }, rules: rules);
            for (int i = 0; i < 500 && combat.IsCombatActive; i++)
            {
                if (combat.IsWaitingForPlayerAction)
                {
                    combat.SubmitPlayerAction(CombatAction.Defend(player));
                }
            }

            return (revives, combat.LastResult?.Outcome, player, risk);
        }

        [Fact]
        public void TutorialRules_ACompanionRevivesThePlayerOnce_ThenASecondFallLoses()
        {
            var (revives, outcome, player, risk) = FightUntilOver(FightRules.Tutorial);

            var revive = Assert.Single(revives);
            Assert.Same(player, revive.Target);
            Assert.Same(risk, revive.Actor);
            Assert.Equal(20, revive.Amount); // Half of 40
            Assert.Equal(CombatOutcome.Lost, outcome);
            Assert.True(risk.IsAlive()); // Lost even with Risk still standing
        }

        [Fact]
        public void NormalRules_NoRevive()
        {
            var (revives, _, _, _) = FightUntilOver(FightRules.Normal);

            Assert.Empty(revives);
        }

        // ----- A lost tutorial is replayed -----

        [Fact]
        public void LosingTheTutorial_GoesBackToTheCutscene_AndCanBeFoughtAgain()
        {
            var game = new GameManager();
            game.StartNewGame("TestHero", DifficultyLevel.Normal, Player.GetAvailableAbilities()[0]);
            game.FinishIntro();

            // Make the loss certain: a one-hit player, and Skarn too tough for Chance to finish
            game.Player.MaxHealth = 1;
            game.Player.Health = 1;
            game.Bosses.GetBoss(BossStatSheet.Skarn).Health = 1000000;
            for (int i = 0; i < 500 && game.Combat.IsCombatActive; i++)
            {
                if (game.Combat.IsWaitingForPlayerAction)
                {
                    game.Combat.SubmitPlayerAction(CombatAction.Defend(game.Combat.CurrentActor));
                }
            }

            Assert.Equal(CombatOutcome.Lost, game.Combat.LastResult.Outcome);
            Assert.Equal(GameState.Cutscene, game.CurrentState); // Not Game Over
            Assert.True(game.IsReplayingTutorial);
            Assert.False(game.IsTutorialCompleted);
            var chance = game.Party.RecruitedCompanions.OfType<CompanionChance>().Single();
            Assert.Equal(chance.MaxHealth, chance.Health); // Healed for the replay
            Assert.Equal(game.Player.MaxHealth, game.Player.Health);

            game.FinishIntro(); // Fight again

            Assert.True(game.Combat.IsCombatActive);
            Assert.False(game.IsReplayingTutorial);
            Assert.Single(game.Party.RecruitedCompanions.OfType<CompanionChance>()); // Not recruited twice
            Assert.Single(game.Player.Inventory.GetConsumables(), c => c.Name == "Honey Drop"); // Not given twice
        }

        // ----- The potion step -----

        [Fact]
        public void ThePotionStep_WaitsUntilThePlayerIsHurt()
        {
            var tutorial = new TutorialManager();
            var messages = new List<string>();
            tutorial.TutorialMessage += messages.Add;
            var player = new Player("TestHero") { MaxHealth = 40, Health = 40 };
            var combat = new CombatManager(new RNGManager(seed: 1)); // Not in a fight - only the tutorial's check matters here

            Assert.False(tutorial.TrySubmitAction(combat, CombatAction.UseItem(player, null, player)));
            Assert.Contains(messages, m => m.Contains("Honey Drop"));

            messages.Clear();
            player.Health = 25; // Skarn has hit
            tutorial.TrySubmitAction(combat, CombatAction.UseItem(player, null, player));
            Assert.DoesNotContain(messages, m => m.Contains("Honey Drop")); // The tutorial lets it through now
        }
    }
}
