using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace GameLogic.Systems
{
    /// <summary>
    /// The settings a player sets for themselves, shared by every save and the title screen
    /// (split from the per-save GameSettings 2026-12-16 - decided 2026-11-24): audio, text
    /// speed, display options and confirmations. Kept in their own file next to the saves
    /// (Data.GlobalSettingsStore) - GameManager.GlobalSettings loads it, SaveGlobalSettings
    /// writes it. SettingChanged fires with the property's name whenever a value changes.
    /// TODO-GODOT: the settings screen edits these and calls GameManager.SaveGlobalSettings when
    /// it closes; each screen that shows something (the combat log, the turn order, damage
    /// numbers, enemy stats, the volume) reads its setting and listens to SettingChanged.
    /// </summary>
    public class GlobalSettings
    {
        /// <summary>Fired with the setting's property name (e.g. "MusicVolume") when its value changes.</summary>
        public event Action<string> SettingChanged;

        // ===== Display =====
        private bool _showTurnOrderAtStartOfRound = true;
        private bool _showDetailedCombatLog = true;
        private bool _showDamageCalculations = false;
        private bool _showEnemyStatBlock = true;

        public bool ShowTurnOrderAtStartOfRound { get => _showTurnOrderAtStartOfRound; set => Set(ref _showTurnOrderAtStartOfRound, value); }
        public bool ShowDetailedCombatLog { get => _showDetailedCombatLog; set => Set(ref _showDetailedCombatLog, value); }
        /// <summary>Damage numbers / the damage breakdown.</summary>
        public bool ShowDamageCalculations { get => _showDamageCalculations; set => Set(ref _showDamageCalculations, value); }
        public bool ShowEnemyStatBlock { get => _showEnemyStatBlock; set => Set(ref _showEnemyStatBlock, value); }

        // ===== Confirmations =====
        private bool _confirmFleeAction = true;
        private bool _confirmConsumeItem = false;

        public bool ConfirmFleeAction { get => _confirmFleeAction; set => Set(ref _confirmFleeAction, value); }
        public bool ConfirmConsumeItem { get => _confirmConsumeItem; set => Set(ref _confirmConsumeItem, value); }

        // ===== Text =====
        public const int MaxTextSpeed = 5;
        private int _textSpeed = 0;

        /// <summary>0 = instant, 1-5 = a delay. Kept within 0-5.</summary>
        public int TextSpeed { get => _textSpeed; set => Set(ref _textSpeed, Math.Clamp(value, 0, MaxTextSpeed)); }

        // ===== Audio =====
        private bool _soundEffectsEnabled = true;
        private int _soundEffectsVolume = 70;
        private bool _musicEnabled = true;
        private int _musicVolume = 50;

        public bool SoundEffectsEnabled { get => _soundEffectsEnabled; set => Set(ref _soundEffectsEnabled, value); }
        /// <summary>0-100. Kept within that range.</summary>
        public int SoundEffectsVolume { get => _soundEffectsVolume; set => Set(ref _soundEffectsVolume, Math.Clamp(value, 0, 100)); }
        public bool MusicEnabled { get => _musicEnabled; set => Set(ref _musicEnabled, value); }
        /// <summary>0-100. Kept within that range.</summary>
        public int MusicVolume { get => _musicVolume; set => Set(ref _musicVolume, Math.Clamp(value, 0, 100)); }

        /// <summary>Every setting back to its default (each one that changes raises SettingChanged).</summary>
        public void ResetToDefaults()
        {
            CopyFrom(new GlobalSettings());
        }

        /// <summary>Take every value from another set (each one that changes raises SettingChanged).</summary>
        public void CopyFrom(GlobalSettings other)
        {
            if (other == null) return;
            ShowTurnOrderAtStartOfRound = other.ShowTurnOrderAtStartOfRound;
            ShowDetailedCombatLog = other.ShowDetailedCombatLog;
            ShowDamageCalculations = other.ShowDamageCalculations;
            ShowEnemyStatBlock = other.ShowEnemyStatBlock;
            ConfirmFleeAction = other.ConfirmFleeAction;
            ConfirmConsumeItem = other.ConfirmConsumeItem;
            TextSpeed = other.TextSpeed;
            SoundEffectsEnabled = other.SoundEffectsEnabled;
            SoundEffectsVolume = other.SoundEffectsVolume;
            MusicEnabled = other.MusicEnabled;
            MusicVolume = other.MusicVolume;
        }

        /// <summary>An independent copy (no listeners).</summary>
        public GlobalSettings Clone()
        {
            var copy = new GlobalSettings();
            copy.CopyFrom(this);
            return copy;
        }

        private void Set<T>(ref T field, T value, [CallerMemberName] string name = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return;
            field = value;
            SettingChanged?.Invoke(name);
        }
    }
}
