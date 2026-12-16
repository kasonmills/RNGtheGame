using System;
using System.Collections.Generic;
using GameLogic.Abilities;
using GameLogic.Systems;

namespace GameLogic.Entities.Enemies.EnemyTypes
{
    /// <summary>
    /// One regular enemy's numbers and behaviour, as multipliers on the standard enemy
    /// (enemy_roster.md, reviewed 2026-11-24). All numbers are placeholders, to retune after
    /// playtesting. The profiles themselves are in EnemyRoster.
    /// </summary>
    public class EnemyProfile
    {
        public string Name { get; init; }
        public string Family { get; init; }
        public string Description { get; init; }
        public EnemyType Type { get; init; } = EnemyType.Common;

        // Multipliers on the standard enemy
        public double Health { get; init; } = 1.0;
        public double Damage { get; init; } = 1.0;
        public double Defense { get; init; } = 1.0;
        public int SpeedBonus { get; init; }

        // Flat numbers
        public int Accuracy { get; init; } = StandardEnemy.StandardAccuracy;
        public int CritChance { get; init; } = StandardEnemy.StandardCritChance;

        /// <summary>Multiplier on the standard XP (and gold) for its level.</summary>
        public double XPWeight { get; init; } = 1.0;

        /// <summary>
        /// The component group it drops at 2x weight (decided 2026-11-24: spiders and beetles
        /// bugs, Fungusoars mushrooms; built 2026-12-16). Null = no favour.
        /// </summary>
        public Items.SpellComponentGroup? FavouredComponentGroup { get; init; }

        /// <summary>
        /// How many of it come in one fight, before the level and difficulty raise the top
        /// (enemy_roster.md, built 2026-12-16 - World.EncounterSize). A range of exactly 1 never
        /// grows (the Dragon, the Big Slime, the Kingdom B Archer, who joins soldier groups).
        /// </summary>
        public int GroupMin { get; init; } = 1;
        public int GroupMax { get; init; } = 1;

        /// <summary>How likely it is to notice and charge the player in the overworld (0-100).</summary>
        public int Aggression { get; init; } = 50;

        // Behaviour
        public EnemyBehavior Behavior { get; init; } = EnemyBehavior.Balanced;
        public EnemyTargetPattern Targeting { get; init; } = EnemyTargetPattern.Random;
        public double FleeBelowHealth { get; init; }       // 0 = never flees
        public int FleeAttemptChance { get; init; } = 30;   // 100 = always tries below the line
        public bool BackRow { get; init; }

        /// <summary>
        /// Its hits' status effect: the chance (1-100) a hit carries it, and the effect built for
        /// its level. 0 / null = plain hits.
        /// </summary>
        public int OnHitEffectChance { get; init; }
        public Func<int, AbilityEffect> OnHitEffect { get; init; }

        /// <summary>
        /// Several effects a hit can carry instead of one (the Imp - 2026-12-02): when the
        /// chance lands, one is picked evenly. Used instead of OnHitEffect when set.
        /// </summary>
        public IReadOnlyList<Func<int, AbilityEffect>> OnHitEffectChoices { get; init; }

        /// <summary>
        /// Enemies of the same group pay less XP and gold the more of them are beaten in one
        /// fight (EnemyBase.DiminishingRewardsGroup). Null = always full rewards.
        /// </summary>
        public string RewardsGroup { get; init; }
    }

    /// <summary>
    /// A regular enemy built from the standard enemy and its EnemyProfile (decided 2026-11-23,
    /// numbers reviewed 2026-11-24):
    /// - Health 20 + 6 per level, damage (2 + level/2) to (5 + level), defense level/4,
    ///   speed 10 + level/4, 75% accuracy, 5% crit - each times the profile's multiplier.
    /// - Health and damage round to the nearest whole number (at least 1), defense rounds down.
    /// - The difficulty goes on top when a fight starts (DifficultyScaler.ApplyDifficultyToEnemy).
    /// </summary>
    public abstract class StandardEnemy : EnemyBase
    {
        public const int StandardAccuracy = 75;
        public const int StandardCritChance = 5;

