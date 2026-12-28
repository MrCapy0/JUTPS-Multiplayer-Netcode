using UnityEngine;
using System.Collections;

namespace JUTPS.InteractionSystem
{
    [AddComponentMenu("JU TPS/Interaction System/Utils/JU Simple Door Script")]
    public class JUSimpleDoor : MonoBehaviour
    {
        [Header("Settings")]
        public Vector3 openEulerAngles = new Vector3(0, 90, 0);
        public float rotationDuration = 1f;

        private Coroutine currentCoroutine = null;
        private Vector3 closedEulerAngles;
        private void Start()
        {
            closedEulerAngles = transform.localEulerAngles;
        }
        public void OpenDoor()
        {
            if (currentCoroutine != null)
                StopCoroutine(currentCoroutine);

            currentCoroutine = StartCoroutine(RotateDoor(openEulerAngles));
        }

        public void CloseDoor()
        {
            if (currentCoroutine != null)
                StopCoroutine(currentCoroutine);

            currentCoroutine = StartCoroutine(RotateDoor(closedEulerAngles));
        }

        private IEnumerator RotateDoor(Vector3 targetEuler)
        {
            Quaternion startRot = transform.localRotation;
            Quaternion endRot = Quaternion.Euler(targetEuler);

            float elapsed = 0f;

            while (elapsed < rotationDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / rotationDuration);

                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                transform.localRotation = Quaternion.Lerp(startRot, endRot, smoothT);

                yield return null;
            }

            transform.localRotation = endRot;

            currentCoroutine = null;
        }
    }
}