using System;
using GameLogic.Entities;
using GameLogic.Entities.NPCs;
using GameLogic.Entities.NPCs.Companions;
using GameLogic.Entities.Player;
using GameLogic.Entities.Enemies;
using GameLogic.Systems;
using GameLogic.Abilities;
using GameLogic.Abilities.PlayerAbilities;
using GameLogic.Abilities.EnemyAbilities;
using GameLogic.Abilities.WeaponMasteries;
using GameLogic.Magic;
using Enemy = GameLogic.Entities.Enemies.EnemyBase;

namespace GameLogic.Combat
{
    /// <summary>
    /// Handles all damage calculations for combat
    /// Considers weapons, armor, abilities, level scaling, crits, etc.
    /// </summary>
    public class DamageCalculator
    {
        private RNGManager _rngManager;

        /// <summary>
        /// The save's difficulty - harder difficulties lower the party's hit chance
        /// (GameSettings.GetPartyAccuracyPenalty)
        /// </summary>
        public DifficultyLevel Difficulty { get; set; } = DifficultyLevel.Normal;

        /// <summary>
        /// The player's and the companions' weapon damage (weapon roll + level bonus) is
        /// multiplied by this - 2× decided 2026-11-10, a first pass to be tested and adjusted.
        /// Chance's cat-form hit (his level to 100) is not multiplied. Weapon info screens still
        /// show the weapon's own numbers.
        /// </summary>
        public const int PartyDamageScale = 2;

        /// <summary>
        /// The most a party member's armor, Defense Boost and Defend can cut a hit by, all
        /// together (decided 2026-11-24 - the Bulwark ability will count towards it too).
        /// </summary>
        public const double MaxDamageReduction = 0.75;

        /// <summary>
        /// Defending halves every hit until the defender's next turn
        /// </summary>
        public const double DefendDamageMultiplier = 0.5;

        public DamageCalculator(RNGManager rngManager)
        {
            _rngManager = rngManager;
        }

