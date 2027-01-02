using System;
using System.Collections;
using System.Collections.Generic;
using EveryoneBelongsHere.Audio;
using EveryoneBelongsHere.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace EveryoneBelongsHere.Story
{
    /// <summary>
    /// Hand-drawn paper & pinned-card UI overlay matching Docs/mockup.jpg,
    /// with Patrick Hand (Latin), LXGW WenKai (CJK), card tilt/hover polish,
    /// gentle entrance fade/slide, and URP Gaussian DepthOfField blur during choices.
    /// </summary>
    public sealed class StorySequenceUI : MonoBehaviour
    {
        private static readonly Color InkDark = new Color(0.20f, 0.18f, 0.16f, 1f);
        private static readonly Color InkSpeaker = new Color(0.28f, 0.25f, 0.22f, 1f);
        private static readonly float[] CardTilts = { -1.8f, 1.2f, -1.1f };

        private static readonly (Vector2 min, Vector2 max)[] StaggeredThreeRects =
        {
            (new Vector2(0.21f, 0.38f), new Vector2(0.44f, 0.61f)),   // red pin (left-mid)
            (new Vector2(0.455f, 0.30f), new Vector2(0.685f, 0.53f)), // green pin (center-low)
            (new Vector2(0.55f, 0.56f), new Vector2(0.78f, 0.79f))    // blue pin (upper-right)
        };

        private Canvas _canvas;
        private Volume _blurVolume;

        // Sliced sprites from Resources/Art/UI/boxes.png
        private Sprite _dialogueBoxSprite;
        private Sprite[] _choiceSprites;
        private readonly Dictionary<string, Sprite> _portraitSprites = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

        // Intertitle / Title card
        private GameObject _intertitlePanel;
        private Image _intertitleBgImage;
        private Image _intertitleScrim;
        private TextMeshProUGUI _intertitleText;
        private GameObject _titleCardGroup;
        private TextMeshProUGUI _titleHeaderText;
        private TextMeshProUGUI _titleSubText;
        private GameObject _titleDivider;
        private TextMeshProUGUI _titleTaglineText;
        private TextMeshProUGUI _titleChapterText;
        private TextMeshProUGUI _continueHintText;

        // Dialogue
        private GameObject _dialoguePanel;
        private CanvasGroup _dialogueGroup;
        private Image _portraitImage;
        private AspectRatioFitter _portraitFitter;
        private TextMeshProUGUI _portraitInitialText;
        private TextMeshProUGUI _speakerText;
        private TextMeshProUGUI _dialogueBodyText;
        private Transform _choiceContainer;

        // Teacher thought
        private GameObject _thoughtPanel;
        private CanvasGroup _thoughtGroup;
        private TextMeshProUGUI _thoughtText;

        private Coroutine _entranceRoutine;
        private Vector2 _dialogueBasePos;
        private Vector2 _thoughtBasePos;
        private bool _basePosCached;
        private readonly List<Button> _activeChoiceButtons = new List<Button>();
        private Action _onBackgroundClick;

        public bool IsIntertitleActive => _intertitlePanel != null && _intertitlePanel.activeSelf;

        public void Initialize()
        {
            if (_canvas != null) return;

            LoadUiSprites();
            EnsureEventSystem();
            SetupBackgroundBlurVolume();

            var canvasGo = new GameObject("StoryCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            BuildIntertitlePanel(canvasGo.transform);
            BuildDialoguePanel(canvasGo.transform);
            BuildThoughtPanel(canvasGo.transform);
            _dialogueBasePos = _dialoguePanel.GetComponent<RectTransform>().anchoredPosition;
            _thoughtBasePos = _thoughtPanel.GetComponent<RectTransform>().anchoredPosition;
            _basePosCached = true;
            HideAll();
        }

        public void AttachCamera()
        {
            EnableCameraPostProcessing();
        }

        public void SetBackgroundClickHandler(Action onClick) => _onBackgroundClick = onClick;

        public void HideAll()
        {
            if (_entranceRoutine != null)
            {
                StopCoroutine(_entranceRoutine);
                _entranceRoutine = null;
            }
            if (_basePosCached)
            {
                if (_dialoguePanel != null) _dialoguePanel.GetComponent<RectTransform>().anchoredPosition = _dialogueBasePos;
                if (_thoughtPanel != null) _thoughtPanel.GetComponent<RectTransform>().anchoredPosition = _thoughtBasePos;
            }
            if (_dialogueGroup != null) _dialogueGroup.alpha = 1f;
            if (_thoughtGroup != null) _thoughtGroup.alpha = 1f;
            if (_intertitlePanel != null) _intertitlePanel.SetActive(false);
            if (_dialoguePanel != null) _dialoguePanel.SetActive(false);
            if (_thoughtPanel != null) _thoughtPanel.SetActive(false);
            SetBackgroundBlur(false);
            ClearChoices();
        }

        public void ShowIntertitle(string text, bool showContinueHint, string bgImage = null)
        {
            HideAll();
            _intertitlePanel.SetActive(true);
            _titleCardGroup.SetActive(false);

            Sprite bg = !string.IsNullOrEmpty(bgImage) ? Resources.Load<Sprite>($"Art/Intro/{bgImage}") : null;
            _intertitleBgImage.gameObject.SetActive(bg != null);
            _intertitleBgImage.sprite = bg;
            _intertitleScrim.color = bg != null
                ? new Color(0.05f, 0.05f, 0.06f, 0.42f)
                : new Color(0.04f, 0.04f, 0.06f, 0.96f);

            _intertitleText.gameObject.SetActive(true);
            SetTextWithSmartFont(_intertitleText, text);
            _continueHintText.gameObject.SetActive(false);
        }

        public void ShowTitleCard(string title, string subtitle, string chapter, string tagline, bool showContinueHint)
        {
            HideAll();
            _intertitlePanel.SetActive(true);
            _intertitleBgImage.gameObject.SetActive(false);
            _intertitleScrim.color = new Color(0.04f, 0.04f, 0.06f, 0.96f);
            _intertitleText.gameObject.SetActive(false);
            _titleCardGroup.SetActive(true);

            bool hasTitle = !string.IsNullOrEmpty(title);
            bool hasSubtitle = !string.IsNullOrEmpty(subtitle);
            bool hasTagline = !string.IsNullOrEmpty(tagline);
            bool hasChapter = !string.IsNullOrEmpty(chapter);

            _titleHeaderText.gameObject.SetActive(hasTitle);
            SetTextWithSmartFont(_titleHeaderText, title);

            _titleSubText.gameObject.SetActive(hasSubtitle);
            SetTextWithSmartFont(_titleSubText, subtitle);

            _titleDivider.SetActive((hasTitle || hasSubtitle) && (hasTagline || hasChapter));

            _titleTaglineText.gameObject.SetActive(hasTagline);
            SetTextWithSmartFont(_titleTaglineText, tagline);

            _titleChapterText.gameObject.SetActive(hasChapter);
            SetTextWithSmartFont(_titleChapterText, chapter);

            _continueHintText.gameObject.SetActive(false);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_titleCardGroup.GetComponent<RectTransform>());
        }

        public void ShowDialogue(string speaker, string portraitId)
        {
            bool wasActive = _dialoguePanel.activeSelf;
            HideAll();
            _dialoguePanel.SetActive(true);
            SetTextWithSmartFont(_speakerText, speaker);
            _dialogueBodyText.text = string.Empty;
            ApplyPortrait(portraitId, speaker);

            if (!wasActive)
                PlayEntrance(_dialoguePanel.GetComponent<RectTransform>(), _dialogueGroup);
        }

        public void ShowThought()
        {
            bool wasActive = _thoughtPanel.activeSelf;
            HideAll();
            _thoughtPanel.SetActive(true);
            _thoughtText.text = string.Empty;

            if (!wasActive)
                PlayEntrance(_thoughtPanel.GetComponent<RectTransform>(), _thoughtGroup, fromTop: true);
        }

        public void SetDialogueText(string text, int maxVisibleCharacters = int.MaxValue)
        {
            if (_dialogueBodyText != null)
            {
                SetTextWithSmartFont(_dialogueBodyText, text);
                _dialogueBodyText.maxVisibleCharacters = maxVisibleCharacters;
            }
        }

        public void SetThoughtText(string text, int maxVisibleCharacters = int.MaxValue)
        {
            if (_thoughtText != null)
            {
                SetTextWithSmartFont(_thoughtText, text);
                _thoughtText.maxVisibleCharacters = maxVisibleCharacters;
            }
        }

        public void SetIntertitleText(string text)
        {
            if (_intertitleText != null)
                SetTextWithSmartFont(_intertitleText, text);
        }

        public void ShowChoices(IReadOnlyList<StoryChoice> choices, Action<int> onSelect)
        {
            ClearChoices();
            if (choices == null || choices.Count == 0) return;

            SetBackgroundBlur(true);
            for (int i = 0; i < choices.Count; i++)
            {
                int idx = i;
                var btn = CreatePinnedChoiceCard(_choiceContainer, idx, choices.Count, choices[i].text, () => onSelect?.Invoke(idx));
                _activeChoiceButtons.Add(btn);
            }
        }

        public void ClearChoices()
        {
            SetBackgroundBlur(false);
            for (int i = 0; i < _activeChoiceButtons.Count; i++)
            {
                if (_activeChoiceButtons[i] != null)
                    Destroy(_activeChoiceButtons[i].gameObject);
            }
            _activeChoiceButtons.Clear();
        }

        private void PlayEntrance(RectTransform rect, CanvasGroup group, bool fromTop = false)
        {
            if (!gameObject.activeInHierarchy || rect == null || group == null) return;
            if (_entranceRoutine != null) StopCoroutine(_entranceRoutine);
            Vector2 basePos = fromTop ? _thoughtBasePos : _dialogueBasePos;
            _entranceRoutine = StartCoroutine(EntranceRoutine(rect, group, basePos, fromTop));
        }

        private IEnumerator EntranceRoutine(RectTransform rect, CanvasGroup group, Vector2 basePos, bool fromTop)
        {
            const float duration = 0.16f;
            float elapsed = 0f;
            float startOffsetY = fromTop ? 12f : -12f;
            group.alpha = 0f;
            rect.anchoredPosition = basePos + new Vector2(0f, startOffsetY);

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                group.alpha = t;
                rect.anchoredPosition = basePos + new Vector2(0f, Mathf.Lerp(startOffsetY, 0f, t));
                yield return null;
            }

            group.alpha = 1f;
            rect.anchoredPosition = basePos;
            _entranceRoutine = null;
        }

        private void SetTextWithSmartFont(TextMeshProUGUI target, string content)
        {
            if (target == null) return;
            target.text = content ?? string.Empty;
        }

        private void LoadUiSprites()
        {
            Sprite[] sprites = Resources.LoadAll<Sprite>("Art/UI/boxes");
            Sprite red = null, green = null, blue = null;
            foreach (var s in sprites)
            {
                switch (s.name)
                {
                    case "dialogue_box": _dialogueBoxSprite = s; break;
                    case "choice_red": red = s; break;
                    case "choice_green": green = s; break;
                    case "choice_blue": blue = s; break;
                }
            }
            _choiceSprites = new[] { red, green, blue };

            _portraitSprites.Clear();
            foreach (var p in Resources.LoadAll<Sprite>("Art/People/portraits"))
            {
                if (p != null && !string.IsNullOrEmpty(p.name))
                    _portraitSprites[p.name] = p;
            }
        }

        private void SetupBackgroundBlurVolume()
        {
            var volGo = new GameObject("DialogueBlurVolume");
            volGo.transform.SetParent(transform, false);
            _blurVolume = volGo.AddComponent<Volume>();
            _blurVolume.isGlobal = true;
            _blurVolume.priority = 100f;
            _blurVolume.weight = 0f;

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var dof = profile.Add<DepthOfField>(overrides: true);
            dof.mode.Override(DepthOfFieldMode.Gaussian);
            dof.gaussianStart.Override(0f);
            dof.gaussianEnd.Override(0.5f);
            dof.gaussianMaxRadius.Override(1.5f);
            dof.highQualitySampling.Override(true);
            _blurVolume.profile = profile;

            EnableCameraPostProcessing();
        }

        private static void EnableCameraPostProcessing()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            var camData = cam.GetUniversalAdditionalCameraData();
            if (camData != null)
                camData.renderPostProcessing = true;
        }

        private void SetBackgroundBlur(bool active)
        {
            if (_blurVolume != null)
                _blurVolume.weight = active ? 1f : 0f;
        }

        private void ApplyPortrait(string portraitId, string speaker)
        {
            bool hasPortrait = !string.IsNullOrEmpty(portraitId);
            _portraitImage.gameObject.SetActive(hasPortrait);
            if (!hasPortrait) return;

            // Prefer standalone portrait PNG (e.g. Art/People/yuma.png) over the combined portraits.png sheet
            Sprite custom = Resources.Load<Sprite>($"Art/People/{portraitId}")
                ?? (_portraitSprites.TryGetValue(portraitId, out Sprite sheetSprite) ? sheetSprite : null)
                ?? Resources.Load<Sprite>($"Art/Portraits/{portraitId}");
            if (custom != null)
            {
                _portraitImage.sprite = custom;
                _portraitImage.preserveAspect = true;
                _portraitImage.color = Color.white;
                if (_portraitFitter != null && custom.rect.height > 0f)
                {
                    _portraitFitter.enabled = true;
                    _portraitFitter.aspectRatio = custom.rect.width / custom.rect.height;
                }
                _portraitInitialText.gameObject.SetActive(false);
                return;
            }

            if (_portraitFitter != null) _portraitFitter.enabled = false;
            _portraitImage.sprite = null;
            _portraitImage.color = GetPlaceholderColor(portraitId);
            _portraitInitialText.gameObject.SetActive(true);
            _portraitInitialText.text = string.IsNullOrEmpty(speaker) ? "?" : speaker.Substring(0, 1).ToUpperInvariant();
        }

        private static Color GetPlaceholderColor(string id)
        {
            return id.ToLowerInvariant() switch
            {
                "yuma" => new Color(0.28f, 0.45f, 0.65f, 1f),
                "yuma_mother" => new Color(0.76f, 0.68f, 0.36f, 1f),
                "teacher" => new Color(0.32f, 0.48f, 0.42f, 1f),
                "student_a" => new Color(0.64f, 0.50f, 0.32f, 1f),
                "student_b" => new Color(0.62f, 0.34f, 0.34f, 1f),
                "student_c" => new Color(0.50f, 0.44f, 0.60f, 1f),
                _ => new Color(0.38f, 0.38f, 0.42f, 1f)
            };
        }

        private void BuildIntertitlePanel(Transform parent)
        {
            _intertitlePanel = CreatePanel("IntertitlePanel", parent, new Color(0.04f, 0.04f, 0.06f, 1f));
            StretchFull(_intertitlePanel.GetComponent<RectTransform>());

            var bgGo = CreatePanel("IntroBgImage", _intertitlePanel.transform, Color.white);
            _intertitleBgImage = bgGo.GetComponent<Image>();
            _intertitleBgImage.preserveAspect = true;
            _intertitleBgImage.raycastTarget = false;
            StretchFull(_intertitleBgImage.rectTransform);
            _intertitleBgImage.gameObject.SetActive(false);

            var scrimGo = CreatePanel("IntroScrim", _intertitlePanel.transform, new Color(0.04f, 0.04f, 0.06f, 0.96f));
            _intertitleScrim = scrimGo.GetComponent<Image>();
            StretchFull(_intertitleScrim.rectTransform);

            var bgBtn = scrimGo.AddComponent<Button>();
            bgBtn.transition = Selectable.Transition.None;
            bgBtn.onClick.AddListener(() => _onBackgroundClick?.Invoke());

            _intertitleText = CreateText("IntertitleBody", _intertitlePanel.transform, 40, FontStyle.Normal, TextAnchor.MiddleCenter, new Color(0.98f, 0.97f, 0.95f, 1f));
            if (TmpUiHelper.IntroFont != null) _intertitleText.font = TmpUiHelper.IntroFont;
            var shadow = _intertitleText.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.75f);
            shadow.effectDistance = new Vector2(2f, -2f);
            _intertitleText.raycastTarget = false;
            SetAnchored(_intertitleText.rectTransform, new Vector2(0.12f, 0.30f), new Vector2(0.88f, 0.70f));

            // Dedicated non-overlapping VerticalLayoutGroup for title cards
            _titleCardGroup = new GameObject("TitleCardGroup");
            _titleCardGroup.transform.SetParent(_intertitlePanel.transform, false);
            var groupRect = _titleCardGroup.AddComponent<RectTransform>();
            SetAnchored(groupRect, new Vector2(0.10f, 0.14f), new Vector2(0.90f, 0.86f));
            var vlg = _titleCardGroup.AddComponent<VerticalLayoutGroup>();
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.spacing = 22f;
            vlg.padding = new RectOffset(0, 0, 24, 24);

            _titleHeaderText = CreateText("TitleHeader", _titleCardGroup.transform, 56, FontStyle.Normal, TextAnchor.MiddleCenter, Color.white);
            if (TmpUiHelper.IntroFont != null) _titleHeaderText.font = TmpUiHelper.IntroFont;
            _titleHeaderText.raycastTarget = false;
            _titleHeaderText.lineSpacing = 8f;

            _titleSubText = CreateText("TitleSubtitle", _titleCardGroup.transform, 28, FontStyle.Normal, TextAnchor.MiddleCenter, new Color(0.88f, 0.89f, 0.92f, 1f));
            if (TmpUiHelper.IntroFont != null) _titleSubText.font = TmpUiHelper.IntroFont;
            _titleSubText.raycastTarget = false;
            _titleSubText.lineSpacing = 10f;

            var divWrap = new GameObject("TitleDivider");
            divWrap.transform.SetParent(_titleCardGroup.transform, false);
            divWrap.AddComponent<RectTransform>();
            var divLe = divWrap.AddComponent<LayoutElement>();
            divLe.minHeight = 20f;
            divLe.preferredHeight = 20f;
            var divLine = CreatePanel("Line", divWrap.transform, new Color(0.88f, 0.85f, 0.78f, 0.35f));
            divLine.GetComponent<Image>().raycastTarget = false;
            var lineRect = divLine.GetComponent<RectTransform>();
            lineRect.anchorMin = new Vector2(0.38f, 0.5f);
            lineRect.anchorMax = new Vector2(0.62f, 0.5f);
            lineRect.pivot = new Vector2(0.5f, 0.5f);
            lineRect.sizeDelta = new Vector2(0f, 1.5f);
            _titleDivider = divWrap;

            _titleTaglineText = CreateText("TitleTagline", _titleCardGroup.transform, 30, FontStyle.Normal, TextAnchor.MiddleCenter, new Color(0.96f, 0.94f, 0.90f, 1f));
            if (TmpUiHelper.IntroFont != null) _titleTaglineText.font = TmpUiHelper.IntroFont;
            var tagShadow = _titleTaglineText.gameObject.AddComponent<Shadow>();
            tagShadow.effectColor = new Color(0f, 0f, 0f, 0.65f);
            tagShadow.effectDistance = new Vector2(1.5f, -1.5f);
            _titleTaglineText.raycastTarget = false;
            _titleTaglineText.lineSpacing = 10f;

            _titleChapterText = CreateText("TitleChapter", _titleCardGroup.transform, 24, FontStyle.Italic, TextAnchor.MiddleCenter, new Color(0.80f, 0.84f, 0.90f, 1f));
            if (TmpUiHelper.IntroFont != null) _titleChapterText.font = TmpUiHelper.IntroFont;
            _titleChapterText.raycastTarget = false;
            _titleChapterText.lineSpacing = 6f;
            _titleCardGroup.SetActive(false);

            _continueHintText = CreateText("ContinueHint", _intertitlePanel.transform, 21, FontStyle.Normal, TextAnchor.MiddleCenter, new Color(0.82f, 0.82f, 0.84f, 1f));
            if (TmpUiHelper.IntroFont != null) _continueHintText.font = TmpUiHelper.IntroFont;
            _continueHintText.text = "Click or press Space to continue";
            _continueHintText.raycastTarget = false;
            SetAnchored(_continueHintText.rectTransform, new Vector2(0.25f, 0.06f), new Vector2(0.75f, 0.12f));
            _continueHintText.gameObject.SetActive(false);
        }

        private void BuildDialoguePanel(Transform parent)
        {
            _dialoguePanel = CreatePanel("DialoguePanel", parent, new Color(0f, 0f, 0f, 0f));
            StretchFull(_dialoguePanel.GetComponent<RectTransform>());
            _dialogueGroup = _dialoguePanel.AddComponent<CanvasGroup>();
            var bgCatcher = _dialoguePanel.AddComponent<Button>();
            bgCatcher.transition = Selectable.Transition.None;
            bgCatcher.onClick.AddListener(() => _onBackgroundClick?.Invoke());

            // Portrait placed before DialogueBox so DialogueBox overlaps its lower-right edge
            var portraitGo = CreatePanel("Portrait", _dialoguePanel.transform, Color.white);
            _portraitImage = portraitGo.GetComponent<Image>();
            _portraitImage.raycastTarget = false;
            var pRect = _portraitImage.rectTransform;
            pRect.anchorMin = new Vector2(0.135f, 0f);
            pRect.anchorMax = new Vector2(0.135f, 0.66f);
            pRect.pivot = new Vector2(0.5f, 0f);
            pRect.offsetMin = Vector2.zero;
            pRect.offsetMax = Vector2.zero;
            pRect.anchoredPosition = new Vector2(0f, -10f);
            _portraitFitter = portraitGo.AddComponent<AspectRatioFitter>();
            _portraitFitter.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
            _portraitFitter.aspectRatio = 0.8f;

            _portraitInitialText = CreateText("Initial", portraitGo.transform, 48, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            _portraitInitialText.raycastTarget = false;
            StretchFull(_portraitInitialText.rectTransform);

            // Hand-drawn paper DialogueBox
            var box = CreatePanel("DialogueBox", _dialoguePanel.transform, _dialogueBoxSprite != null ? Color.white : new Color(0.95f, 0.92f, 0.84f, 0.96f));
            var boxImg = box.GetComponent<Image>();
            boxImg.sprite = _dialogueBoxSprite;
            if (_dialogueBoxSprite != null && _dialogueBoxSprite.border != Vector4.zero)
                boxImg.type = Image.Type.Sliced;
            SetAnchored(box.GetComponent<RectTransform>(), new Vector2(0.15f, 0.06f), new Vector2(0.87f, 0.28f));

            var boxBtn = box.AddComponent<Button>();
            boxBtn.transition = Selectable.Transition.None;
            boxBtn.onClick.AddListener(() => _onBackgroundClick?.Invoke());

            _speakerText = CreateText("Speaker", box.transform, 24, FontStyle.Bold, TextAnchor.MiddleLeft, InkSpeaker);
            SetAnchored(_speakerText.rectTransform, new Vector2(0.04f, 0.68f), new Vector2(0.96f, 0.92f));

            _dialogueBodyText = CreateText("Body", box.transform, 24, FontStyle.Normal, TextAnchor.UpperLeft, InkDark);
            SetAnchored(_dialogueBodyText.rectTransform, new Vector2(0.04f, 0.12f), new Vector2(0.96f, 0.66f));

            var choicesGo = new GameObject("ChoiceContainer");
            choicesGo.transform.SetParent(_dialoguePanel.transform, false);
            var choicesRect = choicesGo.AddComponent<RectTransform>();
            StretchFull(choicesRect);
            _choiceContainer = choicesGo.transform;
        }

        private void BuildThoughtPanel(Transform parent)
        {
            _thoughtPanel = CreatePanel("ThoughtPanel", parent, _dialogueBoxSprite != null ? Color.white : new Color(0.95f, 0.92f, 0.84f, 0.96f));
            _thoughtGroup = _thoughtPanel.AddComponent<CanvasGroup>();
            var img = _thoughtPanel.GetComponent<Image>();
            img.sprite = _dialogueBoxSprite;
            if (_dialogueBoxSprite != null && _dialogueBoxSprite.border != Vector4.zero)
                img.type = Image.Type.Sliced;
            SetAnchored(_thoughtPanel.GetComponent<RectTransform>(), new Vector2(0.14f, 0.77f), new Vector2(0.86f, 0.95f));

            var btn = _thoughtPanel.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => _onBackgroundClick?.Invoke());

            _thoughtText = CreateText("ThoughtText", _thoughtPanel.transform, 24, FontStyle.Italic, TextAnchor.MiddleCenter, InkDark);
            SetAnchored(_thoughtText.rectTransform, new Vector2(0.06f, 0.12f), new Vector2(0.94f, 0.88f));
        }

        private Button CreatePinnedChoiceCard(Transform parent, int index, int totalCount, string label, Action onClick)
        {
            Sprite cardSprite = (_choiceSprites != null && _choiceSprites.Length > 0)
                ? _choiceSprites[index % _choiceSprites.Length]
                : null;

            var go = CreatePanel($"ChoiceCard_{index}", parent, cardSprite != null ? Color.white : new Color(0.96f, 0.93f, 0.85f, 0.98f));
            var img = go.GetComponent<Image>();
            img.sprite = cardSprite;
            if (cardSprite != null && cardSprite.border != Vector4.zero)
            {
                img.type = Image.Type.Sliced;
                img.preserveAspect = false;
            }
            else
            {
                img.preserveAspect = true;
            }

            var rect = go.GetComponent<RectTransform>();
            var (min, max) = GetChoiceRect(index, totalCount);
            SetAnchored(rect, min, max);
            float tilt = CardTilts[index % CardTilts.Length];
            rect.localRotation = Quaternion.Euler(0f, 0f, tilt);
            go.AddComponent<PinnedCardHover>();

            var btn = go.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.97f, 0.88f, 1f);
            colors.pressedColor = new Color(0.90f, 0.87f, 0.78f, 1f);
            btn.colors = colors;
            btn.onClick.AddListener(() =>
            {
                AudioManager.Instance.PlaySfx("ui_click", 0.25f);
                onClick?.Invoke();
            });

            var txt = CreateText("Label", go.transform, 19, FontStyle.Normal, TextAnchor.MiddleCenter, InkDark);
            SetTextWithSmartFont(txt, label);
            SetAnchored(txt.rectTransform, new Vector2(0.09f, 0.10f), new Vector2(0.91f, 0.78f));
            return btn;
        }

        private static (Vector2 min, Vector2 max) GetChoiceRect(int index, int totalCount)
        {
            if (totalCount == 1)
                return (new Vector2(0.38f, 0.36f), new Vector2(0.64f, 0.59f));

            if (totalCount == 2)
            {
                return index == 0
                    ? (new Vector2(0.23f, 0.37f), new Vector2(0.47f, 0.60f))
                    : (new Vector2(0.53f, 0.44f), new Vector2(0.77f, 0.67f));
            }

            if (totalCount == 3 && index < StaggeredThreeRects.Length)
                return StaggeredThreeRects[index];

            int col = index % 2;
            int row = index / 2;
            float xMin = col == 0 ? 0.22f : 0.52f;
            float yMin = 0.32f + row * 0.23f + (col == 1 ? 0.04f : 0f);
            return (new Vector2(xMin, yMin), new Vector2(xMin + 0.24f, yMin + 0.21f));
        }

        private static GameObject CreatePanel(string name, Transform parent, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            return go;
        }

        private TextMeshProUGUI CreateText(string name, Transform parent, int size, FontStyle style, TextAnchor align, Color color)
        {
            return TmpUiHelper.CreateText(name, parent, size, style, align, color);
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

        private sealed class PinnedCardHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            private bool _hovered;
            private float _lastSoundTime;

            public void OnPointerEnter(PointerEventData eventData)
            {
                if (_hovered) return;
                _hovered = true;
                transform.localScale = new Vector3(1.04f, 1.04f, 1f);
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
        }
    }
}
