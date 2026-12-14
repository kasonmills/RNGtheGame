using System;
using System.Collections.Generic;
using System.Linq;
using GameLogic.Items;
using GameLogic.Systems;

namespace GameLogic.Magic
{
    /// <summary>
    /// One town spell NPC's offer (Phase 6 step 4, decided 2026-11-20): up to 3 spells the player
    /// doesn't know yet, and the one the player will get - picked at random, hidden until the
    /// scroll is handed over. The player can read every offered spell's description first.
    /// </summary>
    public sealed class SpellOffer
    {
        public string TeacherId { get; }
        public IReadOnlyList<SpellId> Offered { get; }

        /// <summary>The spell the player gets - one of Offered. Don't show it before the scroll is handed over.</summary>
        public SpellId Pick { get; }

        /// <summary>The scroll has been handed over - this NPC has nothing more to give.</summary>
        public bool Claimed { get; internal set; }

        internal SpellOffer(string teacherId, IReadOnlyList<SpellId> offered, SpellId pick, bool claimed = false)
        {
            TeacherId = teacherId;
            Offered = offered;
            Pick = pick;
            Claimed = claimed;
        }
    }

    /// <summary>
    /// Every spell NPC's offer in this save, kept on the player with the known spells and the
    /// spell costs, and saved with them. An offer is rolled the first time it's asked for and then
    /// never changes, so reloading can't re-roll it (decided 2026-11-20). Spells not picked stay
    /// unknown, so a later NPC can offer them again.
    /// </summary>
    public sealed class SpellOffers
    {
        /// <summary>The most spells one NPC offers. Fewer when fewer are left to learn.</summary>
        public const int OfferSize = 3;

        /// <summary>A bought scroll: 100 gold, plus 100 for each spell the player already knows (placeholders, decided 2026-11-20).</summary>
        public const int ScrollBasePrice = 100;
        public const int ScrollPricePerKnownSpell = 100;

        private readonly Dictionary<string, SpellOffer> _offers = new();

        /// <summary>
        /// The spells that come on scrolls: every spell but Mage Blast (the player gets that one
        /// when the magic component seller is unlocked).
        /// </summary>
        public static IEnumerable<SpellId> ScrollSpells => Spells.All.Select(spell => spell.Id).Where(id => id != SpellId.MageBlast);

        /// <summary>
        /// What a bought scroll costs this player now: the base price plus the per-spell amount
        /// for each scroll spell they know (Mage Blast doesn't count).
        /// </summary>
        public static int GetScrollPrice(Entities.Player.Player player)
        {
            int known = player.Spells.Known.Count(id => id != SpellId.MageBlast);
            return ScrollBasePrice + ScrollPricePerKnownSpell * known;
        }

        /// <summary>
        /// The scroll spells this player could still be offered: not known, and not already in
        /// the bag as an unread scroll.
        /// </summary>
        public static List<SpellId> GetLearnableSpells(Entities.Player.Player player)
        {
            var carried = player.Inventory.Items.OfType<SpellScroll>().Select(scroll => scroll.Spell).ToHashSet();
            return ScrollSpells.Where(id => !player.Spells.Knows(id) && !carried.Contains(id)).ToList();
        }

        /// <summary>This NPC's offer as it stands, or null if it hasn't been rolled yet.</summary>
        public SpellOffer Get(string teacherId)
        {
            return teacherId != null && _offers.TryGetValue(teacherId, out var offer) ? offer : null;
        }

        /// <summary>
        /// This NPC's offer, rolled now if it hasn't been. An offer whose scroll hasn't been handed
        /// over is rolled again if its pick has become known (or is carried as a scroll) some other
        /// way, so there's always a new spell to get (my default). Null when nothing is left to learn
        /// and the NPC has given nothing.
        /// </summary>
        public SpellOffer GetOrRoll(string teacherId, Entities.Player.Player player, RNGManager rng)
        {
            if (string.IsNullOrWhiteSpace(teacherId)) throw new ArgumentException("A spell NPC needs an id.", nameof(teacherId));

            var existing = Get(teacherId);
            if (existing != null && (existing.Claimed || GetLearnableSpells(player).Contains(existing.Pick)))
            {
                return existing;
            }

            var learnable = GetLearnableSpells(player);
            if (learnable.Count == 0)
            {
                _offers.Remove(teacherId);
                return null;
            }

            // Draw up to 3 without repeats, then pick the one the player will get
            var offered = new List<SpellId>();
            while (offered.Count < OfferSize && learnable.Count > 0)
            {
                int index = rng.Roll(0, learnable.Count - 1);
                offered.Add(learnable[index]);
                learnable.RemoveAt(index);
            }
            var pick = offered[rng.Roll(0, offered.Count - 1)];

            var offer = new SpellOffer(teacherId, offered, pick);
            _offers[teacherId] = offer;
            return offer;
        }

        /// <summary>The scroll has been handed over.</summary>
        public void MarkClaimed(string teacherId)
        {
            var offer = Get(teacherId);
            if (offer != null) offer.Claimed = true;
        }

        public void Clear() => _offers.Clear();

        // ----- Saving -----

        public IEnumerable<(string TeacherId, List<string> Offered, string Pick, bool Claimed)> ToSave()
        {
            return _offers.Values.Select(offer => (offer.TeacherId,
                offer.Offered.Select(id => id.ToString()).ToList(), offer.Pick.ToString(), offer.Claimed));
        }

        /// <summary>Load the offers. One with an unknown spell name or no valid pick is dropped (it's rolled again when visited).</summary>
        public void Restore(IEnumerable<(string TeacherId, List<string> Offered, string Pick, bool Claimed)> saved)
        {
            _offers.Clear();
            if (saved == null) return;

            foreach (var entry in saved)
            {
                if (string.IsNullOrWhiteSpace(entry.TeacherId) || entry.Offered == null) continue;

                var offered = entry.Offered.Select(Spells.FindByName).ToList();
                var pick = Spells.FindByName(entry.Pick);
                if (offered.Count == 0 || offered.Any(id => !id.HasValue) || !pick.HasValue) continue;

                var ids = offered.Select(id => id.Value).ToList();
                if (!ids.Contains(pick.Value)) continue;

                _offers[entry.TeacherId] = new SpellOffer(entry.TeacherId, ids, pick.Value, entry.Claimed);
            }
        }
    }
}
