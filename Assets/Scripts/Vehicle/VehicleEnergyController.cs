using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Controlador de almacenamiento y consumo de energía del vehículo (S2-03).
/// Drena la energía de la batería de forma independiente de la tasa de cuadros (framerate-independent),
/// según la marcha actual y la dirección de la palanca. Clampea la energía restante a un piso mínimo de 0.
/// La única vía de recuperarla es la manivela giratoria del panel trasero (S4-01), que entra por
/// <see cref="RestoreEnergy"/> con techo en <see cref="MaxEnergy"/>.
/// Incluye sistema de telemetría por consola alternable con la tecla 9.
/// </summary>
public class VehicleEnergyController : MonoBehaviour
{
    [Header("Configuración")]
    [Tooltip("Ajustes de energía inicial y tasas/multiplicadores de consumo.")]
    [SerializeField] private VehicleEnergySettings settings;

    [Header("Referencias")]
    [Tooltip("Controlador de movimiento del vehículo del cual se leen marcha y dirección.")]
    [SerializeField] private VehicleMovementController movementController;

    [Header("Telemetría")]
    [SerializeField] private float currentEnergy;

    [Header("Debug")]
    [Tooltip("Activa o desactiva los logs específicos de consumo de energía en consola (Alternar con tecla 9).")]
    [SerializeField] private bool enableEnergyLogs = false;

    [Tooltip("Intervalo en segundos entre reportes periódicos mientras se consume energía.")]
    [SerializeField] private float logInterval = 1.0f;

    private bool wasConsuming = false;
    private Marcha lastLoggedMarcha = Marcha.N;
    private float logTimer = 0f;

    public float CurrentEnergy => currentEnergy;

    /// <summary>
    /// Capacidad del tanque de energía (GDD 16.8.1: 1000 unidades). Es el mismo valor con el que
    /// arranca la partida, para no duplicar la fuente de verdad que ya usan el dial del tanque
    /// (<see cref="EnergyGaugeDial"/>) y la telemetría de consumo.
    /// </summary>
    public float MaxEnergy => settings != null ? settings.InitialEnergy : 1000f;

    /// <summary>True cuando el tanque está lleno y la manivela ya no puede aportar nada (S4-01).</summary>
    public bool IsFull => currentEnergy >= MaxEnergy;

    /// <summary>
    /// True cuando el tanque está vacío (GDD 16.8.1: «Si la Energía llega a cero (0)...»). Es el
    /// único hecho que este controlador aporta al apagado del vehículo (S4-02): quién se apaga y
    /// cuándo lo decide <see cref="VehiclePowerController"/>, que lee esta propiedad en su
    /// <c>LateUpdate</c>. Deliberadamente no hay evento: la energía la mutan tres sistemas en tres
    /// <c>Update</c> distintos sin orden de ejecución definido (consumo por marcha aquí, consumo de
    /// los sensores en SensorEffectsManager y restauración de la manivela a través de la cámara),
    /// así que un evento emitido desde cualquiera de ellos llegaría un frame tarde o reentraría en
    /// mitad de su propio bucle.
    /// </summary>
    public bool IsDepleted => currentEnergy <= 0f;

    public bool EnableEnergyLogs
    {
        get => enableEnergyLogs;
        set => enableEnergyLogs = value;
    }

    // Estado de ejecución, no dato de autoría: lo gobierna VehicleNoClipController y nunca se
    // serializa. Mientras está activo, Update no drena energía (modo no-clip).
    private bool consumptionPaused;

