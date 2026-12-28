#if UNITY_EDITOR

using System.Collections.Generic;
using UnityEngine;

namespace JUTPSEditor
{
    public static class JUVehicleSetupValidation
    {
        private static readonly JUWheelSide[] WheelSides = { JUWheelSide.Left, JUWheelSide.Right, JUWheelSide.Center };

        public static List<string> FindProblems(JUVehicleParts parts, JUVehicleSetupProfile profile)
        {
            List<string> problems = FindWheelProblems(parts, profile);

            FindSteeringProblems(parts, profile, problems);
            FindMissingPart(parts.Vehicle, "Pedal Bar", profile.Parts.PedalBar, parts.PedalBar, problems);
            FindMissingPart(parts.Vehicle, "Left Pedal", profile.Parts.LeftPedal, parts.LeftPedal, problems);
            FindMissingPart(parts.Vehicle, "Right Pedal", profile.Parts.RightPedal, parts.RightPedal, problems);
            FindMissingPart(parts.Vehicle, "Tail Strike", profile.Parts.TailStrike, parts.TailStrike, problems);
            FindMissingPart(parts.Vehicle, "Wheelie Visual Pivot", profile.Parts.WheelieVisualPivot, parts.WheelieVisualPivot, problems);

            problems.AddRange(FindSuspensionProblems(parts, profile));
            return problems;
        }

        public static List<string> FindSuspensionProblems(JUVehicleParts parts, JUVehicleSetupProfile profile)
        {
            List<string> problems = new List<string>();
            if (!JUVehicleSuspensionUtility.UsesVisualSuspension(profile)) return problems;

            FindMissingPart(parts.Vehicle, "Front Fork", profile.Parts.FrontFork, parts.FrontFork, problems);
            FindMissingPart(parts.Vehicle, "Swingarm", profile.Parts.Swingarm, parts.Swingarm, problems);

            string forkProblem = JUVehicleSuspensionUtility.GetFrontForkProblem(parts);
            if (forkProblem != null) problems.Add(forkProblem);

            string swingarmProblem = JUVehicleSuspensionUtility.GetSwingarmProblem(parts);
            if (swingarmProblem != null) problems.Add(swingarmProblem);

            return problems;
        }

        public static List<string> FindWheelProblems(JUVehicleParts parts, JUVehicleSetupProfile profile)
        {
            List<string> problems = new List<string>();
            if (!profile.HasWheels) return problems;

            if (profile.Wheels.Count == 0)
            {
                problems.Add("There are no wheels in the profile. Detect or select them in the Wheels tab.");
                return problems;
            }

            foreach (string missingWheelPath in parts.MissingWheelPaths)
            {
                problems.Add(JUVehicleWheelUtility.GetMissingWheelMessage(missingWheelPath, parts.Vehicle));
            }

            if (profile.IsTwoWheeler)
            {
                FindTwoWheelerProblems(parts, profile, problems);
            }
            else
            {
                FindAxleProblems(profile, problems);
            }

            return problems;
        }

        private static void FindTwoWheelerProblems(JUVehicleParts parts, JUVehicleSetupProfile profile, List<string> problems)
        {
            string typeName = JUVehicleModuleCatalog.VehicleTypeNames[(int)profile.VehicleType];

            if (profile.Wheels.Count > 2)
            {
                problems.Add($"A {typeName} uses only the front and the back wheel, but the profile has {profile.Wheels.Count} wheels.");
            }

            if (parts.FrontWheel == null || parts.RearWheel == null || parts.FrontWheel == parts.RearWheel)
            {
                problems.Add($"A {typeName} needs a Front Wheel and a Back Wheel. Check the wheel list in the Wheels tab.");
            }
        }

        private static void FindAxleProblems(JUVehicleSetupProfile profile, List<string> problems)
        {
            int axleCount = profile.AxleCount;

            for (int axleIndex = 0; axleIndex < axleCount; axleIndex++)
            {
                string axleName = JUVehicleWheelUtility.GetAxleName(axleIndex, axleCount, isTwoWheeler: false);
                List<JUWheelEntry> axleWheels = profile.Wheels.FindAll(wheel => wheel.AxleIndex == axleIndex);

                if (axleWheels.Count == 0)
                {
                    problems.Add($"The {axleName} has no wheels, so it is left out of the car controller.");
                    continue;
                }

                foreach (JUWheelSide side in WheelSides)
                {
                    int sideWheelCount = axleWheels.FindAll(wheel => wheel.Side == side).Count;

                    if (sideWheelCount > 1)
                    {
                        problems.Add($"The {axleName} has {sideWheelCount} {side} wheels. The car controller only turns and spins the first one.");
                    }
                }
            }
        }

        private static void FindSteeringProblems(JUVehicleParts parts, JUVehicleSetupProfile profile, List<string> problems)
        {
            if (!JUVehicleSteeringUtility.UsesSteeringPivot(profile) || parts.SteeringWheel != null) return;

            string steeringName = profile.IsTwoWheeler ? "Handlebar" : "Steering Wheel";
            problems.Add($"Without the {steeringName}, the hand IKs and the rev pivot can't be put inside it and new ones stay on the vehicle root.");

            if (string.IsNullOrEmpty(profile.Parts.SteeringWheel))
            {
                problems.Add($"JU Vehicle Steer Wheel is enabled, but the {steeringName} is not assigned in Vehicle Parts.");
                return;
            }

            FindMissingPart(parts.Vehicle, steeringName, profile.Parts.SteeringWheel, null, problems);
        }

        private static void FindMissingPart(GameObject vehicle, string partName, string partPath, Transform part, List<string> problems)
        {
            if (part != null || string.IsNullOrEmpty(partPath)) return;

            problems.Add($"The {partName} '{partPath}' was not found on {vehicle.name}.");
        }
    }
}

#endif
