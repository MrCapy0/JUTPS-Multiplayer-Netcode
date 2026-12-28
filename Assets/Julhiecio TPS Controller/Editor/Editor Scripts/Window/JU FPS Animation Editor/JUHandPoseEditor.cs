#if UNITY_EDITOR

using JUTPS.FPSAnimation;
using UnityEditor;
using UnityEngine;

namespace JUTPSEditor
{
    [CustomEditor(typeof(JUHandPose))]
    public class JUHandPoseEditor : Editor
    {
        private readonly string[] FingerNames =
        {
            nameof(JUHandPose.Thumb),
            nameof(JUHandPose.Index),
            nameof(JUHandPose.Middle),
            nameof(JUHandPose.Ring),
            nameof(JUHandPose.Little)
        };

        private readonly string[] CurlNames =
        {
            nameof(JUFingerPose.Base),
            nameof(JUFingerPose.Middle),
            nameof(JUFingerPose.Tip)
        };

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            DrawCurlSlider("Close Hand", FingerNames);

            foreach (string fingerName in FingerNames)
            {
                DrawFinger(fingerName);
            }

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawFinger(string fingerName)
        {
            JUWizardStyles.DrawSectionHeader(fingerName);
            DrawCurlSlider("Close Finger", fingerName);

            SerializedProperty finger = serializedObject.FindProperty(fingerName);

            EditorGUI.indentLevel++;
            foreach (string curlName in CurlNames)
            {
                EditorGUILayout.PropertyField(finger.FindPropertyRelative(curlName));
            }

            EditorGUILayout.PropertyField(finger.FindPropertyRelative(nameof(JUFingerPose.Spread)));
            EditorGUI.indentLevel--;
        }

        // Opens or closes all the joints together, each one keeps its proportion.
        private void DrawCurlSlider(string label, params string[] fingerNames)
        {
            float curl = GetAverageCurl(fingerNames);

            EditorGUI.BeginChangeCheck();
            float newCurl = EditorGUILayout.Slider(label, curl, 0, 1);
            if (!EditorGUI.EndChangeCheck()) return;

            foreach (string fingerName in fingerNames)
            {
                foreach (string curlName in CurlNames)
                {
                    SerializedProperty joint = GetJoint(fingerName, curlName);
                    joint.floatValue = GetMovedCurl(joint.floatValue, curl, newCurl);
                }
            }
        }

        private float GetAverageCurl(string[] fingerNames)
        {
            float curl = 0;

            foreach (string fingerName in fingerNames)
            {
                foreach (string curlName in CurlNames)
                {
                    curl += GetJoint(fingerName, curlName).floatValue;
                }
            }

            return curl / (fingerNames.Length * CurlNames.Length);
        }

        private float GetMovedCurl(float value, float curl, float newCurl)
        {
            if (newCurl < curl) return value * newCurl / curl;

            return curl < 1 ? 1 - (1 - value) * (1 - newCurl) / (1 - curl) : 1;
        }

        private SerializedProperty GetJoint(string fingerName, string curlName)
        {
            return serializedObject.FindProperty(fingerName).FindPropertyRelative(curlName);
        }
    }
}

#endif
