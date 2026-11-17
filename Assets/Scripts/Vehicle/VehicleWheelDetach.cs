using System.Collections;
using UnityEngine;

[RequireComponent(typeof(VehicleManager))]
public class VehicleWheelDetach : MonoBehaviour
{
    private const int MaxContacts = 32;
    private const int CylinderSides = 16;
    private const float MaxWheelSpin = 300f;

    [Header("Impact")]
    [Tooltip("Sudden change in the car's speed from a single hit, in km/h, needed to tear off a wheel right at the point of impact.")]
    [SerializeField, Min(0f)] private float detachImpactSpeed = 50f;
    [Tooltip("Wheels further than this from the point of impact, in metres, never detach. The further a wheel is from the impact, the harder the hit needed to tear it off.")]
    [SerializeField, Min(0.01f)] private float impactRadius = 2f;

    [Header("Detached Wheel")]
    [Tooltip("Mass of a detached wheel, in kg.")]
    [SerializeField, Min(0.1f)] private float wheelMass = 18f;
    [Tooltip("Tyre width of a detached wheel's collider, in metres. Its radius comes from the wheel collider.")]
    [SerializeField, Min(0.01f)] private float wheelWidth = 0.18f;
    [Tooltip("Speed a wheel is thrown outward and upward from the car when it breaks off, in m/s.")]
    [SerializeField, Min(0f)] private float ejectSpeed = 3f;
    [Tooltip("Optional bounce and friction for detached wheels.")]
    [SerializeField] private PhysicsMaterial wheelMaterial;

    private VehicleManager vehicle;
    private Rigidbody rb;
    private Collider[] bodyColliders;
    private readonly ContactPoint[] contacts = new ContactPoint[MaxContacts];
    private Vector3 preImpactVelocity;
    private Vector3 preImpactAngularVelocity;

    void Awake()
    {
        vehicle = GetComponent<VehicleManager>();
        rb = GetComponent<Rigidbody>();
        bodyColliders = System.Array.FindAll(GetComponentsInChildren<Collider>(true), c => !(c is WheelCollider));
    }

    void FixedUpdate()
    {
        // Collision callbacks arrive after the physics step has already bounced the car off whatever it hit.
        preImpactVelocity = rb.linearVelocity;
        preImpactAngularVelocity = rb.angularVelocity;
    }

    void OnCollisionEnter(Collision collision) => HandleImpact(collision);
    void OnCollisionStay(Collision collision) => HandleImpact(collision);

    private void HandleImpact(Collision collision)
    {
        // Measured as the car's change in speed, so light objects barely register however fast they're hit.
        float impactSpeed = collision.impulse.magnitude / rb.mass * 3.6f;
        if (impactSpeed < detachImpactSpeed) return;

        int contactCount = collision.GetContacts(contacts);
        for (int i = 0; i < vehicle.WheelCount; i++)
        {
            if (vehicle.IsWheelDetached(i)) continue;

            vehicle.GetWheelCollider(i).GetWorldPose(out Vector3 wheelPosition, out _);
            float distance = float.PositiveInfinity;
            for (int c = 0; c < contactCount; c++)
                distance = Mathf.Min(distance, Vector3.Distance(contacts[c].point, wheelPosition));

            float falloff = 1f - distance / impactRadius;
            if (impactSpeed * falloff >= detachImpactSpeed)
                Detach(i);
        }
    }

