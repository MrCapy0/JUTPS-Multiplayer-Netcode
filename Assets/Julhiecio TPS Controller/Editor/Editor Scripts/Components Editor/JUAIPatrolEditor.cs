#if UNITY_EDITOR

using JU.CharacterSystem.AI;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(JU_AI_PatrolCharacter), true)]
    public class JU_AI_PatrolCharacterEditor : JUCharacterAIEditor
    {
        protected override string[] GeneralProperties { get; } =
        {
            nameof(JU_AI_PatrolCharacter.OverrideTarget),
            nameof(JU_AI_PatrolCharacter.Head),
            nameof(JU_AI_PatrolCharacter.General)
        };

        protected override string[] SensorProperties { get; } =
        {
            nameof(JU_AI_PatrolCharacter.FieldOfView),
            nameof(JU_AI_PatrolCharacter.HearSensor),
            nameof(JU_AI_PatrolCharacter.DamageDetector)
        };

        protected override string[] PatrolAreaProperties { get; } =
        {
            nameof(JU_AI_PatrolCharacter.PatrolPath),
            nameof(JU_AI_PatrolCharacter.PatrolArea)
        };

        protected override string[] ActionProperties { get; } =
        {
            nameof(JU_AI_PatrolCharacter.PatrolRandomlyIfNotHavePath),
            nameof(JU_AI_PatrolCharacter.OnHearSoundBehavior),
            nameof(JU_AI_PatrolCharacter.MoveRandom),
            nameof(JU_AI_PatrolCharacter.FollowPatrolPath),
            nameof(JU_AI_PatrolCharacter.MoveRandomPatrolArea),
            nameof(JU_AI_PatrolCharacter.MoveToPossibleTargetPosition),
            nameof(JU_AI_PatrolCharacter.SearchLosedTarget),
            nameof(JU_AI_PatrolCharacter.Attack),
            nameof(JU_AI_PatrolCharacter.EscapeAreas)
        };

        private JU_AI_PatrolCharacter PatrolAI => (JU_AI_PatrolCharacter)target;

        #region STATES
        protected override string GetTitle()
        {
            return "Patrol AI";
        }

        protected override void DrawStateFields()
        {
            EditorGUILayout.EnumPopup("Current State", PatrolAI.CurrentState);
            EditorGUILayout.ObjectField("Current Target", PatrolAI.CurrentTarget, typeof(Collider), true);
            EditorGUILayout.Toggle("Is Alert", PatrolAI.IsAlert);
        }
        #endregion
    }
}

#endif
