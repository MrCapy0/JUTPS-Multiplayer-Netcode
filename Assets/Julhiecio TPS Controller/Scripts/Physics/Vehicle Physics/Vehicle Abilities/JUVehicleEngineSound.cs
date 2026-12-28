using System.Collections.Generic;
using UnityEngine;
using JUTPSEditor.JUHeader;
namespace JUTPS.VehicleSystem
{
    [AddComponentMenu("JU TPS/Vehicle System/JU Vehicle Engine Sound")]
    public class JUVehicleEngineSound : MonoBehaviour
    {
        [JUHeader("Start Motor Audio Settings")]
        public AudioSource StartMotorAudioSource;
        public AudioClip StartMotorAudioClip;

        [JUHeader("Idle Motor Audio Settings")]
        public AudioSource MotorLoopAudioSource;
        public AudioClip MotorLoopAudioClip;
        public AudioSource RevAudioSource;
        public AudioClip RevAudioClip;
        [Range(0, 1)]
        public float IdleVolume = 0.7f;
        [Range(0, 1)]
        public float AccelerateVolume = 1;
        [Range(-3, 3)]
        public float IdlePitch = 1;
        public float MaxPitch = 3;
        public float MinPitch = 0.8f;
        public float AccelerateSpeed = 5f;
        public float DecelerateSpeed = 2f;
        public float StartDelay = 1;

        // 1 revs up to the Gear Shift RPM.
        public float InputInfluence = 1;
        public float VehicleSpeedInfluence = 1;
        public bool MuteOnIdle = false;
        public float MuteIdleSpeed = 20;

        [JUHeader("Engine RPM")]
        public float IdleRPM = 900;
        public float MaxRPM = 6500;
        [Min(1)]
        public int GearCount = 5;
        public bool UseReverseGear = true;

        // Use the speed the vehicle usually reaches while playing.
        public float TopSpeed = 40;
        public float GearShiftRPM = 4500;

        // Higher values shift down sooner.
        public float DownshiftRPM = 5000;
        [Min(0.01f)]
        public float GearShiftTime = 0.2f;

        [JUHeader("Motor Layers")]
        // Without layers only the Motor Loop Audio Clip is used.
        public EngineSoundLayer[] Layers;
        public AudioClip LimiterAudioClip;

        [JUHeader("Gear Shift And Backfire")]
        public AudioClip GearShiftAudioClip;

        // Element 0 is the shift to the first gear.
        public AudioClip[] DownshiftAudioClips;
        public float DownshiftRecordedRPM = 8000;
        public AudioClip[] BackfireAudioClips;
        public float BackfireMinRPM = 4500;

        [JUHeader("Nitro")]
        [Range(0, 1)]
        public float NitroPitchBoost = 0.1f;
        [Range(0, 1)]
        public float NitroVolumeBoost = 0.2f;

        [JUHeader("Stop Motor Audio Settings")]
        [Range(-3, 3)]
        public float StoppingPitch = 0.3f;
        public float StoppingSpeed = 1f;

        [JUHeader("Optimization")]
        public bool UseDistanceCulling = true;

        private const float IDLE_SPEED = 1;
        private const float THROTTLE_PRESSED = 0.5f;
        private const float KICKDOWN_RPM = 0.8f;
        private const float LIMITER_RPM = 0.98f;
        private const float DOWNSHIFT_MIN_RPM = 0.5f;
        private const float SOUND_FADE_TIME = 0.1f;
        private const float DOWNSHIFT_END_TIME = 0.2f;
        private const float CULLING_CHECK_INTERVAL = 0.5f;

        private JUVehicle vehicle;
        private JUVehicleNitro nitro;

        private readonly List<EngineSoundLayer> layers = new List<EngineSoundLayer>();
        private EngineSoundLayer idleLayer;
        private EngineSoundLayer limiterLayer;
        private AudioSource downshiftSource;

        private bool startedMotor;
        private bool motorOff;
        private bool wasVehicleOn;
        private bool wasThrottling;

        private float motorVolume;
        private float nitroBlend;
        private float downshiftBlend;
        private float loopStartTime;
        private float nextCullingCheckTime;

        public float CurrentRPM { get; private set; }
        public int CurrentGear { get; private set; }
        public float EngineLoad { get; private set; }
        public bool IsCulled { get; private set; }

        public float NormalizedRPM => Mathf.InverseLerp(IdleRPM, MaxRPM, CurrentRPM);
        public bool IsReversing => vehicle.ForwardSpeed < 0;
        public bool IsUsingNitro => nitro && nitro.IsUsingNitro;
        public bool HasExtraLayers { get; private set; }
        public bool HasOffThrottleLayers { get; private set; }

        public bool IsOnLimiter => wasThrottling && CurrentRPM >= MaxRPM * LIMITER_RPM && (!vehicle.IsGrounded || CurrentGear == GearCount - 1);