        /// <summary>
        /// XPValue per level for a weight-1 enemy. Not what a fight pays - fight XP is
        /// LevelingSystem.EnemyBaseXP (10 x level, built 2026-12-04). Kept for display.
        /// </summary>
        public const int StandardXPPerLevel = 50;

        /// <summary>
        /// The gold a weight-1 enemy always pays (built 2026-12-16): StandardGoldBase + level / 2,
        /// times its XP weight - today's average from the old loot roll (5-15 + level, with a 30%
        /// chance of nothing), so the economy stays where it was. The fight's bonus tier goes on
        /// top. Placeholders to retune.
        /// </summary>
        public const int StandardGoldBase = 7;

        /// <summary>A weight-1 enemy's gold at this level, before its weight.</summary>
        public static int StandardGoldAtLevel(int level) => StandardGoldBase + Math.Max(0, level) / 2;

        public EnemyProfile Profile { get; }

        protected StandardEnemy(EnemyProfile profile, int level)
        {
            Profile = profile;
            Name = profile.Name;
            Family = profile.Family;
            Type = profile.Type;
            Behavior = profile.Behavior;
            Targeting = profile.Targeting;
            FleeBelowHealth = profile.FleeBelowHealth;
            FleeAttemptChance = profile.FleeAttemptChance;
            IsBackRow = profile.BackRow;
            DiminishingRewardsGroup = profile.RewardsGroup;

            InitializeStats(level);
        }

        // ===== The standard enemy =====

        public static int StandardHealth(int level) => 20 + 6 * level;
        public static int StandardMinDamage(int level) => 2 + level / 2;
        public static int StandardMaxDamage(int level) => 5 + level;
        public static int StandardDefense(int level) => level / 4;
        public static int StandardSpeed(int level) => 10 + level / 4;

        public override void InitializeStats(int level)
        {
            Level = Math.Max(1, level);
            DifficultyApplied = false;
            SpawnedOnDefeat = false;

            MaxHealth = Math.Max(1, Scale(StandardHealth(Level), Profile.Health));
            Health = MaxHealth;

            MinDamage = Math.Max(1, Scale(StandardMinDamage(Level), Profile.Damage));
            MaxDamage = Math.Max(MinDamage, Scale(StandardMaxDamage(Level), Profile.Damage));

            Defense = (int)Math.Floor(StandardDefense(Level) * Profile.Defense + 1e-9);
            Speed = Math.Max(1, StandardSpeed(Level) + Profile.SpeedBonus);

            Accuracy = Profile.Accuracy;
            CritChance = Profile.CritChance;
            AggressionLevel = Profile.Aggression;

            XPValue = Math.Max(1, Scale(StandardXPPerLevel * Level, Profile.XPWeight));
            GoldValue = Math.Max(0, Scale(StandardGoldAtLevel(Level), Profile.XPWeight));
        }

        /// <summary>A standard number times a multiplier, rounded to the nearest whole number.</summary>
        private static int Scale(int value, double multiplier)
        {
            return (int)Math.Round(Math.Round(value * multiplier, 6));
        }

        public override AbilityEffect RollOnHitEffect(RNGManager rng)
        {
            var choices = Profile.OnHitEffectChoices;
            bool hasChoices = choices != null && choices.Count > 0;
            if ((Profile.OnHitEffect == null && !hasChoices) || Profile.OnHitEffectChance <= 0) return null;
            if (rng.Roll(1, 100) > Profile.OnHitEffectChance) return null;

            return hasChoices
                ? choices[rng.Roll(0, choices.Count - 1)](Level)
                : Profile.OnHitEffect(Level);
        }

        public override string GetDescription()
        {
            return string.IsNullOrEmpty(Profile.Description)
                ? $"{Name} (Level {Level})"
                : $"{Name} - {Profile.Description} (Level {Level})";
        }
    }
}
