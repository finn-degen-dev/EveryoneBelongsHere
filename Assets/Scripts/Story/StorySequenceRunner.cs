using System;
using System.Collections;
using System.Collections.Generic;
using EveryoneBelongsHere.Audio;
using EveryoneBelongsHere.Classroom;
using EveryoneBelongsHere.Core;
using EveryoneBelongsHere.Puzzles;
using EveryoneBelongsHere.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EveryoneBelongsHere.Story
{
    /// <summary>
    /// Executes JSON-driven narrative sequences: dialogue with conditional branching,
    /// black-screen intertitles, title cards, teacher thoughts, audio cues, and free-roam handoffs.
    /// </summary>
    public sealed class StorySequenceRunner : MonoBehaviour
    {
        private const float CharactersPerSecond = 45f;

        private static StorySequenceRunner _instance;
        public static StorySequenceRunner Instance => EnsureInstance();
        public static bool HasInstance => _instance != null;

        public event Action<string> OnSequenceStarted;
        public event Action<string> OnSequenceCompleted;
        public event Action<StoryStep> OnFreeRoamEntered;

        private StorySequenceUI _ui;
        private StorySequenceData _currentSequence;
        private int _currentIndex = -1;
        private StoryStep _currentStep;
        private readonly List<StoryChoice> _visibleChoices = new List<StoryChoice>();

        private Coroutine _stepRoutine;
        private bool _isTyping;
        private bool _waitingForChoice;
        private bool _waitingForPuzzle;
        private bool _isPlaying;

        // Puzzle-overlay dialogue (uses real StorySequenceUI without disrupting underlying sequence)
        private bool _puzzleDialogueActive;
        private bool _puzzleChoiceActive;
        private bool _puzzleIsThought;
        private string _puzzleFullText = "";
        private Action _onPuzzleDialogueDismissed;
        private Action<int> _onPuzzleChoiceSelected;

        public bool IsPlaying => _isPlaying;
        public bool IsPuzzleDialogueActive => _puzzleDialogueActive;
        public bool IsPuzzleChoiceActive => _puzzleChoiceActive;
        public StoryStep CurrentStep => _currentStep;
        public StorySequenceUI UI => _ui;

        public static StorySequenceRunner EnsureInstance()
        {
            if (_instance != null) return _instance;

            _instance = FindAnyObjectByType<StorySequenceRunner>();
            if (_instance != null) return _instance;

            var go = new GameObject("[StorySequenceRunner]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<StorySequenceRunner>();
            return _instance;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            if (Application.isPlaying)
                DontDestroyOnLoad(gameObject);

            _ui = gameObject.AddComponent<StorySequenceUI>();
            _ui.Initialize();
            _ui.SetBackgroundClickHandler(Advance);
        }

        private void Update()
        {
            if (StoryMenuUI.Instance != null && StoryMenuUI.Instance.IsOpen)
                return;

            var kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
            {
                if (_puzzleDialogueActive)
                {
                    if (!_puzzleChoiceActive)
                        Advance();
                    return;
                }
                if (_isPlaying && !_waitingForChoice && !_waitingForPuzzle)
                    Advance();
            }
        }

        public void PlaySequence(string sequenceId, string startStepId = null)
        {
            TextAsset asset = Resources.Load<TextAsset>($"Story/{sequenceId}");
            if (asset == null)
                throw new ArgumentException($"Story sequence not found at Resources/Story/{sequenceId}.json", nameof(sequenceId));

            var data = JsonUtility.FromJson<StorySequenceData>(asset.text);
            if (data == null)
                throw new InvalidOperationException($"Failed to parse StorySequenceData from '{sequenceId}'.");

            StoryState.Instance.currentSequenceId = sequenceId;
            StoryState.Instance.currentStepId = startStepId ?? "";
            if (Application.isPlaying && sequenceId != "smoke_runner")
                StoryState.Instance.SaveDefault();

            PlaySequenceData(data, startStepId);
        }

        public void PlaySequenceData(StorySequenceData data, string startStepId = null)
        {
            if (data == null || data.steps == null || data.steps.Count == 0)
                throw new ArgumentException("StorySequenceData has no steps.", nameof(data));

            _ui.AttachCamera();
            _currentSequence = data;
            _currentIndex = -1;
            _isPlaying = true;
            _isTyping = false;
            _waitingForChoice = false;
            _waitingForPuzzle = false;
            _puzzleDialogueActive = false;
            _puzzleChoiceActive = false;
            _onPuzzleDialogueDismissed = null;
            _onPuzzleChoiceSelected = null;

            if (!string.IsNullOrEmpty(data.sceneId))
                StoryState.Instance.currentScene = data.sceneId;
            if (!string.IsNullOrEmpty(data.roomId))
                RoomManager.Instance.EnterRoom(data.roomId);

            OnSequenceStarted?.Invoke(data.id);

            int startIndex = 0;
            if (!string.IsNullOrEmpty(startStepId))
            {
                int found = FindStepIndex(startStepId);
                if (found >= 0) startIndex = found;
            }
            AdvanceToIndex(startIndex);
        }

        public bool ResumeFromSave()
        {
            if (!StoryState.Instance.LoadDefault())
                return false;

            var seating = FindAnyObjectByType<ClassroomSeatingManager>();
            if (seating != null)
                seating.ApplySeating();

            RoomManager.Instance.EnterRoom(StoryState.Instance.currentRoom);

            string seq = string.IsNullOrEmpty(StoryState.Instance.currentSequenceId)
                ? "scene_0_prologue"
                : StoryState.Instance.currentSequenceId;
            PlaySequence(seq, StoryState.Instance.currentStepId);
            return true;
        }

        public void StopSequence()
        {
            if (_stepRoutine != null)
            {
                StopCoroutine(_stepRoutine);
                _stepRoutine = null;
            }
            _isTyping = false;
            _waitingForChoice = false;
            _waitingForPuzzle = false;
            _puzzleDialogueActive = false;
            _puzzleChoiceActive = false;
            _onPuzzleDialogueDismissed = null;
            _onPuzzleChoiceSelected = null;
            _isPlaying = false;
            _currentStep = null;
            _visibleChoices.Clear();
            _ui.HideAll();
        }

        public void ShowPuzzleDialogue(string speaker, string portraitId, string text, Action onDismiss = null)
        {
            if (_stepRoutine != null)
            {
                StopCoroutine(_stepRoutine);
                _stepRoutine = null;
            }
            _isTyping = false;
            _puzzleDialogueActive = true;
            _puzzleChoiceActive = false;
            _puzzleIsThought = false;
            _puzzleFullText = text ?? string.Empty;
            _onPuzzleDialogueDismissed = onDismiss;
            _onPuzzleChoiceSelected = null;

            _ui.ShowDialogue(speaker, portraitId);
            string voiceId = !string.IsNullOrEmpty(portraitId) ? portraitId : speaker;
            _stepRoutine = StartCoroutine(TypewriterRoutine(_puzzleFullText, voiceId, _ui.SetDialogueText, showChoicesAfter: false));
        }

        public void ShowPuzzleThought(string text, Action onDismiss = null)
        {
            if (_stepRoutine != null)
            {
                StopCoroutine(_stepRoutine);
                _stepRoutine = null;
            }
            _isTyping = false;
            _puzzleDialogueActive = true;
            _puzzleChoiceActive = false;
            _puzzleIsThought = true;
            _puzzleFullText = text ?? string.Empty;
            _onPuzzleDialogueDismissed = onDismiss;
            _onPuzzleChoiceSelected = null;

            _ui.ShowThought();
            _stepRoutine = StartCoroutine(TypewriterRoutine(_puzzleFullText, "thought", _ui.SetThoughtText, showChoicesAfter: false));
        }

        public void ShowPuzzleChoices(string speaker, string portraitId, string text, List<StoryChoice> choices, Action<int> onSelect)
        {
            if (_stepRoutine != null)
            {
                StopCoroutine(_stepRoutine);
                _stepRoutine = null;
            }
            _isTyping = false;
            _puzzleDialogueActive = true;
            _puzzleChoiceActive = true;
            _puzzleIsThought = false;
            _puzzleFullText = text ?? string.Empty;
            _onPuzzleDialogueDismissed = null;
            _onPuzzleChoiceSelected = onSelect;

            _ui.ShowDialogue(speaker, portraitId);
            _ui.SetDialogueText(_puzzleFullText);
            _ui.ShowChoices(choices, SelectPuzzleChoice);
        }

        public void SelectPuzzleChoice(int index)
        {
            if (!_puzzleDialogueActive || !_puzzleChoiceActive) return;
            var cb = _onPuzzleChoiceSelected;
            DismissPuzzleDialogue();
            AudioManager.Instance.PlaySfx("ui_advance", 0.2f);
            cb?.Invoke(index);
        }

        public void DismissPuzzleDialogue()
        {
            if (_stepRoutine != null)
            {
                StopCoroutine(_stepRoutine);
                _stepRoutine = null;
            }
            _isTyping = false;
            _puzzleDialogueActive = false;
            _puzzleChoiceActive = false;
            _puzzleFullText = "";
            _onPuzzleDialogueDismissed = null;
            _onPuzzleChoiceSelected = null;
            _ui.HideAll();
        }

        public void Advance()
        {
            if (_puzzleDialogueActive)
            {
                if (_puzzleChoiceActive) return;
                if (_isTyping)
                {
                    if (_stepRoutine != null)
                    {
                        StopCoroutine(_stepRoutine);
                        _stepRoutine = null;
                    }
                    _isTyping = false;
                    if (_puzzleIsThought) _ui.SetThoughtText(_puzzleFullText, int.MaxValue);
                    else _ui.SetDialogueText(_puzzleFullText, int.MaxValue);
                    return;
                }
                AudioManager.Instance.PlaySfx("ui_advance", 0.16f);
                var cb = _onPuzzleDialogueDismissed;
                DismissPuzzleDialogue();
                cb?.Invoke();
                return;
            }

            if (!_isPlaying || _currentStep == null) return;

            if (_isTyping)
            {
                FinishTypingImmediately();
                return;
            }

            if (_waitingForChoice || _waitingForPuzzle) return;

            AudioManager.Instance.PlaySfx("ui_advance", 0.16f);

            if (!string.IsNullOrEmpty(_currentStep.nextSequence))
            {
                string nextSeq = _currentStep.nextSequence;
                PlaySequence(nextSeq);
                return;
            }

            if (!string.IsNullOrEmpty(_currentStep.nextStepId))
            {
                int target = FindStepIndex(_currentStep.nextStepId);
                if (target >= 0)
                {
                    AdvanceToIndex(target);
                    return;
                }
            }

            AdvanceToIndex(_currentIndex + 1);
        }

        public void SelectChoice(int visibleIndex)
        {
            if (!_waitingForChoice || visibleIndex < 0 || visibleIndex >= _visibleChoices.Count)
                return;

            StoryChoice choice = _visibleChoices[visibleIndex];
            _waitingForChoice = false;
            _visibleChoices.Clear();
            _ui.ClearChoices();

            StoryState.Instance.ApplyEffects(choice.effects);
            QueueEvents(choice.queueEvents);

            if (!string.IsNullOrEmpty(choice.nextSequence))
            {
                PlaySequence(choice.nextSequence);
                return;
            }

            if (!string.IsNullOrEmpty(choice.nextStepId))
            {
                int target = FindStepIndex(choice.nextStepId);
                if (target >= 0)
                {
                    AdvanceToIndex(target);
                    return;
                }
            }

            AdvanceToIndex(_currentIndex + 1);
        }

        private void AdvanceToIndex(int index)
        {
            if (_stepRoutine != null)
            {
                StopCoroutine(_stepRoutine);
                _stepRoutine = null;
            }
            _isTyping = false;

            // Skip steps whose conditions fail
            while (index < _currentSequence.steps.Count &&
                   !StoryState.Instance.EvaluateCondition(_currentSequence.steps[index].condition))
            {
                index++;
            }

            if (index >= _currentSequence.steps.Count)
            {
                string completedId = _currentSequence.id;
                StopSequence();
                OnSequenceCompleted?.Invoke(completedId);
                return;
            }

            _currentIndex = index;
            _currentStep = _currentSequence.steps[index];
            _waitingForChoice = false;
            _visibleChoices.Clear();

            if (_currentSequence.id != "smoke_runner")
                StoryState.Instance.currentStepId = _currentStep.id ?? "";

            StoryState.Instance.ApplyEffects(_currentStep.effects);
            QueueEvents(_currentStep.queueEvents);
            TriggerAudio(_currentStep);
            if (!string.IsNullOrEmpty(_currentStep.room))
                RoomManager.Instance.EnterRoom(_currentStep.room);
            else
                RoomManager.Instance.SyncRoomProps();
            if (!string.IsNullOrEmpty(_currentStep.memoryEcho))
                MemoryEchoToastUI.Instance.Show(_currentStep.memoryEcho);

            string type = string.IsNullOrEmpty(_currentStep.type) ? "dialogue" : _currentStep.type.ToLowerInvariant();
            switch (type)
            {
                case "intertitle":
                    _ui.ShowIntertitle(_currentStep.text, !_currentStep.autoAdvance, _currentStep.bgImage);
                    if (_currentStep.autoAdvance && _currentStep.duration > 0f)
                        _stepRoutine = StartCoroutine(AutoAdvanceRoutine(_currentStep.duration));
                    break;

                case "title_card":
                    _ui.ShowTitleCard(_currentStep.text, _currentStep.subtitle, _currentStep.chapter, _currentStep.speaker, !_currentStep.autoAdvance);
                    if (_currentStep.autoAdvance && _currentStep.duration > 0f)
                        _stepRoutine = StartCoroutine(AutoAdvanceRoutine(_currentStep.duration));
                    break;

                case "thought":
                    _ui.ShowThought();
                    _stepRoutine = StartCoroutine(TypewriterRoutine(_currentStep.text ?? string.Empty, "thought", _ui.SetThoughtText, showChoicesAfter: false));
                    break;

                case "free_roam":
                    _ui.HideAll();
                    _isPlaying = false;
                    OnFreeRoamEntered?.Invoke(_currentStep);
                    break;

                case "puzzle":
                    _ui.HideAll();
                    _waitingForPuzzle = true;
                    string pid = _currentStep.puzzleId;
                    if (pid == "teacher_notebook")
                    {
                        TeacherNotebookUI.Instance.Open(() =>
                        {
                            _waitingForPuzzle = false;
                            Advance();
                        });
                    }
                    else
                    {
                        string boardId = (string.IsNullOrEmpty(pid) || pid == "exhibition_poster")
                            ? "board_week4_shared"
                            : pid;
                        ExhibitionPosterPuzzleUI.Instance.Open(boardId, () =>
                        {
                            _waitingForPuzzle = false;
                            Advance();
                        });
                    }
                    break;

                default: // "dialogue"
                    _ui.ShowDialogue(_currentStep.speaker, _currentStep.portraitId);
                    string voiceId = !string.IsNullOrEmpty(_currentStep.portraitId) ? _currentStep.portraitId : _currentStep.speaker;
                    _stepRoutine = StartCoroutine(TypewriterRoutine(_currentStep.text ?? string.Empty, voiceId, _ui.SetDialogueText, showChoicesAfter: true));
                    break;
            }
        }

        private IEnumerator TypewriterRoutine(string fullText, string voiceId, Action<string, int> setText, bool showChoicesAfter)
        {
            _isTyping = true;
            float delay = 1f / CharactersPerSecond;
            int blipCounter = 0;
            int visibleCount = 0;
            string safeText = fullText ?? string.Empty;
            setText(safeText, 0);

            for (int i = 0; i < safeText.Length; i++)
            {
                if (safeText[i] == '<')
                {
                    int close = safeText.IndexOf('>', i);
                    if (close > i)
                    {
                        i = close;
                        continue;
                    }
                }

                visibleCount++;
                setText(safeText, visibleCount);
                if (!char.IsWhiteSpace(safeText[i]) && (++blipCounter % 3 == 1))
                    AudioManager.Instance.PlayVoiceBlip(voiceId, 0.75f);
                yield return new WaitForSecondsRealtime(delay);
            }

            setText(safeText, int.MaxValue);
            _isTyping = false;
            _stepRoutine = null;
            if (showChoicesAfter)
                PresentChoicesIfAny();
        }

        private void FinishTypingImmediately()
        {
            if (_stepRoutine != null)
            {
                StopCoroutine(_stepRoutine);
                _stepRoutine = null;
            }
            _isTyping = false;

            string type = (_currentStep.type ?? "dialogue").ToLowerInvariant();
            if (type == "thought")
            {
                _ui.SetThoughtText(_currentStep.text ?? string.Empty, int.MaxValue);
            }
            else
            {
                _ui.SetDialogueText(_currentStep.text ?? string.Empty, int.MaxValue);
                PresentChoicesIfAny();
            }
        }

        private void PresentChoicesIfAny()
        {
            _visibleChoices.Clear();
            if (_currentStep.choices == null || _currentStep.choices.Count == 0) return;

            foreach (var c in _currentStep.choices)
            {
                if (StoryState.Instance.EvaluateCondition(c.condition))
                    _visibleChoices.Add(c);
            }

            if (_visibleChoices.Count > 0)
            {
                _waitingForChoice = true;
                _ui.ShowChoices(_visibleChoices, SelectChoice);
            }
        }

        private IEnumerator AutoAdvanceRoutine(float duration)
        {
            yield return new WaitForSecondsRealtime(duration);
            _stepRoutine = null;
            Advance();
        }

        private int FindStepIndex(string stepId)
        {
            for (int i = 0; i < _currentSequence.steps.Count; i++)
            {
                if (string.Equals(_currentSequence.steps[i].id, stepId, StringComparison.Ordinal))
                    return i;
            }
            return -1;
        }

        private static void QueueEvents(List<DelayedEvent> events)
        {
            if (events == null) return;
            foreach (var evt in events)
                StoryState.Instance.QueueDelayedEvent(evt);
        }

        private static void TriggerAudio(StoryStep step)
        {
            if (!string.IsNullOrEmpty(step.sfx))
                AudioManager.Instance.PlaySfx(step.sfx);

            if (step.stopAmbience)
                AudioManager.Instance.StopAmbience(step.ambienceFade > 0f ? step.ambienceFade : 0.5f);
            else if (!string.IsNullOrEmpty(step.ambience))
                AudioManager.Instance.CrossfadeAmbience(
                    step.ambience,
                    step.ambienceFade > 0f ? step.ambienceFade : 0.8f,
                    step.ambienceVolume > 0f ? step.ambienceVolume : 0.10f);
        }
    }
}
