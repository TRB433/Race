using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(Rigidbody))]
public class VehicleManager : MonoBehaviour
{
    public enum Drivetrain { FrontWheelDrive, RearWheelDrive, AllWheelDrive }

    // How quickly a wheel in the air stops spinning, per second.
    private const float AirborneSpinDecay = 0.5f;
    // With zero motor torque, PhysX pins slow wheels in place ("sticky" tyres) whatever their friction, which stops
    // the body forces from pulling away. Any non-zero torque switches that off; this much has no visible effect.
    private const float UnstickMotorTorque = 0.001f;
    // The engine fades out over this last share of the rev range, so the car settles at the redline without juddering.
    private const float RevLimiterRange = 0.02f;
    // Smallest gap between the shift points, as a share of the redline.
    private const float MinShiftGap = 0.05f;

    /// <summary>Value of <see cref="Gear"/> in reverse.</summary>
    public const int ReverseGear = -1;

    [Header("Wheels")]
    [Tooltip("Visual wheel meshes, in the same order as the wheel colliders.")]
    [SerializeField] private GameObject[] wheelMeshes;
    [Tooltip("Front/rear and left/right are worked out from each collider's position on the car. The colliders only provide suspension travel: their spring and damper are set from the Suspension settings below, and their friction settings are ignored.")]
    [SerializeField] private WheelCollider[] wheelColliders;

    [Header("Wheel Smoke")]
    [Tooltip("Particle system objects that emit smoke while the car slides sideways, in the same order as the wheel colliders.")]
    [SerializeField] private GameObject[] wheelSmoke;
    [Tooltip("Sideways sliding speed, in km/h, above which the wheels smoke.")]
    [SerializeField, Min(0f)] private float smokeSlideSpeed = 12f;
    [Tooltip("Particle system objects that emit smoke during a wheelspin launch on the rear wheels. Element 0 = rear left, 1 = rear right.")]
    [SerializeField] private GameObject[] rearWheelSpinSmoke;
    [Tooltip("How hard the driven wheels must be spinning on launch, from 0 to 1, before they emit their wheelspin smoke.")]
    [SerializeField, Range(0f, 1f)] private float smokeWheelspin = 0.3f;
    [Tooltip("Seconds the smoke stays on after a wheel stops sliding, so brief grip changes don't flicker it on and off.")]
    [SerializeField, Min(0f)] private float smokeLingerTime = 0.2f;
    [Tooltip("Drift smoke particle start size at a standstill.")]
    [SerializeField, Min(0f)] private float smokeMinSize = 0.1f;
    [Tooltip("Drift smoke particle start size at top speed.")]
    [SerializeField, Min(0f)] private float smokeMaxSize = 0.75f;

    [Header("Engine")]
    [Tooltip("Which wheels must be on the ground to drive the car, and which spin up on launch.")]
    [SerializeField] private Drivetrain drivetrain = Drivetrain.RearWheelDrive;
    [Tooltip("Forward acceleration in first gear at full throttle and peak torque, in m/s² (9.8 = 1g). Higher gears pull less. The tyres never spin it away.")]
    [SerializeField, Min(0f)] private float launchAcceleration = 14f;
    [Tooltip("Engine torque across the rev range, in every gear. X = revs (1 = redline), Y = multiplier on the gear's acceleration.")]
    [SerializeField] private AnimationCurve torqueCurve = new AnimationCurve(
        new Keyframe(0f, 0.7f),
        new Keyframe(0.35f, 0.9f),
        new Keyframe(0.65f, 1f),
        new Keyframe(1f, 0.8f)
    );
    [Tooltip("Engine speed at a standstill.")]
    [SerializeField, Min(0f)] private float idleRpm = 1000f;
    [Tooltip("Highest engine speed. The engine stops pulling here.")]
    [SerializeField, Min(1f)] private float redlineRpm = 7500f;
    [Tooltip("How quickly the engine speed settles at its new value after a shift, per second. Readout only: it doesn't affect the drive.")]
    [SerializeField, Min(0.1f)] private float rpmResponse = 20f;
    [Tooltip("Speed at the redline in top gear, in km/h.")]
    [SerializeField, Min(1f)] private float topSpeed = 180f;
    [Tooltip("Reverse acceleration at peak torque, in m/s².")]
    [SerializeField, Min(0f)] private float reverseAcceleration = 4f;
    [Tooltip("Speed at the redline in reverse, in km/h.")]
    [SerializeField, Min(1f)] private float reverseTopSpeed = 30f;
    [Tooltip("Below this speed (km/h), flooring the throttle spins the driven wheels up for a smoky launch. Visual only: it doesn't slow the launch.")]
    [SerializeField, Min(0f)] private float launchWheelspinSpeed = 30f;

