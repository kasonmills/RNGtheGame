using System.Collections.Generic;
using System.Linq;
using Godot;
using GameLogic.Combat;
using GameLogic.Entities;
using GameLogic.Entities.Enemies;
using GameLogic.Entities.Enemies.EnemyTypes;
using GameLogic.Entities.NPCs.Companions;
using GameLogic.Entities.Player;
using GameLogic.Core;
using GameLogic.Items;
using GameLogic.Systems;
using RNGtheGame.Godot.Autoload;

namespace RNGtheGame.Godot.Scripts
{
    // First real combat scene, driven by the actual (non-blocking, event-driven)
    // CombatManager -- no bypassing it this time. See CombatManager's own
    // TODO-GODOT comments for the integration contract this follows.
    //
    // Playback (decided 2026-11-23, built 2026-12-05): CombatManager runs every
    // computer-controlled turn in one go and raises its events as it goes. This scene
    // queues those events (and the log lines, in the same order) and plays them back one
    // after another with a pause for each - a lunge, a damage number, a health bar
    // sliding down. The action buttons only come back once the queue is empty. Because
    // the fight is already ahead of the animations, the HP shown is tracked here per
    // combatant from the events' amounts, then snapped to the real values at the end.
    //
    // Two ways in (2026-12-12):
    //  - The real game (GameState.Combat, e.g. an overworld enemy touched): binds to the
    //    game's own fight (Game.Combat), builds the slots when it starts, and keeps this
    //    screen up after the fight - which the backend ends, and leaves Combat, before any
    //    of it has played - until the player presses Continue (SceneRouter hold).
    //  - Run on its own (F6): builds its own test fight, with a Reset button.
    public partial class CombatSceneController : Control
    {
        private static readonly PackedScene EntitySlotScene =
            GD.Load<PackedScene>("res://scenes/combat/components/entity_slot.tscn");
        private static readonly PackedScene EntityStatsPanelScene =
            GD.Load<PackedScene>("res://scenes/combat/components/entity_stats_panel.tscn");

        private static readonly float[] PlaybackSpeeds = { 1f, 2f, 4f };

        private Control _partyRow = null!;
        private VBoxContainer _enemyRow = null!;
        private Control _partyStats = null!;
        private Control _enemyStats = null!;
        private RichTextLabel _log = null!;
        private Control _fxLayer = null!;
        private Button _attackButton = null!;
        private Button _defendButton = null!;
        private Button _fleeButton = null!;
        private Button _resetButton = null!;
        private Button _speedButton = null!;

        private RNGManager _rng = null!;
        private CombatManager _combatManager = null!;
        private readonly Dictionary<Entity, EntitySlot> _slots = new();
        private readonly Dictionary<Entity, EntityStatsPanel> _statsPanels = new();
        private bool _lastLogLineBlank = true;
        private int _partyMemberCount;

        private EnemyBase? _selectedTarget;

        // ----- Playback state -----
        private readonly Queue<PlaybackStep> _queue = new();
        private readonly Dictionary<Entity, int> _shownHealth = new();
        private readonly Dictionary<Entity, int> _joinedHealth = new();
        private bool _playing;
        private int _fightGeneration;   // Bumped on reset, so a running playback loop knows to stop
        private int _speedIndex;
        private float Speed => PlaybackSpeeds[_speedIndex];

        // ----- Real game fight -----
        private bool _realFight;        // Bound to Game.Combat rather than a test fight
        private bool _fightOver;        // CombatEnded has been played
        private System.Action<string>? _onCombatMessage;

        /// <summary>One thing to play: a combat event or a line for the log.</summary>
        private readonly record struct PlaybackStep(CombatEvent? Event, string? LogLine);

