using System;
using System.Collections.Generic;
using System.Linq;
using GameLogic.Items;

namespace GameLogic.Magic
{
    /// <summary>
    /// The MVP spells (spell_list.md - final 2026-11-24): 11 spells plus the free Mage Blast.
    /// The names are saved (known spells, cost extras), so don't rename one without mapping it.
    /// </summary>
    public enum SpellId
    {
        MageBlast,
        // Damage
        Fireball,
        FrostLance,
        ChainLightning,
        PoisonCloud,
        // Support
        Mend,
        CombatElixir,
        Purify,
        Rekindle,
        // Luck (Fluke can cast these)
        FortunesFavor,
        IllOmen,
        Doom
    }

    /// <summary>Who a spell can be aimed at.</summary>
    public enum SpellTarget
    {
        SingleEnemy,
        UpToThreeEnemies,   // Aimed at one; up to 2 more are hit as well (Chain Lightning)
        AllEnemies,
        SingleAlly,         // A standing party member, the caster included
        AllAllies,          // The whole standing party
        FallenAlly          // A party member who is down (Rekindle)
    }

    /// <summary>The kind of spell, as the spell list groups them.</summary>
    public enum SpellSchool
    {
        Damage,
        Support,
        Luck
    }

    /// <summary>
    /// One spell's fixed data: its recipe (3 unique components, and for some a 4th from a named
    /// group, chosen when cast), who it targets and its cooldown. The amounts of each component
    /// come from SpellCosts (by rarity, plus the save's difficulty extra). Spells scale with the
    /// caster's level and don't level up themselves (decided 2026-11-20).
    /// </summary>
    public sealed class SpellDefinition
    {
        public SpellId Id { get; }
        public string Name { get; }
        public string Description { get; }
        public SpellSchool School { get; }
        public SpellTarget Target { get; }

        /// <summary>Turns before it can be cast again - only the big spells have one (decided 2026-11-20 / 2026-11-24).</summary>
        public int Cooldown { get; }

        /// <summary>The 3 unique components (none for Mage Blast).</summary>
        public IReadOnlyList<SpellComponentType> Components { get; }

        /// <summary>The 4th slot: any component of this group, picked when cast (null - none).</summary>
        public SpellComponentGroup? GroupSlot { get; }

        public bool IsLuckSpell => School == SpellSchool.Luck;
        public bool NeedsComponents => Components.Count > 0;
        public bool AimsAtEnemies => Target is SpellTarget.SingleEnemy or SpellTarget.UpToThreeEnemies or SpellTarget.AllEnemies;

        internal SpellDefinition(SpellId id, string name, string description, SpellSchool school, SpellTarget target,
            int cooldown, SpellComponentType[] components, SpellComponentGroup? groupSlot = null)
        {
            Id = id;
            Name = name;
            Description = description;
            School = school;
            Target = target;
            Cooldown = cooldown;
            Components = components;
            GroupSlot = groupSlot;
        }
    }

