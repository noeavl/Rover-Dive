using UnityEngine;

/// <summary>
/// Sonidos provisionales sintetizados del soporte vital (S4-03) mientras no existan los clips
/// definitivos en Assets/Audio/SFX: la alarma de peligro crítico y el golpe de la muerte. La
/// respiración del estado crítico ya tiene clip de diseño (S6-08); esta versión solo suena si el
/// controlador no tiene `breathingClip` asignado. Misma técnica que <see cref="TerrainAudioPlaceholders"/>
/// (<see cref="AudioClip.Create"/> sobre muestras generadas), y se reemplazan igual: basta con asignar
/// los clips reales en <see cref="CabinAudioController"/>.
///
/// La mezcla y el ajuste final son de audio y quedan fuera de esta historia; lo que aquí importa es que
/// los tres momentos se perciban en Play Mode.
/// </summary>
public static class OxygenAudioPlaceholders
{
    private const int SampleRate = 44100;

    private static AudioClip alarm;
    private static float alarmSeconds;
    private static AudioClip breathing;
    private static AudioClip death;

    /// <summary>
    /// Alarma de <paramref name="seconds"/> segundos: pulsos de dos tonos disonantes, pensada para
    /// resultar desagradable y no musical (GDD 16.8.1: «advertir del peligro crítico»).
    /// Se cachea por duración, porque el conteo de la alarma es calibrable desde la configuración.
    /// </summary>
    public static AudioClip Alarm(float seconds)
    {
        seconds = Mathf.Clamp(seconds, 0.1f, 30f);
        if (alarm != null && Mathf.Approximately(alarmSeconds, seconds))
            return alarm;

        alarmSeconds = seconds;
        alarm = BuildAlarm("SFX_OxygenAlarm_Placeholder", seconds);
        return alarm;
    }

    /// <summary>
    /// Respaldo sintetizado de la respiración del estado crítico: bucle de inhalación y exhalación de
    /// ruido filtrado. Solo suena si <c>breathingClip</c> no está asignado en el controlador (S6-08).
    /// La envolvente vale cero en los dos extremos del clip, así que el bucle empalma sin chasquido.
    /// </summary>
    public static AudioClip Breathing => breathing != null
        ? breathing
        : (breathing = BuildBreathing("SFX_OxygenBreathing_Placeholder", 3.6f));

    /// <summary>Golpe seco y grave del instante de la muerte.</summary>
    public static AudioClip Death => death != null
        ? death
        : (death = BuildDeath("SFX_OxygenDeath_Placeholder", 1.1f));

    /// <summary>
    /// Pulsos de 0.25 s encendido / 0.25 s apagado con dos tonos a la vez (740 y 990 Hz, un intervalo
    /// deliberadamente áspero) y flancos suavizados para que el pulso no chasquee.
    /// </summary>
    private static AudioClip BuildAlarm(string name, float seconds)
    {
        const float pulseOn = 0.25f;
        const float pulsePeriod = 0.5f;
        const float edge = 0.012f;

        int samples = Mathf.CeilToInt(seconds * SampleRate);
        var data = new float[samples];

        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)SampleRate;
            float inPulse = t % pulsePeriod;

            float gate;
            if (inPulse >= pulseOn)
                gate = 0f;
            else
                gate = Mathf.Min(1f, Mathf.Min(inPulse, pulseOn - inPulse) / edge);

            if (gate <= 0f)
                continue;

            float tone = Mathf.Sin(2f * Mathf.PI * 740f * t) * 0.6f
                       + Mathf.Sin(2f * Mathf.PI * 990f * t) * 0.4f;

            // Un desvanecido global al final evita cortar el último pulso en seco.
            float tail = Mathf.Clamp01((seconds - t) / 0.08f);
            data[i] = Mathf.Clamp(tone * gate * tail * 0.7f, -1f, 1f);
        }

        return Create(name, data);
    }

    /// <summary>
    /// Ruido grave filtrado con dos jorobas por ciclo (inhalar y exhalar). La envolvente es
    /// sen²(2π t / periodo), que vale 0 en t = 0 y en t = periodo: el bucle cierra sin salto.
    /// </summary>
    private static AudioClip BuildBreathing(string name, float seconds)
    {
        int samples = Mathf.CeilToInt(seconds * SampleRate);
        var data = new float[samples];
        var random = new System.Random(31);
        float lowPassed = 0f;

        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)SampleRate;
            float phase = Mathf.Sin(Mathf.PI * t / seconds * 2f);
            float envelope = phase * phase;

            float white = (float)(random.NextDouble() * 2.0 - 1.0);
            lowPassed += (white - lowPassed) * 0.06f;

            // Un soplo grave debajo del ruido da cuerpo al jadeo sin convertirlo en un tono.
            float body = Mathf.Sin(2f * Mathf.PI * 95f * t) * 0.18f;

            data[i] = Mathf.Clamp((lowPassed * 3.4f + body) * envelope * 0.8f, -1f, 1f);
        }

        return Create(name, data);
    }

    /// <summary>Impacto grave con caída rápida: el final llega de golpe, no se apaga poco a poco.</summary>
    private static AudioClip BuildDeath(string name, float seconds)
    {
        int samples = Mathf.CeilToInt(seconds * SampleRate);
        var data = new float[samples];
        var random = new System.Random(7);
        float lowPassed = 0f;
        float phase = 0f;

        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)SampleRate;
            float envelope = Mathf.Exp(-5.5f * t);

            float white = (float)(random.NextDouble() * 2.0 - 1.0);
            lowPassed += (white - lowPassed) * 0.05f;

            float frequency = 58f * (1f - 0.55f * Mathf.Clamp01(t / seconds));
            phase += 2f * Mathf.PI * frequency / SampleRate;

            data[i] = Mathf.Clamp((lowPassed * 2.6f * 0.45f + Mathf.Sin(phase) * 0.55f) * envelope, -1f, 1f);
        }

        return Create(name, data);
    }

    private static AudioClip Create(string name, float[] data)
    {
        AudioClip clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
