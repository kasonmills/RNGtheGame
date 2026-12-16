using System;
using System.Collections.Generic;
using System.Linq;
using GameLogic.Entities.Player;
using GameLogic.Entities.NPCs;
using GameLogic.World;
using GameLogic.Systems;
using GameLogic.Combat;
using GameLogic.Data;
using GameLogic.Quests;
using GameLogic.Abilities;
using GameLogic.Items;

namespace GameLogic.Core
{
    /// <summary>
    /// Bundle of the long-lived systems built once at boot.
    /// </summary>
    public class GameSystems
    {
        public RNGManager RngManager { get; set; }
        public GameSettings GameSettings { get; set; }
        public StatisticsTracker Statistics { get; set; }
        public MapManager MapManager { get; set; }
        public CombatManager CombatManager { get; set; }
    }

    /// <summary>
    /// Bundle of a play session (new or loaded).
    /// </summary>
    public class GameStartupResult
    {
        public bool Success { get; set; } = true;
        public Player Player { get; set; }
        public Entities.Enemies.Bosses.BossManager BossManager { get; set; }
        public QuestManager QuestManager { get; set; }
        public QuestGiver QuestGiver { get; set; }
        public GameSettings GameSettings { get; set; }
        /// <summary>The global settings an older save carried (null for a newer save) - GameManager seeds the settings file from them once.</summary>
        public GlobalSettings LegacyGlobalSettings { get; set; }
        public StatisticsTracker Statistics { get; set; }
        public bool GameCompleted { get; set; }
        /// <summary>The day/night clock (a new game starts at day; a load restores the save's).</summary>
        public DayNightCycle DayNight { get; set; } = new DayNightCycle();
        public List<Entities.NPCs.Companions.CompanionBase> Companions { get; set; } = new List<Entities.NPCs.Companions.CompanionBase>();
        /// <summary>Companions who have joined; those declined in a 2026-12-15 save (null in older saves).</summary>
        public List<string> CompanionsMet { get; set; }
        public List<string> CompanionsDeclined { get; set; }
        /// <summary>Opened chests by ChestId, with what's still in them (empty in older saves).</summary>
        public Dictionary<string, List<Item>> OpenedChests { get; set; } = new Dictionary<string, List<Item>>();
    }

    /// <summary>
    /// Boots the game's long-lived systems and builds/loads a play session.
    /// Stateless - every method takes what it needs as parameters, so each
    /// is independently testable without a GameManager.
    /// </summary>
    public class GameStartup
    {
        /// <summary>
        /// Initialize all long-lived game systems
        /// </summary>
        public GameSystems InitializeSystems()
        {
            var rngManager = new RNGManager();
            var gameSettings = new GameSettings(); // Initialize with default settings
            var statistics = new StatisticsTracker(); // Initialize statistics tracker
            SaveManager.Initialize(); // Initialize static SaveManager
            var mapManager = new MapManager();
            var combatManager = new CombatManager(rngManager);

            return new GameSystems
            {
                RngManager = rngManager,
                GameSettings = gameSettings,
                Statistics = statistics,
                MapManager = mapManager,
                CombatManager = combatManager
            };
        }

        /// <summary>
        /// Start a brand new game. Takes the player's already-made choices (collected by a
        /// Godot character-creation scene) instead of prompting for them - no console I/O.
        /// The starting weapon is always the set one (StartingWeaponName).
        /// </summary>
        public GameStartupResult CreateNewGame(
            string playerName,
            DifficultyLevel difficulty,
            Ability ability,
            RNGManager rngManager,
            MapManager mapManager,
            GameSettings gameSettings,
            PlayerGender gender = PlayerGender.Male)
        {
            if (string.IsNullOrWhiteSpace(playerName))
            {
                playerName = "Hero";
            }

            var player = new Player(playerName) { Gender = gender }; // Cosmetic (2026-12-16)

            gameSettings.Difficulty = difficulty;
            // The party's max health on this difficulty (Normal 120% ... Unfair 80%); companions
            // copy it when they join (PartyManager.RecruitCompanion)
            player.ApplyMaxHealthMultiplier(GameSettings.GetPartyMaxHealthMultiplier(difficulty));
            player.SetAbility(ability);
            player.EquipWeapon(ItemDatabase.GetWeapon(StartingWeaponName));

            // Register the boss roster in fixed story order (only boss #1, the tutorial
            // fight, exists so far). The final boss is always the last one registered -
            // no separate assignment/selection step needed.
            var bossManager = new Entities.Enemies.Bosses.BossManager();
            var bosses = Entities.Enemies.Bosses.BossDefinitions.GetAllBosses();
            bossManager.RegisterBosses(bosses.ToArray());

            // Initialize quest system
            var questManager = new QuestManager();
            InitializeQuests(questManager, bossManager, rngManager);
            var questGiver = new QuestGiver("Veteran Ranger", questManager, bossManager);

            // Generate starting map
            mapManager.GenerateNewMap();

            return new GameStartupResult
            {
                Player = player,
                BossManager = bossManager,
                QuestManager = questManager,
                QuestGiver = questGiver,
                GameSettings = gameSettings
            };
        }

