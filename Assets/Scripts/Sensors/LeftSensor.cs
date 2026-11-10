using UnityEngine;

/// <summary>
/// Sensor Izquierdo (sonar lateral de impulsos, GDD 16.8.3).
/// Durante su escaneo programa <see cref="SensorConfig.updateCount"/> actualizaciones
/// informativas en fracciones uniformes de la duración total, siempre antes del final.
/// </summary>
public class LeftSensor : SensorBase
{
    /// <summary>Índice de la próxima actualización informativa programada dentro del escaneo.</summary>
    private int nextUpdateIndex;

    /// <inheritdoc/>
    public override SensorType Type => SensorType.Izquierdo;

    /// <summary>
    /// Inicia el escaneo y reinicia el programador de actualizaciones informativas.
    /// Devuelve false sin efectos secundarios si ya hay un escaneo activo.
    /// </summary>
    public override bool NotifyMinigameCompleted(float frontDistance = 0f)
    {
        bool started = base.NotifyMinigameCompleted(frontDistance);
        if (started)
        {
            nextUpdateIndex = 0;
        }

        return started;
    }

    /// <summary>
    /// Avanza el escaneo y dispara las actualizaciones informativas cuyo umbral
    /// (<c>TotalScanDuration * (i + 1) / (updateCount + 1)</c>) ya se alcanzó.
    /// </summary>
    public override void Tick(float deltaTime)
    {
        base.Tick(deltaTime);

        int updateCount = Config != null ? Config.updateCount : 0;
        while (IsScanActive && nextUpdateIndex < updateCount)
        {
            float threshold = TotalScanDuration * (nextUpdateIndex + 1) / (updateCount + 1);
            if (CurrentScanElapsedTime < threshold)
            {
                break;
            }

            TriggerInformationUpdate();
            nextUpdateIndex++;
        }
    }
}
