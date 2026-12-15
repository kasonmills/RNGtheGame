using System;
using System.Collections.Generic;
using System.Linq;

namespace GameLogic.Quests
{
    /// <summary>
    /// Manages all quests in the game
    /// Tracks quest states, active quest, and handles quest progression
    /// </summary>
    public class QuestManager
    {
        // A quest changed state - accepted, completed or claimed (statistics, 2026-12-01; the
        // quest rework uses it too). The quest id and its new state.
        public event Action<string, QuestState> QuestStateChanged;

        // Quest Storage
        private Dictionary<string, Quest> _allQuests;
        private string _activeQuestId;  // Currently focused quest

        // Public Getters
        public Dictionary<string, Quest> AllQuests => _allQuests;
        public string ActiveQuestId => _activeQuestId;

        public QuestManager()
        {
            _allQuests = new Dictionary<string, Quest>();
            _activeQuestId = null;
        }

        /// <summary>
        /// Register a quest in the system
        /// </summary>
        public void RegisterQuest(Quest quest)
        {
            if (!_allQuests.ContainsKey(quest.QuestId))
            {
                _allQuests[quest.QuestId] = quest;
            }
        }

        /// <summary>
        /// Register multiple quests at once
        /// </summary>
        public void RegisterQuests(params Quest[] quests)
        {
            foreach (var quest in quests)
            {
                RegisterQuest(quest);
            }
        }

        /// <summary>
        /// Get a quest by ID
        /// </summary>
        public Quest GetQuest(string questId)
        {
            _allQuests.TryGetValue(questId, out Quest quest);
            return quest;
        }

        /// <summary>
        /// Discover a quest (make it available to player)
        /// </summary>
        public void DiscoverQuest(string questId)
        {
            var quest = GetQuest(questId);
            if (quest != null)
            {
                quest.Discover();
            }
        }

        /// <summary>
        /// Accept a quest
        /// </summary>
        public bool AcceptQuest(string questId)
        {
            var quest = GetQuest(questId);
            if (quest != null && quest.State == QuestState.Available)
            {
                quest.Accept();
                QuestStateChanged?.Invoke(quest.QuestId, QuestState.Accepted);

                // Set as active quest if no active quest
                if (string.IsNullOrEmpty(_activeQuestId))
                {
                    SetActiveQuest(questId);
                }

                return true;
            }
            return false;
        }

        /// <summary>
        /// Complete a quest (if objectives are met)
        /// </summary>
        public bool CompleteQuest(string questId)
        {
            var quest = GetQuest(questId);
            if (quest != null && quest.CanComplete())
            {
                quest.Complete();
                QuestStateChanged?.Invoke(quest.QuestId, QuestState.Completed);
                UpdateLockedQuests();
                return true;
            }
            return false;
        }

        /// <summary>
        /// Unlock every Locked quest whose earlier quests (UnlockedByQuestIds) are all completed or
        /// claimed - story order (Phase 8 step 1). Each one unlocked raises QuestStateChanged
        /// (Available). Runs after completions, boss wins and loading; safe to call any time.
        /// </summary>
        public void UpdateLockedQuests()
        {
            // One pass is enough - an unlock only makes a quest Available, never completes one
            foreach (var quest in _allQuests.Values.Where(q => q.State == QuestState.Locked).ToList())
            {
                bool allDone = quest.UnlockedByQuestIds.Count > 0 && quest.UnlockedByQuestIds.All(id =>
                {
                    var before = GetQuest(id);
                    return before != null && (before.State == QuestState.Completed || before.State == QuestState.Claimed);
                });
                if (allDone && quest.Unlock())
                {
                    QuestStateChanged?.Invoke(quest.QuestId, QuestState.Available);
                }
            }
        }

        /// <summary>
        /// The quest log as data for the Godot screen (Phase 8 step 4): every quest found so far
        /// (not NotDiscovered), Main first then Side, and within each: rewards to claim, in
        /// progress, to accept, locked, claimed. Pass a category for one list. Locked quests show
        /// only their title (QuestView); a locked story quest isn't listed at all. A snapshot - ask again after QuestStateChanged.
        /// </summary>
        public List<QuestView> GetQuestLog(QuestCategory? category = null)
        {
            return _allQuests.Values
                .Where(q => q.State != QuestState.NotDiscovered)
                .Where(q => !(q.State == QuestState.Locked && q.HiddenWhileLocked))
                .Where(q => category == null || q.Category == category)
                .OrderBy(q => q.Category)
                .ThenBy(q => QuestView.SortOrder(q.State))
                .ThenBy(q => q.QuestName)
                .Select(q => QuestView.From(q, q.QuestId == _activeQuestId))
                .ToList();
        }

