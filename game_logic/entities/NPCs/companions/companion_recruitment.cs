using System;
using System.Collections.Generic;
using System.Linq;

namespace GameLogic.Entities.NPCs.Companions
{
    /// <summary>
    /// Who the story has offered to the party, and who said no (Phase 7 step 7, built 2026-12-15).
    /// The story offers the companions one at a time in a fixed order (decided 2026-11-19): Chance
    /// (the tutorial), Fiery, Boon, Risk, Felicity, Fluke. The player can turn any of them down
    /// except Chance and Risk, who the story needs (decided 2026-12-15). A companion is "met" once
    /// offered - recruited or declined - and the story moves on to the next. A decline only means
    /// "not now": a declined companion waits and can be recruited at any time later
    /// (GameManager.RecruitLater - decided 2026-12-15). Saved with the party
    /// (SaveData.CompanionsMet / CompanionsDeclined).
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

        /// <summary>True for the companions the story needs - they can't be declined.</summary>
        public static bool IsRequired(string companionType) =>
            companionType == nameof(CompanionChance) || companionType == nameof(CompanionRisk);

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
        private readonly HashSet<string> _declined = new HashSet<string>();

        /// <summary>Everyone offered so far (recruited or declined), in story order.</summary>
        public IReadOnlyList<string> Met => StoryOrder.Where(_met.Contains).Concat(_met.Except(StoryOrder)).ToList();

        /// <summary>Everyone the player turned down and hasn't recruited since - they can still join, in story order.</summary>
        public IReadOnlyList<string> Declined => StoryOrder.Where(_declined.Contains).ToList();

        /// <summary>The next companion the story offers (class name), or null when everyone has been met.</summary>
        public string NextInStory => StoryOrder.FirstOrDefault(type => !_met.Contains(type));

        public bool HasMet(string companionType) => _met.Contains(companionType);

        public bool HasDeclined(string companionType) => _declined.Contains(companionType);

        /// <summary>
        /// Mark a companion as met and joined - no longer waiting to be recruited if they'd been
        /// declined. Called by PartyManager.RecruitCompanion.
        /// </summary>
        public void MarkMet(string companionType)
        {
            if (string.IsNullOrEmpty(companionType)) return;
            _met.Add(companionType);
            _declined.Remove(companionType);
        }

        /// <summary>
        /// The player turned this companion down for now - the story moves on, and they can be
        /// recruited later. False (nothing changed) for one the story needs.
        /// </summary>
        public bool MarkDeclined(string companionType)
        {
            if (string.IsNullOrEmpty(companionType) || IsRequired(companionType)) return false;
            _met.Add(companionType);
            _declined.Add(companionType);
            return true;
        }

        /// <summary>
        /// Fill in from a save. Older saves have neither list (null): then everyone on the roster
        /// counts as met, and nobody as declined. The roster always counts as met.
        /// </summary>
        public void Restore(IEnumerable<string> met, IEnumerable<string> declined, IEnumerable<CompanionBase> roster)
        {
            _met.Clear();
            _declined.Clear();
            foreach (var type in met ?? Array.Empty<string>()) MarkMet(type);
            foreach (var type in declined ?? Array.Empty<string>()) MarkDeclined(type);
            foreach (var companion in roster ?? Array.Empty<CompanionBase>()) MarkMet(companion.GetType().Name);
        }
    }
}
