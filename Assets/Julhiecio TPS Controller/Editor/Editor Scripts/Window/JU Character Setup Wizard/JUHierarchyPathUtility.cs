#if UNITY_EDITOR

using UnityEngine;

namespace JUTPSEditor
{
    public static class JUHierarchyPathUtility
    {
        public static string GetPath(Transform root, Transform target)
        {
            if (!IsChildPart(root, target)) return string.Empty;

            string path = target.name;

            for (Transform current = target.parent; current != root; current = current.parent)
            {
                path = current.name + "/" + path;
            }

            return path;
        }

        public static Transform FindByPath(Transform root, string path)
        {
            if (root == null || string.IsNullOrEmpty(path)) return null;

            return root.Find(path);
        }

        public static bool IsChildPart(Transform root, Transform target)
        {
            return root != null && target != null && target != root && target.IsChildOf(root);
        }

        public static bool HasUniquePath(Transform root, Transform target)
        {
            return FindByPath(root, GetPath(root, target)) == target;
        }
    }
}

#endif
