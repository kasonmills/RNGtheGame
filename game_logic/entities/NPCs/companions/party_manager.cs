using System.Collections.Generic;
using System.Linq;
using GameLogic.Combat;

namespace GameLogic.Entities.NPCs.Companions
{
    /// <summary>
    /// Owns the companion roster and party-capacity rules. Every recruited companion is on
    /// the roster; each one is either in the fighting party (InParty - fights and takes a
    /// party slot) or benched (recruited but sitting out). Benched companions still get
    /// half of each fight's XP (decided 2026-11-02).
    /// </summary>
    public class PartyManager
    {
        /// <summary>
        /// Everyone recruited, fighting or benched. This is the list to pass to
        /// CombatManager.StartCombat - it picks out the fighters itself.
        /// </summary>
        public List<Entity> RecruitedCompanions { get; } = new List<Entity>();

        /// <summary>
        /// Who the story has offered and who was turned down (Phase 7 step 7). Recruiting marks a
        /// companion met; GameManager's offer methods handle declines.
        /// </summary>
        public CompanionRecruitment Recruitment { get; } = new CompanionRecruitment();

        /// <summary>
        /// Companions in the fighting party (appear in combat, max 3)
        /// </summary>
        public List<Entity> FightingCompanions => RecruitedCompanions.Where(IsFighting).ToList();

        /// <summary>
        /// Companions who are recruited but sitting out
        /// </summary>
        public List<Entity> BenchedCompanions => RecruitedCompanions.Where(c => !IsFighting(c)).ToList();

        /// <summary>
        /// Get the maximum party size based on the player's Leadership ability
        /// Base size is 4 (player + 3 companions)
        /// Leadership passive ability can increase this up to 8 at level 100
        /// </summary>
        public int GetMaxPartySize(Player.Player player)
        {
            const int basePartySize = 4;

            if (player == null || player.SelectedAbility == null)
            {
                return basePartySize;
            }

            // Check if player has Leadership passive ability
            if (player.SelectedAbility is Abilities.LeadershipAbility leadership)
            {
                int bonus = leadership.GetPassiveBonusValue();
                return basePartySize + bonus;
            }

            return basePartySize;
        }

        /// <summary>
        /// Check if the fighting party has room for another companion
        /// </summary>
        public bool CanAddCompanion(Player.Player player)
        {
            // FightingCompanions doesn't include the player, so max is (GetMaxPartySize() - 1)
            int maxCompanions = GetMaxPartySize(player) - 1;
            return FightingCompanions.Count < maxCompanions;
        }

        /// <summary>
        /// Recruit a companion onto the roster. A new recruit is raised to the player's
        /// level minus 1 if they start below it (decided 2026-11-02), joins the fighting
        /// party if there is a free slot and is benched otherwise. Returns false only if
        /// the companion is null or already recruited.
        /// </summary>
        public bool RecruitCompanion(Player.Player player, Entity companion, System.Random gearRng = null)
        {
            if (companion == null || RecruitedCompanions.Contains(companion))
            {
                return false;
            }

            // A recruit's max health follows the party's difficulty (the player's multiplier),
            // before the catch-up levels so those gains are scaled too
            companion.ApplyMaxHealthMultiplier(player.MaxHealthMultiplier);

            if (companion is CompanionBase newRecruit)
            {
                newRecruit.RaiseToLevel(player.Level - 1);
            }

            RecruitedCompanions.Add(companion);
            Recruitment.MarkMet(companion.GetType().Name);

            if (CanAddCompanion(player))
            {
                PutInFightingParty(player, companion);
            }
            else if (companion is NPCBase benched)
            {
                benched.LeaveParty();
            }

            if (companion is CompanionBase companionBase)
            {
                // Items a companion brings into the party bag (e.g. Boon's starting bolts) - once only
                if (!companionBase.StartingItemsGiven)
                {
                    // Their own gear comes at their join level, the weapon pre-rolled like a drop
                    // (decided 2026-11-19). Without an RNG (tests) it's left as it is.
                    if (gearRng != null)
                    {
                        companionBase.LevelStartingGear(gearRng);
                    }

                    // Their abilities start at a level that fits the join level (decided 2026-12-15)
                    companionBase.MatchAbilitiesToJoinLevel();

                    foreach (var item in companionBase.GetStartingPartyItems())
                    {
                        player.Inventory.AddItem(item);
                    }
                    companionBase.StartingItemsGiven = true;
                }
            }

            return true;
        }

