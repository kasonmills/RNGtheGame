# Player Abilities

Reference for the abilities the player can choose from. Numbers here match the code in `game_logic/abilities/` as of **2026-12-04** (rewritten after the Phase 5 rescale - the approved table is `ability_rescale.md`). All numbers are placeholders, to retune after playtesting.

The player picks **one** ability at character creation (`Player.SelectedAbility`) and keeps it for good. The selectable list is `Player.GetAvailableAbilities()` in `game_logic/entities/player/player.cs`; a new ability must be added there and in `Player.CreateAbilityFromName()` (used when loading a save, by name).

Companion abilities (`game_logic/entities/NPCs/companions/`) and enemy abilities (`game_logic/abilities/enemy_abilities/`) use the same `Ability` base class but are not covered here.

---

## How abilities work

- **Active** abilities are used as a combat action and then go on cooldown.
- **Passive** abilities (`IsPassive = true`) are always on and cannot be used manually.
- Every ability's effect grows in a straight line from its level 1 value to its max-level value (`GetScaledValue(min, max)` in `ability.cs`). **Level 1 is about 1/3 of the max.**
- **Rarity sets the level cap:** Common 10, Uncommon 20, Rare 30, Legendary 40. A Common is strong early and stops growing; a Legendary keeps growing all game.
- **Rank names** (`Ability.RankName`, by share of the cap): Novice (below 1/4), Adept (from 1/4), Expert (from 1/2), Master (from 3/4), Grandmaster (at the cap).
- **Cooldowns** shorten by 1 turn from 1/4 of the cap and by 2 from 3/4 (never below 1).

### Levelling (ability XP)

- **Every level costs 30 XP**, at every level and every rarity (`LevelingSystem.AbilityXPPerLevel`). About 2 fights a level.
- **An active use earns 10 XP** (`LevelingSystem.ActiveUseXP`), the same every time.
- **A passive earns its own XP (`TriggerXP`) every time its trigger comes up**, whether or not it works - see the tables.
- XP left over after a level is kept; XP past the cap is lost.
- **Companions:** after a win, a downed or benched companion's abilities get half of what the player's ability earned that fight (`Ability.ExperienceThisFight`).
- The numbers were checked with `tools/xp_estimate.py`.

---

## Active abilities

All target the player only, except Gambler's Strike (one enemy). Buffs last 3 turns and don't stack with themselves.

| Ability | Rarity / cap | Cooldown | Effect | Level 1 | Max level |
|---|---|---|---|---|---|
| Attack Boost | Common / 10 | 5 turns | More attack damage for 3 turns | +15% | +50% |
| Defense Boost | Common / 10 | 5 turns | Less damage taken for 3 turns (inside the 75% cap) | 12% | 35% |
| Critical Strike | Uncommon / 20 | 4 turns | More crit chance for 3 turns | +10% | +30% |
| Heal | Common / 10 | 4 turns | Restores a share of max HP (through `Player.Heal` - Hellfire blocks it) | 10% | 30% |
| Gambler's Strike | Uncommon / 20 | 3 turns | A normal attack times a rolled 0x / 0.5x / 1x / 1.5x / 2x / 3x | about 1.1x on average | about 1.6x |

### Side bonuses (always on while it's the chosen ability)

| Ability | Bonus | Level 1 | Max level |
|---|---|---|---|
| Attack Boost | Damage | +2% | +5% |
| Critical Strike | Hit chance | +1 | +4 |
| Heal | Healing received (`Player.Heal`) | +5% | +15% |
| Defense Boost | Healing received (`Player.Heal`) | +3% | +8% |

---

## Passive abilities

| Ability | Rarity / cap | Affects | Effect | Level 1 | Max level | XP per trigger |
|---|---|---|---|---|---|---|
| Evasion | Rare / 30 | Player | Chance to take no damage from a hit. Not while defending | 7% | 20% | 8 - each time the player is attacked |
| Iron Will | Rare / 30 | Player | Chance at the end of each round to remove every negative effect | 10% | 30% | 15 - each round with a negative effect |
| Executioner | Legendary / 40 | Player | More crit chance, and crits deal more (replaces the normal 1.5x) | +3% crit, 1.8x | +10% crit, 2.5x | 4 - each player attack |
| Precision Training | Rare / 30 | Whole party | More hit chance (x base) | +3% | +10% | 1 - each party attack |
| Rallying Cry | Rare / 30 | Whole party | More damage | +5% | +15% | 1 - each party attack |
| Swift Tactics | Rare / 30 | Whole party | More speed | +5% | +15% | 1 - each party turn |
| Second Chance | Common / 10 | Player | A missed attack may be rolled again, once | 15% | 40% | 19 - each missed player attack |
| Lifesteal | Rare / 30 | Player | Heals a share of the damage dealt (at least 1; Hellfire blocks it) | 7% | 20% | 5 - each player hit that lands |
| Riposte | Uncommon / 20 | Player | Hit while defending: chance to counter with a normal attack (not a turn) | 25% | 60% | 30 - each hit taken while defending |
| Bulwark | Legendary / 40 | Whole party | Less damage taken (with armor, Defend and Defense Boost - capped at 75% in all) | 8% | 25% | 2 - each hit on the party |

---

## Weapon masteries

Four passive abilities, one per weapon family (merged from 9 single-weapon masteries on 2026-12-01). All are Rare (cap 30). The bonuses only apply while the player wields a weapon of the family. XP: 4 per player attack with one of the family's weapons.

| Family | Weapons |
|---|---|
| Blades | Sword, dagger |
| Heavy | Axe, mace, spear |
| Ranged | Bow, crossbow |
| Arcane | Staff, wand - **back 2026-12-14 (Phase 6 step 3), reworked:** no attack bonuses; it multiplies the held staff's or wand's spell bonus, x1.0 at level 1 up to x2.0 at max, and earns XP from spells cast with one |

| Bonus | Level 1 | Max level |
|---|---|---|
| Hit chance (x base) | +3% | +10% |
| Attack damage | +7% | +20% |
| Critical hit chance | +2% | +6% |

Code: `game_logic/abilities/weapon_masteries/`, applied in `game_logic/combat/damage_calculator.cs`. Old saves holding a single-weapon mastery load as its family's.

---

## Not in the MVP

**Leadership** (Rare, passive) - adds companion slots to the party as it levels. It is out of scope for the MVP and has been disabled, not deleted: it is commented out of both lists in `player.cs`, while `leadership_ability.cs` and the party-size check in `party_manager.cs` are still in place. Party size is fixed at 4 (player plus 3 companions) for the MVP.
