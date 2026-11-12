using System;
using UnityEngine;

/// <summary>
/// Modelo de datos serializable que encapsula los parámetros de configuración de un sensor base.
/// Permite definir tiempos, porcentajes de consumo, atracción, reacción y modificación de área,
/// así como la tasa de refresco y cálculo de duración dinámica según la especificación del GDD (16.8.3).
/// </summary>
[Serializable]
public class SensorConfig
{
    /// <summary>Duración por defecto (s) del acercamiento a la pantalla del sensor (S3-03).</summary>
    public const float DefaultScreenFocusDuration = 0.4f;

    [Tooltip("Tipo de sensor asociado a esta configuración.")]
    public SensorType sensorType;

    [Header("Consumo de Energía")]
    [Tooltip("Porcentaje de consumo de energía sobre el ratio base (%).")]
    public float energyConsumptionPercentage;

    [Tooltip("Duración durante la cual se aplica el consumo de energía (segundos).")]
    public float energyConsumptionDuration;

    [Header("Atracción y Reacción")]
    [Tooltip("Porcentaje de incremento de atracción ambiental provocado por el sensor (%).")]
    public float attractionIncreasePercentage;

    [Tooltip("Porcentaje de incremento en la reacción del monstruo / entorno (%).")]
    public float reactionIncreasePercentage;

    [Header("Área de Atracción")]
    [Tooltip("Porcentaje de modificación sobre el área base de atracción (%).")]
    public float attractionAreaModifierPercentage;

    [Tooltip("Duración durante la cual el área de atracción permanece modificada (segundos).")]
    public float attractionAreaDuration;

    [Header("Tiempos y Frecuencia de Escaneo")]
    [Tooltip("Duración total de visualización de información exterior (segundos).")]
    public float scanDuration;

    [Tooltip("Cantidad fija de actualizaciones discretas durante el escaneo (usado en Sensor Izquierdo y Derecho).")]
    public int updateCount;

    [Tooltip("Frecuencia de actualización continua en cuadros por segundo (usado en Sensor Trasero).")]
    public float updateFrequencyFps;

    [Header("Parámetros de Distancia (Sensor Frente)")]
    [Tooltip("Distancia máxima alcanzable por el trazado del sensor (metros).")]
    public float maxDistance;

    [Tooltip("Ritmo de avance del trazado del sensor hacia el frente (m/s).")]
    public float distanceIncrementRate;

    [Tooltip("Duración fija adicional tras completarse el trazado de distancia (segundos).")]
    public float additionalDuration;

    [Header("Pantalla del Sensor (S3-03)")]
    [Tooltip("Duración del acercamiento y alejamiento de la cámara a la pantalla del sensor (segundos). " +
             "Si el JSON no lo define se usa 0.4 s.")]
    public float screenFocusDuration = DefaultScreenFocusDuration;

    /// <summary>
    /// Calcula la duración total de escaneo. Para el Sensor Frente calcula la duración
    /// dinámica en función de la distancia al frente (limitada por maxDistance) dividida
    /// entre distanceIncrementRate más additionalDuration. Para otros sensores retorna scanDuration.
    /// </summary>
    public float CalculateScanDuration(float frontDistance = 0f)
    {
        if (sensorType == SensorType.Frente)
        {
            if (distanceIncrementRate <= 0f)
            {
                return additionalDuration;
            }

            float effectiveDistance = frontDistance;
            if (maxDistance > 0f)
            {
                effectiveDistance = Mathf.Clamp(frontDistance, 0f, maxDistance);
            }
            else
            {
                effectiveDistance = Mathf.Max(0f, frontDistance);
            }

            return (effectiveDistance / distanceIncrementRate) + additionalDuration;
        }

        return scanDuration;
    }

    /// <summary>
    /// Genera la configuración por defecto para un sensor según los valores oficiales del GDD (16.8.3).
    /// </summary>
    public static SensorConfig CreateDefault(SensorType type)
    {
        var config = new SensorConfig
        {
            sensorType = type,
            screenFocusDuration = DefaultScreenFocusDuration
        };

        switch (type)
        {
            case SensorType.Izquierdo:
                config.energyConsumptionPercentage = 100f;
                config.energyConsumptionDuration = 1f;
                config.attractionIncreasePercentage = 2f;
                config.reactionIncreasePercentage = 4f;
                config.attractionAreaModifierPercentage = 80f;
                config.attractionAreaDuration = 8f;
                config.scanDuration = 4f;
                config.updateCount = 3;
                config.updateFrequencyFps = 0f;
                config.maxDistance = 0f;
                config.distanceIncrementRate = 0f;
                config.additionalDuration = 0f;
                break;

            case SensorType.Frente:
                config.energyConsumptionPercentage = 20f;
                config.energyConsumptionDuration = 1f;
                config.attractionIncreasePercentage = 2f;
                config.reactionIncreasePercentage = 0f;
                config.attractionAreaModifierPercentage = 0f;
                config.attractionAreaDuration = 0f;
                config.scanDuration = 0f;
                config.updateCount = 0;
                config.updateFrequencyFps = 0f;
                config.maxDistance = 200f;
                config.distanceIncrementRate = 38f;
                config.additionalDuration = 3f;
                break;

            case SensorType.Derecho:
                config.energyConsumptionPercentage = 10f;
                config.energyConsumptionDuration = 5f;
                config.attractionIncreasePercentage = 3f;
                config.reactionIncreasePercentage = 3f;
                config.attractionAreaModifierPercentage = 30f;
                config.attractionAreaDuration = 5f;
                config.scanDuration = 9f;
                config.updateCount = 1;
                config.updateFrequencyFps = 0f;
                config.maxDistance = 0f;
                config.distanceIncrementRate = 0f;
                config.additionalDuration = 0f;
                break;

            case SensorType.Trasero:
                config.energyConsumptionPercentage = 40f;
                config.energyConsumptionDuration = 3f;
                config.attractionIncreasePercentage = 5f;
                config.reactionIncreasePercentage = 2f;
                config.attractionAreaModifierPercentage = 100f;
                config.attractionAreaDuration = 10f;
                config.scanDuration = 13f;
                config.updateCount = 0;
                config.updateFrequencyFps = 40f;
                config.maxDistance = 0f;
                config.distanceIncrementRate = 0f;
                config.additionalDuration = 0f;
                break;
        }

        return config;
    }
}
