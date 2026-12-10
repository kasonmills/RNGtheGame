using System;
using Godot;

namespace RNGtheGame.Godot.Scenes.World
{
    /// <summary>
    /// Base for anything the player walks up to and presses Interact on (E / Space / Enter):
    /// chests now, then signs, NPCs, doors. It's solid (the "world" layer) and also sits
    /// on the "interactables" layer, which is what PlayerActor looks for in front of itself.
    ///
    /// While the player is facing it, it's Highlighted and shows a "[E] Open"-style prompt
    /// above itself. Subclasses override PromptText, CanInteract and Interact, and draw
    /// themselves in _Draw (calling DrawHighlight to show the outline).
    ///
    /// Anything worth telling the player ("Found 42 gold!") goes out through MessageRaised;
    /// World listens and shows it on screen, so interactables never reach for the HUD.
    /// </summary>
    [Tool]
    public partial class Interactable : StaticBody2D
    {
        /// <summary>Godot group every interactable joins, so World can find them all.</summary>
        public const string Group = "interactables";

        /// <summary>Physics layer 1, "world" - blocks movement.</summary>
        public const uint WorldLayerBit = 1u << 0;

        /// <summary>Physics layer 4, "interactables" - what the player's interact check looks for.</summary>
        public const uint InteractablesLayerBit = 1u << 3;

        private Vector2 _size = new(64, 64);
        private bool _highlighted;
        private CollisionShape2D? _shape;
        private Label? _prompt;

        /// <summary>The solid footprint, centered on the node's position.</summary>
        [Export]
        public Vector2 Size
        {
            get => _size;
            set { _size = value; UpdateShape(); QueueRedraw(); }
        }

        /// <summary>A line of text for the player - World shows it on screen.</summary>
        public event Action<string>? MessageRaised;

        /// <summary>The verb in the prompt: "[E] Open".</summary>
        public virtual string PromptText => "Interact";

        /// <summary>False once there's nothing left to do here - no prompt, no highlight.</summary>
        public virtual bool CanInteract => true;

        /// <summary>Set by PlayerActor while this is the thing it would interact with.</summary>
        public bool Highlighted
        {
            get => _highlighted;
            set
            {
                if (_highlighted == value) return;
                _highlighted = value;
                RefreshPrompt();
                QueueRedraw();
            }
        }

        public override void _Ready()
        {
            CollisionLayer = WorldLayerBit | InteractablesLayerBit;
            CollisionMask = 0;
            UpdateShape();

            if (Engine.IsEditorHint()) return;
            AddToGroup(Group);
            BuildPrompt();
        }

        /// <summary>The player pressed Interact while facing this.</summary>
        public virtual void Interact(PlayerActor player) { }

        protected void RaiseMessage(string text) => MessageRaised?.Invoke(text);

        /// <summary>Re-read PromptText/CanInteract - call after anything that changes them.</summary>
        protected void RefreshPrompt()
        {
            if (_prompt == null) return;
            _prompt.Text = $"[E]  {PromptText}";
            _prompt.Visible = _highlighted && CanInteract;
        }

        /// <summary>A pale outline around the footprint while the player is facing this.</summary>
        protected void DrawHighlight()
        {
            if (!_highlighted || !CanInteract) return;
            var rect = new Rect2(-_size / 2f, _size).Grow(6f);
            DrawRect(rect, new Color(1f, 0.95f, 0.6f, 0.9f), filled: false, width: 3f);
        }

        // The "[E] Open" label floating above. Built in code so every subclass gets it.
        private void BuildPrompt()
        {
            const float width = 220f;
            _prompt = new Label
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Size = new Vector2(width, 36),
                Position = new Vector2(-width / 2f, -_size.Y / 2f - 48f),
                ZIndex = 10, // above anything y-sorted in front of it
                MouseFilter = Control.MouseFilterEnum.Ignore,
                LabelSettings = new LabelSettings
                {
                    FontSize = 24,
                    FontColor = new Color(1f, 0.95f, 0.7f),
                    OutlineSize = 6,
                    OutlineColor = new Color(0, 0, 0, 0.85f),
                },
                Visible = false,
            };
            AddChild(_prompt);
            RefreshPrompt();
        }

        // Built in code (not saved in the scene) so it always matches Size
        private void UpdateShape()
        {
            if (!IsInsideTree()) return;
            if (_shape == null)
            {
                _shape = new CollisionShape2D();
                AddChild(_shape);
            }
            _shape.Shape = new RectangleShape2D { Size = _size };
        }
    }
}
