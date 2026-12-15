using System;
using System.Collections.Generic;
using System.Linq;
using GameLogic.Entities;

namespace GameLogic.Items
{
    /// <summary>
    /// A weapon's enchant from the blacksmith's apprentice (decided 2026-11-24, built 2026-12-15 -
    /// Phase 8 step 3). One per weapon; enchanting again replaces it. Saved on the weapon.
    /// </summary>
    public enum WeaponEnchant
    {
        None,
        Flame,     // A chance to burn
        Frost,     // A chance to slow
        Venom,     // A chance to poison
        Storm,     // A chance to also hit a 2nd enemy
        Keen,      // + crit chance
        True,      // + hit chance
        Vampiric   // Heals a share of the damage dealt
    }

    /// <summary>
    /// The enchanting rules (decided 2026-11-24). Each finished step of the apprentice's questline
    /// opens a tier: step 1 Flame and Keen, step 2 Frost and True, step 3 Venom and Storm, step 4
    /// Vampiric - and step 4 also makes every enchant stronger, enchanted weapons included (the
    /// strength is read when it's used, so nothing needs re-enchanting). Recipes, gold prices and
    /// the stronger numbers are placeholders, to tune.
    /// </summary>
    public static class Enchanting
    {
        /// <summary>The step of the apprentice's questline that opens this enchant (1-4).</summary>
        public static int GetTier(WeaponEnchant enchant) => enchant switch
        {
            WeaponEnchant.Flame or WeaponEnchant.Keen => 1,
            WeaponEnchant.Frost or WeaponEnchant.True => 2,
            WeaponEnchant.Venom or WeaponEnchant.Storm => 3,
            WeaponEnchant.Vampiric => 4,
            _ => int.MaxValue
        };

        /// <summary>The tier at which every enchant gets stronger.</summary>
        public const int EmpoweredTier = 4;

        /// <summary>
        /// The enchant's number: a % chance for Flame, Frost, Venom and Storm, + percentage points
        /// for Keen (crit) and True (hit), % of the damage healed for Vampiric. Decided: 15 / 15 /
        /// 15 / 10 / +5 / +5 / 10; empowered (step 4) - placeholders: 25 / 25 / 25 / 15 / +8 / +8 / 15.
        /// </summary>
        public static int GetStrength(WeaponEnchant enchant, bool empowered) => enchant switch
        {
            WeaponEnchant.Flame or WeaponEnchant.Frost or WeaponEnchant.Venom => empowered ? 25 : 15,
            WeaponEnchant.Storm => empowered ? 15 : 10,
            WeaponEnchant.Keen or WeaponEnchant.True => empowered ? 8 : 5,
            WeaponEnchant.Vampiric => empowered ? 15 : 10,
            _ => 0
        };

        /// <summary>Every enchant open at this tier (0 = none yet).</summary>
        public static List<WeaponEnchant> GetAvailable(int tier) =>
            Enum.GetValues(typeof(WeaponEnchant)).Cast<WeaponEnchant>()
                .Where(e => e != WeaponEnchant.None && GetTier(e) <= tier)
                .ToList();

        /// <summary>The gold an enchant costs, rising with the weapon's rarity (placeholders).</summary>
        public static int GetGoldCost(Weapon weapon) => weapon.Rarity switch
        {
            ItemRarity.Common => 100,
            ItemRarity.Uncommon => 200,
            ItemRarity.Rare => 400,
            _ => 800
        };

        /// <summary>
        /// The 2-3 fitting components each enchant takes (placeholders - decided only that Flame
        /// uses Kellycones and Rubeetles).
        /// </summary>
        public static IReadOnlyDictionary<SpellComponentType, int> GetRecipe(WeaponEnchant enchant) => enchant switch
        {
            WeaponEnchant.Flame => new Dictionary<SpellComponentType, int> { [SpellComponentType.Kellycones] = 2, [SpellComponentType.Rubeetles] = 1 },
            WeaponEnchant.Frost => new Dictionary<SpellComponentType, int> { [SpellComponentType.Crystacricket] = 1, [SpellComponentType.Blueberries] = 2 },
            WeaponEnchant.Venom => new Dictionary<SpellComponentType, int> { [SpellComponentType.Poisonshroom] = 2, [SpellComponentType.Sapphider] = 1 },
            WeaponEnchant.Storm => new Dictionary<SpellComponentType, int> { [SpellComponentType.Draviteflies] = 2, [SpellComponentType.Min] = 1 },
            WeaponEnchant.Keen => new Dictionary<SpellComponentType, int> { [SpellComponentType.Crystacricket] = 1, [SpellComponentType.MyrtleNeedles] = 2 },
            WeaponEnchant.True => new Dictionary<SpellComponentType, int> { [SpellComponentType.Blueberries] = 2, [SpellComponentType.MyrtleNeedles] = 1 },
            WeaponEnchant.Vampiric => new Dictionary<SpellComponentType, int> { [SpellComponentType.Blackberries] = 2, [SpellComponentType.RavenFeather] = 1 },
            _ => new Dictionary<SpellComponentType, int>()
        };

        /// <summary>A line for the weapon's info ("Flame (15% to burn)").</summary>
        public static string Describe(WeaponEnchant enchant, bool empowered)
        {
            int n = GetStrength(enchant, empowered);
            return enchant switch
            {
                WeaponEnchant.Flame => $"Flame ({n}% to burn)",
                WeaponEnchant.Frost => $"Frost ({n}% to slow)",
                WeaponEnchant.Venom => $"Venom ({n}% to poison)",
                WeaponEnchant.Storm => $"Storm ({n}% to also hit a 2nd enemy)",
                WeaponEnchant.Keen => $"Keen (+{n}% crit)",
                WeaponEnchant.True => $"True (+{n}% hit)",
                WeaponEnchant.Vampiric => $"Vampiric (heals {n}% of the damage dealt)",
                _ => "None"
            };
        }

        /// <summary>
        /// The enchant working on this attacker's hits right now: their weapon's, for the player and
        /// companions. None for enemies, a chicken (Polymorph - its gear does nothing) and Chance in
        /// cat form (his gear does nothing).
        /// </summary>
        public static WeaponEnchant GetActiveEnchant(Entity attacker)
        {
            if (attacker == null || attacker is Entities.Enemies.EnemyBase) return WeaponEnchant.None;
            if (attacker.HasEffect<Abilities.PolymorphEffect>()) return WeaponEnchant.None;
            if (attacker is Entities.NPCs.Companions.CompanionBase companion && !companion.GearWorks) return WeaponEnchant.None;
            var weapon = attacker switch
            {
                Entities.Player.Player player => player.EquippedWeapon,
                Entities.NPCs.NPCBase npc => npc.EquippedWeapon,
                _ => null
            };
            return weapon?.Enchant ?? WeaponEnchant.None;
        }
    }
}
