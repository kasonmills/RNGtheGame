namespace GameLogic.Entities.Player
{
    /// <summary>
    /// The player's gender, picked at character creation (built 2026-12-16) - cosmetic only:
    /// it picks the player's sprite and any gendered text, and changes nothing in play. Saved.
    /// An older save without one loads as Male. Add more here if wanted - nothing in the game
    /// logic depends on the list.
    /// </summary>
    public enum PlayerGender
    {
        Male,
        Female
    }
}
