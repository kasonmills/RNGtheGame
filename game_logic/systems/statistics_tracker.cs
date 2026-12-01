using System;
using System.Collections.Generic;
using System.Linq;
using GameLogic.Combat;
using GameLogic.Entities.Enemies;
using GameLogic.Entities.Enemies.Bosses;
using GameLogic.Items;
using PlayerEntity = GameLogic.Entities.Player.Player;

namespace GameLogic.Systems
{
    /// <summary>
    /// Tracks all player statistics and achievements throughout the game.
    /// Fed by listening (decided 2026-12-01): Connect() subscribes it to the fights
    /// (CombatManager) and to the one stream of everything else (GameEvents). The Record...
    /// methods are its handlers; nothing else needs to call them.
    /// Rules: the whole party counts (crits, damage, kills by the player or any companion); a
    /// fight whose FightRules.CountsForStatistics is false (the army camp's waves) is skipped;
    /// the tutorial fight counts.
    /// </summary>
    public class StatisticsTracker
    {
        // ===== Combat Statistics =====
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
        public Dictionary<string, int> KillsByEnemyType { get; set; } // enemyName -> killCount

        // Boss Statistics
        public int BossesDefeated { get; set; }
        public int BossAttempts { get; set; }
        public Dictionary<string, int> BossDefeats { get; set; } // bossName -> defeatCount

        // ===== Economic Statistics =====
        public long TotalGoldEarned { get; set; }
        public long TotalGoldSpent { get; set; }
        public int CurrentGold { get; set; }
        public int ItemsBought { get; set; }
        public int ItemsSold { get; set; }
        public long TotalValueBought { get; set; }
        public long TotalValueSold { get; set; }
        public int MostExpensivePurchase { get; set; }
        public string MostExpensivePurchaseName { get; set; }

        // ===== Equipment Statistics =====
        public int WeaponUpgradesPerformed { get; set; }
        public int ArmorUpgradesPerformed { get; set; }
        public int HighestWeaponLevel { get; set; }
        public int HighestArmorLevel { get; set; }
        public Dictionary<string, int> WeaponsUsed { get; set; } // weaponName -> timesEquipped
        public int TotalEquipmentChanges { get; set; }

        // ===== Item Usage Statistics =====
        public int ConsumablesUsed { get; set; }
        public Dictionary<string, int> ConsumablesByType { get; set; } // itemName -> useCount
        public int HealingPotionsUsed { get; set; }
        public int RevivalPotionsUsed { get; set; }
        public int AbilitiesActivated { get; set; }

        // ===== Exploration Statistics =====
        public int ShopsVisited { get; set; }
        public int NPCsInteracted { get; set; }
        public int QuestsCompleted { get; set; }
        public int QuestsAccepted { get; set; }
        public int QuestsClaimed { get; set; }

        // ===== Progression Statistics =====
        public int CurrentLevel { get; set; }
        public int HighestLevelReached { get; set; }
        public long TotalExperienceEarned { get; set; }
        public int LevelsGained { get; set; }

        // ===== Miscellaneous Statistics =====
        public DateTime GameStartDate { get; set; }
        public TimeSpan TotalPlayTime { get; set; }
        public int GameSessions { get; set; }
        public int GamesSaved { get; set; }
        public int GamesLoaded { get; set; }
        public string GameVersion { get; set; }

        // ===== Streak/Achievement Statistics =====
        public int CurrentWinStreak { get; set; }
        public int LongestWinStreak { get; set; }

        // ===== Army camp (the endless "test your strength" waves) =====
        // Kept apart from the battle statistics (its waves are sparring). The totals and the
        // claimed list are for the milestone prizes (decided 2026-12-01): single-attempt ones
        // ("reach wave 10") and lifetime ones ("defeat 100 soldiers"), each paid once per save.
        // The milestone list and the prizes themselves are still to be designed.

        /// <summary>The most waves beaten in one army camp attempt on this save.</summary>
        public int ArmyCampBestWave { get; set; }

        /// <summary>The most soldiers defeated in one attempt on this save.</summary>
        public int ArmyCampBestSoldiers { get; set; }

