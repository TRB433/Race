using UnityEngine;

public class Speedometer : MonoBehaviour
{
    [SerializeField] private VehicleManager vehicle;
    [Tooltip("The needle's pivot. Rotated around its Z axis.")]
    [SerializeField] private RectTransform needleHinge;

    [Header("Dial")]
    [Tooltip("Hinge Z rotation at 0 km/h, in degrees.")]
    [SerializeField] private float zeroAngle = 0f;
    [Tooltip("Hinge Z rotation at Max Speed, in degrees. Angles aren't wrapped, so a clockwise sweep of more than 180° needs e.g. 30 → -210, not 30 → 150.")]
    [SerializeField] private float maxAngle = -180f;
    [Tooltip("Highest speed marked on the dial, in km/h. The needle stops here.")]
    [SerializeField, Min(1f)] private float maxSpeed = 260f;

    [Header("Needle")]
    [Tooltip("How quickly the needle catches up with the actual speed. 0 = instant.")]
    [SerializeField, Min(0f)] private float needleResponse = 15f;
    [Tooltip("Edit mode only, in km/h: changing any value on this component moves the needle to this speed, to line the angles up with the dial markings.")]
    [SerializeField, Min(0f)] private float previewSpeed;

    private float displayedSpeed;

    void Awake()
    {
        if (vehicle == null)
        {
            Debug.LogError($"{name}: Speedometer has no vehicle.", this);
            enabled = false;
        }
    }

    void OnValidate()
    {
        if (!Application.isPlaying && needleHinge != null)
            SetNeedle(previewSpeed);
    }

    void Update()
    {
        if (needleHinge == null) return;

        float speed = Mathf.Abs(vehicle.SpeedKmh);
        displayedSpeed = needleResponse > 0f
            ? Mathf.Lerp(displayedSpeed, speed, 1f - Mathf.Exp(-needleResponse * Time.deltaTime))
            : speed;
        SetNeedle(displayedSpeed);
    }

    private void SetNeedle(float kmh)
    {
        float angle = Mathf.Lerp(zeroAngle, maxAngle, kmh / maxSpeed);
        needleHinge.localRotation = Quaternion.Euler(0f, 0f, angle);
    }
}
