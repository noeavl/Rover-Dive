using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Conexión única central entre los sensores y el juego (S3-02). Recibe el evento
/// "escaneo completado" de cada sensor (<see cref="SensorBase.ScanEffectsRegistered"/>) y,
/// una sola vez por escaneo, aplica sus efectos según la tabla de configuración del sensor:
/// <list type="number">
/// <item>Consumo de energía: X% del Ratio de consumo actual durante N segundos.</item>
/// <item>Atención del entorno: incremento de Atracción del vehículo.</item>
/// <item>Reacción del enemigo: incremento de Reacción de los Interesados.</item>
/// <item>Área de Atracción: modificación temporal.</item>
/// </list>
/// Trabaja solo con los puertos <see cref="IVehicleEnergySource"/>, <see cref="IEnvironmentAttention"/>
/// y <see cref="IEnemyReaction"/>, de modo que los sistemas definitivos de S4/S5 se integran
/// sin tocar los sensores ni este gestor.
/// </summary>
public class SensorEffectsManager : MonoBehaviour
{
    private const float RemainingEpsilon = 1e-5f;

    [Header("Referencias (opcionales: en Play Mode se resuelven solas)")]
    [Tooltip("Sensores del vehículo. Vacío = se busca en este GameObject o en la escena.")]
    [SerializeField] private VehicleSensorController sensorController;

    [Tooltip("Sistema de energía del vehículo (S2-03). Vacío = se busca en la escena.")]
    [SerializeField] private VehicleEnergyController energyController;

    [Tooltip("Componente que implementa IEnvironmentAttention. Vacío = se busca en la escena; " +
             "si solo existe el provisional (o ninguno) se usa ProvisionalEnvironmentAttention.")]
    [SerializeField] private MonoBehaviour attentionProvider;

    [Tooltip("Componente que implementa IEnemyReaction. Vacío = se busca en la escena; " +
             "si solo existe el provisional (o ninguno) se usa ProvisionalEnemyReaction.")]
    [SerializeField] private MonoBehaviour reactionProvider;

    [Header("Debug")]
    [Tooltip("Escribe en consola un resumen de cada escaneo aplicado.")]
    [SerializeField] private bool logImpacts = true;

    private readonly HashSet<(SensorType, int)> appliedScans = new HashSet<(SensorType, int)>();
    private readonly List<ActiveConsumption> activeConsumptions = new List<ActiveConsumption>();
    private readonly Dictionary<SensorType, SensorImpactRecord> lastImpacts = new Dictionary<SensorType, SensorImpactRecord>();
    private readonly List<SensorBase> subscribedSensors = new List<SensorBase>();

    /// <summary>Se emite después de aplicar los efectos de un escaneo.</summary>
    public event Action<SensorImpactRecord> ImpactApplied;

    /// <summary>Controlador de sensores cuyos escaneos se escuchan.</summary>
    public VehicleSensorController SensorController => sensorController;

    /// <summary>Puerto de energía conectado (null si no hay sistema de energía).</summary>
    public IVehicleEnergySource Energy { get; private set; }

    /// <summary>Puerto de atención del entorno conectado (null si no hay).</summary>
    public IEnvironmentAttention Attention { get; private set; }

    /// <summary>Puerto de reacción del enemigo conectado (null si no hay).</summary>
    public IEnemyReaction Reaction { get; private set; }

    /// <summary>Cantidad de escaneos cuyos efectos se aplicaron.</summary>
    public int AppliedScanCount => appliedScans.Count;

    /// <summary>Cantidad de consumos de energía de sensores todavía en curso.</summary>
    public int ActiveConsumptionCount => activeConsumptions.Count;

    /// <summary>Energía total descontada por los sensores (unidades).</summary>
    public float TotalEnergyConsumed { get; private set; }

    /// <summary>Atracción total aplicada por los sensores (puntos).</summary>
    public float TotalAttractionAdded { get; private set; }

    /// <summary>Reacción total sumada por los sensores (puntos porcentuales).</summary>
    public float TotalReactionAdded { get; private set; }

    /// <summary>Modificación de Área total sumada por los sensores (puntos porcentuales).</summary>
    public float TotalAreaAdded { get; private set; }

    /// <summary>Activa o desactiva el resumen en consola de cada escaneo aplicado.</summary>
    public bool LogImpacts
    {
        get => logImpacts;
        set => logImpacts = value;
    }

    private void Start()
    {
        ResolveDependencies();
        SubscribeToSensors();
    }

    private void Update()
    {
        Tick(Time.deltaTime);
    }

    private void OnDestroy()
    {
        UnsubscribeFromSensors();
    }

    /// <summary>
    /// Conecta explícitamente los sensores y los tres puertos, y se suscribe a los sensores.
    /// Es seguro invocarlo varias veces: nunca deja suscripciones duplicadas.
    /// </summary>
    public void Bind(
        VehicleSensorController sensors,
        IVehicleEnergySource energy,
        IEnvironmentAttention attention,
        IEnemyReaction reaction)
    {
        sensorController = sensors;
        Energy = energy;
        Attention = attention;
        Reaction = reaction;
        SubscribeToSensors();
    }

