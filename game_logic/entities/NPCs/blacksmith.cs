using System;
using System.Collections.Generic;
using System.Linq;
using GameLogic.Items;
using GameLogic.Systems;

namespace GameLogic.Entities.NPCs
{
    /// <summary>
    /// Blacksmith NPC - Specializes in upgrading weapons and armor
    /// Players bring items that have met their XP requirements to be upgraded for gold
    /// </summary>
    public class Blacksmith : NPCBase
    {
        // A finished upgrade (statistics, 2026-12-01). GameManager listens while this
        // blacksmith is open (OpenBlacksmith/CloseBlacksmith).
        public event Action<Weapon> WeaponUpgraded;
        public event Action<Armor> ArmorUpgraded;

        // Blacksmith specialization
        public int SkillLevel { get; set; }  // Higher skill = better prices/services
        public bool CanUpgradeLegendary { get; set; }  // Some blacksmiths can't work with legendary items

        /// <summary>
        /// Constructor for blacksmith NPCs
        /// </summary>
        public Blacksmith(string name, int skillLevel = 1, string greeting = null)
            : base(name, NPCType.Blacksmith, greeting)
        {
            SkillLevel = Math.Clamp(skillLevel, 1, 10);  // Skill levels 1-10
            CanUpgradeLegendary = skillLevel >= 7;  // High-skill blacksmiths can work with legendary items

            // Set default greeting
            if (greeting == null)
            {
                Greeting = "Welcome to my forge! I can upgrade your weapons and armor.";
            }

            // Add some blacksmith dialogues
            AddDialogue("The forge burns hot today!");
            AddDialogue("Bring me your worn equipment, I'll make it shine again.");
            AddDialogue("Every weapon has a story... and every story needs a strong blade.");
            AddDialogue("Quality work takes time and coin, but it's worth it.");
            AddDialogue("I've been smithing for years. Your equipment is in good hands.");
        }

        // Console-only screen, commented out 2026-11-10 (no console output - nothing calls it; the Godot screen replaces it). Kept for reference:
        // /// <summary>
        // /// Show the blacksmith's main menu
        // /// </summary>
        // public void ShowServices(Player.Player player)
        // {
        //     Console.Clear();
        //     Console.WriteLine("=".PadRight(50, '='));
        //     Console.WriteLine($"    {Name}'s Forge");
        //     Console.WriteLine("=".PadRight(50, '='));
        //     Greet();
        //     Console.WriteLine($"\nSkill Level: {SkillLevel}/10");
        //     Console.WriteLine($"Can upgrade legendary items: {(CanUpgradeLegendary ? "Yes" : "No")}");
        //     Console.WriteLine($"\nYour Gold: {player.Gold}");
        //
        //     Console.WriteLine("\nWhat would you like to do?");
        //     Console.WriteLine("1. Upgrade Weapon");
        //     Console.WriteLine("2. Upgrade Armor");
        //     Console.WriteLine("3. View Upgrade Prices");
        //     Console.WriteLine("4. Leave");
        //
        //     Console.Write("\nChoice: ");
        // }

        /// <summary>
        /// Get all weapons ready for upgrade: the player's, the bag's, and - if given - what the
        /// companions are holding (their gear levels too - Boon's crossbow upgrades like any weapon,
        /// decided 2026-11-19). The upgrade is paid by the player wherever the weapon is.
        /// </summary>
        public List<Weapon> GetUpgradableWeapons(Player.Player player, IEnumerable<Entity> companions = null)
        {
            var upgradableWeapons = new List<Weapon>();

            foreach (var companion in companions?.OfType<NPCBase>() ?? Enumerable.Empty<NPCBase>())
            {
                if (companion.EquippedWeapon != null && companion.EquippedWeapon.ReadyForUpgrade)
                    upgradableWeapons.Add(companion.EquippedWeapon);
            }

            // Check equipped weapon
            if (player.EquippedWeapon != null && player.EquippedWeapon.ReadyForUpgrade)
            {
                upgradableWeapons.Add(player.EquippedWeapon);
            }

            // Check inventory
            foreach (var item in player.Inventory.Items)
            {
                if (item is Weapon weapon && weapon.ReadyForUpgrade)
                {
                    // Skip if it's the equipped weapon (already added)
                    if (player.EquippedWeapon != null && weapon == player.EquippedWeapon)
                        continue;

                    upgradableWeapons.Add(weapon);
                }
            }

            return upgradableWeapons;
        }

