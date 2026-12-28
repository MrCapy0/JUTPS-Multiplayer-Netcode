#if UNITY_EDITOR

using System.Collections.Generic;
using UnityEngine;

namespace JUTPSEditor
{
    public class JUWheelParts
    {
        public JUWheelEntry Entry;
        public Transform Mesh;
        public WheelCollider Collider;

        public Transform Visual => JUVehicleWheelUtility.GetWheelVisual(Mesh);
    }

    public class JUVehicleParts
    {
        public readonly GameObject Vehicle;
        public readonly List<JUWheelParts> Wheels = new List<JUWheelParts>();
        public readonly List<string> MissingWheelPaths = new List<string>();

        public readonly Transform SteeringWheel;
        public readonly Transform PedalBar;
        public readonly Transform LeftPedal;
        public readonly Transform RightPedal;
        public readonly Transform TailStrike;
        public readonly Transform WheelieVisualPivot;
        public readonly Transform FrontFork;
        public readonly Transform Swingarm;

        public Transform SteeringPivot;
        public Transform SwingarmPivot;

        public JUWheelParts FrontWheel => FindWheelOnAxle(0);
        public JUWheelParts RearWheel => Wheels.Count > 0 ? FindWheelOnAxle(Wheels[Wheels.Count - 1].Entry.AxleIndex) : null;

        public JUVehicleParts(GameObject vehicle, JUVehicleSetupProfile profile)
        {
            Vehicle = vehicle;
            Transform root = vehicle.transform;

            SteeringWheel = JUVehicleStructureUtility.FindPart(root, profile.Parts.SteeringWheel);
            PedalBar = JUVehicleStructureUtility.FindPart(root, profile.Parts.PedalBar);
            LeftPedal = JUVehicleStructureUtility.FindPart(root, profile.Parts.LeftPedal);
            RightPedal = JUVehicleStructureUtility.FindPart(root, profile.Parts.RightPedal);
            TailStrike = JUVehicleStructureUtility.FindPart(root, profile.Parts.TailStrike);
            WheelieVisualPivot = JUVehicleStructureUtility.FindPart(root, profile.Parts.WheelieVisualPivot);
            FrontFork = JUVehicleStructureUtility.FindPart(root, profile.Parts.FrontFork);
            Swingarm = JUVehicleStructureUtility.FindPart(root, profile.Parts.Swingarm);

            SteeringPivot = JUVehicleStructureUtility.GetPivot(SteeringWheel);
            SwingarmPivot = JUVehicleStructureUtility.GetPivot(Swingarm);

            if (profile.HasWheels) FindWheels(profile);
        }

        public JUWheelParts FindWheel(int axleIndex, JUWheelSide side)
        {
            return Wheels.Find(wheel => wheel.Entry.AxleIndex == axleIndex && wheel.Entry.Side == side);
        }

        public List<WheelCollider> GetWheelColliders()
        {
            List<WheelCollider> wheelColliders = new List<WheelCollider>();

            foreach (JUWheelParts wheel in Wheels)
            {
                if (wheel.Collider != null && !wheelColliders.Contains(wheel.Collider)) wheelColliders.Add(wheel.Collider);
            }

            return wheelColliders;
        }

        private void FindWheels(JUVehicleSetupProfile profile)
        {
            foreach (JUWheelEntry entry in profile.Wheels)
            {
                Transform mesh = JUVehicleStructureUtility.FindPart(Vehicle.transform, entry.Path);

                if (mesh == null)
                {
                    MissingWheelPaths.Add(entry.Path);
                    continue;
                }

                Wheels.Add(new JUWheelParts
                {
                    Entry = entry,
                    Mesh = mesh,
                    Collider = JUVehicleWheelUtility.FindWheelCollider(Vehicle, profile, entry, mesh)
                });
            }

            Wheels.Sort((wheel, otherWheel) => wheel.Entry.AxleIndex.CompareTo(otherWheel.Entry.AxleIndex));
        }

        private JUWheelParts FindWheelOnAxle(int axleIndex)
        {
            return Wheels.Find(wheel => wheel.Entry.AxleIndex == axleIndex && wheel.Collider != null) ?? Wheels.Find(wheel => wheel.Entry.AxleIndex == axleIndex);
        }
    }
}

#endif
