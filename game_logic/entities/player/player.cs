using System;
using System.Collections.Generic;
using GameLogic.Items;
using GameLogic.Data;
using GameLogic.Systems;

namespace GameLogic.Entities.Player
{
    public class Player : Entity
    {
        // Player-specific Attributes (Name, Level, Health, MaxHealth inherited from Entity)
        public int Experience { get; set; }

        /// <summary>
        /// The player's gold. Setting it directly raises nothing (loading a save, test setup);
        /// gold earned or spent in play goes through AddGold/SpendGold, which raise GoldChanged.
        /// </summary>
        public int Gold { get; set; }
        public TimeSpan PlayTime { get; set; }

        // Things that happen to the player (statistics, 2026-12-01). GameManager forwards them
        // into the one GameEvents stream.
        public event Action<int> GoldChanged;           // + gained / - spent
        public event Action<int> ExperienceGained;      // XP gained
        public event Action<int> LeveledUp;             // The new level
        public event Action<Weapon> WeaponEquipped;
        public event Action<Armor> ArmorEquipped;

        /// <summary>Gold earned in play (a fight, loot, a quest, a sale...).</summary>
        public void AddGold(int amount)
        {
            if (amount <= 0) return;
            Gold += amount;
            GoldChanged?.Invoke(amount);
        }

        /// <summary>Gold paid in play (a shop, the blacksmith...). The caller checks the player can afford it.</summary>
        public void SpendGold(int amount)
        {
            if (amount <= 0) return;
            Gold -= amount;
            GoldChanged?.Invoke(-amount);
        }

        // Player Class - dormant: classes are out of the MVP (no choice, no bonuses, no armor
        // penalties). Kept with player_class.cs and the save field for a possible update.
        public PlayerClass Class { get; set; }

        // Selected Ability (permanent choice made at character creation)
        public Abilities.Ability SelectedAbility { get; set; }

        private Random rd = new Random();

        // Inventory
        public PlayerInventory Inventory { get; private set; }
        public Weapon EquippedWeapon { get; set; }
        public Armor EquippedArmor { get; set; }

        /// <summary>The worn armor's speed cost (Armor.GetSpeedCost) - the same for everyone.</summary>
        public override double ArmorSpeedCost => EquippedArmor?.SpeedCost ?? 0.0;

        // Constructor for new player
        public Player(string name, PlayerClass playerClass = PlayerClass.Warrior) : base()
        {
            Name = name;
            Class = playerClass;
            Level = 1;
            Experience = 0;

            // Base stats. Health raised from 20 to 100 (decided 2026-11-10) so the player is on the
            // same footing as the companions and the harder difficulties have room to lower it -
            // first pass, to be tested and adjusted.
            int baseHealth = 100;
            int baseSpeed = 10;

            // MVP: no class bonuses (player classes are out of the MVP). The Warrior default's
            // +20% health was turning 20 into 24. Kept for a possible update:
            // MaxHealth = (int)(baseHealth * (1.0 + PlayerClassInfo.GetHealthBonus(playerClass)));
            // Speed = (int)(baseSpeed * (1.0 + PlayerClassInfo.GetSpeedBonus(playerClass)));
            MaxHealth = baseHealth;
            Health = MaxHealth;
            Speed = baseSpeed;

            Gold = 0;
            PlayTime = TimeSpan.Zero;
            Inventory = new PlayerInventory();
            SelectedAbility = null; // Will be set during character creation

            GameLog.Write($"Base Health: {MaxHealth} | Base Speed: {Speed}");
        }

        // Set the player's permanent ability (called during character creation)
        public void SetAbility(Abilities.Ability ability)
        {
            if (SelectedAbility != null)
            {
                GameLog.Write($"Warning: Ability already set to {SelectedAbility.Name}. Ability cannot be changed.");
                return;
            }

            SelectedAbility = ability;
            GameLog.Write($"{Name} has chosen the ability: {ability.Name}!");
        }

