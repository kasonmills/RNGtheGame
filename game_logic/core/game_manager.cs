using System;
using System.Collections.Generic;
using System.Linq;
using GameLogic.Entities.Player;
using GameLogic.World;
using GameLogic.Systems;
using GameLogic.Combat;
using GameLogic.Data;
using GameLogic.Quests;
using GameLogic.Entities.NPCs;

namespace GameLogic.Core
{
    /// <summary>
    /// Central coordinator for the entire game. Manages game state, initializes systems,
    /// and runs the main game loop.
    /// </summary>
    public class GameManager
    {
        // === Core Systems ===
        private Player _player;
        private Entities.NPCs.Companions.PartyManager _partyManager;
        private MapManager _mapManager;
        private CombatManager _combatManager;
        private RNGManager _rngManager;
        private Entities.Enemies.Bosses.BossManager _bossManager;
        private QuestManager _questManager;
        private QuestGiver _questGiver;
        private GameSettings _gameSettings;
        private StatisticsTracker _statistics;
        private GameStartup _gameStartup;
        private TutorialManager _tutorialManager;

        // === Game State Management ===
        private GameState _currentState;
        private Stack<GameState> _stateStack; // Remember previous states
        private bool _isRunning;

        // === Overworld Encounters ===
        private List<World.OverworldEnemySpawn> _activeOverworldEnemies;

        // The final boss has been beaten on this save (kept on every later save)
        private bool _gameCompleted;
        // The opening tutorial has been won - saving is refused until then (core/ to-do 9)
        private bool _tutorialCompleted;
        // The slot this game was last loaded from or saved to - the pre-boss auto-save, the
        // final-boss win and "Load Last Save" all use it. Null for a new game until its first save.
        private string _currentSaveSlot;
        // The game exactly as it was when the final boss fight started; written to the save,
        // marked completed, if the fight is won
        private Data.SaveData _preFinalBossSnapshot;

        // Day and night (2026-11-25) - replaced on a new game and on a load (SetDayNight)
        private DayNightCycle _dayNight;

        // The army camp challenge being run (null when none has been started this playthrough)
        private ArmyCampChallenge _armyCamp;

        // What to do when the current fight ends (set by WatchFightEnd). Only one fight runs at
        // a time, so only one handler is kept - and a reset can always take it off again.
        private Action<CombatResult> _fightEndHandler;

        /// <summary>
        /// The single running GameManager instance. Minimum viable access pattern for a
        /// Godot script to reach GameManager.Instance.Combat, etc.
        /// TODO-GODOT: a fuller singleton/DI story for non-combat scenes is still deferred.
        /// </summary>
        public static GameManager Instance { get; private set; }

        /// <summary>
        /// The combat engine - subscribe to its CombatMessage/CombatEnded events and call
        /// SubmitPlayerAction() from a combat scene.
        /// </summary>
        public CombatManager Combat => _combatManager;

        /// <summary>
        /// The opening tutorial's content and combat-teaching gate.
        /// </summary>
        public TutorialManager Tutorial => _tutorialManager;

        // === Read access for Godot screens ===
        // Screens read and act on these directly and keep no copy of the data (frontend rule
        // decided 2026-10-12). Player, Quests, QuestGiver and Bosses are null until
        // StartNewGame() or a successful LoadGame().

        /// <summary>
        /// The state the game is in right now. Read this on start-up and after a load to pick
        /// the scene; listen to StateChanged for every change after that.
        /// </summary>
        public GameState CurrentState => _currentState;

        /// <summary>
        /// The player: stats, equipped gear, ability, gold and inventory (Player.Inventory).
        /// </summary>
        public Player Player => _player;

        /// <summary>
        /// The party: every recruited companion (RecruitedCompanions), each fighting or benched.
        /// </summary>
        public Entities.NPCs.Companions.PartyManager Party => _partyManager;

        /// <summary>
        /// The world map: nodes, connections and the player's current node.
        /// </summary>
        public MapManager Map => _mapManager;

        /// <summary>
        /// Every quest, the tracked quest, and accept/complete/claim.
        /// </summary>
        public QuestManager Quests => _questManager;

        /// <summary>
        /// The NPC who hands out the boss quests.
        /// </summary>
        public QuestGiver QuestGiver => _questGiver;

        /// <summary>
        /// The bosses, which ones are beaten, and which one is next in the story order.
        /// </summary>
        public Entities.Enemies.Bosses.BossManager Bosses => _bossManager;

        /// <summary>
        /// The current settings. Replaced by the save's settings on LoadGame(), so read it
        /// through this property each time instead of keeping a reference.
        /// </summary>
        public GameSettings Settings => _gameSettings;

        private GlobalSettings _globalSettings;

        /// <summary>
        /// The settings shared by every save and the title screen - audio, text speed, display
        /// options, confirmations (split 2026-12-16). Read from the settings file the first time
        /// it's asked for (the defaults if there's none); GlobalSettingsLoadError says if the file
        /// couldn't be read. Change the values here, then SaveGlobalSettings.
        /// </summary>
        public GlobalSettings GlobalSettings
        {
            get
            {
                if (_globalSettings == null)
                {
                    _globalSettings = Data.GlobalSettingsStore.Load(out string error);
                    GlobalSettingsLoadError = error;
                }
                return _globalSettings;
            }
        }

        /// <summary>Why the settings file couldn't be read (the defaults are in use), or null.</summary>
        public string GlobalSettingsLoadError { get; private set; }

        /// <summary>
        /// Write the global settings to their file. False with a message (for a pop-up) if it failed.
        /// TODO-GODOT: call when the settings screen closes.
        /// </summary>
        public bool SaveGlobalSettings(out string error)
        {
            return Data.GlobalSettingsStore.Save(GlobalSettings, out error);
        }

        /// <summary>
        /// An older save still carries the global settings: the first time one is loaded with no
        /// settings file yet, its values become the global settings and the file is written
        /// (decided 2026-11-24, built 2026-12-16). Does nothing once the file exists or for a
        /// newer save (null). True if it seeded them.
        /// </summary>
        internal bool SeedGlobalSettingsFromOldSave(GlobalSettings fromOldSave)
        {
            if (fromOldSave == null || Data.GlobalSettingsStore.Exists()) return false;

            GlobalSettings.CopyFrom(fromOldSave);
            SaveGlobalSettings(out _); // Best effort - a failed write just tries again next load
            return true;
        }

        /// <summary>
        /// The numbers for this save's difficulty - enemy strength, XP and gold multipliers,
        /// danger ratings (e.g. for a "Deadly" tag on a boss). Always matches Settings.Difficulty;
        /// replaced on a new game and on LoadGame(), so read it through this property each time.
        /// </summary>
        public DifficultyScaler Difficulty => _combatManager.DifficultyScaler;

        /// <summary>
        /// The statistics for this save file (read only on screen). Replaced on LoadGame(),
        /// same as Settings.
        /// </summary>
        public StatisticsTracker Statistics => _statistics;

        /// <summary>
        /// Whether the final boss has been beaten on this save. A completed save loads to just
        /// before the final boss, so the player can keep playing or fight it again.
        /// </summary>
        public bool IsGameCompleted => _gameCompleted;

        /// <summary>
        /// Whether the opening tutorial (intro + the Skarn fight) has been won. Saving is
        /// refused until it has, so the save screen can grey out its button while this is false.
        /// Always true after a load - a save only exists once the tutorial is done.
        /// </summary>
        public bool IsTutorialCompleted => _tutorialCompleted;

        /// <summary>
        /// Why the last save failed, for a pop-up (null if it worked). Set by SaveGame() and by
        /// the save written when the final boss is beaten.
        /// </summary>
        public string LastSaveError { get; private set; }

        /// <summary>
        /// Why the last OpenShop/OpenBlacksmith was refused, for a pop-up - e.g. "closed for
        /// the night". Null if it opened (or was refused for a reason with no message, such as
        /// being called from the wrong screen).
        /// </summary>
        public string LastRefusalReason { get; private set; }

        /// <summary>
        /// The day/night clock: the phase (IsNight) and the time left. Replaced on a new game
        /// and on LoadGame(), so read it through this property each time, and listen to
        /// DayPhaseChanged rather than to the clock's own event.
        /// </summary>
        public DayNightCycle DayNight => _dayNight;

        /// <summary>
        /// Fired with the new phase whenever day turns to night or back.
        /// TODO-GODOT: tint the map darker at night, and respawn the area's enemies if wanted.
        /// </summary>
        public event Action<DayPhase> DayPhaseChanged;

        /// <summary>The message handed back when a shop or the blacksmith is closed at night.</summary>
        public const string ClosedForTheNightMessage = "It's closed for the night. Come back in the morning.";

        /// <summary>
        /// Fired whenever the game state changes (old state, new state) via ChangeState/PushState/PopState.
        /// TODO-GODOT: subscribe to this instead of polling the current state.
        /// </summary>
        public event Action<GameState, GameState> StateChanged;

        /// <summary>
        /// Fired with the chapter number when a story quest is completed (Phase 8 step 5).
        /// TODO-GODOT: play that chapter's closing scene, if it has one.
        /// </summary>
        public event Action<int> StoryChapterFinished;

        /// <summary>
        /// Fired once the last story chapter (the one before the final boss) is completed - the
        /// story's big moment before the end. TODO-GODOT: play its scene. See to_do_list.md 🤫.
        /// </summary>
        public event Action FinalChapterFinished;

        /// <summary>
        /// When true, each boss after the first can only be fought once the story quest before
        /// it is done (StoryQuests.StoryAllowsBoss). Off until the story quests are written -
        /// placeholders have nothing to finish them yet (Phase 8 step 5).
        /// </summary>
        public bool StoryGatesBosses { get; set; } = false;

        // === Constructor ===
        public GameManager()
        {
            Instance = this;

            _stateStack = new Stack<GameState>();
            _activeOverworldEnemies = new List<World.OverworldEnemySpawn>();
            _partyManager = new Entities.NPCs.Companions.PartyManager();
            _gameStartup = new GameStartup();
            _tutorialManager = new TutorialManager();

            var systems = _gameStartup.InitializeSystems();
            _rngManager = systems.RngManager;
            _gameSettings = systems.GameSettings;
            // (statistics set below, once the combat manager exists to listen to)
            _mapManager = systems.MapManager;
            _combatManager = systems.CombatManager;
            _combatManager.CombatFinished += OnFightFinishedForQuests; // Unlock-quest progress (Phase 8 step 2)
            _combatManager.EnchantsEmpoweredSource = () => GetEnchantTier() >= Items.Enchanting.EmpoweredTier; // Phase 8 step 3
            SetStatistics(systems.Statistics);

            SetDayNight(new DayNightCycle());
            StateChanged += OnStateChangedForClock;

            _currentState = GameState.MainMenu;
            _isRunning = true;
        }

        // ------------------------------------------------------------------
        // Day and night (2026-11-25 - rules in DayNightCycle)
        // ------------------------------------------------------------------

        private void SetDayNight(DayNightCycle cycle)
        {
            if (_dayNight != null) _dayNight.PhaseChanged -= OnDayPhaseChanged;
            _dayNight = cycle ?? new DayNightCycle();
            _dayNight.PhaseChanged += OnDayPhaseChanged;
        }

        private void OnDayPhaseChanged(DayPhase phase) => DayPhaseChanged?.Invoke(phase);

        // ------------------------------------------------------------------
        // Game events and statistics (2026-12-01)
        // ------------------------------------------------------------------

        /// <summary>
        /// The one stream of non-combat game events (gold, XP, level-ups, equipping, shops, the
        /// blacksmith, quests, saving and loading). Never replaced, so a listener subscribes
        /// once. Fights have their own stream (CombatManager.CombatEventOccurred).
        /// </summary>
        public GameEvents Events => _gameEvents;
        private readonly GameEvents _gameEvents = new GameEvents();

        /// <summary>Swap in a statistics tracker, moving the listening over from the old one.</summary>
        private void SetStatistics(StatisticsTracker statistics)
        {
            _statistics?.Disconnect();
            _statistics = statistics ?? new StatisticsTracker();
            _statistics.Connect(_combatManager, _gameEvents);
        }

        /// <summary>Swap in the player, moving the listening over from the old one.</summary>
        private void SetPlayer(Player player)
        {
            if (_player != null)
            {
                _player.GoldChanged -= OnPlayerGoldChanged;
                _player.ExperienceGained -= OnPlayerExperienceGained;
                _player.LeveledUp -= OnPlayerLeveledUp;
                _player.WeaponEquipped -= OnPlayerWeaponEquipped;
                _player.ArmorEquipped -= OnPlayerArmorEquipped;
            }
            _player = player;
            if (_player != null)
            {
                _player.GoldChanged += OnPlayerGoldChanged;
                _player.ExperienceGained += OnPlayerExperienceGained;
                _player.LeveledUp += OnPlayerLeveledUp;
                _player.WeaponEquipped += OnPlayerWeaponEquipped;
                _player.ArmorEquipped += OnPlayerArmorEquipped;
            }
        }

