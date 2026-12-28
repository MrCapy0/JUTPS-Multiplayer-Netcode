using UnityEngine;
using UnityEngine.Events;

namespace JUTPS.FX
{
    [AddComponentMenu("JU TPS/FX/JU Skidmark System")]
    public class JUSkidmarkSystem : MonoBehaviour
    {
        [JUTPSEditor.JUHeader.JUHeader("Skid Mark Settings")]
        public GameObject skidmarkPrefab;
        public WheelCollider wheelCollider;
        public float skidThreshold = 0.5f;
        public float skidSpawnRate = 0.1f;
        public float skidOffset = 0.02f;
        public float driftFactor = 1.5f;
        public float brakeThreshold = 10f;
        public float rpmThreshold = 10f;
        public bool InvertSkidDirection;

        [JUTPSEditor.JUHeader.JUHeader("Skid Mark Audio")]
        public AudioSource SkidAudioSource;
        public AudioClip SkidAudioClip;
        public float MaxVolume = 1;
        public float AudioSpeed = 5;

        private GameObject currentSkidmark;
        private float lastSkidTime;
        protected static Transform skidParent;

        [JUTPSEditor.JUHeader.JUHeader("Events")]
        public UnityEvent OnStartSkidmark;
        public UnityEvent OnPerformSkidmark;
        public UnityEvent OnStopSkidmark;

        public bool IsSkidding { get; private set; }
        private Rigidbody rb;

        private VehicleSystem.JUVehicle vehicle;
        private void Start()
        {
            vehicle = GetComponentInParent<VehicleSystem.JUVehicle>();
            if(skidParent == null) skidParent = new GameObject("Skidmarks").transform;

            if (wheelCollider == null)
            {
                wheelCollider = GetComponentInParent<WheelCollider>();
            }

            if (SkidAudioSource == null)
            {
                SkidAudioSource = GetComponent<AudioSource>();
            }

            if (SkidAudioSource != null && SkidAudioClip != null)
            {
                SkidAudioSource.clip = SkidAudioClip;
                SkidAudioSource.playOnAwake = false;
                SkidAudioSource.Stop();
            }

            rb = GetComponentInParent<Rigidbody>();
        }
        private void HandleSkidAudio()
        {
            if (SkidAudioSource == null) return;

            if (IsSkidding && SkidAudioSource.isPlaying == false) SkidAudioSource.Play();

            if (IsSkidding == false && SkidAudioSource.volume == 0 && SkidAudioSource.isPlaying) { SkidAudioSource.Stop(); }

            SkidAudioSource.volume = Mathf.Lerp(SkidAudioSource.volume, IsSkidding ? MaxVolume : 0, AudioSpeed * Time.deltaTime);
        }
        private void Update()
        {
            if (wheelCollider == null || skidmarkPrefab == null || rb == null || vehicle == null) return;

            wheelCollider.GetGroundHit(out WheelHit hit);

            Vector3 wheelVelocity = (hit.point - transform.position) / Time.deltaTime;
            Vector3 localVelocity = transform.InverseTransformDirection(wheelVelocity);
            Vector3 skidPosition = hit.point + hit.normal * skidOffset;
            IsSkidding = Mathf.Abs(localVelocity.x) > skidThreshold && Mathf.Abs(localVelocity.x) > Mathf.Abs(localVelocity.z) * driftFactor;

            if (hit.point == Vector3.zero)
            {
                IsSkidding = false;
            }

            if (vehicle != null)
            {
                if (vehicle.IsOn == false) IsSkidding = false;
            }


            HandleSkidAudio();

            bool isBraking = wheelCollider.brakeTorque > brakeThreshold;
            bool isWheelStopping = Mathf.Abs(wheelCollider.rpm) <= rpmThreshold;
            bool isMoving = rb.linearVelocity.magnitude > 0;

            if (hit.point == Vector3.zero)
            {
                IsSkidding = false;
                StopSkidmark();
                return;
            }

            if ((IsSkidding || (isBraking && isWheelStopping && isMoving)) && Time.time > lastSkidTime + skidSpawnRate)
            {
                if (currentSkidmark == null)
                {
                    currentSkidmark = Instantiate(skidmarkPrefab, skidPosition, Quaternion.identity, skidParent);
                    OnStartSkidmark?.Invoke();
                }
                lastSkidTime = Time.time;
            }
            else if (!(IsSkidding || (isBraking && isWheelStopping && isMoving)))
            {
                StopSkidmark();
            }

            if (currentSkidmark != null && (IsSkidding || (isBraking && isWheelStopping && isMoving)))
            {
                currentSkidmark.transform.position = skidPosition;
                currentSkidmark.transform.rotation = Quaternion.LookRotation(InvertSkidDirection ? -hit.normal : hit.normal, transform.forward);
                OnPerformSkidmark?.Invoke();
            }
        }

        private void StopSkidmark()
        {
            if (currentSkidmark == null) return;

            Destroy(currentSkidmark, 5f);
            currentSkidmark = null;
            OnStopSkidmark?.Invoke();
        }
    }
}