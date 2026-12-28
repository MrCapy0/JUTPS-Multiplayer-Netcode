#if UNITY_EDITOR

using System;
using UnityEditor;

namespace JUTPSEditor
{
    // Keeps foldout arrows inside the width of the tabs and hides the JUHeaders while a custom inspector is drawn.
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public partial class JUInspectorScope : IDisposable
    {
        private readonly bool wasActive;
        private readonly bool defaultHierarchyMode;
        private readonly float defaultLabelWidth;

        public static bool IsActive { get; private set; }

        public JUInspectorScope()
        {
            wasActive = IsActive;
            defaultHierarchyMode = EditorGUIUtility.hierarchyMode;
            defaultLabelWidth = EditorGUIUtility.labelWidth;

            IsActive = true;
            EditorGUIUtility.hierarchyMode = false;
            EditorGUIUtility.labelWidth = defaultLabelWidth;
        }

        public void Dispose()
        {
            IsActive = wasActive;
            EditorGUIUtility.hierarchyMode = defaultHierarchyMode;
            EditorGUIUtility.labelWidth = defaultLabelWidth;
        }
    }
}

#endif
