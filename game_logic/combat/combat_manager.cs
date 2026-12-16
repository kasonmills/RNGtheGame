using System;
using System.Collections.Generic;
using System.Linq;
using GameLogic.Abilities;
using GameLogic.Entities;
using GameLogic.Entities.Player;
using GameLogic.Entities.Enemies;
using GameLogic.Entities.Enemies.Bosses;
using GameLogic.Entities.Enemies.EnemyTypes;
using GameLogic.Entities.NPCs;
using GameLogic.Entities.NPCs.Companions;
using GameLogic.Systems;
using Enemy = GameLogic.Entities.Enemies.EnemyBase;

namespace GameLogic.Combat
{
    /// <summary>
    /// Orchestrates combat encounters between the party (the player plus up to three
    /// companions) and one or more enemies.
    ///
    /// Rounds: every round has 8 turn slots - 4 for the party (one each) and 4 for the
    /// opponents (more than 4 enemies share slots, the slowest paired up first). Slots act
    /// in speed order, worked out fresh at the start of every round. See TurnOrder.
    ///
    /// Non-blocking/resumable: StartCombat() sets up the fight and runs computer-controlled
    /// turns automatically, pausing (IsWaitingForPlayerAction) whenever a party member the
    /// player controls is up - the player, or a companion switched to direct control. The
    /// caller (e.g. a Godot combat scene) reads CurrentActor and calls SubmitPlayerAction().
    ///
    /// For a screen:
    ///   Party / Enemies / Combatants - who is in the fight; read names, levels, health and
    ///                                  effects from them at any time during the fight
    ///   CombatEventOccurred - one event per thing that happens (hit, miss, damage, heal...)
    ///   CombatMessage       - the same fight as readable log lines
    ///   CombatFinished      - the end-of-fight result (outcome, XP, gold, items)
    /// </summary>
    public class CombatManager
    {
        /// <summary>
        /// The player plus at most this many companions fight (decided 2026-10-13).
        /// </summary>
        public const int MaxFightingCompanions = 3;

        /// <summary>
        /// At most this many enemies can be in the fight at once - enemies joining mid-fight
        /// (summons, draglings) are refused past it. Matches the "max 8 enemies per fight"
        /// encounter-size rule (my reading - not decided for summons).
        /// </summary>
        public const int MaxActiveEnemies = 8;

        /// <summary>
        /// Diminishing rewards (decided 2026-11-10, for farming draglings): the first this many
        /// enemies of one DiminishingRewardsGroup beaten in a fight pay full XP and gold...
        /// </summary>
        public const int DiminishingRewardsFullCount = 10;

        /// <summary>
        /// ...and each one after that pays this share of the one before (compounding: 11th 80%,
        /// 12th 64%, 13th 51%...). Item drops are not reduced.
        /// </summary>
        public const double DiminishingRewardsFactor = 0.8;

        private const int SlotsPerSide = 4;

        private RNGManager _rngManager;
        private TurnManager _turnManager;
        private DamageCalculator _damageCalculator;
        private DifficultyScaler _difficultyScaler;
        private BossManager _bossManager;

        private Player _player;
        private List<Enemy> _enemies;
        private readonly List<Entity> _party;
        private readonly List<CompanionBase> _sittingOut = new List<CompanionBase>(); // Recruited but not fighting this time
        private readonly List<Entity> _allCombatants;
        private bool _combatActive;
        private bool _partyFled;

        // Round-based combat tracking
        private int _currentRound;
        private List<TurnSlot> _turnOrder;
        private readonly Queue<(Entity Entity, int TurnNumber, bool EndOfRound)> _turnQueue;

        // True once this round's end-of-round bonus turns (IEndOfRoundTurnMechanic) have been
        // asked for - reset when the next round begins
        private bool _endOfRoundTurnsChecked;

        // Who is defending (until their next turn), which enemies fled, and which
        // companions the player controls directly
        private readonly HashSet<Entity> _defendingEntities;
        private readonly HashSet<Enemy> _fledEnemies;

        // Speed penalties from being revived, waiting to be added to the next round's speed
        private readonly Dictionary<Entity, int> _pendingRevivePenalties;

        // For the enemies' targeting patterns (EnemyTargetPattern): who last hit each enemy, and
        // how much damage each party member has done this fight
        private readonly Dictionary<Entity, Entity> _lastAttackerOf = new Dictionary<Entity, Entity>();
        private readonly CombatAI _ai; // Decides for the enemies and the companions on auto
        private readonly Dictionary<Entity, int> _damageDealtBy = new Dictionary<Entity, int>();

        // This fight's special rules (FightRules.Normal unless StartCombat was given others)
        private FightRules _rules = FightRules.Normal;
        private bool _partySurrendered;
        private bool _freeReviveUsed; // FightRules.PlayerGetsOneRevive - the tutorial's one revive is spent

        /// <summary>The current (or last) fight's rules.</summary>
        public FightRules Rules => _rules;

        // Each party member's formation slot this fight - copied from their saved slot when
        // the fight starts (Formation.Arrange), changed only by Reposition
        private readonly Dictionary<Entity, int> _positions = new Dictionary<Entity, int>();

        // Which of the current actor's abilities were already cooling down when their turn
        // started - only those count down at the end of it, so an ability used this turn keeps
        // its full cooldown (fixed 2026-11-25)
        private readonly HashSet<Ability> _coolingAtTurnStart = new HashSet<Ability>();

        // Regular enemies' names this fight (EnemyNames) - no repeats in one fight. Names use
        // their own random numbers, so naming never changes the fight's rolls (or seeded tests).
        private readonly HashSet<string> _usedEnemyNames = new HashSet<string>();
        private RNGManager _nameRng = new RNGManager();

        /// <summary>
        /// The random numbers used for enemy names only. Tests can set a seeded one.
        /// </summary>
        public RNGManager NameRng
        {
            get => _nameRng;
            set => _nameRng = value ?? new RNGManager();
        }

        /// <summary>
        /// How often (1-100) an enemy follows its targeting pattern - the rest of the time it
        /// picks a random party member (decided 2026-11-19).
        /// </summary>
        public const int TargetPatternChance = 70;

        // Events raised while an action or effect tick resolves, waiting to be handed to
        // reacting bosses (IReactiveMechanic) once it has been reported. See RunAndReport.
        private const int MaxReactionPasses = 10;
        private bool _collectingReactions;
        private readonly List<CombatEvent> _pendingReactions = new List<CombatEvent>();

        /// <summary>
        /// Fired for narrative combat-log lines (attacks, abilities, items, round events, rewards).
        /// TODO-GODOT: subscribe to this to drive a combat-log UI.
        /// </summary>
        public event Action<string> CombatMessage;

        /// <summary>
        /// Fired once for each thing that happens in the fight, in order - use it to show damage
        /// numbers, "Miss", "Critical hit", health bars moving and so on at the right moment.
        /// TODO-GODOT: subscribe to this to drive the combat scene's visual feedback.
        /// </summary>
        public event Action<CombatEvent> CombatEventOccurred;

        /// <summary>
        /// Fired exactly once per combat with the result (how it ended, XP, gold, items).
        /// TODO-GODOT: subscribe to this to show the results screen and leave the combat scene.
        /// </summary>
        public event Action<CombatResult> CombatFinished;

        /// <summary>
        /// Older yes/no version of CombatFinished, kept so existing callers keep working: fired
        /// exactly once per combat, true when the party won or the opponents fled, false when
        /// the party lost or fled. New code should use CombatFinished.
        /// </summary>
        public event Action<bool> CombatEnded;

        /// <summary>
        /// True whenever combat is paused waiting for SubmitPlayerAction() - for the party
        /// member in CurrentActor.
        /// </summary>
        public bool IsWaitingForPlayerAction { get; private set; }

        /// <summary>
        /// Whose turn it is (null between turns and after the fight).
        /// </summary>
        public Entity CurrentActor { get; private set; }

        /// <summary>
        /// Which of CurrentActor's turns this round it is: 1 for a normal turn, 2 or more for a
        /// boss with extra turns (e.g. the Princess's second turn). 0 between turns.
        /// </summary>
        public int CurrentTurnNumber { get; private set; }

        /// <summary>
        /// True while CurrentActor is taking an end-of-round bonus turn (IEndOfRoundTurnMechanic,
        /// e.g. the Cyclops reviving his brother).
        /// </summary>
        public bool IsEndOfRoundTurn { get; private set; }

        public bool IsCombatActive => _combatActive;
        public int CurrentRound => _currentRound;

        /// <summary>
        /// The result of the most recent fight (null until a fight has ended).
        /// </summary>
        public CombatResult LastResult { get; private set; }

        public Player Player => _player;
        public IReadOnlyList<Enemy> Enemies => _enemies;
        public IReadOnlyList<Entity> Party => _party;
        public IReadOnlyList<Entity> Combatants => _allCombatants;

        /// <summary>
        /// This round's 8 turn slots in the order they act. Empty slots come last.
        /// </summary>
        public IReadOnlyList<TurnSlot> TurnOrder => _turnOrder;

        /// <summary>
        /// The save's difficulty. Harder difficulties lower the party's hit chance, make enemies
        /// stronger (health and damage, applied when a fight starts) and give more XP and gold.
        /// Set by GameManager from the game settings on a new game and on load.
        /// </summary>
        public DifficultyLevel Difficulty
        {
            get => _damageCalculator.Difficulty;
            set
            {
                _damageCalculator.Difficulty = value;
                _difficultyScaler = new DifficultyScaler(value);
            }
        }

        /// <summary>
        /// The difficulty's numbers (enemy strength, XP and gold multipliers, danger ratings) -
        /// always matches Difficulty.
        /// </summary>
        public DifficultyScaler DifficultyScaler => _difficultyScaler;

        public CombatManager(RNGManager rngManager)
        {
            _rngManager = rngManager;
            _ai = new CombatAI(this, rngManager);
            _turnManager = new TurnManager();
            _damageCalculator = new DamageCalculator(rngManager) { PartyGoodLuckSource = GetLuckyAuraChance };
            _difficultyScaler = new DifficultyScaler(_damageCalculator.Difficulty);
            _defendingEntities = new HashSet<Entity>();
            _fledEnemies = new HashSet<Enemy>();
            _pendingRevivePenalties = new Dictionary<Entity, int>();
            _party = new List<Entity>();
            _allCombatants = new List<Entity>();
            _turnQueue = new Queue<(Entity Entity, int TurnNumber, bool EndOfRound)>();
            _turnOrder = new List<TurnSlot>();
            _enemies = new List<Enemy>();
            _currentRound = 0;
        }

        /// <summary>
        /// Write a narrative combat-log line for any subscriber (e.g. a Godot combat-log UI).
        /// No console output (the console copy was removed 2026-11-10).
        /// </summary>
        internal void Log(string message)
        {
            CombatMessage?.Invoke(message);
        }

        /// <summary>
        /// Messages that items, abilities and effects send through GameLog during the fight -
        /// passed on into the combat log so the combat screen sees them too.
        /// </summary>
        private void OnGameLogMessage(string message) => Log(message);

        private void Raise(CombatEvent combatEvent)
        {
            combatEvent.Round = _currentRound;
            CombatEventOccurred?.Invoke(combatEvent);

            if (_collectingReactions)
            {
                _pendingReactions.Add(combatEvent);
            }

            UpdateFieryAnger(combatEvent);
        }

        // ----- Fluke's Lucky Aura (Phase 7 step 6 - CompanionFluke) -----

        /// <summary>
        /// The party's Lucky Aura chance (%) right now: Fluke's, while he's standing in this fight
        /// (not down, not sitting out) - 0 otherwise. The DamageCalculator reads it for every party
        /// hit, crit and damage roll; the combat screen can show it.
        /// </summary>
        public int GetLuckyAuraChance()
        {
            int best = 0;
            foreach (var fluke in _party.OfType<CompanionFluke>())
            {
                if (fluke.IsAlive())
                {
                    best = Math.Max(best, fluke.LuckyAuraChance);
                }
            }
            return best;
        }

        // ----- Fiery's anger (Phase 7 step 5 - CompanionMage) -----

        /// <summary>
        /// Fiery gets angrier when she's hit (a landed attack or spell that does damage), when
        /// another party member goes down, and when one of her spells misses.
        /// </summary>
        private void UpdateFieryAnger(CombatEvent e)
        {
            switch (e.Type)
            {
                case CombatEventType.AttackLanded when e.Target is CompanionMage hitFiery && e.Amount > 0 && hitFiery.IsAlive():
                    hitFiery.HitThisRound = true;
                    ChangeAnger(hitFiery, CompanionMage.AngerWhenHit, "being hit");
                    break;

                case CombatEventType.Defeated when e.Target != null && IsPartyMember(e.Target):
                    foreach (var fiery in _party.OfType<CompanionMage>().Where(f => f != e.Target && f.IsAlive()))
                    {
                        ChangeAnger(fiery, CompanionMage.AngerWhenAllyDown, $"{e.Target.Name} going down");
                    }
                    break;

                case CombatEventType.AttackMissed when e.Actor is CompanionMage missedFiery && e.Spell.HasValue:
                    ChangeAnger(missedFiery, CompanionMage.AngerWhenSpellMisses, "a missed spell");
                    break;
            }
        }

        private void ChangeAnger(CompanionMage fiery, int amount, string reason)
        {
            int changed = fiery.ChangeAnger(amount);
            if (changed == 0) return;

            Log(changed > 0
                ? $"{fiery.Name}'s anger rises ({reason}) - {fiery.Anger}/{CompanionMage.MaxAnger}."
                : $"{fiery.Name} calms down a little ({reason}) - {fiery.Anger}/{CompanionMage.MaxAnger}.");
            Raise(new CombatEvent { Type = CombatEventType.AngerChanged, Actor = fiery, Amount = fiery.Anger });
        }

        private void Raise(CombatEventType type, Entity actor = null, Entity target = null, int amount = 0, string message = null)
        {
            Raise(new CombatEvent { Type = type, Actor = actor, Target = target, Amount = amount, Message = message });
        }

        /// <summary>
        /// Start a combat encounter against one or more enemies. Runs computer-controlled
        /// turns automatically and pauses (IsWaitingForPlayerAction = true) whenever a
        /// player-controlled party member is up - call SubmitPlayerAction() to resume.
        /// Subscribe to CombatFinished for the outcome.
        /// </summary>
        /// <param name="player">The player character</param>
        /// <param name="enemies">The enemy or enemies to fight - built by the caller (e.g. the
        /// overworld spawn that was touched, or the boss being challenged)</param>
        /// <param name="companions">Every recruited companion (PartyManager.RecruitedCompanions;
        /// can be null or empty) - the first three that are in the fighting party and standing
        /// fight. The rest sit the fight out and get half its XP on a win.</param>
        /// <param name="bossManager">Optional boss manager for boss encounters</param>
        /// <param name="rules">Special rules for this fight (null = a normal fight)</param>
        public void StartCombat(Player player, List<Enemy> enemies, List<Entity> companions = null, BossManager bossManager = null, FightRules rules = null)
        {
            _rules = rules ?? FightRules.Normal;
            _partySurrendered = false;
            _freeReviveUsed = false;
            _player = player;
            // A copy, so enemies joining mid-fight don't change the caller's list.
            // (The empty fallback is only for a caller that passes none.)
            _enemies = enemies != null ? new List<Enemy>(enemies) : new List<Enemy>();
            _bossManager = bossManager;
            _combatActive = true;
            _partyFled = false;

            // Listen to GameLog for the length of the fight (removed again in EndCombat)
            GameLog.MessageLogged -= OnGameLogMessage;
            GameLog.MessageLogged += OnGameLogMessage;
            LastResult = null;
            IsWaitingForPlayerAction = false;
            CurrentActor = null;
            CurrentTurnNumber = 0;
            IsEndOfRoundTurn = false;

            // The party: the player plus up to three companions who are in the party and standing
            _party.Clear();
            _sittingOut.Clear();
            _party.Add(_player);

            if (companions != null)
            {
                foreach (var companion in companions)
                {
                    if (_party.Count >= MaxFightingCompanions + 1) break;

                    // A fixed lineup (the army camp) fights as given, in the party or not
                    bool inParty = _rules.FixedLineup || (companion is NPCBase member && member.InParty);
                    if (companion is NPCBase && inParty && companion.IsAlive() && !_party.Contains(companion))
                    {
                        _party.Add(companion);
                    }
                }

                // Benched, or already down when the fight began. With a fixed lineup nobody
                // sits out for half XP.
                if (!_rules.FixedLineup)
                {
                    _sittingOut.AddRange(companions.OfType<CompanionBase>().Where(c => !_party.Contains(c)).Distinct());
                }
            }

            // Count this fight's ability XP from zero (the companions' half share reads it)
            ResetAbilityCombatUsage();

            // No spell cooldowns carry over from another fight
            foreach (var member in _party.Concat(_sittingOut))
            {
                GetSpellBook(member)?.ResetCooldowns();
                (member as CompanionMage)?.ResetAnger(); // Fiery starts each fight calm
            }

            // The formation: everyone starts in their saved slot (anyone without one - an old
            // save, a test, the army camp lineup - gets the first free one)
            _positions.Clear();
            foreach (var pair in Formation.Arrange(_party, member => member.FormationSlot))
            {
                _positions[pair.Key] = pair.Value;
            }

            // The enemies - set up once the fighting party is known (a boss's level comes from it)
            foreach (var enemy in _enemies)
            {
                if (enemy is BossEnemy boss)
                {
                    // MVP (decided 2026-10-14): the old boss strength multipliers (+15% per boss
                    // beaten, +50% per repeat fight) are switched off - boss strength comes from
                    // the party's level through the difficulty scaler (Bucket A #11).
                    // Kept for a possible update/DLC:
                    // _bossManager?.ApplyBossScaling(boss);

                    // A boss is the same object every attempt, so it is rebuilt fresh each fight:
                    // at the fighting party's average level + 5, capped at 45 (decided 2026-10-14 /
                    // 2026-11-10), or at its own level if it has a fixed one (Skarn, the tutorial).
                    // InitializeStats also clears DifficultyApplied, so the difficulty below is
                    // applied once to the fresh stats and never stacks across attempts.
                    int bossLevel = boss.HasFixedLevel ? boss.Level : GetBossLevelForParty();
                    boss.InitializeStats(bossLevel);
                    boss.ActiveEffects.Clear(); // Nothing left over from a lost attempt

                    // Reset its mechanic so a new attempt doesn't carry over grapple/charge state
                    boss.Mechanic?.Reset();
                }

                // Enemies are as strong as the difficulty says (once per enemy)
                _difficultyScaler.ApplyDifficultyToEnemy(enemy);

                if (enemy is BossEnemy freshBoss)
                {
                    freshBoss.Health = freshBoss.MaxHealth;
                }
            }

            // Regular enemies get fresh names for this fight ("Grik the Goblin")
            _usedEnemyNames.Clear();
            foreach (var enemy in _enemies)
            {
                GiveEnemyAName(enemy);
            }

            _allCombatants.Clear();
            _allCombatants.AddRange(_party);
            _allCombatants.AddRange(_enemies);

            // Nobody carries a speed change, last action or lost turn over from a previous fight
            foreach (var combatant in _allCombatants)
            {
                combatant.ResetSpeedModifier();
                combatant.LastAction = SpeedActionKind.None;
                combatant.ActiveEffects.RemoveAll(effect => effect is SkipTurnEffect);
            }

            // Clear tracking structures
            _defendingEntities.Clear();
            _fledEnemies.Clear();
            _pendingRevivePenalties.Clear();
            _lastAttackerOf.Clear();
            _damageDealtBy.Clear();
            _pendingReactions.Clear();
            _collectingReactions = false;
            _turnQueue.Clear();
            _endOfRoundTurnsChecked = false;
            _turnOrder = new List<TurnSlot>();
            _currentRound = 1;

            // Initialize turn manager (vestigial - kept for compatibility, not used to drive turns)
            _turnManager.InitializeCombat(player, _enemies.FirstOrDefault());

            Raise(CombatEventType.CombatStarted);

            // Bosses that do something before round 1 (the Librarian-Monk raises his shield -
            // shown in the pre-fight cutscene). Reported like any other change.
            foreach (var startBoss in _enemies.OfType<BossEnemy>().ToList())
            {
                if (startBoss.Mechanic is IFightStartMechanic startMechanic)
                {
                    RunAndReport(() =>
                    {
                        string startMessage = startMechanic.OnFightStarting(startBoss, _difficultyScaler);
                        if (startMessage != null) Log(startMessage);
                    });
                }
            }

            if (CheckForCombatEnd()) return;

            BeginRound();
            AdvanceTurns();
        }

