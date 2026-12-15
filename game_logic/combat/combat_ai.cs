using System.Collections.Generic;
using System.Linq;
using GameLogic.Abilities;
using GameLogic.Entities;
using GameLogic.Entities.Player;
using GameLogic.Entities.Enemies;
using GameLogic.Entities.Enemies.Bosses;
using GameLogic.Entities.NPCs;
using GameLogic.Entities.NPCs.Companions;
using GameLogic.Systems;
using Enemy = GameLogic.Entities.Enemies.EnemyBase;

namespace GameLogic.Combat
{
    /// <summary>
    /// The one combat decision-maker for everything the computer controls - enemies and
    /// companions on auto (built 2026-12-02, moved out of CombatManager). It returns the same
    /// CombatAction the player submits, and does the targeting too.
    ///
    /// Targeting patterns (decided 2026-11-19): Random, Most wounded, Weakest defense, Last
    /// attacker, Biggest threat. Each follows its pattern about 70% of the time
    /// (CombatManager.TargetPatternChance) and picks at random otherwise. A random pick counts
    /// someone in the front row twice and someone behind it once (bosses ignore rows). Enemies
    /// read EnemyBase.Targeting, companions CompanionBase.Targeting.
    ///
    /// The enemies' decisions use the random numbers in the same order as before the move.
    /// No console output - log lines go through the fight's combat log.
    /// </summary>
    internal sealed class CombatAI
    {
        private readonly CombatManager _fight;
        private readonly RNGManager _rng;

        public CombatAI(CombatManager fight, RNGManager rng)
        {
            _fight = fight;
            _rng = rng;
        }

        /// <summary>
        /// What a computer-controlled combatant does this turn. Anyone else (the player, a
        /// companion under direct control) gets None - their actions come from the player.
        /// </summary>
        public CombatAction Decide(Entity actor)
        {
            // A chicken (the Demon Prince's Polymorph) can only peck - its usual target
            if (actor.HasEffect<PolymorphEffect>() && (actor is Enemy || actor is CompanionBase))
            {
                return DecideChickenAction(actor);
            }

            return actor switch
            {
                Enemy enemy => DecideEnemyAction(enemy),
                CompanionBase companion => DecideCompanionAction(companion),
                _ => CombatAction.None(actor)
            };
        }

        /// <summary>
        /// The attack a possessed combatant makes on its turn (the Demon Prince's Possessed):
        /// a normal attack on a random standing member of its own side, never itself. Null when
        /// nobody else on its side is standing - then the possession just fades.
        /// </summary>
        public CombatAction DecidePossessedAttack(Entity actor)
        {
            var allies = _fight.GetAllies(actor).Where(ally => ally != actor).ToList();
            if (allies.Count == 0) return null;
            return CombatAction.Attack(actor, allies[_rng.Roll(0, allies.Count - 1)]);
        }

        /// <summary>
        /// A chicken on auto pecks: a plain attack (no ability, bolt or on-hit effect) on the
        /// target its pattern picks.
        /// </summary>
        private CombatAction DecideChickenAction(Entity actor)
        {
            var opponents = actor is Enemy
                ? _fight.GetLivingParty()
                : _fight.GetActiveEnemies().Cast<Entity>().ToList();
            var pattern = actor is CompanionBase companion ? companion.Targeting : ((Enemy)actor).Targeting;

            var target = SelectTarget(actor, pattern, opponents);
            return target == null ? CombatAction.None(actor) : CombatAction.Attack(actor, target);
        }

        // ------------------------------------------------------------------
        // Companions on auto
        // ------------------------------------------------------------------

