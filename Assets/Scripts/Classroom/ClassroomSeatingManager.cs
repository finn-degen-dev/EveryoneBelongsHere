using System;
using System.Collections.Generic;
using EveryoneBelongsHere.Core;
using EveryoneBelongsHere.Story;
using UnityEngine;

namespace EveryoneBelongsHere.Classroom
{
    /// <summary>
    /// Maps students to named SeatAnchor Transforms (which can live as children of
    /// desk-pair objects so seats move with desks) and handles StoryState-driven
    /// seat swaps or absences across chapters.
    /// </summary>
    public sealed class ClassroomSeatingManager : MonoBehaviour
    {
        [Serializable]
        public struct SeatEntry
        {
            public string seatId;
            public Transform anchor;
        }

        [Serializable]
        public struct StudentSeatRule
        {
            public string studentId;
            public ClassroomStudentAgent agent;
            public string defaultSeatId;
            public string hideIfFlag;
        }

        [SerializeField] private List<SeatEntry> seats = new List<SeatEntry>();
        [SerializeField] private List<StudentSeatRule> students = new List<StudentSeatRule>();

        private readonly Dictionary<string, string> _overrides = new Dictionary<string, string>(StringComparer.Ordinal);
        private bool _lastYumaAbsent;

        private void OnEnable()
        {
            StorySequenceRunner.Instance.OnFreeRoamEntered += HandleFreeRoam;
        }

        private void OnDisable()
        {
            if (StorySequenceRunner.HasInstance)
                StorySequenceRunner.Instance.OnFreeRoamEntered -= HandleFreeRoam;
        }

        private void Start()
        {
            _lastYumaAbsent = StoryState.Instance.GetFlag("yumaAbsent");
            ApplySeating();
        }

        private void Update()
        {
            bool absent = StoryState.Instance.GetFlag("yumaAbsent");
            if (absent != _lastYumaAbsent)
            {
                _lastYumaAbsent = absent;
                ApplySeating();
            }
        }

        private void HandleFreeRoam(StoryStep _) => ApplySeating();

        public void AssignSeat(string studentId, string seatId)
        {
            if (string.IsNullOrEmpty(studentId) || string.IsNullOrEmpty(seatId)) return;
            _overrides[studentId] = seatId;
            ApplySeating();
        }

        public void ApplySeating()
        {
            var state = StoryState.Instance;
            foreach (var rule in students)
            {
                if (rule.agent == null) continue;

                bool hidden = !string.IsNullOrEmpty(rule.hideIfFlag) && state.GetFlag(rule.hideIfFlag);
                rule.agent.gameObject.SetActive(!hidden);
                if (hidden) continue;

                string targetSeat = _overrides.TryGetValue(rule.studentId, out string ov) ? ov : rule.defaultSeatId;
                Transform anchor = FindSeat(targetSeat);
                if (anchor != null)
                    rule.agent.transform.position = anchor.position;
            }
        }

        private Transform FindSeat(string seatId)
        {
            if (string.IsNullOrEmpty(seatId)) return null;
            for (int i = 0; i < seats.Count; i++)
            {
                if (string.Equals(seats[i].seatId, seatId, StringComparison.Ordinal))
                    return seats[i].anchor;
            }
            return null;
        }
    }
}