        /// <summary>Swap in the quest manager, moving the listening over from the old one.</summary>
        private void SetQuestManager(QuestManager questManager)
        {
            if (_questManager != null) _questManager.QuestStateChanged -= OnQuestStateChanged;
            _questManager = questManager;
            if (_questManager != null) _questManager.QuestStateChanged += OnQuestStateChanged;
        }

        private void OnPlayerGoldChanged(int change) =>
            _gameEvents.Raise(change >= 0 ? GameEventType.GoldEarned : GameEventType.GoldSpent, amount: Math.Abs(change));
        private void OnPlayerExperienceGained(int xp) => _gameEvents.Raise(GameEventType.ExperienceGained, amount: xp);
        private void OnPlayerLeveledUp(int level) => _gameEvents.Raise(GameEventType.LeveledUp, level: level);
        private void OnPlayerWeaponEquipped(Items.Weapon weapon) => _gameEvents.Raise(GameEventType.WeaponEquipped, level: weapon.Level, item: weapon);
        private void OnPlayerArmorEquipped(Items.Armor armor) => _gameEvents.Raise(GameEventType.ArmorEquipped, level: armor.Level, item: armor);

        private void OnQuestStateChanged(string questId, QuestState state)
        {
            var type = state switch
            {
                QuestState.Accepted => GameEventType.QuestAccepted,
                QuestState.Completed => GameEventType.QuestCompleted,
                QuestState.Claimed => GameEventType.QuestClaimed,
                _ => (GameEventType?)null
            };
            if (type.HasValue) _gameEvents.Raise(type.Value, name: questId);
        }

        /// <summary>
        /// Real time passing. The clock only runs while the player is in the world (Playing):
        /// fights, dialogue, cutscenes, menus, shops, the bag and the pause screen all stop it.
        /// TODO-GODOT: call this every frame (_Process) with the frame's delta in seconds.
        /// </summary>
        public void AdvanceClock(double seconds)
        {
            if (_currentState != GameState.Playing) return;
            _dayNight.Advance(seconds);
        }

        /// <summary>
        /// Switch day/night by hand - the rest menu at an inn or a save campsite. Flips the
        /// phase and starts a full countdown. Only from the world. Returns false if refused.
        /// TODO: only allow it at an inn or a campsite once the fixed map places them; it goes
        /// in the same rest menu as Rest() (to-do "Rest() becomes an inn-based mechanic").
        /// </summary>
        public bool SwitchDayNight()
        {
            if (_currentState != GameState.Playing) return false;
            _dayNight.SwitchPhase();
            return true;
        }

        // A fight (and the tutorial on top of it), a conversation or a cutscene - when one ends
        // for good, the clock gets its -60 to +60 second roll
        private static bool IsRollingPause(GameState state) =>
            state == GameState.Combat || state == GameState.Tutorial
            || state == GameState.Dialogue || state == GameState.Cutscene;

        private void OnStateChangedForClock(GameState oldState, GameState newState)
        {
            // Not over yet: going from one rolling pause straight into another (the intro into
            // the tutorial fight, the tutorial overlay back to its fight), or opening something
            // on top of it (the pause menu during a fight) - the roll waits for the real end
            if (!IsRollingPause(oldState) || IsRollingPause(newState)) return;
            if (_stateStack.Count > 0 && _stateStack.Peek() == oldState) return;

            _dayNight.RollAfterPause();
        }

        /// <summary>
        /// Change to a new state, pushing current state onto stack
        /// Use this when you want to be able to return to previous state
        /// </summary>
        public void PushState(GameState newState)
        {
            var oldState = _currentState;
            _stateStack.Push(_currentState);
            _currentState = newState;
            StateChanged?.Invoke(oldState, newState);
        }

        /// <summary>
        /// Return to the previous state
        /// </summary>
        public void PopState()
        {
            if (_stateStack.Count > 0)
            {
                var oldState = _currentState;
                _currentState = _stateStack.Pop();
                StateChanged?.Invoke(oldState, _currentState);
            }
        }

        /// <summary>
        /// Change to a new state without saving previous state
        /// Use this for one-way transitions (like MainMenu -> Playing)
        /// </summary>
        public void ChangeState(GameState newState)
        {
            var oldState = _currentState;
            _currentState = newState;
            StateChanged?.Invoke(oldState, newState);
        }

        /// <summary>
        /// Start a brand new game. TODO-GODOT: call this from the character-creation scene
        /// once it's collected name/difficulty/ability/gender via UI (see Player.GetAvailableAbilities()
        /// for the choices to present). The player always starts with the Woodcutter's Axe
        /// (GameStartup.StartingWeaponName - no weapon choice, decided 2026-12-14).
        /// </summary>
        public void StartNewGame(string playerName, DifficultyLevel difficulty, Abilities.Ability ability, PlayerGender gender = PlayerGender.Male)
        {
            ResetPlaythrough();

            var result = _gameStartup.CreateNewGame(playerName, difficulty, ability, _rngManager, _mapManager, _gameSettings, gender);

            SetPlayer(result.Player);
            _bossManager = result.BossManager;
            SetQuestManager(result.QuestManager);
            _questGiver = result.QuestGiver;
            _combatManager.Difficulty = difficulty; // Harder difficulties lower the party's hit chance

            // This save's spell costs - the difficulty extra is rolled once, here (a save's
            // difficulty never changes; fights don't roll it, as the tutorial caps its difficulty)
            _player.SpellCosts.EnsureRolled(difficulty, _rngManager);

            ChangeState(GameState.Cutscene); // Opening intro; FinishIntro() then starts the tutorial fight
            _isRunning = true;
        }

        /// <summary>
        /// End the opening intro cutscene: the starter companion joins and the tutorial fight
        /// against Skarn begins.
        /// TODO-GODOT: call this when the intro scene finishes (or is skipped).
        /// </summary>
        public void FinishIntro()
        {
            RecruitStarterCompanion();
            BeginEagleBearEncounter();
        }

        /// <summary>
        /// Recruit the tutorial's starter companion into the party, before the Eagle Bear fight.
        /// TODO-GODOT: call this from the tutorial/story scene once the player continues past the intro.
        /// </summary>
        public void RecruitStarterCompanion()
        {
            // A replayed tutorial (IsReplayingTutorial) comes back through FinishIntro - he's already in
            if (_partyManager.RecruitedCompanions.Any(c => c is Entities.NPCs.Companions.CompanionChance)) return;
            _partyManager.RecruitCompanion(_player, _tutorialManager.GetStarterCompanion());
        }

        /// <summary>
        /// True after the tutorial fight was lost (decided 2026-11-23: a loss replays it rather
        /// than Game Over). The game is back in Cutscene with the party healed.
        /// TODO-GODOT: show just the encounter text (TutorialManager.GetEncounterIntroText), not
        /// the whole intro, then call FinishIntro() to fight again. Cleared when the fight starts.
        /// </summary>
        public bool IsReplayingTutorial { get; private set; }

        /// <summary>
        /// Begin the tutorial's first boss fight (Skarn, the Eagle Bear). The game goes into
        /// Combat with the Tutorial state pushed on top while the lessons run; once every
        /// action has been tried the overlay pops back to plain Combat, and the end of the
        /// fight goes to Playing (decided 2026-10-28).
        /// Normally reached through FinishIntro().
        /// TODO-GODOT: during this fight, submit actions via GameManager.Instance.Tutorial.TrySubmitAction(...)
        /// instead of Combat.SubmitPlayerAction(...) directly.
        /// </summary>
        public void BeginEagleBearEncounter()
        {
            var eagleBear = _tutorialManager.CreateEagleBearEncounter(_bossManager);

            // A new player starts with no items, so give one for the tutorial's "use an item"
            // step (core/ to-do 1, decided 2026-10-13) - unless a replay still has it
            var honeyDrop = Items.ItemDatabase.GetConsumable("honey drop"); // Was a Minor Health Potion (sweets - 2026-12-02)
            if (!_player.Inventory.GetConsumables().Any(c => c.Name == honeyDrop.Name && c.Quantity > 0))
            {
                _player.Inventory.AddItem(honeyDrop);
            }
            IsReplayingTutorial = false;

            ChangeState(GameState.Combat);
            PushState(GameState.Tutorial);

            void OnLessonsFinished()
            {
                _tutorialManager.ActionLessonsFinished -= OnLessonsFinished;
                if (_currentState == GameState.Tutorial)
                {
                    PopState(); // Back to plain Combat - the fight carries on
                }
            }

            void OnCombatFinished(CombatResult result)
            {
                _tutorialManager.ActionLessonsFinished -= OnLessonsFinished;

                // Back to the save's real difficulty after the capped tutorial fight
                _combatManager.Difficulty = _gameSettings.Difficulty;

                // The fight can end before every lesson is done (e.g. Chance lands the last hit)
                if (_currentState == GameState.Tutorial)
                {
                    PopState();
                }

                // Tutorial complete (or lost) - the tutorial refuses Flee, so only win/lose happen.
                // Only a win finishes it; a loss replays it (decided 2026-11-23 - not Game Over):
                // the party is healed and the game goes back to the Cutscene before the fight.
                if (result.Outcome == CombatOutcome.Won)
                {
                    _tutorialCompleted = true;
                    _questManager?.NotifyBossDefeated(eagleBear.BossId);
                    _questManager?.UpdateBossQuestVisibility(_bossManager); // The next boss's quest shows now
                    ChangeState(GameState.Playing);
                }
                else
                {
                    HealPartyForTutorialReplay();
                    IsReplayingTutorial = true;
                    ChangeState(GameState.Cutscene);
                }
            }

            _tutorialManager.ActionLessonsFinished += OnLessonsFinished;
            WatchFightEnd(OnCombatFinished);

            // The tutorial fight is capped at Hard (decided 2026-11-23): Normal numbers on Normal,
            // Hard numbers on Difficult and Unfair. The party's max health stays the save's own.
            _combatManager.Difficulty = DifficultyScaler.GetTutorialDifficulty(_gameSettings.Difficulty);

            // Chance revives the player once; a second fall loses (FightRules.Tutorial)
            _combatManager.StartCombat(_player, new List<Entities.Enemies.EnemyBase> { eagleBear }, _partyManager.RecruitedCompanions, _bossManager, FightRules.Tutorial);
        }

        /// <summary>Before a replayed tutorial fight: the player and companions back to full, no effects left over.</summary>
        private void HealPartyForTutorialReplay()
        {
            foreach (var member in new List<Entities.Entity> { _player }.Concat(_partyManager.RecruitedCompanions))
            {
                member.ActiveEffects.Clear();
                member.Health = member.MaxHealth;
            }
        }

        /// <summary>
        /// Every save on disk, newest first, for the load screen (2026-12-16): name, level, date,
        /// play time, difficulty, bosses beaten, the "Completed" marker (IsCompleted) and a
        /// statistics summary (Stats). A save that can't be read is left out. Empty with none.
        /// TODO-GODOT: the load screen lists these.
        /// </summary>
        public List<Data.SaveFileInfo> GetSaveSlots()
        {
            return Data.SaveManager.GetAllSaveFiles()
                .Select(Data.SaveManager.GetSaveFileInfo)
                .Where(info => info != null)
                .OrderByDescending(info => info.SaveDate)
                .ToList();
        }

        /// <summary>
        /// Load a saved game from the given slot. The previous playthrough is wiped first
        /// (ResetPlaythrough), then everything is filled in from the file. Returns false if
        /// there is no save there or it could not be read - then nothing is wiped and the game
        /// stays where it was; the load screen shows the message.
        /// Data.SaveManager.SaveExists()/GetSaveFileInfo() list what is in each slot.
        /// </summary>
        public bool LoadGame(string saveSlotName = "save1")
        {
            // Read the save into a fresh map first - the current game is only wiped once the
            // file has been read, so a bad save never costs the player the game they're in
            var loadedMap = new MapManager();
            var result = _gameStartup.LoadGame(saveSlotName, _rngManager, loadedMap);

            if (result.Success)
            {
                ResetPlaythrough(loadedMap);

                SetPlayer(result.Player);
                _gameSettings = result.GameSettings;
                _combatManager.Difficulty = _gameSettings.Difficulty; // Harder difficulties lower the party's hit chance

                SeedGlobalSettingsFromOldSave(result.LegacyGlobalSettings);
                _player.SpellCosts.EnsureRolled(_gameSettings.Difficulty, _rngManager); // Only rolls for a save made before spells
                SetStatistics(result.Statistics);
                _bossManager = result.BossManager;
                SetQuestManager(result.QuestManager);
                _questGiver = result.QuestGiver;
                _gameCompleted = result.GameCompleted;
                // A save can only be made after the tutorial, so a loaded game never goes back
                // through it (SaveData.TutorialCompleted is always true; even a hand-edited false
                // is ignored, so it can't lock the player out of saving)
                _tutorialCompleted = true;
                _partyManager.RestoreRoster(result.Companions);
                _partyManager.Recruitment.Restore(result.CompanionsMet, result.CompanionsDeclined, result.Companions);
                _partyManager.FixFormation(_player); // Old saves have no slots - place everyone
                SetDayNight(result.DayNight);
                _openedChests.Clear();
                foreach (var chest in result.OpenedChests) _openedChests[chest.Key] = chest.Value;
                _currentSaveSlot = saveSlotName;
                _gameEvents.Raise(GameEventType.GameLoaded);

                ChangeState(GameState.Playing);
                _isRunning = true;
                return true;
            }

            // Nothing was wiped and the state is left alone, so the player stays where they
            // were (the main menu, or the game they loaded from)
            return false;
        }

