using System;
using GameLogic.Items;

namespace GameLogic.Systems
{
    /// <summary>
    /// The kinds of non-combat things that happen in the game (fights have their own stream,
    /// CombatManager.CombatEventOccurred).
    /// </summary>
    public enum GameEventType
    {
        GoldEarned,         // Amount = gold the player gained (any source: fights, loot, quests, sales, the army camp)
        GoldSpent,          // Amount = gold the player paid (shops, the blacksmith)
        ExperienceGained,   // Amount = XP the player gained
        LeveledUp,          // Level = the player's new level
        WeaponEquipped,     // Item = the weapon; Level = its level
        ArmorEquipped,      // Item = the armor; Level = its level
        ItemBought,         // Item = what was bought; Amount = the price
        ItemSold,           // Item = what was sold; Amount = the price
        ShopVisited,        // A shop screen was opened
        WeaponUpgraded,     // Item = the weapon; Level = its new level
        ArmorUpgraded,      // Item = the armor; Level = its new level
        NpcTalkedTo,        // Name = the NPC
        QuestAccepted,      // Name = the quest id
        QuestCompleted,     // Name = the quest id
        QuestClaimed,       // Name = the quest id
        GameSaved,
        GameLoaded
    }

    /// <summary>
    /// One non-combat thing that happened. Which fields are filled depends on Type.
    /// </summary>
    public class GameEvent
    {
        public GameEventType Type { get; set; }
        public int Amount { get; set; }
        public int Level { get; set; }
        public Item Item { get; set; }
        public string Name { get; set; }
    }

    /// <summary>
    /// The one stream of non-combat game events (decided 2026-12-01). The things that happen
    /// raise their own small events (Player.GoldChanged, ShopKeeper.ItemBought and so on);
    /// GameManager forwards them here, so a listener - the statistics tracker now, the quests
    /// later - subscribes once instead of to every shop and player. GameManager owns one for
    /// the whole game; it is never replaced.
    /// </summary>
    public class GameEvents
    {
        public event Action<GameEvent> GameEventOccurred;

        public void Raise(GameEvent gameEvent)
        {
            GameEventOccurred?.Invoke(gameEvent);
        }

        public void Raise(GameEventType type, int amount = 0, int level = 0, Item item = null, string name = null)
        {
            Raise(new GameEvent { Type = type, Amount = amount, Level = level, Item = item, Name = name });
        }
    }
}