        /// <summary>
        /// Calculate one attack - any attacker against any target (the player, a companion or
        /// an enemy, on either side). Same steps for everyone: hit roll, base damage, active
        /// effects, crit roll, then the target's defense.
        /// </summary>
        /// <param name="partyLeader">The player - needed for the player's passive abilities that
        /// boost companions (Precision Training, Rallying Cry). Can be null.</param>
        /// <param name="ignoreDefense">Skip the target's defense/armor (e.g. a piercing bolt).
        /// Defending still halves the hit.</param>
        /// <param name="targetDefending">The target chose Defend - the hit is halved (for a
        /// party member, within the 75% cap together with armor and Defense Boost).</param>
        /// <param name="hitChanceModifier">Added to the hit chance (e.g. -10 for an attack on
        /// the back row - Formation.BackRowHitPenalty). The hit chance stays at least 1.</param>
        public DamageResult CalculateAttack(Entity attacker, Entity target, Player partyLeader = null,
            bool ignoreDefense = false, bool targetDefending = false, int hitChanceModifier = 0)
        {
            DamageResult result = new DamageResult();

            // Luck on the attacker's rolls - Fluke's aura and Unfair's bad luck for the party, Doom
            int goodLuck = GetGoodLuckChance(attacker);
            int badLuck = GetBadLuckChance(attacker);

            // Step 1: Check if attack hits (a low roll is good)
            int hitRoll = RollWithLuck(() => _rngManager.Roll(1, 100), higherIsBetter: false, goodLuck, badLuck);

            // Hexed takes points off the hit chance (2026-12-02)
            if (attacker.HasEffect<HexedEffect>())
            {
                hitChanceModifier -= attacker.GetEffect<HexedEffect>().HitPenalty;
            }

            // A weapon enchant (Phase 8 step 3): True adds hit chance, Keen crit chance - weapon
            // attacks only (spells don't use the weapon)
            var enchant = Items.Enchanting.GetActiveEnchant(attacker);
            if (enchant == Items.WeaponEnchant.True)
            {
                hitChanceModifier += Items.Enchanting.GetStrength(enchant, EnchantsEmpowered);
            }
            int keenBonus = enchant == Items.WeaponEnchant.Keen ? Items.Enchanting.GetStrength(enchant, EnchantsEmpowered) : 0;

            int hitChance = hitChanceModifier == 0
                ? GetAccuracy(attacker, partyLeader)
                : Math.Max(1, GetAccuracy(attacker, partyLeader) + hitChanceModifier);
            if (hitRoll > hitChance)
            {
                result.Missed = true;
                return result;
            }

            // Step 2: Base damage (weapon or claws, level bonus, passive abilities)
            int baseDamage = RollWithLuck(() => GetBaseDamage(attacker), higherIsBetter: true, goodLuck, badLuck);

            // Step 3: Active effects on the attacker
            baseDamage = ApplyAttackerEffects(attacker, baseDamage);

            // Step 4: Check for critical hit (a low roll is good)
            int critRoll = RollWithLuck(() => _rngManager.Roll(1, 100), higherIsBetter: false, goodLuck, badLuck);

            if (critRoll <= Math.Min(100, GetCritChance(attacker) + keenBonus))
            {
                result.IsCritical = true;
                baseDamage = _rngManager.RoundByChance(baseDamage * GetCritMultiplier(attacker));
            }

            // Step 5: Rallying Cry (the player's passive) boosts the whole party's hits - the
            // player's own too since 2026-12-04 (party-wide, decided 2026-11-19)
            if ((attacker is CompanionBase || (partyLeader != null && attacker == partyLeader))
                && partyLeader?.SelectedAbility is RallyingCryAbility rallyingCry)
            {
                baseDamage = _rngManager.RoundByChance(baseDamage * rallyingCry.GetDamageMultiplier());
            }

            // Step 6: An enraged target has lowered defense and takes more damage
            if (target.HasEffect<RageEffect>())
            {
                var rage = target.GetEffect<RageEffect>();
                baseDamage = _rngManager.RoundByChance(baseDamage * rage.GetDefenseMultiplier());
            }

            // Step 7: The target's defense (enemy defense stat, or worn armor and defensive
            // effects) and Defend
            int finalDamage = target is Enemy enemyTarget
                ? ApplyEnemyDefenseReduction(baseDamage, enemyTarget, ignoreDefense, targetDefending)
                : ApplyArmorReduction(baseDamage, target, ignoreDefense, targetDefending, partyLeader);

            result.RawDamage = baseDamage;
            result.FinalDamage = finalDamage;
            result.DamageReduced = baseDamage - finalDamage;

            return result;
        }

        /// <summary>
        /// The attacker's damage buffs and debuffs, for attacks and spells alike (every % rounds
        /// by chance - RNGManager.RoundByChance).
        /// </summary>
        private int ApplyAttackerEffects(Entity attacker, int baseDamage)
        {
            if (attacker.HasEffect<AttackBoostEffect>())
            {
                var attackBoost = attacker.GetEffect<AttackBoostEffect>();
                baseDamage = _rngManager.RoundByChance(baseDamage * attackBoost.GetDamageMultiplier());
            }

            if (attacker.HasEffect<StrengthBoostEffect>())
            {
                var strengthBoost = attacker.GetEffect<StrengthBoostEffect>();
                baseDamage += strengthBoost.GetDamageBonus();
            }

            if (attacker.HasEffect<RageEffect>())
            {
                var rage = attacker.GetEffect<RageEffect>();
                baseDamage = _rngManager.RoundByChance(baseDamage * rage.GetDamageMultiplier());
            }

            // Weakened (the Demon Prince, imps - 2026-12-02)
            if (attacker.HasEffect<WeakenedEffect>())
            {
                var weakened = attacker.GetEffect<WeakenedEffect>();
                baseDamage = _rngManager.RoundByChance(baseDamage * weakened.GetDamageMultiplier());
            }

            // Combat Elixir (the spell - 2026-12-04)
            if (attacker.HasEffect<CombatElixirEffect>())
            {
                var elixir = attacker.GetEffect<CombatElixirEffect>();
                baseDamage = _rngManager.RoundByChance(baseDamage * elixir.GetDamageMultiplier());
            }

            // Might Draughts (permanent stat potions): +2% damage each. No extra random numbers
            // without any, so seeded fights don't shift.
            int mightPercent = attacker.PotionsDrunk.DamagePercent;
            if (mightPercent > 0)
            {
                baseDamage = _rngManager.RoundByChance(baseDamage * (1.0 + mightPercent / 100.0));
            }

            return baseDamage;
        }