        public override void _Ready()
        {
            _partyRow = GetNode<Control>("%PartyRow");
            _enemyRow = GetNode<VBoxContainer>("%EnemyRow");
            _partyStats = GetNode<Control>("%PartyStats");
            _enemyStats = GetNode<Control>("%EnemyStats");
            _log = GetNode<RichTextLabel>("%CombatLog");
            _fxLayer = GetNode<Control>("%FxLayer");
            _attackButton = GetNode<Button>("%AttackButton");
            _defendButton = GetNode<Button>("%DefendButton");
            _fleeButton = GetNode<Button>("%FleeButton");
            _resetButton = GetNode<Button>("%ResetButton");
            _speedButton = GetNode<Button>("%SpeedButton");

            _attackButton.Pressed += OnAttackPressed;
            _defendButton.Pressed += OnDefendPressed;
            _fleeButton.Pressed += OnFleePressed;
            _resetButton.Pressed += OnResetOrContinuePressed;
            _speedButton.Pressed += CycleSpeed;
            UpdateSpeedButton();

            _realFight = Game.Manager != null && Game.Manager.CurrentState == GameState.Combat;
            if (_realFight)
                BindToGameFight();
            else
                StartNewFight();
        }

        public override void _ExitTree()
        {
            // The game's CombatManager outlives this screen - stop listening to it
            if (_combatManager != null)
            {
                _combatManager.CombatEventOccurred -= OnCombatEventRaised;
                if (_onCombatMessage != null) _combatManager.CombatMessage -= _onCombatMessage;
            }
        }

        /// <summary>
        /// The real game's fight: GameManager changes to Combat (which opened this screen)
        /// just before starting the fight, so listen now and build the slots on CombatStarted.
        /// </summary>
        private void BindToGameFight()
        {
            _resetButton.Visible = false;
            _resetButton.Text = "Continue";
            SceneRouter.Instance.HoldScreen(this);

            _combatManager = Game.Combat;
            _onCombatMessage = line => Enqueue(new PlaybackStep(null, line));
            _combatManager.CombatMessage += _onCombatMessage;
            _combatManager.CombatEventOccurred += OnCombatEventRaised;
            SetActionButtonsEnabled(false);
            FadeInFromBlack();
        }

        private void OnResetOrContinuePressed()
        {
            if (!_realFight)
            {
                StartNewFight();
                return;
            }
            // Back to wherever the game went when the fight ended (the overworld, or game over)
            _resetButton.Disabled = true;
            SceneRouter.Instance.ReleaseHold(this);
        }

        private void FadeInFromBlack()
        {
            var black = new ColorRect { Color = Colors.Black, MouseFilter = MouseFilterEnum.Ignore };
            AddChild(black);
            black.SetAnchorsPreset(LayoutPreset.FullRect);
            var tween = black.CreateTween();
            tween.TweenProperty(black, "modulate:a", 0f, 0.4f);
            tween.TweenCallback(Callable.From(black.QueueFree));
        }

        // The slots for a fight the game started (the test fight builds its own up front)
        private void BuildSlotsForGameFight()
        {
            foreach (var member in _combatManager.Party) AddSlot(member, isParty: true);
            foreach (var enemy in _combatManager.Enemies) AddSlot(enemy, isParty: false);
        }