        /// <summary>
        /// Submit the chosen action for CurrentActor (built via CombatAction.Attack/UseAbility/
        /// UseItem/Defend/Flee) while IsWaitingForPlayerAction is true. The action is checked
        /// first (see ValidateAction) - a refused action changes nothing, raises ActionRejected
        /// and returns false, and combat keeps waiting. An accepted action is resolved, then
        /// computer-controlled turns run until the next player decision or the end of the fight.
        /// TODO-GODOT: call this from the combat scene when the player confirms an action.
        /// </summary>
        public bool SubmitPlayerAction(CombatAction action)
        {
            if (!_combatActive || !IsWaitingForPlayerAction)
            {
                RejectAction("Combat is not waiting for an action right now.");
                return false;
            }

            if (!ValidateAction(action, out string reason))
            {
                RejectAction(reason);
                return false;
            }

            var actor = CurrentActor;
            IsWaitingForPlayerAction = false;

            RunAction(action);

            if (FinishTurn(actor)) return true;

            AdvanceTurns();
            return true;
        }

        private void RejectAction(string reason)
        {
            Log(reason);
            Raise(CombatEventType.ActionRejected, CurrentActor, message: reason);
        }

        /// <summary>
        /// Check an action before it is used: it must be the actor's turn, the target must be
        /// valid for the action, an ability must be off cooldown and activatable, an item must
        /// be in the party bag, and fleeing is refused in boss fights. Fills in an obvious
        /// missing target (yourself, for a self-only ability or a potion). Returns false with
        /// the reason when the action can't be used.
        /// </summary>
        public bool ValidateAction(CombatAction action, out string reason)
        {
            reason = null;

            if (action == null || action.Actor == null)
            {
                reason = "No action was chosen.";
                return false;
            }

            if (action.Actor != CurrentActor)
            {
                reason = $"It is not {action.Actor.Name}'s turn.";
                return false;
            }

            // A chicken (the Demon Prince's Polymorph) can only Peck (attack) or Defend
            if (action.Actor.HasEffect<PolymorphEffect>()
                && action.Type != ActionType.Attack && action.Type != ActionType.Defend && action.Type != ActionType.Surrender)
            {
                reason = $"{action.Actor.Name} is a chicken - it can only Peck or Defend.";
                return false;
            }

            switch (action.Type)
            {
                case ActionType.Attack:
                    if (!GetValidTargets(action.Actor, ActionType.Attack).Contains(action.Target))
                    {
                        reason = "Choose an enemy that is still in the fight to attack.";
                        return false;
                    }
                    return true;

                case ActionType.UseAbility:
                    var abilities = GetAbilities(action.Actor);
                    if (abilities.Count == 0)
                    {
                        reason = $"{action.Actor.Name} has no ability to use.";
                        return false;
                    }
                    if (action.Ability != null && !abilities.Contains(action.Ability))
                    {
                        reason = $"{action.Actor.Name} does not have {action.Ability.Name}.";
                        return false;
                    }
                    var ability = action.Ability ?? GetAbility(action.Actor) ?? abilities[0];
                    if (ability.IsPassive)
                    {
                        reason = $"{ability.Name} is a passive ability - it is always on and can't be used as an action.";
                        return false;
                    }
                    if (ability.IsOnCooldown())
                    {
                        reason = $"{ability.Name} is on cooldown ({ability.CurrentCooldown} more round{(ability.CurrentCooldown == 1 ? "" : "s")}).";
                        return false;
                    }

                    action.Ability = ability;
                    if (action.Target == null && ability.TargetType == AbilityTarget.Self)
                    {
                        action.Target = action.Actor;
                    }
                    if (action.Target == null && ability.TargetType == AbilityTarget.AllAllies)
                    {
                        action.Target = action.Actor;
                    }
                    if (!GetValidTargets(action.Actor, ActionType.UseAbility, ability: ability).Contains(action.Target))
                    {
                        reason = $"Choose a valid target for {ability.Name}.";
                        return false;
                    }
                    return true;

                case ActionType.CastSpell:
                    return ValidateSpell(action, out reason);

                case ActionType.UseItem:
                    if (!_rules.ItemsAllowed)
                    {
                        reason = "No items can be used in this fight.";
                        return false;
                    }
                    if (action.Item is not Items.Consumable consumable)
                    {
                        reason = $"{action.Item?.Name ?? "That item"} can't be used in a fight.";
                        return false;
                    }
                    if (consumable.Quantity <= 0 || !_player.Inventory.Items.Contains(consumable))
                    {
                        reason = $"The party has no {consumable.Name} left.";
                        return false;
                    }

                    // Potions default to the user; a revive needs a chosen fallen party member
                    if (action.Target == null && consumable.Type != Items.ConsumableType.RevivePotion)
                    {
                        action.Target = action.Actor;
                    }
                    if (!GetValidTargets(action.Actor, ActionType.UseItem, consumable).Contains(action.Target))
                    {
                        reason = consumable.Type == Items.ConsumableType.RevivePotion
                            ? "Choose a fallen party member to revive."
                            : $"Choose a party member who is still standing to use {consumable.Name} on.";
                        return false;
                    }
                    return true;

                case ActionType.Flee:
                    if (!_rules.FleeAllowed)
                    {
                        reason = _rules.SurrenderAllowed
                            ? "There's no running from this fight - surrender instead."
                            : "There's no running from this fight!";
                        return false;
                    }
                    if (IsBossFight())
                    {
                        reason = "There's no running from this fight!";
                        return false;
                    }
                    return true;

                case ActionType.Surrender:
                    if (!_rules.SurrenderAllowed)
                    {
                        reason = "There's no one to surrender to.";
                        return false;
                    }
                    return true;

                case ActionType.Defend:
                    return true;

                case ActionType.Reposition:
                    if (!IsPartyMember(action.Actor))
                    {
                        reason = "Only the party can change places.";
                        return false;
                    }
                    if (!Formation.IsValidSlot(action.TargetSlot))
                    {
                        reason = "Choose a place in the formation to move to.";
                        return false;
                    }
                    if (GetSlot(action.Actor) == action.TargetSlot)
                    {
                        reason = $"{action.Actor.Name} is already there.";
                        return false;
                    }
                    return true;

                case ActionType.InflictEffect:
                case ActionType.Summon:
                    reason = "Only enemies can do that.";
                    return false;

                default:
                    reason = "Choose an action.";
                    return false;
            }
        }

        // ------------------------------------------------------------------
        // What a combat screen can ask
        // ------------------------------------------------------------------

        /// <summary>
        /// Who the actor may target with this action - opponents for attacks, standing party
        /// members for potions and support abilities, fallen party members for revives.
        /// An empty list means the action can't be used right now (grey out the button).
        /// For abilities, pass the ability when the combatant has more than one (otherwise
        /// their main ability is used).
        /// </summary>
        public List<Entity> GetValidTargets(Entity actor, ActionType actionType, Items.Item item = null, Ability ability = null, Magic.SpellId? spell = null)
        {
            var targets = new List<Entity>();
            if (actor == null) return targets;

            switch (actionType)
            {
                case ActionType.Attack:
                    targets.AddRange(GetOpponents(actor));
                    break;

                case ActionType.UseAbility:
                    ability ??= GetAbility(actor);
                    if (ability == null) break;

                    switch (ability.TargetType)
                    {
                        case AbilityTarget.Self:
                            targets.Add(actor);
                            break;
                        case AbilityTarget.SingleAlly:
                        case AbilityTarget.Ally:
                        case AbilityTarget.AllAllies:
                            targets.AddRange(GetAllies(actor));
                            break;
                        default:
                            targets.AddRange(GetOpponents(actor));
                            break;
                    }
                    break;

                case ActionType.UseItem:
                    if (item is Items.Consumable consumable)
                    {
                        if (consumable.Type == Items.ConsumableType.RevivePotion)
                            targets.AddRange(GetFallenAllies(actor));
                        else
                            targets.AddRange(GetAllies(actor));
                    }
                    break;

                case ActionType.CastSpell:
                    if (spell == null) break;
                    switch (Magic.Spells.Get(spell.Value).Target)
                    {
                        case Magic.SpellTarget.SingleAlly:
                        case Magic.SpellTarget.AllAllies:
                            targets.AddRange(GetAllies(actor));
                            break;
                        case Magic.SpellTarget.FallenAlly:
                            targets.AddRange(GetFallenAllies(actor));
                            break;
                        default:
                            targets.AddRange(GetOpponents(actor));
                            break;
                    }
                    break;

                case ActionType.Reposition:
                    // Who the actor can swap places with - down or not (the body moves).
                    // Empty slots: GetFreeSlots().
                    if (IsPartyMember(actor))
                        targets.AddRange(_party.Where(member => member != actor));
                    break;
            }

            return targets;
        }

        // ----- The formation (rows) -----

        /// <summary>
        /// A party member's formation slot this fight (0-1 front, 2-3 back), or
        /// Formation.NoSlot for anyone else.
        /// </summary>
        public int GetSlot(Entity combatant)
        {
            return combatant != null && _positions.TryGetValue(combatant, out int slot) ? slot : Formation.NoSlot;
        }

        /// <summary>Who is in a party slot this fight (down or not), or null if it's empty.</summary>
        public Entity GetPartyMemberInSlot(int slot)
        {
            return _positions.FirstOrDefault(pair => pair.Value == slot).Key;
        }

        /// <summary>The party's empty formation slots this fight.</summary>
        public List<int> GetFreeSlots()
        {
            return Enumerable.Range(0, Formation.SlotCount).Where(slot => GetPartyMemberInSlot(slot) == null).ToList();
        }

        /// <summary>
        /// The row a combatant stands in: a party member by their slot, an enemy by its type
        /// (archers and imps at the back). Bosses are always front.
        /// </summary>
        public FormationRow GetRow(Entity combatant)
        {
            if (combatant == null || Formation.IgnoresRows(combatant)) return FormationRow.Front;
            if (combatant is Enemy enemy) return enemy.IsBackRow ? FormationRow.Back : FormationRow.Front;
            return Formation.RowOf(GetSlot(combatant));
        }

        /// <summary>
        /// True when the combatant is in the back row with someone standing in front of them.
        /// A back row with nobody standing in its front row counts as the front (decided
        /// 2026-11-23) - for targeting, the -10 hit penalty and the melee damage cut alike.
        /// </summary>
        public bool IsBehindTheFrontRow(Entity combatant)
        {
            if (GetRow(combatant) != FormationRow.Back) return false;

            var side = IsPartyMember(combatant) ? GetLivingParty() : GetActiveEnemies().Cast<Entity>().ToList();
            return side.Any(member => member != combatant && GetRow(member) == FormationRow.Front);
        }

        /// <summary>
        /// The ability this combatant can use in a fight (the player's chosen ability, a
        /// companion's unique ability, an enemy's special ability), or null.
        /// </summary>
        public Ability GetAbility(Entity combatant)
        {
            return combatant switch
            {
                Entities.Player.Player player => player.SelectedAbility,
                CompanionBase companion => companion.UniqueAbility,
                Enemy enemy => enemy.SpecialAbility,
                _ => null
            };
        }

        /// <summary>
        /// Every ability this combatant can use in a fight. Most have one (GetAbility); a
        /// companion can have more (Felicity learns a party heal at level 20).
        /// </summary>
        public List<Ability> GetAbilities(Entity combatant)
        {
            if (combatant is CompanionBase companion)
            {
                return companion.GetCombatAbilities();
            }

            var ability = GetAbility(combatant);
            return ability == null ? new List<Ability>() : new List<Ability> { ability };
        }

        /// <summary>
        /// True when the combatant's ability (their main one, or the one given) can be used
        /// as an action right now.
        /// </summary>
        public bool CanUseAbility(Entity combatant, Ability ability = null)
        {
            ability ??= GetAbility(combatant);
            return ability != null
                && GetAbilities(combatant).Contains(ability)
                && !ability.IsPassive
                && !ability.IsOnCooldown()
                && GetValidTargets(combatant, ActionType.UseAbility, ability: ability).Count > 0;
        }

        /// <summary>
        /// The consumables in the shared party bag that can be used in a fight.
        /// </summary>
        public List<Items.Consumable> GetUsableItems()
        {
            if (_player == null) return new List<Items.Consumable>();

            return _player.Inventory.Items
                .OfType<Items.Consumable>()
                .Where(item => item.Quantity > 0)
                .ToList();
        }

        public bool IsPartyMember(Entity combatant) => _party.Contains(combatant);

        /// <summary>
        /// True while the combatant is defending (until their next turn comes).
        /// </summary>
        public bool IsDefending(Entity combatant) => _defendingEntities.Contains(combatant);

        /// <summary>
        /// True when an enemy has fled the fight.
        /// </summary>
        public bool HasFled(Entity combatant) => combatant is Enemy enemy && _fledEnemies.Contains(enemy);

        /// <summary>
        /// True when the combatant is down or has fled.
        /// </summary>
        public bool IsOutOfFight(Entity combatant) => !combatant.IsAlive() || HasFled(combatant);

        /// <summary>
        /// True when a boss is among the enemies - the party can't flee (decided 2026-10-14).
        /// </summary>
        public bool IsBossFight() => _enemies.Any(e => e is BossEnemy);

        /// <summary>
        /// The level a boss fights at against this fight's party: the plain average level of the
        /// fighting party (the player and the companions fighting - not the benched ones), rounded
        /// up, + 5, capped at 45. Set when the fight starts.
        /// </summary>
        public int GetBossLevelForParty()
        {
            var companionLevels = _party.Where(member => member != _player).Select(member => member.Level).ToArray();
            int partyLevel = _difficultyScaler.CalculatePartyLevel(_player?.Level ?? 1, companionLevels);
            return _difficultyScaler.GetBossLevel(partyLevel);
        }

        /// <summary>
        /// The party's chance (1-100) to escape right now: the lowest flee chance among the
        /// enemies still standing - the hardest enemy to get away from decides (decided
        /// 2026-10-14). 0 in a boss fight.
        /// </summary>
        public int GetPartyFleeChance()
        {
            if (IsBossFight()) return 0;

            var activeEnemies = GetActiveEnemies();
            return activeEnemies.Count == 0 ? 100 : activeEnemies.Min(e => e.FleeChance);
        }

        /// <summary>
        /// Switch a companion between direct control (the player chooses their actions, and
        /// combat waits for them like it does for the player) and computer control. Stays set
        /// between fights and saved - it's kept on the companion (CompanionBase.PlayerControls).
        /// Takes effect from the companion's next turn.
        /// TODO-GODOT: call this from the companion control toggle in the combat scene.
        /// </summary>
        public void SetDirectControl(Entity companion, bool playerControls)
        {
            if (companion is CompanionBase controlled)
            {
                controlled.PlayerControls = playerControls;
            }
        }