        /// <summary>
        /// The player's set starting weapon (decided 2026-12-14 - the story needs a set item, so
        /// there's no weapon choice in character creation any more). It isn't on the keep-list
        /// (ItemDatabase.WeaponsInPlay), so it never drops or is stocked.
        /// </summary>
        public const string StartingWeaponName = "woodcutter's axe";

        /// <summary>
        /// Load an existing saved game
        /// </summary>
        public GameStartupResult LoadGame(string saveSlot, RNGManager rngManager, MapManager mapManager)
        {
            SaveData saveData = SaveManager.LoadGame(saveSlot);

            if (saveData == null)
            {
                return new GameStartupResult { Success = false };
            }

            var player = Player.LoadFromSave(saveData);

            // Load game settings from save data
            var gameSettings = SaveManager.LoadSettingsFromSaveData(saveData);

            // The party's max-health multiplier for this difficulty - the saved max health already
            // has it built in, so it's only restored (for future level-ups), not applied again
            double partyHealthMultiplier = GameSettings.GetPartyMaxHealthMultiplier(gameSettings.Difficulty);
            player.RestoreMaxHealthMultiplier(partyHealthMultiplier);
            var companions = SaveManager.LoadCompanions(saveData);
            foreach (var companion in companions)
            {
                companion.RestoreMaxHealthMultiplier(partyHealthMultiplier);
            }

            // Load statistics from save data
            var statistics = SaveManager.LoadStatisticsFromSaveData(saveData);

            // Apply RNG settings
            rngManager.SetStatisticsTracking(gameSettings.RngStatisticsTracking);
            if (!string.IsNullOrEmpty(gameSettings.RngAlgorithm))
            {
                rngManager.SwitchAlgorithm(gameSettings.RngAlgorithm);
            }

            // Load boss manager from save data
            var bossManager = SaveManager.LoadBossManager(saveData, rngManager);

            // Initialize quest system and reconstruct quests from save
            var questManager = new QuestManager();
            if (saveData.Quests != null && saveData.Quests.Count > 0)
            {
                // Reconstruct quests with their original RNG values from save
                QuestSerializationHelper.ReconstructQuests(questManager, saveData.Quests, bossManager);
                questManager.UpdateBossQuestVisibility(bossManager); // Only the next boss's quest shows
                ApprenticeQuests.RegisterMissing(questManager, bossManager); // A save from before them (Phase 8 step 3)
                StoryQuests.RegisterMissing(questManager, bossManager); // Likewise the story quests (Phase 8 step 5)
                questManager.UpdateLockedQuests(); // A story quest whose earlier quest is done (Phase 8)
                NpcUnlockQuests.RegisterMissing(questManager); // A save from before the unlock quests: those NPCs start locked
                if (!string.IsNullOrEmpty(saveData.ActiveQuestId))
                {
                    questManager.SetActiveQuestId(saveData.ActiveQuestId);
                }
            }
            else
            {
                // Fallback: If no quests in save (old save file), initialize new quests
                InitializeQuests(questManager, bossManager, rngManager);
            }
            var questGiver = new QuestGiver("Veteran Ranger", questManager, bossManager);

            // Map layout is fixed, so just regenerate it and restore the player's position
            mapManager.GenerateNewMap();
            mapManager.SetCurrentNode(saveData.CurrentMapNodeId);

            GameLog.Write($"Welcome back, {player.Name}!");

            return new GameStartupResult
            {
                Player = player,
                BossManager = bossManager,
                QuestManager = questManager,
                QuestGiver = questGiver,
                GameSettings = gameSettings,
                LegacyGlobalSettings = SaveManager.ReadLegacyGlobalSettings(saveData),
                Statistics = statistics,
                GameCompleted = saveData.GameCompleted,
                DayNight = new DayNightCycle(saveData.IsNight ? DayPhase.Night : DayPhase.Day, saveData.DayNightSecondsLeft),
                Companions = companions,
                CompanionsMet = saveData.CompanionsMet,
                CompanionsDeclined = saveData.CompanionsDeclined,
                OpenedChests = (saveData.OpenedChests ?? new Dictionary<string, List<SerializedItem>>()).ToDictionary(
                    pair => pair.Key,
                    pair => (pair.Value ?? new List<SerializedItem>()).Select(SaveManager.DeserializeItem).Where(item => item != null).ToList())
            };
        }

