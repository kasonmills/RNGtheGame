# RNGtheGame

A turn-based RPG where RNG (Random Number Generation) is a core mechanic, built with C# and designed for future Godot integration.

## Project Structure

```
RNGtheGame/
│
├── game_logic/                          # Pure C# game rules (no Godot dependencies)
│   ├── GameLogic.csproj                 # Library project - referenced by the console app, tests and Godot
│   │
│   ├── core/
│   │   ├── game_manager.cs              # Hub: owns every system and the current game state
│   │   ├── game_startup.cs              # Builds a new game or loads a save
│   │   ├── game_state.cs                # Enum of game states
│   │   └── tutorial_manager.cs          # Opening tutorial (story text, first boss fight rules)
│   │
│   ├── entities/
│   │   ├── entity.cs                    # Base class shared by Player/Enemy/NPC
│   │   ├── player/
│   │   │   ├── player.cs                # Player (stats, gold, equipment, ability)
│   │   │   ├── player_gender.cs         # Cosmetic gender picked at character creation (Male / Female)
│   │   │   ├── player_class.cs          # Player classes (post-MVP, dormant)
│   │   │   ├── player_inventory.cs      # Inventory (100 slots)
│   │   │   └── component_pouch.cs       # Spell component pouch (no slots, 99 per component)
│   │   │
│   │   ├── enemies/
│   │   │   ├── enemy_base.cs            # Base enemy
│   │   │   ├── enemy_types/
│   │   │   │   ├── standard_enemy.cs    # The standard enemy + EnemyProfile (multipliers, behaviour)
│   │   │   │   ├── enemy_roster.cs      # The 15 regular enemies' profiles (docs/enemy_roster.md)
│   │   │   │   ├── enemy_names.cs       # Each family's name list ("Grik the Goblin")
│   │   │   │   ├── goblin.cs
│   │   │   │   ├── bandit.cs
│   │   │   │   ├── coyote.cs
│   │   │   │   ├── slime.cs
│   │   │   │   ├── big_slime.cs         # Splits into 2 Slimes when beaten
│   │   │   │   ├── spider.cs
│   │   │   │   ├── giant_beetle.cs
│   │   │   │   ├── fungusoar.cs         # The mushroom dinosaur
│   │   │   │   ├── imp.cs
│   │   │   │   ├── deserter.cs          # Own army, hostile on the routes
│   │   │   │   ├── army_soldier.cs      # Own army, sparring at the army camp
│   │   │   │   ├── kingdom_b_soldier.cs # "Kingdom B" is a placeholder name
│   │   │   │   ├── kingdom_b_archer.cs
│   │   │   │   ├── castle_guard.cs      # Palace enemy, and called in by the final boss
│   │   │   │   ├── dragon.cs            # Rare, mountains only
│   │   │   │   └── dragling.cs          # The Slime Dragon's spawn, and wild in slime groups
│   │   │   └── bosses/
│   │   │       ├── boss_definitions.cs  # Boss roster
│   │   │       ├── boss_enemy.cs        # One shared boss class
│   │   │       ├── boss_manager.cs      # Boss order and defeat tracking
│   │   │       ├── boss_mechanic.cs     # Per-boss unique combat mechanics
│   │   │       └── boss_stat_sheet.cs   # Every boss's hand-set level-1 stats
│   │   │
│   │   └── NPCs/
│   │       ├── NPC_base.cs              # Base NPC
│   │       ├── shop_keeper.cs
│   │       ├── blacksmith.cs
│   │       ├── magic_component_seller.cs  # Her shop: her components only, always in stock
│   │       ├── quest_giver.cs
│   │       ├── spell_teacher.cs         # A town's spell NPC: their offer and scroll
│   │       └── companions/
│   │           ├── companion_base.cs
│   │           ├── companion_chance.cs      # Chance, the first companion (cat form)
│   │           ├── companion_risk.cs        # Risk, Captain of the Royal Guard (reworked from the Warrior)
│   │           ├── companion_mage.cs        # Fiery, the angry wild-magic Mage (class name kept for saves)
│   │           ├── companion_rogue.cs
│   │           ├── companion_felicity.cs    # Felicity, the Healer (reworked from the Healer)
│   │           ├── companion_boon.cs        # Boon, the Sharpshooter (reworked from the Ranger)
│   │           ├── companion_fluke.cs       # Fluke, the luck wizard (Lucky Aura, luck spells)
│   │           ├── companion_recruitment.cs # The story's companion offers: order and who has joined
│   │           └── party_manager.cs     # Party roster and size rules
│   │
│   ├── combat/
│   │   ├── combat_manager.cs            # Runs a fight (non-blocking, event-driven, multi-enemy)
│   │   ├── combat_ai.cs                 # The one decision-maker for enemies and auto companions (actions and targets)
│   │   ├── combat_action.cs             # One combat action (attack, ability, item, defend, flee, surrender, reposition)
│   │   ├── formation.cs                 # The party's 4 slots and the row rules (front/back)
│   │   ├── fight_rules.cs               # Special rules for one fight (the army camp's waves)
│   │   ├── army_camp_challenge.cs       # The army camp's endless waves and the pot
│   │   ├── combat_event.cs              # What a combat screen reads: events, outcome, result, turn slots
│   │   ├── damage_calculator.cs         # Damage, defense, accuracy, crits
│   │   └── turn_manager.cs              # Older turn-order code (not used by combat_manager)
│   │
│   ├── abilities/
│   │   ├── ability.cs                   # Base ability
│   │   ├── ability_effect.cs            # Base effect (buffs/debuffs/damage over time)
│   │   ├── bulwark_ability.cs           # The party takes less damage (Legendary)
│   │   ├── consumable_effects.cs
│   │   ├── condition_effects.cs         # The Demon Prince's conditions: Hexed, Weakened, Soul Siphon, Hellfire, Possessed, Polymorph
│   │   ├── evasion_ability.cs
│   │   ├── executioner_ability.cs
│   │   ├── iron_will_ability.cs
│   │   ├── leadership_ability.cs        # Disabled for the MVP
│   │   ├── lifesteal_ability.cs         # Heal a share of the damage dealt
│   │   ├── precision_training_ability.cs
│   │   ├── rallying_cry_ability.cs
│   │   ├── riposte_ability.cs           # Counter when hit while defending
│   │   ├── second_chance_ability.cs     # A missed attack may be rolled again
│   │   ├── shield_effect.cs             # A shield with its own health (the Librarian-Monk)
│   │   ├── skip_turn_effect.cs          # "Skip your next turn" (lost turns)
│   │   ├── swift_tactics_ability.cs
│   │   ├── player_abilities/
│   │   │   ├── attack_boost.cs
│   │   │   ├── critical_strike.cs
│   │   │   ├── defence_boost.cs
│   │   │   ├── gamblers_strike.cs        # An attack at 0x-3x damage
│   │   │   └── healing_ability.cs
│   │   ├── weapon_masteries/
│   │   │   └── weapon_mastery_ability.cs  # The 4 family masteries: Blades, Heavy, Ranged, Arcane
│   │   └── enemy_abilities/
│   │       ├── centipede_poison_effect.cs  # The Centipede's stacking poison
│   │       ├── grapple.cs
│   │       ├── poison_attack.cs
│   │       ├── rage.cs
│   │       └── slowed_effect.cs         # A slime's sticky hit (-speed)
│   │
│   ├── items/
│   │   ├── item.cs                      # Base item
│   │   ├── weapon.cs
│   │   ├── weapon_enchant.cs            # The apprentice's enchants: tiers, strengths, recipes, prices
│   │   ├── armor.cs
│   │   ├── consumable.cs                # Potions and other usable items
│   │   ├── ammunition.cs                # Special crossbow bolts (Boon's special shots)
│   │   ├── spell_component.cs           # Spell components (crystals, lucky/unlucky items, mushrooms, fruits, bugs, herbs)
│   │   ├── quest_item.cs
│   │   ├── spell_scroll.cs              # A scroll that teaches one spell
│   │   ├── stat_potion.cs               # A permanent stat potion made out to one character
│   │   └── item_database.cs             # Every item definition
│   │
│   ├── magic/                           # Spells (Phase 6)
│   │   ├── spell.cs                     # The 11 spells + Mage Blast: recipes, targets, cooldowns
│   │   ├── spell_costs.cs               # Amounts by rarity and the save's difficulty extra
│   │   ├── spell_book.cs                # A caster's known spells and cooldowns
│   │   ├── spell_effects.cs             # Spell numbers, and the Doom / Fortune's Favor / Combat Elixir effects
│   │   ├── spell_focus.cs               # Staves and wands as spell foci, and the Arcane Mastery's multiplier
│   │   ├── spell_offers.cs              # Each spell NPC's offer (rolled once per save) and the scroll price
│   │   └── stat_potions.cs              # The 6 permanent stat potions: recipes, fees, caps, crafting, drinking
│   │
│   ├── world/
│   │   ├── map_manager.cs               # Map generation and navigation
│   │   ├── map_node.cs                  # One map location
│   │   ├── city.cs
│   │   ├── boss_encounter.cs
│   │   ├── encounter_size.cs            # How many enemies an overworld fight has (the touched enemy's group)
│   │   └── overworld_enemy_spawn.cs     # Enemies that roam an area and start a fight on contact
│   │
│   ├── progression/
│   │   ├── leveling_system.cs           # The one XP curve (player + companions), difficulty XP
│   │   ├── loot_table.cs                # Loot tables and loot generation
│   │   └── quest_system.cs              # The old, unused quest system - commented out (dormant)
│   │
│   ├── quests/
│   │   ├── quest.cs                     # Base quest
│   │   ├── quest_manager.cs
│   │   ├── quest_objective.cs
│   │   ├── quest_reward.cs
│   │   ├── quest_view.cs                # The quest log as data for Godot (QuestView)
│   │   └── *_quest.cs                   # Quest types: boss_defeat, final_boss, enemy_kill,
│   │                                    # gold_collection, level, equipment, weapon_upgrade, challenge,
│   │                                    # npc_unlock (the locked NPCs' quests and their content)
│   │                                    # apprentice (the 4-step questline that opens enchanting)
│   │                                    # story (the Main story quests between bosses, with stages)
│   │
│   ├── menus/                           # Old console menus - whole files commented out, reference only
│   │   ├── job_board.cs
│   │   ├── settings_menu.cs
│   │   └── statistics_menu.cs
│   │
│   ├── systems/
│   │   ├── RNG_manager.cs               # All randomness (seeded, reproducible)
│   │   ├── difficulty_scaler.cs
│   │   ├── day_night_cycle.cs           # Day/night: 10-minute phases, the after-pause roll, night enemies
│   │   ├── game_events.cs               # The one stream of non-combat game events (statistics now, quests later)
│   │   ├── game_log.cs                  # One channel for text messages (fed into the combat log during a fight)
│   │   ├── game_settings.cs             # Per-save settings: difficulty and the hidden gameplay ones
│   │   ├── global_settings.cs           # Settings shared by every save: display, confirmations, text speed, audio (SettingChanged)
│   │   └── statistics_tracker.cs        # Listens to the fights and GameEvents (Connect)
│   │
│   └── data/
│       ├── global_settings_store.cs     # The global settings file (settings.cfg, next to the saves)
│       ├── save_data.cs                 # Save file structure (JSON)
│       └── save_manager.cs              # Save/load
│
├── godot_project/                       # The Godot frontend - structure from docs/godot_frontend_plan.md;
│   │                                    #   most .cs files are empty placeholders until each screen is built
│   ├── project.godot
│   ├── RNGtheGameGodot.csproj           # References game_logic/GameLogic.csproj
│   ├── autoload/                        # Game.cs, SceneRouter.cs, Notifier.cs
│   ├── scenes/
│   │   ├── boot/                        # Boot.cs
│   │   ├── main_menu/                   # MainMenu.cs, NewGamePanel.cs, LoadPanel.cs
│   │   ├── tutorial/                    # IntroStory.cs
│   │   ├── world/                       # World.cs, WorldHud.cs, WorldMap.cs, MapController.cs (out of date)
│   │   │   ├── areas/                   # Area.cs; routes/, towns/, camps/ (empty)
│   │   │   ├── actors/                  # PlayerActor.cs, OverworldEnemy.cs, NpcActor.cs
│   │   │   └── interactables/           # Chest.cs, SavePoint.cs, AreaExit.cs, BossTrigger.cs
│   │   ├── combat/
│   │   │   ├── combat_scene.tscn        # The combat test scene (works)
│   │   │   ├── CombatSceneController.cs
│   │   │   ├── CombatResult.cs
│   │   │   └── components/              # entity_slot.tscn + EntitySlot.cs (work); ActionBar, TurnOrderBar,
│   │   │                                #   AbilityPicker, ItemPicker, TargetPicker, FloatingText,
│   │   │                                #   CompanionToggle, BossBanner, CombatLog
│   │   ├── overlays/
│   │   │   ├── pause/                   # PauseMenu.cs
│   │   │   ├── party/                   # PartyMenu.cs, MemberTab.cs, InventoryTab.cs, RosterTab.cs
│   │   │   ├── quests/                  # QuestLog.cs, QuestGiverScreen.cs, JobBoardScreen.cs
│   │   │   ├── shop/                    # ShopScreen.cs
│   │   │   ├── blacksmith/              # BlacksmithScreen.cs
│   │   │   ├── dialogue/                # DialogueBox.cs
│   │   │   ├── settings/                # SettingsMenu.cs
│   │   │   ├── statistics/              # StatisticsScreen.cs
│   │   │   └── save/                    # SaveScreen.cs
│   │   ├── popups/                      # LootPopup.cs, Toast.cs, ConfirmDialog.cs
│   │   ├── endings/                     # GameOver.cs, Ending.cs, Credits.cs
│   │   └── debug/                       # DebugGridOverlay.cs (works), TestFight.cs
│   ├── ui/
│   │   ├── theme/                       # (empty)
│   │   └── components/                  # HealthBar.cs, ItemSlot.cs, ItemTooltip.cs, StatRow.cs
│   └── assets/                          # (empty) sprites/, tiles/, maps/, ui/, fonts/, audio/
│
├── tests/                               # Unit tests (xUnit)
│   ├── GameLogicTests.csproj            # The test project
│   ├── xunit.runner.json
│   ├── RNGManagerTests.cs
│   ├── LevelingSystemTests.cs
│   ├── DifficultyScalerTests.cs
│   ├── DifficultyPartyTests.cs          # The party's side of the difficulty: hit penalty and max health
│   ├── EnemyRosterTests.cs              # The regular enemies' worked numbers, behaviour and names
│   ├── EffectTimingTests.cs             # Effects and cooldowns count the owner's own turns
│   ├── DayNightTests.cs                 # The day/night clock, night enemies, shops closed at night
│   ├── ArmyCampTests.cs                 # The army camp's waves, the pot, surrendering
│   ├── FormationTests.cs                # Formation slots, rows, Reposition, the 2:1 targeting
│   ├── ItemCatalogTests.cs              # The catalog trim: what's in play, signature and dormant items
│   ├── GameSettingsTests.cs             # Per-save and global settings, SettingChanged, the settings file, older saves seeding it
│   ├── PlayerGenderTests.cs             # Gender picked at character creation, saved, older saves load as Male
│   ├── StatisticsTrackerTests.cs
│   ├── StatisticsWiringTests.cs
│   ├── BossStatsTests.cs
│   ├── BossVisibilityTests.cs
│   ├── BossProgressionTests.cs          # Bosses open in order, counting wins, restore/reset, challenge refusals, boss gold, a boss fight won and lost
│   ├── ShopTests.cs                     # Shop tiers and price layers, buying and selling with refusals and events, restock counters and the flee penalty
│   ├── UpgradeTests.cs                  # Gear XP, upgrade costs and the blacksmith's discount, refusals, payment, free upgrades, the level cap, each weapon path
│   ├── CyclopsBrothersTests.cs
│   ├── DemonPrinceTests.cs
│   ├── FinalBossTests.cs
│   ├── GiantCentipedeTests.cs
│   ├── LibrarianMonkTests.cs
│   ├── SlimeDragonAndCaptainTests.cs
│   ├── LootGeneratorTests.cs
│   ├── CombatManagerTests.cs
│   ├── AbilityRescaleTests.cs           # Every ability's level 1 / max values, side bonuses, rank names
│   ├── SpellCoreTests.cs                # The spell list, costs, spellbooks, casting and paying
│   ├── SpellEffectTests.cs              # What each spell does, hit rolls, Doom's luck
│   ├── SpellFocusTests.cs               # Staff and wand spell bonuses, the Arcane Mastery
│   ├── SpellScrollTests.cs              # Spell NPC offers, buying and reading scrolls, saving them
│   ├── StatPotionTests.cs               # Stat potion recipes, fees, caps, crafting, drinking, saving
│   ├── CompanionPartyTests.cs           # Saved direct control, a companion leaving for good
│   ├── CompanionGearTests.cs            # Companion gear swaps, signature warnings, join-level gear, Risk's armor bonus
│   ├── BoonTests.cs                     # Ice and acid bolts, bolt sources, Boon's 95% ceiling, his crossbow at the blacksmith
│   ├── ChanceFormTests.cs               # Chance's human form: the unlock, the 20% switch, cat gear doing nothing, saving
│   ├── FieryTests.cs                    # Fiery: her spells, anger, wild magic, backfires, anger damage, auto choices
│   ├── FlukeTests.cs                    # Fluke: the Lucky Aura, his luck spells, the fizzle-or-backfire gamble, attacking on auto
│   ├── RecruitmentTests.cs              # Companion offers in story order (everyone joins), join level, late-recruit ability levels, saving and older saves
│   ├── TutorialPassTests.cs             # The tutorial pass: Skarn's Thick Hide, Chance's one revive, a lost tutorial replayed, the potion step
│   ├── EconomyTests.cs                  # Guaranteed fight gold and its bonus tier, component favour, selling components, the upgrade choice
│   ├── EncounterSizeTests.cs            # Group sizes: the roster ranges, level and difficulty growth, the cap of 8, night groups
│   ├── ChestSaveTests.cs                # Opening a chest once, what a full bag leaves in it, taking it later, saving opened chests
│   ├── QuestCoreTests.cs                # Main/Side, the Locked state and story-order unlocking, saved reward items
│   ├── NpcUnlockQuestTests.cs           # Locked NPCs, the three unlock quests, their thank-yous, her shop, saving
│   ├── EnchantingTests.cs               # Enchant tiers and strengths, the apprentice's steps, enchanting, effects in a fight, saving
│   ├── QuestViewTests.cs                # The quest log as data: views, order, locked quests title only, accept/track
│   ├── StoryQuestTests.cs               # Story quests: one per boss gap, hidden while locked, stages, saving, events, the boss gate
│   ├── NewAbilitiesTests.cs             # Gambler's Strike, Second Chance, Lifesteal, Riposte, Bulwark
│   ├── GearXPTests.cs                   # Weapon and armor XP from hits, the flat cost, the blacksmith flag
│   ├── AbilityXPTests.cs                # Ability XP: flat costs, active/passive XP, the companions' half share
│   ├── CombatAITests.cs                 # The one decision-maker: companion patterns and their 2:1 picks
│   ├── DamageCalculatorTests.cs
│   ├── PlayerTests.cs
│   ├── QuestManagerTests.cs             # The quest manager: accept, track, complete, claim, unlocks, boss quests, save setters
│   ├── SaveManagerTests.cs
│   └── TurnManagerTests.cs
│
├── docs/
│   ├── to_do_list.md                    # What is still to do: build / decide / test / other
│   ├── done.md                          # What is finished (entries move here from to_do_list.md)
│   ├── code_review_notes.md             # Reasoning, code findings and history behind the to-do list
│   ├── godot_frontend_plan.md           # Planned folder/file structure of the Godot frontend
│   ├── abilities.md                     # The player's abilities and their current numbers
│   ├── ability_rescale.md               # Every ability's level 1 / max values for the 10-40 caps (final)
│   ├── boss_ideas_archive.md
│   ├── boss_stats_draft.md              # The reasoning behind every boss's level-1 stats
│   ├── catalog_trim.md                  # Keep-list of weapons and armor after the catalog trim (final)
│   ├── enemy_roster.md                  # The MVP regular enemies: stats, groups, behaviour and names (final)
│   ├── spell_list.md                    # The MVP spells, their recipes and effects, and the stat potion recipes (final)
│   └── player_class_system.md
│
├── tools/
│   ├── git_time_tracker.py              # Development hours estimate from git history
│   └── xp_estimate.py                   # Checks XP numbers (curve, ability and gear XP) before they go into code
│
├── .githooks/                           # Shared git hooks (post-merge, pre-push)
├── .vscode/
├── Program.cs                           # Console entry point - only says the game is played through Godot
├── RNGTheGame.csproj                    # Console project
├── RNGtheGame.sln                       # Solution: console app, game_logic, tests, Godot project
├── SRS.md                               # Original requirements document (to be rewritten at the end)
├── .gitignore
└── README.md
```

