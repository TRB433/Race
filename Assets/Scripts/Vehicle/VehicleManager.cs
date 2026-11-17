using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(Rigidbody))]
public class VehicleManager : MonoBehaviour
{
    public enum Drivetrain { FrontWheelDrive, RearWheelDrive, AllWheelDrive }

    [Header("Wheels")]
    [Tooltip("Visual wheel meshes, in the same order as the wheel colliders.")]
    [SerializeField] private GameObject[] wheelMeshes;
    [Tooltip("Front/rear and left/right are worked out from each collider's position on the car.")]
    [SerializeField] private WheelCollider[] wheelColliders;

    [Header("Wheel Smoke")]
    [Tooltip("Particle system objects that emit smoke while a wheel slides, in the same order as the wheel colliders.")]
    [SerializeField] private GameObject[] wheelSmoke;
    [Tooltip("Sideways (drift / skid) slip above which a wheel smokes. The wheel colliders' sideways extremum slip is where grip peaks.")]
    [SerializeField, Min(0f)] private float smokeSidewaysSlip = 0.3f;
    [Tooltip("Particle system objects that emit smoke during forward wheelspin on the rear wheels. Element 0 = rear left, 1 = rear right.")]
    [SerializeField] private GameObject[] rearWheelSpinSmoke;
    [Tooltip("Forward wheelspin slip above which a rear wheel emits its wheelspin smoke. The wheel colliders' forward extremum slip is where grip peaks.")]
    [SerializeField, Min(0f)] private float smokeForwardSlip = 0.25f;
    [Tooltip("Seconds the smoke stays on after a wheel stops sliding, so brief grip changes don't flicker it on and off.")]
    [SerializeField, Min(0f)] private float smokeLingerTime = 0.2f;
    [Tooltip("Drift smoke particle start size at a standstill.")]
    [SerializeField, Min(0f)] private float smokeMinSize = 0.1f;
    [Tooltip("Drift smoke particle start size at top speed.")]
    [SerializeField, Min(0f)] private float smokeMaxSize = 0.75f;

    [Header("Engine")]
    [SerializeField] private Drivetrain drivetrain = Drivetrain.RearWheelDrive;
    [Tooltip("Forward acceleration from a standstill, in m/s² (9.8 = 1g). Actual acceleration is limited by tyre grip.")]
    [SerializeField, Min(0f)] private float acceleration = 7f;
    [Tooltip("Acceleration multiplier across the speed range. X = current speed / top speed, Y = multiplier.")]
    [SerializeField] private AnimationCurve accelerationCurve = new AnimationCurve(
        new Keyframe(0f, 1f),
        new Keyframe(0.6f, 0.75f),
        new Keyframe(1f, 0f)
    );
    [Tooltip("km/h")]
    [SerializeField, Min(1f)] private float topSpeed = 180f;
    [Tooltip("Reverse acceleration in m/s².")]
    [SerializeField, Min(0f)] private float reverseAcceleration = 4f;
    [Tooltip("km/h")]
    [SerializeField, Min(1f)] private float reverseTopSpeed = 30f;

    [Header("Brakes")]
    [Tooltip("Deceleration at full brake, in m/s².")]
    [SerializeField, Min(0f)] private float brakeDeceleration = 14f;
    [Tooltip("Share of braking done by the front wheels.")]
    [SerializeField, Range(0f, 1f)] private float frontBrakeBias = 0.6f;
    [Tooltip("Deceleration from the handbrake (rear wheels only), in m/s².")]
    [SerializeField, Min(0f)] private float handbrakeDeceleration = 10f;
    [Tooltip("Engine braking / rolling resistance when there is no input, in m/s².")]
    [SerializeField, Min(0f)] private float coastDeceleration = 1.5f;
    [Tooltip("Below this speed (km/h) the brake input switches to reverse, and the car holds still with no input.")]
    [SerializeField, Min(0.1f)] private float reverseSwitchSpeed = 3f;

