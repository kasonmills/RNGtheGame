using Godot;

namespace RNGtheGame.Godot.Scenes.World
{
    /// <summary>
    /// A placeholder solid block for laying out areas before tile art exists - a rock, a
    /// tree, a building, a fence. Set its Size and Color in the Inspector and it draws and
    /// blocks exactly that rectangle (centered on its position). Shows in the editor too.
    /// Swap these for real tiles/sprites once the art exists.
    /// </summary>
    [Tool]
    public partial class Obstacle : StaticBody2D
    {
        private Vector2 _size = new(128, 128);
        private Color _color = new(0.45f, 0.42f, 0.38f);
        private string _label = "";
        private CollisionShape2D? _shape;

        [Export]
        public Vector2 Size
        {
            get => _size;
            set { _size = value; UpdateShape(); QueueRedraw(); }
        }

        [Export]
        public Color Color
        {
            get => _color;
            set { _color = value; QueueRedraw(); }
        }

        /// <summary>Optional text drawn on the block ("Rock", "House") while it's a placeholder.</summary>
        [Export]
        public string Label
        {
            get => _label;
            set { _label = value; QueueRedraw(); }
        }

        public override void _Ready()
        {
            CollisionLayer = 1; // "world"
            CollisionMask = 0;
            UpdateShape();
        }

        public override void _Draw()
        {
            var rect = new Rect2(-_size / 2f, _size);
            DrawRect(rect, _color);
            DrawRect(rect, _color.Darkened(0.4f), filled: false, width: 4f);

            if (!string.IsNullOrEmpty(_label))
            {
                var font = ThemeDB.FallbackFont;
                const int fontSize = 22;
                var textSize = font.GetStringSize(_label, HorizontalAlignment.Left, -1, fontSize);
                DrawString(font, new Vector2(-textSize.X / 2f, fontSize / 3f), _label,
                    HorizontalAlignment.Left, -1, fontSize, _color.Lightened(0.6f));
            }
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
