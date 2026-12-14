using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Xunit;
using GameLogic.Combat;
using GameLogic.Core;
using GameLogic.Data;
using GameLogic.Entities.Enemies.EnemyTypes;
using GameLogic.Entities.NPCs.Companions;
using GameLogic.Entities.Player;
using GameLogic.Items;
using GameLogic.Magic;
using GameLogic.Systems;

namespace GameLogic.Tests
{
    /// <summary>
    /// The permanent stat potions (Phase 6, built 2026-12-14 - spell_list.md).
    /// </summary>
    public class StatPotionTests
    {
        private static Player PlayerWith(PotionStat stat, int gold = 10000, int batches = 1)
        {
            var player = new Player("TestHero") { Gold = gold };
            foreach (var pair in StatPotions.GetCost(stat))
            {
                player.Inventory.Pouch.Add(new SpellComponent(pair.Key, pair.Value * batches));
            }
            return player;
        }

        // ----- The data -----

        [Fact]
        public void SixPotions_FourComponentsEach_NoneShared()
        {
            var all = StatPotions.All.ToList();
            Assert.Equal(6, all.Count);
            Assert.All(all, potion => Assert.Equal(4, potion.Recipe.Count));
            Assert.Equal(24, all.SelectMany(potion => potion.Recipe).Distinct().Count());
        }

        [Fact]
        public void Amounts_AreOneMoreThanSpells_CommonX4_UncommonX3()
        {
            Assert.Equal(4, StatPotions.GetAmount(SpellComponentType.Haleshroom)); // Common
            Assert.Equal(3, StatPotions.GetAmount(SpellComponentType.Fish));       // Uncommon
        }

        [Fact]
        public void Caps_AreTen_SpeedFive()
        {
            Assert.Equal(5, StatPotions.Get(PotionStat.Speed).Cap);
            Assert.All(StatPotions.All.Where(p => p.Stat != PotionStat.Speed), p => Assert.Equal(10, p.Cap));
        }

        // ----- Crafting -----

        [Fact]
        public void Crafting_TakesTheComponentsAndFee_AndMakesAPotionForThatCharacter()
        {
            var player = PlayerWith(PotionStat.Defense, gold: 1000);

            Assert.True(StatPotions.TryCraft(player, player, PotionStat.Defense, out var potion, out int fee, out _));

            Assert.Equal(100, fee);
            Assert.Equal(900, player.Gold);
            Assert.Equal("Iron Draught", potion.Name);
            Assert.Equal("Player", potion.ForCharacter);
            Assert.Contains(potion, player.Inventory.Items);
            Assert.All(StatPotions.Get(PotionStat.Defense).Recipe, c => Assert.Equal(0, player.Inventory.Pouch.GetCount(c)));
        }

        [Fact]
        public void Crafting_WithoutComponents_IsRefused_AndTakesNothing()
        {
            var player = new Player("TestHero") { Gold = 1000 };

            Assert.False(StatPotions.TryCraft(player, player, PotionStat.Crit, out _, out _, out string message));

            Assert.Contains("Missing", message);
            Assert.Equal(1000, player.Gold);
            Assert.Empty(player.Inventory.Items);
        }

        [Fact]
        public void Crafting_WithoutTheFee_IsRefused_AndKeepsTheComponents()
        {
            var player = PlayerWith(PotionStat.Crit, gold: 99);

            Assert.False(StatPotions.TryCraft(player, player, PotionStat.Crit, out _, out _, out _));

            Assert.All(StatPotions.GetCost(PotionStat.Crit), pair => Assert.Equal(pair.Value, player.Inventory.Pouch.GetCount(pair.Key)));
        }

        [Fact]
        public void Fee_Rises50_ForEachPotionHad_DrunkOrWaiting()
        {
            var player = PlayerWith(PotionStat.Damage, batches: 3);
            Assert.Equal(100, StatPotions.GetFee(player, PotionStat.Damage, player));

            StatPotions.TryCraft(player, player, PotionStat.Damage, out var first, out _, out _);
            Assert.Equal(150, StatPotions.GetFee(player, PotionStat.Damage, player)); // One waiting in the bag

            StatPotions.TryDrink(player, first, player, out _);
            Assert.Equal(150, StatPotions.GetFee(player, PotionStat.Damage, player)); // One drunk

            Assert.Equal(100, StatPotions.GetFee(player, PotionStat.Speed, player));  // Per stat
        }

        [Fact]
        public void Cap_StopsCrafting_AndDrinking()
        {
            var player = PlayerWith(PotionStat.Speed, batches: 2);
            for (int i = 0; i < 5; i++) player.PotionsDrunk.Add(PotionStat.Speed);

            Assert.False(StatPotions.TryCraft(player, player, PotionStat.Speed, out _, out _, out string message));
            Assert.Contains("cap", message);

            var extra = new StatPotion(PotionStat.Speed, "Player", "TestHero");
            player.Inventory.AddItem(extra);
            Assert.False(StatPotions.TryDrink(player, extra, player, out _));
            Assert.Equal(5, player.PotionsDrunk.GetCount(PotionStat.Speed));
        }

        // ----- Drinking -----

