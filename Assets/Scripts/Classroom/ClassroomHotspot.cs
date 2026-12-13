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

            if (_renderer == null)
            {
                EnsureColliderOutline();
                if (_colliderOutline != null)
                    _colliderOutline.enabled = hovered;
                return;
            }

            if (_renderer.sharedMaterial != null && _renderer.sharedMaterial.HasProperty(HighlightProp))
            {
                _mpb ??= new MaterialPropertyBlock();
                _renderer.GetPropertyBlock(_mpb);
                _mpb.SetFloat(HighlightProp, hovered ? 1f : 0f);
                _renderer.SetPropertyBlock(_mpb);
            }
            else
            {
                _renderer.color = hovered
                    ? new Color(Mathf.Min(1f, _baseColor.r + 0.18f), Mathf.Min(1f, _baseColor.g + 0.18f), Mathf.Min(1f, _baseColor.b + 0.18f), _baseColor.a)
                    : _baseColor;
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
            _colliderOutline.sortingOrder = 25;
            _colliderOutline.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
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
            return sequenceId;
        }
    }

    /// <summary>
    /// Polls mouse hover/click on ClassroomHotspots only while free-roam is active.
    /// </summary>
    public sealed class ClassroomFreeRoamController : MonoBehaviour
    {
        private bool _freeRoamActive;
        private ClassroomHotspot _currentHover;

        public bool IsFreeRoamActive => _freeRoamActive;

        public void SetFreeRoamActive(bool active)
        {
            _freeRoamActive = active;
            if (!active && _currentHover != null)
            {
                _currentHover.SetHovered(false);
                _currentHover = null;
            }
        }

        private void Update()
        {
            if (!_freeRoamActive || StorySequenceRunner.Instance.IsPlaying)
                return;

            var mouse = Mouse.current;
            Camera cam = Camera.main;
            if (mouse == null || cam == null) return;

            Vector2 screenPos = mouse.position.ReadValue();
            Vector3 worldPos = cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, -cam.transform.position.z));
            Collider2D hit = Physics2D.OverlapPoint(new Vector2(worldPos.x, worldPos.y));

            ClassroomHotspot hotspot = hit != null ? hit.GetComponent<ClassroomHotspot>() : null;
            if (hotspot != _currentHover)
            {
                if (_currentHover != null) _currentHover.SetHovered(false);
                _currentHover = hotspot;
                if (_currentHover != null) _currentHover.SetHovered(true);
            }

            if (mouse.leftButton.wasPressedThisFrame && _currentHover != null)
            {
                var target = _currentHover;
                _currentHover.SetHovered(false);
                _currentHover = null;
                _freeRoamActive = false;
                target.Interact();
            }
        }
    }
}
