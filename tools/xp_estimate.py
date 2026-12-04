"""
XP estimate - checks XP numbers before they go into the code (to_do_list.md, "XP, levels and
abilities"; build order Phase 5, step 1).

Run:  python tools/xp_estimate.py
Plain Python, no packages. Works on averages (expected values), not random runs, so the same
numbers always give the same answer.

What it checks
1. The player/companion curve: the XP to go from level L to L+1 is CURVE_PER_LEVEL * L. It
   searches for the CURVE_PER_LEVEL that best fits the per-boss level targets (done.md, "The
   per-boss level target") on Hard, the 1x baseline (decided 2026-12-04), then shows where the
   other difficulties land with the same curve.
2. Ability XP: a flat cost per level (the same for every rarity), with each ability's XP per
   fight estimated from how often it triggers - target about 2 fights a level.
3. Gear XP: a flat cost per level, from hits landed (weapons) and hits taken (armor) - target
   about 1 gear level per player level for gear used all the time (decided 2026-12-04).

Every number below is a placeholder or an assumption - change it here and run again.
"""

# ----------------------------------------------------------------------------------------------
# Assumptions about a fight (change freely)
# ----------------------------------------------------------------------------------------------
ENEMIES_PER_FIGHT = 2.0      # average regular encounter size (group sizes come with the map)
ENEMY_LEVEL_OFFSET = 0.5     # regular enemies are the player's level -1..+2 today (avg +0.5)
FIGHTS_BETWEEN_BOSSES = 10   # done.md: about 8-12
ROUNDS_PER_FIGHT = 4         # regular fight
ROUNDS_PER_BOSS_FIGHT = 8
PARTY_SIZE = 4               # player + 3 companions
HIT_RATE = 0.8               # share of attacks that land

# ----------------------------------------------------------------------------------------------
# The numbers being tuned (what would go into the code)
# ----------------------------------------------------------------------------------------------
ENEMY_XP_PER_LEVEL = 10      # guaranteed base XP per enemy = this x enemy level
BOSS_XP_MULTIPLIER = 6       # a boss pays this many regular enemies of its level

# Random tier (decided 2026-11-19): most fights +0-10%, 1 in 5 +25%, 1 in 20 +50%
TIERS = [(0.75, 0.05), (0.20, 0.25), (0.05, 0.50)]   # (chance, average bonus)
TIER_AVERAGE = sum(chance * bonus for chance, bonus in TIERS)

# LevelingSystem.GetDifficultyMultiplier. Difficult/Unfair lowered from 1.3/1.6 (decided 2026-12-04)
# so they reach the final boss around 37-39 instead of capping at 40 early.
DIFFICULTY_XP = {"Normal": 0.8, "Hard": 1.0, "Difficult": 1.1, "Unfair": 1.15}

MAX_LEVEL = 40

# Bosses: (name, party level target, boss level). Boss level = party target + 5 (Skarn fixed at
# 2). The final boss target is 35-38; the middle (36.5) is used for the fit.
BOSSES = [
    ("#1 Skarn", 1, 2),
    ("#2 Librarian-Monk", 5, None),
    ("#3 Centipede", 10, None),
    ("#4/5 Cyclops Brothers", 15, None),
    ("#6 Demon Prince", 20, None),
    ("#7 Slime Dragon", 25, None),
    ("#8 Captain", 30, None),
    ("#9 Final boss", 36.5, None),
]

# ----------------------------------------------------------------------------------------------
# 1. The player curve
# ----------------------------------------------------------------------------------------------

def xp_to_next(level, per_level):
    return per_level * level


def enemy_xp(level):
    return ENEMY_XP_PER_LEVEL * level


def fight_xp(player_level, difficulty_mult):
    enemy_level = max(1.0, player_level + ENEMY_LEVEL_OFFSET)
    return ENEMIES_PER_FIGHT * enemy_xp(enemy_level) * (1 + TIER_AVERAGE) * difficulty_mult


def boss_xp(boss_level, difficulty_mult):
    return BOSS_XP_MULTIPLIER * enemy_xp(boss_level) * (1 + TIER_AVERAGE) * difficulty_mult


