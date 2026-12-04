using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// S6-02 — La música del monstruo (GDD § 12, «Warning Music»): una cama sostenida que entra cuando el
/// monstruo está muy cerca y baja al alejarse. No sustituye a la alarma, que sigue siendo el aviso
/// puntual y desagradable.
/// <para>
/// El aviso musical por oxígeno crítico se retiró por decisión de producto: la música bajo el recurso
/// bajo sonaba artificial y tapaba la respiración del jugador. Queda solo la pista del monstruo.
/// </para>
/// <para>
/// Es un componente de <b>solo lectura</b>: no cambia umbrales, consumo ni estado de juego (Regla 4).
/// Lee <see cref="CabinAudioController.AmbientTension"/> —la misma señal de cercanía que ya mueve el
/// ambiente, así que no hay una segunda definición de «cerca»— y decide una sola pista activa.
/// </para>
/// <para>
/// Entrada y salida se funden sobre la voz propia (<see cref="Tick"/>), nunca sobre el grupo del mixer:
/// fundir el grupo arrastraría al ambiente y al motor. El estado se consulta por frame, así que los
/// setters son idempotentes y repetirlos no rebobina el lazo. En cuanto el intento termina (meta, choque
/// o derrota) el aviso se corta: la urgencia no puede sonar sobre el jingle ni sobre el estruendo.
/// </para>
/// </summary>
[DisallowMultipleComponent]
public class CriticalWarningMusic : MonoBehaviour
{
    /// <summary>Pista que suena ahora mismo. Solo una a la vez.</summary>
    public enum Track
    {
        None,
        Monster
    }

    /// <summary>Volumen de la cama: por encima de ambiente y motor, por debajo de efectos y alarma.</summary>
    public const float DefaultWarningVolume = 0.65f;

    /// <summary>Tensión del ambiente (0 = calma, 1 = monstruo encima) que enciende el aviso.</summary>
    public const float DefaultMonsterCloseTension = 0.60f;

    /// <summary>Tensión por debajo de la cual el aviso se apaga (histéresis: evita el tartamudeo en el borde).</summary>
    public const float DefaultMonsterReleaseTension = 0.50f;

    [Header("Clips del diseño (GDD § 12)")]
    [Tooltip("Warning 3: el monstruo muy cerca.")]
    [SerializeField] private AudioClip monsterWarningClip;

    [Header("Mezcla")]
    [Tooltip("Grupo del mixer de la voz. Una fuente sin grupo se salta el master.")]
    [SerializeField] private AudioMixerGroup musicGroup;

    [SerializeField, Range(0f, 1f)] private float warningVolume = DefaultWarningVolume;

    [Tooltip("Segundos que tarda la música en entrar.")]
    [SerializeField, Min(0f)] private float fadeInSeconds = 0.8f;

    [Tooltip("Segundos que tarda en bajar al salir del estado.")]
    [SerializeField, Min(0f)] private float fadeOutSeconds = 1.2f;

    [Header("Disparo del monstruo")]
    [SerializeField, Range(0f, 1f)] private float monsterCloseTension = DefaultMonsterCloseTension;
    [SerializeField, Range(0f, 1f)] private float monsterReleaseTension = DefaultMonsterReleaseTension;

    private bool monsterClose;

    /// <summary>Pista activa en este momento.</summary>
    public Track ActiveTrack { get; private set; } = Track.None;

    /// <summary>Voz del aviso del monstruo (nula hasta que el estado entra por primera vez).</summary>
    public AudioSource MonsterSource { get; private set; }

    /// <summary>Volumen de la cama musical (lectura para pruebas y calibración).</summary>
    public float WarningVolume => warningVolume;

    public AudioMixerGroup MusicGroup { get => musicGroup; set => musicGroup = value; }

    /// <summary>Fija si el monstruo está muy cerca. Idempotente.</summary>
    public void SetMonsterClose(bool active)
    {
        if (monsterClose == active)
        {
            return;
        }

        monsterClose = active;
        Evaluate();
    }

