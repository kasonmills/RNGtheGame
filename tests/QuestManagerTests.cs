using System.Collections.Generic;
using System.Linq;
using Xunit;
using GameLogic.Core;
using GameLogic.Entities.Enemies.Bosses;
using GameLogic.Entities.Player;
using GameLogic.Quests;
using GameLogic.Systems;

namespace GameLogic.Tests
{
    /// <summary>
    /// The quest manager and the MVP's quest basics (rewritten 2026-12-15, Phase 8 step 6 -
    /// the old file tested the pre-MVP job-board quests and an API that no longer exists):
    /// registering, accepting, tracking, completing and claiming with their events, boss quest
    /// progress, showing only the next boss's quest, reset, the save setters, objectives and
    /// rewards. Categories and Locked are in QuestCoreTests; the quest types in their own files.
    /// </summary>
    public class QuestManagerTests
    {
        /// <summary>A plain quest for testing the manager - its objective is finished by hand.</summary>
        private class SimpleQuest : Quest
        {
            public SimpleQuest(string id, int required = 1, bool requiresAcceptance = false, string lockedBehind = null)
                : base(id, $"Quest {id}", "A test quest.", new QuestReward(50, 25), requiresAcceptance)
            {
                Objectives.Add(new QuestObjective("Do the thing", required));
                if (lockedBehind != null) LockBehind(lockedBehind);
            }

            public void Progress(int amount) => Objectives[0].UpdateProgress(amount);
        }

        private static (QuestManager manager, List<string> changes) ManagerWithLog()
        {
            var manager = new QuestManager();
            var changes = new List<string>();
            manager.QuestStateChanged += (id, state) => changes.Add($"{id}:{state}");
            return (manager, changes);
        }

        private static SimpleQuest Available(QuestManager manager, string id, int required = 1, bool requiresAcceptance = false)
        {
            var quest = new SimpleQuest(id, required, requiresAcceptance);
            manager.RegisterQuest(quest);
            quest.Discover();
            return quest;
        }

        // ----- Registering and finding -----

        [Fact]
        public void NewManager_IsEmpty_WithNothingTracked()
        {
            var manager = new QuestManager();

            Assert.Empty(manager.AllQuests);
            Assert.Null(manager.ActiveQuestId);
            Assert.Null(manager.GetActiveQuest());
        }

        [Fact]
        public void RegisterQuest_AddsIt_ASecondWithTheSameIdIsIgnored()
        {
            var manager = new QuestManager();
            var first = new SimpleQuest("a");
            manager.RegisterQuest(first);
            manager.RegisterQuest(new SimpleQuest("a"));
            manager.RegisterQuests(new SimpleQuest("b"), new SimpleQuest("c"));

            Assert.Equal(3, manager.AllQuests.Count);
            Assert.Same(first, manager.GetQuest("a"));
            Assert.Null(manager.GetQuest("nope"));
        }

        [Fact]
        public void GetQuestsByState_FiltersByState()
        {
            var manager = new QuestManager();
            Available(manager, "a");
            Available(manager, "b");
            manager.RegisterQuest(new SimpleQuest("c"));
            manager.AcceptQuest("b");

            Assert.Single(manager.GetAvailableQuests());
            Assert.Single(manager.GetAcceptedQuests());
            Assert.Single(manager.GetQuestsByState(QuestState.NotDiscovered));
            Assert.Empty(manager.GetCompletedQuests());
        }

        // ----- Accepting and tracking -----

        [Fact]
        public void AcceptQuest_AvailableQuest_IsAccepted_Tracked_AndRaisesTheEvent()
        {
            var (manager, changes) = ManagerWithLog();
            var quest = Available(manager, "a");

            Assert.True(manager.AcceptQuest("a"));
            Assert.Equal(QuestState.Accepted, quest.State);
            Assert.Equal("a", manager.ActiveQuestId); // Nothing was tracked, so this one is
            Assert.Equal(new[] { "a:Accepted" }, changes);
        }

        [Fact]
        public void AcceptQuest_DoesNotTakeOverTheTrackedQuest()
        {
            var manager = new QuestManager();
            Available(manager, "a");
            Available(manager, "b");
            manager.AcceptQuest("a");
            manager.AcceptQuest("b");

            Assert.Equal("a", manager.ActiveQuestId);
        }

        [Fact]
        public void AcceptQuest_RefusesUndiscovered_Locked_AlreadyAccepted_AndUnknown()
        {
            var manager = new QuestManager();
            manager.RegisterQuest(new SimpleQuest("hidden"));
            manager.RegisterQuest(new SimpleQuest("locked", lockedBehind: "hidden"));
            Available(manager, "taken");
            manager.AcceptQuest("taken");

            Assert.False(manager.AcceptQuest("hidden"));
            Assert.False(manager.AcceptQuest("locked"));
            Assert.False(manager.AcceptQuest("taken"));
            Assert.False(manager.AcceptQuest("nope"));
            Assert.Equal(QuestState.NotDiscovered, manager.GetQuest("hidden").State);
            Assert.Equal(QuestState.Locked, manager.GetQuest("locked").State);
        }

