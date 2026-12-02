using System;
using GameLogic.Entities;
using GameLogic.Systems;

namespace GameLogic.Abilities
{
    // The Demon Prince's 6 unique conditions (designed 2026-11-19 - done.md, "Demon Prince -
    // his unique conditions"; built 2026-12-02). Names and numbers are placeholders, to retune
    // after playtesting. Every one is a Debuff or damage over time, so every cure (antidote,
    // Iron Will, Divine Light's cleanse) removes it - a chicken included. Like every effect,
    // the constructors take duration first, then potency.

    /// <summary>
    /// Hexed: the target's hit chance is lower by HitPenalty points (80% → 65% for 15), and
    /// its crit chance by CritPenalty points. The Demon Prince's is -15 hit for 3 turns, the
    /// Imp's -10 for 2 (decided 2026-12-02); the Ill Omen spell will use it with -15 hit and
    /// -10 crit (shared effect - decided 2026-11-24). Read by the damage calculation.
    /// </summary>
    public class HexedEffect : AbilityEffect
    {
        public int HitPenalty => Potency;
        public int CritPenalty { get; private set; }

        public HexedEffect(int duration, int hitPenalty, int critPenalty = 0) : base("Hexed", duration, hitPenalty)
        {
            CritPenalty = critPenalty;
            Description = $"-{hitPenalty}% hit chance" + (critPenalty > 0 ? $", -{critPenalty}% crit" : "");
            Type = EffectType.Debuff;
            CanStack = false;
        }

        public override void ApplyEffect(Entity target, RNGManager rng)
        {
            // Nothing each turn - the damage calculation reads the penalties
        }

        /// <summary>Hexed again: the stronger penalties and the longer time are kept.</summary>
        public override void OnReapplied(AbilityEffect incoming, Entity target)
        {
            if (incoming is HexedEffect hex)
            {
                Potency = Math.Max(Potency, hex.Potency);
                CritPenalty = Math.Max(CritPenalty, hex.CritPenalty);
                MaxDuration = Math.Max(MaxDuration, hex.MaxDuration);
            }
            RefreshDuration();
        }

        public override void OnExpired(Entity target)
        {
            GameLog.Write($"{target.Name} is no longer hexed.");
        }
    }

    /// <summary>
    /// Weakened: the target deals DamagePercent % less damage with its attacks. The Demon
    /// Prince's is -25% for 3 turns, the Imp's -15% for 2 (decided 2026-12-02).
    /// </summary>
    public class WeakenedEffect : AbilityEffect
    {
        public int DamagePercent => Potency;

        public WeakenedEffect(int duration, int damagePercent) : base("Weakened", duration, damagePercent)
        {
            Description = $"-{damagePercent}% damage dealt";
            Type = EffectType.Debuff;
            CanStack = false;
        }

        /// <summary>What the target's hits are multiplied by (0.75 for -25%).</summary>
        public double GetDamageMultiplier() => Math.Max(0.0, 1.0 - Potency / 100.0);

        public override void ApplyEffect(Entity target, RNGManager rng)
        {
            // Nothing each turn - the damage calculation reads the multiplier
        }

        /// <summary>Weakened again: the stronger cut and the longer time are kept.</summary>
        public override void OnReapplied(AbilityEffect incoming, Entity target)
        {
            if (incoming is WeakenedEffect weakened)
            {
                Potency = Math.Max(Potency, weakened.Potency);
                MaxDuration = Math.Max(MaxDuration, weakened.MaxDuration);
            }
            RefreshDuration();
        }

        public override void OnExpired(Entity target)
        {
            GameLog.Write($"{target.Name} is no longer weakened.");
        }
    }

    /// <summary>
    /// Soul Siphon: Potency damage each turn (x stacks), and the one who cast it (Source - the
    /// Demon Prince) heals by whatever it actually dealt, through the one heal path. Stacks
    /// like the other damage over time.
    /// </summary>
    public class SoulSiphonEffect : AbilityEffect
    {
        /// <summary>Who is healed by the siphon (null - nobody).</summary>
        public Entity Source { get; set; }

        public SoulSiphonEffect(int duration, int potency, Entity source = null) : base("Soul Siphon", duration, potency)
        {
            Source = source;
            Description = $"Losing {potency} HP per turn to whoever cast it";
            Type = EffectType.DamageOverTime;
            CanStack = true;
        }

        public override void OnApplied(Entity target)
        {
            GameLog.Write($"{target.Name}'s life is being siphoned away!");
        }

        public override void ApplyEffect(Entity target, RNGManager rng)
        {
            int before = target.Health;
            target.TakeDamage(Potency * StackCount);
            int dealt = Math.Max(0, before - target.Health);
            GameLog.Write($"{target.Name} loses {dealt} HP to Soul Siphon!");

            if (dealt > 0 && Source != null && Source.IsAlive())
            {
                int healed = Source.Heal(dealt);
                if (healed > 0) GameLog.Write($"{Source.Name} drains {healed} HP!");
            }
        }