        public int ArmyCampAttempts { get; set; }
        public int ArmyCampTotalWaves { get; set; }
        public int ArmyCampTotalSoldiers { get; set; }

        /// <summary>The ids of the army camp milestones whose prize has been given (once per save).</summary>
        public List<string> ArmyCampMilestonesClaimed { get; set; }

        /// <summary>
        /// An army camp attempt ended with this many waves beaten and soldiers defeated. Adds to
        /// the totals and the high scores. Returns true if the waves are a new best.
        /// </summary>
        public bool RecordArmyCampAttempt(int wavesBeaten, int soldiersDefeated = 0)
        {
            ArmyCampAttempts++;
            ArmyCampTotalWaves += wavesBeaten;
            ArmyCampTotalSoldiers += soldiersDefeated;
            if (soldiersDefeated > ArmyCampBestSoldiers) ArmyCampBestSoldiers = soldiersDefeated;

            if (wavesBeaten <= ArmyCampBestWave) return false;
            ArmyCampBestWave = wavesBeaten;
            return true;
        }

        public bool IsArmyCampMilestoneClaimed(string milestoneId) =>
            ArmyCampMilestonesClaimed.Contains(milestoneId);

        /// <summary>
        /// Mark a milestone's prize as given. Returns false (give nothing) if it already was.
        /// </summary>
        public bool ClaimArmyCampMilestone(string milestoneId)
        {
            if (string.IsNullOrEmpty(milestoneId) || ArmyCampMilestonesClaimed.Contains(milestoneId)) return false;
            ArmyCampMilestonesClaimed.Add(milestoneId);
            return true;
        }
        public int FlawlessVictories { get; set; } // No damage taken
        public int CloseCallVictories { get; set; } // Victory with less than 10% HP
        public int PerfectCritRuns { get; set; } // All attacks were crits in a battle

        /// <summary>
        /// Initialize a new statistics tracker
        /// </summary>
        public StatisticsTracker()
        {
            KillsByEnemyType = new Dictionary<string, int>();
            BossDefeats = new Dictionary<string, int>();
            WeaponsUsed = new Dictionary<string, int>();
            ConsumablesByType = new Dictionary<string, int>();
            ArmyCampMilestonesClaimed = new List<string>();
            GameStartDate = DateTime.Now;
            GameVersion = "1.0.0"; // Update this with actual version
            TotalPlayTime = TimeSpan.Zero;
            GameSessions = 1; // Starting a new game is session 1
        }

        // ===== Combat Tracking Methods =====

        public void RecordBattleStart()
        {
            TotalBattlesFought++;
        }

        public void RecordBattleVictory(int damageDealt, int damageTaken, bool wasFlawless, bool wasCloseCall)
        {
            BattlesWon++;
            TotalDamageDealt += damageDealt;
            TotalDamageTaken += damageTaken;

            CurrentWinStreak++;
            if (CurrentWinStreak > LongestWinStreak)
            {
                LongestWinStreak = CurrentWinStreak;
            }

            if (wasFlawless)
            {
                FlawlessVictories++;
            }

            if (wasCloseCall)
            {
                CloseCallVictories++;
            }
        }

        public void RecordBattleLoss()
        {
            BattlesLost++;
            CurrentWinStreak = 0;
        }

        public void RecordBattleFlee()
        {
            BattlesFled++;
            CurrentWinStreak = 0;
        }

        public void RecordDamageDealt(int damage)
        {
            if (damage > HighestDamageDealt)
            {
                HighestDamageDealt = damage;
            }
        }

        public void RecordCriticalHit()
        {
            CriticalHitsLanded++;
        }

        public void RecordPlayerDeath()
        {
            TotalPlayerDeaths++;
        }

        public void RecordEnemyKill(string enemyName)
        {
            EnemiesKilled++;

            if (KillsByEnemyType.ContainsKey(enemyName))
            {
                KillsByEnemyType[enemyName]++;
            }
            else
            {
                KillsByEnemyType[enemyName] = 1;
            }
        }

        public void RecordBossAttempt()
        {
            BossAttempts++;
        }

