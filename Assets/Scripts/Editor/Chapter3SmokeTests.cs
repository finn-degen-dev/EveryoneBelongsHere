using System;
using EveryoneBelongsHere.Classroom;
using EveryoneBelongsHere.Core;
using EveryoneBelongsHere.Puzzles;
using EveryoneBelongsHere.Story;
using EveryoneBelongsHere.UI;
using Unity.Pipeline.Commands;
using UnityEngine;

namespace EveryoneBelongsHere.Editor
{
    public static class Chapter3SmokeTests
    {
        [CliCommand("story", "smoke_chapter3", "Verify 5-week Presentation Board arc (Week 2 draft, Week 3 office bridging, Week 4 freeform shared board + overlap rejection + red-thread bridges + Pass the Pen, Week 5 epilogue + Teacher's Notebook)", MainThreadRequired = true)]
        public static string SmokeChapter3()
        {
            if (!Application.isPlaying)
                throw new InvalidOperationException("story.smoke_chapter3 must be run in Play Mode.");

            var state = StoryState.Instance;
            state.Reset();
            // Simulate hard-earned redemption: Week 1 ignored + parentOptionA!
            state.SetFlag("firstIncidentIgnored", true);
            state.SetFlag("parentOptionA", true);
            state.SetFlag("investigated_student_b", true);
            state.classroomSafety = -1;
            state.yumaTrust = -1;

            var runner = StorySequenceRunner.Instance;
            var puzzle = ExhibitionPosterPuzzleUI.Instance;
            runner.StopSequence();

            // 1. Week 2 Draft Board
            bool w2Done = false;
            puzzle.Open("board_week2_draft", () => w2Done = true);
            if (!puzzle.IsOpen || puzzle.CurrentBoardId != "board_week2_draft")
                throw new Exception("Week 2 draft board failed to open.");
            puzzle.InspectCard("grandpa_diary");
            if (!runner.IsPuzzleDialogueActive)
                throw new Exception("Expected real StorySequenceUI puzzle dialogue to open when clicking Grandpa's diary.");
            runner.DismissPuzzleDialogue();
            if (runner.IsPuzzleDialogueActive)
                throw new Exception("Expected puzzle dialogue to dismiss cleanly.");
            puzzle.PlaceReservedNote(true);
            puzzle.PublishPoster();
            if (!w2Done || !state.GetFlag("reservedSpaceForYuma"))
                throw new Exception("Week 2 draft board did not set reservedSpaceForYuma.");

            // 2. Story Runner Week 3 -> Week 4 -> Week 5
            runner.PlaySequence("chapter_3_start");
            runner.Advance(); // intertitle -> c3_yuma_brings
            if (runner.CurrentStep?.id != "c3_yuma_brings")
                throw new Exception($"Expected c3_yuma_brings, got {runner.CurrentStep?.id}");

            AdvanceLines(runner, 2); // c3_yuma_brings + c3_lesson_intro -> c3_puzzle_office
            if (!puzzle.IsOpen || puzzle.CurrentBoardId != "board_week3_office")
                throw new Exception($"Expected board_week3_office open, got {puzzle.CurrentBoardId} open={puzzle.IsOpen}");
            if (!puzzle.AreCardsFolded)
                throw new Exception("Expected Yūma's cards to start folded under parentOptionA / low yumaTrust.");
            if (!runner.IsPuzzleChoiceActive)
                throw new Exception("Expected StorySequenceUI hesitation choice to open when Yūma's cards start folded.");

            runner.SelectPuzzleChoice(0); // "Take your time, Yūma. Show me when you're ready."
            if (puzzle.AreCardsFolded)
                throw new Exception("Expected Yūma's cards to unfold after choosing reassurance.");
            runner.DismissPuzzleDialogue();
            puzzle.FlipCard("mihoko_and_nie");
            puzzle.MatchBilingualTab("tab_war");
            puzzle.MatchBilingualTab("tab_child");
            puzzle.MatchBilingualTab("tab_reunion");
            if (puzzle.MatchedTabCount != 3)
                throw new Exception($"Expected 3 matched bilingual tabs, got {puzzle.MatchedTabCount}");
            puzzle.PublishPoster();

            if (!state.GetFlag("yumaReadyForGroup"))
                throw new Exception("Expected yumaReadyForGroup=true after Week 3 office board.");

            // Week 4 intro steps
            runner.Advance(); // c4_intertitle -> c4_return_thought
            if (state.GetFlag("yumaAbsent"))
                throw new Exception("Expected yumaAbsent=false when Yūma returns in Week 4.");
            AdvanceLines(runner, 3); // c4_return_thought + c4_student_b_line + c4_yuma_line -> c3_puzzle_poster

            if (!puzzle.IsOpen || puzzle.CurrentBoardId != "board_week4_shared")
                throw new Exception($"Expected board_week4_shared open, got {puzzle.CurrentBoardId} open={puzzle.IsOpen}");

            // Overlap rejection test: try dropping yuma_note_1 on top of grandpa_diary
            puzzle.MoveCardToPosition("grandpa_diary", new Vector2(0f, 85.5f));
            puzzle.MoveCardToPosition("yuma_note_1", new Vector2(0f, 85.5f));
            if (!puzzle.LastOverlapRejected)
                throw new Exception("Expected overlap rejection when dropping Yūma's card onto Grandpa's diary.");

            // Verify pear off the white paper keeps Beat 1 locked (cannot pass while anything sits off paper!)
            puzzle.MoveCardToPosition("pear", new Vector2(-700f, 95f));
            puzzle.MoveCardToPosition("student_b_title", new Vector2(-321.5f, 215.5f));
            puzzle.MoveCardToPosition("student_b_note_1", new Vector2(-301.5f, 68.0f));
            puzzle.MoveCardToPosition("student_b_note_2", new Vector2(-270.0f, -104.0f));
            puzzle.MoveCardToPosition("grandpa_diary", new Vector2(0.0f, 85.5f));
            puzzle.MoveCardToPosition("yuma_title", new Vector2(189.5f, 285.0f));
            puzzle.MoveCardToPosition("yuma_note_1", new Vector2(190.0f, 142.0f));
            puzzle.MoveCardToPosition("yuma_note_2", new Vector2(16.0f, -56.5f));
            puzzle.MoveCardToPosition("newspaper", new Vector2(219.0f, -16.5f));
            puzzle.MoveCardToPosition("mihoko_and_nie", new Vector2(-26.0f, 247.0f));
            if (puzzle.CurrentBeat != 1)
                throw new Exception($"Expected Beat 1 while pear is off the white paper, got Beat {puzzle.CurrentBeat}");

            // Arrange all 10 cards cleanly onto the tilted white paper -> unlocks Beat 2!
            puzzle.ArrangeSharedBoardCleanly();
            if (puzzle.CurrentBeat != 2)
                throw new Exception($"Expected Beat 2 after clean arrangement, got Beat {puzzle.CurrentBeat}");

            // Pin all 3 red-thread bridges -> unlocks Beat 3
            puzzle.ConnectBridge("bridge_1940");
            puzzle.ConnectBridge("bridge_child");
            puzzle.ConnectBridge("bridge_1980");
            if (puzzle.CurrentBeat != 3 || puzzle.ConnectedBridgeCount != 3)
                throw new Exception($"Expected Beat 3 with 3 bridges, got Beat {puzzle.CurrentBeat} bridges={puzzle.ConnectedBridgeCount}");

            // Capture finished board screenshot
            puzzle.CaptureToPng("Docs/_captures/board_shared_latest.png");

            // Choose Pass the Pen -> Shared Belonging!
            puzzle.ChooseClosingAction("pass_pen");
            if (puzzle.IsOpen)
                throw new Exception("Expected board to close after publishing.");

            if (!state.GetFlag("posterSharedBelonging") || state.groupCooperation < 2)
                throw new Exception($"Shared belonging mismatch: flag={state.GetFlag("posterSharedBelonging")}, groupCoop={state.groupCooperation}");

            // Advance Week 4 reaction + intertitle -> Week 5 Exhibition Day
            AdvanceLines(runner, 1); // c3_react_shared_1 -> c3_to_exhibition
            runner.Advance();        // c3_to_exhibition -> chapter_5_exhibition (c5_intro_shared)
            AdvanceLines(runner, 2); // c5_intro_shared + c5_roam_prompt -> c5_roam

            if (state.currentScene != "chapter_5")
                throw new Exception($"Expected chapter_5 scene, got {state.currentScene}");

            // Test Week 5 hotspots + Teacher's Notebook
            var hotspots = UnityEngine.Object.FindObjectsByType<ClassroomHotspot>(FindObjectsSortMode.None);
            var nbHotspot = FindHotspot(hotspots, "noticeboard");
            nbHotspot.Interact();
            var nb = TeacherNotebookUI.Instance;
            if (!nb.IsOpen)
                throw new Exception("Expected TeacherNotebookUI to open on c5_noticeboard.");
            nb.Close();
            if (nb.IsOpen)
                throw new Exception("Expected TeacherNotebookUI to close cleanly.");

            var door = FindHotspot(hotspots, "door");
            door.Interact();
            runner.Advance(); // finish typing c5_door_choice
            runner.SelectChoice(1); // Close Exhibition Day -> c5_end_card
            if (runner.CurrentStep?.id != "c5_end_card")
                throw new Exception($"Expected c5_end_card, got {runner.CurrentStep?.id}");

            Debug.Log("[SmokeTest] story.smoke_chapter3 PASSED");
            return $"story.smoke_chapter3 PASSED (reserved=true, yumaReady=true, overlapRejected=true, bridges=3, posterSharedBelonging=true, groupCooperation={state.groupCooperation}, echoes={state.MemoryEchoes.Count}, finalStep={runner.CurrentStep.id})";
        }

