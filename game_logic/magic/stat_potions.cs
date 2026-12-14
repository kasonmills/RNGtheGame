using System;
using System.Collections.Generic;
using System.Linq;
using GameLogic.Entities;
using GameLogic.Items;

namespace GameLogic.Magic
{
    /// <summary>The stat a permanent stat potion raises (spell_list.md, decided 2026-11-20/23).</summary>
    public enum PotionStat
    {
        MaxHealth,  // Vigor Draught
        Speed,      // Swiftness Draught
        Damage,     // Might Draught
        Defense,    // Iron Draught
        Crit,       // Keen Draught
        Accuracy    // Eagle-Eye Draught
    }

    /// <summary>One potion's fixed data: its name, its 4-component recipe, the boost and the cap.</summary>
    public sealed class StatPotionDefinition
    {
        public PotionStat Stat { get; }
        public string Name { get; }
        public IReadOnlyList<SpellComponentType> Recipe { get; }

        /// <summary>What one potion adds: HP, speed points, damage %, defense points, crit % or hit %.</summary>
        public int BoostPerPotion { get; }

        /// <summary>The most potions of this stat one character can drink.</summary>
        public int Cap { get; }

        public string BoostText { get; }

        internal StatPotionDefinition(PotionStat stat, string name, int boost, int cap, string boostText, params SpellComponentType[] recipe)
        {
            Stat = stat;
            Name = name;
            BoostPerPotion = boost;
            Cap = cap;
            BoostText = boostText;
            Recipe = recipe;
        }
    }

    /// <summary>
    /// The permanent stat potions (Phase 6, built 2026-12-14 - spell_list.md). The magic component
    /// seller crafts them: the player brings the 4 components and pays a fee, for one character,
    /// who drinks it for a small permanent boost. Numbers are placeholders (decided 2026-11-23).
    /// </summary>
    public static class StatPotions
    {
        /// <summary>The fee: 100 gold, plus 50 for each potion of that stat the character already has (the 10th costs 550).</summary>
        public const int BaseFee = 100;
        public const int FeePerPotionHad = 50;

        /// <summary>No Eagle-Eye Draught takes a character's hit chance past this (decided 2026-11-23).</summary>
        public const int AccuracyCeiling = 95;

        private static readonly Dictionary<PotionStat, StatPotionDefinition> _all = new[]
        {
            new StatPotionDefinition(PotionStat.MaxHealth, "Vigor Draught", 10, 10, "+10 Max HP",
                SpellComponentType.Haleshroom, SpellComponentType.Honeyberries, SpellComponentType.Melonberries, SpellComponentType.ForestFern),
            new StatPotionDefinition(PotionStat.Speed, "Swiftness Draught", 1, 5, "+1 Speed",
                SpellComponentType.Berylflies, SpellComponentType.Nanaberries, SpellComponentType.Kombuthyme, SpellComponentType.Fish),
            new StatPotionDefinition(PotionStat.Damage, "Might Draught", 2, 10, "+2% damage",
                SpellComponentType.Strengthshroom, SpellComponentType.Rubeetles, SpellComponentType.Roseberries, SpellComponentType.Acorns),
            new StatPotionDefinition(PotionStat.Defense, "Iron Draught", 2, 10, "+2 defense",
                SpellComponentType.Shieldshroom, SpellComponentType.Flatshroom, SpellComponentType.LaurelScales, SpellComponentType.Jade),
            new StatPotionDefinition(PotionStat.Crit, "Keen Draught", 1, 10, "+1% crit chance",
                SpellComponentType.Ladybug, SpellComponentType.Crystacricket, SpellComponentType.EmeraldFronds, SpellComponentType.Bamboo),
            new StatPotionDefinition(PotionStat.Accuracy, "Eagle-Eye Draught", 1, 10, "+1% hit chance (never above 95%)",
                SpellComponentType.Sapphider, SpellComponentType.MyrtleNeedles, SpellComponentType.Blueberries, SpellComponentType.Spotshroom),
        }.ToDictionary(potion => potion.Stat);