        private void StartNewFight()
        {
            // A reset mid-fight never reaches CombatManager's own EndCombat(), which is what
            // normally unsubscribes it from the static GameLog.MessageLogged event. Without
            // this, the old instance stays subscribed forever and keeps relaying every future
            // message into this scene's log through its still-attached handler -
            // one extra duplicate per past reset.
            _combatManager?.AbandonCombat();

            // Stop any playback still running for the old fight
            _fightGeneration++;
            _queue.Clear();
            _playing = false;

            _rng = new RNGManager();
            _slots.Clear();
            _statsPanels.Clear();
            _shownHealth.Clear();
            _joinedHealth.Clear();
            _partyMemberCount = 0;
            // RemoveChild before QueueFree so the old slots are gone from the tree
            // immediately - QueueFree alone only frees them at end of frame, which left
            // them counted (and so threw off the new slots' quadrant indices) below.
            foreach (var container in new[] { _partyRow, _enemyRow, _partyStats, _enemyStats, _fxLayer })
            {
                foreach (Node child in container.GetChildren()) { container.RemoveChild(child); child.QueueFree(); }
            }
            _selectedTarget = null;
            _log.Clear();
            _lastLogLineBlank = true;

            var player = new Player("Hero", PlayerClass.Warrior);
            player.EquipWeapon(ItemDatabase.GetWeapon("Rusty Sword", 1));
            AddSlot(player, isParty: true);

            // Testing companions so far: Chance (aggressive, unarmed), Felicity (supportive
            // healer), Risk (defensive tank) - covers the three AI styles currently in use.
            var companions = new List<CompanionBase> { new CompanionChance(1), new CompanionFelicity(1), new CompanionRisk(1) };
            foreach (var companion in companions)
            {
                companion.JoinParty();
                AddSlot(companion, isParty: true);
            }

            var enemies = new List<EnemyBase> { new Goblin(1), new Goblin(1) };
            foreach (var enemy in enemies)
            {
                BoostForLongerTestFight(enemy);
                AddSlot(enemy, isParty: false);
            }

            _combatManager = new CombatManager(_rng);
            _combatManager.CombatMessage += line => Enqueue(new PlaybackStep(null, line));
            _combatManager.CombatEventOccurred += OnCombatEventRaised;

            SetActionButtonsEnabled(false);
            _combatManager.StartCombat(player, enemies, companions.Cast<Entity>().ToList());
        }

        // Dev-only: a real level-1 Goblin (15 HP, 2-5 dmg) dies in 2-3 hits, too short to
        // watch the UI/turn order/log work. Bumped here rather than in GameLogic.Goblin so
        // this scene's tuning never leaks into the real balance or the backend tests.
        private static void BoostForLongerTestFight(EnemyBase enemy)
        {
            enemy.MaxHealth = 132;
            enemy.Health = enemy.MaxHealth;
            enemy.MinDamage = 4;
            enemy.MaxDamage = 9;
            enemy.Defense = 15;
        }

        private EntitySlot AddSlot(Entity entity, bool isParty)
        {
            var row = isParty ? _partyRow : (Control)_enemyRow;
            var slot = EntitySlotScene.Instantiate<EntitySlot>();
            slot.HitboxColor = entity switch
            {
                Player => new Color(0.3f, 0.5f, 0.9f),
                _ when isParty => new Color(0.4f, 0.7f, 0.6f),
                _ => new Color(0.85f, 0.3f, 0.3f),
            };
            slot.FacingDirection = isParty ? 1 : -1;
            row.AddChild(slot);
            slot.Bind(entity);
            _slots[entity] = slot;
            _shownHealth[entity] = entity.Health;

            if (isParty)
                CenterInPartyQuadrant(slot, _partyMemberCount++);
            else
                slot.Selected += OnEnemySlotSelected;

            var statsRow = isParty ? _partyStats : _enemyStats;
            var statsPanel = EntityStatsPanelScene.Instantiate<EntityStatsPanel>();
            statsRow.AddChild(statsPanel);
            statsPanel.Bind(entity);
            _statsPanels[entity] = statsPanel;

            return slot;
        }

        // The party box holds exactly 4 slots (player + 3 companions), arranged as a 2x2
        // formation. Rather than let a container auto-pack them into a corner, each slot
        // is anchored to the midpoint of its own quadrant and offset by half its own size,
        // so it stays centered in that quadrant no matter how big the party box is.
        private static void CenterInPartyQuadrant(EntitySlot slot, int index)
        {
            float centerXFraction = index % 2 == 0 ? 0.25f : 0.75f;
            float centerYFraction = index / 2 == 0 ? 0.25f : 0.75f;

            slot.AnchorLeft = slot.AnchorRight = centerXFraction;
            slot.AnchorTop = slot.AnchorBottom = centerYFraction;

            Vector2 size = slot.CustomMinimumSize;
            slot.OffsetLeft = -size.X / 2f;
            slot.OffsetRight = size.X / 2f;
            slot.OffsetTop = -size.Y / 2f;
            slot.OffsetBottom = size.Y / 2f;
        }

