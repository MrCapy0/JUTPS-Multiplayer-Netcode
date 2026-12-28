#if UNITY_EDITOR

using JU;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(JUHealth))]
    public class JUHealthEditor : Editor
    {
        private const float TabIconSize = 16;
        private const float HealthBarHeight = 20;
        private const float SectionSpace = 6;

        private bool isSettingsOpen;
        private bool isEffectsOpen;
        private bool isEventsOpen;
        private bool isStatesOpen;
        private bool isTestOpen;

        private float testAmount = 10;

        private JUHealth TargetHealth => (JUHealth)target;

        // False for prefab assets selected during Play mode, the test buttons would change the asset.
        private bool IsPlaying => Application.IsPlaying(target);

        private void OnEnable()
        {
            isSettingsOpen = LoadTabState(nameof(isSettingsOpen), true);
            isEffectsOpen = LoadTabState(nameof(isEffectsOpen));
            isEventsOpen = LoadTabState(nameof(isEventsOpen));
            isStatesOpen = LoadTabState(nameof(isStatesOpen));
            isTestOpen = LoadTabState(nameof(isTestOpen));
        }

        private void OnDisable()
        {
            SaveTabState(nameof(isSettingsOpen), isSettingsOpen);
            SaveTabState(nameof(isEffectsOpen), isEffectsOpen);
            SaveTabState(nameof(isEventsOpen), isEventsOpen);
            SaveTabState(nameof(isStatesOpen), isStatesOpen);
            SaveTabState(nameof(isTestOpen), isTestOpen);
        }

        public override bool RequiresConstantRepaint()
        {
            return IsPlaying;
        }

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            GUIStyle tabStyle = CustomEditorStyles.Toolbar();
            CustomEditorUtilities.JUTPSTitle("Health");
            DrawHealthBar();

            EditorGUIUtility.SetIconSize(new Vector2(TabIconSize, TabIconSize));

            isSettingsOpen = GUILayout.Toggle(isSettingsOpen, JUWizardIcons.Content("SettingsIcon", "Settings"), tabStyle);
            DrawSettings();

            isEffectsOpen = GUILayout.Toggle(isEffectsOpen, JUWizardIcons.Content("ParticleSystem Icon", "Effects"), tabStyle);
            DrawEffects();

            isEventsOpen = GUILayout.Toggle(isEventsOpen, JUWizardIcons.Content("EventSystem Icon", "Events"), tabStyle);
            DrawEvents();

            if (IsPlaying)
            {
                isStatesOpen = GUILayout.Toggle(isStatesOpen, JUWizardIcons.Content("PlayButton", "States"), tabStyle);
                DrawStates();

                isTestOpen = GUILayout.Toggle(isTestOpen, JUWizardIcons.Content("PlayButton", "Test"), tabStyle);
                DrawTest();
            }

            EditorGUIUtility.SetIconSize(Vector2.zero);
            serializedObject.ApplyModifiedProperties();
        }

        #region HEALTH BAR
        private void DrawHealthBar()
        {
            Rect barRect = EditorGUILayout.GetControlRect(false, HealthBarHeight);
            HealthSlider(barRect);
            EditorGUI.ProgressBar(barRect, TargetHealth.NormalizedHealth, $"{TargetHealth.Health:0.#} / {TargetHealth.MaxHealth:0.#}");
            GUILayout.Space(SectionSpace);
        }

        // Invisible slider over the bar, the health follows the mouse while dragging.
        private void HealthSlider(Rect barRect)
        {
            if (TargetHealth.MaxHealth <= 0) return;

            EditorGUIUtility.AddCursorRect(barRect, MouseCursor.SlideArrow);

            EditorGUI.BeginChangeCheck();
            float newHealth = GUI.HorizontalSlider(barRect, TargetHealth.Health, 0, TargetHealth.MaxHealth, GUIStyle.none, GUIStyle.none);
            if (!EditorGUI.EndChangeCheck()) return;

            if (!IsPlaying)
            {
                serializedObject.FindProperty("_health").floatValue = newHealth;
            }
            else if (TargetHealth.IsDead)
            {
                if (newHealth > 0) TargetHealth.ResetHealth();
            }
            else if (newHealth <= 0)
            {
                TargetHealth.Kill();
            }
            else
            {
                TargetHealth.SetHealth(newHealth);
            }
        }
        #endregion

        #region SETTINGS
        private void DrawSettings()
        {
            if (!isSettingsOpen) return;

            DrawProperty("_spamHitTime");
            DrawProperty("_protection");
            DrawProperty("_health");
            DrawProperty("_maxHealth");
            DrawProperty("_isInvencible");
            DrawProperty("_healthRegeneration");
            GUILayout.Space(SectionSpace);
        }

        private void DrawEffects()
        {
            if (!isEffectsOpen) return;

#if !UNITY_6000_3_OR_NEWER
            DrawProperty("_bloodScreenEffect");
#endif
            DrawProperty("_spawnOnHit");
            DrawProperty("_spawnOnDamage");
            DrawProperty("_spawnOnDie");
            GUILayout.Space(SectionSpace);
        }

        private void DrawEvents()
        {
            if (!isEventsOpen) return;

            DrawProperty("_onDeath");
            DrawProperty("_onDamage");
            DrawProperty("_onHealthAdded");
            DrawProperty("_onResetHealth");
            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region STATES
        private void DrawStates()
        {
            if (!isStatesOpen) return;

            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.Toggle("Is Dead", TargetHealth.IsDead);
            EditorGUILayout.Toggle("Is Regenerating Health", TargetHealth.IsRegeneratingHealth);
            EditorGUI.EndDisabledGroup();

            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region TEST
        private void DrawTest()
        {
            if (!isTestOpen) return;

            testAmount = Mathf.Max(0, EditorGUILayout.FloatField("Amount", testAmount));

            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(TargetHealth.IsDead);

            if (GUILayout.Button("Damage"))
            {
                TargetHealth.DoDamage(testAmount);
            }

            if (GUILayout.Button("Heal"))
            {
                TargetHealth.AddHealth(new IHealth.AddedHealthInfo { HealthAdded = testAmount });
            }

            if (GUILayout.Button("Kill"))
            {
                TargetHealth.Kill();
            }

            EditorGUI.EndDisabledGroup();

            if (GUILayout.Button("Reset"))
            {
                TargetHealth.ResetHealth();
            }

            EditorGUILayout.EndHorizontal();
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
            return EditorPrefs.GetBool($"{nameof(JUHealthEditor)}.{tabName}", defaultValue);
        }

        private static void SaveTabState(string tabName, bool isOpen)
        {
            EditorPrefs.SetBool($"{nameof(JUHealthEditor)}.{tabName}", isOpen);
        }
        #endregion
    }
}

#endif
