using System.Collections.Generic;
using System.Linq;
using Xunit;
using GameLogic.Core;
using GameLogic.Data;
using GameLogic.Entities.Player;
using GameLogic.Quests;
using GameLogic.Systems;

namespace GameLogic.Tests
{
    /// <summary>
    /// Phase 8 step 5 (built 2026-12-15): the story quests - one Main quest after each boss but
    /// the last, locked in story order and hidden while locked, stages that change the text,
    /// saving, the chapter-finished events and the optional boss gate.
    /// </summary>
    public class StoryQuestTests
    {
        private static GameManager StartGame()
        {
            var game = new GameManager();
            game.StartNewGame("TestHero", DifficultyLevel.Normal, Player.GetAvailableAbilities()[0]);
            game.ChangeState(GameState.Playing);
            return game;
        }

        private static string BossQuestAt(GameManager game, int position) => $"boss_defeat_{game.Bosses.GetBossIdAt(position)}";

        private static Quest Chapter(GameManager game, int chapter) => game.Quests.GetQuest(StoryQuests.IdFor(chapter));

        /// <summary>Chapter 1 opened (boss #1's quest done) and accepted.</summary>
        private static StoryQuest OpenChapter1(GameManager game)
        {
            game.Quests.SetQuestState(BossQuestAt(game, 1), QuestState.Completed);
            game.Quests.UpdateLockedQuests();
            Assert.True(game.AcceptQuest(StoryQuests.IdFor(1)));
            return (StoryQuest)Chapter(game, 1);
        }

        [Fact]
        public void NewGame_OneChapterAfterEachBossButTheLast_AllLockedAndMain()
        {
            var game = StartGame();
            int chapters = StoryQuests.ChapterCount(game.Bosses);

            Assert.Equal(game.Bosses.TotalBosses - 1, chapters);
            for (int chapter = 1; chapter <= chapters; chapter++)
            {
                Assert.Equal(QuestState.Locked, Chapter(game, chapter).State);
                Assert.Equal(QuestCategory.Main, Chapter(game, chapter).Category);
            }
            Assert.Null(Chapter(game, chapters + 1));
        }

        [Fact]
        public void ALockedChapter_IsLeftOutOfTheQuestLog()
        {
            var game = StartGame();

            Assert.DoesNotContain(game.Quests.GetQuestLog(), view => StoryQuests.ChapterFromId(view.QuestId) > 0);
            Assert.Null(game.Quests.GetQuestView(StoryQuests.IdFor(1)));
        }

        [Fact]
        public void Chapter1_OpensAfterBoss1_Chapter2NeedsBoss2AndChapter1()
        {
            var game = StartGame();
            game.Quests.SetQuestState(BossQuestAt(game, 1), QuestState.Completed);
            game.Quests.SetQuestState(BossQuestAt(game, 2), QuestState.Completed);
            game.Quests.UpdateLockedQuests();

            Assert.Equal(QuestState.Available, Chapter(game, 1).State);
            Assert.Equal(QuestState.Locked, Chapter(game, 2).State); // Boss #2 is beaten, but chapter 1 isn't done
            Assert.NotNull(game.Quests.GetQuestView(StoryQuests.IdFor(1)));
            Assert.Same(Chapter(game, 1), game.GetCurrentStoryQuest());
        }

        [Fact]
        public void Advance_NeedsTheQuestAccepted()
        {
            var game = StartGame();
            game.Quests.SetQuestState(BossQuestAt(game, 1), QuestState.Completed);
            game.Quests.UpdateLockedQuests();

            Assert.False(game.AdvanceStoryQuest(1, out string message));
            Assert.Contains("Accept", message);
            Assert.False(game.AdvanceStoryQuest(2, out message)); // Still locked
            Assert.False(game.AdvanceStoryQuest(99, out message)); // No such chapter
        }

        [Fact]
        public void Advance_CompletesAOneStageChapter_AndFiresTheEvent()
        {
            var game = StartGame();
            OpenChapter1(game);
            var finished = new List<int>();
            game.StoryChapterFinished += finished.Add;
            var changes = new List<string>();
            game.Quests.QuestStateChanged += (id, state) => changes.Add($"{id}:{state}");

            Assert.True(game.AdvanceStoryQuest(1, out _));

            Assert.Equal(QuestState.Completed, Chapter(game, 1).State);
            Assert.Equal(new[] { 1 }, finished);
            Assert.Contains($"{StoryQuests.IdFor(1)}:{QuestState.Completed}", changes); // Through QuestManager.CompleteQuest
            Assert.False(game.AdvanceStoryQuest(1, out _)); // Already done
        }

