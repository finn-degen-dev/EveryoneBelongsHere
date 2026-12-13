using System;
using EveryoneBelongsHere.Audio;
using EveryoneBelongsHere.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace EveryoneBelongsHere.Story
{
    /// <summary>
    /// Paper-styled Start / Pause Menu with Continue, New Game, Save, Resume, and Quit.
    /// Auto-hides whenever a story sequence starts so CLI smoke tests run unobstructed.
    /// </summary>
    public sealed class StoryMenuUI : MonoBehaviour
    {
        private static readonly Color InkDark = new Color(0.20f, 0.18f, 0.16f, 1f);
        private static readonly Color InkMuted = new Color(0.42f, 0.38f, 0.34f, 1f);

        private static StoryMenuUI _instance;
        public static StoryMenuUI Instance => EnsureInstance();

        private Canvas _canvas;
        private Font _handFont;
        private Font _cjkFont;
        private Sprite _paperBoxSprite;
        private Sprite _btnSprite;

        private GameObject _menuOverlay;
        private GameObject _topMenuButtonGo;
        private Text _statusText;

        private GameObject _continueBtnGo;
        private GameObject _saveBtnGo;
        private GameObject _resumeBtnGo;
        private bool _hasStarted;

        public bool IsOpen => _menuOverlay != null && _menuOverlay.activeSelf;

        public static StoryMenuUI EnsureInstance()
        {
            if (_instance != null) return _instance;
            _instance = FindAnyObjectByType<StoryMenuUI>();
            if (_instance != null) return _instance;

            var go = new GameObject("[StoryMenuUI]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<StoryMenuUI>();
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

            _handFont = Resources.Load<Font>("Fonts/PatrickHand-Regular")
                     ?? Resources.Load<Font>("Fonts/NotoSansSC-Regular")
                     ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _cjkFont = Resources.Load<Font>("Fonts/LXGWWenKai-Regular")
                    ?? Resources.Load<Font>("Fonts/NotoSansSC-Regular")
                    ?? _handFont;

            LoadSprites();
            EnsureEventSystem();
            BuildUI();
            HideMenu();
        }

        private void OnEnable()
        {
            if (StorySequenceRunner.Instance != null)
                StorySequenceRunner.Instance.OnSequenceStarted += HandleSequenceStarted;
        }

        private void OnDisable()
        {
            if (StorySequenceRunner.HasInstance)
                StorySequenceRunner.Instance.OnSequenceStarted -= HandleSequenceStarted;
        }

        private void Update()
        {
            if (!_hasStarted) return;
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (IsOpen) HideMenu();
                else OpenMenu(isStartScreen: false);
            }
        }

        private void HandleSequenceStarted(string _)
        {
            _hasStarted = true;
            HideMenu();
        }

        public void OpenMenu(bool isStartScreen)
        {
            if (_menuOverlay == null) return;
            if (!isStartScreen) _hasStarted = true;

            _menuOverlay.SetActive(true);
            if (_topMenuButtonGo != null) _topMenuButtonGo.SetActive(false);

            bool hasSave = StoryState.Instance.HasSave();
            if (_continueBtnGo != null) _continueBtnGo.SetActive(hasSave);
            if (_saveBtnGo != null) _saveBtnGo.SetActive(_hasStarted);
            if (_resumeBtnGo != null) _resumeBtnGo.SetActive(_hasStarted);
            if (_statusText != null) _statusText.text = string.Empty;
        }

        public void HideMenu()
        {
            if (_menuOverlay != null) _menuOverlay.SetActive(false);
            if (_topMenuButtonGo != null) _topMenuButtonGo.SetActive(_hasStarted);
        }

        public void OnClickContinue()
        {
            AudioManager.Instance.PlaySfx("ui_click", 0.25f);
            _hasStarted = true;
            HideMenu();
            if (!StorySequenceRunner.Instance.ResumeFromSave())
                StorySequenceRunner.Instance.PlaySequence("scene_0_prologue");
        }

        public void OnClickNewGame()
        {
            AudioManager.Instance.PlaySfx("ui_click", 0.25f);
            StoryState.Instance.Reset();
            _hasStarted = true;
            HideMenu();
            StorySequenceRunner.Instance.PlaySequence("scene_0_prologue");
        }

        public void OnClickSave()
        {
            StoryState.Instance.SaveDefault();
            AudioManager.Instance.PlaySfx("ui_click", 0.25f);
            if (_statusText != null) _statusText.text = "Saved!";
            if (_continueBtnGo != null) _continueBtnGo.SetActive(true);
        }

        public void OnClickResume()
        {
            AudioManager.Instance.PlaySfx("ui_click", 0.25f);
            HideMenu();
        }

        private void LoadSprites()
        {
            foreach (var s in Resources.LoadAll<Sprite>("Art/UI/boxes"))
            {
                if (s.name == "dialogue_box") _paperBoxSprite = s;
            }
            _btnSprite = _paperBoxSprite;
        }

        private void BuildUI()
        {
            var canvasGo = new GameObject("MenuCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 200;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // Top-right Menu button
            _topMenuButtonGo = CreatePaperButton(canvasGo.transform, "TopMenuBtn", "Menu", () =>
            {
                AudioManager.Instance.PlaySfx("ui_click", 0.2f);
                OpenMenu(isStartScreen: false);
            });
            SetAnchored(_topMenuButtonGo.GetComponent<RectTransform>(), new Vector2(0.91f, 0.92f), new Vector2(0.985f, 0.975f));

            // Full-screen translucent parchment scrim
            _menuOverlay = CreatePanel("MenuOverlay", canvasGo.transform, new Color(0.92f, 0.89f, 0.82f, 0.72f));
            StretchFull(_menuOverlay.GetComponent<RectTransform>());

            // Centered hand-drawn paper card
            var card = CreatePanel("MenuCard", _menuOverlay.transform, _paperBoxSprite != null ? Color.white : new Color(0.96f, 0.93f, 0.86f, 0.98f));
            var cardImg = card.GetComponent<Image>();
            cardImg.sprite = _paperBoxSprite;
            if (_paperBoxSprite != null && _paperBoxSprite.border != Vector4.zero)
                cardImg.type = Image.Type.Sliced;
            SetAnchored(card.GetComponent<RectTransform>(), new Vector2(0.30f, 0.10f), new Vector2(0.70f, 0.90f));

            var title = CreateText("Title", card.transform, 34, FontStyle.Bold, TextAnchor.MiddleCenter, InkDark, _handFont);
            title.text = "Everyone Belongs Here";
            SetAnchored(title.rectTransform, new Vector2(0.08f, 0.80f), new Vector2(0.92f, 0.93f));

            var sub = CreateText("Subtitle", card.transform, 22, FontStyle.Normal, TextAnchor.MiddleCenter, InkMuted, _cjkFont);
            sub.text = "同一间教室";
            SetAnchored(sub.rectTransform, new Vector2(0.10f, 0.72f), new Vector2(0.90f, 0.80f));

            // Button stack
            var stackGo = new GameObject("ButtonStack");
            stackGo.transform.SetParent(card.transform, false);
            var stackRect = stackGo.AddComponent<RectTransform>();
            SetAnchored(stackRect, new Vector2(0.16f, 0.12f), new Vector2(0.84f, 0.70f));

            var layout = stackGo.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 12f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            _continueBtnGo = CreateStackedButton(stackGo.transform, "ContinueBtn", "Continue", OnClickContinue);
            CreateStackedButton(stackGo.transform, "NewGameBtn", "New Game", OnClickNewGame);
            _saveBtnGo = CreateStackedButton(stackGo.transform, "SaveBtn", "Save", OnClickSave);
            _resumeBtnGo = CreateStackedButton(stackGo.transform, "ResumeBtn", "Resume", OnClickResume);
#if !UNITY_WEBGL
            CreateStackedButton(stackGo.transform, "QuitBtn", "Quit", () =>
            {
                AudioManager.Instance.PlaySfx("ui_click", 0.25f);
                Application.Quit();
            });
#endif

            _statusText = CreateText("Status", card.transform, 18, FontStyle.Italic, TextAnchor.MiddleCenter, InkMuted, _handFont);
            SetAnchored(_statusText.rectTransform, new Vector2(0.10f, 0.03f), new Vector2(0.90f, 0.11f));
        }

        private GameObject CreateStackedButton(Transform parent, string name, string label, Action onClick)
        {
            var go = CreatePaperButton(parent, name, label, onClick);
            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = 52f;
            le.minHeight = 46f;
            return go;
        }

        private GameObject CreatePaperButton(Transform parent, string name, string label, Action onClick)
        {
            var go = CreatePanel(name, parent, _btnSprite != null ? new Color(0.97f, 0.94f, 0.87f, 1f) : new Color(0.94f, 0.90f, 0.82f, 0.98f));
            var img = go.GetComponent<Image>();
            img.sprite = _btnSprite;
            if (_btnSprite != null && _btnSprite.border != Vector4.zero)
                img.type = Image.Type.Sliced;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.28f, 0.24f, 0.20f, 0.45f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            var btn = go.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.97f, 0.88f, 1f);
            colors.pressedColor = new Color(0.88f, 0.84f, 0.76f, 1f);
            btn.colors = colors;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var txt = CreateText("Label", go.transform, 20, FontStyle.Bold, TextAnchor.MiddleCenter, InkDark, _handFont);
            txt.text = label;
            StretchFull(txt.rectTransform);
            return go;
        }

        private static GameObject CreatePanel(string name, Transform parent, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<Image>().color = color;
            return go;
        }

        private static Text CreateText(string name, Transform parent, int size, FontStyle style, TextAnchor align, Color color, Font font)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var txt = go.AddComponent<Text>();
            txt.font = font;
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

        private static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var esGo = new GameObject("[EventSystem]");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();
        }
    }
}