        /// <summary>
        /// Wipe everything that belongs to a playthrough, so nothing from the previous game
        /// carries into the next one (core/ to-do 5, decided 2026-11-03). Both StartNewGame()
        /// and LoadGame() run this first - a load then fills everything back in from the file.
        /// Kept on purpose: the player's preferences in Settings (volume, text speed and so on)
        /// carry over to a new game; only Difficulty is set per save. A load still takes the
        /// save's preferences, since the save is the only place they are stored for now.
        /// Systems are replaced with new objects rather than cleared, so anything added to
        /// them later is reset too without having to remember it here.
        /// </summary>
        private void ResetPlaythrough(MapManager map = null)
        {
            // A fight left running (e.g. quit to the main menu mid-fight) is dropped, and its
            // end handler taken off so it can't fire on the next game's first fight
            StopWatchingFightEnd();
            _combatManager.AbandonCombat();

            // The playthrough itself - set again by the new game or the load
            SetPlayer(null);
            _bossManager = null;
            SetQuestManager(null);
            _questGiver = null;

            _partyManager = new Entities.NPCs.Companions.PartyManager();
            PendingCompanionOffer = null;
            _apprenticeFight = (0, new List<Entities.Enemies.EnemyBase>());
            SetStatistics(new StatisticsTracker());
            _tutorialManager = new TutorialManager();
            _mapManager = map ?? new MapManager();
            _activeOverworldEnemies = new List<World.OverworldEnemySpawn>();
            _stateStack = new Stack<GameState>();
            SetDayNight(new DayNightCycle()); // A new game starts at day
            _armyCamp = null;
            LastRefusalReason = null;
            CurrentShop = null;
            CurrentBlacksmith = null;
            CurrentSpellTeacher = null;
            CurrentDialogueNpc = null;

            Entities.NPCs.ShopKeeper.ClearAllShops();
            _rngManager.ResetStatistics();

            _gameCompleted = false;
            _tutorialCompleted = false;
            _preFinalBossSnapshot = null;
            _openedChests.Clear(); // A new playthrough has every chest closed
            _currentSaveSlot = null;
            LastSaveError = null;
        }

        /// <summary>
        /// Run the given handler once, when the fight about to start ends. Replaces any
        /// handler still waiting from an earlier fight.
        /// </summary>
        private void WatchFightEnd(Action<CombatResult> onFinished)
        {
            StopWatchingFightEnd();

            void Handler(CombatResult result)
            {
                StopWatchingFightEnd();
                onFinished(result);
            }

            _fightEndHandler = Handler;
            _combatManager.CombatFinished += _fightEndHandler;
        }

        private void StopWatchingFightEnd()
        {
            if (_fightEndHandler != null)
            {
                _combatManager.CombatFinished -= _fightEndHandler;
                _fightEndHandler = null;
            }
        }

        /// <summary>
        /// Main game loop - runs until player quits
        /// </summary>
        public void Run()
        {
            while (_isRunning)
            {
                switch (_currentState)
                {
                    case GameState.MainMenu:
                        ShowMainMenu();
                        break;
                    
                    case GameState.Playing:
                        GameLoop();
                        break;
                    
                    case GameState.Paused:
                        ShowPauseMenu();
                        break;
                    
                    case GameState.GameOver:
                        HandleGameOver();
                        break;
                }
            }
            
            // Console.WriteLine("\nThanks for playing!"); // TODO-GODOT: not needed once this loop moves to Godot
        }

        /// <summary>
        /// Main gameplay loop - exploration and navigation
        /// TODO-GODOT: this text-menu dispatch is a stub until Godot scene/input wiring exists.
        /// The action methods below (Explore, Rest, SaveGame, and the Open/Close pairs for the
        /// party menu, quest giver, quest log and statistics) are still valid and will be called by
        /// player movement/interaction signals (walking onto an encounter tile, pressing an interact
        /// key near an NPC, opening a UI panel, etc.) instead of a numbered console choice.
        /// Boss challenges no longer go through a menu at all - the player finds
        /// bosses by roaming, same as regular overworld encounters.
        /// </summary>
        private void GameLoop()
        {
            // === TEXT-BASED VERSION (kept for reference, not called until Godot wiring replaces it) ===
            // Console.WriteLine("\n=== Current Status ===");
            // Console.WriteLine($"Location: {_mapManager.GetCurrentLocationName()}");
            // Console.WriteLine($"Health: {_player.Health}/{_player.MaxHealth}");
            // Console.WriteLine($"Gold: {_player.Gold}");
            // Console.WriteLine($"Level: {_player.Level}");
            //
            // Console.WriteLine("\n=== What do you want to do? ===");
            // Console.WriteLine("1. Explore (encounter enemies/find loot)");
            // Console.WriteLine("2. View Inventory");
            // Console.WriteLine("3. View Stats");
            // Console.WriteLine("4. Rest (restore health)");
            // Console.WriteLine("5. Save Game");
            // Console.WriteLine("6. Pause Menu");
            // Console.WriteLine("7. ⚔️  Boss Challenges (Boss Fights)");
            // Console.WriteLine("8. 📋 Quest Giver (Boss Quests)");
            // Console.WriteLine("9. 📌 Job Board (Other Quests)");
            // Console.WriteLine("10. 📖 Quest Log");
            // Console.WriteLine("11. 📊 Statistics");
            // Console.WriteLine("12. Quit");
            //
            // Console.Write("\nChoice: ");
            // string choice = Console.ReadLine();
            //
            // switch (choice)
            // {
            //     case "1":
            //         Explore();
            //         break;
            //     case "2":
            //         OpenInventory();
            //         break;
            //     case "3":
            //         OpenStats();
            //         break;
            //     case "4":
            //         Rest();
            //         break;
            //     case "5":
            //         SaveGame();
            //         break;
            //     case "6":
            //         PushState(GameState.Paused); // Save current state and go to pause
            //         break;
            //     case "7":
            //         // Removed - champions are found by roaming, not picked from a menu
            //         break;
            //     case "8":
            //         _questGiver.Interact();
            //         break;
            //     case "9":
            //         Menus.JobBoard.DisplayJobBoard(_questManager);
            //         break;
            //     case "10":
            //         _questManager.DisplayQuestLog();
            //         Console.WriteLine("\nPress any key to continue...");
            //         Console.ReadKey();
            //         break;
            //     case "11":
            //         Menus.StatisticsMenu.DisplayStatisticsMenu(_statistics);
            //         break;
            //     case "12":
            //         _isRunning = false;
            //         break;
            //     default:
            //         Console.WriteLine("Invalid choice. Try again.");
            //         break;
            // }
            // === END TEXT-BASED VERSION ===
        }

        /// <summary>
        /// Explore the current area - will be replaced by movement system in 2D
        /// For text-based: simplified encounter trigger
        /// For Godot: this becomes player movement detection of events on map
        /// </summary>
        private void Explore()
        {
            // === TEXT-BASED VERSION (comment out when moving to Godot) ===
            // TODO-GODOT: flavor text -> exploration textbox/popup
            GameLog.Write("\nYou venture deeper into the unknown...\n");
            
            // Simple encounter roll for console testing
            int encounterRoll = _rngManager.Roll(1, 100);
            
            if (encounterRoll <= 60) // 60% chance for combat
            {
                TriggerCombatEncounter();
            }
            else if (encounterRoll <= 85) // 25% chance for loot
            {
                TriggerLootEvent();
            }
            else // 15% chance for nothing
            {
                GameLog.Write("You find nothing of interest...");
            }
            // === END TEXT-BASED VERSION ===
            
            // === FOR GODOT: This method will be called by MapManager when player
            // === moves to a new node/location with an event
        }

        /// <summary>
        /// Spawn an enemy based on player level
        /// </summary>
        private Entities.Enemies.EnemyBase SpawnEnemy()
        {
            // Enemy level should be close to player level
            int enemyLevel = Math.Max(1, _player.Level + _rngManager.Roll(-1, 2));

            // Roll for enemy type based on rarity
            int roll = _rngManager.Roll(1, 100);

            Entities.Enemies.EnemyBase enemy;
            if (roll <= 70) // 70% chance for Goblin (common)
            {
                enemy = new Entities.Enemies.EnemyTypes.Goblin(enemyLevel);
            }
            else if (roll <= 95) // 25% chance for Bandit (elite)
            {
                enemy = new Entities.Enemies.EnemyTypes.Bandit(enemyLevel);
            }
            else // 5% chance for Dragon (boss)
            {
                enemy = new Entities.Enemies.EnemyTypes.Dragon(enemyLevel);
            }

            // Spawned at night: tougher and pays more. It stays a night enemy even if day comes
            // before it is fought. TODO: the area's night spawn list, once the spawn lists exist.
            if (_dayNight.IsNight)
            {
                DayNightCycle.MakeNightEnemy(enemy);
            }

            return enemy;
        }

        /// <summary>
        /// Get the min/max number of overworld enemies that can spawn in a given location type.
        /// Safe/non-combat locations (Town, RestSite, TreasureRoom, BossRoom) never spawn wandering enemies.
        /// </summary>
        private (int min, int max) GetEncounterSpawnRange(World.LocationType type)
        {
            return type switch
            {
                World.LocationType.Forest => (2, 5),
                World.LocationType.Cave => (2, 5),
                World.LocationType.Mountain => (1, 4),
                World.LocationType.Ruins => (1, 3),
                World.LocationType.Crossroads => (1, 3),
                _ => (0, 0)
            };
        }

        /// <summary>
        /// Spawn a random number of overworld enemies in the player's current route/area.
        /// TODO-GODOT: call this whenever the player arrives at a new route/area.
        /// </summary>
        public void SpawnOverworldEncounters()
        {
            _activeOverworldEnemies.Clear();

            var currentNode = _mapManager.GetCurrentNode();
            if (currentNode == null) return;

            var (min, max) = GetEncounterSpawnRange(currentNode.Type);
            if (max <= 0) return;

            int count = _rngManager.Roll(min, max);
            for (int i = 0; i < count; i++)
            {
                var enemy = SpawnEnemy();
                _activeOverworldEnemies.Add(new World.OverworldEnemySpawn(enemy, _rngManager));
            }
        }

        /// <summary>
        /// Get the enemies currently spawned in the player's route/area.
        /// TODO-GODOT: used by the route scene to place/move a visible enemy per spawn.
        /// </summary>
        public List<World.OverworldEnemySpawn> GetActiveOverworldEnemies()
        {
            return _activeOverworldEnemies;
        }

        /// <summary>
        /// Spawn one overworld enemy for a hand-placed spot in an area scene (an enemy marker),
        /// rather than the random count SpawnOverworldEncounters() rolls for a map node. The
        /// enemy is picked the normal way (SpawnEnemy) and joins the active list, so touching
        /// it goes through OnOverworldEnemyHitboxCollision like any other spawn.
        /// </summary>
        public World.OverworldEnemySpawn SpawnOverworldEnemy()
        {
            var spawn = new World.OverworldEnemySpawn(SpawnEnemy(), _rngManager);
            _activeOverworldEnemies.Add(spawn);
            return spawn;
        }

        /// <summary>
        /// Has this overworld enemy decided to charge the player? Rolls through the game's
        /// RNGManager (so it follows the player's RNG setting like every other roll). The
        /// area scene calls this every so often with the live distance, in ground squares;
        /// once it returns true it stays true (OverworldEnemySpawn.IsCharging).
        /// </summary>
        public bool EvaluateOverworldCharge(World.OverworldEnemySpawn spawn, float distanceToPlayer)
        {
            return spawn != null && spawn.EvaluateCharge(distanceToPlayer, _rngManager);
        }

        /// <summary>
        /// Resolve an overworld enemy's hitbox colliding with the player's hitbox into a real combat encounter.
        /// TODO-GODOT: call this from the player's Area2D collision signal when it overlaps an overworld enemy's hitbox.
        /// </summary>
        public void OnOverworldEnemyHitboxCollision(World.OverworldEnemySpawn spawn)
        {
            if (spawn == null || !_activeOverworldEnemies.Contains(spawn)) return;

            _activeOverworldEnemies.Remove(spawn);
            TriggerCombatEncounter(spawn.Enemy);
        }

