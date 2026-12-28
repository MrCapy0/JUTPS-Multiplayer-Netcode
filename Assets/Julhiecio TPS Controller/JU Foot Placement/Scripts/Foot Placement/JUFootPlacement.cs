using UnityEngine;
using UnityEditor;
using JUTPSEditor.JUHeader;

namespace JUTPS
{
    [AddComponentMenu("JU TPS/JU Foot Placement")]
    public class JUFootPlacement : MonoBehaviour
    {
        private bool Started = false;
        [HideInInspector] public bool BlockBodyPositioning;
        private Animator anim;

        private RaycastHit LeftHitPlaceBase;
        private RaycastHit RightHitPlaceBase;

        private Transform RightFootPlaceBase;
        private Transform LeftFootPlaceBase;

        private Vector3 SmothedLeftFootPosition;
        private Vector3 SmothedRightFootPosition;

        private Quaternion SmothedLeftFootRotation;
        private Quaternion SmothedRightFootRotation;

        public bool EnableFootPlacement = true;
        //public bool AdvancedMode = false;


        public LayerMask GroundLayers;
        private Transform LeftFoot;
        private Transform LeftFootBase_UP;
        private Transform RightFoot;
        private Transform RightFootBase_UP;
        public float RaycastMaxDistance = 2f;
        public float RaycastHeight = 1f;
        [Range(0, 1)]


        public float FootHeight = 0.1f;
        float LeftFootHeight;
        float RightFootHeight;
        public float MaxStepHeight = 0.6f;
        public bool UseDynamicFootPlacing = true;
        [JUReadOnly("UseDynamicFootPlacing", true)] public string LeftFootHeightCurveName = "LeftFootHeight";
        [JUReadOnly("UseDynamicFootPlacing", true)] public string RightFootHeightCurveName = "RightFootHeight";
        float AnimationLeftFootPositionY, AnimationRightFootPositionY;


        public bool SmoothIKTransition = true;
        public float SpeedInTransition = 6;
        public float SpeedOutTransition = 6;
        public float FootHeightMultiplier = 0.6f;

        [Range(0, 1)]
        public float GlobalWeight = 1;
        private float TransitionIKtoFKWeight;

        [HideInInspector] public float LeftFootHeightFromGround;
        [HideInInspector] public float RightFootHeightFromGround;

        [HideInInspector] public float LeftFootRotationWeight;
        [HideInInspector] public float RightFootRotationWeight;

        bool LeftHit;
        bool RightHit;
        public float radius = 0.1f;


        [Tooltip("When enabled, it will change your character's position according to the terrain.")]
        public bool EnableDynamicBodyPlacing = true;
        [JUReadOnly("EnableDynamicBodyPlacing")]
        public float UpAndDownForce = 10f;
        public float MaxBodyCrouchHeight = 0.65f;
        [Tooltip("If true, it will only calculate the ideal body position," +
            " but it will not affect the body position of the character," +
            " useful if you want to make a custom Body Placement. " +
            " Use ' GetCalculatedAnimatorCenterOfMass(); ' to have the calculated position of the body. ")]

        public bool JustCalculateBodyPosition = false;

        [Tooltip("This will keep your character grounded.")]
        public bool KeepCharacterOnGround = false;
        [JUReadOnly("KeepCharacterOnGround")] public float RaycastDistanceToGround = 1.2f;
        [JUReadOnly("KeepCharacterOnGround")]
        public float BodyHeightPosition = 0.01f;
        [JUReadOnly("KeepCharacterOnGround")]
        public float Force = 10f;






        private float MinBodyHeightPosition = 0.005f;
        private float MaxBodyPositionHeight = 1f;



        [JUReadOnly]
        public bool TheresGroundBelow;
        public float GroundCheckRadius = 0.1f;
        void Start()
        {
            LeftFoot = null;
            RightFoot = null;

            Invoke(nameof(StartFootPlacement), 0.1f);
            GetFootPlacementDependencies();
            Invoke(nameof(GetFootPlacementDependencies), 0.01f);

        }
        void LateUpdate()
        {
            if (Started == false) return;

        }