        /// <summary>
        /// A spell aimed at one enemy (Phase 6 step 2, 2026-12-04): a hit roll with the caster's
        /// accuracy (rows don't matter to spells; Hexed and Fortune's Favor do), then - for a
        /// damage spell - damageMultiplier x a basic hit for the caster's level
        /// (SpellEffects.RollDamage), the caster's damage effects, a crit roll with the caster's
        /// crit chance, and the target's defense. Luck (Unfair, Doom) applies to every roll.
        /// </summary>
        /// <param name="damageMultiplier">0 for a spell that only lands an effect - then only the
        /// hit is rolled.</param>
        /// <param name="canMiss">False for Mage Blast - no hit roll.</param>
        /// <param name="canCrit">False for Mage Blast.</param>
        public DamageResult CalculateSpell(Entity caster, Entity target, Player partyLeader, double damageMultiplier,
            bool canMiss = true, bool canCrit = true, bool targetDefending = false)
        {
            var result = new DamageResult();
            int goodLuck = GetGoodLuckChance(caster);
            int badLuck = GetBadLuckChance(caster);

            if (canMiss)
            {
                int hitRoll = RollWithLuck(() => _rngManager.Roll(1, 100), higherIsBetter: false, goodLuck, badLuck);
                // A wand adds spell hit chance (SpellFocus - Phase 6 step 3)
                int hitChance = GetAccuracy(caster, partyLeader) + SpellFocus.GetSpellHitBonus(caster);
                if (caster.HasEffect<HexedEffect>())
                {
                    hitChance = Math.Max(1, hitChance - caster.GetEffect<HexedEffect>().HitPenalty);
                }
                if (hitRoll > hitChance)
                {
                    result.Missed = true;
                    return result;
                }
            }

            if (damageMultiplier <= 0)
            {
                return result; // Landed - an effect-only spell does no damage
            }

            int baseDamage = RollWithLuck(() => SpellEffects.RollDamage(_rngManager, caster.Level, damageMultiplier),
                higherIsBetter: true, goodLuck, badLuck);

            // A staff adds spell damage, Mage Blast included (SpellFocus - Phase 6 step 3). No
            // extra random numbers without one, so seeded fights without a staff don't shift.
            double staffPercent = SpellFocus.GetSpellDamagePercent(caster);
            if (staffPercent > 0)
            {
                baseDamage = _rngManager.RoundByChance(baseDamage * (1.0 + staffPercent / 100.0));
            }

            // Fiery's anger: up to +50% spell damage at full anger (decided 2026-11-19)
            if (caster is CompanionMage fiery && fiery.AngerDamagePercent > 0)
            {
                baseDamage = _rngManager.RoundByChance(baseDamage * (1.0 + fiery.AngerDamagePercent / 100.0));
            }

            baseDamage = ApplyAttackerEffects(caster, baseDamage);

            if (canCrit)
            {
                int critRoll = RollWithLuck(() => _rngManager.Roll(1, 100), higherIsBetter: false, goodLuck, badLuck);
                // A wand adds spell crit chance (SpellFocus)
                int critChance = Math.Min(100, GetCritChance(caster) + SpellFocus.GetSpellCritBonus(caster));
                if (critRoll <= critChance)
                {
                    result.IsCritical = true;
                    baseDamage = _rngManager.RoundByChance(baseDamage * GetCritMultiplier(caster));
                }
            }

            if (target.HasEffect<RageEffect>())
            {
                baseDamage = _rngManager.RoundByChance(baseDamage * target.GetEffect<RageEffect>().GetDefenseMultiplier());
            }

            int finalDamage = target is Enemy enemyTarget
                ? ApplyEnemyDefenseReduction(baseDamage, enemyTarget, false, targetDefending)
                : ApplyArmorReduction(baseDamage, target, false, targetDefending, partyLeader);

            result.RawDamage = baseDamage;
            result.FinalDamage = finalDamage;
            result.DamageReduced = baseDamage - finalDamage;
            return result;
        }

