using System;
using System.Collections.Generic;
using System.Linq;
using GameLogic.Items;

namespace GameLogic.Quests
{
    /// <summary>
    /// The NPCs that stay fully locked - no buying, selling or upgrading - until their own
    /// side quest is done (decided 2026-11-19 / content 2026-11-24, built Phase 8 step 2).
    /// </summary>
    public enum LockedNpc
    {
        ShopKeeper,
        Blacksmith,
        ComponentSeller   // The magic component seller
    }

    /// <summary>
    /// One NPC's unlock quest (Side). It must be accepted first - progress only counts once it
    /// is, so goblins beaten before talking to the Shop Keeper don't count. Completing it
    /// unlocks the NPC (GameManager.IsNpcUnlocked reads the quest's state, so it's saved with
    /// the quests); the thank-you comes when the reward is claimed (GameManager.ClaimQuestReward).
    /// </summary>
    public class NpcUnlockQuest : Quest
    {
        public LockedNpc Npc { get; }

        /// <summary>The thank-you beyond the reward (given by GameManager.ClaimQuestReward), for the quest log.</summary>
        public override string ExtraRewardText => Npc switch
        {
            LockedNpc.Blacksmith => "Your next upgrade is free",
            LockedNpc.ComponentSeller => "Learn Mage Blast",
            _ => null // The Shop Keeper's Honey Drops are the reward's items
        };

        public NpcUnlockQuest(LockedNpc npc, string questName, string description, string objective,
            int required, QuestReward reward)
            : base(NpcUnlockQuests.IdFor(npc), questName, description, reward, requiresAcceptance: true)
        {
            Npc = npc;
            Category = QuestCategory.Side;
            Objectives.Add(new QuestObjective(objective, required));
        }

        /// <summary>
        /// Count progress - only while the quest is accepted. True if it counted. It doesn't
        /// complete itself: the caller runs QuestManager.CompleteQuest, so the completion raises
        /// QuestStateChanged (statistics) like any other.
        /// </summary>
        public bool AddProgress(int amount = 1)
        {
            if (State != QuestState.Accepted) return false;
            Objectives[0].UpdateProgress(amount);
            return true;
        }
    }

    /// <summary>
    /// The three unlock quests' content (decided 2026-11-24). Names, text and the gold/XP are
    /// placeholders for the writing pass and tuning (section 2, Quests).
    /// </summary>
    public static class NpcUnlockQuests
    {
        /// <summary>The Shop Keeper's quest: this many won fights with a goblin in them.</summary>
        public const int GoblinWinsNeeded = 3;

        /// <summary>The Shop Keeper's thank-you: this many Honey Drops.</summary>
        public const int HoneyDropsThankYou = 3;

        /// <summary>The named bandit leader in the Blacksmith's quest - a placeholder name.</summary>
        public const string BanditLeaderName = "Bandit Leader";

        /// <summary>How many plain bandits fight beside the leader (my default).</summary>
        public const int BanditsWithTheLeader = 2;

        /// <summary>Normal side-quest pay (placeholders, like the old job-board quests' first tier).</summary>
        public const int GoldReward = 75;
        public const int XPReward = 40;

        public static string IdFor(LockedNpc npc) => npc switch
        {
            LockedNpc.ShopKeeper => "npc_unlock_shop_keeper",
            LockedNpc.Blacksmith => "npc_unlock_blacksmith",
            LockedNpc.ComponentSeller => "npc_unlock_component_seller",
            _ => throw new ArgumentOutOfRangeException(nameof(npc))
        };

        /// <summary>The NPC's name for messages.</summary>
        public static string NpcName(LockedNpc npc) => npc switch
        {
            LockedNpc.ShopKeeper => "The Shop Keeper",
            LockedNpc.Blacksmith => "The Blacksmith",
            _ => "The magic component seller"
        };

        /// <summary>A fresh quest for this NPC (NotDiscovered until the player talks to them).</summary>
        public static NpcUnlockQuest Create(LockedNpc npc) => npc switch
        {
            LockedNpc.ShopKeeper => new NpcUnlockQuest(npc,
                "Raided Supply Cart",
                "Goblins keep raiding the Shop Keeper's supply cart. Drive them off and he'll open his shop.",
                $"Win {GoblinWinsNeeded} fights against goblins",
                GoblinWinsNeeded,
                new QuestReward(GoldReward, XPReward, new List<Item> { ItemDatabase.GetConsumable("honey drop", 1, HoneyDropsThankYou) })),

            LockedNpc.Blacksmith => new NpcUnlockQuest(npc,
                "The Stolen Hammer",
                $"Bandits stole the Blacksmith's hammer. Beat {BanditLeaderName} and his gang to get it back. Thank-you: your first upgrade is free.",
                $"Defeat {BanditLeaderName}'s gang",
                1,
                new QuestReward(GoldReward, XPReward)),

            LockedNpc.ComponentSeller => new NpcUnlockQuest(npc,
                "Samples for the Seller",
                "The magic component seller wants samples: one mushroom, one bug and one lucky charm - any kind of each. Thank-you: she teaches you Mage Blast.",
                "Hand over a mushroom, a bug and a lucky charm",
                1,
                new QuestReward(GoldReward, XPReward)),

            _ => throw new ArgumentOutOfRangeException(nameof(npc))
        };

        /// <summary>The quest with this id (for loading a save), or null.</summary>
        public static NpcUnlockQuest CreateById(string questId)
        {
            foreach (LockedNpc npc in Enum.GetValues(typeof(LockedNpc)))
            {
                if (IdFor(npc) == questId) return Create(npc);
            }
            return null;
        }

        /// <summary>
        /// Register any unlock quest the manager doesn't have yet - all three at a new game, and
        /// the missing ones for a save made before they existed (those NPCs start locked).
        /// </summary>
        public static void RegisterMissing(QuestManager questManager)
        {
            foreach (LockedNpc npc in Enum.GetValues(typeof(LockedNpc)))
            {
                if (questManager.GetQuest(IdFor(npc)) == null)
                {
                    questManager.RegisterQuest(Create(npc));
                }
            }
        }

        /// <summary>
        /// The components the seller takes as samples - one each of a mushroom, a bug and a lucky
        /// charm, whichever of each group the pouch has most of. Null if any group is missing.
        /// </summary>
        public static List<SpellComponentType> PickSamples(Entities.Player.ComponentPouch pouch)
        {
            var picks = new List<SpellComponentType>();
            foreach (var group in new[] { SpellComponentGroup.Mushrooms, SpellComponentGroup.Bugs, SpellComponentGroup.Lucky })
            {
                var best = SpellComponent.GetGroupTypes(group).OrderByDescending(pouch.GetCount).First();
                if (pouch.GetCount(best) < 1) return null;
                picks.Add(best);
            }
            return picks;
        }
    }
}
