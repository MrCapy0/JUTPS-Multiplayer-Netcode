#if UNITY_EDITOR

using System.Collections.Generic;
using JUTPS.WeaponSystem;
using JUTPSEditor;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(Granade), true)]
    public class GranadeComponentEditor : ThrowableItemEditor
    {
        private bool isGrenadeOpen;

        private Granade Grenade => (Granade)target;

        protected override void OnEnable()
        {
            base.OnEnable();
            isGrenadeOpen = LoadTabState(nameof(isGrenadeOpen), true);
        }

        protected override void OnDisable()
        {
            SaveTabState(nameof(isGrenadeOpen), isGrenadeOpen);
            base.OnDisable();
        }

        #region GRENADE
        protected override string GetTitle()
        {
            return "Grenade";
        }

        protected override void DrawExtraTabs()
        {
            base.DrawExtraTabs();

            isGrenadeOpen = DrawTab(isGrenadeOpen, "ParticleSystem Icon", "Explosion");
            DrawGrenade();
        }

        protected override void AddTabProperties(HashSet<string> tabProperties)
        {
            base.AddTabProperties(tabProperties);

            tabProperties.Add(nameof(Granade.ExplosionPrefab));
            tabProperties.Add(nameof(Granade.TimeToExplode));
            tabProperties.Add(nameof(Granade.TimeToDestroyExplosionPrefab));
        }

        private void DrawGrenade()
        {
            if (!isGrenadeOpen) return;

            SerializedProperty explosionPrefab = DrawProperty(nameof(Granade.ExplosionPrefab));

            if (explosionPrefab.objectReferenceValue == null)
            {
                GUILayout.Label("Without an Explosion Prefab the grenade disappears without exploding", CustomEditorStyles.WarningStyle());
            }

            DrawProperty(nameof(Granade.TimeToExplode));
            DrawProperty(nameof(Granade.TimeToDestroyExplosionPrefab));
            GUILayout.Space(SectionSpace);
        }

        protected override void DrawStateFields()
        {
            base.DrawStateFields();
            EditorGUILayout.ObjectField("Thrower", Grenade.Thrower, typeof(GameObject), true);
        }
        #endregion
    }
}

#endif
