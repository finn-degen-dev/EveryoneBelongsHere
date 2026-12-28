using EveryoneBelongsHere.Audio;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EveryoneBelongsHere.Classroom
{
    /// <summary>
    /// Top-down/isometric 2D WASD/Arrow movement for the teacher,
    /// with SpriteRenderer facing, procedural 2D skeleton walk/idle animation, and footsteps.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class TeacherController : MonoBehaviour
    {
        [SerializeField] private float moveSpeed = 2.6f;

        private Rigidbody2D _rb;
        private SpriteRenderer _sr;
        private Vector2 _moveInput;

        private Transform _hip;
        private Transform _torso;
        private Transform _head;
        private Transform _legL;
        private Transform _legR;

        private Vector3 _hipBasePos;
        private Quaternion _torsoBaseRot;
        private Quaternion _headBaseRot;
        private Quaternion _legLBaseRot;
        private Quaternion _legRBaseRot;

        private float _walkPhase;
        private float _stepTimer;
        private bool _hasSkeleton;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _rb.gravityScale = 0f;
            _rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            _sr = GetComponent<SpriteRenderer>();

            _hip = transform.Find("Hip");
            if (_hip != null)
            {
                _torso = _hip.Find("Torso");
                _legL = _hip.Find("LegL");
                _legR = _hip.Find("LegR");
                if (_torso != null) _head = _torso.Find("Head");

                if (_torso != null && _head != null && _legL != null && _legR != null)
                {
                    _hasSkeleton = true;
                    _hipBasePos = _hip.localPosition;
                    _torsoBaseRot = _torso.localRotation;
                    _headBaseRot = _head.localRotation;
                    _legLBaseRot = _legL.localRotation;
                    _legRBaseRot = _legR.localRotation;
                }
            }
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null)
            {
                _moveInput = Vector2.zero;
            }
            else
            {
                float x = 0f;
                float y = 0f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) y -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) y += 1f;

                _moveInput = new Vector2(x, y).normalized;
                // teacher_standing.png faces left by default; scale X=-1 flips SpriteSkin + bones together cleanly
                if (Mathf.Abs(x) > 0.05f)
                    transform.localScale = new Vector3(x > 0f ? -1f : 1f, 1f, 1f);
            }

            UpdateAnimationAndFootsteps();
        }

        private void UpdateAnimationAndFootsteps()
        {
            bool moving = _moveInput.sqrMagnitude > 0.01f;

            if (moving)
            {
                _walkPhase += Time.deltaTime * 10f;
                _stepTimer -= Time.deltaTime;
                if (_stepTimer <= 0f)
                {
                    _stepTimer = 0.34f;
                    AudioManager.Instance.PlaySfx("footsteps", 0.25f);
                }

                if (_hasSkeleton)
                {
                    float swing = Mathf.Sin(_walkPhase);
                    float bounce = Mathf.Abs(swing);
                    _hip.localPosition = _hipBasePos + new Vector3(0f, bounce * 0.015f, 0f);
                    _legL.localRotation = _legLBaseRot * Quaternion.Euler(0f, 0f, swing * 9f);
                    _legR.localRotation = _legRBaseRot * Quaternion.Euler(0f, 0f, -swing * 9f);
                    _torso.localRotation = _torsoBaseRot * Quaternion.Euler(0f, 0f, -swing * 2.0f);
                    _head.localRotation = _headBaseRot * Quaternion.Euler(0f, 0f, swing * 1.5f);
                }
            }
            else
            {
                _stepTimer = 0.05f;
                if (_hasSkeleton)
                {
                    float idle = Mathf.Sin(Time.time * 2.1f);
                    _hip.localPosition = Vector3.Lerp(_hip.localPosition, _hipBasePos + new Vector3(0f, idle * 0.006f, 0f), Time.deltaTime * 8f);
                    _legL.localRotation = Quaternion.Slerp(_legL.localRotation, _legLBaseRot, Time.deltaTime * 10f);
                    _legR.localRotation = Quaternion.Slerp(_legR.localRotation, _legRBaseRot, Time.deltaTime * 10f);
                    _torso.localRotation = Quaternion.Slerp(_torso.localRotation, _torsoBaseRot * Quaternion.Euler(0f, 0f, idle * 1.0f), Time.deltaTime * 8f);
                    _head.localRotation = Quaternion.Slerp(_head.localRotation, _headBaseRot * Quaternion.Euler(0f, 0f, -idle * 1.2f), Time.deltaTime * 8f);
                }
            }
        }

        private void FixedUpdate()
        {
            _rb.linearVelocity = _moveInput * moveSpeed;
        }
    }
}
