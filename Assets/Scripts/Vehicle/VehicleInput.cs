using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(VehicleManager))]
public class VehicleInput : MonoBehaviour
{
    [Tooltip("Leave empty to use the project-wide input actions (Project Settings > Input System Package).")]
    [SerializeField] private InputActionAsset actions;
    [Tooltip("Map containing Throttle, Brake, Steer and Handbrake actions.")]
    [SerializeField] private string actionMapName = "Vehicle";

    private VehicleManager vehicle;
    private InputActionMap map;
    private InputAction throttle;
    private InputAction brake;
    private InputAction steer;
    private InputAction handbrake;

    void Awake()
    {
        vehicle = GetComponent<VehicleManager>();

        InputActionAsset asset = actions != null ? actions : InputSystem.actions;
        map = asset.FindActionMap(actionMapName, throwIfNotFound: true);
        throttle = map.FindAction("Throttle", throwIfNotFound: true);
        brake = map.FindAction("Brake", throwIfNotFound: true);
        steer = map.FindAction("Steer", throwIfNotFound: true);
        handbrake = map.FindAction("Handbrake", throwIfNotFound: true);
    }

    void OnEnable()
    {
        map.Enable();
    }

    void OnDisable()
    {
        vehicle.SetInput(0f, 0f, 0f, false);
    }

    void Update()
    {
        vehicle.SetInput(
            throttle.ReadValue<float>(),
            brake.ReadValue<float>(),
            steer.ReadValue<float>(),
            handbrake.IsPressed()
        );
    }
}
