using UnityEngine;

[RequireComponent(typeof(Camera))]
public class VehicleCamera : MonoBehaviour
{
    private const float MaxSpringStep = 1f / 120f;

    [Header("Target")]
    [SerializeField] private VehicleManager target;

    [Header("Framing")]
    [Tooltip("Distance behind the car at rest, in metres.")]
    [SerializeField, Min(0f)] private float distance = 6f;
    [Tooltip("Camera height above the car's origin, in metres.")]
    [SerializeField] private float height = 2.2f;
    [Tooltip("Height of the point the camera looks at, above the car's origin.")]
    [SerializeField] private float lookHeight = 1f;
    [Tooltip("How far ahead of the car the camera looks, in metres.")]
    [SerializeField, Min(0f)] private float lookAhead = 3f;

    [Header("Follow")]
    [Tooltip("How quickly the camera swings round behind the car. Lower = swings wider in corners.")]
    [SerializeField, Min(0.01f)] private float yawFollowRate = 2.5f;
    [Tooltip("At speed, how much the camera follows the direction of travel instead of where the car points. Shows off slides.")]
    [SerializeField, Range(0f, 1f)] private float velocityAlignment = 0.4f;
    [Tooltip("How quickly the camera follows the car up and down. Lower = smoother over bumps.")]
    [SerializeField, Min(0.01f)] private float heightFollowRate = 8f;

