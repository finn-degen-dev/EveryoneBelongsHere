using System.Collections.Generic;
using UnityEngine;

namespace EveryoneBelongsHere.Lighting
{
    /// <summary>
    /// Freeform 2D light mesh with mitered per-edge falloff runoff and optional
    /// linear intensity gradient across the shape.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class PerEdgeFreeformLight2D : MonoBehaviour
    {
        [SerializeField] private Color lightColor = new Color(1f, 0.91f, 0.70f, 0.35f);
        [SerializeField, Range(0f, 3f)] private float intensity = 1f;
        [SerializeField] private int sortingOrder = 20;

        [Header("Linear Gradient (Optional)")]
        [SerializeField] private bool useLinearGradient;
        [SerializeField] private Vector2 gradientStart = new Vector2(0f, 0.1f);
        [SerializeField] private Vector2 gradientEnd = new Vector2(2.4f, -2.45f);
        [SerializeField, Range(0f, 1f)] private float gradientStartFactor = 1f;
        [SerializeField, Range(0f, 1f)] private float gradientEndFactor = 0f;

        [Header("Polygon & Per-Edge Falloff")]
        [SerializeField] private List<Vector2> points = new List<Vector2>
        {
            new Vector2(-0.22f,  0.18f),
            new Vector2( 1.95f, -2.75f),
            new Vector2( 2.85f, -2.15f),
            new Vector2( 0.22f, -0.18f)
        };
        [SerializeField] private List<float> edgeFalloffs = new List<float> { 0.45f, 1.15f, 0.45f, 0.05f };

        private Mesh _mesh;
        private Material _material;

        public Color LightColor { get => lightColor; set { lightColor = value; RebuildMesh(); } }
        public float Intensity { get => intensity; set { intensity = Mathf.Max(0f, value); RebuildMesh(); } }
        public int SortingOrder { get => sortingOrder; set { sortingOrder = value; ApplyRendererSettings(); } }
        public bool UseLinearGradient { get => useLinearGradient; set { useLinearGradient = value; RebuildMesh(); } }
        public Vector2 GradientStart { get => gradientStart; set { gradientStart = value; RebuildMesh(); } }
        public Vector2 GradientEnd { get => gradientEnd; set { gradientEnd = value; RebuildMesh(); } }
        public List<Vector2> Points => points;
        public List<float> EdgeFalloffs => edgeFalloffs;

        private void OnEnable()
        {
            EnsureListsSynced();
            ApplyRendererSettings();
            RebuildMesh();
        }

        private void OnValidate()
        {
            EnsureListsSynced();
            ApplyRendererSettings();
            RebuildMesh();
        }

        private void OnDestroy()
        {
            if (_mesh != null)
            {
                if (Application.isPlaying) Destroy(_mesh);
                else DestroyImmediate(_mesh);
            }
            if (_material != null)
            {
                if (Application.isPlaying) Destroy(_material);
                else DestroyImmediate(_material);
            }
        }

        public void EnsureListsSynced()
        {
            if (points == null) points = new List<Vector2>();
            if (points.Count < 3)
            {
                points = new List<Vector2>
                {
                    new Vector2(-0.5f,  0.5f),
                    new Vector2(-0.5f, -0.5f),
                    new Vector2( 0.5f, -0.5f),
                    new Vector2( 0.5f,  0.5f)
                };
            }

            if (edgeFalloffs == null) edgeFalloffs = new List<float>();
            while (edgeFalloffs.Count < points.Count) edgeFalloffs.Add(0.5f);
            while (edgeFalloffs.Count > points.Count) edgeFalloffs.RemoveAt(edgeFalloffs.Count - 1);
        }

        public Vector2 GetEdgeOutwardNormal(int edgeIndex)
        {
            int n = points.Count;
            Vector2 a = points[edgeIndex];
            Vector2 b = points[(edgeIndex + 1) % n];
            Vector2 edge = b - a;
            if (edge.sqrMagnitude < 1e-6f) return Vector2.up;

            float area = SignedArea();
            Vector2 perp = area >= 0f
                ? new Vector2(edge.y, -edge.x)
                : new Vector2(-edge.y, edge.x);
            return perp.normalized;
        }

        /// <summary>
        /// Computes the mitered outer corner for vertex i by intersecting the offset lines
        /// of edge (i-1) and edge (i), so neighboring edges expand continuously into each other.
        /// </summary>
        public Vector2 GetOuterCorner(int vertexIndex)
        {
            int n = points.Count;
            int prev = (vertexIndex - 1 + n) % n;

            Vector2 pPrevA = points[prev];
            Vector2 pCurr = points[vertexIndex];
            Vector2 pNextB = points[(vertexIndex + 1) % n];

            float fPrev = Mathf.Max(0f, edgeFalloffs[prev]);
            float fCurr = Mathf.Max(0f, edgeFalloffs[vertexIndex]);

            Vector2 nPrev = GetEdgeOutwardNormal(prev);
            Vector2 nCurr = GetEdgeOutwardNormal(vertexIndex);

            Vector2 oPrev = pCurr + nPrev * fPrev;
            Vector2 oCurr = pCurr + nCurr * fCurr;

            Vector2 dPrev = (pCurr - pPrevA).normalized;
            Vector2 dCurr = (pNextB - pCurr).normalized;

            if (TryIntersectLines(oPrev, dPrev, oCurr, dCurr, out Vector2 hit))
            {
                float maxDist = Mathf.Max(fPrev, fCurr) * 4f + 0.5f;
                if ((hit - pCurr).magnitude <= maxDist)
                    return hit;
            }

            // Parallel or nearly collinear fallback
            return (oPrev + oCurr) * 0.5f;
        }

        public void RebuildMesh()
        {
            EnsureListsSynced();
            var mf = GetComponent<MeshFilter>();
            if (_mesh == null)
            {
                _mesh = new Mesh { name = "PerEdgeFreeformLight2D_Mesh" };
                _mesh.MarkDynamic();
            }
            mf.sharedMesh = _mesh;

            int n = points.Count;
            var verts = new List<Vector3>(n * 2 + 1);
            var colors = new List<Color>(n * 2 + 1);
            var tris = new List<int>(n * 9);

            // Center vertex for inner polygon fan
            Vector2 centroid = Vector2.zero;
            for (int i = 0; i < n; i++) centroid += points[i];
            centroid /= n;

            verts.Add(centroid);
            colors.Add(EvaluateColorAt(centroid, 1f));

            // Inner ring (1..n)
            for (int i = 0; i < n; i++)
            {
                verts.Add(points[i]);
                colors.Add(EvaluateColorAt(points[i], 1f));
            }

            // Outer mitered ring (n+1 .. 2n)
            for (int i = 0; i < n; i++)
            {
                Vector2 outerPt = GetOuterCorner(i);
                verts.Add(outerPt);
                colors.Add(EvaluateColorAt(outerPt, 0f));
            }

            bool ccw = SignedArea() >= 0f;

            // Inner polygon triangles
            for (int i = 0; i < n; i++)
            {
                int v1 = 1 + i;
                int v2 = 1 + ((i + 1) % n);
                if (ccw) { tris.Add(0); tris.Add(v1); tris.Add(v2); }
                else { tris.Add(0); tris.Add(v2); tris.Add(v1); }
            }

            // Mitered outer falloff ring quads
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                float f = Mathf.Max(0f, edgeFalloffs[i]);
                float fPrev = Mathf.Max(0f, edgeFalloffs[(i - 1 + n) % n]);
                float fNext = Mathf.Max(0f, edgeFalloffs[next]);
                if (f <= 0.001f && fPrev <= 0.001f && fNext <= 0.001f) continue;

                int inA = 1 + i;
                int inB = 1 + next;
                int outA = 1 + n + i;
                int outB = 1 + n + next;

                if (ccw)
                {
                    tris.Add(inA); tris.Add(outA); tris.Add(outB);
                    tris.Add(inA); tris.Add(outB); tris.Add(inB);
                }
                else
                {
                    tris.Add(inA); tris.Add(outB); tris.Add(outA);
                    tris.Add(inA); tris.Add(inB); tris.Add(outB);
                }
            }

            _mesh.Clear();
            _mesh.SetVertices(verts);
            _mesh.SetColors(colors);
            _mesh.SetTriangles(tris, 0);
            _mesh.RecalculateBounds();
        }