        public static StatPotionDefinition Get(PotionStat stat) => _all[stat];

        public static IEnumerable<StatPotionDefinition> All => _all.Values;

        /// <summary>
        /// How many of a component a potion takes, by its rarity: one more than a spell - Common
        /// x4, Uncommon x3, Rare x2 - with no difficulty extra (decided 2026-12-04).
        /// </summary>
        public static int GetAmount(SpellComponentType component) => SpellComponent.GetRarity(component) switch
        {
            ItemRarity.Common => 4,
            ItemRarity.Uncommon => 3,
            _ => 2
        };

        /// <summary>The full cost in components: each of the recipe's 4 with its amount.</summary>
        public static IReadOnlyDictionary<SpellComponentType, int> GetCost(PotionStat stat)
        {
            return Get(stat).Recipe.ToDictionary(component => component, GetAmount);
        }

        /// <summary>
        /// The key a potion is made out to and a character's record is saved under: "Player" for
        /// the player, the companion's class name otherwise (the same name the save uses).
        /// </summary>
        public static string GetCharacterKey(Entity character) =>
            character is Entities.Player.Player ? "Player" : character.GetType().Name;

        /// <summary>
        /// Potions of this stat the character has: drunk, plus made out to them and still in the bag
        /// (so the fee and the cap count a potion that hasn't been drunk yet - my default).
        /// </summary>
        public static int CountHad(Entity character, PotionStat stat, Entities.Player.Player player)
        {
            string key = GetCharacterKey(character);
            int carried = player.Inventory.Items.OfType<StatPotion>().Count(p => p.Stat == stat && p.ForCharacter == key);
            return character.PotionsDrunk.GetCount(stat) + carried;
        }

        /// <summary>The fee to make this potion for this character now.</summary>
        public static int GetFee(Entity character, PotionStat stat, Entities.Player.Player player)
        {
            return BaseFee + FeePerPotionHad * CountHad(character, stat, player);
        }

        /// <summary>What's missing from the pouch for this potion, as "3 Fish" lines (empty when nothing is).</summary>
        public static List<string> GetMissingComponents(PotionStat stat, Entities.Player.Player player)
        {
            return GetCost(stat)
                .Where(pair => player.Inventory.Pouch.GetCount(pair.Key) < pair.Value)
                .Select(pair => $"{pair.Value - player.Inventory.Pouch.GetCount(pair.Key)} {SpellComponent.GetName(pair.Key)}")
                .ToList();
        }

        /// <summary>
        /// Craft a potion made out to one character: refused if they've reached the cap, the
        /// player can't pay the fee, a component is missing or the bag is full - all or nothing.
        /// The message is for a pop-up.
        /// </summary>
        public static bool TryCraft(Entities.Player.Player player, Entity character, PotionStat stat, out StatPotion potion, out int feePaid, out string message)
        {
            potion = null;
            feePaid = 0;
            var definition = Get(stat);

            if (CountHad(character, stat, player) >= definition.Cap)
            {
                message = $"{character.Name} has reached the cap for the {definition.Name} ({definition.Cap}).";
                return false;
            }

            int fee = GetFee(character, stat, player);
            if (player.Gold < fee)
            {
                message = $"The {definition.Name} costs {fee} gold to make - you have {player.Gold}.";
                return false;
            }

            var missing = GetMissingComponents(stat, player);
            if (missing.Count > 0)
            {
                message = $"Missing for the {definition.Name}: {string.Join(", ", missing)}.";
                return false;
            }

            var newPotion = new StatPotion(stat, GetCharacterKey(character), character.Name);
            if (!player.Inventory.AddItem(newPotion))
            {
                message = "Your bag is full - make room for the potion first.";
                return false;
            }

            foreach (var pair in GetCost(stat))
            {
                player.Inventory.Pouch.Remove(pair.Key, pair.Value);
            }
            player.SpendGold(fee);

            potion = newPotion;
            feePaid = fee;
            message = $"The {definition.Name} for {character.Name} is ready ({fee} gold).";
            return true;
        }

