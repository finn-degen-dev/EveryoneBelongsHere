using System.Collections;
using EveryoneBelongsHere.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EveryoneBelongsHere.UI
{
    /// <summary>
    /// Subtle handwritten toast in the top-right corner showing when an earlier choice
    /// visibly echoes into the current scene or exhibition board.
    /// </summary>
    public sealed class MemoryEchoToastUI : MonoBehaviour
    {
        private static readonly Color PaperTint = new Color(0.99f, 0.96f, 0.85f, 0.96f);
        private static readonly Color LabelColor = new Color(0.62f, 0.25f, 0.20f, 1f);
        private static readonly Color InkDark = new Color(0.20f, 0.18f, 0.16f, 1f);

        private static MemoryEchoToastUI _instance;
        public static MemoryEchoToastUI Instance => EnsureInstance();

        private GameObject _panel;
        private CanvasGroup _group;
        private TextMeshProUGUI _bodyText;
        private Coroutine _routine;

        public bool IsShowing => _panel != null && _panel.activeSelf && _group != null && _group.alpha > 0.01f;

        public static MemoryEchoToastUI EnsureInstance()
        {
            if (_instance != null) return _instance;
            _instance = FindAnyObjectByType<MemoryEchoToastUI>();
            if (_instance != null) return _instance;

            var go = new GameObject("[MemoryEchoToastUI]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<MemoryEchoToastUI>();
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
            BuildUI();
        }

        private void BuildUI()
        {
            var canvasGo = new GameObject("Canvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 140;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            _panel = new GameObject("MemoryEchoSlip");
            _panel.transform.SetParent(canvasGo.transform, false);
            var rt = _panel.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-28f, -118f);
            rt.sizeDelta = new Vector2(460f, 118f);
            rt.localRotation = Quaternion.Euler(0f, 0f, -1.2f);

            var bg = _panel.AddComponent<Image>();
            Sprite box = null;
            foreach (var s in Resources.LoadAll<Sprite>("Art/UI/boxes"))
            {
                if (s.name == "dialogue_box")
                {
                    box = s;
                    break;
                }
            }
            if (box != null)
            {
                bg.sprite = box;
                bg.type = Image.Type.Sliced;
            }
            bg.color = PaperTint;
            bg.raycastTarget = false;

            var shadow = _panel.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.18f, 0.14f, 0.10f, 0.22f);
            shadow.effectDistance = new Vector2(3f, -4f);

            _group = _panel.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;

            var label = TmpUiHelper.CreateText("EchoLabel", _panel.transform, 17f, FontStyles.Bold, TextAlignmentOptions.TopLeft, LabelColor);
            var lrt = label.rectTransform;
            lrt.anchorMin = new Vector2(0f, 1f);
            lrt.anchorMax = new Vector2(1f, 1f);
            lrt.pivot = new Vector2(0f, 1f);
            lrt.anchoredPosition = new Vector2(22f, -14f);
            lrt.sizeDelta = new Vector2(-44f, 26f);
            label.text = "MEMORY ECHO";
            label.raycastTarget = false;

            _bodyText = TmpUiHelper.CreateText("EchoBody", _panel.transform, 21f, FontStyles.Normal, TextAlignmentOptions.TopLeft, InkDark);
            var brt = _bodyText.rectTransform;
            brt.anchorMin = new Vector2(0f, 0f);
            brt.anchorMax = new Vector2(1f, 1f);
            brt.offsetMin = new Vector2(22f, 14f);
            brt.offsetMax = new Vector2(-22f, -38f);
            _bodyText.textWrappingMode = TextWrappingModes.Normal;
            _bodyText.raycastTarget = false;

            _panel.SetActive(false);
        }

        public void Show(string message, float holdSeconds = 4.6f)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            StoryState.Instance.RecordMemoryEcho(message);

            _bodyText.text = message;
            _panel.SetActive(true);
            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(ShowRoutine(holdSeconds));
        }

        public void HideImmediate()
        {
            if (_routine != null)
            {
                StopCoroutine(_routine);
                _routine = null;
            }
            if (_group != null) _group.alpha = 0f;
            if (_panel != null) _panel.SetActive(false);
        }

        private IEnumerator ShowRoutine(float holdSeconds)
        {
            const float fadeIn = 0.28f;
            const float fadeOut = 0.55f;

            float t = 0f;
            while (t < fadeIn)
            {
                t += Time.unscaledDeltaTime;
                _group.alpha = Mathf.Clamp01(t / fadeIn);
                yield return null;
            }
            _group.alpha = 1f;

            yield return new WaitForSecondsRealtime(holdSeconds);

            t = 0f;
            while (t < fadeOut)
            {
                t += Time.unscaledDeltaTime;
                _group.alpha = 1f - Mathf.Clamp01(t / fadeOut);
                yield return null;
            }
            _group.alpha = 0f;
            _panel.SetActive(false);
            _routine = null;
        }
    }
}