        [CliCommand("story", "smoke_chapter3_variants", "Verify Teacher-Carried and Imbalanced poster outcomes", MainThreadRequired = true)]
        public static string SmokeChapter3Variants()
        {
            if (!Application.isPlaying)
                throw new InvalidOperationException("story.smoke_chapter3_variants must be run in Play Mode.");

            var state = StoryState.Instance;
            var puzzle = ExhibitionPosterPuzzleUI.Instance;

            // Variant A: Teacher-Carried (shielding Yūma)
            state.Reset();
            bool doneA = false;
            puzzle.Open("board_week4_shared", () => doneA = true);
            puzzle.ArrangeSharedBoardCleanly();
            puzzle.ConnectBridge("bridge_1940");
            puzzle.ConnectBridge("bridge_child");
            puzzle.ConnectBridge("bridge_1980");
            puzzle.ChooseClosingAction("teacher_shield");
            if (!doneA || !state.GetFlag("posterTeacherCarried") || state.GetFlag("posterSharedBelonging") || state.groupCooperation != 0)
                throw new Exception($"Teacher-Carried mismatch: flag={state.GetFlag("posterTeacherCarried")}, coop={state.groupCooperation}");

            // Variant B: Imbalanced (published early)
            state.Reset();
            bool doneB = false;
            puzzle.Open("board_week4_shared", () => doneB = true);
            puzzle.ChooseClosingAction("publish_imbalanced");
            if (!doneB || !state.GetFlag("posterImbalanced") || state.GetFlag("posterAccurate"))
                throw new Exception($"Imbalanced mismatch: flag={state.GetFlag("posterImbalanced")}, accurate={state.GetFlag("posterAccurate")}");

            Debug.Log("[SmokeTest] story.smoke_chapter3_variants PASSED");
            return "story.smoke_chapter3_variants PASSED (posterTeacherCarried=true, posterImbalanced=true)";
        }