    /// <summary>
    /// Completa las dependencias que falten sin reemplazar las ya conectadas:
    /// sensores (este GameObject o la escena), energía (<see cref="VehicleEnergyController"/>
    /// de la escena) y atención/reacción (componente asignado, implementación definitiva de la
    /// escena o, en su defecto, la provisional en este GameObject).
    /// </summary>
    public void ResolveDependencies()
    {
        if (sensorController == null)
        {
            sensorController = GetComponent<VehicleSensorController>();
        }

        if (sensorController == null)
        {
            sensorController = FindFirstObjectByType<VehicleSensorController>();
        }

        if (Energy == null)
        {
            if (energyController == null)
            {
                energyController = FindFirstObjectByType<VehicleEnergyController>();
            }

            if (energyController != null)
            {
                Energy = new VehicleEnergySensorAdapter(energyController);
            }
        }

        if (Attention == null)
        {
            Attention = ResolveProvider<IEnvironmentAttention, ProvisionalEnvironmentAttention>(attentionProvider);
        }

        if (Reaction == null)
        {
            Reaction = ResolveProvider<IEnemyReaction, ProvisionalEnemyReaction>(reactionProvider);
        }
    }

    /// <summary>
    /// (Re)suscribe el gestor al evento de escaneo de los cuatro sensores del controlador.
    /// </summary>
    public void SubscribeToSensors()
    {
        UnsubscribeFromSensors();

        if (sensorController == null)
        {
            return;
        }

        foreach (SensorType type in Enum.GetValues(typeof(SensorType)))
        {
            SensorBase sensor = sensorController.GetSensor(type);
            if (sensor == null)
            {
                continue;
            }

            sensor.ScanEffectsRegistered += HandleScanEffectsRegistered;
            subscribedSensors.Add(sensor);
        }
    }

    /// <summary>
    /// Aplica una sola vez los efectos de un escaneo. Retorna false si los efectos son nulos
    /// o si ese escaneo (tipo de sensor + id) ya se aplicó.
    /// </summary>
    public bool ApplyScanEffects(RegisteredEffects effects)
    {
        if (effects == null)
        {
            return false;
        }

        if (!appliedScans.Add((effects.sensorType, effects.scanId)))
        {
            return false;
        }

        var record = new SensorImpactRecord(effects.sensorType, effects.scanId);
        GameObject vehicle = sensorController != null ? sensorController.gameObject : gameObject;

        ApplyEnergy(effects, record);
        ApplyAttention(effects, record, vehicle);
        ApplyReaction(effects, record, vehicle);
        ApplyArea(effects, record, vehicle);

        TotalAttractionAdded += record.AttractionAdded;
        TotalReactionAdded += record.ReactionAdded;
        TotalAreaAdded += record.AreaAdded;
        lastImpacts[effects.sensorType] = record;

        if (logImpacts)
        {
            Debug.Log(BuildLogLine(record), this);
        }

        ImpactApplied?.Invoke(record);
        return true;
    }