        /// <summary>
        /// On Unfair, about 1 in 4 of the party's hit, crit and damage rolls are rolled twice
        /// and the worse is kept (decided 2026-11-23).
        /// </summary>
        public const int UnfairBadLuckChance = 25;

        /// <summary>
        /// Chance (0-100) that one of this attacker's rolls is rolled twice, keeping the worse:
        /// the party on Unfair. Enemies never get it.
        /// </summary>
        private int GetBadLuckChance(Entity attacker)
        {
            // Doom (the spell, 2026-12-04): every roll is rolled twice, the worse kept
            if (attacker.HasEffect<DoomEffect>())
            {
                return 100;
            }
            return Difficulty == DifficultyLevel.Unfair && !(attacker is Enemy) ? UnfairBadLuckChance : 0;
        }

        /// <summary>
        /// Whether weapon enchants are at their stronger numbers (the apprentice's 4th step done -
        /// Phase 8 step 3). The CombatManager passes on the GameManager's answer; null is false.
        /// </summary>
        public Func<bool> EnchantsEmpoweredSource { get; set; }

        /// <summary>True when enchants are at their stronger numbers.</summary>
        public bool EnchantsEmpowered => EnchantsEmpoweredSource?.Invoke() ?? false;

        /// <summary>
        /// Where the party's good luck comes from - Fluke's Lucky Aura (Phase 7 step 6). The
        /// CombatManager sets it to its GetLuckyAuraChance; null (a calculator outside a fight) is 0.
        /// </summary>
        public Func<int> PartyGoodLuckSource { get; set; }

        /// <summary>
        /// Chance (0-100) that one of this attacker's rolls is rolled twice, keeping the better:
        /// Fluke's Lucky Aura (10% -> 30% with his level) for every party member's attacks and
        /// spells while he's standing. Enemies never get it.
        /// </summary>
        private int GetGoodLuckChance(Entity attacker)
        {
            if (attacker is Enemy || PartyGoodLuckSource == null)
            {
                return 0;
            }
            return Math.Clamp(PartyGoodLuckSource(), 0, 100);
        }

        /// <summary>
        /// One roll, with luck: with goodLuckChance it's rolled twice and the better kept, with
        /// badLuckChance twice and the worse kept. If both trigger on the same roll they cancel
        /// out (my default). With both chances at 0 it's a plain roll - no extra random numbers
        /// are used.
        /// </summary>
        /// <param name="higherIsBetter">True for a damage roll; false for a hit or crit roll,
        /// where a low number succeeds.</param>
        private int RollWithLuck(Func<int> roll, bool higherIsBetter, int goodLuckChance, int badLuckChance)
        {
            int first = roll();

            bool goodLuck = goodLuckChance > 0 && _rngManager.Roll(1, 100) <= goodLuckChance;
            bool badLuck = badLuckChance > 0 && _rngManager.Roll(1, 100) <= badLuckChance;
            if (goodLuck == badLuck)
            {
                return first;
            }

            int second = roll();
            bool keepHigher = goodLuck == higherIsBetter;
            return keepHigher ? Math.Max(first, second) : Math.Min(first, second);
        }

        /// <summary>
        /// Calculate damage for a player attack on an enemy (kept for existing callers and tests)
        /// </summary>
        public DamageResult CalculatePlayerAttackDamage(Player attacker, Enemy target)
        {
            return CalculateAttack(attacker, target, attacker);
        }

        /// <summary>
        /// Calculate damage for an enemy attack on the player (kept for existing callers and tests)
        /// </summary>
        public DamageResult CalculateEnemyAttackDamage(Enemy attacker, Player target)
        {
            return CalculateAttack(attacker, target, target);
        }