    [Header("Steering")]
    [Tooltip("Tightest turning radius at low speed, in metres.")]
    [SerializeField, Min(1f)] private float minTurnRadius = 5.5f;
    [Tooltip("Turning radius at full lock when at top speed, in metres. Larger = more stable at speed.")]
    [SerializeField, Min(1f)] private float topSpeedTurnRadius = 45f;
    [Tooltip("Steering is limited so a turn never asks for more sideways acceleration than this, in g (1 = 9.8 m/s²).")]
    [SerializeField, Min(0.1f)] private float maxCorneringG = 1.5f;
    [Tooltip("How quickly the wheels turn toward the steering input, in degrees per second.")]
    [SerializeField, Min(0f)] private float steerSpeed = 150f;
    [Tooltip("How quickly the wheels straighten / change direction, in degrees per second.")]
    [SerializeField, Min(0f)] private float steerReturnSpeed = 250f;

    [Header("Grip")]
    [Tooltip("Multiplies the wheel colliders' forward friction stiffness (traction and braking grip).")]
    [SerializeField, Min(0f)] private float forwardGrip = 1f;
    [Tooltip("Multiplies the front wheels' sideways friction stiffness. Lower than rear = understeer.")]
    [SerializeField, Min(0f)] private float frontSidewaysGrip = 1f;
    [Tooltip("Multiplies the rear wheels' sideways friction stiffness. Lower than front = oversteer.")]
    [SerializeField, Min(0f)] private float rearSidewaysGrip = 1f;
    [Tooltip("Rear sideways grip multiplier while the handbrake is held.")]
    [SerializeField, Range(0f, 1f)] private float handbrakeRearGrip = 0.5f;
    [Tooltip("Downward force per (m/s)², pushing the tyres into the road at speed.")]
    [SerializeField, Min(0f)] private float downforce = 1.5f;

    [Header("Drift")]
    [Tooltip("Angle between where the car points and where it travels, in degrees, at which a drift starts.")]
    [SerializeField, Range(0f, 90f)] private float driftStartAngle = 12f;
    [Tooltip("Angle in degrees below which the drift ends. Keep below the start angle so the drift doesn't flicker on and off.")]
    [SerializeField, Range(0f, 90f)] private float driftEndAngle = 6f;
    [Tooltip("Below this speed (km/h) the car is never considered drifting.")]
    [SerializeField, Min(0f)] private float driftMinSpeed = 25f;
    [Tooltip("Front sideways grip multiplier while drifting.")]
    [SerializeField, Range(0f, 1f)] private float driftFrontGrip = 0.9f;
    [Tooltip("Rear sideways grip multiplier while drifting. Lower = easier to hold the slide.")]
    [SerializeField, Range(0f, 1f)] private float driftRearGrip = 0.6f;
    [Tooltip("Seconds for grip to blend between normal and drift grip when a drift starts or ends.")]
    [SerializeField, Min(0f)] private float driftGripBlendTime = 0.15f;

    [Header("Suspension")]
    [Tooltip("How fast the body bounces on its springs, in Hz. Lower = softer, leans further. Too low and the suspension bottoms out.")]
    [SerializeField, Range(0.5f, 4f)] private float suspensionFrequency = 1.7f;
    [Tooltip("How quickly the body stops bouncing. 1 = settles with no overshoot, ~0.7 = typical road car, lower = wobbles back and forth before settling.")]
    [SerializeField, Range(0.05f, 1.5f)] private float suspensionDamping = 0.3f;

    [Header("Body")]
    [Tooltip("Offset from the automatic centre of mass. Lower = less body roll and harder to flip.")]
    [SerializeField] private Vector3 centerOfMassOffset = new Vector3(0f, -0.25f, 0f);
    [Tooltip("Anti-roll bar strength (N) on the front axle. Higher = less body lean in corners.")]
    [SerializeField, Min(0f)] private float frontAntiRoll = 6000f;
    [Tooltip("Anti-roll bar strength (N) on the rear axle.")]
    [SerializeField, Min(0f)] private float rearAntiRoll = 4000f;
    [Tooltip("Height the tyre forces push on the body, from 0 = road surface (rolls easily in corners) to 1 = centre of mass height (no roll from cornering).")]
    [SerializeField, Range(0f, 1f)] private float tyreForceHeight = 0.7f;

