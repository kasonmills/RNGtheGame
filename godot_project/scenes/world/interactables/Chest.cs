using System.Collections.Generic;
using System.Linq;
using Godot;
using GameLogic.Items;
using RNGtheGame.Godot.Autoload;

namespace RNGtheGame.Godot.Scenes.World
{
    /// <summary>
    /// A treasure chest. The first Interact opens it: the backend rolls the chest loot table
    /// (GameManager.TriggerLootEvent - gold plus items, through the player's RNG) and puts it
    /// in the bag; this only shows what happened. Anything that didn't fit because the bag
    /// was full stays in the chest, and interacting again tries to take it.
    ///
    /// Placeholder look (drawn in code, like Obstacle) until the chest sprite exists.
    /// Opened chests are remembered by ChestId in WorldSession for this play session (so a
    /// fight doesn't close them); not in the save file yet.
    /// </summary>
    [Tool]
    public partial class Chest : Interactable
    {
        private static readonly Color WoodColor = new(0.55f, 0.33f, 0.16f);
        private static readonly Color BandColor = new(0.78f, 0.62f, 0.22f);

        private bool _opened;
        private List<Item> _leftBehind = new();

        /// <summary>Unique within the game, e.g. "test_area_chest_1" - for remembering it was opened.</summary>
        [Export] public string ChestId { get; set; } = "";

        public Chest()
        {
            Size = new Vector2(72, 52);
        }

        public bool IsOpen => _opened;

        public override void _Ready()
        {
            // Opened earlier this session (before a fight reloaded the world)? Stay open,
            // sharing the remembered list so taking items later updates the memory too
            if (!Engine.IsEditorHint() && ChestId != "" && WorldSession.OpenedChests.TryGetValue(ChestId, out var left))
            {
                _opened = true;
                _leftBehind = left;
            }
            base._Ready();
        }

        public override string PromptText => _opened ? "Take the rest" : "Open";

        public override bool CanInteract => !_opened || _leftBehind.Count > 0;

        public override void Interact(PlayerActor player)
        {
            if (!CanInteract) return;

            if (_opened) TakeLeftBehind();
            else Open();

            RefreshPrompt();
            QueueRedraw();
        }

        private void Open()
        {
            _opened = true;
            var loot = Game.Manager.TriggerLootEvent();
            _leftBehind.AddRange(loot.ItemsLeftBehind);
            if (ChestId != "") WorldSession.OpenedChests[ChestId] = _leftBehind;

            var found = new List<string>();
            if (loot.Gold > 0) found.Add($"{loot.Gold} gold");
            found.AddRange(loot.Items.Select(Describe));
            RaiseMessage(found.Count == 0 ? "The chest is empty." : $"Found {string.Join(", ", found)}!");

            if (loot.ItemsLeftBehind.Count > 0)
                RaiseMessage($"Your bag is full - {string.Join(", ", loot.ItemsLeftBehind.Select(Describe))} stayed in the chest.");

            PlayOpenFlash();
        }

        private void TakeLeftBehind()
        {
            var taken = new List<Item>();
            foreach (var item in _leftBehind.ToList())
            {
                if (Game.Player.AddToInventory(item))
                {
                    _leftBehind.Remove(item);
                    taken.Add(item);
                }
            }

            if (taken.Count > 0) RaiseMessage($"Took {string.Join(", ", taken.Select(Describe))}.");
            if (_leftBehind.Count > 0) RaiseMessage("Your bag is still too full.");
        }

        private static string Describe(Item item) =>
            item.Quantity > 1 ? $"{item.Name} x{item.Quantity}" : item.Name;

        private void PlayOpenFlash()
        {
            Modulate = new Color(1.8f, 1.7f, 1.3f);
            CreateTween().TweenProperty(this, "modulate", Colors.White, 0.35f);
        }

        public override void _Draw()
        {
            var half = Size / 2f;
            var body = new Rect2(-half, Size);
            var outline = WoodColor.Darkened(0.5f);

            if (!_opened)
            {
                // Closed: wooden box, a lid line a third of the way down, metal bands, a lock
                DrawRect(body, WoodColor);
                float lidY = -half.Y + Size.Y * 0.35f;
                DrawLine(new Vector2(-half.X, lidY), new Vector2(half.X, lidY), outline, 3f);
                DrawRect(new Rect2(-half.X + 10, -half.Y, 8, Size.Y), BandColor);
                DrawRect(new Rect2(half.X - 18, -half.Y, 8, Size.Y), BandColor);
                DrawRect(new Rect2(-7, lidY - 6, 14, 14), BandColor.Lightened(0.2f));
                DrawRect(body, outline, filled: false, width: 3f);
            }
            else
            {
                // Open: lid tipped back above the box, dark inside, a glint if loot is left
                var lid = new Rect2(-half.X, -half.Y - 18, Size.X, 18);
                DrawRect(lid, WoodColor.Darkened(0.15f));
                DrawRect(lid, outline, filled: false, width: 3f);
                DrawRect(body, WoodColor);
                DrawRect(new Rect2(-half.X + 6, -half.Y + 4, Size.X - 12, Size.Y * 0.4f), new Color(0.12f, 0.08f, 0.05f));
                if (_leftBehind.Count > 0)
                    DrawCircle(new Vector2(0, -half.Y + 4 + Size.Y * 0.2f), 6f, BandColor.Lightened(0.4f));
                DrawRect(body, outline, filled: false, width: 3f);
            }

            DrawHighlight();
        }
    }
}
