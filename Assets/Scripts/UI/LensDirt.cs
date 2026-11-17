using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RawImage))]
public class LensDirt : MonoBehaviour
{
    [SerializeField] private VehicleManager vehicle;

    [Header("Build Up")]
    [Tooltip("Seconds of wheelspin to go from invisible to fully dirty. Fully dirty is the alpha set on the RawImage's colour.")]
    [SerializeField, Min(0.01f)] private float buildUpTime = 6f;

    [Header("Fade Out")]
    [Tooltip("Seconds after wheelspin stops before the dirt starts fading.")]
    [SerializeField, Min(0f)] private float fadeDelay = 3f;
    [Tooltip("Seconds to fade from fully dirty to invisible.")]
    [SerializeField, Min(0.01f)] private float fadeOutTime = 2f;

    private RawImage image;
    private float maxAlpha;
    private float dirt;
    private float timeSinceSpin;

    void Awake()
    {
        image = GetComponent<RawImage>();
        maxAlpha = image.color.a;

        if (vehicle == null)
        {
            Debug.LogError($"{name}: LensDirt has no vehicle.", this);
            enabled = false;
            return;
        }

        SetAlpha(0f);
    }

    void Update()
    {
        float dt = Time.deltaTime;

        if (vehicle.IsWheelSpinSmoking)
        {
            timeSinceSpin = 0f;
            dirt = Mathf.Min(1f, dirt + dt / buildUpTime);
        }
        else
        {
            timeSinceSpin += dt;
            if (timeSinceSpin > fadeDelay)
                dirt = Mathf.Max(0f, dirt - dt / fadeOutTime);
        }

        SetAlpha(dirt);
    }

    private void SetAlpha(float amount)
    {
        Color c = image.color;
        c.a = maxAlpha * Mathf.SmoothStep(0f, 1f, amount);
        image.color = c;
    }
}