        [Fact]
        public void Vigor_AddsTenMaxHealth_AndHealth()
        {
            var player = PlayerWith(PotionStat.MaxHealth);
            player.MaxHealth = 100;
            player.Health = 50;
            StatPotions.TryCraft(player, player, PotionStat.MaxHealth, out var potion, out _, out _);

            Assert.True(StatPotions.TryDrink(player, potion, player, out _));

            Assert.Equal(110, player.MaxHealth);
            Assert.Equal(60, player.Health);
            Assert.DoesNotContain(potion, player.Inventory.Items);
        }

        [Fact]
        public void Swiftness_AddsToBaseSpeed()
        {
            var player = new Player("TestHero") { Speed = 10 };
            int before = player.GetSpeedWithArmor();
            player.PotionsDrunk.Add(PotionStat.Speed);
            player.PotionsDrunk.Add(PotionStat.Speed);

            Assert.True(player.GetSpeedWithArmor() > before);
            Assert.Equal(2, player.PotionsDrunk.SpeedBonus);
        }

        [Fact]
        public void OnlyTheCharacterItWasMadeFor_CanDrinkIt()
        {
            var player = PlayerWith(PotionStat.Crit);
            var mage = new CompanionMage(1);
            StatPotions.TryCraft(player, mage, PotionStat.Crit, out var potion, out _, out _);

            Assert.False(StatPotions.TryDrink(player, potion, player, out string message));
            Assert.Contains(mage.Name, message);

            Assert.True(StatPotions.TryDrink(player, potion, mage, out _));
            Assert.Equal(1, mage.PotionsDrunk.CritBonus);
            Assert.Equal(0, player.PotionsDrunk.CritBonus);
        }

        [Theory]
        [InlineData(80, 3, 83)]
        [InlineData(90, 10, 95)]  // Never past 95 from potions
        [InlineData(97, 10, 97)]  // Already past 95 from gear - stays
        [InlineData(80, 0, 80)]
        public void EagleEye_AddsHitChance_NeverPast95(int hitChance, int potions, int expected)
        {
            var record = new StatPotionRecord();
            for (int i = 0; i < potions; i++) record.Add(PotionStat.Accuracy);

            Assert.Equal(expected, record.ApplyAccuracy(hitChance));
        }

        [Fact]
        public void Might_AddsDamage_ToSpellsToo()
        {
            int plain = MageBlastRaw(0);
            int might = MageBlastRaw(10); // +20%

            Assert.InRange(might, (int)System.Math.Floor(plain * 1.2), (int)System.Math.Ceiling(plain * 1.2));
        }

        private static int MageBlastRaw(int mightPotions)
        {
            var calculator = new DamageCalculator(new RNGManager(seed: 42));
            var caster = new Player("TestHero") { Level = 10, EquippedWeapon = ItemDatabase.GetWeapon("iron sword") };
            for (int i = 0; i < mightPotions; i++) caster.PotionsDrunk.Add(PotionStat.Damage);
            return calculator.CalculateSpell(caster, new Goblin(5), caster, SpellEffects.MageBlastMultiplier,
                canMiss: false, canCrit: false).RawDamage;
        }

        // ----- Saving -----

        [Fact]
        public void Save_KeepsTheCounts_ForPlayerAndCompanions_AndPotionsInTheBag()
        {
            var player = PlayerWith(PotionStat.Defense);
            player.PotionsDrunk.Add(PotionStat.Damage);
            player.PotionsDrunk.Add(PotionStat.Damage);
            var mage = new CompanionMage(1);
            mage.PotionsDrunk.Add(PotionStat.Crit);
            var party = new PartyManager();
            party.RecruitedCompanions.Add(mage);
            StatPotions.TryCraft(player, mage, PotionStat.Defense, out _, out _, out _);

            var json = JsonSerializer.Serialize(SaveManager.CreateSaveData(player, party: party));
            var data = JsonSerializer.Deserialize<SaveData>(json);
            var loaded = new Player("Loaded");
            SaveManager.ApplySaveDataToPlayer(data, loaded);
            var loadedMage = SaveManager.LoadCompanions(data).OfType<CompanionMage>().Single();

            Assert.Equal(2, loaded.PotionsDrunk.GetCount(PotionStat.Damage));
            Assert.Equal(1, loadedMage.PotionsDrunk.GetCount(PotionStat.Crit));
            var potion = Assert.Single(loaded.Inventory.Items.OfType<StatPotion>());
            Assert.Equal(PotionStat.Defense, potion.Stat);
            Assert.Equal(nameof(CompanionMage), potion.ForCharacter);
        }

        // ----- Through GameManager -----

        [Fact]
        public void GameManager_CraftsForThePartyOnly_AndDrinksOutsideFights()
        {
            var gameManager = new GameManager();
            gameManager.StartNewGame("TestHero", DifficultyLevel.Normal, Player.GetAvailableAbilities()[0]);
            gameManager.ChangeState(GameState.Playing);
            var player = gameManager.Player;
            player.Gold = 1000;
            foreach (var pair in StatPotions.GetCost(PotionStat.Crit))
            {
                player.Inventory.Pouch.Add(new SpellComponent(pair.Key, pair.Value));
            }

            Assert.Null(gameManager.CraftStatPotion(new CompanionMage(1), PotionStat.Crit, out _)); // Not recruited
            Assert.NotNull(gameManager.LastRefusalReason);

            var potion = gameManager.CraftStatPotion(player, PotionStat.Crit, out _);
            Assert.NotNull(potion);

            Assert.True(gameManager.DrinkStatPotion(potion, out _));
            Assert.Equal(1, player.PotionsDrunk.CritBonus);
        }
    }
}
