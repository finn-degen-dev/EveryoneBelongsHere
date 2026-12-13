using System;
using EveryoneBelongsHere.Classroom;
using EveryoneBelongsHere.Core;
using EveryoneBelongsHere.Story;
using Unity.Pipeline.Commands;
using UnityEngine;

namespace EveryoneBelongsHere.Editor
{
    public static class Chapter2SmokeTests
    {
        [CliCommand("story", "smoke_chapter2", "Verify Chapter 2 delayed consequences, yumaAbsent hiding, scene-aware hotspots, and parent decision (requires Play Mode)", MainThreadRequired = true)]
        public static string SmokeChapter2()
        {
            if (!Application.isPlaying)
                throw new InvalidOperationException("story.smoke_chapter2 must be run in Play Mode.");

            var state = StoryState.Instance;
            var runner = StorySequenceRunner.Instance;
            var freeRoam = UnityEngine.Object.FindAnyObjectByType<ClassroomFreeRoamController>();
            var seating = UnityEngine.Object.FindAnyObjectByType<ClassroomSeatingManager>();
            if (freeRoam == null || seating == null)
                throw new Exception("Missing ClassroomFreeRoamController or ClassroomSeatingManager in scene.");

            // Path A: Ignored incident in Ch1 -> yumaAbsent in Ch2
            state.Reset();
            state.SetFlag("firstIncidentIgnored", true);
            state.classroomSafety = -2;
            runner.PlaySequence("chapter_2_start");
            runner.Advance(); // intertitle -> c2_absent_note
            AdvanceLines(runner, 2); // c2_absent_note + c2_roam_prompt -> c2_roam (free_roam)

            if (!state.GetFlag("yumaAbsent"))
                throw new Exception("Expected yumaAbsent=true when firstIncidentIgnored is set.");

            var yumaObj = FindYumaHotspotObject();
            if (yumaObj != null && yumaObj.activeSelf)
                throw new Exception("Expected Yuma_Seated to be hidden when yumaAbsent=true.");

            // Path B: Addressed incident in Ch1 -> Yuma present, investigate Student C & B, make parent decision
            state.Reset();
            state.SetFlag("firstIncidentAddressed", true);
            state.classroomSafety = 1;
            state.yumaTrust = 1;
            runner.PlaySequence("chapter_2_start");
            runner.Advance(); // intertitle -> c2_quiet_note
            AdvanceLines(runner, 2); // c2_quiet_note + c2_roam_prompt -> c2_roam

            var hotspots = UnityEngine.Object.FindObjectsByType<ClassroomHotspot>(FindObjectsSortMode.None);
            var studentC = FindHotspot(hotspots, "student_c");
            freeRoam.SetFreeRoamActive(false);
            studentC.Interact();
            AdvanceLines(runner, 1); // c2_sc_safe -> free_roam
            if (!state.GetFlag("bullyingInvestigated"))
                throw new Exception("Expected bullyingInvestigated=true after talking to Student C in safe classroom.");

            var door = FindHotspot(hotspots, "door");
            freeRoam.SetFreeRoamActive(false);
            door.Interact();
            runner.Advance(); // finish typing c2_door_prompt
            runner.SelectChoice(0); // End day -> c2_parent_decision
            AdvanceLines(runner, 1); // c2_pd_intro -> c2_pd_choice
            runner.Advance(); // finish typing c2_pd_choice
            runner.SelectChoice(1); // Speak to Yuma first -> c2_pd_res_consult
            AdvanceLines(runner, 1); // -> c2_end_card

            if (runner.CurrentStep?.id != "c2_end_card")
                throw new Exception($"Expected c2_end_card, got {runner.CurrentStep?.id}");
            if (!state.GetFlag("parentsConsultedWithYuma") || state.yumaTrust != 3)
                throw new Exception($"Unexpected state after parent decision: consulted={state.GetFlag("parentsConsultedWithYuma")}, trust={state.yumaTrust}");

            Debug.Log("[SmokeTest] story.smoke_chapter2 PASSED");
            return $"story.smoke_chapter2 PASSED (yumaAbsentTested=true, bullyingInvestigated=true, yumaTrust={state.yumaTrust}, finalStep={runner.CurrentStep.id})";
        }

        private static void AdvanceLines(StorySequenceRunner runner, int count)
        {
            for (int i = 0; i < count; i++)
            {
                runner.Advance();
                runner.Advance();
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

        private static GameObject FindYumaHotspotObject()
        {
            foreach (var h in Resources.FindObjectsOfTypeAll<ClassroomHotspot>())
            {
                if (h.gameObject.scene.IsValid() && h.HotspotId == "yuma")
                    return h.gameObject;
            }
            return null;
        }
    }
}