        /// <summary>
        /// Trigger a combat encounter - called by Explore() or MapManager
        /// This method works for both text-based AND Godot versions
        /// </summary>
        public void TriggerCombatEncounter(Entities.Enemies.EnemyBase enemy = null)
        {
            // Use the given enemy (e.g. from an overworld spawn) or spawn a fresh one
            enemy ??= SpawnEnemy();

            // The touched enemy brings its group (World.EncounterSize - 2026-12-16)
            var enemies = World.EncounterSize.BuildGroup(enemy, _player.Level, _gameSettings.Difficulty, _rngManager);

            // TODO-GODOT: enemy intro/description -> combat scene intro textbox
            GameLog.Write(enemies.Count == 1 ? $"A {enemy.Name} appears!\n" : $"{enemies.Count} {enemy.Name}s appear!\n");
            GameLog.Write(enemy.GetDescription());

            ChangeState(GameState.Combat); // Combat always enters from Playing and returns to Playing/GameOver

            // Won, party fled or the enemy fled - back to the overworld. Only a loss
            // (the whole party down) is Game Over.
            WatchFightEnd(result => ChangeState(result.Outcome == CombatOutcome.Lost ? GameState.GameOver : GameState.Playing));

            // CombatManager handles the actual combat (including XP and loot rewards)
            _combatManager.StartCombat(_player, enemies, _partyManager.RecruitedCompanions);
        }

        /// <summary>
        /// Open a treasure chest - called by Explore() or MapManager. Rolls the chest loot
        /// table, adds the gold and every item that fits to the bag, and returns what
        /// happened so the frontend can show a loot popup. Items that don't fit (bag full)
        /// come back in ItemsLeftBehind and stay in the chest.
        /// TODO-GODOT: show the returned loot in a popup; keep ItemsLeftBehind on the chest
        /// so the player can come back for them.
        /// </summary>
        public Progression.LootResult TriggerLootEvent()
        {
            // Chest loot rolls through RNGManager (via the adapter) so it respects the
            // player's chosen RNG algorithm and counts toward RNG statistics, same as
            // every other roll in the game.
            var rngAdapter = new Systems.RNGManagerRandomAdapter(_rngManager);
            var lootGenerator = new Progression.LootGenerator(rngAdapter);
            var lootTable = Progression.LootTableTemplates.CreateChestLoot();
            var loot = lootGenerator.GenerateLoot(lootTable, _player.Level);

            _player.AddGold(loot.Gold);

            foreach (var item in loot.Items.ToList())
            {
                // All or nothing - anything that doesn't fit (bag full, or a stack would go
                // over 99) stays in the chest; the inventory's ItemNotAdded event tells the player
                if (!_player.AddToInventory(item))
                {
                    loot.Items.Remove(item);
                    loot.ItemsLeftBehind.Add(item);
                }
            }

            return loot;
        }

        // ----- Chests remembered in the save (2026-12-16) -----

        // Opened chests by ChestId, with what's still in them because the bag was full
        private readonly Dictionary<string, List<Items.Item>> _openedChests = new Dictionary<string, List<Items.Item>>();

        /// <summary>True if this chest was opened in this playthrough (saved with the game).</summary>
        public bool IsChestOpened(string chestId) => chestId != null && _openedChests.ContainsKey(chestId);

        /// <summary>What's still in an opened chest (the bag was full), or empty.</summary>
        public IReadOnlyList<Items.Item> GetChestLeftovers(string chestId) =>
            chestId != null && _openedChests.TryGetValue(chestId, out var left) ? left : (IReadOnlyList<Items.Item>)Array.Empty<Items.Item>();

        /// <summary>
        /// Open a chest by its id: the loot is rolled and given like TriggerLootEvent, and the
        /// chest is remembered as opened - with anything left behind - in the save. Null (with
        /// LastRefusalReason) for a chest already opened or no id / no game.
        /// TODO-GODOT: Chest.cs calls this (and TakeFromChest) instead of keeping its own
        /// WorldSession memory, so opened chests survive saving and loading.
        /// </summary>
        public Progression.LootResult OpenChest(string chestId)
        {
            LastRefusalReason = null;
            if (_player == null || string.IsNullOrEmpty(chestId))
            {
                LastRefusalReason = "There's nothing to open.";
                return null;
            }
            if (IsChestOpened(chestId))
            {
                LastRefusalReason = "This chest is already open.";
                return null;
            }

            var loot = TriggerLootEvent();
            _openedChests[chestId] = new List<Items.Item>(loot.ItemsLeftBehind);
            return loot;
        }

        /// <summary>
        /// Take what's left in an opened chest: every item that fits goes to the bag, the rest
        /// stays. Returns the items taken (empty if nothing fit or nothing was left).
        /// </summary>
        public List<Items.Item> TakeFromChest(string chestId)
        {
            var taken = new List<Items.Item>();
            if (_player == null || chestId == null || !_openedChests.TryGetValue(chestId, out var left)) return taken;

            foreach (var item in left.ToList())
            {
                if (_player.AddToInventory(item))
                {
                    left.Remove(item);
                    taken.Add(item);
                }
            }
            return taken;
        }

        // ------------------------------------------------------------------
        // Overlay screens (core/ to-do 17, 2026-11-03)
        // ------------------------------------------------------------------
        // Every screen below is an overlay: Open pushes its state on top of the current one,
        // Close pops back to exactly where the player was. Each Open only works from the
        // states listed on it and returns false otherwise (nothing changes), so a screen can
        // never open in the wrong place - e.g. a shop in the middle of a fight. Each Close only
        // works while that screen is the one on top. None of them print anything.
        // TODO-GODOT: SceneRouter opens/closes the matching overlay scene on StateChanged.

        /// <summary>
        /// The shopkeeper whose shop is open (null when no shop is open).
        /// </summary>
        public ShopKeeper CurrentShop
        {
            get => _currentShop;
            private set
            {
                // Listen to the open shop only (statistics, 2026-12-01)
                if (_currentShop != null)
                {
                    _currentShop.ItemBought -= OnShopItemBought;
                    _currentShop.ItemSold -= OnShopItemSold;
                }
                _currentShop = value;
                if (_currentShop != null)
                {
                    _currentShop.ItemBought += OnShopItemBought;
                    _currentShop.ItemSold += OnShopItemSold;
                }
            }
        }
        private ShopKeeper _currentShop;

        /// <summary>
        /// The blacksmith whose screen is open (null when it isn't open).
        /// </summary>
        public Blacksmith CurrentBlacksmith
        {
            get => _currentBlacksmith;
            private set
            {
                if (_currentBlacksmith != null)
                {
                    _currentBlacksmith.WeaponUpgraded -= OnWeaponUpgraded;
                    _currentBlacksmith.ArmorUpgraded -= OnArmorUpgraded;
                }
                _currentBlacksmith = value;
                if (_currentBlacksmith != null)
                {
                    _currentBlacksmith.WeaponUpgraded += OnWeaponUpgraded;
                    _currentBlacksmith.ArmorUpgraded += OnArmorUpgraded;
                }
            }
        }
        private Blacksmith _currentBlacksmith;

        private void OnShopItemBought(Items.Item item, int price) => _gameEvents.Raise(GameEventType.ItemBought, amount: price, item: item);
        private void OnShopItemSold(Items.Item item, int price) => _gameEvents.Raise(GameEventType.ItemSold, amount: price, item: item);
        private void OnWeaponUpgraded(Items.Weapon weapon) => _gameEvents.Raise(GameEventType.WeaponUpgraded, level: weapon.Level, item: weapon);
        private void OnArmorUpgraded(Items.Armor armor) => _gameEvents.Raise(GameEventType.ArmorUpgraded, level: armor.Level, item: armor);

        /// <summary>
        /// The NPC being talked to (null when no conversation is open).
        /// </summary>
        public NPCBase CurrentDialogueNpc { get; private set; }

        private bool OpenOverlay(GameState overlay, params GameState[] allowedFrom)
        {
            if (Array.IndexOf(allowedFrom, _currentState) < 0)
            {
                return false;
            }

            PushState(overlay);
            return true;
        }

        private bool CloseOverlay(GameState overlay)
        {
            if (_currentState != overlay)
            {
                return false;
            }

            PopState();
            return true;
        }

        /// <summary>
        /// Pause the game. Opens from the world, a fight or the tutorial fight.
        /// TODO-GODOT: call this from the pause key/button.
        /// </summary>
        public bool OpenPauseMenu() => OpenOverlay(GameState.Paused, GameState.Playing, GameState.Combat, GameState.Tutorial);

        /// <summary>
        /// Resume - back to whatever was paused.
        /// </summary>
        public bool ClosePauseMenu() => CloseOverlay(GameState.Paused);

        /// <summary>
        /// The party menu: the one menu for the player, inventory and companions (decided
        /// 2026-10-12; replaces the old Inventory and Stats screens). Opens from the world or
        /// the pause menu - not during a fight, which has its own buttons. Reads Player,
        /// Player.Inventory and Party.
        /// TODO-GODOT: call this from the party menu key/button.
        /// </summary>
        public bool OpenPartyMenu() => OpenOverlay(GameState.PartyMenu, GameState.Playing, GameState.Paused);

        public bool ClosePartyMenu() => CloseOverlay(GameState.PartyMenu);

        /// <summary>
        /// The quest log (every quest, the tracked quest). Opens from the world or the pause
        /// menu. Reads Quests.
        /// </summary>
        public bool OpenQuestLog() => OpenOverlay(GameState.QuestLog, GameState.Playing, GameState.Paused);

        public bool CloseQuestLog() => CloseOverlay(GameState.QuestLog);

        /// <summary>
        /// The statistics page for this save (read only). Opens from the world or the pause
        /// menu. Reads Statistics.
        /// </summary>
        public bool OpenStatistics() => OpenOverlay(GameState.Statistics, GameState.Playing, GameState.Paused);

        public bool CloseStatistics() => CloseOverlay(GameState.Statistics);

        /// <summary>
        /// The settings menu. Opens from the main menu or the pause menu. Reads and changes
        /// Settings.
        /// </summary>
        public bool OpenSettings() => OpenOverlay(GameState.Settings, GameState.MainMenu, GameState.Paused);

        public bool CloseSettings() => CloseOverlay(GameState.Settings);

        /// <summary>
        /// The save screen. Opens from the world only, and only once the tutorial is won.
        /// TODO: also require standing at a save point (an inn or a marked campsite, core/
        /// to-do 10) once the fixed map places them. Calls SaveGame(slot).
        /// TODO-GODOT: call this when the player uses a save point.
        /// </summary>
        public bool OpenSaveScreen()
        {
            if (!_tutorialCompleted)
            {
                return false;
            }

            return OpenOverlay(GameState.SaveScreen, GameState.Playing);
        }

        public bool CloseSaveScreen() => CloseOverlay(GameState.SaveScreen);

        /// <summary>
        /// Talk to an NPC. Opens from the world. The screen reads CurrentDialogueNpc.
        /// TODO-GODOT: call this when the player interacts with an NPC who only talks.
        /// The NPC's lines aren't designed yet (frontend plan: "source to design").
        /// </summary>
        public bool OpenDialogue(NPCBase npc)
        {
            if (npc == null || !OpenOverlay(GameState.Dialogue, GameState.Playing))
            {
                return false;
            }

            CurrentDialogueNpc = npc;
            _gameEvents.Raise(GameEventType.NpcTalkedTo, name: npc.Name);
            return true;
        }

        public bool CloseDialogue()
        {
            if (!CloseOverlay(GameState.Dialogue)) return false;
            CurrentDialogueNpc = null;
            return true;
        }

        /// <summary>
        /// Open a shopkeeper's shop. Opens from the world. The screen reads CurrentShop.
        /// Closed at night (refused, with LastRefusalReason set to ClosedForTheNightMessage).
        /// TODO-GODOT: call this when the player interacts with a shopkeeper.
        /// </summary>
        public bool OpenShop(ShopKeeper shop)
        {
            LastRefusalReason = null;
            if (shop != null && _currentState == GameState.Playing && _dayNight.IsNight)
            {
                LastRefusalReason = ClosedForTheNightMessage;
                return false;
            }
            if (shop != null && RefuseIfLocked(shop is MagicComponentSeller ? LockedNpc.ComponentSeller : LockedNpc.ShopKeeper))
            {
                return false;
            }

            if (shop == null || !OpenOverlay(GameState.Shopping, GameState.Playing))
            {
                return false;
            }

            CurrentShop = shop;
            _gameEvents.Raise(GameEventType.ShopVisited);
            return true;
        }

        public bool CloseShop()
        {
            if (!CloseOverlay(GameState.Shopping)) return false;
            CurrentShop = null;
            return true;
        }

