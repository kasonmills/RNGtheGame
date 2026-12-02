using System.Collections.Generic;
using System.Linq;
using Xunit;
using GameLogic.Abilities;
using GameLogic.Combat;
using GameLogic.Items;
using GameLogic.Systems;
using GameLogic.Entities.Player;
using GameLogic.Entities.Enemies;
using GameLogic.Entities.Enemies.Bosses;
using GameLogic.Entities.Enemies.EnemyTypes;
using GameLogic.Entities.NPCs.Companions;
using Entity = GameLogic.Entities.Entity;

namespace GameLogic.Tests
{
    /// <summary>
    /// Boss #6, the Demon Prince (decided 2026-10-22, built 2026-11-11): every hit puts a random
    /// condition on its target, each equally likely; a 0-damage hit still lands it. His 6 unique
    /// conditions joined the 5 existing ones 2026-12-02 (11 in all).
    /// </summary>
    public class DemonPrinceTests
    {
        private static BossEnemy MakePrince(int level = 21)
        {
            return new BossEnemy(BossStatSheet.DemonPrince, "Demon Prince", "Prince of Chaos", "A test prince.", level)
            {
                Mechanic = new DemonPrinceMechanic()
            };
        }

        [Fact]
        public void Pool_HasElevenConditions()
        {
            var names = DemonPrinceMechanic.ConditionPool.Select(c => c.Name).ToList();

            Assert.Equal(new[]
            {
                "Poisoned", "Burning", "Bleeding", "Grappled", "Pinned",
                "Hexed", "Weakened", "Soul Siphon", "Hellfire", "Possessed", "Polymorph"
            }, names);
        }

        [Fact]
        public void EachCondition_BuildsAnEffectWithItsName()
        {
            foreach (var (name, build) in DemonPrinceMechanic.ConditionPool)
            {
                var effect = build(21);
                Assert.NotNull(effect);
                Assert.Equal(name, effect.Name);
                Assert.True(effect.Duration > 0, name);
            }
        }

        [Theory]
        [InlineData(1, 3, 4)]    // Poison formula 2-4 -> 3 a turn; slow 4
        [InlineData(21, 10, 6)]  // 7-14 -> 10; slow 4 + 2
        [InlineData(45, 19, 8)]  // 13-26 -> 19; slow 4 + 4
        public void Strength_ComesFromHisLevel(int level, int expectedDot, int expectedSlow)
        {
            Assert.Equal(expectedDot, DemonPrinceMechanic.DotDamage(level));
            Assert.Equal(expectedSlow, DemonPrinceMechanic.SlowAmount(level));
        }

        [Fact]
        public void EveryTurnIsAnAttack_WithOneConditionEachEquallyLikely()
        {
            var rng = new RNGManager(seed: 42);
            var prince = MakePrince();
            var target = new Player("TestHero");
            var counts = new Dictionary<string, int>();
            const int attacks = 5000;

            for (int i = 0; i < attacks; i++)
            {
                var action = prince.Mechanic.DecideAction(prince, target, rng, out _);

                Assert.Equal(ActionType.Attack, action.Type);
                Assert.Same(target, action.Target);
                Assert.True(action.EffectEvenWithoutDamage);
                Assert.NotNull(action.AppliesEffect);

                counts.TryGetValue(action.AppliesEffect.Name, out int n);
                counts[action.AppliesEffect.Name] = n + 1;
            }

            Assert.Equal(11, counts.Count);
            foreach (var pair in counts)
            {
                Assert.InRange((double)pair.Value / attacks, 0.065, 0.12); // 1 in 11 each (about 9%)
            }
        }

        #region His unique conditions (2026-12-02)

        private static Player Target(int health = 50000) => new Player("TestHero") { MaxHealth = health, Health = health };

        [Fact]
        public void Hexed_Takes15PointsOffTheHitChance()
        {
            var calculator = new DamageCalculator(new RNGManager(seed: 7));
            var goblin = new Goblin(1) { Accuracy = 100 };
            goblin.AddEffect(new HexedEffect(3, DemonPrinceMechanic.HexHitPenalty));
            var target = Target();

            int hits = Enumerable.Range(0, 3000).Count(_ => !calculator.CalculateAttack(goblin, target).Missed);

            Assert.InRange(hits / 3000.0, 0.81, 0.89); // 85%
        }

