using System;

/// <summary>
/// Parámetros de los tanques del vehículo («Almacenamiento del Vehículo», GDD 16.8.1) que el equipo
/// puede calibrar sin recompilar. Se carga desde un JSON externo en StreamingAssets mediante
/// <see cref="VehicleStorageConfigLoader"/>, igual que la configuración de los sensores (S3-01).
///
/// Agrupa los dos tanques en un solo archivo, tal como el GDD 16.1 los agrupa en
/// «Vehiculo_Almacenamiento.cfg»: la energía aporta la restauración por giro de la manivela (S4-01) y
/// el oxígeno todo su drenaje exponencial, su alarma y su umbral crítico (S4-03).
/// </summary>
[Serializable]
public class VehicleStorageConfig
{
    /// <summary>Unidades de energía restauradas por cada giro completo de la manivela (GDD 16.8.1: 74).</summary>
    public const float DefaultEnergyPerTurn = 74f;

    /// <summary>Capacidad del tanque de oxígeno (GDD 16.8.1: 1500 unidades).</summary>
    public const float DefaultOxygenCapacity = 1500f;

    /// <summary>Ritmo de bajada con el que arranca la partida (GDD 16.8.1: 0.5 unidades por segundo).</summary>
    public const float DefaultOxygenInitialDrainRate = 0.5f;

    /// <summary>Crecimiento de cada incremento, en porcentaje sobre el ritmo actual (GDD 16.8.1: 30 %).</summary>
    public const float DefaultOxygenIncrementPercent = 30f;

    /// <summary>Extremo inferior del intervalo aleatorio entre incrementos (GDD 16.8.1: 10 s).</summary>
    public const float DefaultOxygenIncrementMinSeconds = 10f;

    /// <summary>Extremo superior del intervalo aleatorio entre incrementos (GDD 16.8.1: 15 s).</summary>
    public const float DefaultOxygenIncrementMaxSeconds = 15f;

    /// <summary>Incrementos consecutivos que disparan la alarma (GDD 16.8.1: la 9.ª vez).</summary>
    public const int DefaultOxygenAlarmIncrementCount = 9;

    /// <summary>Duración de la alarma de peligro crítico (GDD 16.8.1: 5 segundos).</summary>
    public const float DefaultOxygenAlarmSeconds = 5f;

    /// <summary>Porcentaje de la capacidad por debajo del cual hay estado crítico (mesa de sonido: 20 %).</summary>
    public const float DefaultOxygenCriticalPercent = 20f;

    public float energyPerTurn = DefaultEnergyPerTurn;

    public float oxygenCapacity = DefaultOxygenCapacity;
    public float oxygenInitialDrainRate = DefaultOxygenInitialDrainRate;

    /// <summary>
    /// Se guarda el porcentaje y no el multiplicador porque es como lo escribe el GDD («crecimiento del
    /// 30 %») y es el número que el equipo va a querer tocar en el JSON al calibrar la presión del recurso.
    /// El multiplicador que se aplica es <see cref="OxygenIncrementFactor"/>.
    /// </summary>
    public float oxygenIncrementPercent = DefaultOxygenIncrementPercent;

    public float oxygenIncrementMinSeconds = DefaultOxygenIncrementMinSeconds;
    public float oxygenIncrementMaxSeconds = DefaultOxygenIncrementMaxSeconds;
    public int oxygenAlarmIncrementCount = DefaultOxygenAlarmIncrementCount;
    public float oxygenAlarmSeconds = DefaultOxygenAlarmSeconds;
    public float oxygenCriticalPercent = DefaultOxygenCriticalPercent;

    /// <summary>Multiplicador que aplica cada incremento sobre el ritmo actual (30 % → 1.3).</summary>
    public float OxygenIncrementFactor => 1f + oxygenIncrementPercent / 100f;

    /// <summary>Unidades por debajo de las cuales el oxígeno está en estado crítico (20 % de 1500 → 300).</summary>
    public float OxygenCriticalUnits => oxygenCapacity * oxygenCriticalPercent / 100f;

    /// <summary>Valores por defecto del GDD, usados cuando el archivo externo falta o es ilegible.</summary>
    public static VehicleStorageConfig CreateDefault()
    {
        return new VehicleStorageConfig
        {
            energyPerTurn = DefaultEnergyPerTurn,
            oxygenCapacity = DefaultOxygenCapacity,
            oxygenInitialDrainRate = DefaultOxygenInitialDrainRate,
            oxygenIncrementPercent = DefaultOxygenIncrementPercent,
            oxygenIncrementMinSeconds = DefaultOxygenIncrementMinSeconds,
            oxygenIncrementMaxSeconds = DefaultOxygenIncrementMaxSeconds,
            oxygenAlarmIncrementCount = DefaultOxygenAlarmIncrementCount,
            oxygenAlarmSeconds = DefaultOxygenAlarmSeconds,
            oxygenCriticalPercent = DefaultOxygenCriticalPercent
        };
    }
}
