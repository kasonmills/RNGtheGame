using System.Collections.Generic;
using Godot;
using GameLogic.Core;
using GameLogic.Items;
using GameLogic.World;
using GameLogic.Systems;
using RNGtheGame.Godot.Autoload;

namespace RNGtheGame.Godot.Scenes.World
{
    /// <summary>
    /// The overworld screen (GameState.Playing): holds the current area, the player, the
    /// enemies and the HUD.
    ///
    /// On start it puts the player at the area's "Default" spawn point (or back where they
    /// were, after a fight), keeps the camera inside the area, shows every interactable's
    /// messages on the HUD, and puts one enemy on each of the area's enemy markers.
    ///
    /// Touching an enemy: everything freezes, the screen fades to black, and
    /// GameManager.OnOverworldEnemyHitboxCollision starts the fight - the state change to
    /// Combat makes SceneRouter swap this scene for the combat scene. After the fight the
    /// router builds this scene fresh; WorldSession is what it remembers in between.
    ///
    /// Still to come (docs/godot_frontend_plan.md): swapping areas through exits.
    /// </summary>
    public partial class World : Node2D
    {
        private static readonly PackedScene EnemyScene =
            GD.Load<PackedScene>("res://scenes/world/actors/enemy_actor.tscn");

        /// <summary>After coming back from a fight, enemies can't start another for this long.</summary>
        private const double GraceSeconds = 1.5;

        private Area _area = null!;
        private PlayerActor _player = null!;
        private WorldHud _hud = null!;
        private readonly List<EnemyActor> _enemies = new();
        private double _grace;
        private bool _leaving;

        public override void _Ready()
        {
            EnsureTestGame();

            _area = GetNode<Area>("%Area");
            _player = GetNode<PlayerActor>("%Player");
            _hud = GetNode<WorldHud>("%Hud");

            _player.Teleport(WorldSession.PlayerPosition ?? _area.GetSpawnPoint());
            _player.SetFacing(WorldSession.PlayerFacing);
            _player.SetCameraLimits(_area.Bounds);

            // Children are ready before this, so every interactable has joined the group by now
            foreach (var node in GetTree().GetNodesInGroup(Interactable.Group))
            {
                if (node is Interactable interactable)
                    interactable.MessageRaised += _hud.PostMessage;
            }

            SpawnEnemies();

            if (WorldSession.ReturningFromFight)
            {
                WorldSession.ReturningFromFight = false;
                _grace = GraceSeconds;
                _hud.SetFade(1f);
                _hud.FadeTo(0f, 0.4f);
            }

            // Run on its own (F6), there's no Boot to set up scene switching - have the
            // router take this scene over, so touching an enemy really opens the fight
            if (!SceneRouter.Instance.IsInitialized)
                Callable.From(() => SceneRouter.Instance.AdoptCurrentScreen(this, GameState.Playing)).CallDeferred();
        }

        public override void _Process(double delta)
        {
            if (_grace > 0) _grace -= delta;
        }

        // One enemy per marker - the same backend spawn as last time if the world is being
        // rebuilt after a fight, none if that spawn has been fought, a new one otherwise
        private void SpawnEnemies()
        {
            var active = Game.Manager.GetActiveOverworldEnemies();
            foreach (var marker in _area.GetEnemyMarkers())
            {
                string key = marker.Name;
                OverworldEnemySpawn spawn;
                if (WorldSession.EnemySpawns.TryGetValue(key, out var known))
                {
                    if (!active.Contains(known)) continue; // already fought
                    spawn = known;
                }
                else
                {
                    spawn = Game.Manager.SpawnOverworldEnemy();
                    WorldSession.EnemySpawns[key] = spawn;
                }

                var enemy = EnemyScene.Instantiate<EnemyActor>();
                enemy.Setup(spawn, _player);
                enemy.Position = marker.Position;
                enemy.Name = $"Enemy_{key}";
                _area.AddChild(enemy);
                enemy.Touched += OnEnemyTouched;
                _enemies.Add(enemy);
            }
        }

        private void OnEnemyTouched(EnemyActor enemy)
        {
            if (_leaving || _grace > 0) return;
            _leaving = true;
            StartEncounter(enemy);
        }

        private async void StartEncounter(EnemyActor enemy)
        {
            _player.InputEnabled = false;
            foreach (var other in _enemies) other.Frozen = true;

            await ToSignal(_hud.FadeTo(1f, 0.45f), Tween.SignalName.Finished);

            WorldSession.PlayerPosition = _player.GlobalPosition;
            WorldSession.PlayerFacing = _player.Facing;
            WorldSession.ReturningFromFight = true;

            Game.Manager.OnOverworldEnemyHitboxCollision(enemy.Spawn);
            // From here SceneRouter has swapped this scene out for the fight. If the backend
            // refused (the spawn was no longer active), carry on walking instead.
            if (Game.Manager.CurrentState != GameState.Combat && IsInsideTree())
            {
                WorldSession.ReturningFromFight = false;
                _leaving = false;
                _player.InputEnabled = true;
                foreach (var other in _enemies) other.Frozen = false;
                _hud.FadeTo(0f, 0.3f);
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
            WorldSession.Clear();
            GD.Print("World: no game running (scene started on its own) - started a test game.");
        }
    }
}
