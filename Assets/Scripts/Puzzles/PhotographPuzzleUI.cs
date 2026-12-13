using System;
using System.Collections.Generic;
using EveryoneBelongsHere.Audio;
using EveryoneBelongsHere.Core;
using UnityEngine;
using UnityEngine.UI;

namespace EveryoneBelongsHere.Puzzles
{
    /// <summary>
    /// Interactive Historical Photograph puzzle (Chapter 3, Puzzle 1):
    /// Inspect primary-source regions on the 1940 Nie Rongzhen &amp; Kato Mihoko photograph
    /// and guide students through 3 evidence-based historical questions.
    /// </summary>
    public sealed class PhotographPuzzleUI : MonoBehaviour
    {
        private static readonly Color PaperCream = new Color(0.96f, 0.93f, 0.86f, 0.98f);
        private static readonly Color InkDark = new Color(0.20f, 0.18f, 0.16f, 1f);
        private static readonly Color InkMuted = new Color(0.42f, 0.38f, 0.34f, 1f);
        private static readonly Color AccentGreen = new Color(0.24f, 0.48f, 0.32f, 1f);
        private static readonly Color AccentRed = new Color(0.64f, 0.25f, 0.22f, 1f);

        private sealed class PhotoClue
        {
            public string id;
            public string label;
            public string detail;
            public Vector2 normMin;
            public Vector2 normMax;
            public bool discovered;
        }

        private sealed class QuestionData
        {
            public string prompt;
            public string hint;
            public string[] options;
            public int correctIndex;
        }

        private static PhotographPuzzleUI _instance;
        public static PhotographPuzzleUI Instance => EnsureInstance();

        private Canvas _canvas;
        private GameObject _root;
        private Font _handFont;
        private Font _cjkFont;

        private Text _clueLogText;
        private Text _progressText;
        private Text _questionPromptText;
        private Text _feedbackText;
        private readonly List<Button> _optionButtons = new List<Button>();
        private readonly List<Image> _cluePinImages = new List<Image>();

        private PhotoClue[] _clues;
        private QuestionData[] _questions;
        private int _currentQuestion;
        private int _mistakes;
        private Action _onCompleted;

        public bool IsOpen => _root != null && _root.activeSelf;

