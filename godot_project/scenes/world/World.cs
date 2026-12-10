using Godot;
using GameLogic.Core;
using GameLogic.Items;
using GameLogic.Systems;
using RNGtheGame.Godot.Autoload;

namespace RNGtheGame.Godot.Scenes.World
{
    /// <summary>
    /// The overworld screen (GameState.Playing): holds the current area, the player and the
    /// HUD. On start it puts the player at the area's "Default" spawn point, keeps the
    /// camera inside the area, and shows every interactable's messages on the HUD.
    ///
    /// Still to come (docs/godot_frontend_plan.md): swapping areas when the player leaves
    /// through an exit, and the hand-off to combat when an enemy is touched.
    /// </summary>
    public partial class World : Node2D
    {
        private Area _area = null!;
        private PlayerActor _player = null!;
        private WorldHud _hud = null!;

        public override void _Ready()
        {
            EnsureTestGame();

            _area = GetNode<Area>("%Area");
            _player = GetNode<PlayerActor>("%Player");
            _hud = GetNode<WorldHud>("%Hud");

            _player.Teleport(_area.GetSpawnPoint());
            _player.SetCameraLimits(_area.Bounds);

            // Children are ready before this, so every interactable has joined the group by now
            foreach (var node in GetTree().GetNodesInGroup(Interactable.Group))
            {
                if (node is Interactable interactable)
                    interactable.MessageRaised += _hud.PostMessage;
            }
        }

        // Run straight from the editor (F6 on world.tscn) there's no game yet, so chests would
        // have no player to give loot to. Start a throwaway one. A real run always arrives
        // here through a new game or a load, so this does nothing then.
        private static void EnsureTestGame()
        {
            if (Game.Player != null) return;

            var ability = GameLogic.Entities.Player.Player.GetAvailableAbilities()[0];
            Game.Manager.StartNewGame("Tester", DifficultyLevel.Normal, ability, ItemDatabase.GetWeapon("rusty sword"));
            Game.Manager.ChangeState(GameState.Playing);
            GD.Print("World: no game running (scene started on its own) - started a test game.");
        }
    }
}