        public bool IsDirectlyControlled(Entity companion) => companion is CompanionBase controlled && controlled.PlayerControls;

        // ------------------------------------------------------------------
        // Rounds and turns
        // ------------------------------------------------------------------

        /// <summary>
        /// The speed an entity acts at this round. Worked out fresh at the start of every round:
        /// base speed, plus the change from their last action, plus Swift Tactics for companions,
        /// minus any slow that is still active (e.g. Skarn's grapple - gone once the effect ends).
        /// </summary>
        private int GetEntityEffectiveSpeed(Entity entity)
        {
            int speed;

            // Check if entity is a companion
            if (entity is CompanionBase companion)
            {
                // Use companion's version that applies Swift Tactics
                speed = companion.GetEffectiveSpeed(_player);
            }
            else
            {
                // For player and enemies, use base GetEffectiveSpeed()
                speed = entity.GetEffectiveSpeed();

                // Swift Tactics is party-wide since 2026-12-04 - the player too (decided 2026-11-19)
                if (entity == _player && _player.SelectedAbility is SwiftTacticsAbility swiftTactics)
                {
                    speed = Math.Max(1, (int)(speed * swiftTactics.GetSpeedMultiplier()));
                }
            }

            // A multi-round slow (e.g. Skarn's grapple) is tracked as an ongoing effect
            // rather than the per-round SpeedModifier (which gets recalculated every
            // round based on LastAction and would otherwise overwrite it).
            var grapple = entity.GetEffect<Abilities.EnemyAbilities.GrappledEffect>();
            if (grapple != null)
            {
                speed -= grapple.Potency;
            }

            // Same for Boon's pinning bolt
            var pinned = entity.GetEffect<PinnedEffect>();
            if (pinned != null)
            {
                speed -= pinned.Potency;
            }

            // And a slime's sticky hit
            var slowed = entity.GetEffect<Abilities.EnemyAbilities.SlowedEffect>();
            if (slowed != null)
            {
                speed -= slowed.Potency;
            }

            return Math.Max(1, speed);
        }

        /// <summary>
        /// Begin a new round - build the 8 turn slots and fill the turn queue.
        /// </summary>
        private void BeginRound()
        {
            Log("\n" + "=".PadRight(50, '='));
            Log($"           ROUND {_currentRound}");
            Log("=".PadRight(50, '='));

            _turnOrder = BuildTurnOrder();

            // Display turn order for this round
            Log("\nTurn Order (by Speed):");
            foreach (var slot in _turnOrder)
            {
                if (slot.IsEmpty) continue;

                string names = string.Join(" + ", slot.Members.Select(m => m.Name));
                string turnText = slot.TurnNumber > 1 ? $" ({OrdinalTurn(slot.TurnNumber)} turn)" : "";
                string downText = slot.Members.All(m => !m.IsAlive()) ? " - down" : "";
                Log($"  {names}{turnText} (Speed: {slot.Speed}){downText}");
            }
            Log("");

            // Fill the turn queue slot by slot. Fallen party members are queued too: if they
            // are revived before their slot comes up, they act this round.
            _turnQueue.Clear();
            _endOfRoundTurnsChecked = false;
            foreach (var slot in _turnOrder)
            {
                foreach (var member in slot.Members)
                {
                    _turnQueue.Enqueue((member, slot.TurnNumber, false));
                }
            }

            Raise(CombatEventType.RoundStarted);
        }

        /// <summary>
        /// Build this round's 8 turn slots (decided 2026-10-12):
        /// - The party has 4 slots, one per member (player + up to 3 companions).
        /// - The opponents have 4 slots, however many enemies there are. With more than 4,
        ///   enemies are sorted by speed and spread evenly; the fastest keep a slot to
        ///   themselves and the extras go to the slowest slots first (5 enemies: 1,1,1,2;
        ///   8: 2,2,2,2). A shared slot acts at its members' average speed, rounded up.
        /// - Slots act fastest first. Ties are broken at random (my default - not decided).
        /// - Unused slots are empty, placed last, and skipped.
        /// - A boss with more than one turn this round (IMultiTurnMechanic - the Princess) gets
        ///   one opponent slot per turn, each with its own speed, never shared. The other
        ///   enemies share the opponent slots that are left, by the rules above. If there are
        ///   not enough slots, extra turns are dropped until every other enemy can still have a
        ///   slot. A boss's turns always come in order (turn 2 never before turn 1).
        /// </summary>
        private List<TurnSlot> BuildTurnOrder()
        {
            var slots = new List<TurnSlot>();

            foreach (var member in _party)
            {
                slots.Add(new TurnSlot(true, new List<Entity> { member }, GetEntityEffectiveSpeed(member)));
            }

            var activeEnemies = GetActiveEnemies().Cast<Entity>().ToList();

            // Bosses with extra turns this round
            var multiTurn = new List<(BossEnemy Boss, IMultiTurnMechanic Mechanic, int Turns)>();
            foreach (var enemy in activeEnemies)
            {
                if (enemy is BossEnemy boss && boss.Mechanic is IMultiTurnMechanic mechanic)
                {
                    int turns = mechanic.GetTurnsThisRound(boss);
                    if (turns > 1) multiTurn.Add((boss, mechanic, turns));
                }
            }

            var others = activeEnemies.Where(e => !multiTurn.Any(m => m.Boss == e)).ToList();

            // Not enough opponent slots: drop extra turns, from whoever has the most, until the
            // other enemies still have at least one slot to share. A boss left with one turn
            // is treated like any other enemy.
            while (true)
            {
                int slotsForOthers = others.Count > 0 ? 1 : 0;
                if (multiTurn.Sum(m => m.Turns) <= SlotsPerSide - slotsForOthers) break;

                int most = multiTurn.FindIndex(m => m.Turns == multiTurn.Max(x => x.Turns));
                var reduced = multiTurn[most];
                reduced.Turns--;

                if (reduced.Turns <= 1)
                {
                    multiTurn.RemoveAt(most);
                    others.Add(reduced.Boss);
                }
                else
                {
                    multiTurn[most] = reduced;
                }
            }

            int enemySlotCount = 0;

            foreach (var (boss, mechanic, turns) in multiTurn)
            {
                int firstSpeed = GetEntityEffectiveSpeed(boss);
                slots.Add(new TurnSlot(false, new List<Entity> { boss }, firstSpeed, 1));
                enemySlotCount++;

                for (int turn = 2; turn <= turns; turn++)
                {
                    int speed = Math.Max(1, mechanic.GetExtraTurnSpeed(boss, turn, firstSpeed, _rngManager, Difficulty));
                    slots.Add(new TurnSlot(false, new List<Entity> { boss }, speed, turn));
                    enemySlotCount++;
                }
            }

            // Everyone else shares the slots that are left
            int otherSlots = SlotsPerSide - enemySlotCount;
            var enemyTieBreak = others.ToDictionary(e => e, e => _rngManager.Roll(1, 1000000));
            var sortedEnemies = others
                .OrderByDescending(e => GetEntityEffectiveSpeed(e))
                .ThenBy(e => enemyTieBreak[e])
                .ToList();

            int enemyCount = sortedEnemies.Count;
            int baseSize = otherSlots > 0 ? enemyCount / otherSlots : 0;
            int extras = otherSlots > 0 ? enemyCount % otherSlots : 0;
            int index = 0;

            for (int i = 0; i < otherSlots && index < enemyCount; i++)
            {
                int size = enemyCount <= otherSlots
                    ? 1
                    : baseSize + (i >= otherSlots - extras ? 1 : 0);

                var members = sortedEnemies.GetRange(index, size);
                index += size;

                int speed = (int)Math.Ceiling(members.Average(m => (double)GetEntityEffectiveSpeed(m)));
                slots.Add(new TurnSlot(false, members, speed));
                enemySlotCount++;
            }

            var slotTieBreak = slots.ToDictionary(s => s, s => _rngManager.Roll(1, 1000000));
            var ordered = slots
                .OrderByDescending(s => s.Speed)
                .ThenBy(s => slotTieBreak[s])
                .ToList();

            // A boss's turns are numbered in the order they come up, so turn 2 never acts
            // before turn 1 (e.g. an extra turn that rolled the same or a higher speed)
            var turnsSeen = new Dictionary<Entity, int>();
            for (int i = 0; i < ordered.Count; i++)
            {
                var slot = ordered[i];
                if (slot.IsPartySlot || slot.Members.Count != 1) continue;

                var boss = slot.Members[0];
                if (!multiTurn.Any(m => m.Boss == boss)) continue;

                int number = turnsSeen.TryGetValue(boss, out int seen) ? seen + 1 : 1;
                turnsSeen[boss] = number;

                if (number != slot.TurnNumber)
                {
                    ordered[i] = new TurnSlot(false, new List<Entity> { boss }, slot.Speed, number);
                }
            }

            for (int i = _party.Count; i < SlotsPerSide; i++)
            {
                ordered.Add(new TurnSlot(true, new List<Entity>(), 0));
            }
            for (int i = enemySlotCount; i < SlotsPerSide; i++)
            {
                ordered.Add(new TurnSlot(false, new List<Entity>(), 0));
            }

            return ordered;
        }

        /// <summary>
        /// Resolve turns until a player-controlled party member is up (returns and waits for
        /// SubmitPlayerAction()) or the fight ends. Starts the next round when this one is done.
        /// </summary>
        private void AdvanceTurns()
        {
            while (_combatActive)
            {
                if (_turnQueue.Count == 0)
                {
                    // Every slot has been played - bosses that want a bonus turn get it now,
                    // before the round ends (asked once per round)
                    if (!_endOfRoundTurnsChecked)
                    {
                        _endOfRoundTurnsChecked = true;
                        QueueEndOfRoundTurns();
                        if (_turnQueue.Count > 0) continue;
                    }

                    EndRound();
                    if (CheckForCombatEnd()) return;

                    _currentRound++;
                    BeginRound();
                    continue;
                }

                var (entity, turnNumber, endOfRound) = _turnQueue.Dequeue();

                // An end-of-round bonus turn isn't one of the boss's normal turns: no Defend
                // ending, no lost turn used up, no effect tick
                if (endOfRound)
                {
                    if (entity is BossEnemy bonusBoss && !IsOutOfFight(bonusBoss))
                    {
                        TakeEndOfRoundTurn(bonusBoss);
                        if (CheckForCombatEnd()) return;
                    }
                    continue;
                }

                // Defend lasts until the defender's next turn - it ends when that turn comes,
                // even if they can't act on it (decided 2026-10-12, skip rule 2026-10-14)
                EndDefend(entity);

                if (IsOutOfFight(entity))
                {
                    if (IsPartyMember(entity))
                    {
                        Log($"\n{entity.Name} is down and can't act.");
                        Raise(CombatEventType.TurnSkipped, entity);
                    }
                    continue;
                }

                var multiTurnMechanic = (entity as BossEnemy)?.Mechanic as IMultiTurnMechanic;

                // A boss's extra turn can be called off when it comes up (e.g. the Princess
                // skips her second turn when only one opponent is left)
                if (turnNumber > 1 && multiTurnMechanic != null
                    && !multiTurnMechanic.ShouldTakeExtraTurn((BossEnemy)entity, turnNumber, GetLivingParty().Count))
                {
                    Log($"\n{entity.Name} doesn't take a {OrdinalTurn(turnNumber)} turn.");
                    Raise(CombatEventType.TurnSkipped, entity);
                    continue;
                }

                // Their own turn: effects and cooldowns from before now count from here
                // (once per round - a boss's extra turns don't count again)
                if (turnNumber <= 1)
                {
                    StartOwnTurn(entity);
                }

                // A lost turn (SkipTurnEffect, e.g. the Princess's "force a skip") - checked
                // after Defend has ended, so a skip never stretches a Defend
                var lostTurn = entity.GetEffect<SkipTurnEffect>();
                if (lostTurn != null)
                {
                    LoseTurn(entity, turnNumber, lostTurn);
                    if (FinishTurn(entity)) return;
                    continue;
                }

                CurrentActor = entity;
                CurrentTurnNumber = turnNumber;
                multiTurnMechanic?.OnTurnStarting((BossEnemy)entity, turnNumber);
                Raise(CombatEventType.TurnStarted, entity);

                // Swift Tactics earns XP on every party turn (decided 2026-11-19)
                if (IsPartyMember(entity) && _player.SelectedAbility is SwiftTacticsAbility swiftTactics)
                {
                    swiftTactics.GainTriggerExperience();
                }

                // Possessed (the Demon Prince - 2026-12-02): this turn is taken over - a normal
                // attack on a random standing member of their own side, never themselves -
                // even for the player. Then the possession ends. With nobody else standing on
                // their side it just fades and they act as normal.
                var possession = entity.GetEffect<PossessedEffect>();
                if (possession != null)
                {
                    var forcedAttack = _ai.DecidePossessedAttack(entity);
                    entity.RemoveEffect(possession);
                    if (forcedAttack != null)
                    {
                        Log($"\n{entity.Name} is possessed and turns on {forcedAttack.Target.Name}!");
                        RunAction(forcedAttack);
                        if (FinishTurn(entity)) return;
                        continue;
                    }
                }

                if (entity == _player || IsDirectlyControlled(entity))
                {
                    Log($"\n{entity.Name}'s Turn!");
                    Log($"{entity.Name}'s HP: {entity.Health}/{entity.MaxHealth}");
                    Log($"Enemies: {string.Join(", ", GetActiveEnemies().Select(e => $"{e.Name} ({e.Health}/{e.MaxHealth})"))}");

                    IsWaitingForPlayerAction = true;
                    Raise(CombatEventType.WaitingForInput, entity);
                    return;
                }

                ExecuteEntityTurn(entity);

                if (FinishTurn(entity)) return;
            }
        }

        private void EndDefend(Entity entity)
        {
            if (_defendingEntities.Remove(entity))
            {
                Raise(CombatEventType.DefendEnded, entity);
            }
        }

        /// <summary>
        /// The entity's turn came up but is lost (SkipTurnEffect): nothing is done or started
        /// on it, and the effect is used up. Their status effects still tick when FinishTurn
        /// runs (my default - not decided). A turn that does nothing counts as "no action" for
        /// next round's speed, unless they already acted on an earlier turn this round.
        /// </summary>
        private void LoseTurn(Entity entity, int turnNumber, SkipTurnEffect lostTurn)
        {
            CurrentTurnNumber = turnNumber;
            if (turnNumber <= 1)
            {
                entity.LastAction = SpeedActionKind.None;
            }

            Log($"\n{entity.Name} loses their turn!");
            Raise(new CombatEvent { Type = CombatEventType.TurnSkipped, Actor = entity, Message = "Turn lost" });

            RunAndReport(() => entity.ActiveEffects.Remove(lostTurn));
        }

        /// <summary>
        /// Ask every boss still in the fight that can take an end-of-round bonus turn
        /// (IEndOfRoundTurnMechanic) whether it wants one this round. Each one that does gets a
        /// slot added after every other filled slot (fastest first if there are several) and a
        /// turn queued. A boss that doesn't want one adds nothing.
        /// </summary>
        private void QueueEndOfRoundTurns()
        {
            var takers = new List<BossEnemy>();
            foreach (var boss in GetActiveEnemies().OfType<BossEnemy>())
            {
                if (boss.Mechanic is IEndOfRoundTurnMechanic mechanic
                    && mechanic.WantsEndOfRoundTurn(boss, BuildBossContext(boss)))
                {
                    takers.Add(boss);
                }
            }
            if (takers.Count == 0) return;

            var tieBreak = takers.ToDictionary(b => b, b => _rngManager.Roll(1, 1000000));
            takers = takers
                .OrderByDescending(b => GetEntityEffectiveSpeed(b))
                .ThenBy(b => tieBreak[b])
                .ToList();

            // After the filled slots, before the empty ones
            int insertAt = _turnOrder.FindIndex(slot => slot.IsEmpty);
            if (insertAt < 0) insertAt = _turnOrder.Count;

            foreach (var boss in takers)
            {
                _turnOrder.Insert(insertAt++, new TurnSlot(false, new List<Entity> { boss }, 0, 1, isEndOfRoundTurn: true));
                _turnQueue.Enqueue((boss, 1, true));

                Log($"\n{boss.Name} takes a bonus turn at the end of the round!");
                Raise(CombatEventType.EndOfRoundTurnAdded, boss);
            }
        }

        /// <summary>
        /// A boss's end-of-round bonus turn: the mechanic acts through the context (revive,
        /// summon) and/or returns an action, and every change is reported as events. The boss's
        /// last action is put back afterwards, so the bonus turn doesn't change its speed for
        /// next round (my default - not decided).
        /// </summary>
        private void TakeEndOfRoundTurn(BossEnemy boss)
        {
            var mechanic = (IEndOfRoundTurnMechanic)boss.Mechanic;

            CurrentActor = boss;
            CurrentTurnNumber = 1;
            IsEndOfRoundTurn = true;
            Log($"\n{boss.Name}'s bonus turn!");
            Raise(CombatEventType.TurnStarted, boss);

            var lastAction = boss.LastAction;

            RunAndReport(() =>
            {
                var action = mechanic.TakeEndOfRoundTurn(boss, BuildBossContext(boss), out string message);
                if (!string.IsNullOrEmpty(message))
                {
                    Log(message);
                }
                if (action != null)
                {
                    ProcessAction(action);
                }
            });

            boss.LastAction = lastAction;
            CurrentActor = null;
            CurrentTurnNumber = 0;
            IsEndOfRoundTurn = false;
        }