    /// <summary>
    /// Lee el estado del juego en solo lectura y actualiza la bandera. Sin audio o sin monstruo no lanza:
    /// el juego sigue funcionando en silencio.
    /// </summary>
    public void Poll()
    {
        if (AttemptEnded())
        {
            // Victoria, choque o derrota: la urgencia ya no tiene sentido y no puede sonar sobre el
            // jingle de nivel superado ni sobre el estruendo del accidente.
            SetMonsterClose(false);
            return;
        }

        SetMonsterClose(IsMonsterClose());
    }

    /// <summary>
    /// Avanza los fundidos <paramref name="deltaTime"/> segundos. La entrada y la salida son por voz,
    /// no por grupo: el ambiente y el motor no se enteran.
    /// </summary>
    public void Tick(float deltaTime)
    {
        if (deltaTime <= 0f)
        {
            return;
        }

        TickSource(MonsterSource, ActiveTrack == Track.Monster ? warningVolume : 0f, deltaTime);
    }

    private void Update()
    {
        Poll();
        Tick(Time.unscaledDeltaTime);
    }

    private void OnValidate()
    {
        // Una liberación por encima de la entrada haría apagar y encender la música en el mismo borde.
        monsterReleaseTension = Mathf.Min(monsterReleaseTension, monsterCloseTension);
    }

    private void Evaluate()
    {
        Track desired = monsterClose ? Track.Monster : Track.None;
        if (desired == ActiveTrack)
        {
            return;
        }

        ActiveTrack = desired;

        if (desired == Track.None)
        {
            return;   // la voz que sale la baja Tick
        }

        AudioClip clip = monsterWarningClip;
        if (clip == null)
        {
            return;   // sin clip instalado: silencio, no un sustituto inventado
        }

        AudioSource source = EnsureSource();
        if (source.clip != clip)
        {
            source.clip = clip;
        }

        if (!source.isPlaying)
        {
            source.volume = 0f;   // entra desde cero; si ya venía saliendo, sube desde su nivel
            source.Play();
        }
    }

    private void TickSource(AudioSource source, float target, float deltaTime)
    {
        if (source == null)
        {
            return;
        }

        float seconds = target > source.volume ? fadeInSeconds : fadeOutSeconds;
        float step = seconds > 0.0001f ? deltaTime / seconds * warningVolume : warningVolume;
        source.volume = Mathf.MoveTowards(source.volume, target, step);

        if (target <= 0f && source.volume <= 0f && source.isPlaying)
        {
            source.Stop();
        }
    }

    private AudioSource EnsureSource()
    {
        if (MonsterSource != null)
        {
            return MonsterSource;
        }

        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0f;
        source.outputAudioMixerGroup = musicGroup;

        MonsterSource = source;
        return source;
    }

    /// <summary>
    /// True cuando el intento ya terminó (meta cruzada, accidente o derrota). Se lee en solo lectura del
    /// flujo de niveles; sin flujo (tutorial, escena de pruebas) el aviso sigue vivo.
    /// </summary>
    private static bool AttemptEnded()
    {
        GameFlow flow = GameFlow.Instance;
        if (flow == null)
        {
            return false;
        }

        switch (flow.Phase)
        {
            case GameFlowPhase.Idle:
            case GameFlowPhase.Playing:
            case GameFlowPhase.Loading:
            case GameFlowPhase.FadingIn:
                return false;
            default:
                return true;
        }
    }

    private bool IsMonsterClose()
    {
        float tension = CabinAudioController.Instance != null
            ? CabinAudioController.Instance.AmbientTension
            : 0f;

        if (!monsterClose && tension >= monsterCloseTension)
        {
            return true;
        }

        if (monsterClose && tension <= monsterReleaseTension)
        {
            return false;
        }

        return monsterClose;
    }
}