        // Helper method to create an ability instance from name
        private static Abilities.Ability CreateAbilityFromName(string abilityName)
        {
            switch (abilityName)
            {
                case "Attack Boost":
                    return new Abilities.PlayerAbilities.AttackBoost();
                case "Heal":
                    return new Abilities.PlayerAbilities.HealingAbility();
                case "Defense Boost":
                    return new Abilities.PlayerAbilities.DefenseBoost();
                case "Critical Strike":
                    return new Abilities.PlayerAbilities.CriticalStrike();
                // Leadership is out of scope for the MVP - disabled, not deleted (re-enable here and in GetAvailableAbilities)
                // case "Leadership":
                //     return new Abilities.LeadershipAbility();
                case "Evasion":
                    return new Abilities.EvasionAbility();
                case "Rallying Cry":
                    return new Abilities.RallyingCryAbility();
                case "Precision Training":
                    return new Abilities.PrecisionTrainingAbility();
                case "Swift Tactics":
                    return new Abilities.SwiftTacticsAbility();
                case "Executioner":
                    return new Abilities.ExecutionerAbility();
                case "Iron Will":
                    return new Abilities.IronWillAbility();
                // Weapon family masteries
                case "Blades Mastery":
                    return new Abilities.WeaponMasteries.WeaponMasteryAbility(Abilities.WeaponMasteries.WeaponFamily.Blades);
                case "Heavy Mastery":
                    return new Abilities.WeaponMasteries.WeaponMasteryAbility(Abilities.WeaponMasteries.WeaponFamily.Heavy);
                case "Ranged Mastery":
                    return new Abilities.WeaponMasteries.WeaponMasteryAbility(Abilities.WeaponMasteries.WeaponFamily.Ranged);
                case "Arcane Mastery":
                    return new Abilities.WeaponMasteries.WeaponMasteryAbility(Abilities.WeaponMasteries.WeaponFamily.Arcane);
                default:
                    // Saves from before the merge (2026-12-01) hold a single-weapon mastery
                    // ("Sword Mastery" ...) - it becomes its family's mastery, keeping its level and XP.
                    var oldMasteryFamily = Abilities.WeaponMasteries.WeaponMasteryAbility.GetFamilyForOldMasteryName(abilityName);
                    if (oldMasteryFamily.HasValue)
                        return new Abilities.WeaponMasteries.WeaponMasteryAbility(oldMasteryFamily.Value);

                    GameLog.Write($"Warning: Unknown ability '{abilityName}'. No ability loaded.");
                    return null;
            }
        }

        // Get all available player abilities (for character creation menu)
        public static Abilities.Ability[] GetAvailableAbilities()
        {
            return new Abilities.Ability[]
            {
                new Abilities.PlayerAbilities.AttackBoost(),
                new Abilities.PlayerAbilities.HealingAbility(),
                new Abilities.PlayerAbilities.DefenseBoost(),
                new Abilities.PlayerAbilities.CriticalStrike(),
                // new Abilities.LeadershipAbility(),       // Passive ability - party size (out of scope for the MVP - disabled, not deleted)
                new Abilities.EvasionAbility(),             // Passive ability - dodge damage
                new Abilities.RallyingCryAbility(),         // Passive ability - companion attack buff
                new Abilities.PrecisionTrainingAbility(),   // Passive ability - ally accuracy buff
                new Abilities.SwiftTacticsAbility(),        // Passive ability - companion speed buff
                new Abilities.ExecutionerAbility(),         // Passive ability - crit mechanics (Legendary)
                new Abilities.IronWillAbility(),            // Passive ability - status effect cleanse (Rare - was Epic)
                // Weapon family masteries (passive - bonuses with that family's weapons)
                new Abilities.WeaponMasteries.WeaponMasteryAbility(Abilities.WeaponMasteries.WeaponFamily.Blades),  // Sword, dagger
                new Abilities.WeaponMasteries.WeaponMasteryAbility(Abilities.WeaponMasteries.WeaponFamily.Heavy),   // Axe, mace, spear
                new Abilities.WeaponMasteries.WeaponMasteryAbility(Abilities.WeaponMasteries.WeaponFamily.Ranged)   // Bow, crossbow
                // new Abilities.WeaponMasteries.WeaponMasteryAbility(Abilities.WeaponMasteries.WeaponFamily.Arcane) // Staff, wand - dormant with staves and wands until after the MVP (2026-12-01); old saves holding it still load (CreateAbilityFromName)
            };
        }

