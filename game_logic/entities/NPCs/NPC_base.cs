using System;
using System.Collections.Generic;
using GameLogic.Items;
using GameLogic.Systems;

namespace GameLogic.Entities.NPCs
{
    /// <summary>
    /// Types of NPCs in the game
    /// </summary>
    public enum NPCType
    {
        Generic,        // Non-interactive background NPCs
        Merchant,       // Shop vendors
        QuestGiver,     // NPCs that give quests
        Companion,      // Party members that travel with player (leveled)
        Trainer,        // NPCs that teach abilities or provide upgrades
        Innkeeper,      // Rest/healing NPCs
        Blacksmith,     // Weapon/armor upgrades
        Guard,          // Town guards
        Citizen         // Interactive townspeople
    }

    /// <summary>
    /// Base class for all NPCs
    /// Supports both leveled (companions) and non-leveled NPCs
    /// </summary>
    public class NPCBase : Entity
    {
        // NPC Identity
        public NPCType Type { get; set; }
        public string Greeting { get; set; }
        public List<string> Dialogues { get; set; }

        // Companion-specific properties (only used if Type == Companion)
        public bool IsCompanion => Type == NPCType.Companion;
        public bool InParty { get; set; }
        public Weapon EquippedWeapon { get; set; }
        public Armor EquippedArmor { get; set; }

        /// <summary>The worn armor's speed cost (Armor.GetSpeedCost).</summary>
        public override double ArmorSpeedCost => EquippedArmor?.SpeedCost ?? 0.0;

        // Shop-specific properties (only used if Type == Merchant)
        public List<Item> ShopInventory { get; set; }
        public int BuyPriceMultiplier { get; set; } = 100;  // Percent (100 = normal price)
        public int SellPriceMultiplier { get; set; } = 50;  // Percent (50 = half price when selling)

        /// <summary>
        /// Constructor for non-leveled NPCs
        /// </summary>
        public NPCBase(string name, NPCType type, string greeting = null)
        {
            Name = name;
            Type = type;
            Level = 0; // Non-leveled NPCs have level 0
            Greeting = greeting ?? $"Hello, I'm {name}.";
            Dialogues = new List<string>();
            ShopInventory = new List<Item>();
            InParty = false;
        }

        /// <summary>
        /// Constructor for leveled companions
        /// </summary>
        public NPCBase(string name, int level, int health, int maxHealth) : this(name, NPCType.Companion)
        {
            Level = level;
            Health = health;
            MaxHealth = maxHealth;
            Speed = 10; // Default speed - should be overridden by specific companion types
            Description = "A trusted companion who fights alongside you.";
        }

        /// <summary>
        /// Make the NPC speak
        /// </summary>
        public void Speak(string message)
        {
            GameLog.Write($"{Name}: \"{message}\"");
        }

        /// <summary>
        /// Greet the player
        /// </summary>
        public void Greet()
        {
            Speak(Greeting);
        }

        /// <summary>
        /// Add dialogue options
        /// </summary>
        public void AddDialogue(string dialogue)
        {
            Dialogues.Add(dialogue);
        }

        /// <summary>
        /// Get a random dialogue
        /// </summary>
        public string GetRandomDialogue(Systems.RNGManager rng)
        {
            if (Dialogues.Count == 0)
            {
                return Greeting;
            }

            int index = rng.Roll(0, Dialogues.Count - 1);
            return Dialogues[index];
        }

        /// <summary>
        /// Put a companion in the fighting party (non-companions are ignored).
        /// PartyManager owns the roster - go through it rather than calling this directly.
        /// </summary>
        public void JoinParty()
        {
            if (!IsCompanion)
            {
                return;
            }

            InParty = true;
        }

        /// <summary>
        /// Take a companion out of the fighting party (benched, still recruited)
        /// </summary>
        public void LeaveParty()
        {
            InParty = false;
        }

        /// <summary>
        /// Level up a companion
        /// </summary>
        public virtual void LevelUp()
        {
            if (!IsCompanion)
            {
                return;
            }

            Level++;

            // Scale stats with level (similar to player)
            // Same as the player, scaled by the difficulty's party max-health multiplier
            int healthIncrease = ScaleMaxHealthGain(10 + (Level / 5));
            MaxHealth += healthIncrease;
            Health = MaxHealth; // Full heal on level up

            GameLog.Write($"{Name} leveled up to Level {Level}!");
            GameLog.Write($"Max Health increased by {healthIncrease} (now {MaxHealth})");
        }

        /// <summary>
        /// Get companion's combat stats display
        /// </summary>
        public string GetCompanionStatsDisplay()
        {
            if (!IsCompanion)
            {
                return $"{Name} - {Type}";
            }

            string weaponInfo = EquippedWeapon != null ? EquippedWeapon.Name : "Unarmed";
            string armorInfo = EquippedArmor != null ? EquippedArmor.Name : "None";

            return $"{Name} (Lv.{Level})\n" +
                   $"HP: {Health}/{MaxHealth}\n" +
                   $"Weapon: {weaponInfo}\n" +
                   $"Armor: {armorInfo}\n" +
                   $"Status: {(InParty ? "In Party" : "Available")}";
        }

        /// <summary>
        /// Display NPC info
        /// </summary>
        public string GetInfo()
        {
            string typeInfo = IsCompanion ? $"Companion (Lv.{Level})" : Type.ToString();
            return $"{Name} - {typeInfo}\n{Description ?? ""}";
        }

        /// <summary>
        /// Equip weapon for companion
        /// </summary>
        public void EquipWeapon(Weapon weapon)
        {
            if (!IsCompanion)
            {
                GameLog.Write($"{Name} cannot equip weapons (not a companion).");
                return;
            }

            EquippedWeapon = weapon;
            GameLog.Write($"{Name} equipped {weapon.Name}!");
        }

        /// <summary>
        /// Equip armor for companion
        /// </summary>
        public void EquipArmor(Armor armor)
        {
            if (!IsCompanion)
            {
                GameLog.Write($"{Name} cannot equip armor (not a companion).");
                return;
            }

            EquippedArmor = armor;
            GameLog.Write($"{Name} equipped {armor.Name}!");
        }
    }
}
