using Xunit;
using GameLogic.Core;
using GameLogic.Data;
using GameLogic.Entities.Player;
using GameLogic.Systems;

namespace GameLogic.Tests
{
    /// <summary>
    /// Gender selection at character creation (built 2026-12-16) - cosmetic only, saved.
    /// </summary>
    public class PlayerGenderTests
    {
        [Fact]
        public void StartNewGame_UsesThePickedGender_MaleByDefault()
        {
            var game = new GameManager();
            game.StartNewGame("TestHero", DifficultyLevel.Normal, Player.GetAvailableAbilities()[0], PlayerGender.Female);
            Assert.Equal(PlayerGender.Female, game.Player.Gender);

            var other = new GameManager();
            other.StartNewGame("TestHero", DifficultyLevel.Normal, Player.GetAvailableAbilities()[0]);
            Assert.Equal(PlayerGender.Male, other.Player.Gender);
        }

        [Fact]
        public void Gender_IsSaved()
        {
            var player = new Player("TestHero") { Gender = PlayerGender.Female };
            var saveData = SaveManager.CreateSaveData(player);

            var loaded = new Player("Someone");
            SaveManager.ApplySaveDataToPlayer(saveData, loaded);

            Assert.Equal(PlayerGender.Female, loaded.Gender);
        }

        [Fact]
        public void AnOlderSaveWithoutOne_LoadsAsMale()
        {
            var saveData = SaveManager.CreateSaveData(new Player("TestHero") { Gender = PlayerGender.Female });
            saveData.PlayerGender = null;

            var loaded = new Player("Someone") { Gender = PlayerGender.Female };
            SaveManager.ApplySaveDataToPlayer(saveData, loaded);

            Assert.Equal(PlayerGender.Male, loaded.Gender);
        }
    }
}