        // ------------------------------------------------------------------
        // Player input
        // ------------------------------------------------------------------

        private void OnEnemySlotSelected(EntitySlot slot)
        {
            if (slot.BoundEntity is not EnemyBase enemy || _combatManager.IsOutOfFight(enemy))
                return;

            _selectedTarget = enemy;
            UpdateTargetHighlight();
        }

        private void UpdateTargetHighlight()
        {
            foreach (var enemy in _combatManager.Enemies)
            {
                if (_slots.TryGetValue(enemy, out var enemySlot))
                    enemySlot.SetSelected(enemy == _selectedTarget);
            }
        }

        private EnemyBase? ResolveTarget()
        {
            if (_selectedTarget != null && !_combatManager.IsOutOfFight(_selectedTarget))
                return _selectedTarget;

            return _combatManager.Enemies.FirstOrDefault(enemy => !_combatManager.IsOutOfFight(enemy));
        }

        private void OnAttackPressed()
        {
            var actor = _combatManager.CurrentActor;
            var target = ResolveTarget();
            if (actor == null || target == null) return;
            Submit(GameLogic.Combat.CombatAction.Attack(actor, target));
        }

        private void OnDefendPressed()
        {
            var actor = _combatManager.CurrentActor;
            if (actor == null) return;
            Submit(GameLogic.Combat.CombatAction.Defend(actor));
        }

        private void OnFleePressed()
        {
            var actor = _combatManager.CurrentActor;
            if (actor == null) return;
            Submit(GameLogic.Combat.CombatAction.Flee(actor));
        }

        private void Submit(GameLogic.Combat.CombatAction action)
        {
            // Everything this causes arrives as events and plays back before the buttons
            // come back (or comes straight back if the action was refused)
            SetActionButtonsEnabled(false);
            if (!_combatManager.SubmitPlayerAction(action) && !_playing)
                UpdateActionAvailability();
        }

        private void UpdateActionAvailability()
        {
            SetActionButtonsEnabled(!_playing && _combatManager.IsWaitingForPlayerAction);
        }

        private void SetActionButtonsEnabled(bool enabled)
        {
            _attackButton.Disabled = !enabled;
            _defendButton.Disabled = !enabled;
            _fleeButton.Disabled = !enabled;
        }

        private void CycleSpeed()
        {
            _speedIndex = (_speedIndex + 1) % PlaybackSpeeds.Length;
            UpdateSpeedButton();
        }

        private void UpdateSpeedButton() => _speedButton.Text = $"Speed: {Speed:0}x";

        // ------------------------------------------------------------------
        // Playback
        // ------------------------------------------------------------------

        /// <summary>
        /// Runs the moment CombatManager raises an event - while the fight is still being
        /// worked out, before any playback. The few things that must be read at exactly
        /// this point (not later, when the fight has moved on) are read here.
        /// </summary>
        private void OnCombatEventRaised(CombatEvent e)
        {
            switch (e.Type)
            {
                // Difficulty scaling has changed the enemies' stats inside StartCombat, and
                // no turn has been taken yet: this is everyone's true starting HP.
                case CombatEventType.CombatStarted:
                    if (_realFight && _slots.Count == 0)
                        BuildSlotsForGameFight();
                    foreach (var (entity, slot) in _slots)
                    {
                        _shownHealth[entity] = entity.Health;
                        slot.Refresh();
                        if (_statsPanels.TryGetValue(entity, out var panel)) panel.Refresh();
                    }
                    break;

                // A summoned enemy's HP as it arrives (it may be hit later in this batch)
                case CombatEventType.EnemyJoined when e.Target != null:
                    _joinedHealth[e.Target] = e.Target.Health;
                    break;
            }

            Enqueue(new PlaybackStep(e, null));
        }

        private void Enqueue(PlaybackStep step)
        {
            _queue.Enqueue(step);
            if (!_playing)
            {
                _playing = true;
                PlayQueue();
            }
        }

