using System;
using System.Linq;
using GameLogic.Items;
using GameLogic.Systems;

namespace GameLogic.Entities.NPCs
{
    /// <summary>
    /// The magic component seller (built 2026-12-15, Phase 8 step 2 - decided 2026-11-23/24). Her
    /// shop sells only her components: the bugs and the lucky and unlucky charms (Uncommon, 20
    /// gold before the shop's price layers - SpellComponent.GetAllTypes(MagicComponentSeller)).
    /// One of each is always in stock - buying one puts a fresh one back (my default). She also
    /// crafts the permanent stat potions for a fee (GameManager.CraftStatPotion - her screen
    /// calls it). Locked until her unlock quest is done (GameManager.OpenShop refuses her), and
    /// finishing it teaches the player Mage Blast. Name and text are placeholders.
    /// </summary>
    public class MagicComponentSeller : ShopKeeper
    {
        public MagicComponentSeller(string name, RNGManager rngManager, int shopTier = 1, string greeting = null)
            : base(name, rngManager, shopTier, greeting ?? "Looking for something with a little magic in it?")
        {
            ItemBought += (item, price) =>
            {
                // Always in stock: put a fresh one back on the shelf
                if (item is SpellComponent component)
                {
                    ShopInventory.Add(new SpellComponent(component.Type));
                }
            };
        }

        /// <summary>Her stock: one of each component she sells - nothing else.</summary>
        public override void RestockShop(int playerLevel, Random rng)
        {
            ShopInventory.Clear();
            foreach (var type in SpellComponent.GetAllTypes(ComponentTrader.MagicComponentSeller))
            {
                ShopInventory.Add(new SpellComponent(type));
            }
        }
    }
}
