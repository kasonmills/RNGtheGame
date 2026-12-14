using GameLogic.Magic;
using GameLogic.Systems;

namespace GameLogic.Items
{
    /// <summary>
    /// A scroll that teaches one spell (Phase 6 step 4). The player gets it from a town spell NPC,
    /// bought or given, and reading it (Player.LearnFromScroll) teaches the spell and uses it up.
    /// Scrolls teach the player only. They don't stack and can't be sold (my default - selling one
    /// would only waste the spell).
    /// </summary>
    public class SpellScroll : Item
    {
        public SpellId Spell { get; }

        public SpellScroll(SpellId spell)
            : base($"Scroll of {Spells.Get(spell).Name}", Spells.Get(spell).Description, ItemRarity.Common, ItemCategory.Scroll, value: 0)
        {
            Spell = spell;
            IsSellable = false;
            IsStackable = false;
            MaxStackSize = 1;
        }

        public override string GetInfo()
        {
            var spell = Spells.Get(Spell);
            return $"{GetDisplayName()}\n" +
                   $"Teaches the spell {spell.Name}: {spell.Description}\n" +
                   "Read it to learn the spell. It's used up.\n";
        }

        /// <summary>Read the scroll: learn the spell (see Player.LearnFromScroll). The message goes to the log.</summary>
        public override void Use(Entities.Player.Player player)
        {
            player.LearnFromScroll(this, out string message);
            GameLog.Write(message);
        }

        /// <summary>Scrolls don't change stats.</summary>
        public override void ModifyStat(Entities.Player.Player player) { }
    }
}