        public void RecordBossDefeat(string bossName)
        {
            BossesDefeated++;

            if (BossDefeats.ContainsKey(bossName))
            {
                BossDefeats[bossName]++;
            }
            else
            {
                BossDefeats[bossName] = 1;
            }
        }

        public void RecordPerfectCritRun()
        {
            PerfectCritRuns++;
        }

        // ===== Economic Tracking Methods =====

        public void RecordGoldEarned(int amount)
        {
            TotalGoldEarned += amount;
        }

        public void RecordGoldSpent(int amount)
        {
            TotalGoldSpent += amount;
        }

        // The gold itself is counted from GoldSpent/GoldEarned (Player.GoldChanged), so a purchase
        // or sale here doesn't add to the gold totals again (changed 2026-12-01).
        public void RecordItemPurchase(string itemName, int cost)
        {
            ItemsBought++;
            TotalValueBought += cost;

            if (cost > MostExpensivePurchase)
            {
                MostExpensivePurchase = cost;
                MostExpensivePurchaseName = itemName;
            }
        }

        public void RecordItemSale(string itemName, int value)
        {
            ItemsSold++;
            TotalValueSold += value;
        }

        public void UpdateCurrentGold(int gold)
        {
            CurrentGold = gold;
        }

        // ===== Equipment Tracking Methods =====

        public void RecordWeaponUpgrade()
        {
            WeaponUpgradesPerformed++;
        }

        public void RecordArmorUpgrade()
        {
            ArmorUpgradesPerformed++;
        }

        public void RecordWeaponEquip(string weaponName, int level)
        {
            if (WeaponsUsed.ContainsKey(weaponName))
            {
                WeaponsUsed[weaponName]++;
            }
            else
            {
                WeaponsUsed[weaponName] = 1;
            }

            TotalEquipmentChanges++;

            if (level > HighestWeaponLevel)
            {
                HighestWeaponLevel = level;
            }
        }

        public void RecordArmorEquip(int level)
        {
            TotalEquipmentChanges++;

            if (level > HighestArmorLevel)
            {
                HighestArmorLevel = level;
            }
        }

        // ===== Item Usage Tracking Methods =====

        /// <summary>
        /// A consumable was used. Healing and revival items are counted by their type, not by
        /// words in the name (the healing potions are being renamed to sweets - 2026-12-01).
        /// </summary>
        public void RecordConsumableUse(string itemName, ConsumableType? type = null)
        {
            ConsumablesUsed++;

            if (ConsumablesByType.ContainsKey(itemName))
            {
                ConsumablesByType[itemName]++;
            }
            else
            {
                ConsumablesByType[itemName] = 1;
            }

            if (type == ConsumableType.HealthPotion || type == ConsumableType.HealingPotion)
            {
                HealingPotionsUsed++;
            }
            else if (type == ConsumableType.RevivePotion)
            {
                RevivalPotionsUsed++;
            }
        }

        public void RecordAbilityUse()
        {
            AbilitiesActivated++;
        }

        // ===== Exploration Tracking Methods =====

        public void RecordShopVisit()
        {
            ShopsVisited++;
        }

        public void RecordNPCInteraction()
        {
            NPCsInteracted++;
        }

        public void RecordQuestAccepted()
        {
            QuestsAccepted++;
        }

        public void RecordQuestCompleted()
        {
            QuestsCompleted++;
        }

        public void RecordQuestClaimed()
        {
            QuestsClaimed++;
        }

        // ===== Progression Tracking Methods =====

        public void RecordLevelUp(int newLevel, int experienceGained)
        {
            LevelsGained++;
            CurrentLevel = newLevel;

            if (newLevel > HighestLevelReached)
            {
                HighestLevelReached = newLevel;
            }

            TotalExperienceEarned += experienceGained;
        }

        public void RecordExperienceGained(int experience)
        {
            TotalExperienceEarned += experience;
        }

        public void UpdateCurrentLevel(int level)
        {
            CurrentLevel = level;
            if (level > HighestLevelReached)
            {
                HighestLevelReached = level;
            }
        }

        // ===== Miscellaneous Tracking Methods =====

        public void RecordGameSave()
        {
            GamesSaved++;
        }

        public void RecordGameLoad()
        {
            GamesLoaded++;
            GameSessions++;
        }

