using EveryoneBelongsHere.Core;
using EveryoneBelongsHere.Story;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EveryoneBelongsHere.Classroom
{
    /// <summary>
    /// Clickable 2D classroom hotspot active during free-roam phases.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class ClassroomHotspot : MonoBehaviour
    {
        [SerializeField] private string hotspotId;
        [SerializeField] private string displayName;
        [SerializeField] private string sequenceId;

        private static readonly int HighlightProp = Shader.PropertyToID("_Highlight");

        private SpriteRenderer _renderer;
        private LineRenderer _colliderOutline;
        private MaterialPropertyBlock _mpb;
        private Color _baseColor = Color.white;
        private bool _hovered;
        private float _idlePulse;

        public string HotspotId => hotspotId;
        public string DisplayName => displayName;
        public string SequenceId => sequenceId;

        private void Awake()
        {
            _renderer = GetComponent<SpriteRenderer>();
            if (_renderer != null)
                _baseColor = _renderer.color;
        }

        public void Configure(string id, string label, string targetSequence)
        {
            hotspotId = id;
            displayName = label;
            sequenceId = targetSequence;
            _renderer = GetComponent<SpriteRenderer>();
            if (_renderer != null)
                _baseColor = _renderer.color;
        }

        public void SetHovered(bool hovered)
        {
            if (_hovered == hovered) return;
            _hovered = hovered;
            ApplyVisualState();
        }

        public void SetIdleHintPulse(float intensity01)
        {
            float clamped = Mathf.Clamp01(intensity01);
            if (Mathf.Approximately(_idlePulse, clamped)) return;
            _idlePulse = clamped;
            ApplyVisualState();
        }

        private void ApplyVisualState()
        {
            bool showOutline = _hovered && _renderer == null || _idlePulse > 0.01f;
            if (showOutline)
            {
                EnsureColliderOutline();
                if (_colliderOutline != null)
                {
                    float alpha = _hovered ? 0.92f : (0.92f * _idlePulse);
                    var col = new Color(1f, 0.90f, 0.50f, alpha);
                    _colliderOutline.startColor = col;
                    _colliderOutline.endColor = col;
                    _colliderOutline.widthMultiplier = _hovered ? 0.035f : Mathf.Lerp(0.030f, 0.050f, _idlePulse);
                    _colliderOutline.enabled = true;
                }
            }
            else if (_colliderOutline != null)
            {
                _colliderOutline.enabled = false;
            }

            if (_renderer == null) return;

            float boost = _hovered ? 1f : Mathf.Lerp(0f, 0.85f, _idlePulse);
            if (_renderer.sharedMaterial != null && _renderer.sharedMaterial.HasProperty(HighlightProp))
            {
                _mpb ??= new MaterialPropertyBlock();
                _renderer.GetPropertyBlock(_mpb);
                _mpb.SetFloat(HighlightProp, boost);
                _renderer.SetPropertyBlock(_mpb);
            }
            else
            {
                float add = 0.22f * boost;
                _renderer.color = new Color(
                    Mathf.Min(1f, _baseColor.r + add),
                    Mathf.Min(1f, _baseColor.g + add * 0.92f),
                    Mathf.Min(1f, _baseColor.b + add * 0.65f),
                    _baseColor.a);
            }
        }

        private void EnsureColliderOutline()
        {
            if (_colliderOutline != null) return;

            Vector3[] pts = null;
            if (TryGetComponent<BoxCollider2D>(out var box))
            {
                Vector2 c = box.offset;
                Vector2 h = box.size * 0.5f;
                pts = new[]
                {
                    new Vector3(c.x - h.x, c.y - h.y, 0f),
                    new Vector3(c.x - h.x, c.y + h.y, 0f),
                    new Vector3(c.x + h.x, c.y + h.y, 0f),
                    new Vector3(c.x + h.x, c.y - h.y, 0f)
                };
            }
            else if (TryGetComponent<PolygonCollider2D>(out var poly) && poly.pathCount > 0)
            {
                Vector2[] p2 = poly.GetPath(0);
                pts = new Vector3[p2.Length];
                for (int i = 0; i < p2.Length; i++)
                    pts[i] = new Vector3(p2[i].x + poly.offset.x, p2[i].y + poly.offset.y, 0f);
            }

            if (pts == null || pts.Length < 3) return;

            _colliderOutline = gameObject.AddComponent<LineRenderer>();
            _colliderOutline.useWorldSpace = false;
            _colliderOutline.loop = true;
            _colliderOutline.positionCount = pts.Length;
            _colliderOutline.SetPositions(pts);
            _colliderOutline.widthMultiplier = 0.035f;
            _colliderOutline.sortingOrder = 200;
            Shader outlineShader = Shader.Find("Sprites/Default")
                ?? Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (outlineShader != null)
                _colliderOutline.sharedMaterial = new Material(outlineShader);
            var col = new Color(1f, 0.90f, 0.58f, 0.9f);
            _colliderOutline.startColor = col;
            _colliderOutline.endColor = col;
            _colliderOutline.enabled = false;
        }

        public void Interact()
        {
            string target = ResolveSequenceForCurrentScene();
            if (string.IsNullOrEmpty(target)) return;
            StorySequenceRunner.Instance.PlaySequence(target);
        }

        private string ResolveSequenceForCurrentScene()
        {
            string scene = StoryState.Instance.currentScene;
            if (scene == "chapter_2" && !string.IsNullOrEmpty(hotspotId))
            {
                string c2Key = $"c2_{hotspotId}";
                if (Resources.Load<TextAsset>($"Story/{c2Key}") != null)
                    return c2Key;
            }
            else if (scene == "chapter_5" && !string.IsNullOrEmpty(hotspotId))
            {
                string c5Key = $"c5_{hotspotId}";
                if (Resources.Load<TextAsset>($"Story/{c5Key}") != null)
                    return c5Key;
            }
            return sequenceId;
        }
    }
}
