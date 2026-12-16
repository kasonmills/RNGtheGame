using System;

namespace GameLogic.Systems
{
    /// <summary>
    /// The settings that belong to one save (split from the global ones 2026-12-16 - decided
    /// 2026-11-24): the difficulty (locked at creation) and the gameplay settings. Everything a
    /// player sets for themselves - audio, text speed, display options, confirmations - is in
    /// GlobalSettings, shared by every save and the title screen.
    /// </summary>
    public class GameSettings
    {
        // ===== Hidden in the MVP (decided 2026-11-24) - kept and saved, but not on the settings screen =====
        public bool AutoSaveEnabled { get; set; } = true;
        public int AutoSaveIntervalMinutes { get; set; } = 5;
        public string RngAlgorithm { get; set; } = "system";
        public bool RngStatisticsTracking { get; set; } = false;

        // ===== Difficulty Settings (set once at save creation, immutable after) =====
        /// <summary>
        /// Difficulty level - set once at save file creation and cannot be changed
        /// </summary>
        public DifficultyLevel Difficulty { get; set; } = DifficultyLevel.Hard;

        /// <summary>
        /// Reset the gameplay settings to their defaults (does NOT reset difficulty)
        /// </summary>
        public void ResetToDefaults()
        {
            AutoSaveEnabled = true;
            AutoSaveIntervalMinutes = 5;
            RngAlgorithm = "system";
            RngStatisticsTracking = false;

            // NOTE: Difficulty is NOT reset - it's immutable after save creation
        }

        // Enemy-strength and reward multipliers per difficulty live in DifficultyScaler (and the
        // XP numbers in LevelingSystem) - the old unused copies here were removed 2026-11-10.

        /// <summary>
        /// Hit chance taken off the player's and companions' attacks on each difficulty
        /// (percentage points): Normal 0, Hard 5, Difficult 10, Unfair 15 (decided 2026-11-23;
        /// was 0/7/14/21). Enemies are not affected, and Boon is exempt with his own crossbow.
        /// </summary>
        public static int GetPartyAccuracyPenalty(DifficultyLevel difficulty)
        {
            return difficulty switch
            {
                DifficultyLevel.Normal => 0,
                DifficultyLevel.Hard => 5,
                DifficultyLevel.Difficult => 10,
                DifficultyLevel.Unfair => 15,
                _ => 0
            };
        }

        /// <summary>
        /// The party's max health on each difficulty (decided 2026-11-23): Normal 120%, Hard 100%,
        /// Difficult 90%, Unfair 80% - for the player and every companion, on top of the enemy
        /// scaling. It's a %, so the gap lasts at every level (Entity.MaxHealthMultiplier).
        /// </summary>
        public static double GetPartyMaxHealthMultiplier(DifficultyLevel difficulty)
        {
            return difficulty switch
            {
                DifficultyLevel.Normal => 1.2,
                DifficultyLevel.Hard => 1.0,
                DifficultyLevel.Difficult => 0.9,
                DifficultyLevel.Unfair => 0.8,
                _ => 1.0
            };
        }

        /// <summary>
        /// Clone settings
        /// </summary>
        public GameSettings Clone()
        {
            return new GameSettings
            {
                AutoSaveEnabled = this.AutoSaveEnabled,
                AutoSaveIntervalMinutes = this.AutoSaveIntervalMinutes,
                RngAlgorithm = this.RngAlgorithm,
                RngStatisticsTracking = this.RngStatisticsTracking,
                Difficulty = this.Difficulty
            };
        }
    }

    /// <summary>
    /// Game difficulty levels - set once at save creation, immutable after
    /// </summary>
    public enum DifficultyLevel
    {
        // Numbers (decided 2026-11-23) in DifficultyScaler / LevelingSystem / GameSettings:
        // enemy health, enemy damage, XP, gold, party hit chance, party max health
        Normal,     // 75%,  75%,  80% XP,  100% gold, -0,  120% HP
        Hard,       // 100%, 100%, 100% XP, 100% gold, -5,  100% HP (the 1x baseline)
        Difficult,  // 175%, 150%, 110% XP, 125% gold, -10, 90% HP
        Unfair      // 275%, 225%, 115% XP, 150% gold, -15, 80% HP, plus bad luck
    }
}