        /// <summary>
        /// Descriptive text for a difficulty-select screen (immutable choice per save file).
        /// TODO-GODOT: render as radio buttons + info panel.
        /// Only describes what difficulty actually changes in the game today (rewritten
        /// 2026-11-03; enemy strength and rewards added 2026-11-10; the 2026-11-23 numbers -
        /// split health/damage, enemy accuracy/crit/speed/defense, party max health, Unfair bad
        /// luck, the tutorial cap - added 2026-11-24). The numbers are read from the code
        /// (GameSettings, DifficultyScaler), so the text can't drift from them. The flavour
        /// lines are placeholders for the writing pass.
        /// </summary>
        public static string GetDifficultyDescription(DifficultyLevel difficulty)
        {
            var parts = new List<string>();

            // Enemies
            var scaler = new DifficultyScaler(difficulty);
            int health = (int)Math.Round(scaler.GetHealthMultiplier() * 100);
            int damage = (int)Math.Round(scaler.GetDamageMultiplier() * 100);
            parts.Add(health == 100 && damage == 100
                ? "Enemies are at their full strength."
                : $"Enemies have {health}% health and deal {damage}% damage.");

            var extras = new List<string>();
            int accuracyBonus = DifficultyScaler.GetEnemyAccuracyBonus(difficulty);
            int critBonus = DifficultyScaler.GetEnemyCritBonus(difficulty);
            int speedBonus = DifficultyScaler.GetEnemySpeedBonus(difficulty);
            int defense = (int)Math.Round(DifficultyScaler.GetEnemyDefenseMultiplier(difficulty) * 100);
            if (accuracyBonus > 0) extras.Add($"+{accuracyBonus}% accuracy");
            if (critBonus > 0) extras.Add($"+{critBonus}% crit chance");
            if (speedBonus > 0) extras.Add($"+{speedBonus} speed");
            if (defense != 100) extras.Add($"+{defense - 100}% defense");
            if (extras.Count > 0)
            {
                parts.Add($"They also get {JoinWithAnd(extras)}.");
            }

            // The party
            int partyHealth = (int)Math.Round(GameSettings.GetPartyMaxHealthMultiplier(difficulty) * 100);
            if (partyHealth != 100)
            {
                parts.Add($"Your party has {partyHealth}% max health.");
            }
            int penalty = GameSettings.GetPartyAccuracyPenalty(difficulty);
            parts.Add(penalty == 0
                ? "Your party's attacks land as often as their weapons allow."
                : $"Your party's chance to hit is {penalty}% lower.");
            if (difficulty == DifficultyLevel.Unfair)
            {
                parts.Add($"About 1 in 4 of your party's hit, crit and damage rolls is rolled twice and the worse one is kept.");
            }

            // Rewards
            int xp = (int)Math.Round(scaler.GetXPMultiplier() * 100);
            int gold = (int)Math.Round(scaler.GetGoldMultiplier() * 100);
            parts.Add(xp == 100 && gold == 100
                ? "Fights pay the standard XP and gold."
                : $"Fights pay {xp}% XP and {gold}% gold.");

            // The tutorial cap
            if (DifficultyScaler.GetTutorialDifficulty(difficulty) != difficulty)
            {
                parts.Add($"The opening tutorial fight plays as {DifficultyScaler.GetTutorialDifficulty(difficulty)}.");
            }

            string accuracy = string.Join(" ", parts);

            string flavour = difficulty switch
            {
                DifficultyLevel.Normal => "The gentlest way to play. A good choice for learning the game.",
                DifficultyLevel.Hard => "The intended experience.",
                DifficultyLevel.Difficult => "For players who already know the game well.",
                DifficultyLevel.Unfair => "Luck is rarely on your side.",
                _ => ""
            };

            return $"{flavour} {accuracy} Difficulty can't be changed once the game has started.";
        }

