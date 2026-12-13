using EveryoneBelongsHere.Audio;
using EveryoneBelongsHere.Core;
using UnityEngine;

namespace EveryoneBelongsHere.Classroom
{
    /// <summary>
    /// Drives procedural micro-motion (breathing, glance squash-pop, social lean,
    /// teacher-proximity reactions, desk repulsion/wiggle when trust or safety drops)
    /// and StoryState-reactive world-space doodle bubbles.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class ClassroomStudentAgent : MonoBehaviour
    {
        [SerializeField] private string studentId = "yuma";
        [SerializeField] private Transform socialTarget;
        [SerializeField] private Transform yumaTransform;
        [SerializeField] private Transform teacherTransform;
        [SerializeField] private Transform deskTransform;
        [SerializeField] private float breatheSpeed = 1.8f;
        [SerializeField] private float breatheAmount = 0.02f;
        [SerializeField] private float deskShiftDistance = 0.16f;

        private SpriteRenderer _sr;
        private Vector3 _baseScale;
        private Vector3 _baseDeskPos;
        private bool _hasDeskBase;
        private float _phaseOffset;
        private float _glancePopTimer;
        private bool _lastFlipX;
        private float _currentDeskShift;
        private float _whisperCooldown;
        private float _scrapeCooldown;
        private bool _wasShowingBubble;

        private GameObject _bubbleGo;
        private TextMesh _bubbleText;

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            _baseScale = transform.localScale;
            _phaseOffset = (studentId ?? string.Empty).GetHashCode() * 0.37f;
            _lastFlipX = _sr.flipX;
            if (deskTransform != null)
            {
                _baseDeskPos = deskTransform.position;
                _hasDeskBase = true;
            }
            CreateDoodleBubble();
        }

        private void Update()
        {
            var state = StoryState.Instance;
            bool lowSafety = state.classroomSafety < 0 || state.GetFlag("firstIncidentIgnored");
            bool highSafety = state.classroomSafety > 0;
            bool lowTrust = state.yumaTrust < 0 || state.GetFlag("firstIncidentIgnored");

            float teacherDist = teacherTransform != null
                ? Vector2.Distance(transform.position, teacherTransform.position)
                : 99f;
            bool teacherNear = teacherDist < 2.0f;

            // 1. Subtle breathing + hunch when Yuma has low trust and teacher approaches
            float wave = Mathf.Sin(Time.time * breatheSpeed + _phaseOffset);
            float scaleY = 1f + wave * breatheAmount;
            float hunch = (studentId == "yuma" && lowTrust && teacherNear) ? 0.94f : 1f;

            // 2. Social lean, glance direction, and world-space doodle bubbles
            float targetTilt = 0f;
            bool desiredFlipX = _lastFlipX;
            string bubbleGlyph = string.Empty;

            if (studentId == "yuma")
            {
                if (lowTrust)
                {
                    targetTilt = teacherNear ? -5.0f : -3.0f;
                    desiredFlipX = teacherTransform != null && teacherTransform.position.x > transform.position.x;
                    bubbleGlyph = "...";
                }
                else if (state.yumaTrust > 0)
                {
                    targetTilt = 1.0f;
                }
            }
            else if (studentId == "student_b" || studentId == "student_c")
            {
                if (teacherNear && lowSafety)
                {
                    // Snap upright and look away when teacher approaches
                    targetTilt = 0f;
                    desiredFlipX = teacherTransform.position.x > transform.position.x;
                    bubbleGlyph = string.Empty;
                }
                else if (socialTarget != null && (state.classroomSafety <= 0 || state.GetFlag("firstIncidentIgnored")))
                {
                    float dir = Mathf.Sign(socialTarget.position.x - transform.position.x);
                    targetTilt = -dir * 3.5f;
                    desiredFlipX = dir < 0f;
                    bubbleGlyph = "...";
                }
            }
            else if (studentId == "student_a")
            {
                if (highSafety)
                    bubbleGlyph = "!";
                else if (lowSafety && teacherNear)
                    bubbleGlyph = "?";
            }

            if (desiredFlipX != _lastFlipX)
            {
                _lastFlipX = desiredFlipX;
                _sr.flipX = desiredFlipX;
                _glancePopTimer = 0.09f;
                AudioManager.Instance.PlaySfx("glance_pop", 0.25f);
            }

            // 3. Squash-and-stretch pop on glance
            float popX = 1f;
            float popY = 1f;
            if (_glancePopTimer > 0f)
            {
                _glancePopTimer = Mathf.Max(0f, _glancePopTimer - Time.deltaTime);
                float p = _glancePopTimer / 0.09f;
                popX = Mathf.Lerp(1f, 0.86f, p);
                popY = Mathf.Lerp(1f, 1.08f, p);
            }

            transform.localScale = new Vector3(_baseScale.x * popX * hunch, _baseScale.y * scaleY * popY * hunch, _baseScale.z);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, Quaternion.Euler(0f, 0f, targetTilt), Time.deltaTime * 6f);