        private void Start()
        {
            vehicle = GetComponent<JUVehicle>();
            nitro = GetComponent<JUVehicleNitro>();

            CreateLayers();
            TurnOffMotor();
        }

        private void Update()
        {
            if (!MotorLoopAudioSource) return;

            DistanceCullingCheck();
            EngineSound();
        }

        private void EngineSound()
        {
            if (!IsCulled)
            {
                if (vehicle.IsOn)
                {
                    EngineRunning();
                }
                else
                {
                    EngineStopping();
                }
            }

            wasVehicleOn = vehicle.IsOn;
        }

        #region MOTOR STATE
        private void EngineRunning()
        {
            if (!startedMotor) TurnOnMotor(playStartSound: !wasVehicleOn);

            float throttle = ThrottleInput();

            UpdateGear(throttle);
            UpdateRPM(throttle);
            ThrottleSounds(throttle);
            UpdateLayers();
        }

        private void EngineStopping()
        {
            if (motorOff == true) return;

            motorVolume = Mathf.MoveTowards(motorVolume, 0, StoppingSpeed * Time.deltaTime);

            foreach (EngineSoundLayer layer in layers)
            {
                layer.Source.pitch = Mathf.MoveTowards(layer.Source.pitch, StoppingPitch, StoppingSpeed * Time.deltaTime);
            }

            ApplyVolumes();

            if (motorVolume == 0)
            {
                TurnOffMotor();
            }
        }

        private void TurnOnMotor(bool playStartSound)
        {
            if (startedMotor == true) return;

            bool hasStartSound = playStartSound && StartMotorAudioSource && StartMotorAudioClip;
            float startDelay = hasStartSound ? StartDelay : 0;

            //Start Motor Sound
            if (hasStartSound)
            {
                StartMotorAudioSource.PlayOneShot(StartMotorAudioClip);
                StartMotorAudioSource.loop = false;
            }

            //Loop Sound
            foreach (EngineSoundLayer layer in layers)
            {
                if (!layer.Clip) continue;

                layer.Source.clip = layer.Clip;
                layer.Source.volume = 0;
                layer.Source.loop = true;
                layer.Source.PlayDelayed(startDelay);
            }

            loopStartTime = Time.time + startDelay;
            CurrentRPM = IdleRPM;
            CurrentGear = 0;
            EngineLoad = 0;
            motorVolume = 0;

            motorOff = false;
            startedMotor = true;
        }

        private void TurnOffMotor()
        {
            if (motorOff == true) return;

            foreach (EngineSoundLayer layer in layers)
            {
                layer.Source.volume = 0;
                layer.Source.Stop();
            }

            if (downshiftSource) downshiftSource.Stop();

            motorVolume = 0;
            startedMotor = false;

            motorOff = true;
        }
        #endregion

        #region ENGINE SIMULATION
        private float ThrottleInput()
        {
            if (vehicle.FinalVertical < 0)
            {
                return UseReverseGear && vehicle.ForwardSpeed < IDLE_SPEED ? -vehicle.FinalVertical : 0;
            }

            return vehicle.ForwardSpeed > -IDLE_SPEED ? vehicle.FinalVertical : 0;
        }

        private float GearTopSpeed(int gear)
        {
            return TopSpeed * (gear + 1) / GearCount;
        }

        private float GearRPM(int gear)
        {
            if (IsReversing && !UseReverseGear) return 0;

            return Mathf.Min(MaxRPM * Mathf.Abs(vehicle.ForwardSpeed) / GearTopSpeed(gear), MaxRPM);
        }

        private void UpdateGear(float throttle)
        {
            if (IsReversing)
            {
                CurrentGear = 0;
                return;
            }

            if (!vehicle.IsGrounded) return;

            float shiftDownRPM = Mathf.Lerp(DownshiftRPM, MaxRPM * KICKDOWN_RPM, throttle);

            if (CurrentGear < GearCount - 1 && GearRPM(CurrentGear) >= MaxRPM)
            {
                CurrentGear++;
                PlayEngineOneShot(GearShiftAudioClip);
            }
            else if (CurrentGear > 0 && GearRPM(CurrentGear - 1) < shiftDownRPM)
            {
                CurrentGear--;
                if (throttle < THROTTLE_PRESSED) PlayDownshift();
            }
        }

        private void UpdateRPM(float throttle)
        {
            EngineLoad = Mathf.Lerp(EngineLoad, throttle, (throttle > EngineLoad ? AccelerateSpeed : DecelerateSpeed) * Time.deltaTime);

            float targetRPM = vehicle.IsGrounded ? DrivingRPM() : Mathf.Lerp(IdleRPM, MaxRPM, EngineLoad);

            CurrentRPM = Mathf.MoveTowards(CurrentRPM, targetRPM, (MaxRPM - GearShiftRPM) / GearShiftTime * Time.deltaTime);
        }

