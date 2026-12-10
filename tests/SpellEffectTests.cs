using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using GameLogic.Abilities;
using GameLogic.Abilities.EnemyAbilities;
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
    /// The spell effects (Phase 6 step 2, built 2026-12-04 - spell_list.md). The caster gets a
    /// sword with 200 accuracy so every spell aimed at an enemy lands.
    /// </summary>
    public class SpellEffectTests
    {
        // ----- The numbers -----

        [Theory]
        [InlineData(1, 12.5)]
        [InlineData(20, 60)]
        [InlineData(40, 110)]
        public void ABasicHit_Is10Plus2Point5PerLevel(int level, double expected)
        {
            Assert.Equal(expected, SpellEffects.BasicHit(level));
        }

        [Fact]
        public void SpellDamage_RollsWithin20PercentOfItsAverage()
        {
            var rng = new RNGManager(seed: 2);
            for (int i = 0; i < 200; i++)
            {
                int damage = SpellEffects.RollDamage(rng, 20, SpellEffects.FireballMultiplier); // Average 90
                Assert.InRange(damage, 72, 108);
            }
        }

        // ----- Fights -----

        private static (CombatManager combat, Player player, List<EnemyBase> enemies, List<CombatEvent> events) StartFight(
            int enemyCount = 1, List<Entity> companions = null)
        {
            var combat = new CombatManager(new RNGManager(seed: 4));
            var player = new Player("TestHero") { Level = 10, Health = 50000, MaxHealth = 50000 };
            var sword = ItemDatabase.GetWeapon("iron sword");
            sword.Accuracy = 200; // Every spell lands
            player.EquippedWeapon = sword;
            player.SpellCosts.EnsureRolled(DifficultyLevel.Normal, new RNGManager(seed: 1));
            foreach (var type in Enum.GetValues<SpellComponentType>())
            {
                player.Inventory.Pouch.Add(new SpellComponent(type, 20));
            }
            foreach (var spell in Spells.All)
            {
                player.Spells.Learn(spell.Id);
            }

            var enemies = Enumerable.Range(0, enemyCount)
                .Select(_ => (EnemyBase)new Goblin(5) { MaxHealth = 100000, Health = 100000 })
                .ToList();
            // Only companions in the fighting party join a fight
            foreach (var companion in (companions ?? new List<Entity>()).OfType<GameLogic.Entities.NPCs.NPCBase>())
            {
                companion.JoinParty();
            }

            var events = new List<CombatEvent>();
            combat.CombatEventOccurred += e => events.Add(e);
            combat.StartCombat(player, enemies, companions);
            Assert.True(combat.IsWaitingForPlayerAction);
            return (combat, player, enemies, events);
        }

        private static void Cast(CombatManager combat, Player player, SpellId spell, Entity target = null)
        {
            Assert.True(combat.SubmitPlayerAction(CombatAction.CastSpell(player, spell, target)));
        }

        [Fact]
        public void MageBlast_NeverMisses()
        {
            var (combat, player, enemies, events) = StartFight();
            player.EquippedWeapon.Accuracy = 1; // Would miss almost every attack

            Cast(combat, player, SpellId.MageBlast, enemies[0]);

            var landed = events.Single(e => e.Type == CombatEventType.AttackLanded && e.Actor == player);
            Assert.Equal(SpellId.MageBlast, landed.Spell);
            Assert.False(landed.IsCritical);
            Assert.True(enemies[0].Health < 100000);
        }

        [Fact]
        public void Fireball_HitsHarderThanMageBlast()
        {
            var (combat, player, enemies, events) = StartFight();
            player.EquippedWeapon.CritChance = 0;

            Cast(combat, player, SpellId.Fireball, enemies[0]);

            // Level 10: a basic hit is 35, so Fireball rolls 42-63 before the goblin's defense
            var landed = events.Single(e => e.Type == CombatEventType.AttackLanded && e.Actor == player);
            Assert.InRange(landed.Amount, 42 - enemies[0].Defense, 63);
        }

        [Fact]
        public void ASpell_CanMiss()
        {
            var (combat, player, enemies, events) = StartFight();
            player.EquippedWeapon.Accuracy = -100; // Hit chance floors at 1%

            int beforeRubeetles = player.Inventory.Pouch.GetCount(SpellComponentType.Rubeetles);
            int casts = 0;
            while (casts < 10 && !events.Any(e => e.Type == CombatEventType.AttackMissed && e.Actor == player))
            {
                Cast(combat, player, SpellId.Fireball, enemies[0]);
                casts++;
            }

            Assert.Contains(events, e => e.Type == CombatEventType.AttackMissed && e.Actor == player);
            Assert.Equal(beforeRubeetles - 2 * casts, player.Inventory.Pouch.GetCount(SpellComponentType.Rubeetles)); // Still spent
        }

        [Fact]
        public void FrostLance_Slows()
        {
            var (combat, player, enemies, _) = StartFight();
            Cast(combat, player, SpellId.FrostLance, enemies[0]);

            var slow = enemies[0].GetEffect<SlowedEffect>();
            Assert.NotNull(slow);
            Assert.Equal(SpellEffects.FrostLanceSlow, slow.Potency);
        }

        [Fact]
        public void ChainLightning_HitsUpTo3Enemies()
        {
            var (combat, player, enemies, events) = StartFight(enemyCount: 4);
            Cast(combat, player, SpellId.ChainLightning, enemies[2]);

            var struck = events.Where(e => e.Type == CombatEventType.AttackLanded && e.Actor == player).Select(e => e.Target).ToList();
            Assert.Equal(3, struck.Count);
            Assert.Equal(enemies[2], struck[0]); // The chosen enemy first
            Assert.Equal(3, struck.Distinct().Count());
        }

        [Fact]
        public void PoisonCloud_PoisonsEveryEnemy()
        {
            var (combat, player, enemies, _) = StartFight(enemyCount: 3);
            Cast(combat, player, SpellId.PoisonCloud);

            Assert.All(enemies, enemy => Assert.True(enemy.HasEffect<PoisonedEffect>()));
        }

        [Fact]
        public void Mend_Heals25PercentOfMaxHealth()
        {
            var (combat, player, _, events) = StartFight();
            player.Health = 1000;

            Cast(combat, player, SpellId.Mend, player);

            var healed = events.First(e => e.Type == CombatEventType.Healed && e.Target == player);
            Assert.Equal(12500, healed.Amount);
        }

        [Fact]
        public void CombatElixir_BoostsOneAlly()
        {
            var (combat, player, _, _) = StartFight();
            Cast(combat, player, SpellId.CombatElixir, player);

            var elixir = player.GetEffect<CombatElixirEffect>();
            Assert.NotNull(elixir);
            Assert.Equal(1.2, elixir.GetDamageMultiplier(), 3);
            Assert.Equal(0.8, elixir.GetDefenseMultiplier(), 3);
        }

        [Fact]
        public void Purify_RemovesEveryNegativeEffect()
        {
            var (combat, player, _, _) = StartFight();
            player.AddEffect(new HexedEffect(3, 15));
            player.AddEffect(new WeakenedEffect(3, 25));

            Cast(combat, player, SpellId.Purify, player);

            Assert.False(player.HasEffect<HexedEffect>());
            Assert.False(player.HasEffect<WeakenedEffect>());
        }

        [Fact]
        public void Rekindle_RevivesAFallenAllyAt25Percent()
        {
            var mage = new CompanionMage(1) { MaxHealth = 50000, Health = 50000 };
            var (combat, player, _, events) = StartFight(companions: new List<Entity> { mage });
            mage.Health = 0;

            Cast(combat, player, SpellId.Rekindle, mage);

            var revived = events.Single(e => e.Type == CombatEventType.Revived && e.Target == mage);
            Assert.Equal(12500, revived.Amount);
            Assert.True(player.Spells.IsOnCooldown(SpellId.Rekindle));
        }

        [Fact]
        public void Rekindle_OnlyTargetsTheFallen()
        {
            var mage = new CompanionMage(1) { MaxHealth = 50000, Health = 50000 };
            var (combat, player, _, _) = StartFight(companions: new List<Entity> { mage });

            Assert.False(combat.ValidateAction(CombatAction.CastSpell(player, SpellId.Rekindle, mage), out _));
        }

        [Fact]
        public void FortunesFavor_BuffsTheWholeParty()
        {
            var mage = new CompanionMage(1) { MaxHealth = 50000, Health = 50000 };
            var (combat, player, _, _) = StartFight(companions: new List<Entity> { mage });

            Cast(combat, player, SpellId.FortunesFavor);

            Assert.True(player.HasEffect<FortunesFavorEffect>());
            Assert.True(mage.HasEffect<FortunesFavorEffect>());
        }

        [Fact]
        public void IllOmen_HexesWithTheSpellsPenalties()
        {
            var (combat, player, enemies, _) = StartFight();
            Cast(combat, player, SpellId.IllOmen, enemies[0]);

            var hex = enemies[0].GetEffect<HexedEffect>();
            Assert.NotNull(hex);
            Assert.Equal(15, hex.HitPenalty);
            Assert.Equal(10, hex.CritPenalty);
        }

        [Fact]
        public void Doom_DoomsEveryEnemy()
        {
            var (combat, player, enemies, _) = StartFight(enemyCount: 2);
            Cast(combat, player, SpellId.Doom);

            Assert.All(enemies, enemy => Assert.True(enemy.HasEffect<DoomEffect>()));
            Assert.True(player.Spells.IsOnCooldown(SpellId.Doom));
        }

        // ----- The damage calculation -----

        [Fact]
        public void Doom_MakesEveryEnemyAttackRollTwice_KeepingTheWorse()
        {
            // Doomed, a 50% attacker hits about 25% of the time
            var calc = new DamageCalculator(new RNGManager(seed: 6));
            var goblin = new Goblin(5);
            goblin.Accuracy = 50;
            goblin.AddEffect(new DoomEffect(2));
            var player = new Player("Target") { Health = 1000000, MaxHealth = 1000000 };

            int hits = Enumerable.Range(0, 2000).Count(_ => !calc.CalculateAttack(goblin, player, player).Missed);
            Assert.InRange(hits, 400, 600);
        }

        [Fact]
        public void FortunesFavor_AddsHitChance()
        {
            var calc = new DamageCalculator(new RNGManager(seed: 7));
            var player = new Player("Caster") { Level = 10 };
            var sword = ItemDatabase.GetWeapon("iron sword");
            sword.Accuracy = 50;
            player.EquippedWeapon = sword;
            player.AddEffect(new FortunesFavorEffect(3, 50, 0)); // A big bonus, to see it: 100%
            var goblin = new Goblin(5) { MaxHealth = 100000, Health = 100000 };

            Assert.All(Enumerable.Range(0, 200), _ => Assert.False(calc.CalculateSpell(player, goblin, player, 1.0).Missed));
        }

        [Fact]
        public void CombatElixir_CutsDamageTaken()
        {
            var calc = new DamageCalculator(new RNGManager(seed: 8));
            var goblin = new Goblin(5);
            var bare = new Player("Bare") { Health = 1000000, MaxHealth = 1000000 };
            var buffed = new Player("Buffed") { Health = 1000000, MaxHealth = 1000000 };
            buffed.AddEffect(new CombatElixirEffect(3, 20, 20));
            goblin.Accuracy = 1000;

            int bareTotal = Enumerable.Range(0, 500).Sum(_ => calc.CalculateAttack(goblin, bare, bare).FinalDamage);
            int buffedTotal = Enumerable.Range(0, 500).Sum(_ => calc.CalculateAttack(goblin, buffed, buffed).FinalDamage);
            Assert.True(buffedTotal < bareTotal * 0.9);
        }
    }
}