        /// <summary>
        /// Open a blacksmith's upgrade screen. Opens from the world. The screen reads
        /// CurrentBlacksmith. Closed at night (refused, with LastRefusalReason set to
        /// ClosedForTheNightMessage).
        /// TODO-GODOT: call this when the player interacts with a blacksmith.
        /// </summary>
        public bool OpenBlacksmith(Blacksmith blacksmith)
        {
            LastRefusalReason = null;
            if (blacksmith != null && _currentState == GameState.Playing && _dayNight.IsNight)
            {
                LastRefusalReason = ClosedForTheNightMessage;
                return false;
            }
            if (blacksmith != null && RefuseIfLocked(LockedNpc.Blacksmith))
            {
                return false;
            }

            if (blacksmith == null || !OpenOverlay(GameState.Blacksmith, GameState.Playing))
            {
                return false;
            }

            CurrentBlacksmith = blacksmith;
            return true;
        }

        public bool CloseBlacksmith()
        {
            if (!CloseOverlay(GameState.Blacksmith)) return false;
            CurrentBlacksmith = null;
            return true;
        }

        /// <summary>
        /// Talking to the Veteran Ranger - lore only since Phase 8 step 1 (boss quests are claimed in
        /// the quest log). Opens from the world. Reads QuestGiver
        /// and Quests.
        /// TODO-GODOT: call this when the player talks to the quest giver.
        /// </summary>
        public bool OpenQuestGiver() => OpenOverlay(GameState.QuestGiver, GameState.Playing);

        public bool CloseQuestGiver() => CloseOverlay(GameState.QuestGiver);

        /// <summary>
        /// A town spell NPC's screen (Phase 6 step 4): their offer (GetSpellOffer - up to 3 spells
        /// with descriptions to read) and the scroll (TakeScrollFromTeacher). Opens from the world.
        /// Not closed at night (my default - it isn't a shop). Reads CurrentSpellTeacher.
        /// TODO-GODOT: call this when the player talks to a spell NPC.
        /// </summary>
        public bool OpenSpellTeacher(SpellTeacher teacher)
        {
            LastRefusalReason = null;
            if (teacher == null || !OpenOverlay(GameState.SpellTeacher, GameState.Playing))
            {
                return false;
            }

            CurrentSpellTeacher = teacher;
            return true;
        }

        public bool CloseSpellTeacher()
        {
            if (!CloseOverlay(GameState.SpellTeacher)) return false;
            CurrentSpellTeacher = null;
            return true;
        }

        /// <summary>The spell NPC whose screen is open (null when it isn't open).</summary>
        public SpellTeacher CurrentSpellTeacher { get; private set; }

        /// <summary>
        /// The open spell NPC's offer - rolled the first time, then fixed for this save. Show every
        /// offered spell's name and description, but not the Pick (the player finds out when the
        /// scroll is handed over). Null when no spell NPC is open or nothing is left to learn.
        /// </summary>
        public Magic.SpellOffer GetSpellOffer()
        {
            return CurrentSpellTeacher == null || _player == null ? null : CurrentSpellTeacher.GetOffer(_player, _rngManager);
        }

        /// <summary>What the open spell NPC's scroll costs now (0 when it's a gift).</summary>
        public int GetScrollPrice() => CurrentSpellTeacher == null || _player == null ? 0 : CurrentSpellTeacher.GetPrice(_player);

        /// <summary>
        /// Get the open spell NPC's scroll: paid for if they sell it, and it must fit in the bag.
        /// Returns the scroll (it goes into the bag - read it with ReadScroll), or null with
        /// LastRefusalReason saying why. The message (for a pop-up) says what happened either way.
        /// TODO-GODOT: call this from the spell NPC screen's Buy/Take button.
        /// </summary>
        public Items.SpellScroll TakeScrollFromTeacher(out string message)
        {
            LastRefusalReason = null;
            if (CurrentSpellTeacher == null || _player == null)
            {
                message = "No one is offering you a scroll.";
                LastRefusalReason = message;
                return null;
            }

            if (!CurrentSpellTeacher.TryGiveScroll(_player, _rngManager, out var scroll, out int pricePaid, out message))
            {
                LastRefusalReason = message;
                return null;
            }

            if (pricePaid > 0)
            {
                _gameEvents.Raise(GameEventType.ItemBought, amount: pricePaid, item: scroll);
            }
            return scroll;
        }

        /// <summary>
        /// The fee to make a stat potion for this character now: 100 gold + 50 for each potion of
        /// that stat they've drunk or have waiting in the bag (Magic.StatPotions).
        /// </summary>
        public int GetStatPotionFee(Entities.Entity character, Magic.PotionStat stat)
        {
            return character == null || _player == null ? 0 : Magic.StatPotions.GetFee(character, stat, _player);
        }

        /// <summary>
        /// Craft a permanent stat potion made out to one character - the player or a recruited
        /// companion: takes the 4 components and the fee, puts the potion in the bag. Refused
        /// (LastRefusalReason set) at the cap, without the gold or components, or with a full bag.
        /// ⛔ Should only be offered on the magic component seller's screen - she isn't built yet
        /// (to_do_list.md, "New NPCs"), so nothing here checks for her.
        /// TODO-GODOT: call this from her crafting screen (pick the potion, then who it's for).
        /// </summary>
        public Items.StatPotion CraftStatPotion(Entities.Entity character, Magic.PotionStat stat, out string message)
        {
            LastRefusalReason = null;
            if (_player == null || !IsPartyCharacter(character))
            {
                message = "Potions can only be made for you or a companion in your party.";
                LastRefusalReason = message;
                return null;
            }

            if (!Magic.StatPotions.TryCraft(_player, character, stat, out var potion, out int feePaid, out message))
            {
                LastRefusalReason = message;
                return null;
            }

            _gameEvents.Raise(GameEventType.ItemBought, amount: feePaid, item: potion);
            return potion;
        }

        /// <summary>
        /// Drink a stat potion from the bag - the character it was made for drinks it (the player or
        /// a recruited companion), for a permanent boost. Not during a fight (my default). Refused
        /// (LastRefusalReason set) if that character isn't in the party or is at the cap.
        /// TODO-GODOT: call this from the party menu's Use action on a stat potion.
        /// </summary>
        public bool DrinkStatPotion(Items.StatPotion potion, out string message)
        {
            LastRefusalReason = null;
            if (_player == null || potion == null)
            {
                message = "There's no potion to drink.";
                LastRefusalReason = message;
                return false;
            }

            if (_currentState == GameState.Combat || _stateStack.Contains(GameState.Combat))
            {
                message = "Stat potions can't be drunk during a fight.";
                LastRefusalReason = message;
                return false;
            }

            Entities.Entity character = potion.ForCharacter == Magic.StatPotions.GetCharacterKey(_player)
                ? _player
                : _partyManager.RecruitedCompanions.FirstOrDefault(c => Magic.StatPotions.GetCharacterKey(c) == potion.ForCharacter);
            if (character == null)
            {
                message = $"{potion.ForCharacterName} isn't in your party.";
                LastRefusalReason = message;
                return false;
            }

            if (!Magic.StatPotions.TryDrink(_player, potion, character, out message))
            {
                LastRefusalReason = message;
                return false;
            }
            return true;
        }

        /// <summary>
        /// Switch a recruited companion between direct control and computer control - from the
        /// party menu or in a fight. Kept on the companion and saved (Phase 7).
        /// TODO-GODOT: call this from the companion control toggle (party menu and combat scene).
        /// </summary>
        public bool SetCompanionControl(Entities.Entity companion, bool playerControls)
        {
            if (companion is not Entities.NPCs.Companions.CompanionBase recruited
                || !_partyManager.RecruitedCompanions.Contains(companion))
            {
                return false;
            }

            recruited.PlayerControls = playerControls;
            return true;
        }

        /// <summary>
        /// A companion leaves the party for good (Risk's story moment between boss #7 and #8):
        /// worn gear comes back to the bag except their signature items, which leave with them.
        /// Gear that doesn't fit in the bag is handed back (ItemsLeftBehind-style) for a pop-up.
        /// TODO-GODOT: call this from the cutscene or quest step where Risk leaves.
        /// </summary>
        public bool CompanionLeavesParty(Entities.Entity companion, out List<Items.Item> itemsLeftBehind)
        {
            itemsLeftBehind = new List<Items.Item>();
            return _player != null && _partyManager.LeaveForGood(_player, companion, out itemsLeftBehind);
        }

        // ----- Recruitment (Phase 7 step 7, built 2026-12-15) -----

        /// <summary>
        /// The companion the story is offering right now (waiting for AcceptCompanionOffer), or
        /// null. Not saved - an offer left open is made again later.
        /// </summary>
        public Entities.NPCs.Companions.CompanionBase PendingCompanionOffer { get; private set; }

        /// <summary>
        /// The story offers the next companion in order (Fiery, Boon, Risk, Felicity, Fluke - Chance
        /// joins in the tutorial). Returns them for the offer screen (name, Description, Greeting;
        /// they join at the player's level minus 1), or null when everyone has been met, no game
        /// is running or it's mid-fight (LastRefusalReason says why). An offer already open is
        /// returned again. Every companion is part of the story, so there is no decline (decided 2026-12-16).
        /// TODO-GODOT: call this from the story scene where the next companion is met.
        /// </summary>
        public Entities.NPCs.Companions.CompanionBase OfferNextCompanion()
        {
            LastRefusalReason = null;
            if (_player == null)
            {
                LastRefusalReason = "There's no game running.";
                return null;
            }
            if (_currentState == GameState.Combat)
            {
                LastRefusalReason = "Not during a fight.";
                return null;
            }
            if (PendingCompanionOffer != null)
            {
                return PendingCompanionOffer;
            }

            string next = _partyManager.Recruitment.NextInStory;
            if (next == null)
            {
                LastRefusalReason = "There's no one left to meet.";
                return null;
            }
            PendingCompanionOffer = Entities.NPCs.Companions.CompanionRecruitment.Create(next);
            return PendingCompanionOffer;
        }

        /// <summary>
        /// The companion joins (the offer screen's only button): they join at the player's level minus 1,
        /// their own gear made at that level with pre-rolled upgrades and their abilities to match;
        /// fighting if there's room, benched otherwise. False (LastRefusalReason set) with no offer open.
        /// </summary>
        public bool AcceptCompanionOffer(out string message)
        {
            LastRefusalReason = null;
            var companion = PendingCompanionOffer;
            if (_player == null || companion == null)
            {
                message = "No one is waiting to join.";
                LastRefusalReason = message;
                return false;
            }

            _partyManager.RecruitCompanion(_player, companion, new RNGManagerRandomAdapter(_rngManager));
            PendingCompanionOffer = null;
            message = _partyManager.FightingCompanions.Contains(companion)
                ? $"{companion.Name} joins the party!"
                : $"{companion.Name} joins the party - on the bench for now, the party is full.";
            return true;
        }

        /// <summary>
        /// Put a weapon or armor from the bag on the player or a recruited companion (the old piece
        /// goes back to the bag). Refused (LastRefusalReason set) for an item not in the bag, someone
        /// not in the party, or Chance before his human form. warning is the "may not be as
        /// effective" note when a signature item moves off its owner - show it, the swap still happens.
        /// TODO-GODOT: call this from the party menu's Equip action.
        /// </summary>
        public bool EquipFromBag(Entities.Entity character, Items.Item item, out string message, out string warning)
        {
            LastRefusalReason = null;
            warning = null;
            if (_player == null)
            {
                message = "There's no game running.";
                LastRefusalReason = message;
                return false;
            }
            if (!_partyManager.EquipFromBag(_player, character, item, out message, out warning))
            {
                LastRefusalReason = message;
                return false;
            }
            return true;
        }

        /// <summary>
        /// Take a weapon (weaponSlot true) or armor off the player or a recruited companion, into the
        /// bag. Refused (LastRefusalReason set) with a full bag or an empty slot.
        /// TODO-GODOT: call this from the party menu's Unequip action.
        /// </summary>
        public bool Unequip(Entities.Entity character, bool weaponSlot, out string message, out string warning)
        {
            LastRefusalReason = null;
            warning = null;
            if (_player == null)
            {
                message = "There's no game running.";
                LastRefusalReason = message;
                return false;
            }
            if (!_partyManager.Unequip(_player, character, weaponSlot, out message, out warning))
            {
                LastRefusalReason = message;
                return false;
            }
            return true;
        }

        /// <summary>
        /// Chance's human form is unlocked (after the Demon Prince): he takes it straight away and
        /// can wear gear from now on. False if Chance isn't recruited or it already was.
        /// Called on the Demon Prince win; public so a cutscene can call it instead if the story moves it.
        /// </summary>
        public bool UnlockChanceHumanForm()
        {
            var chance = _partyManager.RecruitedCompanions.OfType<Entities.NPCs.Companions.CompanionChance>().FirstOrDefault();
            return chance != null && chance.UnlockHumanForm();
        }

        private bool IsPartyCharacter(Entities.Entity character) =>
            character != null && (character == _player || _partyManager.RecruitedCompanions.Contains(character));