        private float DrivingRPM()
        {
            float gearRPM = Mathf.Lerp(IdleRPM, Mathf.Max(IdleRPM, GearRPM(CurrentGear)), VehicleSpeedInfluence);

            if (CurrentGear > 0) return gearRPM;

            float clutchRPM = Mathf.Lerp(IdleRPM, GearShiftRPM, EngineLoad * InputInfluence);
            return Mathf.Max(gearRPM, clutchRPM);
        }
        #endregion

        #region SOUNDS
        private void ThrottleSounds(float throttle)
        {
            bool isThrottling = throttle > THROTTLE_PRESSED;
            if (isThrottling == wasThrottling) return;

            wasThrottling = isThrottling;

            if (isThrottling && Mathf.Abs(vehicle.ForwardSpeed) < IDLE_SPEED)
            {
                Rev();
            }

            if (!isThrottling && CurrentRPM >= BackfireMinRPM && BackfireAudioClips != null && BackfireAudioClips.Length > 0)
            {
                PlayEngineOneShot(BackfireAudioClips[Random.Range(0, BackfireAudioClips.Length)]);
            }
        }

        public void Rev()
        {
            if (RevAudioSource == null || RevAudioClip == null) return;
            RevAudioSource.PlayOneShot(RevAudioClip);
        }

        private void PlayEngineOneShot(AudioClip clip)
        {
            if (!StartMotorAudioSource || !clip) return;
            StartMotorAudioSource.PlayOneShot(clip);
        }

        private void PlayDownshift()
        {
            if (!downshiftSource || GearRPM(CurrentGear) < DownshiftRecordedRPM * DOWNSHIFT_MIN_RPM) return;

            downshiftSource.clip = DownshiftAudioClips[Mathf.Min(CurrentGear, DownshiftAudioClips.Length - 1)];
            downshiftSource.Play();
        }

        private void UpdateDownshift()
        {
            if (!downshiftSource) return;

            bool isEnding = !downshiftSource.isPlaying || downshiftSource.clip.length - downshiftSource.time < DOWNSHIFT_END_TIME;
            bool isDownshifting = !wasThrottling && !isEnding && CurrentRPM > DownshiftRecordedRPM * DOWNSHIFT_MIN_RPM;

            downshiftSource.pitch = CurrentRPM / DownshiftRecordedRPM;
            downshiftBlend = Mathf.MoveTowards(downshiftBlend, isDownshifting ? 1 : 0, Time.deltaTime / SOUND_FADE_TIME);
        }

        private void UpdateLayers()
        {
            bool isMuted = MuteOnIdle && Mathf.Abs(vehicle.ForwardSpeed) < IDLE_SPEED;
            bool isWaitingStartSound = Time.time < loopStartTime;

            nitroBlend = Mathf.Lerp(nitroBlend, IsUsingNitro ? 1 : 0, AccelerateSpeed * Time.deltaTime);

            float targetVolume = Mathf.Lerp(IdleVolume, AccelerateVolume, EngineLoad) + NitroVolumeBoost * nitroBlend;
            if (isMuted || isWaitingStartSound) targetVolume = 0;

            float volumeSpeed = isMuted ? MuteIdleSpeed : (targetVolume > motorVolume ? AccelerateSpeed : DecelerateSpeed);
            motorVolume = Mathf.Lerp(motorVolume, targetVolume, volumeSpeed * Time.deltaTime);

            UpdateDownshift();
            UpdateLayerWeights();
            UpdateLimiter();

            foreach (EngineSoundLayer layer in layers)
            {
                float pitch = HasExtraLayers || layer == limiterLayer ? CurrentRPM / layer.RecordedRPM : Mathf.Max(Mathf.Lerp(IdlePitch, MaxPitch, NormalizedRPM), MinPitch);

                layer.Source.pitch = Mathf.Min(pitch, MaxPitch) * (1 + NitroPitchBoost * nitroBlend);
            }

            ApplyVolumes();
        }

        private void ApplyVolumes()
        {
            foreach (EngineSoundLayer layer in layers)
            {
                layer.Source.volume = layer.Weight * (1 - downshiftBlend) * motorVolume;
            }

            if (downshiftSource) downshiftSource.volume = downshiftBlend * motorVolume;
        }

        private void UpdateLimiter()
        {
            if (limiterLayer == null) return;

            limiterLayer.Weight = Mathf.MoveTowards(limiterLayer.Weight, IsOnLimiter ? 1 : 0, Time.deltaTime / SOUND_FADE_TIME);

            foreach (EngineSoundLayer layer in layers)
            {
                if (layer == limiterLayer) continue;
                layer.Weight *= 1 - limiterLayer.Weight;
            }
        }

