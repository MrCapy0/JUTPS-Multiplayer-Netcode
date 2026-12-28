#if UNITY_EDITOR

using System.Collections.Generic;
using JUTPS.WeaponSystem;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(MeleeWeapon), true)]
    public class MeleeComponentEditor : JUItemEditor
    {
        private bool isMeleeOpen;

        protected override void OnEnable()
        {
            base.OnEnable();
            isMeleeOpen = LoadTabState(nameof(isMeleeOpen), true);
        }

        protected override void OnDisable()
        {
            SaveTabState(nameof(isMeleeOpen), isMeleeOpen);
            base.OnDisable();
        }

        #region MELEE
        protected override void DrawExtraTabs()
        {
            isMeleeOpen = DrawTab(isMeleeOpen, "BoxCollider Icon", "Attack and Damage");
            DrawMelee();
        }

        protected override void AddTabProperties(HashSet<string> tabProperties)
        {
            base.AddTabProperties(tabProperties);

            tabProperties.Add(nameof(MeleeWeapon.AttackAnimatorParameterName));
            tabProperties.Add(nameof(MeleeWeapon.DamagerToEnable));
            tabProperties.Add(nameof(MeleeWeapon.EnableHealthLoss));
            tabProperties.Add(nameof(MeleeWeapon.MeleeWeaponHealth));
            tabProperties.Add(nameof(MeleeWeapon.DamagePerUse));
        }

        private void DrawMelee()
        {
            if (!isMeleeOpen) return;

            DrawProperty(nameof(MeleeWeapon.AttackAnimatorParameterName));
            SerializedProperty damagerToEnable = DrawProperty(nameof(MeleeWeapon.DamagerToEnable));

            if (damagerToEnable.objectReferenceValue == null)
            {
                GUILayout.Label("This weapon needs a Damager to work", CustomEditorStyles.WarningStyle());
            }

            SerializedProperty enableHealthLoss = DrawProperty(nameof(MeleeWeapon.EnableHealthLoss));

            EditorGUI.BeginDisabledGroup(!enableHealthLoss.boolValue);
            DrawProperty(nameof(MeleeWeapon.MeleeWeaponHealth));
            DrawProperty(nameof(MeleeWeapon.DamagePerUse));
            EditorGUI.EndDisabledGroup();

            GUILayout.Space(SectionSpace);
        }
        #endregion
    }
}

#endif