    private void Detach(int index)
    {
        WheelCollider wc = vehicle.GetWheelCollider(index);
        Transform mesh = vehicle.GetWheelMesh(index);
        wc.GetWorldPose(out Vector3 position, out Quaternion rotation);
        float spin = wc.rpm * 2f * Mathf.PI / 60f;
        float radius = wc.radius;

        vehicle.DetachWheel(index);
        if (mesh == null) return;

        mesh.SetParent(null, true);
        mesh.SetPositionAndRotation(position, rotation);
        Vector3 axle = rotation * Vector3.right;

        MeshCollider wheelCollider = mesh.gameObject.AddComponent<MeshCollider>();
        wheelCollider.convex = true;
        wheelCollider.sharedMesh = BuildCylinder(mesh, position, axle, radius, wheelWidth);
        wheelCollider.sharedMaterial = wheelMaterial;

        foreach (Collider body in bodyColliders)
            Physics.IgnoreCollision(wheelCollider, body);
        StartCoroutine(RestoreBodyCollision(wheelCollider));

        Rigidbody wheelBody = mesh.gameObject.AddComponent<Rigidbody>();
        wheelBody.mass = wheelMass;
        wheelBody.interpolation = RigidbodyInterpolation.Interpolate;
        wheelBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        wheelBody.maxAngularVelocity = MaxWheelSpin;

        Vector3 pointVelocity = preImpactVelocity + Vector3.Cross(preImpactAngularVelocity, position - rb.worldCenterOfMass);
        Vector3 outward = transform.right * Mathf.Sign(transform.InverseTransformPoint(position).x);
        wheelBody.linearVelocity = pointVelocity + (outward + transform.up).normalized * (ejectSpeed * Random.Range(0.5f, 1f));
        wheelBody.angularVelocity = preImpactAngularVelocity + axle * spin;
    }

    // The wheel starts inside the car's body collider, so it only collides with the car once it has cleared it.
    private IEnumerator RestoreBodyCollision(Collider wheel)
    {
        WaitForFixedUpdate wait = new WaitForFixedUpdate();
        do yield return wait;
        while (wheel != null && OverlapsBody(wheel));

        if (wheel == null) yield break;
        foreach (Collider body in bodyColliders)
            if (body != null) Physics.IgnoreCollision(wheel, body, false);
    }

    private bool OverlapsBody(Collider wheel)
    {
        foreach (Collider body in bodyColliders)
            if (body != null && body.enabled && wheel.bounds.Intersects(body.bounds)) return true;
        return false;
    }

    // The car model's meshes aren't readable at runtime, so a detached wheel collides as a simple cylinder,
    // built in the wheel mesh's local space so it lines up whatever that transform's scale and rotation.
    private static Mesh BuildCylinder(Transform space, Vector3 centre, Vector3 axle, float radius, float width)
    {
        Vector3 u = Vector3.Cross(axle, Mathf.Abs(axle.y) < 0.9f ? Vector3.up : Vector3.forward).normalized;
        Vector3 v = Vector3.Cross(axle, u);
        Vector3 halfWidth = axle * (width * 0.5f);

        Vector3[] vertices = new Vector3[CylinderSides * 2];
        int[] triangles = new int[CylinderSides * 6 + (CylinderSides - 2) * 6];
        int t = 0;

        for (int i = 0; i < CylinderSides; i++)
        {
            float angle = i * 2f * Mathf.PI / CylinderSides;
            Vector3 rim = centre + (u * Mathf.Cos(angle) + v * Mathf.Sin(angle)) * radius;
            vertices[i] = space.InverseTransformPoint(rim - halfWidth);
            vertices[i + CylinderSides] = space.InverseTransformPoint(rim + halfWidth);

            int next = (i + 1) % CylinderSides;
            triangles[t++] = i; triangles[t++] = next; triangles[t++] = i + CylinderSides;
            triangles[t++] = next; triangles[t++] = next + CylinderSides; triangles[t++] = i + CylinderSides;
        }

        for (int i = 1; i < CylinderSides - 1; i++)
        {
            triangles[t++] = 0; triangles[t++] = i + 1; triangles[t++] = i;
            triangles[t++] = CylinderSides; triangles[t++] = CylinderSides + i; triangles[t++] = CylinderSides + i + 1;
        }

        Mesh mesh = new Mesh { name = "DetachedWheelCollider", vertices = vertices, triangles = triangles };
        mesh.RecalculateBounds();
        return mesh;
    }
}
