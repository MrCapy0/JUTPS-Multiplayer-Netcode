using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JUTPS.WeaponSystem
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
#endif
    public partial class JUTrajectoryPredictionSystem
    {
        private const int StaticObstaclesCopiedPerFrame = 300;
        private const float DynamicRefreshInterval = 2;
        private const float IdleRefreshInterval = 0.25f;
        private const float InputChangeThreshold = 0.0001f;

        private static Scene PredictionScene;
        private static PhysicsScene PredictionPhysics;
        private static Transform StaticRoot;
        private static Transform DynamicRoot;

        private static List<Collider> PendingStaticColliders;
        private static int PendingStaticIndex;

        private static List<Collider> DynamicColliders;
        private static Dictionary<Collider, Transform> DynamicGhosts;
        private static float NextDynamicRefreshTime;

        private static GameObject ProjectileTemplate;
        private static GameObject ProjectileCopy;
        private static Rigidbody ProjectileRigidbody;

        private static Vector3[] PredictedPoints;
        private static int PredictedCount;
        private static bool IsPredicting;
        private static bool HasPrediction;
        private static float LastPredictionTime;
        private static Vector3 LastOrigin;
        private static Vector3 LastImpulse;

        public static void DrawTrajectory(LineRenderer linerenderer, GameObject projectile, Transform ignoredRoot, Vector3 origin, Vector3 impulse, int resolution = 100, int stepsPerFrame = 20)
        {
            if (!PredictionScene.IsValid()) CreatePredictionScene();
            if (CopyStaticObstacles()) return;
            if (projectile != ProjectileTemplate) CreateProjectileCopy(projectile);

            if (!IsPredicting && ShouldStartPrediction(origin, impulse))
            {
                StartPrediction(origin, impulse, ignoredRoot, resolution);
            }

            if (IsPredicting) AdvancePrediction(linerenderer, resolution, stepsPerFrame);
        }

        #region PREDICTION
        private static bool ShouldStartPrediction(Vector3 origin, Vector3 impulse)
        {
            if (!HasPrediction) return true;
            if (Time.time - LastPredictionTime > IdleRefreshInterval) return true;

            return (origin - LastOrigin).sqrMagnitude > InputChangeThreshold || (impulse - LastImpulse).sqrMagnitude > InputChangeThreshold;
        }

        private static void StartPrediction(Vector3 origin, Vector3 impulse, Transform ignoredRoot, int resolution)
        {
            float duration = resolution * Time.fixedDeltaTime;
            float reach = impulse.magnitude / ProjectileRigidbody.mass * duration + 0.5f * Physics.gravity.magnitude * duration * duration;
            SyncDynamicObstacles(origin, reach, ignoredRoot);

            ProjectileRigidbody.position = origin;
            ProjectileRigidbody.rotation = ProjectileTemplate.transform.rotation;
#if UNITY_6000_0_OR_NEWER
            ProjectileRigidbody.linearVelocity = Vector3.zero;
#else
            ProjectileRigidbody.velocity = Vector3.zero;
#endif
            ProjectileRigidbody.angularVelocity = Vector3.zero;
            ProjectileRigidbody.AddForce(impulse, ForceMode.Impulse);

            if (PredictedPoints == null || PredictedPoints.Length < resolution + 1) PredictedPoints = new Vector3[resolution + 1];

            PredictedPoints[0] = origin;
            PredictedCount = 1;
            LastOrigin = origin;
            LastImpulse = impulse;
            IsPredicting = true;
        }

        private static void AdvancePrediction(LineRenderer linerenderer, int resolution, int stepsPerFrame)
        {
            int lastCount = Mathf.Min(PredictedCount + stepsPerFrame, resolution + 1);

            while (PredictedCount < lastCount)
            {
                PredictionPhysics.Simulate(Time.fixedDeltaTime);
                PredictedPoints[PredictedCount] = ProjectileRigidbody.position;
                PredictedCount++;

                if (ProjectileRigidbody.IsSleeping())
                {
                    FinishPrediction(linerenderer);
                    return;
                }
            }

            if (PredictedCount >= resolution + 1) FinishPrediction(linerenderer);
        }

        private static void FinishPrediction(LineRenderer linerenderer)
        {
            linerenderer.useWorldSpace = true;
            linerenderer.positionCount = PredictedCount;
            linerenderer.SetPositions(PredictedPoints);

            IsPredicting = false;
            HasPrediction = true;
            LastPredictionTime = Time.time;
        }
        #endregion

        #region PREDICTION SCENE
        private static void CreatePredictionScene()
        {
            PredictionScene = SceneManager.CreateScene("JUTrajectoryPrediction", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            PredictionPhysics = PredictionScene.GetPhysicsScene();

            StaticRoot = CreateRoot("Static Obstacles");
            DynamicRoot = CreateRoot("Dynamic Obstacles");

            PendingStaticColliders = new List<Collider>();
            PendingStaticIndex = 0;
            DynamicColliders = new List<Collider>();
            DynamicGhosts = new Dictionary<Collider, Transform>();
            NextDynamicRefreshTime = 0;

            ProjectileTemplate = null;
            IsPredicting = false;
            HasPrediction = false;

#if UNITY_2022_2_OR_NEWER
            Collider[] colliders = Object.FindObjectsByType<Collider>(FindObjectsSortMode.None);
#else
            Collider[] colliders = Object.FindObjectsOfType<Collider>();
#endif

            foreach (Collider sourceCollider in colliders)
            {
                if (IsObstacle(sourceCollider) && !sourceCollider.attachedRigidbody) PendingStaticColliders.Add(sourceCollider);
            }
        }

        private static Transform CreateRoot(string rootName)
        {
            GameObject root = new GameObject(rootName);
            SceneManager.MoveGameObjectToScene(root, PredictionScene);
            return root.transform;
        }

        private static bool CopyStaticObstacles()
        {
            int lastIndex = Mathf.Min(PendingStaticIndex + StaticObstaclesCopiedPerFrame, PendingStaticColliders.Count);

            while (PendingStaticIndex < lastIndex)
            {
                Collider sourceCollider = PendingStaticColliders[PendingStaticIndex];
                PendingStaticIndex++;

                if (sourceCollider) CopyCollider(sourceCollider, StaticRoot, sourceCollider.transform.position, sourceCollider.transform.rotation);
            }

            return PendingStaticIndex < PendingStaticColliders.Count;
        }

        private static bool IsObstacle(Collider sourceCollider)
        {
            return sourceCollider.enabled && !sourceCollider.isTrigger && sourceCollider.gameObject.activeInHierarchy;
        }
        #endregion

        #region DYNAMIC OBSTACLES
        private static void SyncDynamicObstacles(Vector3 origin, float radius, Transform ignoredRoot)
        {
            RefreshDynamicColliders(ignoredRoot);

            foreach (Collider sourceCollider in DynamicColliders)
            {
                if (!sourceCollider) continue;

                bool isRelevant = IsObstacle(sourceCollider) && (sourceCollider.transform.position - origin).sqrMagnitude <= radius * radius;

                if (!DynamicGhosts.TryGetValue(sourceCollider, out Transform ghost))
                {
                    if (!isRelevant) continue;

                    ghost = CreateDynamicGhost(sourceCollider);
                    DynamicGhosts.Add(sourceCollider, ghost);
                }

                if (!ghost) continue;

                if (ghost.gameObject.activeSelf != isRelevant) ghost.gameObject.SetActive(isRelevant);
                if (isRelevant) ghost.SetPositionAndRotation(sourceCollider.transform.position, sourceCollider.transform.rotation);
            }
        }

        private static void RefreshDynamicColliders(Transform ignoredRoot)
        {
            if (Time.time < NextDynamicRefreshTime) return;

            NextDynamicRefreshTime = Time.time + DynamicRefreshInterval;
            DynamicColliders.Clear();

#if UNITY_2022_2_OR_NEWER
            Rigidbody[] bodies = Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None);
#else
            Rigidbody[] bodies = Object.FindObjectsOfType<Rigidbody>();
#endif

            foreach (Rigidbody body in bodies)
            {
                if (body.gameObject.scene == PredictionScene) continue;
                if (ignoredRoot && body.transform.IsChildOf(ignoredRoot)) continue;

                foreach (Collider bodyCollider in body.GetComponentsInChildren<Collider>())
                {
                    if (bodyCollider.attachedRigidbody == body && !bodyCollider.isTrigger) DynamicColliders.Add(bodyCollider);
                }
            }

            RemoveDestroyedGhosts();
        }

        private static void RemoveDestroyedGhosts()
        {
            List<Collider> destroyedColliders = new List<Collider>();

            foreach (KeyValuePair<Collider, Transform> pair in DynamicGhosts)
            {
                if (pair.Key) continue;

                if (pair.Value) Object.Destroy(pair.Value.gameObject);
                destroyedColliders.Add(pair.Key);
            }

            foreach (Collider destroyedCollider in destroyedColliders)
            {
                DynamicGhosts.Remove(destroyedCollider);
            }
        }

        private static Transform CreateDynamicGhost(Collider sourceCollider)
        {
            Transform ghost = CopyCollider(sourceCollider, DynamicRoot, sourceCollider.transform.position, sourceCollider.transform.rotation);
            if (!ghost) return null;

            ghost.gameObject.AddComponent<Rigidbody>().isKinematic = true;
            return ghost;
        }
        #endregion

        #region PROJECTILE
        private static void CreateProjectileCopy(GameObject projectile)
        {
            if (ProjectileCopy) Object.Destroy(ProjectileCopy);

            ProjectileTemplate = projectile;
            ProjectileCopy = new GameObject(projectile.name);
            ProjectileCopy.layer = projectile.layer;
            SceneManager.MoveGameObjectToScene(ProjectileCopy, PredictionScene);

            Quaternion inverseRotation = Quaternion.Inverse(projectile.transform.rotation);

            foreach (Collider sourceCollider in projectile.GetComponentsInChildren<Collider>())
            {
                if (sourceCollider.isTrigger) continue;

                Vector3 localPosition = inverseRotation * (sourceCollider.transform.position - projectile.transform.position);
                CopyCollider(sourceCollider, ProjectileCopy.transform, localPosition, inverseRotation * sourceCollider.transform.rotation);
            }

            ProjectileRigidbody = ProjectileCopy.AddComponent<Rigidbody>();
            IsPredicting = false;
            HasPrediction = false;

            if (!projectile.TryGetComponent(out Rigidbody sourceRigidbody)) return;

            ProjectileRigidbody.mass = sourceRigidbody.mass;
            ProjectileRigidbody.useGravity = sourceRigidbody.useGravity;
            ProjectileRigidbody.collisionDetectionMode = sourceRigidbody.collisionDetectionMode;
#if UNITY_6000_0_OR_NEWER
            ProjectileRigidbody.linearDamping = sourceRigidbody.linearDamping;
            ProjectileRigidbody.angularDamping = sourceRigidbody.angularDamping;
#else
            ProjectileRigidbody.drag = sourceRigidbody.drag;
            ProjectileRigidbody.angularDrag = sourceRigidbody.angularDrag;
#endif
        }
        #endregion

        #region COLLIDER COPY
        private static Transform CopyCollider(Collider sourceCollider, Transform parent, Vector3 localPosition, Quaternion localRotation)
        {
            GameObject copy = new GameObject(sourceCollider.name);
            copy.layer = sourceCollider.gameObject.layer;
            copy.transform.SetParent(parent, false);
            copy.transform.localPosition = localPosition;
            copy.transform.localRotation = localRotation;
            copy.transform.localScale = sourceCollider.transform.lossyScale;

            Collider copiedCollider = null;

            switch (sourceCollider)
            {
                case BoxCollider sourceBox:
                    BoxCollider copiedBox = copy.AddComponent<BoxCollider>();
                    copiedBox.center = sourceBox.center;
                    copiedBox.size = sourceBox.size;
                    copiedCollider = copiedBox;
                    break;

                case SphereCollider sourceSphere:
                    SphereCollider copiedSphere = copy.AddComponent<SphereCollider>();
                    copiedSphere.center = sourceSphere.center;
                    copiedSphere.radius = sourceSphere.radius;
                    copiedCollider = copiedSphere;
                    break;

                case CapsuleCollider sourceCapsule:
                    CapsuleCollider copiedCapsule = copy.AddComponent<CapsuleCollider>();
                    copiedCapsule.center = sourceCapsule.center;
                    copiedCapsule.radius = sourceCapsule.radius;
                    copiedCapsule.height = sourceCapsule.height;
                    copiedCapsule.direction = sourceCapsule.direction;
                    copiedCollider = copiedCapsule;
                    break;

                case MeshCollider sourceMesh:
                    MeshCollider copiedMesh = copy.AddComponent<MeshCollider>();
                    copiedMesh.sharedMesh = sourceMesh.sharedMesh;
                    copiedMesh.convex = sourceMesh.convex;
                    copiedCollider = copiedMesh;
                    break;

                case TerrainCollider sourceTerrain:
                    TerrainCollider copiedTerrain = copy.AddComponent<TerrainCollider>();
                    copiedTerrain.terrainData = sourceTerrain.terrainData;
                    copiedCollider = copiedTerrain;
                    break;
            }

            if (!copiedCollider)
            {
                Object.Destroy(copy);
                return null;
            }

            copiedCollider.sharedMaterial = sourceCollider.sharedMaterial;
            return copy.transform;
        }
        #endregion
    }
}
