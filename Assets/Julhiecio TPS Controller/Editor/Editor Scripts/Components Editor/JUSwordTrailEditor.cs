#if UNITY_EDITOR

using UnityEngine;
using UnityEditor;
using JUTPS.FX;
using JUTPSEditor;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(JUSwordTrail))]
    public class JUSwordTrailEditor : Editor
    {
        private enum BladePoint { None, Start, End }

        private readonly Color StartPointColor = new Color(0.3f, 0.8f, 1f);
        private readonly Color EndPointColor = new Color(1f, 0.6f, 0.2f);

        private JUSwordTrail SwordTrail;
        private BladePoint SelectedPoint;

        private void OnEnable()
        {
            SwordTrail = (JUSwordTrail)target;
        }

        private void OnDisable()
        {
            Tools.hidden = false;
        }

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            CustomEditorUtilities.JUTPSTitle("Sword Trail");
            EditorGUILayout.LabelField("Click the Start or End point in the Scene view to move it.", EditorStyles.miniLabel);
            EditorGUILayout.Space();

            DrawPropertiesExcluding(serializedObject, "m_Script");

            serializedObject.ApplyModifiedProperties();
        }

        private void OnSceneGUI()
        {
            DrawPointHandle(BladePoint.Start);
            DrawPointHandle(BladePoint.End);

            Tools.hidden = SelectedPoint != BladePoint.None;
        }

        #region HANDLES
        private void DrawPointHandle(BladePoint bladePoint)
        {
            bool isStartPoint = bladePoint == BladePoint.Start;
            Vector3 worldPoint = isStartPoint ? SwordTrail.WorldStartPoint : SwordTrail.WorldEndPoint;
            float handleSize = HandleUtility.GetHandleSize(worldPoint) * 0.08f;

            Handles.color = isStartPoint ? StartPointColor : EndPointColor;
            Handles.Label(worldPoint, isStartPoint ? "   Start" : "   End");

            if (Handles.Button(worldPoint, Quaternion.identity, handleSize, handleSize * 1.5f, Handles.SphereHandleCap))
            {
                SelectedPoint = SelectedPoint == bladePoint ? BladePoint.None : bladePoint;
            }

            if (SelectedPoint != bladePoint) return;

            Quaternion handleRotation = Tools.pivotRotation == PivotRotation.Local ? SwordTrail.transform.rotation : Quaternion.identity;

            EditorGUI.BeginChangeCheck();
            Vector3 movedWorldPoint = Handles.PositionHandle(worldPoint, handleRotation);
            if (!EditorGUI.EndChangeCheck()) return;

            Undo.RecordObject(SwordTrail, "Move Sword Trail Point");

            Vector3 localPoint = SwordTrail.transform.InverseTransformPoint(movedWorldPoint);
            if (isStartPoint)
            {
                SwordTrail.LocalStartPoint = localPoint;
            }
            else
            {
                SwordTrail.LocalEndPoint = localPoint;
            }

            PrefabUtility.RecordPrefabInstancePropertyModifications(SwordTrail);
        }
        #endregion
    }
}

#endif
