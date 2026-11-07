using UnityEngine;

public class TreeBillboard : MonoBehaviour
{
    [SerializeField] private Camera targetCamera;
    [SerializeField] private bool lockVerticalAxis = true;

    void Start()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;
    }

    void LateUpdate()
    {
        if (targetCamera == null)
            return;

        // Unity's quad is visible from its -Z side, so forward points away from the camera.
        Vector3 direction = transform.position - targetCamera.transform.position;

        if (lockVerticalAxis)
            direction.y = 0f;

        if (direction.sqrMagnitude < 0.0001f)
            return;

        transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
    }
}
