using System;
using System.Linq;
using System.Text.Json;
using Xunit;
using GameLogic.Core;
using GameLogic.Data;
using GameLogic.Entities.NPCs.Companions;
using GameLogic.Entities.Player;
using GameLogic.Systems;

namespace GameLogic.Tests
{
    /// <summary>
    /// Phase 7 step 7 (built 2026-12-15): the story offers the companions in order; any can be
    /// declined except Chance and Risk; late recruits' abilities match their join level.
    /// </summary>
    public class RecruitmentTests
    {
        // ----- The order and who's required -----

        [Fact]
        public void StoryOrder_IsChanceFieryBoonRiskFelicityFluke()
        {
            Assert.Equal(
                new[] { nameof(CompanionChance), nameof(CompanionMage), nameof(CompanionBoon), nameof(CompanionRisk), nameof(CompanionFelicity), nameof(CompanionFluke) },
                CompanionRecruitment.StoryOrder);
        }

        [Fact]
        public void OnlyChanceAndRisk_AreRequired()
        {
            Assert.Equal(
                new[] { nameof(CompanionChance), nameof(CompanionRisk) },
                CompanionRecruitment.StoryOrder.Where(CompanionRecruitment.IsRequired));
        }

        [Fact]
        public void Create_MakesEveryStoryCompanion()
        {
            foreach (var type in CompanionRecruitment.StoryOrder)
            {
                Assert.Equal(type, CompanionRecruitment.Create(type).GetType().Name);
            }
            Assert.Null(CompanionRecruitment.Create("NotACompanion"));
        }

        [Fact]
        public void Declining_MovesTheStoryOn_ButNotForTheRequired()
        {
            var recruitment = new CompanionRecruitment();
            recruitment.MarkMet(nameof(CompanionChance));
            Assert.Equal(nameof(CompanionMage), recruitment.NextInStory);

            Assert.True(recruitment.MarkDeclined(nameof(CompanionMage)));
            Assert.Equal(nameof(CompanionBoon), recruitment.NextInStory);

            Assert.False(recruitment.MarkDeclined(nameof(CompanionRisk)));
            Assert.False(recruitment.HasMet(nameof(CompanionRisk)));
        }

        // ----- Through GameManager -----

        private static GameManager StartGameAfterTutorial()
        {
            var gameManager = new GameManager();
            gameManager.StartNewGame("TestHero", DifficultyLevel.Normal, Player.GetAvailableAbilities()[0]);
            gameManager.RecruitStarterCompanion(); // Chance, in the tutorial
            gameManager.ChangeState(GameState.Playing);
            return gameManager;
        }

        [Fact]
        public void Offers_ComeInOrder_ADeclinedOneIsntOfferedAgain()
        {
            var game = StartGameAfterTutorial();

            Assert.IsType<CompanionMage>(game.OfferNextCompanion());
            Assert.True(game.AcceptCompanionOffer(out _));
            Assert.Contains(game.Party.RecruitedCompanions, c => c is CompanionMage);

            Assert.IsType<CompanionBoon>(game.OfferNextCompanion());
            Assert.True(game.DeclineCompanionOffer(out _));
            Assert.DoesNotContain(game.Party.RecruitedCompanions, c => c is CompanionBoon);

            Assert.IsType<CompanionRisk>(game.OfferNextCompanion()); // Boon isn't offered again
            Assert.False(game.DeclineCompanionOffer(out _));          // Risk can't be turned down
            Assert.NotNull(game.LastRefusalReason);
            Assert.True(game.AcceptCompanionOffer(out _));

            Assert.IsType<CompanionFelicity>(game.OfferNextCompanion());
            Assert.True(game.AcceptCompanionOffer(out _));
            Assert.IsType<CompanionFluke>(game.OfferNextCompanion());
            Assert.True(game.AcceptCompanionOffer(out string benchMessage));
            Assert.Contains("bench", benchMessage); // Chance, Fiery and Risk fill the 3 places first

            Assert.Null(game.OfferNextCompanion()); // Everyone met
            Assert.NotNull(game.LastRefusalReason);
        }

