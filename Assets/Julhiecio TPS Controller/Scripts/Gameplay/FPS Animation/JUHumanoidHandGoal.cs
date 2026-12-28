using Unity.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace JUTPS.FPSAnimation
{
    // Reads the rotation between the hand bone and the hand IK goal, it is different in each humanoid rig.
    public struct JUHumanoidHandGoal : IAnimationJob
    {
        private TransformStreamHandle RightHand;
        private TransformStreamHandle LeftHand;
        private NativeArray<Quaternion> HandToGoal;

        public static void Read(Animator animator, out Quaternion rightHandToGoal, out Quaternion leftHandToGoal)
        {
            AnimatorCullingMode cullingMode = animator.cullingMode;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            NativeArray<Quaternion> handToGoal = new NativeArray<Quaternion>(2, Allocator.TempJob);
            PlayableGraph graph = PlayableGraph.Create("JU Humanoid Hand Goal");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);

            JUHumanoidHandGoal job = new JUHumanoidHandGoal
            {
                RightHand = animator.BindStreamTransform(animator.GetBoneTransform(HumanBodyBones.RightHand)),
                LeftHand = animator.BindStreamTransform(animator.GetBoneTransform(HumanBodyBones.LeftHand)),
                HandToGoal = handToGoal
            };

            AnimationPlayableOutput output = AnimationPlayableOutput.Create(graph, "Hand Goal", animator);
            output.SetSourcePlayable(AnimationScriptPlayable.Create(graph, job));
            graph.Play();
            graph.Evaluate(0);

            rightHandToGoal = handToGoal[0];
            leftHandToGoal = handToGoal[1];

            graph.Destroy();
            handToGoal.Dispose();
            animator.cullingMode = cullingMode;
        }

        public void ProcessRootMotion(AnimationStream stream)
        {
        }

        public void ProcessAnimation(AnimationStream stream)
        {
            AnimationHumanStream human = stream.AsHuman();

            HandToGoal[0] = Quaternion.Inverse(RightHand.GetRotation(stream)) * human.GetGoalRotationFromPose(AvatarIKGoal.RightHand);
            HandToGoal[1] = Quaternion.Inverse(LeftHand.GetRotation(stream)) * human.GetGoalRotationFromPose(AvatarIKGoal.LeftHand);
        }
    }
}
