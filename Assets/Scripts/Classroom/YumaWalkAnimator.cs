using System;
using EveryoneBelongsHere.Audio;
using UnityEngine;

namespace EveryoneBelongsHere.Classroom
{
    /// <summary>
    /// Procedural 5-bone 2D skeleton walk/idle animator and waypoint mover for standing Yūma,
    /// matching TeacherController's animation feel and footstep cadence.
    /// </summary>
    public sealed class YumaWalkAnimator : MonoBehaviour
    {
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
        private bool _hasSkeleton;

        private Vector3[] _waypoints;
        private int _wpIndex;
        private float _moveSpeed = 2.1f;
        private float _finalFacingX = 1f;
        private Action _onArrived;
        private bool _isWalking;
        private bool _poseLocked;

        private float _walkPhase;
        private float _stepTimer;

        public bool IsWalking => _isWalking;

        private void Awake()
        {
            EnsureRigCached();
        }

        private void OnDisable()
        {
            _isWalking = false;
            _waypoints = null;
            _onArrived = null;
        }

        public void EnsureRigCached()
        {
            if (_hasSkeleton) return;

            _hip = transform.Find("Hip");
            if (_hip == null) return;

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

        public void WalkPath(Vector3[] waypoints, float speed = 2.1f, float finalFacingX = 1f, Action onArrived = null)
        {
            EnsureRigCached();
            _poseLocked = false;
            _onArrived = onArrived;
            _moveSpeed = Mathf.Max(0.2f, speed);
            _finalFacingX = finalFacingX >= 0f ? 1f : -1f;

            if (waypoints == null || waypoints.Length == 0)
            {
                _isWalking = false;
                _waypoints = null;
                transform.localScale = new Vector3(_finalFacingX, 1f, 1f);
                _onArrived?.Invoke();
                return;
            }

            transform.position = waypoints[0];
            _waypoints = waypoints;
            _wpIndex = waypoints.Length > 1 ? 1 : 0;
            _walkPhase = 0f;
            _stepTimer = 0.05f;
            _isWalking = waypoints.Length > 1;

            if (!_isWalking)
            {
                transform.localScale = new Vector3(_finalFacingX, 1f, 1f);
                var cb = _onArrived;
                _onArrived = null;
                cb?.Invoke();
            }
        }

        public void SnapIdleAt(Vector3 pos, float facingX = 1f)
        {
            EnsureRigCached();
            _isWalking = false;
            _poseLocked = false;
            _waypoints = null;
            _onArrived = null;
            transform.position = pos;
            transform.localScale = new Vector3(facingX >= 0f ? 1f : -1f, 1f, 1f);
            ResetBonesToRest();
        }

        public void StopWalk()
        {
            _isWalking = false;
            _waypoints = null;
            _onArrived = null;
        }

        public void PoseWalkFrame(float phaseRad, float facingX = 1f)
        {
            EnsureRigCached();
            _isWalking = false;
            _poseLocked = true;
            transform.localScale = new Vector3(facingX >= 0f ? 1f : -1f, 1f, 1f);
            ApplyWalkPose(phaseRad);
        }

        private void Update()
        {
            if (_poseLocked) return;
            EnsureRigCached();

            if (_isWalking && _waypoints != null && _wpIndex < _waypoints.Length)
            {
                Vector3 target = _waypoints[_wpIndex];
                Vector3 delta = target - transform.position;
                delta.z = 0f;

                if (Mathf.Abs(delta.x) > 0.02f)
                {
                    // yuma_standing.png faces left by default; scale X=-1 flips SpriteSkin + bones together cleanly
                    transform.localScale = new Vector3(delta.x > 0f ? -1f : 1f, 1f, 1f);
                }

                float step = _moveSpeed * Time.deltaTime;
                if (delta.magnitude <= step)
                {
                    transform.position = target;
                    _wpIndex++;
                    if (_wpIndex >= _waypoints.Length)
                    {
                        _isWalking = false;
                        _waypoints = null;
                        transform.localScale = new Vector3(_finalFacingX, 1f, 1f);
                        var cb = _onArrived;
                        _onArrived = null;
                        cb?.Invoke();
                    }
                }
                else
                {
                    transform.position += delta.normalized * step;
                }

                _walkPhase += Time.deltaTime * 10f;
                _stepTimer -= Time.deltaTime;
                if (_stepTimer <= 0f)
                {
                    _stepTimer = 0.34f;
                    AudioManager.Instance.PlaySfx("footsteps", 0.22f);
                }

                ApplyWalkPose(_walkPhase);
            }
            else
            {
                _stepTimer = 0.05f;
                if (_hasSkeleton)
                {
                    float idle = Mathf.Sin(Time.time * 2.1f + 0.9f);
                    _hip.localPosition = Vector3.Lerp(_hip.localPosition, _hipBasePos + new Vector3(0f, idle * 0.006f, 0f), Time.deltaTime * 8f);
                    _legL.localRotation = Quaternion.Slerp(_legL.localRotation, _legLBaseRot, Time.deltaTime * 10f);
                    _legR.localRotation = Quaternion.Slerp(_legR.localRotation, _legRBaseRot, Time.deltaTime * 10f);
                    _torso.localRotation = Quaternion.Slerp(_torso.localRotation, _torsoBaseRot * Quaternion.Euler(0f, 0f, idle * 1.0f), Time.deltaTime * 8f);
                    _head.localRotation = Quaternion.Slerp(_head.localRotation, _headBaseRot * Quaternion.Euler(0f, 0f, -idle * 1.2f), Time.deltaTime * 8f);
                }
            }
        }

        private void ApplyWalkPose(float phaseRad)
        {
            if (!_hasSkeleton) return;
            float swing = Mathf.Sin(phaseRad);
            float bounce = Mathf.Abs(swing);
            _hip.localPosition = _hipBasePos + new Vector3(0f, bounce * 0.015f, 0f);
            _legL.localRotation = _legLBaseRot * Quaternion.Euler(0f, 0f, swing * 9f);
            _legR.localRotation = _legRBaseRot * Quaternion.Euler(0f, 0f, -swing * 9f);
            _torso.localRotation = _torsoBaseRot * Quaternion.Euler(0f, 0f, -swing * 2.0f);
            _head.localRotation = _headBaseRot * Quaternion.Euler(0f, 0f, swing * 1.5f);
        }

        private void ResetBonesToRest()
        {
            if (!_hasSkeleton) return;
            _hip.localPosition = _hipBasePos;
            _legL.localRotation = _legLBaseRot;
            _legR.localRotation = _legRBaseRot;
            _torso.localRotation = _torsoBaseRot;
            _head.localRotation = _headBaseRot;
        }
    }
}
