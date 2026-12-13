using System;
using System.IO;
using EveryoneBelongsHere.Audio;
using EveryoneBelongsHere.Core;
using Unity.Pipeline.Commands;
using UnityEngine;

namespace EveryoneBelongsHere.Editor
{
    public static class Milestone1SmokeTests
    {
        [CliCommand("story", "smoke_state", "Run StoryState persistence, condition, and delayed-event smoke test", MainThreadRequired = true)]
        public static string SmokeStoryState()
        {
            var state = StoryState.Instance;
            state.Reset();

            state.ApplyEffects(new[]
            {
                new StateEffect { stat = "yumaTrust", delta = 2, flag = "firstIncidentAddressed", flagValue = true },
                new StateEffect { stat = "classroomSafety", delta = -1 },
                new StateEffect { stat = "teacherCredibility", delta = 1 }
            });

            state.QueueDelayedEvent(new DelayedEvent
            {
                id = "evt_parent_followup",
                triggerScene = "scene_2_incident",
                condition = "firstIncidentAddressed && yumaTrust >= 2",
                sequenceId = "seq_parent_note"
            });

            string json = state.ToJson(prettyPrint: true);
            state.Reset();
            if (state.yumaTrust != 0 || state.GetFlag("firstIncidentAddressed"))
                throw new Exception("StoryState.Reset() failed to clear state.");

            state.FromJson(json);
            if (state.yumaTrust != 2 || state.classroomSafety != -1 || state.teacherCredibility != 1)
                throw new Exception("StoryState JSON round-trip failed on integer stats.");

            if (!state.GetFlag("firstIncidentAddressed"))
                throw new Exception("StoryState JSON round-trip failed on flags.");

            var dueOther = state.ConsumeDueEvents("scene_1_transfer");
            if (dueOther.Count != 0)
                throw new Exception("Delayed event fired on wrong scene.");

            var dueTarget = state.ConsumeDueEvents("scene_2_incident");
            if (dueTarget.Count != 1 || dueTarget[0].id != "evt_parent_followup")
                throw new Exception("Delayed event failed to fire when due.");

            if (state.DelayedEvents.Count != 0)
                throw new Exception("Delayed event was not removed after consumption.");

            Debug.Log("[SmokeTest] story.smoke_state PASSED");
            return "story.smoke_state PASSED (yumaTrust=2, safety=-1, credibility=1, delayedEvents=1->0)";
        }

        [CliCommand("audio", "smoke", "Run AudioManager procedural clip and crossfade smoke test (requires Play Mode)", MainThreadRequired = true)]
        public static string SmokeAudio()
        {
            if (!Application.isPlaying)
                throw new InvalidOperationException("audio.smoke must be run in Play Mode.");

            var audio = AudioManager.Instance;
            audio.PlaySfx("bell", 0.4f);
            audio.PlaySfx("knock", 0.4f);
            audio.PlaySfx("blip", 0.3f);
            audio.CrossfadeAmbience("classroom_ambience", 0.25f, 0.2f);

            if (!audio.IsAmbiencePlaying)
                throw new Exception("AudioManager ambience did not start playing.");

            Debug.Log("[SmokeTest] audio.smoke PASSED");
            return $"audio.smoke PASSED (ambience={audio.CurrentAmbienceId}, playing={audio.IsAmbiencePlaying})";
        }

        [CliCommand("capture_view", "Render active camera to offscreen RenderTexture and save Docs/_captures/latest.png", MainThreadRequired = true)]
        public static string CaptureView([CliArg("path", "Output PNG path relative to project root")] string path = "Docs/_captures/latest.png")
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                var all = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
                if (all.Length > 0) cam = all[0];
            }
            if (cam == null)
                throw new InvalidOperationException("No active Camera found to capture.");

            const int width = 1280;
            const int height = 720;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;

            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;

                var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();

                string fullPath = Path.IsPathRooted(path)
                    ? path
                    : Path.GetFullPath(Path.Combine(Application.dataPath, "..", path));
                string dir = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);

                File.WriteAllBytes(fullPath, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);

                Debug.Log($"[CaptureView] Saved {fullPath}");
                return fullPath;
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }
    }
}