    [Header("Gearbox")]
    [Tooltip("Number of forward gears. They are spread between First Gear Top Speed and Top Speed, so fewer gears = each one lasts longer and reaches a higher speed before shifting.")]
    [SerializeField, Range(1, 10)] private int gearCount = 4;
    [Tooltip("Speed at the redline in first gear, in km/h.")]
    [SerializeField, Min(1f)] private float firstGearTopSpeed = 50f;
    [Tooltip("How the gears between first and top are spread. 0 = each covers the same range of speed, 1 = low gears are short and high gears long, with the same drop in revs on every upshift.")]
    [SerializeField, Range(0f, 1f)] private float gearSpacing = 0.5f;
    [Tooltip("How much pull is lost in higher gears. 1 = realistic (a gear that goes twice as fast pulls half as hard), 0 = every gear pulls as hard as first.")]
    [SerializeField, Range(0f, 1f)] private float gearTorqueFalloff = 0.9f;
    [Tooltip("Revs at which the gearbox shifts up, as a share of the redline. It only shifts up on the throttle, so coasting holds the gear.")]
    [SerializeField, Range(0.5f, 0.98f)] private float upshiftRevs = 0.95f;
    [Tooltip("The gearbox shifts down as soon as the lower gear would run below these revs, as a share of the redline. Higher = more aggressive. Kept a little below Upshift Revs so it doesn't hunt between gears.")]
    [SerializeField, Range(0.1f, 0.95f)] private float downshiftRevs = 0.85f;
    [Tooltip("Seconds without power while shifting up.")]
    [SerializeField, Min(0f)] private float upshiftTime = 0.15f;
    [Tooltip("Seconds without power while shifting down.")]
    [SerializeField, Min(0f)] private float downshiftTime = 0.1f;

    [Header("Brakes")]
    [Tooltip("Deceleration at full brake, in m/s² (9.8 = 1g). The wheels never lock.")]
    [SerializeField, Min(0f)] private float brakeStrength = 28f;
    [Tooltip("Deceleration from the handbrake, in m/s². Kept low so the handbrake swings the car into a drift rather than stopping it.")]
    [SerializeField, Min(0f)] private float handbrakeDrag = 3f;
    [Tooltip("Engine braking / rolling resistance when there is no input, in m/s².")]
    [SerializeField, Min(0f)] private float coastDeceleration = 1.5f;
    [Tooltip("Below this speed (km/h) the brake input switches to reverse, and the car holds still with no input.")]
    [SerializeField, Min(0.1f)] private float reverseSwitchSpeed = 3f;

    [Header("Steering")]
    [Tooltip("Turning radius at full lock at low speed, in metres.")]
    [SerializeField, Min(1f)] private float lowSpeedTurnRadius = 4.5f;
    [Tooltip("Turning radius at full lock at top speed, in metres. The cornering limit below usually widens it further at speed.")]
    [SerializeField, Min(1f)] private float highSpeedTurnRadius = 30f;
    [Tooltip("Steering never asks for more sideways acceleration than this, in g (1 = 9.8 m/s²). Sets how fast the car can take a corner. Keep it below Sideways Grip or the car slides wide instead of turning.")]
    [SerializeField, Min(0.1f)] private float corneringG = 2.5f;
    [Tooltip("Seconds to turn the wheel from straight ahead to full lock.")]
    [SerializeField, Min(0f)] private float steerTime = 0.15f;
    [Tooltip("Seconds to turn the wheel from full lock back to straight ahead.")]
    [SerializeField, Min(0f)] private float steerReturnTime = 0.1f;
    [Tooltip("How quickly the car's rotation catches up with the steering, per second. Higher = sharper turn-in.")]
    [SerializeField, Min(0f)] private float yawResponse = 10f;

