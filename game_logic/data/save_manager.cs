using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Linq;
using GameLogic.Entities.NPCs.Companions;
using GameLogic.Entities.Player;
using GameLogic.Items;
using GameLogic.Quests;
using GameLogic.Systems;

namespace GameLogic.Data
{
    /// <summary>
    /// Handles saving and loading game data to/from disk
    /// Uses JSON serialization for human-readable save files
    /// </summary>
    public static class SaveManager
    {
        // Save file location. Internal (not private) and mutable so tests can redirect it
        // to a temp directory - a true `readonly` static field can't be changed via
        // reflection after the type initializes, which is what broke the old test setup.
        internal static string SaveDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "RNGtheGame",
            "Saves"
        );

        private const string SaveFileExtension = ".json";
        private const string AutoSaveFileName = "autosave";
        private const string QuickSaveFileName = "quicksave";

        /// <summary>
        /// Initialize save directory (create if doesn't exist)
        /// </summary>
        public static void Initialize()
        {
            if (!Directory.Exists(SaveDirectory))
            {
                Directory.CreateDirectory(SaveDirectory);
            }
        }

        /// <summary>
        /// Save the current game state to a file
        /// </summary>
        /// <param name="player">The player to save</param>
        /// <param name="saveSlotName">Name of the save slot (e.g., "save1", "autosave")</param>
        /// <param name="bossManager">Boss manager containing boss progression state</param>
        /// <param name="mapManager">Optional map manager to save map state</param>
        /// <param name="questManager">Quest manager containing quest progression state</param>
        /// <param name="gameSettings">Game settings to save</param>
        /// <param name="statistics">Statistics tracker to save</param>
        /// <param name="errorMessage">Why the save failed (for a pop-up), or null on success</param>
        /// <param name="gameCompleted">Whether the final boss has been beaten on this save</param>
        /// <param name="party">The companion roster to save (fighting and benched)</param>
        /// <param name="dayNight">The day/night clock to save (null = day, full countdown)</param>
        /// <returns>True if save was successful</returns>
        public static bool SaveGame(Player player, string saveSlotName, out string errorMessage, Entities.Enemies.Bosses.BossManager bossManager = null, World.MapManager mapManager = null, QuestManager questManager = null, GameSettings gameSettings = null, StatisticsTracker statistics = null, bool gameCompleted = false, PartyManager party = null, DayNightCycle dayNight = null, IReadOnlyDictionary<string, List<Item>> openedChests = null)
        {
            SaveData saveData;
            try
            {
                saveData = CreateSaveData(player, bossManager, mapManager, questManager, gameSettings, statistics, gameCompleted, party, dayNight, openedChests);
            }
            catch (Exception ex)
            {
                errorMessage = $"Could not save the game: {ex.Message}";
                return false;
            }

            return WriteSaveData(saveData, saveSlotName, out errorMessage);
        }

        /// <summary>
        /// Save without asking why it failed (tests, auto-save, quick-save)
        /// </summary>
        public static bool SaveGame(Player player, string saveSlotName, Entities.Enemies.Bosses.BossManager bossManager = null, World.MapManager mapManager = null, QuestManager questManager = null, GameSettings gameSettings = null, StatisticsTracker statistics = null, bool gameCompleted = false)
        {
            return SaveGame(player, saveSlotName, out _, bossManager, mapManager, questManager, gameSettings, statistics, gameCompleted);
        }

        /// <summary>
        /// Build a SaveData of the current game in memory without writing it - e.g. the
        /// snapshot taken when the final boss fight starts, written later with WriteSaveData.
        /// </summary>
        public static SaveData CreateSaveData(Player player, Entities.Enemies.Bosses.BossManager bossManager = null, World.MapManager mapManager = null, QuestManager questManager = null, GameSettings gameSettings = null, StatisticsTracker statistics = null, bool gameCompleted = false, PartyManager party = null, DayNightCycle dayNight = null, IReadOnlyDictionary<string, List<Item>> openedChests = null)
        {
                // Create SaveData from player
                SaveData saveData = CreateSaveDataFromPlayer(player, mapManager);
                saveData.GameCompleted = gameCompleted;

                // Day/night: the phase and the time left in it
                if (dayNight != null)
                {
                    saveData.IsNight = dayNight.IsNight;
                    saveData.DayNightSecondsLeft = dayNight.SecondsLeft;
                }

                // Opened chests by id, with what's still in them (2026-12-16)
                if (openedChests != null)
                {
                    saveData.OpenedChests = openedChests.ToDictionary(
                        pair => pair.Key,
                        pair => pair.Value.Select(SerializeItem).Where(item => item != null).ToList());
                }

                // Save the companion roster
                if (party != null)
                {
                    foreach (var companion in party.RecruitedCompanions.OfType<CompanionBase>())
                    {
                        saveData.Companions.Add(SerializeCompanion(companion));
                    }

                    // Who has joined (Phase 7 step 7). CompanionsDeclined is no longer written - nobody can be turned down (2026-12-16)
                    saveData.CompanionsMet = party.Recruitment.Met.ToList();
                }

                // Save boss progression data
                if (bossManager != null)
                {
                    saveData.DefeatedBossIds = new System.Collections.Generic.List<string>(bossManager.DefeatedBossIds);
                    saveData.BossesDefeated = bossManager.BossesDefeated;

                    // MVP (decided 2026-10-14): no boss rematches, so each boss's repeat count
                    // (TimesDefeated) is not saved. Kept for a possible update/DLC - to bring
                    // rematches back, uncomment this and the matching block in LoadBossManager,
                    // plus ApplyBossScaling in CombatManager.StartCombat.
                    // saveData.BossTimesDefeated = new System.Collections.Generic.Dictionary<string, int>();
                    // foreach (var boss in bossManager.AllBosses.Values)
                    // {
                    //     if (boss.TimesDefeated > 0)
                    //     {
                    //         saveData.BossTimesDefeated[boss.BossId] = boss.TimesDefeated;
                    //     }
                    // }
                }

                // Save quest progression data
                if (questManager != null)
                {
                    saveData.Quests = QuestSerializationHelper.SerializeQuests(questManager);
                    saveData.ActiveQuestId = questManager.ActiveQuestId;
                }

                // Save the per-save settings (the global ones are in their own file since 2026-12-16)
                if (gameSettings != null)
                {
                    saveData.Difficulty = gameSettings.Difficulty;
                    saveData.AutoSaveEnabled = gameSettings.AutoSaveEnabled;
                    saveData.AutoSaveIntervalMinutes = gameSettings.AutoSaveIntervalMinutes;
                    saveData.RngAlgorithm = gameSettings.RngAlgorithm;
                    saveData.RngStatisticsTracking = gameSettings.RngStatisticsTracking;
                }

                // Save statistics
                if (statistics != null)
                {
                    SaveStatisticsToSaveData(saveData, statistics);
                }

                return saveData;
        }