        /// <summary>
        /// Play every queued step in order, waiting after each for as long as its animation
        /// needs. Starts a frame late so CombatManager has finished raising this batch
        /// before anything is drawn.
        /// </summary>
        private async void PlayQueue()
        {
            int generation = _fightGeneration;
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

            while (generation == _fightGeneration && _queue.Count > 0)
            {
                var step = _queue.Dequeue();
                float wait = step.Event != null ? PlayEvent(step.Event) : AppendLog(step.LogLine!);
                if (wait > 0)
                {
                    await ToSignal(GetTree().CreateTimer(wait / Speed), SceneTreeTimer.SignalName.Timeout);
                }
            }

            if (generation != _fightGeneration)
                return;

            _playing = false;
            SyncToRealState();
            UpdateActionAvailability();

            // Everything has played, outcome banner included - now the player can leave
            if (_realFight && _fightOver)
                _resetButton.Visible = true;
        }

        /// <summary>Show one event; returns how long to wait before the next step.</summary>
        private float PlayEvent(CombatEvent e)
        {
            var actorSlot = SlotOf(e.Actor);
            var targetSlot = SlotOf(e.Target);

            switch (e.Type)
            {
                case CombatEventType.RoundStarted:
                    ShowBanner($"Round {e.Round}", new Color(1f, 0.95f, 0.8f), 0.9f);
                    return 0.7f;

                case CombatEventType.TurnStarted:
                case CombatEventType.WaitingForInput:
                    SetActiveSlot(e.Actor);
                    return e.Type == CombatEventType.TurnStarted ? 0.25f : 0f;

                case CombatEventType.TurnSkipped:
                    SetActiveSlot(e.Actor);
                    Float(actorSlot, e.Message ?? "Skipped", FloatingText.Style.Muted);
                    return 0.45f;

                case CombatEventType.EndOfRoundTurnAdded:
                    Float(actorSlot, "Bonus turn!", FloatingText.Style.Info);
                    return 0.45f;

                case CombatEventType.ActionRejected:
                    AppendLog($"[color=#ff8080]{e.Message}[/color]");
                    return 0f;

                case CombatEventType.AttackLanded:
                    actorSlot?.PlayLunge(Speed);
                    if (e.IsCritical)
                        Float(targetSlot, "CRITICAL!", FloatingText.Style.Critical, yOffset: -22);
                    return 0.3f;

                case CombatEventType.AttackMissed:
                    actorSlot?.PlayLunge(Speed);
                    Float(targetSlot, "Miss", FloatingText.Style.Info);
                    return 0.55f;

                case CombatEventType.AttackEvaded:
                    actorSlot?.PlayLunge(Speed);
                    targetSlot?.PlayDodge(Speed);
                    Float(targetSlot, "Evaded!", FloatingText.Style.Info);
                    return 0.55f;

                case CombatEventType.AttackBlocked:
                    actorSlot?.PlayLunge(Speed);
                    targetSlot?.PlayBlockFlash(Speed);
                    Float(targetSlot, "Blocked", FloatingText.Style.Muted);
                    return 0.55f;

                case CombatEventType.ShieldBlocked:
                    targetSlot?.PlayBlockFlash(Speed);
                    Float(targetSlot, $"Shield -{e.Amount}", FloatingText.Style.Info);
                    return 0.4f;

                case CombatEventType.AttackJoined:
                    Float(actorSlot, "Joins in!", FloatingText.Style.Info);
                    return 0.35f;

                case CombatEventType.AbilityUsed:
                    actorSlot?.PlayHop(Speed);
                    Float(actorSlot, e.Ability?.Name ?? "Ability", FloatingText.Style.Critical, yOffset: -30);
                    return 0.6f;

                case CombatEventType.SpellCast:
                    actorSlot?.PlayHop(Speed);
                    string spellName = e.Spell != null ? GameLogic.Magic.Spells.Get(e.Spell.Value).Name : "Spell";
                    Float(actorSlot, spellName, FloatingText.Style.Status, yOffset: -30);
                    return 0.6f;

                case CombatEventType.ItemUsed:
                    actorSlot?.PlayHop(Speed);
                    Float(actorSlot, e.Item?.Name ?? "Item", FloatingText.Style.Info, yOffset: -30);
                    return 0.5f;

                case CombatEventType.Damaged:
                    ChangeShownHealth(e.Target, -e.Amount);
                    targetSlot?.PlayHit(heavy: e.Amount >= MaxHealthOf(e.Target) / 4, Speed);
                    Float(targetSlot, $"-{e.Amount}", FloatingText.Style.Damage);
                    return 0.5f;

                case CombatEventType.Healed:
                    ChangeShownHealth(e.Target, e.Amount);
                    targetSlot?.PlayHealGlow(Speed);
                    Float(targetSlot, $"+{e.Amount}", FloatingText.Style.Heal);
                    return 0.5f;

                case CombatEventType.Defeated:
                    if (e.Target != null) SetShownHealth(e.Target, 0);
                    targetSlot?.SetDowned(true, animate: true, Speed);
                    Float(targetSlot, "Down!", FloatingText.Style.Muted, yOffset: 30);
                    if (e.Target == _selectedTarget)
                    {
                        _selectedTarget = null;
                        UpdateTargetHighlight();
                    }
                    return 0.6f;

                case CombatEventType.Revived:
                    if (e.Target != null) SetShownHealth(e.Target, e.Amount);
                    targetSlot?.SetDowned(false, animate: true, Speed);
                    targetSlot?.PlayHealGlow(Speed);
                    Float(targetSlot, "Revived!", FloatingText.Style.Heal);
                    return 0.6f;

                case CombatEventType.EnemyJoined:
                    if (e.Target != null && !_slots.ContainsKey(e.Target))
                    {
                        var joined = AddSlot(e.Target, isParty: false);
                        int arrivedWith = _joinedHealth.TryGetValue(e.Target, out var hp) ? hp : e.Target.MaxHealth;
                        _shownHealth[e.Target] = arrivedWith;
                        joined.ShowHealth(arrivedWith, e.Target.MaxHealth);
                        if (_statsPanels.TryGetValue(e.Target, out var joinedPanel))
                            joinedPanel.AnimateHealth(arrivedWith, e.Target.MaxHealth, 100f);
                        joined.Modulate = new Color(1, 1, 1, 0);
                        var fadeIn = joined.CreateTween();
                        fadeIn.SetSpeedScale(Speed);
                        fadeIn.TweenProperty(joined, "modulate:a", 1f, 0.4f);
                        // Its slot exists only after this frame's layout pass
                        Callable.From(() => Float(joined, "Joins the fight!", FloatingText.Style.Info)).CallDeferred();
                    }
                    return 0.6f;

                case CombatEventType.DefendStarted:
                    actorSlot?.SetDefending(true);
                    Float(actorSlot, "Defend", FloatingText.Style.Info);
                    return 0.45f;

                case CombatEventType.DefendEnded:
                    actorSlot?.SetDefending(false);
                    return 0f;

                case CombatEventType.EffectApplied:
                    Float(targetSlot, $"+{e.EffectName}", FloatingText.Style.Status, yOffset: 25);
                    return 0.3f;

                case CombatEventType.EffectRemoved:
                    Float(targetSlot, $"-{e.EffectName}", FloatingText.Style.Muted, yOffset: 25);
                    return 0.15f;

                case CombatEventType.FleeSucceeded:
                    if (e.Actor is EnemyBase)
                    {
                        actorSlot?.SetDowned(true, animate: true, Speed);
                        Float(actorSlot, "Fled!", FloatingText.Style.Muted);
                    }
                    else
                    {
                        Float(actorSlot, "Escaped!", FloatingText.Style.Info);
                    }
                    return 0.6f;

                case CombatEventType.FleeFailed:
                    Float(actorSlot, "Can't escape!", FloatingText.Style.Muted);
                    return 0.5f;

                case CombatEventType.Repositioned:
                    Float(actorSlot, "Moved", FloatingText.Style.Muted);
                    return 0.3f;

                case CombatEventType.CombatEnded:
                    _fightOver = true;
                    SetActiveSlot(null);
                    ShowOutcomeBanner(e.Message);
                    return 0.5f;

                default:
                    return 0f;
            }
        }