    [Header("Grip")]
    [Tooltip("Sideways grip, in g. Up to this much sideways acceleration the tyres stop the car sliding, so it goes exactly where it points.")]
    [SerializeField, Min(0f)] private float sidewaysGrip = 3f;
    [Tooltip("Sideways grip while the handbrake is held, in g. Lower = the back steps out more easily.")]
    [SerializeField, Min(0f)] private float handbrakeGrip = 1f;
    [Tooltip("Extra pull into the road while any wheel touches it, in g. Keeps the car planted over bumps and crests, and hugging banked roads.")]
    [SerializeField, Min(0f)] private float groundStick = 1f;
    [Tooltip("Downward force per (m/s)², pushing the car into the road at speed.")]
    [SerializeField, Min(0f)] private float downforce = 1.5f;

    [Header("Air")]
    [Tooltip("Extra gravity while no wheels touch the ground, in g. Brings the car back down from jumps sooner.")]
    [SerializeField, Min(0f)] private float airGravity = 1f;
    [Tooltip("How strongly the car levels itself while no wheels touch the ground, so it lands on its wheels. Also rolls it back over if it ends up on its side or roof. 0 = off.")]
    [SerializeField, Min(0f)] private float airLeveling = 4f;

    [Header("Drift")]
    [Tooltip("Angle between where the car points and where it travels, in degrees, at which a drift starts.")]
    [SerializeField, Range(0f, 90f)] private float driftStartAngle = 12f;
    [Tooltip("Angle in degrees below which the drift ends. Keep below the start angle so the drift doesn't flicker on and off.")]
    [SerializeField, Range(0f, 90f)] private float driftEndAngle = 6f;
    [Tooltip("Below this speed (km/h) the car is never considered drifting.")]
    [SerializeField, Min(0f)] private float driftMinSpeed = 25f;
    [Tooltip("Sideways grip while drifting, in g. Lower = slides wider.")]
    [SerializeField, Min(0f)] private float driftGrip = 2f;
    [Tooltip("Multiplies how fast steering turns the car while drifting or on the handbrake. Higher = swings the back out further.")]
    [SerializeField, Min(1f)] private float driftSteerBoost = 1.5f;
    [Tooltip("Largest drift angle, in degrees. The car won't rotate further than this, so it doesn't spin out. Keep above the start angle.")]
    [SerializeField, Range(1f, 90f)] private float driftMaxAngle = 40f;
    [Tooltip("Share of the speed a sideways slide would scrub off that is kept while drifting. 1 = drifting costs no speed.")]
    [SerializeField, Range(0f, 1f)] private float driftSpeedRetention = 0.7f;
    [Tooltip("Seconds for grip to blend between normal and drift grip when a drift starts or ends.")]
    [SerializeField, Min(0f)] private float driftGripBlendTime = 0.15f;

    [Header("Suspension")]
    [Tooltip("How fast the body bounces on its springs, in Hz. Lower = softer, leans further. Too low and the ground stick bottoms the suspension out.")]
    [SerializeField, Range(0.5f, 4f)] private float springFrequency = 2.2f;
    [Tooltip("How quickly the body stops bouncing. 1 = settles with no overshoot, ~0.7 = typical road car, lower = wobbles back and forth before settling.")]
    [SerializeField, Range(0.05f, 1.5f)] private float springDamping = 0.55f;

    [Header("Body")]
    [Tooltip("Offset from the automatic centre of mass. Lower = less body roll and harder to flip.")]
    [SerializeField] private Vector3 centerOfMassOffset = new Vector3(0f, -0.25f, 0f);
    [Tooltip("Anti-roll bar strength (N) on the front axle. Higher = less body lean in corners.")]
    [SerializeField, Min(0f)] private float frontAntiRoll = 6000f;
    [Tooltip("Anti-roll bar strength (N) on the rear axle.")]
    [SerializeField, Min(0f)] private float rearAntiRoll = 4000f;
    [Tooltip("Height the grip, drive and brake forces push on the body, from 0 = road surface (leans and pitches the most) to 1 = centre of mass height (stays flat).")]
    [SerializeField, Range(0f, 1f)] private float tyreForceHeight = 0.7f;