        /// <summary>
        /// Get all armor ready for upgrade: the player's, the bag's, and - if given - what the
        /// companions are wearing.
        /// </summary>
        public List<Armor> GetUpgradableArmor(Player.Player player, IEnumerable<Entity> companions = null)
        {
            var upgradableArmor = new List<Armor>();

            foreach (var companion in companions?.OfType<NPCBase>() ?? Enumerable.Empty<NPCBase>())
            {
                if (companion.EquippedArmor != null && companion.EquippedArmor.ReadyForUpgrade)
                    upgradableArmor.Add(companion.EquippedArmor);
            }

            // Check equipped armor
            if (player.EquippedArmor != null && player.EquippedArmor.ReadyForUpgrade)
            {
                upgradableArmor.Add(player.EquippedArmor);
            }

            // Check inventory
            foreach (var item in player.Inventory.Items)
            {
                if (item is Armor armor && armor.ReadyForUpgrade)
                {
                    // Skip if it's the equipped armor (already added)
                    if (player.EquippedArmor != null && armor == player.EquippedArmor)
                        continue;

                    upgradableArmor.Add(armor);
                }
            }

            return upgradableArmor;
        }

        // Console-only screen, commented out 2026-11-10 (no console output - nothing calls it; the Godot screen replaces it). Kept for reference:
        // /// <summary>
        // /// Display weapon upgrade menu and handle selection
        // /// </summary>
        // public void UpgradeWeaponMenu(Player.Player player)
        // {
        //     var upgradableWeapons = GetUpgradableWeapons(player);
        //
        //     if (upgradableWeapons.Count == 0)
        //     {
        //         Console.WriteLine("\n❌ You don't have any weapons ready for upgrade.");
        //         Console.WriteLine("Weapons need to gain experience in combat before they can be upgraded!");
        //         Console.WriteLine("\nPress any key to continue...");
        //         Console.ReadKey();
        //         return;
        //     }
        //
        //     Console.Clear();
        //     Console.WriteLine("=== WEAPON UPGRADES ===\n");
        //     Console.WriteLine($"Your Gold: {player.Gold}\n");
        //
        //     for (int i = 0; i < upgradableWeapons.Count; i++)
        //     {
        //         var weapon = upgradableWeapons[i];
        //         int cost = CalculateUpgradeCost(weapon);
        //         string equipped = weapon == player.EquippedWeapon ? " [EQUIPPED]" : "";
        //
        //         Console.WriteLine($"{i + 1}. {weapon.GetDisplayName()}{equipped}");
        //         Console.WriteLine($"   Current: +{weapon.Level} | Next: +{weapon.Level + 1}");
        //         Console.WriteLine($"   Upgrade Cost: {cost} gold");
        //         Console.WriteLine($"   Damage: {weapon.MinDamage}-{weapon.MaxDamage} → {GetPreviewDamage(weapon)}");
        //         Console.WriteLine();
        //     }
        //
        //     Console.WriteLine($"{upgradableWeapons.Count + 1}. Cancel");
        //     Console.Write("\nSelect weapon to upgrade: ");
        //
        //     string input = Console.ReadLine();
        //     if (int.TryParse(input, out int choice) && choice > 0 && choice <= upgradableWeapons.Count)
        //     {
        //         UpgradeWeapon(player, upgradableWeapons[choice - 1]);
        //     }
        // }

        // Console-only screen, commented out 2026-11-10 (no console output - nothing calls it; the Godot screen replaces it). Kept for reference:
        // /// <summary>
        // /// Display armor upgrade menu and handle selection
        // /// </summary>
        // public void UpgradeArmorMenu(Player.Player player)
        // {
        //     var upgradableArmor = GetUpgradableArmor(player);
        //
        //     if (upgradableArmor.Count == 0)
        //     {
        //         Console.WriteLine("\n❌ You don't have any armor ready for upgrade.");
        //         Console.WriteLine("Armor needs to gain experience in combat before it can be upgraded!");
        //         Console.WriteLine("\nPress any key to continue...");
        //         Console.ReadKey();
        //         return;
        //     }
        //
        //     Console.Clear();
        //     Console.WriteLine("=== ARMOR UPGRADES ===\n");
        //     Console.WriteLine($"Your Gold: {player.Gold}\n");
        //
        //     for (int i = 0; i < upgradableArmor.Count; i++)
        //     {
        //         var armor = upgradableArmor[i];
        //         int cost = CalculateUpgradeCost(armor);
        //         string equipped = armor == player.EquippedArmor ? " [EQUIPPED]" : "";
        //
        //         Console.WriteLine($"{i + 1}. {armor.GetDisplayName()}{equipped}");
        //         Console.WriteLine($"   Current: +{armor.Level} | Next: +{armor.Level + 1}");
        //         Console.WriteLine($"   Upgrade Cost: {cost} gold");
        //         Console.WriteLine($"   Defense: {armor.Defense} → {GetPreviewDefense(armor)}");
        //         Console.WriteLine();
        //     }
        //
        //     Console.WriteLine($"{upgradableArmor.Count + 1}. Cancel");
        //     Console.Write("\nSelect armor to upgrade: ");
        //
        //     string input = Console.ReadLine();
        //     if (int.TryParse(input, out int choice) && choice > 0 && choice <= upgradableArmor.Count)
        //     {
        //         UpgradeArmor(player, upgradableArmor[choice - 1]);
        //     }
        // }

