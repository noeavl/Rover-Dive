using System;
using UnityEngine;

/// <summary>
/// Núcleo compartido de todos los sensores del vehículo (GDD 16.8.3).
/// Gestiona el ciclo de vida del escaneo, la unicidad de los efectos registrados
/// y la tolerancia a configuraciones nulas. La configuración se inyecta mediante
/// <see cref="Initialize"/>; este componente no carga configuración en Awake/Start.
/// </summary>
public abstract class SensorBase : MonoBehaviour
{
    /// <summary>Tipo de sensor concreto (Izquierdo, Frente, Derecho o Trasero).</summary>
    public abstract SensorType Type { get; }

    /// <summary>Configuración activa del sensor. Puede ser null antes de Initialize.</summary>
    public SensorConfig Config { get; set; }

    /// <summary>Etapa actual del ciclo de vida del sensor.</summary>
    public SensorStage CurrentStage { get; protected set; }

    /// <summary>Identificador incremental del escaneo actual (monótono durante la vida del sensor).</summary>
    public int CurrentScanId { get; protected set; }

    /// <summary>True mientras el sensor muestra información exterior de un escaneo activo.</summary>
    public bool IsScanActive => CurrentStage == SensorStage.ExteriorInformation;

    /// <summary>True mientras el minijuego del escaneo en curso esté completado.</summary>
    public bool IsMinigameCompleted { get; protected set; }

    /// <summary>True si el minijuego puede empezar ahora (falso durante un escaneo o una recarga).</summary>
    public virtual bool CanStartMinigame => !IsScanActive;

    /// <summary>True si la pantalla muestra la cuenta regresiva del escaneo como texto de estado.</summary>
    public virtual bool ShowsScanCountdown => true;

    /// <summary>True si el minijuego arranca solo al enfocar la pantalla; falso si espera un botón.</summary>
    public virtual bool StartsMinigameOnFocus => true;

    /// <summary>Notifica que el intento del minijuego falló. Por defecto no cambia nada.</summary>
    public virtual void NotifyMinigameFailed()
    {
    }

    /// <summary>Efectos registrados para el escaneo activo (null si no hay escaneo).</summary>
    public RegisteredEffects CurrentRegisteredEffects { get; protected set; }

    /// <summary>Tiempo transcurrido del escaneo activo en segundos.</summary>
    public float CurrentScanElapsedTime { get; protected set; }

    /// <summary>Duración total del escaneo activo en segundos.</summary>
    public float TotalScanDuration { get; protected set; }

    /// <summary>Cantidad de actualizaciones discretas ejecutadas en el escaneo activo.</summary>
    public int UpdateCountInCurrentScan { get; protected set; }

    /// <summary>
    /// Se emite una sola vez por escaneo, justo después de registrar sus efectos al
    /// completarse el minijuego ("escaneo completado" en S3-02). Los consumidores (p. ej.
    /// <see cref="SensorEffectsManager"/>) aplican los efectos a partir de esta instantánea.
    /// Un consumidor que lance una excepción no interrumpe el flujo del sensor.
    /// </summary>
    public event Action<SensorBase, RegisteredEffects> ScanEffectsRegistered;

    /// <summary>
    /// Inicializa el sensor con la configuración indicada (por defecto la del tipo concreto)
    /// y deja el estado de escaneo en reposo. No reinicia <see cref="CurrentScanId"/>.
    /// </summary>
    public virtual void Initialize(SensorConfig config = null)
    {
        Config = config != null ? config : SensorConfig.CreateDefault(Type);

        CurrentStage = SensorStage.Inactive;
        IsMinigameCompleted = false;
        CurrentRegisteredEffects = null;
        CurrentScanElapsedTime = 0f;
        TotalScanDuration = 0f;
        UpdateCountInCurrentScan = 0;
    }

