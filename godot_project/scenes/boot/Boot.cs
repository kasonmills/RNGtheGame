using Godot;
using RNGtheGame.Godot.Autoload;
using GameLogic.Items;
using GameLogic.Systems;
using RNGtheGame.Godot.Scripts;

namespace RNGtheGame.Godot.Scenes.Boot
{
    /// <summary>
    /// The project's main scene - never swapped out. Holds ScreenLayer (fixed screens) and
    /// OverlayLayer (pause, party menu, shop, ...) and hands both to SceneRouter once, which
    /// then shows whatever state the game is already in (docs/godot_frontend_plan.md section 2/3).
    /// Game and SceneRouter are autoloads, so by the time this runs Game.Manager already exists.
    /// </summary>
    public partial class Boot : Control
    {
        public override async void _Ready()
        {
            var screenLayer = GetNode<Control>("ScreenLayer");
            var overlayLayer = GetNode<Control>("OverlayLayer");

            SceneRouter.Instance.Initialize(screenLayer, overlayLayer);

            try
            {
                var ability = GameLogic.Entities.Player.Player.GetAvailableAbilities()[0];
                Game.Manager.StartNewGame("Tester", DifficultyLevel.Normal, ability, ItemDatabase.GetWeapon("rusty sword"));
                GD.Print($"[TEST] CurrentState right after StartNewGame: {Game.Manager.CurrentState} (expect Cutscene)");

                var introScene = GD.Load<PackedScene>("res://scenes/tutorial/intro_story.tscn").Instantiate();
                AddChild(introScene);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

                var cutscenePlayer = introScene.GetNode<CutscenePlayer>("%CutscenePlayer");
                var body = introScene.GetNode<Label>("%CutscenePlayer/Layout/BodyLabel");
                var continueButton = introScene.GetNode<Button>("%CutscenePlayer/Layout/Buttons/ContinueButton");
                var skipButton = introScene.GetNode<Button>("%CutscenePlayer/Layout/Buttons/SkipButton");

                GD.Print($"[TEST] Page 1 text: {body.Text}");
                GD.Print($"[TEST] Continue button label: {continueButton.Text} (expect Continue)");

                continueButton.EmitSignal("pressed");
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                GD.Print($"[TEST] Page 2 text: {body.Text}");
                GD.Print($"[TEST] Continue button label on last page: {continueButton.Text} (expect Finish)");

                continueButton.EmitSignal("pressed");
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                GD.Print($"[TEST] CurrentState after finishing intro: {Game.Manager.CurrentState} (expect Tutorial, over Combat)");

                // Second check: Skip from a fresh page 1 jumps straight to Finished.
                var ability2 = GameLogic.Entities.Player.Player.GetAvailableAbilities()[0];
                Game.Manager.StartNewGame("Tester2", DifficultyLevel.Normal, ability2, ItemDatabase.GetWeapon("rusty sword"));
                var introScene2 = GD.Load<PackedScene>("res://scenes/tutorial/intro_story.tscn").Instantiate();
                AddChild(introScene2);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                var skipButton2 = introScene2.GetNode<Button>("%CutscenePlayer/Layout/Buttons/SkipButton");
                skipButton2.EmitSignal("pressed");
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                GD.Print($"[TEST] CurrentState after Skip: {Game.Manager.CurrentState} (expect Tutorial, over Combat)");
            }
            catch (System.Exception e)
            {
                GD.PrintErr($"[TEST] EXCEPTION: {e}");
            }
            finally
            {
                GetTree().Quit();
            }
        }
    }
}
