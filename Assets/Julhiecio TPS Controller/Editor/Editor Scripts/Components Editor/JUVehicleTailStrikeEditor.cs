#if UNITY_EDITOR

using JUTPS.VehicleSystem;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(JUVehicleTailStrike))]
    public class JUVehicleTailStrikeEditor : Editor
    {
        private const float TabIconSize = 16;
        private const float SectionSpace = 6;

        private bool isScrapeOpen;
        private bool isDeathWobbleOpen;
        private bool isCrashOpen;
        private bool isWheelieOpen;
        private bool isStatesOpen;

        private JUVehicleTailStrike TailStrike => (JUVehicleTailStrike)target;

        private void OnEnable()
        {
            isScrapeOpen = LoadTabState(nameof(isScrapeOpen), true);
            isDeathWobbleOpen = LoadTabState(nameof(isDeathWobbleOpen));
            isCrashOpen = LoadTabState(nameof(isCrashOpen));
            isWheelieOpen = LoadTabState(nameof(isWheelieOpen));
            isStatesOpen = LoadTabState(nameof(isStatesOpen));
        }

        private void OnDisable()
        {
            SaveTabState(nameof(isScrapeOpen), isScrapeOpen);
            SaveTabState(nameof(isDeathWobbleOpen), isDeathWobbleOpen);
            SaveTabState(nameof(isCrashOpen), isCrashOpen);
            SaveTabState(nameof(isWheelieOpen), isWheelieOpen);
            SaveTabState(nameof(isStatesOpen), isStatesOpen);
        }

        public override bool RequiresConstantRepaint()
        {
            return Application.isPlaying && isStatesOpen;
        }

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            GUIStyle tabStyle = CustomEditorStyles.Toolbar();
            CustomEditorUtilities.JUTPSTitle("Tail Strike");
            DrawMissingReferences();
            EditorGUIUtility.SetIconSize(new Vector2(TabIconSize, TabIconSize));

            isScrapeOpen = GUILayout.Toggle(isScrapeOpen, JUWizardIcons.Content("ParticleSystem Icon", "Scrape"), tabStyle);
            DrawScrape();

            isDeathWobbleOpen = GUILayout.Toggle(isDeathWobbleOpen, JUWizardIcons.Content("AnimationClip Icon", "Death Wobble"), tabStyle);
            DrawDeathWobble();

            isCrashOpen = GUILayout.Toggle(isCrashOpen, JUWizardIcons.Content("Rigidbody Icon", "Crash"), tabStyle);
            DrawCrash();

            isWheelieOpen = GUILayout.Toggle(isWheelieOpen, JUWizardIcons.Content("WheelCollider Icon", "Wheelie"), tabStyle);
            DrawWheelie();

            if (Application.isPlaying)
            {
                isStatesOpen = GUILayout.Toggle(isStatesOpen, JUWizardIcons.Content("PlayButton", "States"), tabStyle);
                DrawStates();
            }

            EditorGUIUtility.SetIconSize(Vector2.zero);
            serializedObject.ApplyModifiedProperties();
        }

        private void DrawMissingReferences()
        {
            if (TailStrike.GetComponentInParent<JUVehicle>(true) == null)
            {
                GUILayout.Label("There is no vehicle on the parent objects, the tail strike won't work.", CustomEditorStyles.WarningStyle());
            }
        }

        #region SETTINGS
        private void DrawScrape()
        {
            if (!isScrapeOpen) return;

            DrawProperty(nameof(JUVehicleTailStrike.ScrapeEffect));
            DrawProperty(nameof(JUVehicleTailStrike.ScrapeMinSpeed));
            DrawProperty(nameof(JUVehicleTailStrike.ScrapeEffectHoldTime));
            GUILayout.Space(SectionSpace);
        }

        private void DrawDeathWobble()
        {
            if (!isDeathWobbleOpen) return;

            DrawProperty(nameof(JUVehicleTailStrike.WobbleImpactSpeed));
            DrawProperty(nameof(JUVehicleTailStrike.ContactWobbleIntensity));
            DrawProperty(nameof(JUVehicleTailStrike.WobbleFrequency));
            DrawProperty(nameof(JUVehicleTailStrike.WobbleRollAngle));
            DrawProperty(nameof(JUVehicleTailStrike.WobbleYawAngle));
            DrawProperty(nameof(JUVehicleTailStrike.WobbleDuration));
            DrawProperty(nameof(JUVehicleTailStrike.WobbleFallIntensity));
            DrawProperty(nameof(JUVehicleTailStrike.WobbleFallTime));
            GUILayout.Space(SectionSpace);
        }

        private void DrawCrash()
        {
            if (!isCrashOpen) return;

            DrawProperty(nameof(JUVehicleTailStrike.CrashImpactSpeed));
            GUILayout.Space(SectionSpace);
        }

        private void DrawWheelie()
        {
            if (!isWheelieOpen) return;

            DrawProperty(nameof(JUVehicleTailStrike.WheelieAngleDropOnHit));
            DrawProperty(nameof(JUVehicleTailStrike.ContactWheelieDropSpeed));
            DrawProperty(nameof(JUVehicleTailStrike.WobbleWheelieDropSpeed));
            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region STATES
        private void DrawStates()
        {
            if (!isStatesOpen) return;

            EditorGUI.BeginDisabledGroup(true);
            DrawProperty(nameof(JUVehicleTailStrike.LastImpactSpeed));
            EditorGUILayout.Toggle("Is Scraping", TailStrike.IsScraping);
            EditorGUILayout.Toggle("Is Wobbling", TailStrike.IsWobbling);
            EditorGUI.EndDisabledGroup();

            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region UTILITIES
        private void DrawProperty(string propertyName)
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty(propertyName));
        }

        private static bool LoadTabState(string tabName, bool defaultValue = false)
        {
            return EditorPrefs.GetBool($"{nameof(JUVehicleTailStrikeEditor)}.{tabName}", defaultValue);
        }

        private static void SaveTabState(string tabName, bool isOpen)
        {
            EditorPrefs.SetBool($"{nameof(JUVehicleTailStrikeEditor)}.{tabName}", isOpen);
        }
        #endregion
    }
}

#endif
