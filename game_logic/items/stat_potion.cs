using GameLogic.Magic;

namespace GameLogic.Items
{
    /// <summary>
    /// A permanent stat potion made out to one character (Magic.StatPotions). Only that character
    /// can drink it (my default - the fee and the cap are worked out for them). Never stocked or
    /// dropped; the magic component seller crafts it. Doesn't stack, can't be sold.
    /// </summary>
    public class StatPotion : Item
    {
        public PotionStat Stat { get; }

        /// <summary>The character it's for: "Player" or a companion's class name (StatPotions.GetCharacterKey).</summary>
        public string ForCharacter { get; }

        /// <summary>That character's name, for the item's text.</summary>
        public string ForCharacterName { get; }

        public StatPotion(PotionStat stat, string forCharacter, string forCharacterName)
            : base(StatPotions.Get(stat).Name, $"{StatPotions.Get(stat).BoostText}, for good. Made for {forCharacterName}.",
                  ItemRarity.Rare, ItemCategory.StatPotion, value: 0)
        {
            Stat = stat;
            ForCharacter = forCharacter;
            ForCharacterName = forCharacterName;
            IsSellable = false;
            IsStackable = false;
            MaxStackSize = 1;
        }

        public override string GetDisplayName() => $"{base.GetDisplayName()} ({ForCharacterName})";

        public override string GetInfo()
        {
            var definition = StatPotions.Get(Stat);
            return $"{GetDisplayName()}\n" +
                   $"{definition.BoostText}, for good. Only {ForCharacterName} can drink it.\n";
        }

        /// <summary>Stat potions are drunk through GameManager.DrinkStatPotion (it finds the character).</summary>
        public override void ModifyStat(Entities.Player.Player player) { }
    }
}
