#if UNITY_EDITOR

using System.Collections.Generic;
using JU.CharacterSystem.AI;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    public abstract class JUCharacterAIEditor : JUTabEditor
    {
        private static readonly string[] MovementProperties =
        {
            nameof(JUCharacterAIBase.MoveEnabled),
            nameof(JUCharacterAIBase.AimSpeed),
            nameof(JUCharacterAIBase.NavigationSettings)
        };

        private bool isGeneralOpen;
        private bool isMovementOpen;
        private bool isSensorsOpen;
        private bool isPatrolAreasOpen;
        private bool isActionsOpen;

        protected abstract string[] GeneralProperties { get; }
        protected abstract string[] SensorProperties { get; }
        protected abstract string[] PatrolAreaProperties { get; }
        protected abstract string[] ActionProperties { get; }

        protected override void OnEnable()
        {
            base.OnEnable();
            isGeneralOpen = LoadTabState(nameof(isGeneralOpen), true);
            isMovementOpen = LoadTabState(nameof(isMovementOpen));
            isSensorsOpen = LoadTabState(nameof(isSensorsOpen));
            isPatrolAreasOpen = LoadTabState(nameof(isPatrolAreasOpen));
            isActionsOpen = LoadTabState(nameof(isActionsOpen));
        }

        protected override void OnDisable()
        {
            SaveTabState(nameof(isGeneralOpen), isGeneralOpen);
            SaveTabState(nameof(isMovementOpen), isMovementOpen);
            SaveTabState(nameof(isSensorsOpen), isSensorsOpen);
            SaveTabState(nameof(isPatrolAreasOpen), isPatrolAreasOpen);
            SaveTabState(nameof(isActionsOpen), isActionsOpen);
            base.OnDisable();
        }

        #region AI TABS
        protected override void DrawTabs()
        {
            isGeneralOpen = DrawTab(isGeneralOpen, "SettingsIcon", "Settings");
            DrawTabProperties(isGeneralOpen, GeneralProperties);

            isMovementOpen = DrawTab(isMovementOpen, "NavMeshAgent Icon", "Movement");
            DrawTabProperties(isMovementOpen, MovementProperties);

            isSensorsOpen = DrawTab(isSensorsOpen, "SphereCollider Icon", "Sensors");
            DrawTabProperties(isSensorsOpen, SensorProperties);

            isPatrolAreasOpen = DrawTab(isPatrolAreasOpen, "Transform Icon", "Patrol Areas");
            DrawTabProperties(isPatrolAreasOpen, PatrolAreaProperties);

            isActionsOpen = DrawTab(isActionsOpen, "AnimatorController Icon", "Actions");
            DrawTabProperties(isActionsOpen, ActionProperties);
        }

        protected override void AddTabProperties(HashSet<string> tabProperties)
        {
            tabProperties.UnionWith(MovementProperties);
            tabProperties.UnionWith(GeneralProperties);
            tabProperties.UnionWith(SensorProperties);
            tabProperties.UnionWith(PatrolAreaProperties);
            tabProperties.UnionWith(ActionProperties);
        }

        private void DrawTabProperties(bool isOpen, string[] propertyNames)
        {
            if (!isOpen) return;

            DrawProperties(propertyNames);
            GUILayout.Space(SectionSpace);
        }
        #endregion
    }
}

#endif
