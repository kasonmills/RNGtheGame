using Godot;

namespace RNGtheGame.Godot.Scenes.World
{
    /// <summary>
    /// The player walking around the overworld - for now a placeholder box. Top-down,
    /// 8-direction movement (WASD or the arrow keys - the move_* actions in project.godot),
    /// blocked by anything on the "world" physics layer. Carries the camera, which follows
    /// it and stops at the area's edges (Area.ApplyCameraLimits).
    ///
    /// This is screen-side only: where the box is standing is not game data, so nothing
    /// here touches game_logic. Interact (E / Space / Enter) uses whatever Interactable is
    /// just in front of the facing side; what that does is up to the Interactable.
    /// Touching enemies comes next.
    /// </summary>
    public partial class PlayerActor : CharacterBody2D
    {
        /// <summary>Top walking speed, in pixels per second (the 1920x1080 layout's pixels).</summary>
        [Export] public float MoveSpeed { get; set; } = 420f;

        /// <summary>How quickly it gets up to speed and stops - higher feels snappier.</summary>
        [Export] public float Acceleration { get; set; } = 3200f;

        /// <summary>Stops all movement input (while a menu, dialogue or fight is open).</summary>
        public bool InputEnabled { get; set; } = true;

        /// <summary>The direction last walked in - one of the four, for "what am I facing" checks.</summary>
        public Vector2 Facing { get; private set; } = Vector2.Down;

        /// <summary>How far in front of the box the interact check reaches, in pixels.</summary>
        [Export] public float InteractReach { get; set; } = 40f;

        /// <summary>What Interact would use right now (highlighted on screen), or null.</summary>
        public Interactable? InteractTarget { get; private set; }

        // Half the collision box's size (width, height) - read from player_actor.tscn so
        // resizing the box there is all it takes (the interact check and facing marker follow it)
        private Vector2 _halfBody = new(24f, 24f);

        private Control _facingMarker = null!;
        private Camera2D _camera = null!;

        public override void _Ready()
        {
            _facingMarker = GetNode<Control>("%FacingMarker");
            _camera = GetNode<Camera2D>("%Camera");
            if (GetNode<CollisionShape2D>("CollisionShape").Shape is RectangleShape2D body)
                _halfBody = body.Size / 2f;
            UpdateFacingMarker();
        }

        public override void _PhysicsProcess(double delta)
        {
            Vector2 input = InputEnabled
                ? Input.GetVector("move_left", "move_right", "move_up", "move_down")
                : Vector2.Zero;

            Velocity = Velocity.MoveToward(input * MoveSpeed, Acceleration * (float)delta);
            MoveAndSlide();

            if (input != Vector2.Zero)
            {
                // Face the stronger axis, so walking diagonally still faces one way
                Vector2 facing = Mathf.Abs(input.X) > Mathf.Abs(input.Y)
                    ? new Vector2(Mathf.Sign(input.X), 0)
                    : new Vector2(0, Mathf.Sign(input.Y));
                if (facing != Facing)
                {
                    Facing = facing;
                    UpdateFacingMarker();
                }
            }

            UpdateInteractTarget();
        }

        public override void _UnhandledInput(InputEvent @event)
        {
            if (!InputEnabled || !@event.IsActionPressed("interact") || @event.IsEcho()) return;
            if (InteractTarget == null) return;

            InteractTarget.Interact(this);
            GetViewport().SetInputAsHandled();
        }

        // Highlight whatever is just in front of the box - only one thing at a time
        private void UpdateInteractTarget()
        {
            Interactable? found = InputEnabled ? FindInteractable() : null;
            if (found == InteractTarget) return;

            if (InteractTarget != null && IsInstanceValid(InteractTarget))
                InteractTarget.Highlighted = false;
            InteractTarget = found;
            if (found != null) found.Highlighted = true;
        }

        // Checks a strip InteractReach deep along the facing side, as wide as the box,
        // on the "interactables" layer. The closest one that still has something to do wins.
        private Interactable? FindInteractable()
        {
            bool sideways = Facing.X != 0;
            var probe = new RectangleShape2D
            {
                Size = sideways ? new Vector2(InteractReach, _halfBody.Y * 2) : new Vector2(_halfBody.X * 2, InteractReach),
            };
            var query = new PhysicsShapeQueryParameters2D
            {
                Shape = probe,
                Transform = new Transform2D(0f, GlobalPosition + Facing * (HalfBodyAlong(Facing) + InteractReach / 2f)),
                CollisionMask = Interactable.InteractablesLayerBit,
                CollideWithBodies = true,
                CollideWithAreas = false,
            };

            Interactable? best = null;
            float bestDistance = float.MaxValue;
            foreach (var hit in GetWorld2D().DirectSpaceState.IntersectShape(query, 8))
            {
                if (hit["collider"].AsGodotObject() is not Interactable candidate || !candidate.CanInteract)
                    continue;
                float distance = GlobalPosition.DistanceSquaredTo(candidate.GlobalPosition);
                if (distance < bestDistance)
                {
                    best = candidate;
                    bestDistance = distance;
                }
            }
            return best;
        }

        /// <summary>Keep the camera inside these bounds (in world pixels).</summary>
        public void SetCameraLimits(Rect2 bounds)
        {
            _camera.LimitLeft = (int)bounds.Position.X;
            _camera.LimitTop = (int)bounds.Position.Y;
            _camera.LimitRight = (int)bounds.End.X;
            _camera.LimitBottom = (int)bounds.End.Y;
        }

        /// <summary>Face this way (one of the four directions) - for restoring the player after a fight.</summary>
        public void SetFacing(Vector2 direction)
        {
            if (direction == Vector2.Zero) return;
            Facing = direction;
            UpdateFacingMarker();
        }

        /// <summary>Jump straight to a spot (entering an area) without the camera sliding over.</summary>
        public void Teleport(Vector2 position)
        {
            GlobalPosition = position;
            Velocity = Vector2.Zero;
            _camera.ResetSmoothing();
        }

        // How far the box reaches from its center toward this side (half width or half height)
        private float HalfBodyAlong(Vector2 direction) =>
            direction.X != 0 ? _halfBody.X : _halfBody.Y;

        // The small square that sits on the side the box is facing
        private void UpdateFacingMarker()
        {
            // Near the edge on the facing side, poking out a little
            Vector2 center = Facing * (HalfBodyAlong(Facing) - _facingMarker.Size.X / 2f + 3f);
            _facingMarker.Position = center - _facingMarker.Size / 2f;
        }
    }
}