        /// <summary>
        /// The gold cost to upgrade this weapon, with this blacksmith's skill discount -
        /// for a screen to show before the player confirms (the confirmation itself is the
        /// screen's job, before calling UpgradeWeapon).
        /// </summary>
        public int GetWeaponUpgradeCost(Weapon weapon, Player.Player player = null) =>
            player != null && player.FreeBlacksmithUpgrades > 0 ? 0 : CalculateUpgradeCost(weapon); // 0 while an upgrade is owed (Phase 8)

        /// <summary>
        /// The gold cost to upgrade this armor, with this blacksmith's skill discount - same
        /// as GetWeaponUpgradeCost, for armor.
        /// </summary>
        public int GetArmorUpgradeCost(Armor armor, Player.Player player = null) =>
            player != null && player.FreeBlacksmithUpgrades > 0 ? 0 : CalculateUpgradeCost(armor); // 0 while an upgrade is owed (Phase 8)

        /// <summary>
        /// Calculate the upgrade cost with blacksmith skill discount
        /// </summary>
        private int CalculateUpgradeCost(Weapon weapon)
        {
            int baseCost = weapon.GetUpgradeCost();

            // Skill level provides discount: 5% per skill level (max 50% discount at level 10)
            double discount = 1.0 - (SkillLevel * 0.05);
            int finalCost = (int)(baseCost * discount);

            return Math.Max(1, finalCost);  // Minimum 1 gold
        }

        /// <summary>
        /// Calculate the upgrade cost with blacksmith skill discount
        /// </summary>
        private int CalculateUpgradeCost(Armor armor)
        {
            int baseCost = armor.GetUpgradeCost();

            // Skill level provides discount: 5% per skill level (max 50% discount at level 10)
            double discount = 1.0 - (SkillLevel * 0.05);
            int finalCost = (int)(baseCost * discount);

            return Math.Max(1, finalCost);  // Minimum 1 gold
        }

        /// <summary>
        /// Preview what the weapon's damage will be after upgrade
        /// </summary>
        private string GetPreviewDamage(Weapon weapon)
        {
            // Calculate what stats will be at next level
            float nextLevelScaling = 1.0f + (weapon.Level * 0.01f);
            int nextMinDamage = (int)(weapon.MinDamage / (1.0f + ((weapon.Level - 1) * 0.01f)) * nextLevelScaling);
            int nextMaxDamage = (int)(weapon.MaxDamage / (1.0f + ((weapon.Level - 1) * 0.01f)) * nextLevelScaling);

            return $"{nextMinDamage}-{nextMaxDamage}";
        }

        /// <summary>
        /// Preview what the armor's defense will be after upgrade
        /// </summary>
        private int GetPreviewDefense(Armor armor)
        {
            // Calculate what defense will be at next level
            float nextLevelScaling = 1.0f + (armor.Level * 0.01f);
            int nextDefense = (int)(armor.Defense / (1.0f + ((armor.Level - 1) * 0.01f)) * nextLevelScaling);

            return nextDefense;
        }

        /// <summary>
        /// Upgrade a weapon (handles payment and upgrade) on the path the player chose from
        /// Weapon.GetUpgradeOptions (the three-way choice, wired 2026-12-16). Balanced (+1 min
        /// and max) is only the default for callers that don't offer the choice.
        /// TODO-GODOT: the blacksmith screen shows the three options and passes the pick.
        /// </summary>
        public bool UpgradeWeapon(Player.Player player, Weapon weapon,
            WeaponUpgradePath path = WeaponUpgradePath.Balanced, Systems.RNGManager rng = null)
        {
            // Check if weapon can be upgraded
            if (!weapon.ReadyForUpgrade)
            {
                Speak("That weapon isn't ready for an upgrade yet. It needs more battle experience!");
                return false;
            }

            // Check legendary restriction
            if (weapon.Rarity >= ItemRarity.Legendary && !CanUpgradeLegendary)
            {
                Speak("I'm not skilled enough to work with legendary equipment. You'll need a master blacksmith!");
                return false;
            }

            // The Blacksmith's thank-you (Phase 8 step 2): an owed upgrade costs nothing
            bool free = player.FreeBlacksmithUpgrades > 0;
            int cost = free ? 0 : CalculateUpgradeCost(weapon);

            // Check if player has enough gold
            if (player.Gold < cost)
            {
                Speak($"You need {cost} gold for this upgrade, but you only have {player.Gold} gold.");
                return false;
            }

            // The "Upgrade for X gold?" confirmation is the blacksmith screen's job, before this
            // call (the typed Y/N and the one-second pause were taken out 2026-11-10)

            // Perform upgrade
            if (free) player.FreeBlacksmithUpgrades--;
            else player.SpendGold(cost);

            GameLog.Write("*CLANG* *CLANG* *CLANG*");
            Speak("Let me work my magic...");

            weapon.CompleteUpgrade(path, rng ?? new Systems.RNGManager());

            Speak($"Done! Your {weapon.Name} is now +{weapon.Level}!");
            WeaponUpgraded?.Invoke(weapon);
            return true;
        }

