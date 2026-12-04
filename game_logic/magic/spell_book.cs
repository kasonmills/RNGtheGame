using System;
using System.Collections.Generic;
using System.Linq;

namespace GameLogic.Magic
{
    /// <summary>
    /// A caster's spells: the ones they know, and the cooldowns running this fight. The player
    /// learns spells from scrolls (Phase 6 step 4); Fiery starts with her own set and Fluke knows
    /// the luck spells (Phase 7). Known spells are saved; cooldowns only last the fight. Like
    /// abilities, a cooldown counts down at the end of the caster's own turns - only one that was
    /// running when the turn started (so a 2-turn cooldown blocks the next 2 turns).
    /// </summary>
    public sealed class SpellBook
    {
        private readonly List<SpellId> _known = new();
        private readonly Dictionary<SpellId, int> _cooldowns = new();
        private readonly HashSet<SpellId> _coolingAtTurnStart = new();

        /// <summary>The spells known, in the order they were learned.</summary>
        public IReadOnlyList<SpellId> Known => _known;

        public bool Knows(SpellId spell) => _known.Contains(spell);

        /// <summary>Learn a spell. False if it was already known.</summary>
        public bool Learn(SpellId spell)
        {
            if (Knows(spell)) return false;
            _known.Add(spell);
            return true;
        }

        public void Forget(SpellId spell)
        {
            _known.Remove(spell);
            _cooldowns.Remove(spell);
        }

        // ----- Cooldowns -----

        public int GetCooldown(SpellId spell) => _cooldowns.TryGetValue(spell, out int left) ? left : 0;

        public bool IsOnCooldown(SpellId spell) => GetCooldown(spell) > 0;

        /// <summary>Cast: start the spell's cooldown (if it has one).</summary>
        public void StartCooldown(SpellId spell)
        {
            int cooldown = Spells.Get(spell).Cooldown;
            if (cooldown > 0) _cooldowns[spell] = cooldown;
        }

        /// <summary>The caster's turn starts - remember which cooldowns are running.</summary>
        public void MarkTurnStart()
        {
            _coolingAtTurnStart.Clear();
            foreach (var pair in _cooldowns.Where(pair => pair.Value > 0))
            {
                _coolingAtTurnStart.Add(pair.Key);
            }
        }

        /// <summary>The caster's turn ends - those cooldowns count down by one.</summary>
        public void TickAtTurnEnd()
        {
            foreach (var spell in _coolingAtTurnStart)
            {
                if (_cooldowns.TryGetValue(spell, out int left) && left > 0)
                {
                    _cooldowns[spell] = left - 1;
                }
            }
            _coolingAtTurnStart.Clear();
        }

        /// <summary>A fight starts or ends - no cooldowns carry over.</summary>
        public void ResetCooldowns()
        {
            _cooldowns.Clear();
            _coolingAtTurnStart.Clear();
        }

        // ----- Saving -----

        public List<string> ToSave() => _known.Select(spell => spell.ToString()).ToList();

        public void Restore(IEnumerable<string> saved)
        {
            _known.Clear();
            ResetCooldowns();
            if (saved == null) return;
            foreach (var name in saved)
            {
                var id = Spells.FindByName(name);
                if (id.HasValue) Learn(id.Value);
            }
        }
    }
}