        public void StartFootPlacement()
        {
            Started = true;
            LeftFootPlaceBase.position = LeftFoot.position;
            RightFootPlaceBase.position = RightFoot.position;
        }
        private void GetFootPlacementDependencies()
        {
            if (GroundLayers.value == 0)
                GroundLayers = LayerMask.GetMask("Default");
            if (LeftFoot == null && RightFoot == null)
            {
                anim = GetComponent<Animator>();
                LeftFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                RightFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot);
                if (LeftFoot == null || RightFoot == null) return;

                SmothedLeftFootPosition = LeftFoot.position - transform.forward * 0.1f;
                SmothedRightFootPosition = RightFoot.position - transform.forward * 0.1f;
                SmothedLeftFootRotation = LeftFoot.rotation;
                SmothedRightFootRotation = RightFoot.rotation;

                LeftFootPlaceBase = new GameObject("Left Foot Position").transform;
                RightFootPlaceBase = new GameObject("Right Foot Position").transform;
                LeftFootPlaceBase.position = LeftFoot.position;
                RightFootPlaceBase.position = RightFoot.position;
                LeftFootPlaceBase.gameObject.hideFlags = HideFlags.HideAndDontSave;
                RightFootPlaceBase.gameObject.hideFlags = HideFlags.HideAndDontSave;


                LeftFootBase_UP = new GameObject("Left Foot BASE UP").transform;
                RightFootBase_UP = new GameObject("Right Foot BASE UP").transform;
                LeftFootBase_UP.position = LeftFoot.position;
                RightFootBase_UP.position = RightFoot.position;
                LeftFootBase_UP.transform.SetParent(LeftFoot);
                RightFootBase_UP.transform.SetParent(RightFoot);
                LeftFootBase_UP.gameObject.hideFlags = HideFlags.HideAndDontSave;
                RightFootBase_UP.gameObject.hideFlags = HideFlags.HideAndDontSave;
            }
        }
        private void FootPlacementPositions()
        {
            if (RightFoot == null || LeftFoot == null || LeftFootBase_UP == null || RightFootBase_UP == null) return;

            if (UseDynamicFootPlacing == true)
            {
                LeftFootHeightFromGround = FootHeightMultiplier * AnimationLeftFootPositionY;
                RightFootHeightFromGround = FootHeightMultiplier * AnimationRightFootPositionY;
            }
            else
            {
                //Get IK Height per curves
                LeftFootHeightFromGround = Mathf.Lerp(LeftFootHeightFromGround, anim.GetFloat(LeftFootHeightCurveName) / 2, 20 * Time.deltaTime);
                RightFootHeightFromGround = Mathf.Lerp(RightFootHeightFromGround, anim.GetFloat(RightFootHeightCurveName) / 2, 20 * Time.deltaTime);
            }
            //>>> Raycasts
            Physics.SphereCast(LeftFoot.position + transform.up * RaycastHeight + LeftFootBase_UP.forward * 0.05f, radius, -transform.up, out LeftHitPlaceBase, RaycastMaxDistance, GroundLayers);
            Physics.SphereCast(RightFoot.position + transform.up * RaycastHeight + RightFootBase_UP.forward * 0.05f, radius, -transform.up, out RightHitPlaceBase, RaycastMaxDistance, GroundLayers);

            //>>> Hits Checks
            if (LeftHitPlaceBase.point != Vector3.zero)
            {
                LeftFootPlaceBase.position = LeftHitPlaceBase.point;
                LeftFootPlaceBase.rotation = Quaternion.FromToRotation(transform.up, LeftHitPlaceBase.normal) * transform.rotation;
                LeftHit = true;
            }
            else
            {
                LeftFootPlaceBase.position = LeftFoot.position;
                LeftHit = false;
            }
            if (RightHitPlaceBase.point != Vector3.zero)
            {
                RightFootPlaceBase.position = RightHitPlaceBase.point;
                RightFootPlaceBase.rotation = Quaternion.FromToRotation(transform.up, RightHitPlaceBase.normal) * transform.rotation;

                RightHit = true;
            }
            else
            {
                RightFootPlaceBase.position = RightFoot.position;
                RightHit = false;
            }
            //>>> Correct Foot Height
            LeftFootHeight = FootHeight - Vector3.SignedAngle(LeftFootBase_UP.up, transform.up, transform.right) / 500;
            RightFootHeight = FootHeight - Vector3.SignedAngle(RightFootBase_UP.up, transform.up, transform.right) / 500;
            LeftFootHeight = Mathf.Clamp(LeftFootHeight, -0.2f, 0.2f);
            RightFootHeight = Mathf.Clamp(RightFootHeight, -0.2f, 0.2f);

            //>>> Lerp Positions
            if (LeftHit == true)
            {
                if (LeftHitPlaceBase.point.y < transform.position.y + MaxStepHeight)
                {
                    SmothedLeftFootPosition = Vector3.Lerp(SmothedLeftFootPosition, LeftFootPlaceBase.position + LeftHitPlaceBase.normal * LeftFootHeight + transform.up * LeftFootHeightFromGround, 15 * Time.deltaTime);
                }
                else
                {
                    SmothedLeftFootPosition = Vector3.Lerp(SmothedLeftFootPosition, transform.position + transform.up * FootHeight + transform.up * LeftFootHeightFromGround, 15 * Time.deltaTime);
                }
            }
            else
            {
                SmothedLeftFootPosition = LeftFoot.position;
            }


            if (RightHit == true)
            {
                if (RightHitPlaceBase.point.y < transform.position.y + MaxStepHeight)
                {
                    SmothedRightFootPosition = Vector3.Lerp(SmothedRightFootPosition, RightFootPlaceBase.position + RightHitPlaceBase.normal * RightFootHeight + transform.up * RightFootHeightFromGround, 20 * Time.deltaTime);
                }
                else
                {
                    SmothedRightFootPosition = Vector3.Lerp(SmothedRightFootPosition, transform.position + transform.up * FootHeight + transform.up * RightFootHeightFromGround, 20 * Time.deltaTime);
                }
            }
            else
            {
                SmothedRightFootPosition = RightFoot.position;
            }

            //Calculate Left Foot Rotation
            Vector3 rotAxisLF = Vector3.Cross(Vector3.up, LeftHitPlaceBase.normal);
            float angleLF = Vector3.Angle(Vector3.up, LeftHitPlaceBase.normal);
            Quaternion rotLF = Quaternion.AngleAxis(angleLF * GlobalWeight, rotAxisLF);
            LeftFootPlaceBase.rotation = rotLF;

            //Smooth Rotation
            SmothedLeftFootRotation = Quaternion.Lerp(SmothedLeftFootRotation, LeftFootPlaceBase.rotation, 20 * Time.deltaTime);

            //Calculate Right Foot Rotation
            Vector3 rotAxisRF = Vector3.Cross(Vector3.up, RightHitPlaceBase.normal);
            float angleRF = Vector3.Angle(Vector3.up, RightHitPlaceBase.normal);
            Quaternion rotRF = Quaternion.AngleAxis(angleRF * GlobalWeight, rotAxisRF);
            RightFootPlaceBase.rotation = rotRF;

            //Smooth Rotation
            SmothedRightFootRotation = Quaternion.Lerp(SmothedRightFootRotation, RightFootPlaceBase.rotation, 20 * Time.deltaTime);


            //>>> Rotation Weight
            if (LeftFootHeightFromGround < 0.3f)
            {
                LeftFootRotationWeight = Mathf.Lerp(LeftFootRotationWeight, 1, 8 * Time.deltaTime);
            }
            else
            {
                LeftFootRotationWeight = Mathf.Lerp(LeftFootRotationWeight, 0, 1 * Time.deltaTime);
            }

            if (RightFootHeightFromGround < 0.3f)
            {
                RightFootRotationWeight = Mathf.Lerp(RightFootRotationWeight, 1, 8 * Time.deltaTime);
            }
            else
            {
                RightFootRotationWeight = Mathf.Lerp(RightFootRotationWeight, 0, 1 * Time.deltaTime);
            }

            //>>> Smooth Transition to IK/FK
            if (SmoothIKTransition)
            {
                TransitionIKtoFKWeight = Mathf.Lerp(TransitionIKtoFKWeight, 1, SpeedInTransition * Time.deltaTime);
            }
            else
            {
                TransitionIKtoFKWeight = Mathf.Lerp(TransitionIKtoFKWeight, 0, SpeedOutTransition * Time.deltaTime);
            }
        }


