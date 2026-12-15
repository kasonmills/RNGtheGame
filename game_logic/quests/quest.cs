using System;
using System.Collections.Generic;
using System.Linq;

namespace GameLogic.Quests
{
    /// <summary>
    /// Quest state progression
    /// </summary>
    public enum QuestState
    {
        NotDiscovered,  // Quest exists but player hasn't found it yet
        Available,      // Quest discovered but not accepted
        Accepted,       // Player has accepted the quest
        Completed,      // All objectives met
        Claimed,        // Rewards have been claimed
        Locked          // Waits on earlier quests (Quest.UnlockedByQuestIds) - shown as locked, can't be
                        // accepted or completed until that one is done (Phase 8, saved like the others)
    }

    /// <summary>
    /// Main = the boss quests and the story quests, unlocked in story order; Side = NPC unlock
    /// quests, the apprentice line and everything else (decided 2026-11-24).
    /// </summary>
    public enum QuestCategory
    {
        Main,
        Side
    }

    /// <summary>
    /// Base class for all quests in the game
    /// Tracks objectives, progress, and rewards
    /// </summary>
    public abstract class Quest
    {
        // Quest Identity
        public string QuestId { get; protected set; }
        public string QuestName { get; protected set; }
        public string Description { get; protected set; }

        // Quest State
        public QuestState State { get; set; }  // Public setter for save system

        // Quest Content
        public List<QuestObjective> Objectives { get; protected set; }
        public QuestReward Reward { get; protected set; }

        // Quest Configuration
        public bool RequiresAcceptanceToComplete { get; protected set; }  // True for final boss quest only

        /// <summary>
        /// A thank-you that isn't gold, XP or an item, for the quest log ("Your next upgrade is
        /// free") - null for none (Phase 8 step 4). The reward itself is given elsewhere.
        /// </summary>
        public virtual string ExtraRewardText => null;

        /// <summary>
        /// True if the quest log leaves this quest out while it is Locked (story quests - Phase 8
        /// step 5), instead of showing its title with "Opens later in the story."
        /// </summary>
        public virtual bool HiddenWhileLocked => false;

        /// <summary>Main or Side (Phase 8 step 1). Side unless a quest type says otherwise.</summary>
        public QuestCategory Category { get; protected set; } = QuestCategory.Side;

        /// <summary>
        /// The quests this one waits on (empty for none). While any of them isn't completed this
        /// one is Locked (QuestManager.UpdateLockedQuests unlocks it). Set with LockBehind.
        /// </summary>
        public IReadOnlyList<string> UnlockedByQuestIds { get; private set; } = Array.Empty<string>();

        /// <summary>
        /// Lock this quest until all these quests are completed (story order - e.g. a boss's quest
        /// and the step before). It starts Locked. Null ids are skipped.
        /// </summary>
        protected void LockBehind(params string[] questIds)
        {
            UnlockedByQuestIds = questIds.Where(id => id != null).ToList();
            if (UnlockedByQuestIds.Count > 0)
            {
                State = QuestState.Locked;
            }
        }

        /// <summary>
        /// The quest it waited on is done: Locked becomes Available. True if it changed.
        /// </summary>
        public bool Unlock()
        {
            if (State != QuestState.Locked) return false;
            State = QuestState.Available;
            return true;
        }

        protected Quest(string questId, string questName, string description, QuestReward reward, bool requiresAcceptance = false)
        {
            QuestId = questId;
            QuestName = questName;
            Description = description;
            Reward = reward;
            State = QuestState.NotDiscovered;
            Objectives = new List<QuestObjective>();
            RequiresAcceptanceToComplete = requiresAcceptance;
        }

        /// <summary>
        /// Check if all objectives are completed
        /// </summary>
        public virtual bool AreObjectivesComplete()
        {
            return Objectives.All(obj => obj.IsCompleted);
        }

        /// <summary>
        /// Check if quest can be completed (considers acceptance requirement)
        /// </summary>
        public virtual bool CanComplete()
        {
            if (!AreObjectivesComplete())
                return false;

            // If quest requires acceptance, must be in Accepted state
            if (RequiresAcceptanceToComplete)
                return State == QuestState.Accepted;

            // Otherwise, can complete from any state except NotDiscovered and Locked
            return State != QuestState.NotDiscovered && State != QuestState.Locked;
        }