    public float ForwardSpeed { get; private set; }
    public float SpeedKmh => ForwardSpeed * 3.6f;
    public float TopSpeedKmh => topSpeed;
    public float SteerAngle => currentSteerAngle;
    public bool IsGrounded { get; private set; }
    public bool IsDrifting { get; private set; }
    /// <summary>Angle between the car's heading and its direction of travel, in degrees.</summary>
    public float SlipAngle { get; private set; }
    /// <summary>How hard the engine is being driven: 1 = full forward, -1 = full reverse.</summary>
    public float DriveInput { get; private set; }
    /// <summary>True while any rear wheelspin smoke is emitting.</summary>
    public bool IsWheelSpinSmoking { get; private set; }
    /// <summary>Raised for every body collision, with the sudden change in the car's speed it caused, in km/h.</summary>
    public event System.Action<float> Impacted;

    private struct Wheel
    {
        public WheelCollider collider;
        public Transform mesh;
        public ParticleSystem smoke;
        public float smokeTimer;
        public ParticleSystem spinSmoke;
        public float spinSmokeTimer;
        public bool isFront;
        public bool isLeft;
        public bool isDriven;
        public bool detached;
        public WheelFrictionCurve baseForwardFriction;
        public WheelFrictionCurve baseSidewaysFriction;
    }

    private struct Axle
    {
        public int left;
        public int right;
        public bool isFront;
    }

    private Rigidbody rb;
    private Wheel[] wheels;
    private readonly List<Axle> axles = new List<Axle>();
    private int drivenCount;
    private int frontCount;
    private int rearCount;
    private float wheelbase;
    private float halfTrack;

    private float throttleInput;
    private float brakeInput;
    private float steerInput;
    private bool handbrakeInput;
    private float currentSteerAngle;
    // 0 = normal grip, 1 = full drift grip.
    private float driftBlend;

    public void SetInput(float throttle, float brake, float steer, bool handbrake)
    {
        throttleInput = Mathf.Clamp01(throttle);
        brakeInput = Mathf.Clamp01(brake);
        steerInput = Mathf.Clamp(steer, -1f, 1f);
        handbrakeInput = handbrake;
    }

    public int WheelCount => wheels.Length;
    public WheelCollider GetWheelCollider(int index) => wheels[index].collider;
    public Transform GetWheelMesh(int index) => wheels[index].mesh;
    public bool IsWheelDetached(int index) => wheels[index].detached;

    /// <summary>Stops simulating the wheel and moving its mesh, leaving the mesh free to be handed to physics.</summary>
    public void DetachWheel(int index)
    {
        if (wheels[index].detached) return;

        wheels[index].detached = true;
        wheels[index].collider.enabled = false;
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        ApplyCenterOfMass();
        SetupWheels();
        ApplySuspension();
        ApplyTyreForceHeight();

        if (wheelColliders.Length > 0)
            wheelColliders[0].ConfigureVehicleSubsteps(5f, 12, 15);
    }

    void OnValidate()
    {
        if (Application.isPlaying && rb != null)
        {
            ApplyCenterOfMass();
            ApplySuspension();
            ApplyTyreForceHeight();
        }
    }

    private void ApplySuspension()
    {
        if (wheels == null || wheels.Length == 0) return;

        float sprungMass = rb.mass / wheels.Length;
        float angularFrequency = 2f * Mathf.PI * suspensionFrequency;
        float stiffness = sprungMass * angularFrequency * angularFrequency;

        foreach (Wheel w in wheels)
        {
            JointSpring spring = w.collider.suspensionSpring;
            spring.spring = stiffness;
            spring.damper = 2f * suspensionDamping * Mathf.Sqrt(stiffness * sprungMass);
            w.collider.suspensionSpring = spring;
        }
    }

