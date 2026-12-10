using Godot;
using GameLogic.Entities;

namespace RNGtheGame.Godot.Scripts
{
    // One combatant's placeholder visual: a colored "hitbox" standing in for a
    // portrait/sprite headshot, and a detail popup (name + HP) that only shows on hover
    // or selection. Designed to be instanced N times into a row per side, since a fight
    // can have 1-8 allies and any number of enemies. The always-visible Level/HP-number/
    // HP-bar/EXP readout lives separately in EntityStatsPanel, in its own box below this
    // one - CombatSceneController keeps one of each per entity in step together.
    //
    // The animation methods (PlayLunge, PlayHit, SetDowned...) are called by the combat
    // scene's event playback. They only change how the slot looks - what HP to show is
    // always handed in, never read from the entity mid-playback, because the fight has
    // already finished computing by the time the animations play.
    public partial class EntitySlot : Control
    {
        [Signal]
        public delegate void SelectedEventHandler(EntitySlot slot);

        [Export] public Color HitboxColor { get; set; } = new Color(0.3f, 0.5f, 0.9f);

        /// <summary>+1 for the party (lunges right, toward the enemies), -1 for enemies.</summary>
        public int FacingDirection { get; set; } = 1;

        private static readonly Color DownedTint = new(1, 1, 1, 0.3f);

        private Control _layout = null!;
        private Button _hitbox = null!;
        private PanelContainer _detailPopup = null!;
        private Label _detailLabel = null!;
        private ReferenceRect _activeOutline = null!;
        private Label _defendTag = null!;

        private Entity? _entity;
        private bool _hovering;
        private bool _selected;
        private bool _downed;
        private Vector2 _layoutRestPosition;
        private Tween? _moveTween;
        private Tween? _tintTween;

        public Entity? BoundEntity => _entity;
        public bool IsSelected => _selected;

        public override void _Ready()
        {
            _layout = GetNode<Control>("Layout");
            _hitbox = GetNode<Button>("%Hitbox");
            _detailPopup = GetNode<PanelContainer>("%DetailPopup");
            _detailLabel = GetNode<Label>("%DetailLabel");
            _layoutRestPosition = _layout.Position;

            _hitbox.SelfModulate = HitboxColor;
            _hitbox.MouseEntered += () => { _hovering = true; UpdatePopupVisibility(); };
            _hitbox.MouseExited += () => { _hovering = false; UpdatePopupVisibility(); };
            _hitbox.Pressed += () => EmitSignal(SignalName.Selected, this);

            // Gold frame around whoever's turn it is
            _activeOutline = new ReferenceRect
            {
                EditorOnly = false,
                BorderColor = new Color(1f, 0.85f, 0.25f),
                BorderWidth = 4f,
                MouseFilter = MouseFilterEnum.Ignore,
                Visible = false,
            };
            _hitbox.AddChild(_activeOutline);
            _activeOutline.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            _activeOutline.OffsetLeft = _activeOutline.OffsetTop = -5;
            _activeOutline.OffsetRight = _activeOutline.OffsetBottom = 5;

            // Small "DEF" tag in the corner while defending
            _defendTag = new Label
            {
                Text = "DEF",
                MouseFilter = MouseFilterEnum.Ignore,
                Visible = false,
                LabelSettings = new LabelSettings
                {
                    FontSize = 16,
                    FontColor = new Color(0.6f, 0.85f, 1f),
                    OutlineSize = 5,
                    OutlineColor = Colors.Black,
                },
            };
            _hitbox.AddChild(_defendTag);
            _defendTag.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight);
            _defendTag.OffsetLeft = -38;
            _defendTag.OffsetTop = -24;

            _detailPopup.Visible = false;
        }

        public void Bind(Entity entity)
        {
            _entity = entity;
            _hitbox.Text = entity.Name;
            Refresh();
        }

        /// <summary>Where floating text over this combatant should be centered.</summary>
        public Vector2 FxAnchor => _hitbox.GetGlobalRect().GetCenter();

        // Snap everything to the entity's real, current state (after playback finishes)
        public void Refresh()
        {
            if (_entity == null)
                return;

            _hitbox.Text = _entity.Name; // Enemies get their full name when the fight starts
            ShowHealth(_entity.Health, _entity.MaxHealth);
            SetDowned(!_entity.IsAlive(), animate: false);
        }