        /// <summary>
        /// Discover the quest (make it available to player)
        /// </summary>
        public virtual void Discover()
        {
            if (State == QuestState.NotDiscovered)
            {
                State = QuestState.Available;
            }
        }

        /// <summary>
        /// Accept the quest
        /// </summary>
        public virtual void Accept()
        {
            if (State == QuestState.Available)
            {
                State = QuestState.Accepted;
                OnAccepted();
            }
        }

        /// <summary>
        /// Complete the quest
        /// </summary>
        public virtual void Complete()
        {
            if (CanComplete() && State != QuestState.Completed && State != QuestState.Claimed)
            {
                State = QuestState.Completed;
                OnCompleted();
            }
        }

        /// <summary>
        /// Claim quest rewards
        /// </summary>
        public virtual void ClaimRewards()
        {
            if (State == QuestState.Completed)
            {
                State = QuestState.Claimed;
                OnRewardsClaimed();
            }
        }

        /// <summary>
        /// Get overall quest progress percentage
        /// </summary>
        public int GetProgressPercentage()
        {
            if (Objectives.Count == 0) return 0;

            int totalProgress = Objectives.Sum(obj => obj.GetProgressPercentage());
            return totalProgress / Objectives.Count;
        }

        // Console-only screen, commented out 2026-11-10 (no console output - nothing calls it; the Godot screen replaces it). Kept for reference:
        // /// <summary>
        // /// Display quest info to console
        // /// </summary>
        // public virtual void DisplayQuestInfo()
        // {
        //     Console.WriteLine($"═══ {QuestName} ═══");
        //     Console.WriteLine($"Status: {GetStateString()}");
        //     Console.WriteLine($"\n{Description}");
        //
        //     Console.WriteLine("\nObjectives:");
        //     foreach (var objective in Objectives)
        //     {
        //         string checkmark = objective.IsCompleted ? "✓" : " ";
        //         Console.WriteLine($"  [{checkmark}] {objective.Description} ({objective.GetProgressString()})");
        //     }
        //
        //     if (Reward.HasRewards())
        //     {
        //         Console.WriteLine($"\nRewards: {Reward.GetRewardSummary()}");
        //     }
        // }

        /// <summary>
        /// Get quest state as a readable string
        /// </summary>
        public string GetStateString()
        {
            return State switch
            {
                QuestState.NotDiscovered => "Not Discovered",
                QuestState.Available => "Available",
                QuestState.Accepted => "In Progress",
                QuestState.Completed => "Completed",
                QuestState.Claimed => "Claimed",
                QuestState.Locked => "Locked",
                _ => "Unknown"
            };
        }

        /// <summary>
        /// Get a short summary of the quest for lists
        /// </summary>
        public virtual string GetQuestSummary()
        {
            string stateIcon = State switch
            {
                QuestState.Available => "❗",
                QuestState.Accepted => "📝",
                QuestState.Completed => "✓",
                QuestState.Claimed => "✓",
                _ => " "
            };

            int progress = GetProgressPercentage();
            return $"{stateIcon} {QuestName} ({progress}%)";
        }

        // === Virtual methods for subclass customization ===

        /// <summary>
        /// Called when quest is accepted
        /// </summary>
        protected virtual void OnAccepted()
        {
            // Override in subclasses if needed
        }

        /// <summary>
        /// Called when quest is completed
        /// </summary>
        protected virtual void OnCompleted()
        {
            // Override in subclasses if needed
        }

        /// <summary>
        /// Called when rewards are claimed
        /// </summary>
        protected virtual void OnRewardsClaimed()
        {
            // Override in subclasses if needed
        }

        /// <summary>
        /// Update quest progress (called by subclasses)
        /// </summary>
        protected void CheckCompletion()
        {
            if (CanComplete() && State != QuestState.Completed && State != QuestState.Claimed)
            {
                Complete();
            }
        }
    }
}