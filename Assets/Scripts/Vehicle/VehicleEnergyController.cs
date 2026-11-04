using UnityEngine;

/// <summary>
/// Controlador de almacenamiento y consumo de energía del vehículo (S2-03).
/// Drena la energía de la batería de forma independiente de la tasa de cuadros (framerate-independent),
/// según la marcha actual y la dirección de la palanca. Clampea la energía restante a un piso mínimo de 0.
/// </summary>
public class VehicleEnergyController : MonoBehaviour
{
    [Header("Configuración")]
    [Tooltip("Ajustes de energía inicial y tasas/multiplicadores de consumo.")]
    [SerializeField] private VehicleEnergySettings settings;

    [Header("Referencias")]
    [Tooltip("Controlador de movimiento del vehículo del cual se leen marcha y dirección.")]
    [SerializeField] private VehicleMovementController movementController;

    [SerializeField] private float currentEnergy;

    public float CurrentEnergy => currentEnergy;

    public VehicleEnergySettings Settings
    {
        get => settings;
        set => settings = value;
    }

    public VehicleMovementController MovementController
    {
        get => movementController;
        set => movementController = value;
    }

    public void Initialize()
    {
        currentEnergy = settings != null ? settings.InitialEnergy : 1000f;
    }

    public void ConsumeStep(Marcha marcha, DireccionPalanca direction, float deltaTime)
    {
        if (!IsConsumptionActive(marcha, direction))
            return;

        if (settings == null)
            return;

        float drain = settings.BaseConsumptionRate * settings.GetConsumptionMultiplier(marcha) * deltaTime;
        currentEnergy = Mathf.Max(0f, currentEnergy - drain);
    }

    private bool IsConsumptionActive(Marcha marcha, DireccionPalanca direction)
    {
        if (marcha == Marcha.Reversa) return true;
        if (marcha == Marcha.N)       return false;
        return direction == DireccionPalanca.Frente
            || direction == DireccionPalanca.Derecha
            || direction == DireccionPalanca.Izquierda;
    }

    private void Awake()
    {
        if (settings == null)
            settings = ScriptableObject.CreateInstance<VehicleEnergySettings>();
        Initialize();
    }

    private void Start()
    {
        if (movementController == null)
            movementController = GetComponentInParent<VehicleMovementController>();
    }

    private void Update()
    {
        if (movementController == null) return;
        ConsumeStep(movementController.CurrentMarcha, movementController.CurrentDirection, Time.deltaTime);
    }
}