    [Header("Speed")]
    [SerializeField, Range(1f, 179f)] private float baseFov = 60f;
    [Tooltip("Extra field of view at top speed, in degrees.")]
    [SerializeField, Min(0f)] private float topSpeedFovBoost = 15f;
    [Tooltip("Extra distance at top speed, in metres.")]
    [SerializeField] private float topSpeedDistanceBoost = 0.8f;
    [Tooltip("How far the camera drops at top speed, in metres. A lower camera feels faster.")]
    [SerializeField] private float topSpeedHeightDrop = 0.4f;
    [Tooltip("Multiplier on the sideways corner swing (and its limit) at top speed. Ramps up from 1 at rest.")]
    [SerializeField, Min(0f)] private float topSpeedSwingMultiplier = 3f;
    [Tooltip("How the speed effects build up. X = speed / top speed, Y = effect strength.")]
    [SerializeField] private AnimationCurve speedEffectCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("G-Force")]
    [Tooltip("Offset in metres per m/s² of forward acceleration. Accelerating pushes the camera back, braking throws it forward.")]
    [SerializeField, Min(0f)] private float longitudinalResponse = 0.1f;
    [Tooltip("Offset in metres per m/s² of sideways acceleration. Turning right swings the camera left.")]
    [SerializeField, Min(0f)] private float lateralResponse = 0.08f;
    [Tooltip("Offset in metres per m/s² of vertical acceleration (bumps and landings).")]
    [SerializeField, Min(0f)] private float verticalResponse = 0.015f;
    [Tooltip("Largest G-force offset on each axis (X = sideways, Y = vertical, Z = forward/back), in metres.")]
    [SerializeField] private Vector3 maxOffset = new Vector3(1.2f, 0.4f, 1.5f);
    [Tooltip("Roughly how long, in seconds, the G-force offset takes to build up to (and ease back from) full strength. 0 = instant.")]
    [SerializeField, Min(0f)] private float buildUpTime = 0.75f;
    [Tooltip("Spring frequency in Hz. Higher = snappier.")]
    [SerializeField, Min(0.01f)] private float springFrequency = 1.5f;
    [Tooltip("1 = settles without overshoot. Lower = sways past the target before settling.")]
    [SerializeField, Range(0f, 2f)] private float springDamping = 0.6f;
    [Tooltip("Smooths the acceleration reading so wheel jolts don't rattle the camera.")]
    [SerializeField, Min(0.01f)] private float accelerationSmoothing = 10f;
    [Tooltip("Field of view change in degrees per metre of forward/back offset. Accelerating widens the view, braking narrows it.")]
    [SerializeField] private float fovPerOffset = 4f;
    [Tooltip("Camera roll in degrees per metre of sideways offset. Tilts the view toward the outside of the corner.")]
    [SerializeField] private float rollPerOffset = 3f;

    [Header("Shake")]
    [Tooltip("Rotational shake at top speed, in degrees.")]
    [SerializeField, Min(0f)] private float shakeAngle = 0.25f;
    [SerializeField, Min(0f)] private float shakeFrequency = 15f;

    [Header("Impact Shake")]
    [Tooltip("Sudden change in the car's speed from a single hit, in km/h, below which the camera doesn't shake.")]
    [SerializeField, Min(0f)] private float minImpactSpeed = 15f;
    [Tooltip("Change in speed, in km/h, that gives the strongest shake.")]
    [SerializeField, Min(0f)] private float fullImpactSpeed = 60f;
    [Tooltip("Rotational shake from the hardest hits, in degrees.")]
    [SerializeField, Min(0f)] private float impactShakeAngle = 6f;
    [Tooltip("Positional shake from the hardest hits on each axis, in metres.")]
    [SerializeField] private Vector3 impactShakeOffset = new Vector3(0.3f, 0.3f, 0.15f);
    [SerializeField, Min(0f)] private float impactShakeFrequency = 25f;
    [Tooltip("Seconds for the strongest shake to die away. Lighter hits die away sooner.")]
    [SerializeField, Min(0.01f)] private float impactShakeDuration = 0.8f;

    [Header("Collision")]
    [SerializeField] private LayerMask collisionMask = ~0;
    [SerializeField, Min(0f)] private float collisionRadius = 0.3f;

    private Camera cam;
    private Rigidbody body;
    private Vector3 lastVelocity;
    private Vector3 smoothedAcceleration;
    private Vector3 builtUpOffset;
    private Vector3 offset;
    private Vector3 offsetVelocity;
    private float yaw;
    private float pivotHeight;
    private float shakeWeight;
    // 0..1, kicked up by hits and fading back to 0.
    private float trauma;
    private readonly RaycastHit[] hits = new RaycastHit[16];

    void Awake()
    {
        cam = GetComponent<Camera>();

        if (target == null)
        {
            Debug.LogError($"{name}: VehicleCamera has no target.", this);
            enabled = false;
            return;
        }

        SetTarget(target);
    }

    void OnDestroy()
    {
        if (target != null) target.Impacted -= OnImpact;
    }

    public void SetTarget(VehicleManager vehicle)
    {
        if (target != null) target.Impacted -= OnImpact;
        target = vehicle;
        target.Impacted += OnImpact;
        body = vehicle.GetComponent<Rigidbody>();

        if (body.interpolation == RigidbodyInterpolation.None)
            Debug.LogWarning($"{vehicle.name}: set the Rigidbody's Interpolate to Interpolate, or the camera will stutter.", vehicle);

        Snap();
    }

    // Call after teleporting the car so the jump isn't read as a huge acceleration.
    public void Snap()
    {
        lastVelocity = body.linearVelocity;
        smoothedAcceleration = Vector3.zero;
        builtUpOffset = Vector3.zero;
        offset = Vector3.zero;
        offsetVelocity = Vector3.zero;
        pivotHeight = target.transform.position.y;
        trauma = 0f;
        if (TryGetFlatDirection(target.transform.forward, out Vector3 heading))
            yaw = Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg;
    }

    // Takes the strongest recent hit rather than adding them up, so scraping along a wall doesn't build to a full shake.
    private void OnImpact(float impactSpeed)
    {
        float strength = Mathf.InverseLerp(minImpactSpeed, Mathf.Max(fullImpactSpeed, minImpactSpeed + 0.01f), impactSpeed);
        trauma = Mathf.Max(trauma, strength);
    }

    void FixedUpdate()
    {
        Vector3 velocity = body.linearVelocity;
        Vector3 acceleration = (velocity - lastVelocity) / Time.fixedDeltaTime;
        lastVelocity = velocity;

        Vector3 local = target.transform.InverseTransformDirection(acceleration);
        smoothedAcceleration = Vector3.Lerp(smoothedAcceleration, local, Damp(accelerationSmoothing, Time.fixedDeltaTime));
    }

    void LateUpdate()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.1f);
        if (dt <= 0f) return;

        Transform car = target.transform;
        float speedT = Mathf.Clamp01(Mathf.Abs(target.SpeedKmh) / target.TopSpeedKmh);
        float effect = speedEffectCurve.Evaluate(speedT);

        UpdateSpring(dt, Mathf.Lerp(1f, topSpeedSwingMultiplier, effect));

        if (TryGetFlatDirection(car.forward, out Vector3 heading))
        {
            if (target.ForwardSpeed > 0f && TryGetFlatDirection(body.linearVelocity, out Vector3 travel))
            {
                float alignment = velocityAlignment * Mathf.Clamp01(target.ForwardSpeed / 10f);
                heading = Vector3.Slerp(heading, travel, alignment);
            }

            float targetYaw = Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg;
            yaw = Mathf.LerpAngle(yaw, targetYaw, Damp(yawFollowRate, dt));
        }
        Quaternion frame = Quaternion.Euler(0f, yaw, 0f);

        Vector3 carPosition = car.position;
        pivotHeight = Mathf.Lerp(pivotHeight, carPosition.y, Damp(heightFollowRate, dt));
        Vector3 basePosition = new Vector3(carPosition.x, pivotHeight, carPosition.z);
        Vector3 pivot = basePosition + Vector3.up * lookHeight;

        Vector3 localPosition = new Vector3(
            0f,
            height - topSpeedHeightDrop * effect,
            -(distance + topSpeedDistanceBoost * effect)
        ) + offset;
        Vector3 position = ResolveCollision(pivot, basePosition + frame * localPosition);
        Vector3 lookPoint = pivot + frame * Vector3.forward * lookAhead;

        shakeWeight = Mathf.MoveTowards(shakeWeight, target.IsGrounded ? 1f : 0f, dt * 4f);
        float shake = shakeAngle * effect * shakeWeight;
        float t = Time.time * shakeFrequency;
        float shakePitch = (Mathf.PerlinNoise(t, 0.37f) - 0.5f) * 2f * shake;
        float shakeYaw = (Mathf.PerlinNoise(0.71f, t) - 0.5f) * 2f * shake;
        float roll = -offset.x * rollPerOffset;

        Quaternion rotation = Quaternion.LookRotation(lookPoint - position, Vector3.up)
            * Quaternion.Euler(shakePitch, shakeYaw, roll);

        if (trauma > 0f)
        {
            // Squared so heavy hits feel violent while light ones stay subtle.
            float impact = trauma * trauma;
            float it = Time.time * impactShakeFrequency;
            rotation *= Quaternion.Euler(
                Noise(it, 0.19f) * impactShakeAngle * impact,
                Noise(it, 0.43f) * impactShakeAngle * impact,
                Noise(it, 0.83f) * impactShakeAngle * impact);
            position += rotation * Vector3.Scale(impactShakeOffset,
                new Vector3(Noise(it, 0.29f), Noise(it, 0.61f), Noise(it, 0.97f))) * impact;
            trauma = Mathf.Max(0f, trauma - dt / impactShakeDuration);
        }

        transform.SetPositionAndRotation(position, rotation);

        cam.fieldOfView = Mathf.Clamp(baseFov + topSpeedFovBoost * effect - offset.z * fovPerOffset, 1f, 179f);
    }

    // The camera hangs off the car on a spring and lags against the car's acceleration,
    // like a passenger's head: thrown back on throttle, forward under braking, outward in corners.
    private void UpdateSpring(float dt, float swingScale)
    {
        Vector3 targetOffset = Vector3.Scale(-smoothedAcceleration,
            new Vector3(lateralResponse * swingScale, verticalResponse, longitudinalResponse));
        float maxSwing = maxOffset.x * swingScale;
        targetOffset.x = Mathf.Clamp(targetOffset.x, -maxSwing, maxSwing);
        targetOffset.y = Mathf.Clamp(targetOffset.y, -maxOffset.y, maxOffset.y);
        targetOffset.z = Mathf.Clamp(targetOffset.z, -maxOffset.z, maxOffset.z);

        // Eased after clamping so hard inputs that saturate the limits still take buildUpTime to reach them.
        // A rate of 3 / time gets ~95% of the way there in buildUpTime.
        builtUpOffset = buildUpTime > 0f
            ? Vector3.Lerp(builtUpOffset, targetOffset, Damp(3f / buildUpTime, dt))
            : targetOffset;

        float omega = 2f * Mathf.PI * springFrequency;
        int steps = Mathf.CeilToInt(dt / MaxSpringStep);
        float h = dt / steps;

        for (int i = 0; i < steps; i++)
        {
            Vector3 springAcceleration = omega * omega * (builtUpOffset - offset) - 2f * springDamping * omega * offsetVelocity;
            offsetVelocity += springAcceleration * h;
            offset += offsetVelocity * h;
        }
    }

    private Vector3 ResolveCollision(Vector3 from, Vector3 to)
    {
        Vector3 direction = to - from;
        float length = direction.magnitude;
        if (length < 0.001f) return to;
        direction /= length;

        int count = Physics.SphereCastNonAlloc(from, collisionRadius, direction, hits, length,
            collisionMask, QueryTriggerInteraction.Ignore);

        float closest = length;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = hits[i];
            if (hit.rigidbody == body || hit.distance <= 0f) continue;
            closest = Mathf.Min(closest, hit.distance);
        }

        return from + direction * closest;
    }

    private static bool TryGetFlatDirection(Vector3 vector, out Vector3 direction)
    {
        direction = new Vector3(vector.x, 0f, vector.z);
        float magnitude = direction.magnitude;
        if (magnitude < 0.01f) return false;
        direction /= magnitude;
        return true;
    }

    private static float Damp(float rate, float dt) => 1f - Mathf.Exp(-rate * dt);

    // Perlin noise remapped to roughly -1..1.
    private static float Noise(float t, float row) => (Mathf.PerlinNoise(t, row) - 0.5f) * 2f;
}
