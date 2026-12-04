using System.Collections.Generic;
using System.Linq;
using Xunit;
using GameLogic.Combat;
using GameLogic.Items;
using GameLogic.Magic;
using GameLogic.Systems;
using GameLogic.Entities.Player;
using GameLogic.Entities.Enemies;
using GameLogic.Entities.Enemies.EnemyTypes;

namespace GameLogic.Tests
{
    /// <summary>
    /// The spell core (Phase 6 step 1, built 2026-12-04): the spell list, what spells cost (by
    /// rarity, plus the save's difficulty extra), spellbooks and cooldowns, saving, and casting in
    /// a fight - checking, paying and the 4th-slot pick. The effects are step 2.
    /// </summary>
    public class SpellCoreTests
    {
        // ----- The spell list -----

        [Fact]
        public void TheSpellList_Has11SpellsPlusMageBlast()
        {
            Assert.Equal(12, Spells.All.Count());
            Assert.False(Spells.Get(SpellId.MageBlast).NeedsComponents);
        }

        [Fact]
        public void EverySpell_Has3UniqueComponents_SharedWithNoOtherSpell()
        {
            var used = new List<SpellComponentType>();
            foreach (var spell in Spells.All.Where(s => s.NeedsComponents))
            {
                Assert.Equal(3, spell.Components.Distinct().Count());
                used.AddRange(spell.Components);
            }
            Assert.Equal(used.Count, used.Distinct().Count());
        }

        [Fact]
        public void OnlyTheBigSpells_HaveCooldowns()
        {
            var withCooldowns = Spells.All.Where(s => s.Cooldown > 0).Select(s => s.Id).ToHashSet();
            Assert.Equal(new HashSet<SpellId> { SpellId.ChainLightning, SpellId.PoisonCloud, SpellId.Rekindle, SpellId.Doom }, withCooldowns);
            Assert.Equal(4, Spells.Get(SpellId.Doom).Cooldown);
            Assert.Equal(5, Spells.Get(SpellId.Rekindle).Cooldown);
        }

        [Theory]
        [InlineData("Fireball", SpellId.Fireball)]
        [InlineData("FortunesFavor", SpellId.FortunesFavor)]
        [InlineData("Fortune's Favor", SpellId.FortunesFavor)]
        [InlineData("chain lightning", SpellId.ChainLightning)]
        public void Spells_AreFoundByTheirSavedNames(string name, SpellId expected)
        {
            Assert.Equal(expected, Spells.FindByName(name));
        }

        // ----- Costs -----

        [Fact]
        public void OnNormal_AmountsGoByRarity()
        {
            var costs = new SpellCosts();
            costs.EnsureRolled(DifficultyLevel.Normal, new RNGManager(seed: 1));

            var fireball = costs.GetCost(SpellId.Fireball);
            Assert.Equal(2, fireball.Single(l => l.Component == SpellComponentType.Rubeetles).Amount);   // Uncommon bug
            Assert.Equal(3, fireball.Single(l => l.Component == SpellComponentType.Kellycones).Amount);  // Common herb
            Assert.Equal(3, fireball.Single(l => l.Component == SpellComponentType.Roseberries).Amount); // Common berry

            var chain = costs.GetCost(SpellId.ChainLightning);
            Assert.Equal(2, chain.Single(l => l.Group == SpellComponentGroup.Bugs).Amount);             // Any bug x2
            Assert.Equal(1, costs.GetCost(SpellId.Doom).Single(l => l.Component == SpellComponentType.NegativityCrystal).Amount);
            Assert.Empty(costs.GetCost(SpellId.MageBlast));
        }

        [Theory]
        [InlineData(DifficultyLevel.Normal, 0, 0, 0)]
        [InlineData(DifficultyLevel.Hard, 0, 1, 0)]
        [InlineData(DifficultyLevel.Difficult, 1, 2, 0)]
        [InlineData(DifficultyLevel.Unfair, 2, 3, 1)]
        public void TheDifficultyExtra_StaysInItsRange(DifficultyLevel difficulty, int min, int max, int rareExtra)
        {
            for (int seed = 0; seed < 20; seed++)
            {
                var costs = new SpellCosts();
                costs.EnsureRolled(difficulty, new RNGManager(seed));
                foreach (var spell in Spells.All.Where(s => s.NeedsComponents))
                {
                    for (int slot = 0; slot < 3; slot++)
                    {
                        int extra = costs.GetExtra(spell.Id, slot);
                        if (SpellComponent.GetRarity(spell.Components[slot]) == ItemRarity.Rare)
                            Assert.Equal(rareExtra, extra);
                        else
                            Assert.InRange(extra, min, max);
                    }
                }
            }
        }

