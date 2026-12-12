using System.Collections.Generic;
using Godot;
using GameLogic.Items;
using GameLogic.World;

namespace RNGtheGame.Godot.Scenes.World
{
    /// <summary>
    /// What the overworld screen needs to remember while it isn't loaded. The world scene is
    /// thrown away for every fight and built fresh afterwards, so without this the player
    /// would land back at the start, every chest would close and every enemy would return.
    ///
    /// Screen-side memory for the current play session only - not saved to disk yet. When
    /// the save system covers the overworld, opened chests (by ChestId) and the player's
    /// spot move into the save data and this shrinks to a cache.
    /// </summary>
    public static class WorldSession
    {
        /// <summary>Where the player was standing when the world was last left (null = use the spawn point).</summary>
        public static Vector2? PlayerPosition { get; set; }

        /// <summary>Which way the player was facing then.</summary>
        public static Vector2 PlayerFacing { get; set; } = Vector2.Down;

        /// <summary>Opened chests by ChestId, with anything left in them because the bag was full.</summary>
        public static Dictionary<string, List<Item>> OpenedChests { get; } = new();

        /// <summary>
        /// The backend spawn behind each hand-placed enemy marker (by marker name). A marker
        /// whose spawn is no longer active in GameManager has been fought, so it stays empty.
        /// </summary>
        public static Dictionary<string, OverworldEnemySpawn> EnemySpawns { get; } = new();

        /// <summary>Set when leaving for a fight, so the world knows to give a moment's grace on return.</summary>
        public static bool ReturningFromFight { get; set; }

        /// <summary>Forget everything (a new game or a load).</summary>
        public static void Clear()
        {
            PlayerPosition = null;
            PlayerFacing = Vector2.Down;
            OpenedChests.Clear();
            EnemySpawns.Clear();
            ReturningFromFight = false;
        }
    }
}
