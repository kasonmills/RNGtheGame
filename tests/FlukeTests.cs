using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Xunit;
using GameLogic.Combat;
using GameLogic.Data;
using GameLogic.Entities;
using GameLogic.Entities.Enemies;
using GameLogic.Entities.Enemies.EnemyTypes;
using GameLogic.Entities.NPCs.Companions;
using GameLogic.Entities.Player;
using GameLogic.Items;
using GameLogic.Magic;
using GameLogic.Systems;

namespace GameLogic.Tests
{
    /// <summary>
    /// Phase 7 step 6 (built 2026-12-15): Fluke - the Lucky Aura, his luck spells, the 50/50
    /// fizzle-or-backfire on any other spell, and his simple auto.
    /// </summary>
    public class FlukeTests
    {
        // ----- Who he is -----

        [Fact]
        public void Fluke_KnowsTheLuckSpellsAndMageBlast()
        {
            var fluke = new CompanionFluke(1);

            Assert.Equal("Fluke", fluke.Name);
            Assert.Equal(
                new[] { SpellId.FortunesFavor, SpellId.IllOmen, SpellId.Doom, SpellId.MageBlast }.OrderBy(s => s),
                fluke.Spells.Known.OrderBy(s => s));
            Assert.Equal(EnemyTargetPattern.Random, fluke.Targeting);
            Assert.False(fluke.CastsOnAuto);
            Assert.Contains("Lucky Aura", fluke.PassiveBonusDescription);
            Assert.NotNull(fluke.EquippedWeapon);
        }

        [Theory]
        [InlineData(1, 10)]
        [InlineData(20, 19)]
        [InlineData(40, 30)]
        public void LuckyAura_Grows10To30WithHisLevel(int level, int chance)
        {
            Assert.Equal(chance, new CompanionFluke(level).LuckyAuraChance);
        }

        [Theory]
        [InlineData(SpellId.FortunesFavor, true)]
        [InlineData(SpellId.IllOmen, true)]
        [InlineData(SpellId.Doom, true)]
        [InlineData(SpellId.MageBlast, true)]
        [InlineData(SpellId.Fireball, false)]
        [InlineData(SpellId.Mend, false)]
        public void OnlyLuckSpellsAndMageBlast_CastCleanly(SpellId spell, bool clean)
        {
            Assert.Equal(clean, CompanionFluke.CastsCleanly(Spells.Get(spell)));
        }

        // ----- The aura in the damage calculator -----

        [Fact]
        public void GoodLuck_MakesPartyAttacksBetter()
        {
            Assert.True(TotalDamage(goodLuck: 100) > TotalDamage(goodLuck: 0));
        }

        private static int TotalDamage(int goodLuck)
        {
            var calculator = new DamageCalculator(new RNGManager(seed: 3)) { PartyGoodLuckSource = () => goodLuck };
            var attacker = new CompanionRisk(10);
            int total = 0;
            for (int i = 0; i < 2000; i++)
            {
                var result = calculator.CalculateAttack(attacker, new Goblin(5) { MaxHealth = 1000000, Health = 1000000 });
                if (!result.Missed) total += result.FinalDamage;
            }
            return total;
        }

        [Fact]
        public void GoodLuck_NeverHelpsEnemies()
        {
            // Same seed, same attacks - an enemy's rolls don't change with the aura on
            Assert.Equal(EnemyDamage(goodLuck: 0), EnemyDamage(goodLuck: 100));
        }

        private static List<int> EnemyDamage(int goodLuck)
        {
            var calculator = new DamageCalculator(new RNGManager(seed: 5)) { PartyGoodLuckSource = () => goodLuck };
            var goblin = new Goblin(5);
            var target = new CompanionRisk(10) { MaxHealth = 1000000, Health = 1000000 };
            return Enumerable.Range(0, 200).Select(_ => calculator.CalculateAttack(goblin, target).FinalDamage).ToList();
        }

        // ----- In a fight -----

        private static (CombatManager combat, Player player, CompanionFluke fluke, List<CombatEvent> events) StartFight(
            bool directControl, int flukeLevel = 1, int seed = 4, bool withFluke = true)
        {
            var combat = new CombatManager(new RNGManager(seed: seed));
            var player = new Player("TestHero") { Level = 10, Health = 50000, MaxHealth = 50000 };
            player.SpellCosts.EnsureRolled(DifficultyLevel.Normal, new RNGManager(seed: 1));
            foreach (var type in Enum.GetValues<SpellComponentType>())
            {
                player.Inventory.Pouch.Add(new SpellComponent(type, 99));
            }

            var fluke = new CompanionFluke(flukeLevel) { MaxHealth = 50000, Health = 50000, PlayerControls = directControl };
            fluke.JoinParty();
            var goblin = new Goblin(5) { MaxHealth = 1000000, Health = 1000000 };

            var events = new List<CombatEvent>();
            combat.CombatEventOccurred += e => events.Add(e);
            combat.StartCombat(player, new List<EnemyBase> { goblin },
                withFluke ? new List<Entity> { fluke } : new List<Entity>());
            return (combat, player, fluke, events);
        }