    private void ApplyCenterOfMass()
    {
        rb.ResetCenterOfMass();
        rb.centerOfMass += centerOfMassOffset;
    }

    private void ApplyTyreForceHeight()
    {
        if (wheels == null) return;

        foreach (Wheel w in wheels)
        {
            WheelCollider wc = w.collider;
            // forceAppPointDistance is measured up from the bottom of the wheel at its resting suspension position.
            float restWheelBottom = transform.InverseTransformPoint(wc.transform.TransformPoint(wc.center)).y
                - wc.suspensionDistance * (1f - wc.suspensionSpring.targetPosition)
                - wc.radius;
            wc.forceAppPointDistance = Mathf.Max(0f, (rb.centerOfMass.y - restWheelBottom) * tyreForceHeight);
        }
    }

    private void SetupWheels()
    {
        if (wheelMeshes.Length != wheelColliders.Length)
            Debug.LogError($"{name}: wheelMeshes and wheelColliders must be the same length.", this);
        if (wheelSmoke.Length > 0 && wheelSmoke.Length != wheelColliders.Length)
            Debug.LogError($"{name}: wheelSmoke and wheelColliders must be the same length.", this);
        if (rearWheelSpinSmoke.Length > 0 && rearWheelSpinSmoke.Length != 2)
            Debug.LogError($"{name}: rearWheelSpinSmoke must have exactly 2 entries (rear left, rear right).", this);

        float midZ = 0f;
        foreach (WheelCollider wc in wheelColliders)
            midZ += transform.InverseTransformPoint(wc.transform.position).z;
        midZ /= Mathf.Max(1, wheelColliders.Length);

        wheels = new Wheel[wheelColliders.Length];
        float frontZ = 0f, rearZ = 0f, frontTrack = 0f;

        for (int i = 0; i < wheelColliders.Length; i++)
        {
            WheelCollider wc = wheelColliders[i];
            Vector3 local = transform.InverseTransformPoint(wc.transform.position);
            bool isFront = local.z > midZ;
            bool isLeft = local.x < 0f;

            wheels[i] = new Wheel
            {
                collider = wc,
                mesh = i < wheelMeshes.Length ? wheelMeshes[i].transform : null,
                smoke = i < wheelSmoke.Length ? SetupSmoke(wheelSmoke[i]) : null,
                spinSmoke = !isFront && rearWheelSpinSmoke.Length == 2
                    ? SetupSmoke(rearWheelSpinSmoke[isLeft ? 0 : 1])
                    : null,
                isFront = isFront,
                isLeft = isLeft,
                isDriven = drivetrain == Drivetrain.AllWheelDrive
                    || (drivetrain == Drivetrain.FrontWheelDrive) == isFront,
                baseForwardFriction = wc.forwardFriction,
                baseSidewaysFriction = wc.sidewaysFriction,
            };

            if (wheels[i].isDriven) drivenCount++;
            if (isFront)
            {
                frontCount++;
                frontZ += local.z;
                frontTrack += Mathf.Abs(local.x);
            }
            else
            {
                rearCount++;
                rearZ += local.z;
            }
        }

        frontZ /= Mathf.Max(1, frontCount);
        rearZ /= Mathf.Max(1, rearCount);
        wheelbase = Mathf.Max(0.1f, frontZ - rearZ);
        halfTrack = frontTrack / Mathf.Max(1, frontCount);

        AddAxle(true);
        AddAxle(false);
    }

