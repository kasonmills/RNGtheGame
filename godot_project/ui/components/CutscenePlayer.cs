using System.Collections.Generic;
using Godot;

namespace RNGtheGame.Godot.Scripts
{
    // Generic reusable cutscene box: a list of text pages shown one at a time, a Continue
    // button that advances (relabelled "Finish" on the last page) and a Skip button that
    // jumps straight to the end. Emits Finished once, whichever way the last page is
    // reached. No image support yet (no asset pipeline) - PortraitSlot is reserved so
    // wiring a real portrait in later is a one-line change.
    public partial class CutscenePlayer : Control
    {
        [Signal]
        public delegate void FinishedEventHandler();

        private Label _bodyLabel = null!;
        private TextureRect _portraitSlot = null!;
        private Button _continueButton = null!;
        private Button _skipButton = null!;

        private readonly List<string> _pages = new();
        private int _pageIndex;

        public override void _Ready()
        {
            _bodyLabel = GetNode<Label>("%BodyLabel");
            _portraitSlot = GetNode<TextureRect>("%PortraitSlot");
            _continueButton = GetNode<Button>("%ContinueButton");
            _skipButton = GetNode<Button>("%SkipButton");

            _continueButton.Pressed += OnContinuePressed;
            _skipButton.Pressed += () => Finish();
        }

        /// <summary>
        /// Start (or restart) the player on a new set of pages, showing the first one.
        /// An empty list finishes immediately.
        /// </summary>
        public void SetPages(List<string> pages)
        {
            _pages.Clear();
            _pages.AddRange(pages);
            _pageIndex = 0;

            if (_pages.Count == 0)
            {
                Finish();
                return;
            }

            ShowCurrentPage();
        }

        private void OnContinuePressed()
        {
            _pageIndex++;

            if (_pageIndex >= _pages.Count)
            {
                Finish();
                return;
            }

            ShowCurrentPage();
        }

        private void ShowCurrentPage()
        {
            _bodyLabel.Text = _pages[_pageIndex];
            _continueButton.Text = _pageIndex == _pages.Count - 1 ? "Finish" : "Continue";
        }

        private void Finish()
        {
            EmitSignal(SignalName.Finished);
        }
    }
}