        /// <summary>
        /// What a boss mechanic can see and do outside its own DecideAction (reactions and
        /// end-of-round bonus turns).
        /// </summary>
        private BossReactionContext BuildBossContext(BossEnemy boss)
        {
            return new BossReactionContext(
                _currentRound, _rngManager, Difficulty,
                GetActiveEnemies().Where(e => e != boss).ToList(),
                _enemies.Where(e => e != boss && !e.IsAlive() && !_fledEnemies.Contains(e)).ToList(),
                GetLivingParty(),
                Log,
                enemy => AddEnemyToFight(enemy, boss));
        }

        /// <summary>
        /// An enemy joins the fight already in progress (a summon, a dragling) on the enemies'
        /// side. It doesn't act this round - it is in the turn order from the next round (my
        /// default - not decided). It counts like any other enemy for rewards when the fight
        /// ends. Refused (false) if the fight is over, the enemy is null, down or already in the
        /// fight, or MaxActiveEnemies are already in it.
        /// </summary>
        private bool AddEnemyToFight(Enemy enemy, Entity summoner)
        {
            if (!_combatActive || enemy == null || !enemy.IsAlive() || _enemies.Contains(enemy))
            {
                return false;
            }
            if (GetActiveEnemies().Count >= MaxActiveEnemies)
            {
                return false;
            }

            _difficultyScaler.ApplyDifficultyToEnemy(enemy);
            GiveEnemyAName(enemy);
            _enemies.Add(enemy);
            _allCombatants.Add(enemy);
            enemy.ResetSpeedModifier();
            enemy.LastAction = SpeedActionKind.None;
            enemy.ActiveEffects.RemoveAll(effect => effect is SkipTurnEffect);

            Log(summoner != null
                ? $"{enemy.Name} joins the fight at {summoner.Name}'s call!"
                : $"{enemy.Name} joins the fight!");
            Raise(CombatEventType.EnemyJoined, summoner, enemy);
            return true;
        }

        /// <summary>
        /// Give a regular enemy a name for this fight from its family's list, never one already
        /// used this fight (decided 2026-11-23). Bosses keep their own names; an enemy with no
        /// family or list keeps its plain type name.
        /// </summary>
        private void GiveEnemyAName(Enemy enemy)
        {
            if (enemy == null || enemy is BossEnemy) return;

            var standingNames = _enemies
                .Where(e => e != enemy && e.IsAlive() && e.GivenName != null)
                .Select(e => e.GivenName)
                .ToList();

            string name = EnemyNames.PickName(enemy.Family, _usedEnemyNames, standingNames, _nameRng);
            enemy.SetGivenName(name);
            if (name != null) _usedEnemyNames.Add(name);
        }

        /// <summary>
        /// An entity's own turn is starting (fixed 2026-11-25): effects put on it before now
        /// will count down at the end of this turn, and so will the cooldowns already running.
        /// </summary>
        private void StartOwnTurn(Entity entity)
        {
            entity.StartOwnTurn();

            _coolingAtTurnStart.Clear();
            foreach (var ability in GetAbilities(entity))
            {
                if (ability.CurrentCooldown > 0) _coolingAtTurnStart.Add(ability);
            }
            GetSpellBook(entity)?.MarkTurnStart();
        }

        /// <summary>
        /// The end of an entity's turn: its status effects apply (poison/bleed/etc.) and count
        /// down, and its running cooldowns count down - each only if it was there when the turn
        /// started, so effects and cooldowns last that many of the owner's turns (fixed
        /// 2026-11-25). Then check whether combat ended. Returns true if it did (stop advancing
        /// turns). A boss with extra turns does this once per round, at the end of its first
        /// turn only (my default - not decided), so a poison doesn't hurt it twice as often.
        /// </summary>
        private bool FinishTurn(Entity entity)
        {
            int turnNumber = CurrentTurnNumber;
            CurrentActor = null;
            CurrentTurnNumber = 0;

            if (entity.IsAlive() && !HasFled(entity) && turnNumber <= 1)
            {
                RunAndReport(() => entity.ProcessTurnEndEffects(_rngManager));

                if (!entity.IsAlive())
                {
                    Log($"{entity.Name} succumbed to a status effect!");
                }
                else
                {
                    foreach (var ability in GetAbilities(entity))
                    {
                        if (_coolingAtTurnStart.Contains(ability) && ability.CurrentCooldown > 0)
                        {
                            ability.CurrentCooldown--;
                        }
                    }
                    GetSpellBook(entity)?.TickAtTurnEnd();
                }
            }
            _coolingAtTurnStart.Clear();

            return CheckForCombatEnd();
        }