    /// <summary>
    /// Notifica que el minijuego del sensor se completó y, si no hay un escaneo activo,
    /// inicia uno nuevo registrando una única instantánea de efectos.
    /// Devuelve false sin efectos secundarios si ya existe un escaneo activo.
    /// </summary>
    public virtual bool NotifyMinigameCompleted(float frontDistance = 0f)
    {
        if (IsScanActive)
        {
            return false;
        }

        SensorConfig config = Config != null ? Config : SensorConfig.CreateDefault(Type);

        CurrentScanId++;
        IsMinigameCompleted = true;
        TotalScanDuration = config.CalculateScanDuration(frontDistance);
        CurrentStage = SensorStage.ExteriorInformation;
        CurrentScanElapsedTime = 0f;
        UpdateCountInCurrentScan = 0;

        CurrentRegisteredEffects = new RegisteredEffects
        {
            scanId = CurrentScanId,
            sensorType = config.sensorType,
            energyConsumptionPercentage = config.energyConsumptionPercentage,
            energyConsumptionDuration = config.energyConsumptionDuration,
            consumptionRegistered = true,
            attractionIncreasePercentage = config.attractionIncreasePercentage,
            attractionRegistered = true,
            reactionIncreasePercentage = config.reactionIncreasePercentage,
            reactionRegistered = true,
            attractionAreaModifierPercentage = config.attractionAreaModifierPercentage,
            attractionAreaDuration = config.attractionAreaDuration,
            attractionAreaRegistered = true
        };

        RaiseScanEffectsRegistered(CurrentRegisteredEffects);
        return true;
    }

    /// <summary>
    /// Notifica a cada consumidor de <see cref="ScanEffectsRegistered"/> de forma aislada:
    /// la excepción de uno se registra en consola y no impide notificar a los demás.
    /// </summary>
    private void RaiseScanEffectsRegistered(RegisteredEffects effects)
    {
        Action<SensorBase, RegisteredEffects> handlers = ScanEffectsRegistered;
        if (handlers == null)
        {
            return;
        }

        foreach (Delegate handler in handlers.GetInvocationList())
        {
            try
            {
                ((Action<SensorBase, RegisteredEffects>)handler)(this, effects);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }
    }

    /// <summary>
    /// Ejecuta una actualización discreta del escaneo activo. No hace nada si el escaneo
    /// no está activo y nunca vuelve a registrar ni modifica los efectos del escaneo.
    /// </summary>
    public virtual void TriggerInformationUpdate()
    {
        if (!IsScanActive)
        {
            return;
        }

        UpdateCountInCurrentScan++;
    }

    /// <summary>
    /// Avanza el tiempo del escaneo activo y lo completa al alcanzar su duración total.
    /// No hace nada si el escaneo no está activo.
    /// </summary>
    public virtual void Tick(float deltaTime)
    {
        if (!IsScanActive)
        {
            return;
        }

        CurrentScanElapsedTime += deltaTime;

        if (CurrentScanElapsedTime >= TotalScanDuration)
        {
            CompleteScan();
        }
    }

    /// <summary>
    /// Finaliza el escaneo activo devolviendo el sensor a reposo (Inactive).
    /// Es seguro invocarlo cuando no hay escaneo activo.
    /// </summary>
    public virtual void CompleteScan()
    {
        if (!IsScanActive)
        {
            return;
        }

        CurrentStage = SensorStage.Inactive;
        IsMinigameCompleted = false;
        CurrentScanElapsedTime = 0f;
        UpdateCountInCurrentScan = 0;
        CurrentRegisteredEffects = null;
    }

    /// <summary>
    /// Cancela el escaneo en curso limpiando su estado y sus efectos. Es seguro invocarlo
    /// cuando el sensor está inactivo y deja el sensor listo para un escaneo limpio.
    /// </summary>
    public virtual void CancelScan()
    {
        CurrentStage = SensorStage.Inactive;
        IsMinigameCompleted = false;
        CurrentScanElapsedTime = 0f;
        UpdateCountInCurrentScan = 0;
        CurrentRegisteredEffects = null;
    }

    /// <summary>
    /// Reinicia el sensor al estado previo a cualquier escaneo. Conserva el identificador
    /// de escaneo (monótono) para que los consumidores no confundan escaneos.
    /// </summary>
    public virtual void ResetSensor()
    {
        CancelScan();
        TotalScanDuration = 0f;
    }
}
