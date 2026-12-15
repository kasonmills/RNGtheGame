using GameLogic.Systems;

namespace GameLogic.Entities.NPCs.Companions
{
    /// <summary>
    /// Chance's two forms. He is a cat until the Demon Prince (boss #6); then his human form is
    /// unlocked and he can switch between the two (Phase 7 step 4).
    /// </summary>
    public enum ChanceForm
    {
        Cat,
        Human
    }

    /// <summary>
    /// Chance - the player's first companion, recruited in the tutorial (added 2026-10-21)
    /// Cat form: no weapon or armor that counts; his attack rolls evenly from his level up to 100
    /// (level 1: 1-100, level 15: 15-100, level 30: 30-100).
    /// Human form (after the Demon Prince - decided 2026-11-19): he was a human all along, changed
    /// back when the Demon Prince falls - but not for good (2026-12-14). He uses a weapon and gear
    /// like the player. After each of his attacks there's a fixed 20% chance he switches form for
    /// next time, so the attack just made always matches the form shown. His gear stays on him as a
    /// cat and does nothing until he's human again.
    /// </summary>
    public class CompanionChance : CompanionBase
    {
        /// <summary>Targets on auto: random (decided 2026-11-19).</summary>
        public override Enemies.EnemyTargetPattern Targeting => Enemies.EnemyTargetPattern.Random;

        /// <summary>
        /// Top of the cat's damage roll - it never changes; only the bottom rises with his level
        /// </summary>
        public const int CatMaxDamage = 100;

        /// <summary>The chance (%) he switches form after each attack, once both forms are his (decided 2026-11-19).</summary>
        public const int FormSwitchChance = 20;

        public ChanceForm Form { get; private set; } = ChanceForm.Cat;

        /// <summary>
        /// His human form is unlocked (after the Demon Prince - GameManager calls UnlockHumanForm).
        /// Until then he's always a cat and can't wear gear.
        /// </summary>
        public bool HumanFormUnlocked { get; private set; }

        /// <summary>No gear in cat form (decided 2026-11-19): only once his human form is unlocked.</summary>
        public override bool CanWearGear => HumanFormUnlocked;

        /// <summary>His gear does nothing while he's a cat.</summary>
        public override bool GearWorks => Form == ChanceForm.Human;

        /// <summary>A cat's armor costs no speed either.</summary>
        public override double ArmorSpeedCost => GearWorks ? base.ArmorSpeedCost : 0.0;

        public CompanionChance(int startingLevel = 1)
            : base("Chance", startingLevel, CompanionAIStyle.Aggressive)
        {
            Description = "A black cat with an uncanny sense of timing.";
            Greeting = "*The black cat stares at you, then falls in beside you as if it had always been there.*";

            AddDialogue("*Chance flicks his tail.*");
            AddDialogue("*Chance's ears go flat.*");
            AddDialogue("*Chance stretches, unbothered.*");

            // Starting stats - placeholder numbers, to be tuned
            MaxHealth = 80 + (startingLevel * 8);
            Health = MaxHealth;
            Speed = 14 + (startingLevel / 3); // Cats are quick
        }

        /// <summary>
        /// The Demon Prince is beaten: Chance is changed back into a human - he was one all along -
        /// and takes that form straight away. The Demon Prince warns him it isn't permanent, which
        /// is why he still switches to a cat now and then (decided 2026-12-14). Nothing happens if
        /// it was already unlocked.
        /// </summary>
        public bool UnlockHumanForm()
        {
            if (HumanFormUnlocked) return false;
            HumanFormUnlocked = true;
            Form = ChanceForm.Human;
            return true;
        }

        /// <summary>
        /// After one of his attacks: a 20% roll to switch form for his next turn. Only once his
        /// human form is unlocked (no roll before that). True if he switched.
        /// </summary>
        public bool RollFormSwitch(RNGManager rng)
        {
            if (!HumanFormUnlocked) return false;
            if (rng.Roll(1, 100) > FormSwitchChance) return false;

            Form = Form == ChanceForm.Cat ? ChanceForm.Human : ChanceForm.Cat;
            return true;
        }

        /// <summary>Restore his form and unlock from a save (a cat-only save stays a cat).</summary>
        public void RestoreForm(bool humanFormUnlocked, ChanceForm form)
        {
            HumanFormUnlocked = humanFormUnlocked;
            Form = humanFormUnlocked ? form : ChanceForm.Cat;
        }

        /// <summary>
        /// Lowest the cat can roll: his level, capped at the top of the range
        /// </summary>
        public int CatMinDamage => System.Math.Max(1, System.Math.Min(Level, CatMaxDamage));

        /// <summary>
        /// Cat form: an even roll from his level up to 100, with no extra level bonus on top.
        /// Human form: the normal weapon roll, like any companion (unarmed 1-3).
        /// </summary>
        public override int RollAttackDamage(RNGManager rng)
        {
            if (Form == ChanceForm.Cat)
            {
                return rng.Roll(CatMinDamage, CatMaxDamage);
            }
            return base.RollAttackDamage(rng);
        }

        // Cat form fights with claws - placeholder numbers, to be tuned. Human form uses his weapon.
        public override int AttackAccuracy => Form == ChanceForm.Cat ? 85 : base.AttackAccuracy;
        public override int AttackCritChance => Form == ChanceForm.Cat ? 5 : base.AttackCritChance;

        /// <summary>
        /// Chance levels up - his cat damage floor rises by 1 every level
        /// </summary>
        public override void LevelUp()
        {
            base.LevelUp(); // Handle health and base stats

            if (Level % 3 == 0)
            {
                Speed++;
                GameLog.Write($"{Name} got quicker! Speed increased to {Speed}!");
            }

            if (Form == ChanceForm.Cat)
            {
                GameLog.Write($"{Name}'s claws now hit for {CatMinDamage}-{CatMaxDamage}.");
            }
        }
    }
}
