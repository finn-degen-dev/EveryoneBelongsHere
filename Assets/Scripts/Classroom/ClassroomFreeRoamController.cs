using EveryoneBelongsHere.Story;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EveryoneBelongsHere.Classroom
{
    /// <summary>
    /// Polls mouse hover/click on ClassroomHotspots only while free-roam is active.
    /// </summary>
    public sealed class ClassroomFreeRoamController : MonoBehaviour
    {
        private bool _freeRoamActive;
        private ClassroomHotspot _currentHover;

        public bool IsFreeRoamActive => _freeRoamActive;

        public void SetFreeRoamActive(bool active)
        {
            _freeRoamActive = active;
            if (!active && _currentHover != null)
            {
                _currentHover.SetHovered(false);
                _currentHover = null;
            }
        }

        private void Update()
        {
            if (!_freeRoamActive || StorySequenceRunner.Instance.IsPlaying)
                return;

            var mouse = Mouse.current;
            Camera cam = Camera.main;
            if (mouse == null || cam == null) return;

            Vector2 screenPos = mouse.position.ReadValue();
            Vector3 worldPos = cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, -cam.transform.position.z));
            Collider2D hit = Physics2D.OverlapPoint(new Vector2(worldPos.x, worldPos.y));

            ClassroomHotspot hotspot = hit != null ? hit.GetComponent<ClassroomHotspot>() : null;
            if (hotspot != _currentHover)
            {
                if (_currentHover != null) _currentHover.SetHovered(false);
                _currentHover = hotspot;
                if (_currentHover != null) _currentHover.SetHovered(true);
            }

            if (mouse.leftButton.wasPressedThisFrame && _currentHover != null)
            {
                var target = _currentHover;
                _currentHover.SetHovered(false);
                _currentHover = null;
                _freeRoamActive = false;
                target.Interact();
            }
        }
    }
}
