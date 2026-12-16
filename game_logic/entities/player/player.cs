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

        /// <summary>Picked at character creation - cosmetic only (sprite and text), saved (2026-12-16).</summary>
        public PlayerGender Gender { get; set; } = PlayerGender.Male;

        /// <summary>
        /// The player's gold. Setting it directly raises nothing (loading a save, test setup);
        /// gold earned or spent in play goes through AddGold/SpendGold, which raise GoldChanged.
        /// </summary>
        public int Gold { get; set; }

        /// <summary>
        /// Free weapon or armor upgrades owed by the blacksmith - the Blacksmith's unlock quest thank-you
        /// gives 1 (Phase 8 step 2). Blacksmith.UpgradeWeapon/UpgradeArmor use one instead of gold. Saved.
        /// </summary>
        public int FreeBlacksmithUpgrades { get; set; }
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

        /// <summary>The spells the player knows, and their cooldowns this fight (Phase 6, 2026-12-04).
        /// Learned from scrolls; Mage Blast once the magic component seller is unlocked.</summary>
        public Magic.SpellBook Spells { get; } = new Magic.SpellBook();

        /// <summary>What spells cost in this save - the difficulty extra, rolled once per save. Kept on
        /// the player with the party's shared component pouch.</summary>
        public Magic.SpellCosts SpellCosts { get; } = new Magic.SpellCosts();

        /// <summary>Every town spell NPC's offer in this save (Phase 6 step 4) - rolled once, saved.</summary>
        public Magic.SpellOffers SpellOffers { get; } = new Magic.SpellOffers();

        /// <summary>
        /// Read a spell scroll from the bag: learn its spell and use the scroll up. Refused (the
        /// scroll is kept) if it isn't in the bag or the spell is already known. The message is
        /// for a pop-up.
        /// </summary>
        public bool LearnFromScroll(SpellScroll scroll, out string message)
        {
            if (scroll == null || !Inventory.Items.Contains(scroll))
            {
                message = "That scroll isn't in your bag.";
                return false;
            }

            var spell = Magic.Spells.Get(scroll.Spell);
            if (Spells.Knows(scroll.Spell))
            {
                message = $"You already know {spell.Name}.";
                return false;
            }

            Inventory.RemoveItem(scroll);
            Spells.Learn(scroll.Spell);
            message = $"You learned {spell.Name}!";
            return true;
        }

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
        internal static Abilities.Ability CreateAbilityFromName(string abilityName) // Internal so tests can check save names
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
                // The 5 new abilities (designed 2026-11-19, built 2026-12-04)
                case "Gambler's Strike":
                    return new Abilities.PlayerAbilities.GamblersStrikeAbility();
                case "Second Chance":
                    return new Abilities.SecondChanceAbility();
                case "Lifesteal":
                    return new Abilities.LifestealAbility();
                case "Riposte":
                    return new Abilities.RiposteAbility();
                case "Bulwark":
                    return new Abilities.BulwarkAbility();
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
                new Abilities.RallyingCryAbility(),         // Passive ability - party attack buff
                new Abilities.PrecisionTrainingAbility(),   // Passive ability - ally accuracy buff
                new Abilities.SwiftTacticsAbility(),        // Passive ability - party speed buff
                new Abilities.ExecutionerAbility(),         // Passive ability - crit mechanics (Legendary)
                new Abilities.IronWillAbility(),            // Passive ability - status effect cleanse (Rare - was Epic)
                // The 5 new abilities (designed 2026-11-19, built 2026-12-04 - ability_rescale.md)
                new Abilities.PlayerAbilities.GamblersStrikeAbility(), // Active - an attack at 0x-3x damage (Uncommon)
                new Abilities.SecondChanceAbility(),        // Passive - a miss may be rolled again (Common)
                new Abilities.LifestealAbility(),           // Passive - heal a share of damage dealt (Rare)
                new Abilities.RiposteAbility(),             // Passive - counter when hit while defending (Uncommon)
                new Abilities.BulwarkAbility(),             // Passive - the party takes less damage (Legendary)
                // Weapon family masteries (passive - bonuses with that family's weapons)
                new Abilities.WeaponMasteries.WeaponMasteryAbility(Abilities.WeaponMasteries.WeaponFamily.Blades),  // Sword, dagger
                new Abilities.WeaponMasteries.WeaponMasteryAbility(Abilities.WeaponMasteries.WeaponFamily.Heavy),   // Axe, mace, spear
                new Abilities.WeaponMasteries.WeaponMasteryAbility(Abilities.WeaponMasteries.WeaponFamily.Ranged),  // Bow, crossbow
                new Abilities.WeaponMasteries.WeaponMasteryAbility(Abilities.WeaponMasteries.WeaponFamily.Arcane)   // Staff, wand - back with spell foci (Phase 6 step 3): spell bonus only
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

            while (Level < MaxLevel && Experience >= ExperienceToNextLevel)
            {
                Experience -= ExperienceToNextLevel;
                LevelUp();
            }

            // XP past the level cap is lost - nothing is banked (decided 2026-11-19)
            if (Level >= MaxLevel) Experience = 0;
        }

        /// <summary>
        /// Heal through the one heal path, plus the chosen ability's always-on healing-received
        /// bonus (ability_rescale.md, 2026-12-04): Heal +5% → +15%, Defense Boost +3% → +8%.
        /// Hellfire still blocks it (Entity.Heal). Returns what was really restored.
        /// </summary>
        public override int Heal(int amount)
        {
            double bonus = SelectedAbility switch
            {
                Abilities.PlayerAbilities.HealingAbility heal => heal.GetHealingReceivedBonus(),
                Abilities.PlayerAbilities.DefenseBoost defense => defense.GetHealingReceivedBonus(),
                _ => 0
            };
            if (bonus > 0 && amount > 0)
            {
                amount = (int)Math.Round(amount * (1 + bonus / 100.0));
            }
            return base.Heal(amount);
        }

        /// <summary>
        /// The XP needed for the next level - the one curve the companions share
        /// (LevelingSystem, 2026-12-04). 0 at the level cap.
        /// </summary>
        public int ExperienceToNextLevel => Progression.LevelingSystem.XPToNextLevel(Level);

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

        // TakeDamage only added a console line. It's commented out (2026-11-10): in a fight it
        // would repeat what combat already reports (Damaged/Defeated events and the combat log).
        // The Heal override went 2026-12-02 - Entity.Heal is the one heal path.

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