        /// <summary>Update the hover popup's HP line to the value playback is showing.</summary>
        public void ShowHealth(int health, int maxHealth)
        {
            if (_entity == null)
                return;
            _detailLabel.Text = $"{_entity.Name}\nHP: {Mathf.Max(0, health)}/{maxHealth}";
        }

        public void SetSelected(bool selected)
        {
            _selected = selected;
            _hitbox.SelfModulate = selected ? HitboxColor.Lightened(0.35f) : HitboxColor;
            UpdatePopupVisibility();
        }

        public void SetActive(bool active) => _activeOutline.Visible = active;

        public void SetDefending(bool defending) => _defendTag.Visible = defending;

        /// <summary>Greyed out and unclickable while down (or gone, for a fled enemy).</summary>
        public void SetDowned(bool downed, bool animate = true, float speed = 1f)
        {
            _downed = downed;
            _hitbox.Disabled = downed;
            if (downed)
            {
                _activeOutline.Visible = false;
                _defendTag.Visible = false;
            }

            _tintTween?.Kill();
            if (!animate)
            {
                _hitbox.Modulate = BaseTint;
                return;
            }
            _tintTween = CreateTween();
            _tintTween.SetSpeedScale(speed);
            _tintTween.TweenProperty(_hitbox, "modulate", BaseTint, 0.4f);
        }

        /// <summary>Step toward the other side and back - an attack.</summary>
        public void PlayLunge(float speed = 1f)
        {
            RestartMove(speed);
            var forward = _layoutRestPosition + new Vector2(45 * FacingDirection, 0);
            _moveTween!.TweenProperty(_layout, "position", forward, 0.12f)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            _moveTween.TweenProperty(_layout, "position", _layoutRestPosition, 0.2f)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        }

        /// <summary>A small hop in place - using an ability, a spell or an item.</summary>
        public void PlayHop(float speed = 1f)
        {
            RestartMove(speed);
            _moveTween!.TweenProperty(_layout, "position", _layoutRestPosition + new Vector2(0, -18), 0.12f)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            _moveTween.TweenProperty(_layout, "position", _layoutRestPosition, 0.16f)
                .SetTrans(Tween.TransitionType.Bounce).SetEase(Tween.EaseType.Out);
        }

        /// <summary>A quick sidestep - an evaded attack.</summary>
        public void PlayDodge(float speed = 1f)
        {
            RestartMove(speed);
            _moveTween!.TweenProperty(_layout, "position", _layoutRestPosition + new Vector2(-30 * FacingDirection, 0), 0.1f);
            _moveTween.TweenProperty(_layout, "position", _layoutRestPosition, 0.2f).SetDelay(0.1f);
        }

        /// <summary>Taking damage: a colored flash and a shake (bigger for a critical).</summary>
        public void PlayHit(bool heavy, float speed = 1f)
        {
            FlashTint(new Color(2.2f, 0.55f, 0.5f), speed);

            RestartMove(speed);
            float strength = heavy ? 14f : 8f;
            for (int i = 0; i < 4; i++)
            {
                float sign = i % 2 == 0 ? 1 : -1;
                _moveTween!.TweenProperty(_layout, "position", _layoutRestPosition + new Vector2(strength * sign, 0), 0.04f);
                strength *= 0.7f;
            }
            _moveTween!.TweenProperty(_layout, "position", _layoutRestPosition, 0.04f);
        }

        /// <summary>A soft green glow - healed or revived.</summary>
        public void PlayHealGlow(float speed = 1f) => FlashTint(new Color(0.7f, 1.8f, 0.8f), speed);

        /// <summary>A dull flash - a hit that was blocked.</summary>
        public void PlayBlockFlash(float speed = 1f) => FlashTint(new Color(1.6f, 1.6f, 1.8f), speed);

        private Color BaseTint => _downed ? DownedTint : Colors.White;

        private void FlashTint(Color flash, float speed)
        {
            _tintTween?.Kill();
            _hitbox.Modulate = flash;
            _tintTween = CreateTween();
            _tintTween.SetSpeedScale(speed);
            _tintTween.TweenProperty(_hitbox, "modulate", BaseTint, 0.3f);
        }

        private void RestartMove(float speed)
        {
            _moveTween?.Kill();
            _layout.Position = _layoutRestPosition;
            _moveTween = CreateTween();
            _moveTween.SetSpeedScale(speed);
        }

        private void UpdatePopupVisibility()
        {
            _detailPopup.Visible = _hovering || _selected;
        }
    }
}