        /// <summary>
        /// Hit chance (1-100) for any attacker. The player and companions lose a set amount
        /// on harder difficulties (except Boon with his own crossbow); enemies don't.
        /// </summary>
        private int GetAccuracy(Entity attacker, Player partyLeader)
        {
            // Fortune's Favor (the spell, 2026-12-04) adds hit chance after the difficulty penalty
            int fortune = attacker.GetEffect<FortunesFavorEffect>()?.HitBonus ?? 0;

            if (attacker is Enemy || (attacker is CompanionBoon boon && boon.HasOwnCrossbow))
            {
                return CapForBoon(attacker, GetBaseAccuracy(attacker, partyLeader) + fortune);
            }

            int penalty = GameSettings.GetPartyAccuracyPenalty(Difficulty);
            return CapForBoon(attacker, Math.Max(1, GetBaseAccuracy(attacker, partyLeader) - penalty) + fortune);
        }

        /// <summary>
        /// Boon's hit chance never goes above 95%, whatever boosts it (decided 2026-11-19) -
        /// Precision Training, Fortune's Favor and potions included.
        /// </summary>
        internal static int CapForBoon(Entity attacker, int hitChance)
        {
            return attacker is CompanionBoon ? Math.Min(CompanionBoon.AccuracyCeiling, hitChance) : hitChance;
        }

        /// <summary>
        /// Hit chance (1-100) before the difficulty penalty
        /// </summary>
        private int GetBaseAccuracy(Entity attacker, Player partyLeader)
        {
            // A chicken (Polymorph) has its own hit chance - gear does nothing
            if (attacker.HasEffect<PolymorphEffect>())
            {
                return PolymorphEffect.ChickenAccuracy;
            }

            switch (attacker)
            {
                case Player player:
                    // Eagle-Eye Draughts (permanent stat potions): +1% each, never past 95% from them
                    return player.PotionsDrunk.ApplyAccuracy(GetPlayerAccuracy(player));

                case NPCBase companion:
                    int accuracy = companion is CompanionBase partyCompanion
                        ? partyCompanion.AttackAccuracy
                        : companion.EquippedWeapon != null ? companion.EquippedWeapon.Accuracy : 60;

                    // Precision Training (the player's passive) improves companion accuracy
                    if (partyLeader?.SelectedAbility is PrecisionTrainingAbility precisionTraining)
                    {
                        accuracy = (int)(accuracy + (accuracy * precisionTraining.GetAccuracyBonus()));
                    }
                    return companion.PotionsDrunk.ApplyAccuracy(accuracy);

                case Enemy enemy:
                    return enemy.Accuracy;

                default:
                    return 100;
            }
        }

        /// <summary>
        /// Base damage roll for any attacker, before effects, crits and defense
        /// </summary>
        private int GetBaseDamage(Entity attacker)
        {
            // A chicken (Polymorph) pecks: 1-3 + level/4, no weapon, no passives
            if (attacker.HasEffect<PolymorphEffect>())
            {
                return PolymorphEffect.RollPeck(_rngManager, attacker.Level);
            }

            switch (attacker)
            {
                case Player player:
                    int playerDamage = (GetPlayerBaseDamage(player) + player.Level / 2) * PartyDamageScale; // +1 damage per 2 levels, then ×2
                    return ApplyPlayerPassiveAbilities(player, playerDamage);

                case CompanionBase partyCompanion:
                    return partyCompanion.RollAttackDamage(_rngManager);

                case NPCBase companion:
                    int companionDamage = companion.EquippedWeapon != null
                        ? _rngManager.Roll(companion.EquippedWeapon.MinDamage, companion.EquippedWeapon.MaxDamage)
                        : _rngManager.Roll(1, 3);
                    return companionDamage + companion.Level / 2; // Same level bonus as the player

                case Enemy enemy:
                    return _rngManager.Roll(enemy.MinDamage, enemy.MaxDamage);

                default:
                    return 1;
            }
        }