        /// <summary>
        /// "a", "a and b", "a, b and c"
        /// </summary>
        private static string JoinWithAnd(List<string> items)
        {
            if (items.Count <= 1) return items.Count == 1 ? items[0] : "";
            return string.Join(", ", items.Take(items.Count - 1)) + " and " + items[items.Count - 1];
        }

        /// <summary>
        /// Initialize all quests for the game (ONLY called on new game creation)
        /// </summary>
        private void InitializeQuests(QuestManager questManager, Entities.Enemies.Bosses.BossManager bossManager, RNGManager rngManager)
        {
            // Create boss defeat quests for each boss (except final boss)
            foreach (var boss in bossManager.AllBosses.Values)
            {
                if (!bossManager.IsFinalBoss(boss.BossId))
                {
                    // Boss quests: 100 gold + 50 XP per quest (no RNG - these are fixed)
                    // Hidden until this boss is the next one (UpdateBossQuestVisibility below)
                    var bossQuest = new BossDefeatQuest(boss.BossId, boss.Name, 100, 50);
                    questManager.RegisterQuest(bossQuest);
                }
            }

            // Create final boss quest (no RNG - this is fixed). Hidden until she is the next
            // boss, like every boss quest - fixes the spoiler of showing "Defeat [her name]" at
            // game start (decided 2026-11-11: only the next boss's information is ever shown).
            var finalBoss = bossManager.GetFinalBoss();
            if (finalBoss != null)
            {
                var finalQuest = new FinalBossQuest(finalBoss.BossId, finalBoss.Name);
                questManager.RegisterQuest(finalQuest);
            }

            // The NPC unlock quests - one per locked NPC, found by talking to them (Phase 8 step 2)
            NpcUnlockQuests.RegisterMissing(questManager);
            ApprenticeQuests.RegisterMissing(questManager, bossManager); // The apprentice's 4 steps, locked behind their bosses (Phase 8 step 3)
            StoryQuests.RegisterMissing(questManager, bossManager); // One story quest after each boss but the last (Phase 8 step 5)

            // Only the next boss's quest is shown (Skarn's, at a new game)
            questManager.UpdateBossQuestVisibility(bossManager);

            // MVP (decided 2026-11-03): the old job-board side quests (level milestones, kill
            // counts, gold targets, weapon upgrades, equipment, challenges - 19 in all) are
            // switched off. The MVP's side quests are one per shop/NPC, each unlocking that NPC
            // (BACKEND -> "Side quests: one per NPC"). Kept for a possible post-MVP update; to
            // bring them back, uncomment this line:
            // RegisterOldSideQuests(questManager, rngManager);
        }

