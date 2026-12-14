# Ability rescale

**Status: final, approved 2026-12-04** (drafted the same day; Bulwark set to 8% → 25%). Built with Phase 5 (`to_do_list.md` section 1, "Rescale every ability"). All numbers are placeholders, to retune after playtesting.

**The rules it follows**
- **Level 1 is about 1/3 of the max** (decided 2026-11-19). Values grow evenly from level 1 to the ability's cap.
- **Caps by rarity:** Common 10, Uncommon 20, Rare 30, Legendary 40.
- **Executioner starts with a small bonus**, not a penalty (decided 2026-11-19).
- **Cooldowns:** -1 turn from 1/4 of the cap, -2 from 3/4 (confirmed 2026-11-19), never below 1. Unchanged.
- **Party-wide** (Rallying Cry, Swift Tactics, Precision Training, Bulwark) hit up to 4 people at once, all fight long, so their maxes are much lower than a 3-turn self buff's.

**When each rarity is maxed** (about 2 fights an ability level - Phase 5 step 4): a Common ability caps after about 20 fights (around boss #3), Uncommon about 40 (boss #5), Rare about 60 (boss #7), Legendary about 80 (the end). So a Common is strong early and stops growing; a Legendary starts at 1/3 and keeps growing all game.

---

## Actives (self, 3 turns unless noted)

| Ability | Rarity / cap | Cooldown | Today (lv 1 → max) | Proposed (lv 1 → max) | Why |
|---|---|---|---|---|---|
| **Attack Boost** | Common / 10 | 5 | +1% → +70% damage | **+15% → +50%** | The example in `done.md` (2026-11-19). |
| **Defense Boost** | Common / 10 | 5 | 1% → 60% less damage | **12% → 35%** | Stacks with Defend (50%) and armor under the 75% cap, so 60% would hit the cap on its own. |
| **Critical Strike** | Uncommon / 20 | 4 | +1% → +50% crit | **+10% → +30%** | +50% on top of a weapon's crit made most hits crits. |
| **Heal** | Common / 10 | 4 | 10-20 → 100-150 HP | **10% → 30% of max HP** | Flat HP stops mattering as max HP grows to about 600; a share keeps up. The sweets are 20-100%, the Heal stays below them. |
| **Gambler's Strike** (new) | Uncommon / 20 | 3 | - | **0x / 0.5x / 1x / 1.5x / 2x / 3x damage, about 1.1x average → about 1.6x** | As designed 2026-11-19 (levels shift the odds to the top end). |

## Passives

| Ability | Rarity / cap | Today (lv 1 → max) | Proposed (lv 1 → max) | Why |
|---|---|---|---|---|
| **Evasion** | Rare / 30 | 1% → 60% dodge | **7% → 20%** | A dodge takes no damage at all; 60% would make the player close to untouchable. |
| **Iron Will** | Rare / 30 | 1% → 25% cleanse a round | **10% → 30%** | Only the start was too low. |
| **Executioner** | Legendary / 40 | crit -10% → +10%; crits 1.1x → 3.0x | **crit +3% → +10%; crits 1.8x → 2.5x** | Starts with a bonus (decided); the normal crit is 1.5x, so 3.0x was double. |
| **Weapon masteries** (4 families) | Rare / 30 | +1% → +40% hit, +1% → +70% damage, +1% → +25% crit | **+3% → +10% hit, +7% → +20% damage, +2% → +6% crit** | Always on, with any weapon of the family - today's max was stronger than Attack Boost's. |
| **Precision Training** (party-wide) | Rare / 30 | +1% → +30% hit chance (x base) | **+3% → +10%** | Now everyone in the party. |
| **Rallying Cry** (party-wide) | Rare / 30 | +5% → +90% damage | **+5% → +15%** | Party-wide all fight: +15% on 4 people is about +60% of one person's damage. |
| **Swift Tactics** (party-wide) | Rare / 30 | +2% → +50% speed | **+5% → +15%** | +50% speed was close to an extra turn every round for everyone. |
| **Second Chance** (new) | Common / 10 | - | **15% → 40%** chance to reroll a miss | As designed 2026-11-19. |
| **Lifesteal** (new) | Rare / 30 | - | **7% → 20%** of damage dealt healed | Designed 5% → 20%; 7% keeps the 1/3 rule. Heals through `Entity.Heal`, so Hellfire blocks it. |
| **Riposte** (new) | Uncommon / 20 | - | **25% → 60%** chance to counter when hit while defending | As designed 2026-11-19. |
| **Bulwark** (new, party-wide) | Legendary / 40 | - | **8% → 25%** less damage for the party | Designed 10% → 60% (the user's idea); **8% → 25% decided 2026-12-04** - party-wide all fight, plus Defend, 60% would sit at the 75% cap most of the time. |

New abilities' XP per trigger (from `tools/xp_estimate.py`, about 2 fights a level): Gambler's Strike 10 per use, Second Chance 19 per missed player attack, Lifesteal 5 per player hit that lands, Riposte 30 per hit taken while defending, Bulwark 2 per hit on the party.

## The small always-on side bonuses

Four actives also give a small bonus all the time, by level (`DamageCalculator`). With the old level-100 caps they were tiny; at caps of 10-20 they are almost nothing.

| Ability | Today | Proposed (lv 1 → max) |
|---|---|---|
| Attack Boost | +0.1% damage a level (+1% at 10) | **+2% → +5% damage** |
| Critical Strike | +0.05% damage a level; +1 hit per 10 levels | **+1 → +4 hit chance** (the damage part goes) |
| Heal | +0.2% healing received a level - never applied | **+5% → +15% healing received**, through `Entity.Heal` (the to-do in section 1, Code cleanup) |
| Defense Boost | +0.1% healing received a level - never applied | **+3% → +8% healing received**, through `Entity.Heal` |

## Rank names

The old rank names (Novice ≤3, Apprentice ≤6, Adept ≤10, Expert ≤15, Master ≤19, Legendary 20+) were deleted with the unused `LevelingSystem` helpers - nothing showed them. Proposed: by share of the cap, so every rarity gets every rank - **Novice** (below 1/4), **Adept** (from 1/4), **Expert** (from 1/2), **Master** (from 3/4), **Grandmaster** (at the cap). For the ability screen only.

## Not in this table

- **Companions' abilities** (Divine Light, Risk's armor, Fiery's and the others') scale with the companion's level, not the ability's - their ability level only shortens the cooldown. They're reworked with each companion (Phase 7).
- **Leadership** stays dormant (post-MVP).
- **Arcane Mastery** came back reworked with magic (2026-12-14, Phase 6 step 3): no accuracy, damage or crit bonus - it multiplies the held staff's or wand's spell bonus, x1.0 at level 1 up to x2.0 at max (`WeaponMasteryAbility.MinFocusMultiplier`/`MaxFocusMultiplier`). Same XP rate, earned per spell cast holding a staff or wand.
