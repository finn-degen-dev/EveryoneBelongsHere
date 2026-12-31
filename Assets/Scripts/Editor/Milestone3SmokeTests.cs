using System;
using EveryoneBelongsHere.Classroom;
using EveryoneBelongsHere.Core;
using EveryoneBelongsHere.Story;
using Unity.Pipeline.Commands;
using UnityEngine;

namespace EveryoneBelongsHere.Editor
{
    public static class Milestone3SmokeTests
    {
        [CliCommand("story", "smoke_slice", "Run end-to-end Prologue -> Scene 1 -> Scene 2 -> Scene 3 free-roam -> Title Card smoke test (requires Play Mode)", MainThreadRequired = true)]
        public static string SmokeVerticalSlice()
        {
            if (!Application.isPlaying)
                throw new InvalidOperationException("story.smoke_slice must be run in Play Mode.");

            ClassroomBootstrap.EnsureBuilt();
            var cam = Camera.main;
            if (cam == null || !cam.orthographic || cam.transparencySortAxis != new Vector3(0f, 1f, 0f))
                throw new Exception("Camera is not configured as 2D orthographic with Y-axis transparency sort.");

            var hotspots = UnityEngine.Object.FindObjectsByType<ClassroomHotspot>(FindObjectsSortMode.None);
            if (hotspots.Length < 5)
                throw new Exception($"Expected at least 5 ClassroomHotspots, found {hotspots.Length}.");

            StoryState.Instance.Reset();
            var runner = StorySequenceRunner.Instance;
            runner.StopSequence();
            runner.PlaySequence("scene_0_prologue");

            // Scene 0: 4 intertitles -> 2 dialogues -> 2 thoughts -> scene_1_transfer
            for (int i = 0; i < 4; i++) runner.Advance(); // intertitles -> p0_5
            AdvanceDialogueOrThought(runner, 2); // p0_5, p0_6 -> p0_7
            AdvanceDialogueOrThought(runner, 2); // p0_7, p0_8 -> scene_1_transfer

            if (runner.CurrentStep?.id != "s1_1")
                throw new Exception($"Expected s1_1, got {runner.CurrentStep?.id}");

            // Scene 1: s1_1, s1_1_edit_1, s1_2, s1_2_edit_1, s1_2_edit_2, s1_3, s1_4 -> scene_2_incident
            AdvanceDialogueOrThought(runner, 7);

            if (runner.CurrentStep?.id != "s2_1")
                throw new Exception($"Expected s2_1, got {runner.CurrentStep?.id}");

            // Scene 2: s2_1, s2_1b, s2_2..s2_6 -> s2_7 (choice 1: Address class) -> s2_resp_class -> scene_3_after_class
            AdvanceDialogueOrThought(runner, 7);
            runner.Advance(); // finish typing s2_7
            runner.SelectChoice(1); // Address class
            if (!StoryState.Instance.GetFlag("firstIncidentAddressed"))
                throw new Exception("Expected firstIncidentAddressed flag after Scene 2 choice 1.");
            AdvanceDialogueOrThought(runner, 3); // s2_resp_class, s2_resp_class_thought_1, s2_resp_class_thought_1_thou_1 -> scene_3_after_class

            // Scene 3: s3_intro -> s3_roam (free_roam)
            AdvanceDialogueOrThought(runner, 1);
            var freeRoam = UnityEngine.Object.FindAnyObjectByType<ClassroomFreeRoamController>();
            if (freeRoam == null || !freeRoam.IsFreeRoamActive)
                throw new Exception("Expected ClassroomFreeRoamController to be active at Scene 3.");

            // Interact with Noticeboard hotspot -> returns to free_roam
            var noticeboard = FindHotspot(hotspots, "noticeboard");
            freeRoam.SetFreeRoamActive(false);
            noticeboard.Interact();
            AdvanceDialogueOrThought(runner, 1); // nb1 -> nb2 (free_roam)
            if (!freeRoam.IsFreeRoamActive)
                throw new Exception("Expected return to free_roam after inspecting noticeboard.");

            // Interact with Yuma hotspot -> 4 dialogues + 1 thought -> title_card
            var yuma = FindHotspot(hotspots, "yuma");
            freeRoam.SetFreeRoamActive(false);
            yuma.Interact();
            AdvanceDialogueOrThought(runner, 5); // y1..y5 -> y6_title

            if (runner.CurrentStep?.id != "y6_title" || runner.CurrentStep?.text != "THAT SAME CLASSROOM")
                throw new Exception($"Expected title card y6_title, got {runner.CurrentStep?.id}");

            Debug.Log("[SmokeTest] story.smoke_slice PASSED");
            return $"story.smoke_slice PASSED (yumaTrust={StoryState.Instance.yumaTrust}, safety={StoryState.Instance.classroomSafety}, peer={StoryState.Instance.peerUnderstanding}, finalStep={runner.CurrentStep.id})";
        }

        [CliCommand("story", "show_classroom", "Enter Scene 3 free-roam so the isometric classroom is unobstructed for capture_view (requires Play Mode)", MainThreadRequired = true)]
        public static string ShowClassroomFreeRoam()
        {
            if (!Application.isPlaying)
                throw new InvalidOperationException("story.show_classroom must be run in Play Mode.");

            ClassroomBootstrap.EnsureBuilt();
            var runner = StorySequenceRunner.Instance;
            runner.PlaySequence("scene_3_after_class");
            AdvanceDialogueOrThought(runner, 1);
            return "Entered Scene 3 free-roam.";
        }

        private static void AdvanceDialogueOrThought(StorySequenceRunner runner, int steps)
        {
            for (int i = 0; i < steps; i++)
            {
                runner.Advance(); // complete typing
                runner.Advance(); // advance to next step
            }
        }

        private static ClassroomHotspot FindHotspot(ClassroomHotspot[] all, string id)
        {
            foreach (var h in all)
            {
                if (string.Equals(h.HotspotId, id, StringComparison.Ordinal))
                    return h;
            }
            throw new Exception($"Hotspot '{id}' not found.");
        }
    }
}