        [Fact]
        public void Weakened_CutsDamageBy25Percent()
        {
            var calculator = new DamageCalculator(new RNGManager(seed: 7));
            var goblin = new Goblin(1) { Accuracy = 100, CritChance = 0, MinDamage = 20, MaxDamage = 20 };
            goblin.AddEffect(new WeakenedEffect(3, DemonPrinceMechanic.WeakenPercent));
            var target = Target(); // No armor

            for (int i = 0; i < 50; i++)
            {
                Assert.Equal(15, calculator.CalculateAttack(goblin, target).FinalDamage);
            }
        }

        [Fact]
        public void Hellfire_BlocksEveryHeal_UntilCured()
        {
            var player = Target(100);
            player.Health = 50;
            player.AddEffect(new HellfireEffect(3, 10));

            Assert.False(player.CanBeHealed);
            Assert.Equal(0, player.Heal(30));
            ItemDatabase.GetConsumable("honey drop").UseOn(player);
            Assert.Equal(50, player.Health);

            player.RemoveNegativeEffects(); // An antidote or Iron Will
            Assert.Equal(30, player.Heal(30));
            Assert.Equal(80, player.Health);
        }

        [Fact]
        public void SoulSiphon_HealsHimByWhatItDeals()
        {
            var prince = MakePrince();
            prince.Health = prince.MaxHealth - 100;
            var target = Target();
            var siphon = new SoulSiphonEffect(3, 10, prince);

            siphon.ApplyEffect(target, new RNGManager(seed: 1));

            Assert.Equal(50000 - 10, target.Health);
            Assert.Equal(prince.MaxHealth - 90, prince.Health);
        }

        [Fact]
        public void HisSoulSiphon_ComesFromHim_AndHisPolymorphIsRolledByDifficulty()
        {
            var rng = new RNGManager(seed: 11);
            var prince = MakePrince();
            var target = Target();
            bool sawSiphon = false, sawChicken = false;

            for (int i = 0; i < 2000; i++)
            {
                var effect = prince.Mechanic.DecideAction(prince, target, rng, out _).AppliesEffect;
                if (effect is SoulSiphonEffect siphon)
                {
                    Assert.Same(prince, siphon.Source);
                    sawSiphon = true;
                }
                if (effect is PolymorphEffect chicken)
                {
                    Assert.InRange(chicken.Duration, 1, 2); // Normal until a fight tells him otherwise
                    sawChicken = true;
                }
            }

            Assert.True(sawSiphon);
            Assert.True(sawChicken);
        }

        [Theory]
        [InlineData(DifficultyLevel.Normal, 1, 2)]
        [InlineData(DifficultyLevel.Hard, 2, 3)]
        [InlineData(DifficultyLevel.Difficult, 2, 4)]
        [InlineData(DifficultyLevel.Unfair, 3, 5)]
        public void Polymorph_TimeByDifficulty(DifficultyLevel difficulty, int min, int max)
        {
            Assert.Equal((min, max), PolymorphEffect.GetDurationRange(difficulty));
            var rng = new RNGManager(seed: 5);
            for (int i = 0; i < 100; i++)
            {
                Assert.InRange(PolymorphEffect.Roll(difficulty, rng).Duration, min, max);
            }
        }

        [Fact]
        public void AChicken_PecksWithItsOwnStats_AndHasNoArmor()
        {
            var calculator = new DamageCalculator(new RNGManager(seed: 3));
            var player = Target();
            player.Level = 21;
            player.EquippedWeapon = ItemDatabase.GetWeapon("excalibur");
            player.EquippedArmor = ItemDatabase.GetArmor("dreadnought plate");
            player.AddEffect(new PolymorphEffect(2));

            Assert.Equal(PolymorphEffect.ChickenSpeed, player.GetEffectiveSpeed()); // Plate does nothing

            var dummy = new Goblin(1) { MaxHealth = 100000, Health = 100000, Defense = 0 };
            for (int i = 0; i < 200; i++)
            {
                var hit = calculator.CalculateAttack(player, dummy);
                if (!hit.Missed && !hit.IsCritical) Assert.InRange(hit.RawDamage, 6, 8); // 1-3 + 21/4
            }

            // Hit back, the chicken's armor is 0: a 20 hit isn't cut by the plate
            var goblin = new Goblin(1) { Accuracy = 100, CritChance = 0, MinDamage = 20, MaxDamage = 20 };
            Assert.Equal(20, calculator.CalculateAttack(goblin, player).FinalDamage);
        }

