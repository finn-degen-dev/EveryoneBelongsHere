using EveryoneBelongsHere.Story;
using UnityEngine;

namespace EveryoneBelongsHere.Classroom
{
    /// <summary>
    /// Wires free-roam interaction and starts the Prologue when entering Play Mode.
    /// The classroom sprites, lighting, and hotspots live directly in the Unity scene.
    /// </summary>
    public sealed class ClassroomBootstrap : MonoBehaviour
    {
        private static ClassroomBootstrap _instance;
        private ClassroomFreeRoamController _freeRoam;

        public static ClassroomBootstrap EnsureBuilt()
        {
            if (_instance != null) return _instance;
            _instance = FindAnyObjectByType<ClassroomBootstrap>();
            if (_instance != null) return _instance;

            var go = new GameObject("[ClassroomBootstrap]");
            _instance = go.AddComponent<ClassroomBootstrap>();
            _instance.Wire();
            return _instance;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OnAfterSceneLoad()
        {
            EnsureBuilt();
            StoryMenuUI.EnsureInstance().OpenMenu(isStartScreen: true);
        }

        public void Wire()
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.transparencySortMode = TransparencySortMode.CustomAxis;
                cam.transparencySortAxis = new Vector3(0f, 1f, 0f);
            }

            _freeRoam = gameObject.AddComponent<ClassroomFreeRoamController>();
            RoomManager.EnsureInstance();
            StorySequenceRunner.Instance.OnFreeRoamEntered += _ => _freeRoam.SetFreeRoamActive(true);
        }
    }
}