        /// <summary>
        /// Critical hit chance (0-100) for any attacker
        /// </summary>
        private int GetCritChance(Entity attacker)
        {
            // A chicken (Polymorph) has its own crit chance
            if (attacker.HasEffect<PolymorphEffect>())
            {
                return PolymorphEffect.ChickenCritChance;
            }

            // Hexed can take points off the crit chance too (Ill Omen - 0 for the Demon Prince's),
            // and Fortune's Favor adds to it (folded in here as a negative penalty)
            int hexCrit = attacker.HasEffect<HexedEffect>() ? attacker.GetEffect<HexedEffect>().CritPenalty : 0;
            hexCrit -= attacker.GetEffect<FortunesFavorEffect>()?.CritBonus ?? 0;

            // Keen Draughts (permanent stat potions): +1% crit each
            hexCrit -= attacker.PotionsDrunk.CritBonus;

            if (attacker is Player player)
            {
                return Math.Max(0, Math.Min(100, GetPlayerCritChance(player) - hexCrit));
            }

            int critChance = attacker switch
            {
                CompanionBase partyCompanion => partyCompanion.AttackCritChance,
                NPCBase companion => companion.EquippedWeapon != null ? companion.EquippedWeapon.CritChance : 2,
                Enemy enemy => enemy.CritChance,
                _ => 0
            };

            if (attacker.HasEffect<CriticalStrikeEffect>())
            {
                critChance += attacker.GetEffect<CriticalStrikeEffect>().GetCritChanceBonus();
            }

            return Math.Max(0, Math.Min(100, critChance - hexCrit));
        }

        /// <summary>
        /// Critical hit damage multiplier - the attacker's own value (1.5 unless something
        /// changes it), or the Executioner ability's value for a player who has it
        /// </summary>
        private double GetCritMultiplier(Entity attacker)
        {
            if (attacker is Player player && player.SelectedAbility is ExecutionerAbility executioner)
            {
                return executioner.GetCritMultiplier();
            }

            return attacker.CritMultiplier;
        }

        /// <summary>
        /// Get player's base damage from weapon or unarmed
        /// </summary>
        private int GetPlayerBaseDamage(Player player)
        {
            if (player.EquippedWeapon != null)
            {
                // Armed: Use weapon damage range
                return _rngManager.Roll(
                    player.EquippedWeapon.MinDamage,
                    player.EquippedWeapon.MaxDamage
                );
            }
            else
            {
                // Unarmed: Weak damage
                return _rngManager.Roll(1, 3);
            }
        }

        /// <summary>
        /// Get player's accuracy
        /// </summary>
        private int GetPlayerAccuracy(Player player)
        {
            int baseAccuracy;

            if (player.EquippedWeapon != null)
            {
                baseAccuracy = player.EquippedWeapon.Accuracy;
            }
            else
            {
                // Unarmed: Lower accuracy
                baseAccuracy = 60;
            }

            // Apply passive bonuses from selected ability
            if (player.SelectedAbility != null)
            {
                // Critical Strike's small always-on hit bonus (+1 → +4, rescaled 2026-12-04)
                if (player.SelectedAbility is CriticalStrike criticalStrike)
                {
                    baseAccuracy += criticalStrike.GetSideAccuracyBonus();
                }
                // Precision Training ability provides scaling accuracy bonus
                else if (player.SelectedAbility is PrecisionTrainingAbility precisionTraining)
                {
                    double accuracyBonus = precisionTraining.GetAccuracyBonus();
                    baseAccuracy = (int)(baseAccuracy + (baseAccuracy * accuracyBonus));
                }
                // Weapon Mastery abilities provide accuracy bonus when wielding correct weapon
                // (not the Arcane Mastery - it strengthens the staff/wand spell bonus only)
                else if (player.SelectedAbility is WeaponMasteryAbility weaponMastery)
                {
                    if (weaponMastery.GivesAttackBonuses && weaponMastery.IsWieldingCorrectWeapon(player))
                    {
                        double accuracyMultiplier = weaponMastery.GetAccuracyMultiplier();
                        baseAccuracy = (int)(baseAccuracy + (baseAccuracy * accuracyMultiplier));
                    }
                }
            }

            return baseAccuracy;
        }

