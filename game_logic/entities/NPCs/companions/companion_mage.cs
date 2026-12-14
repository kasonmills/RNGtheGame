using System;
using GameLogic.Abilities;
using GameLogic.Entities;
using GameLogic.Systems;

namespace GameLogic.Entities.NPCs.Companions
{
    /// <summary>
    /// Mage companion - Powerful spellcaster with AoE damage
    /// Unique Ability: "Arcane Blast" - Deals high damage and has chance to hit multiple enemies
    /// Passive Bonus: +15% spell damage for player (affects staff weapons)
    /// </summary>
    public class CompanionMage : CompanionBase
    {
        /// <summary>Targets on auto: whoever last hit her (decided 2026-11-19).</summary>
        public override Enemies.EnemyTargetPattern Targeting => Enemies.EnemyTargetPattern.LastAttacker;

        /// <summary>
        /// A caster - placed in the back row when she joins (decided 2026-12-01). Her Wooden
        /// Staff is a ranged weapon, so her plain attacks take no back-row cut.
        /// </summary>
        public override bool PrefersBackRow => true;

        public override string PassiveBonusDescription => "+15% Spell Damage (Staff weapons)";

        private bool _passiveApplied = false;

        // Whether the staff bonus is switched on (1) or off (0), for saves
        public override int PassiveBonusState
        {
            get => _passiveApplied ? 1 : 0;
            set => _passiveApplied = value != 0;
        }

        public CompanionMage(int startingLevel = 1)
            : base("Lyra the Arcane", startingLevel, CompanionAIStyle.Strategic)
        {
            Description = "A talented mage who wields the raw power of arcane magic.";
            Greeting = "The arcane flows through me!";

            // Add some dialogue
            AddDialogue("Knowledge is power.");
            AddDialogue("I sense great magical energy here.");
            AddDialogue("Let me handle this with magic.");

            // Set starting stats (lower health, high damage potential)
            MaxHealth = 80 + (startingLevel * 8);  // Squishier than warrior
            Health = MaxHealth;

            // Speed: Average - focused on casting rather than physical movement
            Speed = 9 + (startingLevel / 3); // Mages are moderate speed

            // Initialize unique ability
            UniqueAbility = new ArcaneBlastAbility(this);

            // Equip starting weapon
            EquippedWeapon = Items.ItemDatabase.GetWeapon("wooden staff"); // Back from the Stiletto - staves are spell foci again (2026-12-14)
            EquippedArmor = Items.ItemDatabase.GetArmor("tattered cloth set");
        }

        /// <summary>
        /// Apply mage's passive bonus: +15% spell damage (staff weapons)
        /// </summary>
        public override void ApplyPassiveBonus(Player.Player player)
        {
            // Store flag that we applied the bonus
            _passiveApplied = true;

            GameLog.Write($"{Name}'s arcane knowledge empowers your spells! (+15% Staff damage)");
        }

        /// <summary>
        /// Remove mage's passive bonus
        /// </summary>
        public override void RemovePassiveBonus(Player.Player player)
        {
            _passiveApplied = false;
            GameLog.Write($"{Name}'s arcane empowerment fades. (-15% Staff damage)");
        }

        /// <summary>
        /// Check if passive is active (used by damage calculations)
        /// </summary>
        public bool IsPassiveActive()
        {
            return _passiveApplied && InParty;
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

    /// <summary>
    /// Arcane Blast - Unique ability for mage companion
    /// Deals high magical damage with chance to hit multiple enemies (AoE potential)
    /// </summary>
    public class ArcaneBlastAbility : Ability
    {
        private readonly CompanionMage _mage;

        public ArcaneBlastAbility(CompanionMage mage)
        {
            _mage = mage;
            Name = "Arcane Blast";
            Description = "Unleash a powerful blast of arcane energy";
            TargetType = AbilityTarget.SingleEnemy;  // Primary target
            Rarity = AbilityRarity.Rare;

            Cooldown = 5;  // 5 turn cooldown
            Level = mage.Level;
        }

        public override void Execute(Entity user, Entity target, RNGManager rng)
        {

            // Deal high damage based on mage's level
            int baseDamage = 10 + (_mage.Level * 3);  // High base damage
            int damage = rng.Roll(baseDamage, baseDamage + 10);

            target.TakeDamage(damage);
            GameLog.Write($"💥 Arcane energy explodes! {target.Name} takes {damage} magic damage!");

            // Chance for secondary explosion (scales with level)
            int explosionChance = 30 + (_mage.Level / 2);  // 30-80% chance
            int explosionRoll = rng.Roll(1, 100);

            if (explosionRoll <= explosionChance)
            {
                int secondaryDamage = damage / 2;
                target.TakeDamage(secondaryDamage);
                GameLog.Write($"⚡ The blast resonates! {target.Name} takes an additional {secondaryDamage} damage!");
            }

            // Set cooldown (uses level-based reduction)
            CurrentCooldown = GetEffectiveCooldown();

            // Gain scaled combat experience
            GainCombatExperience();
        }

        public override string GetInfo()
        {
            int baseDamage = 10 + (_mage.Level * 3);
            int explosionChance = 30 + (_mage.Level / 2);
            string cooldownInfo = CurrentCooldown > 0 ? $" (Cooldown: {CurrentCooldown})" : "";

            return $"{Name}{cooldownInfo}\n" +
                   $"{Description}\n" +
                   $"Damage: {baseDamage}-{baseDamage + 10} magic damage\n" +
                   $"Effect: {explosionChance}% chance for additional burst ({baseDamage / 2}-{(baseDamage + 10) / 2} dmg)";
        }

        protected override void OnLevelUp()
        {
            GameLog.Write($"{Name}'s power intensifies!");
        }
    }
}