        [Fact]
        public void ADeclinedCompanion_CanJoinLater()
        {
            var game = StartGameAfterTutorial();
            game.OfferNextCompanion();                 // Fiery
            Assert.True(game.DeclineCompanionOffer(out _));
            Assert.IsType<CompanionBoon>(game.OfferNextCompanion()); // The story moves on

            var waiting = Assert.Single(game.GetCompanionsToRecruitLater());
            Assert.IsType<CompanionMage>(waiting);

            game.Player.Level = 9;
            Assert.True(game.RecruitLater(waiting, out _));
            Assert.Contains(waiting, game.Party.RecruitedCompanions);
            Assert.Equal(8, waiting.Level);                      // Joins at the player's level minus 1
            Assert.Empty(game.GetCompanionsToRecruitLater());
            Assert.False(game.Party.Recruitment.HasDeclined(nameof(CompanionMage)));

            Assert.False(game.RecruitLater(waiting, out _));     // Already in
            Assert.False(game.RecruitLater(new CompanionFluke(), out _)); // Never met - not waiting
            Assert.NotNull(game.LastRefusalReason);
        }

        [Fact]
        public void RecruitLater_NotDuringAFight()
        {
            var game = StartGameAfterTutorial();
            game.OfferNextCompanion();
            game.DeclineCompanionOffer(out _);
            var waiting = game.GetCompanionsToRecruitLater().Single();

            game.ChangeState(GameState.Combat);
            Assert.False(game.RecruitLater(waiting, out _));
        }

        [Fact]
        public void AnOpenOffer_IsReturnedAgain()
        {
            var game = StartGameAfterTutorial();
            var first = game.OfferNextCompanion();
            Assert.Same(first, game.OfferNextCompanion());
        }

        [Fact]
        public void NoOffers_DuringAFight_OrWithNothingOpen()
        {
            var game = StartGameAfterTutorial();
            Assert.False(game.AcceptCompanionOffer(out _));
            Assert.False(game.DeclineCompanionOffer(out _));

            game.ChangeState(GameState.Combat);
            Assert.Null(game.OfferNextCompanion());
            Assert.NotNull(game.LastRefusalReason);
        }

        // ----- Late recruits -----

        [Fact]
        public void LateRecruit_AbilitiesMatchTheJoinLevel()
        {
            var player = new Player("TestHero") { Level = 21 };
            var party = new PartyManager();
            var felicity = new CompanionFelicity();
            party.RecruitCompanion(player, felicity, new Random(3));

            Assert.Equal(20, felicity.Level);
            foreach (var ability in felicity.GetCombatAbilities()) // Divine Light and, at 20, Healing Circle
            {
                Assert.Equal(Math.Min(20 / CompanionBase.JoinAbilityLevelDivisor, ability.MaxLevel), ability.Level);
            }
        }

        [Fact]
        public void EarlyRecruit_AbilitiesStayAtLevel1()
        {
            var player = new Player("TestHero") { Level = 2 };
            var party = new PartyManager();
            var felicity = new CompanionFelicity();
            party.RecruitCompanion(player, felicity);

            Assert.All(felicity.GetCombatAbilities(), ability => Assert.Equal(1, ability.Level));
        }

        // ----- Saving -----

        [Fact]
        public void Save_KeepsWhoWasMetAndDeclined()
        {
            var player = new Player("TestHero");
            var party = new PartyManager();
            party.RecruitCompanion(player, new CompanionChance());
            party.Recruitment.MarkDeclined(nameof(CompanionMage));

            var json = JsonSerializer.Serialize(SaveManager.CreateSaveData(player, party: party));
            var save = JsonSerializer.Deserialize<SaveData>(json);
            var loaded = new CompanionRecruitment();
            loaded.Restore(save.CompanionsMet, save.CompanionsDeclined, SaveManager.LoadCompanions(save));

            Assert.True(loaded.HasDeclined(nameof(CompanionMage)));
            Assert.Equal(nameof(CompanionBoon), loaded.NextInStory);
        }

        [Fact]
        public void RecruitingADeclinedCompanion_TakesThemOffTheWaitingList()
        {
            var player = new Player("TestHero");
            var party = new PartyManager();
            party.Recruitment.MarkDeclined(nameof(CompanionBoon));
            party.RecruitCompanion(player, new CompanionBoon());

            Assert.Empty(party.Recruitment.Declined);
            Assert.True(party.Recruitment.HasMet(nameof(CompanionBoon)));
        }

        [Fact]
        public void OldSave_TheRosterCountsAsMet()
        {
            var loaded = new CompanionRecruitment();
            loaded.Restore(null, null, new CompanionBase[] { new CompanionChance(), new CompanionRisk() });

            Assert.True(loaded.HasMet(nameof(CompanionRisk)));
            Assert.Empty(loaded.Declined);
            Assert.Equal(nameof(CompanionMage), loaded.NextInStory);
        }
    }
}
