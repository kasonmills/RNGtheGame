using Godot;

namespace RNGtheGame.Godot.Scenes.Endings
{
    /// <summary>
    /// GameState.GameOver - placeholder so losing a fight doesn't leave a blank window.
    /// Just the words and a Quit button for now; the real screen (load last save, back to
    /// the main menu) comes with the menus.
    /// </summary>
    public partial class GameOver : Control
    {
        public override void _Ready()
        {
            GetNode<Button>("%QuitButton").Pressed += () => GetTree().Quit();
        }
    }
}
