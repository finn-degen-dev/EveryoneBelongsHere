using TMPro;
using UnityEngine;

namespace EveryoneBelongsHere.Core
{
    /// <summary>
    /// Shared TextMeshPro helper using PatrickHand-Regular SDF with per-glyph CJK fallback (LXGWWenKai-Regular SDF).
    /// </summary>
    public static class TmpUiHelper
    {
        private static TMP_FontAsset _handFont;
        private static TMP_FontAsset _introFont;

        public static TMP_FontAsset HandFont
        {
            get
            {
                if (_handFont == null)
                    _handFont = Resources.Load<TMP_FontAsset>("Fonts/PatrickHand-Regular SDF");
                return _handFont;
            }
        }

        public static TMP_FontAsset IntroFont
        {
            get
            {
                if (_introFont == null)
                    _introFont = Resources.Load<TMP_FontAsset>("Fonts/CormorantGaramond-SemiBold SDF");
                return _introFont != null ? _introFont : HandFont;
            }
        }

        public static TextMeshProUGUI CreateText(
            string name,
            Transform parent,
            float size,
            FontStyles style,
            TextAlignmentOptions align,
            Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var txt = go.AddComponent<TextMeshProUGUI>();
            if (HandFont != null)
                txt.font = HandFont;
            txt.fontSize = size;
            txt.fontStyle = style;
            txt.alignment = align;
            txt.color = color;
            txt.textWrappingMode = TextWrappingModes.Normal;
            txt.overflowMode = TextOverflowModes.Overflow;
            return txt;
        }

        public static TextMeshProUGUI CreateText(
            string name,
            Transform parent,
            float size,
            FontStyle style,
            TextAnchor align,
            Color color)
        {
            FontStyles tmpStyle = style switch
            {
                FontStyle.Bold => FontStyles.Bold,
                FontStyle.Italic => FontStyles.Italic,
                FontStyle.BoldAndItalic => FontStyles.Bold | FontStyles.Italic,
                _ => FontStyles.Normal
            };
            TextAlignmentOptions tmpAlign = align switch
            {
                TextAnchor.UpperLeft => TextAlignmentOptions.TopLeft,
                TextAnchor.UpperCenter => TextAlignmentOptions.Top,
                TextAnchor.UpperRight => TextAlignmentOptions.TopRight,
                TextAnchor.MiddleLeft => TextAlignmentOptions.Left,
                TextAnchor.MiddleCenter => TextAlignmentOptions.Center,
                TextAnchor.MiddleRight => TextAlignmentOptions.Right,
                TextAnchor.LowerLeft => TextAlignmentOptions.BottomLeft,
                TextAnchor.LowerCenter => TextAlignmentOptions.Bottom,
                TextAnchor.LowerRight => TextAlignmentOptions.BottomRight,
                _ => TextAlignmentOptions.Center
            };
            return CreateText(name, parent, size, tmpStyle, tmpAlign, color);
        }
    }
}
