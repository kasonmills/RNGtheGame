using System;
using GameLogic.Entities;
using GameLogic.Magic;
using GameLogic.Systems;

namespace GameLogic.Entities.NPCs.Companions
{
    /// <summary>
    /// Fluke, the luck wizard (built 2026-12-15, Phase 7 step 6 - rules decided 2026-11-19, see
    /// done.md). The last companion to join.
    /// - Lucky Aura (placeholder name - section 2 of the to-do list): while he's standing in a
    ///   fight, each party hit, crit and damage roll - attacks and spells, everyone's - has a chance
    ///   to be rolled twice, keeping the better (10% at level 1 up to 30% at level 40). Plugged into
    ///   DamageCalculator through CombatManager.GetLuckyAuraChance.
    /// - His spells: the 3 luck spells (Fortune's Favor, Ill Omen, Doom) and the free Mage Blast.
    ///   Any other spell is a 50/50 gamble: it fizzles (turn and components wasted) or backfires on
    ///   him (CombatManager.ProcessCastSpell).
    /// - Any weapon, like the player. Simple auto: he attacks, and the aura works on its own - he
    ///   only casts under direct control (CastsOnAuto).
    /// </summary>
    public class CompanionFluke : CompanionBase
    {
        /// <summary>The aura's chance (%) at level 1.</summary>
        public const int LuckyAuraMinChance = 10;

        /// <summary>The aura's chance (%) at the level cap.</summary>
        public const int LuckyAuraMaxChance = 30;

        /// <summary>The chance (%) a non-luck spell fizzles - otherwise it backfires on him.</summary>
        public const int FizzleChance = 50;

        /// <summary>Targets on auto: a random enemy (decided 2026-11-19).</summary>
        public override Enemies.EnemyTargetPattern Targeting => Enemies.EnemyTargetPattern.Random;

        /// <summary>A wizard - placed in the back row when he joins. His wand is a ranged weapon.</summary>
        public override bool PrefersBackRow => true;

        /// <summary>His own spellbook - the luck spells and Mage Blast. He doesn't learn from scrolls.</summary>
        public override SpellBook Spells { get; } = new SpellBook();

        /// <summary>Simple auto (decided 2026-11-19): he attacks and lets the aura work.</summary>
        public override bool CastsOnAuto => false;

        /// <summary>
        /// The Lucky Aura's chance (%) at his level: 10% at level 1 rising evenly to 30% at 40.
        /// </summary>
        public int LuckyAuraChance =>
            LuckyAuraMinChance + (Math.Clamp(Level, 1, MaxLevel) - 1) * (LuckyAuraMaxChance - LuckyAuraMinChance) / (MaxLevel - 1);

        public override string PassiveBonusDescription =>
            $"Lucky Aura: each party hit, crit and damage roll has a {LuckyAuraChance}% chance to be rolled twice, keeping the better.";

        public CompanionFluke(int startingLevel = 1)
            : base("Fluke", startingLevel, CompanionAIStyle.Balanced)
        {
            Description = "A wizard of luck. Things just seem to go right around him - mostly.";
            Greeting = "Lucky you. You found me.";

            AddDialogue("Feeling lucky? You should be.");
            AddDialogue("That's not luck. Well... it is, actually.");
            AddDialogue("I only cast the spells I'm good at. The others have opinions about me.");

            // Placeholder stats - between Fiery and Felicity
            MaxHealth = 85 + (startingLevel * 8);
            Health = MaxHealth;
            Speed = 10 + (startingLevel / 3);

            // His spells (decided 2026-11-19): the luck spells, and Mage Blast like every caster
            Spells.Learn(SpellId.FortunesFavor);
            Spells.Learn(SpellId.IllOmen);
            Spells.Learn(SpellId.Doom);
            Spells.Learn(SpellId.MageBlast);

            // Any weapon - he starts with a wand (my default: a spell focus, and ranged)
            EquippedWeapon = Items.ItemDatabase.GetWeapon("apprentice wand");
            EquippedArmor = Items.ItemDatabase.GetArmor("tattered cloth set");
        }

        /// <summary>
        /// True when he casts this spell as written: a luck spell or Mage Blast. Anything else is
        /// the 50/50 fizzle-or-backfire gamble.
        /// </summary>
        public static bool CastsCleanly(SpellDefinition spell) =>
            spell.IsLuckSpell || spell.Id == SpellId.MageBlast;

        /// <summary>Speed every 3 levels, like the player.</summary>
        public override void LevelUp()
        {
            base.LevelUp();

            if (Level % 3 == 0)
            {
                Speed++;
                GameLog.Write($"{Name} feels luckier on his feet! Speed increased to {Speed}!");
            }
        }
    }
}