        /// <summary>
        /// End the fight if one side is out: every enemy down or fled (won / opponent fled),
        /// the whole party down (lost), or the party escaped. Returns true if the fight ended.
        /// The fight goes on while anyone in the party is standing (decided 2026-10-14).
        /// </summary>
        private bool CheckForCombatEnd()
        {
            if (!_combatActive) return true;

            if (_partyFled)
            {
                EndCombat(CombatOutcome.PartyFled);
                return true;
            }

            if (_partySurrendered)
            {
                EndCombat(CombatOutcome.Surrendered);
                return true;
            }

            if (GetActiveEnemies().Count == 0)
            {
                bool anyDefeated = _enemies.Count == 0 || _enemies.Any(e => !_fledEnemies.Contains(e));
                EndCombat(anyDefeated ? CombatOutcome.Won : CombatOutcome.OpponentFled);
                return true;
            }

            if (_party.All(member => !member.IsAlive()))
            {
                EndCombat(CombatOutcome.Lost);
                return true;
            }

            // The tutorial: after the one free revive, the player going down again loses
            // (decided 2026-11-23), even with a companion still standing
            if (_rules.PlayerGetsOneRevive && _freeReviveUsed && !_player.IsAlive())
            {
                EndCombat(CombatOutcome.Lost);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Execute a turn for a computer-controlled entity (an enemy, or a companion on auto)
        /// </summary>
        private void ExecuteEntityTurn(Entity entity)
        {
            Log($"\n{entity.Name}'s Turn!");

            CombatAction action = _ai.Decide(entity);

            RunAction(action);
        }

        /// <summary>
        /// Calculate speed modifiers for next round based on actions taken this round
        /// Attack: -1 to -3 speed (slower - recovering from offensive action)
        /// Defend: +1 to +3 speed (faster - defensive stance allows quick reactions)
        /// UseAbility: -1 to +1 speed (variable - depends on the ability)
        /// UseItem: -1 to +1 speed (variable - similar to abilities)
        /// </summary>
        private void CalculateSpeedModifiers()
        {
            Log("\n--- Speed Adjustments for Next Round ---");

            foreach (var entity in _allCombatants)
            {
                if (IsOutOfFight(entity))
                    continue;

                int modifier = 0;

                switch (entity.LastAction)
                {
                    case SpeedActionKind.Attack:
                        // Attacking makes you slower next round (-1 to -3)
                        modifier = -_rngManager.Roll(1, 3);
                        break;

                    case SpeedActionKind.Defend:
                        // Defending makes you faster next round (+1 to +3)
                        modifier = _rngManager.Roll(1, 3);
                        break;

                    case SpeedActionKind.UseAbility:
                    case SpeedActionKind.UseItem:
                        // Abilities/items have variable effect (-1 to +1)
                        modifier = _rngManager.Roll(-1, 1);
                        break;

                    case SpeedActionKind.None:
                        // No action taken (fled or failed to act)
                        modifier = 0;
                        break;
                }

                // Display speed change
                if (modifier != 0)
                {
                    string changeText = modifier > 0 ? $"+{modifier}" : modifier.ToString();
                    string actionText = entity.LastAction.ToString();
                    Log($"{entity.Name}'s speed {changeText} from {actionText}");
                }

                // A revive this round slows them down next round, on top of the action change
                if (_pendingRevivePenalties.TryGetValue(entity, out int revivePenalty))
                {
                    modifier -= revivePenalty;
                    Log($"{entity.Name}'s speed -{revivePenalty} from being revived");
                }

                entity.SpeedModifier = modifier;
            }

            _pendingRevivePenalties.Clear();
        }

        /// <summary>
        /// End the current round: next round's speed changes and the Iron Will cleanse. Effects
        /// and cooldowns are applied and count down at the end of each owner's turn (FinishTurn).
        /// </summary>
        private void EndRound()
        {
            Log("\n--- End of Round ---");

            // Fiery calms a little after a round nobody hit her
            foreach (var fiery in _party.OfType<CompanionMage>().Where(f => f.IsAlive()))
            {
                if (!fiery.HitThisRound)
                {
                    ChangeAnger(fiery, -CompanionMage.CalmPerQuietRound, "a quiet round");
                }
                fiery.HitThisRound = false;
            }

            // Reset speed modifiers from previous round before calculating new ones
            foreach (var entity in _allCombatants)
            {
                if (entity.IsAlive())
                {
                    entity.ResetSpeedModifier();
                }
            }

            // Calculate speed modifiers for next round based on actions taken
            CalculateSpeedModifiers();

            // Effects and cooldowns count down on each owner's own turns now (FinishTurn,
            // fixed 2026-11-25), not here
            RunAndReport(() =>
            {
                // Check for Iron Will passive ability cleanse (before next round)
                if (_player.IsAlive() && _player.SelectedAbility is IronWillAbility ironWill)
                {
                    // Check if player has any negative effects to cleanse
                    if (_player.ActiveEffects.Any(e =>
                        e.Type == EffectType.Debuff ||
                        e.Type == EffectType.DamageOverTime ||
                        e.Type == EffectType.CrowdControl))
                    {
                        ironWill.GainTriggerExperience(); // Every round with a debuff, cleansed or not
                        bool cleansed = ironWill.TryCleanseEffects(_player, _rngManager);
                        if (cleansed)
                        {
                            Log($"\n{_player.Name}'s Iron Will activated! All negative effects cleansed!");
                        }
                    }
                }
            });
        }

        // ------------------------------------------------------------------
        // Computer-controlled decisions - CombatAI (combat_ai.cs, moved there 2026-12-02)
        // ------------------------------------------------------------------

        /// <summary>
        /// A random pick from the candidates for this chooser (an enemy picking from the party,
        /// or a companion picking from the enemies - front row counted twice) - see
        /// CombatAI.PickRandomTarget. Internal (not private) so tests can check the 2:1 split.
        /// </summary>
        internal Entity PickRandomTarget(Entity chooser, List<Entity> candidates) => _ai.PickRandomTarget(chooser, candidates);

        /// <summary>The party member or enemy that last hit this combatant this fight (null if none).</summary>
        internal Entity GetLastAttacker(Entity combatant)
        {
            return combatant != null && _lastAttackerOf.TryGetValue(combatant, out var attacker) ? attacker : null;
        }

        /// <summary>The damage this combatant has dealt this fight with attacks.</summary>
        internal int GetDamageDealt(Entity combatant)
        {
            return combatant != null && _damageDealtBy.TryGetValue(combatant, out int dealt) ? dealt : 0;
        }

        // ------------------------------------------------------------------
        // Resolving actions
        // ------------------------------------------------------------------

        /// <summary>
        /// Resolve an action and report every change it caused (damage, healing, effects,
        /// defeats, revives) as combat events.
        /// </summary>
        private void RunAction(CombatAction action)
        {
            RunAndReport(() => ProcessAction(action));
        }

        /// <summary>
        /// Do something that can change health or effects (an action, an effect tick), report
        /// every change as combat events, then let reacting bosses respond to those events.
        /// </summary>
        private void RunAndReport(Action work)
        {
            bool wasCollecting = _collectingReactions;
            _collectingReactions = true;

            var before = TakeSnapshot();
            work();
            ReportChanges(before);
            JoinSpawnsOfTheBeaten(before);

            _collectingReactions = wasCollecting;
            if (!wasCollecting)
            {
                DispatchReactions();
            }
        }

        /// <summary>
        /// Enemies beaten by what just happened that bring others in (the Big Slime splits into
        /// two Slimes - EnemyBase.GetSpawnsOnDefeat). Once per enemy; a fled enemy doesn't. They
        /// join like any summon: refused past the 8-enemy cap, acting from the next round.
        /// </summary>
        private void JoinSpawnsOfTheBeaten(Dictionary<Entity, EntitySnapshot> before)
        {
            foreach (var pair in before)
            {
                if (!pair.Value.Alive || !(pair.Key is Enemy beaten) || beaten.IsAlive()
                    || HasFled(beaten) || beaten.SpawnedOnDefeat)
                {
                    continue;
                }

                beaten.SpawnedOnDefeat = true;
                var spawns = beaten.GetSpawnsOnDefeat();
                if (spawns == null || spawns.Count == 0) continue;

                Log($"{beaten.Name} splits apart!");
                foreach (var spawn in spawns)
                {
                    AddEnemyToFight(spawn, null);
                }
            }
        }

        /// <summary>
        /// Hand the collected events to every living boss still in the fight whose mechanic
        /// implements IReactiveMechanic. What the reactions change is reported as new events,
        /// which go round again - at most MaxReactionPasses times.
        /// </summary>
        private void DispatchReactions()
        {
            for (int pass = 0; pass < MaxReactionPasses && _pendingReactions.Count > 0; pass++)
            {
                var events = new List<CombatEvent>(_pendingReactions);
                _pendingReactions.Clear();

                if (!_combatActive) break;

                var reactors = _enemies
                    .OfType<BossEnemy>()
                    .Where(boss => boss.Mechanic is IReactiveMechanic)
                    .ToList();
                if (reactors.Count == 0) break;

                _collectingReactions = true;
                var before = TakeSnapshot();

                foreach (var combatEvent in events)
                {
                    foreach (var boss in reactors)
                    {
                        if (IsOutOfFight(boss)) continue;

                        ((IReactiveMechanic)boss.Mechanic).OnCombatEvent(boss, combatEvent, BuildBossContext(boss));
                    }
                }

                ReportChanges(before);
                _collectingReactions = false;
            }

            _pendingReactions.Clear();
        }

        /// <summary>
        /// Process a combat action
        /// </summary>
        private void ProcessAction(CombatAction action)
        {
            switch (action.Type)
            {
                case ActionType.Attack:
                    ProcessAttack(action);
                    if (!IsEndOfRoundTurn)
                    {
                        ProcessJoinedAttacks(action);
                    }

                    // Chance: after each attack, a 20% chance he switches form for next time
                    // (only once his human form is unlocked - no roll before that)
                    if (action.Actor is CompanionChance chance && chance.RollFormSwitch(_rngManager))
                    {
                        Log(chance.Form == ChanceForm.Human
                            ? $"{chance.Name} shifts back into his human form!"
                            : $"{chance.Name} shifts into a black cat!");
                        Raise(new CombatEvent { Type = CombatEventType.FormChanged, Actor = chance });
                    }
                    break;
                case ActionType.InflictEffect:
                    ProcessInflict(action);
                    break;
                case ActionType.Summon:
                    ProcessSummon(action);
                    break;
                case ActionType.UseAbility:
                    ProcessAbility(action);
                    break;
                case ActionType.UseItem:
                    ProcessItem(action);
                    break;
                case ActionType.CastSpell:
                    ProcessCastSpell(action);
                    break;
                case ActionType.Defend:
                    ProcessDefend(action);
                    break;
                case ActionType.Flee:
                    ProcessFlee(action);
                    break;
                case ActionType.Reposition:
                    ProcessReposition(action);
                    break;
                case ActionType.Surrender:
                    // No roll - the fight ends at once (CheckForCombatEnd)
                    action.Actor.LastAction = SpeedActionKind.None;
                    _partySurrendered = true;
                    Log($"\n{action.Actor.Name} surrenders - the party gives up the fight.");
                    break;
                case ActionType.None:
                    // No offensive action this turn (e.g. a boss holding a grapple) -
                    // any narration was already logged by whatever decided this action.
                    action.Actor.LastAction = SpeedActionKind.None;
                    break;
            }
        }

        /// <summary>
        /// Process an attack - the same rules for every attacker and target (DamageCalculator
        /// .CalculateAttack): hit roll, damage, crit, the target's defense, then defending and
        /// the Evasion ability.
        /// </summary>
        /// <summary>
        /// The player's passive earns XP when its trigger comes up on an attack - every chance,
        /// hit or miss (decided 2026-11-19): Evasion when the player is attacked, Executioner on
        /// each player attack, a weapon mastery on each player attack with its family's weapon,
        /// Precision Training and Rallying Cry on every party attack.
        /// </summary>
        private void GiveAttackTriggerXP(Entity attacker, Entity target)
        {
            var ability = _player.SelectedAbility;
            if (ability == null) return;

            switch (ability)
            {
                case EvasionAbility when target == _player:
                case ExecutionerAbility when attacker == _player:
                case PrecisionTrainingAbility when IsPartyMember(attacker):
                case RallyingCryAbility when IsPartyMember(attacker):
                    ability.GainTriggerExperience();
                    break;
                case Abilities.WeaponMasteries.WeaponMasteryAbility mastery
                    when attacker == _player && mastery.GivesAttackBonuses && mastery.IsWieldingCorrectWeapon(_player):
                    ability.GainTriggerExperience();
                    break;
            }
        }

        private void ProcessAttack(CombatAction action)
        {
            var attacker = action.Actor;
            var target = action.Target;

            // Track action for speed modifier calculation
            attacker.LastAction = SpeedActionKind.Attack;

            if (target == null || IsOutOfFight(target))
            {
                Log($"\n{attacker.Name} has no one to attack!");
                return;
            }

            Log($"\n{attacker.Name} attacks {target.Name}!");
            GiveAttackTriggerXP(attacker, target);

            if (attacker == _player && _player.EquippedWeapon == null)
            {
                Log("(Fighting unarmed - find a weapon!)");
            }

            // Defending halves every hit until the defender's next turn - done inside the
            // damage calculation, so for a party member it counts towards the 75% cap together
            // with armor and Defense Boost
            bool isDefending = IsDefending(target);

            // Rows (decided 2026-11-23): -10 hit on anyone behind their front row (a boss's
            // attacks ignore it), and a melee attack from behind the front row does less damage
            int hitModifier = !Formation.IgnoresRows(attacker) && IsBehindTheFrontRow(target)
                ? -Formation.BackRowHitPenalty
                : 0;
            double rowDamageMultiplier = IsPartyMember(attacker) && IsBehindTheFrontRow(attacker)
                ? Formation.BackRowDamageMultiplier(attacker)
                : 1.0;

            DamageResult result = _damageCalculator.CalculateAttack(attacker, target, _player, action.IgnoresDefense, isDefending, hitModifier);

            // Second Chance (the player's passive, 2026-12-04): a missed player attack may be
            // rolled again, once. It earns XP on every miss, rerolled or not.
            if (result.Missed && attacker == _player && _player.SelectedAbility is SecondChanceAbility secondChance)
            {
                secondChance.GainTriggerExperience();
                if (secondChance.RollReroll(_rngManager))
                {
                    Log("Second Chance! The swing comes round again...");
                    result = _damageCalculator.CalculateAttack(attacker, target, _player, action.IgnoresDefense, isDefending, hitModifier);
                }
            }

            if (result.Missed)
            {
                Log("The attack missed!");
                Raise(CombatEventType.AttackMissed, attacker, target);
                return;
            }

            GiveHitTriggerXP(attacker, target, isDefending);
            GiveGearXP(attacker, target);

            if (isDefending)
            {
                Log($"{target.Name}'s defensive stance softens the blow!");
            }

            // Evasion (the player's passive ability) - only when not defending
            if (target == _player && !isDefending && _player.SelectedAbility is EvasionAbility evasion)
            {
                if (evasion.ShouldEvade(_rngManager, isDefending))
                {
                    Log($"{_player.Name} evaded the attack! No damage taken!");
                    Raise(CombatEventType.AttackEvaded, attacker, target);
                    return;
                }
            }

            // Boss mechanics (e.g. a charge/stoop attack) can boost the damage of this
            // specific hit. A flat multiplier commutes with the defense and Defend reduction
            // already applied, so applying it here (after) is equivalent to applying it before.
            // The fraction rounds by chance.
            // The back-row melee cut works the same way (after defense, rounded by chance)
            double damageMultiplier = action.DamageMultiplier * rowDamageMultiplier;
            if (damageMultiplier != 1.0)
            {
                result.FinalDamage = _rngManager.RoundByChance(result.FinalDamage * damageMultiplier);
            }
            if (rowDamageMultiplier != 1.0)
            {
                Log($"(A melee hit from the back row - {(int)Math.Round((1 - rowDamageMultiplier) * 100)}% less damage)");
            }

            // Risk's armor: a chance a weapon or other non-magical hit lands but does no damage
            // (doubled while defending). Only the damage is stopped - a status effect the attack
            // carries still applies. Magic attacks go through as normal.
            if (target is CompanionRisk risk && !action.IsMagical && risk.RollNoDamage(_rngManager, isDefending))
            {
                Log($"The hit glances off {risk.Name}'s armor! No damage taken!");
                Raise(CombatEventType.AttackBlocked, attacker, target);

                if (action.AppliesEffect != null)
                {
                    target.AddEffect(action.AppliesEffect);
                }
                return;
            }

            if (result.IsCritical)
            {
                Log("CRITICAL HIT!");
            }

            if (result.DamageReduced > 0)
            {
                // Includes the defensive stance when the target is defending
                Log(isDefending
                    ? $"{target.Name} blocked {result.DamageReduced} damage!"
                    : target is Enemy
                        ? $"Defense blocked {result.DamageReduced} damage!"
                        : $"Armor blocked {result.DamageReduced} damage!");
            }

            // A raised shield (the Librarian-Monk) halves the hit, rounded down, and takes the
            // rest out of its own health - it breaks at 0. After defense, Defend and multipliers.
            var shield = target.GetEffect<ShieldEffect>();
            if (shield != null && result.FinalDamage > 0)
            {
                int blocked = shield.Absorb(result.FinalDamage);
                if (blocked > 0)
                {
                    result.FinalDamage -= blocked;
                    Log($"{target.Name}'s shield blocked {blocked} damage!");
                    Raise(new CombatEvent
                    {
                        Type = CombatEventType.ShieldBlocked,
                        Actor = attacker,
                        Target = target,
                        Amount = blocked
                    });
                }

                if (shield.IsBroken)
                {
                    target.ActiveEffects.Remove(shield);
                    Log($"{target.Name}'s shield shatters!");
                }
            }

            // A boss whose hide changes each hit (Skarn's Thick Hide), after the shield
            result.FinalDamage = ApplyDamageTakenMechanic(target, result.FinalDamage);

            Raise(new CombatEvent
            {
                Type = CombatEventType.AttackLanded,
                Actor = attacker,
                Target = target,
                Amount = result.FinalDamage,
                IsCritical = result.IsCritical
            });

            if (result.FinalDamage > 0)
            {
                target.TakeDamage(result.FinalDamage);
                Log($"{target.Name} took {result.FinalDamage} damage!");

                // Lifesteal (the player's passive, 2026-12-04): heal a share of the damage dealt,
                // through the one heal path (Hellfire blocks it)
                if (attacker == _player && _player.SelectedAbility is LifestealAbility lifesteal && _player.IsAlive())
                {
                    int healed = _player.Heal(lifesteal.GetHealFor(result.FinalDamage));
                    if (healed > 0)
                    {
                        Log($"{_player.Name} drains {healed} HP!");
                    }
                }

                // The weapon's enchant (Phase 8 step 3) - weapon attacks only
                ApplyWeaponEnchant(attacker, target, result.FinalDamage);

                // For the "last attacker" and "biggest threat" targeting - both sides (enemies
                // and, since 2026-12-02, auto companions)
                if (IsPartyMember(attacker) != IsPartyMember(target))
                {
                    _lastAttackerOf[target] = attacker;
                    _damageDealtBy[attacker] = (_damageDealtBy.TryGetValue(attacker, out int dealt) ? dealt : 0) + result.FinalDamage;
                }

                // Some attacks also inflict a status effect on a successful hit (e.g. a grapple's slow)
                if (action.AppliesEffect != null)
                {
                    target.AddEffect(action.AppliesEffect);
                }
            }
            else if (action.AppliesEffect != null && action.EffectEvenWithoutDamage)
            {
                // A hit that did no damage still lands its effect for some attackers (the Demon Prince)
                target.AddEffect(action.AppliesEffect);
            }

            TryRiposte(attacker, target, isDefending);
        }

        /// <summary>
        /// The player's passive earns XP when a hit lands (decided 2026-11-19 - every chance):
        /// Lifesteal on each player hit, Bulwark on each hit on the party, Riposte on each hit
        /// the player takes while defending.
        /// </summary>
        private void GiveHitTriggerXP(Entity attacker, Entity target, bool targetDefending)
        {
            var ability = _player.SelectedAbility;
            switch (ability)
            {
                case LifestealAbility when attacker == _player:
                case BulwarkAbility when IsPartyMember(target):
                case RiposteAbility when target == _player && targetDefending:
                    ability.GainTriggerExperience();
                    break;
            }
        }

        /// <summary>
        /// Gear XP (decided 2026-12-04): when a hit lands, the attacker's weapon and the target's
        /// armor earn XP - any party member's, the player's or a companion's. A chicken's gear does
        /// nothing, so it earns nothing.
        /// </summary>
        private void GiveGearXP(Entity attacker, Entity target)
        {
            // Gear that does nothing (cat-form Chance) earns nothing either
            if (IsPartyMember(attacker) && !attacker.HasEffect<PolymorphEffect>()
                && !(attacker is CompanionBase idleGear && !idleGear.GearWorks))
            {
                var weapon = attacker switch
                {
                    Player player => player.EquippedWeapon,
                    NPCBase companion => companion.EquippedWeapon,
                    _ => null
                };
                weapon?.GainExperience(Progression.LevelingSystem.WeaponXPPerHit);
            }

            if (IsPartyMember(target) && !target.HasEffect<PolymorphEffect>()
                && !(target is CompanionBase idleArmor && !idleArmor.GearWorks))
            {
                var armor = target switch
                {
                    Player player => player.EquippedArmor,
                    NPCBase companion => companion.EquippedArmor,
                    _ => null
                };
                armor?.GainExperience(Progression.LevelingSystem.ArmorXPPerHitTaken);
            }
        }

        /// <summary>
        /// Riposte (the player's passive, 2026-12-04): hit while defending, the player may counter
        /// straight away with a normal attack on the attacker. The counter isn't a turn - the
        /// player keeps defending, and their speed next round isn't changed by it. Never against
        /// their own side (a possessed ally).
        /// </summary>
        private void TryRiposte(Entity attacker, Entity target, bool targetWasDefending)
        {
            if (target != _player || !targetWasDefending || IsPartyMember(attacker)) return;
            if (_player.SelectedAbility is not RiposteAbility riposte) return;
            if (IsOutOfFight(_player) || IsOutOfFight(attacker) || !riposte.RollCounter(_rngManager)) return;

            Log($"\n{_player.Name} ripostes!");
            var lastAction = _player.LastAction;
            ProcessAttack(CombatAction.Attack(_player, attacker));
            _player.LastAction = lastAction;
        }

        /// <summary>
        /// After an enemy attacks on its own turn, bosses that join their partner's attacks
        /// (IAttackPartnerMechanic - the Cyclops Brothers) attack the same target straight
        /// after. Joining isn't a turn: the joiner's Defend stays up, his own slot still comes,
        /// and his last action is put back so his speed next round isn't changed by it. No
        /// joined attack if the first one already took the target down (my default).
        /// </summary>
        private void ProcessJoinedAttacks(CombatAction action)
        {
            var attacker = action.Actor;
            var target = action.Target;
            if (attacker is not Enemy || IsPartyMember(attacker)) return;

            var partners = GetActiveEnemies()
                .OfType<BossEnemy>()
                .Where(boss => boss != attacker && boss.Mechanic is IAttackPartnerMechanic)
                .ToList();

            foreach (var partner in partners)
            {
                if (IsOutOfFight(partner)) continue;
                if (target == null || IsOutOfFight(target)) return;
                if (!((IAttackPartnerMechanic)partner.Mechanic).JoinsAttack(partner, attacker, target)) continue;

                Log($"\n{partner.Name} joins {attacker.Name}'s attack!");
                Raise(CombatEventType.AttackJoined, partner, target);

                var lastAction = partner.LastAction;
                ProcessAttack(CombatAction.Attack(partner, target));
                partner.LastAction = lastAction;
            }
        }

        /// <summary>
        /// An enemy puts an effect on a target with no attack roll (e.g. the Princess's "force
        /// a skip"). Any narration comes from whatever decided the action. Counts like an
        /// ability for next round's speed.
        /// </summary>
        private void ProcessInflict(CombatAction action)
        {
            action.Actor.LastAction = SpeedActionKind.UseAbility;

            var target = action.Target;
            if (action.AppliesEffect == null || target == null || IsOutOfFight(target))
            {
                Log($"\n{action.Actor.Name} has no one to target!");
                return;
            }

            target.AddEffect(action.AppliesEffect);
        }

        /// <summary>
        /// An enemy calls new enemies into the fight (e.g. the Princess's castle guards). They
        /// act from the next round. Counts like an ability for next round's speed.
        /// </summary>
        private void ProcessSummon(CombatAction action)
        {
            action.Actor.LastAction = SpeedActionKind.UseAbility;

            int joined = 0;
            foreach (var enemy in action.SummonedEnemies ?? new List<Enemy>())
            {
                if (AddEnemyToFight(enemy, action.Actor)) joined++;
            }

            if (joined == 0)
            {
                Log($"\nNo one answers {action.Actor.Name}'s call.");
            }
        }

        /// <summary>
        /// Process an ability action
        /// </summary>
        private void ProcessAbility(CombatAction action)
        {
            // Track action for speed modifier calculation
            action.Actor.LastAction = SpeedActionKind.UseAbility;

            if (action.Ability == null)
            {
                Log("Error: No ability provided!");
                return;
            }

            if (action.Ability is SpecialShotAbility specialShot)
            {
                ProcessSpecialShot(action, specialShot);
                return;
            }

            if (action.Ability is Abilities.PlayerAbilities.GamblersStrikeAbility gamble)
            {
                ProcessGamblersStrike(action, gamble);
                return;
            }

            var target = action.Target ?? action.Actor;
            bool wholeParty = action.Ability.TargetType == AbilityTarget.AllAllies;
            Log(wholeParty
                ? $"\n{action.Actor.Name} uses {action.Ability.Name} on the whole party!"
                : target == action.Actor
                    ? $"\n{action.Actor.Name} uses {action.Ability.Name}!"
                    : $"\n{action.Actor.Name} uses {action.Ability.Name} on {target.Name}!");

            Raise(new CombatEvent
            {
                Type = CombatEventType.AbilityUsed,
                Actor = action.Actor,
                Target = target,
                Ability = action.Ability
            });

            if (wholeParty)
            {
                action.Ability.ExecuteOnGroup(action.Actor, GetAllies(action.Actor), _rngManager);
            }
            else
            {
                action.Ability.Execute(action.Actor, target, _rngManager);
            }
        }

        // ----- Weapon enchants (Phase 8 step 3, built 2026-12-15 - Items.Enchanting) -----

        /// <summary>
        /// Whether weapon enchants are at their stronger numbers (the apprentice's 4th step done).
        /// Set by the GameManager; null is false. Passed on to the DamageCalculator (Keen, True).
        /// </summary>
        public Func<bool> EnchantsEmpoweredSource
        {
            get => _damageCalculator.EnchantsEmpoweredSource;
            set => _damageCalculator.EnchantsEmpoweredSource = value;
        }

        /// <summary>
        /// A weapon hit that did damage: its enchant's on-hit effect. Flame, Frost and Venom roll
        /// to burn, slow or poison a target still standing (the same effects as Fireball, Frost
        /// Lance and Poison Cloud, at the attacker's level); Vampiric heals the attacker a share of
        /// the damage (through the one heal path - Hellfire blocks it; it adds to Lifesteal); Storm
        /// rolls to also hit one other standing enemy - a full attack roll of its own, which can
        /// miss, with no enchant of its own (no chain). Keen and True work in the DamageCalculator.
        /// No random numbers are used without an enchant, so seeded fights don't shift.
        /// </summary>
        private void ApplyWeaponEnchant(Entity attacker, Entity target, int damageDealt)
        {
            var enchant = Items.Enchanting.GetActiveEnchant(attacker);
            if (enchant == Items.WeaponEnchant.None || !attacker.IsAlive()) return;

            int strength = Items.Enchanting.GetStrength(enchant, _damageCalculator.EnchantsEmpowered);
            bool Rolls() => _rngManager.Roll(1, 100) <= strength;

            switch (enchant)
            {
                case Items.WeaponEnchant.Flame when target.IsAlive() && Rolls():
                    target.AddEffect(new BurnEffect(Magic.SpellEffects.EffectTurns, Magic.SpellEffects.BurnPotency(attacker.Level)));
                    Log($"{attacker.Name}'s weapon sets {target.Name} burning!");
                    break;

                case Items.WeaponEnchant.Frost when target.IsAlive() && Rolls():
                    target.AddEffect(new Abilities.EnemyAbilities.SlowedEffect(Magic.SpellEffects.EffectTurns, Magic.SpellEffects.FrostLanceSlow));
                    Log($"{attacker.Name}'s weapon chills {target.Name}!");
                    break;

                case Items.WeaponEnchant.Venom when target.IsAlive() && Rolls():
                    var (minPoison, maxPoison, poisonTurns) = Abilities.EnemyAbilities.PoisonAttack.GetPoisonStatsForLevel(attacker.Level);
                    target.AddEffect(new Abilities.EnemyAbilities.PoisonedEffect(poisonTurns, minPoison, maxPoison));
                    Log($"{attacker.Name}'s weapon poisons {target.Name}!");
                    break;

                case Items.WeaponEnchant.Vampiric:
                    int healed = attacker.Heal(_rngManager.RoundByChance(damageDealt * strength / 100.0));
                    if (healed > 0)
                    {
                        Log($"{attacker.Name}'s weapon drains {healed} HP!");
                    }
                    break;

                case Items.WeaponEnchant.Storm when Rolls():
                    var others = GetOpponents(attacker).Where(other => other != target).ToList();
                    if (others.Count == 0) break;
                    var second = others[_rngManager.Roll(0, others.Count - 1)];
                    var extra = _damageCalculator.CalculateAttack(attacker, second, _player, targetDefending: _defendingEntities.Contains(second));
                    if (extra.Missed)
                    {
                        Log($"Lightning arcs toward {second.Name} - but misses!");
                        Raise(CombatEventType.AttackMissed, attacker, second);
                        break;
                    }
                    Raise(new CombatEvent { Type = CombatEventType.AttackLanded, Actor = attacker, Target = second, Amount = extra.FinalDamage, IsCritical = extra.IsCritical });
                    if (extra.FinalDamage > 0)
                    {
                        second.TakeDamage(extra.FinalDamage);
                        Log($"Lightning arcs to {second.Name} for {extra.FinalDamage} damage!");
                    }
                    break;
            }
        }

        // ----- Spells (Phase 6, built 2026-12-04 - spell_list.md) -----

        /// <summary>The caster's spellbook - the player's, or a casting companion's (Fiery - Phase 7),
        /// or null for someone who can't cast.</summary>
        public Magic.SpellBook GetSpellBook(Entity caster) => caster switch
        {
            Player player => player.Spells,
            CompanionBase companion => companion.Spells,
            _ => null
        };

        /// <summary>
        /// What a spell costs in this fight (one line per component, with this save's amounts).
        /// Empty for Mage Blast, and in the army camp's waves, where spells are free.
        /// </summary>
        public IReadOnlyList<Magic.SpellCostLine> GetSpellCost(Magic.SpellId spell)
        {
            if (_rules.ComponentsAreFree || _player == null) return new List<Magic.SpellCostLine>();
            return _player.SpellCosts.GetCost(spell);
        }

        /// <summary>
        /// The components the player could spend on a spell's "any X" 4th slot right now (enough
        /// of them left after the spell's own components) - for the pick prompt. Empty when the
        /// spell has no 4th slot or spells are free.
        /// </summary>
        public List<Items.SpellComponentType> GetSpellGroupOptions(Magic.SpellId spell)
        {
            var cost = GetSpellCost(spell);
            var groupLine = cost.FirstOrDefault(line => line.Group.HasValue);
            if (groupLine == null) return new List<Items.SpellComponentType>();

            var reserved = ReservedForFixedComponents(cost);
            var pouch = _player.Inventory.Pouch;
            return Items.SpellComponent.GetGroupTypes(groupLine.Group.Value)
                .Where(type => pouch.GetCount(type) - reserved.GetValueOrDefault(type) >= groupLine.Amount)
                .ToList();
        }

        /// <summary>
        /// What's missing to cast a spell, one line each ("2 Rubeetles (have 1)") - empty when it
        /// can be paid. For greying the spell out in the menu.
        /// </summary>
        public List<string> GetMissingComponents(Magic.SpellId spell, Items.SpellComponentType? groupPick = null)
        {
            TryPlanSpellPayment(spell, groupPick, out _, out var missing);
            return missing;
        }

        /// <summary>
        /// True when the caster can cast this spell now: they know it, it's off cooldown and the
        /// components are there (or free). The reason says why not. (The target is checked when
        /// the action is submitted.)
        /// </summary>
        public bool CanCastSpell(Entity caster, Magic.SpellId spell, out string reason)
        {
            reason = null;
            var book = GetSpellBook(caster);
            var definition = Magic.Spells.Get(spell);
            if (book == null)
            {
                reason = $"{caster?.Name ?? "They"} can't cast spells.";
                return false;
            }
            if (!book.Knows(spell))
            {
                reason = $"{caster.Name} doesn't know {definition.Name}.";
                return false;
            }
            if (book.IsOnCooldown(spell))
            {
                int left = book.GetCooldown(spell);
                reason = $"{definition.Name} is on cooldown ({left} more round{(left == 1 ? "" : "s")}).";
                return false;
            }
            if (!TryPlanSpellPayment(spell, null, out _, out var missing))
            {
                reason = $"Not enough components for {definition.Name} - missing {string.Join(", ", missing)}.";
                return false;
            }
            return true;
        }

        private static Dictionary<Items.SpellComponentType, int> ReservedForFixedComponents(IReadOnlyList<Magic.SpellCostLine> cost)
        {
            var reserved = new Dictionary<Items.SpellComponentType, int>();
            foreach (var line in cost.Where(line => line.Component.HasValue))
            {
                reserved[line.Component.Value] = reserved.GetValueOrDefault(line.Component.Value) + line.Amount;
            }
            return reserved;
        }

        /// <summary>
        /// Work out what a cast would take from the pouch: the spell's own components, then the
        /// 4th slot from groupPick (or, with none, the group's component the party has most of -
        /// what auto does). False with what's missing when the pouch can't pay. Always true when
        /// spells are free.
        /// </summary>
        private bool TryPlanSpellPayment(Magic.SpellId spell, Items.SpellComponentType? groupPick,
            out Dictionary<Items.SpellComponentType, int> payment, out List<string> missing)
        {
            missing = new List<string>();
            var cost = GetSpellCost(spell);
            payment = ReservedForFixedComponents(cost);
            if (cost.Count == 0) return true;

            var pouch = _player.Inventory.Pouch;
            foreach (var line in cost.Where(line => line.Component.HasValue))
            {
                int have = pouch.GetCount(line.Component.Value);
                int need = payment[line.Component.Value];
                if (have < need)
                {
                    missing.Add($"{line.Label} (have {have})");
                }
            }

            var groupLine = cost.FirstOrDefault(line => line.Group.HasValue);
            if (groupLine != null)
            {
                var group = groupLine.Group.Value;
                var reserved = new Dictionary<Items.SpellComponentType, int>(payment);
                int Left(Items.SpellComponentType type) => pouch.GetCount(type) - reserved.GetValueOrDefault(type);

                Items.SpellComponentType? chosen = null;
                if (groupPick.HasValue)
                {
                    if (Items.SpellComponent.GetGroup(groupPick.Value) != group)
                    {
                        missing.Add($"{Items.SpellComponent.GetName(groupPick.Value)} isn't one of the {group.ToString().ToLowerInvariant()}");
                    }
                    else if (Left(groupPick.Value) >= groupLine.Amount)
                    {
                        chosen = groupPick.Value;
                    }
                    else
                    {
                        missing.Add($"{groupLine.Amount} {Items.SpellComponent.GetName(groupPick.Value)} (have {Math.Max(0, Left(groupPick.Value))})");
                    }
                }
                else
                {
                    var best = Items.SpellComponent.GetGroupTypes(group).OrderByDescending(Left).First();
                    if (Left(best) >= groupLine.Amount)
                    {
                        chosen = best;
                    }
                    else
                    {
                        missing.Add($"{groupLine.Label} (have {Math.Max(0, Left(best))} of one kind)");
                    }
                }

                if (chosen.HasValue)
                {
                    payment[chosen.Value] = payment.GetValueOrDefault(chosen.Value) + groupLine.Amount;
                }
            }

            return missing.Count == 0;
        }

        /// <summary>Check a CastSpell action (and fill in an obvious target).</summary>
        private bool ValidateSpell(CombatAction action, out string reason)
        {
            if (action.Spell == null)
            {
                reason = "Choose a spell to cast.";
                return false;
            }
            if (!CanCastSpell(action.Actor, action.Spell.Value, out reason))
            {
                return false;
            }

            var spell = Magic.Spells.Get(action.Spell.Value);
            var targets = GetValidTargets(action.Actor, ActionType.CastSpell, spell: spell.Id);
            if (action.Target == null)
            {
                action.Target = spell.Target switch
                {
                    Magic.SpellTarget.SingleAlly or Magic.SpellTarget.AllAllies => action.Actor,
                    Magic.SpellTarget.AllEnemies => targets.FirstOrDefault(),
                    _ => null
                };
            }
            if (!targets.Contains(action.Target))
            {
                reason = spell.Target == Magic.SpellTarget.FallenAlly
                    ? $"Choose a fallen party member for {spell.Name}."
                    : $"Choose a valid target for {spell.Name}.";
                return false;
            }
            if (!TryPlanSpellPayment(spell.Id, action.GroupPick, out _, out var missing))
            {
                reason = $"Not enough components for {spell.Name} - missing {string.Join(", ", missing)}.";
                return false;
            }
            return true;
        }

        /// <summary>
        /// Cast a spell (checked by ValidateSpell): spend its components - even if it then misses
        /// (decided 2026-11-20) - start its cooldown, then its effect. Counts like an ability for
        /// next round's speed.
        /// </summary>
        private void ProcessCastSpell(CombatAction action)
        {
            var caster = action.Actor;
            caster.LastAction = SpeedActionKind.UseAbility;
            var spell = Magic.Spells.Get(action.Spell.Value);
            var target = action.Target;

            Log(spell.Target switch
            {
                Magic.SpellTarget.AllEnemies => $"\n{caster.Name} casts {spell.Name} on every enemy!",
                Magic.SpellTarget.AllAllies => $"\n{caster.Name} casts {spell.Name} on the whole party!",
                _ => target == null || target == caster
                    ? $"\n{caster.Name} casts {spell.Name}!"
                    : $"\n{caster.Name} casts {spell.Name} on {target.Name}!"
            });

            if (TryPlanSpellPayment(spell.Id, action.GroupPick, out var payment, out _) && payment.Count > 0)
            {
                var pouch = _player.Inventory.Pouch;
                foreach (var pair in payment)
                {
                    pouch.Remove(pair.Key, pair.Value);
                }
                Log($"(Spent {string.Join(", ", payment.Select(pair => $"{pair.Value} {Items.SpellComponent.GetName(pair.Key)}"))})");
            }

            GetSpellBook(caster)?.StartCooldown(spell.Id);

            // The Arcane Mastery earns its XP from the player's spells cast holding a staff or
            // wand (Phase 6 step 3) - the other masteries earn theirs from attacks
            if (caster == _player
                && _player.SelectedAbility is Abilities.WeaponMasteries.WeaponMasteryAbility arcane
                && !arcane.GivesAttackBonuses && arcane.IsWieldingCorrectWeapon(_player))
            {
                arcane.GainTriggerExperience();
            }

            Raise(new CombatEvent
            {
                Type = CombatEventType.SpellCast,
                Actor = caster,
                Target = target,
                Spell = spell.Id
            });

            // Fiery's wild magic: a different spell may come out (paid with the chosen one's components)
            if (caster is CompanionMage fiery && TryWildMagic(fiery, action, spell))
            {
                return;
            }

            // Fluke outside his luck spells: a 50/50 fizzle or backfire (components already spent)
            if (caster is CompanionFluke fluke && !CompanionFluke.CastsCleanly(spell))
            {
                FumbleSpell(fluke, spell);
                return;
            }

            CastSpellEffect(action, spell);
        }

        /// <summary>
        /// Fluke casting a spell that isn't a luck spell or Mage Blast (decided 2026-11-19): half the
        /// time it fizzles - the turn and components are wasted - and half the time it backfires on
        /// him: a spell meant for enemies hits him, a heal or buff meant for the party goes to a
        /// random enemy (the same rules as Fiery's backfire, with him as the victim).
        /// </summary>
        private void FumbleSpell(CompanionFluke fluke, Magic.SpellDefinition spell)
        {
            bool fizzles = _rngManager.Roll(1, 100) <= CompanionFluke.FizzleChance;

            Log(fizzles
                ? $"{spell.Name} isn't one of {fluke.Name}'s spells - it fizzles out!"
                : $"{spell.Name} isn't one of {fluke.Name}'s spells - it backfires on him!");
            Raise(new CombatEvent { Type = CombatEventType.SpellFumbled, Actor = fluke, Target = fluke, Spell = spell.Id, Amount = fizzles ? 0 : 1 });

            if (!fizzles)
            {
                CastBackfire(fluke, spell, fluke);
            }
        }

        /// <summary>
        /// Fiery's wild magic (decided 2026-11-19, built 2026-12-14): with a chance of half her
        /// anger, a random other spell from the whole list comes out instead - the chosen one's
        /// components and cooldown are already spent. Above 75 anger, 1 in 4 wild spells backfires
        /// on the party. False when the spell comes out as chosen.
        /// </summary>
        private bool TryWildMagic(CompanionMage fiery, CombatAction action, Magic.SpellDefinition chosen)
        {
            if (fiery.WildMagicChance <= 0 || _rngManager.Roll(1, 100) > fiery.WildMagicChance)
            {
                return false;
            }

            // Any other spell on the list - Rekindle only when someone is down to bring back
            var pool = Magic.Spells.All
                .Where(spell => spell.Id != chosen.Id)
                .Where(spell => spell.Target != Magic.SpellTarget.FallenAlly || GetFallenAllies(fiery).Count > 0)
                .ToList();
            var wild = pool[_rngManager.Roll(0, pool.Count - 1)];

            bool backfire = fiery.CanBackfire && _rngManager.Roll(1, 100) <= CompanionMage.BackfireChance;

            Log(backfire
                ? $"Wild magic! {chosen.Name} twists into {wild.Name} - and it backfires on the party!"
                : $"Wild magic! {chosen.Name} twists into {wild.Name}!");
            Raise(new CombatEvent { Type = CombatEventType.WildMagic, Actor = fiery, Target = action.Target, Spell = wild.Id, Amount = backfire ? 1 : 0 });

            if (backfire)
            {
                var party = GetAllies(fiery);
                CastBackfire(fiery, wild, party.Count == 0 ? null : party[_rngManager.Roll(0, party.Count - 1)]);
            }
            else
            {
                var wildTarget = PickWildTarget(fiery, wild, action.Target);
                if (wildTarget == null && wild.Target != Magic.SpellTarget.AllEnemies && wild.Target != Magic.SpellTarget.AllAllies)
                {
                    Log($"{wild.Name} fizzles - there's no one for it.");
                    return true;
                }
                CastSpellEffect(CombatAction.CastSpell(fiery, wild.Id, wildTarget), wild);
            }
            return true;
        }

        /// <summary>
        /// Who a wild spell goes to: a spell for enemies keeps the chosen target if it's still a
        /// standing enemy (else a random one); a heal goes to the most wounded ally; another ally
        /// spell to a random ally; Rekindle to a random fallen ally.
        /// </summary>
        private Entity PickWildTarget(Entity caster, Magic.SpellDefinition wild, Entity chosenTarget)
        {
            switch (wild.Target)
            {
                case Magic.SpellTarget.SingleAlly:
                    var allies = GetAllies(caster);
                    if (allies.Count == 0) return null;
                    return wild.Id == Magic.SpellId.Mend ? CombatAI.MostWounded(allies) : allies[_rngManager.Roll(0, allies.Count - 1)];

                case Magic.SpellTarget.AllAllies:
                    return caster;

                case Magic.SpellTarget.FallenAlly:
                    var fallen = GetFallenAllies(caster);
                    return fallen.Count == 0 ? null : fallen[_rngManager.Roll(0, fallen.Count - 1)];

                default:
                    var opponents = GetOpponents(caster);
                    if (chosenTarget != null && opponents.Contains(chosenTarget)) return chosenTarget;
                    return opponents.Count == 0 ? null : opponents[_rngManager.Roll(0, opponents.Count - 1)];
            }
        }

        /// <summary>
        /// A spell that backfires - Fiery's wild spell above 75 anger, or Fluke's fumbled one: a
        /// spell meant for enemies hits the victim instead (an area spell hits just that one - my
        /// default); a heal or buff meant for the party goes to one random enemy instead; Rekindle
        /// fizzles.
        /// </summary>
        /// <param name="victim">Who takes a spell meant for enemies: a random standing party member
        /// for Fiery, Fluke himself for Fluke. Null - nobody.</param>
        private void CastBackfire(Entity caster, Magic.SpellDefinition wild, Entity victim)
        {
            var enemies = GetOpponents(caster);
            Entity enemy = enemies.Count == 0 ? null : enemies[_rngManager.Roll(0, enemies.Count - 1)];

            switch (wild.Id)
            {
                // Meant for enemies - the victim takes it
                case Magic.SpellId.MageBlast:
                case Magic.SpellId.Fireball:
                case Magic.SpellId.FrostLance:
                case Magic.SpellId.IllOmen:
                    if (victim != null) CastSpellEffect(CombatAction.CastSpell(caster, wild.Id, victim), wild);
                    break;

                case Magic.SpellId.ChainLightning:
                    if (victim != null) SpellHit(caster, victim, wild, Magic.SpellEffects.ChainLightningMultiplier);
                    break;

                case Magic.SpellId.PoisonCloud:
                    if (victim != null && SpellHit(caster, victim, wild, 0))
                    {
                        var (minPoison, maxPoison, poisonTurns) = Abilities.EnemyAbilities.PoisonAttack.GetPoisonStatsForLevel(caster.Level);
                        victim.AddEffect(new Abilities.EnemyAbilities.PoisonedEffect(poisonTurns, minPoison, maxPoison));
                    }
                    break;

                case Magic.SpellId.Doom:
                    if (victim != null && SpellHit(caster, victim, wild, 0))
                    {
                        victim.AddEffect(new Magic.DoomEffect(Magic.SpellEffects.DoomTurns));
                    }
                    break;

                // Meant for the party - one enemy gets it
                case Magic.SpellId.Mend:
                case Magic.SpellId.CombatElixir:
                case Magic.SpellId.Purify:
                    if (enemy != null) CastSpellEffect(CombatAction.CastSpell(caster, wild.Id, enemy), wild);
                    break;

                case Magic.SpellId.FortunesFavor:
                    enemy?.AddEffect(new Magic.FortunesFavorEffect(Magic.SpellEffects.EffectTurns,
                        Magic.SpellEffects.FortunesFavorHitBonus, Magic.SpellEffects.FortunesFavorCritBonus));
                    break;

                case Magic.SpellId.Rekindle:
                default:
                    Log($"{wild.Name} fizzles.");
                    break;
            }
        }

        /// <summary>
        /// The spell's effect (Phase 6 step 2, 2026-12-04 - spell_list.md; numbers in
        /// Magic.SpellEffects). Spells aimed at enemies roll to hit once per enemy (SpellHit);
        /// heals and buffs on allies always land.
        /// </summary>
        private void CastSpellEffect(CombatAction action, Magic.SpellDefinition spell)
        {
            var caster = action.Actor;
            var target = action.Target;

            switch (spell.Id)
            {
                // ----- Damage -----
                case Magic.SpellId.MageBlast:
                    SpellHit(caster, target, spell, Magic.SpellEffects.MageBlastMultiplier, canMiss: false, canCrit: false);
                    break;

                case Magic.SpellId.Fireball:
                    if (SpellHit(caster, target, spell, Magic.SpellEffects.FireballMultiplier)
                        && target.IsAlive() && _rngManager.Roll(1, 100) <= Magic.SpellEffects.FireballBurnChance)
                    {
                        target.AddEffect(new BurnEffect(Magic.SpellEffects.EffectTurns, Magic.SpellEffects.BurnPotency(caster.Level)));
                    }
                    break;

                case Magic.SpellId.FrostLance:
                    if (SpellHit(caster, target, spell, Magic.SpellEffects.FrostLanceMultiplier) && target.IsAlive())
                    {
                        target.AddEffect(new Abilities.EnemyAbilities.SlowedEffect(Magic.SpellEffects.EffectTurns, Magic.SpellEffects.FrostLanceSlow));
                    }
                    break;

                case Magic.SpellId.ChainLightning:
                    foreach (var struck in PickChainTargets(caster, target))
                    {
                        SpellHit(caster, struck, spell, Magic.SpellEffects.ChainLightningMultiplier);
                    }
                    break;

                case Magic.SpellId.PoisonCloud:
                    var (minPoison, maxPoison, poisonTurns) = Abilities.EnemyAbilities.PoisonAttack.GetPoisonStatsForLevel(caster.Level);
                    foreach (var enemy in GetOpponents(caster))
                    {
                        if (SpellHit(caster, enemy, spell, 0))
                        {
                            enemy.AddEffect(new Abilities.EnemyAbilities.PoisonedEffect(poisonTurns, minPoison, maxPoison));
                        }
                    }
                    break;

                // ----- Support -----
                case Magic.SpellId.Mend:
                    int healed = target.Heal(_rngManager.RoundByChance(target.MaxHealth * Magic.SpellEffects.MendShare));
                    Log(healed > 0 ? $"{target.Name} recovers {healed} HP!" : $"The healing does nothing for {target.Name}.");
                    break;

                case Magic.SpellId.CombatElixir:
                    target.AddEffect(new Magic.CombatElixirEffect(Magic.SpellEffects.EffectTurns,
                        Magic.SpellEffects.CombatElixirDamagePercent, Magic.SpellEffects.CombatElixirDefensePercent));
                    break;

                case Magic.SpellId.Purify:
                    target.RemoveNegativeEffects();
                    break;

                case Magic.SpellId.Rekindle:
                    if (!target.IsAlive())
                    {
                        target.Health = Math.Max(1, (int)(target.MaxHealth * Magic.SpellEffects.RekindleShare));
                        Log($"{target.Name} rises from the embers with {target.Health}/{target.MaxHealth} HP!");
                        ApplyRevivalPenalty(target);
                    }
                    break;

                // ----- Luck -----
                case Magic.SpellId.FortunesFavor:
                    foreach (var ally in GetAllies(caster))
                    {
                        ally.AddEffect(new Magic.FortunesFavorEffect(Magic.SpellEffects.EffectTurns,
                            Magic.SpellEffects.FortunesFavorHitBonus, Magic.SpellEffects.FortunesFavorCritBonus));
                    }
                    break;

                case Magic.SpellId.IllOmen:
                    if (SpellHit(caster, target, spell, 0))
                    {
                        target.AddEffect(new HexedEffect(Magic.SpellEffects.EffectTurns,
                            Magic.SpellEffects.IllOmenHitPenalty, Magic.SpellEffects.IllOmenCritPenalty));
                    }
                    break;

                case Magic.SpellId.Doom:
                    foreach (var enemy in GetOpponents(caster))
                    {
                        if (SpellHit(caster, enemy, spell, 0))
                        {
                            enemy.AddEffect(new Magic.DoomEffect(Magic.SpellEffects.DoomTurns));
                        }
                    }
                    break;
            }
        }

        /// <summary>
        /// Chain Lightning's targets: the chosen enemy first, then up to 2 other enemies picked
        /// at random (my default).
        /// </summary>
        private List<Entity> PickChainTargets(Entity caster, Entity first)
        {
            var targets = new List<Entity> { first };
            var others = GetOpponents(caster).Where(enemy => enemy != first).ToList();
            targets.AddRange(_rngManager.SelectRandomUnique(others,
                Math.Min(others.Count, Magic.SpellEffects.ChainLightningTargets - 1)));
            return targets;
        }

        /// <summary>
        /// One enemy struck by a spell (DamageCalculator.CalculateSpell): a hit roll, then the
        /// damage - a defending target halves it, a raised shield takes its share, Risk's armor
        /// doesn't stop magic. A miss raises AttackMissed; a damage spell that lands raises
        /// AttackLanded. Returns true if it landed (an effect-only spell, damageMultiplier 0,
        /// then puts on its effect).
        /// </summary>
        private bool SpellHit(Entity caster, Entity target, Magic.SpellDefinition spell, double damageMultiplier,
            bool canMiss = true, bool canCrit = true)
        {
            if (target == null || IsOutOfFight(target))
            {
                return false;
            }

            bool isDefending = IsDefending(target);
            DamageResult result = _damageCalculator.CalculateSpell(caster, target, _player, damageMultiplier, canMiss, canCrit, isDefending);

            if (result.Missed)
            {
                Log($"{spell.Name} missed {target.Name}!");
                Raise(new CombatEvent { Type = CombatEventType.AttackMissed, Actor = caster, Target = target, Spell = spell.Id });
                return false;
            }

            if (damageMultiplier <= 0)
            {
                return true;
            }

            if (result.IsCritical)
            {
                Log("CRITICAL HIT!");
            }

            var shield = target.GetEffect<ShieldEffect>();
            if (shield != null && result.FinalDamage > 0)
            {
                int blocked = shield.Absorb(result.FinalDamage);
                if (blocked > 0)
                {
                    result.FinalDamage -= blocked;
                    Log($"{target.Name}'s shield blocked {blocked} damage!");
                    Raise(new CombatEvent { Type = CombatEventType.ShieldBlocked, Actor = caster, Target = target, Amount = blocked });
                }
                if (shield.IsBroken)
                {
                    target.ActiveEffects.Remove(shield);
                    Log($"{target.Name}'s shield shatters!");
                }
            }

            // A boss whose hide changes each hit (Skarn's Thick Hide)
            result.FinalDamage = ApplyDamageTakenMechanic(target, result.FinalDamage);

            Raise(new CombatEvent
            {
                Type = CombatEventType.AttackLanded,
                Actor = caster,
                Target = target,
                Amount = result.FinalDamage,
                IsCritical = result.IsCritical,
                Spell = spell.Id
            });

            if (result.FinalDamage > 0)
            {
                target.TakeDamage(result.FinalDamage);
                Log($"{target.Name} took {result.FinalDamage} damage!");

                if (IsPartyMember(caster) != IsPartyMember(target))
                {
                    _lastAttackerOf[target] = caster;
                    _damageDealtBy[caster] = (_damageDealtBy.TryGetValue(caster, out int dealt) ? dealt : 0) + result.FinalDamage;
                }
            }
            return true;
        }

        /// <summary>
        /// Revival penalty (a revival potion or Rekindle): the revived are disoriented and slower
        /// next round. Stored until EndRound, which resets SpeedModifier before working out the
        /// next round's speeds. Whatever they did before falling no longer counts.
        /// </summary>
        private void ApplyRevivalPenalty(Entity revived)
        {
            int speedPenalty = _rngManager.Roll(2, 4);
            _pendingRevivePenalties[revived] = speedPenalty;
            revived.LastAction = SpeedActionKind.None;
            Log($"{revived.Name} is disoriented from revival! Speed -{speedPenalty} next round.");
        }

        /// <summary>
        /// Gambler's Strike (2026-12-04): a normal attack on the target with a rolled damage
        /// multiplier (0x-3x) - the ability starts its cooldown and earns its XP when used.
        /// </summary>
        private void ProcessGamblersStrike(CombatAction action, Abilities.PlayerAbilities.GamblersStrikeAbility gamble)
        {
            var attacker = action.Actor;
            var target = action.Target;

            Log($"\n{attacker.Name} uses {gamble.Name}!");
            Raise(new CombatEvent
            {
                Type = CombatEventType.AbilityUsed,
                Actor = attacker,
                Target = target,
                Ability = gamble
            });

            double multiplier = gamble.Use(_rngManager);
            Log(multiplier == 0
                ? "The gamble comes up empty - no damage!"
                : $"The gamble comes up {multiplier:0.#}x damage!");

            var attack = new CombatAction(ActionType.Attack, attacker, target) { DamageMultiplier = multiplier };
            ProcessAttack(attack);
            attacker.LastAction = SpeedActionKind.UseAbility;
        }

        /// <summary>
        /// Boon's Special Shot: spend one bolt of the chosen type (action.Item) from the party
        /// bag and fire it as a normal crossbow attack with the bolt's effect added. If that
        /// type has run out, he throws an axe instead (a weaker normal attack).
        /// </summary>
        private void ProcessSpecialShot(CombatAction action, SpecialShotAbility shot)
        {
            var shooter = action.Actor;
            var target = action.Target;
            var boltType = (action.Item as Items.Ammunition)?.Type;

            Raise(new CombatEvent
            {
                Type = CombatEventType.AbilityUsed,
                Actor = shooter,
                Target = target,
                Ability = shot
            });

            var stack = boltType == null ? null : _player?.Inventory.Items
                .OfType<Items.Ammunition>()
                .FirstOrDefault(ammo => ammo.Type == boltType.Value && ammo.Quantity > 0);

            var attack = new CombatAction(ActionType.Attack, shooter, target);

            if (stack == null)
            {
                string boltName = boltType == null ? "special bolts" : $"{Items.Ammunition.GetName(boltType.Value)}s";
                Log($"\n{shooter.Name} is out of {boltName} - he throws an axe instead!");
                attack.DamageMultiplier = SpecialShotAbility.AxeDamageShare;
                ProcessAttack(attack);
                shooter.LastAction = SpeedActionKind.UseAbility;
                return;
            }

            _player.Inventory.RemoveQuantity(stack, 1);
            int left = stack.Quantity;
            Log($"\n{shooter.Name} loads a {stack.Name}! ({left} left)");

            switch (stack.Type)
            {
                case Items.BoltType.Piercing:
                    attack.IgnoresDefense = true;
                    break;
                case Items.BoltType.Pinning:
                    attack.AppliesEffect = new PinnedEffect(SpecialShotAbility.PinDuration, SpecialShotAbility.PinSpeedReduction);
                    break;
                case Items.BoltType.Fire:
                    attack.AppliesEffect = new BurnEffect(SpecialShotAbility.BurnDuration, shot.BurnPotency);
                    break;
                case Items.BoltType.Ice:
                    // A 25% chance the hit freezes the target - it loses its next turn (rolled
                    // before the shot; only a hit that lands applies it)
                    if (_rngManager.Roll(1, 100) <= SpecialShotAbility.FreezeChance)
                    {
                        attack.AppliesEffect = new SkipTurnEffect();
                    }
                    break;
                case Items.BoltType.Acid:
                    attack.AppliesEffect = new CorrodedEffect(SpecialShotAbility.AcidDuration, SpecialShotAbility.AcidDefenseCutPercent);
                    break;
            }

            ProcessAttack(attack);
            shooter.LastAction = SpeedActionKind.UseAbility;
            shot.GainCombatExperience();
        }

        /// <summary>
        /// Special bolts in the party bag, by type (only types with at least one left).
        /// A combat screen uses this to offer Boon's bolt choices.
        /// </summary>
        public Dictionary<Items.BoltType, int> GetBoltCounts()
        {
            var counts = new Dictionary<Items.BoltType, int>();
            if (_player == null) return counts;

            foreach (var ammo in _player.Inventory.Items.OfType<Items.Ammunition>())
            {
                if (ammo.Quantity <= 0) continue;
                counts.TryGetValue(ammo.Type, out int count);
                counts[ammo.Type] = count + ammo.Quantity;
            }
            return counts;
        }

        /// <summary>
        /// Process an item action - items come from the shared party bag and can be used by
        /// any party member on any valid target in the party.
        /// </summary>
        private void ProcessItem(CombatAction action)
        {
            // Track action for speed modifier calculation
            action.Actor.LastAction = SpeedActionKind.UseItem;

            if (action.Item is not Items.Consumable consumable)
            {
                Log(action.Item == null ? "Error: No item provided!" : $"{action.Item.Name} can't be used in a fight.");
                return;
            }

            var target = action.Target ?? action.Actor;

            Raise(new CombatEvent
            {
                Type = CombatEventType.ItemUsed,
                Actor = action.Actor,
                Target = target,
                Item = consumable
            });

            // The item writes its own "used ... on ..." and result lines (through GameLog)
            if (consumable.Type == Items.ConsumableType.RevivePotion)
            {
                if (consumable.UseRevivePotion(action.Actor, target))
                {
                    ApplyRevivalPenalty(target);
                }
            }
            else
            {
                consumable.UseOn(target, action.Actor);
            }

            // Remove from the party bag if the stack is used up
            if (consumable.Quantity <= 0)
            {
                _player.Inventory.RemoveItem(consumable);
            }
        }

        /// <summary>
        /// Process a defend action - halves every hit on the defender until their next turn
        /// </summary>
        private void ProcessDefend(CombatAction action)
        {
            Log($"\n{action.Actor.Name} takes a defensive stance!");

            // Track action for speed modifier calculation
            action.Actor.LastAction = SpeedActionKind.Defend;

            _defendingEntities.Add(action.Actor);
            Raise(CombatEventType.DefendStarted, action.Actor);

            // Defending is how Fiery calms down
            if (action.Actor is CompanionMage fiery)
            {
                ChangeAnger(fiery, -CompanionMage.CalmWhenDefending, "defending");
            }

            Log(IsPartyMember(action.Actor)
                ? "Incoming attacks deal half damage until their next turn!"
                : $"{action.Actor.Name} braces for impact!");
        }

        /// <summary>
        /// Process a flee action (decided 2026-10-14). Every enemy type has one flee chance:
        /// - An enemy fleeing uses its own flee chance and leaves the fight on its own.
        /// - A party member fleeing takes the whole party; the chance is the lowest flee chance
        ///   among the enemies still standing (the hardest one to get away from decides).
        /// The party can't flee from boss fights (refused in ValidateAction).
        /// </summary>
        /// <summary>
        /// Move to another formation slot: whoever is there (standing or down - the body moves)
        /// swaps into the mover's old slot. Only the mover's turn is spent. This fight only -
        /// the saved formation stays as it was.
        /// </summary>
        private void ProcessReposition(CombatAction action)
        {
            var mover = action.Actor;
            mover.LastAction = SpeedActionKind.None;

            int from = GetSlot(mover);
            var partner = GetPartyMemberInSlot(action.TargetSlot);

            _positions[mover] = action.TargetSlot;
            if (partner != null)
            {
                _positions[partner] = from;
            }

            string row = Formation.RowOf(action.TargetSlot) == FormationRow.Front ? "front" : "back";
            Log(partner != null
                ? $"\n{mover.Name} swaps places with {partner.Name} and moves to the {row} row."
                : $"\n{mover.Name} moves to the {row} row.");
            Raise(CombatEventType.Repositioned, mover, partner, action.TargetSlot);
        }

        private void ProcessFlee(CombatAction action)
        {
            var actor = action.Actor;
            actor.LastAction = SpeedActionKind.None;

            if (actor is Enemy enemy)
            {
                // Nothing flees in a boss fight (decided 2026-11-23) - the boss, the draglings,
                // the castle guards and the Cyclops partner all stay. The AI already never picks
                // Flee here; this catches anything else that does.
                if (IsBossFight())
                {
                    Log($"\n{enemy.Name} stands their ground!");
                    return;
                }

                if (_rngManager.Roll(1, 100) <= enemy.FleeChance)
                {
                    _fledEnemies.Add(enemy);
                    _defendingEntities.Remove(enemy);
                    Log($"\n{enemy.Name} fled from the fight!");
                    Raise(CombatEventType.FleeSucceeded, enemy);
                }
                else
                {
                    Log($"\n{enemy.Name} tried to flee but couldn't get away!");
                    Raise(CombatEventType.FleeFailed, enemy);
                }
                return;
            }

            if (_rngManager.Roll(1, 100) <= GetPartyFleeChance())
            {
                Log($"\n{actor.Name} leads the party away - you escaped!");
                _partyFled = true;
                Raise(CombatEventType.FleeSucceeded, actor);
            }
            else
            {
                Log($"\n{actor.Name} failed to escape!");
                Log("Turn wasted!");
                Raise(CombatEventType.FleeFailed, actor);
            }
        }

        // ------------------------------------------------------------------
        // Reporting changes as events
        // ------------------------------------------------------------------

        private class EntitySnapshot
        {
            public int Health;
            public bool Alive;
            public List<AbilityEffect> Effects;
        }

        private Dictionary<Entity, EntitySnapshot> TakeSnapshot()
        {
            var snapshot = new Dictionary<Entity, EntitySnapshot>();
            foreach (var entity in _allCombatants)
            {
                snapshot[entity] = new EntitySnapshot
                {
                    Health = entity.Health,
                    Alive = entity.IsAlive(),
                    Effects = new List<AbilityEffect>(entity.ActiveEffects)
                };
            }
            return snapshot;
        }

        /// <summary>
        /// Compare everyone against a snapshot and raise an event for each change - this
        /// catches damage, healing and effects from any source (attacks, abilities, items,
        /// poison ticks) without each of those needing to report itself.
        /// </summary>
        private void ReportChanges(Dictionary<Entity, EntitySnapshot> before)
        {
            foreach (var pair in before)
            {
                var entity = pair.Key;
                var old = pair.Value;

                if (!old.Alive && entity.IsAlive())
                {
                    Raise(CombatEventType.Revived, target: entity, amount: entity.Health);
                }
                else if (entity.Health < old.Health)
                {
                    Raise(CombatEventType.Damaged, target: entity, amount: old.Health - entity.Health);
                }
                else if (entity.Health > old.Health)
                {
                    Raise(CombatEventType.Healed, target: entity, amount: entity.Health - old.Health);
                }

                foreach (var effect in entity.ActiveEffects)
                {
                    if (!old.Effects.Contains(effect))
                    {
                        Raise(new CombatEvent { Type = CombatEventType.EffectApplied, Target = entity, EffectName = effect.Name });
                    }
                }
                foreach (var effect in old.Effects)
                {
                    if (!entity.ActiveEffects.Contains(effect))
                    {
                        Raise(new CombatEvent { Type = CombatEventType.EffectRemoved, Target = entity, EffectName = effect.Name });
                    }
                }

                if (old.Alive && !entity.IsAlive())
                {
                    _defendingEntities.Remove(entity);
                    Log($"{entity.Name} is down!");
                    Raise(CombatEventType.Defeated, target: entity);

                    if (entity == _player)
                    {
                        TryFreeReviveOfPlayer(); // The tutorial: Chance revives the player once
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        // Who is where
        // ------------------------------------------------------------------

        internal List<Enemy> GetActiveEnemies()
        {
            return _enemies.Where(e => e.IsAlive() && !_fledEnemies.Contains(e)).ToList();
        }

        internal List<Entity> GetLivingParty()
        {
            return _party.Where(member => member.IsAlive()).ToList();
        }

        private List<Entity> GetOpponents(Entity actor)
        {
            return IsPartyMember(actor)
                ? GetActiveEnemies().Cast<Entity>().ToList()
                : GetLivingParty();
        }

        internal List<Entity> GetAllies(Entity actor)
        {
            return IsPartyMember(actor)
                ? GetLivingParty()
                : GetActiveEnemies().Cast<Entity>().ToList();
        }

        private List<Entity> GetFallenAllies(Entity actor)
        {
            return IsPartyMember(actor)
                ? _party.Where(member => !member.IsAlive()).ToList()
                : new List<Entity>();
        }

        /// <summary>
        /// "2nd", "3rd", "4th"... for turn labels in the log.
        /// </summary>
        private static string OrdinalTurn(int number)
        {
            if (number % 100 >= 11 && number % 100 <= 13) return $"{number}th";
            return (number % 10) switch
            {
                1 => $"{number}st",
                2 => $"{number}nd",
                3 => $"{number}rd",
                _ => $"{number}th"
            };
        }

        // ------------------------------------------------------------------
        // End of the fight
        // ------------------------------------------------------------------

        /// <summary>
        /// Drop the current fight (if any) without an outcome: no rewards, no XP, and
        /// CombatFinished/CombatEnded are not fired. Also forgets everyone from the last
        /// fight, so nothing from one playthrough stays referenced here. Called by
        /// GameManager when a new game is started or a save is loaded (core/ to-do 5).
        /// </summary>
        public void AbandonCombat()
        {
            GameLog.MessageLogged -= OnGameLogMessage;

            _combatActive = false;
            _partyFled = false;
            _partySurrendered = false;
            _rules = FightRules.Normal;
            IsWaitingForPlayerAction = false;
            CurrentActor = null;
            CurrentTurnNumber = 0;
            IsEndOfRoundTurn = false;
            LastResult = null;

            _player = null;
            _bossManager = null;
            _enemies = new List<Enemy>();
            _party.Clear();
            _sittingOut.Clear();
            _positions.Clear();
            _allCombatants.Clear();
            _defendingEntities.Clear();
            _fledEnemies.Clear();
            _pendingRevivePenalties.Clear();
            _pendingReactions.Clear();
            _collectingReactions = false;
            _turnQueue.Clear();
            _endOfRoundTurnsChecked = false;
            _turnOrder = new List<TurnSlot>();
            _currentRound = 0;
        }

        /// <summary>
        /// Finish the fight: hand out rewards for the outcome, then fire CombatFinished and
        /// CombatEnded (once each).
        /// </summary>
        private void EndCombat(CombatOutcome outcome)
        {
            _combatActive = false;
            IsWaitingForPlayerAction = false;
            CurrentActor = null;
            CurrentTurnNumber = 0;
            IsEndOfRoundTurn = false;
            _turnQueue.Clear();
            _defendingEntities.Clear();

            // A lost turn never carries over to the overworld or the next fight
            foreach (var combatant in _allCombatants)
            {
                combatant.ActiveEffects.RemoveAll(effect => effect is SkipTurnEffect);
            }

            var result = new CombatResult
            {
                Outcome = outcome,
                RoundsFought = _currentRound
            };

            switch (outcome)
            {
                case CombatOutcome.Won:
                case CombatOutcome.OpponentFled:
                    HandleVictory(result);
                    break;
                case CombatOutcome.Lost:
                    HandleDefeat();
                    break;
                case CombatOutcome.PartyFled:
                    HandlePartyFled();
                    break;
                case CombatOutcome.Surrendered:
                    Log("\nThe party surrendered - no rewards from this fight.");
                    break;
            }

            ResetAbilityCombatUsage();
            LastResult = result;

            // Rewards are logged - stop passing GameLog messages into the combat log
            GameLog.MessageLogged -= OnGameLogMessage;

            Raise(new CombatEvent { Type = CombatEventType.CombatEnded, Message = outcome.ToString() });
            CombatFinished?.Invoke(result);
            CombatEnded?.Invoke(outcome == CombatOutcome.Won || outcome == CombatOutcome.OpponentFled);
        }

        /// <summary>
        /// Rewards for a won fight or one the opponents fled from: full XP and loot for each
        /// defeated enemy, 50% for each enemy that fled (decided 2026-10-12, per-enemy 2026-10-14).
        /// </summary>
        private static void GiveCompanionXP(CompanionBase companion, int xp, CombatResult result)
        {
            int levelBefore = companion.Level;
            companion.GainExperience(xp);
            if (companion.Level > levelBefore)
            {
                result.CompanionLevelsGained[companion] = companion.Level - levelBefore;
            }
        }

        /// <summary>
        /// The share (0-1) of its XP and gold this enemy pays: 1 for an enemy with no
        /// DiminishingRewardsGroup and for the first DiminishingRewardsFullCount of a group in
        /// this fight, then DiminishingRewardsFactor compounding for each one after.
        /// </summary>
        private static double GetDiminishingRewardsShare(Enemy enemy, Dictionary<string, int> groupCounts)
        {
            string group = enemy.DiminishingRewardsGroup;
            if (string.IsNullOrEmpty(group)) return 1.0;

            groupCounts.TryGetValue(group, out int count);
            count++;
            groupCounts[group] = count;

            int over = count - DiminishingRewardsFullCount;
            return over <= 0 ? 1.0 : Math.Pow(DiminishingRewardsFactor, over);
        }

        private void HandleVictory(CombatResult result)
        {
            Log("\n" + "=".PadRight(50, '='));
            Log(result.Outcome == CombatOutcome.Won ? "           VICTORY!" : "           THE ENEMY FLED!");
            Log("=".PadRight(50, '='));

            int totalXP = 0;
            int totalGold = 0;
            var allLootItems = new List<Items.Item>();
            var lootGenerator = new Progression.LootGenerator(new RNGManagerRandomAdapter(_rngManager));
            var groupCounts = new Dictionary<string, int>();

            foreach (var enemy in _enemies)
            {
                bool fled = _fledEnemies.Contains(enemy);
                if (!fled && enemy.IsAlive()) continue; // Still standing - can't happen once the fight is won

                int xp = CalculateXPReward(enemy);

                // Items from the unified loot table system. Gold is the enemy's own guaranteed
                // GoldValue (built 2026-12-16 - the loot roll's gold is ignored, but still rolled
                // so the random numbers after it stay the same); the fight's tier goes on top below.
                var lootTable = Progression.LootTableTemplates.CreateForEnemyType(enemy.Type);
                lootTable.FavouredComponentGroup = (enemy as StandardEnemy)?.Profile.FavouredComponentGroup; // Bugs from spiders and beetles, mushrooms from Fungusoars
                var loot = lootGenerator.GenerateLoot(lootTable, _player.Level, areaLevel: enemy.Level);
                int gold = Math.Max(0, enemy.GoldValue);

                // Night enemies pay +20% (DayNightCycle.MakeNightEnemy)
                if (enemy.RewardMultiplier != 1.0)
                {
                    xp = (int)Math.Round(xp * enemy.RewardMultiplier);
                    gold = (int)Math.Round(gold * enemy.RewardMultiplier);
                }

                // Diminishing rewards for a group beaten many times in one fight (draglings).
                // Every one that leaves the fight - beaten or fled - takes the next place in line.
                double share = GetDiminishingRewardsShare(enemy, groupCounts);
                if (share < 1.0)
                {
                    xp = (int)(xp * share);
                    gold = (int)(gold * share);
                    Log($"{enemy.Name}: rewards down to {Math.Round(share * 100)}% (more than {DiminishingRewardsFullCount} beaten this fight).");
                }

                if (fled)
                {
                    // Half the XP and gold; each item has a 50% chance of being dropped while fleeing
                    Log($"\n{enemy.Name} got away - half rewards.");
                    totalXP += xp / 2;
                    totalGold += gold / 2;
                    foreach (var item in loot.Items)
                    {
                        if (_rngManager.Roll(1, 100) <= 50)
                        {
                            allLootItems.Add(item);
                        }
                    }
                    result.FledEnemies.Add(enemy);
                }
                else
                {
                    Log($"\n{enemy.Name} has been defeated!");
                    totalXP += xp;
                    totalGold += gold;
                    allLootItems.AddRange(loot.Items);
                    result.DefeatedEnemies.Add(enemy);

                    // Handle boss defeats - only bosses in the boss list; a partner (the second
                    // Cyclops brother) counts as part of the boss he came with
                    if (enemy is BossEnemy defeatedBoss && _bossManager != null
                        && _bossManager.GetBoss(defeatedBoss.BossId) != null)
                    {
                        _bossManager.DefeatBoss(defeatedBoss.BossId);
                    }
                }
            }

            // One random tier for the fight's XP and gold, for the whole party (decided 2026-11-19;
            // gold too since 2026-12-16 - the "random extra" on the guaranteed gold)
            var (xpTier, xpBonusPercent) = Progression.LevelingSystem.RollXPTier(_rngManager);
            result.ExperienceTier = xpTier;
            result.ExperienceBonusPercent = xpBonusPercent;
            if ((totalXP > 0 || totalGold > 0) && xpBonusPercent > 0)
            {
                totalXP = (int)Math.Round(totalXP * (1 + xpBonusPercent / 100.0));
                totalGold = (int)Math.Round(totalGold * (1 + xpBonusPercent / 100.0));
                string label = xpTier switch
                {
                    Progression.XPRewardTier.Lucky => "Lucky! ",
                    Progression.XPRewardTier.GoodFight => "Good fight! ",
                    _ => ""
                };
                Log($"\n{label}+{xpBonusPercent}% XP and gold");
            }

            // Harder difficulties pay more XP and gold (Normal pays less XP)
            float xpMultiplier = _difficultyScaler.GetXPMultiplier();
            float goldMultiplier = _difficultyScaler.GetGoldMultiplier();
            totalXP = (int)Math.Round(totalXP * xpMultiplier);
            totalGold = (int)Math.Round(totalGold * goldMultiplier);
            if (xpMultiplier != 1.0f || goldMultiplier != 1.0f)
            {
                Log($"\n{Difficulty} difficulty: XP x{xpMultiplier:0.##}, gold x{goldMultiplier:0.##}");
            }

            // Rewards held back (the army camp's pot): worked out and reported, given to no one,
            // and no items drop. The caller pays them later.
            if (!_rules.PayRewards)
            {
                Log($"\n{totalXP} XP and {totalGold} gold go into the pot.");
                result.ExperienceGained = totalXP;
                result.GoldGained = totalGold;
                if (_rules.ReviveOnWin) ReviveTheFallen();
                Entities.NPCs.ShopKeeper.NotifyAllShopsOfCombat();
                return;
            }

            int playerLevelBefore = _player.Level;
            Log($"\nYou gained {totalXP} XP!");
            _player.AddExperience(totalXP);
            result.PlayerLevelsGained = _player.Level - playerLevelBefore;

            // Companion XP (decided 2026-11-02): standing fighters get the full amount; fighters
            // who are down, and everyone who sat the fight out (benched), get half
            foreach (var member in _party)
            {
                if (member is CompanionBase companion)
                {
                    GiveCompanionXP(companion, companion.IsAlive() ? totalXP : totalXP / 2, result);
                }
            }

            foreach (var companion in _sittingOut)
            {
                GiveCompanionXP(companion, totalXP / 2, result);
            }

            // Ability XP for those who couldn't earn it themselves (decided 2026-11-19): a downed
            // or benched companion's abilities get half of what the player's ability earned
            // this fight. Standing companions earn their own by using them.
            int abilityShare = (_player.SelectedAbility?.ExperienceThisFight ?? 0) / 2;
            if (abilityShare > 0)
            {
                var missedOut = _party.OfType<CompanionBase>().Where(c => !c.IsAlive()).Concat(_sittingOut);
                foreach (var companion in missedOut)
                {
                    foreach (var ability in companion.GetCombatAbilities())
                    {
                        ability.GainExperience(abilityShare);
                    }
                }
            }

            // After the XP, so a companion who was down still gets half. Off between the army
            // camp's waves (the fallen stay down).
            if (_rules.ReviveOnWin) ReviveTheFallen();

            _player.AddGold(totalGold);
            Log($"You gained {totalGold} gold!");

            if (allLootItems.Count > 0)
            {
                Log("\n--- LOOT DROPS ---");
                foreach (var item in allLootItems)
                {
                    _player.AddToInventory(item);
                    Log($"Obtained: {item.GetDisplayName()}");
                }
            }
            else
            {
                Log("\nNo items dropped.");
            }

            result.ExperienceGained = totalXP;
            result.GoldGained = totalGold;
            result.ItemsGained.AddRange(allLootItems);

            // Notify all shops that a combat encounter occurred (for restock tracking)
            Entities.NPCs.ShopKeeper.NotifyAllShopsOfCombat();
        }

        /// <summary>
        /// A hit landing on a boss whose mechanic changes the damage it takes (Skarn's Thick
        /// Hide - IDamageTakenMechanic). Anyone else, or a hit of 0, is left as it is.
        /// </summary>
        private int ApplyDamageTakenMechanic(Entity target, int damage)
        {
            if (damage <= 0 || !(target is BossEnemy boss) || !(boss.Mechanic is IDamageTakenMechanic mechanic))
            {
                return damage;
            }

            int changed = Math.Max(0, mechanic.ModifyHitDamage(boss, damage, _rngManager, out string message));
            if (message != null)
            {
                Log(message);
            }
            return changed;
        }

        /// <summary>
        /// The player just went down. With FightRules.PlayerGetsOneRevive (the tutorial - decided
        /// 2026-11-23), the first time it happens a companion still standing revives them at
        /// half health with a short line, and the fight goes on. True if they were revived.
        /// </summary>
        private bool TryFreeReviveOfPlayer()
        {
            if (!_rules.PlayerGetsOneRevive || _freeReviveUsed || _player.IsAlive()) return false;

            var reviver = _party.FirstOrDefault(member => member != _player && member.IsAlive());
            if (reviver == null) return false;

            _freeReviveUsed = true;
            _player.Health = Math.Max(1, _player.MaxHealth / 2);
            Log($"{reviver.Name} won't let you fall here - you're pulled back to your feet!");
            Raise(CombatEventType.Revived, actor: reviver, target: _player, amount: _player.Health);
            return true;
        }

        /// <summary>
        /// Everyone who is down when the party wins gets back up at 1 HP - the player and the
        /// companions (decided 2026-11-23).
        /// </summary>
        private void ReviveTheFallen()
        {
            if (!_player.IsAlive())
            {
                _player.Health = 1;
                Log($"\n{_player.Name} gets back on their feet.");
            }
            foreach (var member in _party)
            {
                if (member != _player && !member.IsAlive())
                {
                    member.Health = 1;
                    Log($"{member.Name} gets back on their feet.");
                }
            }
        }

        /// <summary>
        /// The whole party is down
        /// </summary>
        private void HandleDefeat()
        {
            Log("\n" + "=".PadRight(50, '='));
            Log("           DEFEAT");
            Log("=".PadRight(50, '='));

            Log($"\nThe whole party has fallen...");
            Log("\nGAME OVER");
        }

        /// <summary>
        /// The party escaped - no rewards (decided 2026-10-14)
        /// </summary>
        private void HandlePartyFled()
        {
            Log("You escaped, but gained no rewards...");
            Log($"Remaining HP: {_player.Health}/{_player.MaxHealth}");

            // Notify all shops about flee (may apply penalties for consecutive flees)
            Entities.NPCs.ShopKeeper.NotifyAllShopsOfFlee();
        }

        /// <summary>
        /// Start every party member's per-fight ability XP count again (called when a fight
        /// starts and ends - the companions' half share reads the player's)
        /// </summary>
        private void ResetAbilityCombatUsage()
        {
            foreach (var member in _party)
            {
                foreach (var ability in GetAbilities(member))
                {
                    ability.ResetCombatUsage();
                }
            }
        }

        /// <summary>
        /// The guaranteed base XP for beating one enemy - 10 x its level, a boss 6 times that
        /// (LevelingSystem, 2026-12-04; was a 30-70 x level roll with a 10% chance of +50%).
        /// The fight's random tier is rolled once in HandleVictory, on the total.
        /// Internal (not private) so tests can call it directly - still invisible to the Godot
        /// frontend assembly, which only sees the public API.
        /// </summary>
        internal int CalculateXPReward(Enemy enemy)
        {
            return Progression.LevelingSystem.EnemyBaseXP(enemy.Level, enemy is BossEnemy);
        }
    }
}
