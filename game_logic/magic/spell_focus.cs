using System;
using GameLogic.Abilities.WeaponMasteries;
using GameLogic.Entities;
using GameLogic.Entities.NPCs;
using GameLogic.Items;

namespace GameLogic.Magic
{
    /// <summary>
    /// Staves and wands as spell foci (Phase 6 step 3, decided 2026-12-03). A focus is not
    /// needed to cast - it only makes the holder's spells better, by its type and rarity
    /// (placeholders, to retune after playtesting):
    /// - a staff adds spell damage (Mage Blast included - damage only, decided 2026-12-14);
    /// - a wand adds spell hit and crit chance (Mage Blast never rolls either, so a wand does
    ///   nothing for it).
    /// The player's Arcane Mastery multiplies the bonus, x1.0 at level 1 up to x2.0 at max.
    /// Read by DamageCalculator.CalculateSpell. For plain attacks staves and wands are ordinary
    /// ranged weapons.
    /// </summary>
    public static class SpellFocus
    {
        /// <summary>A staff's spell damage bonus, in %, by rarity.</summary>
        public static int GetStaffDamagePercent(ItemRarity rarity) => rarity switch
        {
            ItemRarity.Common => 5,
            ItemRarity.Uncommon => 10,
            ItemRarity.Rare => 15,
            ItemRarity.Legendary => 25,
            _ => 0
        };

        /// <summary>A wand's spell hit chance bonus, in points, by rarity.</summary>
        public static int GetWandHitBonus(ItemRarity rarity) => rarity switch
        {
            ItemRarity.Common => 3,
            ItemRarity.Uncommon => 5,
            ItemRarity.Rare => 8,
            ItemRarity.Legendary => 12,
            _ => 0
        };

        /// <summary>A wand's spell crit chance bonus, in points, by rarity.</summary>
        public static int GetWandCritBonus(ItemRarity rarity) => rarity switch
        {
            ItemRarity.Common => 2,
            ItemRarity.Uncommon => 3,
            ItemRarity.Rare => 5,
            ItemRarity.Legendary => 8,
            _ => 0
        };

        /// <summary>The weapon a caster holds (the player or a companion), or null.</summary>
        public static Weapon GetFocus(Entity caster) => caster switch
        {
            Entities.Player.Player player => player.EquippedWeapon,
            NPCBase npc => npc.EquippedWeapon,
            _ => null
        };

        /// <summary>
        /// What the Arcane Mastery multiplies the focus bonus by: its value for a player who has
        /// it and holds a staff or wand, otherwise 1.
        /// </summary>
        public static double GetMasteryMultiplier(Entity caster)
        {
            if (caster is Entities.Player.Player player
                && player.SelectedAbility is WeaponMasteryAbility mastery
                && mastery.Family == WeaponFamily.Arcane
                && mastery.IsWieldingCorrectWeapon(player))
            {
                return mastery.GetFocusBonusMultiplier();
            }
            return 1.0;
        }

        /// <summary>The caster's spell damage bonus, in % (0 without a staff).</summary>
        public static double GetSpellDamagePercent(Entity caster)
        {
            var focus = GetFocus(caster);
            if (focus == null || focus.Type != WeaponType.Staff)
                return 0;
            return GetStaffDamagePercent(focus.Rarity) * GetMasteryMultiplier(caster);
        }

        /// <summary>The caster's spell hit chance bonus, in points (0 without a wand).</summary>
        public static int GetSpellHitBonus(Entity caster)
        {
            var focus = GetFocus(caster);
            if (focus == null || focus.Type != WeaponType.Wand)
                return 0;
            return Round(GetWandHitBonus(focus.Rarity) * GetMasteryMultiplier(caster));
        }

        /// <summary>The caster's spell crit chance bonus, in points (0 without a wand).</summary>
        public static int GetSpellCritBonus(Entity caster)
        {
            var focus = GetFocus(caster);
            if (focus == null || focus.Type != WeaponType.Wand)
                return 0;
            return Round(GetWandCritBonus(focus.Rarity) * GetMasteryMultiplier(caster));
        }

        private static int Round(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
    }
}
