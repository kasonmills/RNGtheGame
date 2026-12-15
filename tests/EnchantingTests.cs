using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using GameLogic.Combat;
using GameLogic.Core;
using GameLogic.Data;
using GameLogic.Entities;
using GameLogic.Entities.Enemies;
using GameLogic.Entities.Enemies.EnemyTypes;
using GameLogic.Entities.NPCs.Companions;
using GameLogic.Entities.Player;
using GameLogic.Items;
using GameLogic.Quests;
using GameLogic.Systems;

namespace GameLogic.Tests
{
    /// <summary>
    /// Phase 8 step 3 (built 2026-12-15): the blacksmith's apprentice's questline and weapon
    /// enchanting - tiers, strengths, the quest steps, enchanting through the GameManager, the
    /// effects in a fight, and saving.
    /// </summary>
    public class EnchantingTests
    {
        // ----- The rules -----

        [Fact]
        public void Tiers_OpenTwoEnchantsAStep_ThenVampiric()
        {
            Assert.Empty(Enchanting.GetAvailable(0));
            Assert.Equal(new[] { WeaponEnchant.Flame, WeaponEnchant.Keen }, Enchanting.GetAvailable(1).OrderBy(e => e));
            Assert.Equal(4, Enchanting.GetAvailable(2).Count);
            Assert.Equal(6, Enchanting.GetAvailable(3).Count);
            Assert.Equal(7, Enchanting.GetAvailable(4).Count);
            Assert.Contains(WeaponEnchant.Vampiric, Enchanting.GetAvailable(4));
        }

        [Theory]
        [InlineData(WeaponEnchant.Flame, 15, 25)]
        [InlineData(WeaponEnchant.Frost, 15, 25)]
        [InlineData(WeaponEnchant.Venom, 15, 25)]
        [InlineData(WeaponEnchant.Storm, 10, 15)]
        [InlineData(WeaponEnchant.Keen, 5, 8)]
        [InlineData(WeaponEnchant.True, 5, 8)]
        [InlineData(WeaponEnchant.Vampiric, 10, 15)]
        public void Strength_IsTheDecidedNumber_AndStrongerAtStep4(WeaponEnchant enchant, int normal, int empowered)
        {
            Assert.Equal(normal, Enchanting.GetStrength(enchant, false));
            Assert.Equal(empowered, Enchanting.GetStrength(enchant, true));
        }

        [Fact]
        public void EveryEnchant_TakesTwoOrThreeComponents_AndGoldByRarity()
        {
            foreach (var enchant in Enchanting.GetAvailable(4))
            {
                Assert.InRange(Enchanting.GetRecipe(enchant).Values.Sum(), 2, 3);
            }
            var common = ItemDatabase.GetWeapon("apprentice wand");
            var rare = ItemDatabase.GetWeapon("apprentice wand");
            rare.Rarity = ItemRarity.Rare;
            Assert.True(Enchanting.GetGoldCost(rare) > Enchanting.GetGoldCost(common));
        }

        [Fact]
        public void ActiveEnchant_PartyOnly_NotACat()
        {
            var weapon = ItemDatabase.GetWeapon("apprentice wand");
            weapon.Enchant = WeaponEnchant.Flame;

            var player = new Player("TestHero") { EquippedWeapon = weapon };
            Assert.Equal(WeaponEnchant.Flame, Enchanting.GetActiveEnchant(player));

            var chance = new CompanionChance(1) { EquippedWeapon = weapon }; // A cat - gear does nothing
            Assert.Equal(WeaponEnchant.None, Enchanting.GetActiveEnchant(chance));

            var goblin = new Goblin(1);
            Assert.Equal(WeaponEnchant.None, Enchanting.GetActiveEnchant(goblin));
        }

        [Fact]
        public void TheEnchant_SurvivesASave()
        {
            var weapon = ItemDatabase.GetWeapon("apprentice wand");
            weapon.Enchant = WeaponEnchant.Venom;

            var loaded = (Weapon)SaveManager.DeserializeItem(SaveManager.SerializeItem(weapon));
            Assert.Equal(WeaponEnchant.Venom, loaded.Enchant);

            var plain = (Weapon)SaveManager.DeserializeItem(SaveManager.SerializeItem(ItemDatabase.GetWeapon("apprentice wand")));
            Assert.Equal(WeaponEnchant.None, plain.Enchant);
        }

        // ----- The damage calculator: True and Keen -----

        [Fact]
        public void True_HitsMoreOften()
        {
            Assert.True(Hits(WeaponEnchant.True) > Hits(WeaponEnchant.None));
        }

