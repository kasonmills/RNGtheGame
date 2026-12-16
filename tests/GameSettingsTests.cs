using System;
using System.Collections.Generic;
using System.IO;
using Xunit;
using GameLogic.Core;
using GameLogic.Data;
using GameLogic.Entities.Player;
using GameLogic.Systems;

namespace GameLogic.Tests
{
    /// <summary>
    /// The settings, split 2026-12-16 (decided 2026-11-24): GameSettings belongs to one save
    /// (difficulty and the hidden gameplay settings), GlobalSettings is shared by every save and
    /// the title screen (display, confirmations, text speed, audio) and lives in its own file,
    /// with a SettingChanged signal. An older save's settings seed the file once. ColoredText
    /// and UseEmojis are gone. (Rewritten from the old one-class tests.)
    /// </summary>
    public class GameSettingsTests : IDisposable
    {
        private readonly string _testSaveDirectory;
        private readonly string _originalSaveDirectory;

        public GameSettingsTests()
        {
            _testSaveDirectory = Path.Combine(Path.GetTempPath(), "RNGtheGame_Tests", Guid.NewGuid().ToString());
            Directory.CreateDirectory(_testSaveDirectory);
            _originalSaveDirectory = SaveManager.SaveDirectory;
            SaveManager.SaveDirectory = _testSaveDirectory;
        }

        public void Dispose()
        {
            SaveManager.SaveDirectory = _originalSaveDirectory;
            if (Directory.Exists(_testSaveDirectory))
            {
                Directory.Delete(_testSaveDirectory, recursive: true);
            }
        }

        // ----- Per save -----

        [Fact]
        public void GameSettings_Defaults()
        {
            var settings = new GameSettings();

            Assert.Equal(DifficultyLevel.Hard, settings.Difficulty);
            Assert.True(settings.AutoSaveEnabled);
            Assert.Equal(5, settings.AutoSaveIntervalMinutes);
            Assert.Equal("system", settings.RngAlgorithm);
            Assert.False(settings.RngStatisticsTracking);
        }

        [Fact]
        public void GameSettings_ResetToDefaults_KeepsTheDifficulty()
        {
            var settings = new GameSettings
            {
                Difficulty = DifficultyLevel.Unfair,
                AutoSaveEnabled = false,
                AutoSaveIntervalMinutes = 20,
                RngAlgorithm = "mersenne",
                RngStatisticsTracking = true
            };

            settings.ResetToDefaults();

            Assert.Equal(DifficultyLevel.Unfair, settings.Difficulty);
            Assert.True(settings.AutoSaveEnabled);
            Assert.Equal(5, settings.AutoSaveIntervalMinutes);
            Assert.Equal("system", settings.RngAlgorithm);
            Assert.False(settings.RngStatisticsTracking);
        }

        [Fact]
        public void GameSettings_Clone_CopiesEverything_AndIsIndependent()
        {
            var original = new GameSettings
            {
                Difficulty = DifficultyLevel.Difficult,
                AutoSaveEnabled = false,
                AutoSaveIntervalMinutes = 15,
                RngAlgorithm = "mersenne",
                RngStatisticsTracking = true
            };

            var clone = original.Clone();
            Assert.Equal(DifficultyLevel.Difficult, clone.Difficulty);
            Assert.False(clone.AutoSaveEnabled);
            Assert.Equal(15, clone.AutoSaveIntervalMinutes);
            Assert.Equal("mersenne", clone.RngAlgorithm);
            Assert.True(clone.RngStatisticsTracking);

            clone.AutoSaveIntervalMinutes = 30;
            Assert.Equal(15, original.AutoSaveIntervalMinutes);
        }

        // ----- Global -----

        [Fact]
        public void GlobalSettings_Defaults()
        {
            var settings = new GlobalSettings();

            Assert.True(settings.ShowTurnOrderAtStartOfRound);
            Assert.True(settings.ShowDetailedCombatLog);
            Assert.False(settings.ShowDamageCalculations);
            Assert.True(settings.ShowEnemyStatBlock);
            Assert.True(settings.ConfirmFleeAction);
            Assert.False(settings.ConfirmConsumeItem);
            Assert.Equal(0, settings.TextSpeed);
            Assert.True(settings.SoundEffectsEnabled);
            Assert.Equal(70, settings.SoundEffectsVolume);
            Assert.True(settings.MusicEnabled);
            Assert.Equal(50, settings.MusicVolume);
        }

        [Fact]
        public void GlobalSettings_KeepVolumesAndTextSpeedInRange()
        {
            var settings = new GlobalSettings { MusicVolume = 150, SoundEffectsVolume = -5, TextSpeed = 9 };

            Assert.Equal(100, settings.MusicVolume);
            Assert.Equal(0, settings.SoundEffectsVolume);
            Assert.Equal(GlobalSettings.MaxTextSpeed, settings.TextSpeed);
        }

