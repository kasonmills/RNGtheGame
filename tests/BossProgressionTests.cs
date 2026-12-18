using System;
using System.IO;
using System.Linq;
using Xunit;
using GameLogic.Combat;
using GameLogic.Core;
using GameLogic.Data;
using GameLogic.Entities.Enemies.Bosses;
using GameLogic.Entities.Player;
using GameLogic.Systems;
using GameLogic.World;

namespace GameLogic.Tests
{
    /// <summary>
    /// The boss list as a whole (2026-12-18, the to-do's "new tests: bosses"): the order-based
    /// unlocking, counting wins, restoring and resetting, the challenge refusals, boss gold, and a
    /// boss fight won and lost through GameManager.ChallengeBoss. Each boss's own mechanic has its
    /// own test file; the stat sheet is in BossStatsTests and what's shown in BossVisibilityTests.
    /// </summary>
    public class BossProgressionTests : IDisposable
    {
        private readonly string _testSaveDirectory;
        private readonly string _originalSaveDirectory;

        public BossProgressionTests()
        {
            // ChallengeBoss auto-saves before the fight - keep it out of the real save folder
            _testSaveDirectory = Path.Combine(Path.GetTempPath(), "RNGtheGame_Tests", Guid.NewGuid().ToString());
            Directory.CreateDirectory(_testSaveDirectory);
            _originalSaveDirectory = SaveManager.SaveDirectory;
            SaveManager.SaveDirectory = _testSaveDirectory;
        }

        public void Dispose()
        {
            SaveManager.SaveDirectory = _originalSaveDirectory;
            if (Directory.Exists(_testSaveDirectory))
            {
                Directory.Delete(_testSaveDirectory, recursive: true);
            }
        }

        private static BossManager MakeBossManager()
        {
            var bossManager = new BossManager();
            bossManager.RegisterBosses(BossDefinitions.GetAllBosses().ToArray());
            return bossManager;
        }

        private static GameManager StartGame()
        {
            var game = new GameManager();
            game.StartNewGame("TestHero", DifficultyLevel.Normal, Player.GetAvailableAbilities()[0]);
            game.ChangeState(GameState.Playing);
            return game;
        }

        #region Unlocking in order

        [Fact]
        public void AtTheStart_OnlyTheFirstBossIsOpen()
        {
            var bosses = MakeBossManager();

            Assert.True(bosses.IsBossUnlocked(bosses.GetBossIdAt(1)));
            for (int position = 2; position <= bosses.TotalBosses; position++)
            {
                Assert.False(bosses.IsBossUnlocked(bosses.GetBossIdAt(position)));
            }
            Assert.False(bosses.IsBossUnlocked("no_such_boss"));
        }

        [Fact]
        public void BeatingABoss_OpensOnlyTheOneAfterIt()
        {
            var bosses = MakeBossManager();

            bosses.DefeatBoss(bosses.GetBossIdAt(1));

            Assert.True(bosses.IsBossUnlocked(bosses.GetBossIdAt(2)));
            Assert.False(bosses.IsBossUnlocked(bosses.GetBossIdAt(3)));
            Assert.Equal(bosses.GetBossIdAt(2), bosses.GetNextBoss().BossId);
        }

        [Fact]
        public void GetNextBoss_WalksTheOrder_AndIsNullOnceAllAreBeaten()
        {
            var bosses = MakeBossManager();

            for (int position = 1; position <= bosses.TotalBosses; position++)
            {
                Assert.Equal(bosses.GetBossIdAt(position), bosses.GetNextBoss().BossId);
                bosses.DefeatBoss(bosses.GetBossIdAt(position));
            }

            Assert.Null(bosses.GetNextBoss());
            Assert.Empty(bosses.GetRemainingBosses());
        }

        [Fact]
        public void GetBossIdAt_OutsideTheList_IsNull()
        {
            var bosses = MakeBossManager();

            Assert.Null(bosses.GetBossIdAt(0));
            Assert.Null(bosses.GetBossIdAt(bosses.TotalBosses + 1));
        }

        [Fact]
        public void TheFinalBoss_IsTheLastInTheList()
        {
            var bosses = MakeBossManager();

            Assert.Equal(bosses.GetBossIdAt(bosses.TotalBosses), bosses.GetFinalBoss().BossId);
            Assert.True(bosses.IsFinalBoss(bosses.GetFinalBoss().BossId));
            Assert.False(bosses.IsFinalBoss(bosses.GetBossIdAt(1)));
        }

        [Fact]
        public void RegisteringTheSameBossTwice_KeepsOneEntry()
        {
            var bosses = MakeBossManager();
            int count = bosses.TotalBosses;

            bosses.RegisterBoss(bosses.GetBoss(bosses.GetBossIdAt(1)));

            Assert.Equal(count, bosses.TotalBosses);
        }

        #endregion

        #region Counting wins