        RaycastHit HitGroundBodyPlacement;
        [HideInInspector] public float LastBodyPositionY;
        [HideInInspector] public Vector3 NewAnimationBodyPosition;
        private float BodyPositionOffset;
        [HideInInspector] public float Animation_Y_BodyPosition; // Real body position without changes
        private float GroundAngle;
        private void BodyPlacement()
        {

            Physics.SphereCast(transform.position + transform.up * RaycastDistanceToGround, GroundCheckRadius, -transform.up, out HitGroundBodyPlacement, RaycastDistanceToGround + 0.2f, GroundLayers);
            if (HitGroundBodyPlacement.point != Vector3.zero) TheresGroundBelow = true; else TheresGroundBelow = false;
            GroundAngle = Vector3.Angle(Vector3.up, HitGroundBodyPlacement.normal);
            if (KeepCharacterOnGround)
            {
                //Limit Body Height Position
                BodyHeightPosition = Mathf.Clamp(BodyHeightPosition, MinBodyHeightPosition, MaxBodyPositionHeight);

                //Ground Checker
                if (TheresGroundBelow)
                {
                    // keeps the character's body on the ground.
                    float GroundPosition = HitGroundBodyPlacement.point.y - BodyHeightPosition;
                    float SmoothedGroundNewPosition = Mathf.Lerp(transform.position.y, GroundPosition, Force * Time.fixedDeltaTime);
                    Vector3 CharacterNewPosition = new Vector3(transform.position.x, SmoothedGroundNewPosition, transform.position.z);
                    transform.position = CharacterNewPosition;
                }

            }

            if (TheresGroundBelow && IsInvoking("DisableBlock") == false && BlockBodyPositioning == true)
            {
                Invoke("DisableBlock", 0.5f);
            }

            // >>>> BODY PLACEMENT 
            if (EnableDynamicBodyPlacing && BlockBodyPositioning == false)
            {
                // Animator Center of Mass Position Changer
                if (LeftHitPlaceBase.point == Vector3.zero || RightHitPlaceBase.point == Vector3.zero || LastBodyPositionY == 0) { LastBodyPositionY = Animation_Y_BodyPosition; BodyPositionOffset = 0; NewAnimationBodyPosition = anim.bodyPosition; return; }

                float leftOffsetBodyPosition = LeftHitPlaceBase.point.y - transform.position.y - RightFootHeightFromGround / 2;
                float rightOffsetBodyPosition = RightHitPlaceBase.point.y - transform.position.y - LeftFootHeightFromGround / 2;

                BodyPositionOffset = (leftOffsetBodyPosition < rightOffsetBodyPosition) ? leftOffsetBodyPosition : rightOffsetBodyPosition;
                BodyPositionOffset = Mathf.Clamp(BodyPositionOffset, -MaxBodyCrouchHeight, 0);

                float force = UpAndDownForce + (GroundAngle / 20);
                NewAnimationBodyPosition = anim.bodyPosition + transform.up * BodyPositionOffset;
                NewAnimationBodyPosition.y = Mathf.Lerp(LastBodyPositionY, NewAnimationBodyPosition.y, force * Time.deltaTime);

                float dist = Mathf.Abs(Animation_Y_BodyPosition - LastBodyPositionY);
                if (JustCalculateBodyPosition == false && dist < 1)
                {
                    //Apply animator center of mass position
                    anim.bodyPosition = NewAnimationBodyPosition;
                }

                LastBodyPositionY = anim.bodyPosition.y;
            }
            else
            {
                //if (!TheresGroundBelow || BlockBodyPositioning) return;
                /* NewAnimationBodyPosition = anim.bodyPosition + transform.up * BodyPositionOffset;
                 NewAnimationBodyPosition.y = Mathf.Lerp(LastBodyPositionY, Animation_Y_BodyPosition, UpAndDownForce * Time.deltaTime);
                 anim.bodyPosition = NewAnimationBodyPosition;
                 LastBodyPositionY = anim.bodyPosition.y;
                */
                BodyPositionOffset = 0;
                NewAnimationBodyPosition = anim.bodyPosition;
                //anim.bodyPosition = NewAnimationBodyPosition;
                LastBodyPositionY = anim.bodyPosition.y;
            }
        }
        void DisableBlock()
        {
            BlockBodyPositioning = false;
            LastBodyPositionY = Animation_Y_BodyPosition;
        }
        public Vector3 GetCalculatedAnimatorCenterOfMass()
        {
            return NewAnimationBodyPosition;
        }

