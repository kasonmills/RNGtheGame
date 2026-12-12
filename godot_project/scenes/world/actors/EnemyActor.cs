using System;
using Godot;
using GameLogic.World;
using RNGtheGame.Godot.Autoload;

namespace RNGtheGame.Godot.Scenes.World
{
    /// <summary>
    /// An enemy walking around the overworld - for now a red placeholder box with its name.
    /// It stands for one backend OverworldEnemySpawn: the backend picked the enemy and decides
    /// when it charges (EvaluateOverworldCharge - its aggression and detection range); this
    /// only moves the box. It wanders near where it spawned, chases the player once it has
    /// decided to charge, and gives up if dragged too far from home.
    ///
    /// Touching the player raises Touched; World turns that into the fight. Enemies and the
    /// player don't push each other - the touch is a separate Hitbox area (mask: player).
    /// </summary>
    public partial class EnemyActor : CharacterBody2D
    {
        /// <summary>The backend's detection range is in ground squares; one square is this many pixels.</summary>
        private const float PixelsPerSquare = 64f;
        private const float ChargeCheckInterval = 0.5f;

        [Export] public float WanderRadius { get; set; } = 192f;
        [Export] public float WanderSpeed { get; set; } = 110f;
        [Export] public float ChaseSpeed { get; set; } = 300f; // the player walks at 420, so you can outrun one
        [Export] public float LeashRadius { get; set; } = 700f;

        /// <summary>The backend spawn this box stands for.</summary>
        public OverworldEnemySpawn Spawn { get; private set; } = null!;

        /// <summary>Raised every physics frame the enemy overlaps the player while not frozen.</summary>
        public event Action<EnemyActor>? Touched;

        /// <summary>Stops all movement and touching (a fight is starting, or the grace period after one).</summary>
        public bool Frozen { get; set; }

        private PlayerActor _player = null!;
        private Area2D _hitbox = null!;
        private Label _alert = null!;
        private Vector2 _home;
        private Vector2 _wanderTarget;
        private double _wanderPause;
        private double _chargeCheck;
        private bool _returningHome;

        /// <summary>Call before adding to the tree.</summary>
        public void Setup(OverworldEnemySpawn spawn, PlayerActor player)
        {
            Spawn = spawn;
            _player = player;
        }

        public override void _Ready()
        {
            _hitbox = GetNode<Area2D>("Hitbox");
            _alert = GetNode<Label>("%Alert");
            GetNode<Label>("%NameLabel").Text = $"{Spawn.Enemy.Name}  Lv {Spawn.Enemy.Level}";
            _home = GlobalPosition;
            _wanderTarget = _home;
            _wanderPause = GD.RandRange(0.5, 2.0);
            _chargeCheck = GD.RandRange(0.0, ChargeCheckInterval); // so a group doesn't all roll on the same frame
            _alert.Visible = Spawn.IsCharging;
        }

        public override void _PhysicsProcess(double delta)
        {
            if (Frozen)
            {
                Velocity = Vector2.Zero;
                return;
            }

            float distance = GlobalPosition.DistanceTo(_player.GlobalPosition);
            CheckForCharge(delta, distance);

            Vector2 desired = ChooseVelocity(delta);
            Velocity = Velocity.MoveToward(desired, 2400f * (float)delta);
            MoveAndSlide();

            if (_hitbox.OverlapsBody(_player))
                Touched?.Invoke(this);
        }

        private void CheckForCharge(double delta, float distance)
        {
            if (Spawn.IsCharging) return;
            _chargeCheck -= delta;
            if (_chargeCheck > 0) return;
            _chargeCheck = ChargeCheckInterval;

            if (Game.Manager.EvaluateOverworldCharge(Spawn, distance / PixelsPerSquare))
                ShowAlert();
        }

        private Vector2 ChooseVelocity(double delta)
        {
            // Charging: chase the player, unless that has dragged it too far from home -
            // then walk back, and chase again once home if the player is still close
            if (Spawn.IsCharging && !_returningHome)
            {
                if (GlobalPosition.DistanceTo(_home) > LeashRadius)
                {
                    _returningHome = true;
                    _alert.Visible = false;
                }
                else
                {
                    return GlobalPosition.DirectionTo(_player.GlobalPosition) * ChaseSpeed;
                }
            }

            if (_returningHome)
            {
                if (GlobalPosition.DistanceTo(_home) < 24f)
                {
                    _returningHome = false;
                    _alert.Visible = Spawn.IsCharging;
                }
                return GlobalPosition.DirectionTo(_home) * WanderSpeed * 1.5f;
            }

            // Wandering: walk to a random spot near home (or until something blocks the way),
            // wait a moment, pick another
            bool arrived = GlobalPosition.DistanceTo(_wanderTarget) < 8f || GetSlideCollisionCount() > 0;
            if (!arrived)
                return GlobalPosition.DirectionTo(_wanderTarget) * WanderSpeed;

            _wanderTarget = GlobalPosition;
            _wanderPause -= delta;
            if (_wanderPause <= 0)
            {
                _wanderPause = GD.RandRange(1.0, 3.0);
                float angle = (float)GD.RandRange(0, Mathf.Tau);
                _wanderTarget = _home + Vector2.FromAngle(angle) * (float)GD.RandRange(32, WanderRadius);
            }
            return Vector2.Zero;
        }

        // A "!" pops up over its head when it decides to charge
        private void ShowAlert()
        {
            _alert.Visible = true;
            _alert.Scale = new Vector2(0.3f, 0.3f);
            CreateTween().TweenProperty(_alert, "scale", Vector2.One, 0.25f)
                .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        }
    }
}
