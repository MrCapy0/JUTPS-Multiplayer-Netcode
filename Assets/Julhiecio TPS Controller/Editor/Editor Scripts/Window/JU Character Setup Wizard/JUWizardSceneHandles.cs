#if UNITY_EDITOR

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace JUTPSEditor
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static partial class JUWizardSceneHandles
    {
        private const string ColoredShaderName = "Hidden/Internal-Colored";
        private const float PointPickSize = 0.1f;
        private const float MeshPickPercent = 0.6f;
        private const float HoverHighlight = 0.35f;

        public static readonly Color SelectedColor = new Color(1, 0.85f, 0.2f, 0.85f);
        private static readonly Color MeshWireframeColor = new Color(1, 1, 1, 0.12f);

        private static readonly int PointControlHint = "JUWizardPointHandle".GetHashCode();

        private static Material coloredMaterial;

        #region BUTTONS
        public static bool DrawPointButton(Pose worldPose, string label, Color color, bool isSelected, bool drawArrow)
        {
            float size = HandleUtility.GetHandleSize(worldPose.position) * PointPickSize;
            bool isClicked = ClickControl(worldPose.position, size, isSelected, out bool isHovered);

            Color pointColor = isSelected ? SelectedColor : color;
            if (isHovered) pointColor = Color.Lerp(pointColor, Color.white, HoverHighlight);

            if (Event.current.type == EventType.Repaint)
            {
                using (new Handles.DrawingScope(pointColor))
                {
                    Handles.SphereHandleCap(0, worldPose.position, worldPose.rotation, size, EventType.Repaint);
                    if (drawArrow) Handles.ArrowHandleCap(0, worldPose.position, worldPose.rotation, size * 4, EventType.Repaint);
                }
            }

            DrawLabel(worldPose.position, label);
            return isClicked;
        }

        public static bool DrawMeshButton(Mesh mesh, Matrix4x4 matrix, Vector3 labelPosition, string label, Color color, bool isSelected)
        {
            Vector3 pickCenter = matrix.MultiplyPoint3x4(mesh.bounds.center);
            float pickRadius = mesh.bounds.extents.magnitude * MeshPickPercent;

            bool isClicked = ClickControl(pickCenter, pickRadius, isSelected, out bool isHovered);
            Color meshColor = isSelected ? SelectedColor : color;

            DrawSolidMesh(mesh, matrix, isHovered ? Color.Lerp(meshColor, Color.white, HoverHighlight) : meshColor);
            DrawLabel(labelPosition, label);

            return isClicked;
        }

        public static void DrawLabel(Vector3 position, string label)
        {
            Handles.Label(position, "   " + label, EditorStyles.miniBoldLabel);
        }

        private static bool ClickControl(Vector3 pickCenter, float pickRadius, bool isSelected, out bool isHovered)
        {
            int controlID = GUIUtility.GetControlID(PointControlHint, FocusType.Passive);
            Event currentEvent = Event.current;

            isHovered = !isSelected && HandleUtility.nearestControl == controlID && GUIUtility.hotControl == 0;
            if (isSelected) return false;

            switch (currentEvent.GetTypeForControl(controlID))
            {
                case EventType.Layout:
                    HandleUtility.AddControl(controlID, HandleUtility.DistanceToCircle(pickCenter, pickRadius));
                    break;
                case EventType.MouseMove:
                    HandleUtility.Repaint();
                    break;
                case EventType.MouseDown:
                    if (HandleUtility.nearestControl == controlID && currentEvent.button == 0 && !currentEvent.alt)
                    {
                        GUIUtility.hotControl = controlID;
                        currentEvent.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == controlID && currentEvent.button == 0)
                    {
                        GUIUtility.hotControl = 0;
                        currentEvent.Use();
                        return HandleUtility.nearestControl == controlID;
                    }
                    break;
            }

            return false;
        }

        public static bool IsReleaseKeyPressed()
        {
            if (Event.current.type != EventType.KeyDown || Event.current.keyCode != KeyCode.Escape) return false;

            Event.current.Use();
            return true;
        }
        #endregion

        #region EDIT
        public static bool EditPose(ref Vector3 position, ref Quaternion rotation, bool canRotate)
        {
            EditorGUI.BeginChangeCheck();

            if (canRotate && Tools.current == Tool.Rotate)
            {
                rotation = Handles.RotationHandle(rotation, position);
            }
            else if (canRotate && Tools.current == Tool.Transform)
            {
                Handles.TransformHandle(ref position, ref rotation);
            }
            else
            {
                position = Handles.PositionHandle(position, Tools.pivotRotation == PivotRotation.Local ? rotation : Quaternion.identity);
            }

            return EditorGUI.EndChangeCheck();
        }
        #endregion

        #region MESHES
        public static void DrawSolidMesh(Mesh mesh, Matrix4x4 matrix, Color color)
        {
            if (mesh == null || Event.current.type != EventType.Repaint) return;

            DrawMesh(mesh, matrix, color, CompareFunction.LessEqual);

            GL.wireframe = true;
            DrawMesh(mesh, matrix, MeshWireframeColor, CompareFunction.Always);
            GL.wireframe = false;
        }

        public static void DrawGhostMesh(Mesh mesh, Matrix4x4 matrix, Color color)
        {
            if (mesh == null || Event.current.type != EventType.Repaint) return;

            DrawMesh(mesh, matrix, color, CompareFunction.Always);
        }

        public static void DrawPartGhost(Transform part, Matrix4x4 worldMatrix, Color color, ICollection<Transform> excludedParts = null)
        {
            if (part == null || Event.current.type != EventType.Repaint) return;

            foreach (Renderer partRenderer in part.GetComponentsInChildren<Renderer>(true))
            {
                if (IsInsideAny(partRenderer.transform, excludedParts)) continue;

                Mesh mesh = GetMesh(partRenderer);
                if (mesh != null) DrawMesh(mesh, worldMatrix * partRenderer.transform.localToWorldMatrix, color, CompareFunction.Always);
            }
        }

        public static Mesh GetMesh(Renderer meshRenderer)
        {
            if (meshRenderer is SkinnedMeshRenderer skinnedMeshRenderer) return skinnedMeshRenderer.sharedMesh;
            if (!(meshRenderer is MeshRenderer)) return null;

            MeshFilter meshFilter = meshRenderer.GetComponent<MeshFilter>();
            return meshFilter != null ? meshFilter.sharedMesh : null;
        }

        private static bool IsInsideAny(Transform target, ICollection<Transform> parts)
        {
            if (parts == null) return false;

            foreach (Transform part in parts)
            {
                if (part != null && target.IsChildOf(part)) return true;
            }

            return false;
        }

        private static void DrawMesh(Mesh mesh, Matrix4x4 matrix, Color color, CompareFunction depthTest)
        {
            Material material = GetColoredMaterial();
            if (material == null) return;

            material.SetColor("_Color", color);
            material.SetInt("_ZTest", (int)depthTest);
            material.SetPass(0);

            Graphics.DrawMeshNow(mesh, matrix);
        }

        private static Material GetColoredMaterial()
        {
            if (coloredMaterial != null) return coloredMaterial;

            Shader coloredShader = Shader.Find(ColoredShaderName);
            if (coloredShader == null) return null;

            coloredMaterial = new Material(coloredShader) { hideFlags = HideFlags.HideAndDontSave };
            coloredMaterial.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            coloredMaterial.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            coloredMaterial.SetInt("_Cull", (int)CullMode.Off);
            coloredMaterial.SetInt("_ZWrite", 0);

            return coloredMaterial;
        }
        #endregion
    }
}

#endif
