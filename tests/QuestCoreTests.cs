using System.Collections.Generic;
using System.Linq;
using Xunit;
using GameLogic.Data;
using GameLogic.Items;
using GameLogic.Quests;

namespace GameLogic.Tests
{
    /// <summary>
    /// Phase 8 step 1 (built 2026-12-15): Main/Side categories, the Locked state and story-order
    /// unlocking, saving quest reward items, and SetQuestState without reflection.
    /// (QuestManagerTests was rewritten in step 6.)
    /// </summary>
    public class QuestCoreTests
    {
        /// <summary>A story quest locked behind another one - the shape the Main story quests will take.</summary>
        private class TestStoryQuest : Quest
        {
            public TestStoryQuest(string id, string lockedBehind)
                : base(id, $"Story {id}", "A test story quest.", new QuestReward(10, 10))
            {
                Category = QuestCategory.Main;
                Objectives.Add(new QuestObjective("Do the thing", 1));
                if (lockedBehind != null) LockBehind(lockedBehind);
            }

            public void Finish()
            {
                Objectives[0].SetProgress(1);
                CheckCompletion();
            }
        }

        // ----- Categories -----

        [Fact]
        public void BossQuests_AreMain_OthersSide()
        {
            Assert.Equal(QuestCategory.Main, new BossDefeatQuest("boss_1", "Someone", 100, 100).Category);
            Assert.Equal(QuestCategory.Main, new FinalBossQuest("final", "Someone").Category);
            Assert.Equal(QuestCategory.Side, new LevelQuest(5, 10, 10).Category);
        }

        [Fact]
        public void GetQuestsByCategory_SplitsTheLog()
        {
            var manager = new QuestManager();
            manager.RegisterQuests(new BossDefeatQuest("boss_1", "Someone", 100, 100), new LevelQuest(5, 10, 10));

            Assert.Single(manager.GetQuestsByCategory(QuestCategory.Main));
            Assert.IsType<LevelQuest>(Assert.Single(manager.GetQuestsByCategory(QuestCategory.Side)));
        }

        // ----- Locked and story order -----

        [Fact]
        public void ALockedQuest_CantBeFoundAcceptedOrCompleted()
        {
            var quest = new TestStoryQuest("second", lockedBehind: "first");
            Assert.Equal(QuestState.Locked, quest.State);
            Assert.Equal("Locked", quest.GetStateString());

            quest.Discover();
            quest.Accept();
            quest.Finish();
            Assert.Equal(QuestState.Locked, quest.State);
        }

        [Fact]
        public void FinishingTheEarlierQuest_UnlocksTheNextOne()
        {
            var manager = new QuestManager();
            var first = new TestStoryQuest("first", lockedBehind: null);
            var second = new TestStoryQuest("second", lockedBehind: "first");
            var third = new TestStoryQuest("third", lockedBehind: "second");
            manager.RegisterQuests(first, second, third);
            first.Discover();

            var changes = new List<(string, QuestState)>();
            manager.QuestStateChanged += (id, state) => changes.Add((id, state));

            first.Objectives[0].SetProgress(1);
            Assert.True(manager.CompleteQuest("first"));

            Assert.Equal(QuestState.Available, second.State);
            Assert.Equal(QuestState.Locked, third.State); // Only one step at a time
            Assert.Contains(("second", QuestState.Available), changes);
        }

        [Fact]
        public void UpdateLockedQuests_AfterLoading_UnlocksWhatsDue()
        {
            var manager = new QuestManager();
            var first = new TestStoryQuest("first", lockedBehind: null) { State = QuestState.Claimed };
            var second = new TestStoryQuest("second", lockedBehind: "first");
            manager.RegisterQuests(first, second);

            manager.UpdateLockedQuests();

            Assert.Equal(QuestState.Available, second.State);
        }

        // ----- Saving -----

        [Fact]
        public void RewardItems_SurviveASave()
        {
            var manager = new QuestManager();
            var quest = new LevelQuest(5, 10, 10);
            quest.Reward.Items.Add(ItemDatabase.GetWeapon("apprentice wand"));
            manager.RegisterQuest(quest);

            var saved = QuestSerializationHelper.SerializeQuests(manager);
            var loaded = new QuestManager();
            QuestSerializationHelper.ReconstructQuests(loaded, saved, null);

            var item = Assert.Single(loaded.GetQuest(quest.QuestId).Reward.Items);
            Assert.Equal("Apprentice Wand", item.Name);
        }

        [Fact]
        public void OldSave_WithoutRewardItems_KeepsTheQuestsOwn()
        {
            var manager = new QuestManager();
            manager.RegisterQuest(new LevelQuest(5, 10, 10));
            var saved = QuestSerializationHelper.SerializeQuests(manager);
            foreach (var quest in saved) quest.RewardItems = null; // As an older save

            var loaded = new QuestManager();
            QuestSerializationHelper.ReconstructQuests(loaded, saved, null);

            Assert.Empty(loaded.GetQuest("level_quest_5").Reward.Items);
        }

        [Fact]
        public void SetQuestState_SetsIt()
        {
            var manager = new QuestManager();
            manager.RegisterQuest(new LevelQuest(5, 10, 10));
            manager.SetQuestState("level_quest_5", QuestState.Accepted);
            Assert.Equal(QuestState.Accepted, manager.GetQuest("level_quest_5").State);
        }
    }
}
