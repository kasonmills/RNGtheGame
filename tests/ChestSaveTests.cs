using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Xunit;
using GameLogic.Core;
using GameLogic.Data;
using GameLogic.Entities.Player;
using GameLogic.Items;
using GameLogic.Systems;

namespace GameLogic.Tests
{
    /// <summary>
    /// Opened chests remembered in the save (built 2026-12-16): OpenChest by id, what's left in
    /// a chest when the bag was full, TakeFromChest, and saving them.
    /// </summary>
    public class ChestSaveTests
    {
        private static GameManager StartGame()
        {
            var game = new GameManager();
            game.StartNewGame("TestHero", DifficultyLevel.Normal, Player.GetAvailableAbilities()[0]);
            game.ChangeState(GameState.Playing);
            return game;
        }

        [Fact]
        public void OpenChest_OnlyOnce()
        {
            var game = StartGame();

            Assert.NotNull(game.OpenChest("chest_1"));
            Assert.True(game.IsChestOpened("chest_1"));
            Assert.False(game.IsChestOpened("chest_2"));

            Assert.Null(game.OpenChest("chest_1"));
            Assert.NotNull(game.LastRefusalReason);
            Assert.Null(game.OpenChest(""));
        }

        [Fact]
        public void AFullBag_LeavesItemsInTheChest_ToTakeLater()
        {
            var game = StartGame();
            game.Player.Inventory.MaxCapacity = 0; // Nothing new fits

            // Open chests until one has an item left in it (a chest can roll only gold)
            string chestId = null;
            for (int i = 0; i < 50 && chestId == null; i++)
            {
                string id = $"chest_{i}";
                game.OpenChest(id);
                if (game.GetChestLeftovers(id).Count > 0) chestId = id;
            }
            Assert.NotNull(chestId);
            int left = game.GetChestLeftovers(chestId).Count;

            Assert.Empty(game.TakeFromChest(chestId)); // Still full

            game.Player.Inventory.MaxCapacity = 100;
            var taken = game.TakeFromChest(chestId);

            Assert.Equal(left, taken.Count);
            Assert.Empty(game.GetChestLeftovers(chestId));
            Assert.True(game.IsChestOpened(chestId)); // Still opened, just empty
        }

        [Fact]
        public void OpenedChests_AreSaved_WithWhatsLeftInThem()
        {
            var chests = new Dictionary<string, List<Item>>
            {
                ["chest_a"] = new List<Item>(),
                ["chest_b"] = new List<Item> { ItemDatabase.GetConsumable("honey drop") }
            };

            var saveData = SaveManager.CreateSaveData(new Player("TestHero"), openedChests: chests);
            var loaded = JsonSerializer.Deserialize<SaveData>(JsonSerializer.Serialize(saveData));

            Assert.Equal(new[] { "chest_a", "chest_b" }, loaded.OpenedChests.Keys.OrderBy(k => k));
            Assert.Empty(loaded.OpenedChests["chest_a"]);
            var item = SaveManager.DeserializeItem(Assert.Single(loaded.OpenedChests["chest_b"]));
            Assert.Equal("Honey Drop", item.Name);
        }

        [Fact]
        public void ANewSave_WithNoChests_HasNone()
        {
            var saveData = SaveManager.CreateSaveData(new Player("TestHero"));

            Assert.Null(saveData.OpenedChests);
        }
    }
}