        public static PhotographPuzzleUI EnsureInstance()
        {
            if (_instance != null) return _instance;
            _instance = FindAnyObjectByType<PhotographPuzzleUI>();
            if (_instance != null) return _instance;

            var go = new GameObject("[PhotographPuzzleUI]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<PhotographPuzzleUI>();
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
            if (Application.isPlaying) DontDestroyOnLoad(gameObject);

            _handFont = Resources.Load<Font>("Fonts/PatrickHand-Regular")
                     ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _cjkFont = Resources.Load<Font>("Fonts/LXGWWenKai-Regular")
                    ?? Resources.Load<Font>("Fonts/NotoSansSC-Regular")
                    ?? _handFont;

            InitData();
            BuildUI();
            _root.SetActive(false);
        }

        public void Open(Action onCompleted)
        {
            _onCompleted = onCompleted;
            _currentQuestion = 0;
            _mistakes = 0;
            foreach (var c in _clues) c.discovered = false;
            for (int i = 0; i < _cluePinImages.Count; i++)
                _cluePinImages[i].color = new Color(0.75f, 0.30f, 0.24f, 0.9f);

            _root.SetActive(true);
            RefreshClueLog("Click the 3 markers on the 1940 photograph to examine primary-source clues.");
            ShowQuestion(0);
        }

        public void InspectClue(int index)
        {
            if (index < 0 || index >= _clues.Length) return;
            var clue = _clues[index];
            clue.discovered = true;
            if (index < _cluePinImages.Count)
                _cluePinImages[index].color = AccentGreen;

            AudioManager.Instance.PlaySfx("ui_click", 0.25f);
            RefreshClueLog($"<b>[{clue.label}]</b>\n{clue.detail}");
        }

        public void SelectAnswer(int optionIndex)
        {
            if (_currentQuestion < 0 || _currentQuestion >= _questions.Length) return;
            var q = _questions[_currentQuestion];

            if (optionIndex == q.correctIndex)
            {
                AudioManager.Instance.PlaySfx("bell", 0.25f);
                _feedbackText.color = AccentGreen;
                _feedbackText.text = "Evidence matches! Moving to the next question...";
                _currentQuestion++;

                if (_currentQuestion >= _questions.Length)
                {
                    FinishPuzzle();
                }
                else
                {
                    ShowQuestion(_currentQuestion);
                }
            }
            else
            {
                _mistakes++;
                AudioManager.Instance.PlaySfx("knock", 0.25f);
                _feedbackText.color = AccentRed;
                _feedbackText.text = $"Not quite supported by the source. {q.hint}";
            }
        }

        public void ShowHint()
        {
            if (_currentQuestion < 0 || _currentQuestion >= _questions.Length) return;
            AudioManager.Instance.PlaySfx("blip", 0.2f);
            _feedbackText.color = InkMuted;
            _feedbackText.text = "Primary Source Hint: " + _questions[_currentQuestion].hint;
        }

        private void FinishPuzzle()
        {
            var state = StoryState.Instance;
            state.exhibitionProgress += 2;
            state.researchAccuracy += (_mistakes == 0 ? 2 : 1);
            state.SetFlag("historicalResearchCompleted", true);

            _root.SetActive(false);
            _onCompleted?.Invoke();
        }

        private void ShowQuestion(int index)
        {
            var q = _questions[index];
            _progressText.text = $"Puzzle 1 — Historical Photograph   ({index + 1} / {_questions.Length})";
            SetSmartText(_questionPromptText, q.prompt);
            _feedbackText.text = string.Empty;

            for (int i = 0; i < _optionButtons.Count; i++)
            {
                bool active = i < q.options.Length;
                _optionButtons[i].gameObject.SetActive(active);
                if (active)
                {
                    var txt = _optionButtons[i].GetComponentInChildren<Text>();
                    SetSmartText(txt, q.options[i]);
                }
            }
        }

        private void RefreshClueLog(string message)
        {
            int found = 0;
            foreach (var c in _clues) if (c.discovered) found++;
            SetSmartText(_clueLogText, $"Clues examined: {found}/{_clues.Length}\n{message}");
        }

        private void InitData()
        {
            _clues = new[]
            {
                new PhotoClue
                {
                    id = "nie",
                    label = "1. Commander (Left)",
                    detail = "General Nie Rongzhen (聂荣臻), Eighth Route Army commander during the August 1940 Hundred Regiments Offensive.",
                    normMin = new Vector2(0.12f, 0.22f),
                    normMax = new Vector2(0.46f, 0.86f)
                },
                new PhotoClue
                {
                    id = "mihoko",
                    label = "2. Child (Right)",
                    detail = "Kato Mihoko (加藤美穂子), a young Japanese girl rescued from the ruins of the Jingxing coal-mine battle after her parents were killed.",
                    normMin = new Vector2(0.54f, 0.18f),
                    normMax = new Vector2(0.84f, 0.70f)
                },
                new PhotoClue
                {
                    id = "letter",
                    label = "3. Archival Note",
                    detail = "Nie Rongzhen ordered soldiers to care for the orphaned girl and wrote a letter sending her safely back to her relatives. She returned to China decades later as an adult.",
                    normMin = new Vector2(0.28f, 0.04f),
                    normMax = new Vector2(0.74f, 0.22f)
                }
            };

            _questions = new[]
            {
                new QuestionData
                {
                    prompt = "1. Who is the child shown in this 1940 photograph?",
                    hint = "Check Marker 2 (Child) on the right side of the photograph.",
                    options = new[]
                    {
                        "A local villager's daughter from Shanxi",
                        "Kato Mihoko (加藤美穂子), a Japanese child rescued during the war",
                        "A student from Class 7-2's sister school"
                    },
                    correctIndex = 1
                },
                new QuestionData
                {
                    prompt = "2. Why was she separated from her family?",
                    hint = "Check Marker 2 & Marker 3 for the 1940 battle context.",
                    options = new[]
                    {
                        "Her parents were killed during the Jingxing coal-mine fighting",
                        "She was sent abroad to study Mandarin",
                        "She got separated at a railway station in 1945"
                    },
                    correctIndex = 0
                },
                new QuestionData
                {
                    prompt = "3. What does this primary source show about individual actions during wartime?",
                    hint = "Think about what Nie Rongzhen's letter and care for Mihoko demonstrate.",
                    options = new[]
                    {
                        "Every person on one side of a conflict acts identically",
                        "Historical photographs cannot tell us anything about individuals",
                        "Even during brutal war, individual humanitarian choices protected innocent lives"
                    },
                    correctIndex = 2
                }
            };
        }

        private void BuildUI()
        {
            var canvasGo = new GameObject("PuzzleCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 150;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            _root = CreatePanel("Root", canvasGo.transform, new Color(0.08f, 0.08f, 0.09f, 0.80f));
            StretchFull(_root.GetComponent<RectTransform>());

            // Main desk sheet
            var sheet = CreatePanel("DeskSheet", _root.transform, PaperCream);
            SetAnchored(sheet.GetComponent<RectTransform>(), new Vector2(0.06f, 0.07f), new Vector2(0.94f, 0.93f));

            _progressText = CreateText("Progress", sheet.transform, 22, FontStyle.Bold, TextAnchor.MiddleLeft, InkMuted);
            SetAnchored(_progressText.rectTransform, new Vector2(0.04f, 0.90f), new Vector2(0.75f, 0.97f));

            // Left: Archival Photo Card + 3 interactive clue pins
            var photoFrame = CreatePanel("PhotoFrame", sheet.transform, new Color(0.84f, 0.78f, 0.67f, 1f));
            SetAnchored(photoFrame.GetComponent<RectTransform>(), new Vector2(0.04f, 0.30f), new Vector2(0.47f, 0.87f));

            var customPhoto = Resources.Load<Sprite>("Art/Puzzles/nie_rongzhen_photo");
            if (customPhoto != null)
            {
                var img = photoFrame.GetComponent<Image>();
                img.sprite = customPhoto;
                img.color = Color.white;
                img.preserveAspect = true;
            }
            else
            {
                var caption = CreateText("PhotoPlaceholder", photoFrame.transform, 20, FontStyle.Italic, TextAnchor.MiddleCenter, InkMuted);
                caption.text = "[ 1940 Archival Photograph ]\nGeneral Nie Rongzhen & Kato Mihoko\n\nClick the 3 markers to inspect";
                SetAnchored(caption.rectTransform, new Vector2(0.08f, 0.25f), new Vector2(0.92f, 0.85f));
            }

            _cluePinImages.Clear();
            for (int i = 0; i < _clues.Length; i++)
            {
                int idx = i;
                var clue = _clues[i];
                var pinGo = CreatePanel($"CluePin_{i}", photoFrame.transform, new Color(0.75f, 0.30f, 0.24f, 0.9f));
                SetAnchored(pinGo.GetComponent<RectTransform>(), clue.normMin, clue.normMax);
                var pinImg = pinGo.GetComponent<Image>();
                pinImg.color = new Color(0.75f, 0.30f, 0.24f, 0.22f);
                _cluePinImages.Add(pinImg);

                var pinBtn = pinGo.AddComponent<Button>();
                pinBtn.onClick.AddListener(() => InspectClue(idx));

                var pinLabel = CreateText("Label", pinGo.transform, 16, FontStyle.Bold, TextAnchor.UpperLeft, InkDark);
                pinLabel.text = clue.label;
                SetAnchored(pinLabel.rectTransform, new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.95f));
            }

            // Clue log below photo
            var clueBox = CreatePanel("ClueLogBox", sheet.transform, new Color(0.91f, 0.87f, 0.78f, 1f));
            SetAnchored(clueBox.GetComponent<RectTransform>(), new Vector2(0.04f, 0.06f), new Vector2(0.47f, 0.27f));
            _clueLogText = CreateText("ClueLog", clueBox.transform, 17, FontStyle.Normal, TextAnchor.UpperLeft, InkDark);
            SetAnchored(_clueLogText.rectTransform, new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.92f));

            // Right: Question & 3 Evidence Choices
            _questionPromptText = CreateText("Prompt", sheet.transform, 24, FontStyle.Bold, TextAnchor.UpperLeft, InkDark);
            SetAnchored(_questionPromptText.rectTransform, new Vector2(0.51f, 0.70f), new Vector2(0.96f, 0.87f));

            _optionButtons.Clear();
            for (int i = 0; i < 3; i++)
            {
                int optIdx = i;
                float yTop = 0.66f - i * 0.14f;
                var optGo = CreatePanel($"Option_{i}", sheet.transform, new Color(0.92f, 0.88f, 0.79f, 1f));
                SetAnchored(optGo.GetComponent<RectTransform>(), new Vector2(0.51f, yTop - 0.11f), new Vector2(0.96f, yTop));
                var btn = optGo.AddComponent<Button>();
                var colors = btn.colors;
                colors.highlightedColor = new Color(1f, 0.97f, 0.88f, 1f);
                btn.colors = colors;
                btn.onClick.AddListener(() => SelectAnswer(optIdx));

                var txt = CreateText("Text", optGo.transform, 18, FontStyle.Normal, TextAnchor.MiddleLeft, InkDark);
                SetAnchored(txt.rectTransform, new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.92f));
                _optionButtons.Add(btn);
            }