        // Load player from save data
        public static Player LoadFromSave(SaveData data)
        {
            Player player = new Player(data.PlayerName);

            // Use SaveManager to apply all save data (including inventory)
            Data.SaveManager.ApplySaveDataToPlayer(data, player);

            // Restore selected ability (not handled by ApplySaveDataToPlayer)
            if (!string.IsNullOrEmpty(data.SelectedAbilityName))
            {
                player.SelectedAbility = CreateAbilityFromName(data.SelectedAbilityName);
                if (player.SelectedAbility != null)
                {
                    player.SelectedAbility.Level = Math.Clamp(data.SelectedAbilityLevel, 1, player.SelectedAbility.MaxLevel);
                    player.SelectedAbility.Experience = data.SelectedAbilityExperience;
                    GameLog.Write($"Ability restored: {player.SelectedAbility.Name} (Lv.{player.SelectedAbility.Level})");
                }
            }

            return player;
        }

        /// <summary>
        /// Highest level the player can reach (overall level cap, decided 2026-10-22)
        /// </summary>
        public const int MaxLevel = LevelCaps.MaxLevel;

        // Adds experience and handles level ups
        public void AddExperience(int exp)
        {
            Experience += exp;
            GameLog.Write($"{Name} gained {exp} experience!");
            if (exp > 0) ExperienceGained?.Invoke(exp);

            while (Level < MaxLevel && Experience >= ExperienceToLevelUp())
            {
                Experience -= ExperienceToLevelUp();
                LevelUp();
            }
        }

        // Level up the player
        private void LevelUp()
        {
            Level++;
            // Same health growth as the companions (NPCBase.LevelUp) - decided 2026-11-10 with the
            // 100 HP start; was a random +1 to +6
            // Scaled by the difficulty's party max-health multiplier (decided 2026-11-23)
            MaxHealth += ScaleMaxHealthGain(10 + (Level / 5));
            Health = MaxHealth; // Full heal on level up

            // Increase Speed every few levels (small incremental gains)
            if (Level % 3 == 0) // Every 3 levels
            {
                Speed++;
                GameLog.Write($"{Name}'s speed increased to {Speed}!");
            }

            GameLog.Write($"{Name} leveled up to level {Level}!");
            LeveledUp?.Invoke(Level);
        }

        // Calculate XP needed for next level
        private int ExperienceToLevelUp()
        {
            double expCalc = 120;
            for (int i = 1; i < Level; i++)
            {
                expCalc *= 1.035;
            }
            return Convert.ToInt32(expCalc);
        }

        // Heal and TakeDamage only added console lines. Those are commented out (2026-11-10):
        // in a fight they would repeat what combat already reports (Damaged/Healed/Defeated
        // events and the combat log), and items and Rest() write their own lines.
        public override void Heal(int amount)
        {
            base.Heal(amount);
            // GameLog.Write($"{Name} healed for {amount} HP. Current health: {Health}/{MaxHealth}");
        }

        public override void TakeDamage(int damage)
        {
            base.TakeDamage(damage);
            // if (Health <= 0)
            // {
            //     GameLog.Write($"{Name} has been defeated!");
            // }
            // else
            // {
            //     GameLog.Write($"{Name} took {damage} damage. Current health: {Health}/{MaxHealth}");
            // }
        }

        // Add item to inventory
        public bool AddToInventory(Item item)
        {
            return Inventory.AddItem(item);
        }

        // Equip weapon
        public void EquipWeapon(Weapon weapon)
        {
            EquippedWeapon = weapon;
            GameLog.Write($"{Name} equipped {weapon.Name}.");
            WeaponEquipped?.Invoke(weapon);
        }

        // Equip armor. The armor's speed cost (Armor.SpeedCost) is the same for everyone and
        // applies through ArmorSpeedCost. The class-based armor penalties and bonuses, and the
        // class-based GetEffective* methods that combat never called, were removed 2026-12-02
        // (classes are out of the MVP - player_class.cs keeps the numbers).
        public void EquipArmor(Armor armor)
        {
            EquippedArmor = armor;
            ArmorEquipped?.Invoke(armor);
            GameLog.Write($"{Name} equipped {armor.Name}.");
        }
    }
}
