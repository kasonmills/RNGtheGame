using System;
using System.Collections.Generic;
using System.Linq;

namespace GameLogic.Entities.NPCs.Companions
{
    /// <summary>
    /// Who the story has brought into the party (Phase 7 step 7, built 2026-12-15). The story
    /// offers the companions one at a time in a fixed order (decided 2026-11-19): Chance (the
    /// tutorial), Fiery, Boon, Risk, Felicity, Fluke. Every one of them is part of the story and
    /// joins when the story reaches them - none can be turned down (decided 2026-12-16; replaces
    /// the 2026-12-15 decline / recruit-later rule). A companion is "met" once they've joined.
    /// Saved with the party (SaveData.CompanionsMet).
    /// </summary>
    public class CompanionRecruitment
    {
        /// <summary>The order the story offers the companions in, by class name.</summary>
        public static readonly IReadOnlyList<string> StoryOrder = new[]
        {
            nameof(CompanionChance),
            nameof(CompanionMage),     // Fiery
            nameof(CompanionBoon),
            nameof(CompanionRisk),
            nameof(CompanionFelicity),
            nameof(CompanionFluke)
        };

        /// <summary>
        /// A new level-1 companion of this type (its class name), or null for an unknown one.
        /// Used by offers and by loading a save.
        /// </summary>
        public static CompanionBase Create(string companionType) => companionType switch
        {
            nameof(CompanionChance) => new CompanionChance(),
            nameof(CompanionRisk) => new CompanionRisk(),
            nameof(CompanionBoon) => new CompanionBoon(),
            nameof(CompanionFelicity) => new CompanionFelicity(),
            nameof(CompanionMage) => new CompanionMage(),
            nameof(CompanionFluke) => new CompanionFluke(),
            nameof(CompanionRogue) => new CompanionRogue(),
            _ => null
        };

        private readonly HashSet<string> _met = new HashSet<string>();

        /// <summary>Everyone who has joined so far, in story order.</summary>
        public IReadOnlyList<string> Met => StoryOrder.Where(_met.Contains).Concat(_met.Except(StoryOrder)).ToList();

        /// <summary>The next companion the story offers (class name), or null when everyone has joined.</summary>
        public string NextInStory => StoryOrder.FirstOrDefault(type => !_met.Contains(type));

        public bool HasMet(string companionType) => _met.Contains(companionType);

        /// <summary>Mark a companion as joined. Called by PartyManager.RecruitCompanion.</summary>
        public void MarkMet(string companionType)
        {
            if (string.IsNullOrEmpty(companionType)) return;
            _met.Add(companionType);
        }

        /// <summary>
        /// Fill in from a save. Older saves have no list (null): then the roster counts as met.
        /// The roster always counts as met. A save from the 2026-12-15 rules may list companions
        /// the player turned down (declinedInOldSave): they don't count as met, so the story
        /// offers them again in order.
        /// </summary>
        public void Restore(IEnumerable<string> met, IEnumerable<string> declinedInOldSave, IEnumerable<CompanionBase> roster)
        {
            _met.Clear();
            var declined = new HashSet<string>(declinedInOldSave ?? Array.Empty<string>());
            foreach (var type in met ?? Array.Empty<string>())
            {
                if (!declined.Contains(type)) MarkMet(type);
            }
            foreach (var companion in roster ?? Array.Empty<CompanionBase>()) MarkMet(companion.GetType().Name);
        }
    }
}
