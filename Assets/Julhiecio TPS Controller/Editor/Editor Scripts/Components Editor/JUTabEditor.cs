#if UNITY_EDITOR

using System.Collections.Generic;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    public abstract class JUTabEditor : Editor
    {
        protected const float SectionSpace = 6;

        private const float TabIconSize = 16;

        private bool isOtherSettingsOpen;
        private bool isStatesOpen;

        private List<string> otherProperties;

        protected virtual bool HasStates => true;

        protected virtual void OnEnable()
        {
            isOtherSettingsOpen = LoadTabState(nameof(isOtherSettingsOpen), true);
            isStatesOpen = LoadTabState(nameof(isStatesOpen));
        }

        protected virtual void OnDisable()
        {
            SaveTabState(nameof(isOtherSettingsOpen), isOtherSettingsOpen);
            SaveTabState(nameof(isStatesOpen), isStatesOpen);
        }

        public override bool RequiresConstantRepaint()
        {
            return Application.isPlaying && HasStates && isStatesOpen;
        }

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();

            CustomEditorUtilities.JUTPSTitle(GetTitle());
            EditorGUIUtility.SetIconSize(new Vector2(TabIconSize, TabIconSize));

            DrawTabs();
            DrawOtherSettings();

            if (Application.isPlaying && HasStates)
            {
                isStatesOpen = DrawTab(isStatesOpen, "PlayButton", "States");
                DrawStates();
            }

            EditorGUIUtility.SetIconSize(Vector2.zero);
            serializedObject.ApplyModifiedProperties();
        }

        #region TABS
        protected abstract void DrawTabs();

        // Fields left out of this list are drawn in the Other Settings tab.
        protected abstract void AddTabProperties(HashSet<string> tabProperties);

        protected virtual void DrawStateFields()
        {
        }

        protected virtual string GetTitle()
        {
            return ObjectNames.NicifyVariableName(target.GetType().Name);
        }

        private void DrawStates()
        {
            if (!isStatesOpen) return;

            EditorGUI.BeginDisabledGroup(true);
            DrawStateFields();
            EditorGUI.EndDisabledGroup();

            GUILayout.Space(SectionSpace);
        }

        private void DrawOtherSettings()
        {
            if (otherProperties == null)
            {
                otherProperties = FindOtherProperties();
            }

            if (otherProperties.Count == 0) return;

            isOtherSettingsOpen = DrawTab(isOtherSettingsOpen, "SettingsIcon", "Other Settings");
            if (!isOtherSettingsOpen) return;

            DrawProperties(otherProperties);
            GUILayout.Space(SectionSpace);
        }

        private List<string> FindOtherProperties()
        {
            HashSet<string> tabProperties = new HashSet<string> { "m_Script" };
            AddTabProperties(tabProperties);

            List<string> properties = new List<string>();
            SerializedProperty property = serializedObject.GetIterator();
            bool enterChildren = true;

            while (property.NextVisible(enterChildren))
            {
                enterChildren = false;

                if (!tabProperties.Contains(property.name))
                {
                    properties.Add(property.name);
                }
            }

            return properties;
        }
        #endregion

        #region UTILITIES
        protected static bool DrawTab(bool isOpen, string iconName, string tabName)
        {
            return GUILayout.Toggle(isOpen, JUWizardIcons.Content(iconName, tabName), CustomEditorStyles.Toolbar());
        }

        protected SerializedProperty DrawProperty(string propertyName)
        {
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            EditorGUILayout.PropertyField(property);

            return property;
        }

        protected void DrawProperties(IEnumerable<string> propertyNames)
        {
            foreach (string propertyName in propertyNames)
            {
                DrawProperty(propertyName);
            }
        }

        protected bool LoadTabState(string tabName, bool defaultValue = false)
        {
            return EditorPrefs.GetBool($"{GetType().Name}.{tabName}", defaultValue);
        }

        protected void SaveTabState(string tabName, bool isOpen)
        {
            EditorPrefs.SetBool($"{GetType().Name}.{tabName}", isOpen);
        }
        #endregion
    }
}

#endif