        [Fact]
        public void SetActiveQuest_OnlyAvailableOrAcceptedQuests()
        {
            var manager = new QuestManager();
            Available(manager, "open");
            manager.RegisterQuest(new SimpleQuest("hidden"));

            manager.SetActiveQuest("hidden");
            Assert.Null(manager.ActiveQuestId);

            manager.SetActiveQuest("open");
            Assert.Equal("open", manager.ActiveQuestId);

            manager.ClearActiveQuest();
            Assert.Null(manager.GetActiveQuest());
        }

        // ----- Completing and claiming -----

        [Fact]
        public void CompleteQuest_OnlyOnceTheObjectivesAreDone()
        {
            var (manager, changes) = ManagerWithLog();
            var quest = Available(manager, "a", required: 3);
            manager.AcceptQuest("a");

            quest.Progress(2);
            Assert.False(manager.CompleteQuest("a"));
            Assert.Equal(QuestState.Accepted, quest.State);

            quest.Progress(1);
            Assert.True(manager.CompleteQuest("a"));
            Assert.Equal(QuestState.Completed, quest.State);
            Assert.Contains("a:Completed", changes);
        }

        [Fact]
        public void AQuestNotNeedingAcceptance_CompletesStraightFromAvailable()
        {
            var manager = new QuestManager();
            var quest = Available(manager, "a");
            quest.Progress(1);

            Assert.True(manager.CompleteQuest("a"));
        }

        [Fact]
        public void AQuestNeedingAcceptance_WaitsUntilAccepted()
        {
            var manager = new QuestManager();
            var quest = Available(manager, "a", requiresAcceptance: true);
            quest.Progress(1);

            Assert.False(manager.CompleteQuest("a"));
            manager.AcceptQuest("a");
            Assert.True(manager.CompleteQuest("a"));
        }

        [Fact]
        public void CheckQuestCompletion_CompletesEveryFinishedQuest_AndRaisesTheEvents()
        {
            var (manager, changes) = ManagerWithLog();
            Available(manager, "done").Progress(1);
            Available(manager, "notyet", required: 2).Progress(1);

            manager.CheckQuestCompletion();

            Assert.Equal(QuestState.Completed, manager.GetQuest("done").State);
            Assert.Equal(QuestState.Available, manager.GetQuest("notyet").State);
            Assert.Equal(new[] { "done:Completed" }, changes);
        }

        [Fact]
        public void CompletingAQuest_UnlocksTheOneLockedBehindIt()
        {
            var (manager, changes) = ManagerWithLog();
            var first = Available(manager, "first");
            var second = new SimpleQuest("second", lockedBehind: "first");
            manager.RegisterQuest(second);

            first.Progress(1);
            manager.CompleteQuest("first");

            Assert.Equal(QuestState.Available, second.State);
            Assert.Contains("second:Available", changes);
        }

        [Fact]
        public void ClaimQuestRewards_HandsBackTheReward_Once_AndClearsTracking()
        {
            var (manager, changes) = ManagerWithLog();
            var quest = Available(manager, "a");
            manager.AcceptQuest("a");

            Assert.Null(manager.ClaimQuestRewards("a")); // Not completed yet

            quest.Progress(1);
            manager.CompleteQuest("a");
            var reward = manager.ClaimQuestRewards("a");

            Assert.NotNull(reward);
            Assert.Equal(50, reward.Gold);
            Assert.Equal(25, reward.Experience);
            Assert.Equal(QuestState.Claimed, quest.State);
            Assert.Null(manager.ActiveQuestId);
            Assert.Contains("a:Claimed", changes);
            Assert.Null(manager.ClaimQuestRewards("a")); // Twice gives nothing
            Assert.Null(manager.ClaimQuestRewards("nope"));
        }

        // ----- Boss quests -----

        [Fact]
        public void NotifyBossDefeated_CompletesThatBossesQuestOnly()
        {
            var manager = new QuestManager();
            var dragon = new BossDefeatQuest("dragon", "Dragon", 100, 50);
            var goblin = new BossDefeatQuest("goblin", "Goblin", 100, 50);
            manager.RegisterQuests(dragon, goblin);
            dragon.Discover();
            goblin.Discover();

            manager.NotifyBossDefeated("dragon");

            Assert.Equal(QuestState.Completed, dragon.State); // Boss quests need no accepting
            Assert.Equal(QuestState.Available, goblin.State);
        }