## Key Features Implemented

### ✅ Entity System
- **Entity base class** provides shared functionality (health, effects, damage)
- **Player** inherits from Entity with experience, gold, inventory, and equipment
- **EnemyBase** inherits from Entity with combat stats and AI
- **Effect system** for buffs/debuffs (AttackBoost, DefenseBoost, Rage, Poison, etc.)

### ✅ Combat System
- **Turn-based combat** with turn manager
- **Damage calculator** with critical hits, armor reduction, accuracy checks
- **Combat manager** orchestrates the full combat flow
- **Ability effects** can be applied during combat

### ✅ RNG System
- **Seeded RNG** for reproducible randomness
- **Comprehensive methods**: Roll, RollDice, NextBool, weighted selection
- **Collection operations**: Shuffle, SelectRandom, SelectRandomUnique
- **Statistics tracking** for debugging

### ✅ Progression System
- **Leveling System** with exponential XP curves
- **Enemy scaling** based on level
- **Item upgrade costs** and material requirements
- **Ability ranking** system (Novice → Legendary)

### ✅ Difficulty Scaling
- **Party-based scaling** considers player + companions
- **Difficulty modes**: Normal, Hard, Difficult, Unfair
- **Boss/Elite modifiers** (3x health for bosses, etc.)
- **Loot quality scaling** based on difficulty

