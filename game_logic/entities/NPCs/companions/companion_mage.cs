using System;
using GameLogic.Abilities;
using GameLogic.Entities;
using GameLogic.Magic;
using GameLogic.Systems;

namespace GameLogic.Entities.NPCs.Companions
{
    /// <summary>
    /// Fiery, the angry wild-magic Mage (reworked 2026-12-14, Phase 7 step 5 - rules decided
    /// 2026-11-19, see done.md). The class keeps its old name, CompanionMage, because saves store it.
    /// - Her spells: Fireball, Frost Lance, Chain Lightning, Poison Cloud and Mage Blast (decided
    ///   2026-11-20), cast from the party's shared component pouch - on auto too (2026-12-14).
    /// - Anger, 0-100: rises when she's hit, when an ally goes down and when her spell misses; falls
    ///   a little each round she isn't hit and a lot when she Defends. It starts each fight at 0.
    /// - Wild magic: the chance a different spell comes out is half her anger (0% calm, 50% at max).
    /// - Backfire: only above 75 anger, about 1 in 4 wild spells hits the party instead.
    /// - Anger adds up to +50% spell damage. On auto she Defends to calm down above 75.
    /// No passive bonus (her old "+15% Staff damage" was text only - dropped 2026-12-14) and no
    /// unique ability (Arcane Blast was retired 2026-12-14 - her spells are her actions).
    /// </summary>
    public class CompanionMage : CompanionBase
    {
        // ----- Anger (placeholder numbers, to retune after playtesting) -----

        public const int MaxAnger = 100;
        public const int AngerWhenHit = 10;
        public const int AngerWhenAllyDown = 15;
        public const int AngerWhenSpellMisses = 10;
        public const int CalmPerQuietRound = 5;     // A round she wasn't hit
        public const int CalmWhenDefending = 30;

        /// <summary>Above this anger, wild spells can backfire - and on auto she Defends to calm down.</summary>
        public const int BackfireAnger = 75;

        /// <summary>The chance (%) a wild spell backfires on the party, above BackfireAnger.</summary>
        public const int BackfireChance = 25;

        /// <summary>The spell damage anger adds at MaxAnger, in %.</summary>
        public const int MaxAngerDamagePercent = 50;

        /// <summary>Targets on auto: whoever last hit her (decided 2026-11-19).</summary>
        public override Enemies.EnemyTargetPattern Targeting => Enemies.EnemyTargetPattern.LastAttacker;

        /// <summary>
        /// A caster - placed in the back row when she joins (decided 2026-12-01). Her Wooden
        /// Staff is a ranged weapon, so her plain attacks take no back-row cut.
        /// </summary>
        public override bool PrefersBackRow => true;

        /// <summary>Her own spellbook - she starts with her set and doesn't learn from scrolls.</summary>
        public override SpellBook Spells { get; } = new SpellBook();

        /// <summary>Her anger, 0-100 (shown on screen).</summary>
        public int Anger { get; private set; }

        /// <summary>She was hit this round (no calming at the round's end).</summary>
        public bool HitThisRound { get; set; }

        /// <summary>The chance (%) a different spell comes out: half her anger.</summary>
        public int WildMagicChance => Anger / 2;

        /// <summary>True when her wild spells can backfire on the party.</summary>
        public bool CanBackfire => Anger > BackfireAnger;

        /// <summary>The spell damage her anger adds, in % (0 calm, 50 at max).</summary>
        public double AngerDamagePercent => Anger * (double)MaxAngerDamagePercent / MaxAnger;

