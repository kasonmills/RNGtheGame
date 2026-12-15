using Godot;
using GameLogic.Entities.NPCs;
using RNGtheGame.Godot.Autoload;

namespace RNGtheGame.Godot.Scripts
{
    // Reads Game.Manager.CurrentBlacksmith (set by GameManager.OpenBlacksmith before this
    // scene is pushed). The Enchanting section is a visible placeholder for the
    // blacksmith's apprentice - enchanting doesn't exist in the backend yet, so it has no
    // Pressed handler.
    public partial class BlacksmithScreen : Control
    {
        private Label _nameLabel = null!;
        private Label _goldLabel = null!;
        private Button _closeButton = null!;
        private VBoxContainer _weaponList = null!;
        private VBoxContainer _armorList = null!;

        private Blacksmith? _blacksmith;

        public override void _Ready()
        {
            _nameLabel = GetNode<Label>("%BlacksmithNameLabel");
            _goldLabel = GetNode<Label>("%GoldLabel");
            _closeButton = GetNode<Button>("%CloseButton");
            _weaponList = GetNode<VBoxContainer>("%WeaponList");
            _armorList = GetNode<VBoxContainer>("%ArmorList");

            _closeButton.Pressed += () => Game.Manager.CloseBlacksmith();

            _blacksmith = Game.Manager.CurrentBlacksmith;
            Refresh();
        }

        private void Refresh()
        {
            if (_blacksmith == null)
                return;

            _nameLabel.Text = _blacksmith.Name;
            _goldLabel.Text = $"Gold: {Game.Player.Gold}";

            RebuildWeaponList();
            RebuildArmorList();
        }

        private void RebuildWeaponList()
        {
            foreach (Node child in _weaponList.GetChildren())
            {
                _weaponList.RemoveChild(child);
                child.QueueFree();
            }

            foreach (var weapon in _blacksmith!.GetUpgradableWeapons(Game.Player, Game.Party.RecruitedCompanions))
            {
                int cost = _blacksmith.GetWeaponUpgradeCost(weapon, Game.Player); // 0 while a free upgrade is owed
                var button = new Button { Text = $"{weapon.GetDisplayName()} -> +{weapon.Level + 1} ({cost}g)" };
                button.Pressed += () => { _blacksmith.UpgradeWeapon(Game.Player, weapon); Refresh(); };
                _weaponList.AddChild(button);
            }
        }

        private void RebuildArmorList()
        {
            foreach (Node child in _armorList.GetChildren())
            {
                _armorList.RemoveChild(child);
                child.QueueFree();
            }

            foreach (var armor in _blacksmith!.GetUpgradableArmor(Game.Player, Game.Party.RecruitedCompanions))
            {
                int cost = _blacksmith.GetArmorUpgradeCost(armor, Game.Player); // 0 while a free upgrade is owed
                var button = new Button { Text = $"{armor.GetDisplayName()} -> +{armor.Level + 1} ({cost}g)" };
                button.Pressed += () => { _blacksmith.UpgradeArmor(Game.Player, armor); Refresh(); };
                _armorList.AddChild(button);
            }
        }
    }
}
