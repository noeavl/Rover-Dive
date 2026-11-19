using UnityEngine;

/// <summary>
/// Sonidos provisionales sintetizados para el terreno (S4-05) mientras no existan los clips definitivos
/// en Assets/Audio/SFX: un golpe metálico corto (Impacto contra roca) y un estruendo largo (destrucción
/// por caída). Basta con asignar los clips reales en <see cref="CabinAudioController"/> para reemplazarlos.
/// </summary>
public static class TerrainAudioPlaceholders
{
    private const int SampleRate = 44100;

    private static AudioClip impact;
    private static AudioClip crash;

    /// <summary>Golpe corto y grave contra un obstáculo.</summary>
    public static AudioClip Impact => impact != null ? impact : (impact = Build("SFX_Impact_Placeholder", 0.35f, 14f, 70f, 0.55f, 1));

    /// <summary>Estruendo largo de chasis destruido.</summary>
    public static AudioClip Crash => crash != null ? crash : (crash = Build("SFX_Crash_Placeholder", 1.6f, 3.2f, 45f, 0.8f, 2));

    /// <summary>
    /// Ruido filtrado con envolvente exponencial y un tono grave que cae, para que se perciba como
    /// golpe de metal pesado y no como un pitido.
    /// </summary>
    private static AudioClip Build(string name, float seconds, float decay, float toneHz, float noiseMix, int seed)
    {
        int samples = Mathf.CeilToInt(seconds * SampleRate);
        var data = new float[samples];
        var random = new System.Random(seed);
        float lowPassed = 0f;
        float phase = 0f;

        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)SampleRate;
            float envelope = Mathf.Exp(-decay * t);

            float white = (float)(random.NextDouble() * 2.0 - 1.0);
            lowPassed += (white - lowPassed) * 0.12f;

            float frequency = toneHz * (1f - 0.4f * Mathf.Clamp01(t / seconds));
            phase += 2f * Mathf.PI * frequency / SampleRate;
            float tone = Mathf.Sin(phase);

            data[i] = Mathf.Clamp((lowPassed * 2.2f * noiseMix + tone * (1f - noiseMix)) * envelope, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(name, samples, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