        public void FootIKSmoothDisable(bool enabled)
        {
            SmoothIKTransition = enabled;
        }
        public void IKBodyPlacingDisable(bool enabled)
        {
            EnableDynamicBodyPlacing = enabled;

            // Reset body placement positions to prevent glitches
            anim.logWarnings = false; // Disable animator warnings
            BodyPositionOffset = 0;
            NewAnimationBodyPosition = anim.bodyPosition;
            LastBodyPositionY = anim.bodyPosition.y;
            anim.logWarnings = true; // Reenable animator warnings

        }
        private void OnAnimatorIK(int layerIndex)
        {


            if (Vector3.Angle(transform.up, Vector3.up) > 30 && EnableFootPlacement)
            {
                SmoothIKTransition = false;
                //Debug.LogWarning("JU Foot Placement is not supported at certain angles, it is convenient to turn it off when the character's up axis is in a different direction from the world up axis.");
            }

            if (layerIndex == 0)
            {
                FootPlacementPositions();

                Animation_Y_BodyPosition = anim.bodyPosition.y;
                if (TransitionIKtoFKWeight < 0.1f || GlobalWeight < 0.01f || RightHitPlaceBase.point == Vector3.zero || RightHitPlaceBase.point == Vector3.zero) return;
                if (EnableFootPlacement == true)
                {
                    //Get position before IK Correction
                    AnimationLeftFootPositionY = transform.position.y - (LeftFoot.position.y - FootHeight);
                    AnimationRightFootPositionY = transform.position.y - (RightFoot.position.y - FootHeight);



                    AnimationLeftFootPositionY = Mathf.Abs(AnimationLeftFootPositionY);
                    AnimationRightFootPositionY = Mathf.Abs(AnimationRightFootPositionY);

                    AnimationLeftFootPositionY = Mathf.Clamp(AnimationLeftFootPositionY, 0, 1);
                    AnimationRightFootPositionY = Mathf.Clamp(AnimationRightFootPositionY, 0, 1);

                    if (Vector3.Angle(transform.up, Vector3.up) < 40)
                    {
                        BodyPlacement();
                    }

                    if (LeftHit == true && LeftHitPlaceBase.point.y < transform.position.y + RaycastHeight)
                    {

                        Vector3 pos = new Vector3(LeftFoot.position.x, SmothedLeftFootPosition.y, LeftFoot.position.z);
                        anim.SetIKPosition(AvatarIKGoal.LeftFoot, pos);
                        anim.SetIKPositionWeight(AvatarIKGoal.LeftFoot, GlobalWeight * TransitionIKtoFKWeight);

                        anim.SetIKRotationWeight(AvatarIKGoal.LeftFoot, GlobalWeight * TransitionIKtoFKWeight * LeftFootRotationWeight);
                        anim.SetIKRotation(AvatarIKGoal.LeftFoot, SmothedLeftFootRotation * anim.GetIKRotation(AvatarIKGoal.LeftFoot));
                    }

                    if (RightHit == true && RightHitPlaceBase.point.y < transform.position.y + RaycastHeight)
                    {
                        Vector3 pos = new Vector3(RightFoot.position.x, SmothedRightFootPosition.y, RightFoot.position.z);
                        anim.SetIKPosition(AvatarIKGoal.RightFoot, pos);
                        anim.SetIKPositionWeight(AvatarIKGoal.RightFoot, GlobalWeight * TransitionIKtoFKWeight);

                        anim.SetIKRotationWeight(AvatarIKGoal.RightFoot, GlobalWeight * TransitionIKtoFKWeight * RightFootRotationWeight);
                        anim.SetIKRotation(AvatarIKGoal.RightFoot, SmothedRightFootRotation * anim.GetIKRotation(AvatarIKGoal.RightFoot));
                    }

                }
            }
        }

