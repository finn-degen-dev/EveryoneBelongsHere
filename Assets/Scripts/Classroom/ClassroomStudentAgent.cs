using EveryoneBelongsHere.Audio;
using EveryoneBelongsHere.Core;
using UnityEngine;

namespace EveryoneBelongsHere.Classroom
{
    /// <summary>
    /// Drives procedural micro-motion (varied breathing, overshoot-curve lean,
    /// squash-pop reactions, teacher-proximity hunch, desk repulsion/wiggle)
    /// and StoryState-reactive world-space doodle bubbles.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class ClassroomStudentAgent : MonoBehaviour
    {
        [SerializeField] private string studentId = "bg_student";
        [SerializeField] private Transform socialTarget;
        [SerializeField] private Transform yumaTransform;
        [SerializeField] private Transform teacherTransform;
        [SerializeField] private Transform deskTransform;

        [Header("Motion Tuning")]
        [SerializeField] private float breatheSpeed = 1.4f;
        [SerializeField] private float breatheAmount = 0.006f;
        [SerializeField] private float deskShiftDistance = 0.34f;
        [SerializeField] private AnimationCurve leanPopCurve = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 4f),
            new Keyframe(0.55f, 1.25f, 0f, 0f),
            new Keyframe(0.82f, 0.94f, 0f, 0f),
            new Keyframe(1f, 1f, 0f, 0f)
        );

        private SpriteRenderer _sr;
        private Vector3 _baseLocalPos;
        private Vector3 _baseScale;
        private Vector3 _baseDeskPos;
        private Quaternion _baseDeskRot;
        private bool _hasDeskBase;
        private float _phaseOffset;
        private float _glancePopTimer;
        private bool _wasAlerted;
        private float _currentDeskShift;
        private float _whisperCooldown;
        private float _scrapeCooldown;
        private bool _wasShowingBubble;

        // Overshoot lean state
        private float _leanStart;
        private float _leanTarget;
        private float _leanCurrent;
        private float _leanElapsed = 1f;
        private const float LeanDuration = 0.24f;

        private GameObject _bubbleGo;
        private TextMesh _bubbleText;

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
            _baseLocalPos = transform.localPosition;
            _baseScale = transform.localScale;

            int hash = Mathf.Abs((gameObject.name + studentId).GetHashCode());
            _phaseOffset = (hash % 360) * 0.05f;
            breatheSpeed = 1.1f + (hash % 100) / 100f * 0.7f;

            if (deskTransform != null)
            {
                _baseDeskPos = deskTransform.position;
                _baseDeskRot = deskTransform.rotation;
                _hasDeskBase = true;
            }
            CreateDoodleBubble();
        }

        private void Update()
        {
            var state = StoryState.Instance;
            bool sharedBelonging = state.GetFlag("posterSharedBelonging") || state.groupCooperation >= 2;
            bool lowSafety = !sharedBelonging && (state.classroomSafety < 0 || state.GetFlag("firstIncidentIgnored"));
            bool highSafety = sharedBelonging || state.classroomSafety > 0;
            bool lowTrust = !sharedBelonging && (state.yumaTrust < 0 || state.GetFlag("firstIncidentIgnored"));

            float teacherDist = teacherTransform != null
                ? Vector2.Distance(transform.position, teacherTransform.position)
                : 99f;
            bool teacherNear = teacherDist < 2.1f;

            // 1. Varied breathing (subtle squash & stretch)
            float wave = Mathf.Sin(Time.time * breatheSpeed + _phaseOffset);
            float breathY = 1f + wave * breatheAmount;
            float breathX = 1f - wave * (breatheAmount * 0.3f);

            // 2. Hunch + micro-lean + doodle bubbles
            float desiredLeanX = 0f;
            float hunchY = 1f;
            float hunchX = 1f;
            float dipY = 0f;
            bool alerted = false;
            string bubbleGlyph = string.Empty;

            if (studentId == "yuma")
            {
                if (lowTrust)
                {
                    desiredLeanX = teacherNear ? -0.07f : -0.04f;
                    hunchY = teacherNear ? 0.72f : 0.84f;
                    hunchX = teacherNear ? 1.12f : 1.06f;
                    dipY = teacherNear ? -0.055f : -0.025f;
                    alerted = teacherNear;
                    bubbleGlyph = "...";
                }
            }
            else if (studentId == "student_b" || studentId == "student_c")
            {
                if (teacherNear && lowSafety)
                {
                    desiredLeanX = 0f;
                    alerted = true;
                    bubbleGlyph = string.Empty;
                }
                else if (socialTarget != null && !sharedBelonging && (state.classroomSafety <= 0 || state.GetFlag("firstIncidentIgnored")))
                {
                    float dir = Mathf.Sign(socialTarget.position.x - transform.position.x);
                    desiredLeanX = dir * 0.055f;
                    dipY = -0.01f;
                    bubbleGlyph = "...";
                }
                else if (sharedBelonging && yumaTransform != null)
                {
                    float warmDir = Mathf.Sign(yumaTransform.position.x - transform.position.x);
                    desiredLeanX = warmDir * 0.025f;
                    bubbleGlyph = string.Empty;
                }
            }
            else if (studentId == "student_a")
            {
                if (sharedBelonging)
                    bubbleGlyph = string.Empty;
                else if (highSafety)
                    bubbleGlyph = "!";
                else if (lowSafety && teacherNear)
                    bubbleGlyph = "?";
            }

            if (alerted != _wasAlerted)
            {
                _wasAlerted = alerted;
                if (alerted)
                {
                    _glancePopTimer = 0.22f;
                    AudioManager.Instance.PlaySfx("glance_pop", 0.15f);
                }
            }

            // Animate lean via overshoot curve whenever target changes
            if (!Mathf.Approximately(desiredLeanX, _leanTarget))
            {
                _leanStart = _leanCurrent;
                _leanTarget = desiredLeanX;
                _leanElapsed = 0f;
            }
            if (_leanElapsed < LeanDuration)
            {
                _leanElapsed += Time.deltaTime;
                float u = Mathf.Clamp01(_leanElapsed / LeanDuration);
                float eval = leanPopCurve.Evaluate(u);
                _leanCurrent = Mathf.LerpUnclamped(_leanStart, _leanTarget, eval);
            }
            else
            {
                _leanCurrent = _leanTarget;
            }

            // 3. Squash-and-stretch pop on reaction
            float popX = 1f;
            float popY = 1f;
            if (_glancePopTimer > 0f)
            {
                _glancePopTimer = Mathf.Max(0f, _glancePopTimer - Time.deltaTime);
                float p = _glancePopTimer / 0.22f;
                popX = Mathf.Lerp(1f, 0.78f, p);
                popY = Mathf.Lerp(1f, 1.18f, p);
            }

            transform.localScale = new Vector3(
                _baseScale.x * breathX * popX * hunchX,
                _baseScale.y * breathY * popY * hunchY,
                _baseScale.z);
            transform.localPosition = _baseLocalPos + new Vector3(_leanCurrent, dipY, 0f);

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
            _currentDeskShift = Mathf.MoveTowards(_currentDeskShift, targetShift, Time.deltaTime * 0.42f);

            Vector3 awayDir = deskTransform.position - yumaTransform.position;
            awayDir.z = 0f;
            if (awayDir.sqrMagnitude < 1e-4f) awayDir = Vector3.right;
            awayDir.Normalize();

            if (_scrapeCooldown > 0f)
                _scrapeCooldown -= Time.deltaTime;

            bool isMoving = Mathf.Abs(_currentDeskShift - prevShift) > 0.0001f;
            if (isMoving && _scrapeCooldown <= 0f)
            {
                _scrapeCooldown = 0.7f;
                AudioManager.Instance.PlaySfx("desk_scrape", 0.30f);
            }

            float wiggle = isMoving ? Mathf.Sin(Time.time * 26f + _phaseOffset) * 0.038f : 0f;
            float rockAngle = isMoving ? Mathf.Sin(Time.time * 26f + _phaseOffset) * 1.4f : 0f;
            Vector3 perp = new Vector3(-awayDir.y, awayDir.x, 0f);

            deskTransform.position = _baseDeskPos + awayDir * _currentDeskShift + perp * wiggle;
            deskTransform.rotation = _baseDeskRot * Quaternion.Euler(0f, 0f, rockAngle);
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
                AudioManager.Instance.PlaySfx("glance_pop", 0.18f);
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
