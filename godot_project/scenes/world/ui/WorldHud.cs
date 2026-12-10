using System.Linq;
using Godot;
using RNGtheGame.Godot.Autoload;

namespace RNGtheGame.Godot.Scenes.World
{
    /// <summary>
    /// The overworld's on-screen layer (it stays put while the camera moves). For now:
    ///  - top-left: gold, how full the bag is, and how many spell components are in the
    ///    pouch (components don't take bag space), read straight from the player each frame;
    ///  - top-center: a short stack of messages ("Found 42 gold!") that fade out by themselves.
    /// Placeholder styling, built in code - the real HUD (party health, clock, minimap)
    /// replaces this once it's designed.
    /// </summary>
    public partial class WorldHud : CanvasLayer
    {
        private const int MaxMessages = 4;
        private const float MessageHold = 3.0f;
        private const float MessageFade = 0.6f;

        private Label _status = null!;
        private VBoxContainer _messages = null!;

        public override void _Ready()
        {
            _status = new Label
            {
                Position = new Vector2(32, 24),
                LabelSettings = new LabelSettings
                {
                    FontSize = 26,
                    OutlineSize = 6,
                    OutlineColor = new Color(0, 0, 0, 0.85f),
                },
            };
            AddChild(_status);

            _messages = new VBoxContainer
            {
                Position = new Vector2(1920 / 2f - 450, 96), // below the status line
                Size = new Vector2(900, 0),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            _messages.AddThemeConstantOverride("separation", 8);
            AddChild(_messages);
        }

        public override void _Process(double delta)
        {
            var player = Game.Player;
            _status.Text = player == null
                ? ""
                : $"Gold: {player.Gold}     Bag: {player.Inventory.Items.Count}/{player.Inventory.MaxCapacity}" +
                  $"     Components: {player.Inventory.Pouch.Stacks.Sum(stack => stack.Quantity)}";
        }

        /// <summary>Show one line of text near the top of the screen for a few seconds.</summary>
        public void PostMessage(string text)
        {
            while (_messages.GetChildCount() >= MaxMessages)
            {
                var oldest = _messages.GetChild(0);
                _messages.RemoveChild(oldest);
                oldest.QueueFree();
            }

            var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
            {
                BgColor = new Color(0.05f, 0.05f, 0.08f, 0.8f),
                CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8,
                CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8,
                ContentMarginLeft = 20, ContentMarginRight = 20,
                ContentMarginTop = 10, ContentMarginBottom = 10,
            });
            panel.AddChild(new Label
            {
                Text = text,
                HorizontalAlignment = HorizontalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                LabelSettings = new LabelSettings { FontSize = 24, FontColor = new Color(1f, 0.95f, 0.75f) },
            });
            _messages.AddChild(panel);

            var tween = panel.CreateTween();
            tween.TweenInterval(MessageHold);
            tween.TweenProperty(panel, "modulate:a", 0f, MessageFade);
            tween.TweenCallback(Callable.From(panel.QueueFree));
        }
    }
}
