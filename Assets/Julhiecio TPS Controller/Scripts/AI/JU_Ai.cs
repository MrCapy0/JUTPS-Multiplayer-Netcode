using UnityEngine;
using UnityEngine.AI;

namespace JU.AI
{
    /// <summary>
    /// Contains utility methods for AI.
    /// </summary>
    public static class JU_Ai
    {
        /// <summary>
        /// Calculate a path inside navmesh.
        /// </summary>
        /// <param name="start">Start point.</param>
        /// <param name="end">Destination.</param>
        /// <param name="path">The navmesh data that will receive the new path.</param>
        /// <returns>Return true if a complete or partial path was found.</returns>
        public static bool CalculatePath(Vector3 start, Vector3 end, NavMeshPath path)
        {
            Debug.Assert(path != null, "Path data can't be null.");

            if ((start - end).magnitude < 0.5f)
            {
                path.ClearCorners();
                return false;
            }

            return NavMesh.CalculatePath(start, end, NavMesh.AllAreas, path);
        }

        /// <summary>
        /// Try get the point inside the navmesh. Will return the same position if couldn't get the point inside navmesh.
        /// </summary>
        /// <param name="point"></param>
        /// <returns></returns>
        public static Vector3 ClosestToNavMesh(Vector3 point)
        {
            for (int i = 1; i < 5; i++)
            {
                // Try find the closest area, but if fail try again with a biggest margin of error.
                // If fail all times so just return the original value.
                float errorMargin = i * 2;
                if (NavMesh.SamplePosition(point, out NavMeshHit hit, errorMargin, NavMesh.AllAreas))
                {
                    return hit.position;
                }
            }

            return point;
        }

        /// <summary>
        /// Try get the point inside the navmesh, return true and the point as result if success. 
        /// Will return false the same position if couldn't get the point inside navmesh.
        /// </summary>
        /// <param name="point">The source point.</param>
        /// <param name="result">The result.</param>
        /// <returns></returns>
        public static bool ClosestToNavMesh(Vector3 point, out Vector3 result)
        {
            for (int i = 1; i < 5; i++)
            {
                // Try find the closest area, but if fail try again with a biggest margin of error.
                // If fail all times so just return the original value.
                float errorMargin = i * 2;
                if (NavMesh.SamplePosition(point, out NavMeshHit hit, errorMargin, NavMesh.AllAreas))
                {
                    result = hit.position;
                    return true;
                }
            }

            result = point;
            return false;
        }
    }
}