        [Fact]
        public void AChicken_CanOnlyPeckOrDefend()
        {
            var combat = new CombatManager(new RNGManager(seed: 42));
            var player = Target();
            player.EquippedWeapon = ItemDatabase.GetWeapon("rusty sword");
            player.SetAbility(Player.GetAvailableAbilities()[0]);
            var goblin = new Goblin(1) { MaxHealth = 100000, Health = 100000 };
            combat.StartCombat(player, new List<EnemyBase> { goblin });
            Assert.True(combat.IsWaitingForPlayerAction);

            player.AddEffect(new PolymorphEffect(2));

            Assert.True(combat.ValidateAction(CombatAction.Attack(player, goblin), out _));
            Assert.True(combat.ValidateAction(CombatAction.Defend(player), out _));
            Assert.False(combat.ValidateAction(CombatAction.Flee(player), out string reason));
            Assert.Contains("chicken", reason);
        }

        [Fact]
        public void Possessed_TakesOverTheNextTurn_ToAttackAnAlly()
        {
            var combat = new CombatManager(new RNGManager(seed: 42));
            var player = Target();
            player.EquippedWeapon = ItemDatabase.GetWeapon("rusty sword");
            var risk = new CompanionRisk(1) { MaxHealth = 50000, Health = 50000 };
            risk.JoinParty();
            var goblin = new Goblin(1) { MaxHealth = 100000, Health = 100000 };
            var events = new List<CombatEvent>();
            combat.CombatEventOccurred += e => events.Add(e);

            combat.StartCombat(player, new List<EnemyBase> { goblin }, new List<Entity> { risk });
            for (int i = 0; i < 20 && !combat.IsWaitingForPlayerAction; i++) { }
            Assert.True(combat.IsWaitingForPlayerAction);

            player.AddEffect(new PossessedEffect());
            combat.SubmitPlayerAction(CombatAction.Defend(player)); // This turn is still the player's

            // By the next time the player is asked, their possessed turn has gone at Risk
            Assert.True(combat.IsWaitingForPlayerAction);
            Assert.False(player.HasEffect<PossessedEffect>());
            Assert.Contains(events, e => e.Actor == player && e.Target == risk
                && (e.Type == CombatEventType.AttackLanded || e.Type == CombatEventType.AttackMissed
                    || e.Type == CombatEventType.AttackBlocked || e.Type == CombatEventType.AttackEvaded));
        }

        [Fact]
        public void TheImp_CanHexOrWeaken_AsWellAsBurn()
        {
            var imp = new Imp(10);
            var rng = new RNGManager(seed: 9);
            bool burn = false, hex = false, weak = false;

            for (int i = 0; i < 2000; i++)
            {
                switch (imp.RollOnHitEffect(rng))
                {
                    case BurnEffect: burn = true; break;
                    case HexedEffect h: Assert.Equal(10, h.HitPenalty); Assert.Equal(2, h.Duration); hex = true; break;
                    case WeakenedEffect w: Assert.Equal(15, w.DamagePercent); Assert.Equal(2, w.Duration); weak = true; break;
                }
            }

            Assert.True(burn && hex && weak);
        }

        #endregion

        [Fact]
        public void TheDemonPrinceIsBossSix_TheFifthEntry()
        {
            var bosses = BossDefinitions.GetAllBosses();

            // Skarn, Monk, Centipede, the Cyclops Brothers (one entry), the Demon Prince
            Assert.Equal(BossStatSheet.DemonPrince, bosses[4].BossId);
            Assert.IsType<DemonPrinceMechanic>(bosses[4].Mechanic);
        }
    }
}