        /// <summary>
        /// Move a fighting companion to the bench. Their passive bonus stops applying.
        /// TODO-GODOT: call this from the party menu.
        /// </summary>
        public bool MoveToBench(Player.Player player, Entity companion)
        {
            if (!RecruitedCompanions.Contains(companion) || !IsFighting(companion))
            {
                return false;
            }

            if (companion is CompanionBase companionBase)
            {
                companionBase.RemovePassiveBonus(player);
            }

            ((NPCBase)companion).LeaveParty();
            companion.FormationSlot = Formation.NoSlot; // The bench has no slots
            return true;
        }

        /// <summary>
        /// Move a benched companion into the fighting party. Fails if the party is full -
        /// use SwapCompanions() then.
        /// TODO-GODOT: call this from the party menu.
        /// </summary>
        public bool MoveToFighting(Player.Player player, Entity companion)
        {
            if (!RecruitedCompanions.Contains(companion) || IsFighting(companion) || !CanAddCompanion(player))
            {
                return false;
            }

            PutInFightingParty(player, companion);
            return true;
        }

        /// <summary>
        /// Bench one fighting companion and put a benched one in their place.
        /// TODO-GODOT: call this from the party menu.
        /// </summary>
        public bool SwapCompanions(Player.Player player, Entity fighting, Entity benched)
        {
            if (!RecruitedCompanions.Contains(benched) || IsFighting(benched))
            {
                return false;
            }

            // The one coming in takes the slot of the one going out
            int slot = fighting?.FormationSlot ?? Formation.NoSlot;
            if (!(MoveToBench(player, fighting) && MoveToFighting(player, benched)))
            {
                return false;
            }
            if (Formation.IsValidSlot(slot))
            {
                SetFormationSlot(player, benched, slot);
            }
            return true;
        }

        /// <summary>
        /// A companion leaves the party for good - a story moment (Risk, between boss #7 and #8 -
        /// decided 2026-11-19). Their passive bonus comes off if they were fighting, and they leave
        /// the roster and the formation. Gear they're wearing comes back to the bag, except their
        /// signature items (Risk's Royal Guard Mail), which leave with them. Gear that doesn't fit
        /// in the bag is handed back in itemsLeftBehind. False (nothing changed) if they weren't recruited.
        /// </summary>
        public bool LeaveForGood(Player.Player player, Entity companion, out List<Items.Item> itemsLeftBehind)
        {
            itemsLeftBehind = new List<Items.Item>();
            if (companion == null || !RecruitedCompanions.Contains(companion))
            {
                return false;
            }

            if (IsFighting(companion) && companion is CompanionBase fighting)
            {
                fighting.RemovePassiveBonus(player);
            }

            if (companion is NPCBase npc)
            {
                npc.LeaveParty();

                var signature = companion as CompanionBase;
                var worn = new List<Items.Item> { npc.EquippedWeapon, npc.EquippedArmor };
                foreach (var item in worn)
                {
                    if (item == null || (signature != null && signature.IsSignatureItem(item))) continue;

                    if (item == npc.EquippedWeapon) npc.EquippedWeapon = null;
                    if (item == npc.EquippedArmor) npc.EquippedArmor = null;
                    if (!player.Inventory.AddItem(item))
                    {
                        itemsLeftBehind.Add(item);
                    }
                }
            }

            RecruitedCompanions.Remove(companion);
            companion.FormationSlot = Formation.NoSlot;
            FixFormation(player);
            return true;
        }

        // ----- Gear (decided 2026-11-19, built 2026-12-14 - Phase 7 step 2) -----

