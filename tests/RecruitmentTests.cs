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
    /// Phase 7 step 7 (built 2026-12-15): the story offers the companions in order and every one
    /// joins - none can be turned down (changed 2026-12-16); late recruits' abilities match their
    /// join level.
    /// </summary>
    public class RecruitmentTests
    {
        // ----- The order -----

        [Fact]
        public void StoryOrder_IsChanceFieryBoonRiskFelicityFluke()
        {
            Assert.Equal(
                new[] { nameof(CompanionChance), nameof(CompanionMage), nameof(CompanionBoon), nameof(CompanionRisk), nameof(CompanionFelicity), nameof(CompanionFluke) },
                CompanionRecruitment.StoryOrder);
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
        public void Joining_MovesTheStoryOn()
        {
            var recruitment = new CompanionRecruitment();
            Assert.Equal(nameof(CompanionChance), recruitment.NextInStory);

            recruitment.MarkMet(nameof(CompanionChance));
            Assert.Equal(nameof(CompanionMage), recruitment.NextInStory);
            Assert.False(recruitment.HasMet(nameof(CompanionMage)));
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
        public void Offers_ComeInOrder_AndEveryoneJoins()
        {
            var game = StartGameAfterTutorial();

            Assert.IsType<CompanionMage>(game.OfferNextCompanion());
            Assert.True(game.AcceptCompanionOffer(out _));
            Assert.IsType<CompanionBoon>(game.OfferNextCompanion());
            Assert.True(game.AcceptCompanionOffer(out _));
            Assert.IsType<CompanionRisk>(game.OfferNextCompanion());
            Assert.True(game.AcceptCompanionOffer(out string benchMessage));
            Assert.Contains("bench", benchMessage); // Chance, Fiery and Boon fill the 3 places first
            Assert.IsType<CompanionFelicity>(game.OfferNextCompanion());
            Assert.True(game.AcceptCompanionOffer(out _));
            Assert.IsType<CompanionFluke>(game.OfferNextCompanion());
            Assert.True(game.AcceptCompanionOffer(out _));

            Assert.Equal(CompanionRecruitment.StoryOrder.Count, game.Party.RecruitedCompanions.Count);
            Assert.Null(game.OfferNextCompanion()); // Everyone has joined
            Assert.NotNull(game.LastRefusalReason);
        }

        [Fact]
        public void AnOfferedCompanion_JoinsAtThePlayersLevelMinus1()
        {
            var game = StartGameAfterTutorial();
            game.Player.Level = 9;

            var fiery = game.OfferNextCompanion();
            Assert.True(game.AcceptCompanionOffer(out _));

            Assert.Contains(fiery, game.Party.RecruitedCompanions);
            Assert.Equal(8, fiery.Level);
            Assert.True(game.Party.Recruitment.HasMet(nameof(CompanionMage)));
            Assert.Null(game.PendingCompanionOffer);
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
        public void Save_KeepsWhoHasJoined()
        {
            var player = new Player("TestHero");
            var party = new PartyManager();
            party.RecruitCompanion(player, new CompanionChance());
            party.RecruitCompanion(player, new CompanionMage());

            var json = JsonSerializer.Serialize(SaveManager.CreateSaveData(player, party: party));
            var save = JsonSerializer.Deserialize<SaveData>(json);
            var loaded = new CompanionRecruitment();
            loaded.Restore(save.CompanionsMet, save.CompanionsDeclined, SaveManager.LoadCompanions(save));

            Assert.Null(save.CompanionsDeclined); // No longer written
            Assert.True(loaded.HasMet(nameof(CompanionMage)));
            Assert.Equal(nameof(CompanionBoon), loaded.NextInStory);
        }

        [Fact]
        public void ASaveWithADeclinedCompanion_OffersThemAgain()
        {
            // A save made under the 2026-12-15 rules: Fiery was turned down, Boon joined
            var loaded = new CompanionRecruitment();
            loaded.Restore(
                new[] { nameof(CompanionChance), nameof(CompanionMage), nameof(CompanionBoon) },
                new[] { nameof(CompanionMage) },
                new CompanionBase[] { new CompanionChance(), new CompanionBoon() });

            Assert.False(loaded.HasMet(nameof(CompanionMage)));
            Assert.Equal(nameof(CompanionMage), loaded.NextInStory); // Offered again, ahead of Risk
        }

        [Fact]
        public void OldSave_TheRosterCountsAsMet()
        {
            var loaded = new CompanionRecruitment();
            loaded.Restore(null, null, new CompanionBase[] { new CompanionChance(), new CompanionRisk() });

            Assert.True(loaded.HasMet(nameof(CompanionRisk)));
            Assert.Equal(nameof(CompanionMage), loaded.NextInStory);
        }
    }
}