        /// <summary>
        /// Read a spell scroll from the bag: the player learns its spell and the scroll is used up.
        /// Refused (LastRefusalReason set) if the spell is already known. The message is for a pop-up.
        /// TODO-GODOT: call this from the party menu's Use action on a scroll.
        /// </summary>
        public bool ReadScroll(Items.SpellScroll scroll, out string message)
        {
            LastRefusalReason = null;
            if (_player == null)
            {
                message = "There's no game running.";
                LastRefusalReason = message;
                return false;
            }

            if (!_player.LearnFromScroll(scroll, out message))
            {
                LastRefusalReason = message;
                return false;
            }
            return true;
        }

        /// <summary>
        /// Accept a quest from the quest log (Phase 8 step 4). Refused with LastRefusalReason for a
        /// quest that's locked, not found yet, already accepted or done, or doesn't exist.
        /// TODO-GODOT: the quest log's Accept button (QuestView.CanAccept).
        /// </summary>
        public bool AcceptQuest(string questId)
        {
            LastRefusalReason = null;
            var quest = _questManager?.GetQuest(questId);
            string reason = quest?.State switch
            {
                null => "There's no such quest.",
                QuestState.NotDiscovered => "You haven't found that quest yet.",
                QuestState.Locked => "That quest isn't open yet.",
                QuestState.Accepted => "You've already accepted that quest.",
                QuestState.Completed or QuestState.Claimed => "That quest is already done.",
                _ => null
            };
            if (reason == null && _questManager.AcceptQuest(questId))
            {
                return true;
            }
            LastRefusalReason = reason ?? "That quest can't be accepted.";
            return false;
        }

        /// <summary>
        /// Track a quest (the one the HUD shows) - one that's available or in progress. Refused
        /// with LastRefusalReason otherwise.
        /// TODO-GODOT: the quest log's Track button.
        /// </summary>
        public bool TrackQuest(string questId)
        {
            LastRefusalReason = null;
            _questManager?.SetActiveQuest(questId);
            if (_questManager != null && _questManager.ActiveQuestId == questId)
            {
                return true;
            }
            LastRefusalReason = "Only a quest you can accept or are working on can be tracked.";
            return false;
        }

        /// <summary>
        /// Claim a completed quest's reward and actually give it to the player. QuestManager.
        /// ClaimQuestRewards only marks the quest claimed and hands back the reward data - it
        /// has no reference to the player to apply it, so that happens here. Returns false if
        /// the quest isn't claimable (not completed, already claimed, or doesn't exist).
        /// TODO-GODOT: call this from the Claim button on the quest log screen (boss quests too - Phase 8).
        /// </summary>
        public bool ClaimQuestReward(string questId)
        {
            var reward = _questManager?.ClaimQuestRewards(questId);
            if (reward == null)
            {
                return false;
            }

            _player.AddGold(reward.Gold);
            _player.AddExperience(reward.Experience);
            foreach (var item in reward.Items)
            {
                _player.AddToInventory(item);
            }

            GameLog.Write($"Quest reward claimed: {reward.GetRewardSummary()}");

            // An unlock quest's special thank-you (decided 2026-11-24)
            if (_questManager.GetQuest(questId) is NpcUnlockQuest unlockQuest)
            {
                GiveUnlockThankYou(unlockQuest.Npc);
            }
            return true;
        }

        // ------------------------------------------------------------------
        // NPC unlock quests (Phase 8 step 2, built 2026-12-15 - content decided 2026-11-24)
        // ------------------------------------------------------------------

        /// <summary>
        /// True once this NPC's unlock quest is completed (or claimed) - read from the quest's
        /// state, so it's saved with the quests. True with no game or no such quest (nothing to lock).
        /// </summary>
        public bool IsNpcUnlocked(LockedNpc npc)
        {
            var quest = _questManager?.GetQuest(NpcUnlockQuests.IdFor(npc));
            return quest == null || quest.State == QuestState.Completed || quest.State == QuestState.Claimed;
        }

        /// <summary>
        /// A locked NPC refuses to trade: LastRefusalReason says why, and talking to them finds
        /// their quest (it shows in the quest log to accept). False when they're open.
        /// </summary>
        private bool RefuseIfLocked(LockedNpc npc)
        {
            if (IsNpcUnlocked(npc)) return false;

            var quest = _questManager.GetQuest(NpcUnlockQuests.IdFor(npc));
            quest.Discover();
            LastRefusalReason = $"{NpcUnlockQuests.NpcName(npc)} needs your help before trading with you - \"{quest.QuestName}\" is in your quest log.";
            return true;
        }

        /// <summary>
        /// A fight ended: a won fight with a goblin in it counts for the Shop Keeper's quest, and
        /// beating the bandit leader finishes the Blacksmith's (both only once accepted).
        /// </summary>
        internal void OnFightFinishedForQuests(CombatResult result) // internal for tests
        {
            if (_questManager == null || result.Outcome != CombatOutcome.Won) return;

            if (result.DefeatedEnemies.Any(enemy => enemy is Entities.Enemies.EnemyTypes.Goblin)
                && _questManager.GetQuest(NpcUnlockQuests.IdFor(LockedNpc.ShopKeeper)) is NpcUnlockQuest shopQuest
                && shopQuest.AddProgress())
            {
                NoteUnlockProgress(shopQuest);
            }

            if (result.DefeatedEnemies.Any(enemy => enemy.GivenName == NpcUnlockQuests.BanditLeaderName)
                && _questManager.GetQuest(NpcUnlockQuests.IdFor(LockedNpc.Blacksmith)) is NpcUnlockQuest smithQuest
                && smithQuest.AddProgress())
            {
                NoteUnlockProgress(smithQuest);
            }

            // The apprentice's fight steps (Phase 8 step 3): winning the fight BeginApprenticeFight started
            if (_apprenticeFight.Enemies.Count > 0 && result.DefeatedEnemies.Any(_apprenticeFight.Enemies.Contains)
                && _questManager.GetQuest(ApprenticeQuests.IdFor(_apprenticeFight.Step)) is ApprenticeQuest stepQuest
                && stepQuest.AddProgress())
            {
                _apprenticeFight = (0, new List<Entities.Enemies.EnemyBase>());
                NoteApprenticeProgress(stepQuest);
            }
        }

        /// <summary>
        /// A log line for the progress, then complete the quest through the QuestManager once the
        /// objective is met (raises QuestStateChanged - statistics - and unlocks anything waiting).
        /// The NPC is open from then on.
        /// </summary>
        private void NoteUnlockProgress(NpcUnlockQuest quest)
        {
            var objective = quest.Objectives[0];
            GameLog.Write($"{quest.QuestName}: {objective.Description} ({objective.CurrentProgress}/{objective.RequiredProgress})");
            if (_questManager.CompleteQuest(quest.QuestId))
            {
                GameLog.Write($"{NpcUnlockQuests.NpcName(quest.Npc)} is open for business! Claim your reward in the quest log.");
            }
        }

        /// <summary>
        /// The Blacksmith's quest fight: the bandit leader (a regular Bandit with a set name - a
        /// placeholder until the writing pass) and his gang, at about the player's level. Only
        /// while the quest is accepted and not yet done, from the overworld. Refused otherwise
        /// (LastRefusalReason set).
        /// TODO-GODOT: start this where the bandits are met (a set spot on the map).
        /// </summary>
        public bool BeginBanditLeaderFight()
        {
            LastRefusalReason = null;
            var quest = _questManager?.GetQuest(NpcUnlockQuests.IdFor(LockedNpc.Blacksmith));
            if (_player == null || quest == null || quest.State != QuestState.Accepted)
            {
                LastRefusalReason = "There's no reason to go after the bandits right now.";
                return false;
            }
            if (_currentState != GameState.Playing)
            {
                LastRefusalReason = "Not now.";
                return false;
            }

            var leader = new Entities.Enemies.EnemyTypes.Bandit(Math.Max(1, _player.Level + 1));
            leader.SetGivenName(NpcUnlockQuests.BanditLeaderName);
            var gang = new List<Entities.Enemies.EnemyBase> { leader };
            for (int i = 0; i < NpcUnlockQuests.BanditsWithTheLeader; i++)
            {
                gang.Add(new Entities.Enemies.EnemyTypes.Bandit(Math.Max(1, _player.Level)));
            }

            GameLog.Write($"{NpcUnlockQuests.BanditLeaderName} and his gang block the road!\n");
            ChangeState(GameState.Combat);
            WatchFightEnd(result => ChangeState(result.Outcome == CombatOutcome.Lost ? GameState.GameOver : GameState.Playing));
            _combatManager.StartCombat(_player, gang, _partyManager.RecruitedCompanions);
            return true;
        }

        /// <summary>
        /// Hand the magic component seller her samples - one mushroom, one bug and one lucky charm
        /// from the pouch (whichever of each the party has most of). Only while her quest is
        /// accepted; refused (LastRefusalReason set, nothing taken) if a sample is missing.
        /// TODO-GODOT: call this from her screen's "Hand over samples" button (she's locked, so
        /// her talk screen offers it, not her shop).
        /// </summary>
        public bool HandOverComponentSamples(out string message)
        {
            LastRefusalReason = null;
            var quest = _questManager?.GetQuest(NpcUnlockQuests.IdFor(LockedNpc.ComponentSeller)) as NpcUnlockQuest;
            if (_player == null || quest == null || quest.State != QuestState.Accepted)
            {
                message = "She isn't asking for anything right now.";
                LastRefusalReason = message;
                return false;
            }

            var pouch = _player.Inventory.Pouch;
            var samples = NpcUnlockQuests.PickSamples(pouch);
            if (samples == null)
            {
                message = "You need one mushroom, one bug and one lucky charm - any kind of each.";
                LastRefusalReason = message;
                return false;
            }

            foreach (var type in samples)
            {
                pouch.Remove(type, 1);
            }
            quest.AddProgress();
            message = $"You hand over {JoinNames(samples.Select(Items.SpellComponent.GetName).ToList())}.";
            GameLog.Write(message);
            NoteUnlockProgress(quest);
            return true;
        }

        private static string JoinNames(List<string> names) =>
            names.Count <= 1 ? string.Join("", names) : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[names.Count - 1];

        /// <summary>
        /// Each NPC's thank-you beyond the reward's gold, XP and items: the Blacksmith owes a free
        /// upgrade; the magic component seller teaches the player Mage Blast (decided 2026-11-19).
        /// The Shop Keeper's Honey Drops are the reward's items.
        /// </summary>
        private void GiveUnlockThankYou(LockedNpc npc)
        {
            switch (npc)
            {
                case LockedNpc.Blacksmith:
                    _player.FreeBlacksmithUpgrades++;
                    GameLog.Write("The Blacksmith will do your next upgrade for free.");
                    break;

                case LockedNpc.ComponentSeller:
                    if (!_player.Spells.Knows(Magic.SpellId.MageBlast))
                    {
                        _player.Spells.Learn(Magic.SpellId.MageBlast);
                        GameLog.Write("You learned Mage Blast!");
                    }
                    break;
            }
        }

        // ------------------------------------------------------------------
        // The blacksmith's apprentice and weapon enchanting (Phase 8 step 3, built 2026-12-15 -
        // decided 2026-11-24; rules in Items.Enchanting and Quests.ApprenticeQuests)
        // ------------------------------------------------------------------

        /// <summary>The fight BeginApprenticeFight started (its step and enemies) - empty when none.</summary>
        private (int Step, List<Entities.Enemies.EnemyBase> Enemies) _apprenticeFight = (0, new List<Entities.Enemies.EnemyBase>());

        /// <summary>
        /// The apprentice's screen: his current quest step and the enchants. Opens from the world.
        /// Closed at night, like the blacksmith (my default). He isn't locked - his quest steps are
        /// how enchanting opens up, so with none done yet his screen just has no enchants.
        /// TODO-GODOT: call this when the player talks to the apprentice (no scene yet).
        /// </summary>
        public bool OpenApprentice()
        {
            LastRefusalReason = null;
            if (_currentState == GameState.Playing && _dayNight.IsNight)
            {
                LastRefusalReason = ClosedForTheNightMessage;
                return false;
            }
            return OpenOverlay(GameState.Apprentice, GameState.Playing);
        }

        public bool CloseApprentice() => CloseOverlay(GameState.Apprentice);

        /// <summary>
        /// How many of the apprentice's steps are done, in order (0-4) - the enchanting tier. Read
        /// from the quests' states, so it's saved with them. 4 also makes every enchant stronger.
        /// </summary>
        public int GetEnchantTier()
        {
            int tier = 0;
            for (int step = 1; step <= ApprenticeQuests.Steps; step++)
            {
                var quest = _questManager?.GetQuest(ApprenticeQuests.IdFor(step));
                if (quest == null || (quest.State != QuestState.Completed && quest.State != QuestState.Claimed)) break;
                tier = step;
            }
            return tier;
        }

        /// <summary>The enchants the apprentice can do now (empty before his first step is done).</summary>
        public List<Items.WeaponEnchant> GetAvailableEnchants() => Items.Enchanting.GetAvailable(GetEnchantTier());