    public float ForwardSpeed { get; private set; }
    public float SpeedKmh => ForwardSpeed * 3.6f;
    public float TopSpeedKmh => topSpeed;
    public float SteerAngle => currentSteerAngle;
    public bool IsGrounded { get; private set; }
    public bool IsDrifting { get; private set; }
    /// <summary>Angle between the car's heading and its direction of travel, in degrees.</summary>
    public float SlipAngle { get; private set; }
    /// <summary>How hard the engine is being driven: 1 = full forward, -1 = full reverse. 0 while shifting.</summary>
    public float DriveInput { get; private set; }
    /// <summary>1 = first gear, or <see cref="ReverseGear"/>. While shifting, the gear being shifted into.</summary>
    public int Gear { get; private set; } = 1;
    public int GearCount => gearCount;
    /// <summary>True while the gearbox is between gears and the engine is disconnected from the wheels.</summary>
    public bool IsShifting => shiftTimer > 0f;
    public float EngineRpm { get; private set; }
    public float RedlineRpm => redlineRpm;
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
        public bool grounded;
        public WheelHit hit;
        // Rotation about the axle: speed in radians per second, angle in degrees.
        public float spinSpeed;
        public float spinAngle;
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
    private float wheelbase;
    private float halfTrack;

    private float throttleInput;
    private float brakeInput;
    private float steerInput;
    private bool handbrakeInput;
    // -1 = full left lock, 1 = full right lock.
    private float steering;
    private float currentSteerAngle;
    // Radians per second about the ground normal, positive = turning right.
    private float targetYawRate;
    // 0 = normal grip, 1 = full drift grip.
    private float driftBlend;
    // 0 = no launch wheelspin, 1 = driven wheels spinning at the full launch wheelspin speed.
    private float launchSpin;
    // Seconds until the current shift finishes.
    private float shiftTimer;

    // Share of all wheels, and of the driven wheels, touching the ground.
    private float gripFraction;
    private float driveFraction;
    private Vector3 groundNormal;
    private Vector3 groundForward;
    private Vector3 groundRight;
    private Vector3 tyreForcePoint;

    private float planarSpeed;
    // Degrees from the direction of travel to where the car points, positive = pointing right of travel.
    private float signedSlipAngle;
    private Vector3 lastTravel;
    // How fast the direction of travel is turning, in radians per second, positive = turning right.
    private float travelTurnRate;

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
    /// <summary>How fast the wheel is turning about its axle, in radians per second. Positive = rolling forward.</summary>
    public float GetWheelSpinSpeed(int index) => wheels[index].spinSpeed;

    /// <summary>Where the wheel mesh should be drawn, including steering and spin.</summary>
    public void GetWheelPose(int index, out Vector3 position, out Quaternion rotation)
    {
        WheelCollider wc = wheels[index].collider;
        wc.GetWorldPose(out position, out _);
        // Wheel colliders ignore their own transform's rotation and work in the car's axes,
        // so the colliders' transforms can't be used for wheel directions.
        rotation = transform.rotation * Quaternion.Euler(wheels[index].spinAngle, wc.steerAngle, 0f);
    }

    /// <summary>Stops simulating the wheel and moving its mesh, leaving the mesh free to be handed to physics.</summary>
    public void DetachWheel(int index)
    {
        if (wheels[index].detached) return;

        wheels[index].detached = true;
        wheels[index].grounded = false;
        wheels[index].collider.enabled = false;
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        EngineRpm = idleRpm;
        ApplyCenterOfMass();
        SetupWheels();
        ApplySuspension();

        if (wheelColliders.Length > 0)
            wheelColliders[0].ConfigureVehicleSubsteps(5f, 12, 15);
    }

    void OnValidate()
    {
        if (Application.isPlaying && rb != null)
        {
            ApplyCenterOfMass();
            ApplySuspension();
        }
    }

    private void ApplySuspension()
    {
        if (wheels == null || wheels.Length == 0) return;

        float sprungMass = rb.mass / wheels.Length;
        float angularFrequency = 2f * Mathf.PI * springFrequency;
        float stiffness = sprungMass * angularFrequency * angularFrequency;

        foreach (Wheel w in wheels)
        {
            JointSpring spring = w.collider.suspensionSpring;
            spring.spring = stiffness;
            spring.damper = 2f * springDamping * Mathf.Sqrt(stiffness * sprungMass);
            w.collider.suspensionSpring = spring;
        }
    }

    private void ApplyCenterOfMass()
    {
        rb.ResetCenterOfMass();
        rb.centerOfMass += centerOfMassOffset;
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
        int rearCount = 0;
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
            };