        [CliCommand("story", "smoke_office", "Verify Teachers' Office second room, room transitions, hotspots, and Yūma office visibility (requires Play Mode)", MainThreadRequired = true)]
        public static string SmokeOffice()
        {
            if (!Application.isPlaying)
                throw new InvalidOperationException("story.smoke_office must be run in Play Mode.");

            var state = StoryState.Instance;
            var runner = StorySequenceRunner.Instance;
            var rooms = RoomManager.Instance;
            state.Reset();
            runner.StopSequence();

            rooms.EnterRoom(RoomManager.ClassroomId);
            if (rooms.CurrentRoom != "classroom" || rooms.IsOfficeActive)
                throw new Exception("Expected to start in classroom.");

            var officeRoot = FindInScene("TeachersOffice");
            if (officeRoot == null)
                throw new Exception("Expected scene-saved TeachersOffice root in active scene.");

            // Enter Teachers' Office via free-roam sequence
            runner.PlaySequence("office_enter_free_roam");
            AdvanceLines(runner, 2); // ofr_1, ofr_2 -> free_roam
            if (rooms.CurrentRoom != "office" || !rooms.IsOfficeActive)
                throw new Exception($"Expected office active, got room={rooms.CurrentRoom}");

            var godrays = FindInScene("WindowGodrays");
            var pointLight = FindInScene("point light");
            var officeLighting = FindInScene("OfficeLighting");
            if (godrays != null && godrays.activeSelf)
                throw new Exception("Expected Classroom WindowGodrays to be hidden in the office.");
            if (pointLight != null && pointLight.activeSelf)
                throw new Exception("Expected Classroom point light to be hidden in the office.");
            if (officeLighting == null || !officeLighting.activeInHierarchy)
                throw new Exception("Expected OfficeLighting to be active in the office.");

            var officeYuma = FindInScene("OfficeYuma");
            if (officeYuma == null)
                throw new Exception("Expected OfficeYuma in scene-saved TeachersOffice.");
            var yumaSr = officeYuma.GetComponent<SpriteRenderer>();
            if (yumaSr == null || yumaSr.sprite == null)
                throw new Exception("Expected OfficeYuma to have a standing placeholder sprite assigned.");

            // Test office hotspots
            var hotspots = UnityEngine.Object.FindObjectsByType<ClassroomHotspot>(FindObjectsSortMode.None);
            FindHotspot(hotspots, "office_board").Interact();
            AdvanceLines(runner, 1); // -> free_roam

            FindHotspot(hotspots, "office_keyboard").Interact();
            AdvanceLines(runner, 1); // odk_call -> c2_parent_decision (c2_pd_intro)
            if (runner.CurrentStep?.id != "c2_pd_intro" || rooms.CurrentRoom != "office")
                throw new Exception($"Expected office_keyboard to start c2_parent_decision in office, got step={runner.CurrentStep?.id} room={rooms.CurrentRoom}");

            AdvanceLines(runner, 1); // c2_pd_intro -> c2_pd_choice
            runner.Advance();
            runner.SelectChoice(1); // Option B -> c2_pd_res_b
            AdvanceLines(runner, 1); // -> c2_office_yuma (off_intro sets officeYumaPresent=true)
            if (!state.GetFlag("officeYumaPresent") || !officeYuma.activeSelf)
                throw new Exception($"Expected officeYumaPresent=true and OfficeYuma active, flag={state.GetFlag("officeYumaPresent")} active={officeYuma.activeSelf}");

            // Return to classroom via office_door
            runner.StopSequence();
            FindHotspot(hotspots, "office_door").Interact();
            runner.Advance();
            runner.SelectChoice(0); // Leave the office (return to Class 7-2)
            if (rooms.CurrentRoom != "classroom" || rooms.IsOfficeActive)
                throw new Exception($"Expected return to classroom, got room={rooms.CurrentRoom}");
            if (godrays != null && !godrays.activeSelf)
                throw new Exception("Expected Classroom WindowGodrays to be active again after leaving the office.");

            // Week 3 starts in office, Week 4 switches back to classroom
            runner.PlaySequence("chapter_3_start");
            if (rooms.CurrentRoom != "office")
                throw new Exception($"Expected Week 3 to start in office, got {rooms.CurrentRoom}");

            Debug.Log("[SmokeTest] story.smoke_office PASSED");
            return "story.smoke_office PASSED (sceneSaved=true, officeLightingActive=true, classroomLightsHidden=true, keyboardCall=true, yumaStandingActive=true, doorReturn=true, w3InOffice=true)";
        }

        private static GameObject FindInScene(string name)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            foreach (var root in scene.GetRootGameObjects())
            {
                var found = FindRecursive(root.transform, name);
                if (found != null) return found.gameObject;
            }
            return null;
        }

        private static Transform FindRecursive(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var found = FindRecursive(t.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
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
    }
}