class Progress:
    """A level with a fractional part, so the averages add up smoothly."""

    def __init__(self, per_level):
        self.per_level = per_level
        self.level = 1
        self.xp = 0.0

    @property
    def exact(self):
        if self.level >= MAX_LEVEL:
            return float(MAX_LEVEL)
        return self.level + self.xp / xp_to_next(self.level, self.per_level)

    def add(self, amount):
        self.xp += amount
        while self.level < MAX_LEVEL and self.xp >= xp_to_next(self.level, self.per_level):
            self.xp -= xp_to_next(self.level, self.per_level)
            self.level += 1
        if self.level >= MAX_LEVEL:
            self.xp = 0.0  # XP past the cap is lost


def play_through(per_level, difficulty_mult):
    """Party level when each boss is reached: Skarn, then N fights before each later boss."""
    p = Progress(per_level)
    reached = []
    for index, (name, target, boss_level) in enumerate(BOSSES):
        if index > 0:
            for _ in range(FIGHTS_BETWEEN_BOSSES):
                p.add(fight_xp(p.exact, difficulty_mult))
        reached.append(p.exact)
        level_of_boss = boss_level if boss_level is not None else p.exact + 5
        p.add(boss_xp(level_of_boss, difficulty_mult))
    return reached


def fit_curve():
    """The CURVE_PER_LEVEL whose Hard play-through is closest to the targets (least squares)."""
    best = None
    for tenths in range(50, 5000):
        per_level = tenths / 10
        reached = play_through(per_level, 1.0)
        error = sum((r - target) ** 2 for r, (_, target, _) in zip(reached, BOSSES))
        if best is None or error < best[1]:
            best = (per_level, error)
    return best[0]


# ----------------------------------------------------------------------------------------------
# 2. Ability XP - triggers per regular fight (estimates)
# ----------------------------------------------------------------------------------------------
PLAYER_ATTACKS = ROUNDS_PER_FIGHT
PARTY_ATTACKS = ROUNDS_PER_FIGHT * PARTY_SIZE
ENEMY_ATTACKS = ROUNDS_PER_FIGHT * ENEMIES_PER_FIGHT
ATTACKS_ON_PLAYER = ENEMY_ATTACKS / PARTY_SIZE

ACTIVE_USES_PER_FIGHT = 1.5   # an active with a few turns' cooldown, used when it's ready
PASSIVE_TRIGGER_XP = 2        # done.md example: passive trigger 2, active use 10 (5x)
ACTIVE_USE_XP = PASSIVE_TRIGGER_XP * 5

# (ability, kind, triggers per fight, what counts as a trigger)
ABILITIES = [
    ("Attack Boost", "active", ACTIVE_USES_PER_FIGHT, "use"),
    ("Defense Boost", "active", ACTIVE_USES_PER_FIGHT, "use"),
    ("Critical Strike", "active", ACTIVE_USES_PER_FIGHT, "use"),
    ("Healing", "active", ACTIVE_USES_PER_FIGHT, "use"),
    ("Gambler's Strike", "active", ACTIVE_USES_PER_FIGHT, "use"),
    ("Evasion", "passive", ATTACKS_ON_PLAYER, "the player is attacked"),
    ("Iron Will", "passive", 1.0, "a round with a debuff"),
    ("Executioner", "passive", PLAYER_ATTACKS, "a player attack"),
    ("Weapon masteries", "passive", PLAYER_ATTACKS, "an attack with the family's weapon"),
    ("Precision Training", "passive", PARTY_ATTACKS, "a party attack (party-wide)"),
    ("Rallying Cry", "passive", PARTY_ATTACKS, "a party attack (party-wide)"),
    ("Swift Tactics", "passive", PARTY_ATTACKS, "a party turn (party-wide)"),
    ("Second Chance", "passive", PLAYER_ATTACKS * (1 - HIT_RATE), "a missed player attack"),
    ("Lifesteal", "passive", PLAYER_ATTACKS * HIT_RATE, "a player hit that lands"),
    ("Riposte", "passive", 0.5, "hit while defending"),
    ("Bulwark", "passive", ENEMY_ATTACKS * HIT_RATE, "a hit on the party (party-wide)"),
]

ABILITY_FIGHTS_PER_LEVEL = 2.0

# ----------------------------------------------------------------------------------------------
# 3. Gear XP
# ----------------------------------------------------------------------------------------------
GEAR_XP_PER_HIT = 5
HITS_LANDED_PER_FIGHT = PLAYER_ATTACKS * HIT_RATE
HITS_TAKEN_PER_FIGHT = ATTACKS_ON_PLAYER * HIT_RATE