        private Color EvaluateColorAt(Vector2 localPos, float falloffMask)
        {
            float grad = 1f;
            if (useLinearGradient)
            {
                Vector2 dir = gradientEnd - gradientStart;
                float lenSq = dir.sqrMagnitude;
                float t = lenSq > 1e-6f ? Mathf.Clamp01(Vector2.Dot(localPos - gradientStart, dir) / lenSq) : 0f;
                grad = Mathf.Lerp(gradientStartFactor, gradientEndFactor, t);
            }
            float a = Mathf.Clamp01(lightColor.a * intensity * falloffMask * grad);
            return new Color(lightColor.r, lightColor.g, lightColor.b, a);
        }

        private static bool TryIntersectLines(Vector2 p1, Vector2 d1, Vector2 p2, Vector2 d2, out Vector2 intersection)
        {
            float cross = d1.x * d2.y - d1.y * d2.x;
            if (Mathf.Abs(cross) < 1e-4f)
            {
                intersection = default;
                return false;
            }
            Vector2 diff = p2 - p1;
            float t = (diff.x * d2.y - diff.y * d2.x) / cross;
            intersection = p1 + d1 * t;
            return true;
        }

        private float SignedArea()
        {
            float sum = 0f;
            int n = points.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = points[i];
                Vector2 b = points[(i + 1) % n];
                sum += a.x * b.y - b.x * a.y;
            }
            return sum * 0.5f;
        }

        private void ApplyRendererSettings()
        {
            var mr = GetComponent<MeshRenderer>();
            mr.sortingOrder = sortingOrder;
            if (_material == null)
            {
                Shader shader = Shader.Find("EveryoneBelongsHere/PerEdgeFreeformLight2D");
                if (shader != null)
                    _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            if (_material != null && mr.sharedMaterial != _material)
                mr.sharedMaterial = _material;
        }
    }
}