        private static int Hits(WeaponEnchant enchant)
        {
            var calculator = new DamageCalculator(new RNGManager(seed: 2));
            var weapon = ItemDatabase.GetWeapon("apprentice wand");
            weapon.Enchant = enchant;
            var attacker = new CompanionRisk(10) { EquippedWeapon = weapon };
            int hits = 0;
            for (int i = 0; i < 3000; i++)
            {
                if (!calculator.CalculateAttack(attacker, new Goblin(5) { MaxHealth = 1000000, Health = 1000000 }).Missed) hits++;
            }
            return hits;
        }

        [Fact]
        public void Keen_CritsMoreOften_AndMoreStillWhenEmpowered()
        {
            int none = Crits(WeaponEnchant.None, false);
            int keen = Crits(WeaponEnchant.Keen, false);
            int empowered = Crits(WeaponEnchant.Keen, true);
            Assert.True(keen > none);
            Assert.True(empowered > keen);
        }

        private static int Crits(WeaponEnchant enchant, bool empowered)
        {
            var calculator = new DamageCalculator(new RNGManager(seed: 6)) { EnchantsEmpoweredSource = () => empowered };
            var weapon = ItemDatabase.GetWeapon("apprentice wand");
            weapon.Enchant = enchant;
            var attacker = new CompanionRisk(10) { EquippedWeapon = weapon };
            int crits = 0;
            for (int i = 0; i < 4000; i++)
            {
                if (calculator.CalculateAttack(attacker, new Goblin(5) { MaxHealth = 1000000, Health = 1000000 }).IsCritical) crits++;
            }
            return crits;
        }

        // ----- In a fight -----

        [Fact]
        public void Vampiric_HealsTheAttackerOnAHit()
        {
            var combat = new CombatManager(new RNGManager(seed: 4));
            var weapon = ItemDatabase.GetWeapon("apprentice wand");
            weapon.Enchant = WeaponEnchant.Vampiric;
            var player = new Player("TestHero") { Level = 10, MaxHealth = 50000, Health = 10000, EquippedWeapon = weapon };
            var goblin = new Goblin(5) { MaxHealth = 1000000, Health = 1000000 };

            var messages = new List<string>();
            combat.CombatMessage += messages.Add;
            combat.StartCombat(player, new List<EnemyBase> { goblin });

            for (int i = 0; i < 20 && combat.IsWaitingForPlayerAction && !messages.Any(m => m.Contains("weapon drains")); i++)
            {
                Assert.True(combat.SubmitPlayerAction(CombatAction.Attack(player, goblin)));
            }

            Assert.Contains(messages, m => m.Contains("weapon drains"));
        }

        // ----- The apprentice's questline -----

        private static GameManager StartGame()
        {
            var game = new GameManager();
            game.StartNewGame("TestHero", DifficultyLevel.Normal, Player.GetAvailableAbilities()[0]);
            game.ChangeState(GameState.Playing);
            return game;
        }

        private static string BossQuestAt(GameManager game, int position) => $"boss_defeat_{game.Bosses.GetBossIdAt(position)}";

        private static Quest Step(GameManager game, int step) => game.Quests.GetQuest(ApprenticeQuests.IdFor(step));

        [Fact]
        public void NewGame_AllFourStepsLocked_TierZero()
        {
            var game = StartGame();
            for (int step = 1; step <= ApprenticeQuests.Steps; step++)
            {
                Assert.Equal(QuestState.Locked, Step(game, step).State);
                Assert.Equal(QuestCategory.Side, Step(game, step).Category);
            }
            Assert.Equal(0, game.GetEnchantTier());
            Assert.Empty(game.GetAvailableEnchants());
        }

        [Fact]
        public void Step1_OpensAfterBoss2_Step2NeedsBoss4AndStep1()
        {
            var game = StartGame();

            game.Quests.SetQuestState(BossQuestAt(game, 2), QuestState.Completed);
            game.Quests.SetQuestState(BossQuestAt(game, 4), QuestState.Completed);
            game.Quests.UpdateLockedQuests();

            Assert.Equal(QuestState.Available, Step(game, 1).State);
            Assert.Equal(QuestState.Locked, Step(game, 2).State); // Boss #4 is beaten, but step 1 isn't done
        }

