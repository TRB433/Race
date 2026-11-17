using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(VehicleManager))]
public class VehicleDeformation : MonoBehaviour
{
    private const int MaxContacts = 32;

    [Header("Impact")]
    [Tooltip("Sudden change in the car's speed from a single hit, in km/h, needed to dent the body.")]
    [SerializeField, Min(0f)] private float minImpactSpeed = 10f;
    [Tooltip("How far the body is pushed in at the point of impact, in metres per km/h of impact speed above the minimum.")]
    [SerializeField, Min(0f)] private float dentPerKmh = 0.005f;
    [Tooltip("Distance from the point of impact, in metres, over which a dent fades out.")]
    [SerializeField, Min(0.01f)] private float dentRadius = 0.8f;
    [Tooltip("Furthest any part of the body can be pushed from its original shape, in metres, however many hits it takes.")]
    [SerializeField, Min(0f)] private float maxDeformation = 0.3f;

    [Header("Body")]
    [Tooltip("Meshes to dent. Leave empty to use every mesh on the car except the wheels. The model needs Read/Write enabled in its import settings.")]
    [SerializeField] private MeshFilter[] bodyMeshes;

    [Header("Impact Effects")]
    [Tooltip("Particle effect prefabs, all spawned together at the point of every impact that dents the body. Each is removed once it has finished playing. Their forward (Z) axis is turned to point away from the car.")]
    [SerializeField] private GameObject[] impactEffects;
    [Tooltip("Shortest time between impact effects, in seconds, so hard contact lasting several physics steps doesn't spawn them every step.")]
    [SerializeField, Min(0f)] private float effectCooldown = 0.2f;

    private class DeformableMesh
    {
        public Transform transform;
        public Renderer renderer;
        public Mesh mesh;
        public Vector3[] original;
        public Vector3[] vertices;
    }

    private VehicleManager vehicle;
    private Rigidbody rb;
    private readonly List<DeformableMesh> meshes = new List<DeformableMesh>();
    private readonly ContactPoint[] contacts = new ContactPoint[MaxContacts];
    private float nextEffectTime;

    void Awake()
    {
        vehicle = GetComponent<VehicleManager>();
        rb = GetComponent<Rigidbody>();
    }

    // VehicleManager finds its wheels in Awake.
    void Start()
    {
        MeshFilter[] filters = bodyMeshes != null && bodyMeshes.Length > 0
            ? bodyMeshes
            : GetComponentsInChildren<MeshFilter>(true);

        foreach (MeshFilter filter in filters)
        {
            if (filter == null || filter.sharedMesh == null || IsWheel(filter.transform)) continue;
            if (!filter.sharedMesh.isReadable)
            {
                Debug.LogError($"{name}: mesh {filter.sharedMesh.name} can't be dented. Enable Read/Write in its model's import settings.", filter);
                continue;
            }

            Mesh mesh = filter.mesh;
            mesh.MarkDynamic();
            meshes.Add(new DeformableMesh
            {
                transform = filter.transform,
                renderer = filter.GetComponent<Renderer>(),
                mesh = mesh,
                original = mesh.vertices,
                vertices = mesh.vertices,
            });
        }
    }

    private bool IsWheel(Transform t)
    {
        for (int i = 0; i < vehicle.WheelCount; i++)
        {
            Transform wheel = vehicle.GetWheelMesh(i);
            if (wheel != null && t.IsChildOf(wheel)) return true;
        }
        return false;
    }

    void OnCollisionEnter(Collision collision) => HandleImpact(collision);
    void OnCollisionStay(Collision collision) => HandleImpact(collision);

    private void HandleImpact(Collision collision)
    {
        // Measured as the car's change in speed, so light objects barely register however fast they're hit.
        float impactSpeed = collision.impulse.magnitude / rb.mass * 3.6f;
        if (impactSpeed < minImpactSpeed) return;

        int contactCount = collision.GetContacts(contacts);
        if (contactCount == 0) return;

        // Contact normals point from the other object into the car, which is the way the body gets pushed.
        Vector3 point = Vector3.zero;
        Vector3 normal = Vector3.zero;
        for (int c = 0; c < contactCount; c++)
        {
            point += contacts[c].point;
            normal += contacts[c].normal;
        }
        if (normal.sqrMagnitude < 1e-6f) return;

        point /= contactCount;
        normal.Normalize();
        Vector3 push = normal * ((impactSpeed - minImpactSpeed) * dentPerKmh);
        foreach (DeformableMesh body in meshes)
            Dent(body, point, push);

        SpawnEffects(point, -normal);
    }

    private void SpawnEffects(Vector3 point, Vector3 outward)
    {
        if (impactEffects == null || Time.time < nextEffectTime) return;
        nextEffectTime = Time.time + effectCooldown;

        Quaternion rotation = Quaternion.LookRotation(outward);
        foreach (GameObject prefab in impactEffects)
        {
            if (prefab == null) continue;
            GameObject effect = Instantiate(prefab, point, rotation);
            Destroy(effect, PlayTime(effect));
        }
    }

    // How long until every particle system in the effect has finished emitting and its last particle has died.
    private static float PlayTime(GameObject effect)
    {
        float longest = 0f;
        foreach (ParticleSystem system in effect.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = system.main;
            float time = MaxValue(main.startDelay) + main.duration + MaxValue(main.startLifetime);
            longest = Mathf.Max(longest, time / Mathf.Max(main.simulationSpeed, 0.01f));
        }
        return longest;
    }

    private static float MaxValue(ParticleSystem.MinMaxCurve value)
    {
        switch (value.mode)
        {
            case ParticleSystemCurveMode.Constant: return value.constant;
            case ParticleSystemCurveMode.TwoConstants: return value.constantMax;
            default: return value.curveMultiplier;
        }
    }

    private void Dent(DeformableMesh body, Vector3 point, Vector3 push)
    {
        if (body.renderer != null && body.renderer.bounds.SqrDistance(point) > dentRadius * dentRadius) return;

        Matrix4x4 toWorld = body.transform.localToWorldMatrix;
        Vector3 localPush = body.transform.InverseTransformVector(push);
        bool changed = false;

        for (int i = 0; i < body.vertices.Length; i++)
        {
            float distance = Vector3.Distance(toWorld.MultiplyPoint3x4(body.vertices[i]), point);
            if (distance >= dentRadius) continue;

            float falloff = Mathf.SmoothStep(0f, 1f, 1f - distance / dentRadius);
            Vector3 offset = body.vertices[i] + localPush * falloff - body.original[i];
            float worldLength = toWorld.MultiplyVector(offset).magnitude;
            if (worldLength > maxDeformation)
                offset *= maxDeformation / worldLength;

            body.vertices[i] = body.original[i] + offset;
            changed = true;
        }

        if (!changed) return;
        body.mesh.vertices = body.vertices;
        body.mesh.RecalculateNormals();
        body.mesh.RecalculateBounds();
    }
}
