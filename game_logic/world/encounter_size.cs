using System;
using System.Collections.Generic;
using GameLogic.Entities.Enemies;
using GameLogic.Entities.Enemies.EnemyTypes;
using GameLogic.Systems;

namespace GameLogic.World
{
    /// <summary>
    /// How many enemies an overworld fight has (decided 2026-11-23, group ranges final
    /// 2026-11-24 in enemy_roster.md, built 2026-12-16). Touching an enemy brings its group: the
    /// touched enemy's own kind fills it, from its GroupMin to a top that grows by 1 every 10
    /// player levels and by +1 on Difficult / +2 on Unfair, never above 8. An enemy that always
    /// comes alone (a range of exactly 1 - the Dragon) stays alone.
    /// Not here yet: about 1 in 4 fights adding one or two others from the area's spawn list -
    /// that needs the per-area spawn lists (the fixed map).
    /// </summary>
    public static class EncounterSize
    {
        /// <summary>No fight ever has more enemies than this (also the summon cap's spirit).</summary>
        public const int MaxEnemiesPerFight = 8;

        /// <summary>The top of the group: its GroupMax + 1 per 10 player levels + the difficulty's extra, at most 8.</summary>
        public static int GetMaxGroupSize(EnemyProfile profile, int playerLevel, DifficultyLevel difficulty)
        {
            if (profile == null) return 1;
            if (profile.GroupMin == 1 && profile.GroupMax == 1) return 1; // Always alone

            int extra = Math.Max(0, playerLevel) / 10 + DifficultyExtra(difficulty);
            return Math.Clamp(profile.GroupMax + extra, Math.Max(1, profile.GroupMin), MaxEnemiesPerFight);
        }

        /// <summary>+1 on Difficult, +2 on Unfair, nothing otherwise.</summary>
        public static int DifficultyExtra(DifficultyLevel difficulty) => difficulty switch
        {
            DifficultyLevel.Difficult => 1,
            DifficultyLevel.Unfair => 2,
            _ => 0
        };

        /// <summary>
        /// The whole group for a fight, the touched enemy first. The others are fresh enemies of
        /// the same kind at its level, night enemies too if it is one. Rolls the size once, and
        /// only when the range has more than one size. Anything that isn't a standard enemy (a
        /// dragling, a boss) fights alone.
        /// </summary>
        public static List<EnemyBase> BuildGroup(EnemyBase touched, int playerLevel, DifficultyLevel difficulty, RNGManager rng)
        {
            var group = new List<EnemyBase> { touched };
            if (!(touched is StandardEnemy standard) || rng == null) return group;

            int min = Math.Max(1, standard.Profile.GroupMin);
            int max = GetMaxGroupSize(standard.Profile, playerLevel, difficulty);
            int size = max > min ? rng.Roll(min, max) : min;

            for (int i = 1; i < size; i++)
            {
                if (Activator.CreateInstance(touched.GetType(), touched.Level) is EnemyBase mate)
                {
                    if (touched.IsNightEnemy)
                    {
                        DayNightCycle.MakeNightEnemy(mate);
                    }
                    group.Add(mate);
                }
            }
            return group;
        }
    }
}
