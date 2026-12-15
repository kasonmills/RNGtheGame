using System.Collections.Generic;
using System.Linq;

namespace GameLogic.Quests
{
    /// <summary>
    /// One objective line for the quest log, ready to show.
    /// </summary>
    public class QuestObjectiveView
    {
        public string Text { get; init; }
        public int Current { get; init; }
        public int Required { get; init; }
        public bool Done { get; init; }

        /// <summary>"2/3" - for objectives that count; empty for a single step (Required 1).</summary>
        public string ProgressText => Required > 1 ? $"{Current}/{Required}" : "";
    }

    /// <summary>
    /// Everything the quest log shows about one quest, as plain data (Phase 8 step 4, built
    /// 2026-12-15 - "quest text as data"). Read-only: a snapshot made by QuestManager.GetQuestLog /
    /// GetQuestView - make a new one after anything changes (QuestStateChanged).
    /// A Locked quest shows its title only - no description, objectives or rewards, so nothing
    /// about later story or bosses shows early (my default). Quests not found yet aren't listed.
    /// </summary>
    public class QuestView
    {
        /// <summary>The text a Locked quest shows instead of its description.</summary>
        public const string LockedText = "Opens later in the story.";

        public string QuestId { get; init; }
        public string Title { get; init; }
        public string Description { get; init; }
        public QuestCategory Category { get; init; }
        public QuestState State { get; init; }

        /// <summary>"Available", "In Progress", "Completed", "Claimed", "Locked".</summary>
        public string StateText { get; init; }

        public bool IsLocked => State == QuestState.Locked;

        /// <summary>The quest the player is tracking (QuestManager.ActiveQuestId).</summary>
        public bool IsTracked { get; init; }

        /// <summary>Can be accepted now (Available).</summary>
        public bool CanAccept => State == QuestState.Available;

        /// <summary>Its reward can be claimed now (Completed).</summary>
        public bool CanClaim => State == QuestState.Completed;

        /// <summary>Overall progress, 0-100.</summary>
        public int ProgressPercent { get; init; }

        public IReadOnlyList<QuestObjectiveView> Objectives { get; init; } = new List<QuestObjectiveView>();

        public int RewardGold { get; init; }
        public int RewardXP { get; init; }
        public IReadOnlyList<string> RewardItemNames { get; init; } = new List<string>();

        /// <summary>A thank-you that isn't gold, XP or an item ("Your next upgrade is free"), or null.</summary>
        public string ExtraRewardText { get; init; }

        /// <summary>The whole reward on one line ("75 Gold, 40 XP, Honey Drop x3"), or "No rewards".</summary>
        public string RewardText { get; init; }

        /// <summary>Make the view of one quest.</summary>
        public static QuestView From(Quest quest, bool isTracked)
        {
            if (quest.State == QuestState.Locked)
            {
                return new QuestView
                {
                    QuestId = quest.QuestId,
                    Title = quest.QuestName,
                    Description = LockedText,
                    Category = quest.Category,
                    State = quest.State,
                    StateText = quest.GetStateString(),
                    IsTracked = false,
                    RewardText = ""
                };
            }

            var reward = quest.Reward ?? new QuestReward();
            var itemNames = reward.Items
                .Select(item => item.Quantity > 1 ? $"{item.Name} x{item.Quantity}" : item.Name)
                .ToList();

            var parts = new List<string>();
            if (reward.Gold > 0) parts.Add($"{reward.Gold} Gold");
            if (reward.Experience > 0) parts.Add($"{reward.Experience} XP");
            parts.AddRange(itemNames);
            if (quest.ExtraRewardText != null) parts.Add(quest.ExtraRewardText);

            return new QuestView
            {
                QuestId = quest.QuestId,
                Title = quest.QuestName,
                Description = quest.Description,
                Category = quest.Category,
                State = quest.State,
                StateText = quest.GetStateString(),
                IsTracked = isTracked,
                ProgressPercent = quest.GetProgressPercentage(),
                Objectives = quest.Objectives.Select(objective => new QuestObjectiveView
                {
                    Text = objective.Description,
                    Current = objective.CurrentProgress,
                    Required = objective.RequiredProgress,
                    Done = objective.IsCompleted
                }).ToList(),
                RewardGold = reward.Gold,
                RewardXP = reward.Experience,
                RewardItemNames = itemNames,
                ExtraRewardText = quest.ExtraRewardText,
                RewardText = parts.Count == 0 ? "No rewards" : string.Join(", ", parts)
            };
        }

        /// <summary>
        /// The quest log's order within a category: rewards to claim first, then quests in
        /// progress, ones to accept, locked ones, and claimed ones last.
        /// </summary>
        internal static int SortOrder(QuestState state) => state switch
        {
            QuestState.Completed => 0,
            QuestState.Accepted => 1,
            QuestState.Available => 2,
            QuestState.Locked => 3,
            QuestState.Claimed => 4,
            _ => 5
        };
    }
}
