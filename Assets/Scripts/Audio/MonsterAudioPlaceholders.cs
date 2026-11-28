using UnityEngine;

/// <summary>
/// Sonidos provisionales sintetizados para el monstruo y la roca (S5-10) mientras no existan los clips
/// definitivos. Basta con asignar los clips reales en <see cref="CabinAudioController"/> para
/// reemplazarlos. Sigue el patrón de <see cref="TerrainAudioPlaceholders"/>.
/// </summary>
public static class MonsterAudioPlaceholders
{
    private const int SampleRate = 44100;

    private static AudioClip interact;
    private static AudioClip rockBreak;

    /// <summary>Sonido corto de presencia: el monstruo se detiene junto al vehículo (Reacción 2).</summary>
    public static AudioClip Interact => interact != null ? interact : (interact = Build("SFX_MonsterInteract_Placeholder", 0.9f, 3f, 95f, 0.7f, 11));

    /// <summary>Ruptura seca de la roca al desactivar sus frutos (Acción 2).</summary>
    public static AudioClip RockBreak => rockBreak != null ? rockBreak : (rockBreak = Build("SFX_RockBreak_Placeholder", 0.7f, 6f, 120f, 0.85f, 12));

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