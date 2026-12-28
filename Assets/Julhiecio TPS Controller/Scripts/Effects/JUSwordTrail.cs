using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace JUTPS.FX
{
    [AddComponentMenu("JU TPS/FX/JU Sword Trail")]
    public class JUSwordTrail : MonoBehaviour
    {
        public enum TrailTextureMode { Stretch, Tile, DistributePerSegment, RepeatPerSegment }

        [Header("Trail")]
        public Material TrailMaterial;
        public Gradient ColorGradient = CreateDefaultGradient();
        public AnimationCurve WidthCurve = AnimationCurve.Constant(0, 1, 1);
        public float Lifetime = 0.25f;
        public float MinVertexDistance = 0.05f;

        // Extra vertices between each point, makes fast swings smoother.
        [Range(0, 10)] public int Subdivisions = 4;

        public TrailTextureMode TextureMode = TrailTextureMode.Stretch;
        public bool Emitting = true;

        [Header("Alignment")]
        public Vector3 LocalStartPoint = new Vector3(0, 0, -0.5f);
        public Vector3 LocalEndPoint = new Vector3(0, 0, 0.5f);

        // 1 = faces the camera, 0 = follows the blade.
        [Range(0, 1)] public float Billboard;

        private struct TrailPoint
        {
            public Vector3 Position;
            public Vector3 Direction;
            public float BirthTime;
            public float Distance;
            public float SegmentIndex;
            public bool IsStripStart;
        }

        private readonly List<TrailPoint> Points = new List<TrailPoint>();
        private readonly List<TrailPoint> ControlPoints = new List<TrailPoint>();
        private readonly List<TrailPoint> RenderPoints = new List<TrailPoint>();
        private readonly List<Vector3> Vertices = new List<Vector3>();
        private readonly List<Vector2> TextureCoordinates = new List<Vector2>();
        private readonly List<Color> Colors = new List<Color>();
        private readonly List<int> Triangles = new List<int>();

        private Mesh TrailMesh;
        private bool WasEmitting;

        public Vector3 WorldStartPoint => transform.TransformPoint(LocalStartPoint);
        public Vector3 WorldEndPoint => transform.TransformPoint(LocalEndPoint);
        public float BladeLength => Vector3.Distance(WorldStartPoint, WorldEndPoint);

        private void Awake()
        {
            CreateMesh();
        }

        private void FixedUpdate()
        {
            SamplePoint();
        }

        private void LateUpdate()
        {
            RemoveExpiredPoints();
            BuildMesh();
            DrawMesh();
        }

        private void OnDisable()
        {
            Clear();
        }

        private void OnDestroy()
        {
            Destroy(TrailMesh);
        }

        public void Clear()
        {
            Points.Clear();
            WasEmitting = false;

            if (TrailMesh) TrailMesh.Clear();
        }

        #region SAMPLING
        private void SamplePoint()
        {
            if (!Emitting)
            {
                WasEmitting = false;
                return;
            }

            TrailPoint currentPoint = GetCurrentPoint();

            if (!currentPoint.IsStripStart && !HasMovedEnough(Points[Points.Count - 1], currentPoint)) return;

            Points.Add(currentPoint);
            WasEmitting = true;
        }

        private TrailPoint GetCurrentPoint()
        {
            Vector3 bladeStart = WorldStartPoint;
            Vector3 bladeEnd = WorldEndPoint;

            TrailPoint point = new TrailPoint
            {
                Position = (bladeStart + bladeEnd) * 0.5f,
                Direction = (bladeEnd - bladeStart).normalized,
                BirthTime = Time.time,
                IsStripStart = !WasEmitting || Points.Count == 0
            };

            if (Points.Count == 0) return point;

            TrailPoint lastPoint = Points[Points.Count - 1];
            point.Distance = point.IsStripStart ? lastPoint.Distance : lastPoint.Distance + Vector3.Distance(lastPoint.Position, point.Position);
            point.SegmentIndex = lastPoint.SegmentIndex + 1;

            return point;
        }

        private bool HasMovedEnough(TrailPoint lastPoint, TrailPoint currentPoint)
        {
            return GetBladeDistance(lastPoint, currentPoint) >= MinVertexDistance;
        }

        private float GetBladeDistance(TrailPoint fromPoint, TrailPoint toPoint)
        {
            float halfWidth = BladeLength * 0.5f;
            float startDistance = Vector3.Distance(fromPoint.Position - fromPoint.Direction * halfWidth, toPoint.Position - toPoint.Direction * halfWidth);
            float endDistance = Vector3.Distance(fromPoint.Position + fromPoint.Direction * halfWidth, toPoint.Position + toPoint.Direction * halfWidth);

            return Mathf.Max(startDistance, endDistance);
        }

        private void RemoveExpiredPoints()
        {
            int expiredCount = 0;

            while (expiredCount < Points.Count && Time.time - Points[expiredCount].BirthTime >= Lifetime)
            {
                expiredCount++;
            }

            if (expiredCount > 0) Points.RemoveRange(0, expiredCount);
        }
        #endregion

        #region MESH
        private void CreateMesh()
        {
            TrailMesh = new Mesh { name = "Sword Trail" };
            TrailMesh.MarkDynamic();
        }

        private void BuildMesh()
        {
            TrailMesh.Clear();

            BuildRenderPoints();

            if (RenderPoints.Count < 2) return;

            Vertices.Clear();
            TextureCoordinates.Clear();
            Colors.Clear();
            Triangles.Clear();

            Camera viewCamera = Billboard > 0 ? Camera.main : null;
            float bladeLength = BladeLength;

            for (int i = 0; i < RenderPoints.Count; i++)
            {
                TrailPoint point = RenderPoints[i];
                float lifePercent = Mathf.Clamp01((Time.time - point.BirthTime) / Lifetime);
                Vector3 halfWidthOffset = GetWidthDirection(i, viewCamera) * (bladeLength * WidthCurve.Evaluate(lifePercent) * 0.5f);
                Color vertexColor = ColorGradient.Evaluate(lifePercent);
                float textureCoordinate = GetTextureCoordinate(i);

                Vertices.Add(point.Position - halfWidthOffset);
                Vertices.Add(point.Position + halfWidthOffset);
                TextureCoordinates.Add(new Vector2(textureCoordinate, 0));
                TextureCoordinates.Add(new Vector2(textureCoordinate, 1));
                Colors.Add(vertexColor);
                Colors.Add(vertexColor);

                if (i > 0 && !point.IsStripStart)
                {
                    AddSegmentTriangles(i);
                }
            }

            TrailMesh.SetVertices(Vertices);
            TrailMesh.SetUVs(0, TextureCoordinates);
            TrailMesh.SetColors(Colors);
            TrailMesh.SetTriangles(Triangles, 0);
            TrailMesh.RecalculateBounds();
        }

        private void BuildRenderPoints()
        {
            ControlPoints.Clear();
            ControlPoints.AddRange(Points);

            if (Emitting) ControlPoints.Add(GetCurrentPoint());

            RenderPoints.Clear();

            for (int i = 0; i < ControlPoints.Count; i++)
            {
                RenderPoints.Add(ControlPoints[i]);

                bool isConnectedToNext = i < ControlPoints.Count - 1 && !ControlPoints[i + 1].IsStripStart;
                if (isConnectedToNext) AddSmoothedPoints(i);
            }
        }

        private void AddSmoothedPoints(int index)
        {
            TrailPoint startPoint = ControlPoints[index];
            TrailPoint endPoint = ControlPoints[index + 1];

            bool hasPrevious = index > 0 && !startPoint.IsStripStart;
            bool hasNext = index + 2 < ControlPoints.Count && !ControlPoints[index + 2].IsStripStart;

            TrailPoint previousPoint = hasPrevious ? ControlPoints[index - 1] : startPoint;
            TrailPoint nextPoint = hasNext ? ControlPoints[index + 2] : endPoint;

            Vector3 knots;
            knots.x = GetKnotInterval(previousPoint, startPoint);
            knots.y = knots.x + GetKnotInterval(startPoint, endPoint);
            knots.z = knots.y + GetKnotInterval(endPoint, nextPoint);

            for (int step = 1; step <= Subdivisions; step++)
            {
                float percent = (float)step / (Subdivisions + 1);
                float knotTime = Mathf.Lerp(knots.x, knots.y, percent);

                RenderPoints.Add(new TrailPoint
                {
                    Position = CatmullRom(previousPoint.Position, startPoint.Position, endPoint.Position, nextPoint.Position, knots, knotTime),
                    Direction = CatmullRom(previousPoint.Direction, startPoint.Direction, endPoint.Direction, nextPoint.Direction, knots, knotTime).normalized,
                    BirthTime = Mathf.Lerp(startPoint.BirthTime, endPoint.BirthTime, percent),
                    Distance = Mathf.Lerp(startPoint.Distance, endPoint.Distance, percent),
                    SegmentIndex = Mathf.Lerp(startPoint.SegmentIndex, endPoint.SegmentIndex, percent)
                });
            }
        }

        private float GetKnotInterval(TrailPoint fromPoint, TrailPoint toPoint)
        {
            return Mathf.Max(Mathf.Sqrt(GetBladeDistance(fromPoint, toPoint)), 0.0001f);
        }

        private static Vector3 CatmullRom(Vector3 point0, Vector3 point1, Vector3 point2, Vector3 point3, Vector3 knots, float knotTime)
        {
            Vector3 firstA = Vector3.LerpUnclamped(point0, point1, knotTime / knots.x);
            Vector3 secondA = Vector3.LerpUnclamped(point1, point2, (knotTime - knots.x) / (knots.y - knots.x));
            Vector3 thirdA = Vector3.LerpUnclamped(point2, point3, (knotTime - knots.y) / (knots.z - knots.y));

            Vector3 firstB = Vector3.LerpUnclamped(firstA, secondA, knotTime / knots.y);
            Vector3 secondB = Vector3.LerpUnclamped(secondA, thirdA, (knotTime - knots.x) / (knots.z - knots.x));

            return Vector3.LerpUnclamped(firstB, secondB, (knotTime - knots.x) / (knots.y - knots.x));
        }

        private void AddSegmentTriangles(int index)
        {
            int previousStart = (index - 1) * 2;
            int currentStart = index * 2;

            Triangles.Add(previousStart);
            Triangles.Add(currentStart);
            Triangles.Add(previousStart + 1);

            Triangles.Add(previousStart + 1);
            Triangles.Add(currentStart);
            Triangles.Add(currentStart + 1);
        }

        private Vector3 GetWidthDirection(int index, Camera viewCamera)
        {
            TrailPoint point = RenderPoints[index];
            if (!viewCamera) return point.Direction;

            Vector3 billboardDirection = Vector3.Cross(GetTrailDirection(index), viewCamera.transform.position - point.Position).normalized;
            if (billboardDirection == Vector3.zero) return point.Direction;

            if (Vector3.Dot(billboardDirection, point.Direction) < 0) billboardDirection = -billboardDirection;

            return Vector3.Slerp(point.Direction, billboardDirection, Billboard);
        }

        private Vector3 GetTrailDirection(int index)
        {
            bool hasPrevious = index > 0 && !RenderPoints[index].IsStripStart;
            bool hasNext = index < RenderPoints.Count - 1 && !RenderPoints[index + 1].IsStripStart;

            Vector3 previousPosition = hasPrevious ? RenderPoints[index - 1].Position : RenderPoints[index].Position;
            Vector3 nextPosition = hasNext ? RenderPoints[index + 1].Position : RenderPoints[index].Position;

            return nextPosition - previousPosition;
        }

        private float GetTextureCoordinate(int index)
        {
            TrailPoint point = RenderPoints[index];
            TrailPoint headPoint = RenderPoints[RenderPoints.Count - 1];

            switch (TextureMode)
            {
                case TrailTextureMode.Tile:
                    return -point.Distance;

                case TrailTextureMode.DistributePerSegment:
                    float segmentCount = headPoint.SegmentIndex - RenderPoints[0].SegmentIndex;
                    return segmentCount > 0 ? (headPoint.SegmentIndex - point.SegmentIndex) / segmentCount : 0;

                case TrailTextureMode.RepeatPerSegment:
                    return -point.SegmentIndex;

                default:
                    float trailLength = headPoint.Distance - RenderPoints[0].Distance;
                    return trailLength > 0 ? (headPoint.Distance - point.Distance) / trailLength : 0;
            }
        }

        private void DrawMesh()
        {
            if (!TrailMaterial || TrailMesh.vertexCount == 0) return;

            Graphics.DrawMesh(mesh: TrailMesh, matrix: Matrix4x4.identity, material: TrailMaterial, layer: gameObject.layer, camera: null,
                submeshIndex: 0, properties: null, castShadows: ShadowCastingMode.Off, receiveShadows: false);
        }

        private static Gradient CreateDefaultGradient()
        {
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });

            return gradient;
        }
        #endregion

        #region GIZMOS
        private void OnDrawGizmosSelected()
        {
            Color gizmoColor = ColorGradient.Evaluate(0);
            gizmoColor.a = 1;
            Gizmos.color = gizmoColor;

            Gizmos.DrawLine(WorldStartPoint, WorldEndPoint);
        }
        #endregion
    }
}
