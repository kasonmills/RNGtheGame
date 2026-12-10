using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using GameLogic.Entities.NPCs;
using GameLogic.Items;
using RNGtheGame.Godot.Autoload;

namespace RNGtheGame.Godot.Scripts
{
    // Reads Game.Manager.CurrentShop (set by GameManager.OpenShop before this scene is
    // pushed). Rows are built as plain buttons rather than the shared ItemSlot component,
    // which is still an empty stub - swap in once that's designed.
    public partial class ShopScreen : Control
    {
        private Label _shopNameLabel = null!;
        private Label _goldLabel = null!;
        private Button _closeButton = null!;
        private VBoxContainer _buyList = null!;
        private VBoxContainer _sellList = null!;

        private ShopKeeper? _shop;

        public override void _Ready()
        {
            _shopNameLabel = GetNode<Label>("%ShopNameLabel");
            _goldLabel = GetNode<Label>("%GoldLabel");
            _closeButton = GetNode<Button>("%CloseButton");
            _buyList = GetNode<VBoxContainer>("%BuyList");
            _sellList = GetNode<VBoxContainer>("%SellList");

            _closeButton.Pressed += () => Game.Manager.CloseShop();

            _shop = Game.Manager.CurrentShop;
            Refresh();
        }

        private void Refresh()
        {
            if (_shop == null)
                return;

            _shopNameLabel.Text = _shop.Name;
            _goldLabel.Text = $"Gold: {Game.Player.Gold}";

            RebuildList(_buyList, _shop.ShopInventory, item =>
            {
                int price = _shop.CalculateBuyPrice(item);
                return ($"{item.GetDisplayName()} - {price}g", () =>
                {
                    _shop.BuyItem(Game.Player, item);
                    Refresh();
                });
            });

            var sellable = Game.Player.Inventory.Items.Where(i => i.Category != ItemCategory.QuestItem).ToList();
            RebuildList(_sellList, sellable, item =>
            {
                int price = _shop.CalculateSellPrice(item);
                return ($"{item.GetDisplayName()} - {price}g", () =>
                {
                    _shop.SellItem(Game.Player, item);
                    Refresh();
                });
            });
        }

        private static void RebuildList<T>(VBoxContainer list, List<T> items, Func<T, (string Text, Action OnPressed)> describe)
        {
            foreach (Node child in list.GetChildren())
            {
                list.RemoveChild(child);
                child.QueueFree();
            }

            foreach (var item in items)
            {
                var (text, onPressed) = describe(item);
                var button = new Button { Text = text };
                button.Pressed += onPressed;
                list.AddChild(button);
            }
        }
    }
}
