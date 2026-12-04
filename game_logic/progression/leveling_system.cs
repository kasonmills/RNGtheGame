using System;
using GameLogic.Items;

namespace GameLogic.Progression
{
    /// <summary>
    /// The one home for the XP numbers (Phase 5, decided 2026-12-04). The player and every
    /// companion level on the same curve. The numbers were fitted with tools/xp_estimate.py to
    /// the per-boss level targets (done.md, "The per-boss level target") on Hard, the 1x
    /// baseline - change the script and this file together. All numbers are placeholders, to
    /// retune after playtesting.
    /// (Rewritten 2026-12-04: the old unused helpers - other curves, enemy health/damage/gold
    /// formulas, the level-difference XP modifier, rank names - were deleted.)
    /// </summary>
    public static class LevelingSystem
    {
        /// <summary>The XP to go from level L to L+1 is this times L (script fit 2026-12-04).</summary>
        public const int XPPerLevelStep = 69;

        /// <summary>
        /// The XP needed to go from this level to the next (69 at level 1, 690 at level 10).
        /// 0 at the level cap - XP past the cap is lost (decided 2026-11-19).
        /// </summary>
        public static int XPToNextLevel(int level)
        {
            if (level >= LevelCaps.MaxLevel) return 0;
            return XPPerLevelStep * Math.Max(1, level);
        }

        /// <summary>A regular enemy pays a guaranteed base of this times its level (script fit 2026-12-04).</summary>
        public const int EnemyXPPerLevel = 10;

        /// <summary>A boss pays as much as this many regular enemies of its level.</summary>
        public const int BossXPMultiplier = 6;

        /// <summary>
        /// The guaranteed base XP for beating one enemy (decided 2026-11-19: a guaranteed base
        /// plus one tier roll for the fight - RollXPTier). Night, diminishing rewards, fleeing and
        /// difficulty are applied by the fight on top.
        /// </summary>
        public static int EnemyBaseXP(int enemyLevel, bool isBoss)
        {
            int xp = EnemyXPPerLevel * Math.Max(1, enemyLevel);
            return isBoss ? xp * BossXPMultiplier : xp;
        }

        /// <summary>
        /// The random bonus on a fight's XP (decided 2026-11-19): 1 in 20 "Lucky!" +50%, about
        /// 1 in 5 "Good fight!" +25%, otherwise +0-10% (about +11% on average). One roll per fight
        /// for the whole party; player and companion XP only - ability and gear XP don't get it.
        /// </summary>
        public static (XPRewardTier Tier, int BonusPercent) RollXPTier(GameLogic.Systems.RNGManager rng)
        {
            int roll = rng.Roll(1, 100);
            if (roll <= 5) return (XPRewardTier.Lucky, 50);
            if (roll <= 25) return (XPRewardTier.GoodFight, 25);
            return (XPRewardTier.Normal, rng.Roll(0, 10));
        }

        /// <summary>
        /// Every ability level costs this much XP, at every level and every rarity (decided
        /// 2026-11-19; 30 from the script, 2026-12-04): about 2 fights a level for an active used
        /// 1-2 times a fight. A rarer ability only goes further (cap 10/20/30/40).
        /// </summary>
        public const int AbilityXPPerLevel = 30;

        /// <summary>
        /// An active ability earns this per use - 5x a passive trigger in the original rule
        /// (decided 2026-11-19). Passives earn their own TriggerXP per trigger (2026-12-04).
        /// </summary>
        public const int ActiveUseXP = 10;

        /// <summary>
        /// Every weapon and armor level costs this much XP, at every level and every rarity
        /// (decided 2026-12-04; 50 from the script): gear used all the time gains about 1 level per
        /// player level. A rarer piece only goes further (cap 10/20/30/40).
        /// </summary>
        public const int GearXPPerLevel = 50;

        /// <summary>A party member's weapon earns this for each hit it lands.</summary>
        public const int WeaponXPPerHit = 5;

        /// <summary>A party member's armor earns this for each hit they take - twice a weapon's,
        /// as a fighter takes about half as many hits as they land (script, 2026-12-04).</summary>
        public const int ArmorXPPerHitTaken = 10;

        /// <summary>
        /// The XP multiplier for a difficulty. Kept apart from the enemy-stat multipliers on
        /// purpose: harder difficulty gives modestly more XP rather than scaling with enemy
        /// toughness. Difficult and Unfair were lowered from 1.3 / 1.6 (decided 2026-12-04) so
        /// they reach the final boss around level 37-39 instead of capping at 40 before it.
        /// </summary>
        public static float GetDifficultyMultiplier(GameLogic.Systems.DifficultyLevel difficulty)
        {
            return difficulty switch
            {
                GameLogic.Systems.DifficultyLevel.Normal => 0.8f,
                GameLogic.Systems.DifficultyLevel.Hard => 1.0f,
                GameLogic.Systems.DifficultyLevel.Difficult => 1.1f,
                GameLogic.Systems.DifficultyLevel.Unfair => 1.15f,
                _ => 1.0f
            };
        }
    }

    /// <summary>Which bonus a fight's XP rolled (LevelingSystem.RollXPTier).</summary>
    public enum XPRewardTier
    {
        Normal,     // +0-10%
        GoodFight,  // "Good fight!" +25%
        Lucky       // "Lucky!" +50%
    }
}
