using System;
using System.Collections.Generic;
using GameLogic.Items;
using GameLogic.Quests;
using GameLogic.Systems;

namespace GameLogic.Data
{
    /// <summary>
    /// Serializable representation of an item for saving
    /// </summary>
    public class SerializedItem
    {
        public string Name { get; set; }
        public int Level { get; set; }
        public int Quantity { get; set; }
        public string ItemType { get; set; } // "Weapon", "Armor", "Consumable", "QuestItem"

        // Weapon-specific
        public int? MinDamage { get; set; }
        public int? MaxDamage { get; set; }
        public int? CritChance { get; set; }
        public int? Accuracy { get; set; }
        public int? Experience { get; set; }
        public int? ExperienceToNextLevel { get; set; }
        public bool? ReadyForUpgrade { get; set; }
        public string Enchant { get; set; }  // The apprentice's enchant (Phase 8 step 3) - null for none / older saves

        // Armor-specific
        public int? Defense { get; set; }
        public int? ArmorExperience { get; set; }
        public int? ArmorExperienceToNextLevel { get; set; }
        public bool? ArmorReadyForUpgrade { get; set; }

        // Consumable-specific
        public string ConsumableType { get; set; }
        public int? EffectPower { get; set; }

        // Ammunition-specific
        public string BoltType { get; set; }

        // Spell component-specific
        public string ComponentType { get; set; }

        // Spell scroll-specific: the spell it teaches (SpellId name)
        public string ScrollSpell { get; set; }

        // Stat potion-specific: the stat (PotionStat name) and who it was made for
        public string PotionStat { get; set; }
        public string PotionFor { get; set; }       // "Player" or a companion's class name
        public string PotionForName { get; set; }   // Their name, for the item's text
    }

    /// <summary>One town spell NPC's offer (SpellOffers): the spells offered, the hidden pick, and whether the scroll was handed over.</summary>
    public class SavedSpellOffer
    {
        public string TeacherId { get; set; }
        public List<string> Offered { get; set; }
        public string Pick { get; set; }
        public bool Claimed { get; set; }
    }

    /// <summary>
    /// Serializable representation of a recruited companion (fighting or benched)
    /// </summary>
    /// <summary>One rolled difficulty extra on a spell's cost (SpellCosts).</summary>
    public class SavedSpellCostExtra
    {
        public string Spell { get; set; }
        public int Slot { get; set; }   // 0-2 the spell's own components, 3 the "any X" slot
        public int Extra { get; set; }
    }

    public class SerializedCompanion
    {
        public string CompanionType { get; set; }  // Class name, e.g. "CompanionRisk"
        public int Level { get; set; }
        public int Experience { get; set; }
        public int Health { get; set; }
        public int MaxHealth { get; set; }
        public bool InFightingParty { get; set; }  // false = benched
        public int? FormationSlot { get; set; }    // 0-1 front, 2-3 back; null (old saves) = placed on load
        public bool StartingItemsGiven { get; set; }
        public int PassiveBonusState { get; set; }
        public bool PlayerControls { get; set; }    // Direct control in fights (Phase 7) - false in older saves
        public bool HumanFormUnlocked { get; set; } // Chance only (Phase 7) - false in older saves
        public string ChanceForm { get; set; }      // Chance only: "Cat" or "Human" - null in older saves (a cat)
        public SerializedItem EquippedWeapon { get; set; }
        public SerializedItem EquippedArmor { get; set; }

        // In the order of CompanionBase.GetCombatAbilities()
        public List<int> AbilityLevels { get; set; } = new List<int>();
        public List<int> AbilityExperience { get; set; } = new List<int>();

        // Permanent stat potions drunk, by stat (Phase 6) - null in older saves. Max HP from them is already in MaxHealth.
        public Dictionary<string, int> StatPotionsDrunk { get; set; }
    }

    /// <summary>
    /// Serializable representation of a quest objective
    /// </summary>
    public class SerializedQuestObjective
    {
        public string Description { get; set; }
        public int CurrentProgress { get; set; }
        public int RequiredProgress { get; set; }
    }

    /// <summary>
    /// Serializable representation of a quest for saving
    /// </summary>
    public class SerializedQuest
    {
        public string QuestId { get; set; }
        public string QuestName { get; set; }
        public string Description { get; set; }
        public string QuestState { get; set; }  // Store as string for compatibility
        public List<SerializedQuestObjective> Objectives { get; set; }

        // Rewards
        public int GoldReward { get; set; }
        public int XPReward { get; set; }
        public List<SerializedItem> RewardItems { get; set; }  // Phase 8 - null in older saves (the quest's own items are kept)

        // Additional data for specific quest types
        public int? TotalGoldEarned { get; set; }  // For GoldCollectionQuest
        public string QuestType { get; set; }  // Type of quest for reconstruction

