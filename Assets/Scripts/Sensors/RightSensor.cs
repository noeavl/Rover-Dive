using UnityEngine;

/// <summary>
/// Sensor Derecho (scanner electromagnético pasivo, GDD 16.8.3).
/// Programa una única actualización informativa durante su escaneo de 9 segundos.
/// </summary>
public class RightSensor : SensorBase
{
    /// <summary>True cuando la actualización informativa del escaneo actual ya se disparó.</summary>
    private bool updateTriggered;

    /// <inheritdoc/>
    public override SensorType Type => SensorType.Derecho;

    /// <summary>
    /// Inicia el escaneo y rearma la actualización informativa única.
    /// Devuelve false sin efectos secundarios si ya hay un escaneo activo.
    /// </summary>
    public override bool NotifyMinigameCompleted(float frontDistance = 0f)
    {
        bool started = base.NotifyMinigameCompleted(frontDistance);
        if (started)
        {
            updateTriggered = false;
        }

        return started;
    }

    /// <summary>
    /// Avanza el escaneo y dispara exactamente una actualización informativa en el
    /// primer tick con el escaneo activo.
    /// </summary>
    public override void Tick(float deltaTime)
    {
        base.Tick(deltaTime);

        if (IsScanActive && !updateTriggered)
        {
            updateTriggered = true;
            TriggerInformationUpdate();
        }
    }
}