        [Fact]
        public void Costs_AreRolledOncePerDifficulty()
        {
            var costs = new SpellCosts();
            var rng = new RNGManager(seed: 3);
            costs.EnsureRolled(DifficultyLevel.Unfair, rng);
            var first = costs.ToSave();

            costs.EnsureRolled(DifficultyLevel.Unfair, rng); // Same difficulty - nothing changes
            Assert.Equal(first, costs.ToSave());

            costs.EnsureRolled(DifficultyLevel.Normal, rng); // Another difficulty - rolled again
            Assert.Equal(DifficultyLevel.Normal, costs.RolledFor);
            Assert.Empty(costs.ToSave()); // Normal has no extras
        }

        [Fact]
        public void PotionAmounts_AreOneMoreThanSpells()
        {
            Assert.Equal(4, SpellCosts.PotionAmount(ItemRarity.Common));
            Assert.Equal(3, SpellCosts.PotionAmount(ItemRarity.Uncommon));
            Assert.Equal(2, SpellCosts.PotionAmount(ItemRarity.Rare));
        }

        [Fact]
        public void Costs_SurviveASave()
        {
            var costs = new SpellCosts();
            costs.EnsureRolled(DifficultyLevel.Difficult, new RNGManager(seed: 9));

            var loaded = new SpellCosts();
            loaded.Restore(costs.RolledFor, costs.ToSave());

            Assert.Equal(DifficultyLevel.Difficult, loaded.RolledFor);
            foreach (var spell in Spells.All)
            {
                Assert.Equal(costs.GetCost(spell.Id).Select(l => l.Amount), loaded.GetCost(spell.Id).Select(l => l.Amount));
            }
        }

        // ----- Spellbooks -----

        [Fact]
        public void ASpellbook_LearnsOnce_AndSurvivesASave()
        {
            var book = new SpellBook();
            Assert.True(book.Learn(SpellId.Fireball));
            Assert.False(book.Learn(SpellId.Fireball));
            book.Learn(SpellId.Mend);

            var loaded = new SpellBook();
            loaded.Restore(book.ToSave());
            Assert.Equal(new[] { SpellId.Fireball, SpellId.Mend }, loaded.Known);
        }

        [Fact]
        public void ACooldown_BlocksThatManyOfTheCastersTurns()
        {
            var book = new SpellBook();
            book.Learn(SpellId.ChainLightning);

            book.StartCooldown(SpellId.ChainLightning); // Cast on this turn
            book.TickAtTurnEnd();                         // Wasn't running at turn start - no tick
            Assert.Equal(2, book.GetCooldown(SpellId.ChainLightning));

            for (int turn = 0; turn < 2; turn++)
            {
                Assert.True(book.IsOnCooldown(SpellId.ChainLightning));
                book.MarkTurnStart();
                book.TickAtTurnEnd();
            }
            Assert.False(book.IsOnCooldown(SpellId.ChainLightning));
        }

        // ----- Casting in a fight -----

        private static (CombatManager combat, Player player, Goblin goblin) StartFight(FightRules rules = null)
        {
            var combat = new CombatManager(new RNGManager(seed: 4));
            var player = new Player("TestHero") { Level = 10, Health = 50000, MaxHealth = 50000 };
            player.SpellCosts.EnsureRolled(DifficultyLevel.Normal, new RNGManager(seed: 1));
            var goblin = new Goblin(5) { MaxHealth = 100000, Health = 100000 };
            combat.StartCombat(player, new List<EnemyBase> { goblin }, rules: rules);
            return (combat, player, goblin);
        }

        private static void Give(Player player, SpellComponentType type, int amount) =>
            player.Inventory.Pouch.Add(new SpellComponent(type, amount));