        /// <summary>
        /// Get player's critical hit chance
        /// </summary>
        private int GetPlayerCritChance(Player player)
        {
            int critChance;

            if (player.EquippedWeapon != null)
            {
                critChance = player.EquippedWeapon.CritChance;

                // Apply CriticalStrike effect if active
                if (player.HasEffect<CriticalStrikeEffect>())
                {
                    var critBoost = player.GetEffect<CriticalStrikeEffect>();
                    critChance += critBoost.GetCritChanceBonus();
                }
            }
            else
            {
                // Unarmed: Minimal crit chance (still benefit from CriticalStrike effect)
                critChance = 2;

                if (player.HasEffect<CriticalStrikeEffect>())
                {
                    var critBoost = player.GetEffect<CriticalStrikeEffect>();
                    critChance += critBoost.GetCritChanceBonus();
                }
            }

            // Apply Executioner passive ability modifier (can be negative or positive)
            if (player.SelectedAbility is ExecutionerAbility executioner)
            {
                int critModifier = executioner.GetCritChanceModifier();
                critChance += critModifier;
            }

            // Apply Weapon Mastery crit chance bonus
            if (player.SelectedAbility is WeaponMasteryAbility weaponMastery)
            {
                if (weaponMastery.GivesAttackBonuses && weaponMastery.IsWieldingCorrectWeapon(player))
                {
                    critChance += weaponMastery.GetCritChanceBonus();
                }
            }

            // Ensure crit chance doesn't go below 0 or above 100
            return Math.Max(0, Math.Min(100, critChance));
        }

        /// <summary>
        /// Apply passive ability modifiers to damage
        /// Each ability provides a small passive bonus based on its level
        /// </summary>
        private int ApplyPlayerPassiveAbilities(Player player, int baseDamage)
        {
            if (player.SelectedAbility == null)
                return baseDamage;

            double damageMultiplier = 1.0;

            // Attack Boost's small always-on damage bonus (+2% → +5%, rescaled 2026-12-04)
            if (player.SelectedAbility is AttackBoost attackBoost)
            {
                damageMultiplier += attackBoost.GetSideDamageBonus() / 100.0;
            }
            // Weapon Mastery: Provides damage bonus when wielding correct weapon
            else if (player.SelectedAbility is WeaponMasteryAbility weaponMastery)
            {
                if (weaponMastery.GivesAttackBonuses && weaponMastery.IsWieldingCorrectWeapon(player))
                {
                    damageMultiplier = weaponMastery.GetDamageMultiplier();
                }
            }
            // Critical Strike's side bonus is hit chance (GetPlayerAccuracy); Defense Boost and
            // Heal add to healing received instead (Player.Heal)

            return _rngManager.RoundByChance(baseDamage * damageMultiplier);
        }

        /// <summary>
        /// The share of a hit that worn armor stops (decided 2026-11-24): defense / (defense + 100).
        /// Defense 25 = 20%, 30 = 23%, 103 = 51% - it never reaches 100%.
        /// </summary>
        public static double GetArmorReduction(int defense)
        {
            return defense <= 0 ? 0.0 : (double)defense / (defense + 100);
        }

        /// <summary>
        /// Apply armor and defensive effects to incoming damage (for the player and companions).
        /// Armor %, Defense Boost and Defend multiply together (each applies to what's left),
        /// and together they cut at most 75% (MaxDamageReduction). Then the flat Resistance from
        /// consumables. A hit always does at least 1.
        /// </summary>
        /// <param name="ignoreArmor">A piercing hit - armor, Defense Boost and Resistance are
        /// skipped. Defend still halves it.</param>
        private int ApplyArmorReduction(int rawDamage, Entity target, bool ignoreArmor, bool defending, Player partyLeader = null)
        {
            double damageMultiplier = 1.0;
            int flatReduction = 0;

            if (!ignoreArmor)
            {
                // Worn armor (% reduction)
                damageMultiplier *= 1.0 - GetArmorReduction(GetArmorDefense(target));

                // DefenseBoost effect (% reduction)
                if (target.HasEffect<DefenseBoostEffect>())
                {
                    var defenseBoost = target.GetEffect<DefenseBoostEffect>();
                    damageMultiplier *= defenseBoost.GetDamageMultiplier();
                }

                // Combat Elixir (the spell - % reduction, 2026-12-04)
                if (target.HasEffect<CombatElixirEffect>())
                {
                    damageMultiplier *= target.GetEffect<CombatElixirEffect>().GetDefenseMultiplier();
                }

                // ResistanceEffect from consumables (flat reduction, after the %)
                if (target.HasEffect<ResistanceEffect>())
                {
                    var resistance = target.GetEffect<ResistanceEffect>();
                    flatReduction += resistance.GetDamageReduction();
                }
            }

            if (defending)
            {
                damageMultiplier *= DefendDamageMultiplier;
            }

            // Bulwark (the player's passive, 2026-12-04): the whole party takes less damage. Like
            // Defend, a piercing hit doesn't skip it; it counts towards the 75% cap.
            if (partyLeader?.SelectedAbility is BulwarkAbility bulwark
                && (target == partyLeader || target is CompanionBase))
            {
                damageMultiplier *= bulwark.GetDamageMultiplier();
            }

            // The 75% cap on the total
            damageMultiplier = Math.Max(1.0 - MaxDamageReduction, damageMultiplier);

            int adjustedDamage = _rngManager.RoundByChance(rawDamage * damageMultiplier);
            return Math.Max(1, adjustedDamage - flatReduction);
        }