        /// <summary>
        /// The step being worked on - the first one not done yet (Locked, Available or Accepted), or
        /// null when all four are done. For his screen.
        /// </summary>
        public ApprenticeQuest GetCurrentApprenticeStep()
        {
            for (int step = 1; step <= ApprenticeQuests.Steps; step++)
            {
                if (_questManager?.GetQuest(ApprenticeQuests.IdFor(step)) is ApprenticeQuest quest
                    && quest.State != QuestState.Completed && quest.State != QuestState.Claimed)
                {
                    return quest;
                }
            }
            return null;
        }

        /// <summary>
        /// Start the fight for the apprentice's current step - 1 (the cave), 3 (the road to the
        /// forge) or 4 (where the notes are) - once it's accepted. From the overworld. Refused
        /// (LastRefusalReason set) otherwise. Winning it finishes the step.
        /// TODO-GODOT: start this at the step's place on the map, once the fixed map has them.
        /// </summary>
        public bool BeginApprenticeFight()
        {
            LastRefusalReason = null;
            var quest = GetCurrentApprenticeStep();
            if (_player == null || quest == null || !quest.IsFight || quest.State != QuestState.Accepted)
            {
                LastRefusalReason = "The apprentice doesn't need a fight from you right now.";
                return false;
            }
            if (_currentState != GameState.Playing)
            {
                LastRefusalReason = "Not now.";
                return false;
            }

            var enemies = ApprenticeQuests.CreateFight(quest.Step, _player.Level);
            _apprenticeFight = (quest.Step, enemies);

            GameLog.Write($"{quest.QuestName}: enemies ahead!\n");
            ChangeState(GameState.Combat);
            WatchFightEnd(result => ChangeState(result.Outcome == CombatOutcome.Lost ? GameState.GameOver : GameState.Playing));
            _combatManager.StartCombat(_player, enemies, _partyManager.RecruitedCompanions);
            return true;
        }

        /// <summary>
        /// Step 2: hand the apprentice the components for his test enchant (Flame's recipe) from
        /// the pouch, once the step is accepted. Refused (LastRefusalReason set, nothing taken)
        /// when any are missing.
        /// TODO-GODOT: his screen's "Hand over components" button.
        /// </summary>
        public bool HandOverTestEnchantComponents(out string message)
        {
            LastRefusalReason = null;
            var quest = GetCurrentApprenticeStep();
            if (_player == null || quest == null || quest.Step != 2 || quest.State != QuestState.Accepted)
            {
                message = "He isn't asking for components right now.";
                LastRefusalReason = message;
                return false;
            }

            var recipe = Items.Enchanting.GetRecipe(ApprenticeQuests.TestEnchant);
            if (!HasComponents(recipe))
            {
                message = $"He needs {ApprenticeQuests.DescribeRecipe(ApprenticeQuests.TestEnchant)}.";
                LastRefusalReason = message;
                return false;
            }

            SpendComponents(recipe);
            quest.AddProgress();
            message = $"You hand over {ApprenticeQuests.DescribeRecipe(ApprenticeQuests.TestEnchant)}.";
            GameLog.Write(message);
            NoteApprenticeProgress(quest);
            return true;
        }

        /// <summary>Complete a step through the QuestManager (statistics, and the next step's unlock).</summary>
        private void NoteApprenticeProgress(ApprenticeQuest quest)
        {
            if (_questManager.CompleteQuest(quest.QuestId))
            {
                GameLog.Write($"{quest.QuestName} done! The apprentice can now do more enchants.");
                if (quest.Step == Items.Enchanting.EmpoweredTier)
                {
                    GameLog.Write("Every enchant is stronger now - weapons already enchanted too.");
                }
            }
        }

        // === Story quests (Phase 8 step 5; rules in Quests.StoryQuests) ===

        /// <summary>
        /// The story quest the player is on: the first chapter that is available, accepted or
        /// waiting to be claimed - or null (between bosses with the next chapter still locked,
        /// or the story is done).
        /// </summary>
        public StoryQuest GetCurrentStoryQuest()
        {
            for (int chapter = 1; chapter <= StoryQuests.ChapterCount(_bossManager); chapter++)
            {
                if (_questManager?.GetQuest(StoryQuests.IdFor(chapter)) is StoryQuest quest
                    && (quest.State == QuestState.Available || quest.State == QuestState.Accepted || quest.State == QuestState.Completed))
                {
                    return quest;
                }
            }
            return null;
        }

        /// <summary>
        /// A story moment is done: move this chapter's quest one stage on (its text changes to
        /// the next stage), completing it after the last stage. False with a message if the
        /// quest doesn't exist or isn't accepted.
        /// TODO-GODOT: call from the story's scenes/dialogue when a beat is finished.
        /// </summary>
        public bool AdvanceStoryQuest(int chapter, out string message)
        {
            message = null;
            if (!(_questManager?.GetQuest(StoryQuests.IdFor(chapter)) is StoryQuest quest))
            {
                message = "There's no such story quest.";
                return false;
            }
            if (!quest.Advance())
            {
                message = quest.State switch
                {
                    QuestState.Locked or QuestState.NotDiscovered => "The story hasn't reached that quest yet.",
                    QuestState.Available => $"Accept \"{quest.QuestName}\" first.",
                    _ => "That story quest is already done."
                };
                return false;
            }

            if (quest.AreObjectivesComplete() && _questManager.CompleteQuest(quest.QuestId))
            {
                message = $"{quest.QuestName} done! Claim your reward in the quest log.";
                StoryChapterFinished?.Invoke(chapter);
                if (StoryQuests.IsLastChapter(chapter, _bossManager))
                {
                    FinalChapterFinished?.Invoke();
                }
            }
            else
            {
                message = $"Quest updated: {quest.QuestName}.";
            }
            return true;
        }

        /// <summary>The boss gate (only while StoryGatesBosses is on). True if the fight may happen.</summary>
        private bool StoryAllowsBossFight(string bossId, out string reason)
        {
            reason = null;
            return !StoryGatesBosses || StoryQuests.StoryAllowsBoss(bossId, _questManager, _bossManager, out reason);
        }

        private bool HasComponents(IReadOnlyDictionary<Items.SpellComponentType, int> recipe) =>
            recipe.All(pair => _player.Inventory.Pouch.GetCount(pair.Key) >= pair.Value);

        private void SpendComponents(IReadOnlyDictionary<Items.SpellComponentType, int> recipe)
        {
            foreach (var pair in recipe)
            {
                _player.Inventory.Pouch.Remove(pair.Key, pair.Value);
            }
        }

        /// <summary>
        /// Enchant a weapon the party has - held by the player or a recruited companion, or in the
        /// bag. One enchant per weapon: a new one replaces the old (decided 2026-11-24). Costs gold
        /// (Enchanting.GetGoldCost - rising with rarity) and the enchant's components
        /// (Enchanting.GetRecipe). Refused (LastRefusalReason set, nothing spent) for an enchant
        /// not open yet, the one it already has, a weapon the party doesn't have, mid-fight, or not
        /// enough gold or components.
        /// TODO-GODOT: the apprentice screen's Enchant button.
        /// </summary>
        public bool EnchantWeapon(Items.Weapon weapon, Items.WeaponEnchant enchant, out string message)
        {
            LastRefusalReason = null;
            message = null;
            if (_player == null) message = "There's no game running.";
            else if (_currentState == GameState.Combat) message = "Not during a fight.";
            else if (weapon == null || !PartyHasWeapon(weapon)) message = "That weapon isn't yours.";
            else if (enchant == Items.WeaponEnchant.None || !GetAvailableEnchants().Contains(enchant)) message = "The apprentice can't do that enchant yet.";
            else if (weapon.Enchant == enchant) message = $"{weapon.Name} already has {enchant}.";
            else if (_player.Gold < Items.Enchanting.GetGoldCost(weapon)) message = $"That costs {Items.Enchanting.GetGoldCost(weapon)} gold.";
            else if (!HasComponents(Items.Enchanting.GetRecipe(enchant))) message = $"That needs {ApprenticeQuests.DescribeRecipe(enchant)}.";

            if (message != null)
            {
                LastRefusalReason = message;
                return false;
            }

            var replaced = weapon.Enchant;
            _player.SpendGold(Items.Enchanting.GetGoldCost(weapon));
            SpendComponents(Items.Enchanting.GetRecipe(enchant));
            weapon.Enchant = enchant;

            bool empowered = GetEnchantTier() >= Items.Enchanting.EmpoweredTier;
            message = replaced == Items.WeaponEnchant.None
                ? $"{weapon.Name} is now enchanted: {Items.Enchanting.Describe(enchant, empowered)}."
                : $"{weapon.Name}'s {replaced} enchant is replaced: {Items.Enchanting.Describe(enchant, empowered)}.";
            GameLog.Write(message);
            return true;
        }

        private bool PartyHasWeapon(Items.Weapon weapon) =>
            _player.EquippedWeapon == weapon
            || _partyManager.RecruitedCompanions.OfType<NPCBase>().Any(companion => companion.EquippedWeapon == weapon)
            || _player.Inventory.GetAllItems().Contains(weapon);

        // ------------------------------------------------------------------
        // The army camp challenge (2026-11-25 - rules in ArmyCampChallenge)
        // ------------------------------------------------------------------

        /// <summary>
        /// The current (or last) army camp attempt: its state, wave, pot and lineup. Null until
        /// one is started. Between waves the game stays in Combat - the combat scene shows the
        /// pot with "Next wave" (ArmyCampNextWave) and "Leave" (ArmyCampLeave).
        /// </summary>
        public ArmyCampChallenge ArmyCamp => _armyCamp;

        /// <summary>
        /// Start an army camp attempt with the player and up to 3 recruited companions (the
        /// fixed lineup picked before starting), from the world. Goes into Combat for wave 1;
        /// back to Playing when the attempt ends (never a Game Over). Returns false if refused,
        /// with LastRefusalReason set.
        /// TODO: only from the camp's commander once the fixed map places the camp.
        /// TODO-GODOT: a lineup picker before this, then the wave screens.
        /// </summary>
        public bool StartArmyCampChallenge(List<Entities.NPCs.Companions.CompanionBase> companions)
        {
            LastRefusalReason = null;
            if (_currentState != GameState.Playing || _player == null)
            {
                return false;
            }

            companions ??= new List<Entities.NPCs.Companions.CompanionBase>();
            if (companions.Any(c => c == null || !_partyManager.RecruitedCompanions.Contains(c)))
            {
                LastRefusalReason = "Only companions who have joined you can fight in the camp.";
                return false;
            }

            StopWatchingFightEnd();
            var challenge = new ArmyCampChallenge(_combatManager, _rngManager) { Statistics = _statistics };
            challenge.AttemptFinished += _ =>
            {
                if (_currentState == GameState.Combat) ChangeState(GameState.Playing);
            };

            if (!challenge.Start(_player, companions, out string reason))
            {
                LastRefusalReason = reason;
                return false;
            }

            _armyCamp = challenge;
            if (challenge.State != ArmyCampState.Finished)
            {
                ChangeState(GameState.Combat);
            }
            return true;
        }

        /// <summary>Fight the next army camp wave (only between waves).</summary>
        public bool ArmyCampNextWave() => _armyCamp != null && _armyCamp.NextWave();

        /// <summary>Leave the army camp between waves, keeping the whole pot.</summary>
        public bool ArmyCampLeave() => _armyCamp != null && _armyCamp.Leave();

        // No job board in the MVP (decided 2026-11-03): each shop/NPC hands out its own unlock
        // quest, so there is no board to open.

        /// <summary>
        /// Rest to restore health
        /// </summary>
        private void Rest()
        {
            GameLog.Write("You take a moment to rest...");

            int healAmount = _player.MaxHealth / 2;
            _player.Heal(healAmount);

            GameLog.Write("You feel refreshed!");
        }

        /// <summary>
        /// Save the current game to the given slot. Returns success/failure instead of
        /// printing or blocking on a keypress, so the save screen can show the result.
        /// TODO-GODOT: call this from the save screen at a save point (saving is only
        /// allowed at save points - to-do 10 under core/; only the tutorial part of that is
        /// enforced so far). Refused, with LastSaveError set, until the tutorial is won.
        /// With no slot given it saves to this game's current slot (or a free one if this
        /// game has never been saved), so it can't overwrite another playthrough by accident.
        /// </summary>
        public bool SaveGame(string saveSlotName = null)
        {
            if (!_tutorialCompleted)
            {
                LastSaveError = "You can't save until the tutorial is finished.";
                return false;
            }

            return WriteSave(saveSlotName ?? _currentSaveSlot ?? FindFreeSaveSlot());
        }

        /// <summary>
        /// The automatic save made right before every boss fight (decided 2026-11-03) - the
        /// only place the game saves by itself; everywhere else the player has to find a save
        /// point. Writes to this game's current slot (a free one if it has never been saved),
        /// so losing the fight and loading the last save puts the player right before the boss.
        /// Skipped during the tutorial (no saving until it's won). Returns false and sets
        /// LastSaveError if the save failed - the fight still goes ahead.
        /// </summary>
        private bool AutoSaveBeforeBoss()
        {
            if (!_tutorialCompleted)
            {
                return false;
            }

            return WriteSave(_currentSaveSlot ?? FindFreeSaveSlot());
        }