    /// <summary>True mientras el consumo por marcha está en pausa (modo no-clip). No afecta a <see cref="ConsumeStep"/>.</summary>
    public bool ConsumptionPaused
    {
        get => consumptionPaused;
        set => consumptionPaused = value;
    }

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
        wasConsuming = false;
        lastLoggedMarcha = Marcha.N;
        logTimer = 0f;
    }

    /// <summary>
    /// Alterna la visualización de logs de consumo de energía en consola.
    /// Puede invocarse mediante la tecla 9 o por script.
    /// </summary>
    public void ToggleEnergyLogs()
    {
        enableEnergyLogs = !enableEnergyLogs;
        string estado = enableEnergyLogs ? "<color=green>ACTIVADOS</color>" : "<color=red>DESACTIVADOS</color>";
        Debug.Log($"[VehicleEnergy] Logs de consumo de energía: {estado} (Tecla 9).");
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

    /// <summary>
    /// Punto de entrada aditivo para que otros sistemas (p. ej. los sensores, S3-02) descuenten
    /// energía sin alterar el consumo por marcha. Ignora cantidades no positivas, nunca deja la
    /// energía por debajo de 0 y retorna la energía realmente descontada.
    /// </summary>
    public float ConsumeExternal(float amount)
    {
        if (!(amount > 0f) || currentEnergy <= 0f)
            return 0f;

        float consumed = Mathf.Min(amount, currentEnergy);
        currentEnergy -= consumed;
        return consumed;
    }

    /// <summary>
    /// Punto de entrada aditivo para que las acciones manuales de la cabina (la manivela giratoria,
    /// S4-01) devuelvan energía al tanque. Espejo de <see cref="ConsumeExternal"/>: ignora cantidades
    /// no positivas, nunca pasa de <see cref="MaxEnergy"/> y retorna la energía realmente restaurada
    /// (0 si el tanque ya estaba lleno). No altera el consumo por marcha ni el de los sensores.
    /// </summary>
    public float RestoreEnergy(float amount)
    {
        if (!(amount > 0f))
            return 0f;

        float restored = Mathf.Min(amount, MaxEnergy - currentEnergy);
        if (restored <= 0f)
            return 0f;

        currentEnergy += restored;
        return restored;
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
        CheckLogToggleInput();

        // Modo no-clip: el consumo por marcha queda en pausa; el tanque no baja.
        if (consumptionPaused) return;

        if (movementController == null) return;

        Marcha marcha = movementController.CurrentMarcha;
        DireccionPalanca direction = movementController.CurrentDirection;
        bool isConsuming = IsConsumptionActive(marcha, direction) && currentEnergy > 0f;

        EmitTelemetryLogs(marcha, direction, isConsuming);

        float prevEnergy = currentEnergy;
        ConsumeStep(marcha, direction, Time.deltaTime);

        if (enableEnergyLogs && prevEnergy > 0f && currentEnergy <= 0f)
        {
            Debug.LogWarning($"[VehicleEnergy] ⚠ ¡ENERGÍA AGOTADA! La energía del vehículo llegó a 0 unidades.");
        }
    }

    private void CheckLogToggleInput()
    {
        if (Keyboard.current != null)
        {
            bool pressed9 = (Keyboard.current.digit9Key != null && Keyboard.current.digit9Key.wasPressedThisFrame)
                         || (Keyboard.current.numpad9Key != null && Keyboard.current.numpad9Key.wasPressedThisFrame);

            if (pressed9)
            {
                ToggleEnergyLogs();
            }
        }
    }

    private void EmitTelemetryLogs(Marcha marcha, DireccionPalanca direction, bool isConsuming)
    {
        if (!enableEnergyLogs)
        {
            wasConsuming = isConsuming;
            lastLoggedMarcha = marcha;
            return;
        }

        float mult = settings != null ? settings.GetConsumptionMultiplier(marcha) : 0f;
        float rate = settings != null ? settings.BaseConsumptionRate * mult : 0f;
        float maxEnergy = settings != null ? settings.InitialEnergy : 1000f;

        if (isConsuming && !wasConsuming)
        {
            Debug.Log($"[VehicleEnergy] ▶ Consumo INICIADO | Marcha: {marcha} (x{mult:F2} / {mult * 100:0}%), Dirección: {direction}, Tasa: {rate:F2} u/s | Energía: {currentEnergy:F1}/{maxEnergy}");
            logTimer = 0f;
        }
        else if (!isConsuming && wasConsuming)
        {
            Debug.Log($"[VehicleEnergy] ⏹ Consumo DETENIDO | Marcha: {marcha}, Dirección: {direction} | Energía actual: {currentEnergy:F1}/{maxEnergy}");
        }
        else if (isConsuming && marcha != lastLoggedMarcha)
        {
            Debug.Log($"[VehicleEnergy] ⟳ Cambio de marcha en consumo: {lastLoggedMarcha} ➔ {marcha} (x{mult:F2} / {mult * 100:0}%), Tasa: {rate:F2} u/s | Energía: {currentEnergy:F1}/{maxEnergy}");
            logTimer = 0f;
        }
        else if (isConsuming)
        {
            logTimer += Time.deltaTime;
            if (logTimer >= logInterval)
            {
                logTimer = 0f;
                Debug.Log($"[VehicleEnergy] ⚡ Drenando... Marcha: {marcha} ({mult * 100:0}%), Tasa: {rate:F2} u/s | Energía restante: {currentEnergy:F1}/{maxEnergy}");
            }
        }

        wasConsuming = isConsuming;
        lastLoggedMarcha = marcha;
    }
}