        /// <summary>
        /// Defense from the armor a party member is wearing (0 if none)
        /// </summary>
        private int GetArmorDefense(Entity target)
        {
            // A chicken (Polymorph) has no armor - defense 0
            if (target.HasEffect<PolymorphEffect>()) return 0;

            int armorDefense = target switch
            {
                Player player => player.EquippedArmor?.Defense ?? 0,
                CompanionBase catChance when !catChance.GearWorks => 0, // Chance's armor does nothing while he's a cat
                NPCBase companion => companion.EquippedArmor?.Defense ?? 0,
                _ => 0
            };

            // Iron Draughts (permanent stat potions): +2 defense each, on top of the armor
            int defense = armorDefense + target.PotionsDrunk.DefenseBonus;

            // An acid bolt's corrosion cuts it (only Boon fires them today, so only enemies get it)
            return target.GetEffect<CorrodedEffect>()?.Apply(defense) ?? defense;
        }

        /// <summary>
        /// Apply enemy defense to incoming damage. Enemy defense stays a flat reduction
        /// (decided 2026-11-24 - the enemy roster's numbers are sized for it), then Defend
        /// halves what's left. A hit always does at least 1.
        /// </summary>
        /// <param name="ignoreDefense">A piercing hit - the defense stat is skipped. Defend
        /// still halves it.</param>
        private int ApplyEnemyDefenseReduction(int rawDamage, Enemy target, bool ignoreDefense, bool defending)
        {
            // Boon's acid bolt eats into the defense (CorrodedEffect)
            int defense = target.GetEffect<CorrodedEffect>()?.Apply(target.Defense) ?? target.Defense;
            int damage = ignoreDefense || defense <= 0
                ? rawDamage
                : rawDamage - defense;

            if (defending)
            {
                damage = _rngManager.RoundByChance(damage * DefendDamageMultiplier);
            }

            return Math.Max(1, damage);
        }

        /// <summary>
        /// Calculate damage with a simple modifier (for special abilities). The fraction
        /// rounds by chance.
        /// </summary>
        public int CalculateDamage(int baseDamage, float modifier)
        {
            return _rngManager.RoundByChance(baseDamage * (double)modifier);
        }

        // CalculateHealing() was deleted 2026-12-04 - nothing called it; the healing-received
        // bonus it held is applied in Player.Heal, on the one heal path.
    }

    /// <summary>
    /// Result of a damage calculation
    /// </summary>
    public class DamageResult
    {
        public int RawDamage { get; set; }          // Damage before armor
        public int FinalDamage { get; set; }        // Damage after armor
        public int DamageReduced { get; set; }      // Amount reduced by armor
        public bool Missed { get; set; }            // Did the attack miss?
        public bool IsCritical { get; set; }        // Was it a critical hit?

        public DamageResult()
        {
            RawDamage = 0;
            FinalDamage = 0;
            DamageReduced = 0;
            Missed = false;
            IsCritical = false;
        }
    }
}