        public void UpdatePlayTime(TimeSpan playTime)
        {
            TotalPlayTime = playTime;
        }

        // ===== Listening (2026-12-01) =====

        private CombatManager _combat;
        private GameEvents _events;

        // The fight in progress: whether it counts, and its running totals
        private bool _fightCounts;
        private int _fightDamageDealt;
        private int _fightDamageTaken;
        private int _fightPartyAttacks;
        private int _fightPartyCrits;

        /// <summary>
        /// Start listening to the fights and the game events. Call Disconnect() before this
        /// tracker is replaced (a new game or a load), so the old one stops counting.
        /// </summary>
        public void Connect(CombatManager combat, GameEvents events)
        {
            Disconnect();
            _combat = combat;
            _events = events;

            if (_combat != null)
            {
                _combat.CombatEventOccurred += OnCombatEvent;
                _combat.CombatFinished += OnCombatFinished;
            }
            if (_events != null)
            {
                _events.GameEventOccurred += OnGameEvent;
            }
        }

        public void Disconnect()
        {
            if (_combat != null)
            {
                _combat.CombatEventOccurred -= OnCombatEvent;
                _combat.CombatFinished -= OnCombatFinished;
            }
            if (_events != null)
            {
                _events.GameEventOccurred -= OnGameEvent;
            }
            _combat = null;
            _events = null;
            _fightCounts = false;
        }

        private static bool IsParty(Entities.Entity entity) => entity != null && entity is not EnemyBase;

        private void OnCombatEvent(CombatEvent e)
        {
            if (e.Type == CombatEventType.CombatStarted)
            {
                _fightCounts = _combat.Rules.CountsForStatistics;
                _fightDamageDealt = 0;
                _fightDamageTaken = 0;
                _fightPartyAttacks = 0;
                _fightPartyCrits = 0;

                if (!_fightCounts) return;
                RecordBattleStart();
                if (_combat.Enemies.Any(enemy => enemy is BossEnemy))
                    RecordBossAttempt();
                return;
            }

            if (!_fightCounts) return;

            switch (e.Type)
            {
                case CombatEventType.AttackLanded when IsParty(e.Actor):
                    _fightPartyAttacks++;
                    RecordDamageDealt(e.Amount); // Highest single hit
                    if (e.IsCritical)
                    {
                        _fightPartyCrits++;
                        RecordCriticalHit();
                    }
                    break;

                case CombatEventType.AttackMissed when IsParty(e.Actor):
                    _fightPartyAttacks++;
                    break;

                case CombatEventType.Damaged when e.Target is EnemyBase:
                    _fightDamageDealt += e.Amount; // Any source - hits, abilities, poison
                    break;

                case CombatEventType.Damaged when IsParty(e.Target):
                    _fightDamageTaken += e.Amount;
                    break;

                case CombatEventType.Defeated when e.Target is PlayerEntity:
                    RecordPlayerDeath();
                    break;

                case CombatEventType.ItemUsed when IsParty(e.Actor) && e.Item != null:
                    RecordConsumableUse(e.Item.Name, (e.Item as Consumable)?.Type);
                    break;

                case CombatEventType.AbilityUsed when IsParty(e.Actor):
                    RecordAbilityUse();
                    break;
            }
        }

        private void OnCombatFinished(CombatResult result)
        {
            if (!_fightCounts) return;
            _fightCounts = false;

            switch (result.Outcome)
            {
                case CombatOutcome.Won:
                case CombatOutcome.OpponentFled:
                    var player = _combat.Player;
                    bool closeCall = player != null && player.MaxHealth > 0 && player.Health < player.MaxHealth * 0.1;
                    RecordBattleVictory(_fightDamageDealt, _fightDamageTaken, _fightDamageTaken == 0, closeCall);

                    if (_fightPartyAttacks > 0 && _fightPartyCrits == _fightPartyAttacks)
                        RecordPerfectCritRun();

                    // Counted from the result, not from each Defeated event, so an enemy that is
                    // revived mid-fight (the Cyclops Brothers) isn't counted twice
                    foreach (var enemy in result.DefeatedEnemies)
                    {
                        if (enemy is BossEnemy boss)
                            RecordBossDefeat(boss.Name);
                        else
                            RecordEnemyKill(enemy.TypeName); // "Goblin", not "Grik the Goblin"
                    }
                    break;

                case CombatOutcome.Lost:
                    RecordBattleLoss();
                    break;

                case CombatOutcome.PartyFled:
                    RecordBattleFlee();
                    break;
            }
        }

