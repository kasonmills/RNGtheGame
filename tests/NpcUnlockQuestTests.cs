using System.Linq;
using Xunit;
using GameLogic.Combat;
using GameLogic.Core;
using GameLogic.Data;
using GameLogic.Entities.Enemies.EnemyTypes;
using GameLogic.Entities.NPCs;
using GameLogic.Entities.Player;
using GameLogic.Items;
using GameLogic.Magic;
using GameLogic.Quests;
using GameLogic.Systems;

namespace GameLogic.Tests
{
    /// <summary>
    /// Phase 8 step 2 (built 2026-12-15): the NPC unlock quests - locked NPCs, the three quests,
    /// their thank-yous, the magic component seller's shop, and saving.
    /// </summary>
    public class NpcUnlockQuestTests
    {
        private static GameManager StartGame()
        {
            var game = new GameManager();
            game.StartNewGame("TestHero", DifficultyLevel.Normal, Player.GetAvailableAbilities()[0]);
            game.ChangeState(GameState.Playing);
            return game;
        }

        private static NpcUnlockQuest QuestFor(GameManager game, LockedNpc npc) =>
            (NpcUnlockQuest)game.Quests.GetQuest(NpcUnlockQuests.IdFor(npc));

        private static void Accept(GameManager game, LockedNpc npc)
        {
            QuestFor(game, npc).Discover();
            Assert.True(game.Quests.AcceptQuest(NpcUnlockQuests.IdFor(npc)));
        }

        private static CombatResult Won(params Entities.Enemies.EnemyBase[] beaten)
        {
            var result = new CombatResult { Outcome = CombatOutcome.Won };
            result.DefeatedEnemies.AddRange(beaten);
            return result;
        }

        // ----- Locked at the start -----

        [Fact]
        public void NewGame_AllThreeAreLocked_TheirQuestsHidden()
        {
            var game = StartGame();
            foreach (LockedNpc npc in System.Enum.GetValues(typeof(LockedNpc)))
            {
                Assert.False(game.IsNpcUnlocked(npc));
                Assert.Equal(QuestState.NotDiscovered, QuestFor(game, npc).State);
                Assert.Equal(QuestCategory.Side, QuestFor(game, npc).Category);
            }
        }

        [Fact]
        public void ALockedNpc_RefusesToTrade_AndHandsOutTheirQuest()
        {
            var game = StartGame();

            Assert.False(game.OpenBlacksmith(new Blacksmith("Smith")));
            Assert.NotNull(game.LastRefusalReason);
            Assert.Equal(GameState.Playing, game.CurrentState);
            Assert.Equal(QuestState.Available, QuestFor(game, LockedNpc.Blacksmith).State);

            Assert.False(game.OpenShop(new MagicComponentSeller("Seller", new RNGManager(seed: 1))));
            Assert.Equal(QuestState.Available, QuestFor(game, LockedNpc.ComponentSeller).State);
        }

        // ----- The Shop Keeper -----

        [Fact]
        public void ShopKeeper_ThreeGoblinWins_OnlyOnceAccepted()
        {
            var game = StartGame();

            game.OnFightFinishedForQuests(Won(new Goblin(1))); // Not accepted yet - doesn't count
            Accept(game, LockedNpc.ShopKeeper);
            Assert.Equal(0, QuestFor(game, LockedNpc.ShopKeeper).Objectives[0].CurrentProgress);

            game.OnFightFinishedForQuests(Won(new Bandit(1)));             // No goblin
            game.OnFightFinishedForQuests(new CombatResult { Outcome = CombatOutcome.PartyFled }); // Not a win
            game.OnFightFinishedForQuests(Won(new Goblin(1), new Goblin(1))); // One fight, however many goblins
            game.OnFightFinishedForQuests(Won(new Goblin(1)));
            Assert.False(game.IsNpcUnlocked(LockedNpc.ShopKeeper));

            game.OnFightFinishedForQuests(Won(new Goblin(1)));
            Assert.True(game.IsNpcUnlocked(LockedNpc.ShopKeeper));
            Assert.Equal(QuestState.Completed, QuestFor(game, LockedNpc.ShopKeeper).State);
        }

        [Fact]
        public void ShopKeeper_ThankYou_IsThreeHoneyDrops()
        {
            var game = StartGame();
            Accept(game, LockedNpc.ShopKeeper);
            for (int i = 0; i < NpcUnlockQuests.GoblinWinsNeeded; i++) game.OnFightFinishedForQuests(Won(new Goblin(1)));
            int goldBefore = game.Player.Gold;

            Assert.True(game.ClaimQuestReward(NpcUnlockQuests.IdFor(LockedNpc.ShopKeeper)));

            Assert.Equal(goldBefore + NpcUnlockQuests.GoldReward, game.Player.Gold);
            var honey = game.Player.Inventory.FindItemByName("Honey Drop");
            Assert.NotNull(honey);
            Assert.Equal(NpcUnlockQuests.HoneyDropsThankYou, honey.Quantity);
        }

        // ----- The Blacksmith -----

        [Fact]
        public void BanditLeaderFight_OnlyWhileTheQuestIsAccepted()
        {
            var game = StartGame();
            Assert.False(game.BeginBanditLeaderFight());
            Assert.NotNull(game.LastRefusalReason);

            Accept(game, LockedNpc.Blacksmith);
            Assert.True(game.BeginBanditLeaderFight());
            Assert.Equal(GameState.Combat, game.CurrentState);
        }