        [Fact]
        public void SettingChanged_FiresWithTheName_OnlyWhenTheValueChanges()
        {
            var settings = new GlobalSettings();
            var changed = new List<string>();
            settings.SettingChanged += changed.Add;

            settings.MusicVolume = 20;
            settings.MusicVolume = 20;          // Same value - no signal
            settings.ShowDetailedCombatLog = true; // Already true - no signal
            settings.ConfirmConsumeItem = true;

            Assert.Equal(new[] { nameof(GlobalSettings.MusicVolume), nameof(GlobalSettings.ConfirmConsumeItem) }, changed);
        }

        [Fact]
        public void ResetToDefaults_SignalsEachSettingThatChanges()
        {
            var settings = new GlobalSettings { MusicVolume = 5, TextSpeed = 3 };
            var changed = new List<string>();
            settings.SettingChanged += changed.Add;

            settings.ResetToDefaults();

            Assert.Equal(50, settings.MusicVolume);
            Assert.Equal(0, settings.TextSpeed);
            Assert.Equal(2, changed.Count);
        }

        [Fact]
        public void GlobalSettings_Clone_IsIndependent()
        {
            var original = new GlobalSettings { MusicVolume = 30, ShowEnemyStatBlock = false };
            var clone = original.Clone();

            Assert.Equal(30, clone.MusicVolume);
            Assert.False(clone.ShowEnemyStatBlock);

            clone.MusicVolume = 90;
            Assert.Equal(30, original.MusicVolume);
        }

        // ----- The settings file -----

        [Fact]
        public void TheFile_SavesAndLoads_NextToTheSaves_NotAsASave()
        {
            Assert.False(GlobalSettingsStore.Exists());
            var settings = new GlobalSettings { MusicVolume = 12, ConfirmFleeAction = false, TextSpeed = 2 };

            Assert.True(GlobalSettingsStore.Save(settings, out string error), error);

            Assert.True(GlobalSettingsStore.Exists());
            Assert.Equal(_testSaveDirectory, Path.GetDirectoryName(GlobalSettingsStore.FilePath));
            Assert.NotEqual(".json", Path.GetExtension(GlobalSettingsStore.FilePath)); // The save list reads *.json

            var loaded = GlobalSettingsStore.Load(out error);
            Assert.Null(error);
            Assert.Equal(12, loaded.MusicVolume);
            Assert.False(loaded.ConfirmFleeAction);
            Assert.Equal(2, loaded.TextSpeed);
        }

        [Fact]
        public void NoFile_GivesTheDefaults_WithNoError()
        {
            var loaded = GlobalSettingsStore.Load(out string error);

            Assert.Null(error);
            Assert.Equal(50, loaded.MusicVolume);
        }

        [Fact]
        public void ABrokenFile_GivesTheDefaults_AndSaysWhy()
        {
            File.WriteAllText(GlobalSettingsStore.FilePath, "{ not json");

            var loaded = GlobalSettingsStore.Load(out string error);

            Assert.NotNull(error);
            Assert.Equal(50, loaded.MusicVolume);
        }

        // ----- Saves and older saves -----

        [Fact]
        public void ANewSave_CarriesNoGlobalSettings()
        {
            var saveData = SaveManager.CreateSaveData(new Player("TestHero"), gameSettings: new GameSettings { Difficulty = DifficultyLevel.Normal });

            Assert.Null(SaveManager.ReadLegacyGlobalSettings(saveData));
            Assert.Equal(DifficultyLevel.Normal, SaveManager.LoadSettingsFromSaveData(saveData).Difficulty);
        }

        [Fact]
        public void AnOlderSave_HandsBackItsGlobalSettings()
        {
            // A save from before the split - only some of the values present
            var saveData = SaveManager.CreateSaveData(new Player("TestHero"));
            saveData.MusicVolume = 10;
            saveData.ShowDetailedCombatLog = false;

            var legacy = SaveManager.ReadLegacyGlobalSettings(saveData);

            Assert.NotNull(legacy);
            Assert.Equal(10, legacy.MusicVolume);
            Assert.False(legacy.ShowDetailedCombatLog);
            Assert.Equal(70, legacy.SoundEffectsVolume); // Missing - stays the default
        }

        [Fact]
        public void AnOlderSavesSettings_SeedTheFile_OnlyWhenThereIsNone()
        {
            var game = new GameManager();

            Assert.True(game.SeedGlobalSettingsFromOldSave(new GlobalSettings { MusicVolume = 10 }));
            Assert.True(GlobalSettingsStore.Exists());
            Assert.Equal(10, game.GlobalSettings.MusicVolume);
            Assert.Equal(10, GlobalSettingsStore.Load(out _).MusicVolume);

            // Once the file exists, an older save doesn't overwrite it
            Assert.False(game.SeedGlobalSettingsFromOldSave(new GlobalSettings { MusicVolume = 99 }));
            Assert.Equal(10, game.GlobalSettings.MusicVolume);
            Assert.False(new GameManager().SeedGlobalSettingsFromOldSave(null)); // A newer save
        }

        [Fact]
        public void GameManager_ReadsTheGlobalSettingsFile()
        {
            GlobalSettingsStore.Save(new GlobalSettings { TextSpeed = 4 }, out _);

            var game = new GameManager();

            Assert.Equal(4, game.GlobalSettings.TextSpeed);
            Assert.Null(game.GlobalSettingsLoadError);
        }
    }
}