    /// <summary>
    /// Avanza los consumos de energía en curso y descuenta la parte correspondiente a
    /// <paramref name="deltaTime"/> (independiente del framerate).
    /// </summary>
    public void Tick(float deltaTime)
    {
        if (deltaTime <= 0f || activeConsumptions.Count == 0)
        {
            return;
        }

        for (int i = activeConsumptions.Count - 1; i >= 0; i--)
        {
            ActiveConsumption consumption = activeConsumptions[i];
            float step = Mathf.Min(deltaTime, consumption.Remaining);
            float requested = consumption.Record.EnergyRatePerSecond * step;
            float consumed = Energy != null ? Energy.ConsumeEnergy(requested) : 0f;

            consumption.Record.EnergyConsumed += consumed;
            TotalEnergyConsumed += consumed;
            consumption.Remaining -= step;

            if (consumption.Remaining <= RemainingEpsilon)
            {
                consumption.Record.IsConsuming = false;
                activeConsumptions.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// Descarta los consumos de energía que siguieran corriendo (S4-02). Los efectos de un escaneo se
    /// registran al empezarlo, no al terminarlo, así que un escaneo cancelado por el apagado dejaría su
    /// consumo cobrándose solo: se comería las primeras unidades que la manivela devolviera al tanque.
    /// Conserva deliberadamente los escaneos ya aplicados (la unicidad por scanId debe sobrevivir al
    /// ciclo de apagado) y los totales acumulados.
    /// </summary>
    public void ClearActiveConsumptions()
    {
        if (activeConsumptions.Count == 0)
        {
            return;
        }

        foreach (ActiveConsumption consumption in activeConsumptions)
        {
            consumption.Record.IsConsuming = false;
        }

        activeConsumptions.Clear();
    }

    /// <summary>Último escaneo aplicado del sensor indicado, o null si aún no hay ninguno.</summary>
    public SensorImpactRecord GetLastImpact(SensorType type)
    {
        return lastImpacts.TryGetValue(type, out SensorImpactRecord record) ? record : null;
    }

    private void HandleScanEffectsRegistered(SensorBase sensor, RegisteredEffects effects)
    {
        ApplyScanEffects(effects);
    }

    private void UnsubscribeFromSensors()
    {
        for (int i = 0; i < subscribedSensors.Count; i++)
        {
            if (subscribedSensors[i] != null)
            {
                subscribedSensors[i].ScanEffectsRegistered -= HandleScanEffectsRegistered;
            }
        }

        subscribedSensors.Clear();
    }

    private void ApplyEnergy(RegisteredEffects effects, SensorImpactRecord record)
    {
        record.EnergyConnected = Energy != null;
        record.EnergyConsumptionPercentage = effects.energyConsumptionPercentage;
        record.EnergyConsumptionDuration = effects.energyConsumptionDuration;

        if (Energy == null || !effects.HasConsumptionModification || effects.energyConsumptionDuration <= 0f)
        {
            return;
        }

        record.ConsumptionRatio = Energy.CurrentConsumptionRatio;
        record.EnergyRatePerSecond = record.ConsumptionRatio * effects.energyConsumptionPercentage / 100f;
        record.EnergyPlanned = record.EnergyRatePerSecond * effects.energyConsumptionDuration;

        if (record.EnergyRatePerSecond > 0f)
        {
            record.IsConsuming = true;
            activeConsumptions.Add(new ActiveConsumption(record, effects.energyConsumptionDuration));
        }
    }

    private void ApplyAttention(RegisteredEffects effects, SensorImpactRecord record, GameObject vehicle)
    {
        record.AttentionConnected = Attention != null;
        if (Attention == null || !effects.HasAttractionModification)
        {
            return;
        }

        record.AttractionAdded = Attention.IncreaseAttraction(vehicle, effects.attractionIncreasePercentage);
    }

    private void ApplyReaction(RegisteredEffects effects, SensorImpactRecord record, GameObject vehicle)
    {
        record.ReactionConnected = Reaction != null;
        if (Reaction == null || !effects.HasReactionModification)
        {
            return;
        }

        // El radio lo informa el puerto de atención: decide qué Interesados están dentro del Área
        // de Atracción. Se consulta antes de ApplyArea, así que es el radio previo a la expansión.
        float areaRadius = Attention != null ? Attention.GetAttractionRadius(vehicle) : 0f;
        record.AttractionAreaRadius = areaRadius;
        record.ReactionAdded = Reaction.IncreaseReaction(vehicle, effects.reactionIncreasePercentage, areaRadius);
    }

    private void ApplyArea(RegisteredEffects effects, SensorImpactRecord record, GameObject vehicle)
    {
        if (Attention == null || !effects.HasAreaModification)
        {
            return;
        }

        Attention.ModifyAttractionArea(vehicle, effects.attractionAreaModifierPercentage, effects.attractionAreaDuration);
        record.AreaAdded = effects.attractionAreaModifierPercentage;
        record.AreaDuration = effects.attractionAreaDuration;
    }

    /// <summary>
    /// Devuelve el componente asignado si implementa el puerto; si no, una implementación
    /// definitiva de la escena; si solo existe la provisional la reutiliza y, si no hay
    /// ninguna, agrega la provisional a este GameObject.
    /// </summary>
    private TPort ResolveProvider<TPort, TProvisional>(MonoBehaviour assigned)
        where TPort : class
        where TProvisional : MonoBehaviour, TPort
    {
        if (assigned != null && assigned is TPort assignedPort)
        {
            return assignedPort;
        }

        TPort provisional = null;
        MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (!(behaviours[i] is TPort candidate))
            {
                continue;
            }

            if (!(behaviours[i] is TProvisional))
            {
                return candidate;
            }

            if (provisional == null)
            {
                provisional = candidate;
            }
        }

        return provisional ?? gameObject.AddComponent<TProvisional>();
    }

    private static string BuildLogLine(SensorImpactRecord record)
    {
        return "[SensorEffects] " + record.SensorType + " escaneo #" + record.ScanId +
               " → energía " + Format(record.EnergyPlanned) + " u en " + Format(record.EnergyConsumptionDuration) + " s" +
               " | atención +" + Format(record.AttractionAdded) + " puntos" +
               " | reacción +" + Format(record.ReactionAdded) + " puntos (área " + Format(record.AttractionAreaRadius) + " m)" +
               " | área +" + Format(record.AreaAdded) + "% por " + Format(record.AreaDuration) + " s";
    }

    private static string Format(float value)
    {
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private sealed class ActiveConsumption
    {
        public ActiveConsumption(SensorImpactRecord record, float remaining)
        {
            Record = record;
            Remaining = remaining;
        }

        public SensorImpactRecord Record { get; }

        public float Remaining { get; set; }
    }
}