        public SerializedQuest()
        {
            Objectives = new List<SerializedQuestObjective>();
        }
    }

    /// <summary>
    /// Contains all data needed to save/load a game
    /// </summary>
    public class SaveData
    {
        // Player Info
        public string PlayerName { get; set; }
        public string PlayerClass { get; set; }  // Player's chosen class (Warrior, Rogue, etc.)
        public string PlayerGender { get; set; } // Cosmetic, picked at creation (2026-12-16); null in older saves = Male
        public int Level { get; set; }
        public int Experience { get; set; }
        public int Health { get; set; }
        public int MaxHealth { get; set; }
        public int Gold { get; set; }
        public int? PlayerFormationSlot { get; set; } // 0-1 front, 2-3 back; null (old saves) = placed on load

        // Player Ability (permanent choice)
        public string SelectedAbilityName { get; set; }
        public int SelectedAbilityLevel { get; set; }
        public int SelectedAbilityExperience { get; set; }

        // Spells (Phase 6, 2026-12-04) - null in older saves
        public List<string> KnownSpells { get; set; }
        public string SpellCostsRolledFor { get; set; }              // The difficulty the extras were rolled for
        public List<SavedSpellCostExtra> SpellCostExtras { get; set; } // Only the non-zero ones
        public List<SavedSpellOffer> SpellOffers { get; set; }         // Each spell NPC's offer (Phase 6 step 4) - null in older saves
        public Dictionary<string, int> StatPotionsDrunk { get; set; }  // Permanent stat potions drunk, by stat (Phase 6) - null in older saves
        public int FreeBlacksmithUpgrades { get; set; }  // Owed by the blacksmith (Phase 8) - 0 in older saves

        // Equipment (store full details to reconstruct later)
        public SerializedItem EquippedWeapon { get; set; }
        public SerializedItem EquippedArmor { get; set; }

        // Inventory (list of serialized items with full properties)
        public List<SerializedItem> InventoryItems { get; set; }

        // Every recruited companion, fighting or benched (in roster order)
        public List<SerializedCompanion> Companions { get; set; }

        // Companions who have joined, by class name (Phase 7 step 7). Null in older saves - then the
        // roster counts as met. CompanionsDeclined is only read, from saves made under the 2026-12-15
        // decline rule (since removed): those companions are offered again.
        public List<string> CompanionsMet { get; set; }
        public List<string> CompanionsDeclined { get; set; }

        // Legacy support - keep old weapon/armor names for backward compatibility
        public string EquippedWeaponName { get; set; }
        public string EquippedArmorName { get; set; }
        
        // World State
        public int CurrentMapNodeId { get; set; }
        public int MapSeed { get; set; } // For regenerating the same map
        
        // The final boss has been beaten on this save (the save itself is from just before
        // that fight, so loading lets the player keep playing or fight the final boss again)
        public bool GameCompleted { get; set; }

        // The opening tutorial (intro + Skarn fight) is finished. Saving is refused until it
        // is, so this is always true in a save; stored so the rule isn't hidden (core/ to-do 9).
        // Defaults to true so saves made before this field existed load as finished.
        public bool TutorialCompleted { get; set; } = true;

        // Day/night (2026-11-25): the phase and the real seconds left in it. Saves made before
        // these existed load at day with a full countdown (null time left).
        public bool IsNight { get; set; }
        public double? DayNightSecondsLeft { get; set; }

        // Opened chests by ChestId, with what's still in them because the bag was full (2026-12-16).
        // Null in older saves - no chest opened yet.
        public Dictionary<string, List<SerializedItem>> OpenedChests { get; set; }

        // Timestamps
        public DateTime SaveDate { get; set; }
        public TimeSpan PlayTime { get; set; }

        // Boss Progression
        public List<string> DefeatedBossIds { get; set; }          // IDs of defeated bosses
        public int BossesDefeated { get; set; }                    // Count of unique bosses defeated
        public Dictionary<string, int> BossTimesDefeated { get; set; }  // bossId -> defeat count. Dormant in the MVP (no rematches): not written or read, kept so older saves load and for a possible update/DLC

        // Quest System
        public List<SerializedQuest> Quests { get; set; }          // All quest states and progress
        public string ActiveQuestId { get; set; }                   // Currently focused quest

        // Game Settings
        public DifficultyLevel Difficulty { get; set; }            // Difficulty level (immutable after creation)
        public bool AutoSaveEnabled { get; set; }
        public int AutoSaveIntervalMinutes { get; set; }
        public string RngAlgorithm { get; set; }
        public bool RngStatisticsTracking { get; set; }

