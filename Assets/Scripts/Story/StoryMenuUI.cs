using System;
using EveryoneBelongsHere.Audio;
using EveryoneBelongsHere.Classroom;
using EveryoneBelongsHere.Core;
using EveryoneBelongsHere.Puzzles;
using EveryoneBelongsHere.UI;
using TMPro;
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
        private Sprite _paperBoxSprite;
        private Sprite _topMenuButtonSprite;
        private Sprite _menuBgSprite;
        private Sprite _continueSprite;
        private Sprite _newGameSprite;
        private Sprite _saveSprite;
        private Sprite _quitSprite;

        private GameObject _menuOverlay;
        private GameObject _topMenuButtonGo;
        private TextMeshProUGUI _statusText;

        private GameObject _continueBtnGo;
        private GameObject _saveBtnGo;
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
            SyncTopMenuButtonVisibility();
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
            if (_continueBtnGo != null) _continueBtnGo.SetActive(_hasStarted || hasSave);
            if (_saveBtnGo != null) _saveBtnGo.SetActive(_hasStarted);
            if (_statusText != null) _statusText.text = string.Empty;
        }

        public void HideMenu()
        {
            if (_menuOverlay != null) _menuOverlay.SetActive(false);
            SyncTopMenuButtonVisibility();
        }

        private bool ShouldShowTopMenuButton()
        {
            if (!_hasStarted || IsOpen) return false;
            if (StorySequenceRunner.HasInstance && StorySequenceRunner.Instance.UI != null &&
                StorySequenceRunner.Instance.UI.IsIntertitleActive)
                return false;
            return true;
        }

        private void SyncTopMenuButtonVisibility()
        {
            if (_topMenuButtonGo == null) return;
            bool want = ShouldShowTopMenuButton();
            if (_topMenuButtonGo.activeSelf != want)
                _topMenuButtonGo.SetActive(want);
        }

        public void OnClickContinue()
        {
            if (_hasStarted)
            {
                OnClickResume();
                return;
            }
            AudioManager.Instance.PlaySfx("ui_click", 0.25f);
            ClearActiveOverlaysAndFreeRoam();
            EventSystem.current?.SetSelectedGameObject(null);
            _hasStarted = true;
            HideMenu();
            if (!StorySequenceRunner.Instance.ResumeFromSave())
                StorySequenceRunner.Instance.PlaySequence("scene_0_prologue");
        }

        public void OnClickNewGame()
        {
            AudioManager.Instance.PlaySfx("ui_click", 0.25f);
            ClearActiveOverlaysAndFreeRoam();
            StorySequenceRunner.Instance.StopSequence();
            AudioManager.Instance.StopAmbience(0.15f);
            StoryState.Instance.Reset();
            RoomManager.Instance.ResetForNewGame();
            EventSystem.current?.SetSelectedGameObject(null);
            _hasStarted = true;
            HideMenu();
            StorySequenceRunner.Instance.PlaySequence("scene_0_prologue");
        }

        private static void ClearActiveOverlaysAndFreeRoam()
        {
            var puzzle = FindAnyObjectByType<ExhibitionPosterPuzzleUI>();
            if (puzzle != null) puzzle.ForceClose();

            var notebook = FindAnyObjectByType<TeacherNotebookUI>();
            if (notebook != null) notebook.ForceClose();

            var toast = FindAnyObjectByType<MemoryEchoToastUI>();
            if (toast != null) toast.HideImmediate();

            var freeRoam = FindAnyObjectByType<ClassroomFreeRoamController>();
            if (freeRoam != null) freeRoam.SetFreeRoamActive(false);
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
            _topMenuButtonSprite = Resources.Load<Sprite>("Art/UI/menu_button");
            _menuBgSprite = Resources.Load<Sprite>("Art/UI/main_menu_bg");
            _continueSprite = Resources.Load<Sprite>("Art/UI/main_menu_continue");
            _newGameSprite = Resources.Load<Sprite>("Art/UI/main_menu_new_game");
            _saveSprite = Resources.Load<Sprite>("Art/UI/main_menu_save");
            _quitSprite = Resources.Load<Sprite>("Art/UI/main_menu_quit");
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

            // Top-right hand-drawn Menu button (falls back to paper button if sprite missing)
            if (_topMenuButtonSprite != null)
            {
                _topMenuButtonGo = CreatePanel("TopMenuBtn", canvasGo.transform, Color.white);
                var menuBtnImg = _topMenuButtonGo.GetComponent<Image>();
                menuBtnImg.sprite = _topMenuButtonSprite;
                menuBtnImg.preserveAspect = true;
                var menuBtnRect = _topMenuButtonGo.GetComponent<RectTransform>();
                menuBtnRect.anchorMin = new Vector2(1f, 1f);
                menuBtnRect.anchorMax = new Vector2(1f, 1f);
                menuBtnRect.pivot = new Vector2(1f, 1f);
                menuBtnRect.anchoredPosition = new Vector2(-46f, -28f);
                menuBtnRect.sizeDelta = new Vector2(56f, 55f);

                var menuBtn = _topMenuButtonGo.AddComponent<Button>();
                menuBtn.targetGraphic = menuBtnImg;
                menuBtn.navigation = new Navigation { mode = Navigation.Mode.None };
                var colors = menuBtn.colors;
                colors.normalColor = Color.white;
                colors.highlightedColor = new Color(1f, 0.98f, 0.92f, 1f);
                colors.pressedColor = new Color(0.88f, 0.85f, 0.78f, 1f);
                menuBtn.colors = colors;
                menuBtn.onClick.AddListener(() =>
                {
                    AudioManager.Instance.PlaySfx("ui_click", 0.2f);
                    OpenMenu(isStartScreen: false);
                });
                _topMenuButtonGo.AddComponent<MenuCardHover>();
            }
            else
            {
                _topMenuButtonGo = CreatePaperButton(canvasGo.transform, "TopMenuBtn", "Menu", () =>
                {
                    AudioManager.Instance.PlaySfx("ui_click", 0.2f);
                    OpenMenu(isStartScreen: false);
                });
                SetAnchored(_topMenuButtonGo.GetComponent<RectTransform>(), new Vector2(0.91f, 0.92f), new Vector2(0.985f, 0.975f));
            }

            // Full-screen translucent parchment scrim with dedicated sibling BackdropDismiss behind Chalkboard
            _menuOverlay = CreatePanel("MenuOverlay", canvasGo.transform, new Color(0.92f, 0.89f, 0.82f, 0.66f));
            _menuOverlay.GetComponent<Image>().raycastTarget = false;
            StretchFull(_menuOverlay.GetComponent<RectTransform>());

            var backdropDismiss = CreatePanel("BackdropDismiss", _menuOverlay.transform, new Color(0f, 0f, 0f, 0f));
            StretchFull(backdropDismiss.GetComponent<RectTransform>());
            var overlayBtn = backdropDismiss.AddComponent<Button>();
            overlayBtn.targetGraphic = backdropDismiss.GetComponent<Image>();
            overlayBtn.transition = Selectable.Transition.None;
            overlayBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            overlayBtn.onClick.AddListener(() =>
            {
                if (_hasStarted) OnClickResume();
            });

            // Centered hand-drawn chalkboard panel (936x795)
            var board = CreatePanel("Chalkboard", _menuOverlay.transform, _menuBgSprite != null ? Color.white : new Color(0.26f, 0.30f, 0.24f, 0.98f));
            var boardImg = board.GetComponent<Image>();
            boardImg.sprite = _menuBgSprite;
            boardImg.preserveAspect = true;
            boardImg.raycastTarget = true;
            var boardRect = board.GetComponent<RectTransform>();
            boardRect.anchorMin = new Vector2(0.5f, 0.18f);
            boardRect.anchorMax = new Vector2(0.5f, 0.82f);
            boardRect.pivot = new Vector2(0.5f, 0.5f);
            boardRect.offsetMin = Vector2.zero;
            boardRect.offsetMax = Vector2.zero;
            var boardFitter = board.AddComponent<AspectRatioFitter>();
            boardFitter.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
            boardFitter.aspectRatio = 936f / 795f;

            // Artist-drawn pinned card buttons placed at exact normalized rects from main_menu_full.png
            _continueBtnGo = CreateChalkboardCard(
                board.transform, "ContinueBtn", _continueSprite,
                new Vector2(127f / 936f, 325f / 795f), new Vector2(443f / 936f, 531f / 795f),
                OnClickContinue);
            CreateChalkboardCard(
                board.transform, "NewGameBtn", _newGameSprite,
                new Vector2(482f / 936f, 366f / 795f), new Vector2(825f / 936f, 549f / 795f),
                OnClickNewGame);
            _saveBtnGo = CreateChalkboardCard(
                board.transform, "SaveBtn", _saveSprite,
                new Vector2(212f / 936f, 47f / 795f), new Vector2(440f / 936f, 303f / 795f),
                OnClickSave);
#if !UNITY_WEBGL
            CreateChalkboardCard(
                board.transform, "QuitBtn", _quitSprite,
                new Vector2(486f / 936f, 102f / 795f), new Vector2(700f / 936f, 311f / 795f),
                () =>
                {
                    AudioManager.Instance.PlaySfx("ui_click", 0.25f);
                    Application.Quit();
                });
#endif

            _statusText = TmpUiHelper.CreateText("Status", _menuOverlay.transform, 20, FontStyle.Italic, TextAnchor.MiddleCenter, InkDark);
            _statusText.raycastTarget = false;
            SetAnchored(_statusText.rectTransform, new Vector2(0.25f, 0.08f), new Vector2(0.75f, 0.155f));
        }

        private GameObject CreateChalkboardCard(Transform parent, string name, Sprite sprite, Vector2 min, Vector2 max, Action onClick)
        {
            var go = CreatePanel(name, parent, sprite != null ? Color.white : new Color(0.94f, 0.90f, 0.82f, 0.98f));
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            SetAnchored(go.GetComponent<RectTransform>(), min, max);

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.98f, 0.92f, 1f);
            colors.pressedColor = new Color(0.88f, 0.85f, 0.78f, 1f);
            btn.colors = colors;
            btn.onClick.AddListener(() => onClick?.Invoke());

            go.AddComponent<MenuCardHover>();
            return go;
        }

        private GameObject CreatePaperButton(Transform parent, string name, string label, Action onClick)
        {
            var go = CreatePanel(name, parent, _paperBoxSprite != null ? new Color(0.97f, 0.94f, 0.87f, 1f) : new Color(0.94f, 0.90f, 0.82f, 0.98f));
            var img = go.GetComponent<Image>();
            img.sprite = _paperBoxSprite;
            if (_paperBoxSprite != null && _paperBoxSprite.border != Vector4.zero)
                img.type = Image.Type.Sliced;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.28f, 0.24f, 0.20f, 0.45f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.97f, 0.88f, 1f);
            colors.pressedColor = new Color(0.88f, 0.84f, 0.76f, 1f);
            btn.colors = colors;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var txt = TmpUiHelper.CreateText("Label", go.transform, 20, FontStyle.Bold, TextAnchor.MiddleCenter, InkDark);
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

        private sealed class MenuCardHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            private bool _hovered;
            private float _lastSoundTime;

            public void OnPointerEnter(PointerEventData eventData)
            {
                if (_hovered) return;
                _hovered = true;
                transform.localScale = new Vector3(1.045f, 1.045f, 1f);
                if (Time.unscaledTime - _lastSoundTime > 0.15f)
                {
                    _lastSoundTime = Time.unscaledTime;
                    AudioManager.Instance.PlaySfx("blip", 0.12f);
                }
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                _hovered = false;
                transform.localScale = Vector3.one;
            }

            private void OnDisable()
            {
                _hovered = false;
                transform.localScale = Vector3.one;
            }
        }
    }
}
