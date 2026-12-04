using System;
using System.Collections.Generic;
using System.Linq;
using GameLogic.Items;
using GameLogic.Systems;

namespace GameLogic.Magic
{
    /// <summary>
    /// One line of a spell's cost: a named component, or "any" of a group (the 4th slot), and how
    /// many.
    /// </summary>
    public sealed class SpellCostLine
    {
        public SpellComponentType? Component { get; init; }
        public SpellComponentGroup? Group { get; init; }
        public int Amount { get; init; }

        public string Label => Component.HasValue
            ? $"{Amount} {SpellComponent.GetName(Component.Value)}"
            : $"{Amount} of any {Group.ToString().ToLowerInvariant()}";
    }

    /// <summary>
    /// What spells cost in this save (decided 2026-12-03): each component in a recipe is needed
    /// x3 if Common, x2 if Uncommon, x1 if Rare - the 4th slot too. Difficulty adds to the Common
    /// and Uncommon amounts (Normal +0, Hard +0-1, Difficult +1-2, Unfair +2-3), rolled separately
    /// for each component of each spell; Rares get +1 on Unfair only. Rolled once per save (my
    /// default) and saved, so a spell's cost never changes mid-game and reloading can't re-roll
    /// it; rolled again if the difficulty changes. Mage Blast costs nothing; the army camp's
    /// waves make every spell free (FightRules.ComponentsAreFree).
    /// </summary>
    public sealed class SpellCosts
    {
        /// <summary>Slot index used for the 4th ("any X") slot.</summary>
        public const int GroupSlotIndex = 3;

        private readonly Dictionary<(SpellId Spell, int Slot), int> _extra = new();

        /// <summary>The difficulty the extras were rolled for (null - not rolled yet).</summary>
        public DifficultyLevel? RolledFor { get; private set; }

        // ----- The rules -----

        /// <summary>A spell's amount of a component by its rarity: Common 3, Uncommon 2, Rare 1.</summary>
        public static int BaseAmount(ItemRarity rarity) => rarity switch
        {
            ItemRarity.Common => 3,
            ItemRarity.Uncommon => 2,
            _ => 1
        };

        /// <summary>A permanent stat potion's amount: one more than a spell's (decided 2026-12-04 -
        /// Common 4, Uncommon 3, Rare 2), with no difficulty extra.</summary>
        public static int PotionAmount(ItemRarity rarity) => BaseAmount(rarity) + 1;

        /// <summary>The difficulty extra's range for a component of this rarity.</summary>
        public static (int Min, int Max) ExtraRange(ItemRarity rarity, DifficultyLevel difficulty)
        {
            if (rarity != ItemRarity.Common && rarity != ItemRarity.Uncommon)
            {
                return difficulty == DifficultyLevel.Unfair ? (1, 1) : (0, 0);
            }
            return difficulty switch
            {
                DifficultyLevel.Hard => (0, 1),
                DifficultyLevel.Difficult => (1, 2),
                DifficultyLevel.Unfair => (2, 3),
                _ => (0, 0)
            };
        }

        /// <summary>The rarity of a group's components (they share one).</summary>
        public static ItemRarity GroupRarity(SpellComponentGroup group) =>
            SpellComponent.GetRarity(SpellComponent.GetGroupTypes(group)[0]);

        // ----- This save -----

        /// <summary>
        /// Roll the extras for this difficulty if they haven't been (or were rolled for another
        /// difficulty). Safe to call any time - a fight start calls it.
        /// </summary>
        public void EnsureRolled(DifficultyLevel difficulty, RNGManager rng)
        {
            if (RolledFor == difficulty) return;

            _extra.Clear();
            foreach (var spell in Spells.All.Where(s => s.NeedsComponents))
            {
                for (int slot = 0; slot < spell.Components.Count; slot++)
                {
                    var (min, max) = ExtraRange(SpellComponent.GetRarity(spell.Components[slot]), difficulty);
                    _extra[(spell.Id, slot)] = min == max ? min : rng.Roll(min, max);
                }
                if (spell.GroupSlot.HasValue)
                {
                    var (min, max) = ExtraRange(GroupRarity(spell.GroupSlot.Value), difficulty);
                    _extra[(spell.Id, GroupSlotIndex)] = min == max ? min : rng.Roll(min, max);
                }
            }
            RolledFor = difficulty;
        }

        /// <summary>The difficulty extra on one slot of a spell (0 if not rolled).</summary>
        public int GetExtra(SpellId spell, int slot) => _extra.TryGetValue((spell, slot), out int extra) ? extra : 0;

        /// <summary>The full cost of a spell in this save, one line per component (empty for Mage Blast).</summary>
        public IReadOnlyList<SpellCostLine> GetCost(SpellId id)
        {
            var spell = Spells.Get(id);
            var lines = new List<SpellCostLine>();
            for (int slot = 0; slot < spell.Components.Count; slot++)
            {
                var type = spell.Components[slot];
                lines.Add(new SpellCostLine
                {
                    Component = type,
                    Amount = BaseAmount(SpellComponent.GetRarity(type)) + GetExtra(id, slot)
                });
            }
            if (spell.GroupSlot.HasValue)
            {
                lines.Add(new SpellCostLine
                {
                    Group = spell.GroupSlot.Value,
                    Amount = BaseAmount(GroupRarity(spell.GroupSlot.Value)) + GetExtra(id, GroupSlotIndex)
                });
            }
            return lines;
        }

        // ----- Saving -----

        /// <summary>The rolled extras, for the save (only the non-zero ones).</summary>
        public List<(string Spell, int Slot, int Extra)> ToSave() =>
            _extra.Where(pair => pair.Value != 0)
                  .Select(pair => (pair.Key.Spell.ToString(), pair.Key.Slot, pair.Value))
                  .ToList();

        /// <summary>Put back saved extras (an old save has none - they're rolled at the next fight).</summary>
        public void Restore(DifficultyLevel? rolledFor, IEnumerable<(string Spell, int Slot, int Extra)> saved)
        {
            _extra.Clear();
            RolledFor = rolledFor;
            if (saved == null) return;
            foreach (var (name, slot, extra) in saved)
            {
                var id = Spells.FindByName(name);
                if (id.HasValue) _extra[(id.Value, slot)] = extra;
            }
        }
    }
}