        /// <summary>
        /// Upgrade armor (handles payment and upgrade)
        /// </summary>
        public bool UpgradeArmor(Player.Player player, Armor armor)
        {
            // Check if armor can be upgraded
            if (!armor.ReadyForUpgrade)
            {
                Speak("That armor isn't ready for an upgrade yet. It needs more battle experience!");
                return false;
            }

            // Check legendary restriction
            if (armor.Rarity >= ItemRarity.Legendary && !CanUpgradeLegendary)
            {
                Speak("I'm not skilled enough to work with legendary equipment. You'll need a master blacksmith!");
                return false;
            }

            // The Blacksmith's thank-you (Phase 8 step 2): an owed upgrade costs nothing
            bool free = player.FreeBlacksmithUpgrades > 0;
            int cost = free ? 0 : CalculateUpgradeCost(armor);

            // Check if player has enough gold
            if (player.Gold < cost)
            {
                Speak($"You need {cost} gold for this upgrade, but you only have {player.Gold} gold.");
                return false;
            }

            // The "Upgrade for X gold?" confirmation is the blacksmith screen's job, before this
            // call (the typed Y/N and the one-second pause were taken out 2026-11-10)

            // Perform upgrade
            if (free) player.FreeBlacksmithUpgrades--;
            else player.SpendGold(cost);

            GameLog.Write("*CLANG* *CLANG* *CLANG*");
            Speak("Let me work my magic...");

            armor.CompleteUpgrade();

            Speak($"Done! Your {armor.Name} is now +{armor.Level}!");
            ArmorUpgraded?.Invoke(armor);
            return true;
        }

        // Console-only screen, commented out 2026-11-10 (no console output - nothing calls it; the Godot screen replaces it). Kept for reference:
        // /// <summary>
        // /// Display price information based on rarity and level
        // /// </summary>
        // public void ShowPriceGuide()
        // {
        //     Console.Clear();
        //     Console.WriteLine("=== UPGRADE PRICING GUIDE ===\n");
        //     Speak("Here's how I calculate my prices...\n");
        //
        //     Console.WriteLine("Base Cost Formula: 30 gold × (item level + 1)\n");
        //
        //     Console.WriteLine("Rarity Multipliers:");
        //     Console.WriteLine("  Common:    1.0x");
        //     Console.WriteLine("  Uncommon:  1.5x");
        //     Console.WriteLine("  Rare:      2.0x");
        //     Console.WriteLine("  Legendary: 5.0x\n");
        //
        //     Console.WriteLine($"My Skill Discount: {SkillLevel * 5}% off all upgrades!\n");
        //
        //     Console.WriteLine("Examples:");
        //     Console.WriteLine($"  Common Weapon Lv1→2:  {(int)(60 * (1.0 - SkillLevel * 0.05))} gold");
        //     Console.WriteLine($"  Rare Weapon Lv5→6:    {(int)(360 * (1.0 - SkillLevel * 0.05))} gold");
        //     Console.WriteLine($"  Legendary Armor Lv10→11: {(int)(1650 * (1.0 - SkillLevel * 0.05))} gold\n");
        //
        //     Console.WriteLine("Press any key to continue...");
        //     Console.ReadKey();
        // }

        // Console-only screen, commented out 2026-11-10 (no console output - nothing calls it; the Godot screen replaces it). Kept for reference:
        // /// <summary>
        // /// Main interaction loop with the blacksmith
        // /// </summary>
        // public void Interact(Player.Player player)
        // {
        //     bool shopping = true;
        //
        //     while (shopping)
        //     {
        //         ShowServices(player);
        //         string choice = Console.ReadLine();
        //
        //         switch (choice)
        //         {
        //             case "1":
        //                 UpgradeWeaponMenu(player);
        //                 break;
        //             case "2":
        //                 UpgradeArmorMenu(player);
        //                 break;
        //             case "3":
        //                 ShowPriceGuide();
        //                 break;
        //             case "4":
        //                 Speak("Come back anytime!");
        //                 shopping = false;
        //                 break;
        //             default:
        //                 Console.WriteLine("\nInvalid choice. Press any key to continue...");
        //                 Console.ReadKey();
        //                 break;
        //         }
        //     }
        // }
    }
}