        /// <summary>
        /// Drink a potion from the bag: only the character it was made for can, and not past the
        /// cap. The boost is permanent (Max HP straight onto max health and health; the rest through
        /// the character's StatPotionRecord). The message is for a pop-up.
        /// </summary>
        public static bool TryDrink(Entities.Player.Player player, StatPotion potion, Entity character, out string message)
        {
            if (potion == null || !player.Inventory.Items.Contains(potion))
            {
                message = "That potion isn't in your bag.";
                return false;
            }

            var definition = Get(potion.Stat);
            if (character == null || GetCharacterKey(character) != potion.ForCharacter)
            {
                message = $"This {definition.Name} was made for {potion.ForCharacterName}.";
                return false;
            }

            if (character.PotionsDrunk.GetCount(potion.Stat) >= definition.Cap)
            {
                message = $"{character.Name} has reached the cap for the {definition.Name} ({definition.Cap}).";
                return false;
            }

            player.Inventory.RemoveItem(potion);
            character.PotionsDrunk.Add(potion.Stat);
            if (potion.Stat == PotionStat.MaxHealth)
            {
                character.MaxHealth += definition.BoostPerPotion;
                character.Health += definition.BoostPerPotion;
            }

            message = $"{character.Name} drinks the {definition.Name}: {definition.BoostText} for good.";
            return true;
        }
    }

    /// <summary>
    /// The stat potions one character has drunk, and the permanent bonuses they give (on top of
    /// gear). Max HP is added to the character's max health when drunk, so it isn't read from
    /// here. Saved per character; it stays with them (a companion who leaves takes it along).
    /// </summary>
    public sealed class StatPotionRecord
    {
        private readonly Dictionary<PotionStat, int> _drunk = new();

        public int GetCount(PotionStat stat) => _drunk.TryGetValue(stat, out int count) ? count : 0;

        internal void Add(PotionStat stat) => _drunk[stat] = GetCount(stat) + 1;

        public int SpeedBonus => GetCount(PotionStat.Speed) * StatPotions.Get(PotionStat.Speed).BoostPerPotion;
        public int DamagePercent => GetCount(PotionStat.Damage) * StatPotions.Get(PotionStat.Damage).BoostPerPotion;
        public int DefenseBonus => GetCount(PotionStat.Defense) * StatPotions.Get(PotionStat.Defense).BoostPerPotion;
        public int CritBonus => GetCount(PotionStat.Crit) * StatPotions.Get(PotionStat.Crit).BoostPerPotion;
        public int AccuracyBonus => GetCount(PotionStat.Accuracy) * StatPotions.Get(PotionStat.Accuracy).BoostPerPotion;

        /// <summary>
        /// A hit chance with the Eagle-Eye bonus added - never past 95% because of it (a chance
        /// already above 95 from gear stays as it is).
        /// </summary>
        public int ApplyAccuracy(int hitChance)
        {
            int bonus = AccuracyBonus;
            return bonus <= 0 ? hitChance : Math.Max(hitChance, Math.Min(StatPotions.AccuracyCeiling, hitChance + bonus));
        }

        // ----- Saving -----

        public Dictionary<string, int> ToSave() => _drunk.Where(pair => pair.Value > 0).ToDictionary(pair => pair.Key.ToString(), pair => pair.Value);

        /// <summary>Load the counts (unknown stat names are skipped; each is held to its cap).</summary>
        public void Restore(Dictionary<string, int> saved)
        {
            _drunk.Clear();
            if (saved == null) return;
            foreach (var pair in saved)
            {
                if (Enum.TryParse(pair.Key, out PotionStat stat) && pair.Value > 0)
                {
                    _drunk[stat] = Math.Min(pair.Value, StatPotions.Get(stat).Cap);
                }
            }
        }
    }
}
