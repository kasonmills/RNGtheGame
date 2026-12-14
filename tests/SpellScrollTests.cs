using System.Linq;
using System.Text.Json;
using Xunit;
using GameLogic.Core;
using GameLogic.Data;
using GameLogic.Entities.NPCs;
using GameLogic.Entities.Player;
using GameLogic.Items;
using GameLogic.Magic;
using GameLogic.Systems;

namespace GameLogic.Tests
{
    /// <summary>
    /// Learning spells: scrolls and town spell NPCs (Phase 6 step 4, built 2026-12-14).
    /// </summary>
    public class SpellScrollTests
    {
        private static Player NewPlayer(int gold = 0) => new Player("TestHero") { Gold = gold };

        private static void LearnAllBut(Player player, params SpellId[] keepUnknown)
        {
            foreach (var id in SpellOffers.ScrollSpells.Where(id => !keepUnknown.Contains(id)))
            {
                player.Spells.Learn(id);
            }
        }

        // ----- The offer -----

        [Fact]
        public void Offer_IsThreeDifferentUnknownSpells_NeverMageBlast()
        {
            var player = NewPlayer();
            var offer = player.SpellOffers.GetOrRoll("town_a", player, new RNGManager(seed: 3));

            Assert.Equal(3, offer.Offered.Count);
            Assert.Equal(3, offer.Offered.Distinct().Count());
            Assert.DoesNotContain(SpellId.MageBlast, offer.Offered);
            Assert.Contains(offer.Pick, offer.Offered);
            Assert.False(offer.Claimed);
        }

        [Fact]
        public void Offer_IsRolledOnce_AndKeptPerNpc()
        {
            var player = NewPlayer();
            var first = player.SpellOffers.GetOrRoll("town_a", player, new RNGManager(seed: 3));
            var again = player.SpellOffers.GetOrRoll("town_a", player, new RNGManager(seed: 99));

            Assert.Same(first, again);
            Assert.NotNull(player.SpellOffers.GetOrRoll("town_b", player, new RNGManager(seed: 5)));
            Assert.Same(first, player.SpellOffers.Get("town_a"));
        }

        [Fact]
        public void Offer_SkipsKnownSpells_AndScrollsAlreadyCarried()
        {
            var player = NewPlayer();
            LearnAllBut(player, SpellId.Doom, SpellId.Mend);
            player.Inventory.AddItem(new SpellScroll(SpellId.Mend));

            var offer = player.SpellOffers.GetOrRoll("town_a", player, new RNGManager(seed: 3));

            Assert.Equal(new[] { SpellId.Doom }, offer.Offered);
            Assert.Equal(SpellId.Doom, offer.Pick);
        }

        [Fact]
        public void Offer_NothingLeftToLearn_IsNull()
        {
            var player = NewPlayer();
            LearnAllBut(player);

            Assert.Null(player.SpellOffers.GetOrRoll("town_a", player, new RNGManager(seed: 3)));
        }

        [Fact]
        public void Offer_IsRolledAgain_IfItsPickWasLearnedSomeOtherWay()
        {
            var player = NewPlayer();
            var first = player.SpellOffers.GetOrRoll("town_a", player, new RNGManager(seed: 3));
            player.Spells.Learn(first.Pick);

            var second = player.SpellOffers.GetOrRoll("town_a", player, new RNGManager(seed: 3));

            Assert.NotSame(first, second);
            Assert.DoesNotContain(first.Pick, second.Offered);
        }

        [Fact]
        public void ScrollPrice_Is100_Plus100PerSpellKnown_MageBlastNotCounted()
        {
            var player = NewPlayer();
            Assert.Equal(100, SpellOffers.GetScrollPrice(player));

            player.Spells.Learn(SpellId.MageBlast);
            player.Spells.Learn(SpellId.Fireball);
            player.Spells.Learn(SpellId.Mend);
            Assert.Equal(300, SpellOffers.GetScrollPrice(player));
        }

        // ----- The NPC -----

        [Fact]
        public void SellingNpc_WithoutEnoughGold_GivesNothing()
        {
            var player = NewPlayer(gold: 99);
            var teacher = new SpellTeacher("town_a", "Old Wizard", sellsScroll: true);

            Assert.False(teacher.TryGiveScroll(player, new RNGManager(seed: 3), out var scroll, out _, out string message));

            Assert.Null(scroll);
            Assert.Contains("100", message);
            Assert.Equal(99, player.Gold);
            Assert.Empty(player.Inventory.Items);
            Assert.False(player.SpellOffers.Get("town_a").Claimed);
        }

        [Fact]
        public void SellingNpc_TakesTheGold_AndHandsOverThePick_Once()
        {
            var player = NewPlayer(gold: 500);
            var teacher = new SpellTeacher("town_a", "Old Wizard", sellsScroll: true);
            var rng = new RNGManager(seed: 3);

            Assert.True(teacher.TryGiveScroll(player, rng, out var scroll, out int paid, out _));

            Assert.Equal(100, paid);
            Assert.Equal(400, player.Gold);
            Assert.Equal(player.SpellOffers.Get("town_a").Pick, scroll.Spell);
            Assert.Contains(scroll, player.Inventory.Items);
            Assert.True(player.SpellOffers.Get("town_a").Claimed);

            Assert.False(teacher.TryGiveScroll(player, rng, out _, out _, out _)); // One scroll per NPC
            Assert.Equal(400, player.Gold);
        }

