using UnityEngine;

// Keeps a fixed set of particles in a box around this object. Particles that leave one side
// come back in on the opposite side, so the density stays the same however fast the car goes.
// Needs the particle system's Simulation Space set to World.
[RequireComponent(typeof(ParticleSystem))]
public class WorldParticles : MonoBehaviour
{
    [Tooltip("Size of the box the particles fill, in metres. Smaller = denser.")]
    [SerializeField] private Vector3 size = new Vector3(80f, 12f, 80f);
    [Tooltip("Centre of the box relative to this object, in metres. Doesn't rotate with the car.")]
    [SerializeField] private Vector3 offset = new Vector3(0f, 5f, 0f);

    private ParticleSystem system;
    private ParticleSystem.Particle[] particles;
    private bool scattered;

    private Vector3 Center => transform.position + offset;

    void Awake()
    {
        system = GetComponent<ParticleSystem>();
        particles = new ParticleSystem.Particle[system.main.maxParticles];
    }

    void OnValidate()
    {
        size = Vector3.Max(size, Vector3.one);
    }

    void LateUpdate()
    {
        int count = system.GetParticles(particles);
        if (count == 0) return;

        Vector3 min = Center - size * 0.5f;

        for (int i = 0; i < count; i++)
        {
            particles[i].position = scattered
                ? Wrap(particles[i].position, min)
                : min + Vector3.Scale(size, new Vector3(Random.value, Random.value, Random.value));

            // Never let them expire, as nothing emits replacements.
            particles[i].remainingLifetime = particles[i].startLifetime;
        }

        scattered = true;
        system.SetParticles(particles, count);
    }

    private Vector3 Wrap(Vector3 position, Vector3 min)
    {
        return new Vector3(
            min.x + Mathf.Repeat(position.x - min.x, size.x),
            min.y + Mathf.Repeat(position.y - min.y, size.y),
            min.z + Mathf.Repeat(position.z - min.z, size.z));
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(Center, size);
    }
}