        [Fact]
        public void AFirstWin_Counts_ARepeatOnlyAddsToTimesDefeated()
        {
            var bosses = MakeBossManager();
            string first = bosses.GetBossIdAt(1);

            bosses.DefeatBoss(first);
            bosses.DefeatBoss(first);

            Assert.Equal(1, bosses.BossesDefeated);
            Assert.Single(bosses.DefeatedBossIds);
            Assert.True(bosses.GetBoss(first).IsDefeated);
            Assert.Equal(2, bosses.GetBoss(first).TimesDefeated);
        }

        [Fact]
        public void DefeatingAnUnknownBoss_ChangesNothing()
        {
            var bosses = MakeBossManager();

            bosses.DefeatBoss("no_such_boss");

            Assert.Equal(0, bosses.BossesDefeated);
            Assert.Empty(bosses.DefeatedBossIds);
        }

        [Fact]
        public void DefeatedBossNames_AreInTheOrderTheyFell()
        {
            var bosses = MakeBossManager();
            bosses.DefeatBoss(bosses.GetBossIdAt(1));
            bosses.DefeatBoss(bosses.GetBossIdAt(2));

            Assert.Equal(new[] { bosses.GetBoss(bosses.GetBossIdAt(1)).Name, bosses.GetBoss(bosses.GetBossIdAt(2)).Name },
                bosses.GetDefeatedBossNames());
            Assert.Equal(bosses.TotalBosses - 2, bosses.GetRemainingBosses().Count);
        }

        #endregion

        #region Saving and resetting

        [Fact]
        public void RestoringFromASave_MarksTheBossesBeaten_WithoutDuplicates()
        {
            var bosses = MakeBossManager();
            string first = bosses.GetBossIdAt(1);

            bosses.AddDefeatedBoss(first);
            bosses.AddDefeatedBoss(first);
            bosses.SetBossesDefeated(1);

            Assert.True(bosses.IsBossDefeated(first));
            Assert.Single(bosses.DefeatedBossIds);
            Assert.Equal(1, bosses.BossesDefeated);
            Assert.True(bosses.IsBossUnlocked(bosses.GetBossIdAt(2)));
        }

        [Fact]
        public void Reset_ClearsEveryWin()
        {
            var bosses = MakeBossManager();
            string first = bosses.GetBossIdAt(1);
            bosses.DefeatBoss(first);
            bosses.DefeatBoss(first);

            bosses.Reset();

            Assert.Equal(0, bosses.BossesDefeated);
            Assert.Empty(bosses.DefeatedBossIds);
            Assert.False(bosses.GetBoss(first).IsDefeated);
            Assert.Equal(0, bosses.GetBoss(first).TimesDefeated);
            Assert.Equal(first, bosses.GetNextBoss().BossId);
        }

        #endregion

        #region Challenge refusals

        [Fact]
        public void CanStart_TheNextBoss_Yes()
        {
            var bosses = MakeBossManager();

            Assert.True(BossEncounter.CanStartBossEncounter(bosses.GetNextBoss(), bosses, out string reason));
            Assert.Null(reason);
        }

        [Fact]
        public void CanStart_ALockedBoss_No_AndNamesTheBossToBeatFirst()
        {
            var bosses = MakeBossManager();
            var locked = bosses.GetBoss(bosses.GetBossIdAt(3));

            Assert.False(BossEncounter.CanStartBossEncounter(locked, bosses, out string reason));
            Assert.Contains(bosses.GetNextBoss().Name, reason);
        }

        [Fact]
        public void CanStart_ABeatenBoss_No()
        {
            var bosses = MakeBossManager();
            var first = bosses.GetBoss(bosses.GetBossIdAt(1));
            bosses.DefeatBoss(first.BossId);

            Assert.False(BossEncounter.CanStartBossEncounter(first, bosses, out string reason));
            Assert.Contains("already been defeated", reason);
        }

        [Fact]
        public void CanStart_NoBoss_No()
        {
            Assert.False(BossEncounter.CanStartBossEncounter(null, MakeBossManager(), out string reason));
            Assert.False(string.IsNullOrEmpty(reason));
        }

        #endregion

        #region The boss itself

        [Theory]
        [InlineData(1, 200)]   // 200 + 3/4 = 200
        [InlineData(4, 203)]
        [InlineData(20, 215)]
        [InlineData(45, 233)]  // The boss level cap
        public void BossGold_Is200_PlusThreeQuartersOfItsLevel(int level, int expectedGold)
        {
            var boss = BossDefinitions.GetAllBosses()[1];

            boss.InitializeStats(level);

            Assert.Equal(expectedGold, boss.GoldValue);
        }

        [Fact]
        public void OnlySkarn_HasAFixedLevel()
        {
            foreach (var boss in BossDefinitions.GetAllBosses())
            {
                Assert.Equal(boss.BossId == BossStatSheet.Skarn, boss.HasFixedLevel);
            }
        }