    /// <summary>
    /// The spell list (spell_list.md). Effects are in SpellEffects; numbers are placeholders, to
    /// retune after playtesting.
    /// </summary>
    public static class Spells
    {
        private static readonly Dictionary<SpellId, SpellDefinition> _all = new[]
        {
            new SpellDefinition(SpellId.MageBlast, "Mage Blast",
                "A weak burst of raw magic - it uses no components, so it never hits hard. Never misses.",
                SpellSchool.Damage, SpellTarget.SingleEnemy, 0, Array.Empty<SpellComponentType>()),

            new SpellDefinition(SpellId.Fireball, "Fireball",
                "Hurl a ball of fire at one enemy. It may set them burning.",
                SpellSchool.Damage, SpellTarget.SingleEnemy, 0,
                new[] { SpellComponentType.Rubeetles, SpellComponentType.Kellycones, SpellComponentType.Roseberries }),
            new SpellDefinition(SpellId.FrostLance, "Frost Lance",
                "A spear of ice that hits one enemy and slows them.",
                SpellSchool.Damage, SpellTarget.SingleEnemy, 0,
                new[] { SpellComponentType.Sapphider, SpellComponentType.Min, SpellComponentType.Blueberries }),
            new SpellDefinition(SpellId.ChainLightning, "Chain Lightning",
                "Lightning that leaps between up to 3 enemies.",
                SpellSchool.Damage, SpellTarget.UpToThreeEnemies, 2,
                new[] { SpellComponentType.Amberbees, SpellComponentType.Crystacricket, SpellComponentType.Draviteflies },
                SpellComponentGroup.Bugs),
            new SpellDefinition(SpellId.PoisonCloud, "Poison Cloud",
                "A choking cloud that poisons every enemy.",
                SpellSchool.Damage, SpellTarget.AllEnemies, 2,
                new[] { SpellComponentType.Poisonshroom, SpellComponentType.Berylflies, SpellComponentType.Spotshroom },
                SpellComponentGroup.Mushrooms),

            new SpellDefinition(SpellId.Mend, "Mend",
                "Close one ally's wounds.",
                SpellSchool.Support, SpellTarget.SingleAlly, 0,
                new[] { SpellComponentType.Haleshroom, SpellComponentType.Honeyberries, SpellComponentType.Appleberries }),
            new SpellDefinition(SpellId.CombatElixir, "Combat Elixir",
                "One ally hits harder and takes less damage for a while.",
                SpellSchool.Support, SpellTarget.SingleAlly, 0,
                new[] { SpellComponentType.Strengthshroom, SpellComponentType.Shieldshroom, SpellComponentType.LaurelScales }),
            new SpellDefinition(SpellId.Purify, "Purify",
                "Wash every harmful effect off one ally - even turning a chicken back.",
                SpellSchool.Support, SpellTarget.SingleAlly, 0,
                new[] { SpellComponentType.Fairyshroom, SpellComponentType.Lavenjade, SpellComponentType.Mossmary }),
            new SpellDefinition(SpellId.Rekindle, "Rekindle",
                "Call a fallen ally back to their feet.",
                SpellSchool.Support, SpellTarget.FallenAlly, 5,
                new[] { SpellComponentType.PhoenixEmber, SpellComponentType.Melonberries, SpellComponentType.ForestFern }),

            new SpellDefinition(SpellId.FortunesFavor, "Fortune's Favor",
                "Luck smiles on the whole party - better hits and more crits.",
                SpellSchool.Luck, SpellTarget.AllAllies, 0,
                new[] { SpellComponentType.Horseshoe, SpellComponentType.Ladybug, SpellComponentType.Bamboo },
                SpellComponentGroup.Lucky),
            new SpellDefinition(SpellId.IllOmen, "Ill Omen",
                "Curse one enemy with bad luck - they miss more and crit less.",
                SpellSchool.Luck, SpellTarget.SingleEnemy, 0,
                new[] { SpellComponentType.BlackCatFur, SpellComponentType.BrokenMirror, SpellComponentType.Opalant }),
            new SpellDefinition(SpellId.Doom, "Doom",
                "For a short while, every enemy's luck turns against them.",
                SpellSchool.Luck, SpellTarget.AllEnemies, 4,
                new[] { SpellComponentType.NegativityCrystal, SpellComponentType.RavenFeather, SpellComponentType.Blackberries },
                SpellComponentGroup.Unlucky),
        }.ToDictionary(spell => spell.Id);

        public static SpellDefinition Get(SpellId id) => _all[id];

        public static IEnumerable<SpellDefinition> All => _all.Values;

        /// <summary>The spell with this saved name ("Fireball" or "FrostLance"), or null.</summary>
        public static SpellId? FindByName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            if (Enum.TryParse(name.Replace(" ", "").Replace("'", ""), true, out SpellId id)) return id;
            return null;
        }
    }
}
