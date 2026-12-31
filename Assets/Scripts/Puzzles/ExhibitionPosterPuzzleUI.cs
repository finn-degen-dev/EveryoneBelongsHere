using System;
using System.Collections;
using System.Collections.Generic;
using EveryoneBelongsHere.Audio;
using EveryoneBelongsHere.Core;
using EveryoneBelongsHere.Story;
using EveryoneBelongsHere.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace EveryoneBelongsHere.Puzzles
{
    [Serializable]
    public class BoardConfigData
    {
        public string id;
        public string mode; // week2_draft | week3_office | week4_shared
        public string title;
        public string subtitle;
        public float tableTintR = 1f;
        public float tableTintG = 1f;
        public float tableTintB = 1f;
        public float posterMinX = -540f;
        public float posterMaxX = 358f;
        public float posterMinY = -188f;
        public float posterMaxY = 353f;
        public string memoryEchoIfTense;
        public string memoryEchoIfSafe;
        public string memoryEchoIfHesitant;
        public string memoryEchoIfOpen;
        public string memoryEchoIfReserved;
        public string openingSpeaker;
        public string openingLine;
        public string nudgeReactionSpeaker;
        public string nudgeReactionLine;
        public string overlapReactionSpeaker;
        public string overlapReactionLine;
        public string bridgeCompleteSpeaker;
        public string bridgeCompleteLine;
        public List<BoardCardData> cards = new List<BoardCardData>();
        public List<BilingualTabData> bilingualTabs = new List<BilingualTabData>();
        public List<BoardBridgeData> bridges = new List<BoardBridgeData>();
    }

    [Serializable]
    public class CardInspectLine
    {
        public string speaker;
        public string portraitId;
        public bool isThought;
        public string text;
        public string sfx;
    }

    [Serializable]
    public class BoardCardData
    {
        public string id;
        public string owner; // student_b | yuma
        public string spritePath;
        public string backSpritePath;
        public string label;
        public string inspectTitle;
        public string inspectBody;
        public List<CardInspectLine> inspectLines = new List<CardInspectLine>();
        public float startX;
        public float startY;
        public float crowdedX;
        public float crowdedY;
        public float idealX;
        public float idealY;
        public bool protectedCard;
        public bool requiredInPoster;
    }

    [Serializable]
    public class BilingualTabData
    {
        public string id;
        public string jpText;
        public string cnText;
        public string yumaBubble;
        public List<string> targetCardIds = new List<string>();
        public float slipStartX = 605f;
        public float slipStartY = 0f;
    }

    [Serializable]
    public class BoardBridgeData
    {
        public string id;
        public string fromCardId;
        public string toCardId;
        public string label;
        public string reaction;
    }

    /// <summary>
    /// Pure full-bleed diegetic presentation board built from Presentation.psd.
    /// Zero top/bottom bars or info drawers: clicking any card opens the real
    /// StorySequenceUI dialogue box, and connecting happens physically via
    /// drag-to-card slips (Weeks 2-3) and live dragged red threads (Week 4).
    /// </summary>
    public sealed class ExhibitionPosterPuzzleUI : MonoBehaviour
    {
        private static readonly Color InkDark = new Color(0.20f, 0.18f, 0.16f, 1f);
        private static readonly Color PaperCream = new Color(0.98f, 0.95f, 0.88f, 0.98f);
        private static readonly Color StickyYellow = new Color(0.99f, 0.93f, 0.62f, 0.98f);
        private static readonly Color ThreadRed = new Color(0.76f, 0.21f, 0.19f, 0.86f);
        private static readonly Color PinRed = new Color(0.72f, 0.16f, 0.14f, 1f);
        private static readonly Color SlipMatchedTint = new Color(0.89f, 0.96f, 0.86f, 0.98f);

        // Matched to user-updated hand.png (1920x1080) where fingertip is ~(908, 96)
        private static readonly Vector2 HandPointerOffset = new Vector2(52f, -444f);
        private static readonly Vector2 HandShadowBaseOffset = new Vector2(62f, 315f);

        // Tilted white poster paper oriented rectangle measured directly from table_bg.png
        private static readonly Vector2 PosterCenter = new Vector2(-89f, 84f);
        private const float PosterHalfW = 442f;
        private const float PosterHalfH = 236f;
        private const float PosterAngleDeg = 6.6f;

        private static ExhibitionPosterPuzzleUI _instance;
        public static ExhibitionPosterPuzzleUI Instance => EnsureInstance();

        private Canvas _canvas;
        private GameObject _root;
        private RectTransform _stageRt;
        private Image _tableBgImg;
        private RectTransform _reservedStickyRt;
        private RectTransform _cardsLayer;
        private RectTransform _slipsLayer;
        private RectTransform _bridgesLayer;
        private RectTransform _pinsLayer;
        private RectTransform _dragThreadLineRt;
        private RectTransform _handRt;
        private RectTransform _handShadowRt;
        private GameObject _foldedPileObj;
        private GameObject _edgeTabObj;
        private TextMeshProUGUI _edgeTabLabel;

        private Sprite _paperBoxSprite;
        private Sprite _choiceBlueSprite;
        private DepthOfField _blurDof;

        private BoardConfigData _config;
        private Action _onCompleted;
        private readonly Dictionary<string, BoardCardWidget> _cards = new Dictionary<string, BoardCardWidget>(StringComparer.Ordinal);
        private readonly Dictionary<string, DraggableSlipWidget> _slips = new Dictionary<string, DraggableSlipWidget>(StringComparer.Ordinal);
        private readonly Dictionary<string, ThreadPinWidget> _pinsByCard = new Dictionary<string, ThreadPinWidget>(StringComparer.Ordinal);
        private readonly HashSet<string> _inspectedCards = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _matchedTabs = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _connectedBridges = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<BridgeVisual> _bridgeVisuals = new List<BridgeVisual>();
        private readonly HashSet<string> _flippedCards = new HashSet<string>(StringComparer.Ordinal);

        private bool _cardsFolded;
        private bool _isDraggingAny;
        private BoardCardWidget _selectedCard;
        private ThreadPinWidget _activeThreadPin;
        private int _currentBeat = 1;
        private bool _week2ReservedChosen;
        private bool _week2ReserveValue;
        private bool _week3PromptedReady;
        private string _closingAction = "";
        private bool _lastOverlapRejected;
        private bool _handVisible = true;
        private bool _openingSuppressed;
        private Coroutine _unfoldRoutine;
        private readonly Dictionary<RectTransform, Vector2> _unfoldTargets = new Dictionary<RectTransform, Vector2>();

        public bool IsOpen => _root != null && _root.activeSelf;
        public string CurrentBoardId => _config?.id ?? "";
        public int CurrentBeat => _currentBeat;
        public bool LastOverlapRejected => _lastOverlapRejected;
        public bool AreCardsFolded => _cardsFolded;
        public int ConnectedBridgeCount => _connectedBridges.Count;
        public int MatchedTabCount => _matchedTabs.Count;

        private sealed class BridgeVisual
        {
            public string bridgeId;
            public BoardCardWidget from;
            public BoardCardWidget to;
            public RectTransform lineRt;
            public RectTransform pinARt;
            public RectTransform pinBRt;
            public GameObject labelGo;
        }

        public static ExhibitionPosterPuzzleUI EnsureInstance()
        {
            if (_instance != null) return _instance;
            _instance = FindAnyObjectByType<ExhibitionPosterPuzzleUI>();
            if (_instance != null) return _instance;

            var go = new GameObject("[ExhibitionPosterPuzzleUI]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<ExhibitionPosterPuzzleUI>();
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
            LoadUiSprites();
            EnsureBlurVolume();
            BuildShell();
            _root.SetActive(false);
            SetBackgroundBlur(false);
        }

        private static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        private void LoadUiSprites()
        {
            foreach (var s in Resources.LoadAll<Sprite>("Art/UI/boxes"))
            {
                if (s.name == "dialogue_box") _paperBoxSprite = s;
                else if (s.name == "choice_blue") _choiceBlueSprite = s;
            }
        }

        private void EnsureBlurVolume()
        {
            var cam = Camera.main;
            if (cam != null)
            {
                var camData = cam.GetUniversalAdditionalCameraData();
                if (camData != null) camData.renderPostProcessing = true;
            }

            var volGo = new GameObject("[PosterBlurVolume]");
            volGo.transform.SetParent(transform, false);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 80f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _blurDof = profile.Add<DepthOfField>(true);
            _blurDof.mode.Override(DepthOfFieldMode.Gaussian);
            _blurDof.gaussianStart.Override(0f);
            _blurDof.gaussianEnd.Override(2.5f);
            _blurDof.gaussianMaxRadius.Override(1.5f);
            vol.sharedProfile = profile;
        }

        private void SetBackgroundBlur(bool active)
        {
            if (_blurDof != null) _blurDof.active = active;
        }

        private void BuildShell()
        {
            var canvasGo = new GameObject("Canvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 90; // strictly below StorySequenceUI (100) & Menu & MemoryEcho (140)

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

            var backdrop = _root.AddComponent<Image>();
            backdrop.color = new Color(0.87f, 0.85f, 0.79f, 1f);

            // 1920x1080 pure full-bleed stage matching Presentation.psd pixel-for-pixel
            var stageGo = new GameObject("BoardStage");
            stageGo.transform.SetParent(_root.transform, false);
            _stageRt = stageGo.AddComponent<RectTransform>();
            _stageRt.anchorMin = new Vector2(0.5f, 0.5f);
            _stageRt.anchorMax = new Vector2(0.5f, 0.5f);
            _stageRt.pivot = new Vector2(0.5f, 0.5f);
            _stageRt.sizeDelta = new Vector2(1920f, 1080f);
            _stageRt.anchoredPosition = Vector2.zero;

            var bgGo = new GameObject("TableBg");
            bgGo.transform.SetParent(_stageRt, false);
            var bgRt = bgGo.AddComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            _tableBgImg = bgGo.AddComponent<Image>();
            _tableBgImg.sprite = Resources.Load<Sprite>("Art/Presentation/table_bg");
            _tableBgImg.preserveAspect = false;
            _tableBgImg.raycastTarget = true;
            var bgClick = bgGo.AddComponent<Button>();
            bgClick.transition = Selectable.Transition.None;
            bgClick.onClick.AddListener(CancelActiveThread);

            // Week 2 -> Week 4 Memory Echo reserved yellow sticky note
            var stickyGo = new GameObject("ReservedStickyNote");
            stickyGo.transform.SetParent(_stageRt, false);
            _reservedStickyRt = stickyGo.AddComponent<RectTransform>();
            _reservedStickyRt.anchorMin = new Vector2(0.5f, 0.5f);
            _reservedStickyRt.anchorMax = new Vector2(0.5f, 0.5f);
            _reservedStickyRt.sizeDelta = new Vector2(215f, 118f);
            _reservedStickyRt.anchoredPosition = new Vector2(210f, 30f);
            _reservedStickyRt.localRotation = Quaternion.Euler(0f, 0f, 2.5f);
            var stickyImg = stickyGo.AddComponent<Image>();
            if (_paperBoxSprite != null) { stickyImg.sprite = _paperBoxSprite; stickyImg.type = Image.Type.Sliced; }
            stickyImg.color = StickyYellow;
            stickyImg.raycastTarget = false;
            var stickyTxt = TmpUiHelper.CreateText("Text", stickyGo.transform, 19f, FontStyles.Bold, TextAlignmentOptions.Center, InkDark);
            stickyTxt.rectTransform.anchorMin = Vector2.zero;
            stickyTxt.rectTransform.anchorMax = Vector2.one;
            stickyTxt.rectTransform.offsetMin = new Vector2(12f, 10f);
            stickyTxt.rectTransform.offsetMax = new Vector2(-12f, -10f);
            stickyTxt.text = "Reserved for\nYūma's voice\n(为藤原悠真留空)";
            stickyTxt.raycastTarget = false;
            stickyGo.SetActive(false);

            _cardsLayer = CreateFullLayer("CardsLayer");
            _slipsLayer = CreateFullLayer("SlipsLayer");
            _bridgesLayer = CreateFullLayer("BridgesLayer");
            _pinsLayer = CreateFullLayer("PinsLayer");

            // Live elastic red yarn line while dragging from a pushpin
            var dragLineGo = new GameObject("LiveDragThread");
            dragLineGo.transform.SetParent(_stageRt, false);
            _dragThreadLineRt = dragLineGo.AddComponent<RectTransform>();
            _dragThreadLineRt.anchorMin = new Vector2(0.5f, 0.5f);
            _dragThreadLineRt.anchorMax = new Vector2(0.5f, 0.5f);
            _dragThreadLineRt.pivot = new Vector2(0.5f, 0.5f);
            var dragLineImg = dragLineGo.AddComponent<Image>();
            dragLineImg.color = new Color(0.82f, 0.18f, 0.16f, 0.92f);
            dragLineImg.raycastTarget = false;
            dragLineGo.SetActive(false);

            // Subtle handwritten desk-edge slip (far bottom-right corner, only shown for optional early exit)
            _edgeTabObj = new GameObject("DeskEdgeSlip");
            _edgeTabObj.transform.SetParent(_root.transform, false);
            var ert = _edgeTabObj.AddComponent<RectTransform>();
            ert.anchorMin = new Vector2(1f, 0f);
            ert.anchorMax = new Vector2(1f, 0f);
            ert.pivot = new Vector2(1f, 0f);
            ert.anchoredPosition = new Vector2(-28f, 24f);
            ert.sizeDelta = new Vector2(170f, 54f);
            ert.localRotation = Quaternion.Euler(0f, 0f, -1.5f);
            var eImg = _edgeTabObj.AddComponent<Image>();
            if (_paperBoxSprite != null) { eImg.sprite = _paperBoxSprite; eImg.type = Image.Type.Sliced; }
            eImg.color = new Color(0.96f, 0.92f, 0.84f, 0.90f);
            var eBtn = _edgeTabObj.AddComponent<Button>();
            eBtn.onClick.AddListener(OnEdgeSlipClicked);
            _edgeTabLabel = TmpUiHelper.CreateText("Label", _edgeTabObj.transform, 19f, FontStyles.Bold, TextAlignmentOptions.Center, InkDark);
            _edgeTabLabel.rectTransform.anchorMin = Vector2.zero;
            _edgeTabLabel.rectTransform.anchorMax = Vector2.one;
            _edgeTabLabel.rectTransform.offsetMin = new Vector2(10f, 4f);
            _edgeTabLabel.rectTransform.offsetMax = new Vector2(-10f, -4f);
            _edgeTabLabel.text = "Step Back";

            // Week 3 hesitant folded stack of Yūma's clippings (sits on right edge of desk until unfolded)
            _foldedPileObj = new GameObject("FoldedPapersPile");
            _foldedPileObj.transform.SetParent(_stageRt, false);
            var fRt = _foldedPileObj.AddComponent<RectTransform>();
            fRt.anchorMin = new Vector2(0.5f, 0.5f);
            fRt.anchorMax = new Vector2(0.5f, 0.5f);
            fRt.pivot = new Vector2(0.5f, 0.5f);
            fRt.anchoredPosition = new Vector2(439.5f, -46f);
            var fImg = _foldedPileObj.AddComponent<Image>();
            fImg.sprite = Resources.Load<Sprite>("Art/Presentation/folded_papers");
            if (fImg.sprite != null) fImg.SetNativeSize();
            fImg.preserveAspect = true;
            var fBtn = _foldedPileObj.AddComponent<Button>();
            fBtn.transition = Selectable.Transition.None;
            fBtn.onClick.AddListener(UnfoldYumaCards);
            _foldedPileObj.AddComponent<FoldedPileFeedback>();
            _foldedPileObj.SetActive(false);

            // Teacher's hand shadow & extended green-striped sweater hand
            var hsGo = new GameObject("HandShadow");
            hsGo.transform.SetParent(_stageRt, false);
            _handShadowRt = hsGo.AddComponent<RectTransform>();
            _handShadowRt.anchorMin = new Vector2(0.5f, 0.5f);
            _handShadowRt.anchorMax = new Vector2(0.5f, 0.5f);
            var hsImg = hsGo.AddComponent<Image>();
            hsImg.sprite = Resources.Load<Sprite>("Art/Presentation/hand_shadow");
            if (hsImg.sprite != null) hsImg.SetNativeSize();
            hsImg.color = new Color(1f, 1f, 1f, 0.50f);
            hsImg.raycastTarget = false;

            var hGo = new GameObject("TeacherHand");
            hGo.transform.SetParent(_stageRt, false);
            _handRt = hGo.AddComponent<RectTransform>();
            _handRt.anchorMin = new Vector2(0.5f, 0.5f);
            _handRt.anchorMax = new Vector2(0.5f, 0.5f);
            var hImg = hGo.AddComponent<Image>();
            hImg.sprite = Resources.Load<Sprite>("Art/Presentation/hand");
            if (hImg.sprite != null) hImg.SetNativeSize();
            hImg.raycastTarget = false;

            // Default resting pose with fingertip touching the bottom-right of the poster
            _handRt.anchoredPosition = new Vector2(215f, -50f) + HandPointerOffset;
            _handShadowRt.anchoredPosition = _handRt.anchoredPosition + HandShadowBaseOffset;
        }

        private RectTransform CreateFullLayer(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_stageRt, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(1920f, 1080f);
            rt.anchoredPosition = Vector2.zero;
            return rt;
        }

        private void Update()
        {
            if (!IsOpen) return;

            bool dialogueUp = StorySequenceRunner.Instance.IsPuzzleDialogueActive;
            bool showHand = _handVisible && !dialogueUp;
            if (_handRt.gameObject.activeSelf != showHand)
            {
                _handRt.gameObject.SetActive(showHand);
                _handShadowRt.gameObject.SetActive(showHand);
            }

            var mouse = Mouse.current;
            var kb = Keyboard.current;

            if (mouse != null && showHand)
            {
                Vector2 screenPos = mouse.position.ReadValue();
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_stageRt, screenPos, null, out Vector2 localPt))
                {
                    Vector2 target = localPt + HandPointerOffset;
                    _handRt.anchoredPosition = Vector2.Lerp(_handRt.anchoredPosition, target, Time.unscaledDeltaTime * 24f);
                    Vector2 liftOffset = (_isDraggingAny || _activeThreadPin != null) ? new Vector2(-14f, 18f) : Vector2.zero;
                    _handShadowRt.anchoredPosition = Vector2.Lerp(
                        _handShadowRt.anchoredPosition,
                        _handRt.anchoredPosition + HandShadowBaseOffset + liftOffset,
                        Time.unscaledDeltaTime * 22f);

                    if (_activeThreadPin != null)
                        UpdateLiveDragThread(_activeThreadPin.Rect.anchoredPosition, localPt);
                }

                if (_selectedCard != null && !dialogueUp)
                {
                    float scroll = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(scroll) > 0.1f)
                        _selectedCard.AddTilt(scroll > 0 ? 3f : -3f);
                }
            }

            if (kb != null && !dialogueUp)
            {
                if (_selectedCard != null)
                {
                    if (kb.qKey.wasPressedThisFrame) _selectedCard.AddTilt(4f);
                    if (kb.eKey.wasPressedThisFrame) _selectedCard.AddTilt(-4f);
                }
                if (kb.escapeKey.wasPressedThisFrame)
                    CancelActiveThread();
            }

            UpdateBridgeVisualPositions();
            UpdatePinPositions();
        }

        public void Open(Action onCompleted)
        {
            Open("board_week4_shared", onCompleted);
        }

        public void Open(string boardConfigId, Action onCompleted, bool suppressOpeningDialogue = false)
        {
            _onCompleted = onCompleted;
            _openingSuppressed = suppressOpeningDialogue;

            string resourceKey = string.IsNullOrEmpty(boardConfigId) ? "board_week4_shared" : boardConfigId;
            var asset = Resources.Load<TextAsset>($"Story/{resourceKey}");
            if (asset == null)
            {
                Debug.LogError($"[ExhibitionPosterPuzzleUI] Missing board config Story/{resourceKey}.json");
                _onCompleted?.Invoke();
                _onCompleted = null;
                return;
            }

            _config = JsonUtility.FromJson<BoardConfigData>(asset.text);
            ResetRuntimeState();
            SpawnCards();
            SpawnDiegeticItems();
            ApplyInitialStateAndEchoes();

            _root.SetActive(true);
            SetBackgroundBlur(true);
            AudioManager.Instance.PlaySfx("ui_click", 0.25f);
        }

        private void CancelUnfoldAnimationAndSnap()
        {
            if (_unfoldRoutine != null)
            {
                StopCoroutine(_unfoldRoutine);
                _unfoldRoutine = null;
            }
            foreach (var kv in _unfoldTargets)
            {
                if (kv.Key != null)
                {
                    kv.Key.anchoredPosition = kv.Value;
                    kv.Key.localScale = Vector3.one;
                }
            }
            _unfoldTargets.Clear();
        }

        private void ResetRuntimeState()
        {
            CancelUnfoldAnimationAndSnap();
            foreach (Transform c in _cardsLayer) Destroy(c.gameObject);
            foreach (Transform c in _slipsLayer) Destroy(c.gameObject);
            foreach (Transform c in _bridgesLayer) Destroy(c.gameObject);
            foreach (Transform c in _pinsLayer) Destroy(c.gameObject);

            _cards.Clear();
            _slips.Clear();
            _pinsByCard.Clear();
            _inspectedCards.Clear();
            _matchedTabs.Clear();
            _connectedBridges.Clear();
            _bridgeVisuals.Clear();
            _flippedCards.Clear();
            _cardsFolded = false;
            if (_foldedPileObj != null) _foldedPileObj.SetActive(false);
            _isDraggingAny = false;
            _selectedCard = null;
            _activeThreadPin = null;
            _dragThreadLineRt.gameObject.SetActive(false);
            _currentBeat = 1;
            _week2ReservedChosen = false;
            _week2ReserveValue = false;
            _week3PromptedReady = false;
            _closingAction = "";
            _lastOverlapRejected = false;
            _reservedStickyRt.gameObject.SetActive(false);

            _tableBgImg.color = new Color(_config.tableTintR, _config.tableTintG, _config.tableTintB, 1f);

            if (_config.mode == "week2_draft")
            {
                _edgeTabObj.SetActive(true);
                _edgeTabLabel.text = "Step Back";
            }
            else if (_config.mode == "week4_shared")
            {
                _edgeTabObj.SetActive(true);
                _edgeTabLabel.text = "Finish Early";
            }
            else
            {
                _edgeTabObj.SetActive(false);
            }
        }

        private void SpawnCards()
        {
            var s = StoryState.Instance;
            bool tense = s.GetFlag("firstIncidentIgnored") || s.classroomSafety <= 0;

            foreach (var data in _config.cards)
            {
                var go = new GameObject($"Card_{data.id}");
                go.transform.SetParent(_cardsLayer, false);
                var rt = go.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);

                var img = go.AddComponent<Image>();
                Sprite sp = Resources.Load<Sprite>(data.spritePath);
                if (sp != null)
                {
                    img.sprite = sp;
                    img.SetNativeSize();
                }
                else
                {
                    rt.sizeDelta = new Vector2(220f, 150f);
                }

                Sprite backSp = !string.IsNullOrEmpty(data.backSpritePath)
                    ? Resources.Load<Sprite>(data.backSpritePath)
                    : null;

                var shadow = go.AddComponent<Shadow>();
                shadow.effectColor = new Color(0.16f, 0.12f, 0.08f, 0.24f);
                shadow.effectDistance = new Vector2(3f, -4f);

                float x = (tense && (data.crowdedX != 0f || data.crowdedY != 0f)) ? data.crowdedX : data.startX;
                float y = (tense && (data.crowdedX != 0f || data.crowdedY != 0f)) ? data.crowdedY : data.startY;
                rt.anchoredPosition = new Vector2(x, y);

                var widget = go.AddComponent<BoardCardWidget>();
                widget.Init(this, data, rt, img, sp, backSp);

                if (backSp != null)
                {
                    var flipGo = new GameObject("FlipBadge");
                    flipGo.transform.SetParent(go.transform, false);
                    var frt = flipGo.AddComponent<RectTransform>();
                    frt.anchorMin = new Vector2(1f, 1f);
                    frt.anchorMax = new Vector2(1f, 1f);
                    frt.pivot = new Vector2(1f, 1f);
                    frt.anchoredPosition = new Vector2(-2f, 14f);
                    frt.sizeDelta = new Vector2(78f, 40f);
                    var fImg = flipGo.AddComponent<Image>();
                    if (_choiceBlueSprite != null) { fImg.sprite = _choiceBlueSprite; fImg.type = Image.Type.Sliced; }
                    var fBtn = flipGo.AddComponent<Button>();
                    fBtn.onClick.AddListener(() => FlipCard(data.id));
                    var fTxt = TmpUiHelper.CreateText("Lbl", flipGo.transform, 15f, FontStyles.Bold, TextAlignmentOptions.Center, InkDark);
                    fTxt.rectTransform.anchorMin = Vector2.zero;
                    fTxt.rectTransform.anchorMax = Vector2.one;
                    fTxt.rectTransform.offsetMin = new Vector2(6f, 4f);
                    fTxt.rectTransform.offsetMax = new Vector2(-6f, -12f);
                    fTxt.text = "Flip";
                }

                _cards[data.id] = widget;
            }
        }

        private void SpawnDiegeticItems()
        {
            if (_config.mode == "week2_draft")
            {
                // Draggable yellow sticky note resting cleanly on the left desk margin (never under the hand!)
                CreateDraggableSlip(
                    "sticky_reserve",
                    "Reserved for\nYūma's voice\n(为藤原悠真留空)",
                    new Vector2(-735f, 40f),
                    new Vector2(225f, 128f),
                    StickyYellow,
                    isStickyReserve: true,
                    tabData: null);
            }
            else if (_config.mode == "week3_office")
            {
                foreach (var tab in _config.bilingualTabs)
                {
                    CreateDraggableSlip(
                        tab.id,
                        $"{tab.jpText}\n{tab.cnText}",
                        new Vector2(tab.slipStartX, tab.slipStartY),
                        new Vector2(220f, 110f),
                        PaperCream,
                        isStickyReserve: false,
                        tabData: tab);
                }
            }
        }

        private DraggableSlipWidget CreateDraggableSlip(
            string id,
            string text,
            Vector2 startPos,
            Vector2 size,
            Color tint,
            bool isStickyReserve,
            BilingualTabData tabData)
        {
            var go = new GameObject($"Slip_{id}");
            go.transform.SetParent(_slipsLayer, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = startPos;
            rt.localRotation = Quaternion.Euler(0f, 0f, isStickyReserve ? 2.5f : UnityEngine.Random.Range(-3f, 3f));

            var img = go.AddComponent<Image>();
            if (_paperBoxSprite != null) { img.sprite = _paperBoxSprite; img.type = Image.Type.Sliced; }
            img.color = tint;

            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.16f, 0.12f, 0.08f, 0.24f);
            shadow.effectDistance = new Vector2(3f, -4f);

            var txt = TmpUiHelper.CreateText("Txt", go.transform, isStickyReserve ? 19f : 21f, FontStyles.Bold, TextAlignmentOptions.Center, InkDark);
            txt.rectTransform.anchorMin = Vector2.zero;
            txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = new Vector2(12f, 10f);
            txt.rectTransform.offsetMax = new Vector2(-12f, -10f);
            txt.text = text;
            txt.raycastTarget = false;

            var w = go.AddComponent<DraggableSlipWidget>();
            w.Init(this, id, rt, img, startPos, isStickyReserve, tabData);
            _slips[id] = w;
            return w;
        }

        private void ApplyInitialStateAndEchoes()
        {
            var s = StoryState.Instance;
            bool tense = s.GetFlag("firstIncidentIgnored") || s.classroomSafety <= 0;
            bool hesitant = s.GetFlag("parentOptionA") || s.yumaTrust < 0;

            if (_config.mode == "week2_draft")
            {
                MemoryEchoToastUI.Instance.Show(tense ? _config.memoryEchoIfTense : _config.memoryEchoIfSafe);
                if (!_openingSuppressed && !string.IsNullOrEmpty(_config.openingLine))
                {
                    StorySequenceRunner.Instance.ShowPuzzleDialogue(_config.openingSpeaker, "student_b",
                        _config.openingLine + " (<b>Click any card</b> to read it, or drag the <b>yellow note</b> onto the poster to save space for Yūma.)");
                }
            }
            else if (_config.mode == "week3_office")
            {
                // Always start with Yūma's hand-drawn folded stack resting on the desk until unfolded
                _cardsFolded = true;
                foreach (var kv in _cards) kv.Value.gameObject.SetActive(false);
                foreach (var kv in _slips) kv.Value.gameObject.SetActive(false);
                if (_foldedPileObj != null)
                {
                    var fRt = _foldedPileObj.GetComponent<RectTransform>();
                    if (fRt != null)
                        fRt.anchoredPosition = hesitant ? new Vector2(439.5f, -46f) : new Vector2(140f, 20f);
                    _foldedPileObj.SetActive(true);
                }

                if (hesitant)
                {
                    MemoryEchoToastUI.Instance.Show(_config.memoryEchoIfHesitant);

                    if (!_openingSuppressed)
                    {
                        StorySequenceRunner.Instance.ShowPuzzleChoices(
                            "Yūma",
                            "yuma",
                            "...I brought them, Teacher. I'm just not sure Group 3 actually wants to read them.",
                            new List<StoryChoice>
                            {
                                new StoryChoice { text = "Take your time, Yūma. Show me when you're ready." }
                            },
                            _ => UnfoldYumaCards());
                    }
                }
                else
                {
                    MemoryEchoToastUI.Instance.Show(_config.memoryEchoIfOpen);
                    if (!_openingSuppressed && !string.IsNullOrEmpty(_config.openingLine))
                    {
                        StorySequenceRunner.Instance.ShowPuzzleDialogue("Yūma", "yuma",
                            "My mom saved these from 1980 with Japanese notes beside the print. Click the <b>folded papers</b> on the table to spread them out together.");
                    }
                }
            }
            else // week4_shared
            {
                if (s.GetFlag("reservedSpaceForYuma"))
                {
                    _reservedStickyRt.gameObject.SetActive(true);
                    MemoryEchoToastUI.Instance.Show(_config.memoryEchoIfReserved);
                }
                else if (tense)
                {
                    MemoryEchoToastUI.Instance.Show(_config.memoryEchoIfTense);
                }

                if (!_openingSuppressed && !string.IsNullOrEmpty(_config.openingLine))
                {
                    StorySequenceRunner.Instance.ShowPuzzleDialogue(_config.openingSpeaker, "student_b",
                        _config.openingLine + " (Drag the clippings onto the <b>white poster paper</b> side by side.)");
                }
            }
        }

        private string PortraitForOwner(string owner) => owner == "student_b" ? "student_b" : "yuma";
        private string SpeakerForOwner(string owner) => owner == "student_b" ? "Chen Haoran" : "Yūma";

        public void InspectCard(string cardId)
        {
            if (!_cards.TryGetValue(cardId, out var widget) || _cardsFolded) return;
            _selectedCard = widget;
            _inspectedCards.Add(cardId);
            AudioManager.Instance.PlaySfx("ui_click", 0.2f);

            if (widget.Data.inspectLines != null && widget.Data.inspectLines.Count > 0)
            {
                ShowInspectLines(widget.Data.inspectLines, 0);
                return;
            }

            string speaker = SpeakerForOwner(widget.Data.owner);
            string portrait = PortraitForOwner(widget.Data.owner);
            string title = string.IsNullOrEmpty(widget.Data.inspectTitle) ? widget.Data.label : widget.Data.inspectTitle;

            // Fallback: split cleanly into crisp <= 2-line dialogue pages
            var pages = new List<string>();
            if (!string.IsNullOrWhiteSpace(title))
                pages.Add(title);
            if (!string.IsNullOrWhiteSpace(widget.Data.inspectBody))
            {
                string[] parts = widget.Data.inspectBody.Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var p in parts)
                {
                    string trimmed = p.Trim();
                    if (trimmed.Length > 105 && trimmed.Contains("\n"))
                    {
                        foreach (var line in trimmed.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            string lt = line.Trim();
                            if (!string.IsNullOrEmpty(lt)) pages.Add(lt);
                        }
                    }
                    else
                    {
                        pages.Add(trimmed);
                    }
                }
            }
            ShowDialoguePages(speaker, portrait, pages, 0);
        }

        private void ShowInspectLines(List<CardInspectLine> lines, int idx)
        {
            if (lines == null || idx >= lines.Count) return;
            var line = lines[idx];
            if (!string.IsNullOrEmpty(line.sfx))
                AudioManager.Instance.PlaySfx(line.sfx, 0.55f);
            bool hasNext = idx + 1 < lines.Count;
            Action onDone = hasNext ? () => ShowInspectLines(lines, idx + 1) : (Action)null;
            if (line.isThought)
                StorySequenceRunner.Instance.ShowPuzzleThought(line.text, onDone);
            else
                StorySequenceRunner.Instance.ShowPuzzleDialogue(line.speaker, line.portraitId, line.text, onDone);
        }

        private void ShowDialoguePages(string speaker, string portrait, List<string> pages, int idx)
        {
            if (pages == null || idx >= pages.Count) return;
            bool hasNext = idx + 1 < pages.Count;
            Action onDone = hasNext ? () => ShowDialoguePages(speaker, portrait, pages, idx + 1) : (Action)null;
            StorySequenceRunner.Instance.ShowPuzzleDialogue(speaker, portrait, pages[idx], onDone);
        }

        public void UnfoldYumaCards()
        {
            if (!_cardsFolded) return;
            _cardsFolded = false;

            Vector2 origin = Vector2.zero;
            if (_foldedPileObj != null)
            {
                var fRt = _foldedPileObj.GetComponent<RectTransform>();
                if (fRt != null) origin = fRt.anchoredPosition;
                _foldedPileObj.SetActive(false);
            }

            CancelUnfoldAnimationAndSnap();
            _unfoldTargets.Clear();
            var animOrder = new List<RectTransform>();

            foreach (var kv in _cards)
            {
                kv.Value.gameObject.SetActive(true);
                kv.Value.SetFoldedVisual(false);
                _unfoldTargets[kv.Value.Rect] = kv.Value.Rect.anchoredPosition;
                animOrder.Add(kv.Value.Rect);
            }
            foreach (var kv in _slips)
            {
                kv.Value.gameObject.SetActive(true);
                _unfoldTargets[kv.Value.Rect] = kv.Value.Rect.anchoredPosition;
                animOrder.Add(kv.Value.Rect);
            }

            AudioManager.Instance.PlaySfx("intro_paper_prep", 0.42f);
            if (gameObject.activeInHierarchy && animOrder.Count > 0)
                _unfoldRoutine = StartCoroutine(UnfoldFanOutRoutine(origin, animOrder));

            StorySequenceRunner.Instance.ShowPuzzleDialogue(
                "Yūma",
                "yuma",
                "Drag each <b>bilingual slip</b> onto the matching keepsake, and click <b>Flip</b> on the reunion photo to read the back.");
        }

        private IEnumerator UnfoldFanOutRoutine(Vector2 origin, List<RectTransform> items)
        {
            const float stagger = 0.035f;
            const float itemDur = 0.36f;

            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] == null) continue;
                items[i].anchoredPosition = origin;
                items[i].localScale = new Vector3(0.35f, 0.35f, 1f);
            }

            float totalDur = (items.Count - 1) * stagger + itemDur;
            float elapsed = 0f;
            while (elapsed < totalDur)
            {
                elapsed += Time.unscaledDeltaTime;
                for (int i = 0; i < items.Count; i++)
                {
                    var rt = items[i];
                    if (rt == null || !_unfoldTargets.TryGetValue(rt, out Vector2 target)) continue;
                    float localT = Mathf.Clamp01((elapsed - i * stagger) / itemDur);
                    float ease = 1f - Mathf.Pow(1f - localT, 3f);
                    rt.anchoredPosition = Vector2.Lerp(origin, target, ease);
                    float sc = Mathf.Lerp(0.35f, 1f, ease);
                    rt.localScale = new Vector3(sc, sc, 1f);
                }
                yield return null;
            }

            CancelUnfoldAnimationAndSnap();
        }

        public void FlipCard(string cardId)
        {
            if (!_cards.TryGetValue(cardId, out var widget) || !widget.HasBack || _cardsFolded) return;
            _flippedCards.Add(cardId);
            widget.ToggleFlip();
            AudioManager.Instance.PlaySfx("ui_click", 0.28f);

            if (_config.mode == "week3_office" && !_openingSuppressed)
            {
                StorySequenceRunner.Instance.ShowPuzzleDialogue(
                    "Yūma",
                    "yuma",
                    "On the back my mom wrote: '1980.7 北京: ありがとうを伝えに' (July 1980, Beijing: Returning to say thank you).",
                    onDismiss: CheckWeek3Complete);
            }
            else if (_config.mode == "week3_office")
            {
                CheckWeek3Complete();
            }
        }

        public void HandleSlipDropped(DraggableSlipWidget slip)
        {
            _isDraggingAny = false;
            if (slip.IsStickyReserve)
            {
                if (IsCenterInsidePoster(slip.Rect.anchoredPosition))
                {
                    slip.LockTo(slip.Rect.anchoredPosition, StickyYellow);
                    _week2ReservedChosen = true;
                    _week2ReserveValue = true;
                    AudioManager.Instance.PlaySfx("ui_advance", 0.25f);
                    StorySequenceRunner.Instance.ShowPuzzleChoices(
                        "Li Zixin",
                        "student_a",
                        "Yes, let's save that space for Yūma so he sees we didn't leave him out.",
                        new List<StoryChoice>
                        {
                            new StoryChoice { text = "Return to Class" },
                            new StoryChoice { text = "Keep inspecting the board" }
                        },
                        idx => { if (idx == 0) PublishPoster(); });
                }
                else
                {
                    slip.ReturnHome();
                }
                return;
            }

            // Week 3 bilingual slip matching
            var tab = slip.TabData;
            if (tab == null || _matchedTabs.Contains(tab.id)) return;

            BoardCardWidget matchedCard = null;
            foreach (var targetId in tab.targetCardIds)
            {
                if (_cards.TryGetValue(targetId, out var c) && IsNearCard(slip.Rect.anchoredPosition, c, 36f))
                {
                    matchedCard = c;
                    break;
                }
            }

            if (matchedCard != null)
            {
                SnapSlipToCard(slip, matchedCard, tab);
                if (!_openingSuppressed)
                {
                    StorySequenceRunner.Instance.ShowPuzzleDialogue("Yūma", "yuma", tab.yumaBubble, onDismiss: CheckWeek3Complete);
                }
                else
                {
                    CheckWeek3Complete();
                }
            }
            else
            {
                slip.ReturnHome();
                StorySequenceRunner.Instance.ShowPuzzleDialogue(
                    "Yūma",
                    "yuma",
                    $"Hmm, '{tab.jpText}' belongs on a different keepsake. Try reading the photo or clipping notes closely.");
            }
        }

        private void SnapSlipToCard(DraggableSlipWidget slip, BoardCardWidget card, BilingualTabData tab)
        {
            _matchedTabs.Add(tab.id);
            slip.transform.SetParent(card.transform, false);
            slip.transform.SetAsLastSibling();
            Vector2 localCorner = new Vector2(card.Rect.rect.width * 0.28f, -card.Rect.rect.height * 0.26f);
            slip.LockTo(localCorner, SlipMatchedTint, disableRaycast: true);
            slip.Rect.localScale = new Vector3(0.76f, 0.76f, 1f);
            slip.Rect.localRotation = Quaternion.Euler(0f, 0f, -2f);
            AudioManager.Instance.PlaySfx("ui_advance", 0.25f);
        }

        private void CheckWeek3Complete()
        {
            if (_config.mode != "week3_office" || _week3PromptedReady) return;

            bool allSlipsMatched = _matchedTabs.Count >= _config.bilingualTabs.Count;
            bool photoFlipped = _flippedCards.Contains("mihoko_and_nie");

            if (allSlipsMatched && !photoFlipped)
            {
                if (!_openingSuppressed)
                {
                    StorySequenceRunner.Instance.ShowPuzzleDialogue(
                        "Yūma",
                        "yuma",
                        "Oh, click <b>Flip</b> on the reunion photo too! My mom wrote a little note in pencil on the back.");
                }
                return;
            }

            if (!allSlipsMatched || !photoFlipped)
                return;

            // Forgiving center-inside-white-paper check for Week 3 office reading
            foreach (var w in _cards.Values)
            {
                if (!w.Data.requiredInPoster) continue;
                if (!IsPointInsideWhitePaper(w.Rect.anchoredPosition))
                {
                    if (!_openingSuppressed)
                    {
                        StorySequenceRunner.Instance.ShowPuzzleDialogue(
                            "Yūma",
                            "yuma",
                            $"Let's move {w.Data.label} back onto the white paper before we head back to Group 3.");
                    }
                    return;
                }
            }

            _week3PromptedReady = true;
            StorySequenceRunner.Instance.ShowPuzzleChoices(
                "Yūma",
                "yuma",
                "Now both languages sit side by side... I think I'm ready to bring these into Group 3 tomorrow.",
                new List<StoryChoice>
                {
                    new StoryChoice { text = "Bring these into Class 7-2" }
                },
                _ => PublishPoster());
        }

        public void PlaceReservedNote(bool reserve)
        {
            if (_config.mode != "week2_draft") return;
            _week2ReservedChosen = true;
            _week2ReserveValue = reserve;
            if (reserve && _slips.TryGetValue("sticky_reserve", out var slip))
                slip.LockTo(new Vector2(210f, 30f), StickyYellow);
        }

        public void MatchBilingualTab(string tabId)
        {
            if (_config.mode != "week3_office" || _cardsFolded) return;
            var tab = _config.bilingualTabs.Find(t => t.id == tabId);
            if (tab == null || _matchedTabs.Contains(tabId)) return;
            if (_slips.TryGetValue(tabId, out var slip) && tab.targetCardIds.Count > 0 && _cards.TryGetValue(tab.targetCardIds[0], out var card))
                SnapSlipToCard(slip, card, tab);
            else
                _matchedTabs.Add(tabId);
            CheckWeek3Complete();
        }

        public void MoveCardToPosition(string cardId, Vector2 anchoredPos)
        {
            CancelUnfoldAnimationAndSnap();
            if (!_cards.TryGetValue(cardId, out var widget)) return;
            widget.Rect.anchoredPosition = anchoredPos;
            HandleCardDropped(widget);
        }

        public void ArrangeSharedBoardCleanly()
        {
            CancelUnfoldAnimationAndSnap();
            foreach (var kv in _cards)
                kv.Value.Rect.anchoredPosition = new Vector2(kv.Value.Data.idealX, kv.Value.Data.idealY);
            _lastOverlapRejected = false;
            EvaluateSharedBoardBeat1();
        }

        public void HandleDragBeginState(Transform target)
        {
            CancelUnfoldAnimationAndSnap();
            _isDraggingAny = true;
            target.SetAsLastSibling();
        }

        public void HandleCardDragBegin(BoardCardWidget widget)
        {
            CancelUnfoldAnimationAndSnap();
            _isDraggingAny = true;
            _selectedCard = widget;
            widget.transform.SetAsLastSibling();
        }

        public void HandleCardDragEnd(BoardCardWidget widget)
        {
            _isDraggingAny = false;
            HandleCardDropped(widget);
        }

        private void HandleCardDropped(BoardCardWidget widget)
        {
            _lastOverlapRejected = false;

            if (_config.mode == "week2_draft")
            {
                if (widget.Data.protectedCard)
                {
                    widget.Shake();
                    StorySequenceRunner.Instance.ShowPuzzleDialogue(_config.nudgeReactionSpeaker, "student_b", _config.nudgeReactionLine);
                }
                return;
            }

            if (_config.mode == "week3_office")
            {
                CheckWeek3Complete();
                return;
            }

            if (_config.mode != "week4_shared") return;

            if (widget.Data.owner == "yuma" && widget.Data.requiredInPoster && widget.Data.id != "pear")
            {
                foreach (var other in _cards.Values)
                {
                    if (!other.Data.protectedCard) continue;
                    if (OverlapsSignificantly(widget, other, 0.18f))
                    {
                        _lastOverlapRejected = true;
                        other.Shake();
                        widget.Shake();
                        if (!_openingSuppressed)
                            StorySequenceRunner.Instance.ShowPuzzleDialogue(_config.overlapReactionSpeaker, "student_b", _config.overlapReactionLine);
                        Vector2 dir = widget.Rect.anchoredPosition - other.Rect.anchoredPosition;
                        if (dir.sqrMagnitude < 1f) dir = Vector2.right;
                        widget.Rect.anchoredPosition = other.Rect.anchoredPosition + dir.normalized * (GetCardHalfWidth(other) + GetCardHalfWidth(widget) * 0.72f);
                        break;
                    }
                }
            }
            else if (widget.Data.owner == "student_b")
            {
                foreach (var other in _cards.Values)
                {
                    if (other.Data.owner != "yuma" || !other.Data.requiredInPoster) continue;
                    if (!IsCenterInsidePoster(other.Rect.anchoredPosition)) continue;
                    if (OverlapsSignificantly(widget, other, 0.22f))
                    {
                        _lastOverlapRejected = true;
                        widget.Shake();
                        if (!_openingSuppressed)
                            StorySequenceRunner.Instance.ShowPuzzleDialogue(_config.overlapReactionSpeaker, "student_b", _config.overlapReactionLine);
                        break;
                    }
                }
            }

            EvaluateSharedBoardBeat1();
        }

        private float GetCardHalfWidth(BoardCardWidget w) => w.Rect.rect.width * 0.44f;

        private Rect GetInnerRect(BoardCardWidget w)
        {
            Vector2 pos = w.Rect.anchoredPosition;
            float iw = w.Rect.rect.width * 0.76f;
            float ih = w.Rect.rect.height * 0.76f;
            return new Rect(pos.x - iw * 0.5f, pos.y - ih * 0.5f, iw, ih);
        }

        private bool IsNearCard(Vector2 pt, BoardCardWidget card, float margin)
        {
            Rect r = new Rect(
                card.Rect.anchoredPosition.x - card.Rect.rect.width * 0.5f - margin,
                card.Rect.anchoredPosition.y - card.Rect.rect.height * 0.5f - margin,
                card.Rect.rect.width + margin * 2f,
                card.Rect.rect.height + margin * 2f);
            return r.Contains(pt);
        }

        private bool OverlapsSignificantly(BoardCardWidget a, BoardCardWidget b, float ratioThreshold)
        {
            Rect ra = GetInnerRect(a);
            Rect rb = GetInnerRect(b);
            float ix0 = Mathf.Max(ra.xMin, rb.xMin);
            float iy0 = Mathf.Max(ra.yMin, rb.yMin);
            float ix1 = Mathf.Min(ra.xMax, rb.xMax);
            float iy1 = Mathf.Min(ra.yMax, rb.yMax);
            if (ix1 <= ix0 || iy1 <= iy0) return false;
            float inter = (ix1 - ix0) * (iy1 - iy0);
            float smaller = Mathf.Min(ra.width * ra.height, rb.width * rb.height);
            return smaller > 0f && (inter / smaller) > ratioThreshold;
        }

        private bool IsPointInsideWhitePaper(Vector2 pt)
        {
            Vector2 d = pt - PosterCenter;
            float rad = -PosterAngleDeg * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            float lx = d.x * cos - d.y * sin;
            float ly = d.x * sin + d.y * cos;
            return Mathf.Abs(lx) <= PosterHalfW && Mathf.Abs(ly) <= PosterHalfH;
        }

        private bool IsCardInsideWhitePaper(BoardCardWidget card)
        {
            Vector2 pos = card.Rect.anchoredPosition;
            if (!IsPointInsideWhitePaper(pos)) return false;

            float hw = card.Rect.rect.width * 0.34f;
            float hh = card.Rect.rect.height * 0.34f;
            float rad = card.Rect.localEulerAngles.z * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);

            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    float ox = sx * hw;
                    float oy = sy * hh;
                    Vector2 corner = pos + new Vector2(ox * cos - oy * sin, ox * sin + oy * cos);
                    if (!IsPointInsideWhitePaper(corner)) return false;
                }
            }
            return true;
        }

        private bool IsCenterInsidePoster(Vector2 pos) => IsPointInsideWhitePaper(pos);

        private bool AllRequiredCardsInsideWhitePaper()
        {
            foreach (var w in _cards.Values)
            {
                if (!w.Data.requiredInPoster) continue;
                if (!IsCardInsideWhitePaper(w)) return false;
            }
            return true;
        }

        private bool AreAllRequiredCardsCleanlyPlaced()
        {
            if (!AllRequiredCardsInsideWhitePaper()) return false;
            foreach (var yuma in _cards.Values)
            {
                if (yuma.Data.owner != "yuma" || !yuma.Data.requiredInPoster || yuma.Data.id == "pear") continue;
                foreach (var sb in _cards.Values)
                {
                    if (!sb.Data.protectedCard) continue;
                    if (OverlapsSignificantly(yuma, sb, 0.18f)) return false;
                }
            }
            return true;
        }

        private void EvaluateSharedBoardBeat1()
        {
            if (_config.mode != "week4_shared") return;

            if (_currentBeat == 2 && _connectedBridges.Count >= _config.bridges.Count)
            {
                if (AreAllRequiredCardsCleanlyPlaced())
                {
                    _currentBeat = 3;
                    _edgeTabObj.SetActive(false);
                    if (!_openingSuppressed)
                        PromptBeat3PassThePen();
                }
                return;
            }

            if (_currentBeat != 1) return;
            if (!AreAllRequiredCardsCleanlyPlaced()) return;

            _currentBeat = 2;
            _reservedStickyRt.gameObject.SetActive(false);
            SpawnThreadPins();
            AudioManager.Instance.PlaySfx("ui_advance", 0.3f);

            if (!_openingSuppressed)
            {
                StorySequenceRunner.Instance.ShowPuzzleDialogue(
                    "Li Zixin",
                    "student_a",
                    "Both stories fit! Now drag a <b>red thread between matching pushpins</b>, linking 1940 Shanxi on the left with 1940 to 1980 on the right.");
            }
        }

        private void SpawnThreadPins()
        {
            foreach (Transform c in _pinsLayer) Destroy(c.gameObject);
            _pinsByCard.Clear();

            foreach (var b in _config.bridges)
            {
                EnsurePinForCard(b.fromCardId);
                EnsurePinForCard(b.toCardId);
            }
        }

        private Sprite _pinCircleSprite;

        private Sprite GetPinCircleSprite()
        {
            if (_pinCircleSprite != null) return _pinCircleSprite;
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var px = new Color32[s * s];
            float c = (s - 1) * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                    if (d <= 22f)
                    {
                        // Highlighted glossy red thumbtack center
                        float hl = Vector2.Distance(new Vector2(x, y), new Vector2(c - 6f, c + 6f)) < 6f ? 1.25f : 1f;
                        px[y * s + x] = new Color32(
                            (byte)Mathf.Clamp(186 * hl, 0, 255),
                            (byte)Mathf.Clamp(46 * hl, 0, 255),
                            (byte)Mathf.Clamp(40 * hl, 0, 255),
                            255);
                    }
                    else if (d <= 28f)
                    {
                        // Crisp warm cream halo ring
                        float a = Mathf.Clamp01((28f - d) / 2f);
                        px[y * s + x] = new Color32(252, 244, 214, (byte)(a * 235));
                    }
                    else
                    {
                        px[y * s + x] = new Color32(0, 0, 0, 0);
                    }
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            _pinCircleSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
            return _pinCircleSprite;
        }

        private void EnsurePinForCard(string cardId)
        {
            if (_pinsByCard.ContainsKey(cardId) || !_cards.TryGetValue(cardId, out var card)) return;
            var go = new GameObject($"ThreadPin_{cardId}");
            go.transform.SetParent(_pinsLayer, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(30f, 30f);

            var img = go.AddComponent<Image>();
            img.sprite = GetPinCircleSprite();
            img.color = Color.white;

            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.18f, 0.12f, 0.08f, 0.35f);
            shadow.effectDistance = new Vector2(2f, -3f);

            var pin = go.AddComponent<ThreadPinWidget>();
            pin.Init(this, cardId, card, rt, img);
            _pinsByCard[cardId] = pin;
            UpdatePinPosition(pin);
        }

        private void UpdatePinPositions()
        {
            foreach (var kv in _pinsByCard)
                UpdatePinPosition(kv.Value);
        }

        private static void UpdatePinPosition(ThreadPinWidget pin)
        {
            if (pin.Card == null) return;
            pin.Rect.anchoredPosition = pin.Card.Rect.anchoredPosition + new Vector2(0f, pin.Card.Rect.rect.height * 0.34f);
            float pulse = pin.IsCompleted ? 1f : (1f + Mathf.Sin(Time.unscaledTime * 4.5f) * 0.10f);
            pin.Rect.localScale = new Vector3(pulse, pulse, 1f);
        }

        public void BeginThreadFromPin(ThreadPinWidget pin)
        {
            if (pin.IsCompleted) return;
            _activeThreadPin = pin;
            _dragThreadLineRt.gameObject.SetActive(true);
            AudioManager.Instance.PlaySfx("ui_click", 0.2f);
        }

        public void HandlePinDropped(ThreadPinWidget startPin, Vector2 dropLocalPos)
        {
            _dragThreadLineRt.gameObject.SetActive(false);
            if (_activeThreadPin != startPin) return;
            _activeThreadPin = null;
            TryCompleteThread(startPin, dropLocalPos);
        }

        public void HandlePinClicked(ThreadPinWidget pin)
        {
            if (pin.IsCompleted) return;
            if (_activeThreadPin == null)
            {
                BeginThreadFromPin(pin);
            }
            else if (_activeThreadPin == pin)
            {
                CancelActiveThread();
            }
            else
            {
                var start = _activeThreadPin;
                _activeThreadPin = null;
                _dragThreadLineRt.gameObject.SetActive(false);
                TryCompleteThread(start, pin.Rect.anchoredPosition);
            }
        }

        public void CancelActiveThread()
        {
            _activeThreadPin = null;
            if (_dragThreadLineRt != null) _dragThreadLineRt.gameObject.SetActive(false);
        }

        private void UpdateLiveDragThread(Vector2 startPos, Vector2 endPos)
        {
            Vector2 diff = endPos - startPos;
            float dist = diff.magnitude;
            float angle = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;
            _dragThreadLineRt.anchoredPosition = (startPos + endPos) * 0.5f;
            _dragThreadLineRt.sizeDelta = new Vector2(dist, 4.5f);
            _dragThreadLineRt.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private void TryCompleteThread(ThreadPinWidget startPin, Vector2 dropLocalPos)
        {
            // Find which bridge involves startPin
            foreach (var b in _config.bridges)
            {
                if (_connectedBridges.Contains(b.id)) continue;
                string partnerId = null;
                if (b.fromCardId == startPin.CardId) partnerId = b.toCardId;
                else if (b.toCardId == startPin.CardId) partnerId = b.fromCardId;
                if (partnerId == null) continue;

                if (_pinsByCard.TryGetValue(partnerId, out var partnerPin))
                {
                    float dPin = Vector2.Distance(dropLocalPos, partnerPin.Rect.anchoredPosition);
                    if (dPin < 145f || IsNearCard(dropLocalPos, partnerPin.Card, 28f))
                    {
                        ConnectBridge(b.id);
                        return;
                    }
                }
            }

            // Gentle hint if dropped on wrong card
            StorySequenceRunner.Instance.ShowPuzzleDialogue(
                "Li Zixin",
                "student_a",
                "Try connecting the matching years and themes: 1940 Shanxi diary ↔ 1940 Mihoko note, Chen Haoran's caption ↔ 1980 clipping, or reflection ↔ reunion photo.");
        }

        public void ConnectBridge(string bridgeId)
        {
            if (_config.mode != "week4_shared") return;
            var b = _config.bridges.Find(x => x.id == bridgeId);
            if (b == null) return;
            if (!_cards.TryGetValue(b.fromCardId, out var fromCard) || !_cards.TryGetValue(b.toCardId, out var toCard))
                return;

            if (_connectedBridges.Add(bridgeId))
            {
                CreateBridgeVisual(b, fromCard, toCard);
                if (_pinsByCard.TryGetValue(b.fromCardId, out var pA)) pA.SetCompleted();
                if (_pinsByCard.TryGetValue(b.toCardId, out var pB)) pB.SetCompleted();
                AudioManager.Instance.PlaySfx("ui_advance", 0.25f);

                if (_connectedBridges.Count >= _config.bridges.Count)
                {
                    if (AreAllRequiredCardsCleanlyPlaced())
                    {
                        _currentBeat = 3;
                        _edgeTabObj.SetActive(false);
                        if (!_openingSuppressed)
                            PromptBeat3PassThePen();
                    }
                    else if (!_openingSuppressed)
                    {
                        StorySequenceRunner.Instance.ShowPuzzleDialogue(
                            "Li Zixin",
                            "student_a",
                            "Almost done! Make sure every picture and note is sitting on the <b>white poster paper</b>.");
                    }
                }
                else if (!_openingSuppressed)
                {
                    StorySequenceRunner.Instance.ShowPuzzleDialogue("Yūma", "yuma", b.reaction);
                }
            }
        }

        private void PromptBeat3PassThePen()
        {
            StorySequenceRunner.Instance.ShowPuzzleChoices(
                _config.bridgeCompleteSpeaker,
                "student_b",
                _config.bridgeCompleteLine,
                new List<StoryChoice>
                {
                    new StoryChoice { text = "Pass the marker to Yūma & Chen Haoran so everyone signs together" },
                    new StoryChoice { text = "Sign and present the poster yourself to shield Yūma" }
                },
                idx => ChooseClosingAction(idx == 0 ? "pass_pen" : "teacher_shield"));
        }

        private void CreateBridgeVisual(BoardBridgeData data, BoardCardWidget from, BoardCardWidget to)
        {
            var lineGo = new GameObject($"BridgeLine_{data.id}");
            lineGo.transform.SetParent(_bridgesLayer, false);
            var lrt = lineGo.AddComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0.5f, 0.5f);
            lrt.anchorMax = new Vector2(0.5f, 0.5f);
            lrt.pivot = new Vector2(0.5f, 0.5f);
            var lImg = lineGo.AddComponent<Image>();
            lImg.color = ThreadRed;
            lImg.raycastTarget = false;

            var pinA = CreatePinDot($"PinA_{data.id}");
            var pinB = CreatePinDot($"PinB_{data.id}");

            var lblGo = new GameObject($"BridgeLabel_{data.id}");
            lblGo.transform.SetParent(_bridgesLayer, false);
            var lbrt = lblGo.AddComponent<RectTransform>();
            lbrt.anchorMin = new Vector2(0.5f, 0.5f);
            lbrt.anchorMax = new Vector2(0.5f, 0.5f);
            lbrt.sizeDelta = new Vector2(224f, 34f);
            var lblBg = lblGo.AddComponent<Image>();
            if (_paperBoxSprite != null) { lblBg.sprite = _paperBoxSprite; lblBg.type = Image.Type.Sliced; }
            lblBg.color = new Color(1f, 0.96f, 0.86f, 0.96f);
            lblBg.raycastTarget = false;
            var txt = TmpUiHelper.CreateText("Txt", lblGo.transform, 16f, FontStyles.Bold, TextAlignmentOptions.Center, PinRed);
            txt.rectTransform.anchorMin = Vector2.zero;
            txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = new Vector2(4f, 2f);
            txt.rectTransform.offsetMax = new Vector2(-4f, -2f);
            txt.text = data.label;
            txt.raycastTarget = false;

            var bv = new BridgeVisual
            {
                bridgeId = data.id,
                from = from,
                to = to,
                lineRt = lrt,
                pinARt = pinA,
                pinBRt = pinB,
                labelGo = lblGo
            };
            _bridgeVisuals.Add(bv);
            UpdateSingleBridgeVisual(bv, _bridgeVisuals.Count - 1);
        }

        private RectTransform CreatePinDot(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_bridgesLayer, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(14f, 14f);
            var img = go.AddComponent<Image>();
            img.color = PinRed;
            img.raycastTarget = false;
            return rt;
        }

        private void UpdateBridgeVisualPositions()
        {
            for (int i = 0; i < _bridgeVisuals.Count; i++)
                UpdateSingleBridgeVisual(_bridgeVisuals[i], i);
        }

        private static void UpdateSingleBridgeVisual(BridgeVisual bv, int index)
        {
            Vector2 a = bv.from.Rect.anchoredPosition + new Vector2(0f, bv.from.Rect.rect.height * 0.34f);
            Vector2 b = bv.to.Rect.anchoredPosition + new Vector2(0f, bv.to.Rect.rect.height * 0.34f);
            Vector2 diff = b - a;
            float dist = diff.magnitude;
            float angle = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;

            bv.lineRt.anchoredPosition = (a + b) * 0.5f;
            bv.lineRt.sizeDelta = new Vector2(dist, 3.5f);
            bv.lineRt.localRotation = Quaternion.Euler(0f, 0f, angle);
            bv.pinARt.anchoredPosition = a;
            bv.pinBRt.anchoredPosition = b;

            float t = index == 0 ? 0.42f : (index == 1 ? 0.72f : 0.28f);
            Vector2 yShift = index == 0 ? new Vector2(0f, -18f) : (index == 1 ? new Vector2(0f, 22f) : new Vector2(0f, 20f));
            bv.labelGo.GetComponent<RectTransform>().anchoredPosition = Vector2.Lerp(a, b, t) + yShift;
        }

        private void OnEdgeSlipClicked()
        {
            if (_config.mode == "week2_draft")
            {
                _week2ReservedChosen = true;
                _week2ReserveValue = false;
                PublishPoster();
            }
            else if (_config.mode == "week4_shared")
            {
                ChooseClosingAction("publish_imbalanced");
            }
        }

        public void ChooseClosingAction(string actionId)
        {
            _closingAction = actionId;
            PublishPoster();
        }

        public void PublishPoster()
        {
            CancelUnfoldAnimationAndSnap();
            StorySequenceRunner.Instance.DismissPuzzleDialogue();
            var state = StoryState.Instance;

            if (_config.mode == "week2_draft")
            {
                state.SetFlag("reservedSpaceForYuma", _week2ReserveValue);
                if (_week2ReserveValue) state.peerUnderstanding += 1;
                state.exhibitionProgress += 1;
            }
            else if (_config.mode == "week3_office")
            {
                state.SetFlag("yumaReadyForGroup", true);
                state.yumaTrust += 1;
                state.researchAccuracy += 1;
                state.exhibitionProgress += 1;
            }
            else // week4_shared
            {
                if (_closingAction == "pass_pen")
                {
                    state.SetFlag("posterSharedBelonging", true);
                    state.SetFlag("posterTeacherCarried", false);
                    state.SetFlag("posterImbalanced", false);
                    state.SetFlag("posterAccurate", true);
                    state.SetFlag("posterWrongInfo", false);
                    state.groupCooperation += 2;
                    state.peerUnderstanding += 1;
                    state.exhibitionProgress += 2;
                    state.researchAccuracy += 2;
                }
                else if (_closingAction == "teacher_shield")
                {
                    state.SetFlag("posterSharedBelonging", false);
                    state.SetFlag("posterTeacherCarried", true);
                    state.SetFlag("posterImbalanced", false);
                    state.SetFlag("posterAccurate", true);
                    state.SetFlag("posterWrongInfo", false);
                    state.exhibitionProgress += 2;
                    state.researchAccuracy += 2;
                }
                else
                {
                    state.SetFlag("posterSharedBelonging", false);
                    state.SetFlag("posterTeacherCarried", false);
                    state.SetFlag("posterImbalanced", true);
                    state.SetFlag("posterAccurate", false);
                    state.SetFlag("posterWrongInfo", true);
                    state.exhibitionProgress += 1;
                }
            }

            state.SaveDefault();
            AudioManager.Instance.PlaySfx("ui_advance", 0.3f);
            SetBackgroundBlur(false);
            _root.SetActive(false);
            var cb = _onCompleted;
            _onCompleted = null;
            cb?.Invoke();
        }

        public void ForceClose()
        {
            CancelUnfoldAnimationAndSnap();
            _activeThreadPin = null;
            _isDraggingAny = false;
            if (_dragThreadLineRt != null) _dragThreadLineRt.gameObject.SetActive(false);
            if (StorySequenceRunner.HasInstance)
                StorySequenceRunner.Instance.DismissPuzzleDialogue();
            SetBackgroundBlur(false);
            if (_root != null) _root.SetActive(false);
            _onCompleted = null;
        }

        public void SetHandVisible(bool visible)
        {
            _handVisible = visible;
            if (_handRt != null) _handRt.gameObject.SetActive(visible);
            if (_handShadowRt != null) _handShadowRt.gameObject.SetActive(visible);
        }

        public void SetHandToPoint(Vector2 localStagePos)
        {
            if (_handRt == null) return;
            _handRt.anchoredPosition = localStagePos + HandPointerOffset;
            _handShadowRt.anchoredPosition = _handRt.anchoredPosition + HandShadowBaseOffset;
        }

        public void CaptureToPng(string path)
        {
            string dir = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) System.IO.Directory.CreateDirectory(dir);
            ScreenCapture.CaptureScreenshot(path);
        }
    }

    public sealed class BoardCardWidget : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        private ExhibitionPosterPuzzleUI _owner;
        private BoardCardData _data;
        private RectTransform _rect;
        private Image _image;
        private Sprite _frontSprite;
        private Sprite _backSprite;
        private bool _showingBack;
        private bool _dragging;
        private Vector2 _dragOffset;
        private Vector3 _baseScale = Vector3.one;
        private float _tiltDeg;
        private Coroutine _shakeRoutine;
        private Coroutine _flipRoutine;

        public BoardCardData Data => _data;
        public RectTransform Rect => _rect;
        public bool HasBack => _backSprite != null;
        public bool IsShowingBack => _showingBack;

        public void Init(ExhibitionPosterPuzzleUI owner, BoardCardData data, RectTransform rt, Image img, Sprite front, Sprite back)
        {
            _owner = owner;
            _data = data;
            _rect = rt;
            _image = img;
            _frontSprite = front;
            _backSprite = back;
        }

        public void SetFoldedVisual(bool folded)
        {
            if (_image != null)
                _image.color = folded ? new Color(0.86f, 0.83f, 0.78f, 0.55f) : Color.white;
            _rect.localScale = folded ? new Vector3(0.85f, 0.85f, 1f) : _baseScale;
        }

        public void AddTilt(float deltaDeg)
        {
            _tiltDeg = Mathf.Clamp(_tiltDeg + deltaDeg, -18f, 18f);
            _rect.localRotation = Quaternion.Euler(0f, 0f, _tiltDeg);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (_owner == null || _owner.AreCardsFolded) return;
            _dragging = true;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect.parent as RectTransform, eventData.position, eventData.pressEventCamera, out Vector2 localPt);
            _dragOffset = _rect.anchoredPosition - localPt;
            _rect.localScale = _baseScale * 1.045f;
            _owner.HandleCardDragBegin(this);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_dragging) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect.parent as RectTransform, eventData.position, eventData.pressEventCamera, out Vector2 localPt))
            {
                Vector2 next = localPt + _dragOffset;
                next.x = Mathf.Clamp(next.x, -860f, 860f);
                next.y = Mathf.Clamp(next.y, -440f, 380f);
                _rect.anchoredPosition = next;
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!_dragging) return;
            _dragging = false;
            _rect.localScale = _baseScale;
            _owner.HandleCardDragEnd(this);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_dragging || eventData.dragging) return;
            _owner?.InspectCard(_data.id);
        }

        public void Shake()
        {
            if (_shakeRoutine != null) StopCoroutine(_shakeRoutine);
            _shakeRoutine = StartCoroutine(ShakeRoutine());
        }

        private IEnumerator ShakeRoutine()
        {
            Vector2 origin = _rect.anchoredPosition;
            float elapsed = 0f;
            const float dur = 0.28f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float amt = (1f - elapsed / dur) * 10f;
                _rect.anchoredPosition = origin + new Vector2(Mathf.Sin(elapsed * 70f) * amt, 0f);
                yield return null;
            }
            _rect.anchoredPosition = origin;
            _shakeRoutine = null;
        }

        public void ToggleFlip()
        {
            if (!HasBack) return;
            if (_flipRoutine != null) StopCoroutine(_flipRoutine);
            _flipRoutine = StartCoroutine(FlipRoutine());
        }

        private IEnumerator FlipRoutine()
        {
            float t = 0f;
            const float half = 0.12f;
            while (t < half)
            {
                t += Time.unscaledDeltaTime;
                float sx = Mathf.Lerp(1f, 0.05f, t / half);
                _rect.localScale = new Vector3(sx, 1f, 1f);
                yield return null;
            }
            _showingBack = !_showingBack;
            _image.sprite = _showingBack ? _backSprite : _frontSprite;
            if (_image.sprite != null) _image.SetNativeSize();
            t = 0f;
            while (t < half)
            {
                t += Time.unscaledDeltaTime;
                float sx = Mathf.Lerp(0.05f, 1f, t / half);
                _rect.localScale = new Vector3(sx, 1f, 1f);
                yield return null;
            }
            _rect.localScale = _baseScale;
            _flipRoutine = null;
        }
    }

    public sealed class DraggableSlipWidget : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private ExhibitionPosterPuzzleUI _owner;
        private RectTransform _rect;
        private Image _img;
        private Vector2 _homePos;
        private Vector2 _dragOffset;
        private bool _locked;

        public string SlipId { get; private set; }
        public RectTransform Rect => _rect;
        public bool IsStickyReserve { get; private set; }
        public BilingualTabData TabData { get; private set; }

        public void Init(ExhibitionPosterPuzzleUI owner, string id, RectTransform rt, Image img, Vector2 homePos, bool isStickyReserve, BilingualTabData tabData)
        {
            _owner = owner;
            SlipId = id;
            _rect = rt;
            _img = img;
            _homePos = homePos;
            IsStickyReserve = isStickyReserve;
            TabData = tabData;
        }

        public void LockTo(Vector2 pos, Color tint, bool disableRaycast = false)
        {
            _locked = true;
            _rect.anchoredPosition = pos;
            if (_img != null)
            {
                _img.color = tint;
                if (disableRaycast) _img.raycastTarget = false;
            }
        }

        public void ReturnHome()
        {
            _rect.anchoredPosition = _homePos;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (_locked) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect.parent as RectTransform, eventData.position, eventData.pressEventCamera, out Vector2 localPt);
            _dragOffset = _rect.anchoredPosition - localPt;
            _rect.localScale = Vector3.one * 1.06f;
            _owner.HandleDragBeginState(transform);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_locked) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect.parent as RectTransform, eventData.position, eventData.pressEventCamera, out Vector2 localPt))
                _rect.anchoredPosition = localPt + _dragOffset;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (_locked) return;
            _rect.localScale = Vector3.one;
            _owner.HandleSlipDropped(this);
        }
    }

    public sealed class ThreadPinWidget : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        private ExhibitionPosterPuzzleUI _owner;
        private Image _img;
        private bool _dragging;

        public string CardId { get; private set; }
        public BoardCardWidget Card { get; private set; }
        public RectTransform Rect { get; private set; }
        public bool IsCompleted { get; private set; }

        public void Init(ExhibitionPosterPuzzleUI owner, string cardId, BoardCardWidget card, RectTransform rt, Image img)
        {
            _owner = owner;
            CardId = cardId;
            Card = card;
            Rect = rt;
            _img = img;
        }

        public void SetCompleted()
        {
            IsCompleted = true;
            if (_img != null) _img.color = new Color(0.85f, 0.80f, 0.80f, 1f);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (IsCompleted) return;
            _dragging = true;
            _owner.BeginThreadFromPin(this);
        }

        public void OnDrag(PointerEventData eventData)
        {
            // Live yarn follows mouse smoothly in ExhibitionPosterPuzzleUI.Update()
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!_dragging) return;
            _dragging = false;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(Rect.parent as RectTransform, eventData.position, eventData.pressEventCamera, out Vector2 localPt))
                _owner.HandlePinDropped(this, localPt);
            else
                _owner.CancelActiveThread();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_dragging || eventData.dragging || IsCompleted) return;
            _owner.HandlePinClicked(this);
        }
    }

    public sealed class FoldedPileFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private bool _hovered;

        public void OnPointerEnter(PointerEventData eventData)
        {
            _hovered = true;
            AudioManager.Instance.PlaySfx("blip", 0.12f);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hovered = false;
        }

        private void OnDisable()
        {
            _hovered = false;
            transform.localScale = Vector3.one;
        }

        private void Update()
        {
            float breathe = 1f + Mathf.Sin(Time.unscaledTime * 2.6f) * 0.025f;
            float target = _hovered ? 1.06f : breathe;
            float current = transform.localScale.x;
            float next = Mathf.Lerp(current, target, Time.unscaledDeltaTime * 12f);
            transform.localScale = new Vector3(next, next, 1f);
        }
    }
}
