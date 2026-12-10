using Godot;

namespace RNGtheGame.Godot.Scripts
{
    // A short-lived number or word that pops up over a combatant ("-12", "+30", "Miss",
    // "CRITICAL", "+Poisoned") and drifts upward while fading out, then frees itself.
    // Built in code - there's nothing to lay out, so it has no .tscn.
    public partial class FloatingText : Label
    {
        public enum Style
        {
            Damage,     // Red number
            Critical,   // Big gold word/number
            Heal,       // Green number
            Info,       // White word: Miss, Evaded, Defend, an ability's name...
            Muted,      // Grey word: Blocked, Skipped, an effect wearing off
            Status,     // Purple word: an effect being applied
        }

        // Kept short: enemies stack ~115px apart, and a number that drifts too far up reads
        // as belonging to the enemy above
        private const float RiseDistance = 35f;
        private const float Lifetime = 1.0f;

        /// <summary>
        /// Spawn a floating text centered on <paramref name="globalCenter"/> inside
        /// <paramref name="layer"/> (a full-screen, mouse-ignoring Control that sits above the
        /// combatants). <paramref name="speed"/> scales the animation with the playback speed.
        /// </summary>
        public static FloatingText Spawn(Control layer, Vector2 globalCenter, string text, Style style, float speed = 1f)
        {
            var label = new FloatingText
            {
                Text = text,
                MouseFilter = MouseFilterEnum.Ignore,
                HorizontalAlignment = HorizontalAlignment.Center,
                LabelSettings = MakeSettings(style),
                ZIndex = 50,
            };
            layer.AddChild(label);

            // Size is only known once the label has its text and settings
            label.Size = label.GetMinimumSize();
            label.PivotOffset = label.Size / 2f;
            label.GlobalPosition = globalCenter - label.Size / 2f;

            label.Animate(style, speed);
            return label;
        }

        private void Animate(Style style, float speed)
        {
            var tween = CreateTween().SetParallel();
            tween.SetSpeedScale(speed);

            // Criticals punch in from bigger, everything else pops in slightly
            Scale = style == Style.Critical ? new Vector2(1.8f, 1.8f) : new Vector2(0.6f, 0.6f);
            tween.TweenProperty(this, "scale", Vector2.One, 0.18f)
                .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);

            tween.TweenProperty(this, "position:y", Position.Y - RiseDistance, Lifetime)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            tween.TweenProperty(this, "modulate:a", 0f, Lifetime * 0.45f).SetDelay(Lifetime * 0.55f);

            tween.Chain().TweenCallback(Callable.From(QueueFree));
        }

        private static LabelSettings MakeSettings(Style style)
        {
            var (color, size) = style switch
            {
                Style.Damage => (new Color(1f, 0.32f, 0.28f), 34),
                Style.Critical => (new Color(1f, 0.82f, 0.2f), 46),
                Style.Heal => (new Color(0.35f, 1f, 0.45f), 34),
                Style.Muted => (new Color(0.75f, 0.75f, 0.78f), 24),
                Style.Status => (new Color(0.8f, 0.55f, 1f), 22),
                _ => (Colors.White, 28),
            };

            return new LabelSettings
            {
                FontColor = color,
                FontSize = size,
                OutlineColor = new Color(0, 0, 0, 0.9f),
                OutlineSize = size >= 34 ? 10 : 7,
                ShadowColor = new Color(0, 0, 0, 0.45f),
                ShadowOffset = new Vector2(2, 3),
            };
        }
    }
}