        /// <summary>
        /// Decide a computer-controlled companion's action. Companions on auto never flee -
        /// they fight until the party wins or they go down (decided 2026-10-14). Only a
        /// companion under the player's direct control can choose Flee.
        /// </summary>
        private CombatAction DecideCompanionAction(CompanionBase companion)
        {
            _fight.Log($"{companion.Name}'s HP: {companion.Health}/{companion.MaxHealth}");

            // Which enemy this companion engages - by its targeting pattern
            var target = SelectTarget(companion, companion.Targeting, _fight.GetActiveEnemies().Cast<Entity>().ToList()) as Enemy;
            if (target == null)
            {
                return CombatAction.None(companion);
            }

            // A caster (Fiery) casts on auto - from the shared pouch, freely (decided 2026-12-14).
            // Fluke doesn't: his auto just attacks (decided 2026-11-19).
            if (companion.Spells != null && companion.CastsOnAuto)
            {
                var spellAction = DecideCasterAction(companion, target);
                if (spellAction != null)
                {
                    return spellAction;
                }
            }

            // Use companion AI to decide action: 0 = Attack, 1 = Ability, 2 = Defend
            // Boon fires a special bolt when one in the party bag fits this target
            if (companion is CompanionBoon boon)
            {
                var bolt = boon.ChooseBolt(target, _fight.GetBoltCounts().Keys);
                if (bolt != null)
                {
                    var shot = CombatAction.UseAbility(boon, boon.SpecialShot, target);
                    shot.Item = new Items.Ammunition(bolt.Value);
                    return shot;
                }
            }

            var allies = _fight.GetAllies(companion);
            int actionDecision = companion.DecideCombatAction(target, allies, _rng);

            switch (actionDecision)
            {
                case 1: // Use Ability (falls back to attacking if it can't be used)
                    var ability = companion.ChooseCombatAbility(allies);
                    if (ability != null && !ability.IsPassive && !ability.IsOnCooldown())
                    {
                        return CombatAction.UseAbility(companion, ability, ResolveAbilityTarget(companion, ability, target));
                    }
                    return CombatAction.Attack(companion, target);

                case 2: // Defend
                    return CombatAction.Defend(companion);

                case 0: // Attack
                default:
                    return CombatAction.Attack(companion, target);
            }
        }

        /// <summary>
        /// A casting companion on auto (Phase 7 step 5 - my defaults for the choice). Fiery above
        /// 75 anger Defends to calm down (decided 2026-11-19). Otherwise: with 2+ enemies, Chain
        /// Lightning, or Poison Cloud when 2+ aren't poisoned yet; then Fireball on a target that
        /// isn't burning, Frost Lance on one that isn't slowed, Fireball anyway; then the free
        /// Mage Blast when the components have run out. Null - nothing to cast (a plain attack then).
        /// </summary>
        private CombatAction DecideCasterAction(CompanionBase caster, Enemy target)
        {
            if (caster is CompanionMage fiery && fiery.Anger > CompanionMage.BackfireAnger)
            {
                return CombatAction.Defend(caster);
            }

            var book = caster.Spells;
            bool Can(Magic.SpellId spell) => book.Knows(spell) && _fight.CanCastSpell(caster, spell, out _);
            CombatAction Cast(Magic.SpellId spell, Entity at) => CombatAction.CastSpell(caster, spell, at);

            var enemies = _fight.GetActiveEnemies();
            if (enemies.Count >= 2)
            {
                if (Can(Magic.SpellId.ChainLightning))
                {
                    return Cast(Magic.SpellId.ChainLightning, target);
                }
                if (Can(Magic.SpellId.PoisonCloud)
                    && enemies.Count(enemy => !enemy.HasEffect<Abilities.EnemyAbilities.PoisonedEffect>()) >= 2)
                {
                    return Cast(Magic.SpellId.PoisonCloud, null);
                }
            }

            if (Can(Magic.SpellId.Fireball) && !target.HasEffect<BurnEffect>())
            {
                return Cast(Magic.SpellId.Fireball, target);
            }
            if (Can(Magic.SpellId.FrostLance) && !target.HasEffect<Abilities.EnemyAbilities.SlowedEffect>())
            {
                return Cast(Magic.SpellId.FrostLance, target);
            }
            if (Can(Magic.SpellId.Fireball))
            {
                return Cast(Magic.SpellId.Fireball, target);
            }
            if (Can(Magic.SpellId.MageBlast))
            {
                return Cast(Magic.SpellId.MageBlast, target);
            }
            return null;
        }

        /// <summary>
        /// Who an ability is aimed at: the user for self abilities, the most wounded ally for
        /// support abilities (e.g. Divine Light heals the party, not the enemy), otherwise the
        /// chosen opponent.
        /// </summary>
        private Entity ResolveAbilityTarget(Entity user, Ability ability, Entity opponentTarget)
        {
            switch (ability.TargetType)
            {
                case AbilityTarget.Self:
                    return user;
                case AbilityTarget.SingleAlly:
                case AbilityTarget.Ally:
                case AbilityTarget.AllAllies:
                    return MostWounded(_fight.GetAllies(user)) ?? user;
                default:
                    return opponentTarget;
            }
        }

        // ------------------------------------------------------------------
        // Enemies
        // ------------------------------------------------------------------

