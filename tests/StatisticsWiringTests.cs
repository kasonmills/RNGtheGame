using System.Collections.Generic;
using Xunit;
using GameLogic.Combat;
using GameLogic.Core;
using GameLogic.Items;
using GameLogic.Systems;
using GameLogic.Entities.Player;
using GameLogic.Entities.Enemies;
using GameLogic.Entities.Enemies.EnemyTypes;

namespace GameLogic.Tests
{
    /// <summary>
    /// The statistics are recorded as things happen (built 2026-12-01): the tracker listens to
    /// the fights (CombatManager) and to the one GameEvents stream that GameManager forwards
    /// the player's, shops', blacksmiths' and quests' events into.
    /// </summary>
    public class StatisticsWiringTests
    {
        private static Player StrongPlayer()
        {
            var player = new Player("TestHero") { Level = 10, Health = 50000, MaxHealth = 50000 };
            player.EquippedWeapon = ItemDatabase.GetWeapon("rusty sword");
            return player;
        }

        /// <summary>Attack the enemy until the fight ends.</summary>
        private static void FightToTheEnd(CombatManager combat, Player player, EnemyBase enemy)
        {
            for (int i = 0; i < 200 && combat.IsCombatActive; i++)
            {
                if (combat.IsWaitingForPlayerAction)
                {
                    combat.SubmitPlayerAction(CombatAction.Attack(player, enemy));
                }
            }
        }

        #region Fights

        [Fact]
        public void WonFight_CountsTheBattle_AndTheKillByType()
        {
            var combat = new CombatManager(new RNGManager(seed: 7));
            var stats = new StatisticsTracker();
            stats.Connect(combat, new GameEvents());
            var player = StrongPlayer();
            var slime = new Slime(1); // Slimes never flee, so the fight ends in a kill

            combat.StartCombat(player, new List<EnemyBase> { slime });
            FightToTheEnd(combat, player, slime);

            Assert.False(combat.IsCombatActive);
            Assert.Equal(1, stats.TotalBattlesFought);
            Assert.Equal(1, stats.BattlesWon);
            Assert.Equal(1, stats.CurrentWinStreak);
            Assert.Equal(1, stats.EnemiesKilled);
            Assert.Equal(1, stats.KillsByEnemyType["Slime"]); // The type, not the slime's given name
            Assert.True(stats.TotalDamageDealt > 0);
            Assert.True(stats.HighestDamageDealt > 0);
        }

        [Fact]
        public void ArmyCampWave_IsNotCounted()
        {
            var combat = new CombatManager(new RNGManager(seed: 7));
            var stats = new StatisticsTracker();
            stats.Connect(combat, new GameEvents());
            var player = StrongPlayer();
            var goblin = new Goblin(1);

            combat.StartCombat(player, new List<EnemyBase> { goblin }, rules: FightRules.ArmyCampWave);
            FightToTheEnd(combat, player, goblin);

            Assert.Equal(0, stats.TotalBattlesFought);
            Assert.Equal(0, stats.BattlesWon);
            Assert.Equal(0, stats.EnemiesKilled);
            Assert.Equal(0, stats.TotalDamageDealt);
        }

        [Fact]
        public void Disconnect_StopsCounting()
        {
            var combat = new CombatManager(new RNGManager(seed: 7));
            var stats = new StatisticsTracker();
            stats.Connect(combat, new GameEvents());
            stats.Disconnect();
            var player = StrongPlayer();
            var goblin = new Goblin(1);

            combat.StartCombat(player, new List<EnemyBase> { goblin });
            FightToTheEnd(combat, player, goblin);

            Assert.Equal(0, stats.TotalBattlesFought);
        }

        #endregion

        #region Game events

        [Fact]
        public void GameEvents_FeedTheTracker()
        {
            var events = new GameEvents();
            var stats = new StatisticsTracker();
            stats.Connect(null, events);
            var sword = ItemDatabase.GetWeapon("iron sword");

            events.Raise(GameEventType.GoldEarned, amount: 100);
            events.Raise(GameEventType.GoldSpent, amount: 30);
            events.Raise(GameEventType.ExperienceGained, amount: 250);
            events.Raise(GameEventType.LeveledUp, level: 4);
            events.Raise(GameEventType.ItemBought, amount: 30, item: sword);
            events.Raise(GameEventType.WeaponEquipped, level: 1, item: sword);
            events.Raise(GameEventType.QuestClaimed, name: "some_quest");
            events.Raise(GameEventType.GameLoaded);

            Assert.Equal(100, stats.TotalGoldEarned);
            Assert.Equal(30, stats.TotalGoldSpent); // Once - the purchase doesn't add it again
            Assert.Equal(250, stats.TotalExperienceEarned);
            Assert.Equal(4, stats.HighestLevelReached);
            Assert.Equal(1, stats.ItemsBought);
            Assert.Equal(1, stats.WeaponsUsed["Iron Sword"]);
            Assert.Equal(1, stats.QuestsClaimed);
            Assert.Equal(1, stats.GamesLoaded);
        }

        [Fact]
        public void Player_GoldAndXp_ReachTheStatistics_ThroughGameManager()
        {
            var gameManager = new GameManager();
            var weapon = gameManager.GetStarterWeaponChoices()[0];
            var ability = Player.GetAvailableAbilities()[0];
            gameManager.StartNewGame("TestHero", DifficultyLevel.Normal, ability, weapon);

            gameManager.Player.AddGold(75);
            gameManager.Player.SpendGold(20);
            gameManager.Player.AddExperience(10);

            Assert.Equal(75, gameManager.Statistics.TotalGoldEarned);
            Assert.Equal(20, gameManager.Statistics.TotalGoldSpent);
            Assert.Equal(10, gameManager.Statistics.TotalExperienceEarned);
        }

        [Fact]
        public void SettingGoldDirectly_RaisesNothing()
        {
            var player = new Player("TestHero");
            int raised = 0;
            player.GoldChanged += _ => raised++;

            player.Gold = 500; // Loading a save, test setup

            Assert.Equal(0, raised);
        }

        #endregion
    }
}
