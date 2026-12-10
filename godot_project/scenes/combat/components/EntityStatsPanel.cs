using Godot;
using GameLogic.Entities;
using GameLogic.Entities.NPCs.Companions;
using GameLogic.Entities.Player;

namespace RNGtheGame.Godot.Scripts
{
    // The always-visible Level/HP-number/HP-bar/EXP readout for one combatant, kept in
    // its own box below the portraits (CombatSceneController keeps one of these and one
    // EntitySlot per entity in step together). EXP only exists for the player and
    // companions - an enemy's ExpLabel is hidden (EnemyBase has no Experience).
    public partial class EntityStatsPanel : Control
    {
        private Label _nameLabel = null!;
        private Label _levelLabel = null!;
        private Label _hpNumberLabel = null!;
        private ProgressBar _miniHpBar = null!;
        private Label _expLabel = null!;

        private Entity? _entity;
        private int _shownHealth;
        private Tween? _hpTween;

        public override void _Ready()
        {
            _nameLabel = GetNode<Label>("%NameLabel");
            _levelLabel = GetNode<Label>("%LevelLabel");
            _hpNumberLabel = GetNode<Label>("%HpNumberLabel");
            _miniHpBar = GetNode<ProgressBar>("%MiniHPBar");
            _expLabel = GetNode<Label>("%ExpLabel");
        }

        public void Bind(Entity entity)
        {
            _entity = entity;
            _expLabel.Visible = entity is Player || entity is CompanionBase;
            Refresh();
        }

        // Snap to the bound entity's real, current HP/level/XP (after playback finishes,
        // or when first bound)
        public void Refresh()
        {
            if (_entity == null)
                return;

            // Re-read every time: enemies get their full name ("Grik the Goblin") when the
            // fight starts, after this panel was bound. Long names end in "..." - the
            // tooltip has the whole thing.
            _nameLabel.Text = _entity.Name;
            _nameLabel.TooltipText = _entity.Name;

            _hpTween?.Kill();
            _shownHealth = Mathf.Max(0, _entity.Health);
            _miniHpBar.MaxValue = _entity.MaxHealth;
            _miniHpBar.Value = _shownHealth;
            _hpNumberLabel.Text = $"{_shownHealth}/{_entity.MaxHealth} HP";
            _levelLabel.Text = $"Lv. {_entity.Level}";

            _expLabel.Text = _entity switch
            {
                Player player => $"EXP: {player.Experience}/{player.ExperienceToNextLevel}",
                CompanionBase companion => $"EXP: {companion.Experience}/{companion.ExperienceToNextLevel}",
                _ => _expLabel.Text,
            };
        }

        /// <summary>
        /// Slide the bar and count the HP number to <paramref name="health"/> - the value
        /// the combat playback has reached, which can be behind the entity's real HP.
        /// </summary>
        public void AnimateHealth(int health, int maxHealth, float speed = 1f)
        {
            health = Mathf.Max(0, health);
            _miniHpBar.MaxValue = maxHealth;

            _hpTween?.Kill();
            _hpTween = CreateTween().SetParallel();
            _hpTween.SetSpeedScale(speed);
            _hpTween.TweenProperty(_miniHpBar, "value", (double)health, 0.35f)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            _hpTween.TweenMethod(Callable.From<int>(hp =>
                {
                    _shownHealth = hp;
                    _hpNumberLabel.Text = $"{hp}/{maxHealth} HP";
                }), _shownHealth, health, 0.35f);
        }
    }
}
