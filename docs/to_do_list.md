# RNGtheGame - To-Do List

**Four sections:**
1. **Ready to build** - fully decided, just needs coding.
2. **Needs creative input** - a decision, design or numbers from you come first.
3. **Built, needs testing** - written but not yet built and played. Each item says what to check.
4. **Other** - non-code work, and ideas parked until after the MVP.

**Rules**
- A feature with parts in several states is split across sections under the same name (e.g. "Boon"), so search for the name to see all of it.
- When an item is finished (built **and** tested) or fully resolved, move it to `done.md`.
- The reasoning, code findings and history behind each item are in `code_review_notes.md`. `(notes: ...)` points to the matching place there.
- 🔴 = high priority. ⛔ = blocked by something else (says what).

---

# 1. Ready to build

### Build order (decided 2026-12-01)
Build in this order so nothing built early needs reworking later. Blocked (⛔) items wait for what blocks them.
1. ~~**Cleanup that later work sits on**~~ - done 2026-12-01 (`event_system.cs` deleted, `CombatAction` enum renamed, duplicate effects merged, dead leftovers removed, duplicate save code and champion keys deleted, weapon masteries merged - see `done.md`).
2. ~~**🔴 Statistics events**~~ - built 2026-12-01, needs testing (section 3, Game systems). Gear XP, ability XP triggers and quest progress will listen to the same events (`GameEvents` and the fights).
3. ~~**Item data**~~ - built 2026-12-02, needs testing (section 3, Items and loot): catalog trim (with staves and wands going dormant - they come back as spell foci in Phase 6, decided 2026-12-03) + whole-catalog loot + loot picks the rolled rarity; player classes out of the MVP; healing sweets; component data and drop amounts; pre-rolled weapon upgrades; stacking respects XP; weapon screens show the real damage.
4. ~~**Combat core**~~ - built 2026-12-02, needs testing (section 3, Combat): one combat decision-maker; one heal path (for Hellfire's heal block and the passive healing bonus); the Demon Prince's 6 conditions and the Imp's.
5. ~~**XP, levels and abilities**~~ - built 2026-12-04, needs testing (section 3, Levels): the XP script (`tools/xp_estimate.py`), one curve for the player and companions, fight XP (a guaranteed base plus one random tier), ability XP and the companions' half share, party-wide abilities, the ability rescale (`ability_rescale.md`), the 5 new abilities, gear XP.
6. **Magic:** spells and components, Mage Blast, known spells, scrolls and spell NPCs, Combat Elixir as a spell, the formation/army camp spell hooks, `RollWithLuck` for spells; component amounts per recipe; staves and wands back as spell foci and the Arcane Mastery rework; permanent stat potions. **Steps 1-3 built, need testing** (section 3, Items and loot): step 1 the spell core and step 2 the effects (2026-12-04), step 3 staves and wands as spell foci, the Arcane Mastery and the set starting weapon (2026-12-14), step 4 learning spells from scrolls and town spell NPCs (2026-12-14), and the permanent stat potions (2026-12-14). **Phase 6 is built.** Left over, waiting on other phases: the player getting Mage Blast (the magic component seller's quest, Phase 8) and putting potion crafting on her screen (she's in "New NPCs"). Next: Phase 7, companions.
7. **Companions:** control toggle save, recruitment, gear rules, Boon, Chance's human form, Fluke, Fiery, Risk's leave hook. **Phase 7 is built, needs testing** (section 3, Companions): step 1 the control toggle and leaving for good, step 2 gear rules, step 3 Boon, step 4 Chance's human form, step 5 Fiery and companion spellcasting (2026-12-14), step 6 Fluke and step 7 recruitment (2026-12-15). Left over: where in the story each offer happens (the map and story scenes call `GameManager.OfferNextCompanion`). Next: Phase 8, quests.
8. **Quests:** Main/Side, locked state, item reward saving, NPC unlock quests, apprentice and enchanting, Ranger fold, quest text as data, the Princess transition; then rewrite `QuestManagerTests`.

**Anytime:** the settings split, gender selection, and the tutorial pass (Chance's revive, potion step timing, Skarn's Thick Hide).

### Bosses - strength
Nothing left here - the hand-set boss stats are built (section 3). Boss rewards are with the XP rework ("Enemy XP and gold values become the guaranteed base reward", Combat).

### Bosses - one by one
- [ ] **Companion → boss plumbing for Risk** - a leave-party trigger built as a hook a story moment will call (it goes between boss #7 and #8 - decided 2026-11-19), and a way to turn the companion Risk into the Captain boss (built 2026-11-11 as a standalone boss - section 3). On leaving: gear the player equipped on him goes back to the bag; his own Royal Guard armor leaves with him.
- [ ] **Princess: quest-giver → boss transition.** 🤫 She gives story quests for most of the game, then becomes the final boss (built 2026-11-11 as a standalone boss - section 3). Needs the story quests and the moment she turns. No foreshadowing text anywhere.

### Companions
- [ ] **Save the per-companion direct-control toggle** (it is lost on load today). **Built 2026-12-14** (section 3, Companions, "Direct control saved; leaving for good").
- [ ] **Recruitment beyond the tutorial** - a real way to recruit companions. Only Chance can be recruited today. Order (decided 2026-11-19): Chance (tutorial), Fiery the Mage, Boon, Risk, Felicity, Fluke. **Decided 2026-12-15:** the story offers them in that order; the player can turn any down for now except Chance and Risk, who the story needs, and recruit them any time later; a late recruit's abilities match their join level. **Built 2026-12-15** (section 3, Companions, "Recruitment").
- [ ] **Companion gear rules** (decided 2026-11-19): companions join with their signature gear at their join level, with pre-rolled upgrades. Everything can be swapped, but moving a signature item off its owner shows a "may not be as effective" warning. Chance can't wear gear in cat form. Risk's block chance gets +0 / +3 / +6 / +10% from his armor's rarity (still capped at 70%). **Built 2026-12-14** (section 3, Companions, "Companion gear rules").
- [ ] **Boon's changes** (decided 2026-11-19): Ice bolt (25% freeze = `SkipTurnEffect`), Acid bolt (defense about -30% for 3 turns). The Shop Keeper sells Piercing and Pinning only; Fire, Ice and Acid come from chests and drops. Drop his unwired +10% accuracy passive, with 95% as his ceiling. His crossbow has Uncommon-level damage and upgrades like any weapon. **Built 2026-12-14** (section 3, Companions, "Boon's bolts and ceiling").
- [ ] **Chance: human form and form switching** - comes after the Demon Prince in the story (decided 2026-11-19): in human form he uses a weapon and gear like the player (gear does nothing while he's a cat). After each attack, a fixed 20% chance flips his form for next time. Save his current form. **Built 2026-12-14** (section 3, Companions, "Chance's human form").
- [ ] **Fluke: build him** (decided 2026-11-19): a passive party aura (placeholder "Lucky Aura") - each party hit, crit and damage roll has about a 10% → 30% chance (with his level) to be rolled twice, keeping the better. Needs a new party-wide effect (today's effects are single-target only). Any weapon, simple auto. He can cast luck spells; any other spell is a 50/50 fizzle (turn and components wasted) or backfire on him. **Built 2026-12-15** (section 3, Companions, "Fluke").
- [ ] **Fiery the Mage: rework `companion_mage.cs`** into the angry wild-magic Mage - now a woman named Fiery (decided 2026-11-19 - full rules in `done.md`): a 0-100 anger meter; wild-spell chance = half her anger; above 75 anger, about 1 in 4 wild spells backfires on the party; anger adds up to +50% spell damage; on auto she Defends to calm down above 75. She starts with Fireball, Frost Lance, Chain Lightning, Poison Cloud and Mage Blast (decided 2026-11-20). She is the second recruit, so she needs the magic system early. **Built 2026-12-14** (section 3, Companions, "Fiery's rework").

### Combat
- [ ] **Enemy roster leftovers** (after the rebalance build, 2026-11-24 - see section 3):
  - **Component favour:** spiders and beetles drop bug components, and Fungusoars mushroom components, at 2x weight - with "Component drops" (Items, loot and magic).
  - **Base XP and gold:** `StandardEnemy.StandardXPPerLevel` (50) and `StandardGoldPerLevel` (12) are placeholders, times each enemy's XP weight - set them with the XP rework.
- [ ] **Enemy XP and gold values become the guaranteed base reward**, with a random extra on top. Do this together with XP rework item "Random XP rewards" below. Bosses too: today a boss's fight XP is rolled from its level and its gold from the loot table, so `BossEnemy.XPValue`/`GoldValue` and the scaler's boss reward multipliers (XP x5, gold x3-5) aren't used yet - wire them in here (decided 2026-11-10, left out of the boss stat build 2026-11-11).
- [ ] **Formation leftovers** (the rows and Reposition are built - section 3, "Formation, rows and Reposition"):
  - **Spells:** spells ignore rows - the spell build must not add the -10 or the melee cut.
  - **Godot:** the formation view in the party menu (`PartyManager.SetFormationSlot`), the rows on the combat screen (`CombatManager.GetSlot`/`GetRow`), and the Reposition button (target a party member or an empty slot - `GetValidTargets(actor, ActionType.Reposition)` and `GetFreeSlots()`).
  - **Tutorial text:** Reposition is now one of the actions to try in the Skarn fight; its hint text comes with the tutorial writing.

### Tutorial
- [ ] **Chance revives the player once** (decided 2026-11-23): the first time the player goes down in the Skarn fight, Chance revives them (with a short line) and the fight goes on. A second fall loses, and the tutorial is replayed (today any loss goes to Game Over).
- [ ] **The potion step comes after Skarn's first hit on the player** (decided 2026-11-23), so using the potion has a visible effect.
- [ ] **Skarn's Thick Hide** (decided 2026-12-01): any damage above 20 in one hit is halved (rounded by chance), so Chance's big rolls are blunted (100 → 60) while the player's hits (about 4-18 at level 1) pass untouched. The log says "the blow glances off Skarn's thick hide". Same rule on every difficulty. Flat or % defense was rejected - flat hurts the player's small hits more, and % keeps Chance's share. Changes the Skarn fight, so check `BossStatsTests` and any tutorial tests. Build it in one tutorial pass with the two items above.

### XP, levels and abilities
_The per-boss level target is decided (2026-11-19 - table in `done.md`): party levels 1 / 5 / 10 / 15 / 20 / 25 / 30 at bosses #1-#8, 35-38 at the final boss, about 8-12 regular fights between bosses._

### Items, loot and magic
- [ ] **Mage Blast - the free, very weak spell** (decided 2026-11-19): no components, never misses, low damage (about half a basic weapon hit at the same level), can't crit, no cooldown. Its name or description must make clear it is weak because it uses none. Fiery and Fluke always have it; the player only gets it once the magic component seller is unlocked (their side quest completed).
- [ ] **Every spell needs components**, all drawn from the one shared pouch. **The core and the effects are built (2026-12-04 - section 3, "The spell core" and "The spell effects"): the list, costs, paying, the 4th-slot pick, cooldowns, free in the army camp, hit rolls, crits and every spell's effect.** Each spell needs 3 unique components, none shared with another spell (decided 2026-11-20 - recipes in `spell_list.md`). **Each component in a recipe has an amount by rarity** (decided 2026-12-03): Common (mushrooms, berries, herbs) x3, Uncommon (bugs, charms) x2, Rare (the crystal, the ember) x1 - the "any X" slot follows the same rule. **Difficulty adds to the Common and Uncommon amounts** (decided 2026-12-03): Normal +0, Hard +0-1, Difficult +1-2, Unfair +2-3, rolled separately for each component of each spell (2 bugs on Normal: 2-3 on Hard, 3-4 on Difficult, 4-5 on Unfair). Rare components (the crystal, the ember) get no roll: +1 on Unfair only, +0 on every other difficulty, so Doom and Rekindle need 1 Rare (2 on Unfair). My default: rolled once per save (re-rolled if the difficulty changes), so a spell's cost never changes mid-game, the menu can show exactly what's missing, and reloading can't re-roll it. Spells only - not the stat potions; the army camp's free spells and Mage Blast are unaffected. **The stat potions take amounts too, one more than spells** (decided 2026-12-04 - they're permanent): Common x4, Uncommon x3, Rare x2, with no difficulty extra. Some spells also need a 4th from a named group ("any bug"), and the player picks which one is spent (a pick prompt handed back for Godot; on auto, spend whichever one the party has most of). The 4th doesn't change the effect. Spells scale with the caster's level and don't level up themselves. **"A basic hit"** (the yardstick for spell damage - Fireball 1.5x, Mage Blast about half) **is 10 + 2.5 x the caster's level** (decided 2026-12-04 - about 12 at level 1, 60 at 20, 110 at 40; one number to retune). Only the big spells have cooldowns (placeholders: Doom 4 turns, Rekindle 5, Chain Lightning 2, Poison Cloud 2 - updated 2026-11-24). **Rekindle** (added 2026-11-24) revives a fallen ally at 25% max HP with the revival potion's speed penalty - reuse the revive path from `UseRevivePotion`. The spell list is final (2026-11-24): 11 spells plus Mage Blast. Spells aimed at enemies roll to hit with the caster's accuracy (one roll per enemy, components spent even on a miss); heals and buffs on allies always land. Damage spells can crit with the caster's crit chance. A spell without its components is greyed out, and the menu lists what's missing. All decided 2026-11-20.
- [ ] **Staves and wands are spell foci** (decided 2026-12-03 - replaces "parked until after the MVP" from 2026-12-01; see `done.md`). They're back in the MVP: all 12 rejoin the keep-list (`ItemDatabase.WeaponsInPlay`, 42 → 54) when magic is built, so they don't drop before they do anything. **Not needed to cast** - anyone who knows a spell casts it with components; a staff or wand only makes the holder's spells better. The bonus is by type and grows with rarity (placeholders): **staff - +spell damage** (Common +5%, Uncommon +10%, Rare +15%, Legendary +25%); **wand - +spell hit and crit chance** (Common +3/+2, Uncommon +5/+3, Rare +8/+5, Legendary +12/+8). For plain attacks they stay ordinary ranged weapons. **The Arcane Mastery comes back** (the staff + wand family), reworked to strengthen the staff/wand spell bonus (placeholder: the bonus x1.0 at level 1, up to x2.0 at max). **Arcane Mastery gives the spell bonus only** (decided 2026-12-04) - no plain-attack bonuses like the other families. **Decided 2026-12-14** (see `done.md`): Mage Blast gets the staff damage (damage only - it never misses or crits); Fiery and Felicity are back on the Wooden Staff and the Quarterstaff (Fiery's "+15% Staff damage" passive is still Phase 7); no staff or wand starter - the weapon choice is gone and every player starts with the **Woodcutter's Axe** (the story needs a set item). **Built 2026-12-14** (section 3, Items and loot, "Staves and wands as spell foci").
- [ ] **Permanent stat potions** (decided 2026-11-20 - see `done.md`): crafted by the magic component seller. The player brings the potion's 4 components (Common x4, Uncommon x3, Rare x2 each - decided 2026-12-04) and pays her a crafting fee, and she makes it. They're never shop stock. Each one gives the player or a companion a small permanent boost to Max HP, Speed, damage, defense, crit or accuracy, with a cap per stat per character. Build: a crafting option at her shop (check the components and gold, take them, give the potion), a permanent-bonus stat on each character for damage, defense, crit and accuracy (added on top of gear, saved), a count of potions drunk per stat (saved, for the cap), the potion items, and a "this character has reached the cap" message handed back for Godot. Recipes are in `spell_list.md`. Boosts stay with the character, so they leave with Risk. **Numbers (decided 2026-11-23):** per potion +10 Max HP, +1 Speed, +2% damage, +2 defense, +1% crit, +1% accuracy; cap 10 potions per stat per character, Speed 5 (accuracy still never above 95%). Fee: 100 gold + 50 for each potion of that stat the character has already drunk (the fee depends on who will drink it, so the craft needs a target). Names: Vigor / Swiftness / Might / Iron / Keen / Eagle-Eye Draught. **Built 2026-12-14** (section 3, Items and loot, "Permanent stat potions"). ⛔ Still to do: offer the crafting on the magic component seller's screen once she exists ("New NPCs", Game systems).
- [ ] **Combat Elixir becomes a spell** (with components), not a consumable. **The spell is built (2026-12-04 - section 3, "The spell effects")**, and the consumable went dormant 2026-12-14 (no longer drops or is stocked; old saves still load it - section 3, "Staves and wands as spell foci").
- [ ] **Spell scrolls and town spell NPCs** (decided 2026-11-20 - see `done.md`): the player learns spells from scrolls, either bought or given by an NPC. Each town has one spell NPC. It offers up to 3 spells picked from the ones the player doesn't know yet, or only the ones that remain if fewer than 3 are left, so there's always a new spell to get. The player gets one of them at random, and can read every offered description first. The offer and the pick are rolled once per save, so reloading can't change them. Scrolls teach the player only. A bought scroll costs more for each spell the player already knows (placeholder: 100 gold, plus 100 per spell known - decided 2026-11-20). Build: a known-spells list on the player (saved), a scroll item that teaches a spell, and the NPC offer and roll (saved per NPC). Whether each NPC sells the scroll or gives it is set per NPC with the fixed map. **Built 2026-12-14** (section 3, Items and loot, "Learning spells: scrolls and spell NPCs"). ⛔ Still to do with the fixed map: place each town's NPC (id, name, sell or give), and a Godot screen.
- [ ] **Component drops** (decided 2026-11-23): a component drop gives 1-3 of a Common or 1 of an Uncommon. Each map area favours one or two groups (2x drop weight, e.g. mushrooms in forests). **The amounts were built 2026-12-02** (section 3); ⛔ the area favour needs the fixed map.
- [ ] **The first Negativity Crystal is given by an NPC** as a story or quest reward (decided 2026-11-23), so Doom isn't locked behind luck. After that it stays a Rare drop. ⛔ Which NPC comes with the fixed map.
- [ ] **Shop:** pouch components can't be sold yet. (Buying something that won't fit no longer takes the gold - fixed 2026-11-10, see section 3.)
- [ ] **Chests and the ground keep items the player couldn't carry**, so they can come back for them. ⛔ Needs map objects.

### Quests
- [ ] **Wire quest progress for the new NPC unlock quests**, once those exist (section 1 Quests, "NPC unlock quests" below) - boss quests are done (section 3).
- [ ] **Main quests unlock in story order**, with a new "locked" quest state that is saved. (Boss quests already follow the boss order since 2026-11-11 - only the next boss's quest is shown, later ones stay `NotDiscovered`, worked out from the boss progress so nothing new is saved. This item is for the other main/story quests.)
- [ ] **Save quest item rewards** (only gold and XP are saved today).
- [ ] **NPC unlock quests** - one side quest per NPC, done in any order. The NPC is fully locked (no buying, selling or upgrading) until it's done. Build: an "unlock this NPC" quest type, a saved unlocked flag per NPC, and `OpenShop`/`OpenBlacksmith` etc. refusing a locked NPC. Completing the magic component seller's quest also unlocks Mage Blast for the player (decided 2026-11-19). Each NPC gives their own quest. **Content (decided 2026-11-24):**
  - **Shop Keeper:** goblins keep raiding his supply cart. Win 3 goblin fights near town. Thank-you: 3 Honey Drops.
  - **Blacksmith:** bandits stole his hammer. Beat a bandit group with a named leader (a regular Bandit with a set name, not a boss). Thank-you: the first weapon or armor upgrade is free.
  - **Magic component seller:** bring her samples - 1 mushroom, 1 bug and 1 lucky charm (any from each group; they are handed over). It teaches the player what components are. Thank-you: Mage Blast.
  - Each also pays normal side-quest XP and gold.
  - All three are early-game quests, so the shops open quickly.
- [ ] **The blacksmith's apprentice - a 4-step questline** (decided 2026-11-24). One step opens after each of bosses #2, #4, #6 and #7, so it runs alongside the story:
  1. Find a rare ore in a cave (a fight).
  2. Bring components for a test enchant.
  3. Escort him to an old forge (a fight on the route).
  4. Retrieve his master's lost notes from a dangerous area.

  Each finished step unlocks a tier of enchanting (next item). Locations come with the fixed map.
- [ ] **Weapon enchanting at the apprentice** (decided 2026-11-24):
  - **One enchant per weapon.** Re-enchanting replaces it.
  - **Cost:** gold (rising with the weapon's rarity) plus 2-3 fitting components (e.g. Flame takes Kellycones and Rubeetles).
  - **Enchants:**
    - Flame: 15% chance to burn
    - Frost: 15% chance to slow
    - Venom: 15% chance to poison
    - Storm: 10% chance to also hit a 2nd enemy
    - Keen: +5% crit
    - True: +5% accuracy
    - Vampiric: heals 10% of the damage dealt
  - **Tiers by questline step:**
    - Step 1: Flame and Keen
    - Step 2: Frost and True
    - Step 3: Venom and Storm
    - Step 4: Vampiric, and every enchant gets stronger (e.g. 15% → 25%). Weapons already enchanted upgrade for free.
  - **Saving:** the enchant is saved on the weapon.
  - Vampiric overlaps the new Lifesteal ability - if both are on, they add up (my default, to retune).
  - Component recipes per enchant and the gold prices are placeholders, to set with the build.
- [ ] **Fold the Veteran Ranger into the quest log** (decided 2026-11-24): boss quests appear on their own when the next boss is revealed (already the rule), and are claimed from the quest log, with no giver to visit. The Ranger can stay as a dialogue-only NPC for lore. Retire the boss-quest part of `quest_giver.cs` (comment it out, as with the other console menus).
- [ ] **Main and side quests** (decided 2026-11-24): one `QuestManager` with a Main/Side category on each quest. Main = boss quests and the Princess's story quests, unlocked in story order. Side = NPC unlock quests, the apprentice line and everything else. The unused `progression/quest_system.cs` goes dormant (kept, like the other parked code).
- [ ] **New NPCs:** the magic component seller (rarer components only, and she crafts the permanent stat potions for a fee - see Items, loot and magic; the crafting itself is built - `GameManager.CraftStatPotion` - and only needs her screen to call it) and the blacksmith's apprentice (weapon enchanting, unlocked through his own quest line). There is no baker: the Shop Keeper sells the healing sweets and the common components.
- [ ] **Move quest text into data the Godot screens can show** (the console prints became `GameLog` messages 2026-11-10; quest screens still need the text as data).

### Game systems
- [ ] **Settings:** remove `ColoredText` and `UseEmojis` (code, save, tests). Hide the RNG-algorithm and auto-save settings in the MVP. Add a "setting changed" signal. Wire each kept setting. **Split global and per-save** (decided 2026-11-24):
  - **Global** (in their own settings file next to the saves, also used on the title screen): audio volume, text speed, display options (turn order, combat log, damage numbers, enemy stats) and confirmations.
  - **Per save:** difficulty (locked at creation) and any gameplay setting.
  - An old save's settings seed the global file the first time it's loaded, if the global file doesn't exist yet. Check `GameSettingsTests` and the save tests when this changes.
- [ ] **Day/night leftovers** (the clock is built - section 3, "Day and night"):
  - **Night spawn lists:** each area uses its night list at night - with "Per-area enemy spawn lists" below. ⛔ Needs the map.
  - **The manual switch only at inns and save campsites:** `GameManager.SwitchDayNight()` works anywhere in the world today. Put it in the rest menu with "`Rest()` becomes an inn-based mechanic" below. ⛔ Needs the map.
  - **Godot:** call `GameManager.AdvanceClock(delta)` every frame, tint the map darker at night (`DayPhaseChanged`), and show `LastRefusalReason` when a shop or the blacksmith is closed.
- [ ] **`Rest()` becomes an inn-based mechanic** - the same rest menu as the day/night switch (decided 2026-11-23). Inns heal fully; save campsites switch day/night and save, but don't heal.
- [ ] **Save points:** only inns and marked campsites allow saving. Add the check in `SaveGame` only, so the boss auto-save still works. ⛔ Needs the map.
- [ ] **Gender selection at character creation** - cosmetic only.
- [ ] **Equipment levelling, connected:** gear XP (built 2026-12-04 - section 3, Levels), a placed Blacksmith, and the three-way weapon upgrade choice wired in (today `CompleteUpgrade()` always takes "Balanced"). (The typed Y/N and the one-second pause are out of `UpgradeWeapon`/`UpgradeArmor` - 2026-11-10.)
- [ ] **Place shops, the blacksmith and NPCs in towns** - `city.cs` becomes the home for in-town places. ⛔ Needs the fixed map.
- [ ] **Elder of the Elven Village** (NPC). ⛔ Needs the fixed map.
- [ ] **Army camp leftovers** (the wave challenge is built - section 3, "The army camp challenge"):
  - **The camp itself:** a place on the fixed map with soldiers to talk to and a commander who starts the challenge (`GameManager.StartArmyCampChallenge` works anywhere in the world today). ⛔ Needs the fixed map.
  - **Free spells:** `FightRules.ComponentsAreFree` is read since 2026-12-04 - a wave's spells cost nothing and are never greyed out for components (`CombatManager.GetSpellCost` is empty). Casters still only cast spells they know; cooldowns, the to-hit roll and Fiery's wild magic work as normal.
  - **Godot:** a lineup picker before the attempt, the between-waves screen (pot, Next wave, Leave), Surrender in place of the Flee button, and the payout screen.
- [ ] **Per-area enemy spawn lists**, replacing the fixed 70% Goblin / 25% Bandit / 5% Dragon roll. The Dragon only appears in one or two mountain areas; loyal army soldiers are never random encounters (only deserters are). ⛔ Needs the map (the roster is final in `enemy_roster.md`, with a day/night lean per family).
- [ ] **Encounter-size roll** (max 8 enemies per fight, decided 2026-11-23): each enemy has a group range (in `enemy_roster.md`, e.g. coyotes 2-5, Dragon always 1). The maximum goes up by 1 every 10 player levels, and by +1 on Difficult / +2 on Unfair. The touched enemy's family fills the group, and about 1 in 4 fights adds one or two others from the area's spawn list. The group ranges are final (roster reviewed 2026-11-24). ⛔ The mixing needs the spawn lists.

### Code cleanup
- [ ] **Keep `turn_manager.cs` and `TurnManagerTests`** (decided 2026-11-05). Combat runs its own turn queue today, but the class may be reworked to fit the new combat engine and the 8-slot rounds instead. Check that when the turn-order code is next touched.
- [ ] `quest_manager.cs` `SetQuestState()` uses reflection on a public property.
- [ ] Check the build for a flood of nullable warnings in `game_logic`. If there is one, switch the check off or clean up folder by folder.

### Godot frontend
- [ ] **Combat scene receives its fight from `GameManager`** instead of building its own, and goes through the tutorial check during the tutorial.
- [ ] **Combat scene plays the events back in order** (decided 2026-11-23): the backend runs every computer-controlled turn in one go, and the screen queues the events and animates them one after another. It only shows the player's turn once the queue is empty. 🧪 **Built 2026-12-05 in the test combat scene** (`CombatSceneController.cs`): events and log lines share one queue; each event plays with its own pause - "Round N" banner, gold outline on whoever's turn it is, attacker lunge, floating damage/heal numbers, "CRITICAL!", Miss/Evaded/Blocked/Shield, ability/spell/item names, +/- effect names, defend tag, downed/fled fade, revive glow, summoned enemies fading in, and an outcome banner. Health bars slide and count down per hit (HP shown is tracked from the events, then snapped to the real values when the queue empties). Speed button: 1x/2x/4x. Checked by recording an auto-played fight. Still to tune by feel: the pause lengths in `PlayEvent`.
- [ ] **Combat scene shows:** names (enemy name + type), damage numbers, "Critical", "Miss"/evade, health bars that move on each hit, whose turn it is, turn order and round (8 slots, skipped ones shown), all 5 action buttons (greyed when unusable; in the army camp waves the Flee button becomes Surrender), target and item picking, defend markers, status effects with time left, the companion control toggle, downed/revived combatants, an end screen per outcome with rewards, the boss name/title and attack warnings, the text log. Also every ability (`GetAbilities()` for Felicity), Boon's bolt picker (`GetBoltCounts()`), and Risk's blocked hits (`AttackBlocked`).
- [ ] **Screens:** party menu (player, inventory and companions in one, with an equip action that moves items in and out of the bag, plus use, drop and the control toggle), shop, blacksmith, quest giver, quest log, settings, statistics, main menu/new game/load, character creation, pause, save, loot pop-up, Game Over (offer a new game when there's no save), ending and credits. 🧪 First passes built of the shop, blacksmith, Game Over (placeholder) and the intro story - see section 3, Godot frontend ("First screens").
- [ ] **World map overview** (decided 2026-11-24): a view-only screen in the pause menu showing the route/town graph. Visited places are named, unvisited ones show "???". No fast travel in the MVP. Needs the backend to track visited map nodes (saved). ⛔ Needs the fixed map.
- [ ] **Completed saves get a "Completed" marker** on the load screen, plus a statistics summary (decided 2026-11-24 - `IsGameCompleted` already exists). Nothing else unlocks in the MVP.
- [ ] **Pixel-art project settings** (decided 2026-11-24): a low base resolution (e.g. 640x360), scaled up in whole steps, with nearest-neighbour filtering, set in `project.godot`.
- [ ] Set the project's main scene once a main menu exists.
- [ ] **Overworld test environment** (started 2026-12-09). 🧪 Built: `world.tscn`/`World.cs` (holds the area + player, puts the player at the area's "Default" spawn point, keeps the camera inside the area); `actors/player_actor.tscn`/`PlayerActor.cs` (placeholder blue box, 8-direction movement with WASD/arrows via new `move_*` input actions, slight acceleration, `Facing` for interactions, following camera); `areas/Area.cs` (base for every area: size, placeholder ground + tile grid drawn in the editor too, invisible edge walls, named `SpawnPoints` markers); `areas/Obstacle.cs` (placeholder solid block, size/colour/label set in the Inspector); `areas/test_area.tscn` (3200x1800 with a house, pond, fence, rocks and trees). Named physics layers: 1 world, 2 player, 3 enemies, 4 interactables. Checked by recording an auto-walk (stops flush against obstacles). Chests added 2026-12-09: `interactables/Interactable.cs` (base: solid + layer 4, "[E] Open" prompt and outline while the player faces it, messages out through `MessageRaised`), `interactables/Chest.cs`/`chest.tscn` (opens via `GameManager.TriggerLootEvent`, keeps `ItemsLeftBehind` so the player can come back for them), a new `interact` action (E/Space/Enter), `PlayerActor` picks the closest interactable in a strip in front of its facing side, `ui/WorldHud.cs` (gold / bag / components line and fading messages). Three chests in the test area. F6 on `world.tscn` starts a throwaway test game if none is running. Checked by a recorded run (gold and bag go up, a second press on an empty chest does nothing). Still to do for chests: remember opened chests in the save (`ChestId` is ready). First art in (2026-12-12): `assets/tiles/overworld_tileset.tres` (from `overworld_tiles.png`, 32px corner-terrain set Grass/Dirt/Water - each mixed tile has an alternative per terrain it touches; water corners have collision), a `Ground` TileMapLayer (scale 2) in `test_area.tscn` with a test path, a pond in a dirt clearing and a grass lake (the Pond placeholder block is gone); player sprite `assets/sprites/player/player_idle_down.png` at scale 2 over the hidden placeholder box; camera zoom 1.5; default texture filter Nearest. Tile limits: paths must be 2+ squares wide, and grass, dirt and water can't all meet at one corner (no tiles for that). Overworld enemies + the hand-off to combat (2026-12-12): backend `GameManager.SpawnOverworldEnemy()` (hand-placed spot) and `EvaluateOverworldCharge()` (+4 tests); `actors/EnemyActor.cs`/`enemy_actor.tscn` (red placeholder, wanders, charges via the backend roll with a "!" pop-up, leash, touch = Hitbox area); `EnemySpawns` markers in `test_area.tscn`; `World.cs` freezes, fades to black and calls `OnOverworldEnemyHitboxCollision`; `WorldSession.cs` remembers position/facing, opened chests and fought enemies across the reload (play session only - not saved); `SceneRouter` gained `HoldScreen`/`ReleaseHold` (the combat scene stays up for its playback, then a Continue button) and `AdoptCurrentScreen` (F6 on world.tscn routes for real); the combat scene binds to `Game.Combat` when the game is in Combat (test fight otherwise); placeholder `endings/game_over.tscn`. Checked by a scripted run: touch → fight → Victory → Continue → back in place with that enemy gone. To do: fleeing still removes the enemy (the backend drops the spawn on contact); `Boot.cs` is still a test harness, so the full game path needs it replaced; a back-attack/first-strike rule if wanted. The backend half (and its tests) is in section 3, Game flow and saving ("Hand-placed overworld enemies"). Next: NPC/sign interactables.
- [ ] Rewrite `MapController.cs` for the touch-to-fight overworld spawns.
- [ ] The combat log treats `[...]` as formatting. Fix it when combat text moves to events.

### Unit tests
_The backend tests were reworked against the current code on 2026-11-04, and they pass. Since then each built feature lists its own tests in section 3. Latest (2026-12-12): 4 overworld enemy tests in `GameManagerTests` ("Hand-placed overworld enemies"), and the `SpellEffectTests` fight helper now puts companions in the party first ("The spell effects")._
- [ ] `QuestManagerTests` - ⛔ switched off until the quest changes above (NPC unlock quests, story-order unlocking, rewards) are built, then rewrite it against them.
- [ ] New tests: bosses, shop, weapon/armor upgrades (including the blacksmith's new `GetWeaponUpgradeCost`/`GetArmorUpgradeCost`, added 2026-12-09 for the blacksmith screen).
- [ ] Frontend (Godot) tests.
- [ ] A CI pipeline to run the tests.

---

# 2. Needs creative input

### Story and world
- [ ] 🔴 **The fixed map** - routes and towns (a route/town graph with bounded areas). Town and route names, where each boss lives, which campsites are save points, and where each NPC lives. This blocks placing anything in the world.
  - **Waiting on the user's drawing** (decided 2026-11-24). Rules already set: a main path with optional side areas branching off. Bosses live in their own locations, not in towns. Every visited area stays reachable on foot (no one-way cut-offs), and new areas open as bosses fall. The size and each boss's spot come with the drawing.
  - **The drawing should mark:** town and route names; how they connect; each boss's location; the side areas (including the one or two Dragon mountains); the campsites that are save points; where the army camp, the royal palace and the Elven Village are; and, if known, which town has which shops, spell NPC and quest NPCs. The spawn lists, component favour per area and day/night lists can be drafted from it afterwards.
- [ ] **Ending and credits** - the story content and credits text. (A completed save only gets a load-screen marker - decided 2026-11-24.)
- [ ] **Dialogue lines** for NPCs and companions.
- [ ] **After the Demon Prince: Chance changed back** (decided 2026-12-14 - see `done.md`). Write the scene: Chance is changed back into a human when the Demon Prince falls, and the Demon Prince warns him it isn't permanent (the reason he still switches to a cat now and then). The game side is built - `GameManager.UnlockChanceHumanForm` runs on the win; if the scene should play first, call it from the cutscene instead.
- [ ] **Difficulty flavour text** - the placeholder lines in `GetDifficultyDescription` are for you to reword.

### Bosses
_All the boss mechanics and numbers are settled (2026-11-19 - see `done.md`). What's left is names, text and places._
- [ ] **Librarian-Monk:** his real name, title and description (placeholders: "Librarian-Monk", "Keeper of the Library"), and where he is fought.
- [ ] **Centipede:** his real name, title and description (placeholders: "Giant House Centipede", "the Many-Legged"), and where he is fought.
- [ ] **Cyclops Brothers:** their real names and text (placeholders: "Fast", the faster one, and "Slow"), and where they are fought. Later: a combined attack with its own animation.
- [ ] **Demon Prince:** his real title and description (placeholder: "Prince of Chaos"), and where he is fought. Real names for his new conditions if the placeholders don't stick.
- [ ] **Slime Dragon:** built 2026-11-11 with my defaults (agreed for now) - 1 dragling per hit, at most 6 alive, the end-of-round turn tops them back up to 3 (exactly 3 alive = no bonus turn; counted when the round ends). Draglings fight at the party's level (his level - 5) with my stats (level 21: 120 HP, 8-17 damage, speed 21). Retune after testing. Also his real title and description (placeholders: "the Ever-Dripping"), and where he is fought.
- [ ] **Captain (Risk as a boss):** built 2026-11-11 with my defaults (agreed for now) - crit chance Normal 50%, Hard 55%, Difficult 60%, Unfair 65%, at 2.5x on every difficulty. Still open: write the story moment (cutscene or quest step) between boss #7 and #8 where he leaves (the why, the timing and his gear are decided - 🤫 see `done.md`).
- [ ] **Princess:** her real name, title and description (placeholders: "The Princess", "Heir to the Throne"). Her mechanics are settled (see `done.md`).

### Companions
_All the companion mechanics are settled (2026-11-19 - see `done.md`), and Fiery's starting spells too (2026-11-20). What's left:_
- [ ] **Names and text for the writing pass:** Boon's combat barks; a new name for "Royal Guard's Armor" 🤫; a real name for Fluke's "Lucky Aura".
- [ ] **More signature items?** (added 2026-12-14) Today only Boon's Crossbow and Risk's Royal Guard Mail are signature items (`CompanionBase.SignatureItemNames` - built in Phase 7 step 2). A signature item shows a "may not be as effective" warning when moved off its owner, and leaves with its owner if they leave the party for good. Decide whether other companions get one too, and which item:
  - **Fiery:** her Wooden Staff, or a new staff of her own?
  - **Felicity:** her Quarterstaff, or something else?
  - **Fluke:** a lucky item of his own? (Built 2026-12-15 with an Apprentice Wand and no signature item.)
  - **Chance:** nothing in cat form; something for his human form?
  - Should a signature item do something extra in its owner's hands (like Boon's 95% with his crossbow), or is the warning just flavour?

### Items and magic
- [ ] **Item names for the writing pass:** give the kept Legendaries (and any other working names) original names that fit this world - Excalibur, Gae Bolg, Failnaught, Ragnarok's Edge, Reality Warp Wand, Ballista Prime, Cosmos Staff, The Peacemaker and so on. The keep-list itself is final (2026-11-24).
- [ ] **Spell NPCs: sell or give?** With the fixed map, decide whether each town's spell NPC sells the scroll or gives it. Their offers are random, so they need no list. (The spell list and all recipes are final - 2026-11-24.)
- [ ] **Component descriptions** for the writing pass - all 41 (with the new Phoenix Ember) need one - today they say only "A mushroom.", "A bug." and so on. (Rarity, price, who sells them, groups and drops are decided 2026-11-23 - see `done.md`.)

### Quests
- [ ] **Names for the writing pass:** the bandit leader in the Blacksmith's quest, the apprentice, his master, and the quest titles.
- [ ] **Rewrite the quest text** for the current story (drop the "greatest warrior in the realm" framing).

### World and systems
- [ ] **A name for "Kingdom B"** (the enemy kingdom). Its soldiers and archers show as "Name the Kingdom B Soldier" until then (`enemy_roster.md`).
- [ ] **Army camp milestone prizes** (tracking built 2026-12-01 - the rules are decided: both single-attempt milestones like "reach wave 10" and lifetime ones like "defeat 100 soldiers", each paid once per save). Still to design: the milestone list (which wave counts and soldier totals) and what each one gives. Then build the check at the end of an attempt with `StatisticsTracker.ClaimArmyCampMilestone`, and show them on the payout screen. These come on top of the normal pot.

### Godot
- [ ] **Combat scene layout** and a coordinate grid (x/y) for placing things on screen.
- [ ] **One scene per area, or one per area type filled from data?** (the last open question in section 6 of `godot_frontend_plan.md` - the others were decided 2026-11-24). Decide it with the fixed map.

---

# 3. Built, needs testing

### Game systems
- [ ] 🔴 **Statistics recorded as things happen** (built 2026-12-01 - design and rules decided the same day):
  - **How:** `StatisticsTracker.Connect(combat, events)` listens to the fights (`CombatEventOccurred`, `CombatFinished`) and to the new `GameEvents` stream (`systems/game_events.cs`, `GameManager.Events`). `GameManager` forwards into it: the player's `GoldChanged`/`ExperienceGained`/`LeveledUp`/`WeaponEquipped`/`ArmorEquipped`, the open shop's `ItemBought`/`ItemSold`, the open blacksmith's `WeaponUpgraded`/`ArmorUpgraded`, `QuestManager.QuestStateChanged`, opening a shop or a dialogue, saving and loading. New game and load swap in the new player, quest manager and tracker and move the listening over (`SetPlayer`/`SetQuestManager`/`SetStatistics`).
  - **Gold:** every gold change in play goes through `Player.AddGold`/`SpendGold` (fight rewards, loot, quest rewards, shop, blacksmith, the army camp payout). Setting `Gold` directly (loading, tests) raises nothing. A purchase or sale no longer adds to the gold totals itself, so nothing is counted twice.
  - **Rules:** the whole party counts; army camp waves don't (`FightRules.CountsForStatistics`, false for `ArmyCampWave`); the tutorial counts. Kills and boss defeats come from the fight's `DefeatedEnemies` when it's won, so a revived Cyclops isn't counted twice; regular enemies by `TypeName`, bosses by name. Potions counted by `ConsumableType`.
  - **Not covered yet:** items used outside a fight (no "use" front door until the party menu); the starting weapon's equip (it happens before the game is listening); quests listening to `GameEvents` (Phase 8).
  - **Check in play:** win, lose and flee a fight and look at the statistics screen; buy and sell at a shop (gold spent/earned once each); level up; save and load (games saved/loaded); an army camp attempt changes only the best wave.
  - **Tests:** new `StatisticsWiringTests`. `StatisticsTrackerTests` changed in 4 places: a purchase/sale no longer adds to the gold totals (2 tests), and healing/revival potions are counted by type (2 tests).
  - **Army camp scores (added 2026-12-01):** each attempt counts its soldiers defeated (lost and surrendered waves included - every soldier down when a wave ends) and reports it on the payout (`ArmyCampResult.SoldiersDefeated`, `NewBestSoldiers`). The tracker keeps the high scores (best waves, best soldiers in one attempt), the lifetime totals (attempts, waves, soldiers) and the list of milestones already rewarded (`ClaimArmyCampMilestone(id)` - false if already given), all saved; old saves load as 0. Still kept out of the battle statistics. New tests in `ArmyCampTests`.

### Companions
- [ ] **Direct control saved; leaving for good** (built 2026-12-14, Phase 7 step 1).
  - **Direct control** now lives on the companion (`CompanionBase.PlayerControls`), saved with them; `CombatManager.SetDirectControl`/`IsDirectlyControlled` read and write it, and `GameManager.SetCompanionControl(companion, on)` works from the party menu too. Before, it was a list inside the fight's manager, wiped at the reset and never saved.
  - **Leaving for good** (Risk's leave hook): `GameManager.CompanionLeavesParty(companion, out itemsLeftBehind)` / `PartyManager.LeaveForGood`. Their passive bonus comes off (Risk's +10% max health), they leave the roster and the formation, and worn gear comes back to the bag except their **signature items**, which leave with them (`CompanionBase.SignatureItemNames` - Risk's Royal Guard Mail; Boon's Crossbow is his). Gear that won't fit comes back in `itemsLeftBehind`. **My default:** Risk's starting Rusty Sword isn't a signature item, so it comes back to the bag. ⛔ The story moment that calls it waits for the writing (section 2).
  - **Check in play:** a companion set to direct control stays that way after a save and load; when Risk leaves, the player's max health drops back, the mail goes with him and other gear lands in the bag.
  - **Tests:** new `CompanionPartyTests`. No existing test changed.
- [ ] **Companion gear rules** (built 2026-12-14, Phase 7 step 2).
  - **Equipping from the bag:** `GameManager.EquipFromBag(character, item, out message, out warning)` and `Unequip(character, weaponSlot, ...)` (`PartyManager`), for the player or a recruited companion. The old piece goes back to the bag; unequipping needs bag space.
  - **Signature items:** moving one to someone other than its owner, or taking it off its owner, still works but hands back a "may not be as effective" `warning` for a pop-up. Signature items so far: Boon's Crossbow, Risk's Royal Guard Mail (my picks from the decision's examples - say if Fiery's staff or Felicity's quarterstaff should count too).
  - **Starting gear at the join level:** a new recruit's own weapon and armor are remade at their level, the weapon with its upgrades pre-rolled like a drop (`CompanionBase.LevelStartingGear`, called once by `RecruitCompanion` when given an RNG - `GameManager.AcceptCompanionOffer` passes it, step 7).
  - **Chance:** can't wear gear until his human form is unlocked (`CompanionChance.HumanFormUnlocked` - set in step 4).
  - **Risk:** his block chance gets +0 / +3 / +6 / +10 from his armor's rarity, still capped at 70%. **My default:** a flat addition after the defending doubling. His Royal Guard Mail is Uncommon, so his chance is **3 points higher than before** (18% at level 1, 33% defending).
  - **Check in play:** swapping gear on each companion; the warning text; a late recruit's gear numbers; Risk's block chance in different armor.
  - **Tests:** new `CompanionGearTests`. **Could shift:** seeded fights with Risk (`AbilityXPTests`, `CombatAITests`, `DemonPrinceTests`) - his block chance is 3 points higher, so a roll near the line can now block. No existing test asserts his exact chance.
- [ ] **Boon's bolts and ceiling** (built 2026-12-14, Phase 7 step 3).
  - **Ice bolt:** a 25% chance (rolled before the shot) that a hit freezes the target - it loses its next turn (`SkipTurnEffect`).
  - **Acid bolt:** the target is Corroded for 3 turns - its defense is 30% lower (`CorrodedEffect`, a debuff; read for enemy defense and party armor).
  - **On auto** (`ChooseBolt`, my defaults): Pinning on a fast target, then Piercing on an armored one, then **Acid** on an armored one when there's no Piercing (not twice), then Fire, then **Ice** last (not on someone already losing a turn).
  - **Where bolts come from:** they were never sold or dropped before. Now the Shop Keeper's stock rolls Piercing and Pinning (3-5 at a time); chests and enemy and boss drops roll Fire, Ice and Acid (1-4) - `Ammunition.SoldInShops` / `FoundOnly`, new loot entries with placeholder weights. **My default:** they turn up before Boon joins too (cheap, sellable).
  - **95% ceiling:** nothing takes his hit chance above 95% - Precision Training, Fortune's Favor and potions included (`DamageCalculator.CapForBoon`). Before, Fortune's Favor could take him to 100%.
  - **No passive:** his unwired "+10% accuracy for the player" (text only) is gone.
  - **His crossbow at the blacksmith:** the blacksmith now lists weapons and armor the companions are wearing too (`GetUpgradableWeapons/Armor(player, companions)` - the screen passes the roster), so Boon's crossbow levels and upgrades like any weapon. It was already Uncommon, 10-20, and earning gear XP.
  - **Check in play:** ice freezes about 1 shot in 4; acid lets hits through armor; bolts in shops and chests; Boon's hit chance never shows above 95%; companions' gear at the blacksmith.
  - **Tests:** new `BoonTests`. **Could shift:** seeded loot rolls from the real tables (a new entry changes which item a roll picks) - no existing test checks a specific item from them.
- [ ] **Chance's human form** (built 2026-12-14, Phase 7 step 4 - `CompanionChance`).
  - **The unlock:** beating the Demon Prince unlocks his human form (`GameManager.UnlockChanceHumanForm`, called on that boss win - public, so a cutscene can call it instead). **Decided 2026-12-14:** he is changed back into a human straight away (he was human all along), and the Demon Prince then warns him it isn't permanent - the story reason for the switching (see `done.md`).
  - **Switching:** after each of his attacks, a fixed 20% roll switches his form for his next turn (`RollFormSwitch`), so the attack just made always matches the form shown. No roll before the unlock. A `FormChanged` combat event (new, before `CombatEnded`) and a log line mark it.
  - **Human form:** his weapon's damage, hit and crit like any companion (unarmed 1-3). **Cat form:** the claws as before, and his gear does nothing - no armor defense, no armor speed cost, no gear XP, and the formation treats him as melee (`CompanionBase.GearWorks`). He can only be given gear once human form is unlocked; it stays on him as a cat and does nothing until he's human again (confirmed 2026-12-14).
  - **Saving:** the unlock and his current form (`SerializedCompanion.HumanFormUnlocked` / `ChanceForm`); older saves load a cat.
  - **Check in play:** after the Demon Prince he's human and can take gear; he flips about 1 attack in 5; a cat's armor doesn't slow him or protect him; save and load keep his form.
  - **Tests:** new `ChanceFormTests`; `CompanionGearTests` calls `UnlockHumanForm()` (the unlock can't be set directly any more). **Could shift:** nothing before the Demon Prince - he makes no extra rolls until the unlock.
- [ ] **Fiery's rework and companion spellcasting** (built 2026-12-14, Phase 7 step 5 - `CompanionMage`, class name kept for saves).
  - **Companions can cast:** `CompanionBase.Spells` (a spellbook, null for non-casters); the fight uses it like the player's (`GetSpellBook`, `CanCastSpell`, cooldowns reset each fight). Components come from the shared pouch. Under direct control the player picks her spells like their own.
  - **Fiery:** named Fiery, knows Fireball, Frost Lance, Chain Lightning, Poison Cloud and Mage Blast. No passive, no unique ability (decided 2026-12-14 - see `done.md`).
  - **Anger 0-100** (placeholders): +10 when a hit lands on her for damage, +15 when another party member goes down, +10 when her spell misses; -5 at the end of a round nobody hit her, -30 when she Defends. **My default:** it starts each fight at 0. New `AngerChanged` combat event (Amount = her anger) and a log line each time.
  - **Wild magic:** with a chance of half her anger, a random **other** spell comes out (Rekindle only if someone is down), paid with the chosen spell's components and cooldown. A spell for enemies keeps her target if it's still standing; Mend goes to the most wounded ally; other ally spells to a random ally. New `WildMagic` event (Spell = what came out, Amount 1 = backfired).
  - **Backfire:** above 75 anger, 1 in 4 wild spells hits the party: a spell meant for enemies hits one random party member (an area spell just that one - **my default**); a heal or buff goes to one random enemy; Rekindle fizzles.
  - **Anger damage:** up to +50% spell damage at 100 (after a staff's bonus).
  - **On auto** (my picks for the order): above 75 anger she Defends; otherwise Chain Lightning with 2+ enemies, Poison Cloud when 2+ aren't poisoned, Fireball on a target that isn't burning, Frost Lance on one that isn't slowed, Fireball anyway, then Mage Blast when the components run out - spending freely (decided).
  - **Misses** from spells now carry the spell on the `AttackMissed` event.
  - **Check in play:** the anger meter moves the right way; wild spells and backfires feel fun rather than punishing; she doesn't empty the pouch too fast on auto; Defending calms her.
  - **Tests:** new `FieryTests`. **Could shift:** seeded fights with Fiery on auto (`FormationTests`, `ArmyCampTests`, `SpellEffectTests`, `CompanionPartyTests`) - she now casts spells and spends the pouch instead of attacking or using Arcane Blast, so the rolls after her turn change.
- [ ] **Fluke** (built 2026-12-15, Phase 7 step 6 - `CompanionFluke`, numbers are placeholders).
  - **Lucky Aura** (placeholder name): while he's standing in the fight, every party member's hit, crit and damage rolls - attacks and spells - have a chance to be rolled twice, keeping the better: 10% at level 1 rising evenly to 30% at level 40. Down or benched, no aura. Enemies never get it. It goes through `DamageCalculator.RollWithLuck` (`PartyGoodLuckSource`, set by the fight to `CombatManager.GetLuckyAuraChance` - public, for a combat-screen icon). Against Unfair's or Doom's bad luck on the same roll, the two cancel (the earlier default).
  - **His spells:** Fortune's Favor, Ill Omen, Doom and Mage Blast. Any other spell (only possible if his spellbook ever gets one) is a 50/50: it fizzles, or backfires on him - a spell for enemies hits him, a heal or buff goes to a random enemy (Fiery's backfire rules, now shared). The components and cooldown are spent either way. New `SpellFumbled` combat event (Amount 0 = fizzled, 1 = backfired).
  - **On auto he only attacks** (the decided "simple auto") - `CompanionBase.CastsOnAuto` is off for him, so he never spends the pouch on auto. Under direct control he casts.
  - **My defaults:** he starts with an Apprentice Wand (a spell focus and ranged) and the Tattered Cloth Set, prefers the back row, targets a random enemy, health 85 + 8 per level and speed 10 (+1 every 3 levels) - between Fiery and Felicity. No signature item yet (section 2, "More signature items?").
  - **Saving:** the save loads him like the others (his spells are a fixed set, not saved).
  - **Recruiting him:** the story offers him last (step 7 - section 3, Companions, "Recruitment").
  - **Check in play:** the aura is noticeable at 30% without making fights trivial; he's useful on auto.
  - **Tests:** new `FlukeTests`. **Could shift:** nothing - without Fluke in the fight the aura makes no extra rolls, and Fiery's backfire rolls are in the same order as before.
- [ ] **Recruitment** (built 2026-12-15, Phase 7 step 7 - `CompanionRecruitment`, decided 2026-12-15).
  - **The offers:** the story offers the companions one at a time in the decided order - Chance (the tutorial), Fiery, Boon, Risk, Felicity, Fluke. `GameManager.OfferNextCompanion()` returns the next one for the offer screen (name, description, greeting), or null when everyone has been met, mid-fight, or with no game (`LastRefusalReason`). An open offer is returned again until it's answered (`PendingCompanionOffer` - not saved, so one left open is simply offered again).
  - **Accept or decline:** `AcceptCompanionOffer(out message)` recruits them at the player's level minus 1, with their own gear made at that level (upgrades pre-rolled) - fighting if there's room, benched otherwise (the message says which). `DeclineCompanionOffer(out message)` turns them down; it's refused for Chance and Risk, who the story needs (`CompanionRecruitment.IsRequired` - hide the decline button for them).
  - **Recruit later (decided 2026-12-15):** a decline only means "not now" - the story moves on to the next companion, and the declined one waits. `GetCompanionsToRecruitLater()` lists them (fresh previews, story order) and `RecruitLater(companion, out message)` brings one in at any time outside a fight, exactly like an accepted offer. The player has to go back to the companion's set location in the overworld to do it (decided 2026-12-15). A companion who leaves for good isn't offered or listed again.
  - **Ability levels:** a late recruit's abilities start at their join level / 4 (at least 1, within each ability's cap - the /4 is a placeholder), levelled up the normal way (`CompanionBase.MatchAbilitiesToJoinLevel`, once, on first joining).
  - **Saving:** `SaveData.CompanionsMet` and `CompanionsDeclined` (class names). Older saves have neither: everyone on the roster counts as met, so the next offer is the first companion not on it. The save loader now creates companions through `CompanionRecruitment.Create`.
  - **Not done yet:** where in the story each offer happens - the map and story scenes (TODO-GODOT) call `OfferNextCompanion`. Nothing in the game calls it yet. Also each companion's set spawn location in the overworld (decided 2026-12-15: to recruit a declined companion the player goes back there in person) - the overworld spawns everyone from `GetCompanionsToRecruitLater` at their spot, and talking to them calls `RecruitLater`. Waits on the Godot overworld.
  - **Check in play:** each offer comes after the one before; declining Fiery, Boon, Felicity or Fluke works and each can be recruited later; Chance and Risk can't be declined; a late recruit's gear and abilities feel right for the level; save and load in between offers.
  - **Tests:** new `RecruitmentTests`. **Could shift:** a test that recruits a companion with a player at level 9 or higher now gets their abilities at level 2+ (none of today's tests check that - `CompanionGearTests` recruits Boon at 10 but only checks his gear).
- [ ] **Chance** - the tutorial gives you Chance; his hits land anywhere from his level to 100 (crits can go higher); the bottom rises as he levels; no extra level bonus on top.
- [ ] **Risk** - about 15% of hits on him do no damage (about 30% while defending) - **+3 since 2026-12-14** for his Uncommon armor (see "Companion gear rules"); 0 without armor; a blocked hit still applies its effect (e.g. Skarn's grapple); the chance rises on even levels and caps at 70%; magic attacks (`IsMagical`) are never blocked.
- [ ] **Boon** - recruiting him adds 5 Piercing + 5 Pinning bolts; each special shot uses one; Piercing ignores armor; Pinning slows; choosing an empty type throws an axe; he almost never misses with his own crossbow on any difficulty; bolts survive save/load; the auto rules pick sensible bolts.
- [ ] **Felicity** - heals only when someone is under 50%; heals the most wounded (herself too); heals every other round at most; the party heal appears at level 20 and hits everyone; both cooldowns tick.
- [ ] **Companions can be created** (their starting gear names now exist in the item database).
- [ ] **Roster and bench** - recruit 4 and the 4th is benched; bench, field and swap work and refuse bad moves; Risk's max-health bonus comes off when benched and back on when fielded; save/load keeps the roster, marks, levels, XP, health, gear, ability levels and Risk's bonus.
- [ ] **XP sharing** - a won fight gives fighters full XP, and downed and benched companions half; a late recruit joins at the player's level minus 1.

### Combat
- [ ] **One combat decision-maker** (built 2026-12-02 - `combat/combat_ai.cs`, the empty `enemy_ai.cs` stub deleted). Enemies and companions on auto both go through `CombatAI`, which returns the same `CombatAction` the player submits and does the targeting. The enemies' decisions are unchanged and use the random numbers in the same order. New: auto companions target by their decided patterns (Chance Random, Fiery Last attacker, Boon Biggest threat, Risk Most wounded, Felicity Weakest defense - the Rogue keeps Most wounded), about 70% of the time, random otherwise, and their random picks count front-row enemies twice and back-row ones (archers, imps) once. "Last attacker" and "Biggest threat" now track hits both ways, so they work for companions too. Possessed and the chicken plug in here.
  - **Check in play:** companions spread their attacks out instead of all hitting the most wounded enemy; Boon goes for whoever hits hardest, Fiery hits back.
  - **Tests:** new `CombatAITests`. Fights with an auto companion now use more random numbers (its targeting rolls), so seeded fights with companions play out differently - no existing test checks who a companion hits.
- [ ] **One heal path** (built 2026-12-02). Every heal goes through `Entity.Heal`, which returns what it actually restored and does nothing while an effect blocks healing (`AbilityEffect.BlocksHealing` - Hellfire). The heal messages now show what was really restored. The passive healing bonus goes in here in Phase 5. Revives (potions, the fallen getting up at 1 HP, the Cyclops) set health directly and aren't heals. `Player`'s empty `Heal` override is gone.
  - **Tests:** `DemonPrinceTests.Hellfire_BlocksEveryHeal_UntilCured`; `PlayerTests` heal tests unchanged.
- [ ] **Endings** - win, loss, party fled and opponent fled each end correctly; fleeing no longer leads to Game Over; enemies can flee on their own; a mixed ending pays 100% per beaten enemy and 50% per fled one; no fleeing from bosses.
- [ ] **Defend** lasts until the defender's next turn and halves every hit in that window. (Since 2026-11-24 the halving is done inside `DamageCalculator.CalculateAttack` - `targetDefending` - so it counts towards the 75% cap below.)
- [ ] **Armor is a % reduction** (built 2026-11-24): a party member's armor cuts each hit by defense / (defense + 100) (`DamageCalculator.GetArmorReduction`). Armor, Defense Boost and Defend multiply together and cut at most 75% (`MaxDamageReduction` - Bulwark joins it when built). The consumables' flat Resistance comes after the %. A piercing bolt skips armor, Defense Boost and Resistance, but Defend still halves it. Enemy defense stays flat, then Defend halves it. A hit always does at least 1. Check in play: Common plate (25) takes about 20% off; full defense + Defend never goes past 75%. Not built yet: the Iron Draught's +2 defense (it adds to the armor number before the %, with the stat potions). Tests: the armor test now expects 18-19 from a 20 hit; new tests for the formula and the cap.
- [ ] **Fractions round up by chance** (built 2026-11-24): `RNGManager.RoundByChance` - the leftover fraction is the chance to round up (5.25 → 6 a quarter of the time); a whole number uses no roll. Used for every % on damage in `DamageCalculator` (attack boost, rage, crits, Rallying Cry, passive abilities, armor and Defense Boost, Defend), the boss charge multiplier in `ProcessAttack`, `CalculateDamage` and `CalculateHealing`. Left as they were: the difficulty stat scaling (already rounds up), the Librarian-Monk's shield (rounds down, as decided), reward shares, and accuracy/crit chance numbers. New tests for the helper.
- [ ] **Formation, rows and Reposition** (built 2026-11-25 from the rules decided 2026-11-23 - `combat/formation.cs`):
  - **Slots:** 4 slots, 0-1 front and 2-3 back (`Entity.FormationSlot`, saved for the player and each companion). The party menu sets them with `PartyManager.SetFormationSlot`, which swaps with whoever is there. A recruit fills the first empty slot, ranged users at the back first. Benching clears the slot, and a swap gives the newcomer the old slot. Old saves load with no slots and are placed (`FixFormation`).
  - **Fights:** each fight copies the formation, and anyone without a slot is placed the same way. Reposition changes only the fight's copy.
  - **Targeting:** an enemy's random pick (the 30%, and Random enemies) counts the front row twice and the back row once. Pattern picks ignore rows. When everyone is in the same row, it's the old even roll, so those fights use the same random numbers.
  - **Hit penalty:** a plain attack on anyone behind their front row gets -10 hit chance (`CalculateAttack`'s new `hitChanceModifier`, the hit chance never below 1). This counts for both sides, so it covers archers and imps too.
  - **Melee cut:** a party member's melee attack from behind the front row does 70% damage (spear 90%, ranged 100%). It's applied after defense with the boss multiplier, rounded by chance, and the log says so. Ranged means bow, crossbow, staff or wand. Unarmed and cat-form Chance are melee.
  - **Reposition:** `CombatAction.Reposition(actor, slot)`, party only, and it costs only the mover's turn. The member in that slot, standing or down, swaps into the mover's old slot. Raises `Repositioned`. It's added to the tutorial's "try each action" list.
  - **My defaults:**
    - A back row with nobody standing in front counts as the front, for the -10 and the melee cut too, not just for targeting.
    - Bosses ignore rows completely: always front, no 2:1 in their random picks, and no -10 on their attacks.
    - Back-row enemies (archers, imps) count as ranged, so enemies never get the melee cut.
    - Abilities (Boon's bolts, Power Strike and so on) ignore rows, as spells, heals and items do.
    - The computer never repositions.
  - **Check in play:** the mage and Felicity start at the back (by `PrefersBackRow` - and with their staves back since 2026-12-14 they're ranged again, so their plain attacks from the back take no cut), so enemies hit them less often.
  - **Tests:** the new `FormationTests`. No existing test changed. Fights with a back-row member now roll differently, but no existing test has one standing. `ActionType.Reposition` and `CombatEventType.Repositioned` were added at the end of their lists.
- [ ] **Everyone down at a win gets up at 1 HP** (built 2026-11-24): the player and every downed companion, after the XP is handed out, so a downed companion still gets half.
- [ ] **Nothing flees in a boss fight** (built 2026-11-24): a Cautious enemy never picks Flee while a boss is in the fight, and `ProcessFlee` refuses any enemy flee there ("stands their ground!", the turn is spent). The party's flee was already refused.
- [ ] **Difficulty numbers** (decided 2026-11-23, built 2026-11-24). Hard is the 1x baseline.

  | | Normal | Hard | Difficult | Unfair |
  |---|---|---|---|---|
  | Enemy HP | 75% | 100% | 175% | 275% |
  | Enemy damage | 75% | 100% | 150% | 225% |
  | Enemy accuracy | +0 | +5 | +10 | +15 (never above 95%) |
  | Enemy crit | +0 | +0 | +5% | +10% |
  | Enemy speed | +0 | +0 | +2 | +4 |
  | Enemy defense | +0 | +0 | +20% | +40% |
  | Party hit chance | -0 | -5 | -10 | -15 |
  | Party Max HP | 120% | 100% | 90% | 80% |
  | XP | 80% | 100% | 130% | 160% |
  | Gold | 100% | 100% | 125% | 150% |
  | Loot quality | 0.8x | 1x | 1.3x | 1.6x (unchanged) |

  - **Enemies:** `DifficultyScaler` now has separate health and damage multipliers. `ApplyDifficultyToEnemy` also applies the accuracy (an enemy already above 95% keeps its number), crit, speed and defense (rounded up), once per enemy - bosses and mid-fight joiners too. The Librarian-Monk's shield follows the health multiplier. The Captain keeps his own crit table (set after the difficulty, so his number wins), and the Centipede's and the Princess's per-difficulty numbers are unchanged.
  - **Party Max HP:** `Entity.MaxHealthMultiplier`. Applied to the player on a new game (`GameStartup.CreateNewGame`), copied from the player when a companion is recruited (`PartyManager.RecruitCompanion`, before the catch-up levels), and restored without rescaling on load (the saved max health already has it). Every level-up gain is scaled by it. Flat bonuses aren't scaled: Risk's max-health bonus, and the Vigor Draught's +10 when it's built (my default). Saves made before this have unscaled max health; only their future level-ups are scaled.
  - **Unfair bad luck:** `DamageCalculator.RollWithLuck` - on Unfair, 25% of the party's attack hit, crit and damage rolls are rolled twice and the worse kept. It takes a good-luck chance too, for Fluke's aura (`GetGoodLuckChance` - built 2026-12-15, section 3, Companions, "Fluke"). If both trigger on one roll they cancel (my default). Spells don't use it yet.
  - **The tutorial is capped at Hard:** `DifficultyScaler.GetTutorialDifficulty`. `GameManager.BeginEagleBearEncounter` sets it for the Skarn fight and puts the save's difficulty back when the fight ends. The party's max health stays the save's own.
  - **Difficulty-select text** (`GameStartup.GetDifficultyDescription`) is built from the new numbers. Its flavour lines are still placeholders (section 2).
  - **Check in play:** Skarn on Unfair (Hard numbers); a new Normal game starts at 120 HP; a companion recruited on Unfair joins at 80%; save, load and level up keep the %.
  - **Tests:** updated `DifficultyScalerTests`, `BossStatsTests`, `LibrarianMonkTests` and `LevelingSystemTests` to the new numbers; new `DifficultyPartyTests` (party side), plus enemy-bonus, accuracy-cap, defense and tutorial-cap tests.
- [ ] **The regular enemies rebalanced** (built 2026-11-24 from `enemy_roster.md`). Every regular enemy is `StandardEnemy` times its `EnemyProfile` (`EnemyRoster`): health 20 + 6/level, damage (2 + level/2)-(5 + level), defense level/4, speed 10 + level/4, 75% accuracy, 5% crit. Health and damage round to nearest, defense rounds down.
  - **New:** Coyote (was Wolf, renamed 2026-12-01), Slime, Big Slime, Spider, Giant Beetle, Fungusoar, Imp, Deserter, Army Soldier (the roster's "Deserter / Army Soldier" row, split because only the deserter flees), Kingdom B Soldier, Kingdom B Archer. **Retuned:** Goblin, Bandit, Dragon (keeps the Boss type for boss loot; it isn't a boss fight), Castle Guard (damage up to the standard). The Dragling keeps its built stats.
  - **Flee lines:** below its `FleeBelowHealth` an enemy tries to flee - goblins and imps every turn, the rest 30% of their turns (`FleeAttemptChance`) - then `FleeChance` decides. Never in a boss fight. Wild draglings can now flee (below 30%); the Slime Dragon's can't. The old per-class `DecideAction` flee code (never used by combat) is gone.
  - **Targeting:** each enemy follows its pattern 70% of the time, otherwise random (`CombatManager.SelectEnemyTarget`): Random, Most wounded, Weakest defense (least armor), Last attacker, Biggest threat (most damage done this fight). With no answer yet (nobody has hit it) the pick is random. Bosses keep Most wounded, so they behave as before.
  - **Hit effects** (`EnemyBase.RollOnHitEffect`, rolled when it attacks, lands only on a hit): coyote Bleeding 15%, slime Slowed (-2 speed, 2 turns - new `SlowedEffect`) 20%, spider poison 20%, Fungusoar Spore Roar poison 25%, imp weak Burning 20%, Dragon fire breath Burning 30%. Strengths are my defaults (the poison formula, and half or all of its middle for burn/bleed).
  - **Big Slime split:** when beaten it brings in 2 Slimes at its level (`GetSpawnsOnDefeat`), like a summon (8-enemy cap, they act next round). All slimes share the "Slime" diminishing-rewards group.
  - **Behaviour:** deserters and both Kingdom B soldiers are `Defensive` (defend more when wounded); the Dragon is `Tactical`; the rest `Aggressive` or `Balanced`.
  - **Not in the fights yet:** the new enemies don't spawn until the per-area spawn lists exist (the overworld still rolls Goblin / Bandit / Dragon). Leftovers are in section 1 ("Enemy roster leftovers").
  - **Check in play:** a level-1 Goblin has 18 HP and runs when low; coyotes make you bleed; a Big Slime's split; a beetle shrugging off normal hits.
  - **Tests:** the 2 Goblin tests in `DifficultyScalerTests` use the new Goblin (18 HP); new `EnemyRosterTests` (the sheet's worked numbers, flee lines, targeting, the split in a fight).
- [ ] **Random names for regular enemies** (built 2026-11-25 from the lists in `enemy_roster.md`). Every regular enemy gets a name from its family's list when a fight starts, and so does every enemy that joins mid-fight (split slimes, draglings, the Princess's guards). It shows as "Grik the Goblin" (`EnemyBase.SetGivenName`; `TypeName` keeps "Goblin", `GivenName` "Grik"). No name repeats in one fight; if a family's list runs out (only possible with many joiners), a name not worn by a standing enemy is reused. Bosses keep their own names. The lists are in `EnemyNames`.
  - Names use their own random numbers (`CombatManager.NameRng`), so naming never changes a fight's rolls.
  - Statistics and kill quests (not wired yet) should count by `TypeName`, not `Name`.
  - "Kingdom B" reads badly in "Valka the Kingdom B Soldier" - it changes with the kingdom's name (section 2).
  - **Check in play:** names in the combat log, no repeats in a big fight, fresh names on a retry.
  - **Tests:** new in `EnemyRosterTests` (the name format, every list has 8+ unique names, 8 goblins all different, split slimes get fresh names, the fallback).
- [ ] **Effects and cooldowns count the owner's own turns** (fixed 2026-11-25). Before, every effect and cooldown counted down at the end of each round, including the round it started in, so a 1-turn buff was gone before it could be used and a 3-turn cooldown only blocked 2 turns. Now:
  - An effect is applied and counts down at the end of each of its target's turns (`Entity.ProcessTurnEndEffects`), except the turn it landed or was re-applied in (`AbilityEffect.AppliedThisTurn`). A 3-turn buff cast on yourself lasts your next 3 turns; a 3-turn poison from an enemy hurts at the end of your next 3 turns.
  - A cooldown counts down at the end of each of its owner's turns, except the turn the ability was used in. Attack Boost's 5-turn cooldown blocks exactly the next 5 turns.
  - A boss with 2 turns counts once per round (its first turn), as before. A downed character's effects and cooldowns don't count down until they're back up.
  - The round's end now only does the speed changes and the Iron Will cleanse. The effect lists say "turns" instead of "rounds".
  - **Check in play:** spell buffs (3 turns) and Doom (2) once spells exist; Boon's Pinned; the Cyclops' Rage; poison and burn counts.
  - **Tests (effects):** new `EffectTimingTests`. Seeded fights where a poison or burn lands after the target's turn now tick it once more, so a long seeded fight with damage over time can roll differently - the existing tests found none that depend on it.
- [ ] **One damage path** - companion hits are reduced by enemy defense; enemy hits on companions roll to hit and crit and go through armor; no hit does less than 1 damage.
- [ ] **8 turn slots** - fights with 1, 2, 4, 5 and 8 enemies give the expected slots (extras to the slowest slots, shared speed = average rounded up, empty slots skipped); speeds change between rounds after attacking or defending.
- [ ] **More than one turn slot per round** (written 2026-11-09, for the Princess). A boss whose mechanic implements `IMultiTurnMechanic` gets one opponent slot per turn, each with its own speed. No boss uses it yet, so test it with a small test mechanic (e.g. 2 turns, second turn 5 slower). Check:
  - The boss shows up twice in `TurnOrder`, the second slot with `TurnNumber` 2, and the log reads "Name (2nd turn)".
  - It acts on both turns, and `CurrentTurnNumber` is 1 and then 2.
  - Its second turn never comes before its first, even if it rolls the same or a higher speed.
  - Other enemies share the slots that are left (boss with 2 turns + 3 others: the 2 slowest others share a slot).
  - With too few slots, the extra turns are dropped so every other enemy still gets a slot.
  - `ShouldTakeExtraTurn` returning false skips the turn with a `TurnSkipped` event.
  - A poison on the boss ticks once per round, not once per turn (confirmed 2026-11-23).
  - A Defend from its first turn ends when its second turn comes.
- [ ] **Bosses reacting to events** (written 2026-11-10, for the Cyclops revive and the Slime Dragon). A boss whose mechanic implements `IReactiveMechanic` is told about each event from an action or effect tick once it has been resolved. No boss uses it yet, so test it with a small test mechanic. Check:
  - It hears an `AttackLanded`/`Damaged` when it is hit, and a `Defeated` when an ally falls.
  - Poison ticks and end-of-round effect expiry are heard too.
  - Changes a reaction makes (e.g. healing itself) show up as normal events, and can be reacted to.
  - Two reactions that set each other off stop after 10 passes.
  - A boss that is down doesn't react (confirmed 2026-11-23 - bosses never flee).
  - A reaction doesn't end the boss's Defend or use up its turn.
  - A fight without a reacting boss plays exactly as before.
- [ ] **Lost turns - "skip your next turn"** (written 2026-11-10, for the Princess). A general `SkipTurnEffect`, put on a target by a boss with `CombatAction.Inflict(boss, target, new SkipTurnEffect())`. No boss uses it yet, so test it with a small test mechanic. Check:
  - Put on someone who hasn't acted yet this round, they lose this round's turn; on someone who already has, they lose next round's.
  - The lost turn does nothing (nothing is started, not even a Defend), and the log and a `TurnSkipped` event with Message "Turn lost" show it.
  - A Defend from their previous turn still ends when the lost turn comes.
  - It doesn't wear off at the end of the round, only when used up. Putting a second one on doesn't add a second lost turn.
  - Their poison/burn still ticks at the end of the lost turn (confirmed 2026-11-23).
  - A boss's end-of-round bonus turn doesn't use it up (confirmed 2026-11-23).
  - An antidote or Iron Will removes it (it counts as crowd control).
  - It never carries over to the overworld or the next fight.
  - The player can't submit an Inflict or Summon action (refused with "Only enemies can do that.").
- [ ] **Enemies joining a fight in progress** (written 2026-11-10, for the draglings and the castle guards). A boss calls them with `CombatAction.Summon(boss, enemies)` on its turn, or `context.Summon(enemy)` from a reaction or a bonus turn. Test with a small test mechanic. Check:
  - The new enemy shows in `Enemies`, the log, and an `EnemyJoined` event.
  - It doesn't act in the round it joined, and is in the turn slots from the next round (confirmed 2026-11-23). With more than 4 enemies, the slots are shared as normal.
  - It gives normal rewards when the fight is won (draglings get diminishing rewards - see below).
  - No more than 8 enemies can be in the fight at once (confirmed 2026-11-23). A refused summon logs "No one answers...".
  - The list GameManager passed into `StartCombat` is not changed.
- [ ] **End-of-round bonus turns** (written 2026-11-10, for the Cyclops revive and the Slime Dragon). A boss whose mechanic implements `IEndOfRoundTurnMechanic` is asked once each round, after every slot has been played, whether it wants a bonus turn. Test with a small test mechanic. Check:
  - If not, nothing is added - not shown in `TurnOrder`, not skipped.
  - If yes, a slot with `IsEndOfRoundTurn` is added after the filled slots, an `EndOfRoundTurnAdded` event is raised, and the boss acts before the round ends (before effect countdowns, cooldowns and next round's speeds).
  - It can revive a fallen ally through `context.FallenAllies` (setting Health) - a `Revived` event shows it, and the revived enemy is back in the slots next round.
  - It can summon, or return an action (e.g. an attack) that resolves normally. An attack on a bonus turn isn't joined.
  - It doesn't end the boss's Defend, doesn't tick its effects, and doesn't change its speed for next round (confirmed 2026-11-23). `IsEndOfRoundTurn` is true during it.
  - If the fight is already over when the round ends, no bonus turn happens (e.g. both brothers down in the same round = win).
- [ ] **Diminishing rewards** (written 2026-11-10, for farming draglings). Enemies with the same `DiminishingRewardsGroup` pay less XP and gold the more of them are beaten in one fight. Test with a fight of 15+ enemies sharing a group. Check:
  - The first 10 pay full XP and gold; the 11th pays 80%, the 12th 64%, the 13th about 51% (each 80% of the one before), and the log says so.
  - Item drops are not reduced.
  - Enemies with no group, and other groups, are not affected. The count starts again in every fight.
  - A fled one also takes the next place in line, then gets its usual half (confirmed 2026-11-23).
- [ ] **Joined attacks** (written 2026-11-10, for the Cyclops Brothers). A boss whose mechanic implements `IAttackPartnerMechanic` is asked after every enemy attack whether it joins in. Test with two bosses whose test mechanic joins each other. Check:
  - When one attacks on his own turn, the other attacks the same target straight after (an `AttackJoined` event, then the attack's own hit/miss events).
  - Abilities, Defend and other actions aren't joined. Party attacks never are.
  - The joiner's Defend stays up, his own slot still comes up this round, and his speed next round isn't changed by the joined attack.
  - If the first attack took the target down, the joiner doesn't attack (confirmed 2026-11-23).
- [ ] **Actions are checked** - a bad action (wrong turn, dead target, ability on cooldown, missing item, boss flee) is refused with an `ActionRejected` event.
- [ ] **Direct control** - combat waits for you on a directly controlled companion's turn.
- [ ] **Items in combat** - anyone can use an item on any standing party member. A revive works on a fallen companion or the fallen player, the revived member is slower the next round, and a revive can't target someone standing.
- [ ] **The fight goes on** while anyone in the party stands; if the party wins while the player is down, the player gets up at 1 HP. (Extended to downed companions 2026-11-23 - see section 1, Combat.)
- [ ] **Bosses** have stats (Skarn about 160 HP, 16-30 damage - probably too strong, note it); the old 15%/50% multipliers are off; a beaten boss can't be challenged again; boss fights include the party.
- [ ] **Stronger player and party** (2026-11-10, first pass - to be tested and adjusted). Check:
  - A new player starts at 100 HP and speed 10, with no class bonus (the Warrior +20% that made 24 is commented out - classes are out of the MVP).
  - Each level adds 10 + level/5 HP, the same as the companions (it was +1-6).
  - The player's and every weapon-using companion's hits are doubled (weapon roll + level bonus, ×2 - `DamageCalculator.PartyDamageScale`), unarmed too. Chance's cat-form hit (his level to 100) is not.
  - Test changed: `CalculatePlayerAttackDamage_DamageRange_WithinExpectedBounds` now expects the ×2 range.
- [ ] **#7 Slime Dragon - spawns draglings** (built 2026-11-11). Boss #7 in `BossDefinitions` (`SlimeDragonMechanic`), plus a new regular enemy, `Dragling`. Check:
  - Every attack that lands on him brings in a dragling (from the next round), up to 6 alive.
  - When a round ends with 0-2 draglings alive, he takes a bonus turn and spawns enough to make 3. With 3 or more alive, no bonus turn.
  - The fight never goes over 8 enemies.
  - Beating him stops the spawning, and the fight goes on until every dragling is down.
  - Draglings are at the party's level (his - 5), fast and weak; after 10 in one fight, each one's XP and gold drop by 20% (compounding).
  - New tests: `SlimeDragonAndCaptainTests`. No existing test changed.
- [ ] **#9 Princess - the final boss** (built 2026-11-11, standalone for now). 🤫 Last in `BossDefinitions` (`FinalBossMechanic`), plus a new regular enemy, `CastleGuard`. Every boss now exists. Check:
  - Two opponent slots a round; her second is slower by the difficulty's gap (confirmed 2026-11-23: Normal 6-8 ... Unfair 1-2). With only one party member standing, her second turn is skipped (`TurnSkipped`).
  - Each turn: attack a random target, force a skip (the target loses their next turn - `SkipTurnEffect`), or call two castle guards (only when none of hers are alive; uses her turn). At half health or below she leans on skips.
  - Her two actions in a round never go to the same person.
  - A lost turn does nothing at all; a Defend still ends on time (the engine's lost-turn rules).
  - Castle guards are at the party's level, with normal rewards.
  - Her quest (the final quest) only appears once she is the next boss, and nothing before that names her.
  - The final-battle path (`ChallengeFinalBoss`) starts her fight.
  - New tests: `FinalBossTests`. No existing test changed.
- [ ] **Only the next boss is shown** (decided and built 2026-11-11). Fixes both spoilers (the final quest and "Defeat Risk" showing at game start). Check:
  - A new game shows only Skarn's boss quest. Every later boss quest, and the final quest, is hidden (`NotDiscovered`) - not even the boss's name shows anywhere.
  - Beating a boss (the tutorial fight, or any boss fight) shows the next boss's quest (`QuestManager.UpdateBossQuestVisibility`, also run after loading a save).
  - The final quest only appears once the final boss is the next boss.
  - A save from before this rule: later boss quests that were shown but never accepted are hidden again; an accepted one is kept.
  - The boss list (`BossManager.GetBossList()`, for the Godot screen): the next boss shows its name, title, description and mechanic; every boss after it is just "Locked" (all its fields are empty); beaten bosses show their name and title (confirmed 2026-11-23 - they've been met).
  - Godot screens must never list `NotDiscovered` quests.
  - Removed: `BossDefinitions.GetBossListSummary()` (commented out - it listed every boss by name; nothing used it).
  - New tests: `BossVisibilityTests`. No existing test changed.
- [ ] **#8 Captain of the Royal Guard - Risk as a boss** (built 2026-11-11, standalone for now). Boss #8 in `BossDefinitions` as "Risk, Captain of the Royal Guard" (`CaptainMechanic`). Check:
  - His crit chance is 50% / 55% / 60% / 65% (Normal / Hard / Difficult / Unfair), set when the fight starts, and every crit is 2.5x.
  - He is the fastest boss so far (speed 24 at level 32) with low base damage (21-37 at level 32, Hard) - his average hit is about 1.8x that with the crits.
  - Nothing in his fight text says why he left the party.
  - His quest stays hidden until he is the next boss (see "Only the next boss is shown").
  - New tests: in `SlimeDragonAndCaptainTests`.
- [ ] **#6 Demon Prince - a random condition on every hit** (built 2026-11-11, existing conditions only). He is boss #6 in `BossDefinitions` (`DemonPrinceMechanic`). Check:
  - Every one of his turns is an attack, and every hit puts one of Poisoned, Burning, Bleeding, Grappled or Pinned on the target, each about 1 in 5. Nothing on a miss.
  - A hit that does 0 damage still lands its condition (new `CombatAction.EffectEvenWithoutDamage`). Every other attack still needs to do damage for its effect to land.
  - Several conditions can sit on one target at once; a repeat stacks (damage over time) or refreshes (slows).
  - Strength from his level: at 21, poison 7-14 a turn, burn and bleed 10 a turn for 3 turns, grapple and pin -6 speed for 2 turns.
  - His low damage (4-8 at level 1 - the sheet) feels balanced against the conditions.
  - He gets a normal boss quest (only the final boss, last in the list, gets the final quest).
  - New tests: `DemonPrinceTests`. No existing test changed.
- [ ] **#6 Demon Prince - his 6 unique conditions** (built 2026-12-02, designed 2026-11-19 - `Abilities/condition_effects.cs`). His pool has 11, each about 1 in 11. Check in play:
  - **Hexed**: -15 points of hit chance (80% → 65%), 3 turns. **Weakened**: -25% damage dealt, 3 turns.
  - **Soul Siphon**: his burn number each turn (10 at level 21) for 3 turns, stacking; he heals by what it actually deals.
  - **Hellfire**: burns like Burning for 3 turns, and nothing heals the target while it lasts (sweets, regeneration, Healing, Divine Light, resting) - the heal does 0 and the log says why. Revives aren't blocked (they clear every condition). Divine Light now cleanses before it heals, so a cleansed Hellfire lets that heal land.
  - **Possessed**: on the target's next turn - even the player's - they attack a random standing member of their own side, never themselves; then it ends. With nobody else standing it just fades (my default).
  - **Polymorph**: a chicken for Normal 1-2 / Hard 2-3 / Difficult 2-4 / Unfair 3-5 turns (rolled when it lands; he reads the difficulty at the start of the fight). Same HP; peck 1-3 + level/4, defense 0, speed 15, gear does nothing (a chicken in the back row takes the melee cut). Only Peck (Attack) or Defend - `ValidateAction` refuses anything else ("a chicken - it can only Peck or Defend"), Surrender aside; a chicken on auto pecks. **My defaults:** the chicken's hit chance 80% and crit 0%.
  - Every cure (antidote, Iron Will, Divine Light's cleanse) removes all 6, the chicken included.
  - **The Imp** (enemy roster): its 20% on-hit chance now picks Burning, Hexed (-10 hit, 2 turns) or Weakened (-15% damage, 2 turns) evenly (decided 2026-12-02; `EnemyProfile.OnHitEffectChoices`).
  - **Tests:** `DemonPrinceTests` - the pool is 11 (was 5) and each about 1 in 11 (was 1 in 5); new tests for each condition, the chicken, Possessed and the Imp.- [ ] **#4/#5 Cyclops Brothers - always attack together** (built 2026-11-11). One entry in `BossDefinitions`: "Fast" (placeholder name, speed 9) is the boss, "Slow" (speed 7) is his `PartnerBoss`, and `BossEncounter.StartBossEncounter` brings in both. Each has a `CyclopsBrotherMechanic`. Check:
  - Only the two of them in the fight. Fast always acts before Slow.
  - Whenever one attacks on his own turn, the other attacks the same target straight after (`AttackJoined`). Defend and abilities aren't joined. Joining doesn't end his Defend or use up his own turn.
  - When one falls, the other enrages (Rage effect at his level - confirmed 2026-11-23) and, in a bonus turn at the end of the round, brings his brother back at 25% health (`Revived`). No limit on revives.
  - Both down in the same round wins the fight. It counts as one boss beaten (`DefeatBoss` only for Fast - the partner isn't in the boss list), and pays both brothers' XP and gold.
  - New tests: `CyclopsBrothersTests`. No existing test changed.
- [ ] **#3 Giant House Centipede - poison bite** (built 2026-11-11). He is boss #3 in `BossDefinitions` (`GiantCentipedeMechanic`, `CentipedePoisonEffect`). Check:
  - Every one of his turns is a bite. The poison chance is rolled fresh each bite from the band - Normal 25-35%, Hard 35-45%, Difficult 45-55%, Unfair 55-65% - and only lands if the bite hits.
  - The poison lasts a rolled 2-3 / 3-4 / 3-5 / 4-6 turns (Normal / Hard / Difficult / Unfair), and its damage per turn comes from his level (the existing poison formula - 5-10 at level 12).
  - A second bite on someone he's already poisoned adds a stack and only the band's minimum turns (Hard: +3), not a full new roll. Each stack adds the damage again (2 stacks = 10-20 at level 12).
  - He goes for party members who aren't poisoned about 3.5x as often, but still bites the poisoned ones sometimes.
  - Other poisons (`PoisonedEffect`) and every other effect keep the old restack rule (a stack, back to full time) - the rule moved into `AbilityEffect.OnReapplied` without changing it.
  - New tests: `GiantCentipedeTests`. No existing test changed.
- [ ] **#2 Librarian-Monk - shield** (built 2026-11-11). He is boss #2 in `BossDefinitions` (`LibrarianMonkMechanic`, `ShieldEffect`). Check:
  - The fight starts with his shield up (log line and `EffectApplied "Shield"` before round 1 - the pre-fight cutscene shows him raising it).
  - Every hit on him while it's up is halved, rounded down; the shield takes the rest from its own health (`ShieldBlocked` event) and shatters at 0 (`EffectRemoved "Shield"`). A hit bigger than what the shield has left only has that much blocked. Poison and other damage over time aren't blocked.
  - Shield health: 20 at level 1, grown like boss health, then the difficulty (Hard at level 8: 102; Normal 77, Unfair 204). Every raise is a full shield.
  - Cooldown: 3 turns from a raise. The pre-fight raise counts as his turn 1, so turn 4 is his first chance to raise it again. When the cooldown is over and the shield is down, he raises it 40% / 50% / 60% / 70% of the time (Normal / Hard / Difficult / Unfair), which uses his turn; otherwise he attacks.
  - New tests: `LibrarianMonkTests`. No existing test changed.
- [ ] **Hand-set boss stats** (approved 2026-11-10, built 2026-11-11). Every boss's level-1 stats are in `BossStatSheet` (`boss_stat_sheet.cs`), keyed by boss id - all 9, though only Skarn exists in `BossDefinitions` so far; the others pick up their row when they are built. `BossEnemy.InitializeStats` grows them to the fight level with `DifficultyScaler.BossHealthAtLevel`/`BossDamageAtLevel`/`BossStatAtLevel` (health x(1 + 10% a level) x3, damage x(1 + 8% a level) x1.5, defense and speed + growth a level), and the difficulty is applied once on top. A boss with no row falls back to the old shared formula. Check:
  - Skarn in the tutorial on Hard: 231 HP, 15-28 damage, defense 1, speed 12, 72% accuracy. Does the fight last about 5 rounds, and does his stoop (2.5x, 38-70) make Defend worth learning?
  - The same fight on Normal (174 HP) and Unfair (462 HP, 30-56 damage).
  - Losing and retrying doesn't make him stronger.
  - New tests: `BossStatsTests` (growth formulas, the sheet, Skarn's numbers, difficulty applied once). No existing test changed.
- [ ] **Boss level follows the party** (2026-11-10). When a boss fight starts, the boss is rebuilt at the fighting party's plain average level (rounded up) + 5, capped at 45 (`LevelCaps.MaxBossLevel`); Skarn keeps his fixed level (`HasFixedLevel`). Difficulty is applied on top. Check:
  - A level-10 player with companions at 8 and 9 faces a level-14 boss (average 9, rounded up, + 5); benched companions don't count.
  - A max-level party faces a level-45 boss, never higher.
  - Skarn is level 2 in the tutorial whatever the party's level.
  - Losing to a boss and trying again: the boss comes back at full health, at the current party's level, with no effects left on it, and the difficulty isn't applied twice.
  - Poison and rage keep climbing past level 40 for bosses up to 45 (poison 13-26 per turn, rage +87% damage at 45).
  - Test changed: `GetEffectiveEnemyLevel_CapsAt100` is now `..._Boss_CapsAt45`; new `GetBossLevel_IsPartyLevelPlusFive_CappedAt45`.
- [ ] **One difficulty list** (2026-11-10) - `DifficultyScaler` and the XP multiplier now use `DifficultyLevel` (Normal / Hard / Difficult / Unfair) instead of their own lists; numbers unchanged, Hard is the 1x baseline. The party level is a plain average now (the weighted one is commented out). Check: it builds; `DifficultyScalerTests` and `LevelingSystemTests` pass (updated: names, two party-level answers, the "Fair Fight" danger label - the general danger labels Manageable / Fair Fight / Tough / Dangerous are placeholders to reword).
- [ ] **No console output anywhere** (2026-11-10). Every `Console.WriteLine`/`Write`/`ReadKey`/`ReadLine`/`Clear` in the repo is gone from live code. Check:
  - It builds. Nothing in `game_logic` prints; messages outside a fight come through `GameLog.MessageLogged` (nothing subscribes yet - an autoload can show them as pop-ups), and fight text through `CombatMessage`.
  - Commented out, with a note on each (nothing called them; the Godot screens replace them): the three `menus/` files (whole file), the console menus in `shop_keeper.cs`, `blacksmith.cs` and `quest_giver.cs`, `Weapon.GetPlayerUpgradeChoice`, `PlayerInventory.DisplayInventory`, `QuestManager.DisplayQuestLog`/`DisplayActiveQuestTracker`, `Quest.DisplayQuestInfo`, `QuestReward.DisplayRewards`, `MapManager.DisplayMap`, `BossEncounter.DisplayBossSelectionMenu`, `HandleGameOver`'s menu, and the final-boss intro and victory printout (the victory hook could be left behind - that cleanup item is resolved).
  - `ShopKeeper.BuyItem`/`SellItem`, `Blacksmith.UpgradeWeapon`/`UpgradeArmor` and `GameManager.Rest` no longer wait for a key press or a typed Y/N, and the upgrade's one-second pause is gone - the screen confirms before calling them.
  - Buying an item that doesn't fit (full bag, or a stack over 99) is refused and takes no gold.
  - The combat log doesn't repeat damage or healing lines (`Player.Heal`/`TakeDamage` messages are commented out).
  - `CombatManagerTests.CalculateXPReward_BonusOccursAtExpectedRate` now counts "Bonus XP!" from `CombatMessage` instead of capturing the console (the console-capture helpers were removed).
- [ ] **Difficulty changes the game** (wired 2026-11-10 - the numbers below are the old placeholders; the real ones were built 2026-11-24, see "Difficulty numbers" above in this section). `CombatManager` builds a `DifficultyScaler` whenever its `Difficulty` is set (GameManager sets it on a new game and on load); `GameManager.Difficulty` exposes it. Check:
  - Every enemy's health and damage is multiplied for the difficulty when a fight starts (Normal 75%, Hard 100%, Difficult 150%, Unfair 200%) - including bosses, the tutorial's Skarn, and enemies who join mid-fight.
  - A boss fought again after a loss is not made stronger again (applied once per enemy).
  - The fight's XP and gold get the difficulty multiplier (shown in the log), and companions share the multiplied XP.
  - The difficulty-select text now also states the enemy strength and the XP/gold numbers.
  - Tests: the 4 `GameSettingsTests` for the removed `GetDifficultyMultiplier`/`GetRewardMultiplier` are gone; 2 new `DifficultyScalerTests` cover applying difficulty to an enemy.
- [ ] **Old boss multipliers and rematches fully off** (finished 2026-11-10, code kept commented with notes on bringing it back). Check: it builds; a boss's name and info screen show no "Strength: x..." label; a new save has no boss repeat counts, and an older save that has them still loads.
- [ ] **Party accuracy by difficulty** - on Hard, an 85% weapon hits about 80% of the time (-0 / -5 / -10 / -15 since 2026-11-24); enemies are unaffected by it (they get their own accuracy bonus); a load keeps the penalty.
- [ ] **Combat text** (items, abilities, effects, companion level-ups) shows in the combat log.
- [ ] **Tutorial** - only the player's own actions count toward "try each action"; a refused action doesn't count; the player gets a Minor Health Potion.

### Levels
- [ ] **One XP curve for the player and companions** (built 2026-12-04, decided 2026-11-19 / 2026-12-04). `LevelingSystem.XPToNextLevel(level)` = 69 x level (0 at the cap), fitted with `tools/xp_estimate.py` to the per-boss level targets on Hard (1x); the player's `ExperienceToNextLevel` (new, public - for the XP bar) and the companions' read it, replacing the player's 120 x 1.035^level and the companions' separate 100 x 1.15^level. XP past level 40 is lost for both. Difficulty XP is now Normal 0.8x, Hard 1x, Difficult 1.1x, Unfair 1.15x (lowered from 1.3x / 1.6x). `LevelingSystem`'s unused helpers and interfaces were deleted.
  - **Check in play:** about 3 regular fights a level on Hard (plus boss XP - the fight XP entry below); old saves keep their level and XP.
  - **Tests:** `LevelingSystemTests` rewritten; `PlayerTests` use the curve instead of 120 and gained curve, cap and companion tests.
- [ ] **Fight XP: a guaranteed base plus one random tier** (built 2026-12-04, decided 2026-11-19). Each enemy pays 10 x its level and a boss 6 times that (`LevelingSystem.EnemyBaseXP` - `CalculateXPReward` no longer rolls); night, diminishing rewards and fleeing apply as before. Then one roll for the fight, for the whole party (`LevelingSystem.RollXPTier`): 1 in 20 "Lucky!" +50%, 1 in 5 "Good fight!" +25%, otherwise +0-10%, applied to the total before the difficulty multiplier and logged. `CombatResult.ExperienceTier` / `ExperienceBonusPercent` carry it for a Godot pop-up. The army camp's pot gets it too. Replaces the 30-70 x level roll and the 10% chance of +50%.
  - **Check in play:** about 3 regular fights a level on Hard, plus a boss's XP; "Good fight!" about 1 fight in 5.
  - **Tests:** `CombatManagerTests` - the range, variance and bonus-rate XP tests became "10 x level", "the same every time" and a tier-rate test, plus a boss-pays-6x test. Seeded fights now use fewer random rolls when the XP is paid, so later rolls in them shift.
  - **Still there:** `DifficultyScaler.ScaleEnemyXP` / `ScaleEliteXP` / `ScaleBossXP` - an older XP formula nothing in the game calls (only `DifficultyScalerTests`).
- [ ] **Ability XP** (built 2026-12-04, rules decided 2026-11-19 / 2026-12-04). One flat cost per level for every rarity (`LevelingSystem.AbilityXPPerLevel` 30 - the 100/200/300/500 bases are gone; a rarer ability just goes further) and a flat 10 XP per active use (`ActiveUseXP` - the +15% repeat climb is gone). Each passive earns its own `TriggerXP` every time its trigger comes up, worked or not: Evasion 8 when the player is attacked, Iron Will 15 each round the player has a negative effect, Executioner 4 per player attack, a weapon mastery 4 per player attack with its family's weapon, Precision Training and Rallying Cry 1 per party attack, Swift Tactics 1 per party turn (values from `tools/xp_estimate.py`, about 2 fights a level). XP left over after a level-up is now kept (it was thrown away), XP past the cap is lost, and `ExperienceToNextLevel` is worked out from the level (a loaded ability used to show a stale cost).
  - **Party-wide:** Rallying Cry now boosts the player's hits and Swift Tactics the player's speed too (Precision Training already covered the player); their descriptions say so. Their numbers still need the rescale.
  - **Half share:** on a win, a downed or benched companion's abilities get half of what the player's ability earned that fight (`Ability.ExperienceThisFight`, reset when a fight starts and ends). Not in the army camp waves (their rewards go to the pot).
  - **Check in play:** about 2 fights a level for each ability; a party-wide passive with fewer companions levels a bit slower.
  - **Done 2026-12-15:** a late recruit's ability levels match their join level (section 3, Companions, "Recruitment"). **Not done yet:** the unused `CompanionBase.AttackEnemy` (an old attack path nothing calls) still has its own Precision Training and Rallying Cry code.
  - **Tests:** new `AbilityXPTests` (costs, flat active XP, leftover kept, cap, trigger values, Evasion and Rallying Cry earning in a fight, the benched companion's half share).
- [ ] **Ability rescale for the 10-40 caps** (built 2026-12-04, table approved the same day - `ability_rescale.md`). Every ability's level 1 / max values are named constants in its class: Attack Boost +15% → +50%, Defense Boost 12% → 35%, Critical Strike +10% → +30%, Heal 10% → 30% of max HP (was 10-20 → 100-150 HP, no roll now), Evasion 7% → 20%, Iron Will 10% → 30%, Executioner +3% → +10% crit and 1.8x → 2.5x crits (a bonus from level 1 - its "no longer penalized" message is gone), masteries +3→10% hit / +7→20% damage / +2→6% crit, Precision Training +3% → +10%, Rallying Cry and Swift Tactics +5% → +15%. Info and level-up text follow.
  - **Side bonuses:** Attack Boost +2% → +5% damage and Critical Strike +1 → +4 hit (its damage part is gone), read by `DamageCalculator`; Heal +5% → +15% and Defense Boost +3% → +8% healing received, in the new `Player.Heal` override on the one heal path (Hellfire still blocks). `DamageCalculator.CalculateHealing()` - never called - is deleted.
  - **Rank names:** `Ability.RankName` - Novice / Adept / Expert / Master / Grandmaster by share of the cap, for the ability screen.
  - **Unchanged:** the cooldown steps (-1 at 1/4 of the cap, -2 at 3/4). The 5 new abilities are built next (their numbers are in the same table).
  - **Check in play:** abilities feel useful at level 1 and don't run away at the cap; Heal keeps up with max HP; the party-wide passives aren't too strong with 3 companions.
  - **Tests:** new `AbilityRescaleTests` (level 1 / max values, side bonuses, Heal, `Player.Heal` with and without the bonus, rank names); `DamageCalculatorTests` lost its 3 `CalculateHealing` tests (moved over as `Player.Heal` tests).
- [ ] **The 5 new abilities** (built 2026-12-04, designed 2026-11-19 - numbers in `ability_rescale.md`), offered at character creation and loaded from saves by name (19 abilities since the Arcane Mastery came back, 2026-12-14):
  - **Gambler's Strike** (active, Uncommon, 3-turn cooldown): a normal attack times a rolled 0x / 0.5x / 1x / 1.5x / 2x / 3x - about 1.1x on average at level 1, about 1.6x at the cap. Run like Boon's Special Shot (`ProcessGamblersStrike`); 10 XP per use.
  - **Second Chance** (Common): a missed player attack has a 15% → 40% chance to be rolled again, once; 19 XP per miss.
  - **Lifesteal** (Rare): heals 7% → 20% of the damage the player's hits deal (at least 1), through `Player.Heal` - Hellfire blocks it, the healing bonus doesn't apply (it's not Heal or Defense Boost); 5 XP per hit that lands.
  - **Riposte** (Uncommon): hit while defending, a 25% → 60% chance to counter with a normal attack on the attacker - not a turn (the player keeps defending, next round's speed isn't changed), never on a possessed ally; 30 XP per hit taken while defending.
  - **Bulwark** (Legendary, party-wide): the player and every companion take 8% → 25% less damage, multiplied with armor, Defend and Defense Boost, inside the 75% cap; a piercing hit doesn't skip it; 2 XP per hit on the party.
  - **Check in play:** Gambler's Strike's swings feel exciting rather than wasted; Riposte counters often enough to matter; Bulwark with Defend doesn't make the party untouchable.
  - **Tests:** new `NewAbilitiesTests` (the list and save names, rarities, numbers, trigger XP, Gambler's odds, Lifesteal's share, Bulwark's cut, and each one in a fight). `Player.CreateAbilityFromName` is now internal so the tests can check save names.
- [ ] **Gear XP from use** (built 2026-12-04, pace decided 2026-12-04). When a hit lands, the attacker's weapon earns 5 XP and the target's armor 10 (`LevelingSystem.WeaponXPPerHit` / `ArmorXPPerHitTaken` - armor is hit about half as often) - any party member's gear, the player's or a companion's; a chicken's gear earns nothing. Every gear level costs 50 XP at every rarity (`GearXPPerLevel` - the 100/200/300/500 x 1.035^level curve is gone), so gear used all the time gains about 1 level per player level; a rarer piece just goes further. A level earned still waits for the blacksmith (`ReadyForUpgrade` - nothing more is gained meanwhile), and an upgrade now spends the XP before the level goes up. The "gained X XP" line is gone (it would print on every hit); "take it to a blacksmith" stays.
  - **Check in play:** a weapon is ready for the blacksmith about every 3 fights.
  - **Not done yet:** the blacksmith only lists the player's gear, so a companion's earned levels wait until the companion gear rules (Phase 7).
  - **Tests:** new `GearXPTests` (flat cost, the blacksmith flag, an upgrade, the cap, a fight).
- [ ] **Level caps** - a Common weapon stops at level 10, Uncommon at 20, Rare at 30 and Legendary at 40; the player and companions stop at 40; ability info shows the cap (e.g. "Lv.3/10"); former Epic items show as [R]; saves load.

### Items and loot
- [ ] **The spell core** (built 2026-12-04, Phase 6 step 1 - `game_logic/magic/`). The 11 spells plus Mage Blast as data (`Spells` - recipe, target, cooldown, luck or not). Costs (`SpellCosts`, on the player with the shared pouch): x3 Common, x2 Uncommon, x1 Rare, the 4th slot too, plus the difficulty extra (Hard +0-1, Difficult +1-2, Unfair +2-3; Rares +1 on Unfair only) rolled once per save when a new game starts - or on load for an older save - and saved. Each caster's `SpellBook` (the player's now; Fiery and Fluke in Phase 7): known spells (saved) and cooldowns that count down on the caster's own turns and reset each fight. The `CastSpell` combat action: known, off cooldown, valid target, components there (`CanCastSpell`, `GetMissingComponents` for the greyed-out menu) - then the components are spent (even if it misses) and the cooldown starts; a `SpellCast` event. The 4th slot spends `GroupPick` (`GetSpellGroupOptions` lists what can pay it) or, with none, the one the party has most of. Free in the army camp's waves.
  - **Not done yet:** nothing from the core - learning spells (step 4) and staves and wands (step 3) are in their own entries in this section.
  - **Check in play:** the cost shown matches what's spent; the 4th-slot prompt; a save keeps known spells and costs.
  - **Tests:** new `SpellCoreTests`. A new game now makes a few extra rolls (the spell cost extras, on Hard and up), so a seeded test that plays on after `StartNewGame` can roll differently.
- [ ] **The spell effects** (built 2026-12-04, Phase 6 step 2 - numbers in `Magic.SpellEffects`, placeholders). Spells aimed at enemies roll to hit with the caster's accuracy, one roll per enemy (`DamageCalculator.CalculateSpell` - rows don't matter; Hexed, Fortune's Favor, Unfair's and Doom's luck do); a miss raises `AttackMissed`. Damage is a multiplier of a basic hit (10 + 2.5 x level), rolled 80%-120%, then the caster's damage effects, a crit with the caster's crit chance, and the target's defense; a defending target halves it and a raised shield takes its share (`AttackLanded` carries `Spell`). Mage Blast 0.5x, never misses or crits; Fireball 1.5x, 30% burn (Boon's fire-bolt potency, 3 turns); Frost Lance 1.2x, -4 speed for 3 turns (`SlowedEffect`); Chain Lightning 0.7x on the target plus up to 2 random other enemies; Poison Cloud the poison formula at the caster's level on every enemy hit; Mend 25% max HP through the one heal path (Hellfire blocks it); Combat Elixir +20% damage and 20% less damage taken, 3 turns (`CombatElixirEffect` - the defense part counts towards the 75% cap); Purify removes every negative effect; Rekindle revives at 25% with the revival potion's speed penalty (`ApplyRevivalPenalty`, now shared); Fortune's Favor +5 hit, +10 crit on the whole party, 3 turns; Ill Omen Hexed -15 hit / -10 crit, 3 turns; Doom on every enemy hit, 2 turns: each of its attack rolls (hit, crit, damage) is rolled twice and the worse kept.
  - **My defaults (change freely):** the 80%-120% spread; Chain Lightning's extra targets are random; Doom also rolls to hit each enemy (the "aimed at enemies" rule); Doom only touches attack rolls, not flee or ability chances; spells give no passive-ability, weapon or gear XP and don't trigger Lifesteal, Riposte or Second Chance.
  - **Done:** Fiery casts on auto since 2026-12-14 (section 3, Companions, "Fiery's rework"); Fluke casts his luck spells under direct control since 2026-12-15 (section 3, Companions, "Fluke"). The staff and wand bonuses have their own entry in this section.
  - **Check in play:** spell damage against a weapon hit at the same level; Doom feels strong enough for a Rare.
  - **Tests:** new `SpellEffectTests`. The attacker's damage effects moved into one helper (`ApplyAttackerEffects`) and the revive potion's penalty into `ApplyRevivalPenalty` - same order, same rolls, so no existing test should shift. **Changed 2026-12-12:** the tests' fight helper now calls `JoinParty()` on each companion before `StartCombat`, because only companions in the fighting party join a fight (`combat_manager.cs`, the rule from the formation work) - without it, the companion in the Rekindle and Fortune's Favor tests was never in the fight.
- [ ] **Permanent stat potions** (built 2026-12-14, Phase 6 - `Magic.StatPotions`, `Items.StatPotion`; numbers are placeholders from 2026-11-23).
  - **The 6 potions:** Vigor (+10 Max HP), Swiftness (+1 Speed, cap 5), Might (+2% damage), Iron (+2 defense), Keen (+1% crit), Eagle-Eye (+1% hit chance, never taking it past 95%); cap 10 per stat per character otherwise. Recipes from `spell_list.md`, 4 components each at Common x4 / Uncommon x3 (no difficulty extra).
  - **Crafting:** `GameManager.CraftStatPotion(character, stat)` for the player or a recruited companion: checks the cap, the fee (100 + 50 per potion of that stat the character has - drunk or waiting in the bag, my default), the components and bag space - all or nothing; the potion goes in the bag; the fee counts as a purchase in the statistics. `GetStatPotionFee` and `StatPotions.GetMissingComponents` for the screen. ⛔ Not behind the magic component seller yet - she isn't built.
  - **The potion is made out to that character** (my default) - only they can drink it, since the fee and cap were worked out for them. It doesn't stack and can't be sold.
  - **Drinking:** `GameManager.DrinkStatPotion(potion)` - the character it's for drinks it; refused during a fight (my default) or at the cap. Max HP goes straight onto max health and health; the rest is read from the character's `PotionsDrunk` record by the damage calculation (damage % on attacks and spells, defense on top of armor, crit, hit chance) and by speed (on top of base speed). Boosts stay with the character, so they leave with Risk.
  - **Saving:** each character's counts (player and every companion) and potions waiting in the bag.
  - **Check in play:** fees and missing components show right; each boost shows in a fight; Eagle-Eye stops at 95%; a companion's potion can't be drunk by the player; save/load keeps everything.
  - **Tests:** new `StatPotionTests`. No existing test changed (`ItemCategory` got one new value at the end). A character with no potions makes no extra random rolls, so seeded fights don't shift.
- [ ] **Learning spells: scrolls and spell NPCs** (built 2026-12-14, Phase 6 step 4 - `Magic.SpellOffers`, `Items.SpellScroll`, `NPCs.SpellTeacher`).
  - **The offer:** each spell NPC (`SpellTeacher` - a `TeacherId`, a name, and `SellsScroll`) offers up to 3 spells the player doesn't know and isn't already carrying as a scroll, never Mage Blast (that one comes with the component seller's quest). One of them is the pick, rolled with the offer. Both are rolled the first time the NPC is visited, kept on the player (`Player.SpellOffers`) and saved, so reloading can't change them. Fewer than 3 are offered when fewer are left; with none left the NPC has nothing.
  - **The scroll:** one per NPC, ever. A selling NPC charges 100 gold + 100 per spell the player knows (Mage Blast not counted); a giving NPC is free. It must fit in the bag - all or nothing, no gold taken if refused. The player learns which spell it is when it's handed over.
  - **Reading:** `GameManager.ReadScroll` / `Player.LearnFromScroll` teaches the spell and uses the scroll up; refused (scroll kept) if the spell is already known. Scrolls teach the player only, don't stack and can't be sold (my default).
  - **GameManager:** `OpenSpellTeacher(teacher)` / `CloseSpellTeacher()` (a new `SpellTeacher` overlay state, from Playing), `CurrentSpellTeacher`, `GetSpellOffer()` (show every offered spell's name and description, not the pick), `GetScrollPrice()`, `TakeScrollFromTeacher(out message)` (refusals in `LastRefusalReason`; a paid scroll counts as a purchase in the statistics). `SceneRouter` knows the state is an overlay; there's no screen yet.
  - **My defaults:** the spell NPC stays open at night (it isn't a shop); if the pick becomes known some other way before it's handed over, the offer is rolled again from what's still unknown.
  - **Check in play:** the offer shows 3 spells with descriptions; buying takes the right gold and the scroll teaches the spell; a second visit offers nothing new from that NPC; save/load keeps an unvisited NPC's offer the same; the price rises as spells are learned.
  - **Tests:** new `SpellScrollTests`. No existing test changed (`ItemCategory` and `GameState` got one new value each, at the end).
- [ ] **Staves and wands as spell foci** (built 2026-12-14, Phase 6 step 3 - `Magic.SpellFocus`, numbers are placeholders). The 12 staves and wands are back on the keep-list (`WeaponsInPlay` 42 → 54), so they drop and are stocked again. A held focus makes the holder's spells better, never needed to cast (`DamageCalculator.CalculateSpell`): a **staff** adds spell damage (Common +5%, Uncommon +10%, Rare +15%, Legendary +25%) right after the damage roll, Mage Blast included; a **wand** adds spell hit and crit (+3/+2, +5/+3, +8/+5, +12/+8). Mage Blast never rolls to hit or crit, so a wand does nothing for it. Works for companions too (Fiery's Wooden Staff gives her spells +5% once she casts, Phase 7). For plain attacks they're ordinary ranged weapons.
  - **The Arcane Mastery** is offered again (19 abilities). It gives no plain-attack bonuses (`WeaponMasteryAbility.GivesAttackBonuses` is false for it); it multiplies the held staff's or wand's bonus, x1.0 at level 1 up to x2.0 at max (wand points round half up). **My default:** it earns its 4 trigger XP per spell the player casts holding a staff or wand (the other masteries earn theirs per attack) - plain attacks with a staff give it nothing.
  - **The set starting weapon:** the weapon choice is gone (`GetStarterWeaponChoices` deleted, `StartNewGame(name, difficulty, ability)` takes no weapon). Every new game equips the **Woodcutter's Axe** (`GameStartup.StartingWeaponName` - Common, 3-9, 65% hit, 10% crit), which stays off the keep-list. The Hunting Spear stays in play as a normal drop.
  - **Fiery and Felicity** start with the Wooden Staff and the Quarterstaff again - both ranged, so their plain attacks from the back row take no cut. Saves made before keep whatever they were carrying.
  - **The Combat Elixir potion is dormant:** gone from `GetAllConsumables()` (no drops or stock); old saves still load it, and drinking one still works.
  - **Not done yet:** spells still give no gear XP, so a staff or wand only levels up from plain attacks (my default from step 2 - say if a focus should earn gear XP from spells).
  - **Check in play:** a staff's spells hit harder and a wand's land and crit more often; the Arcane Mastery's info screen and its XP from casting; staves and wands show up in loot and shops; a new game starts with the Woodcutter's Axe (and it feels right as a starter); Fiery and Felicity start with their staves.
  - **Tests:** new `SpellFocusTests`. Changed: `ItemCatalogTests` (54 weapons with staves and wands; dormant-item examples are now Oak Staff and Maple Wand; the starting gear test checks the axe and the two staves; the Arcane Mastery is offered; new Combat Elixir dormant test), `FormationTests` (the mage's back-row damage is 1.0 again - Wooden Staff), and the new-game setup in `GameManagerTests`, `DayNightTests` and `StatisticsWiringTests` (no weapon argument). **Could shift:** tests that start a game and then fight now swing a Woodcutter's Axe instead of the Rusty Sword (different damage rolls), and seeded fights with Fiery or Felicity hit with their staves - none were found that check exact damage, but watch `StatisticsWiringTests`, `GameManagerTests`, `FormationTests`, `ArmyCampTests` and `DifficultyPartyTests` on the next run.
- [ ] **The catalog trim** (built 2026-12-02). Only the keep-list drops or is stocked: `ItemDatabase.WeaponsInPlay` (42 - no staves or wands) and `ArmorInPlay` (24 - no Robes or Shields). `GetAllWeapons()`/`GetAllArmor()` now read each item's type and rarity from its own definition, so they can't drift, and random loot and army camp prizes reach the whole keep-list (before, the weapon list had only 19 items). Everything else stays dormant: still made by name (old saves, companions' gear), never dropped. Also: Boon's Crossbow 10-20; Royal Guard Mail (Uncommon chainmail, 30 defense, never drops) is Risk's armor; the 4 promoted armor sets and the Greater Revival Potion are Legendary; the `was Epic` TODOs are gone; the starting weapons are sword, bow, dagger and the **Hunting Spear**; Fiery (`CompanionMage`) has the Stiletto and Felicity the Wooden Club, both with `PrefersBackRow` (placement only - their swings from the back still take the 70% cut); Arcane Mastery isn't offered any more (old saves still load it).
  - **Check in play:** loot and shops show a wide spread of items and never a staff, wand, robe or shield; new games offer the 4 starters; Fiery and Felicity join in the back row; the Hunting Spear doesn't stand out too much as a starter.
  - **Done 2026-12-14:** Fiery's "+15% Staff damage" passive was dropped in her rework (Phase 7 step 5).
  - **Changed 2026-12-14** (Phase 6 step 3 - the entry above): staves and wands are back (54 weapons), the Arcane Mastery is offered again, Fiery and Felicity are back on their staves, and the 4-weapon starter choice is gone - every game starts with the Woodcutter's Axe. Skip the starter and Stiletto/Wooden Club checks above.
  - **Tests:** new `ItemCatalogTests`; `FormationTests` - the mage's back-row damage is now 0.7 (Stiletto) and a new test covers `PrefersBackRow`.
- [ ] **Loot picks an item of the rolled rarity** (built 2026-12-02). The loot table no longer relabels a random item with the rolled rarity (a "Legendary" Rusty Sword could drop); `ItemDatabase.GetRandomItem(..., rarity)` picks an item that really has it, through one shared picker (`NearestRarity` - the rarity, else the nearest lower, then higher) used by loot, shops, army camp prizes and components. A named loot entry (`SpecificItem`) keeps its own rarity.
  - **Check in play:** a Legendary drop is a real Legendary (Excalibur, Dreadnought Plate...), and shop stock rarities match the items.
  - **Tests:** `LootGeneratorTests.RolledRarity_DropsAnItemThatReallyHasIt`; `ItemCatalogTests` - a random item of each rarity, and the fallback order.
- [ ] **Dropped weapons come with pre-rolled upgrades** (built 2026-12-02, decided 2026-11-19). A weapon found at level N has N-1 upgrades, each on a random one of the blacksmith's three paths (min, shift, max) with the weapon's own ranges: `Weapon.PreRollUpgrades`, with no log lines; level and XP don't change. Random weapons (loot, shop stock, army camp prizes) and named loot drops get it; saves keep their stored stats. A weapon's level is still capped by its rarity (Common 10, Uncommon 20, Rare 30), so a Common found at level 25 is level 10 with 9 upgrades. Armor keeps `UpdateStatsForLevel`. The blacksmith's upgrade works and logs as before (its stat change and its log lines are now separate).
  - **Check in play:** higher-level drops and shop weapons hit visibly harder than level-1 copies; nothing extra appears in the log.
  - **Tests:** `ItemCatalogTests` - none at level 1, N-1 at level N, same seed same weapon, random weapons come pre-rolled.
- [ ] **Weapons and armor never stack** (built 2026-12-02 - they used to stack up to 99, and two copies with different XP merged into one). Each piece takes its own bag slot and keeps its own XP and upgrades. An old save's stack of gear loads as that many separate pieces (`SaveManager.ApplySaveDataToPlayer`). Potions, bolts and components still stack.
  - **Check in play:** picking up or buying two of the same weapon gives two bag entries; the bag fills faster with gear (100 slots).
  - **Tests:** `PlayerTests` - `Gear_NeverStacks_EachPieceTakesASlot`, `OldSave_StackOfSwords_LoadsAsSeparateSwords`.
- [ ] **Player classes out of the MVP, one armor speed cost for everyone** (built 2026-12-02). The class code never reached combat: `Player.GetEffectiveSpeed()` only hid `Entity.GetEffectiveSpeed()`, and the class-based defense/ability power/accuracy methods had no callers - so classes only added log lines. Those methods, the class messages when equipping armor and the "created as Warrior" line are gone; `Player.Class`, the constructor's class parameter, the save field and `player_class.cs` stay dormant. New: each armor weight costs speed for whoever wears it, player and companions alike (`Armor.GetSpeedCost` - Cloth 0%, Leather -5%, Chainmail -10%, Plate -20%; dormant Robes and Shields 0%), applied in `Entity.GetEffectiveSpeed()` (combat's turn order) and the companions' `GetEffectiveSpeed(player)`, rounded down; temporary speed changes add after it. The armor's info screen shows the cost.
  - **Check in play:** turn order with Risk (speed 7 → 6 in his chainmail) and Boon (13 → 12 in leather); plate makes the player act noticeably later. Rounding down makes Leather cost a whole point at speed 10 (9.5 → 9) - tune if it feels too harsh.
  - **Tests:** `PlayerTests` - armor cost by weight, the same for companions, speed changes add after it.
- [ ] **Healing sweets** (built 2026-12-02, decided 2026-11-23). The health potions became **Honey Drop** (20%, 15 gold), **Sugar Plum** (40%, 40 gold) and **Rock Candy** (75%, Uncommon, 100 gold); the new **Golden Toffee** (100%, Rare, sells back for 125) replaced the Elixir of Vitality and its bug, and shops never stock it (`ItemDatabase.ConsumablesNeverStocked`). Each heals that % of the target's max HP, rounded, at least 1 (`Consumable.GetHealAmount`), and is always level 1, so they stack and never scale. Old names (saves, anything else) become the sweets; Bread and Cooked Meat are dormant (no drops or stock, still load). The tutorial gives a Honey Drop. `GetHealthPotion(level)` hands out sweets. The revival potions and the Antidote keep their names.
  - **Check in play:** using each sweet in and out of a fight on the player and a companion; shop stock never shows a Golden Toffee or bread; the tutorial's item step with the Honey Drop.
  - **Tests:** `ItemCatalogTests` - the % heals, old names, level 1 and the Toffee's price, never stocked, bread dormant. `ArmyCampTests` still makes a "minor health potion" by its old name (it becomes a Honey Drop - the test is unchanged).
- [ ] **Component data and drop amounts** (built 2026-12-02, decided 2026-11-23). Each component has its group (`SpellComponentGroup` - Rare (the crystal group), Lucky, Unlucky, Mushrooms, Berries, Bugs, Herbs) and who sells it (`ComponentTrader`): the Shop Keeper sells mushrooms, berries and herbs (Common, 5 gold), the magic component seller bugs and charms (Uncommon, 20 gold - was 15), and the Rares are never sold. New: the **Phoenix Ember** (41st, Rare, Rare group, drops only) - a rolled Rare component drop is the crystal or the ember. Shops (the Shop Keeper) stock only his components. A dropped component gives 1-3 of a Common or 1 of anything rarer (`SpellComponent.RollDropAmount`); shop stock keeps its 1-5. `IsPurchasable` now means "some trader sells it". The magic component seller's shop itself isn't built yet (with her unlock quest, Phase 8).
  - **Check in play:** component drops land in the pouch in the right amounts; the shop never offers bugs, charms, the crystal or the ember.
  - **Tests:** `ItemCatalogTests` - 41 in their groups with their traders and prices, the shop's stock and a Rare drop, drop amounts.
- [ ] **Weapon screens show the real damage** (built 2026-12-02). The party's weapon damage is ×2 in the damage calculation (`DamageCalculator.PartyDamageScale`); the weapon's info screen and the companion info now show the range ×2 (`Weapon.ShownMinDamage`/`ShownMaxDamage`), while the stored numbers stay as they are. The wielder's level bonus (+1 per 2 levels, also ×2) isn't on the weapon screen - it depends on who holds it.
  - **Check in play:** the weapon screen's range matches the hits seen at level 1.
  - **Tests:** `ItemCatalogTests.WeaponScreen_ShowsTheDoubledRange`.
- [ ] **Components** - they drop from chests and enemies into the pouch, not the bag; a rolled Rare gives a Negativity Crystal or a Phoenix Ember; shops only stock the Shop Keeper's; the pouch survives save/load.
- [ ] **99 cap** - a pickup that would take any stack (components, bolts, potions) over 99 adds nothing and shows the "You can only carry 99..." message.
- [ ] **Chests** - opening one adds gold and items with no console output; with a full bag the extras come back in `ItemsLeftBehind`.

### Quests
- [ ] **Boss quest progress and reward claiming** (built 2026-11-14 - `QuestManager.NotifyBossDefeated`, `GameManager.ClaimQuestReward`). Check in a real run:
  - Winning the tutorial Skarn fight, a regular boss fight (`ChallengeBoss`), or the final fight (`ChallengeFinalBoss`) completes that boss's quest (`BossDefeatQuest`/`FinalBossQuest`) - the final quest also needs `Accept()` first, since it requires acceptance.
  - Claiming a completed boss quest (`GameManager.ClaimQuestReward(questId)`) adds its gold and XP to the player, and any reward items to the bag (no live quest grants items today, so that path is covered by test only, not by play).
  - Claiming before the boss is beaten, claiming twice, or claiming an unknown quest id all return false and give nothing.
  - New tests: `GameManagerTests`. No existing test changed.

### Game flow and saving
- [ ] **The army camp challenge** (built 2026-11-25 from the rules decided 2026-11-23 - `ArmyCampChallenge`, the camp itself waits for the map):
  - **Starting:** `GameManager.StartArmyCampChallenge(companions)` with up to 3 recruited companions - the fixed lineup, the player always in it. It goes into Combat for wave 1 and stays in Combat between waves (so the day/night clock rolls once, when the attempt ends).
  - **Waves:** wave 1 is 1 Army Soldier at the lineup's average level (rounded - my reading of "the party's level", like a boss fight); each wave adds one (max 8), +1 level every 3 waves.
  - **The pot:** each wave beaten adds that fight's XP and gold, worked out as normal (difficulty included) but not given out. Every 5th wave adds a prize: a random weapon or armor piece at the wave's level - wave 5 Uncommon, 10 Rare, 15 and later Legendary (my defaults). Soldiers drop no normal loot here.
  - **Between waves:** `ArmyCampNextWave()` or `ArmyCampLeave()`. Leaving keeps the whole pot.
  - **Surrender:** a new combat action (`CombatAction.Surrender`, outcome `Surrendered`) - no roll, ends the attempt at once, keeps half the pot. Normal Flee and every item are refused in the waves.
  - **Losing:** never a Game Over - half the pot, then back to the world.
  - **Half:** XP and gold round down; of the prize items, the best half is kept, rounded down (my default - one prize alone is lost).
  - **Fallen stay down:** no "back on their feet" between waves; a downed companion sits out the next waves; the player is always in the fight but can't act while down.
  - **The payout:** the player and every lineup companion get the whole XP amount (my default - benched companions get none); the gold goes to the bag; prizes that don't fit come back as `ItemsLeftBehind`. Then everyone in the lineup is fully healed, revived and cleared of effects.
  - **Best wave:** `StatisticsTracker.ArmyCampBestWave`, saved per save.
  - **Fight rules:** behind it is the new `FightRules` (`combat/fight_rules.cs`), passed to `StartCombat`: flee, items and surrender allowed or not, rewards paid or held back, the win revive, a fixed lineup, free components. Normal fights use the defaults, which change nothing.
  - **Check in play:** a few waves in a row; surrendering; losing; the heal afterwards; the best wave after a load.
  - **Tests:** new `ArmyCampTests`. No existing test changed (`StartCombat` got an optional `rules` parameter at the end; `CombatOutcome` and `ActionType` got one new value each).
- [ ] **Day and night** (built 2026-11-25 from the user's design in `done.md`). `DayNightCycle` (in `systems/`), owned by `GameManager.DayNight`:
  - **The countdown:** 10 real minutes per phase; a new game starts at day. It only runs while the player is in the world (`GameManager.AdvanceClock`, called each frame by Godot).
  - **The roll:** when a fight, a conversation or a cutscene ends for good, -60 to +60 seconds (every whole number) is added to what's left. Pausing mid-fight, or the intro going straight into the tutorial fight, doesn't roll until the real end. Menus, shops, the bag and the pause screen stop the clock with no roll. If a roll takes it to 0 or below, the phase flips straight away.
  - **Every flip** starts a full 10 minutes (my default - a few seconds of overshoot aren't carried over).
  - **Manual switch:** `GameManager.SwitchDayNight()` flips it and starts a full countdown (anywhere in the world for now - see section 1, "Day/night leftovers").
  - **Saving:** the phase and the time left are saved (`SaveData.IsNight`, `DayNightSecondsLeft`). Saves made before load at day with a full countdown.
  - **Night enemies:** an enemy spawned at night (`DayNightCycle.MakeNightEnemy`) gets +10% HP and damage (rounded up), +20 aggression (my reading of "one step" - aggression is 0-100, capped at 100) and +20% XP and gold (`EnemyBase.RewardMultiplier`). It stays a night enemy if day comes before it is fought. Bosses are never night enemies. The difficulty goes on top.
  - **Closed at night:** `OpenShop` and `OpenBlacksmith` refuse at night, with `LastRefusalReason` = "It's closed for the night. Come back in the morning." (placeholder text). Inns don't exist yet.
  - The clock uses its own random numbers (`DayNightCycle.Rng`), so it never changes other rolls.
  - **Check in play:** the clock stopping in menus and fights; a fight's roll; night enemies hitting harder and paying more; the shop closed at night; save and load keep the time.
  - **Tests:** new `DayNightTests`. No existing test changed (the save methods got an optional `dayNight` parameter at the end).
- [ ] **New game wipes the old one** - start a game, recruit, fight, then start a new game: no companions until Chance joins, clean statistics, no leftover enemies, Back/Pause doesn't return to the old game. The same after loading another slot. Quitting mid-fight then starting a new game: the old fight's end does nothing. A failed load keeps the current game. Volume and text speed survive a new game.
- [ ] **Tutorial and saving** - saving during the intro or the Skarn fight fails with the message; after winning it works; a loaded game can save straight away.
- [ ] **Boss auto-save** - challenging a boss saves first; losing and loading lands right before the boss; a brand-new game's first auto-save goes to an empty slot; a failed write still starts the fight and sets `LastSaveError`.
- [ ] **Defeat → last save** - losing a regular fight goes back to the last save point; losing to a boss goes back to right before it; losing the tutorial gives no "Load Last Save".
- [ ] **Difficulty descriptions** show only what really changes: enemy strength, XP and gold, and the hit-chance penalty, all read from the code.
- [ ] **Intro → tutorial** - a new game lands in `Cutscene`; after `FinishIntro()` it is `Tutorial` on top of `Combat`; it drops to `Combat` after the fourth different action; winning goes to `Playing`; Flee is refused all fight.
- [ ] **Screen states** - each Open from an allowed state pushes its state, and Close returns to the one before (e.g. Paused → Settings → Paused → Combat); Open from any other state returns false; the save screen won't open during the tutorial; `CurrentShop` etc. are set while open and null after.
- [ ] **Ending** - winning the final fight → `Ending` → `Credits` → `MainMenu`; a Finish call in the wrong state does nothing; after a win the slot loads to just before the final boss with `IsGameCompleted` true, and a later save keeps the flag; a failed save prints nothing and sets `LastSaveError`.
- [ ] **Godot access** - `CurrentState`, `Player`, `Party`, `Map`, `Quests`, `Settings` etc. are readable; `LoadGame` returns true/false.
- [ ] **Quests** - a new game's quest log shows only the boss quests.
- [ ] **Console program** - `dotnet run` in the repo root does nothing and exits (its two lines are commented out too, 2026-11-10).
- [ ] **Hand-placed overworld enemies** (built 2026-12-12, for the Godot overworld - see section 1, "Overworld test environment"). `GameManager.SpawnOverworldEnemy()` makes one enemy for a marker placed in an area scene (picked the normal way, `SpawnEnemy`) and adds it to the active list; `EvaluateOverworldCharge(spawn, distance)` rolls whether it charges, through the game's `RNGManager`, and stays true once it does. Touching it goes through `OnOverworldEnemyHitboxCollision` as before.
  - **Check in play:** enemies out of range never charge; close ones charge sometimes, more often the more aggressive they are; touching one starts a fight with that enemy and it's gone afterwards; touching the same one twice doesn't add it to the fight again.
  - **Known gap:** fleeing also removes the enemy (the spawn is dropped on contact).
  - **Tests:** 4 new in `GameManagerTests` (spawn is active, out of range never charges, collision starts the fight and drops the spawn, a second collision does nothing). No existing test changed.

### Godot frontend
- [ ] **The `Game` and `SceneRouter` autoloads** (built 2026-11-14, against `docs/godot_frontend_plan.md` sections 2/3). `Game.cs` creates the one `GameManager` on `_Ready()` and exposes it plus shortcuts (`Game.Player`, `Game.Party`, etc. - section 3's list). `SceneRouter.cs` has the GameState -> scene table from the plan's first draft, reacts to `GameManager.StateChanged`, and `boot.tscn` (new main scene, replaces nothing since there wasn't one) holds the `ScreenLayer`/`OverlayLayer` it hands over on `_Ready()`. Verified headless 2026-11-14 by driving `Game.Manager`'s state methods directly (no screen scenes exist yet to click through):
  - ✅ The project boots to `boot.tscn` with no errors. The console message for a missing scene is actually `SceneRouter: MainMenu would show res://scenes/main_menu/main_menu.tscn, but that scene doesn't exist yet.` (the to-do's predicted wording, `no scene registered for fixed state MainMenu`, was stale - that message only fires for a `GameState` with no entry in `FixedScenes` at all; `MainMenu` has an entry, just to a file that isn't there yet).
  - ✅ A fixed-state change swaps `ScreenLayer`'s contents cleanly: `ChangeState(Combat)` took it from 0 children to 1 (the real combat scene), and `ChangeState(MainMenu)` back to 0.
  - ✅ The overlay push/pop *state* bookkeeping is correct, including the trickiest part - telling a pop back to a shallower overlay apart from opening a new one: pushing `Paused` then `PartyMenu`, then popping twice, correctly landed back on `Paused` then `MainMenu` (a misread pop would have logged a second spurious "has no scene yet" push instead).
  - ⬜ Still unverified: actually seeing a pushed/popped overlay appear in and disappear from `OverlayLayer`. Overlay scenes exist now (shop and blacksmith, 2026-12-09), so this can be checked with `OpenShop`/`CloseShop`.
  - Not built yet, deliberately: every actual screen scene (the table just logs "no scene yet" for each), the `Tutorial` overlay's scene path (not decided - see section 2), and `Notifier.cs` (still empty, untouched by this).
- [ ] **First screens** (built 2026-12-09, Game Over 2026-12-12 - all registered in `SceneRouter`). Plain placeholder layouts, buttons instead of the shared `ItemSlot` (still a stub):
  - **Shop** (`overlays/shop/`, `Shopping`): reads `CurrentShop`; shop name, gold, a buy list and a sell list (quest items left out) with prices; each press buys/sells and refreshes; Close calls `CloseShop`.
  - **Blacksmith** (`overlays/blacksmith/`, `Blacksmith`): reads `CurrentBlacksmith`; lists upgradable weapons and armor as "name -> +N (cost)" using the new `GetWeaponUpgradeCost`/`GetArmorUpgradeCost`; a press upgrades and refreshes. No confirm step yet; the enchanting part is a placeholder (no backend).
  - **Game Over** (`endings/game_over.tscn`, `GameOver`): just the words and a Quit button. The real one (load last save, main menu, new game with no save) comes with the menus.
  - **Intro story** (`tutorial/intro_story.tscn`, `Cutscene`): `TutorialManager.GetIntroStoryText()` split into pages on blank lines, shown by the new reusable `ui/components/CutscenePlayer` (Continue / Finish on the last page / Skip, a reserved portrait slot); finishing calls `FinishIntro()`.
  - **Combat stats panel** (`combat/components/EntityStatsPanel`): name (full name in the tooltip), level, HP number and bar (animated during playback, snapped after), EXP for the player and companions.
  - **Check in play:** shop prices and gold match the backend, a buy that doesn't fit changes nothing, sold items leave the bag; blacksmith costs match what's charged and the list updates after an upgrade; the intro pages read right and Skip lands in the Skarn fight; losing a fight shows Game Over.
  - **Tests:** none (no frontend tests yet).

---

# 4. Other

### Story
- [ ] **Write the game story** (ongoing, mostly outside the repo): main storyline, character backstories, world lore, quest narratives.

### Art and learning
- [ ] Sprites: characters, enemies, item icons, environment tiles, UI.
- [ ] Learn Godot; learn how game engines work (for a possible custom engine later).

### Docs and tools
- [ ] Delete the stray root `coding_sessions.json` once you have checked it holds nothing you need (the `.gitignore` additions for it and `__pycache__/` were committed 2026-11-10).
- [ ] Add a note to the top of `player_class_system.md` saying it is a post-MVP reference.
- [ ] Rewrite the README's "Key Features" and "Current Status" sections (they overstate what works) when the game is closer to done.
- [ ] ⏸ Rewrite `SRS.md` from the finished game - only once the game is complete.

### Business and legal
- [ ] Marketing: target audience, social media, trailer and screenshots, press kit, community.
- [ ] Steam: Steam Direct account, store page, build prep, achievements.
- [ ] Copyright registration (research whether it's needed).
- [ ] Create an LLC (talk to a lawyer/accountant).

### Parked until after the MVP (code kept dormant - don't build or delete)
- New Game+ ghost mechanic and secret boss.
- Leadership ability.
- Player classes.
- Boss rematches and the 15%/50% boss multipliers.
- Multiple save slots and timed auto-save.
- Several RNG algorithms at once (the empty Mersenne Twister/Xorshift placeholders stay).
- The old 19 job-board side quests and the job board.
- The Rogue companion.