        [Fact]
        public void GivingNpc_IsFree()
        {
            var player = NewPlayer(gold: 0);
            var teacher = new SpellTeacher("town_a", "Kind Hermit", sellsScroll: false);

            Assert.Equal(0, teacher.GetPrice(player));
            Assert.True(teacher.TryGiveScroll(player, new RNGManager(seed: 3), out var scroll, out int paid, out _));
            Assert.Equal(0, paid);
            Assert.NotNull(scroll);
        }

        [Fact]
        public void FullBag_GivesNothing_AndTakesNoGold()
        {
            var player = NewPlayer(gold: 500);
            player.Inventory.MaxCapacity = 0;
            var teacher = new SpellTeacher("town_a", "Old Wizard", sellsScroll: true);

            Assert.False(teacher.TryGiveScroll(player, new RNGManager(seed: 3), out _, out _, out _));

            Assert.Equal(500, player.Gold);
            Assert.False(player.SpellOffers.Get("town_a").Claimed);
        }

        // ----- Reading -----

        [Fact]
        public void ReadingAScroll_TeachesTheSpell_AndUsesItUp()
        {
            var player = NewPlayer();
            var scroll = new SpellScroll(SpellId.Fireball);
            player.Inventory.AddItem(scroll);

            Assert.True(player.LearnFromScroll(scroll, out _));

            Assert.True(player.Spells.Knows(SpellId.Fireball));
            Assert.DoesNotContain(scroll, player.Inventory.Items);
        }

        [Fact]
        public void ReadingAScroll_ForAKnownSpell_IsRefused_AndKeepsTheScroll()
        {
            var player = NewPlayer();
            player.Spells.Learn(SpellId.Fireball);
            var scroll = new SpellScroll(SpellId.Fireball);
            player.Inventory.AddItem(scroll);

            Assert.False(player.LearnFromScroll(scroll, out string message));

            Assert.Contains("already know", message);
            Assert.Contains(scroll, player.Inventory.Items);
        }

        [Fact]
        public void Scrolls_CantBeSold_OrStacked()
        {
            var scroll = new SpellScroll(SpellId.Doom);
            Assert.Equal("Scroll of Doom", scroll.Name);
            Assert.Equal(ItemCategory.Scroll, scroll.Category);
            Assert.False(scroll.IsSellable);
            Assert.False(scroll.IsStackable);
        }

        // ----- Saving -----

        [Fact]
        public void Save_KeepsTheOffers_AndScrollsInTheBag()
        {
            var player = NewPlayer(gold: 500);
            var teacher = new SpellTeacher("town_a", "Old Wizard", sellsScroll: true);
            teacher.TryGiveScroll(player, new RNGManager(seed: 3), out var scroll, out _, out _);
            var unclaimed = player.SpellOffers.GetOrRoll("town_b", player, new RNGManager(seed: 5));

            var json = JsonSerializer.Serialize(SaveManager.CreateSaveData(player));
            var loaded = NewPlayer();
            SaveManager.ApplySaveDataToPlayer(JsonSerializer.Deserialize<SaveData>(json), loaded);

            var loadedScroll = Assert.Single(loaded.Inventory.Items.OfType<SpellScroll>());
            Assert.Equal(scroll.Spell, loadedScroll.Spell);

            Assert.True(loaded.SpellOffers.Get("town_a").Claimed);
            var loadedOffer = loaded.SpellOffers.Get("town_b");
            Assert.Equal(unclaimed.Offered, loadedOffer.Offered);
            Assert.Equal(unclaimed.Pick, loadedOffer.Pick);
            Assert.False(loadedOffer.Claimed);
        }

        // ----- Through GameManager -----

        [Fact]
        public void GameManager_OpenTakeReadClose()
        {
            var gameManager = new GameManager();
            gameManager.StartNewGame("TestHero", DifficultyLevel.Normal, Player.GetAvailableAbilities()[0]);
            gameManager.ChangeState(GameState.Playing);
            var teacher = new SpellTeacher("town_a", "Kind Hermit", sellsScroll: false);

            Assert.True(gameManager.OpenSpellTeacher(teacher));
            Assert.Equal(GameState.SpellTeacher, gameManager.CurrentState);

            var offer = gameManager.GetSpellOffer();
            Assert.NotNull(offer);
            Assert.Equal(0, gameManager.GetScrollPrice());

            var scroll = gameManager.TakeScrollFromTeacher(out _);
            Assert.NotNull(scroll);
            Assert.Equal(offer.Pick, scroll.Spell);
            Assert.Null(gameManager.TakeScrollFromTeacher(out _)); // Already given
            Assert.NotNull(gameManager.LastRefusalReason);

            Assert.True(gameManager.ReadScroll(scroll, out _));
            Assert.True(gameManager.Player.Spells.Knows(offer.Pick));

            Assert.True(gameManager.CloseSpellTeacher());
            Assert.Equal(GameState.Playing, gameManager.CurrentState);
            Assert.Null(gameManager.CurrentSpellTeacher);
        }
    }
}