        [Fact]
        public void Blacksmith_BeatingTheLeader_Unlocks_AndTheNextUpgradeIsFree()
        {
            var game = StartGame();
            Accept(game, LockedNpc.Blacksmith);

            game.OnFightFinishedForQuests(Won(new Bandit(1))); // A plain bandit isn't the leader
            Assert.False(game.IsNpcUnlocked(LockedNpc.Blacksmith));

            var leader = new Bandit(1);
            leader.SetGivenName(NpcUnlockQuests.BanditLeaderName);
            game.OnFightFinishedForQuests(Won(leader));
            Assert.True(game.IsNpcUnlocked(LockedNpc.Blacksmith));

            Assert.True(game.ClaimQuestReward(NpcUnlockQuests.IdFor(LockedNpc.Blacksmith)));
            Assert.Equal(1, game.Player.FreeBlacksmithUpgrades);

            var blacksmith = new Blacksmith("Smith");
            var weapon = ItemDatabase.GetWeapon("apprentice wand");
            weapon.GainExperience(1000000);
            Assert.Equal(0, blacksmith.GetWeaponUpgradeCost(weapon, game.Player));

            int gold = game.Player.Gold;
            Assert.True(blacksmith.UpgradeWeapon(game.Player, weapon));
            Assert.Equal(gold, game.Player.Gold);                  // Paid with the owed upgrade
            Assert.Equal(0, game.Player.FreeBlacksmithUpgrades);
            Assert.True(blacksmith.GetWeaponUpgradeCost(weapon, game.Player) > 0); // Back to gold after
        }

        // ----- The magic component seller -----

        [Fact]
        public void ComponentSeller_Samples_TaughtMageBlast()
        {
            var game = StartGame();
            var pouch = game.Player.Inventory.Pouch;

            Assert.False(game.HandOverComponentSamples(out _)); // Not accepted
            Accept(game, LockedNpc.ComponentSeller);

            pouch.Add(new SpellComponent(SpellComponentType.Spotshroom, 2));
            pouch.Add(new SpellComponent(SpellComponentType.Ladybug, 1));
            Assert.False(game.HandOverComponentSamples(out _)); // No bug - nothing taken
            Assert.Equal(2, pouch.GetCount(SpellComponentType.Spotshroom));

            var bug = SpellComponent.GetGroupTypes(SpellComponentGroup.Bugs).First();
            pouch.Add(new SpellComponent(bug, 1));
            Assert.True(game.HandOverComponentSamples(out _));
            Assert.Equal(1, pouch.GetCount(SpellComponentType.Spotshroom));
            Assert.Equal(0, pouch.GetCount(SpellComponentType.Ladybug));
            Assert.Equal(0, pouch.GetCount(bug));
            Assert.True(game.IsNpcUnlocked(LockedNpc.ComponentSeller));

            Assert.False(game.Player.Spells.Knows(SpellId.MageBlast));
            Assert.True(game.ClaimQuestReward(NpcUnlockQuests.IdFor(LockedNpc.ComponentSeller)));
            Assert.True(game.Player.Spells.Knows(SpellId.MageBlast));
        }

        [Fact]
        public void ComponentSeller_SellsOnlyHerComponents_AlwaysInStock()
        {
            var seller = new MagicComponentSeller("Seller", new RNGManager(seed: 1));
            var hers = SpellComponent.GetAllTypes(ComponentTrader.MagicComponentSeller);

            Assert.Equal(hers.Count, seller.ShopInventory.Count);
            Assert.All(seller.ShopInventory, item => Assert.Contains(((SpellComponent)item).Type, hers));

            var player = new Player("TestHero") { Gold = 1000 };
            Assert.True(seller.BuyItem(player, seller.ShopInventory[0]));
            Assert.Equal(hers.Count, seller.ShopInventory.Count); // A fresh one went back
        }

        // ----- Saving -----

        [Fact]
        public void UnlockQuests_SaveTheirProgress()
        {
            var game = StartGame();
            Accept(game, LockedNpc.ShopKeeper);
            game.OnFightFinishedForQuests(Won(new Goblin(1)));

            var saved = QuestSerializationHelper.SerializeQuests(game.Quests);
            var loaded = new QuestManager();
            QuestSerializationHelper.ReconstructQuests(loaded, saved, game.Bosses);

            var quest = Assert.IsType<NpcUnlockQuest>(loaded.GetQuest(NpcUnlockQuests.IdFor(LockedNpc.ShopKeeper)));
            Assert.Equal(QuestState.Accepted, quest.State);
            Assert.Equal(1, quest.Objectives[0].CurrentProgress);
            Assert.Single(quest.Reward.Items); // The Honey Drops
        }

        [Fact]
        public void OldSave_GetsTheMissingQuests_Locked()
        {
            var manager = new QuestManager();
            NpcUnlockQuests.RegisterMissing(manager);
            Assert.Equal(3, manager.AllQuests.Count);
            Assert.All(manager.AllQuests.Values, quest => Assert.Equal(QuestState.NotDiscovered, quest.State));
        }
    }
}