        /// <summary>Play turns: the player always Defends; Fluke does whatever flukeAction says (direct control).</summary>
        private static void PlayTurns(CombatManager combat, CompanionFluke fluke, int turns, Func<CombatAction> flukeAction = null)
        {
            for (int i = 0; i < turns && combat.IsWaitingForPlayerAction; i++)
            {
                var action = combat.CurrentActor == fluke && flukeAction != null
                    ? flukeAction()
                    : CombatAction.Defend(combat.CurrentActor);
                Assert.True(combat.SubmitPlayerAction(action));
            }
        }

        [Fact]
        public void TheAura_WorksWhileHeStands()
        {
            var (combat, _, fluke, _) = StartFight(directControl: true, flukeLevel: 40);
            Assert.Equal(30, combat.GetLuckyAuraChance());

            fluke.Health = 0; // Down - the aura goes with him
            Assert.Equal(0, combat.GetLuckyAuraChance());
        }

        [Fact]
        public void NoFluke_NoAura()
        {
            var (combat, _, _, _) = StartFight(directControl: true, withFluke: false);
            Assert.Equal(0, combat.GetLuckyAuraChance());
        }

        [Fact]
        public void FortunesFavor_LandsOnTheWholeParty()
        {
            var (combat, player, fluke, events) = StartFight(directControl: true);

            for (int i = 0; i < 4 && combat.IsWaitingForPlayerAction && !player.HasEffect<FortunesFavorEffect>(); i++)
            {
                var action = combat.CurrentActor == fluke
                    ? CombatAction.CastSpell(fluke, SpellId.FortunesFavor, fluke)
                    : CombatAction.Defend(combat.CurrentActor);
                Assert.True(combat.SubmitPlayerAction(action));
            }

            Assert.Contains(events, e => e.Type == CombatEventType.SpellCast && e.Actor == fluke && e.Spell == SpellId.FortunesFavor);
            Assert.True(player.HasEffect<FortunesFavorEffect>());
            Assert.DoesNotContain(events, e => e.Type == CombatEventType.SpellFumbled);
        }

        [Fact]
        public void AnyOtherSpell_FizzlesOrBackfires_NeverReachesTheEnemy()
        {
            var (combat, _, fluke, events) = StartFight(directControl: true, seed: 9);
            fluke.Spells.Learn(SpellId.Fireball); // Not one of his - he'd only have it if taught somehow
            var goblin = combat.Enemies.First();
            int goblinHealth = goblin.Health;

            PlayTurns(combat, fluke, 60, () => CombatAction.CastSpell(fluke, SpellId.Fireball, goblin));

            var fumbles = events.Where(e => e.Type == CombatEventType.SpellFumbled && e.Actor == fluke).ToList();
            int casts = events.Count(e => e.Type == CombatEventType.SpellCast && e.Actor == fluke);
            Assert.True(casts >= 10, $"Only {casts} casts.");
            Assert.Equal(casts, fumbles.Count); // Every one is a gamble
            Assert.Contains(fumbles, e => e.Amount == 0); // Some fizzle
            Assert.Contains(fumbles, e => e.Amount == 1); // Some backfire
            Assert.Equal(goblinHealth, goblin.Health);    // None hit the goblin
        }

        [Fact]
        public void OnAuto_HeAttacks_NeverCasts()
        {
            var (combat, _, fluke, events) = StartFight(directControl: false);

            PlayTurns(combat, fluke, 10);

            Assert.DoesNotContain(events, e => e.Type == CombatEventType.SpellCast && e.Actor == fluke);
            Assert.Contains(events, e => (e.Type == CombatEventType.AttackLanded || e.Type == CombatEventType.AttackMissed) && e.Actor == fluke);
        }

        // ----- Saves -----

        [Fact]
        public void Save_BringsHimBack()
        {
            var player = new Player("TestHero");
            var party = new PartyManager();
            party.RecruitCompanion(player, new CompanionFluke());

            var json = JsonSerializer.Serialize(SaveManager.CreateSaveData(player, party: party));
            var loaded = SaveManager.LoadCompanions(JsonSerializer.Deserialize<SaveData>(json));

            Assert.Single(loaded.OfType<CompanionFluke>());
        }
    }
}
