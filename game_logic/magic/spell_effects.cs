using System;
using GameLogic.Abilities;
using GameLogic.Entities;
using GameLogic.Systems;

namespace GameLogic.Magic
{
    /// <summary>
    /// The spells' numbers (spell_list.md - built 2026-12-04, Phase 6 step 2). Placeholders, to
    /// retune after playtesting. CombatManager.CastSpellEffect uses them.
    /// </summary>
    public static class SpellEffects
    {
        // ----- Damage: measured against "a basic hit" for the caster's level -----

        /// <summary>A basic hit (decided 2026-12-04): 10 + 2.5 x level - about 12 at level 1, 60 at 20, 110 at 40.</summary>
        public static double BasicHit(int casterLevel) => 10 + 2.5 * Math.Max(1, casterLevel);

        /// <summary>A spell's damage roll spreads this share either side of its average (0.2 = 80%-120%).</summary>
        public const double DamageSpread = 0.2;

        public const double MageBlastMultiplier = 0.5;     // About half a basic hit; never misses or crits
        public const double FireballMultiplier = 1.5;
        public const double FrostLanceMultiplier = 1.2;
        public const double ChainLightningMultiplier = 0.7; // Each of up to 3 enemies
        public const int ChainLightningTargets = 3;

        /// <summary>One damage roll for a spell: multiplier x a basic hit, spread by DamageSpread. At least 1.</summary>
        public static int RollDamage(RNGManager rng, int casterLevel, double multiplier)
        {
            double average = BasicHit(casterLevel) * multiplier;
            int min = Math.Max(1, (int)Math.Round(average * (1 - DamageSpread)));
            int max = Math.Max(min, (int)Math.Round(average * (1 + DamageSpread)));
            return rng.Roll(min, max);
        }

        // ----- Effects -----

        /// <summary>Buffs and debuffs last 3 turns (decided 2026-11-20); Doom 2.</summary>
        public const int EffectTurns = 3;
        public const int DoomTurns = 2;

        public const int FireballBurnChance = 30;               // %
        public static int BurnPotency(int casterLevel) => 3 + casterLevel / 5; // Same as Boon's fire bolt

        public const int FrostLanceSlow = 4;                    // -4 speed

        public const int IllOmenHitPenalty = 15;                // Shares the Hexed effect (2026-11-24)
        public const int IllOmenCritPenalty = 10;

        public const double MendShare = 0.25;                   // 25% of the ally's max HP
        public const double RekindleShare = 0.25;               // Revived at 25% of max HP

        public const int CombatElixirDamagePercent = 20;
        public const int CombatElixirDefensePercent = 20;

        public const int FortunesFavorHitBonus = 5;
        public const int FortunesFavorCritBonus = 10;
    }

    /// <summary>
    /// Doom (the big luck spell): while it lasts, every hit, crit and damage roll the target
    /// makes is rolled twice and the worse kept. Read by DamageCalculator's luck.
    /// </summary>
    public class DoomEffect : AbilityEffect
    {
        public DoomEffect(int duration) : base("Doomed", duration, 0)
        {
            Description = "Every roll is rolled twice - the worse is kept";
            Type = EffectType.Debuff;
            CanStack = false;
        }

        public override void ApplyEffect(Entity target, RNGManager rng) { }

        public override void OnApplied(Entity target) => GameLog.Write($"{target.Name} is doomed!");

        public override void OnExpired(Entity target) => GameLog.Write($"{target.Name} is no longer doomed.");
    }

    /// <summary>
    /// Fortune's Favor: +HitBonus hit chance and +CritBonus crit chance (points). Read by the
    /// damage calculation, for attacks and spells.
    /// </summary>
    public class FortunesFavorEffect : AbilityEffect
    {
        public int HitBonus => Potency;
        public int CritBonus { get; }

        public FortunesFavorEffect(int duration, int hitBonus, int critBonus) : base("Fortune's Favor", duration, hitBonus)
        {
            CritBonus = critBonus;
            Description = $"+{hitBonus}% hit chance, +{critBonus}% crit";
            Type = EffectType.Buff;
            CanStack = false;
        }

        public override void ApplyEffect(Entity target, RNGManager rng) { }

        public override void OnApplied(Entity target) => GameLog.Write($"Fortune smiles on {target.Name}!");

        public override void OnExpired(Entity target) => GameLog.Write($"{target.Name}'s good fortune fades.");
    }

    /// <summary>
    /// Combat Elixir (the spell - it replaces the consumable): +DamagePercent % damage and
    /// DefensePercent % less damage taken. The defense part counts towards the 75% cap like
    /// Defense Boost, and a piercing hit skips it.
    /// </summary>
    public class CombatElixirEffect : AbilityEffect
    {
        public int DamagePercent => Potency;
        public int DefensePercent { get; }

        public CombatElixirEffect(int duration, int damagePercent, int defensePercent) : base("Combat Elixir", duration, damagePercent)
        {
            DefensePercent = defensePercent;
            Description = $"+{damagePercent}% damage, +{defensePercent}% defense";
            Type = EffectType.Buff;
            CanStack = false;
        }

        /// <summary>What the holder's hits are multiplied by (1.2 for +20%).</summary>
        public double GetDamageMultiplier() => 1.0 + Potency / 100.0;

        /// <summary>What hits on the holder are multiplied by (0.8 for 20%).</summary>
        public double GetDefenseMultiplier() => Math.Max(0.0, 1.0 - DefensePercent / 100.0);

        public override void ApplyEffect(Entity target, RNGManager rng) { }

        public override void OnApplied(Entity target) => GameLog.Write($"{target.Name} feels the elixir's power!");

        public override void OnExpired(Entity target) => GameLog.Write($"{target.Name}'s combat elixir wore off.");
    }
}
