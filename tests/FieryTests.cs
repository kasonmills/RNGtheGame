using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using GameLogic.Combat;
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
    /// Phase 7 step 5 (built 2026-12-14): companion spellcasting and Fiery's rework - anger, wild
    /// magic, backfires, anger damage, and her choices on auto.
    /// </summary>
    public class FieryTests
    {
        // ----- Who she is -----

        [Fact]
        public void Fiery_KnowsHerFiveSpells_NoPassive_NoUniqueAbility()
        {
            var fiery = new CompanionMage(1);

            Assert.Equal("Fiery", fiery.Name);
            Assert.Equal(
                new[] { SpellId.Fireball, SpellId.FrostLance, SpellId.ChainLightning, SpellId.PoisonCloud, SpellId.MageBlast }.OrderBy(s => s),
                fiery.Spells.Known.OrderBy(s => s));
            Assert.Equal("None", fiery.PassiveBonusDescription);
            Assert.Empty(fiery.GetCombatAbilities());
        }

        [Fact]
        public void TheFightFindsHerSpellbook()
        {
            var fiery = new CompanionMage(1);
            Assert.Same(fiery.Spells, new CombatManager(new RNGManager(seed: 1)).GetSpellBook(fiery));
            Assert.Null(new CombatManager(new RNGManager(seed: 1)).GetSpellBook(new CompanionRisk(1)));
        }

        // ----- Anger -----

        [Fact]
        public void Anger_StaysBetween0And100()
        {
            var fiery = new CompanionMage(1);
            Assert.Equal(0, fiery.ChangeAnger(-10));
            Assert.Equal(100, fiery.ChangeAnger(250));
            Assert.Equal(100, fiery.Anger);
        }

        [Theory]
        [InlineData(0, 0, false, 0.0)]
        [InlineData(50, 25, false, 25.0)]
        [InlineData(75, 37, false, 37.5)]
        [InlineData(76, 38, true, 38.0)]
        [InlineData(100, 50, true, 50.0)]
        public void Anger_SetsWildChance_Backfire_AndDamage(int anger, int wildChance, bool canBackfire, double damagePercent)
        {
            var fiery = new CompanionMage(1);
            fiery.ChangeAnger(anger);

            Assert.Equal(wildChance, fiery.WildMagicChance);
            Assert.Equal(canBackfire, fiery.CanBackfire);
            Assert.Equal(damagePercent, fiery.AngerDamagePercent, 6);
        }

        [Fact]
        public void Anger_AddsSpellDamage_UpTo50Percent()
        {
            int calm = MageBlastRaw(0);
            int furious = MageBlastRaw(100);
            Assert.InRange(furious, (int)Math.Floor(calm * 1.5), (int)Math.Ceiling(calm * 1.5));
        }

        private static int MageBlastRaw(int anger)
        {
            var fiery = new CompanionMage(10);
            fiery.ChangeAnger(anger);
            var calculator = new DamageCalculator(new RNGManager(seed: 42));
            return calculator.CalculateSpell(fiery, new Goblin(5), null, SpellEffects.MageBlastMultiplier, canMiss: false, canCrit: false).RawDamage;
        }

        // ----- In a fight -----

        private static (CombatManager combat, Player player, CompanionMage fiery, List<CombatEvent> events) StartFight(bool directControl, int seed = 4)
        {
            var combat = new CombatManager(new RNGManager(seed: seed));
            var player = new Player("TestHero") { Level = 10, Health = 50000, MaxHealth = 50000 };
            player.SpellCosts.EnsureRolled(DifficultyLevel.Normal, new RNGManager(seed: 1));
            foreach (var type in Enum.GetValues<SpellComponentType>())
            {
                player.Inventory.Pouch.Add(new SpellComponent(type, 99));
            }

            var fiery = new CompanionMage(10) { MaxHealth = 50000, Health = 50000, PlayerControls = directControl };
            fiery.JoinParty();
            var goblin = new Goblin(5) { MaxHealth = 1000000, Health = 1000000 };

            var events = new List<CombatEvent>();
            combat.CombatEventOccurred += e => events.Add(e);
            combat.StartCombat(player, new List<EnemyBase> { goblin }, new List<Entity> { fiery });
            return (combat, player, fiery, events);
        }

        /// <summary>Play turns: the player always Defends; Fiery does whatever fieryAction says (direct control).</summary>
        private static void PlayTurns(CombatManager combat, Player player, CompanionMage fiery, int turns, Func<CombatAction> fieryAction = null)
        {
            for (int i = 0; i < turns && combat.IsWaitingForPlayerAction; i++)
            {
                var action = combat.CurrentActor == fiery && fieryAction != null
                    ? fieryAction()
                    : CombatAction.Defend(combat.CurrentActor);
                Assert.True(combat.SubmitPlayerAction(action));
            }
        }

        [Fact]
        public void Defending_CalmsHerDown()
        {
            var (combat, player, fiery, events) = StartFight(directControl: true);
            fiery.ChangeAnger(80);

            PlayTurns(combat, player, fiery, 6, () => CombatAction.Defend(fiery));

            Assert.True(fiery.Anger < 80);
            Assert.Contains(events, e => e.Type == CombatEventType.AngerChanged && e.Actor == fiery);
        }

        [Fact]
        public void BeingHit_MakesHerAngrier()
        {
            var (combat, player, fiery, events) = StartFight(directControl: true, seed: 11);
            PlayTurns(combat, player, fiery, 40, () => CombatAction.Defend(fiery));

            // Each hit on her is followed straight away by her anger rising (unless already at 100)
            int hits = 0, risesAfterHits = 0;
            for (int i = 0; i < events.Count - 1; i++)
            {
                if (events[i].Type == CombatEventType.AttackLanded && events[i].Target == fiery && events[i].Amount > 0)
                {
                    hits++;
                    if (events[i + 1].Type == CombatEventType.AngerChanged && events[i + 1].Actor == fiery) risesAfterHits++;
                }
            }
            Assert.True(hits > 0, "The goblin never hit her in 40 turns.");
            Assert.True(risesAfterHits > 0);
        }

        [Fact]
        public void Furious_WildMagicHappens()
        {
            var (combat, player, fiery, events) = StartFight(directControl: true, seed: 7);
            var goblin = combat.Enemies.First();

            PlayTurns(combat, player, fiery, 80, () =>
            {
                fiery.ChangeAnger(100); // Keep her at full anger - a 50% wild chance each cast
                return CombatAction.CastSpell(fiery, SpellId.MageBlast, goblin);
            });

            Assert.Contains(events, e => e.Type == CombatEventType.WildMagic && e.Actor == fiery);
            Assert.DoesNotContain(events, e => e.Type == CombatEventType.WildMagic && e.Spell == SpellId.MageBlast); // Always a different spell
        }

        [Fact]
        public void Calm_NoWildMagic()
        {
            var (combat, player, fiery, events) = StartFight(directControl: true, seed: 7);
            var goblin = combat.Enemies.First();

            PlayTurns(combat, player, fiery, 40, () =>
            {
                fiery.ChangeAnger(-100);
                return CombatAction.CastSpell(fiery, SpellId.MageBlast, goblin);
            });

            Assert.DoesNotContain(events, e => e.Type == CombatEventType.WildMagic);
        }

        [Fact]
        public void OnAuto_AboveSeventyFive_SheDefends()
        {
            var (combat, player, fiery, events) = StartFight(directControl: false);
            fiery.ChangeAnger(100);
            int before = events.Count;

            PlayTurns(combat, player, fiery, 3);

            Assert.Contains(events.Skip(before), e => e.Type == CombatEventType.DefendStarted && e.Actor == fiery);
        }

        [Fact]
        public void OnAuto_Calm_SheCastsFromThePouch()
        {
            var (combat, player, fiery, events) = StartFight(directControl: false);
            int before = events.Count;

            PlayTurns(combat, player, fiery, 3);

            Assert.Contains(events.Skip(before), e => e.Type == CombatEventType.SpellCast && e.Actor == fiery);
        }
    }
}