        /// <summary>
        /// Put a weapon or armor from the bag on the player or a recruited companion. Whatever they
        /// wore in that slot goes back to the bag. Refused for anyone else, for an item not in the
        /// bag, and for Chance before his human form. The swap is allowed for signature items too -
        /// warning (null when there's none) then says it may not be as effective, for a pop-up.
        /// </summary>
        public bool EquipFromBag(Player.Player player, Entity character, Items.Item item, out string message, out string warning)
        {
            warning = null;
            if (!IsPartyMember(player, character))
            {
                message = "Only you and your companions can wear gear.";
                return false;
            }
            if (item is not Items.Weapon && item is not Items.Armor)
            {
                message = $"{item?.Name ?? "That"} isn't a weapon or armor.";
                return false;
            }
            if (!player.Inventory.Items.Contains(item))
            {
                message = $"{item.Name} isn't in your bag.";
                return false;
            }
            if (character is CompanionBase wearer && !wearer.CanWearGear)
            {
                message = $"{character.Name} can't wear gear in this form.";
                return false;
            }

            var old = item is Items.Weapon ? GetWeapon(character) : (Items.Item)GetArmor(character);
            player.Inventory.Items.Remove(item);
            if (item is Items.Weapon weapon) SetWeapon(player, character, weapon);
            else SetArmor(player, character, (Items.Armor)item);
            if (old != null)
            {
                player.Inventory.Items.Add(old); // The new piece's place in the bag is free, so it always fits
            }

            warning = GetSignatureWarning(item, character) ?? GetTakenOffWarning(old, character);
            message = $"{character.Name} equipped {item.Name}.";
            return true;
        }

        /// <summary>
        /// Take the weapon (or the armor) off the player or a recruited companion and put it in the
        /// bag. Refused if the bag is full or the slot is empty. Taking a signature item off its
        /// owner gives the "may not be as effective" warning.
        /// </summary>
        public bool Unequip(Player.Player player, Entity character, bool weaponSlot, out string message, out string warning)
        {
            warning = null;
            if (!IsPartyMember(player, character))
            {
                message = "Only you and your companions wear gear.";
                return false;
            }

            Items.Item worn = weaponSlot ? GetWeapon(character) : GetArmor(character);
            if (worn == null)
            {
                message = $"{character.Name} has nothing to take off there.";
                return false;
            }
            if (!player.Inventory.AddItem(worn))
            {
                message = "Your bag is full.";
                return false;
            }

            if (weaponSlot) SetWeapon(player, character, null);
            else SetArmor(player, character, null);

            warning = GetTakenOffWarning(worn, character);
            message = $"{character.Name} took off {worn.Name}.";
            return true;
        }

        /// <summary>
        /// The "may not be as effective" warning (decided 2026-11-19) when a signature item goes
        /// to someone other than its owner. Null when there's nothing to warn about.
        /// </summary>
        public string GetSignatureWarning(Items.Item item, Entity newHolder)
        {
            var owner = GetSignatureOwner(item);
            if (owner == null || owner == newHolder) return null;
            return $"{item.Name} is {owner.Name}'s own - it may not be as effective for anyone else.";
        }

        /// <summary>The same warning when a signature item comes off its own owner (null otherwise).</summary>
        public string GetTakenOffWarning(Items.Item item, Entity from)
        {
            var owner = GetSignatureOwner(item);
            if (owner == null || owner != from) return null;
            return $"{item.Name} is {owner.Name}'s own - it may not be as effective for anyone else.";
        }

        /// <summary>The recruited companion whose signature item this is, or null.</summary>
        public CompanionBase GetSignatureOwner(Items.Item item) =>
            item == null ? null : RecruitedCompanions.OfType<CompanionBase>().FirstOrDefault(c => c.IsSignatureItem(item));

        private bool IsPartyMember(Player.Player player, Entity character) =>
            character != null && (character == player || RecruitedCompanions.Contains(character));