    private ParticleSystem SetupSmoke(GameObject smokeObject)
    {
        if (smokeObject == null) return null;

        ParticleSystem smoke = smokeObject.GetComponentInChildren<ParticleSystem>(true);
        if (smoke == null)
        {
            Debug.LogError($"{name}: wheel smoke object {smokeObject.name} has no ParticleSystem.", smokeObject);
            return null;
        }

        ParticleSystem.EmissionModule emission = smoke.emission;
        emission.enabled = false;
        smokeObject.SetActive(true);
        return smoke;
    }

    private void AddAxle(bool front)
    {
        int left = -1, right = -1;
        for (int i = 0; i < wheels.Length; i++)
        {
            if (wheels[i].isFront != front) continue;
            if (wheels[i].isLeft) left = i;
            else right = i;
        }
        if (left >= 0 && right >= 0)
            axles.Add(new Axle { left = left, right = right, isFront = front });
    }

    void FixedUpdate()
    {
        ForwardSpeed = Vector3.Dot(rb.linearVelocity, transform.forward);

        IsGrounded = false;
        foreach (Wheel w in wheels)
            IsGrounded |= w.collider.isGrounded;

        UpdateDrift();
        ApplyGrip();
        ApplySteering();
        ApplyDriveAndBrakes();
        ApplyAntiRoll();
        UpdateWheelSmoke();

        if (IsGrounded)
            rb.AddForce(-transform.up * (downforce * rb.linearVelocity.sqrMagnitude));
    }

    void OnCollisionEnter(Collision collision) => RaiseImpact(collision);
    void OnCollisionStay(Collision collision) => RaiseImpact(collision);

    private void RaiseImpact(Collision collision)
    {
        // Measured as the car's change in speed, so light objects barely register however fast they're hit.
        Impacted?.Invoke(collision.impulse.magnitude / rb.mass * 3.6f);
    }

    private void UpdateWheelSmoke()
    {
        float smokeSize = Mathf.Lerp(smokeMinSize, smokeMaxSize, rb.linearVelocity.magnitude / (topSpeed / 3.6f));
        IsWheelSpinSmoking = false;

        for (int i = 0; i < wheels.Length; i++)
        {
            bool grounded = wheels[i].collider.GetGroundHit(out WheelHit hit);
            UpdateSmoke(wheels[i].smoke, ref wheels[i].smokeTimer,
                grounded && Mathf.Abs(hit.sidewaysSlip) > smokeSidewaysSlip);
            IsWheelSpinSmoking |= UpdateSmoke(wheels[i].spinSmoke, ref wheels[i].spinSmokeTimer,
                grounded && wheels[i].isDriven && DriveInput > 0f
                && wheels[i].collider.rpm > 0f && -hit.forwardSlip > smokeForwardSlip);

            if (wheels[i].smoke != null && wheels[i].smoke.emission.enabled)
            {
                ParticleSystem.MainModule main = wheels[i].smoke.main;
                main.startSize = smokeSize;
            }
        }
    }

    // Returns whether the smoke is emitting.
    private bool UpdateSmoke(ParticleSystem smoke, ref float timer, bool sliding)
    {
        if (smoke == null) return false;

        timer = sliding ? smokeLingerTime : timer - Time.fixedDeltaTime;

        ParticleSystem.EmissionModule emission = smoke.emission;
        emission.enabled = sliding || timer > 0f;
        return emission.enabled;
    }

    private void UpdateDrift()
    {
        Vector3 localVelocity = transform.InverseTransformDirection(rb.linearVelocity);
        float planarSpeed = new Vector2(localVelocity.x, localVelocity.z).magnitude;
        SlipAngle = planarSpeed > 0.1f
            ? Mathf.Atan2(Mathf.Abs(localVelocity.x), Mathf.Abs(localVelocity.z)) * Mathf.Rad2Deg
            : 0f;

        if (planarSpeed < driftMinSpeed / 3.6f)
            IsDrifting = false;
        else if (IsDrifting)
            IsDrifting = SlipAngle > driftEndAngle;
        else
            IsDrifting = IsGrounded && SlipAngle > driftStartAngle;

        float target = IsDrifting ? 1f : 0f;
        driftBlend = driftGripBlendTime > 0f
            ? Mathf.MoveTowards(driftBlend, target, Time.fixedDeltaTime / driftGripBlendTime)
            : target;
    }