        /// <summary>
        /// Write an already-built SaveData to a save slot. On failure, errorMessage says why
        /// (for a pop-up); null on success.
        /// </summary>
        public static bool WriteSaveData(SaveData saveData, string saveSlotName, out string errorMessage)
        {
            try
            {
                Initialize();

                // Serialize to JSON
                string json = JsonSerializer.Serialize(saveData, new JsonSerializerOptions
                {
                    WriteIndented = true // Pretty print for readability
                });

                // Write to file
                string filePath = GetSaveFilePath(saveSlotName);
                File.WriteAllText(filePath, json);

                errorMessage = null;
                return true;
            }
            catch (Exception ex)
            {
                errorMessage = $"Could not save the game: {ex.Message}";
                return false;
            }
        }

        /// <summary>
        /// Load a game from a save file
        /// </summary>
        /// <param name="saveSlotName">Name of the save slot to load</param>
        /// <returns>SaveData object, or null if load failed</returns>
        public static SaveData LoadGame(string saveSlotName)
        {
            try
            {
                string filePath = GetSaveFilePath(saveSlotName);

                if (!File.Exists(filePath))
                {
                    GameLog.Write($"Save file not found: {filePath}");
                    return null;
                }

                // Read from file
                string json = File.ReadAllText(filePath);

                // Deserialize from JSON
                SaveData saveData = JsonSerializer.Deserialize<SaveData>(json);

                GameLog.Write($"Game loaded successfully from: {filePath}");
                return saveData;
            }
            catch (Exception ex)
            {
                GameLog.Write($"Error loading game: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Create a SaveData object from the current player state
        /// </summary>
        private static SaveData CreateSaveDataFromPlayer(Player player, World.MapManager mapManager = null)
        {
            SaveData data = new SaveData
            {
                PlayerName = player.Name,
                PlayerClass = player.Class.ToString(),  // Save class as string
                PlayerGender = player.Gender.ToString(),
                Level = player.Level,
                Experience = player.Experience,
                Health = player.Health,
                MaxHealth = player.MaxHealth,
                Gold = player.Gold,
                PlayerFormationSlot = Combat.Formation.IsValidSlot(player.FormationSlot) ? player.FormationSlot : (int?)null,
                SaveDate = DateTime.Now,
                PlayTime = player.PlayTime
            };

            // Save map state if provided
            if (mapManager != null)
            {
                data.MapSeed = mapManager.GetMapSeed();
                data.CurrentMapNodeId = mapManager.GetCurrentNodeId();
            }

            // Save equipped items (both new format and legacy format)
            if (player.EquippedWeapon != null)
            {
                data.EquippedWeapon = SerializeItem(player.EquippedWeapon);
                data.EquippedWeaponName = player.EquippedWeapon.Name; // Legacy support
            }

            if (player.EquippedArmor != null)
            {
                data.EquippedArmor = SerializeItem(player.EquippedArmor);
                data.EquippedArmorName = player.EquippedArmor.Name; // Legacy support
            }

            // Save selected ability
            if (player.SelectedAbility != null)
            {
                data.SelectedAbilityName = player.SelectedAbility.Name;
                data.SelectedAbilityLevel = player.SelectedAbility.Level;
                data.SelectedAbilityExperience = player.SelectedAbility.Experience;
            }

            // Spells: what the player knows, and this save's rolled spell costs
            data.KnownSpells = player.Spells.ToSave();
            data.SpellCostsRolledFor = player.SpellCosts.RolledFor?.ToString();
            data.SpellCostExtras = player.SpellCosts.ToSave()
                .Select(extra => new SavedSpellCostExtra { Spell = extra.Spell, Slot = extra.Slot, Extra = extra.Extra })
                .ToList();
            data.SpellOffers = player.SpellOffers.ToSave()
                .Select(offer => new SavedSpellOffer { TeacherId = offer.TeacherId, Offered = offer.Offered, Pick = offer.Pick, Claimed = offer.Claimed })
                .ToList();
            data.StatPotionsDrunk = player.PotionsDrunk.ToSave();
            data.FreeBlacksmithUpgrades = player.FreeBlacksmithUpgrades;

            // Save inventory with full item details
            if (player.Inventory != null && player.Inventory.Items != null)
            {
                foreach (var item in player.Inventory.Items)
                {
                    data.InventoryItems.Add(SerializeItem(item));
                }

                // The component pouch saves in the same list; loading routes them back
                // to the pouch through Inventory.AddItem
                foreach (var component in player.Inventory.Pouch.Stacks)
                {
                    data.InventoryItems.Add(SerializeItem(component));
                }
            }

            return data;
        }

        /// <summary>
        /// Convert a companion to a SerializedCompanion for saving
        /// </summary>
        private static SerializedCompanion SerializeCompanion(CompanionBase companion)
        {
            var serialized = new SerializedCompanion
            {
                CompanionType = companion.GetType().Name,
                Level = companion.Level,
                Experience = companion.Experience,
                Health = companion.Health,
                MaxHealth = companion.MaxHealth,
                InFightingParty = companion.InParty,
                FormationSlot = Combat.Formation.IsValidSlot(companion.FormationSlot) ? companion.FormationSlot : (int?)null,
                StartingItemsGiven = companion.StartingItemsGiven,
                PassiveBonusState = companion.PassiveBonusState,
                PlayerControls = companion.PlayerControls,
                HumanFormUnlocked = (companion as CompanionChance)?.HumanFormUnlocked ?? false,
                ChanceForm = (companion as CompanionChance)?.Form.ToString(),
                EquippedWeapon = companion.EquippedWeapon != null ? SerializeItem(companion.EquippedWeapon) : null,
                EquippedArmor = companion.EquippedArmor != null ? SerializeItem(companion.EquippedArmor) : null,
                StatPotionsDrunk = companion.PotionsDrunk.ToSave()
            };

            foreach (var ability in companion.GetCombatAbilities())
            {
                serialized.AbilityLevels.Add(ability.Level);
                serialized.AbilityExperience.Add(ability.Experience);
            }

            return serialized;
        }

        /// <summary>
        /// Rebuild the companion roster from a save. Companions of an unknown type are skipped.
        /// Old saves with no companions give an empty roster.
        /// </summary>
        public static List<CompanionBase> LoadCompanions(SaveData saveData)
        {
            var companions = new List<CompanionBase>();
            if (saveData?.Companions == null) return companions;

            foreach (var saved in saveData.Companions)
            {
                CompanionBase companion = CompanionRecruitment.Create(saved.CompanionType);
                if (companion == null) continue;

                // Level up from 1 the normal way so speed and level-based abilities match
                companion.RaiseToLevel(saved.Level);
                companion.Experience = saved.Experience;
                companion.MaxHealth = saved.MaxHealth;
                companion.Health = saved.Health;
                companion.InParty = saved.InFightingParty;
                companion.FormationSlot = saved.FormationSlot ?? Combat.Formation.NoSlot;
                companion.StartingItemsGiven = saved.StartingItemsGiven;
                companion.PassiveBonusState = saved.PassiveBonusState;
                companion.PlayerControls = saved.PlayerControls;
                if (companion is CompanionChance chance)
                {
                    chance.RestoreForm(saved.HumanFormUnlocked,
                        Enum.TryParse(saved.ChanceForm, out ChanceForm form) ? form : ChanceForm.Cat);
                }
                companion.EquippedWeapon = DeserializeItem(saved.EquippedWeapon) as Weapon;
                companion.EquippedArmor = DeserializeItem(saved.EquippedArmor) as Armor;
                companion.PotionsDrunk.Restore(saved.StatPotionsDrunk); // Their Max HP is already in saved.MaxHealth

                var abilities = companion.GetCombatAbilities();
                for (int i = 0; i < abilities.Count && i < saved.AbilityLevels.Count; i++)
                {
                    abilities[i].Level = Math.Clamp(saved.AbilityLevels[i], 1, abilities[i].MaxLevel);
                    if (i < saved.AbilityExperience.Count)
                    {
                        abilities[i].Experience = saved.AbilityExperience[i];
                    }
                }

                companions.Add(companion);
            }

            return companions;
        }

        /// <summary>
        /// Convert an Item to a SerializedItem for saving
        /// </summary>
        internal static SerializedItem SerializeItem(Item item)
        {
            var serialized = new SerializedItem
            {
                Name = item.Name,
                Level = item switch
                {
                    Weapon w => w.Level,
                    Armor a => a.Level,
                    Consumable c => c.Level,
                    _ => 1  // Default level for items that don't have levels
                },
                Quantity = item.Quantity
            };

            // Set type and type-specific properties
            if (item is Weapon weapon)
            {
                serialized.ItemType = "Weapon";
                serialized.MinDamage = weapon.MinDamage;
                serialized.MaxDamage = weapon.MaxDamage;
                serialized.CritChance = weapon.CritChance;
                serialized.Accuracy = weapon.Accuracy;
                serialized.Experience = weapon.Experience;
                serialized.ExperienceToNextLevel = weapon.ExperienceToNextLevel;
                serialized.ReadyForUpgrade = weapon.ReadyForUpgrade;
                serialized.Enchant = weapon.Enchant == WeaponEnchant.None ? null : weapon.Enchant.ToString(); // Phase 8 step 3
            }
            else if (item is Armor armor)
            {
                serialized.ItemType = "Armor";
                serialized.Defense = armor.Defense;
                serialized.ArmorExperience = armor.Experience;
                serialized.ArmorExperienceToNextLevel = armor.ExperienceToNextLevel;
                serialized.ArmorReadyForUpgrade = armor.ReadyForUpgrade;
            }
            else if (item is Consumable consumable)
            {
                serialized.ItemType = "Consumable";
                serialized.ConsumableType = consumable.Type.ToString();
                serialized.EffectPower = consumable.EffectPower;
            }
            else if (item is Ammunition ammo)
            {
                serialized.ItemType = "Ammunition";
                serialized.BoltType = ammo.Type.ToString();
            }
            else if (item is SpellComponent component)
            {
                serialized.ItemType = "SpellComponent";
                serialized.ComponentType = component.Type.ToString();
            }
            else if (item is QuestItem)
            {
                serialized.ItemType = "QuestItem";
            }
            else if (item is SpellScroll scroll)
            {
                serialized.ItemType = "SpellScroll";
                serialized.ScrollSpell = scroll.Spell.ToString();
            }
            else if (item is StatPotion potion)
            {
                serialized.ItemType = "StatPotion";
                serialized.PotionStat = potion.Stat.ToString();
                serialized.PotionFor = potion.ForCharacter;
                serialized.PotionForName = potion.ForCharacterName;
            }
            else
            {
                serialized.ItemType = "Item";
            }

            return serialized;
        }

        /// <summary>
        /// Convert a SerializedItem back to an Item
        /// </summary>
        internal static Item DeserializeItem(SerializedItem serialized)
        {
            if (serialized == null)
                return null;

            Item item;

            switch (serialized.ItemType)
            {
                case "Weapon":
                    // Get base weapon from database
                    item = ItemDatabase.GetWeapon(serialized.Name, serialized.Level);
                    // Override with saved stats (preserves custom upgrade choices)
                    if (item is Weapon weapon)
                    {
                        if (serialized.MinDamage.HasValue)
                            weapon.MinDamage = serialized.MinDamage.Value;
                        if (serialized.MaxDamage.HasValue)
                            weapon.MaxDamage = serialized.MaxDamage.Value;
                        if (serialized.CritChance.HasValue)
                            weapon.CritChance = serialized.CritChance.Value;
                        if (serialized.Accuracy.HasValue)
                            weapon.Accuracy = serialized.Accuracy.Value;
                        if (serialized.Experience.HasValue)
                            weapon.Experience = serialized.Experience.Value;

                        // The apprentice's enchant (Phase 8 step 3) - none in older saves
                        if (serialized.Enchant != null && Enum.TryParse<WeaponEnchant>(serialized.Enchant, out var enchant))
                            weapon.Enchant = enchant;

                        // Restore ReadyForUpgrade state if needed
                        weapon.RestoreUpgradeReadyState();
                    }
                    break;

                case "Armor":
                    // Get base armor from database
                    item = ItemDatabase.GetArmor(serialized.Name, serialized.Level);
                    // Override with saved stats (preserves custom upgrade choices)
                    if (item is Armor armor)
                    {
                        if (serialized.Defense.HasValue)
                            armor.Defense = serialized.Defense.Value;
                        if (serialized.ArmorExperience.HasValue)
                            armor.Experience = serialized.ArmorExperience.Value;

                        // Restore ReadyForUpgrade state if needed
                        armor.RestoreUpgradeReadyState();
                    }
                    break;

                case "Consumable":
                    // Get consumable with quantity
                    item = ItemDatabase.GetConsumable(serialized.Name, serialized.Level, serialized.Quantity);
                    break;

                case "Ammunition":
                    item = Enum.TryParse(serialized.BoltType, out BoltType boltType)
                        ? new Ammunition(boltType, serialized.Quantity)
                        : null;
                    break;

                case "SpellComponent":
                    item = Enum.TryParse(serialized.ComponentType, out SpellComponentType componentType)
                        ? new SpellComponent(componentType, serialized.Quantity)
                        : null;
                    break;

                case "QuestItem":
                    item = ItemDatabase.GetQuestItem(serialized.Name);
                    break;

                case "SpellScroll":
                    var scrollSpell = Magic.Spells.FindByName(serialized.ScrollSpell);
                    item = scrollSpell.HasValue ? new SpellScroll(scrollSpell.Value) : null;
                    break;

                case "StatPotion":
                    item = Enum.TryParse(serialized.PotionStat, out Magic.PotionStat potionStat) && !string.IsNullOrEmpty(serialized.PotionFor)
                        ? new StatPotion(potionStat, serialized.PotionFor, serialized.PotionForName ?? serialized.PotionFor)
                        : null;
                    break;

                default:
                    // Fallback to GetItemByName
                    item = ItemDatabase.GetItemByName(serialized.Name, serialized.Level, serialized.Quantity);
                    break;
            }

            // Set quantity if it wasn't set by the database call
            if (item != null && item.Quantity != serialized.Quantity)
            {
                item.Quantity = serialized.Quantity;
            }

            return item;
        }

        /// <summary>
        /// Apply SaveData to a player object
        /// </summary>
        public static void ApplySaveDataToPlayer(SaveData saveData, Player player)
        {
            player.Name = saveData.PlayerName;
            player.Gender = Enum.TryParse(saveData.PlayerGender, out PlayerGender gender) ? gender : PlayerGender.Male; // Older saves: Male

            // Restore player class (parse string to enum)
            if (!string.IsNullOrEmpty(saveData.PlayerClass))
            {
                if (Enum.TryParse<PlayerClass>(saveData.PlayerClass, out PlayerClass playerClass))
                {
                    player.Class = playerClass;
                }
                else
                {
                    GameLog.Write($"Warning: Invalid player class '{saveData.PlayerClass}'. Defaulting to Warrior.");
                    player.Class = PlayerClass.Warrior;
                }
            }

            player.Level = Math.Clamp(saveData.Level, 1, Player.MaxLevel);
            player.Experience = saveData.Experience;
            player.Health = saveData.Health;
            player.MaxHealth = saveData.MaxHealth;
            player.Gold = saveData.Gold;
            player.FormationSlot = saveData.PlayerFormationSlot ?? Combat.Formation.NoSlot;
            player.PlayTime = saveData.PlayTime;

            // Spells (an older save has none - its costs are rolled on load by GameManager)
            player.Spells.Restore(saveData.KnownSpells);
            DifficultyLevel? rolledFor = Enum.TryParse(saveData.SpellCostsRolledFor, out DifficultyLevel parsed) ? parsed : null;
            player.SpellCosts.Restore(rolledFor, saveData.SpellCostExtras?.Select(extra => (extra.Spell, extra.Slot, extra.Extra)));
            player.SpellOffers.Restore(saveData.SpellOffers?.Select(offer => (offer.TeacherId, offer.Offered, offer.Pick, offer.Claimed)));
            player.PotionsDrunk.Restore(saveData.StatPotionsDrunk); // Their Max HP is already in saveData.MaxHealth
            player.FreeBlacksmithUpgrades = saveData.FreeBlacksmithUpgrades;

            // Restore equipped weapon (try new format first, fallback to legacy)
            if (saveData.EquippedWeapon != null)
            {
                player.EquippedWeapon = DeserializeItem(saveData.EquippedWeapon) as Weapon;
            }
            else if (!string.IsNullOrEmpty(saveData.EquippedWeaponName))
            {
                // Legacy support
                player.EquippedWeapon = ItemDatabase.GetWeapon(saveData.EquippedWeaponName);
            }

            // Restore equipped armor (try new format first, fallback to legacy)
            if (saveData.EquippedArmor != null)
            {
                player.EquippedArmor = DeserializeItem(saveData.EquippedArmor) as Armor;
            }
            else if (!string.IsNullOrEmpty(saveData.EquippedArmorName))
            {
                // Legacy support
                player.EquippedArmor = ItemDatabase.GetArmor(saveData.EquippedArmorName);
            }

            // Restore inventory with full item properties
            player.Inventory.Clear();
            if (saveData.InventoryItems != null)
            {
                foreach (var serializedItem in saveData.InventoryItems)
                {
                    Item item = DeserializeItem(serializedItem);
                    if (item == null) continue;

                    // Gear stopped stacking (2026-12-02): an old save's stack of weapons or
                    // armor comes back as that many separate pieces
                    int copies = 1;
                    if (!item.IsStackable && item.Quantity > 1)
                    {
                        copies = item.Quantity;
                        item.Quantity = 1;
                    }

                    player.Inventory.AddItem(item);
                    for (int copy = 1; copy < copies; copy++)
                    {
                        var extra = DeserializeItem(serializedItem);
                        extra.Quantity = 1;
                        player.Inventory.AddItem(extra);
                    }
                }
            }

            // Note: Ability restoration is now handled in Player.LoadFromSave()
            // No need to restore ability here
        }

        /// <summary>
        /// Auto-save the game (convenience method)
        /// </summary>
        public static bool AutoSave(Player player, World.MapManager mapManager = null)
        {
            return SaveGame(player, AutoSaveFileName, bossManager: null, mapManager: mapManager);
        }

        /// <summary>
        /// Quick-save the game (convenience method)
        /// </summary>
        public static bool QuickSave(Player player, World.MapManager mapManager = null)
        {
            return SaveGame(player, QuickSaveFileName, bossManager: null, mapManager: mapManager);
        }

        /// <summary>
        /// Load the auto-save
        /// </summary>
        public static SaveData LoadAutoSave()
        {
            return LoadGame(AutoSaveFileName);
        }

        /// <summary>
        /// Load the quick-save
        /// </summary>
        public static SaveData LoadQuickSave()
        {
            return LoadGame(QuickSaveFileName);
        }

        /// <summary>
        /// Check if a save file exists
        /// </summary>
        public static bool SaveExists(string saveSlotName)
        {
            string filePath = GetSaveFilePath(saveSlotName);
            return File.Exists(filePath);
        }

        /// <summary>
        /// Delete a save file
        /// </summary>
        public static bool DeleteSave(string saveSlotName)
        {
            try
            {
                string filePath = GetSaveFilePath(saveSlotName);
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                    GameLog.Write($"Save file deleted: {filePath}");
                    return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                GameLog.Write($"Error deleting save: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Get list of all save files
        /// </summary>
        public static string[] GetAllSaveFiles()
        {
            Initialize();

            if (!Directory.Exists(SaveDirectory))
            {
                return Array.Empty<string>();
            }

            string[] files = Directory.GetFiles(SaveDirectory, $"*{SaveFileExtension}");

            // Remove path and extension, return just the names
            for (int i = 0; i < files.Length; i++)
            {
                files[i] = Path.GetFileNameWithoutExtension(files[i]);
            }

            return files;
        }

        /// <summary>
        /// Get save file metadata (date, playtime) without loading full save
        /// </summary>
        public static SaveFileInfo GetSaveFileInfo(string saveSlotName)
        {
            try
            {
                string filePath = GetSaveFilePath(saveSlotName);
                if (!File.Exists(filePath))
                {
                    return null;
                }

                // Read and deserialize just to get metadata
                string json = File.ReadAllText(filePath);
                SaveData saveData = JsonSerializer.Deserialize<SaveData>(json);

                return new SaveFileInfo
                {
                    SlotName = saveSlotName,
                    PlayerName = saveData.PlayerName,
                    Level = saveData.Level,
                    SaveDate = saveData.SaveDate,
                    PlayTime = saveData.PlayTime,
                    FilePath = filePath,
                    IsCompleted = saveData.GameCompleted,
                    Difficulty = saveData.Difficulty,
                    BossesDefeated = saveData.DefeatedBossIds?.Count ?? saveData.BossesDefeated,
                    Stats = new SaveStatsSummary
                    {
                        BattlesWon = saveData.BattlesWon,
                        EnemiesKilled = saveData.EnemiesKilled,
                        BossesDefeated = saveData.BossesDefeatedCount,
                        GoldEarned = saveData.TotalGoldEarned,
                        Deaths = saveData.TotalPlayerDeaths,
                        HighestWeaponLevel = saveData.HighestWeaponLevel,
                        PlayTime = saveData.PlayTime
                    }
                };
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Get the full path for a save file
        /// </summary>
        private static string GetSaveFilePath(string saveSlotName)
        {
            return Path.Combine(SaveDirectory, saveSlotName + SaveFileExtension);
        }

        /// <summary>
        /// Load and reconstruct BossManager from save data
        /// </summary>
        /// <param name="data">SaveData containing boss progression</param>
        /// <param name="rng">RNG manager (kept for signature compatibility with callers; no longer used here)</param>
        /// <returns>Reconstructed BossManager</returns>
        public static Entities.Enemies.Bosses.BossManager LoadBossManager(SaveData data, Systems.RNGManager rng)
        {
            var bossManager = new Entities.Enemies.Bosses.BossManager();

            // Register the bosses in fixed story order - the final boss is always
            // derived from this order (the last one registered), not persisted/selected.
            var allBosses = Entities.Enemies.Bosses.BossDefinitions.GetAllBosses();
            bossManager.RegisterBosses(allBosses.ToArray());

            // Restore defeated boss list
            if (data.DefeatedBossIds != null)
            {
                foreach (var bossId in data.DefeatedBossIds)
                {
                    var boss = bossManager.GetBoss(bossId);
                    if (boss != null)
                    {
                        boss.MarkDefeated();
                        bossManager.AddDefeatedBoss(bossId);
                    }
                }
            }

            // Restore boss defeat counts
            bossManager.SetBossesDefeated(data.BossesDefeated);

            // MVP: boss repeat counts are not restored (no rematches - see the save side).
            // Kept for a possible update/DLC:
            // if (data.BossTimesDefeated != null)
            // {
            //     foreach (var kvp in data.BossTimesDefeated)
            //     {
            //         var boss = bossManager.GetBoss(kvp.Key);
            //         if (boss != null)
            //         {
            //             boss.TimesDefeated = kvp.Value;
            //         }
            //     }
            // }

            GameLog.Write($"Boss Progress: {data.BossesDefeated}/{bossManager.TotalBosses} defeated");
            return bossManager;
        }

        /// <summary>
        /// Load settings from save data into a GameSettings object
        /// </summary>
        public static GameSettings LoadSettingsFromSaveData(SaveData saveData)
        {
            if (saveData == null)
                return new GameSettings();

            var settings = new GameSettings
            {
                Difficulty = saveData.Difficulty,
                AutoSaveEnabled = saveData.AutoSaveEnabled,
                AutoSaveIntervalMinutes = saveData.AutoSaveIntervalMinutes,
                RngAlgorithm = saveData.RngAlgorithm,
                RngStatisticsTracking = saveData.RngStatisticsTracking
            };

            return settings;
        }

        /// <summary>
        /// The global settings an older save carried (before they moved to their own file,
        /// 2026-12-16), or null for a newer save that has none. Each one missing keeps its default.
        /// Used once: when a save is loaded and there is no settings file yet.
        /// </summary>
        public static GlobalSettings ReadLegacyGlobalSettings(SaveData saveData)
        {
            if (saveData == null) return null;
            bool any = saveData.ShowTurnOrderAtStartOfRound.HasValue || saveData.ShowDetailedCombatLog.HasValue
                || saveData.ShowDamageCalculations.HasValue || saveData.ShowEnemyStatBlock.HasValue
                || saveData.ConfirmFleeAction.HasValue || saveData.ConfirmConsumeItem.HasValue
                || saveData.TextSpeed.HasValue || saveData.SoundEffectsEnabled.HasValue
                || saveData.SoundEffectsVolume.HasValue || saveData.MusicEnabled.HasValue || saveData.MusicVolume.HasValue;
            if (!any) return null;

            var settings = new GlobalSettings();
            if (saveData.ShowTurnOrderAtStartOfRound.HasValue) settings.ShowTurnOrderAtStartOfRound = saveData.ShowTurnOrderAtStartOfRound.Value;
            if (saveData.ShowDetailedCombatLog.HasValue) settings.ShowDetailedCombatLog = saveData.ShowDetailedCombatLog.Value;
            if (saveData.ShowDamageCalculations.HasValue) settings.ShowDamageCalculations = saveData.ShowDamageCalculations.Value;
            if (saveData.ShowEnemyStatBlock.HasValue) settings.ShowEnemyStatBlock = saveData.ShowEnemyStatBlock.Value;
            if (saveData.ConfirmFleeAction.HasValue) settings.ConfirmFleeAction = saveData.ConfirmFleeAction.Value;
            if (saveData.ConfirmConsumeItem.HasValue) settings.ConfirmConsumeItem = saveData.ConfirmConsumeItem.Value;
            if (saveData.TextSpeed.HasValue) settings.TextSpeed = saveData.TextSpeed.Value;
            if (saveData.SoundEffectsEnabled.HasValue) settings.SoundEffectsEnabled = saveData.SoundEffectsEnabled.Value;
            if (saveData.SoundEffectsVolume.HasValue) settings.SoundEffectsVolume = saveData.SoundEffectsVolume.Value;
            if (saveData.MusicEnabled.HasValue) settings.MusicEnabled = saveData.MusicEnabled.Value;
            if (saveData.MusicVolume.HasValue) settings.MusicVolume = saveData.MusicVolume.Value;
            return settings;
        }

        /// <summary>
        /// Save statistics to save data
        /// </summary>
        public static void SaveStatisticsToSaveData(SaveData saveData, StatisticsTracker stats)
        {
            if (saveData == null || stats == null)
                return;

            // Combat statistics
            saveData.TotalBattlesFought = stats.TotalBattlesFought;
            saveData.BattlesWon = stats.BattlesWon;
            saveData.BattlesLost = stats.BattlesLost;
            saveData.BattlesFled = stats.BattlesFled;
            saveData.TotalDamageDealt = stats.TotalDamageDealt;
            saveData.TotalDamageTaken = stats.TotalDamageTaken;
            saveData.HighestDamageDealt = stats.HighestDamageDealt;
            saveData.CriticalHitsLanded = stats.CriticalHitsLanded;
            saveData.TotalPlayerDeaths = stats.TotalPlayerDeaths;
            saveData.EnemiesKilled = stats.EnemiesKilled;
            saveData.KillsByEnemyType = new System.Collections.Generic.Dictionary<string, int>(stats.KillsByEnemyType);
            saveData.BossesDefeatedCount = stats.BossesDefeated;
            saveData.BossAttemptsCount = stats.BossAttempts;
            saveData.BossDefeatsDict = new System.Collections.Generic.Dictionary<string, int>(stats.BossDefeats);
            saveData.ArmyCampBestWave = stats.ArmyCampBestWave;
            saveData.ArmyCampBestSoldiers = stats.ArmyCampBestSoldiers;
            saveData.ArmyCampAttempts = stats.ArmyCampAttempts;
            saveData.ArmyCampTotalWaves = stats.ArmyCampTotalWaves;
            saveData.ArmyCampTotalSoldiers = stats.ArmyCampTotalSoldiers;
            saveData.ArmyCampMilestonesClaimed = new System.Collections.Generic.List<string>(stats.ArmyCampMilestonesClaimed);

            // Economic statistics
            saveData.TotalGoldEarned = stats.TotalGoldEarned;
            saveData.TotalGoldSpent = stats.TotalGoldSpent;
            saveData.ItemsBought = stats.ItemsBought;
            saveData.ItemsSold = stats.ItemsSold;
            saveData.TotalValueBought = stats.TotalValueBought;
            saveData.TotalValueSold = stats.TotalValueSold;
            saveData.MostExpensivePurchase = stats.MostExpensivePurchase;
            saveData.MostExpensivePurchaseName = stats.MostExpensivePurchaseName;

            // Equipment statistics
            saveData.WeaponUpgradesPerformed = stats.WeaponUpgradesPerformed;
            saveData.ArmorUpgradesPerformed = stats.ArmorUpgradesPerformed;
            saveData.HighestWeaponLevel = stats.HighestWeaponLevel;
            saveData.HighestArmorLevel = stats.HighestArmorLevel;
            saveData.WeaponsUsedDict = new System.Collections.Generic.Dictionary<string, int>(stats.WeaponsUsed);
            saveData.TotalEquipmentChanges = stats.TotalEquipmentChanges;

            // Item usage statistics
            saveData.ConsumablesUsed = stats.ConsumablesUsed;
            saveData.ConsumablesByTypeDict = new System.Collections.Generic.Dictionary<string, int>(stats.ConsumablesByType);
            saveData.HealingPotionsUsed = stats.HealingPotionsUsed;
            saveData.RevivalPotionsUsed = stats.RevivalPotionsUsed;
            saveData.AbilitiesActivated = stats.AbilitiesActivated;

            // Exploration statistics
            saveData.ShopsVisited = stats.ShopsVisited;
            saveData.NPCsInteracted = stats.NPCsInteracted;
            saveData.QuestsCompletedCount = stats.QuestsCompleted;
            saveData.QuestsAcceptedCount = stats.QuestsAccepted;
            saveData.QuestsClaimedCount = stats.QuestsClaimed;

            // Progression statistics
            saveData.HighestLevelReached = stats.HighestLevelReached;
            saveData.TotalExperienceEarned = stats.TotalExperienceEarned;
            saveData.LevelsGained = stats.LevelsGained;

            // Miscellaneous
            saveData.GameStartDate = stats.GameStartDate;
            saveData.GameSessions = stats.GameSessions;
            saveData.GamesSaved = stats.GamesSaved;
            saveData.GamesLoaded = stats.GamesLoaded;
            saveData.GameVersion = stats.GameVersion;

            // Achievements
            saveData.CurrentWinStreak = stats.CurrentWinStreak;
            saveData.LongestWinStreak = stats.LongestWinStreak;
            saveData.FlawlessVictories = stats.FlawlessVictories;
            saveData.CloseCallVictories = stats.CloseCallVictories;
            saveData.PerfectCritRuns = stats.PerfectCritRuns;
        }

        /// <summary>
        /// Load statistics from save data
        /// </summary>
        public static StatisticsTracker LoadStatisticsFromSaveData(SaveData saveData)
        {
            if (saveData == null)
                return new StatisticsTracker();

            var stats = new StatisticsTracker();

            // Combat statistics
            stats.TotalBattlesFought = saveData.TotalBattlesFought;
            stats.BattlesWon = saveData.BattlesWon;
            stats.BattlesLost = saveData.BattlesLost;
            stats.BattlesFled = saveData.BattlesFled;
            stats.TotalDamageDealt = saveData.TotalDamageDealt;
            stats.TotalDamageTaken = saveData.TotalDamageTaken;
            stats.HighestDamageDealt = saveData.HighestDamageDealt;
            stats.CriticalHitsLanded = saveData.CriticalHitsLanded;
            stats.TotalPlayerDeaths = saveData.TotalPlayerDeaths;
            stats.EnemiesKilled = saveData.EnemiesKilled;
            if (saveData.KillsByEnemyType != null)
                stats.KillsByEnemyType = new System.Collections.Generic.Dictionary<string, int>(saveData.KillsByEnemyType);
            stats.BossesDefeated = saveData.BossesDefeatedCount;
            stats.BossAttempts = saveData.BossAttemptsCount;
            if (saveData.BossDefeatsDict != null)
                stats.BossDefeats = new System.Collections.Generic.Dictionary<string, int>(saveData.BossDefeatsDict);
            stats.ArmyCampBestWave = saveData.ArmyCampBestWave;
            stats.ArmyCampBestSoldiers = saveData.ArmyCampBestSoldiers;
            stats.ArmyCampAttempts = saveData.ArmyCampAttempts;
            stats.ArmyCampTotalWaves = saveData.ArmyCampTotalWaves;
            stats.ArmyCampTotalSoldiers = saveData.ArmyCampTotalSoldiers;
            if (saveData.ArmyCampMilestonesClaimed != null)
                stats.ArmyCampMilestonesClaimed = new System.Collections.Generic.List<string>(saveData.ArmyCampMilestonesClaimed);

            // Economic statistics
            stats.TotalGoldEarned = saveData.TotalGoldEarned;
            stats.TotalGoldSpent = saveData.TotalGoldSpent;
            stats.ItemsBought = saveData.ItemsBought;
            stats.ItemsSold = saveData.ItemsSold;
            stats.TotalValueBought = saveData.TotalValueBought;
            stats.TotalValueSold = saveData.TotalValueSold;
            stats.MostExpensivePurchase = saveData.MostExpensivePurchase;
            stats.MostExpensivePurchaseName = saveData.MostExpensivePurchaseName ?? "None";

            // Equipment statistics
            stats.WeaponUpgradesPerformed = saveData.WeaponUpgradesPerformed;
            stats.ArmorUpgradesPerformed = saveData.ArmorUpgradesPerformed;
            stats.HighestWeaponLevel = saveData.HighestWeaponLevel;
            stats.HighestArmorLevel = saveData.HighestArmorLevel;
            if (saveData.WeaponsUsedDict != null)
                stats.WeaponsUsed = new System.Collections.Generic.Dictionary<string, int>(saveData.WeaponsUsedDict);
            stats.TotalEquipmentChanges = saveData.TotalEquipmentChanges;

            // Item usage statistics
            stats.ConsumablesUsed = saveData.ConsumablesUsed;
            if (saveData.ConsumablesByTypeDict != null)
                stats.ConsumablesByType = new System.Collections.Generic.Dictionary<string, int>(saveData.ConsumablesByTypeDict);
            stats.HealingPotionsUsed = saveData.HealingPotionsUsed;
            stats.RevivalPotionsUsed = saveData.RevivalPotionsUsed;
            stats.AbilitiesActivated = saveData.AbilitiesActivated;

            // Exploration statistics
            stats.ShopsVisited = saveData.ShopsVisited;
            stats.NPCsInteracted = saveData.NPCsInteracted;
            stats.QuestsCompleted = saveData.QuestsCompletedCount;
            stats.QuestsAccepted = saveData.QuestsAcceptedCount;
            stats.QuestsClaimed = saveData.QuestsClaimedCount;

            // Progression statistics
            stats.HighestLevelReached = saveData.HighestLevelReached;
            stats.TotalExperienceEarned = saveData.TotalExperienceEarned;
            stats.LevelsGained = saveData.LevelsGained;
            stats.CurrentLevel = saveData.Level;

            // Miscellaneous
            if (saveData.GameStartDate != DateTime.MinValue)
                stats.GameStartDate = saveData.GameStartDate;
            stats.TotalPlayTime = saveData.PlayTime;
            stats.GameSessions = saveData.GameSessions;
            stats.GamesSaved = saveData.GamesSaved;
            stats.GamesLoaded = saveData.GamesLoaded;
            stats.GameVersion = saveData.GameVersion ?? "1.0.0";
            stats.CurrentGold = saveData.Gold;

            // Achievements
            stats.CurrentWinStreak = saveData.CurrentWinStreak;
            stats.LongestWinStreak = saveData.LongestWinStreak;
            stats.FlawlessVictories = saveData.FlawlessVictories;
            stats.CloseCallVictories = saveData.CloseCallVictories;
            stats.PerfectCritRuns = saveData.PerfectCritRuns;

            return stats;
        }
    }

    /// <summary>
    /// Metadata about a save file (for displaying save list)
    /// </summary>
    public class SaveFileInfo
    {
        public string SlotName { get; set; }
        public string PlayerName { get; set; }
        public int Level { get; set; }
        public DateTime SaveDate { get; set; }
        public TimeSpan PlayTime { get; set; }
        public string FilePath { get; set; }

        /// <summary>
        /// The final boss was beaten in this save (decided 2026-11-24, built 2026-12-16) - the load
        /// screen shows a "Completed" marker and the Stats summary. Nothing else unlocks in the MVP.
        /// TODO-GODOT: the marker and summary on the load screen.
        /// </summary>
        public bool IsCompleted { get; set; }
        public DifficultyLevel Difficulty { get; set; }
        public int BossesDefeated { get; set; }

        /// <summary>A few headline statistics for the load screen (shown for a completed save).</summary>
        public SaveStatsSummary Stats { get; set; } = new SaveStatsSummary();

        public override string ToString()
        {
            string completed = IsCompleted ? " [Completed]" : "";
            return $"{SlotName}: {PlayerName} (Lv.{Level}){completed} - {SaveDate:g} - Playtime: {PlayTime:hh\\:mm\\:ss}";
        }
    }

    /// <summary>Headline statistics from a save, for the load screen (SaveFileInfo.Stats - 2026-12-16).</summary>
    public class SaveStatsSummary
    {
        public int BattlesWon { get; set; }
        public int EnemiesKilled { get; set; }
        public int BossesDefeated { get; set; }
        public long GoldEarned { get; set; }
        public int Deaths { get; set; }
        public int HighestWeaponLevel { get; set; }
        public TimeSpan PlayTime { get; set; }
    }

    // === Quest Serialization Helper Methods ===
    public static class QuestSerializationHelper
    {
        /// <summary>
        /// Serialize all quests from QuestManager (saves complete quest data including requirements and rewards)
        /// </summary>
        public static System.Collections.Generic.List<SerializedQuest> SerializeQuests(QuestManager questManager)
        {
            var serializedQuests = new System.Collections.Generic.List<SerializedQuest>();

            foreach (var quest in questManager.AllQuests.Values)
            {
                var serializedQuest = new SerializedQuest
                {
                    QuestId = quest.QuestId,
                    QuestName = quest.QuestName,
                    Description = quest.Description,
                    QuestState = quest.State.ToString(),
                    QuestType = quest.GetType().Name,
                    GoldReward = quest.Reward.Gold,
                    XPReward = quest.Reward.Experience,
                    // The reward items too (Phase 8 step 1 - only gold and XP were saved before)
                    RewardItems = quest.Reward.Items.Select(SaveManager.SerializeItem).ToList()
                };

                // Serialize objectives (includes requirements)
                foreach (var objective in quest.Objectives)
                {
                    serializedQuest.Objectives.Add(new SerializedQuestObjective
                    {
                        Description = objective.Description,
                        CurrentProgress = objective.CurrentProgress,
                        RequiredProgress = objective.RequiredProgress
                    });
                }

                // Save additional data for specific quest types
                if (quest is GoldCollectionQuest goldQuest)
                {
                    serializedQuest.TotalGoldEarned = goldQuest.GetTotalGoldEarned();
                }

                serializedQuests.Add(serializedQuest);
            }

            return serializedQuests;
        }

        /// <summary>
        /// Reconstruct quests from serialized data (rebuilds quests with original RNG values)
        /// </summary>
        public static void ReconstructQuests(QuestManager questManager, System.Collections.Generic.List<SerializedQuest> serializedQuests, Entities.Enemies.Bosses.BossManager bossManager)
        {
            if (serializedQuests == null || questManager == null)
                return;

            foreach (var savedQuest in serializedQuests)
            {
                Quest quest = null;

                // Reconstruct quest based on type
                switch (savedQuest.QuestType)
                {
                    case "BossDefeatQuest":
                        // Extract boss ID from quest ID
                        string bossId = savedQuest.QuestId.Replace("boss_defeat_", "");
                        var boss = bossManager.GetBoss(bossId);
                        if (boss != null)
                        {
                            quest = new BossDefeatQuest(bossId, boss.Name, savedQuest.GoldReward, savedQuest.XPReward);
                        }
                        break;

                    case "FinalBossQuest":
                        var finalBoss = bossManager.GetFinalBoss();
                        if (finalBoss != null)
                        {
                            quest = new FinalBossQuest(finalBoss.BossId, finalBoss.Name);
                        }
                        break;

                    case "NpcUnlockQuest":
                        // Rebuilt from its id (Phase 8 step 2); state, progress and reward items follow below
                        quest = NpcUnlockQuests.CreateById(savedQuest.QuestId);
                        break;

                    case "ApprenticeQuest":
                        // Rebuilt from its step and the boss order (Phase 8 step 3)
                        int apprenticeStep = ApprenticeQuests.StepFromId(savedQuest.QuestId);
                        if (apprenticeStep >= 1 && apprenticeStep <= ApprenticeQuests.Steps)
                        {
                            quest = ApprenticeQuests.Create(apprenticeStep, bossManager);
                        }
                        break;

                    case "StoryQuest":
                        // Rebuilt from its chapter and the boss order (Phase 8 step 5); its stage
                        // is the objective progress restored below
                        int storyChapter = StoryQuests.ChapterFromId(savedQuest.QuestId);
                        if (storyChapter >= 1 && storyChapter <= StoryQuests.ChapterCount(bossManager))
                        {
                            quest = StoryQuests.Create(storyChapter, bossManager);
                        }
                        break;

                    case "LevelQuest":
                        // Extract level from first objective's required progress
                        if (savedQuest.Objectives.Count > 0)
                        {
                            int targetLevel = savedQuest.Objectives[0].RequiredProgress;
                            quest = new LevelQuest(targetLevel, savedQuest.GoldReward, savedQuest.XPReward);
                        }
                        break;

                    case "EnemyKillQuest":
                        // Extract kill count from first objective
                        if (savedQuest.Objectives.Count > 0)
                        {
                            int killCount = savedQuest.Objectives[0].RequiredProgress;
                            quest = new EnemyKillQuest(savedQuest.QuestId, savedQuest.QuestName, killCount, savedQuest.GoldReward, savedQuest.XPReward);
                        }
                        break;

                    case "GoldCollectionQuest":
                        // Extract gold requirement from first objective
                        if (savedQuest.Objectives.Count > 0)
                        {
                            int goldRequired = savedQuest.Objectives[0].RequiredProgress;
                            var goldQuest = new GoldCollectionQuest(goldRequired, savedQuest.GoldReward, savedQuest.XPReward);
                            if (savedQuest.TotalGoldEarned.HasValue)
                            {
                                goldQuest.SetTotalGoldEarned(savedQuest.TotalGoldEarned.Value);
                            }
                            quest = goldQuest;
                        }
                        break;

                    case "WeaponUpgradeQuest":
                        // Extract level from first objective
                        if (savedQuest.Objectives.Count > 0)
                        {
                            int weaponLevel = savedQuest.Objectives[0].RequiredProgress;
                            quest = new WeaponUpgradeQuest(weaponLevel, savedQuest.GoldReward, savedQuest.XPReward);
                        }
                        break;

                    case "EquipmentQuest":
                        // Extract level from description (stored in quest name pattern)
                        if (savedQuest.QuestName.Contains("Level "))
                        {
                            string levelStr = savedQuest.QuestName.Replace("Equip Full Level ", "").Replace("+ Gear", "").Trim();
                            if (int.TryParse(levelStr, out int equipLevel))
                            {
                                quest = new EquipmentQuest(equipLevel, savedQuest.GoldReward, savedQuest.XPReward);
                            }
                        }
                        break;

                    case "ChallengeQuest":
                        // Determine challenge type from quest ID
                        ChallengeType challengeType = ChallengeType.FlawlessVictory;
                        int customReq = 0;

                        if (savedQuest.QuestId.Contains("flawless"))
                            challengeType = ChallengeType.FlawlessVictory;
                        else if (savedQuest.QuestId.Contains("crit"))
                            challengeType = ChallengeType.CriticalMaster;
                        else if (savedQuest.QuestId.Contains("survivor"))
                            challengeType = ChallengeType.Survivor;
                        else if (savedQuest.QuestId.Contains("win_streak"))
                        {
                            challengeType = ChallengeType.WinStreak;
                            if (savedQuest.Objectives.Count > 0)
                                customReq = savedQuest.Objectives[0].RequiredProgress;
                        }

                        quest = new ChallengeQuest(savedQuest.QuestId, savedQuest.QuestName, savedQuest.Description, challengeType, savedQuest.GoldReward, savedQuest.XPReward, customReq);
                        break;
                }

                if (quest != null)
                {
                    // Restore quest state
                    if (Enum.TryParse<QuestState>(savedQuest.QuestState, out QuestState state))
                    {
                        quest.State = state;
                    }

                    // Restore objective progress
                    for (int i = 0; i < savedQuest.Objectives.Count && i < quest.Objectives.Count; i++)
                    {
                        quest.Objectives[i].SetProgress(savedQuest.Objectives[i].CurrentProgress);
                    }

                    // A story quest shows the text of the stage it reached
                    if (quest is StoryQuest storyQuest)
                    {
                        storyQuest.RefreshText();
                    }

                    // Restore the reward items as saved (an older save has none - the quest keeps its own)
                    if (savedQuest.RewardItems != null)
                    {
                        quest.Reward.Items = savedQuest.RewardItems
                            .Select(SaveManager.DeserializeItem)
                            .Where(item => item != null)
                            .ToList();
                    }

                    // Register the reconstructed quest
                    questManager.RegisterQuest(quest);
                }
            }
        }
    }
}