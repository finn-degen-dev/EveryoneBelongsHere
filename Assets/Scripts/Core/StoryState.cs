using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace EveryoneBelongsHere.Core
{
    [Serializable]
    public struct StateEffect
    {
        public string stat;
        public int delta;
        public string flag;
        public bool flagValue;
    }

    [Serializable]
    public class DelayedEvent
    {
        public string id;
        public string triggerScene;
        public string condition;
        public string sequenceId;
    }

    [Serializable]
    public class FlagEntry
    {
        public string key;
        public bool value;
    }

    [Serializable]
    public class StorySaveData
    {
        public int yumaTrust;
        public int classroomSafety;
        public int peerUnderstanding;
        public int teacherCredibility;
        public int exhibitionProgress;
        public int researchAccuracy;
        public int groupCooperation;
        public string currentScene;
        public string currentRoom = "classroom";
        public string currentSequenceId = "scene_0_prologue";
        public string currentStepId = "";
        public List<FlagEntry> flags = new List<FlagEntry>();
        public List<DelayedEvent> delayedEvents = new List<DelayedEvent>();
        public List<string> memoryEchoes = new List<string>();
    }

    /// <summary>
    /// Persistent narrative state: hidden relationship/exhibition ints, story flags,
    /// delayed consequence queue, and JSON save/load.
    /// </summary>
    public sealed class StoryState
    {
        private static StoryState _instance;
        public static StoryState Instance => _instance ??= new StoryState();

        private const string PrefsSaveKey = "EBH_SaveJson";

        public int yumaTrust;
        public int classroomSafety;
        public int peerUnderstanding;
        public int teacherCredibility;
        public int exhibitionProgress;
        public int researchAccuracy;
        public int groupCooperation;
        public string currentScene = "scene_0_prologue";
        public string currentRoom = "classroom";
        public string currentSequenceId = "scene_0_prologue";
        public string currentStepId = "";

        public static string DefaultSavePath => Path.Combine(Application.persistentDataPath, "save.json");

        private readonly Dictionary<string, bool> _flags = new Dictionary<string, bool>(StringComparer.Ordinal);
        private readonly List<DelayedEvent> _delayedEvents = new List<DelayedEvent>();
        private readonly List<string> _memoryEchoes = new List<string>();

        public IReadOnlyDictionary<string, bool> Flags => _flags;
        public IReadOnlyList<DelayedEvent> DelayedEvents => _delayedEvents;
        public IReadOnlyList<string> MemoryEchoes => _memoryEchoes;

        public void RecordMemoryEcho(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            if (!_memoryEchoes.Contains(text))
                _memoryEchoes.Add(text);
        }

        public void Reset()
        {
            yumaTrust = 0;
            classroomSafety = 0;
            peerUnderstanding = 0;
            teacherCredibility = 0;
            exhibitionProgress = 0;
            researchAccuracy = 0;
            groupCooperation = 0;
            currentScene = "scene_0_prologue";
            currentRoom = "classroom";
            currentSequenceId = "scene_0_prologue";
            currentStepId = "";
            _flags.Clear();
            _delayedEvents.Clear();
            _memoryEchoes.Clear();
        }

        public bool GetFlag(string key) =>
            !string.IsNullOrEmpty(key) && _flags.TryGetValue(key, out bool val) && val;

        public void SetFlag(string key, bool value = true)
        {
            if (string.IsNullOrEmpty(key)) return;
            _flags[key] = value;
        }

        public int GetStat(string statName)
        {
            return statName switch
            {
                "yumaTrust" => yumaTrust,
                "classroomSafety" => classroomSafety,
                "peerUnderstanding" => peerUnderstanding,
                "teacherCredibility" => teacherCredibility,
                "exhibitionProgress" => exhibitionProgress,
                "researchAccuracy" => researchAccuracy,
                "groupCooperation" => groupCooperation,
                _ => throw new ArgumentException($"Unknown story stat: '{statName}'", nameof(statName))
            };
        }

        public void ModifyStat(string statName, int delta)
        {
            switch (statName)
            {
                case "yumaTrust": yumaTrust += delta; break;
                case "classroomSafety": classroomSafety += delta; break;
                case "peerUnderstanding": peerUnderstanding += delta; break;
                case "teacherCredibility": teacherCredibility += delta; break;
                case "exhibitionProgress": exhibitionProgress += delta; break;
                case "researchAccuracy": researchAccuracy += delta; break;
                case "groupCooperation": groupCooperation += delta; break;
                default:
                    throw new ArgumentException($"Unknown story stat: '{statName}'", nameof(statName));
            }
        }

        public void ApplyEffects(IEnumerable<StateEffect> effects)
        {
            if (effects == null) return;
            foreach (var effect in effects)
            {
                if (!string.IsNullOrEmpty(effect.stat) && effect.delta != 0)
                    ModifyStat(effect.stat, effect.delta);
                if (!string.IsNullOrEmpty(effect.flag))
                    SetFlag(effect.flag, effect.flagValue);
            }
        }

        public void QueueDelayedEvent(DelayedEvent evt)
        {
            if (evt == null || string.IsNullOrEmpty(evt.id)) return;
            _delayedEvents.Add(evt);
        }

        /// <summary>
        /// Returns and removes all queued events matching the target scene whose conditions pass.
        /// </summary>
        public List<DelayedEvent> ConsumeDueEvents(string sceneId)
        {
            var due = new List<DelayedEvent>();
            for (int i = _delayedEvents.Count - 1; i >= 0; i--)
            {
                var evt = _delayedEvents[i];
                if (!string.Equals(evt.triggerScene, sceneId, StringComparison.Ordinal))
                    continue;
                if (!EvaluateCondition(evt.condition))
                    continue;

                due.Add(evt);
                _delayedEvents.RemoveAt(i);
            }
            due.Reverse();
            return due;
        }

        /// <summary>
        /// Evaluates simple flag/stat conditions joined by '&amp;&amp;' (e.g. "firstIncidentAddressed &amp;&amp; yumaTrust >= 1").
        /// </summary>
        public bool EvaluateCondition(string expression)
        {
            if (string.IsNullOrWhiteSpace(expression)) return true;

            string[] clauses = expression.Split(new[] { "&&" }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string rawClause in clauses)
            {
                if (!EvaluateSingleClause(rawClause.Trim()))
                    return false;
            }
            return true;
        }

        private bool EvaluateSingleClause(string clause)
        {
            if (string.IsNullOrEmpty(clause)) return true;

            string[] ops = { ">=", "<=", "==", "!=", ">", "<" };
            foreach (string op in ops)
            {
                int idx = clause.IndexOf(op, StringComparison.Ordinal);
                if (idx <= 0) continue;

                string lhs = clause.Substring(0, idx).Trim();
                string rhs = clause.Substring(idx + op.Length).Trim();
                if (!int.TryParse(rhs, out int target))
                    return false;

                int actual = GetStat(lhs);
                return op switch
                {
                    ">=" => actual >= target,
                    "<=" => actual <= target,
                    "==" => actual == target,
                    "!=" => actual != target,
                    ">" => actual > target,
                    "<" => actual < target,
                    _ => false
                };
            }

            if (clause.StartsWith("!", StringComparison.Ordinal))
                return !GetFlag(clause.Substring(1).Trim());

            return GetFlag(clause);
        }

        public string ToJson(bool prettyPrint = false)
        {
            var data = new StorySaveData
            {
                yumaTrust = yumaTrust,
                classroomSafety = classroomSafety,
                peerUnderstanding = peerUnderstanding,
                teacherCredibility = teacherCredibility,
                exhibitionProgress = exhibitionProgress,
                researchAccuracy = researchAccuracy,
                groupCooperation = groupCooperation,
                currentScene = currentScene,
                currentRoom = currentRoom,
                currentSequenceId = currentSequenceId,
                currentStepId = currentStepId
            };

            foreach (var kv in _flags)
                data.flags.Add(new FlagEntry { key = kv.Key, value = kv.Value });

            data.delayedEvents.AddRange(_delayedEvents);
            data.memoryEchoes.AddRange(_memoryEchoes);
            return JsonUtility.ToJson(data, prettyPrint);
        }

        public void FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new ArgumentException("JSON string cannot be empty.", nameof(json));

            var data = JsonUtility.FromJson<StorySaveData>(json);
            if (data == null)
                throw new InvalidOperationException("Failed to deserialize StorySaveData.");

            yumaTrust = data.yumaTrust;
            classroomSafety = data.classroomSafety;
            peerUnderstanding = data.peerUnderstanding;
            teacherCredibility = data.teacherCredibility;
            exhibitionProgress = data.exhibitionProgress;
            researchAccuracy = data.researchAccuracy;
            groupCooperation = data.groupCooperation;
            currentScene = string.IsNullOrEmpty(data.currentScene) ? "scene_0_prologue" : data.currentScene;
            currentRoom = string.IsNullOrEmpty(data.currentRoom) ? "classroom" : data.currentRoom;
            currentSequenceId = string.IsNullOrEmpty(data.currentSequenceId) ? "scene_0_prologue" : data.currentSequenceId;
            currentStepId = data.currentStepId ?? "";

            _flags.Clear();
            if (data.flags != null)
            {
                foreach (var entry in data.flags)
                {
                    if (!string.IsNullOrEmpty(entry.key))
                        _flags[entry.key] = entry.value;
                }
            }

            _delayedEvents.Clear();
            if (data.delayedEvents != null)
                _delayedEvents.AddRange(data.delayedEvents);

            _memoryEchoes.Clear();
            if (data.memoryEchoes != null)
                _memoryEchoes.AddRange(data.memoryEchoes);
        }

        public void SaveToFile(string path)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            File.WriteAllText(path, ToJson(prettyPrint: true));
        }

        public bool LoadFromFile(string path)
        {
            if (!File.Exists(path)) return false;
            FromJson(File.ReadAllText(path));
            return true;
        }

        public bool HasSave()
        {
            if (PlayerPrefs.HasKey(PrefsSaveKey)) return true;
#if !UNITY_WEBGL
            if (File.Exists(DefaultSavePath)) return true;
#endif
            return false;
        }

        public void SaveDefault()
        {
            string json = ToJson(prettyPrint: true);
            PlayerPrefs.SetString(PrefsSaveKey, json);
            PlayerPrefs.Save();
#if !UNITY_WEBGL
            SaveToFile(DefaultSavePath);
#endif
        }

        public bool LoadDefault()
        {
#if !UNITY_WEBGL
            if (LoadFromFile(DefaultSavePath))
                return true;
#endif
            if (!PlayerPrefs.HasKey(PrefsSaveKey))
                return false;
            string json = PlayerPrefs.GetString(PrefsSaveKey);
            if (string.IsNullOrWhiteSpace(json))
                return false;
            FromJson(json);
            return true;
        }
    }
}