    private void ApplyGrip()
    {
        float frontDrift = Mathf.Lerp(1f, driftFrontGrip, driftBlend);
        float rearDrift = Mathf.Lerp(1f, driftRearGrip, driftBlend);
        // Handbrake and drift both loosen the rear; use the looser of the two rather than stacking them.
        float rearLoss = Mathf.Min(rearDrift, handbrakeInput ? handbrakeRearGrip : 1f);

        foreach (Wheel w in wheels)
        {
            WheelFrictionCurve forward = w.baseForwardFriction;
            forward.stiffness *= forwardGrip;
            w.collider.forwardFriction = forward;

            WheelFrictionCurve sideways = w.baseSidewaysFriction;
            if (w.isFront)
                sideways.stiffness *= frontSidewaysGrip * frontDrift;
            else
                sideways.stiffness *= rearSidewaysGrip * rearLoss;
            w.collider.sidewaysFriction = sideways;
        }
    }

    private void ApplySteering()
    {
        float speed = Mathf.Abs(ForwardSpeed);
        float speedFactor = Mathf.Clamp01(speed / (topSpeed / 3.6f));
        float gripLimitedRadius = speed * speed / (maxCorneringG * Physics.gravity.magnitude);
        float turnRadius = Mathf.Max(Mathf.Lerp(minTurnRadius, topSpeedTurnRadius, speedFactor), gripLimitedRadius);
        float maxAngle = Mathf.Atan(wheelbase / turnRadius) * Mathf.Rad2Deg;

        float target = steerInput * maxAngle;
        bool returning = target * currentSteerAngle < 0f || Mathf.Abs(target) < Mathf.Abs(currentSteerAngle);
        float rate = returning ? steerReturnSpeed : steerSpeed;
        currentSteerAngle = Mathf.MoveTowards(currentSteerAngle, target, rate * Time.fixedDeltaTime);

        // Ackermann: the inner wheel turns tighter than the outer so both follow the same turn centre.
        float centreRadius = Mathf.Abs(currentSteerAngle) > 0.01f
            ? wheelbase / Mathf.Tan(Mathf.Abs(currentSteerAngle) * Mathf.Deg2Rad)
            : float.PositiveInfinity;
        bool turningRight = currentSteerAngle > 0f;

        foreach (Wheel w in wheels)
        {
            if (!w.isFront) continue;

            if (float.IsPositiveInfinity(centreRadius))
            {
                w.collider.steerAngle = 0f;
                continue;
            }

            bool isInner = turningRight != w.isLeft;
            float wheelRadius = Mathf.Max(0.1f, isInner ? centreRadius - halfTrack : centreRadius + halfTrack);
            w.collider.steerAngle = Mathf.Atan(wheelbase / wheelRadius) * Mathf.Rad2Deg * Mathf.Sign(currentSteerAngle);
        }
    }