        public override void OnExpired(Entity target)
        {
            GameLog.Write($"{target.Name} is no longer being siphoned.");
        }
    }

    /// <summary>
    /// Hellfire: burns like Burning (Potency ±2 each turn, x stacks), and the target can't be
    /// healed by anything while it lasts (BlocksHealing - Entity.Heal checks it).
    /// </summary>
    public class HellfireEffect : AbilityEffect
    {
        private readonly int _minDamage;
        private readonly int _maxDamage;

        public override bool BlocksHealing => true;

        public HellfireEffect(int duration, int potency) : base("Hellfire", duration, potency)
        {
            Description = $"Burning for about {potency} a turn - can't be healed";
            Type = EffectType.DamageOverTime;
            CanStack = true;
            _minDamage = Math.Max(1, potency - 2);
            _maxDamage = potency + 2;
        }

        public override void OnApplied(Entity target)
        {
            GameLog.Write($"{target.Name} is engulfed in hellfire - no healing can reach them!");
        }

        public override void ApplyEffect(Entity target, RNGManager rng)
        {
            int damage = rng.Roll(_minDamage, _maxDamage) * StackCount;
            target.TakeDamage(damage);
            GameLog.Write($"{target.Name} takes {damage} hellfire damage!");
        }

        public override void OnExpired(Entity target)
        {
            GameLog.Write($"The hellfire on {target.Name} dies out.");
        }
    }

    /// <summary>
    /// Possessed: on the target's next turn the fight takes it over - a normal attack (their
    /// own damage) on a random standing member of their own side, never themselves - then it
    /// ends (CombatManager). If nobody else on their side is standing, it fades and they act
    /// as normal (my default).
    /// </summary>
    public class PossessedEffect : AbilityEffect
    {
        public PossessedEffect() : base("Possessed", 1, 0)
        {
            Description = "Their next turn attacks an ally";
            Type = EffectType.Debuff;
            CanStack = false;
        }

        public override void OnApplied(Entity target)
        {
            GameLog.Write($"{target.Name} is possessed!");
        }

        public override void ApplyEffect(Entity target, RNGManager rng)
        {
            // Nothing each turn - the combat manager takes over the target's next turn
        }

        public override void OnExpired(Entity target)
        {
            GameLog.Write($"{target.Name} is free of the possession.");
        }
    }

    /// <summary>
    /// Polymorph: the target is a chicken. It keeps its current and max HP; everything else is
    /// the chicken's: a peck of 1-3 + level/4 (6-8 at level 21), defense 0, speed 15, and gear
    /// does nothing. It can only Peck (attack) or Defend. The time is rolled by difficulty when
    /// it lands (Normal 1-2, Hard 2-3, Difficult 2-4, Unfair 3-5 turns). The chicken's hit and
    /// crit chances (80% / 0%) are my defaults.
    /// </summary>
    public class PolymorphEffect : AbilityEffect
    {
        public const int ChickenSpeed = 15;
        public const int ChickenAccuracy = 80;
        public const int ChickenCritChance = 0;

        public PolymorphEffect(int duration) : base("Polymorph", Math.Max(1, duration), 0)
        {
            Description = "A chicken - can only Peck or Defend";
            Type = EffectType.Debuff;
            CanStack = false;
        }

        /// <summary>How many turns a chicken lasts on this difficulty (decided 2026-11-19).</summary>
        public static (int Min, int Max) GetDurationRange(DifficultyLevel difficulty) => difficulty switch
        {
            DifficultyLevel.Hard => (2, 3),
            DifficultyLevel.Difficult => (2, 4),
            DifficultyLevel.Unfair => (3, 5),
            _ => (1, 2)
        };

        /// <summary>A chicken for a rolled number of turns on this difficulty.</summary>
        public static PolymorphEffect Roll(DifficultyLevel difficulty, RNGManager rng)
        {
            var (min, max) = GetDurationRange(difficulty);
            return new PolymorphEffect(rng.Roll(min, max));
        }

        /// <summary>A chicken's peck: 1-3 + level/4.</summary>
        public static int RollPeck(RNGManager rng, int level) => rng.Roll(1, 3) + Math.Max(1, level) / 4;

        public override void OnApplied(Entity target)
        {
            GameLog.Write($"{target.Name} turns into a chicken!");
        }

        public override void ApplyEffect(Entity target, RNGManager rng)
        {
            // Nothing each turn - combat reads it (stats, Peck/Defend only)
        }

        /// <summary>Polymorphed again: the longer time is kept.</summary>
        public override void OnReapplied(AbilityEffect incoming, Entity target)
        {
            MaxDuration = Math.Max(Duration, incoming.MaxDuration);
            RefreshDuration();
        }

        public override void OnExpired(Entity target)
        {
            GameLog.Write($"{target.Name} turns back from a chicken!");
        }
    }
}