        /// <summary>
        /// Determine an enemy's action based on its AI behavior
        /// </summary>
        private CombatAction DecideEnemyAction(Enemy enemy)
        {
            // Calculate health percentage
            float healthPercent = (float)enemy.Health / enemy.MaxHealth;

            // Check if enemy has a special ability and can use it
            bool canUseAbility = enemy.SpecialAbility != null &&
                                 enemy.SpecialAbility.CurrentCooldown <= 0;

            // Select target - enemies can target the player or companions, by their pattern.
            // Bosses and older enemies default to Most wounded.
            Entity target = SelectTarget(enemy, enemy?.Targeting ?? EnemyTargetPattern.MostWounded, _fight.GetLivingParty());
            if (target == null)
            {
                return CombatAction.None(enemy);
            }

            // A boss that picks its own targets (the Centipede favours the unpoisoned)
            if (enemy is BossEnemy targetingBoss && targetingBoss.Mechanic is ITargetingMechanic targeting)
            {
                target = targeting.ChooseTarget(targetingBoss, _fight.GetLivingParty(), _rng) ?? target;
            }

            // A boss's own unique mechanic (if any) gets first say - falls back to the
            // generic Behavior-based logic below if it returns null.
            if (enemy is BossEnemy boss && boss.Mechanic != null)
            {
                var mechanicAction = boss.Mechanic.DecideAction(boss, target, _rng, out string mechanicMessage);
                if (!string.IsNullOrEmpty(mechanicMessage))
                {
                    _fight.Log(mechanicMessage);
                }
                if (mechanicAction != null)
                {
                    return mechanicAction;
                }
            }

            // Below its flee line an enemy tries to get away some of its turns (never in a boss
            // fight - decided 2026-11-23). Whether it does is its FleeChance (ProcessFlee).
            if (enemy.FleeBelowHealth > 0 && !_fight.IsBossFight() && healthPercent < enemy.FleeBelowHealth
                && _rng.Roll(1, 100) <= enemy.FleeAttemptChance)
            {
                return CombatAction.Flee(enemy);
            }

            // Decision logic based on behavior type
            switch (enemy.Behavior)
            {
                case EnemyBehavior.Aggressive:
                    // Always attack, use ability when available
                    if (canUseAbility && _rng.Roll(1, 100) <= 70)
                    {
                        return EnemyAbilityAction(enemy, target);
                    }
                    return EnemyAttack(enemy, target);

                case EnemyBehavior.Defensive:
                    // Defend when low on health
                    if (healthPercent < 0.3f && _rng.Roll(1, 100) <= 60)
                    {
                        return CombatAction.Defend(enemy);
                    }
                    if (canUseAbility && _rng.Roll(1, 100) <= 40)
                    {
                        return EnemyAbilityAction(enemy, target);
                    }
                    return EnemyAttack(enemy, target);

                case EnemyBehavior.Tactical:
                    // Use abilities strategically
                    if (canUseAbility && _rng.Roll(1, 100) <= 80)
                    {
                        return EnemyAbilityAction(enemy, target);
                    }
                    if (healthPercent < 0.25f && _rng.Roll(1, 100) <= 50)
                    {
                        return CombatAction.Defend(enemy);
                    }
                    return EnemyAttack(enemy, target);

                case EnemyBehavior.Berserker:
                    // Always attack, rarely defend, use abilities aggressively
                    if (canUseAbility && _rng.Roll(1, 100) <= 90)
                    {
                        return EnemyAbilityAction(enemy, target);
                    }
                    return EnemyAttack(enemy, target);

                case EnemyBehavior.Cautious:
                    // Defend frequently when low health, flee if very low (never in a boss
                    // fight - decided 2026-11-23)
                    if (!_fight.IsBossFight() && healthPercent < 0.15f && _rng.Roll(1, 100) <= 30)
                    {
                        return CombatAction.Flee(enemy);
                    }
                    if (healthPercent < 0.4f && _rng.Roll(1, 100) <= 70)
                    {
                        return CombatAction.Defend(enemy);
                    }
                    if (canUseAbility && _rng.Roll(1, 100) <= 50)
                    {
                        return EnemyAbilityAction(enemy, target);
                    }
                    return EnemyAttack(enemy, target);

                case EnemyBehavior.Balanced:
                default:
                    // Mix of all actions
                    if (healthPercent < 0.3f && _rng.Roll(1, 100) <= 40)
                    {
                        return CombatAction.Defend(enemy);
                    }
                    if (canUseAbility && _rng.Roll(1, 100) <= 60)
                    {
                        return EnemyAbilityAction(enemy, target);
                    }
                    return EnemyAttack(enemy, target);
            }
        }

        private CombatAction EnemyAbilityAction(Enemy enemy, Entity target)
        {
            return CombatAction.UseAbility(enemy, enemy.SpecialAbility, ResolveAbilityTarget(enemy, enemy.SpecialAbility, target));
        }

