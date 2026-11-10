using UnityEngine;

/// <summary>
/// Sensor Frente (radar direccional de largo alcance, GDD 16.8.3).
/// Su duración se calcula en <see cref="SensorConfig.CalculateScanDuration"/> como
/// <c>(distancia / distanceIncrementRate) + additionalDuration</c>.
/// </summary>
public class FrontSensor : SensorBase
{
    /// <summary>Última distancia frontal registrada al iniciar un escaneo válido.</summary>
    public float LastDistanceRequested { get; private set; }

    /// <inheritdoc/>
    public override SensorType Type => SensorType.Frente;

    /// <summary>
    /// Inicia el escaneo registrando la distancia solicitada. La distancia solo se
    /// actualiza cuando el escaneo arranca realmente (la base devuelve true).
    /// </summary>
    public override bool NotifyMinigameCompleted(float frontDistance = 0f)
    {
        bool started = base.NotifyMinigameCompleted(frontDistance);
        if (started)
        {
            LastDistanceRequested = frontDistance;
        }

        return started;
    }

    /// <summary>
    /// Cancela de inmediato el escaneo en curso y deja el sensor listo para un nuevo
    /// escaneo limpio, preservando el identificador de escaneo monótono.
    /// </summary>
    public void RequestImmediateCancelAndReset()
    {
        CancelScan();
        ResetSensor();
    }
}