            // Hint button + Feedback
            var hintGo = CreatePanel("HintBtn", sheet.transform, new Color(0.84f, 0.79f, 0.70f, 1f));
            SetAnchored(hintGo.GetComponent<RectTransform>(), new Vector2(0.74f, 0.90f), new Vector2(0.96f, 0.96f));
            var hintBtn = hintGo.AddComponent<Button>();
            hintBtn.onClick.AddListener(ShowHint);
            var hintTxt = CreateText("Label", hintGo.transform, 17, FontStyle.Bold, TextAnchor.MiddleCenter, InkDark);
            hintTxt.text = "Provide Primary Source Hint";
            StretchFull(hintTxt.rectTransform);

            _feedbackText = CreateText("Feedback", sheet.transform, 18, FontStyle.Italic, TextAnchor.UpperLeft, InkMuted);
            SetAnchored(_feedbackText.rectTransform, new Vector2(0.51f, 0.08f), new Vector2(0.96f, 0.22f));
        }

        private void SetSmartText(Text target, string content)
        {
            if (target == null) return;
            string safe = content ?? string.Empty;
            bool hasCjk = false;
            for (int i = 0; i < safe.Length; i++)
            {
                if (safe[i] >= 0x3040) { hasCjk = true; break; }
            }
            target.font = hasCjk ? _cjkFont : _handFont;
            target.text = safe;
        }

        private static GameObject CreatePanel(string name, Transform parent, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<Image>().color = color;
            return go;
        }

        private Text CreateText(string name, Transform parent, int size, FontStyle style, TextAnchor align, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var txt = go.AddComponent<Text>();
            txt.font = _handFont;
            txt.fontSize = size;
            txt.fontStyle = style;
            txt.alignment = align;
            txt.color = color;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            return txt;
        }

        private static void StretchFull(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void SetAnchored(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