        private static Items.Weapon GetWeapon(Entity character) => character switch
        {
            Player.Player p => p.EquippedWeapon,
            NPCBase npc => npc.EquippedWeapon,
            _ => null
        };

        private static Items.Armor GetArmor(Entity character) => character switch
        {
            Player.Player p => p.EquippedArmor,
            NPCBase npc => npc.EquippedArmor,
            _ => null
        };

        private static void SetWeapon(Player.Player player, Entity character, Items.Weapon weapon)
        {
            if (character == player)
            {
                if (weapon != null) player.EquipWeapon(weapon); // Raises the equip event (statistics)
                else player.EquippedWeapon = null;
            }
            else if (character is NPCBase npc)
            {
                npc.EquippedWeapon = weapon;
            }
        }

        private static void SetArmor(Player.Player player, Entity character, Items.Armor armor)
        {
            if (character == player)
            {
                if (armor != null) player.EquipArmor(armor);
                else player.EquippedArmor = null;
            }
            else if (character is NPCBase npc)
            {
                npc.EquippedArmor = armor;
            }
        }

        // ----- The formation (decided 2026-11-23 - see GameLogic.Combat.Formation) -----

        /// <summary>The player and the fighting companions - everyone with a formation slot.</summary>
        public List<Entity> GetFormationMembers(Player.Player player)
        {
            var members = new List<Entity>();
            if (player != null) members.Add(player);
            members.AddRange(FightingCompanions);
            return members;
        }

        /// <summary>
        /// Give everyone in the formation a slot of their own: kept if valid and not shared,
        /// otherwise the first free one (ranged users at the back first). Call after loading
        /// (old saves have no slots) - recruiting, benching and swapping keep it tidy themselves.
        /// </summary>
        public void FixFormation(Player.Player player)
        {
            var slots = Formation.Arrange(GetFormationMembers(player), m => m.FormationSlot);
            foreach (var pair in slots)
            {
                pair.Key.FormationSlot = pair.Value;
            }
        }

        /// <summary>
        /// Put the player or a fighting companion in a slot (0-1 front, 2-3 back) - from the
        /// party menu. Whoever was in that slot swaps to the mover's old slot. False (nothing
        /// changed) for a slot that doesn't exist or someone not in the formation.
        /// TODO-GODOT: call this from the party menu's formation view.
        /// </summary>
        public bool SetFormationSlot(Player.Player player, Entity member, int slot)
        {
            var members = GetFormationMembers(player);
            if (member == null || !members.Contains(member) || !Formation.IsValidSlot(slot))
            {
                return false;
            }

            FixFormation(player);
            var occupant = members.FirstOrDefault(m => m != member && m.FormationSlot == slot);
            if (occupant != null)
            {
                occupant.FormationSlot = member.FormationSlot;
            }
            member.FormationSlot = slot;
            return true;
        }

        /// <summary>Who is in a slot, or null if it's empty.</summary>
        public Entity GetMemberInSlot(Player.Player player, int slot)
        {
            return GetFormationMembers(player).FirstOrDefault(m => m.FormationSlot == slot);
        }

        /// <summary>
        /// Replace the roster with companions rebuilt from a save. Their fighting/benched
        /// marks and passive state come from the save, so no bonus is applied again here.
        /// </summary>
        public void RestoreRoster(IEnumerable<CompanionBase> companions)
        {
            RecruitedCompanions.Clear();
            RecruitedCompanions.AddRange(companions);
        }

        private static bool IsFighting(Entity companion)
        {
            return companion is NPCBase npc && npc.InParty;
        }

        private void PutInFightingParty(Player.Player player, Entity companion)
        {
            if (companion is NPCBase npcCompanion)
            {
                npcCompanion.JoinParty();
            }

            if (companion is CompanionBase companionBase)
            {
                companionBase.ApplyPassiveBonus(player);
            }

            // A newcomer fills the first empty slot, ranged users at the back first
            companion.FormationSlot = Formation.NoSlot;
            FixFormation(player);
        }
    }
}
