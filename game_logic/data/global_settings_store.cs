using System;
using System.IO;
using System.Text.Json;
using GameLogic.Systems;

namespace GameLogic.Data
{
    /// <summary>
    /// Reads and writes the global settings file (built 2026-12-16): settings.cfg in the save
    /// folder, next to the saves. Not .json, so the save list never takes it for a save slot.
    /// Nothing here prints - problems are handed back as messages.
    /// </summary>
    public static class GlobalSettingsStore
    {
        public const string FileName = "settings.cfg";

        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { WriteIndented = true };

        /// <summary>Where the file lives (follows SaveManager.SaveDirectory, so tests can redirect it).</summary>
        public static string FilePath => Path.Combine(SaveManager.SaveDirectory, FileName);

        public static bool Exists() => File.Exists(FilePath);

        /// <summary>
        /// The saved settings, or the defaults if there's no file yet or it can't be read (then
        /// error says why - null when the file simply doesn't exist).
        /// </summary>
        public static GlobalSettings Load(out string error)
        {
            error = null;
            if (!Exists()) return new GlobalSettings();

            try
            {
                return JsonSerializer.Deserialize<GlobalSettings>(File.ReadAllText(FilePath), Options) ?? new GlobalSettings();
            }
            catch (Exception ex) when (ex is IOException || ex is JsonException || ex is UnauthorizedAccessException)
            {
                error = $"The settings couldn't be read, so the defaults are used: {ex.Message}";
                return new GlobalSettings();
            }
        }

        /// <summary>Write the settings. False with a message if it couldn't be written.</summary>
        public static bool Save(GlobalSettings settings, out string error)
        {
            error = null;
            try
            {
                Directory.CreateDirectory(SaveManager.SaveDirectory);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(settings ?? new GlobalSettings(), Options));
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                error = $"The settings couldn't be saved: {ex.Message}";
                return false;
            }
        }
    }
}