            UpdateDeskRepulsion(lowSafety);
            UpdateWhisperAudio(bubbleGlyph, teacherDist);
            UpdateDoodleBubble(bubbleGlyph);
        }

        private void UpdateWhisperAudio(string bubbleGlyph, float teacherDist)
        {
            if (_whisperCooldown > 0f)
                _whisperCooldown -= Time.deltaTime;

            bool isWhispering = (studentId == "student_b" || studentId == "student_c") && bubbleGlyph == "...";
            if (!isWhispering || _whisperCooldown > 0f) return;

            _whisperCooldown = Random.Range(3.5f, 6.5f);
            float distAtten = Mathf.Clamp01(1f - teacherDist / 7f);
            AudioManager.Instance.PlaySfx("whisper", 0.35f * Mathf.Max(0.25f, distAtten));
        }

        private void UpdateDeskRepulsion(bool lowSafety)
        {
            if (!_hasDeskBase || deskTransform == null || yumaTransform == null || studentId == "yuma")
                return;

            float targetShift = lowSafety ? deskShiftDistance : 0f;
            float prevShift = _currentDeskShift;
            _currentDeskShift = Mathf.MoveTowards(_currentDeskShift, targetShift, Time.deltaTime * 0.25f);

            Vector3 awayDir = (deskTransform.position - yumaTransform.position);
            awayDir.z = 0f;
            if (awayDir.sqrMagnitude < 1e-4f) awayDir = Vector3.right;
            awayDir.Normalize();

            if (_scrapeCooldown > 0f)
                _scrapeCooldown -= Time.deltaTime;

            // Subtle nervous wiggle while actively shifting apart
            bool isMoving = Mathf.Abs(_currentDeskShift - prevShift) > 0.0001f;
            if (isMoving && _scrapeCooldown <= 0f)
            {
                _scrapeCooldown = 0.8f;
                AudioManager.Instance.PlaySfx("desk_scrape", 0.30f);
            }
            float wiggle = isMoving ? Mathf.Sin(Time.time * 22f + _phaseOffset) * 0.015f : 0f;
            Vector3 perp = new Vector3(-awayDir.y, awayDir.x, 0f);

            deskTransform.position = _baseDeskPos + awayDir * _currentDeskShift + perp * wiggle;
        }

        private void CreateDoodleBubble()
        {
            _bubbleGo = new GameObject("DoodleBubble");
            _bubbleGo.transform.SetParent(transform, false);
            _bubbleGo.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            _bubbleGo.transform.localScale = Vector3.zero;

            _bubbleText = _bubbleGo.AddComponent<TextMesh>();
            _bubbleText.alignment = TextAlignment.Center;
            _bubbleText.anchor = TextAnchor.MiddleCenter;
            _bubbleText.fontSize = 36;
            _bubbleText.characterSize = 0.06f;
            _bubbleText.color = new Color(0.22f, 0.20f, 0.18f, 0.9f);

            var font = Resources.Load<Font>("Fonts/PatrickHand-Regular");
            if (font != null)
            {
                _bubbleText.font = font;
                _bubbleGo.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            }

            _bubbleGo.GetComponent<MeshRenderer>().sortingOrder = 30;
        }

        private void UpdateDoodleBubble(string glyph)
        {
            bool show = !string.IsNullOrEmpty(glyph);
            if (show && !_wasShowingBubble)
                AudioManager.Instance.PlaySfx("glance_pop", 0.20f);
            _wasShowingBubble = show;

            float target = show ? 1f : 0f;
            if (show && _bubbleText.text != glyph)
                _bubbleText.text = glyph;

            float s = Mathf.Lerp(_bubbleGo.transform.localScale.x, target, Time.deltaTime * 10f);
            _bubbleGo.transform.localScale = new Vector3(s, s, 1f);
            _bubbleGo.transform.rotation = Quaternion.identity;
        }
    }
}
