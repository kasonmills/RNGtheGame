using GameLogic.Items;
using GameLogic.Magic;
using GameLogic.Systems;

namespace GameLogic.Entities.NPCs
{
    /// <summary>
    /// A town's spell NPC (Phase 6 step 4, decided 2026-11-20): offers up to 3 spells the player
    /// doesn't know yet and hands over a scroll of one of them, picked at random - one scroll per
    /// NPC, ever. The offer lives in the save (Player.SpellOffers, under TeacherId), so the NPC
    /// object itself can be rebuilt by the map each time.
    /// Whether each NPC sells the scroll or gives it is set with the fixed map (to_do_list.md
    /// section 2, "Spell NPCs: sell or give?").
    /// </summary>
    public class SpellTeacher : NPCBase
    {
        /// <summary>Saved with the offer - keep it the same for this NPC in every game.</summary>
        public string TeacherId { get; }

        /// <summary>True: the player pays for the scroll (SpellOffers.GetScrollPrice). False: it's a gift.</summary>
        public bool SellsScroll { get; }

        public SpellTeacher(string teacherId, string name, bool sellsScroll, string greeting = null)
            : base(name, NPCType.Trainer, greeting)
        {
            TeacherId = teacherId;
            SellsScroll = sellsScroll;
        }

        /// <summary>This NPC's offer for this player (rolled the first time). Null when nothing is left to learn.</summary>
        public SpellOffer GetOffer(Player.Player player, RNGManager rng) => player.SpellOffers.GetOrRoll(TeacherId, player, rng);

        /// <summary>What the scroll costs this player now (0 when it's a gift).</summary>
        public int GetPrice(Player.Player player) => SellsScroll ? SpellOffers.GetScrollPrice(player) : 0;

        /// <summary>
        /// Hand over the scroll of the picked spell: paid for when this NPC sells it, and it must fit
        /// in the bag. All or nothing. The message says what happened (or why not) for a pop-up.
        /// </summary>
        public bool TryGiveScroll(Player.Player player, RNGManager rng, out SpellScroll scroll, out int pricePaid, out string message)
        {
            scroll = null;
            pricePaid = 0;

            var offer = GetOffer(player, rng);
            if (offer == null)
            {
                message = $"{Name} has no spell left to teach you.";
                return false;
            }
            if (offer.Claimed)
            {
                message = $"{Name} has already given you a scroll.";
                return false;
            }

            int price = GetPrice(player);
            if (player.Gold < price)
            {
                message = $"The scroll costs {price} gold - you have {player.Gold}.";
                return false;
            }

            var newScroll = new SpellScroll(offer.Pick);
            if (!player.Inventory.AddItem(newScroll))
            {
                message = "Your bag is full - make room for the scroll first.";
                return false;
            }

            player.SpendGold(price);
            player.SpellOffers.MarkClaimed(TeacherId);

            scroll = newScroll;
            pricePaid = price;
            string spellName = Spells.Get(offer.Pick).Name;
            message = price > 0
                ? $"You bought a scroll of {spellName} for {price} gold."
                : $"{Name} gives you a scroll of {spellName}.";
            return true;
        }
    }
}