        private EntitySlot? SlotOf(Entity? entity) =>
            entity != null && _slots.TryGetValue(entity, out var slot) ? slot : null;

        private static int MaxHealthOf(Entity? entity) => entity?.MaxHealth ?? 1;

        private void SetActiveSlot(Entity? active)
        {
            foreach (var (entity, slot) in _slots)
                slot.SetActive(entity == active);
        }

        private void ChangeShownHealth(Entity? entity, int delta)
        {
            if (entity == null) return;
            int current = _shownHealth.TryGetValue(entity, out var hp) ? hp : entity.Health;
            SetShownHealth(entity, Mathf.Clamp(current + delta, 0, entity.MaxHealth));
        }

        private void SetShownHealth(Entity entity, int health)
        {
            _shownHealth[entity] = health;
            SlotOf(entity)?.ShowHealth(health, entity.MaxHealth);
            if (_statsPanels.TryGetValue(entity, out var panel))
                panel.AnimateHealth(health, entity.MaxHealth, Speed);
        }

        /// <summary>
        /// After playback: snap every slot and panel to the real state, in case anything
        /// changed without an event (level ups, max HP changes) or a shown number drifted.
        /// </summary>
        private void SyncToRealState()
        {
            foreach (var (entity, slot) in _slots)
            {
                _shownHealth[entity] = entity.Health;
                slot.Refresh();
                if (_combatManager.HasFled(entity)) slot.SetDowned(true, animate: false);
                slot.SetDefending(_combatManager.IsDefending(entity));
                if (_statsPanels.TryGetValue(entity, out var panel))
                    panel.Refresh();
            }

            SetActiveSlot(_combatManager.IsWaitingForPlayerAction ? _combatManager.CurrentActor : null);
            if (_selectedTarget != null && _combatManager.IsOutOfFight(_selectedTarget))
                _selectedTarget = null;
            UpdateTargetHighlight();
        }