        private void UpdateLayerWeights()
        {
            foreach (EngineSoundLayer layer in layers)
            {
                if (layer != limiterLayer) layer.Weight = 0;
            }

            if (!HasExtraLayers)
            {
                idleLayer.Weight = 1;
                return;
            }

            if (!HasOffThrottleLayers)
            {
                CrossfadeLayers(isOffThrottle: false, groupVolume: 1);
                return;
            }

            CrossfadeLayers(isOffThrottle: false, groupVolume: EngineLoad);
            CrossfadeLayers(isOffThrottle: true, groupVolume: 1 - EngineLoad);
        }

        private void CrossfadeLayers(bool isOffThrottle, float groupVolume)
        {
            EngineSoundLayer lowerLayer = null;
            EngineSoundLayer upperLayer = null;

            foreach (EngineSoundLayer layer in layers)
            {
                if (layer == limiterLayer || (layer != idleLayer && layer.IsOffThrottle != isOffThrottle)) continue;

                if (layer.RecordedRPM <= CurrentRPM)
                {
                    lowerLayer = layer;
                    continue;
                }

                upperLayer = layer;
                break;
            }

            if (lowerLayer == null)
            {
                upperLayer.Weight += groupVolume;
                return;
            }

            if (upperLayer == null)
            {
                lowerLayer.Weight += groupVolume;
                return;
            }

            float blend = Mathf.InverseLerp(lowerLayer.RecordedRPM, upperLayer.RecordedRPM, CurrentRPM) * Mathf.PI * 0.5f;
            lowerLayer.Weight += Mathf.Cos(blend) * groupVolume;
            upperLayer.Weight += Mathf.Sin(blend) * groupVolume;
        }
        #endregion

        #region LAYERS
        private void CreateLayers()
        {
            if (!MotorLoopAudioSource) return;

            idleLayer = new EngineSoundLayer { Clip = MotorLoopAudioClip, RecordedRPM = IdleRPM, Source = MotorLoopAudioSource };
            layers.Add(idleLayer);

            if (LimiterAudioClip)
            {
                limiterLayer = new EngineSoundLayer { Clip = LimiterAudioClip, RecordedRPM = MaxRPM, Source = CreateLayerSource() };
                layers.Add(limiterLayer);
            }

            if (DownshiftAudioClips != null && DownshiftAudioClips.Length > 0)
            {
                downshiftSource = CreateLayerSource();
            }

            if (Layers == null) return;

            foreach (EngineSoundLayer layer in Layers)
            {
                if (!layer.Clip) continue;

                layer.Source = CreateLayerSource();
                layers.Add(layer);
                HasExtraLayers = true;

                if (layer.IsOffThrottle)
                {
                    HasOffThrottleLayers = true;
                }
            }

            layers.Sort((layer, otherLayer) => layer.RecordedRPM.CompareTo(otherLayer.RecordedRPM));
        }

        private AudioSource CreateLayerSource()
        {
            AudioSource source = MotorLoopAudioSource.gameObject.AddComponent<AudioSource>();

            source.playOnAwake = false;
            source.outputAudioMixerGroup = MotorLoopAudioSource.outputAudioMixerGroup;
            source.priority = MotorLoopAudioSource.priority;
            source.spatialBlend = MotorLoopAudioSource.spatialBlend;
            source.dopplerLevel = MotorLoopAudioSource.dopplerLevel;
            source.spread = MotorLoopAudioSource.spread;
            source.rolloffMode = MotorLoopAudioSource.rolloffMode;
            source.minDistance = MotorLoopAudioSource.minDistance;
            source.maxDistance = MotorLoopAudioSource.maxDistance;

            if (MotorLoopAudioSource.rolloffMode == AudioRolloffMode.Custom)
            {
                source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, MotorLoopAudioSource.GetCustomCurve(AudioSourceCurveType.CustomRolloff));
            }

            return source;
        }
        #endregion

        #region OPTIMIZATION
        private void DistanceCullingCheck()
        {
            if (!UseDistanceCulling || Time.time < nextCullingCheckTime) return;

            nextCullingCheckTime = Time.time + CULLING_CHECK_INTERVAL;

            Camera mainCamera = Camera.main;
            IsCulled = mainCamera && Vector3.Distance(mainCamera.transform.position, transform.position) > MotorLoopAudioSource.maxDistance;

            if (IsCulled)
            {
                TurnOffMotor();
            }
        }
        #endregion

        [System.Serializable]
        public class EngineSoundLayer
        {
            public AudioClip Clip;
            public float RecordedRPM = 3000;
            public bool IsOffThrottle;

            public AudioSource Source { get; set; }
            public float Weight { get; set; }
        }
    }
}
