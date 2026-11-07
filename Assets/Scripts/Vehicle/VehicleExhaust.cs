using UnityEngine;

[RequireComponent(typeof(ParticleSystem))]
public class VehicleExhaust : MonoBehaviour
{
    [Tooltip("Rate over Time multiplier at full throttle (forward or reverse). 2 = double the smoke.")]
    [SerializeField, Min(0f)] private float acceleratingRateMultiplier = 2f;

    private VehicleManager vehicle;
    private ParticleSystem.EmissionModule emission;
    private float baseRate;

    void Awake()
    {
        vehicle = GetComponentInParent<VehicleManager>();
        if (vehicle == null)
            Debug.LogError($"{name}: VehicleExhaust needs a VehicleManager on a parent object.", this);

        emission = GetComponent<ParticleSystem>().emission;
        baseRate = emission.rateOverTimeMultiplier;
    }

    void Update()
    {
        if (vehicle == null) return;

        float throttle = Mathf.Abs(vehicle.DriveInput);
        emission.rateOverTimeMultiplier = baseRate * Mathf.Lerp(1f, acceleratingRateMultiplier, throttle);
    }
}
