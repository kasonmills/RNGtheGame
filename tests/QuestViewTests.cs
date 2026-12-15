using System.Linq;
using Xunit;
using GameLogic.Core;
using GameLogic.Entities.Player;
using GameLogic.Quests;
using GameLogic.Systems;

namespace GameLogic.Tests
{
    /// <summary>
    /// Phase 8 step 4 (built 2026-12-15): quest text as data - QuestView, the quest log's order,
    /// locked quests showing their title only, and the GameManager's accept/track wrappers.
    /// </summary>
    public class QuestViewTests
    {
        private static GameManager StartGame()
        {
            var game = new GameManager();
            game.StartNewGame("TestHero", DifficultyLevel.Normal, Player.GetAvailableAbilities()[0]);
            game.ChangeState(GameState.Playing);
            return game;
        }

        [Fact]
        public void NewGame_TheLogShowsSkarnsQuest_AndTheLockedApprenticeSteps_NothingUndiscovered()
        {
            var game = StartGame();
            var log = game.Quests.GetQuestLog();

            Assert.Single(log, view => view.Category == QuestCategory.Main); // Only the next boss's quest
            Assert.All(log.Where(view => view.Category == QuestCategory.Side), view => Assert.True(view.IsLocked));
            Assert.DoesNotContain(log, view => view.State == QuestState.NotDiscovered);
            Assert.Equal(QuestCategory.Main, log.First().Category); // Main first
        }

        [Fact]
        public void ALockedQuest_ShowsItsTitleOnly()
        {
            var game = StartGame();
            var view = game.Quests.GetQuestView(ApprenticeQuests.IdFor(1));

            Assert.True(view.IsLocked);
            Assert.False(string.IsNullOrEmpty(view.Title));
            Assert.Equal(QuestView.LockedText, view.Description);
            Assert.Empty(view.Objectives);
            Assert.Equal(0, view.RewardGold);
            Assert.Equal("", view.RewardText);
        }

        [Fact]
        public void AnOpenQuest_ShowsEverything()
        {
            var game = StartGame();
            var quest = game.Quests.GetQuest(NpcUnlockQuests.IdFor(LockedNpc.ShopKeeper));
            quest.Discover();

            var view = game.Quests.GetQuestView(quest.QuestId);
            Assert.Equal("Raided Supply Cart", view.Title);
            Assert.True(view.CanAccept);
            Assert.False(view.CanClaim);
            var objective = Assert.Single(view.Objectives);
            Assert.Equal($"0/{NpcUnlockQuests.GoblinWinsNeeded}", objective.ProgressText);
            Assert.Equal(NpcUnlockQuests.GoldReward, view.RewardGold);
            Assert.Contains("Honey Drop x3", view.RewardText);
        }

        [Fact]
        public void ExtraThankYous_AreInTheRewardText()
        {
            var game = StartGame();
            var smith = game.Quests.GetQuest(NpcUnlockQuests.IdFor(LockedNpc.Blacksmith));
            smith.Discover();

            var view = game.Quests.GetQuestView(smith.QuestId);
            Assert.Equal("Your next upgrade is free", view.ExtraRewardText);
            Assert.Contains("Your next upgrade is free", view.RewardText);
        }

        [Fact]
        public void TheLogOrder_ClaimableFirst_ThenInProgress_ThenToAccept()
        {
            var game = StartGame();
            var shop = game.Quests.GetQuest(NpcUnlockQuests.IdFor(LockedNpc.ShopKeeper));
            var smith = game.Quests.GetQuest(NpcUnlockQuests.IdFor(LockedNpc.Blacksmith));
            var seller = game.Quests.GetQuest(NpcUnlockQuests.IdFor(LockedNpc.ComponentSeller));
            shop.State = QuestState.Available;
            smith.State = QuestState.Accepted;
            seller.State = QuestState.Completed;

            var side = game.Quests.GetQuestLog(QuestCategory.Side).Select(view => view.QuestId).ToList();
            Assert.True(side.IndexOf(seller.QuestId) < side.IndexOf(smith.QuestId));
            Assert.True(side.IndexOf(smith.QuestId) < side.IndexOf(shop.QuestId));
        }

        [Fact]
        public void AcceptQuest_GivesAReason_WhenItCant()
        {
            var game = StartGame();

            Assert.False(game.AcceptQuest(ApprenticeQuests.IdFor(1)));              // Locked
            Assert.Equal("That quest isn't open yet.", game.LastRefusalReason);
            Assert.False(game.AcceptQuest(NpcUnlockQuests.IdFor(LockedNpc.ShopKeeper))); // Not found yet
            Assert.False(game.AcceptQuest("no_such_quest"));

            game.Quests.DiscoverQuest(NpcUnlockQuests.IdFor(LockedNpc.ShopKeeper));
            Assert.True(game.AcceptQuest(NpcUnlockQuests.IdFor(LockedNpc.ShopKeeper)));
            Assert.Null(game.LastRefusalReason);
            Assert.False(game.AcceptQuest(NpcUnlockQuests.IdFor(LockedNpc.ShopKeeper))); // Already accepted
        }

        [Fact]
        public void TrackQuest_OnlyOpenOnes()
        {
            var game = StartGame();
            Assert.False(game.TrackQuest(ApprenticeQuests.IdFor(1))); // Locked

            game.Quests.DiscoverQuest(NpcUnlockQuests.IdFor(LockedNpc.ShopKeeper));
            Assert.True(game.TrackQuest(NpcUnlockQuests.IdFor(LockedNpc.ShopKeeper)));
            Assert.True(game.Quests.GetQuestView(NpcUnlockQuests.IdFor(LockedNpc.ShopKeeper)).IsTracked);
        }
    }
}
