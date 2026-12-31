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

            // Stage 3: Yuma is absent from history class, investigate Student C, call parents, meet Yuma in office
            state.Reset();
            state.SetFlag("firstIncidentAddressed", true);
            state.classroomSafety = 1;
            state.yumaTrust = 1;
            runner.PlaySequence("chapter_2_start");
            runner.Advance(); // intertitle -> c2_absent_note
            AdvanceLines(runner, 2); // c2_absent_note + c2_roam_prompt -> c2_roam

            if (!state.GetFlag("yumaAbsent"))
                throw new Exception("Expected yumaAbsent=true in Stage 3 when Yuma stops coming to history class.");

            var yumaObj = FindYumaHotspotObject();
            if (yumaObj != null && yumaObj.activeSelf)
                throw new Exception("Expected Yuma_Seated to be hidden when yumaAbsent=true.");

            var hotspots = UnityEngine.Object.FindObjectsByType<ClassroomHotspot>(FindObjectsSortMode.None);
            var studentC = FindHotspot(hotspots, "student_c");
            freeRoam.SetFreeRoamActive(false);
            studentC.Interact();
            AdvanceLines(runner, 1); // c2_sc_safe -> free_roam
            if (!state.GetFlag("bullyingInvestigated"))
                throw new Exception("Expected bullyingInvestigated=true after talking to Student C.");

            var door = FindHotspot(hotspots, "door");
            freeRoam.SetFreeRoamActive(false);
            door.Interact();
            runner.Advance(); // finish typing c2_door_prompt
            runner.SelectChoice(0); // Walk to the Teachers' Office -> office_enter_free_roam
            AdvanceLines(runner, 2); // ofr_1, ofr_2 -> free_roam in office

            var officeHotspots = UnityEngine.Object.FindObjectsByType<ClassroomHotspot>(FindObjectsSortMode.None);
            var keyboard = FindHotspot(officeHotspots, "office_keyboard");
            freeRoam.SetFreeRoamActive(false);
            keyboard.Interact(); // odk_call -> c2_parent_decision
            AdvanceLines(runner, 1); // odk_call -> c2_pd_intro
            AdvanceLines(runner, 6); // c2_pd_intro..c2_pd_choice_edit_1_edit_1_e_2 -> c2_pd_choice
            runner.Advance(); // finish typing c2_pd_choice
            runner.SelectChoice(1); // Option B: talk to Yuma yourself -> c2_pd_res_b
            AdvanceLines(runner, 1); // -> c2_office_yuma (off_intro)
            AdvanceLines(runner, 6); // off_intro, off_b_1, off_b_2, off_3, off_3_edit_1, off_3_edit_1_edit_1 -> off_4
            runner.Advance(); // finish typing off_4
            runner.SelectChoice(0); // Reassure him -> off_4_opt1
            AdvanceLines(runner, 2); // off_4_opt1, off_4_opt1b -> off_5
            AdvanceLines(runner, 1); // off_5 -> off_end_card

            if (runner.CurrentStep?.id != "off_end_card")
                throw new Exception($"Expected off_end_card, got {runner.CurrentStep?.id}");
            if (!state.GetFlag("parentOptionB") || state.yumaTrust != 5)
                throw new Exception($"Unexpected state after Stage 3: parentOptionB={state.GetFlag("parentOptionB")}, trust={state.yumaTrust}");

            Debug.Log("[SmokeTest] story.smoke_chapter2 PASSED");
            return $"story.smoke_chapter2 PASSED (yumaAbsentTested=true, parentOptionB=true, yumaTrust={state.yumaTrust}, finalStep={runner.CurrentStep.id})";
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
