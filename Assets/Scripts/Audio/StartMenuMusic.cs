using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// S6-01 — La música de la pantalla de arranque (GDD § 12, «Menu Music — Objeto: Pantalla de Menú»): lo
/// primero que suena al abrir el juego. Suena en bucle mientras la pantalla está abierta y se corta en seco
/// al entrar a la partida, para no mezclarse con el ambiente del nivel (Regla 2).
///
/// <para>
/// <b>Por qué crea su propia fuente.</b> <see cref="StartMenuHost"/> nace en runtime (se añade con
/// <c>AddComponent</c> antes de cargar la escena), así que no puede llevar un <see cref="AudioSource"/> ni un
/// clip serializados. El clip y el mixer se cargan de sus carpetas <c>Resources</c>, igual que
/// <see cref="NoSignalScreenView"/> carga la estática de la interfaz.
/// </para>
///
/// <para>
/// <b>Por qué ignora la pausa del <see cref="AudioListener"/>.</b> Mientras la pantalla está abierta,
/// <see cref="StartMenuHost"/> congela el juego con <c>AudioListener.pause = true</c>: sin
/// <c>ignoreListenerPause</c> la música quedaría muda justo en el único momento en que debe oírse.
/// </para>
/// </summary>
public class StartMenuMusic : MonoBehaviour
{
    /// <summary>Clip del diseño, dentro de una carpeta Resources (el menú no puede serializarlo).</summary>
    public const string ClipPath = "Music/menu_soundtrack";

    /// <summary>Mixer del proyecto, en Resources para que una fuente creada en runtime quede dentro del master.</summary>
    public const string MixerPath = "RoverAudioMixer";

    /// <summary>
    /// Volumen de la cama musical (Regla 3): por debajo de cualquier efecto de la pantalla. El fader de
    /// efectos de interfaz del proyecto es 0.70; con el master a −3 dB esto deja la música en ≈ −33 LUFS.
    /// </summary>
    public const float BedVolume = 0.30f;

    /// <summary>
    /// Cadencia del reintento mientras la pantalla está abierta. El menú abre en
    /// <see cref="StartMenuHost"/> durante <c>BeforeSceneLoad</c>, y en un arranque en frío del Editor el
    /// clip todavía puede estar importándose: se insiste a este ritmo hasta que aparece o hasta que se corta
    /// la música. Un clip que no existe cuesta una búsqueda cada medio segundo y avisa una sola vez.
    /// </summary>
    private const float RetryIntervalSeconds = 0.5f;

    private static bool warnedAboutClip;
    private AudioSource source;
    private bool requested;
    private float retryTimer;

    /// <summary>La voz de la música. Nula hasta el primer <see cref="Play"/>.</summary>
    public AudioSource Source => source;

    public bool IsPlaying => source != null && source.isPlaying;

    /// <summary>Ruta del clip en Resources. Inyectable para probar el caso del clip ausente.</summary>
    public string ClipResourcePath { get; set; } = ClipPath;

    /// <summary>
    /// Arranca la música del menú en bucle. Volver a llamarlo mientras suena no rebobina el tema ni abre
    /// una segunda voz: la pantalla de arranque se abre más de una vez (créditos al terminar la partida).
    /// Sin clip del diseño no suena nada y la pantalla sigue funcionando.
    /// </summary>
    public void Play()
    {
        requested = true;
        retryTimer = RetryIntervalSeconds;
        TryStart();
    }

    /// <summary>
    /// Corta la música al entrar a la partida (Regla 2). Es un corte en seco a propósito: el ambiente del
    /// nivel ya está reproduciéndose, congelado, y cualquier fundido de salida se oiría mezclado con él.
    /// </summary>
    public void Cut()
    {
        requested = false;

        if (source == null)
        {
            return;
        }

        source.Stop();
        source.volume = 0f;
    }

    /// <summary>
    /// Reintenta el arranque mientras la pantalla está abierta: al abrirse en <c>BeforeSceneLoad</c>, el clip
    /// todavía puede no estar disponible (importación en curso, índice de <c>Resources</c> sin refrescar).
    /// </summary>
    private void Update()
    {
        if (!requested)
        {
            return;
        }

        retryTimer -= Time.unscaledDeltaTime;
        if (retryTimer > 0f)
        {
            return;
        }

        retryTimer = RetryIntervalSeconds;
        TryStart();
    }

    private void TryStart()
    {
        if (source == null)
        {
            source = BuildVoice();
        }

        if (source.isPlaying)
        {
            requested = false;
            return;
        }

        AudioClip clip = Resources.Load<AudioClip>(ClipResourcePath);
        if (clip == null)
        {
            if (!warnedAboutClip)
            {
                warnedAboutClip = true;
                Debug.LogWarning("[StartMenuMusic] Falta el clip de música del menú en Resources/" +
                                 ClipResourcePath + ": el menú abre en silencio.");
            }

            return;
        }

        source.clip = clip;
        source.volume = BedVolume;
        source.Play();
        requested = false;
    }

    /// <summary>
    /// Crea la única voz de la música: 2D, en bucle, a salvo del congelado del menú y colgada del master del
    /// mixer para que el fader maestro la alcance.
    /// </summary>
    private AudioSource BuildVoice()
    {
        AudioSource voice = gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.loop = true;
        voice.spatialBlend = 0f;
        voice.ignoreListenerPause = true;
        voice.outputAudioMixerGroup = MasterGroup(Resources.Load<AudioMixer>(MixerPath));
        return voice;
    }

    private static AudioMixerGroup MasterGroup(AudioMixer mixer)
    {
        if (mixer == null)
        {
            return null;
        }

        AudioMixerGroup[] master = mixer.FindMatchingGroups("Master");
        return master != null && master.Length > 0 ? master[0] : mixer.outputAudioMixerGroup;
    }
}