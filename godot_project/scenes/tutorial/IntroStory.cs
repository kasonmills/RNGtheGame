using System.Collections.Generic;
using Godot;
using GameLogic.Core;
using RNGtheGame.Godot.Autoload;
using RNGtheGame.Godot.Scripts;

namespace RNGtheGame.Godot.Scenes.Tutorial
{
    // The opening intro (GameState.Cutscene) - the first real user of the reusable
    // CutscenePlayer. Feeds it TutorialManager's intro text split into pages on the
    // blank line, and hands off to the Skarn fight (FinishIntro()) once the player is
    // done reading.
    public partial class IntroStory : Control
    {
        public override void _Ready()
        {
            var player = GetNode<CutscenePlayer>("%CutscenePlayer");
            player.Finished += () => Game.Manager.FinishIntro();

            var pages = new List<string>(TutorialManager.GetIntroStoryText().Split("\n\n"));
            player.SetPages(pages);
        }
    }
}