        /// <summary>
        /// Write the game to a slot with no save-point check - shared by SaveGame() and the
        /// pre-boss auto-save. A successful write makes it this game's current slot.
        /// </summary>
        private bool WriteSave(string saveSlotName)
        {
            // Update statistics before saving
            _statistics.UpdatePlayTime(_player.PlayTime);
            _statistics.UpdateCurrentGold(_player.Gold);
            _statistics.UpdateCurrentLevel(_player.Level);
            _gameEvents.Raise(GameEventType.GameSaved);

            bool saved = Data.SaveManager.SaveGame(_player, saveSlotName, out string error, _bossManager, _mapManager, _questManager, _gameSettings, _statistics, _gameCompleted, _partyManager, _dayNight, _openedChests);
            LastSaveError = error;
            if (saved)
                _currentSaveSlot = saveSlotName;
            return saved;
        }

        /// <summary>
        /// The first "saveN" slot with nothing in it, for a game that has never been saved.
        /// TODO-GODOT: if the save screen lets the player pick a slot for a new game, pass that
        /// to SaveGame() instead.
        /// </summary>
        private static string FindFreeSaveSlot()
        {
            int number = 1;
            while (Data.SaveManager.SaveExists($"save{number}"))
            {
                number++;
            }
            return $"save{number}";
        }

        /// <summary>
        /// "Load Last Save" on the Game Over screen: reload this game's current slot - the last
        /// save point it was saved at, or right before the boss if a boss fight was lost (every
        /// defeat goes back to the last save, decided 2026-11-03). Returns false if this game
        /// has no save yet (e.g. losing the tutorial) - the screen should then offer a new game
        /// or the main menu instead.
        /// TODO-GODOT: call this from the Game Over screen.
        /// </summary>
        public bool LoadLastSave()
        {
            if (_currentSaveSlot == null)
            {
                return false;
            }

            return LoadGame(_currentSaveSlot);
        }

        /// <summary>
        /// Show main menu / landing screen - entry point of the game
        /// TODO-GODOT: this text-menu dispatch is a stub until Godot scene/input wiring exists.
        /// StartNewGame()/LoadGame()/QuitGame() are still valid and will be called directly
        /// by the main menu scene's New Game/Load Game/Quit buttons instead of a numbered choice.
        /// </summary>
        private void ShowMainMenu()
        {
            // === TEXT-BASED VERSION (kept for reference, not called until Godot wiring replaces it) ===
            // Console.Clear();
            // Console.WriteLine("=====================================");
            // Console.WriteLine("           RNG: THE GAME");
            // Console.WriteLine("=====================================");
            // Console.WriteLine("A turn-based RPG where chance is everything.\n");
            // Console.WriteLine("1. New Game");
            // Console.WriteLine("2. Load Game");
            // Console.WriteLine("3. Quit");
            // Console.Write("\nChoice: ");
            //
            // string choice = Console.ReadLine();
            //
            // switch (choice)
            // {
            //     case "1":
            //         StartNewGame();
            //         break;
            //     case "2":
            //         LoadGame();
            //         break;
            //     case "3":
            //         QuitGame();
            //         break;
            //     default:
            //         Console.WriteLine("Invalid choice. Try again.");
            //         break;
            // }
            // === END TEXT-BASED VERSION ===
        }

        /// <summary>
        /// Show pause menu
        /// TODO-GODOT: this text-menu dispatch is a stub until Godot scene/input wiring exists.
        /// PopState() (Resume)/SaveGame()/LoadGame()/QuitToMainMenu()/QuitGame() are still valid
        /// and will be called directly by the pause panel's buttons instead of a numbered choice.
        /// </summary>
        private void ShowPauseMenu()
        {
            // === TEXT-BASED VERSION (kept for reference, not called until Godot wiring replaces it) ===
            // Console.Clear();
            // Console.WriteLine("\n=== PAUSED ===");
            // Console.WriteLine("1. Resume");
            // Console.WriteLine("2. Save Game");
            // Console.WriteLine("3. Load Game");
            // Console.WriteLine("4. Settings (placeholder)");
            // Console.WriteLine("5. Quit to Main Menu");
            // Console.WriteLine("6. Quit Game");
            //
            // Console.Write("\nChoice: ");
            // string choice = Console.ReadLine();
            //
            // switch (choice)
            // {
            //     case "1":
            //         PopState(); // Return to previous state (Playing or Combat)
            //         break;
            //     case "2":
            //         SaveGame();
            //         // Stay in pause menu
            //         break;
            //     case "3":
            //         LoadGame();
            //         PopState(); // Clear pause state
            //         break;
            //     case "4":
            //         Menus.SettingsMenu.DisplaySettingsMenu(_gameSettings, _rngManager, isDuringSaveFile: true);
            //         break;
            //     case "5":
            //         QuitToMainMenu();
            //         break;
            //     case "6":
            //         QuitGame();
            //         break;
            //     default:
            //         Console.WriteLine("Invalid choice.");
            //         break;
            // }
            // === END TEXT-BASED VERSION ===
        }

        /// <summary>
        /// Clear the pause/interrupt state stack and return to the main menu.
        /// TODO-GODOT: call this from the pause panel's "Quit to Main Menu" button.
        /// </summary>
        public void QuitToMainMenu()
        {
            _stateStack.Clear();
            CurrentShop = null;
            CurrentBlacksmith = null;
            CurrentSpellTeacher = null;
            CurrentDialogueNpc = null;
            ChangeState(GameState.MainMenu);
        }

        /// <summary>
        /// Stop the game loop entirely.
        /// TODO-GODOT: call this from a Quit button (main menu or pause panel).
        /// </summary>
        public void QuitGame()
        {
            _isRunning = false;
        }

        /// <summary>
        /// Challenge a champion boss the player has found by roaming (replaces the old
        /// menu-driven boss-selection list, per the Pokemon-style Route/Town map design).
        /// TODO-GODOT: call this when the player walks into a champion boss's overworld hitbox,
        /// same trigger shape as OnOverworldEnemyHitboxCollision for regular enemies. Boss
        /// placement on the fixed map isn't designed yet, so nothing calls this today.
        /// </summary>
        public void ChallengeBoss(Entities.Enemies.Bosses.BossEnemy boss)
        {
            if (!World.BossEncounter.CanStartBossEncounter(boss, _bossManager, out string reason))
            {
                // TODO-GODOT: show the reason (locked / already beaten) as a message
                GameLog.Write(reason);
                return;
            }
            if (!StoryAllowsBossFight(boss.BossId, out string storyReason))
            {
                GameLog.Write(storyReason); // The story quest before this boss isn't done (Phase 8 step 5)
                return;
            }

            // Auto-save right before the fight (decided 2026-11-03).
            // TODO-GODOT: if this returns false, show LastSaveError in a pop-up
            AutoSaveBeforeBoss();

            ChangeState(GameState.Combat);

            WatchFightEnd(result =>
            {
                if (result.Outcome == CombatOutcome.Won)
                {
                    _questManager?.NotifyBossDefeated(boss.BossId);

                    // Chance's human form comes after the Demon Prince (decided 2026-11-19)
                    if (boss.BossId == Entities.Enemies.Bosses.BossStatSheet.DemonPrince)
                    {
                        UnlockChanceHumanForm();
                    }
                    // Only the next boss's information is ever shown - reveal the new next boss's quest
                    _questManager?.UpdateBossQuestVisibility(_bossManager);
                }
                ChangeState(result.Outcome == CombatOutcome.Lost ? GameState.GameOver : GameState.Playing);
            });

            World.BossEncounter.StartBossEncounter(
                _player,
                boss,
                _bossManager,
                _combatManager,
                _partyManager.RecruitedCompanions);
        }

        /// <summary>
        /// Challenge the final boss at the Final Gate.
        /// TODO-GODOT: call this when the player reaches the Final Gate's map location
        /// (the "Tyrant's Lair" BossRoom node) instead of from a menu.
        /// </summary>
        public void ChallengeFinalBoss()
        {
            if (!World.BossEncounter.CanStartBossEncounter(_bossManager.GetFinalBoss(), _bossManager, out string reason))
            {
                // TODO-GODOT: show the reason as a message
                GameLog.Write(reason);
                return;
            }
            if (!StoryAllowsBossFight(_bossManager.GetFinalBoss().BossId, out string storyReason))
            {
                GameLog.Write(storyReason); // The last story quest isn't done (Phase 8 step 5)
                return;
            }

            // Auto-save right before the fight, like every boss (decided 2026-11-03) - a loss
            // and "Load Last Save" puts the player back here.
            // TODO-GODOT: if this returns false, show LastSaveError in a pop-up
            AutoSaveBeforeBoss();

            // Snapshot the game as it is right now, before the fight changes anything. A win
            // writes this to the save marked completed, so loading it puts the player back
            // here - free to keep playing or fight the final boss again (decided 2026-10-30).
            _preFinalBossSnapshot = Data.SaveManager.CreateSaveData(_player, _bossManager, _mapManager, _questManager, _gameSettings, _statistics, gameCompleted: true, party: _partyManager, dayNight: _dayNight, openedChests: _openedChests);

            ChangeState(GameState.Combat);

            void OnCombatFinished(CombatResult result)
            {
                if (result.Outcome == CombatOutcome.Lost)
                {
                    _preFinalBossSnapshot = null;
                    ChangeState(GameState.GameOver);
                    return;
                }

                if (result.Outcome == CombatOutcome.Won)
                {
                    _gameCompleted = true;
                    _questManager?.NotifyBossDefeated(_bossManager.GetFinalBoss().BossId);
                    // TODO-GODOT: if this fails, show LastSaveError in a pop-up on the ending screen
                    // The pre-boss auto-save normally set the slot; if it failed and this game
                    // was never saved, use a free slot rather than another playthrough's
                    _currentSaveSlot ??= FindFreeSaveSlot();
                    Data.SaveManager.WriteSaveData(_preFinalBossSnapshot, _currentSaveSlot, out string error);
                    LastSaveError = error;
                    _preFinalBossSnapshot = null;

                    // Ending, then credits (FinishEnding / FinishCredits), then the main menu
                    ChangeState(GameState.Ending);
                    return;
                }

                _preFinalBossSnapshot = null;
                ChangeState(GameState.Playing);
            }

            WatchFightEnd(OnCombatFinished);

            World.BossEncounter.StartFinalBossEncounter(
                _player,
                _bossManager,
                _combatManager,
                _partyManager.RecruitedCompanions);
        }

        /// <summary>
        /// Text for the ending scene. PLACEHOLDER - the story content isn't written yet.
        /// </summary>
        public string GetEndingText()
        {
            return "The final battle is won. (Ending not written yet.)";
        }

        /// <summary>
        /// Text for the credits roll. PLACEHOLDER - to be filled in before release.
        /// </summary>
        public string GetCreditsText()
        {
            return "RNG the Game\n\n(Credits not written yet.)";
        }

        /// <summary>
        /// The ending has finished playing - roll the credits.
        /// TODO-GODOT: call this when the ending scene finishes or the player skips it.
        /// </summary>
        public void FinishEnding()
        {
            if (_currentState != GameState.Ending)
                return;

            ChangeState(GameState.Credits);
        }

        /// <summary>
        /// The credits have finished - back to the main menu.
        /// TODO-GODOT: call this when the credits scene finishes or the player skips it.
        /// </summary>
        public void FinishCredits()
        {
            if (_currentState != GameState.Credits)
                return;

            QuitToMainMenu();
        }

        /// <summary>
        /// Handle game over state
        /// </summary>
        private void HandleGameOver()
        {
            // TODO-GODOT: the Game Over screen shows the summary (level, gold) and its buttons
            // call LoadLastSave() / ChangeState(GameState.MainMenu) directly. The old console
            // menu is commented out (2026-11-10 - no console output); kept for reference:
            // Console.WriteLine("\n=== GAME OVER ===");
            // Console.WriteLine($"You reached level {_player.Level}");
            // Console.WriteLine($"You collected {_player.Gold} gold");
            //
            // Console.WriteLine("\n1. Load Last Save");
            // Console.WriteLine("2. Return to Main Menu");
            // Console.WriteLine("3. Quit");
            //
            // Console.Write("\nChoice: ");
            // string choice = Console.ReadLine();
            //
            // switch (choice)
            // {
            //     case "1":
            //         if (!LoadLastSave()) ChangeState(GameState.MainMenu);
            //         break;
            //     case "2":
            //         ChangeState(GameState.MainMenu);
            //         break;
            //     case "3":
            //         _isRunning = false;
            //         break;
            //     default:
            //         Console.WriteLine("Invalid choice.");
            //         HandleGameOver(); // Ask again
            //         break;
            // }
        }

    }
}