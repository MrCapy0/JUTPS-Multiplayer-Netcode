#if UNITY_EDITOR

using System.Collections.Generic;
using JUTPS.ArmorSystem;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(Armor), true)]
    public class ArmorEditor : JUItemEditor
    {
        private bool isArmorOpen;

        private Armor Armor => (Armor)target;

        protected override bool HasStates => true;
        protected override bool UseMaxItemQuantity => false;

        protected override void OnEnable()
        {
            base.OnEnable();
            isArmorOpen = LoadTabState(nameof(isArmorOpen), true);
        }

        protected override void OnDisable()
        {
            SaveTabState(nameof(isArmorOpen), isArmorOpen);
            base.OnDisable();
        }

        #region ARMOR
        protected override void DrawExtraTabs()
        {
            isArmorOpen = DrawTab(isArmorOpen, "BoxCollider Icon", "Armor");
            DrawArmor();
        }

        protected override void AddTabProperties(HashSet<string> tabProperties)
        {
            base.AddTabProperties(tabProperties);

            tabProperties.Add(nameof(Armor.Parts));
            tabProperties.Add(nameof(Armor.EnableArmorHealth));
            tabProperties.Add(nameof(Armor.Health));
            tabProperties.Add(nameof(Armor.EnableArmorProtection));
            tabProperties.Add(nameof(Armor.DamageMultiplier));
            tabProperties.Add(nameof(Armor.DamageablesToProtect));
        }

        private void DrawArmor()
        {
            if (!isArmorOpen) return;

            SerializedProperty parts = DrawProperty(nameof(Armor.Parts));
            DrawPartsPreview(parts);

            SerializedProperty enableArmorHealth = DrawProperty(nameof(Armor.EnableArmorHealth));

            EditorGUI.BeginDisabledGroup(!enableArmorHealth.boolValue);
            DrawProperty(nameof(Armor.Health));
            EditorGUI.EndDisabledGroup();

            SerializedProperty enableArmorProtection = DrawProperty(nameof(Armor.EnableArmorProtection));

            EditorGUI.BeginDisabledGroup(!enableArmorProtection.boolValue);
            DrawProperty(nameof(Armor.DamageMultiplier));
            DrawProperty(nameof(Armor.DamageablesToProtect));
            EditorGUI.EndDisabledGroup();

            GUILayout.Space(SectionSpace);
        }

        protected override void DrawStateFields()
        {
            EditorGUILayout.Toggle("Equiped", Armor.Equiped);
            EditorGUILayout.FloatField("Health", Armor.Health);
            EditorGUILayout.FloatField("Max Health", Armor.MaxHealth);
        }
        #endregion

        #region PARTS PREVIEW
        private void DrawPartsPreview(SerializedProperty parts)
        {
            List<GameObject> validParts = new List<GameObject>();

            for (int i = 0; i < parts.arraySize; i++)
            {
                GameObject part = parts.GetArrayElementAtIndex(i).objectReferenceValue as GameObject;

                if (part != null)
                {
                    validParts.Add(part);
                }
            }

            if (validParts.Count < parts.arraySize)
            {
                GUILayout.Label("There are empty slots in Parts", CustomEditorStyles.WarningStyle());
            }

            bool isShowingParts = validParts.Count > 0 && validParts.TrueForAll(part => part.activeSelf);

            EditorGUI.BeginDisabledGroup(Application.isPlaying || validParts.Count == 0);

            if (GUILayout.Button(isShowingParts ? "Hide Parts" : "Show Parts"))
            {
                SetPartsActive(validParts, !isShowingParts);
            }

            EditorGUI.EndDisabledGroup();
            GUILayout.Space(SectionSpace);
        }

        private static void SetPartsActive(List<GameObject> parts, bool isActive)
        {
            foreach (GameObject part in parts)
            {
                SerializedObject partObject = new SerializedObject(part);
                partObject.FindProperty("m_IsActive").boolValue = isActive;
                partObject.ApplyModifiedProperties();
            }
        }
        #endregion
    }
}

#endif