        [Fact]
        public void Stages_ChangeTheText_AndTheLastOneCompletes()
        {
            var stages = new List<StoryStage>
            {
                new StoryStage("First Title", "First description", "First objective"),
                new StoryStage("Second Title", "Second description", "Second objective")
            };
            var manager = new QuestManager();
            var quest = new StoryQuest(1, stages, null);
            manager.RegisterQuest(quest);
            quest.Discover();
            manager.AcceptQuest(quest.QuestId);

            Assert.Equal("First Title", quest.QuestName);
            Assert.True(quest.Advance());
            Assert.Equal("Second Title", quest.QuestName);
            Assert.Equal("Second description", quest.Description);
            Assert.Equal("Second objective", quest.Objectives[0].Description);
            Assert.False(quest.AreObjectivesComplete());

            Assert.True(quest.Advance());
            Assert.True(quest.AreObjectivesComplete());
            Assert.Equal("Second Title", quest.QuestName); // Stays on the last stage
            Assert.False(quest.Advance());
        }

        [Fact]
        public void TheLastChapter_FiresFinalChapterFinished_OnlyThatOne()
        {
            var game = StartGame();
            int last = StoryQuests.ChapterCount(game.Bosses);
            int finalFired = 0;
            game.FinalChapterFinished += () => finalFired++;

            OpenChapter1(game);
            game.AdvanceStoryQuest(1, out _);
            Assert.Equal(0, finalFired);

            for (int chapter = 1; chapter < last; chapter++)
            {
                game.Quests.SetQuestState(StoryQuests.IdFor(chapter), QuestState.Claimed);
            }
            game.Quests.SetQuestState(BossQuestAt(game, last), QuestState.Completed);
            game.Quests.UpdateLockedQuests();
            Assert.True(game.AcceptQuest(StoryQuests.IdFor(last)));
            Assert.True(game.AdvanceStoryQuest(last, out _));

            Assert.Equal(1, finalFired);
            Assert.True(StoryQuests.IsLastChapter(last, game.Bosses));
        }

        [Fact]
        public void TheBossGate_IsOffByDefault_AndBlocksBoss2UntilChapter1IsDone()
        {
            var game = StartGame();
            Assert.False(game.StoryGatesBosses);

            string boss2 = game.Bosses.GetBossIdAt(2);
            Assert.True(StoryQuests.StoryAllowsBoss(game.Bosses.GetBossIdAt(1), game.Quests, game.Bosses, out _)); // Nothing before boss #1
            Assert.False(StoryQuests.StoryAllowsBoss(boss2, game.Quests, game.Bosses, out string reason));
            Assert.False(string.IsNullOrEmpty(reason));

            OpenChapter1(game);
            game.AdvanceStoryQuest(1, out _);
            Assert.True(StoryQuests.StoryAllowsBoss(boss2, game.Quests, game.Bosses, out _));
        }

        [Fact]
        public void ChallengeBoss_WithTheGateOn_RefusesBoss2BeforeChapter1()
        {
            var game = StartGame();
            game.StoryGatesBosses = true;
            game.Bosses.DefeatBoss(game.Bosses.GetBossIdAt(1));
            var messages = new List<string>();
            GameLog.MessageLogged += messages.Add;
            try
            {
                game.ChallengeBoss(game.Bosses.GetBoss(game.Bosses.GetBossIdAt(2)));
            }
            finally
            {
                GameLog.MessageLogged -= messages.Add;
            }

            Assert.Equal(GameState.Playing, game.CurrentState);
            Assert.Contains(messages, m => m.Contains("story"));
        }

        [Fact]
        public void AStoryQuest_SavesAndComesBack_AtItsStage()
        {
            var game = StartGame();
            OpenChapter1(game);

            var saved = QuestSerializationHelper.SerializeQuests(game.Quests);
            var loaded = new QuestManager();
            QuestSerializationHelper.ReconstructQuests(loaded, saved, game.Bosses);

            var chapter1 = Assert.IsType<StoryQuest>(loaded.GetQuest(StoryQuests.IdFor(1)));
            Assert.Equal(QuestState.Accepted, chapter1.State);
            Assert.Equal(0, chapter1.StagesDone);
            Assert.Equal(QuestState.Locked, loaded.GetQuest(StoryQuests.IdFor(2)).State);
        }
    }
}
