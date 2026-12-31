using System;
using System.Text;
using EveryoneBelongsHere.Audio;
using EveryoneBelongsHere.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace EveryoneBelongsHere.UI
{
    /// <summary>
    /// Exhibition Day Teacher's Notebook showing a quiet chronological reflection of how
    /// the player's choices across Weeks 1-4 shaped Class 7-2.
    /// </summary>
    public sealed class TeacherNotebookUI : MonoBehaviour
    {
        private static readonly Color BackdropColor = new Color(0.16f, 0.14f, 0.12f, 0.58f);
        private static readonly Color PageColor = new Color(0.98f, 0.95f, 0.88f, 1f);
        private static readonly Color InkDark = new Color(0.20f, 0.18f, 0.16f, 1f);
        private static readonly Color InkMuted = new Color(0.42f, 0.37f, 0.32f, 1f);
        private static readonly Color AccentRed = new Color(0.62f, 0.25f, 0.20f, 1f);

        private static TeacherNotebookUI _instance;
        public static TeacherNotebookUI Instance => EnsureInstance();

        private GameObject _root;
        private TextMeshProUGUI _titleText;
        private TextMeshProUGUI _entriesText;
        private TextMeshProUGUI _echoesText;
        private Action _onClosed;

        public bool IsOpen => _root != null && _root.activeSelf;

        public static TeacherNotebookUI EnsureInstance()
        {
            if (_instance != null) return _instance;
            _instance = FindAnyObjectByType<TeacherNotebookUI>();
            if (_instance != null) return _instance;

            var go = new GameObject("[TeacherNotebookUI]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<TeacherNotebookUI>();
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
            EnsureEventSystem();
            BuildUI();
            _root.SetActive(false);
        }

        private static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        private void BuildUI()
        {
            var canvasGo = new GameObject("Canvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 135;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            _root = new GameObject("Root");
            _root.transform.SetParent(canvasGo.transform, false);
            var rootRt = _root.AddComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            var dim = _root.AddComponent<Image>();
            dim.color = BackdropColor;

            // Open notebook card
            var page = new GameObject("NotebookPage");
            page.transform.SetParent(_root.transform, false);
            var prt = page.AddComponent<RectTransform>();
            prt.anchorMin = new Vector2(0.5f, 0.5f);
            prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(1180f, 820f);

            var pageImg = page.AddComponent<Image>();
            Sprite box = null;
            Sprite closeBtnSprite = null;
            foreach (var s in Resources.LoadAll<Sprite>("Art/UI/boxes"))
            {
                if (s.name == "dialogue_box") box = s;
                if (s.name == "choice_green") closeBtnSprite = s;
            }
            if (box != null)
            {
                pageImg.sprite = box;
                pageImg.type = Image.Type.Sliced;
            }
            pageImg.color = PageColor;

            var shadow = page.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.10f, 0.08f, 0.06f, 0.35f);
            shadow.effectDistance = new Vector2(6f, -8f);

            // Subtle vertical red margin line
            var marginLine = new GameObject("MarginLine");
            marginLine.transform.SetParent(page.transform, false);
            var mlrt = marginLine.AddComponent<RectTransform>();
            mlrt.anchorMin = new Vector2(0.5f, 0f);
            mlrt.anchorMax = new Vector2(0.5f, 1f);
            mlrt.sizeDelta = new Vector2(2f, -150f);
            mlrt.anchoredPosition = new Vector2(12f, -10f);
            var mlImg = marginLine.AddComponent<Image>();
            mlImg.color = new Color(0.72f, 0.58f, 0.48f, 0.35f);
            mlImg.raycastTarget = false;

            _titleText = TmpUiHelper.CreateText("Title", page.transform, 38f, FontStyles.Bold, TextAlignmentOptions.TopLeft, InkDark);
            var trt = _titleText.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0f, 1f);
            trt.anchoredPosition = new Vector2(56f, -38f);
            trt.sizeDelta = new Vector2(-112f, 54f);
            _titleText.text = "Class 7-2: Teacher's Notebook  |  班主任手记";

            var sub = TmpUiHelper.CreateText("Subtitle", page.transform, 21f, FontStyles.Italic, TextAlignmentOptions.TopLeft, InkMuted);
            var srt = sub.rectTransform;
            srt.anchorMin = new Vector2(0f, 1f);
            srt.anchorMax = new Vector2(1f, 1f);
            srt.pivot = new Vector2(0f, 1f);
            srt.anchoredPosition = new Vector2(58f, -88f);
            srt.sizeDelta = new Vector2(-112f, 34f);
            sub.text = "September 29, 2015: How our choices shaped this classroom";

            _entriesText = TmpUiHelper.CreateText("Entries", page.transform, 23f, FontStyles.Normal, TextAlignmentOptions.TopLeft, InkDark);
            var ert = _entriesText.rectTransform;
            ert.anchorMin = new Vector2(0f, 0f);
            ert.anchorMax = new Vector2(0.52f, 1f);
            ert.offsetMin = new Vector2(56f, 108f);
            ert.offsetMax = new Vector2(-18f, -142f);
            _entriesText.lineSpacing = 14f;

            var echoHeader = TmpUiHelper.CreateText("EchoHeader", page.transform, 24f, FontStyles.Bold, TextAlignmentOptions.TopLeft, AccentRed);
            var ehrt = echoHeader.rectTransform;
            ehrt.anchorMin = new Vector2(0.54f, 1f);
            ehrt.anchorMax = new Vector2(1f, 1f);
            ehrt.pivot = new Vector2(0f, 1f);
            ehrt.anchoredPosition = new Vector2(0f, -142f);
            ehrt.sizeDelta = new Vector2(-56f, 36f);
            echoHeader.text = "Memory Echoes  (What Affected What)";

            _echoesText = TmpUiHelper.CreateText("Echoes", page.transform, 21f, FontStyles.Normal, TextAlignmentOptions.TopLeft, InkDark);
            var ecrt = _echoesText.rectTransform;
            ecrt.anchorMin = new Vector2(0.54f, 0f);
            ecrt.anchorMax = new Vector2(1f, 1f);
            ecrt.offsetMin = new Vector2(0f, 108f);
            ecrt.offsetMax = new Vector2(-56f, -184f);
            _echoesText.lineSpacing = 16f;

            // Close button
            var btnGo = new GameObject("CloseButton");
            btnGo.transform.SetParent(page.transform, false);
            var brt = btnGo.AddComponent<RectTransform>();
            brt.anchorMin = new Vector2(1f, 0f);
            brt.anchorMax = new Vector2(1f, 0f);
            brt.pivot = new Vector2(1f, 0f);
            brt.anchoredPosition = new Vector2(-48f, 32f);
            brt.sizeDelta = new Vector2(260f, 62f);

            var btnImg = btnGo.AddComponent<Image>();
            if (closeBtnSprite != null)
            {
                btnImg.sprite = closeBtnSprite;
                btnImg.type = Image.Type.Sliced;
            }
            btnImg.color = Color.white;

            var btn = btnGo.AddComponent<Button>();
            btn.onClick.AddListener(Close);

            var btnLabel = TmpUiHelper.CreateText("Label", btnGo.transform, 24f, FontStyles.Bold, TextAlignmentOptions.Center, InkDark);
            btnLabel.rectTransform.anchorMin = Vector2.zero;
            btnLabel.rectTransform.anchorMax = Vector2.one;
            btnLabel.rectTransform.offsetMin = Vector2.zero;
            btnLabel.rectTransform.offsetMax = Vector2.zero;
            btnLabel.text = "Close Notebook";
        }

        public void Open(Action onClosed = null)
        {
            _onClosed = onClosed;
            RefreshContent();
            _root.SetActive(true);
            AudioManager.Instance.PlaySfx("ui_click", 0.25f);
        }

        public void Close()
        {
            if (!_root.activeSelf) return;
            _root.SetActive(false);
            AudioManager.Instance.PlaySfx("ui_click", 0.2f);
            var cb = _onClosed;
            _onClosed = null;
            cb?.Invoke();
        }

        public void ForceClose()
        {
            if (_root != null) _root.SetActive(false);
            _onClosed = null;
        }

        private void RefreshContent()
        {
            var s = StoryState.Instance;
            var sb = new StringBuilder();

            sb.AppendLine("<b>Week 1: Arrival & The Slur</b>");
            if (s.GetFlag("firstIncidentIgnored"))
                sb.AppendLine("• I hesitated and let the whisper pass. Desks shifted apart and the room grew guarded.");
            else if (s.GetFlag("firstIncidentAddressed"))
                sb.AppendLine("• I stepped in calmly to separate history from a child. The class paused and listened.");
            else
                sb.AppendLine("• The term began amid anniversary tension around Yūma's seat.");
            sb.AppendLine();

            sb.AppendLine("<b>Week 2: The Empty Seat</b>");
            if (s.GetFlag("investigated_student_b"))
                sb.AppendLine("• I heard about Chen Haoran's grandfather surviving August 1940 in Shanxi.");
            if (s.GetFlag("parentOptionA"))
                sb.AppendLine("• I asked Yūma's parents to speak with him first, leaving him careful at first.");
            else if (s.GetFlag("parentOptionB"))
                sb.AppendLine("• I promised Yūma's mother I'd speak with him directly, taking pressure off home.");
            if (s.GetFlag("reservedSpaceForYuma"))
                sb.AppendLine("• I pinned a note reserving space for Yūma on Group 3's draft board.");
            sb.AppendLine();

            sb.AppendLine("<b>Week 3: The Office Table</b>");
            if (s.GetFlag("yumaReadyForGroup"))
                sb.AppendLine("• Together we unfolded his 1980 clipping & photo and bridged the Japanese/Chinese notes.");
            else
                sb.AppendLine("• Yūma brought his family's 1980 People's Daily clipping and reunion photo.");
            sb.AppendLine();

            sb.AppendLine("<b>Week 4: Group 3's Poster</b>");
            if (s.GetFlag("posterSharedBelonging"))
                sb.AppendLine("• Both stories sit side by side, connected by red thread, and Yūma signed beside Chen Haoran.");
            else if (s.GetFlag("posterTeacherCarried"))
                sb.AppendLine("• The poster is accurate, though I presented it myself to shield Yūma from discomfort.");
            else
                sb.AppendLine("• The board went up before everyone's voice found room beside one another.");

            _entriesText.text = sb.ToString();

            var eb = new StringBuilder();
            if (s.MemoryEchoes.Count == 0)
            {
                eb.AppendLine("• No quiet tension echoes logged.");
            }
            else
            {
                foreach (var echo in s.MemoryEchoes)
                {
                    eb.Append("• ").AppendLine(echo);
                }
            }
            eb.AppendLine();
            eb.AppendLine($"<color=#6B5E52>Group Cooperation: {s.groupCooperation}   |   Peer Understanding: {s.peerUnderstanding}</color>");
            eb.AppendLine($"<color=#6B5E52>Yūma Trust: {s.yumaTrust}   |   Classroom Safety: {s.classroomSafety}</color>");
            _echoesText.text = eb.ToString();
        }
    }
}