        // GIZMOS
#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (LeftFoot != null && RightFoot != null && EnableFootPlacement == true)
            {
                GUIStyle TextStyle = JUTPSEditor.CustomEditorStyles.Title();

                //Disc
                Handles.color = new Color(1, 1, 1, 0.3f);
                Handles.DrawWireDisc(transform.position, transform.up, 0.6f);
                Handles.DrawDottedLine(transform.position - transform.forward * 0.6f, transform.position + transform.forward * 0.6f, 10);
                Handles.DrawDottedLine(transform.position - transform.right * 0.6f, transform.position + transform.right * 0.6f, 10);



                //Draw Step Limit Disc
                Handles.color = new Color(1, 0.2f, 0.2f, 0.5f);
                Handles.DrawWireDisc(transform.position + transform.up * MaxStepHeight, transform.up, 0.3f);

                //Draw Step Limit Disc Lines
                Handles.DrawDottedLine(transform.position + transform.up * MaxStepHeight - transform.forward * 0.3f, transform.position + transform.up * MaxStepHeight + transform.forward * 0.3f, 2f);
                Handles.DrawDottedLine(transform.position + transform.up * MaxStepHeight - transform.right * 0.3f, transform.position + transform.up * MaxStepHeight + transform.right * 0.3f, 2f);

                TextStyle.normal.textColor = new Color(1, 0.4f, 0.4f, 1);
                Handles.Label(transform.position + transform.up * (MaxStepHeight + 0.1f) + transform.right * 0.4f, "Step Limit", TextStyle);

                if (UseDynamicFootPlacing)
                {
                    Vector3 leftfootposition = transform.position;
                    leftfootposition = leftfootposition - transform.right * 0.6f;
                    Handles.color = Color.yellow;
                    Handles.DrawDottedLine(leftfootposition, leftfootposition + transform.up * AnimationLeftFootPositionY, 1);
                    TextStyle.normal.textColor = Color.yellow;
                    Handles.Label(leftfootposition + transform.up * AnimationLeftFootPositionY, "LF_Y \n\r" + AnimationLeftFootPositionY.ToString("#0.000"), TextStyle);

                    Vector3 rightfootposition = transform.position;
                    rightfootposition = rightfootposition + transform.right * 0.6f;
                    Handles.color = new Color(0.2f, 0.4f, 1f);
                    Handles.DrawDottedLine(rightfootposition, rightfootposition + transform.up * AnimationRightFootPositionY, 1);
                    TextStyle.normal.textColor = new Color(0.2f, 0.4f, 1f);
                    Handles.Label(rightfootposition + transform.up * AnimationRightFootPositionY, "RF_Y \n\r" + AnimationRightFootPositionY.ToString("#0.000"), TextStyle);
                }
                if (EnableDynamicBodyPlacing && NewAnimationBodyPosition != Vector3.zero)
                {
                    Handles.color = Color.green;

                    TextStyle.normal.textColor = Color.green;
                    Handles.Label(NewAnimationBodyPosition + transform.right * 0.4f + transform.up * 0.1f, "Body Position", TextStyle);

                    Handles.DrawWireDisc(NewAnimationBodyPosition, transform.up, 0.2f);
                    if (LeftHitPlaceBase.point != Vector3.zero)
                        Handles.color = Color.yellow; Handles.DrawDottedLine(NewAnimationBodyPosition - transform.right * 0.2f, LeftHitPlaceBase.point, 1f);
                    if (RightHitPlaceBase.point != Vector3.zero)
                        Handles.color = new Color(0.3f, 0.6f, 1f); Handles.DrawDottedLine(NewAnimationBodyPosition + transform.right * 0.2f, RightHitPlaceBase.point, 1f);
                }
                if (LeftFootPlaceBase != null && RightFootPlaceBase != null && LeftHit == true && RightHit == true)
                {
                    // LEFT
                    Handles.color = Color.yellow;
                    Handles.ArrowHandleCap(0, LeftFootPlaceBase.position, Quaternion.FromToRotation(Vector3.forward, LeftHitPlaceBase.normal), 0.2f, EventType.Repaint);
                    Handles.DrawWireDisc(LeftFootPlaceBase.position, LeftFootPlaceBase.up, radius);

                    //RIGHT
                    Handles.color = new Color(0.2f, 0.4f, 1f);
                    Handles.ArrowHandleCap(0, RightFootPlaceBase.position, Quaternion.FromToRotation(Vector3.forward, RightHitPlaceBase.normal), 0.2f, EventType.Repaint);
                    Handles.DrawWireDisc(RightFootPlaceBase.position, RightFootPlaceBase.up, radius);
                }

                if (LeftHit == false)
                {
                    Gizmos.color = Color.yellow;
                    float distance = RaycastMaxDistance - RaycastHeight;
                    Gizmos.DrawLine(LeftFoot.position + transform.up * RaycastHeight, LeftFoot.position - transform.up * distance);
                    Handles.color = Color.yellow;
                }

                if (RightHit == false)
                {
                    Gizmos.color = new Color(0.2f, 0.4f, 1f);
                    float distance = RaycastMaxDistance - RaycastHeight;
                    Gizmos.DrawLine(RightFoot.position + transform.up * RaycastHeight, RightFoot.position - transform.up * distance);
                    Handles.color = new Color(0.2f, 0.4f, 1f);
                }


            }
            else
            {
                anim = GetComponent<Animator>();
                LeftFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                RightFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot);
            }

            if (KeepCharacterOnGround)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawLine(transform.position + transform.up * RaycastDistanceToGround, transform.position);
                Gizmos.color = Color.white;
                Gizmos.DrawWireSphere(transform.position + transform.up * RaycastDistanceToGround, 0.01f);
                Gizmos.DrawWireSphere(transform.position, 0.01f);

                if (HitGroundBodyPlacement.point != Vector3.zero)
                {
                    Gizmos.DrawWireSphere(HitGroundBodyPlacement.point + transform.up * GroundCheckRadius, GroundCheckRadius);
                }
                else
                {
                    Gizmos.DrawWireSphere(transform.position + transform.up * GroundCheckRadius, GroundCheckRadius);
                }

                Gizmos.color = Color.red;
                Gizmos.DrawWireSphere(transform.position + transform.up * BodyHeightPosition, 0.01f);
                Handles.Label(transform.position + transform.up * BodyHeightPosition, "Body Position");
            }
        }