            WheelFrictionCurve friction = wc.forwardFriction;
            friction.stiffness = 0f;
            wc.forwardFriction = friction;
            friction = wc.sidewaysFriction;
            friction.stiffness = 0f;
            wc.sidewaysFriction = friction;
            wc.motorTorque = UnstickMotorTorque;
            wc.brakeTorque = 0f;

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
        float dt = Time.fixedDeltaTime;
        ForwardSpeed = Vector3.Dot(rb.linearVelocity, transform.forward);

        ReadGround();
        UpdateDrift(dt);
        UpdateSteering(dt);
        ApplyDriveAndBrakes(dt);

        if (IsGrounded)
        {
            ApplySidewaysGrip(dt);
            ApplyYaw(dt);
            rb.AddForce(-groundNormal * (groundStick * Physics.gravity.magnitude * rb.mass
                + downforce * rb.linearVelocity.sqrMagnitude));
        }
        else
        {
            ApplyAirControl();
        }

        ApplyAntiRoll();
        UpdateWheelSpin(dt);
        UpdateWheelSmoke();
    }

    void OnCollisionEnter(Collision collision) => RaiseImpact(collision);
    void OnCollisionStay(Collision collision) => RaiseImpact(collision);

    private void RaiseImpact(Collision collision)
    {
        // Measured as the car's change in speed, so light objects barely register however fast they're hit.
        Impacted?.Invoke(collision.impulse.magnitude / rb.mass * 3.6f);
    }

    private void ReadGround()
    {
        int grounded = 0, drivenGrounded = 0;
        Vector3 normal = Vector3.zero, point = Vector3.zero;

        for (int i = 0; i < wheels.Length; i++)
        {
            wheels[i].grounded = !wheels[i].detached && wheels[i].collider.GetGroundHit(out wheels[i].hit);
            if (!wheels[i].grounded) continue;

            grounded++;
            if (wheels[i].isDriven) drivenGrounded++;
            normal += wheels[i].hit.normal;
            point += wheels[i].hit.point;
        }

        IsGrounded = grounded > 0;
        gripFraction = (float)grounded / Mathf.Max(1, wheels.Length);
        driveFraction = (float)drivenGrounded / Mathf.Max(1, drivenCount);
        groundNormal = IsGrounded ? normal.normalized : transform.up;
        groundForward = Vector3.ProjectOnPlane(transform.forward, groundNormal).normalized;
        groundRight = Vector3.Cross(groundNormal, groundForward);

        Vector3 com = rb.worldCenterOfMass;
        float groundDepth = IsGrounded ? Vector3.Dot(point / grounded - com, groundNormal) : 0f;
        tyreForcePoint = com + groundNormal * (groundDepth * (1f - tyreForceHeight));
    }

    private void UpdateDrift(float dt)
    {
        Vector3 travel = Vector3.ProjectOnPlane(rb.linearVelocity, groundNormal);
        planarSpeed = travel.magnitude;

        if (planarSpeed > 0.1f)
        {
            // Measured against the back of the car when reversing, so reversing in a straight line isn't a slide.
            Vector3 heading = ForwardSpeed >= 0f ? groundForward : -groundForward;
            signedSlipAngle = Vector3.SignedAngle(travel, heading, groundNormal);
            travelTurnRate = lastTravel != Vector3.zero
                ? Vector3.SignedAngle(lastTravel, travel, groundNormal) * Mathf.Deg2Rad / dt
                : 0f;
            lastTravel = travel;
        }
        else
        {
            signedSlipAngle = 0f;
            travelTurnRate = 0f;
            lastTravel = Vector3.zero;
        }
        SlipAngle = Mathf.Abs(signedSlipAngle);

        if (planarSpeed < driftMinSpeed / 3.6f)
            IsDrifting = false;
        else if (IsDrifting)
            IsDrifting = SlipAngle > driftEndAngle;
        else
            IsDrifting = IsGrounded && SlipAngle > driftStartAngle;

        float target = IsDrifting ? 1f : 0f;
        driftBlend = driftGripBlendTime > 0f
            ? Mathf.MoveTowards(driftBlend, target, dt / driftGripBlendTime)
            : target;
    }

    private void UpdateSteering(float dt)
    {
        bool returning = steerInput * steering < 0f || Mathf.Abs(steerInput) < Mathf.Abs(steering);
        float time = returning ? steerReturnTime : steerTime;
        steering = time > 0f ? Mathf.MoveTowards(steering, steerInput, dt / time) : steerInput;

        float speed = Mathf.Abs(ForwardSpeed);
        float speedFactor = Mathf.Clamp01(speed / (topSpeed / 3.6f));
        float corneringLimitRadius = speed * speed / (corneringG * Physics.gravity.magnitude);
        float fullLockRadius = Mathf.Max(Mathf.Lerp(lowSpeedTurnRadius, highSpeedTurnRadius, speedFactor), corneringLimitRadius);
        targetYawRate = steering * ForwardSpeed / fullLockRadius;

        // The front wheels only show the turn; the car is rotated directly in ApplyYaw.
        // Ackermann: the inner wheel turns tighter than the outer so both follow the same turn centre.
        float centreRadius = Mathf.Abs(steering) > 0.001f ? fullLockRadius / Mathf.Abs(steering) : float.PositiveInfinity;
        currentSteerAngle = Mathf.Atan(wheelbase / centreRadius) * Mathf.Rad2Deg * Mathf.Sign(steering);
        bool turningRight = steering > 0f;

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
            w.collider.steerAngle = Mathf.Atan(wheelbase / wheelRadius) * Mathf.Rad2Deg * Mathf.Sign(steering);
        }
    }

    private void ApplyDriveAndBrakes(float dt)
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

        UpdateGearbox(drive, dt);
        DriveInput = IsShifting ? 0f : drive;

        launchSpin = DriveInput > 0f && launchWheelspinSpeed > 0f
            ? DriveInput * Mathf.Clamp01(1f - ForwardSpeed / (launchWheelspinSpeed / 3.6f))
            : 0f;

        float driveAccel = DriveInput * UpdateEngine(dt);

        if (!IsGrounded) return;

        float forwardSpeed = Vector3.Dot(rb.linearVelocity, groundForward);
        float accel = driveAccel * driveFraction;
        float stopping = brakeStrength * brake + (handbrakeInput ? handbrakeDrag : 0f);
        bool noInput = Mathf.Approximately(drive, 0f) && Mathf.Approximately(brake, 0f);

        if (noInput && Mathf.Abs(ForwardSpeed) < switchSpeed)
        {
            // Holds the car still, including against the pull of a slope.
            float maxHold = brakeStrength * gripFraction;
            accel += Mathf.Clamp(-forwardSpeed / dt - Vector3.Dot(Physics.gravity, groundForward), -maxHold, maxHold);
        }
        else
        {
            if (noInput && !IsShifting) stopping += coastDeceleration;
            // Never more than it takes to stop, so the brakes don't push the car backwards.
            accel -= Mathf.Sign(forwardSpeed) * Mathf.Min(stopping * gripFraction, Mathf.Abs(forwardSpeed) / dt);
        }

        rb.AddForceAtPosition(groundForward * (accel * rb.mass), tyreForcePoint);
    }

    private void UpdateGearbox(float drive, float dt)
    {
        shiftTimer = Mathf.Max(0f, shiftTimer - dt);

        // Changing direction happens almost at a standstill, so it skips the shift delay to keep pulling away instant.
        if (drive < 0f)
        {
            Gear = ReverseGear;
            shiftTimer = 0f;
        }
        else if (Gear == ReverseGear)
        {
            if (drive > 0f || SpeedKmh > reverseSwitchSpeed) Gear = 1;
        }
        else if (IsGrounded && !IsShifting)
        {
            int target = PickGear(drive);
            if (target == Gear) return;

            shiftTimer = target > Gear ? upshiftTime : downshiftTime;
            Gear = target;
        }
    }

    // Drives aggressively: runs each gear out to the shift point however light the throttle, holds it when coasting,
    // and drops down as soon as a lower gear has room to pull, skipping gears if the car has slowed suddenly.
    private int PickGear(float drive)
    {
        int gear = Mathf.Min(Gear, gearCount);
        float downshift = Mathf.Min(downshiftRevs, upshiftRevs - MinShiftGap);
        while (gear > 1 && GetRoadRevs(gear - 1) < downshift) gear--;
        if (gear != Gear) return gear;

        // Off the throttle it only shifts up to keep a downhill run from over-revving the engine.
        float upshift = drive > 0f ? upshiftRevs : 1f;
        return gear < gearCount && GetRoadRevs(gear) > upshift ? gear + 1 : gear;
    }

    // Returns the acceleration the current gear gives at full throttle, in m/s².
    private float UpdateEngine(float dt)
    {
        float gearTopSpeed = GetGearTopSpeed(Gear);
        float roadRevs = GetRoadRevs(Gear);
        // Launch wheelspin lets the engine rev above what the car's speed alone would give.
        float revs = Mathf.Clamp(roadRevs + launchSpin * launchWheelspinSpeed / gearTopSpeed, Mathf.Min(1f, idleRpm / redlineRpm), 1f);
        EngineRpm = Mathf.Lerp(EngineRpm, revs * redlineRpm, 1f - Mathf.Exp(-rpmResponse * dt));

        float peak = Gear == ReverseGear
            ? reverseAcceleration
            : launchAcceleration * Mathf.Pow(GetGearTopSpeed(1) / gearTopSpeed, gearTorqueFalloff);
        float limiter = Mathf.Clamp01((1f - roadRevs) / RevLimiterRange);
        return peak * torqueCurve.Evaluate(revs) * limiter;
    }

    // Engine speed the car's own speed would give in a gear, as a share of the redline.
    private float GetRoadRevs(int gear)
    {
        float speed = gear == ReverseGear ? -SpeedKmh : SpeedKmh;
        return Mathf.Max(0f, speed) / GetGearTopSpeed(gear);
    }

    /// <summary>Speed at the redline in a gear, in km/h.</summary>
    public float GetGearTopSpeed(int gear)
    {
        if (gear == ReverseGear) return reverseTopSpeed;
        if (gearCount <= 1) return topSpeed;

        float t = (gear - 1f) / (gearCount - 1f);
        float first = Mathf.Min(firstGearTopSpeed, topSpeed);
        float evenSpeeds = Mathf.Lerp(first, topSpeed, t);
        float evenRatios = first * Mathf.Pow(topSpeed / first, t);
        return Mathf.Lerp(evenSpeeds, evenRatios, gearSpacing);
    }

    private void ApplySidewaysGrip(float dt)
    {
        float grip = Mathf.Lerp(sidewaysGrip, driftGrip, driftBlend);
        if (handbrakeInput) grip = Mathf.Min(grip, handbrakeGrip);
        float maxAccel = grip * Physics.gravity.magnitude * gripFraction;

        // Cancels the sideways slide, and a slope's sideways pull, within one step if the grip allows.
        Vector3 velocity = rb.linearVelocity;
        float wanted = -Vector3.Dot(velocity, groundRight) / dt - Vector3.Dot(Physics.gravity, groundRight);
        Vector3 accel = groundRight * Mathf.Clamp(wanted, -maxAccel, maxAccel);

        // In a slide, part of the grip pushes back against the direction of travel. While drifting some of that is
        // dropped so the slide keeps its speed, fading out toward a fully sideways slide so a car knocked sideways
        // still scrubs to a stop.
        if (driftBlend > 0f && planarSpeed > 0.1f)
        {
            Vector3 travelDir = Vector3.ProjectOnPlane(velocity, groundNormal) / planarSpeed;
            float drag = Vector3.Dot(accel, travelDir);
            if (drag < 0f)
            {
                float sidewaysFade = Mathf.Clamp01(1f - (SlipAngle - driftMaxAngle) / Mathf.Max(1f, 90f - driftMaxAngle));
                accel -= travelDir * (drag * driftSpeedRetention * driftBlend * sidewaysFade);
            }
        }

        rb.AddForceAtPosition(accel * rb.mass, tyreForcePoint);
    }

    private void ApplyYaw(float dt)
    {
        float response = Mathf.Min(yawResponse, 1f / dt);
        float target = targetYawRate * Mathf.Lerp(1f, driftSteerBoost, handbrakeInput ? 1f : driftBlend);

        // Past the drift angle limit the car may rotate no faster than its direction of travel is turning,
        // and is pulled back to the limit.
        float excess = (SlipAngle - driftMaxAngle) * Mathf.Deg2Rad;
        if (excess > 0f && planarSpeed > driftMinSpeed / 3.6f)
        {
            float slipSign = Mathf.Sign(signedSlipAngle);
            float limit = travelTurnRate - slipSign * excess * response;
            target = slipSign > 0f ? Mathf.Min(target, limit) : Mathf.Max(target, limit);
        }

        float yawRate = Vector3.Dot(rb.angularVelocity, groundNormal);
        rb.AddTorque(groundNormal * ((target - yawRate) * response * gripFraction), ForceMode.Acceleration);
    }

    private void ApplyAirControl()
    {
        rb.AddForce(Physics.gravity * airGravity, ForceMode.Acceleration);
        if (airLeveling <= 0f) return;

        // A critically damped spring that tips the car upright without touching its spin about the vertical.
        Vector3 worldUp = -Physics.gravity.normalized;
        Vector3 up = transform.up;
        float tilt = Vector3.Angle(up, worldUp) * Mathf.Deg2Rad;
        Vector3 axis = Vector3.Cross(up, worldUp);
        // Exactly upside down there is no single axis to tip about, so roll it over.
        axis = axis.sqrMagnitude > 1e-6f ? axis.normalized : transform.forward;
        Vector3 tumble = Vector3.ProjectOnPlane(rb.angularVelocity, worldUp);

        rb.AddTorque(axis * (tilt * airLeveling * airLeveling) - tumble * (2f * airLeveling), ForceMode.Acceleration);
    }

    private void UpdateWheelSpin(float dt)
    {
        float launchSurfaceSpeed = launchSpin * launchWheelspinSpeed / 3.6f;

        for (int i = 0; i < wheels.Length; i++)
        {
            ref Wheel w = ref wheels[i];
            if (w.detached) continue;

            WheelCollider wc = w.collider;
            if (handbrakeInput && !w.isFront)
            {
                w.spinSpeed = 0f;
            }
            else if (w.grounded)
            {
                Vector3 rolling = Quaternion.AngleAxis(wc.steerAngle, transform.up) * transform.forward;
                float surfaceSpeed = Vector3.Dot(rb.GetPointVelocity(w.hit.point), rolling);
                if (w.isDriven) surfaceSpeed += launchSurfaceSpeed;
                w.spinSpeed = surfaceSpeed / wc.radius;
            }
            else
            {
                w.spinSpeed *= Mathf.Exp(-AirborneSpinDecay * dt);
            }
        }
    }

    private void UpdateWheelSmoke()
    {
        float smokeSize = Mathf.Lerp(smokeMinSize, smokeMaxSize, rb.linearVelocity.magnitude / (topSpeed / 3.6f));
        bool sliding = Mathf.Abs(Vector3.Dot(rb.linearVelocity, groundRight)) * 3.6f > smokeSlideSpeed;
        IsWheelSpinSmoking = false;

        for (int i = 0; i < wheels.Length; i++)
        {
            bool grounded = wheels[i].grounded;
            UpdateSmoke(wheels[i].smoke, ref wheels[i].smokeTimer, grounded && sliding);
            IsWheelSpinSmoking |= UpdateSmoke(wheels[i].spinSmoke, ref wheels[i].spinSmokeTimer,
                grounded && wheels[i].isDriven && launchSpin > smokeWheelspin);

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
                rb.AddForceAtPosition(transform.up * -force, left.transform.position);
            if (rightGrounded)
                rb.AddForceAtPosition(transform.up * force, right.transform.position);
        }
    }

    // 0 = fully compressed, 1 = fully extended.
    private bool TryGetSuspensionTravel(WheelCollider wc, out float travel)
    {
        if (wc.GetGroundHit(out WheelHit hit))
        {
            Vector3 wheelCentre = wc.transform.TransformPoint(wc.center);
            float hitDepth = Vector3.Dot(wheelCentre - hit.point, transform.up);
            travel = (hitDepth - wc.radius) / wc.suspensionDistance;
            return true;
        }

        travel = 1f;
        return false;
    }

    void LateUpdate()
    {
        for (int i = 0; i < wheels.Length; i++)
        {
            ref Wheel w = ref wheels[i];
            if (w.mesh == null || w.detached) continue;

            w.spinAngle = Mathf.Repeat(w.spinAngle + w.spinSpeed * Mathf.Rad2Deg * Time.deltaTime, 360f);
            GetWheelPose(i, out Vector3 position, out Quaternion rotation);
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