        /// <summary>One quest as data for the screen, or null if it doesn't exist or isn't found yet.</summary>
        public QuestView GetQuestView(string questId)
        {
            var quest = GetQuest(questId);
            return quest == null || quest.State == QuestState.NotDiscovered || (quest.State == QuestState.Locked && quest.HiddenWhileLocked)
                ? null : QuestView.From(quest, questId == _activeQuestId);
        }

        /// <summary>Every quest in one category (Main or Side), whatever its state.</summary>
        public List<Quest> GetQuestsByCategory(QuestCategory category)
        {
            return _allQuests.Values.Where(q => q.Category == category).ToList();
        }

        /// <summary>
        /// Claim quest rewards
        /// </summary>
        public QuestReward ClaimQuestRewards(string questId)
        {
            var quest = GetQuest(questId);
            if (quest != null && quest.State == QuestState.Completed)
            {
                quest.ClaimRewards();
                QuestStateChanged?.Invoke(quest.QuestId, QuestState.Claimed);

                // Clear active quest if this was it
                if (_activeQuestId == questId)
                {
                    _activeQuestId = null;
                }

                return quest.Reward;
            }
            return null;
        }

        /// <summary>
        /// Set the active/focused quest
        /// </summary>
        public void SetActiveQuest(string questId)
        {
            var quest = GetQuest(questId);
            if (quest != null && (quest.State == QuestState.Accepted || quest.State == QuestState.Available))
            {
                _activeQuestId = questId;
            }
        }

        /// <summary>
        /// Clear active quest
        /// </summary>
        public void ClearActiveQuest()
        {
            _activeQuestId = null;
        }

        /// <summary>
        /// Get the currently active quest
        /// </summary>
        public Quest GetActiveQuest()
        {
            if (string.IsNullOrEmpty(_activeQuestId))
                return null;

            return GetQuest(_activeQuestId);
        }

        /// <summary>
        /// Get all quests with a specific state
        /// </summary>
        public List<Quest> GetQuestsByState(QuestState state)
        {
            return _allQuests.Values.Where(q => q.State == state).ToList();
        }

        /// <summary>
        /// Get all available quests
        /// </summary>
        public List<Quest> GetAvailableQuests()
        {
            return GetQuestsByState(QuestState.Available);
        }

        /// <summary>
        /// Get all accepted quests
        /// </summary>
        public List<Quest> GetAcceptedQuests()
        {
            return GetQuestsByState(QuestState.Accepted);
        }

        /// <summary>
        /// Get all completed quests (not yet claimed)
        /// </summary>
        public List<Quest> GetCompletedQuests()
        {
            return GetQuestsByState(QuestState.Completed);
        }

        /// <summary>
        /// Get all claimed quests
        /// </summary>
        public List<Quest> GetClaimedQuests()
        {
            return GetQuestsByState(QuestState.Claimed);
        }

        /// <summary>
        /// Check all quests to see if any can auto-complete
        /// (for retroactive completion feature)
        /// </summary>
        public void CheckQuestCompletion()
        {
            foreach (var quest in _allQuests.Values)
            {
                if (quest.CanComplete() && quest.State != QuestState.Completed && quest.State != QuestState.Claimed)
                {
                    quest.Complete();
                    QuestStateChanged?.Invoke(quest.QuestId, QuestState.Completed);
                }
            }
            UpdateLockedQuests();
        }

        // Console-only screen, commented out 2026-11-10 (no console output - nothing calls it; the Godot screen replaces it). Kept for reference:
        // /// <summary>
        // /// Display quest log
        // /// </summary>
        // public void DisplayQuestLog()
        // {
        //     Console.Clear();
        //     Console.WriteLine("═══════════════════════════════════════");
        //     Console.WriteLine("            QUEST LOG");
        //     Console.WriteLine("═══════════════════════════════════════\n");
        //
        //     var activeQuests = GetAcceptedQuests();
        //     var completedQuests = GetCompletedQuests();
        //     var claimedQuests = GetClaimedQuests();
        //
        //     // Active Quests
        //     if (activeQuests.Count > 0)
        //     {
        //         Console.WriteLine("═══ ACTIVE QUESTS ═══");
        //         foreach (var quest in activeQuests)
        //         {
        //             string activeMarker = quest.QuestId == _activeQuestId ? "★ " : "  ";
        //             Console.WriteLine($"{activeMarker}{quest.GetQuestSummary()}");
        //         }
        //         Console.WriteLine();
        //     }
        //
        //     // Completed Quests (awaiting claim)
        //     if (completedQuests.Count > 0)
        //     {
        //         Console.WriteLine("═══ COMPLETED QUESTS (Claim Rewards) ═══");
        //         foreach (var quest in completedQuests)
        //         {
        //             Console.WriteLine($"  {quest.GetQuestSummary()}");
        //         }
        //         Console.WriteLine();
        //     }
        //
        //     // Claimed Quests
        //     if (claimedQuests.Count > 0)
        //     {
        //         Console.WriteLine("═══ CLAIMED QUESTS ═══");
        //         foreach (var quest in claimedQuests)
        //         {
        //             Console.WriteLine($"  {quest.QuestName}");
        //         }
        //         Console.WriteLine();
        //     }
        //
        //     if (activeQuests.Count == 0 && completedQuests.Count == 0 && claimedQuests.Count == 0)
        //     {
        //         Console.WriteLine("No quests in progress.");
        //         Console.WriteLine("Visit the Job Board or talk to NPCs to find quests!\n");
        //     }
        //
        //     Console.WriteLine("═══════════════════════════════════════");
        // }

