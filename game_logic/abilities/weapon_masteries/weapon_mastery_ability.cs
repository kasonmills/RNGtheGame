using System;
using GameLogic.Entities;
using GameLogic.Items;
using GameLogic.Systems;

namespace GameLogic.Abilities.WeaponMasteries
{
    /// <summary>
    /// The 4 weapon families a mastery covers (decided 2026-11-19).
    /// </summary>
    public enum WeaponFamily
    {
        Blades,  // Sword, dagger
        Heavy,   // Axe, mace, spear
        Ranged,  // Bow, crossbow
        Arcane   // Staff, wand
    }

    /// <summary>
    /// Weapon Mastery - a passive ability that gives bonuses while the player wields a weapon of
    /// its family. Replaces the 9 single-weapon masteries (merged 2026-12-01).
    /// Level 1: +3% accuracy, +7% attack damage, +2% crit chance.
    /// Max level: +10% accuracy, +20% attack damage, +6% crit chance (rescaled 2026-12-04).
    /// </summary>
    public class WeaponMasteryAbility : Ability
    {
        // Level 1 / max values (ability_rescale.md - approved 2026-12-04; placeholders)
        public const int MinAccuracy = 3, MaxAccuracy = 10;   // % hit chance (x base)
        public const int MinDamage = 7, MaxDamage = 20;       // % damage
        public const int MinCrit = 2, MaxCrit = 6;            // % crit chance

        /// <summary>XP each player attack with one of the family's weapons - about 2 fights a level (decided 2026-12-04,
        /// tools/xp_estimate.py).</summary>
        public override int TriggerXP => 4;

        public WeaponFamily Family { get; }

        public WeaponMasteryAbility(WeaponFamily family)
        {
            Family = family;
            Name = $"{family} Mastery";
            Description = $"Your skill with {GetFamilyWeaponsText(family)} grants you enhanced accuracy, damage, and critical strike potential when wielding one.";
            IsPassive = true;
            Rarity = AbilityRarity.Rare;
            Cooldown = 0;
            TargetType = AbilityTarget.Self;
        }

        /// <summary>
        /// The family a weapon type belongs to.
        /// </summary>
        public static WeaponFamily GetFamily(WeaponType type)
        {
            return type switch
            {
                WeaponType.Sword or WeaponType.Dagger => WeaponFamily.Blades,
                WeaponType.Axe or WeaponType.Mace or WeaponType.Spear => WeaponFamily.Heavy,
                WeaponType.Bow or WeaponType.Crossbow => WeaponFamily.Ranged,
                WeaponType.Staff or WeaponType.Wand => WeaponFamily.Arcane,
                _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Weapon type has no mastery family.")
            };
        }

        /// <summary>
        /// The family an old single-weapon mastery name ("Sword Mastery" ...) maps to, for saves
        /// made before the merge. Null if the name isn't one of the 9 old masteries.
        /// </summary>
        public static WeaponFamily? GetFamilyForOldMasteryName(string abilityName)
        {
            foreach (WeaponType type in Enum.GetValues(typeof(WeaponType)))
            {
                if (abilityName == $"{type} Mastery")
                    return GetFamily(type);
            }
            return null;
        }

        private static string GetFamilyWeaponsText(WeaponFamily family)
        {
            return family switch
            {
                WeaponFamily.Blades => "swords and daggers",
                WeaponFamily.Heavy => "axes, maces and spears",
                WeaponFamily.Ranged => "bows and crossbows",
                WeaponFamily.Arcane => "staves and wands",
                _ => "weapons"
            };
        }

        public int GetAccuracyBonus() => GetScaledValueInt(MinAccuracy, MaxAccuracy);
        public int GetAttackDamageBonus() => GetScaledValueInt(MinDamage, MaxDamage);
        public int GetCritChanceBonus() => GetScaledValueInt(MinCrit, MaxCrit);
        public double GetAccuracyMultiplier() => GetAccuracyBonus() / 100.0;
        public double GetDamageMultiplier() => 1.0 + (GetAttackDamageBonus() / 100.0);

        public bool IsWieldingCorrectWeapon(Entity entity)
        {
            if (entity is Entities.Player.Player player)
            {
                return player.EquippedWeapon != null &&
                       GetFamily(player.EquippedWeapon.Type) == Family;
            }
            return false;
        }

        protected override void OnLevelUp()
        {
            if (Level % 10 == 0)
            {
                GameLog.Write($"Your {Family.ToString().ToLower()} mastery improves! Now: +{GetAccuracyBonus()}% accuracy, +{GetAttackDamageBonus()}% damage, +{GetCritChanceBonus()}% crit chance!");
            }
        }

        public override string GetInfo()
        {
            string info = $"{Name} (Lv.{Level}/{MaxLevel}) [PASSIVE]\n" +
                         $"{Description}\n\n" +
                         $"Current Bonuses (when wielding {GetFamilyWeaponsText(Family)}):\n" +
                         $"  Accuracy: +{GetAccuracyBonus()}%\n" +
                         $"  Attack Damage: +{GetAttackDamageBonus()}%\n" +
                         $"  Critical Hit Chance: +{GetCritChanceBonus()}%\n";

            if (Level < MaxLevel)
            {
                int nextMilestone = ((Level / 10) + 1) * 10;
                if (nextMilestone > MaxLevel) nextMilestone = MaxLevel;
                var temp = new WeaponMasteryAbility(Family) { Level = nextMilestone };
                info += $"\nNext Milestone: Level {nextMilestone}\n" +
                       $"  Accuracy: +{temp.GetAccuracyBonus()}%\n" +
                       $"  Damage: +{temp.GetAttackDamageBonus()}%\n" +
                       $"  Crit Chance: +{temp.GetCritChanceBonus()}%";
            }
            else
            {
                info += "\nMax level reached! All bonuses at maximum.";
            }

            info += $"\n\nXP: {Experience}/{ExperienceToNextLevel}";
            return info;
        }

        public override void Execute(Entity user, Entity target, RNGManager rng)
        {
            GameLog.Write($"{Name} is a passive ability providing bonuses when wielding {GetFamilyWeaponsText(Family)}.");
            GameLog.Write($"Current bonuses: +{GetAccuracyBonus()}% accuracy, +{GetAttackDamageBonus()}% damage, +{GetCritChanceBonus()}% crit chance");
            GameLog.Write("It is always active and cannot be manually used.");
        }
    }
}