        private void Float(EntitySlot? slot, string text, FloatingText.Style style, float yOffset = 0)
        {
            if (slot == null || !IsInstanceValid(slot)) return;
            FloatingText.Spawn(_fxLayer, slot.FxAnchor + new Vector2(0, yOffset), text, style, Speed);
        }

        /// <summary>A big line of text across the middle of the screen that fades away.</summary>
        private void ShowBanner(string text, Color color, float holdSeconds, bool stays = false)
        {
            var banner = new Label
            {
                Text = text,
                MouseFilter = MouseFilterEnum.Ignore,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                LabelSettings = new LabelSettings
                {
                    FontSize = stays ? 96 : 64,
                    FontColor = color,
                    OutlineSize = 14,
                    OutlineColor = new Color(0, 0, 0, 0.9f),
                    ShadowColor = new Color(0, 0, 0, 0.5f),
                    ShadowOffset = new Vector2(3, 5),
                },
            };
            _fxLayer.AddChild(banner);
            banner.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
            banner.Size = banner.GetMinimumSize();
            banner.Position = (_fxLayer.Size - banner.Size) / 2f + new Vector2(0, 60); // Below the log box
            banner.PivotOffset = banner.Size / 2f;

            banner.Modulate = new Color(1, 1, 1, 0);
            banner.Scale = new Vector2(0.85f, 0.85f);
            var tween = banner.CreateTween();
            tween.SetSpeedScale(Speed);
            tween.SetParallel();
            tween.TweenProperty(banner, "modulate:a", 1f, 0.2f);
            tween.TweenProperty(banner, "scale", Vector2.One, 0.25f)
                .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            if (!stays)
            {
                tween.Chain().TweenProperty(banner, "modulate:a", 0f, 0.3f).SetDelay(holdSeconds);
                tween.Chain().TweenCallback(Callable.From(banner.QueueFree));
            }
        }

