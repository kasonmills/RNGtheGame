using System;
using System.Collections.Generic;
using System.Linq;
using GameLogic.Combat;
using GameLogic.Entities;
using GameLogic.Entities.NPCs.Companions;

namespace GameLogic.Core
{
    /// <summary>
    /// Owns the opening tutorial's content and its "try every action once" combat gate.
    /// Flow (decided 2026-10-28): the intro plays in the Cutscene state, reading
    /// GetIntroStoryText(); finishing it calls GameManager.FinishIntro(), which starts the
    /// Skarn fight in Combat with the Tutorial state pushed on top as an overlay. When the
    /// lessons are done (ActionLessonsFinished) the overlay pops back to plain Combat, and the
    /// end of the fight goes to Playing.
    /// TODO-GODOT: during that fight, submit actions via TrySubmitAction() instead of calling
    /// CombatManager.SubmitPlayerAction() directly - it's safe to always route through this
    /// even after the gate lifts, since it just forwards once the checklist is complete.
    /// </summary>
    public class TutorialManager
    {
        private static readonly ActionType[] RequiredActionTypes =
        {
            ActionType.Attack,
            ActionType.UseAbility,
            ActionType.UseItem,
            ActionType.Defend,
            ActionType.Reposition   // Added 2026-11-25 with the formation
        };

        private readonly HashSet<ActionType> _usedActionTypes = new HashSet<ActionType>();

        /// <summary>
        /// The potion step comes after Skarn's first hit on the player (decided 2026-11-23), so
        /// using it has a visible effect. Latched the first time the player is below full health
        /// at their turn (only Skarn hurts them here), so healing back to full doesn't re-block it.
        /// </summary>
        private bool _playerHasBeenHit;

        /// <summary>
        /// Fired for tutorial-specific narration (rejected repeats, "you're on your own now").
        /// TODO-GODOT: subscribe to this alongside CombatManager.CombatMessage during the tutorial fight.
        /// </summary>
        public event Action<string> TutorialMessage;

        /// <summary>
        /// Fired once, when the last required action type is tried for the first time.
        /// GameManager listens to drop the Tutorial overlay back to plain Combat.
        /// </summary>
        public event Action ActionLessonsFinished;

        /// <summary>
        /// True until every required action type has been tried at least once this fight.
        /// </summary>
        public bool IsTeachingActions => _usedActionTypes.Count < RequiredActionTypes.Length;

        /// <summary>
        /// The story setup: a farmer/peasant answering the call to war between the two kingdoms.
        /// Draft prose - content, easy to revise later.
        /// </summary>
        public static string GetIntroStoryText()
        {
            return "The war between the two kingdoms has reached even the outlying villages. "
                + "You were a farmer until yesterday - now you carry a weapon instead of a plow, "
                + "answering the call to become a soldier before the fighting reaches your home.\n\n"
                + "On the road to the muster, you hear a scream from the treeline: the princess's "
                + "escort has been ambushed by something huge. There's no one else close enough to help.";
        }

        /// <summary>
        /// Narration once the Eagle Bear fight actually begins.
        /// </summary>
        public static string GetEncounterIntroText()
        {
            return "A monstrous shape bursts from the trees - taloned wings, a crushing bear's bulk. "
                + "The princess is pinned behind it, unarmed. There's no running from this one.";
        }

        /// <summary>
        /// A fresh instance of the companion recruited before the fight.
        /// </summary>
        public CompanionBase GetStarterCompanion()
        {
            return new CompanionChance();
        }

        /// <summary>
        /// Skarn, the Eagle Bear - boss #1, the tutorial fight. Returns BossManager's own
        /// registered instance (not a fresh throwaway copy) so scaling/defeat-tracking
        /// stays consistent with the rest of the boss system.
        /// </summary>
        public Entities.Enemies.Bosses.BossEnemy CreateEagleBearEncounter(Entities.Enemies.Bosses.BossManager bossManager)
        {
            _usedActionTypes.Clear();
            _playerHasBeenHit = false;
            return bossManager.GetBoss("skarn_eagle_bear");
        }

        /// <summary>
        /// Submit an action during the tutorial fight. Rejects repeating an already-used
        /// action type until every required type has been tried once; otherwise forwards to
        /// CombatManager.SubmitPlayerAction(). Once the checklist is complete, every submission
        /// just passes through unblocked. Only the player's own actions count toward the
        /// checklist - a directly controlled companion's actions pass straight through
        /// (decided 2026-10-13). Returns false if the action was refused (by the tutorial or
        /// by combat's own checks).
        /// </summary>
        public bool TrySubmitAction(CombatManager combatManager, GameLogic.Combat.CombatAction action)
        {
            if (action.Type == ActionType.Flee)
            {
                TutorialMessage?.Invoke("You can't leave the princess to face this alone!");
                return false;
            }

            bool isPlayersAction = action.Actor is Entities.Player.Player;

            if (isPlayersAction && action.Actor.Health < action.Actor.MaxHealth)
            {
                _playerHasBeenHit = true;
            }

            // The potion step waits for Skarn's first hit, so the heal shows
            if (isPlayersAction && IsTeachingActions && action.Type == ActionType.UseItem && !_playerHasBeenHit)
            {
                TutorialMessage?.Invoke("Save your Honey Drop until you're hurt - then you'll see what it does.");
                return false;
            }

            // Repeats wait until every action is tried - except while the potion is the only one
            // left and still waiting for that first hit (otherwise there'd be nothing to do)
            bool onlyWaitingForTheHit = !_playerHasBeenHit
                && RequiredActionTypes.Where(type => !_usedActionTypes.Contains(type)).All(type => type == ActionType.UseItem);
            if (isPlayersAction && IsTeachingActions && _usedActionTypes.Contains(action.Type) && !onlyWaitingForTheHit)
            {
                TutorialMessage?.Invoke($"Try a different action first - you haven't tested everything yet!");
                return false;
            }

            bool wasTeaching = IsTeachingActions;

            if (!combatManager.SubmitPlayerAction(action))
            {
                return false;
            }

            if (isPlayersAction)
            {
                _usedActionTypes.Add(action.Type);
            }

            if (wasTeaching && !IsTeachingActions)
            {
                TutorialMessage?.Invoke("You've learned the basics - now finish off the Eagle Bear!");
                ActionLessonsFinished?.Invoke();
            }

            return true;
        }
    }
}