        /// <summary>
        /// The old job-board side quests - DORMANT for the MVP (see InitializeQuests). Not
        /// called anywhere.
        /// </summary>
        private void RegisterOldSideQuests(QuestManager questManager, RNGManager rngManager)
        {
            // Create level progression quests (no RNG - fixed milestones)
            int[] levelMilestones = { 5, 10, 15, 20, 25 };
            foreach (int level in levelMilestones)
            {
                // Add RNG to rewards: ±20% variation
                int baseGold = level * 50;
                int baseXP = level * 25;
                int gold = ApplyRewardVariation(rngManager, baseGold, 0.2);
                int xp = ApplyRewardVariation(rngManager, baseXP, 0.2);

                var levelQuest = new LevelQuest(level, gold, xp);
                levelQuest.Discover();
                questManager.RegisterQuest(levelQuest);
            }

            // Create enemy kill quests with RNG on requirements and rewards
            // Tier 1: 10 enemies (±6 = 4-16 range)
            int tier1Kills = ApplyRequirementVariation(rngManager, 10, 6);
            int tier1Gold = ApplyRewardVariation(rngManager, 75, 0.3);  // ±30% variation
            int tier1XP = ApplyRewardVariation(rngManager, 40, 0.3);
            var enemyQuest1 = new EnemyKillQuest("kill_tier1_enemies", "Novice Hunter", tier1Kills, tier1Gold, tier1XP);
            enemyQuest1.Discover();
            questManager.RegisterQuest(enemyQuest1);

            // Tier 2: 25 enemies (±6 = 19-31 range)
            int tier2Kills = ApplyRequirementVariation(rngManager, 25, 6);
            int tier2Gold = ApplyRewardVariation(rngManager, 150, 0.3);
            int tier2XP = ApplyRewardVariation(rngManager, 75, 0.3);
            var enemyQuest2 = new EnemyKillQuest("kill_tier2_enemies", "Experienced Hunter", tier2Kills, tier2Gold, tier2XP);
            enemyQuest2.Discover();
            questManager.RegisterQuest(enemyQuest2);

            // Tier 3: 50 enemies (±6 = 44-56 range)
            int tier3Kills = ApplyRequirementVariation(rngManager, 50, 6);
            int tier3Gold = ApplyRewardVariation(rngManager, 300, 0.3);
            int tier3XP = ApplyRewardVariation(rngManager, 150, 0.3);
            var enemyQuest3 = new EnemyKillQuest("kill_tier3_enemies", "Master Hunter", tier3Kills, tier3Gold, tier3XP);
            enemyQuest3.Discover();
            questManager.RegisterQuest(enemyQuest3);

            // Create gold collection quests with RNG on requirements and rewards
            // Tier 1: 500 gold (±6 * 25 = ±150 = 350-650 range)
            int tier1GoldReq = ApplyRequirementVariation(rngManager, 500, 6 * 25);
            int tier1GoldReward = ApplyRewardVariation(rngManager, 100, 0.3);
            int tier1GoldXP = ApplyRewardVariation(rngManager, 50, 0.3);
            var goldQuest1 = new GoldCollectionQuest(tier1GoldReq, tier1GoldReward, tier1GoldXP);
            goldQuest1.Discover();
            questManager.RegisterQuest(goldQuest1);

            // Tier 2: 1000 gold (±150 = 850-1150 range)
            int tier2GoldReq = ApplyRequirementVariation(rngManager, 1000, 150);
            int tier2GoldReward = ApplyRewardVariation(rngManager, 200, 0.3);
            int tier2GoldXP = ApplyRewardVariation(rngManager, 100, 0.3);
            var goldQuest2 = new GoldCollectionQuest(tier2GoldReq, tier2GoldReward, tier2GoldXP);
            goldQuest2.Discover();
            questManager.RegisterQuest(goldQuest2);

            // Tier 3: 2500 gold (±300 = 2200-2800 range)
            int tier3GoldReq = ApplyRequirementVariation(rngManager, 2500, 300);
            int tier3GoldReward = ApplyRewardVariation(rngManager, 500, 0.3);
            int tier3GoldXP = ApplyRewardVariation(rngManager, 250, 0.3);
            var goldQuest3 = new GoldCollectionQuest(tier3GoldReq, tier3GoldReward, tier3GoldXP);
            goldQuest3.Discover();
            questManager.RegisterQuest(goldQuest3);

            // Create weapon upgrade quests with RNG on requirements and rewards
            // Tier 1: Level 5 (±2 = 3-7 range)
            int tier1WeaponLevel = ApplyRequirementVariation(rngManager, 5, 2);
            int tier1WeaponGold = ApplyRewardVariation(rngManager, 150, 0.3);
            int tier1WeaponXP = ApplyRewardVariation(rngManager, 75, 0.3);
            var weaponQuest1 = new WeaponUpgradeQuest(tier1WeaponLevel, tier1WeaponGold, tier1WeaponXP);
            weaponQuest1.Discover();
            questManager.RegisterQuest(weaponQuest1);

            // Tier 2: Level 10 (±3 = 7-13 range)
            int tier2WeaponLevel = ApplyRequirementVariation(rngManager, 10, 3);
            int tier2WeaponGold = ApplyRewardVariation(rngManager, 300, 0.3);
            int tier2WeaponXP = ApplyRewardVariation(rngManager, 150, 0.3);
            var weaponQuest2 = new WeaponUpgradeQuest(tier2WeaponLevel, tier2WeaponGold, tier2WeaponXP);
            weaponQuest2.Discover();
            questManager.RegisterQuest(weaponQuest2);

            // Create equipment quests with RNG on requirements and rewards
            // Tier 1: Level 3 (±1 = 2-4 range)
            int tier1EquipLevel = ApplyRequirementVariation(rngManager, 3, 1);
            int tier1EquipGold = ApplyRewardVariation(rngManager, 100, 0.3);
            int tier1EquipXP = ApplyRewardVariation(rngManager, 50, 0.3);
            var equipQuest1 = new EquipmentQuest(tier1EquipLevel, tier1EquipGold, tier1EquipXP);
            equipQuest1.Discover();
            questManager.RegisterQuest(equipQuest1);

            // Tier 2: Level 5 (±2 = 3-7 range)
            int tier2EquipLevel = ApplyRequirementVariation(rngManager, 5, 2);
            int tier2EquipGold = ApplyRewardVariation(rngManager, 200, 0.3);
            int tier2EquipXP = ApplyRewardVariation(rngManager, 100, 0.3);
            var equipQuest2 = new EquipmentQuest(tier2EquipLevel, tier2EquipGold, tier2EquipXP);
            equipQuest2.Discover();
            questManager.RegisterQuest(equipQuest2);

            // Create challenge quests with RNG on rewards
            int challenge1Gold = ApplyRewardVariation(rngManager, 200, 0.3);
            int challenge1XP = ApplyRewardVariation(rngManager, 100, 0.3);
            var challenge1 = new ChallengeQuest("flawless_victory", "Flawless Victory", "Win a battle without taking any damage. Perfect defense and timing are key!", ChallengeType.FlawlessVictory, challenge1Gold, challenge1XP);
            challenge1.Discover();
            questManager.RegisterQuest(challenge1);

            int challenge2Gold = ApplyRewardVariation(rngManager, 150, 0.3);
            int challenge2XP = ApplyRewardVariation(rngManager, 75, 0.3);
            var challenge2 = new ChallengeQuest("crit_master", "Critical Master", "Land 5 critical hits in a single battle. Show your mastery of precision strikes!", ChallengeType.CriticalMaster, challenge2Gold, challenge2XP);
            challenge2.Discover();
            questManager.RegisterQuest(challenge2);

            int challenge3Gold = ApplyRewardVariation(rngManager, 175, 0.3);
            int challenge3XP = ApplyRewardVariation(rngManager, 90, 0.3);
            var challenge3 = new ChallengeQuest("survivor", "Survivor", "Win a battle with less than 10% health remaining. Live on the edge!", ChallengeType.Survivor, challenge3Gold, challenge3XP);
            challenge3.Discover();
            questManager.RegisterQuest(challenge3);

            // Win streak: 5 battles (±2 = 3-7 range)
            int winStreakReq = ApplyRequirementVariation(rngManager, 5, 2);
            int challenge4Gold = ApplyRewardVariation(rngManager, 250, 0.3);
            int challenge4XP = ApplyRewardVariation(rngManager, 125, 0.3);
            // Update description dynamically based on RNG requirement
            string winStreakDesc = $"Win {winStreakReq} battles in a row without fleeing. Prove your consistency!";
            var challenge4 = new ChallengeQuest("win_streak", "Undefeated", winStreakDesc, ChallengeType.WinStreak, challenge4Gold, challenge4XP, winStreakReq);
            challenge4.Discover();
            questManager.RegisterQuest(challenge4);
        }

        /// <summary>
        /// Apply RNG variation to quest requirements (±variance)
        /// </summary>
        private int ApplyRequirementVariation(RNGManager rngManager, int baseValue, int maxVariance)
        {
            int variation = rngManager.Roll(-maxVariance, maxVariance);
            return Math.Max(1, baseValue + variation); // Ensure minimum of 1
        }

        /// <summary>
        /// Apply percentage-based RNG variation to rewards
        /// </summary>
        private int ApplyRewardVariation(RNGManager rngManager, int baseValue, double variancePercent)
        {
            int maxVariance = (int)(baseValue * variancePercent);
            int variation = rngManager.Roll(-maxVariance, maxVariance);
            return Math.Max(1, baseValue + variation); // Ensure minimum of 1
        }
    }
}
