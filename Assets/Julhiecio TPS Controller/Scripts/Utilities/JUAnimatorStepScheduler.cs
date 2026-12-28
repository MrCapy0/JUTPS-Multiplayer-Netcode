using System;
using System.Collections.Generic;
using UnityEngine;

namespace JUTPS.Optimization
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    internal static partial class JUAnimatorStepScheduler
    {
        internal readonly struct AnimatorStepRequest
        {
            public readonly Animator Animator;
            public readonly JUDistanceOptimizer.AnimatorState State;
            public readonly float SqrDistance;

            public AnimatorStepRequest(Animator animator, JUDistanceOptimizer.AnimatorState state, float sqrDistance)
            {
                Animator = animator;
                State = state;
                SqrDistance = sqrDistance;
            }
        }

        private static readonly List<JUDistanceOptimizer> optimizers = new List<JUDistanceOptimizer>();
        private static readonly List<AnimatorStepRequest> requests = new List<AnimatorStepRequest>();
        private static readonly Comparison<AnimatorStepRequest> distanceComparison = CompareByDistance;
        private static int lastStepFrame = -1;

        public static void Register(JUDistanceOptimizer optimizer)
        {
            if (!optimizers.Contains(optimizer))
            {
                optimizers.Add(optimizer);
            }
        }

        public static void Unregister(JUDistanceOptimizer optimizer)
        {
            optimizers.Remove(optimizer);
        }

        public static void Step()
        {
            if (lastStepFrame == Time.frameCount) return;

            lastStepFrame = Time.frameCount;

            int maxUpdates = CollectRequests();

            if (requests.Count == 0) return;

            requests.Sort(distanceComparison);

            int updateCount = maxUpdates > 0 ? Mathf.Min(maxUpdates, requests.Count) : requests.Count;

            for (int i = 0; i < updateCount; i++)
            {
                AnimatorStepRequest request = requests[i];

                if (request.Animator == null) continue;

                request.Animator.Update(request.State.Timer);
                request.State.Timer = 0f;
            }

            requests.Clear();
        }

        private static int CollectRequests()
        {
            int maxUpdates = 0;

            for (int i = 0; i < optimizers.Count; i++)
            {
                maxUpdates = Mathf.Max(maxUpdates, optimizers[i].MaxAnimatorUpdatesPerFrame);
                optimizers[i].CollectDueAnimators(requests);
            }

            return maxUpdates;
        }

        private static int CompareByDistance(AnimatorStepRequest a, AnimatorStepRequest b)
        {
            return a.SqrDistance.CompareTo(b.SqrDistance);
        }
    }
}
