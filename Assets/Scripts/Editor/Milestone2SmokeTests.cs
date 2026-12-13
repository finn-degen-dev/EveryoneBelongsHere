using System;
using EveryoneBelongsHere.Core;
using EveryoneBelongsHere.Story;
using Unity.Pipeline.Commands;
using UnityEngine;

namespace EveryoneBelongsHere.Editor
{
    public static class Milestone2SmokeTests
    {
        [CliCommand("story", "smoke_runner", "Run StorySequenceRunner smoke test across intertitle, dialogue+choice, thought, and title_card (requires Play Mode)", MainThreadRequired = true)]
        public static string SmokeRunner()
        {
            if (!Application.isPlaying)
                throw new InvalidOperationException("story.smoke_runner must be run in Play Mode.");

            StoryState.Instance.Reset();
            var runner = StorySequenceRunner.Instance;
            bool completed = false;
            runner.OnSequenceCompleted += id => { if (id == "smoke_runner") completed = true; };

            runner.PlaySequence("smoke_runner");
            if (runner.CurrentStep?.id != "s1_intertitle")
                throw new Exception("Expected step s1_intertitle.");

            // Advance intertitle -> dialogue
            runner.Advance();
            if (runner.CurrentStep?.id != "s2_dialogue")
                throw new Exception("Expected step s2_dialogue.");

            // Complete typewriter immediately -> shows choices, then select choice 0 ("Warm welcome")
            runner.Advance();
            runner.SelectChoice(0);
            if (runner.CurrentStep?.id != "s3_thought")
                throw new Exception("Expected step s3_thought after choice 0.");

            if (StoryState.Instance.yumaTrust != 1 || !StoryState.Instance.GetFlag("smoke_warm"))
                throw new Exception("Choice 0 failed to apply StoryState effects.");

            // Complete typewriter -> advance to title_card
            runner.Advance();
            runner.Advance();
            if (runner.CurrentStep?.id != "s4_title")
                throw new Exception("Expected step s4_title.");

            // Leave title_card visible for capture_view, or verify completion separately
            Debug.Log("[SmokeTest] story.smoke_runner PASSED (resting on title_card for capture_view)");
            return $"story.smoke_runner PASSED (step={runner.CurrentStep.id}, yumaTrust={StoryState.Instance.yumaTrust}, completed={completed})";
        }
    }
}
