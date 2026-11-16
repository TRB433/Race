using UnityEngine;

[RequireComponent(typeof(RectTransform))]
public class UIShake : MonoBehaviour
{
    private const float KmhPerMph = 1.609344f;
    private const float Gravity = 9.81f;
    private const float MaxSpringStep = 1f / 120f;

    [SerializeField] private VehicleManager vehicle;

    [Header("Speed")]
    [Tooltip("Shaking starts above this speed, in mph.")]
    [SerializeField, Min(0f)] private float startSpeedMph = 60f;
    [Tooltip("Shaking reaches full strength at this speed, in mph.")]
    [SerializeField, Min(0f)] private float fullSpeedMph = 100f;
    [Tooltip("How quickly the shake fades in and out, in strength per second. 0 = instant.")]
    [SerializeField, Min(0f)] private float fadeRate = 3f;

    [Header("Shake")]
    [Tooltip("Largest offset at full strength, in canvas units.")]
    [SerializeField] private Vector2 maxOffset = new Vector2(4f, 3f);
    [Tooltip("Largest tilt at full strength, in degrees.")]
    [SerializeField, Min(0f)] private float maxAngle = 0.4f;
    [Tooltip("How fast the noise is sampled. Higher = more jittery.")]
    [SerializeField, Min(0f)] private float frequency = 12f;

    [Header("G-Force")]
    [Tooltip("Multiplier on every G-force effect below. 0 = off.")]
    [SerializeField, Min(0f)] private float gForceIntensity = 1f;
    [Tooltip("Sideways slide in canvas units per G. Turning right pushes the UI left.")]
    [SerializeField] private float lateralOffset = 30f;
    [Tooltip("Tilt in degrees per G of sideways force. Leans the UI toward the outside of the corner.")]
    [SerializeField] private float lateralTilt = 1.5f;
    [Tooltip("Scale change per G of forward force. Accelerating pushes the UI away (smaller), braking throws it toward you (bigger).")]
    [SerializeField] private float longitudinalScale = 0.04f;
    [Tooltip("Vertical slide in canvas units per G of forward force. Accelerating pushes the UI down, braking throws it up.")]
    [SerializeField] private float longitudinalOffset = 10f;
    [Tooltip("Vertical slide in canvas units per G of vertical force (bumps and landings).")]
    [SerializeField] private float verticalOffset = 8f;
    [Tooltip("Largest G-force used on each axis (X = sideways, Y = vertical, Z = forward/back).")]
    [SerializeField] private Vector3 maxG = new Vector3(1.5f, 1f, 1.5f);

    [Header("G-Force Feel")]
    [Tooltip("Smooths the acceleration reading so wheel jolts don't rattle the UI.")]
    [SerializeField, Min(0.01f)] private float accelerationSmoothing = 10f;
    [Tooltip("Spring frequency in Hz. Higher = snappier.")]
    [SerializeField, Min(0.01f)] private float springFrequency = 2f;
    [Tooltip("1 = settles without overshoot. Lower = sways past the target before settling.")]
    [SerializeField, Range(0f, 2f)] private float springDamping = 0.6f;

    private RectTransform rect;
    private Rigidbody body;
    private Vector2 restPosition;
    private Quaternion restRotation;
    private Vector3 restScale;
    private float strength;
    private Vector3 lastVelocity;
    private Vector3 smoothedG;
    private Vector3 gOffset;
    private Vector3 gVelocity;

    void Awake()
    {
        rect = (RectTransform)transform;

        if (vehicle == null)
        {
            Debug.LogError($"{name}: UIShake has no vehicle.", this);
            enabled = false;
            return;
        }

        body = vehicle.GetComponent<Rigidbody>();
    }

    void OnEnable()
    {
        restPosition = rect.anchoredPosition;
        restRotation = rect.localRotation;
        restScale = rect.localScale;
        strength = 0f;
        Snap();
    }

    void OnDisable()
    {
        rect.anchoredPosition = restPosition;
        rect.localRotation = restRotation;
        rect.localScale = restScale;
    }

    // Call after teleporting the car so the jump isn't read as a huge acceleration.
    public void Snap()
    {
        lastVelocity = body != null ? body.linearVelocity : Vector3.zero;
        smoothedG = Vector3.zero;
        gOffset = Vector3.zero;
        gVelocity = Vector3.zero;
    }

    void FixedUpdate()
    {
        Vector3 velocity = body.linearVelocity;
        Vector3 acceleration = (velocity - lastVelocity) / Time.fixedDeltaTime;
        lastVelocity = velocity;

        Vector3 localG = vehicle.transform.InverseTransformDirection(acceleration) / Gravity;
        smoothedG = Vector3.Lerp(smoothedG, localG, 1f - Mathf.Exp(-accelerationSmoothing * Time.fixedDeltaTime));
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.1f);
        if (dt <= 0f) return;

        UpdateSpring(dt);

        Vector3 g = gOffset * gForceIntensity;
        Vector2 swayOffset = new Vector2(
            -g.x * lateralOffset,
            -g.y * verticalOffset - g.z * longitudinalOffset);
        float swayTilt = g.x * lateralTilt;
        float swayScale = Mathf.Max(0.01f, 1f - g.z * longitudinalScale);

        Vector2 shakeOffset = Vector2.zero;
        float shakeTilt = 0f;
        float mph = Mathf.Abs(vehicle.SpeedKmh) / KmhPerMph;
        float target = Mathf.InverseLerp(startSpeedMph, Mathf.Max(fullSpeedMph, startSpeedMph + 0.01f), mph);
        strength = fadeRate > 0f
            ? Mathf.MoveTowards(strength, target, fadeRate * dt)
            : target;

        if (strength > 0f)
        {
            float t = Time.time * frequency;
            shakeOffset = new Vector2(Noise(t, 0.13f) * maxOffset.x, Noise(t, 0.57f) * maxOffset.y) * strength;
            shakeTilt = Noise(t, 0.91f) * maxAngle * strength;
        }

        rect.anchoredPosition = restPosition + swayOffset + shakeOffset;
        rect.localRotation = restRotation * Quaternion.Euler(0f, 0f, swayTilt + shakeTilt);
        rect.localScale = restScale * swayScale;
    }

    // The UI hangs on a spring that lags against the car's acceleration,
    // like a passenger's head: thrown back on throttle, forward under braking, outward in corners.
    private void UpdateSpring(float dt)
    {
        Vector3 target = new Vector3(
            Mathf.Clamp(smoothedG.x, -maxG.x, maxG.x),
            Mathf.Clamp(smoothedG.y, -maxG.y, maxG.y),
            Mathf.Clamp(smoothedG.z, -maxG.z, maxG.z));

        float omega = 2f * Mathf.PI * springFrequency;
        int steps = Mathf.CeilToInt(dt / MaxSpringStep);
        float h = dt / steps;

        for (int i = 0; i < steps; i++)
        {
            Vector3 springAcceleration = omega * omega * (target - gOffset) - 2f * springDamping * omega * gVelocity;
            gVelocity += springAcceleration * h;
            gOffset += gVelocity * h;
        }
    }

    // Perlin noise remapped to roughly -1..1.
    private static float Noise(float t, float row) => (Mathf.PerlinNoise(t, row) - 0.5f) * 2f;
}