        public CompanionMage(int startingLevel = 1)
            : base("Fiery", startingLevel, CompanionAIStyle.Strategic)
        {
            Description = "A mage with a short temper. The angrier she gets, the wilder - and stronger - her magic.";
            Greeting = "Stay out of my way and nobody gets singed.";

            AddDialogue("Don't. Push. Me.");
            AddDialogue("That was supposed to be a fireball. Close enough.");
            AddDialogue("Deep breaths, Fiery. Deep breaths.");

            // Set starting stats (lower health, high damage potential)
            MaxHealth = 80 + (startingLevel * 8);  // Squishier than warrior
            Health = MaxHealth;

            // Speed: Average - focused on casting rather than physical movement
            Speed = 9 + (startingLevel / 3); // Mages are moderate speed

            // Her spells (decided 2026-11-20)
            Spells.Learn(SpellId.Fireball);
            Spells.Learn(SpellId.FrostLance);
            Spells.Learn(SpellId.ChainLightning);
            Spells.Learn(SpellId.PoisonCloud);
            Spells.Learn(SpellId.MageBlast);

            // Equip starting weapon
            EquippedWeapon = Items.ItemDatabase.GetWeapon("wooden staff"); // Back from the Stiletto - staves are spell foci again (2026-12-14)
            EquippedArmor = Items.ItemDatabase.GetArmor("tattered cloth set");
        }

        /// <summary>
        /// Change her anger by an amount (kept within 0-100). Returns how much it really changed.
        /// </summary>
        public int ChangeAnger(int amount)
        {
            int before = Anger;
            Anger = Math.Clamp(Anger + amount, 0, MaxAnger);
            return Anger - before;
        }

        /// <summary>A fight starts: she's calm again (my default - the meter is per fight).</summary>
        public void ResetAnger()
        {
            Anger = 0;
            HitThisRound = false;
        }

        /// <summary>
        /// Mage levels up - moderate speed gain (same as player)
        /// </summary>
        public override void LevelUp()
        {
            base.LevelUp(); // Handle health and base stats

            // Mage gains speed at player rate: every 3 levels
            if (Level % 3 == 0)
            {
                Speed++;
                GameLog.Write($"{Name}'s magical prowess increased mobility! Speed increased to {Speed}!");
            }
        }
    }

    // Arcane Blast - the old Mage's unique ability, retired 2026-12-14 (Fiery's spells replace it).
    // Kept for reference:
    // /// <summary>
    // /// Arcane Blast - Unique ability for mage companion
    // /// Deals high magical damage with chance to hit multiple enemies (AoE potential)
    // /// </summary>
    // public class ArcaneBlastAbility : Ability
    // {
    //     private readonly CompanionMage _mage;
    //
    //     public ArcaneBlastAbility(CompanionMage mage)
    //     {
    //         _mage = mage;
    //         Name = "Arcane Blast";
    //         Description = "Unleash a powerful blast of arcane energy";
    //         TargetType = AbilityTarget.SingleEnemy;  // Primary target
    //         Rarity = AbilityRarity.Rare;
    //
    //         Cooldown = 5;  // 5 turn cooldown
    //         Level = mage.Level;
    //     }
    //
    //     public override void Execute(Entity user, Entity target, RNGManager rng)
    //     {
    //         // Deal high damage based on mage's level
    //         int baseDamage = 10 + (_mage.Level * 3);  // High base damage
    //         int damage = rng.Roll(baseDamage, baseDamage + 10);
    //
    //         target.TakeDamage(damage);
    //         GameLog.Write($"Arcane energy explodes! {target.Name} takes {damage} magic damage!");
    //
    //         // Chance for secondary explosion (scales with level)
    //         int explosionChance = 30 + (_mage.Level / 2);  // 30-80% chance
    //         int explosionRoll = rng.Roll(1, 100);
    //
    //         if (explosionRoll <= explosionChance)
    //         {
    //             int secondaryDamage = damage / 2;
    //             target.TakeDamage(secondaryDamage);
    //             GameLog.Write($"The blast resonates! {target.Name} takes an additional {secondaryDamage} damage!");
    //         }
    //
    //         // Set cooldown (uses level-based reduction)
    //         CurrentCooldown = GetEffectiveCooldown();
    //
    //         // Gain scaled combat experience
    //         GainCombatExperience();
    //     }
    // }
}
