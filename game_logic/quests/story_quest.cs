using System;
using System.Collections.Generic;
using System.Linq;
using GameLogic.Entities.Enemies.Bosses;

namespace GameLogic.Quests
{
    /// <summary>
    /// One stage of a story quest - what the quest log shows while the quest is at this stage.
    /// A quest with several stages "morphs" as the story moves on: each stage replaces the
    /// title, description and objective.
    /// </summary>
    public class StoryStage
    {
        public string Title { get; }
        public string Description { get; }
        public string Objective { get; }

        public StoryStage(string title, string description, string objective)
        {
            Title = title;
            Description = description;
            Objective = objective;
        }
    }

    /// <summary>
    /// A Main story quest (Phase 8 step 5, built 2026-12-15). Chapter N sits between boss #N and
    /// boss #N+1: it stays Locked until boss #N's quest and chapter N-1 are done, and stays out
    /// of the quest log while locked (nothing about a later chapter shows early). It must be
    /// accepted. Each GameManager.AdvanceStoryQuest moves it one stage on; the last stage done
    /// completes it. The stage reached is the objective's progress, so it saves like any quest.
    /// </summary>
    public class StoryQuest : Quest
    {
        private readonly List<StoryStage> _stages;

        public int Chapter { get; }
        public IReadOnlyList<StoryStage> Stages => _stages;

        /// <summary>Hidden from the quest log while Locked - story quests never show early.</summary>
        public override bool HiddenWhileLocked => true;

        /// <summary>Stages done so far (0 = at the first stage).</summary>
        public int StagesDone => Objectives[0].CurrentProgress;

        /// <summary>The stage the log shows: the current one, or the last once all are done.</summary>
        public StoryStage CurrentStage => _stages[Math.Min(StagesDone, _stages.Count - 1)];

        public StoryQuest(int chapter, IList<StoryStage> stages, string bossQuestId)
            : base(StoryQuests.IdFor(chapter), stages[0].Title, stages[0].Description,
                new QuestReward(StoryQuests.GoldReward, StoryQuests.XPReward), requiresAcceptance: true)
        {
            if (stages == null || stages.Count == 0) throw new ArgumentException("A story quest needs a stage.", nameof(stages));

            Chapter = chapter;
            Category = QuestCategory.Main;
            _stages = stages.ToList();
            Objectives.Add(new QuestObjective(stages[0].Objective, _stages.Count));
            LockBehind(bossQuestId, chapter > 1 ? StoryQuests.IdFor(chapter - 1) : null);
        }

        /// <summary>
        /// One stage done - only while accepted. The text moves to the next stage. The caller
        /// completes it through QuestManager.CompleteQuest once all stages are done (so
        /// QuestStateChanged is raised). True if it counted.
        /// </summary>
        public bool Advance()
        {
            if (State != QuestState.Accepted || Objectives[0].IsCompleted) return false;
            Objectives[0].UpdateProgress(1);
            RefreshText();
            return true;
        }

        /// <summary>Set the title, description and objective to the current stage (also after loading).</summary>
        public void RefreshText()
        {
            var stage = CurrentStage;
            QuestName = stage.Title;
            Description = stage.Description;
            Objectives[0].Description = stage.Objective;
        }
    }

    /// <summary>
    /// The story quests (Phase 8 step 5). One chapter after every boss but the last - so the
    /// last chapter sits between the last regular boss and the final one. Count, text and pay
    /// are placeholders until the story beats are written (2026-12-15: roughly one main quest
    /// between boss quests; some may change or morph as the story goes - use stages for that).
    /// To write one: add its stages to GetStages.
    /// </summary>
    public static class StoryQuests
    {
        /// <summary>Pay per chapter (placeholders - a little above the boss quests).</summary>
        public const int GoldReward = 120;
        public const int XPReward = 75;

        public static string IdFor(int chapter) => $"story_chapter_{chapter}";

        /// <summary>The chapter number from a quest id, or 0.</summary>
        public static int ChapterFromId(string questId) =>
            questId != null && questId.StartsWith("story_chapter_") && int.TryParse(questId.Substring("story_chapter_".Length), out int chapter) ? chapter : 0;

        /// <summary>How many chapters: one after each boss but the last.</summary>
        public static int ChapterCount(BossManager bossManager) => Math.Max(0, (bossManager?.TotalBosses ?? 0) - 1);

        /// <summary>True for the chapter right before the final boss.</summary>
        public static bool IsLastChapter(int chapter, BossManager bossManager) => chapter > 0 && chapter == ChapterCount(bossManager);

        /// <summary>
        /// A chapter's stages. Placeholders until the story pass - one stage each. Keep the text
        /// free of hints about what comes later.
        /// </summary>
        public static List<StoryStage> GetStages(int chapter)
        {
            return chapter switch
            {
                _ => new List<StoryStage>
                {
                    new StoryStage($"Story Quest {chapter}", "The story continues. (Placeholder - written in the story pass.)", "See what comes next")
                }
            };
        }

        /// <summary>A chapter's quest, locked behind its boss (by the boss manager's story order).</summary>
        public static StoryQuest Create(int chapter, BossManager bossManager)
        {
            string bossId = bossManager?.GetBossIdAt(chapter);
            string bossQuestId = bossId == null ? null : $"boss_defeat_{bossId}";
            return new StoryQuest(chapter, GetStages(chapter), bossQuestId);
        }

        /// <summary>
        /// Register any chapter the manager doesn't have - all of them at a new game, the
        /// missing ones for an older save (they unlock straight away if their boss is beaten).
        /// </summary>
        public static void RegisterMissing(QuestManager questManager, BossManager bossManager)
        {
            for (int chapter = 1; chapter <= ChapterCount(bossManager); chapter++)
            {
                if (questManager.GetQuest(IdFor(chapter)) == null)
                {
                    questManager.RegisterQuest(Create(chapter, bossManager));
                }
            }
        }

        /// <summary>
        /// The story quest that must be done before this boss: the chapter before it (boss #N
        /// needs chapter N-1). Null for the first boss or a boss not in the order.
        /// </summary>
        public static string QuestIdBeforeBoss(string bossId, BossManager bossManager)
        {
            if (bossManager == null || bossId == null) return null;
            for (int position = 2; position <= bossManager.TotalBosses; position++)
            {
                if (bossManager.GetBossIdAt(position) == bossId) return IdFor(position - 1);
            }
            return null;
        }

        /// <summary>
        /// True if the story lets this boss be fought: the chapter before it is completed or
        /// claimed (or there is none). Otherwise false, with a reason to show.
        /// </summary>
        public static bool StoryAllowsBoss(string bossId, QuestManager questManager, BossManager bossManager, out string reason)
        {
            reason = null;
            var quest = questManager?.GetQuest(QuestIdBeforeBoss(bossId, bossManager) ?? "");
            if (quest == null || quest.State == QuestState.Completed || quest.State == QuestState.Claimed) return true;

            reason = quest.State == QuestState.Locked
                ? "The story isn't ready for this fight yet."
                : $"Finish \"{quest.QuestName}\" first.";
            return false;
        }
    }
}
