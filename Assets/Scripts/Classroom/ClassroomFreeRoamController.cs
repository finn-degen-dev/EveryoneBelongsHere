using EveryoneBelongsHere.Story;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EveryoneBelongsHere.Classroom
{
    /// <summary>
    /// Polls mouse hover/click on ClassroomHotspots only while free-roam is active,
    /// and blinks all available hotspots gently after 10 seconds without interaction.
    /// </summary>
    public sealed class ClassroomFreeRoamController : MonoBehaviour
    {
        [SerializeField] private float idleHintDelay = 10f;
        [SerializeField] private float idleHintDuration = 4.2f;

        private bool _freeRoamActive;
        private ClassroomHotspot _currentHover;
        private float _idleTimer;
        private bool _blinking;
        private float _blinkElapsed;
        private ClassroomHotspot[] _activeHotspots = System.Array.Empty<ClassroomHotspot>();

        public bool IsFreeRoamActive => _freeRoamActive;
        public bool IsIdleHintBlinking => _blinking;

        private void OnDisable()
        {
            ClearIdleHints();
        }

        public void SetFreeRoamActive(bool active)
        {
            _freeRoamActive = active;
            _idleTimer = 0f;
            ClearIdleHints();

            if (!active && _currentHover != null)
            {
                _currentHover.SetHovered(false);
                _currentHover = null;
            }
        }

        public void TriggerIdleHintNow(float initialPhase01 = 0.16f)
        {
            _activeHotspots = FindObjectsByType<ClassroomHotspot>(FindObjectsSortMode.None);
            _blinking = true;
            _blinkElapsed = Mathf.Clamp01(initialPhase01) * idleHintDuration;
            float pulse = ComputeBlinkPulse(_blinkElapsed);
            ApplyIdlePulse(pulse);
        }

        private float ComputeBlinkPulse(float elapsed)
        {
            return 0.5f - 0.5f * Mathf.Cos((elapsed / Mathf.Max(0.1f, idleHintDuration)) * 3f * Mathf.PI * 2f);
        }

        private void ApplyIdlePulse(float pulse)
        {
            for (int i = 0; i < _activeHotspots.Length; i++)
            {
                if (_activeHotspots[i] != null && _activeHotspots[i].gameObject.activeInHierarchy)
                    _activeHotspots[i].SetIdleHintPulse(pulse);
            }
        }

        private void ClearIdleHints()
        {
            if (!_blinking && _activeHotspots.Length == 0) return;
            _blinking = false;
            _blinkElapsed = 0f;
            for (int i = 0; i < _activeHotspots.Length; i++)
            {
                if (_activeHotspots[i] != null)
                    _activeHotspots[i].SetIdleHintPulse(0f);
            }
            foreach (var h in Resources.FindObjectsOfTypeAll<ClassroomHotspot>())
            {
                if (h != null && h.gameObject.scene.IsValid())
                    h.SetIdleHintPulse(0f);
            }
            _activeHotspots = System.Array.Empty<ClassroomHotspot>();
        }

        private void Update()
        {
            if (!_freeRoamActive || StorySequenceRunner.Instance.IsPlaying || StoryMenuUI.Instance.IsOpen)
            {
                if (_blinking) ClearIdleHints();
                return;
            }

            var mouse = Mouse.current;
            var kb = Keyboard.current;
            Camera cam = Camera.main;
            if (mouse == null || cam == null) return;

            Vector2 screenPos = mouse.position.ReadValue();
            bool keyPressed = kb != null && kb.anyKey.wasPressedThisFrame;
            bool clicked = mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame;

            if (keyPressed || clicked)
            {
                _idleTimer = 0f;
                if (_blinking) ClearIdleHints();
            }
            else if (_blinking)
            {
                _blinkElapsed += Time.unscaledDeltaTime;
                if (_blinkElapsed >= idleHintDuration)
                {
                    ClearIdleHints();
                    _idleTimer = 0f;
                }
                else
                {
                    ApplyIdlePulse(ComputeBlinkPulse(_blinkElapsed));
                }
            }
            else
            {
                _idleTimer += Time.unscaledDeltaTime;
                if (_idleTimer >= idleHintDelay)
                {
                    _activeHotspots = FindObjectsByType<ClassroomHotspot>(FindObjectsSortMode.None);
                    _blinking = true;
                    _blinkElapsed = 0f;
                    ApplyIdlePulse(0f);
                }
            }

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
                ClearIdleHints();
                target.Interact();
            }
        }
    }
}
