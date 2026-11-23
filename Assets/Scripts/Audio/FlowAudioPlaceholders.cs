using UnityEngine;

/// <summary>
/// Sonido provisional sintetizado de nivel superado (S4-08) mientras no exista el clip definitivo en
/// Assets/Audio/SFX: la cabina libera presión (un siseo que se apaga) y suenan dos tonos graves ascendentes,
/// como un sistema que se desbloquea. Es una señal interna, sin nada que venga del exterior. Basta con
/// asignar el clip real en <see cref="CabinAudioController"/> para reemplazarlo.
/// </summary>
public static class FlowAudioPlaceholders
{
    private const int SampleRate = 44100;
    private const float Seconds = 2.2f;

    private static AudioClip victory;

    public static AudioClip Victory => victory != null ? victory : (victory = BuildVictory());

    private static AudioClip BuildVictory()
    {
        int samples = Mathf.CeilToInt(Seconds * SampleRate);
        var data = new float[samples];
        var random = new System.Random(7);
        float lowPassed = 0f;
        float phaseA = 0f;
        float phaseB = 0f;

        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)SampleRate;

            // Siseo de presión que se apaga en ~1 s.
            float white = (float)(random.NextDouble() * 2.0 - 1.0);
            lowPassed += (white - lowPassed) * 0.35f;
            float hiss = lowPassed * Mathf.Exp(-3f * t) * 0.35f;

            // Dos tonos graves que suben (110 → 165 Hz y, medio segundo después, 165 → 220 Hz).
            phaseA += 2f * Mathf.PI * Mathf.Lerp(110f, 165f, Mathf.Clamp01(t / 0.8f)) / SampleRate;
            phaseB += 2f * Mathf.PI * Mathf.Lerp(165f, 220f, Mathf.Clamp01((t - 0.5f) / 0.8f)) / SampleRate;
            float envA = Mathf.Clamp01(t / 0.15f) * Mathf.Exp(-1.6f * t);
            float envB = t < 0.5f ? 0f : Mathf.Clamp01((t - 0.5f) / 0.15f) * Mathf.Exp(-1.4f * (t - 0.5f));
            float tones = Mathf.Sin(phaseA) * envA * 0.45f + Mathf.Sin(phaseB) * envB * 0.45f;

            data[i] = Mathf.Clamp(hiss + tones, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create("SFX_Victory_Placeholder", samples, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