        // The global settings (GlobalSettings - display, confirmations, text speed, audio) moved to
        // their own file 2026-12-16 and are no longer written here. Read only from an older save:
        // the first time one is loaded with no settings file yet, these become the global settings
        // (SaveManager.ReadLegacyGlobalSettings). Null in newer saves. ColoredText and UseEmojis
        // were removed (an older save's values are ignored).
        public bool? ShowTurnOrderAtStartOfRound { get; set; }
        public bool? ShowDetailedCombatLog { get; set; }
        public bool? ShowDamageCalculations { get; set; }
        public bool? ShowEnemyStatBlock { get; set; }
        public bool? ConfirmFleeAction { get; set; }
        public bool? ConfirmConsumeItem { get; set; }
        public int? TextSpeed { get; set; }
        public bool? SoundEffectsEnabled { get; set; }
        public int? SoundEffectsVolume { get; set; }
        public bool? MusicEnabled { get; set; }
        public int? MusicVolume { get; set; }

        // Statistics
        public int TotalBattlesFought { get; set; }
        public int BattlesWon { get; set; }
        public int BattlesLost { get; set; }
        public int BattlesFled { get; set; }
        public long TotalDamageDealt { get; set; }
        public long TotalDamageTaken { get; set; }
        public int HighestDamageDealt { get; set; }
        public int CriticalHitsLanded { get; set; }
        public int TotalPlayerDeaths { get; set; }
        public int EnemiesKilled { get; set; }
        public Dictionary<string, int> KillsByEnemyType { get; set; }
        public int BossesDefeatedCount { get; set; }
        public int ArmyCampBestWave { get; set; }   // Most army camp waves beaten in one attempt (2026-11-25)
        // Army camp totals and high scores for the milestone prizes (2026-12-01) - old saves load as 0 / empty
        public int ArmyCampBestSoldiers { get; set; }
        public int ArmyCampAttempts { get; set; }
        public int ArmyCampTotalWaves { get; set; }
        public int ArmyCampTotalSoldiers { get; set; }
        public List<string> ArmyCampMilestonesClaimed { get; set; }
        public int BossAttemptsCount { get; set; }
        public Dictionary<string, int> BossDefeatsDict { get; set; }
        public long TotalGoldEarned { get; set; }
        public long TotalGoldSpent { get; set; }
        public int ItemsBought { get; set; }
        public int ItemsSold { get; set; }
        public long TotalValueBought { get; set; }
        public long TotalValueSold { get; set; }
        public int MostExpensivePurchase { get; set; }
        public string MostExpensivePurchaseName { get; set; }
        public int WeaponUpgradesPerformed { get; set; }
        public int ArmorUpgradesPerformed { get; set; }
        public int HighestWeaponLevel { get; set; }
        public int HighestArmorLevel { get; set; }
        public Dictionary<string, int> WeaponsUsedDict { get; set; }
        public int TotalEquipmentChanges { get; set; }
        public int ConsumablesUsed { get; set; }
        public Dictionary<string, int> ConsumablesByTypeDict { get; set; }
        public int HealingPotionsUsed { get; set; }
        public int RevivalPotionsUsed { get; set; }
        public int AbilitiesActivated { get; set; }
        public int ShopsVisited { get; set; }
        public int NPCsInteracted { get; set; }
        public int QuestsCompletedCount { get; set; }
        public int QuestsAcceptedCount { get; set; }
        public int QuestsClaimedCount { get; set; }
        public int HighestLevelReached { get; set; }
        public long TotalExperienceEarned { get; set; }
        public int LevelsGained { get; set; }
        public DateTime GameStartDate { get; set; }
        public int GameSessions { get; set; }
        public int GamesSaved { get; set; }
        public int GamesLoaded { get; set; }
        public string GameVersion { get; set; }
        public int CurrentWinStreak { get; set; }
        public int LongestWinStreak { get; set; }
        public int FlawlessVictories { get; set; }
        public int CloseCallVictories { get; set; }
        public int PerfectCritRuns { get; set; }

        // Constructor
        public SaveData()
        {
            InventoryItems = new List<SerializedItem>();
            Companions = new List<SerializedCompanion>();
            SaveDate = DateTime.Now;
            DefeatedBossIds = new List<string>();
            BossTimesDefeated = new Dictionary<string, int>();
            Quests = new List<SerializedQuest>();

            // Initialize statistics dictionaries
            KillsByEnemyType = new Dictionary<string, int>();
            BossDefeatsDict = new Dictionary<string, int>();
            WeaponsUsedDict = new Dictionary<string, int>();
            ConsumablesByTypeDict = new Dictionary<string, int>();
            GameStartDate = DateTime.Now;
            GameVersion = "1.0.0";

            // Default settings (will be overridden by actual settings)
            Difficulty = DifficultyLevel.Hard;
            AutoSaveEnabled = true;
            AutoSaveIntervalMinutes = 5;
            RngAlgorithm = "system";
            RngStatisticsTracking = false;
        }
    }
}