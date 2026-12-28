using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace JUTPS.VehicleSystem
{

    public class BikePedal : MonoBehaviour
    {
        [Header("Pedal Rotation")]
        public MotorcycleController Bike;
        public WheelCollider BackWheel;
        public float PedalRotateSpeed = 0.2f;
        public Transform RightPedal, LeftPedal;
        [Header("IK Targets")]
        public Transform FootUpOrientator;
        public Transform RightFootTarget;
        public Transform LeftFootTarget;

        void Start()
        {
            if (Bike == null) Bike = GetComponentInParent<MotorcycleController>();
            if (FootUpOrientator == null && Bike != null) FootUpOrientator = Bike.transform;
        }
        void Update()
        {
            if (BackWheel == null || FootUpOrientator == null || Bike == null || LeftFootTarget == null || RightFootTarget == null) return;
            transform.Rotate(GetPedalSpeed() * Time.deltaTime, 0, 0);

            Quaternion rightRotation = Quaternion.FromToRotation(RightPedal.up, FootUpOrientator.up) * RightPedal.rotation;
            RightPedal.rotation = rightRotation;

            Quaternion leftRotation = Quaternion.FromToRotation(LeftPedal.up, FootUpOrientator.up) * LeftPedal.rotation;
            LeftPedal.rotation = leftRotation;
        }

        // Based on the horizontal speed to keep the same pace on wheelies and in the air.
        private float GetPedalSpeed()
        {
            bool isBraking = Bike.FinalVertical < 0 && Bike.ForwardSpeed > 0;
            if (!Bike.IsOn || !Bike.ControlsEnabled || isBraking) return 0;

            float normalizedSpeed = Vector3.ProjectOnPlane(Bike.Velocity, Vector3.up).magnitude / Bike.Engine.MaxForwardSpeed;
            float pedalForce = Bike.Engine.TorqueForce * Bike.Engine.AccelerationCurve.Evaluate(normalizedSpeed) * Bike.FinalVertical;

            return pedalForce * PedalRotateSpeed * normalizedSpeed;
        }
    }

}