#endif

    }

}
// CUSTOM EDITOR
#if UNITY_EDITOR
namespace CustomEditors
{

    [CustomEditor(typeof(JUTPS.JUFootPlacement), true)]
    [CanEditMultipleObjects]
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public partial class JUFPPROEditor : Editor
    {
        private static readonly string[] DontInclude = new string[] { "m_Script" };

        // Tabs
        private bool _footPlacementTab = true;
        private bool _raycastTab = true;
        private bool _footSystemTab = true;
        private bool _bodyPlacementTab = true;
        private bool _groundCheckTab = false;
        private bool _debugTab = false;

        // Helper (ícone + texto)
        private GUIContent Icon(string iconName, string text)
        {
            var content = EditorGUIUtility.IconContent(iconName);
            content.text = " " + text;
            return content;
        }

        public override void OnInspectorGUI()
        {
            using JUTPSEditor.JUInspectorScope inspectorScope = new JUTPSEditor.JUInspectorScope();

            serializedObject.Update();

            var toolbarStyle = JUTPSEditor.CustomEditorStyles.Toolbar();


            JUTPSEditor.CustomEditorUtilities.JUTPSTitle("Foot Placement System");


            EditorGUIUtility.SetIconSize(new Vector2(16, 16));


            // FOOT PLACEMENT
             _footPlacementTab = GUILayout.Toggle(
                _footPlacementTab,
                Icon("Animator Icon", "Foot Placement"),
                toolbarStyle);

            if (_footPlacementTab)
            {
                DrawProperty("EnableFootPlacement");
                DrawProperty("AdvancedMode");
            }

            // RAYCAST SETTINGS
            _raycastTab = GUILayout.Toggle(
                _raycastTab,
                Icon("RaycastCollider Icon", "Raycast Settings"),
                toolbarStyle);

            if (_raycastTab)
            {
                DrawProperty("GroundLayers");
                DrawProperty("RaycastMaxDistance");
                DrawProperty("RaycastHeight");
                DrawProperty("radius");
            }

            // FOOT SYSTEM
            _footSystemTab = GUILayout.Toggle(
                _footSystemTab,
                Icon("Avatar Icon", "Foot Placing System"),
                toolbarStyle);

            if (_footSystemTab)
            {
                DrawProperty("FootHeight");
                DrawProperty("MaxStepHeight");
                DrawProperty("UseDynamicFootPlacing");
                DrawProperty("LeftFootHeightCurveName");
                DrawProperty("RightFootHeightCurveName");
                DrawProperty("SmoothIKTransition");
                DrawProperty("SpeedInTransition");
                DrawProperty("SpeedOutTransition");
                DrawProperty("FootHeightMultiplier");
                DrawProperty("GlobalWeight");
            }

            // BODY PLACEMENT
            _bodyPlacementTab = GUILayout.Toggle(
                _bodyPlacementTab,
                Icon("MoveTool", "Dynamic Body Placement"),
                toolbarStyle);

            if (_bodyPlacementTab)
            {
                DrawProperty("EnableDynamicBodyPlacing");
                DrawProperty("UpAndDownForce");
                DrawProperty("MaxBodyCrouchHeight");
                DrawProperty("JustCalculateBodyPosition");
                DrawProperty("KeepCharacterOnGround");
                DrawProperty("RaycastDistanceToGround");
                DrawProperty("BodyHeightPosition");
                DrawProperty("Force");
            }

            // GROUND CHECK
            _groundCheckTab = GUILayout.Toggle(
                _groundCheckTab,
                Icon("Terrain Icon", "Ground Check"),
                toolbarStyle);

            if (_groundCheckTab)
            {
                DrawProperty("TheresGroundBelow");
                DrawProperty("GroundCheckRadius");
            }

            // DEBUG
            _debugTab = GUILayout.Toggle(
                _debugTab,
                Icon("Console.InfoIcon", "Debug"),
                toolbarStyle);

            if (_debugTab)
            {
                DrawProperty("LeftFootHeightFromGround");
                DrawProperty("RightFootHeightFromGround");
                DrawProperty("LeftFootRotationWeight");
                DrawProperty("RightFootRotationWeight");
            }

            // reset icon size
            EditorGUIUtility.SetIconSize(Vector2.zero);

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawProperty(string name)
        {
            var prop = serializedObject.FindProperty(name);
            if (prop != null)
            {
                EditorGUILayout.PropertyField(prop, true);
            }
        }
    }
}
#endif
