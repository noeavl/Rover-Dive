using UnityEngine;

/// <summary>
/// Sonidos provisionales sintetizados del soporte vital (S4-03) mientras no existan los clips
/// definitivos en Assets/Audio/SFX: solo queda la respiración del estado crítico. La alarma tiene clip de
/// diseño (S6-07) y la respiración también (S6-08); este respaldo suena únicamente si el controlador no
/// tiene `breathingClip` asignado. El golpe de muerte se retiró por decisión de producto.
/// Misma técnica que <see cref="TerrainAudioPlaceholders"/> (<see cref="AudioClip.Create"/> sobre muestras
/// generadas), y se reemplaza igual: basta con asignar el clip real en <see cref="CabinAudioController"/>.
///
/// La mezcla y el ajuste final son de audio y quedan fuera de estas historias; lo que aquí importa es que
/// los momentos se perciban en Play Mode.
/// </summary>
public static class OxygenAudioPlaceholders
{
    private const int SampleRate = 44100;

    private static AudioClip breathing;

    /// <summary>
    /// Respaldo sintetizado de la respiración del estado crítico: bucle de inhalación y exhalación de
    /// ruido filtrado. Solo suena si <c>breathingClip</c> no está asignado en el controlador (S6-08).
    /// La envolvente vale cero en los dos extremos del clip, así que el bucle empalma sin chasquido.
    /// </summary>
    public static AudioClip Breathing => breathing != null
        ? breathing
        : (breathing = BuildBreathing("SFX_OxygenBreathing_Placeholder", 3.6f));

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

    private static AudioClip Create(string name, float[] data)
    {
        AudioClip clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