def main():
    per_level = fit_curve()
    print("=" * 78)
    print("1. PLAYER AND COMPANION CURVE (paced for Hard)")
    print("=" * 78)
    print(f"Assumed: {ENEMIES_PER_FIGHT:g} enemies a fight, {FIGHTS_BETWEEN_BOSSES} fights between bosses, "
          f"enemy XP {ENEMY_XP_PER_LEVEL} x level, boss = {BOSS_XP_MULTIPLIER} enemies of its level,")
    print(f"random tier adds {TIER_AVERAGE:.1%} on average.")
    print(f"Best fit: XP from level L to L+1 = {per_level:g} x L "
          f"(total to {MAX_LEVEL}: {per_level * sum(range(1, MAX_LEVEL)):,.0f} XP)\n")

    results = {name: play_through(per_level, mult) for name, mult in DIFFICULTY_XP.items()}
    header = f"{'Boss':<24}{'Target':>8}" + "".join(f"{d:>11}" for d in DIFFICULTY_XP)
    print(header)
    for i, (name, target, _) in enumerate(BOSSES):
        shown_target = "35-38" if name.startswith("#9") else f"{target:g}"
        row = f"{name:<24}{shown_target:>8}" + "".join(f"{results[d][i]:>11.1f}" for d in DIFFICULTY_XP)
        print(row)

    print("\nFights per level on Hard (enemies at the player's level):")
    for level in (1, 5, 10, 20, 30, 39):
        print(f"  level {level:>2}: {xp_to_next(level, per_level) / fight_xp(level, 1.0):.2f} fights "
              f"({xp_to_next(level, per_level):,.0f} XP needed, a fight pays {fight_xp(level, 1.0):,.0f})")

    print()
    print("=" * 78)
    print(f"2. ABILITY XP (flat cost per level, target {ABILITY_FIGHTS_PER_LEVEL:g} fights a level)")
    print("=" * 78)
    active_per_fight = ACTIVE_USES_PER_FIGHT * ACTIVE_USE_XP
    cost = active_per_fight * ABILITY_FIGHTS_PER_LEVEL
    print(f"Active use {ACTIVE_USE_XP} XP, passive trigger {PASSIVE_TRIGGER_XP} XP. "
          f"Cost per level set from the actives: {cost:g} XP.\n")
    print(f"{'Ability':<20}{'Triggers/fight':>15}{'XP/fight':>10}{'Fights/lvl':>11}"
          f"{'Trigger XP for 2':>18}   trigger")
    for name, kind, triggers, what in ABILITIES:
        each = ACTIVE_USE_XP if kind == "active" else PASSIVE_TRIGGER_XP
        per_fight = triggers * each
        fights = cost / per_fight if per_fight else float("inf")
        needed = cost / ABILITY_FIGHTS_PER_LEVEL / triggers if triggers else float("inf")
        print(f"{name:<20}{triggers:>15.1f}{per_fight:>10.1f}{fights:>11.1f}{needed:>18.1f}   {what}")
    print("\n'Trigger XP for 2' = the XP per trigger that would make that ability take 2 fights a level.")

    print()
    print("=" * 78)
    print("3. GEAR XP (target: about 1 gear level per player level)")
    print("=" * 78)
    fights_per_player_level = xp_to_next(20, per_level) / fight_xp(20, 1.0)
    weapon_cost = HITS_LANDED_PER_FIGHT * GEAR_XP_PER_HIT * fights_per_player_level
    armor_cost = HITS_TAKEN_PER_FIGHT * GEAR_XP_PER_HIT * fights_per_player_level
    print(f"About {fights_per_player_level:.2f} fights per player level; {GEAR_XP_PER_HIT} XP per hit.")
    print(f"Weapon: {HITS_LANDED_PER_FIGHT:.1f} hits landed a fight -> cost per level about {weapon_cost:.0f} XP")
    print(f"Armor:  {HITS_TAKEN_PER_FIGHT:.1f} hits taken a fight -> cost per level about {armor_cost:.0f} XP")
    print(f"(Or one cost for both: give armor {weapon_cost / armor_cost:.1f}x XP per hit taken.)")


if __name__ == "__main__":
    main()
