using System.Collections;
using System.Collections.Generic;
using UnityEngine;
namespace JUTPS.FX
{

    [AddComponentMenu("JU TPS/FX/Shake One Time")]
    public class ShakeOneTime : MonoBehaviour
    {
        public Shaker ShakerToShake;
        public bool ShakeOnAwake = true;
        public bool IgnoreDistance = false;
        [Range(0, 1f)] public float ShakeIntensity = 1;
        [Range(0, 50)] public float ShakeStartIntensity = 50;
        [Range(0, 20)] public float ShakeEndIntensity = 5f;
        [Range(0, 20)] public float ShakeSpeed = 5f;
        [Range(0, 20)] public float MaxAngle = 15f;
        [Range(0, 20)] public float ShakeDuration = 1f;
        public float ShakeRadious = 50;
        void Start()
        {
            if (ShakeOnAwake)
            {
                Shake(ShakeRadious);
            }
        }
        public void Shake(float Radious = 10)
        {
            if (ShakerToShake == null)
            {
                if (Shaker.GetCurrentCameraInstance() != null)
                {
                    Shaker shakerToShake = Shaker.GetCurrentCameraInstance();
                    ShakerToShake = shakerToShake;
                    float ShakeIntensityByDistance = Mathf.Lerp(1, 0, Vector3.Distance(ShakerToShake.transform.position, transform.position) / Radious);
                    shakerToShake.Shake(ShakeSpeed, ShakeDuration, ShakeStartIntensity, ShakeEndIntensity, MaxAngle, ShakeIntensityByDistance * ShakeIntensity);
                }
                else
                {
                    var cam = FindFirstObjectByType<JUTPS.CameraSystems.JUCameraController>();
                    Shaker shakerToShake = (cam == null) ? null : cam.GetComponentInChildren<Shaker>();
                    if(shakerToShake != null)
                    {
                        ShakerToShake = shakerToShake;
                        float ShakeIntensityByDistance = (IgnoreDistance) ? 1 : Mathf.Lerp(1, 0, Vector3.Distance(ShakerToShake.transform.position, transform.position) / Radious);
                        ShakerToShake.Shake(ShakeSpeed, ShakeDuration, ShakeStartIntensity, ShakeEndIntensity, MaxAngle, ShakeIntensityByDistance * ShakeIntensity);
                    }
                }
            }
            else
            {
                float ShakeIntensityByDistance = (IgnoreDistance) ? 1 : Mathf.Lerp(1, 0, Vector3.Distance(ShakerToShake.transform.position, transform.position) / Radious);
                ShakerToShake.Shake(ShakeSpeed, ShakeDuration, ShakeStartIntensity, ShakeEndIntensity, MaxAngle, ShakeIntensityByDistance * ShakeIntensity);
            }
        }
    }

}