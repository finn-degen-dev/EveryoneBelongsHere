using System;
using EveryoneBelongsHere.Core;
using EveryoneBelongsHere.Puzzles;
using EveryoneBelongsHere.Story;
using Unity.Pipeline.Commands;
using UnityEngine;

namespace EveryoneBelongsHere.Editor
{
    public static class Chapter3SmokeTests
    {
        [CliCommand("story", "smoke_chapter3", "Verify Chapter 3 parent-consequence intro, PhotographPuzzleUI inspection/answers, and post-puzzle dialogue (requires Play Mode)", MainThreadRequired = true)]
        public static string SmokeChapter3()
        {
            if (!Application.isPlaying)
                throw new InvalidOperationException("story.smoke_chapter3 must be run in Play Mode.");

            var state = StoryState.Instance;
            state.Reset();
            state.SetFlag("parentsConsultedWithYuma", true);
            state.yumaTrust = 2;

            var runner = StorySequenceRunner.Instance;
            runner.StopSequence();
            runner.PlaySequence("chapter_3_start");

            runner.Advance(); // c3_intro_intertitle -> c3_parent_consulted
            if (runner.CurrentStep?.id != "c3_parent_consulted")
                throw new Exception($"Expected c3_parent_consulted, got {runner.CurrentStep?.id}");

            AdvanceLines(runner, 2); // c3_parent_consulted + c3_lesson_intro -> c3_puzzle_photo
            var puzzle = PhotographPuzzleUI.Instance;
            if (!puzzle.IsOpen)
                throw new Exception("Expected PhotographPuzzleUI to be open on c3_puzzle_photo.");

            // Inspect all 3 photo clues, then answer all 3 questions accurately (1, 0, 2)
            puzzle.InspectClue(0);
            puzzle.InspectClue(1);
            puzzle.InspectClue(2);
            puzzle.SelectAnswer(1);
            puzzle.SelectAnswer(0);
            puzzle.SelectAnswer(2);

            if (puzzle.IsOpen)
                throw new Exception("Expected PhotographPuzzleUI to close after completing all 3 questions.");

            if (!state.GetFlag("historicalResearchCompleted") || state.exhibitionProgress < 2 || state.researchAccuracy < 2)
                throw new Exception($"Puzzle state mismatch: completed={state.GetFlag("historicalResearchCompleted")}, prog={state.exhibitionProgress}, acc={state.researchAccuracy}");

            AdvanceLines(runner, 3); // c3_post_a, c3_post_b, c3_post_yuma -> c3_end_card
            if (runner.CurrentStep?.id != "c3_end_card")
                throw new Exception($"Expected c3_end_card, got {runner.CurrentStep?.id}");

            Debug.Log("[SmokeTest] story.smoke_chapter3 PASSED");
            return $"story.smoke_chapter3 PASSED (exhibition={state.exhibitionProgress}, accuracy={state.researchAccuracy}, yumaTrust={state.yumaTrust}, peer={state.peerUnderstanding})";
        }

        private static void AdvanceLines(StorySequenceRunner runner, int count)
        {
            for (int i = 0; i < count; i++)
            {
                runner.Advance();
                runner.Advance();
            }
        }
    }
}
