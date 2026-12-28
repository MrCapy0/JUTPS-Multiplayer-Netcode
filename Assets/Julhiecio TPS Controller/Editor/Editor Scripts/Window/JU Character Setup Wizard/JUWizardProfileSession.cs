#if UNITY_EDITOR

using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JUTPSEditor
{
    [Serializable]
    public class JUWizardProfileSession
    {
        [SerializeField] private ScriptableObject loadedProfile;
        [SerializeField] private ScriptableObject workingProfile;
        [SerializeField] private string savedProfileJson;
        [SerializeField] private bool hasUnsavedChanges;

        public ScriptableObject LoadedProfile => loadedProfile;
        public bool HasWorkingProfile => workingProfile != null;
        public bool HasUnsavedChanges => hasUnsavedChanges;

        public T GetWorkingProfile<T>() where T : ScriptableObject
        {
            return workingProfile as T;
        }

        public void Load(Func<ScriptableObject> createDefaultProfile)
        {
            if (workingProfile != null) Object.DestroyImmediate(workingProfile);

            if (loadedProfile != null)
            {
                workingProfile = Object.Instantiate(loadedProfile);
                workingProfile.name = loadedProfile.name;
                savedProfileJson = JsonUtility.ToJson(loadedProfile);
            }
            else
            {
                workingProfile = createDefaultProfile();
                savedProfileJson = null;
            }

            // Not Editable would lock the property fields.
            workingProfile.hideFlags = HideFlags.HideAndDontSave & ~HideFlags.NotEditable;
            RefreshUnsavedState();
        }

        public bool Switch(ScriptableObject selectedProfile, Func<ScriptableObject> createDefaultProfile)
        {
            if (selectedProfile == loadedProfile) return false;

            RefreshUnsavedState();

            if (hasUnsavedChanges)
            {
                string message = $"The unsaved changes of '{loadedProfile.name}' will be lost. Do you want to continue?";
                if (!EditorUtility.DisplayDialog("Unsaved Profile Changes", message, "Continue", "Cancel")) return false;
            }

            loadedProfile = selectedProfile;
            Load(createDefaultProfile);

            return true;
        }

        public bool ReloadIfChangedOutside(Func<ScriptableObject> createDefaultProfile)
        {
            if (loadedProfile == null || hasUnsavedChanges || workingProfile == null) return false;
            if (JsonUtility.ToJson(loadedProfile) == savedProfileJson) return false;

            Load(createDefaultProfile);
            return true;
        }

        public void RefreshUnsavedState()
        {
            hasUnsavedChanges = loadedProfile != null && workingProfile != null && JsonUtility.ToJson(workingProfile) != savedProfileJson;
        }

        public bool Save()
        {
            if (loadedProfile == null) return false;

            string message = $"The previous configuration of '{loadedProfile.name}' will be lost and replaced by the new one. Do you want to continue?";
            if (!EditorUtility.DisplayDialog("Save Profile", message, "Save", "Cancel")) return false;

            WriteWorkingProfileIntoLoaded();
            return true;
        }

        public bool SaveAsNew(string defaultName, string folderName)
        {
            string profilesFolder = GetProfilesFolder(workingProfile, folderName);
            string assetPath = EditorUtility.SaveFilePanelInProject("Save as New Profile", defaultName, "asset", "Choose where to save the profile.", profilesFolder);
            if (string.IsNullOrEmpty(assetPath)) return false;

            ScriptableObject newProfile = Object.Instantiate(workingProfile);
            newProfile.hideFlags = HideFlags.None;

            AssetDatabase.CreateAsset(newProfile, assetPath);
            AssetDatabase.SaveAssets();

            loadedProfile = newProfile;
            workingProfile.name = newProfile.name;
            savedProfileJson = JsonUtility.ToJson(newProfile);
            RefreshUnsavedState();

            EditorGUIUtility.PingObject(newProfile);
            return true;
        }

        // The folder is next to the profile script, so the asset can be moved inside the project.
        public static string GetProfilesFolder(ScriptableObject profile, string folderName)
        {
            string scriptPath = AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(profile));
            string scriptFolder = Path.GetDirectoryName(scriptPath).Replace('\\', '/');
            string profilesFolder = scriptFolder + "/" + folderName;

            if (!AssetDatabase.IsValidFolder(profilesFolder)) AssetDatabase.CreateFolder(scriptFolder, folderName);

            return profilesFolder;
        }

        public void AskToSaveBeforeClosing()
        {
            if (!hasUnsavedChanges || loadedProfile == null || workingProfile == null) return;

            string message = $"Save the changes made to '{loadedProfile.name}'?";
            if (EditorUtility.DisplayDialog("Unsaved Profile Changes", message, "Save", "Discard")) WriteWorkingProfileIntoLoaded();
        }

        public void Dispose()
        {
            if (workingProfile != null) Object.DestroyImmediate(workingProfile);
        }

        private void WriteWorkingProfileIntoLoaded()
        {
            string targetName = loadedProfile.name;
            HideFlags targetHideFlags = loadedProfile.hideFlags;

            Undo.RecordObject(loadedProfile, "Save Profile");
            EditorUtility.CopySerialized(workingProfile, loadedProfile);

            loadedProfile.name = targetName;
            loadedProfile.hideFlags = targetHideFlags;

            EditorUtility.SetDirty(loadedProfile);
            AssetDatabase.SaveAssets();

            savedProfileJson = JsonUtility.ToJson(loadedProfile);
            RefreshUnsavedState();
        }
    }
}

#endif