        [Fact]
        public void OnlyTheCyclops_BringsAPartner()
        {
            foreach (var boss in BossDefinitions.GetAllBosses())
            {
                var fighters = boss.GetFightEnemies();
                Assert.Same(boss, fighters[0]);
                Assert.Equal(boss.PartnerBoss != null ? 2 : 1, fighters.Count);
            }
            Assert.Single(BossDefinitions.GetAllBosses(), b => b.PartnerBoss != null);
        }

        [Fact]
        public void EveryBoss_HasAMechanic_AndAUniqueId()
        {
            var all = BossDefinitions.GetAllBosses();

            Assert.All(all, b => Assert.NotNull(b.Mechanic));
            Assert.Equal(all.Count, all.Select(b => b.BossId).Distinct().Count());
        }

        #endregion

        #region Through the GameManager

        /// <summary>
        /// Plays the current fight out. To win, the boss is left on 1 health and no damage before
        /// each of the party's turns (its stats are rebuilt at the fight's start, so this is done mid-fight);
        /// to lose, it hits for far more than anyone has and the party only defends.
        /// </summary>
        private static CombatResult PlayOut(GameManager game, BossEnemy boss, bool win)
        {
            for (int i = 0; i < 2000 && game.Combat.IsCombatActive; i++)
            {
                if (win)
                {
                    boss.Health = Math.Min(boss.Health, 1);
                    boss.MinDamage = 0; // A hit still does 1 - the party can't lose before it lands one
                    boss.MaxDamage = 0;
                }
                else
                {
                    boss.MinDamage = 1000000;
                    boss.MaxDamage = 1000000;
                    boss.Accuracy = 100;
                }

                if (game.Combat.IsWaitingForPlayerAction)
                {
                    var actor = game.Combat.CurrentActor;
                    game.Combat.SubmitPlayerAction(win ? CombatAction.Attack(actor, boss) : CombatAction.Defend(actor));
                }
            }

            Assert.False(game.Combat.IsCombatActive);
            return game.Combat.LastResult;
        }

        [Fact]
        public void ChallengeBoss_ALockedBoss_IsRefused_AndNoFightStarts()
        {
            var game = StartGame();

            game.ChallengeBoss(game.Bosses.GetBoss(game.Bosses.GetBossIdAt(3)));

            Assert.Equal(GameState.Playing, game.CurrentState);
            Assert.False(game.Combat.IsCombatActive);
        }

        [Fact]
        public void ChallengeBoss_ABeatenBoss_IsRefused()
        {
            var game = StartGame();
            var first = game.Bosses.GetBoss(game.Bosses.GetBossIdAt(1));
            game.Bosses.DefeatBoss(first.BossId);

            game.ChallengeBoss(first);

            Assert.Equal(GameState.Playing, game.CurrentState);
            Assert.False(game.Combat.IsCombatActive);
        }

        [Fact]
        public void ChallengeBoss_Won_MarksItBeaten_FinishesItsQuest_AndOpensTheNext()
        {
            var game = StartGame();
            game.Bosses.DefeatBoss(game.Bosses.GetBossIdAt(1));
            game.Bosses.DefeatBoss(game.Bosses.GetBossIdAt(2));
            var boss = game.Bosses.GetBoss(game.Bosses.GetBossIdAt(3));
            int goldBefore = game.Player.Gold;

            game.ChallengeBoss(boss);
            Assert.Equal(GameState.Combat, game.CurrentState);
            var result = PlayOut(game, boss, win: true);

            Assert.Equal(CombatOutcome.Won, result.Outcome);
            Assert.Equal(GameState.Playing, game.CurrentState);
            Assert.True(game.Bosses.IsBossDefeated(boss.BossId));
            Assert.Equal(3, game.Bosses.BossesDefeated);
            Assert.Equal(game.Bosses.GetBossIdAt(4), game.Bosses.GetNextBoss().BossId);
            Assert.True(game.Quests.GetQuest($"boss_defeat_{boss.BossId}").Objectives[0].IsCompleted);

            // Boss gold is guaranteed: at least its GoldValue on Normal (the random tier only adds)
            Assert.True(result.GoldGained >= boss.GoldValue);
            Assert.True(game.Player.Gold >= goldBefore + boss.GoldValue);
        }

        [Fact]
        public void ChallengeBoss_Lost_IsGameOver_AndTheBossStaysUnbeaten()
        {
            var game = StartGame();
            game.Bosses.DefeatBoss(game.Bosses.GetBossIdAt(1));
            game.Bosses.DefeatBoss(game.Bosses.GetBossIdAt(2));
            var boss = game.Bosses.GetBoss(game.Bosses.GetBossIdAt(3));

            game.ChallengeBoss(boss);
            var result = PlayOut(game, boss, win: false);

            Assert.Equal(CombatOutcome.Lost, result.Outcome);
            Assert.Equal(GameState.GameOver, game.CurrentState);
            Assert.False(game.Bosses.IsBossDefeated(boss.BossId));
            Assert.Equal(boss.BossId, game.Bosses.GetNextBoss().BossId);
        }

        #endregion
    }
}
