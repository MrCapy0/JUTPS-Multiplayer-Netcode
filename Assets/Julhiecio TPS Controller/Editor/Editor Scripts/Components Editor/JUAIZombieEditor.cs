#if UNITY_EDITOR

using JU.CharacterSystem.AI;
using UnityEditor;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(JU_AI_Zombie), true)]
    public class JU_AI_ZombieCharacterEditor : JUCharacterAIEditor
    {
        protected override string[] GeneralProperties { get; } =
        {
            nameof(JU_AI_Zombie.OverrideTarget),
            nameof(JU_AI_Zombie.Head),
            nameof(JU_AI_Zombie.General)
        };

        protected override string[] SensorProperties { get; } =
        {
            nameof(JU_AI_Zombie.FieldOfView),
            nameof(JU_AI_Zombie.DamageDetector),
            nameof(JU_AI_Zombie.Hear)
        };

        protected override string[] PatrolAreaProperties { get; } =
        {
            nameof(JU_AI_Zombie.PatrolPath),
            nameof(JU_AI_Zombie.PatrolArea)
        };

        protected override string[] ActionProperties { get; } =
        {
            nameof(JU_AI_Zombie.PatrolRandomlyIfNotHavePath),
            nameof(JU_AI_Zombie.OnHearSoundBehavior),
            nameof(JU_AI_Zombie.MoveRandom),
            nameof(JU_AI_Zombie.FollowPatrolPath),
            nameof(JU_AI_Zombie.PatrolInsideArea),
            nameof(JU_AI_Zombie.MoveToLastTargetPosition),
            nameof(JU_AI_Zombie.SearchLastTarget),
            nameof(JU_AI_Zombie.Attack)
        };

        private JU_AI_Zombie ZombieAI => (JU_AI_Zombie)target;

        #region STATES
        protected override string GetTitle()
        {
            return "Zombie AI";
        }

        protected override void DrawStateFields()
        {
            EditorGUILayout.EnumPopup("Current State", ZombieAI.CurrentState);
            EditorGUILayout.ObjectField("Current Target", ZombieAI.CurrentTarget, typeof(Collider), true);
        }
        #endregion
    }
}

#endif
