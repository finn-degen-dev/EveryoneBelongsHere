using EveryoneBelongsHere.Audio;
using UnityEngine;

namespace EveryoneBelongsHere.Classroom
{
    /// <summary>
    /// Reveals Yūma's chalk name (藤原悠真) character-by-character and stroke-by-stroke
    /// along the isometric chalkboard's -31.1° slant using a writable runtime Sprite texture,
    /// preserving the Sprite-Lit-Default classroom lighting material.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class ChalkboardWriteAnimator : MonoBehaviour
    {
        private const int CharCount = 4;
        // Isometric chalkboard slope in Unity bottom-up UV space (dy/dx = -0.603 -> down = -(y + 0.603 * x))
        private const float IsometricSlope = 0.603f;

        [SerializeField] private float charWriteDuration = 0.42f;
        [SerializeField] private float charPauseDuration = 0.13f;
        [SerializeField] private float strokeSoftness = 0.055f;
        [SerializeField] private bool playChalkAudio = true;

        private SpriteRenderer _sr;
        private Texture2D _runtimeTex;
        private Sprite _runtimeSprite;
        private Color32[] _srcPixels;
        private Color32[] _workPixels;
        private float[] _revealTimes;
        private int _width;
        private int _height;
        private bool _initialized;

        private bool _isWriting;
        private float _elapsed;
        private int _lastChalkChar = -1;

        public float TotalDuration => CharCount * charWriteDuration + (CharCount - 1) * charPauseDuration;
        public bool IsWriting => _isWriting;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnDestroy()
        {
            if (_runtimeSprite != null)
            {
                if (Application.isPlaying) Destroy(_runtimeSprite);
                else DestroyImmediate(_runtimeSprite);
            }
            if (_runtimeTex != null)
            {
                if (Application.isPlaying) Destroy(_runtimeTex);
                else DestroyImmediate(_runtimeTex);
            }
        }

        public void EnsureInitialized()
        {
            if (_initialized) return;

            _sr = GetComponent<SpriteRenderer>();
            if (_sr == null || _sr.sprite == null || _sr.sprite.texture == null)
                return;

            Sprite orig = _sr.sprite;
            Texture2D srcTex = orig.texture;
            _width = srcTex.width;
            _height = srcTex.height;

            _srcPixels = srcTex.GetPixels32();
            _workPixels = new Color32[_srcPixels.Length];
            _revealTimes = new float[_srcPixels.Length];

            // Partition into the 4 measured character X bands: 藤 (<35), 原 (35..65), 悠 (66..99), 真 (>=100)
            float[] minX = { float.MaxValue, float.MaxValue, float.MaxValue, float.MaxValue };
            float[] maxX = { float.MinValue, float.MinValue, float.MinValue, float.MinValue };
            float[] minD = { float.MaxValue, float.MaxValue, float.MaxValue, float.MaxValue };
            float[] maxD = { float.MinValue, float.MinValue, float.MinValue, float.MinValue };

            for (int y = 0; y < _height; y++)
            {
                for (int x = 0; x < _width; x++)
                {
                    int idx = y * _width + x;
                    if (_srcPixels[idx].a < 12) continue;
                    int c = CharBandForX(x);
                    float down = -(y + IsometricSlope * x);
                    if (x < minX[c]) minX[c] = x;
                    if (x > maxX[c]) maxX[c] = x;
                    if (down < minD[c]) minD[c] = down;
                    if (down > maxD[c]) maxD[c] = down;
                }
            }

            float stride = charWriteDuration + charPauseDuration;
            for (int y = 0; y < _height; y++)
            {
                for (int x = 0; x < _width; x++)
                {
                    int idx = y * _width + x;
                    int c = CharBandForX(x);
                    float down = -(y + IsometricSlope * x);

                    float spanX = Mathf.Max(1f, maxX[c] - minX[c]);
                    float spanD = Mathf.Max(1f, maxD[c] - minD[c]);
                    float nx = Mathf.Clamp01((x - minX[c]) / spanX);
                    float nd = Mathf.Clamp01((down - minD[c]) / spanD);

                    // Subtle deterministic chalk-grain jitter
                    float hash = Mathf.Sin(x * 12.9898f + y * 78.233f) * 43758.5453f;
                    float jitter = (hash - Mathf.Floor(hash) - 0.5f) * 0.06f;

                    float localP = Mathf.Clamp01(0.65f * nd + 0.35f * nx + jitter);
                    _revealTimes[idx] = c * stride + localP * charWriteDuration;
                }
            }

            _runtimeTex = new Texture2D(_width, _height, TextureFormat.RGBA32, mipChain: false)
            {
                name = "ChalkboardYumaName_Runtime",
                filterMode = srcTex.filterMode,
                wrapMode = TextureWrapMode.Clamp
            };
            Vector2 normPivot = new Vector2(orig.pivot.x / orig.rect.width, orig.pivot.y / orig.rect.height);
            _runtimeSprite = Sprite.Create(
                _runtimeTex,
                new Rect(0f, 0f, _width, _height),
                normPivot,
                orig.pixelsPerUnit,
                0,
                SpriteMeshType.FullRect);
            _runtimeSprite.name = orig.name + "_Runtime";
            _sr.sprite = _runtimeSprite;

            _initialized = true;
            ApplyFrame(0f);
        }

        private static int CharBandForX(int x)
        {
            if (x < 35) return 0;
            if (x < 66) return 1;
            if (x < 100) return 2;
            return 3;
        }

        public void PlayWriteAnimation()
        {
            EnsureInitialized();
            if (!_initialized) return;

            _elapsed = 0f;
            _lastChalkChar = -1;
            _isWriting = true;
            ApplyFrame(0f);
        }

        public void ShowInstant()
        {
            EnsureInitialized();
            if (!_initialized) return;

            _elapsed = TotalDuration + strokeSoftness;
            _isWriting = false;
            ApplyFrame(_elapsed);
        }

        public void SetProgress(float normalized01)
        {
            EnsureInitialized();
            if (!_initialized) return;

            _elapsed = Mathf.Clamp01(normalized01) * TotalDuration;
            _isWriting = false;
            ApplyFrame(_elapsed);
        }

        private void Update()
        {
            if (!_isWriting || !_initialized) return;

            _elapsed += Time.deltaTime;

            if (playChalkAudio)
            {
                float stride = charWriteDuration + charPauseDuration;
                int charIdx = Mathf.FloorToInt(_elapsed / Mathf.Max(0.01f, stride));
                if (charIdx >= 0 && charIdx < CharCount && charIdx != _lastChalkChar)
                {
                    _lastChalkChar = charIdx;
                    AudioManager.Instance.PlaySfx("chalk_write", 0.22f);
                }
            }

            ApplyFrame(_elapsed);

            if (_elapsed >= TotalDuration + strokeSoftness)
                _isWriting = false;
        }

        private void ApplyFrame(float t)
        {
            float invSoft = strokeSoftness > 0.0001f ? 1f / strokeSoftness : 10000f;
            for (int i = 0; i < _srcPixels.Length; i++)
            {
                Color32 c = _srcPixels[i];
                if (c.a == 0)
                {
                    _workPixels[i] = c;
                    continue;
                }

                float k = Mathf.Clamp01((t - _revealTimes[i]) * invSoft);
                if (k <= 0f)
                {
                    _workPixels[i] = new Color32(c.r, c.g, c.b, 0);
                }
                else if (k >= 1f)
                {
                    _workPixels[i] = c;
                }
                else
                {
                    float s = k * k * (3f - 2f * k);
                    _workPixels[i] = new Color32(c.r, c.g, c.b, (byte)Mathf.RoundToInt(c.a * s));
                }
            }

            _runtimeTex.SetPixels32(_workPixels);
            _runtimeTex.Apply(updateMipmaps: false);
        }
    }
}
