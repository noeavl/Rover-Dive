using System.Collections;
using UnityEngine;
using UnityEngine.Audio;

public enum Marcha
{
    N = 0,
    Reversa = 1,
    Uno = 2,
    Dos = 3,
    Tres = 4
}

public class CabinAudioController : MonoBehaviour
{
    public static CabinAudioController Instance { get; private set; }

    [Header("AudioSources")]
    [SerializeField] private AudioSource ambientSource;
    [SerializeField] private AudioSource cabinSource;
    [SerializeField] private AudioSource engineSource;
    [SerializeField] private AudioSource sfxSource;

    [Header("Clips base")]
    [SerializeField] private AudioClip ambientLoop;
    [SerializeField] private AudioClip cabinLoop;
    [SerializeField] private AudioClip engineLoop;

    [Header("Mixer Groups")]
    [SerializeField] private AudioMixerGroup ambientGroup;
    [SerializeField] private AudioMixerGroup cabinGroup;
    [SerializeField] private AudioMixerGroup engineGroup;
    [SerializeField] private AudioMixerGroup sfxGroup;

    [Header("Volúmenes y fades")]
    [SerializeField, Range(0f, 1f)] private float ambientVolume = 0.35f;
    [SerializeField, Range(0f, 1f)] private float cabinVolume = 0.45f;
    [SerializeField, Range(0f, 1f)] private float engineVolume = 0.50f;

    [SerializeField, Min(0f)] private float ambientFadeIn = 1.5f;
    [SerializeField, Min(0f)] private float cabinFadeIn = 1.5f;
    [SerializeField, Min(0f)] private float engineFadeTime = 0.35f;

    private Coroutine ambientFadeCo;
    private Coroutine cabinFadeCo;
    private Coroutine engineFadeCo;

    private bool engineRunning;
    private bool levelStarted;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        SetupSource(ambientSource, ambientGroup, true);
        SetupSource(cabinSource, cabinGroup, true);
        SetupSource(engineSource, engineGroup, true);
        SetupSource(sfxSource, sfxGroup, false);

        if (ambientSource != null) ambientSource.volume = 0f;
        if (cabinSource != null) cabinSource.volume = 0f;
        if (engineSource != null) engineSource.volume = 0f;
    }

    private void Start()
    {
        StartLevelAudio();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>
    /// Inicia los loops de ambiente y cabina. El motor se mantiene apagado por defecto (Marcha N).
    /// </summary>
    public void StartLevelAudio()
    {
        if (levelStarted) return;
        levelStarted = true;

        PlayLoopWithFade(ambientSource, ambientLoop, ambientVolume, ambientFadeIn, ref ambientFadeCo);
        PlayLoopWithFade(cabinSource, cabinLoop, cabinVolume, cabinFadeIn, ref cabinFadeCo);

        if (engineSource != null)
        {
            engineSource.Stop();
            engineSource.volume = 0f;
        }

        engineRunning = false;
    }

    /// <summary>
    /// Llamar desde el script de la palanca de marchas cuando haya un cambio.
    /// </summary>
    public void SetMarcha(Marcha marcha)
    {
        bool deberiaSonarMotor = marcha != Marcha.N;

        if (deberiaSonarMotor && !engineRunning)
        {
            StartEngine();
        }
        else if (!deberiaSonarMotor && engineRunning)
        {
            StopEngine();
        }
    }

    /// <summary>
    /// Método de apoyo por si la palanca usa índices enteros (0=N, 1=R, etc.)
    /// </summary>
    public void SetMarchaPorInt(int valor)
    {
        SetMarcha((Marcha)valor);
    }

    /// <summary>
    /// Método genérico para que cualquier script futuro (choques, palancas, etc.) 
    /// reproduzca sus propios sonidos usando el AudioMixerGroup de SFX.
    /// </summary>
    public void PlaySFX(AudioClip clip, float volume = 1f)
    {
        if (clip != null && sfxSource != null)
            sfxSource.PlayOneShot(clip, volume);
    }

    /// <summary>
    /// Baja el volumen de todo el nivel suavemente (útil para menús de pausa o muerte).
    /// </summary>
    public void FadeOutLevel(float duration = 1.5f)
    {
        StartCoroutine(FadeOutAll(duration));
    }

    private void StartEngine()
    {
        if (engineSource == null || engineLoop == null) return;

        engineRunning = true;
        engineSource.clip = engineLoop;
        engineSource.loop = true;

        if (!engineSource.isPlaying)
            engineSource.Play();

        FadeEngine(engineVolume, false);
    }

    private void StopEngine()
    {
        engineRunning = false;
        FadeEngine(0f, true);
    }

    private void FadeEngine(float targetVolume, bool stopAfterFade)
    {
        if (engineFadeCo != null)
            StopCoroutine(engineFadeCo);

        engineFadeCo = StartCoroutine(FadeTo(engineSource, targetVolume, engineFadeTime, stopAfterFade));
    }

    private IEnumerator FadeOutAll(float duration)
    {
        if (ambientFadeCo != null) StopCoroutine(ambientFadeCo);
        if (cabinFadeCo != null) StopCoroutine(cabinFadeCo);
        if (engineFadeCo != null) StopCoroutine(engineFadeCo);

        float ambientStart = ambientSource != null ? ambientSource.volume : 0f;
        float cabinStart = cabinSource != null ? cabinSource.volume : 0f;
        float engineStart = engineSource != null ? engineSource.volume : 0f;

        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            if (ambientSource != null) ambientSource.volume = Mathf.Lerp(ambientStart, 0f, t);
            if (cabinSource != null) cabinSource.volume = Mathf.Lerp(cabinStart, 0f, t);
            if (engineSource != null) engineSource.volume = Mathf.Lerp(engineStart, 0f, t);

            yield return null;
        }

        if (ambientSource != null) ambientSource.Stop();
        if (cabinSource != null) cabinSource.Stop();
        if (engineSource != null) engineSource.Stop();
    }

    private void PlayLoopWithFade(
        AudioSource source,
        AudioClip clip,
        float targetVolume,
        float fadeTime,
        ref Coroutine coroutine)
    {
        if (source == null || clip == null) return;

        source.clip = clip;
        source.loop = true;
        source.volume = 0f;
        source.Play();

        if (coroutine != null)
            StopCoroutine(coroutine);

        coroutine = StartCoroutine(FadeTo(source, targetVolume, fadeTime));
    }

    private IEnumerator FadeTo(
        AudioSource source,
        float targetVolume,
        float duration,
        bool stopAfterFade = false)
    {
        if (source == null) yield break;

        targetVolume = Mathf.Clamp01(targetVolume);

        if (duration <= 0f)
        {
            source.volume = targetVolume;
            if (stopAfterFade) source.Stop();
            yield break;
        }

        float startVolume = source.volume;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            source.volume = Mathf.Lerp(startVolume, targetVolume, t);
            yield return null;
        }

        source.volume = targetVolume;

        if (stopAfterFade)
            source.Stop();
    }

    private void SetupSource(AudioSource source, AudioMixerGroup group, bool loop)
    {
        if (source == null) return;

        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 0f;
        source.outputAudioMixerGroup = group;
    }
}