        /// <summary>
        /// An enemy's plain attack - carrying its on-hit status effect if this hit rolled one
        /// (a coyote's bleed, a spider's poison - EnemyBase.RollOnHitEffect). The effect only
        /// lands if the attack does.
        /// </summary>
        private CombatAction EnemyAttack(Enemy enemy, Entity target)
        {
            var attack = CombatAction.Attack(enemy, target);
            attack.AppliesEffect = enemy.RollOnHitEffect(_rng);
            return attack;
        }

        // ------------------------------------------------------------------
        // Targeting - the same for both sides
        // ------------------------------------------------------------------

        /// <summary>
        /// Pick a target from the candidates (the other side, standing): the pattern about 70%
        /// of the time (CombatManager.TargetPatternChance), a random pick otherwise. A Random
        /// chooser always picks at random. Null when there's nobody.
        /// </summary>
        private Entity SelectTarget(Entity chooser, EnemyTargetPattern pattern, List<Entity> candidates)
        {
            if (candidates.Count == 0) return null;
            if (candidates.Count == 1) return candidates[0];

            if (pattern != EnemyTargetPattern.Random && _rng.Roll(1, 100) <= CombatManager.TargetPatternChance)
            {
                var chosen = PickByPattern(pattern, chooser, candidates);
                if (chosen != null) return chosen;
            }

            return PickRandomTarget(chooser, candidates);
        }

        /// <summary>
        /// A random pick: someone in the front row counts twice, someone behind it once (decided
        /// 2026-11-23 - for companions too, so auto companions go for back-row enemies less
        /// often). Bosses ignore rows. When everyone counts the same (one row, or a boss) it's
        /// the plain even roll it always was, so those fights use the same random numbers.
        /// </summary>
        public Entity PickRandomTarget(Entity chooser, List<Entity> candidates)
        {
            var weights = candidates
                .Select(candidate => !Formation.IgnoresRows(chooser) && _fight.IsBehindTheFrontRow(candidate)
                    ? Formation.BackRowTargetWeight
                    : Formation.FrontRowTargetWeight)
                .ToList();

            if (weights.Distinct().Count() <= 1)
            {
                return candidates[_rng.Roll(0, candidates.Count - 1)];
            }

            int roll = _rng.Roll(1, weights.Sum());
            for (int i = 0; i < candidates.Count; i++)
            {
                roll -= weights[i];
                if (roll <= 0) return candidates[i];
            }
            return candidates[candidates.Count - 1];
        }

        /// <summary>
        /// The candidate a targeting pattern points at, or null if it has no answer yet (nobody
        /// has hit the chooser, or nobody has done damage) - then the pick is random. Ties go
        /// to the first in order.
        /// </summary>
        private Entity PickByPattern(EnemyTargetPattern pattern, Entity chooser, List<Entity> candidates)
        {
            switch (pattern)
            {
                case EnemyTargetPattern.MostWounded:
                    return MostWounded(candidates);

                case EnemyTargetPattern.WeakestDefense:
                    return candidates.OrderBy(GetDefense).First();

                case EnemyTargetPattern.LastAttacker:
                    var attacker = chooser != null ? _fight.GetLastAttacker(chooser) : null;
                    return attacker != null && candidates.Contains(attacker) ? attacker : null;

                case EnemyTargetPattern.BiggestThreat:
                    return candidates
                        .Where(candidate => _fight.GetDamageDealt(candidate) > 0)
                        .OrderByDescending(candidate => _fight.GetDamageDealt(candidate))
                        .FirstOrDefault();

                default:
                    return null;
            }
        }

        /// <summary>
        /// How well defended a target is: a party member's armor defense, an enemy's defense stat.
        /// </summary>
        private static int GetDefense(Entity target)
        {
            return target switch
            {
                Player player => player.EquippedArmor?.Defense ?? 0,
                NPCBase companion => companion.EquippedArmor?.Defense ?? 0,
                Enemy enemy => enemy.Defense,
                _ => 0
            };
        }

        /// <summary>
        /// The combatant with the lowest health percentage (the first one on a tie), or null.
        /// </summary>
        public static Entity MostWounded(List<Entity> candidates)
        {
            Entity mostWounded = null;
            float lowestHealthPercent = float.MaxValue;

            foreach (var candidate in candidates)
            {
                float healthPercent = (float)candidate.Health / candidate.MaxHealth;
                if (healthPercent < lowestHealthPercent)
                {
                    lowestHealthPercent = healthPercent;
                    mostWounded = candidate;
                }
            }

            return mostWounded;
        }
    }
}