    private void ApplyDriveAndBrakes()
    {
        float switchSpeed = reverseSwitchSpeed / 3.6f;
        float drive, brake;

        if (ForwardSpeed > switchSpeed)
        {
            drive = throttleInput;
            brake = brakeInput;
        }
        else if (ForwardSpeed < -switchSpeed)
        {
            drive = -brakeInput;
            brake = throttleInput;
        }
        else
        {
            drive = throttleInput - brakeInput;
            brake = 0f;
        }
        DriveInput = drive;

        float driveAccel = 0f;
        if (drive > 0f)
        {
            float t = ForwardSpeed / (topSpeed / 3.6f);
            if (t < 1f) driveAccel = acceleration * accelerationCurve.Evaluate(Mathf.Clamp01(t)) * drive;
        }
        else if (drive < 0f)
        {
            float t = -ForwardSpeed / (reverseTopSpeed / 3.6f);
            if (t < 1f) driveAccel = -reverseAcceleration * accelerationCurve.Evaluate(Mathf.Clamp01(t)) * -drive;
        }

        float brakeAccel = brakeDeceleration * brake;
        bool noInput = Mathf.Approximately(drive, 0f) && Mathf.Approximately(brake, 0f);
        if (noInput && Mathf.Abs(ForwardSpeed) < switchSpeed)
        {
            brakeAccel = brakeDeceleration;
        }
        else if (noInput && IsGrounded)
        {
            // Small brake torques lock the low-inertia WheelColliders and skid at the tyre friction limit
            // regardless of value, so coasting is applied to the body directly.
            float coast = Mathf.Min(coastDeceleration, Mathf.Abs(ForwardSpeed) / Time.fixedDeltaTime);
            rb.AddForce(-Mathf.Sign(ForwardSpeed) * coast * transform.forward, ForceMode.Acceleration);
        }

        float driveForce = rb.mass * driveAccel;
        float brakeForce = rb.mass * brakeAccel;
        float handbrakeForce = handbrakeInput ? rb.mass * handbrakeDeceleration : 0f;

        foreach (Wheel w in wheels)
        {
            float radius = w.collider.radius;
            bool handbraked = handbrakeInput && !w.isFront;

            float motor = w.isDriven && !handbraked && drivenCount > 0 ? driveForce / drivenCount * radius : 0f;

            float bias = w.isFront ? frontBrakeBias : 1f - frontBrakeBias;
            int axleCount = w.isFront ? frontCount : rearCount;
            float brakeTorque = brakeForce * bias / Mathf.Max(1, axleCount) * radius;
            if (handbraked)
                brakeTorque = Mathf.Max(brakeTorque, handbrakeForce / Mathf.Max(1, rearCount) * radius);

            w.collider.motorTorque = motor;
            w.collider.brakeTorque = brakeTorque;
        }
    }

    private void ApplyAntiRoll()
    {
        foreach (Axle axle in axles)
        {
            if (wheels[axle.left].detached || wheels[axle.right].detached) continue;

            WheelCollider left = wheels[axle.left].collider;
            WheelCollider right = wheels[axle.right].collider;

            bool leftGrounded = TryGetSuspensionTravel(left, out float leftTravel);
            bool rightGrounded = TryGetSuspensionTravel(right, out float rightTravel);

            float force = (leftTravel - rightTravel) * (axle.isFront ? frontAntiRoll : rearAntiRoll);

            if (leftGrounded)
                rb.AddForceAtPosition(left.transform.up * -force, left.transform.position);
            if (rightGrounded)
                rb.AddForceAtPosition(right.transform.up * force, right.transform.position);
        }
    }

    // 0 = fully compressed, 1 = fully extended.
    private static bool TryGetSuspensionTravel(WheelCollider wc, out float travel)
    {
        if (wc.GetGroundHit(out WheelHit hit))
        {
            float hitDepth = -(wc.transform.InverseTransformPoint(hit.point).y - wc.center.y);
            travel = (hitDepth - wc.radius) / wc.suspensionDistance;
            return true;
        }

        travel = 1f;
        return false;
    }

    void LateUpdate()
    {
        foreach (Wheel w in wheels)
        {
            if (w.mesh == null || w.detached) continue;
            w.collider.GetWorldPose(out Vector3 position, out Quaternion rotation);
            w.mesh.SetPositionAndRotation(position, rotation);
        }
    }

    void OnDrawGizmosSelected()
    {
        Rigidbody body = rb != null ? rb : GetComponent<Rigidbody>();
        if (body == null) return;

        Gizmos.color = Color.yellow;
        Vector3 com = Application.isPlaying
            ? body.worldCenterOfMass
            : body.worldCenterOfMass + transform.TransformVector(centerOfMassOffset);
        Gizmos.DrawSphere(com, 0.1f);
    }
}
