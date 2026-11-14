/// <summary>
/// Resultado de aplicar los efectos de un escaneo al juego (S3-02): cuánta energía se
/// descontó y cuánta atención, reacción y área se sumaron. Lo crea
/// <see cref="SensorEffectsManager"/> y lo consume la vista de diagnóstico.
/// </summary>
public sealed class SensorImpactRecord
{
    public SensorImpactRecord(SensorType sensorType, int scanId)
    {
        SensorType = sensorType;
        ScanId = scanId;
    }

    /// <summary>Sensor que originó el escaneo.</summary>
    public SensorType SensorType { get; }

    /// <summary>Identificador del escaneo aplicado (monótono por sensor).</summary>
    public int ScanId { get; }

    /// <summary>True si había un sistema de energía conectado al aplicar el escaneo.</summary>
    public bool EnergyConnected { get; internal set; }

    /// <summary>Porcentaje del Ratio de consumo actual definido para el sensor.</summary>
    public float EnergyConsumptionPercentage { get; internal set; }

    /// <summary>Duración del consumo en segundos.</summary>
    public float EnergyConsumptionDuration { get; internal set; }

    /// <summary>Ratio de consumo actual (u/s) tomado como referencia al aplicar el escaneo.</summary>
    public float ConsumptionRatio { get; internal set; }

    /// <summary>Consumo adicional del escaneo en unidades por segundo.</summary>
    public float EnergyRatePerSecond { get; internal set; }

    /// <summary>Energía total que el escaneo debe descontar (rate × duración).</summary>
    public float EnergyPlanned { get; internal set; }

    /// <summary>Energía realmente descontada hasta ahora.</summary>
    public float EnergyConsumed { get; internal set; }

    /// <summary>True mientras el consumo del escaneo sigue descontando energía.</summary>
    public bool IsConsuming { get; internal set; }

    /// <summary>True si había un sistema de atención conectado al aplicar el escaneo.</summary>
    public bool AttentionConnected { get; internal set; }

    /// <summary>Incremento de Atracción aplicado en puntos; 0 = sin modificación.</summary>
    public float AttractionAdded { get; internal set; }

    /// <summary>True si había un sistema de reacción conectado al aplicar el escaneo.</summary>
    public bool ReactionConnected { get; internal set; }

    /// <summary>
    /// Radio (m) del Área de Atracción con el que se decidió qué Interesados quedaban dentro,
    /// previo a la expansión del propio escaneo; 0 si no había sistema de atención conectado.
    /// </summary>
    public float AttractionAreaRadius { get; internal set; }

    /// <summary>
    /// Puntos de Reacción aplicados, sumando los Interesados dentro del Área; 0 = sin modificación,
    /// nadie dentro del Área o todos los incrementos redondeados a 0.
    /// </summary>
    public float ReactionAdded { get; internal set; }

    /// <summary>Modificación de Área de Atracción sumada (puntos porcentuales; 0 = sin modificación).</summary>
    public float AreaAdded { get; internal set; }

    /// <summary>Duración de la modificación de Área en segundos.</summary>
    public float AreaDuration { get; internal set; }
}