### ✅ Data Persistence
- **Save/load system** using JSON serialization
- **Auto-save and quick-save** functionality
- **Save file management** (list, delete, get info)
- **Play time tracking**

### ✅ Comprehensive Testing
- **411 unit tests** across all systems
- **Statistical validation** for randomness (1000+ iterations)
- **Edge case coverage** and error handling
- **Isolated test environments** (temporary save directories)

## Current Status

**Phase**: Core Game Logic Implementation (Console-based)
- ✅ Entity system with inheritance
- ✅ Combat system (damage, turns, actions)
- ✅ RNG and difficulty scaling
- ✅ Save/load functionality
- ✅ Comprehensive unit tests
- 🚧 Map/world navigation (stub implementation)
- 🚧 Full item/loot system
- 🚧 Quest system
- ⏳ Godot integration (planned)

## Running Tests

```bash
# Run all tests
dotnet test

# Run specific test file
dotnet test --filter "ClassName=RNGManagerTests"

# Run with verbose output
dotnet test -v detailed
```

## Building

```bash
# Build the project
dotnet build

# The console program only prints that the game is played through Godot
dotnet run
```

To play, open `godot_project/` in Godot.

## Design Principles

1. **Separation of Concerns**: Game logic is completely independent of UI/Godot
2. **Entity Inheritance**: All entities (Player, Enemy, NPC) share common base functionality
3. **Testability**: All systems are unit tested with comprehensive coverage
4. **Reproducibility**: RNG uses seeds for debugging and testing
5. **Scalability**: Difficulty scales based on party composition and level
6. **Data Integrity**: Save/load system preserves all player state

## Future Plans

- Complete map/world navigation system
- Implement full quest system
- Add more enemy types and abilities
- Integrate with Godot for visual presentation
- Add multiplayer/co-op support
- Implement achievement system