        [Fact]
        public void TheQuestline_OpensEnchanting_AndEnchantingWorks()
        {
            var game = StartGame();
            var player = game.Player;
            player.Gold = 10000;
            foreach (var type in Enum.GetValues<SpellComponentType>())
            {
                player.Inventory.Pouch.Add(new SpellComponent(type, 20));
            }
            var weapon = player.EquippedWeapon;
            Assert.False(game.EnchantWeapon(weapon, WeaponEnchant.Flame, out _)); // Nothing open yet

            // Step 1: after boss #2, accept, win the cave fight
            game.Quests.SetQuestState(BossQuestAt(game, 2), QuestState.Completed);
            game.Quests.UpdateLockedQuests();
            Assert.False(game.BeginApprenticeFight());          // Not accepted yet
            Assert.True(game.Quests.AcceptQuest(ApprenticeQuests.IdFor(1)));
            Assert.True(game.BeginApprenticeFight());
            var result = new CombatResult { Outcome = CombatOutcome.Won };
            result.DefeatedEnemies.AddRange(game.Combat.Enemies);
            game.OnFightFinishedForQuests(result);

            Assert.Equal(1, game.GetEnchantTier());
            Assert.Equal(new[] { WeaponEnchant.Flame, WeaponEnchant.Keen }, game.GetAvailableEnchants().OrderBy(e => e));

            game.ChangeState(GameState.Playing); // Out of the fight
            int gold = player.Gold;
            int kellycones = player.Inventory.Pouch.GetCount(SpellComponentType.Kellycones);
            Assert.True(game.EnchantWeapon(weapon, WeaponEnchant.Flame, out _));
            Assert.Equal(WeaponEnchant.Flame, weapon.Enchant);
            Assert.Equal(gold - Enchanting.GetGoldCost(weapon), player.Gold);
            Assert.Equal(kellycones - 2, player.Inventory.Pouch.GetCount(SpellComponentType.Kellycones));

            Assert.False(game.EnchantWeapon(weapon, WeaponEnchant.Flame, out _));  // Already has it
            Assert.False(game.EnchantWeapon(weapon, WeaponEnchant.Frost, out _));  // Step 2 not done
            Assert.True(game.EnchantWeapon(weapon, WeaponEnchant.Keen, out _));    // Replaces Flame
            Assert.Equal(WeaponEnchant.Keen, weapon.Enchant);

            Assert.False(game.EnchantWeapon(ItemDatabase.GetWeapon("apprentice wand"), WeaponEnchant.Keen, out _)); // Not the party's

            // Step 2: after boss #4, hand over the test enchant's components
            game.Quests.SetQuestState(BossQuestAt(game, 4), QuestState.Completed);
            game.Quests.UpdateLockedQuests();
            Assert.True(game.Quests.AcceptQuest(ApprenticeQuests.IdFor(2)));
            Assert.True(game.HandOverTestEnchantComponents(out _));
            Assert.Equal(2, game.GetEnchantTier());
        }

        [Fact]
        public void Step2_NeedsTheComponents()
        {
            var game = StartGame();
            game.Quests.SetQuestState(BossQuestAt(game, 2), QuestState.Completed);
            game.Quests.SetQuestState(ApprenticeQuests.IdFor(1), QuestState.Completed);
            game.Quests.SetQuestState(BossQuestAt(game, 4), QuestState.Completed);
            game.Quests.UpdateLockedQuests();
            Assert.True(game.Quests.AcceptQuest(ApprenticeQuests.IdFor(2)));

            Assert.False(game.HandOverTestEnchantComponents(out _)); // Empty pouch - nothing taken
            Assert.Equal(1, game.GetEnchantTier());
        }

        [Fact]
        public void AllFourDone_EmpowersEnchantsInFights()
        {
            var game = StartGame();
            for (int step = 1; step <= ApprenticeQuests.Steps; step++)
            {
                game.Quests.SetQuestState(ApprenticeQuests.IdFor(step), QuestState.Claimed);
            }
            Assert.Equal(4, game.GetEnchantTier());
            Assert.True(game.Combat.EnchantsEmpoweredSource());
        }

        [Fact]
        public void TheSteps_SaveAndComeBack()
        {
            var game = StartGame();
            game.Quests.SetQuestState(ApprenticeQuests.IdFor(1), QuestState.Accepted);

            var saved = QuestSerializationHelper.SerializeQuests(game.Quests);
            var loaded = new QuestManager();
            QuestSerializationHelper.ReconstructQuests(loaded, saved, game.Bosses);

            var step1 = Assert.IsType<ApprenticeQuest>(loaded.GetQuest(ApprenticeQuests.IdFor(1)));
            Assert.Equal(QuestState.Accepted, step1.State);
            Assert.Equal(QuestState.Locked, loaded.GetQuest(ApprenticeQuests.IdFor(2)).State);
        }
    }
}
