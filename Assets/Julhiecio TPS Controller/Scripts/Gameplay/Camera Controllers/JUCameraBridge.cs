using UnityEngine;
using UnityEngine.Events;

namespace JUTPS.CameraSystems
{
    // The camera is moved by another system, the character only reads its position and direction.
    [AddComponentMenu("JU TPS/Cameras/JU Camera Bridge")]
    [RequireComponent(typeof(JUCharacterController))]
    [DisallowMultipleComponent]
    public class JUCameraBridge : JUCameraController
    {
        // When empty, the camera with the MainCamera tag is used.
        public Camera PlayerCamera;

        // Sends how many degrees the view should go up.
        public UnityEvent<float> OnRecoil;

        protected virtual void Reset()
        {
            CrosshairRaycastLayerMask = LayerMask.GetMask("Default", "Terrain", "Walls", "Vehicle", "VehicleMeshCollider", "Bones");
        }

        protected virtual void Awake()
        {
            RefreshCamera();
        }

        protected override void Start()
        {
            GetComponent<JUCharacterController>().MyPivotCamera = this;
            LockMouse(LockCursor, HideCursor);
        }

        protected virtual void Update()
        {
            RefreshCamera();
        }

        private void RefreshCamera()
        {
            mCamera = PlayerCamera != null ? PlayerCamera : Camera.main;
        }

        public override void RecoilReaction(float Force)
        {
            if (CameraRecoilReaction == false) return;

            OnRecoil?.Invoke(CameraRecoilSensibility * Force);
        }
    }
}
