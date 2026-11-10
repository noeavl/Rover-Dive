using UnityEngine;

/// <summary>
/// Sensor Trasero (sensor Doppler de proximidad, GDD 16.8.3).
/// Emite actualizaciones informativas a la tasa de refresco configurada (40 fps por defecto)
/// durante su escaneo de 13 segundos, usando un acumulador independiente del framerate.
/// </summary>
public class RearSensor : SensorBase
{
    /// <summary>Tasa de refresco usada cuando la configuración no define una válida.</summary>
    private const float DefaultUpdateFrequencyFps = 40f;

    /// <summary>Tiempo acumulado pendiente de convertir en actualizaciones informativas.</summary>
    private float accumulator;

    /// <inheritdoc/>
    public override SensorType Type => SensorType.Trasero;

    /// <summary>
    /// Inicia el escaneo y reinicia el acumulador de la tasa de refresco.
    /// Devuelve false sin efectos secundarios si ya hay un escaneo activo.
    /// </summary>
    public override bool NotifyMinigameCompleted(float frontDistance = 0f)
    {
        bool started = base.NotifyMinigameCompleted(frontDistance);
        if (started)
        {
            accumulator = 0f;
        }

        return started;
    }

    /// <summary>
    /// Avanza el escaneo y consume el tiempo acumulado en intervalos de
    /// <c>1 / updateFrequencyFps</c> segundos, emitiendo una actualización por intervalo.
    /// </summary>
    public override void Tick(float deltaTime)
    {
        base.Tick(deltaTime);

        if (!IsScanActive)
        {
            return;
        }

        float frequency = Config != null && Config.updateFrequencyFps > 0f
            ? Config.updateFrequencyFps
            : DefaultUpdateFrequencyFps;
        float interval = 1f / frequency;
        accumulator += deltaTime;

        // El epsilon absorbe el redondeo de coma flotante: 40 ticks de 0.025 s deben
        // producir exactamente 40 actualizaciones y no perder el último cuadro.
        while (accumulator >= interval - 1e-4f)
        {
            accumulator -= interval;
            TriggerInformationUpdate();
        }
    }
}