        // Console-only screen, commented out 2026-11-10 (no console output - nothing calls it; the Godot screen replaces it). Kept for reference:
        // /// <summary>
        // /// Display active quest tracker (for HUD/status display)
        // /// </summary>
        // public void DisplayActiveQuestTracker()
        // {
        //     var activeQuest = GetActiveQuest();
        //     if (activeQuest == null)
        //     {
        //         Console.WriteLine("No active quest tracked.");
        //         return;
        //     }
        //
        //     Console.WriteLine($"═══ ACTIVE QUEST: {activeQuest.QuestName} ═══");
        //     foreach (var objective in activeQuest.Objectives)
        //     {
        //         string checkmark = objective.IsCompleted ? "✓" : " ";
        //         Console.WriteLine($"  [{checkmark}] {objective.Description} ({objective.GetProgressString()})");
        //     }
        // }

        /// <summary>
        /// Get quest progress summary
        /// </summary>
        public string GetQuestProgressSummary()
        {
            int totalQuests = _allQuests.Count;
            int completedCount = GetCompletedQuests().Count + GetClaimedQuests().Count;
            int activeCount = GetAcceptedQuests().Count;

            return $"Quests: {completedCount}/{totalQuests} completed | {activeCount} active";
        }

        /// <summary>
        /// Show only the next boss's quest (decided 2026-11-11): the quest for the next boss the
        /// player hasn't beaten (BossManager.GetNextBoss) is discovered; quests for every boss
        /// after it stay hidden (NotDiscovered), so nothing about a later boss - not even its
        /// name - shows before it is the next one. Quests for bosses already beaten are left as
        /// they are. Also hides a later boss's quest that was shown but never accepted (saves
        /// from before this rule). Call at a new game, after loading, and after a boss is beaten.
        /// </summary>
        public void UpdateBossQuestVisibility(Entities.Enemies.Bosses.BossManager bossManager)
        {
            if (bossManager == null) return;

            string nextBossId = bossManager.GetNextBoss()?.BossId;

            foreach (var quest in _allQuests.Values)
            {
                string bossId = quest switch
                {
                    BossDefeatQuest bossQuest => bossQuest.BossId,
                    FinalBossQuest finalQuest => finalQuest.FinalBossId,
                    _ => null
                };
                if (bossId == null || bossManager.IsBossDefeated(bossId)) continue;

                if (bossId == nextBossId)
                {
                    quest.Discover();
                }
                else if (quest.State == QuestState.Available)
                {
                    quest.State = QuestState.NotDiscovered; // A later boss - hidden until it is next
                }
            }
        }

        /// <summary>
        /// Update every boss-related quest's progress when a boss is defeated. Call this
        /// (alongside UpdateBossQuestVisibility) right after a boss fight is won.
        /// </summary>
        public void NotifyBossDefeated(string bossId)
        {
            foreach (var quest in _allQuests.Values)
            {
                switch (quest)
                {
                    case BossDefeatQuest bossQuest:
                        bossQuest.OnBossDefeated(bossId);
                        break;
                    case FinalBossQuest finalQuest when finalQuest.FinalBossId == bossId:
                        finalQuest.OnFinalBossDefeated();
                        break;
                }
            }
            UpdateLockedQuests(); // A story quest may wait on a boss quest
        }

        /// <summary>
        /// Reset all quests (for new game)
        /// </summary>
        public void Reset()
        {
            _allQuests.Clear();
            _activeQuestId = null;
        }

        // === Setter Methods for Save System ===

        /// <summary>
        /// Set quest state (used when loading from save)
        /// </summary>
        public void SetQuestState(string questId, QuestState state)
        {
            var quest = GetQuest(questId);
            if (quest != null)
            {
                quest.State = state; // State has a public setter for the save system (was reflection)
            }
        }

        /// <summary>
        /// Set objective progress (used when loading from save)
        /// </summary>
        public void SetObjectiveProgress(string questId, int objectiveIndex, int progress)
        {
            var quest = GetQuest(questId);
            if (quest != null && objectiveIndex < quest.Objectives.Count)
            {
                quest.Objectives[objectiveIndex].SetProgress(progress);
            }
        }

        /// <summary>
        /// Set active quest ID (used when loading from save)
        /// </summary>
        public void SetActiveQuestId(string questId)
        {
            _activeQuestId = questId;
        }
    }
}