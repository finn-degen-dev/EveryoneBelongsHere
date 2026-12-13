using EveryoneBelongsHere.Lighting;
using UnityEditor;
using UnityEngine;

namespace EveryoneBelongsHere.Editor
{
    [CustomEditor(typeof(PerEdgeFreeformLight2D))]
    public sealed class PerEdgeFreeformLight2DEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var light = (PerEdgeFreeformLight2D)target;
            EditorGUI.BeginChangeCheck();
            base.OnInspectorGUI();
            if (EditorGUI.EndChangeCheck())
                light.RebuildMesh();

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "Scene View:\n• Yellow squares: reshape vertices\n• Cyan spheres: per-edge falloff\n• Green/Magenta diamonds (when Linear Gradient is checked): gradient direction",
                MessageType.Info);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("+ Add Edge Point"))
                {
                    Undo.RecordObject(light, "Add Light Point");
                    light.EnsureListsSynced();
                    int n = light.Points.Count;
                    Vector2 mid = (light.Points[n - 1] + light.Points[0]) * 0.5f;
                    light.Points.Add(mid);
                    light.EdgeFalloffs.Add(light.EdgeFalloffs[n - 1]);
                    light.RebuildMesh();
                }

                GUI.enabled = light.Points.Count > 3;
                if (GUILayout.Button("- Remove Last Point"))
                {
                    Undo.RecordObject(light, "Remove Light Point");
                    light.Points.RemoveAt(light.Points.Count - 1);
                    light.EdgeFalloffs.RemoveAt(light.EdgeFalloffs.Count - 1);
                    light.RebuildMesh();
                }
                GUI.enabled = true;
            }
        }

        private void OnSceneGUI()
        {
            var light = (PerEdgeFreeformLight2D)target;
            light.EnsureListsSynced();
            Transform tf = light.transform;
            int n = light.Points.Count;

            // Inner polygon outline
            Handles.color = new Color(1f, 0.92f, 0.45f, 0.9f);
            for (int i = 0; i < n; i++)
            {
                Handles.DrawLine(tf.TransformPoint(light.Points[i]), tf.TransformPoint(light.Points[(i + 1) % n]));
            }

            // Mitered outer falloff outline
            Handles.color = new Color(0.35f, 0.90f, 1f, 0.65f);
            for (int i = 0; i < n; i++)
            {
                Vector3 oa = tf.TransformPoint(light.GetOuterCorner(i));
                Vector3 ob = tf.TransformPoint(light.GetOuterCorner((i + 1) % n));
                Handles.DrawDottedLine(oa, ob, 3f);
            }

            // 1. Vertex position handles
            for (int i = 0; i < n; i++)
            {
                Vector3 worldPt = tf.TransformPoint(light.Points[i]);
                float size = HandleUtility.GetHandleSize(worldPt) * 0.08f;

                Handles.color = new Color(1f, 0.92f, 0.45f, 1f);
                EditorGUI.BeginChangeCheck();
                var fmh = Handles.FreeMoveHandle(worldPt, size, Vector3.zero, Handles.RectangleHandleCap);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(light, "Move Freeform Light Vertex");
                    Vector3 local = tf.InverseTransformPoint(fmh);
                    light.Points[i] = new Vector2(local.x, local.y);
                    light.RebuildMesh();
                }
            }

            // 2. Per-edge falloff handles
            for (int i = 0; i < n; i++)
            {
                Vector2 a = light.Points[i];
                Vector2 b = light.Points[(i + 1) % n];
                Vector2 midLocal = (a + b) * 0.5f;
                Vector2 normalLocal = light.GetEdgeOutwardNormal(i);
                float falloff = Mathf.Max(0f, light.EdgeFalloffs[i]);

                Vector3 midWorld = tf.TransformPoint(midLocal);
                Vector3 falloffWorld = tf.TransformPoint(midLocal + normalLocal * falloff);
                float size = HandleUtility.GetHandleSize(falloffWorld) * 0.09f;

                Handles.color = new Color(0.35f, 0.90f, 1f, 0.85f);
                Handles.DrawDottedLine(midWorld, falloffWorld, 3f);

                EditorGUI.BeginChangeCheck();
                var draggedWorld = Handles.FreeMoveHandle(falloffWorld, size, Vector3.zero, Handles.SphereHandleCap);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(light, "Adjust Edge Falloff");
                    Vector3 draggedLocal = tf.InverseTransformPoint(draggedWorld);
                    float projected = Vector2.Dot(new Vector2(draggedLocal.x, draggedLocal.y) - midLocal, normalLocal);
                    light.EdgeFalloffs[i] = Mathf.Max(0f, projected);
                    light.RebuildMesh();
                }
            }

            // 3. Linear gradient handles (if enabled)
            if (light.UseLinearGradient)
            {
                Vector3 gStartW = tf.TransformPoint(light.GradientStart);
                Vector3 gEndW = tf.TransformPoint(light.GradientEnd);
                Handles.color = Color.white;
                Handles.DrawLine(gStartW, gEndW);

                Handles.color = new Color(0.4f, 1f, 0.5f, 1f);
                EditorGUI.BeginChangeCheck();
                var newStartW = Handles.FreeMoveHandle(gStartW, HandleUtility.GetHandleSize(gStartW) * 0.1f, Vector3.zero, Handles.DotHandleCap);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(light, "Move Gradient Start");
                    Vector3 l = tf.InverseTransformPoint(newStartW);
                    light.GradientStart = new Vector2(l.x, l.y);
                    light.RebuildMesh();
                }

                Handles.color = new Color(1f, 0.45f, 0.85f, 1f);
                EditorGUI.BeginChangeCheck();
                var newEndW = Handles.FreeMoveHandle(gEndW, HandleUtility.GetHandleSize(gEndW) * 0.1f, Vector3.zero, Handles.DotHandleCap);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(light, "Move Gradient End");
                    Vector3 l = tf.InverseTransformPoint(newEndW);
                    light.GradientEnd = new Vector2(l.x, l.y);
                    light.RebuildMesh();
                }
            }
        }
    }
}
