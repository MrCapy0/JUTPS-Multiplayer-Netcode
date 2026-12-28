using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class JUWheelColliderHelper : MonoBehaviour
{
    public bool useWheelAntiStuck = true;
    public bool UseRightHit = true;
    public bool UseLeftHit = true;
    public float Speed = 30f;
    public LayerMask RaycastLayerMask;
    [Range(2, 360)]
    public int raysNumber = 36;
    [Range(0f, 360f)]
    public float raysMaxAngle = 180f;
    [Range(0f, 1f)]
    public float wheelWidth = .25f;
    [Space(15)]
    public Transform wheelModel;

    private WheelCollider _wheelCollider;
    private float orgRadius;
    private Transform root;
    void Awake()
    {
        _wheelCollider = GetComponent<WheelCollider>();
        orgRadius = _wheelCollider.radius;
        root = transform.root;
    }

    void FixedUpdate()
    {
        if (useWheelAntiStuck)
        {
            if (!wheelModel)
                return;
            _wheelCollider.GetWorldPose(out Vector3 pos, out Quaternion quat);
            Vector3 axleDirection = quat * Vector3.right;
            float radiusOffset = 0f;

            for (int i = 0; i <= raysNumber; i++)
            {
                Vector3 rayDirection = Quaternion.AngleAxis(_wheelCollider.steerAngle, transform.up) * Quaternion.AngleAxis(i * (raysMaxAngle / raysNumber) + ((180f - raysMaxAngle) / 2), transform.right) * transform.forward;

                if (Physics.Raycast(pos, rayDirection, out RaycastHit hit, _wheelCollider.radius, RaycastLayerMask))
                {
                    if (!hit.transform.IsChildOf(root) && !hit.collider.isTrigger)
                    {
                        Debug.DrawLine(pos, hit.point, Color.red);

                        radiusOffset = Mathf.Max(radiusOffset, _wheelCollider.radius - hit.distance);
                    }
                }

                Debug.DrawRay(pos, rayDirection * orgRadius, Color.green);

                if (UseRightHit && Physics.Raycast(pos + axleDirection * wheelWidth * .5f, rayDirection, out RaycastHit rightHit, _wheelCollider.radius, RaycastLayerMask))
                {
                    if (!rightHit.transform.IsChildOf(root) && !rightHit.collider.isTrigger)
                    {
                        Debug.DrawLine(pos + axleDirection * wheelWidth * .5f, rightHit.point, Color.red);

                        radiusOffset = Mathf.Max(radiusOffset, _wheelCollider.radius - rightHit.distance);
                    }
                }

                Debug.DrawRay(pos + axleDirection * wheelWidth * .5f, rayDirection * orgRadius, Color.green);

                if (UseLeftHit && Physics.Raycast(pos - axleDirection * wheelWidth * .5f, rayDirection, out RaycastHit leftHit, _wheelCollider.radius, RaycastLayerMask))
                {
                    if (!leftHit.transform.IsChildOf(root) && !leftHit.collider.isTrigger)
                    {
                        Debug.DrawLine(pos - axleDirection * wheelWidth * .5f, leftHit.point, Color.red);

                        radiusOffset = Mathf.Max(radiusOffset, _wheelCollider.radius - leftHit.distance);
                    }
                }

                Debug.DrawRay(pos - axleDirection * wheelWidth * .5f, rayDirection * orgRadius, Color.green);
            }
            _wheelCollider.radius = Mathf.LerpUnclamped(_wheelCollider.radius, orgRadius + radiusOffset, Time.fixedDeltaTime * Speed);
        }
        else
        {
            _wheelCollider.radius = Mathf.LerpUnclamped(_wheelCollider.radius, orgRadius, Time.fixedDeltaTime * Speed);
        }
    }
}
