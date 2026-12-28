#if UNITY_EDITOR

using System.Collections.Generic;
using JUTPS;
using JUTPS.FX;
using JUTPS.ItemSystem;
using JUTPS.WeaponSystem;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace JUTPSEditor
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static partial class JUItemSceneHandles
    {
        private static readonly Color LeftHandColor = new Color(0.3f, 1, 0.3f, 0.7f);
        private static readonly Color RightHandColor = new Color(0.3f, 0.5f, 1, 0.7f);
        private static readonly Color ShootPositionColor = new Color(1, 0.35f, 0.3f);
        private static readonly Color BulletShellColor = new Color(1, 0.8f, 0.3f);
        private static readonly Color DamagerColor = new Color(1, 0.3f, 0.3f);
        private static readonly Color TrailStartColor = new Color(0.3f, 0.8f, 1);
        private static readonly Color TrailEndColor = new Color(1, 0.6f, 0.2f);
        private static readonly Color GhostPartColor = new Color(1, 0.6f, 0.2f, 0.45f);

        private static readonly BoxBoundsHandle DamagerBoundsHandle = new BoxBoundsHandle();

        #region POINTS
        public static bool DrawPoints(GameObject itemObject, List<JUItemPoint> points, ref JUItemPoint selectedPoint)
        {
            bool isRightHand = IsOppositeHandRight(itemObject);

            foreach (JUItemPoint point in points)
            {
                if (!TryGetWorldPose(itemObject, point, out Pose worldPose)) continue;

                bool isSelected = point == selectedPoint;
                bool isClicked = IsHandPoint(point) ? DrawHandButton(worldPose, point, isRightHand, isSelected) : DrawPointButton(worldPose, point, isSelected);

                if (isClicked) selectedPoint = point;
                if (point == JUItemPoint.Damager && !isSelected) DrawDamagerBox(JUItemPointUtility.GetDamager(itemObject));
            }

            DrawTrailLine(itemObject, points);

            if (selectedPoint == JUItemPoint.None || !points.Contains(selectedPoint)) return false;

            if (JUWizardSceneHandles.IsReleaseKeyPressed())
            {
                selectedPoint = JUItemPoint.None;
                return false;
            }

            return EditPoint(itemObject, selectedPoint);
        }

        private static bool IsHandPoint(JUItemPoint point)
        {
            return point == JUItemPoint.OppositeHand || point == JUItemPoint.MagazineHand || point == JUItemPoint.SlideHand;
        }

        private static bool IsOppositeHandRight(GameObject itemObject)
        {
            JUHoldableItem holdableItem = itemObject.GetComponent<JUHoldableItem>();
            return holdableItem != null && holdableItem.IsLeftHandItem;
        }

        private static bool TryGetWorldPose(GameObject itemObject, JUItemPoint point, out Pose worldPose)
        {
            worldPose = Pose.identity;

            if (JUItemPointUtility.IsTrailPoint(point))
            {
                JUSwordTrail swordTrail = JUItemPointUtility.GetSwordTrail(itemObject);
                if (swordTrail == null) return false;

                worldPose = new Pose(JUItemPointUtility.GetTrailPoint(swordTrail, point), swordTrail.transform.rotation);
                return true;
            }

            Transform pointTransform = JUItemPointUtility.GetPointTransform(itemObject, point);
            if (pointTransform == null) return false;

            worldPose = new Pose(pointTransform.position, pointTransform.rotation);
            return true;
        }

        private static bool DrawHandButton(Pose worldPose, JUItemPoint point, bool isRightHand, bool isSelected)
        {
            Mesh handMesh = JUGizmoDrawer.GetJUGizmoDefaultMesh(JUGizmoDrawer.DrawMesh.Hand);
            if (handMesh == null) return DrawPointButton(worldPose, point, isSelected);

            Color handColor = isRightHand ? RightHandColor : LeftHandColor;
            return JUWizardSceneHandles.DrawMeshButton(handMesh, GetHandMatrix(worldPose, isRightHand), worldPose.position, GetPointName(point), handColor, isSelected);
        }

        private static bool DrawPointButton(Pose worldPose, JUItemPoint point, bool isSelected)
        {
            bool hasArrow = point == JUItemPoint.ShootPosition || point == JUItemPoint.BulletShell;
            return JUWizardSceneHandles.DrawPointButton(worldPose, GetPointName(point), GetPointColor(point), isSelected, hasArrow);
        }

        private static string GetPointName(JUItemPoint point)
        {
            return ObjectNames.NicifyVariableName(point.ToString());
        }

        private static void DrawTrailLine(GameObject itemObject, List<JUItemPoint> points)
        {
            if (!points.Contains(JUItemPoint.SwordTrailStart) || Event.current.type != EventType.Repaint) return;

            JUSwordTrail swordTrail = JUItemPointUtility.GetSwordTrail(itemObject);
            if (swordTrail == null) return;

            using (new Handles.DrawingScope(TrailStartColor))
            {
                Handles.DrawDottedLine(swordTrail.WorldStartPoint, swordTrail.WorldEndPoint, 4);
            }
        }

        private static Color GetPointColor(JUItemPoint point)
        {
            switch (point)
            {
                case JUItemPoint.ShootPosition: return ShootPositionColor;
                case JUItemPoint.BulletShell: return BulletShellColor;
                case JUItemPoint.Damager: return DamagerColor;
                case JUItemPoint.SwordTrailStart: return TrailStartColor;
                case JUItemPoint.SwordTrailEnd: return TrailEndColor;
                default: return Color.white;
            }
        }
        #endregion

        #region EDIT
        private static bool EditPoint(GameObject itemObject, JUItemPoint point)
        {
            if (JUItemPointUtility.IsTrailPoint(point))
            {
                return EditTrailPoint(itemObject, point);
            }

            Transform pointTransform = JUItemPointUtility.GetPointTransform(itemObject, point);
            if (pointTransform == null) return false;

            bool hasResizedDamager = point == JUItemPoint.Damager && EditDamagerSize(pointTransform.GetComponent<BoxCollider>());

            Vector3 position = pointTransform.position;
            Quaternion rotation = pointTransform.rotation;

            if (!JUWizardSceneHandles.EditPose(ref position, ref rotation, canRotate: true)) return hasResizedDamager;

            Undo.RecordObject(pointTransform, "Move Item Point");
            pointTransform.SetPositionAndRotation(position, rotation);
            PrefabUtility.RecordPrefabInstancePropertyModifications(pointTransform);

            return true;
        }

        private static bool EditTrailPoint(GameObject itemObject, JUItemPoint point)
        {
            JUSwordTrail swordTrail = JUItemPointUtility.GetSwordTrail(itemObject);
            if (swordTrail == null) return false;

            Vector3 worldPoint = JUItemPointUtility.GetTrailPoint(swordTrail, point);
            Quaternion handleRotation = swordTrail.transform.rotation;

            if (!JUWizardSceneHandles.EditPose(ref worldPoint, ref handleRotation, canRotate: false)) return false;

            JUItemPointUtility.SetTrailPoint(itemObject, swordTrail, point, itemObject.transform.InverseTransformPoint(worldPoint));
            return true;
        }

        private static bool EditDamagerSize(BoxCollider damagerCollider)
        {
            if (damagerCollider == null) return false;

            using (new Handles.DrawingScope(DamagerColor, damagerCollider.transform.localToWorldMatrix))
            {
                DamagerBoundsHandle.center = damagerCollider.center;
                DamagerBoundsHandle.size = damagerCollider.size;

                EditorGUI.BeginChangeCheck();
                DamagerBoundsHandle.DrawHandle();
                if (!EditorGUI.EndChangeCheck()) return false;
            }

            Undo.RecordObject(damagerCollider, "Resize Damager");
            damagerCollider.size = DamagerBoundsHandle.size;
            PrefabUtility.RecordPrefabInstancePropertyModifications(damagerCollider);

            return true;
        }

        private static void DrawDamagerBox(Damager damager)
        {
            BoxCollider damagerCollider = damager != null ? damager.GetComponent<BoxCollider>() : null;
            if (damagerCollider == null || Event.current.type != EventType.Repaint) return;

            using (new Handles.DrawingScope(DamagerColor, damagerCollider.transform.localToWorldMatrix))
            {
                Handles.DrawWireCube(damagerCollider.center, damagerCollider.size);
            }
        }
        #endregion

        #region RELOAD PREVIEW
        public static string GetReloadStep(JUWeaponReloadAnimation reloadAnimation, float reloadTime)
        {
            if (reloadTime < reloadAnimation.GetRemoveMagazineTime()) return "Reaching the magazine";
            if (reloadTime < reloadAnimation.DropMagazineTime) return "Pulling the old magazine out";
            if (reloadTime < reloadAnimation.TakeNewMagazineTime) return "Old magazine dropped";
            if (reloadTime < reloadAnimation.GetInsertMagazineTime()) return "Inserting the new magazine";

            return "New magazine inserted";
        }

        // Same timing of the JUCharacterReloadIK.
        public static void DrawReloadPreview(GameObject itemObject, JUWeaponReloadAnimation reloadAnimation, float reloadTime, float reloadLength)
        {
            if (Event.current.type != EventType.Repaint) return;

            bool isRightHand = IsOppositeHandRight(itemObject);

            if (reloadAnimation.HasMagazine)
            {
                DrawMagazinePreview(reloadAnimation, reloadTime, reloadLength, isRightHand);
            }

            if (reloadAnimation.Slide != null && reloadAnimation.EnablePullSlideOnReload)
            {
                DrawSlidePreview(reloadAnimation, reloadTime, isRightHand);
            }
        }

        private static void DrawMagazinePreview(JUWeaponReloadAnimation reloadAnimation, float reloadTime, float reloadLength, bool isRightHand)
        {
            float removeTime = reloadAnimation.GetRemoveMagazineTime();
            float insertTime = reloadAnimation.GetInsertMagazineTime();
            float removeEndTime = removeTime + reloadAnimation.MagazineRemoveDuration / reloadLength;
            float insertStartTime = insertTime - reloadAnimation.MagazineInsertDuration / reloadLength;

            bool isHoldingOldMagazine = reloadTime >= removeTime && reloadTime < reloadAnimation.DropMagazineTime;
            bool isHoldingNewMagazine = reloadTime >= reloadAnimation.TakeNewMagazineTime && reloadTime < insertTime;
            Vector3 handOffset = Vector3.zero;

            if (reloadTime < reloadAnimation.TakeNewMagazineTime)
            {
                if (reloadAnimation.EnableMagazineRemoveMovement && reloadTime >= removeTime)
                {
                    handOffset = reloadAnimation.GetMagazineRemoveOffset(Mathf.SmoothStep(0, 1, Mathf.InverseLerp(removeTime, removeEndTime, reloadTime)));
                }
            }
            else if (reloadAnimation.EnableMagazineInsertMovement)
            {
                handOffset = reloadAnimation.GetMagazineInsertOffset(Mathf.SmoothStep(0, 1, Mathf.InverseLerp(insertStartTime, insertTime, reloadTime)));
            }

            if (isHoldingOldMagazine || isHoldingNewMagazine)
            {
                DrawPartGhost(reloadAnimation.Magazine, handOffset);
            }

            float handWeight = reloadAnimation.MagazineHandWeight.Evaluate(reloadTime);
            Transform magazineHand = reloadAnimation.MagazineHandPosition;

            DrawHandGhost(new Pose(magazineHand.position + handOffset, magazineHand.rotation), isRightHand, handWeight);
        }

        private static void DrawSlidePreview(JUWeaponReloadAnimation reloadAnimation, float reloadTime, bool isRightHand)
        {
            float pullSlideTime = Mathf.InverseLerp(reloadAnimation.ReloadPullSlideStart, reloadAnimation.ReloadPullSlideEnd, reloadTime);
            if (pullSlideTime <= 0 || pullSlideTime >= 1) return;

            Transform slide = reloadAnimation.Slide;
            Vector3 localPullDirection = GetSlideDirection(reloadAnimation.SlideMovementAxis) * reloadAnimation.PullSlideDistance * reloadAnimation.SlideMovement.Evaluate(pullSlideTime);
            Vector3 pullOffset = slide.parent != null ? slide.parent.TransformVector(-localPullDirection) : -localPullDirection;

            DrawPartGhost(slide, pullOffset);

            Transform slideHand = reloadAnimation.SlideHandPosition;
            if (slideHand == null) return;

            DrawHandGhost(new Pose(slideHand.position, slideHand.rotation), isRightHand, reloadAnimation.SlideHandWeight.Evaluate(pullSlideTime));
        }

        private static Vector3 GetSlideDirection(Weapon.Axis slideAxis)
        {
            switch (slideAxis)
            {
                case Weapon.Axis.X: return Vector3.right;
                case Weapon.Axis.Y: return Vector3.up;
                default: return Vector3.forward;
            }
        }

        private static void DrawHandGhost(Pose worldPose, bool isRightHand, float weight)
        {
            Mesh handMesh = JUGizmoDrawer.GetJUGizmoDefaultMesh(JUGizmoDrawer.DrawMesh.Hand);
            if (handMesh == null || weight < 0.01f) return;

            Color handColor = isRightHand ? RightHandColor : LeftHandColor;
            handColor.a *= weight;

            JUWizardSceneHandles.DrawSolidMesh(handMesh, GetHandMatrix(worldPose, isRightHand), handColor);
        }

        private static void DrawPartGhost(Transform part, Vector3 worldOffset)
        {
            JUWizardSceneHandles.DrawPartGhost(part, Matrix4x4.Translate(worldOffset), GhostPartColor);
        }
        #endregion

        #region MESHES
        private static Matrix4x4 GetHandMatrix(Pose worldPose, bool isRightHand)
        {
            return Matrix4x4.TRS(worldPose.position, worldPose.rotation, isRightHand ? new Vector3(-1, 1, 1) : Vector3.one);
        }
        #endregion
    }
}

#endif
