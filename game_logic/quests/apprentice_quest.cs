using System;
using System.Collections.Generic;
using System.Linq;
using GameLogic.Entities.Enemies.Bosses;
using GameLogic.Items;

namespace GameLogic.Quests
{
    /// <summary>
    /// One step of the blacksmith's apprentice's questline (Side - decided 2026-11-24, built
    /// 2026-12-15, Phase 8 step 3). Step N stays Locked until boss #2 / #4 / #6 / #7 is beaten
    /// (that boss's quest is completed) and the step before it is done, so the line runs
    /// alongside the story. It must be accepted before its progress counts. Each finished step
    /// opens a tier of enchanting (GameManager.GetEnchantTier).
    /// </summary>
    public class ApprenticeQuest : Quest
    {
        public int Step { get; }

        /// <summary>For the quest log: each step opens enchants (the 4th also makes them all stronger).</summary>
        public override string ExtraRewardText => Step == Enchanting.EmpoweredTier
            ? "Opens new enchants, and makes every enchant stronger"
            : "Opens new enchants";

        /// <summary>True for the steps done by winning a fight (1, 3 and 4).</summary>
        public bool IsFight => Step != 2;

        public ApprenticeQuest(int step, string questName, string description, string objective, string bossQuestId)
            : base(ApprenticeQuests.IdFor(step), questName, description,
                new QuestReward(ApprenticeQuests.GoldReward, ApprenticeQuests.XPReward), requiresAcceptance: true)
        {
            Step = step;
            Category = QuestCategory.Side;
            Objectives.Add(new QuestObjective(objective, 1));
            LockBehind(bossQuestId, step > 1 ? ApprenticeQuests.IdFor(step - 1) : null);
        }

        /// <summary>
        /// Count progress - only while accepted. The caller completes it through
        /// QuestManager.CompleteQuest (so QuestStateChanged is raised). True if it counted.
        /// </summary>
        public bool AddProgress()
        {
            if (State != QuestState.Accepted) return false;
            Objectives[0].UpdateProgress(1);
            return true;
        }
    }

    /// <summary>
    /// The apprentice's 4 steps (decided 2026-11-24). Names, text, the fights' enemies and the
    /// pay are placeholders - the apprentice, his master and the places get names in the writing
    /// pass, and the places come with the fixed map.
    /// </summary>
    public static class ApprenticeQuests
    {
        public const int Steps = 4;

        /// <summary>The boss after which each step opens: #2, #4, #6 and #7.</summary>
        public static readonly IReadOnlyList<int> BossPositionForStep = new[] { 2, 4, 6, 7 };

        /// <summary>Pay per step (placeholders - a little above the NPC unlock quests).</summary>
        public const int GoldReward = 100;
        public const int XPReward = 60;

        /// <summary>Step 2's test enchant uses Flame's recipe - the components he asks for.</summary>
        public const WeaponEnchant TestEnchant = WeaponEnchant.Flame;

        public static string IdFor(int step) => $"apprentice_step_{step}";

        /// <summary>The step number from a quest id, or 0.</summary>
        public static int StepFromId(string questId) =>
            questId != null && questId.StartsWith("apprentice_step_") && int.TryParse(questId.Substring("apprentice_step_".Length), out int step) ? step : 0;

        /// <summary>The quest for one step, locked behind its boss (by the boss manager's story order).</summary>
        public static ApprenticeQuest Create(int step, BossManager bossManager)
        {
            string bossId = bossManager?.GetBossIdAt(BossPositionForStep[step - 1]);
            string bossQuestId = bossId == null ? null : $"boss_defeat_{bossId}";

            return step switch
            {
                1 => new ApprenticeQuest(1, "Ore from the Deep",
                    "The blacksmith's apprentice needs a rare ore from a cave crawling with beasts. Bring it back and he'll start enchanting weapons.",
                    "Fight through the cave and find the ore", bossQuestId),
                2 => new ApprenticeQuest(2, "A Test Enchant",
                    $"The apprentice wants to try a new enchant. Bring him the components for it: {DescribeRecipe(TestEnchant)}.",
                    "Hand over the components for the test enchant", bossQuestId),
                3 => new ApprenticeQuest(3, "The Old Forge",
                    "Escort the apprentice to an old forge. The road there isn't safe.",
                    "Get him to the forge in one piece", bossQuestId),
                4 => new ApprenticeQuest(4, "The Master's Notes",
                    "The apprentice's master left notes behind in a dangerous place. Get them back.",
                    "Recover the master's notes", bossQuestId),
                _ => throw new ArgumentOutOfRangeException(nameof(step))
            };
        }

        /// <summary>"2 Kellycones and 1 Rubeetles" - for text.</summary>
        public static string DescribeRecipe(WeaponEnchant enchant) =>
            string.Join(" and ", Enchanting.GetRecipe(enchant).Select(pair => $"{pair.Value} {SpellComponent.GetName(pair.Key)}"));

        /// <summary>
        /// Register any step the manager doesn't have - all four at a new game, and the missing
        /// ones for an older save (they unlock straight away if their boss is already beaten -
        /// QuestManager.UpdateLockedQuests).
        /// </summary>
        public static void RegisterMissing(QuestManager questManager, BossManager bossManager)
        {
            for (int step = 1; step <= Steps; step++)
            {
                if (questManager.GetQuest(IdFor(step)) == null)
                {
                    questManager.RegisterQuest(Create(step, bossManager));
                }
            }
        }

        /// <summary>
        /// The enemies for a fight step, at about the player's level (placeholders until the map
        /// places them): step 1 a cave - 2 Giant Beetles and a Spider; step 3 the road - 2
        /// Deserters and a Bandit; step 4 a dangerous place - a Dragling and 2 Fungusoars.
        /// </summary>
        public static List<Entities.Enemies.EnemyBase> CreateFight(int step, int playerLevel)
        {
            int level = Math.Max(1, playerLevel);
            return step switch
            {
                1 => new List<Entities.Enemies.EnemyBase>
                {
                    new Entities.Enemies.EnemyTypes.GiantBeetle(level),
                    new Entities.Enemies.EnemyTypes.GiantBeetle(level),
                    new Entities.Enemies.EnemyTypes.Spider(level)
                },
                3 => new List<Entities.Enemies.EnemyBase>
                {
                    new Entities.Enemies.EnemyTypes.Deserter(level),
                    new Entities.Enemies.EnemyTypes.Deserter(level),
                    new Entities.Enemies.EnemyTypes.Bandit(level)
                },
                4 => new List<Entities.Enemies.EnemyBase>
                {
                    new Entities.Enemies.EnemyTypes.Dragling(level + 1),
                    new Entities.Enemies.EnemyTypes.Fungusoar(level),
                    new Entities.Enemies.EnemyTypes.Fungusoar(level)
                },
                _ => new List<Entities.Enemies.EnemyBase>()
            };
        }
    }
}