        private void ShowOutcomeBanner(string? outcomeName)
        {
            System.Enum.TryParse<CombatOutcome>(outcomeName, out var outcome);
            var (text, color) = outcome switch
            {
                CombatOutcome.Won => ("Victory!", new Color(0.55f, 1f, 0.45f)),
                CombatOutcome.Lost => ("Defeat...", new Color(1f, 0.35f, 0.3f)),
                CombatOutcome.PartyFled => ("Escaped", new Color(0.85f, 0.85f, 0.9f)),
                CombatOutcome.OpponentFled => ("They fled!", new Color(1f, 0.9f, 0.5f)),
                CombatOutcome.Surrendered => ("Surrendered", new Color(0.85f, 0.85f, 0.9f)),
                _ => ("Fight over", Colors.White),
            };
            ShowBanner(text, color, 0f, stays: true);
            AppendLog(outcome switch
            {
                CombatOutcome.Won => "[color=lime][b]Victory![/b][/color]",
                CombatOutcome.Lost => "[color=red][b]Defeat...[/b][/color]",
                _ => $"[b]{text}[/b]",
            });
        }

        // ------------------------------------------------------------------
        // Log
        // ------------------------------------------------------------------

        // CombatManager.Log() also feeds the console text game, so it includes lines the
        // Godot log doesn't want (round banners, per-turn HP summaries - hovering an
        // EntitySlot already shows HP). Filtered here, not in CombatManager, so the
        // console/test experience stays unchanged. Returns 0: log lines take no time.
        private float AppendLog(string bbcodeLine)
        {
            var keptLines = new List<string>();
            foreach (var rawLine in bbcodeLine.Split('\n'))
            {
                string trimmed = rawLine.Trim();
                bool isRoundBanner = trimmed.Length > 0 && trimmed.All(c => c == '=');
                bool isRoundNumber = trimmed.StartsWith("ROUND ");
                bool isTurnOrderHeader = trimmed == "Turn Order (by Speed):";
                // The turn order itself already shows relative speed (fastest to slowest),
                // so the numeric listing and per-turn speed-change lines are redundant.
                bool isSpeedListing = trimmed.Contains("(Speed:") || trimmed.Contains("'s speed ");
                bool isHpSummary = trimmed.Contains("'s HP:") || trimmed.StartsWith("Enemies: ");
                bool isRoundFooter = trimmed == "--- End of Round ---" || trimmed == "--- Speed Adjustments for Next Round ---";
                // "X attacks Y!" - shown as the attacker's lunge instead
                bool isAttackAnnouncement = trimmed.Contains(" attacks ") && trimmed.EndsWith("!");
                // "X took Y damage!" - shown as a floating damage number instead
                bool isDamageAmount = trimmed.Contains(" took ") && trimmed.EndsWith(" damage!");
                // Shown as floating "Miss" / "CRITICAL!" text instead
                bool isMissOrCrit = trimmed == "The attack missed!" || trimmed == "CRITICAL HIT!";

                if (isRoundBanner || isRoundNumber || isTurnOrderHeader || isSpeedListing || isHpSummary
                    || isRoundFooter || isAttackAnnouncement || isDamageAmount || isMissOrCrit)
                    continue;

                keptLines.Add(rawLine);
            }

            if (keptLines.Count == 0) return 0f;

            // Collapse any run of blank lines (within this batch or carried over from the
            // previous AppendLog call) down to at most one, so removing lines above doesn't
            // leave stacks of blank lines behind.
            var finalLines = new List<string>();
            foreach (var line in keptLines)
            {
                bool isBlank = line.Trim().Length == 0;
                if (isBlank && _lastLogLineBlank) continue;
                finalLines.Add(line);
                _lastLogLineBlank = isBlank;
            }

            if (finalLines.Count == 0) return 0f;
            _log.AppendText(string.Join("\n", finalLines) + "\n");
            return 0f;
        }
    }
}