        [Fact]
        public void TheFinalQuest_NeedsAcceptingBeforeItCompletes()
        {
            var manager = new QuestManager();
            var final = new FinalBossQuest("final", "Final");
            manager.RegisterQuest(final);
            final.Discover();

            manager.NotifyBossDefeated("final");
            Assert.True(final.AreObjectivesComplete());
            Assert.Equal(QuestState.Available, final.State);

            manager.AcceptQuest("final");
            Assert.True(manager.CompleteQuest("final"));
            Assert.False(final.Reward.HasRewards()); // The game ends - no reward
        }

        [Fact]
        public void OnlyTheNextBossesQuestShows()
        {
            var game = new GameManager();
            game.StartNewGame("TestHero", DifficultyLevel.Normal, Player.GetAvailableAbilities()[0]);
            BossManager bosses = game.Bosses;
            var manager = game.Quests;
            string first = bosses.GetBossIdAt(1);
            string second = bosses.GetBossIdAt(2);
            string third = bosses.GetBossIdAt(3);

            Assert.Equal(QuestState.Available, manager.GetQuest($"boss_defeat_{first}").State);
            Assert.Equal(QuestState.NotDiscovered, manager.GetQuest($"boss_defeat_{second}").State);
            Assert.Equal(QuestState.NotDiscovered, manager.GetQuest("final_boss_quest").State);

            bosses.DefeatBoss(first);
            manager.NotifyBossDefeated(first);
            manager.UpdateBossQuestVisibility(bosses);

            Assert.Equal(QuestState.Completed, manager.GetQuest($"boss_defeat_{first}").State);
            Assert.Equal(QuestState.Available, manager.GetQuest($"boss_defeat_{second}").State);
            Assert.Equal(QuestState.NotDiscovered, manager.GetQuest($"boss_defeat_{third}").State);
        }

        [Fact]
        public void ALaterBossesQuest_ShownButNotAccepted_IsHiddenAgain()
        {
            var game = new GameManager();
            game.StartNewGame("TestHero", DifficultyLevel.Normal, Player.GetAvailableAbilities()[0]);
            var laterQuest = game.Quests.GetQuest($"boss_defeat_{game.Bosses.GetBossIdAt(3)}");
            laterQuest.Discover(); // As an older save might have it

            game.Quests.UpdateBossQuestVisibility(game.Bosses);

            Assert.Equal(QuestState.NotDiscovered, laterQuest.State);
        }

        // ----- Reset and the save setters -----

        [Fact]
        public void Reset_ClearsEverything()
        {
            var manager = new QuestManager();
            Available(manager, "a");
            manager.AcceptQuest("a");

            manager.Reset();

            Assert.Empty(manager.AllQuests);
            Assert.Null(manager.ActiveQuestId);
        }

        [Fact]
        public void TheSaveSetters_RestoreStateProgressAndTracking()
        {
            var manager = new QuestManager();
            var quest = new SimpleQuest("a", required: 5);
            manager.RegisterQuest(quest);

            manager.SetQuestState("a", QuestState.Accepted);
            manager.SetObjectiveProgress("a", 0, 3);
            manager.SetObjectiveProgress("a", 7, 3); // No such objective - ignored
            manager.SetQuestState("nope", QuestState.Claimed); // No such quest - ignored
            manager.SetActiveQuestId("a");

            Assert.Equal(QuestState.Accepted, quest.State);
            Assert.Equal(3, quest.Objectives[0].CurrentProgress);
            Assert.Same(quest, manager.GetActiveQuest());
        }

        [Fact]
        public void GetQuestProgressSummary_CountsDoneAndActive()
        {
            var manager = new QuestManager();
            var done = Available(manager, "done");
            done.Progress(1);
            manager.CompleteQuest("done");
            Available(manager, "active");
            manager.AcceptQuest("active");
            manager.RegisterQuest(new SimpleQuest("hidden"));

            Assert.Equal("Quests: 1/3 completed | 1 active", manager.GetQuestProgressSummary());
        }

        // ----- Objectives and rewards -----

        [Fact]
        public void AnObjective_CountsUp_StopsAtItsTarget_AndResets()
        {
            var objective = new QuestObjective("Test", 10);

            objective.UpdateProgress(3);
            objective.UpdateProgress(4);
            Assert.Equal(7, objective.CurrentProgress);
            Assert.Equal("7/10", objective.GetProgressString());
            Assert.False(objective.IsCompleted);

            objective.SetProgress(5);
            Assert.Equal(50, objective.GetProgressPercentage());

            objective.SetProgress(15);
            Assert.Equal(10, objective.CurrentProgress); // Capped at the target
            Assert.True(objective.IsCompleted);

            objective.Reset();
            Assert.Equal(0, objective.CurrentProgress);
        }

        [Fact]
        public void AReward_KnowsIfItHasAnything_AndSummarisesIt()
        {
            Assert.False(new QuestReward().HasRewards());
            Assert.True(new QuestReward(100, 0).HasRewards());

            string summary = new QuestReward(100, 250).GetRewardSummary();
            Assert.Contains("100", summary);
            Assert.Contains("250", summary);
        }
    }
}