        private void OnGameEvent(GameEvent e)
        {
            switch (e.Type)
            {
                case GameEventType.GoldEarned: RecordGoldEarned(e.Amount); break;
                case GameEventType.GoldSpent: RecordGoldSpent(e.Amount); break;
                case GameEventType.ExperienceGained: RecordExperienceGained(e.Amount); break;
                case GameEventType.LeveledUp: RecordLevelUp(e.Level, 0); break;
                case GameEventType.WeaponEquipped: RecordWeaponEquip(e.Item?.Name ?? "Unknown", e.Level); break;
                case GameEventType.ArmorEquipped: RecordArmorEquip(e.Level); break;
                case GameEventType.ItemBought: RecordItemPurchase(e.Item?.Name ?? "Unknown", e.Amount); break;
                case GameEventType.ItemSold: RecordItemSale(e.Item?.Name ?? "Unknown", e.Amount); break;
                case GameEventType.ShopVisited: RecordShopVisit(); break;
                case GameEventType.WeaponUpgraded:
                    RecordWeaponUpgrade();
                    if (e.Level > HighestWeaponLevel) HighestWeaponLevel = e.Level;
                    break;
                case GameEventType.ArmorUpgraded:
                    RecordArmorUpgrade();
                    if (e.Level > HighestArmorLevel) HighestArmorLevel = e.Level;
                    break;
                case GameEventType.NpcTalkedTo: RecordNPCInteraction(); break;
                case GameEventType.QuestAccepted: RecordQuestAccepted(); break;
                case GameEventType.QuestCompleted: RecordQuestCompleted(); break;
                case GameEventType.QuestClaimed: RecordQuestClaimed(); break;
                case GameEventType.GameSaved: RecordGameSave(); break;
                case GameEventType.GameLoaded: RecordGameLoad(); break;
            }
        }

        // ===== Calculated Statistics =====

        public double GetWinRate()
        {
            if (TotalBattlesFought == 0) return 0;
            return (double)BattlesWon / TotalBattlesFought * 100;
        }

        public double GetAverageDamagePerBattle()
        {
            if (BattlesWon == 0) return 0;
            return (double)TotalDamageDealt / BattlesWon;
        }

        public long GetNetGold()
        {
            return TotalGoldEarned - TotalGoldSpent;
        }

        public double GetBossWinRate()
        {
            if (BossAttempts == 0) return 0;
            return (double)BossesDefeated / BossAttempts * 100;
        }

        public string GetMostKilledEnemy()
        {
            if (KillsByEnemyType.Count == 0) return "None";
            return KillsByEnemyType.OrderByDescending(x => x.Value).First().Key;
        }

        public int GetMostKilledEnemyCount()
        {
            if (KillsByEnemyType.Count == 0) return 0;
            return KillsByEnemyType.OrderByDescending(x => x.Value).First().Value;
        }

        public string GetFavoriteWeapon()
        {
            if (WeaponsUsed.Count == 0) return "None";
            return WeaponsUsed.OrderByDescending(x => x.Value).First().Key;
        }

        public string GetMostUsedConsumable()
        {
            if (ConsumablesByType.Count == 0) return "None";
            return ConsumablesByType.OrderByDescending(x => x.Value).First().Key;
        }

        public string GetFormattedPlayTime()
        {
            if (TotalPlayTime.TotalHours >= 1)
            {
                return $"{(int)TotalPlayTime.TotalHours}h {TotalPlayTime.Minutes}m";
            }
            else if (TotalPlayTime.TotalMinutes >= 1)
            {
                return $"{(int)TotalPlayTime.TotalMinutes}m {TotalPlayTime.Seconds}s";
            }
            else
            {
                return $"{TotalPlayTime.Seconds}s";
            }
        }
    }
}