        [Fact]
        public void ASpellNotKnown_CantBeCast()
        {
            var (combat, player, goblin) = StartFight();

            Assert.False(combat.ValidateAction(CombatAction.CastSpell(player, SpellId.Fireball, goblin), out string reason));
            Assert.Contains("doesn't know", reason);
        }

        [Fact]
        public void WithoutTheComponents_TheMenuSaysWhatsMissing()
        {
            var (combat, player, goblin) = StartFight();
            player.Spells.Learn(SpellId.Fireball);
            Give(player, SpellComponentType.Rubeetles, 1);

            var missing = combat.GetMissingComponents(SpellId.Fireball);
            Assert.Contains("2 Rubeetles (have 1)", missing);
            Assert.Equal(3, missing.Count);
            Assert.False(combat.CanCastSpell(player, SpellId.Fireball, out _));
        }

        [Fact]
        public void Casting_SpendsTheComponents()
        {
            var (combat, player, goblin) = StartFight();
            player.Spells.Learn(SpellId.Fireball);
            Give(player, SpellComponentType.Rubeetles, 5);
            Give(player, SpellComponentType.Kellycones, 5);
            Give(player, SpellComponentType.Roseberries, 5);

            Assert.True(combat.IsWaitingForPlayerAction);
            combat.SubmitPlayerAction(CombatAction.CastSpell(player, SpellId.Fireball, goblin));

            var pouch = player.Inventory.Pouch;
            Assert.Equal(3, pouch.GetCount(SpellComponentType.Rubeetles));
            Assert.Equal(2, pouch.GetCount(SpellComponentType.Kellycones));
            Assert.Equal(2, pouch.GetCount(SpellComponentType.Roseberries));
        }

        [Fact]
        public void TheFourthSlot_SpendsThePick_OrTheOneThePartyHasMostOf()
        {
            var (combat, player, goblin) = StartFight();
            player.Spells.Learn(SpellId.ChainLightning);
            Give(player, SpellComponentType.Amberbees, 2);
            Give(player, SpellComponentType.Crystacricket, 2);
            Give(player, SpellComponentType.Draviteflies, 2);
            Give(player, SpellComponentType.Rubeetles, 2);
            Give(player, SpellComponentType.Sapphider, 6);

            var options = combat.GetSpellGroupOptions(SpellId.ChainLightning);
            Assert.Contains(SpellComponentType.Rubeetles, options);
            Assert.Contains(SpellComponentType.Sapphider, options);
            Assert.DoesNotContain(SpellComponentType.Amberbees, options); // All 2 go to its own slot

            combat.SubmitPlayerAction(CombatAction.CastSpell(player, SpellId.ChainLightning, goblin, SpellComponentType.Rubeetles));
            Assert.Equal(0, player.Inventory.Pouch.GetCount(SpellComponentType.Rubeetles));
            Assert.Equal(6, player.Inventory.Pouch.GetCount(SpellComponentType.Sapphider));
        }

        [Fact]
        public void ABigSpell_GoesOnCooldown()
        {
            var (combat, player, goblin) = StartFight();
            player.Spells.Learn(SpellId.ChainLightning);
            foreach (var type in new[] { SpellComponentType.Amberbees, SpellComponentType.Crystacricket, SpellComponentType.Draviteflies, SpellComponentType.Rubeetles })
            {
                Give(player, type, 20);
            }

            combat.SubmitPlayerAction(CombatAction.CastSpell(player, SpellId.ChainLightning, goblin));
            Assert.True(player.Spells.IsOnCooldown(SpellId.ChainLightning));

            Assert.False(combat.CanCastSpell(player, SpellId.ChainLightning, out string reason));
            Assert.Contains("cooldown", reason);
        }

        [Fact]
        public void InTheArmyCamp_SpellsAreFree()
        {
            var (combat, player, goblin) = StartFight(FightRules.ArmyCampWave);
            player.Spells.Learn(SpellId.Fireball);

            Assert.Empty(combat.GetSpellCost(SpellId.Fireball));
            Assert.True(combat.CanCastSpell(player, SpellId.Fireball, out _));
        }
    }
}
