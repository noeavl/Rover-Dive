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

public class CabinAudioController : MonoBehaviour, IUiCueSink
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
    [SerializeField] private AudioClip reverseEngineLoop;

    [Header("Mixer Groups")]
    [SerializeField] private AudioMixerGroup ambientGroup;
    [SerializeField] private AudioMixerGroup cabinGroup;
    [SerializeField] private AudioMixerGroup engineGroup;
    [SerializeField] private AudioMixerGroup sfxGroup;

    [Header("Volúmenes y fades")]
    [SerializeField, Range(0f, 1f)] private float ambientVolume = 0.45f;
    [SerializeField, Range(0f, 1f)] private float cabinVolume = 0.55f;
    [SerializeField, Range(0f, 1f)] private float engineVolume = 0.60f;

    [SerializeField, Min(0f)] private float ambientFadeIn = 1.5f;
    [Tooltip("Volumen del ambiente con la tensión al máximo (monstruo encima). Se interpola con ambientVolume según la tensión.")]
    [SerializeField, Range(0f, 1f)] private float ambientTenseVolume = 0.80f;
    [Tooltip("Segundos que tarda el ambiente en acompañar un cambio de tensión. Evita saltos y clics.")]
    [SerializeField, Min(0.05f)] private float ambientTensionSmoothSeconds = 1.5f;
    [SerializeField, Min(0f)] private float cabinFadeIn = 1.5f;
    [SerializeField, Min(0f)] private float engineFadeTime = 0.35f;

    [Header("Configuración de Motor (Pitch)")]
    [SerializeField, Range(0.1f, 3f)] private float pitchNeutral = 1f; 
    [SerializeField, Range(0.1f, 3f)] private float pitchReversa = 0.7f; 
    [SerializeField, Range(0.1f, 3f)] private float pitchUno = 0.85f;    
    [SerializeField, Range(0.1f, 3f)] private float pitchDos = 1.0f;     
    [SerializeField, Range(0.1f, 3f)] private float pitchTres = 1.35f;

    [Header("Efectos de terreno (S4-05)")]
    [Tooltip("Sonido de Impacto al chocar con un obstáculo del terreno (roca). Sin clip no suena: no se inventa un sustituto.")]
    [SerializeField] private AudioClip impactClip;
    [Tooltip("Segundo clip de Impacto del diseño (GDD § 12). Se alterna con el primero choque a choque.")]
    [SerializeField] private AudioClip impactClip2;
    [Tooltip("Fuente del Impacto. Vacía: se crea una al arrancar, para no tener que tocar la escena.")]
    [SerializeField] private AudioSource impactSource;
    [Tooltip("Sonido de destrucción del vehículo al caer por un barranco. Sin clip se usa un provisional sintetizado.")]
    [SerializeField] private AudioClip crashClip;
    [SerializeField, Range(0f, 1f)] private float impactVolume = 0.80f;
    [SerializeField, Range(0f, 1f)] private float crashVolume = 1f;

    [Header("Cadena del foco colgante (S6-03)")]
    [Tooltip("Tintineos del diseño (GDD § 12, «Chain Rattle Effect»). Se alternan tintineo a tintineo.")]
    [SerializeField] private AudioClip chainRattleClip1;
    [SerializeField] private AudioClip chainRattleClip2;
    [Tooltip("Fuente del tintineo. Vacía: se crea una al arrancar, para no tener que tocar la escena.")]
    [SerializeField] private AudioSource chainRattleSource;
    [Tooltip("Volumen del tintineo más leve: por encima del motor (0.60) y por debajo de los avisos.")]
    [SerializeField, Range(0f, 1f)] private float chainRattleMinVolume = 0.65f;
    [Tooltip("Volumen del tintineo con el foco meciéndose con fuerza: por debajo del impacto (0.80) y de la alarma (0.85).")]
    [SerializeField, Range(0f, 1f)] private float chainRattleMaxVolume = 0.75f;

    [Header("Chirrido del sillón (S6-04)")]
    [Tooltip("Chirridos del sillón (GDD § 12, «Old Chair Squeaks Effect»). Tres recortes del mismo montaje del diseño que se rotan giro a giro.")]
    [SerializeField] private AudioClip chairSqueakClip1;
    [SerializeField] private AudioClip chairSqueakClip2;
    [SerializeField] private AudioClip chairSqueakClip3;
    [Tooltip("Fuente del chirrido. Vacía: se crea una al arrancar, para no tener que tocar la escena.")]
    [SerializeField] private AudioSource chairSqueakSource;
    [Tooltip("Volumen bajo del sillón: por debajo de la cabina (0.55), el motor (0.60) y todos los avisos.")]
    [SerializeField, Range(0f, 1f)] private float chairSqueakVolume = 0.45f;

    [Header("Soporte vital (S4-03)")]
    [Tooltip("Alarma de peligro crítico del oxígeno. Sin clip se usa un provisional sintetizado.")]
    [SerializeField] private AudioClip alarmClip;
    [Tooltip("Respiración de apoyo del estado crítico (bucle). Sin clip se usa un provisional sintetizado.")]
    [SerializeField] private AudioClip breathingClip;
    [Tooltip("Golpe del instante de la muerte. Sin clip se usa un provisional sintetizado.")]
    [SerializeField] private AudioClip deathClip;
    [Tooltip("Fuente de la alarma. Vacía: se crea una al arrancar, para no tener que tocar la escena.")]
    [SerializeField] private AudioSource alarmSource;
    [Tooltip("Fuente en bucle de la respiración. Vacía: se crea una al arrancar.")]
    [SerializeField] private AudioSource breathingSource;
    [Tooltip("Fuente del golpe de muerte. Vacía: se crea una al arrancar. Ignora la pausa del AudioListener para sonar sobre el menú de fin de partida.")]
    [SerializeField] private AudioSource deathSource;
    [SerializeField, Range(0f, 1f)] private float alarmVolume = 0.85f;
    [SerializeField, Range(0f, 1f)] private float breathingVolume = 0.7f;
    [SerializeField, Range(0f, 1f)] private float deathVolume = 1f;

    [Header("Pantallas de sensores (S5-17)")]
    [Tooltip("Zumbido de luz fluorescente del Sensor Frente y del Sensor Trasero (GDD 12). Suena al activar o revisar la pantalla.")]
    [SerializeField] private AudioClip fluorescentClip;
    [Tooltip("Fuente del zumbido. Vacía: se crea una al arrancar, para no tener que tocar la escena.")]
    [SerializeField] private AudioSource fluorescentSource;
    [Tooltip("Volumen de interfaz del zumbido: por encima del ambiente y del motor, por debajo de los avisos críticos.")]
    [SerializeField, Range(0f, 1f)] private float fluorescentVolume = 0.55f;

    [Header("Flujo de niveles (S4-08)")]
    [Tooltip("Sonido de nivel superado (todo interno: la cabina libera presión). Sin clip se usa un provisional sintetizado.")]
    [SerializeField] private AudioClip victoryClip;
    [SerializeField, Range(0f, 1f)] private float victoryVolume = 0.85f;

    [Header("Avisos de minijuegos (S5-20)")]
    [SerializeField] private AudioClip uiClickClip;    // clic sobre un control de la pantalla
    [SerializeField] private AudioClip uiSuccessClip;  // jingle de 2.23 s: solo al resolver
    [SerializeField] private AudioClip uiErrorClip;    // el intento falló
    [SerializeField] private AudioClip uiResetClip;    // el minijuego volvió a empezar
    [SerializeField, Range(0f, 1f)] private float uiVolume = 0.7f;
    private AudioSource uiSource;
    private readonly UiCueQueue uiCues = new UiCueQueue();

    [Header("Sensor topográfico (S5-16)")]
    [Tooltip("Radar que confirma que el minijuego del sensor lateral, del Trasero o del Frente quedó resuelto (GDD 12).")]
    [SerializeField] private AudioClip radarClip;
    [Tooltip("Fuente del radar. Vacía: se crea una al arrancar, para no tener que tocar la escena.")]
    [SerializeField] private AudioSource radarSource;
    [Tooltip("Volumen de interfaz del radar: por encima del ambiente y del motor, por debajo de los avisos críticos.")]
    [SerializeField, Range(0f, 1f)] private float radarVolume = 0.7f;

    [Header("Estática de interferencia (S5-19)")]
    [Tooltip("Estática de la UI (GDD 12, «Interferencia / Fallo»): suena en bucle mientras el monstruo está cerca de la cabina. Es el mismo clip que la UI.")]
    [SerializeField] private AudioClip staticInterferenceClip;
    [Tooltip("Fuente de la estática. Vacía: se crea una al arrancar, para no tener que tocar la escena.")]
    [SerializeField] private AudioSource interferenceSource;
    [Tooltip("Volumen de la estática: por encima del ambiente y del motor, por debajo de los avisos críticos.")]
    [SerializeField, Range(0f, 1f)] private float interferenceVolume = 0.75f;

    [Header("Familia de efectos de monstruo y roca (S5-10)")]
    [Tooltip("Sonido de la interacción del monstruo (Reacción 2): se detiene junto al vehículo. Sin clip se usa un provisional sintetizado.")]
    [SerializeField] private AudioClip monsterInteractClip;
    [Tooltip("Golpe metálico de la abolladura de cabina (Reacción 4). Sin clip se usa un provisional sintetizado.")]
    [SerializeField] private AudioClip monsterImpactClip;
    [Tooltip("Sonido de la destrucción del vehículo (Reacción 5). Sin clip se usa un provisional sintetizado.")]
    [SerializeField] private AudioClip monsterDeathClip;
    [Tooltip("Ruptura de la roca al desactivar sus frutos (Acción 2). Sin clip se usa un provisional sintetizado.")]
    [SerializeField] private AudioClip rockBreakClip;
    [Tooltip("Fuentes dedicadas. Vacías: se crean una al arrancar, para no tener que tocar la escena.")]
    [SerializeField] private AudioSource monsterInteractSource;
    [SerializeField] private AudioSource monsterImpactSource;
    [SerializeField] private AudioSource monsterDeathSource;
    [SerializeField] private AudioSource rockBreakSource;
    [SerializeField, Range(0f, 1f)] private float monsterInteractVolume = 0.70f;
    [SerializeField, Range(0f, 1f)] private float monsterImpactVolume = 0.95f;
    [SerializeField, Range(0f, 1f)] private float monsterDeathVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float rockBreakVolume = 0.85f;

    private Coroutine ambientFadeCo;
    private bool ambientTensionActive;      // S5-10: true en cuanto hubo tensión; hasta entonces no se pisa el fade de entrada
    private float ambientTensionCurrent;    // S5-10: tensión suavizada (0..1) que modula el volumen del ambiente
    private Coroutine cabinFadeCo;
    private Coroutine engineFadeCo;
    private Coroutine enginePitchCo; // Corrutina para suavizar el pitch
    private Coroutine fluorescentFadeCo; // Fundido de salida del zumbido de las pantallas (S5-17)

    private bool engineRunning;
    private bool levelStarted;
    private int impactPlayed;   // S6-06: cuántos choques van, para alternar Impact 1 / Impact 2
    private int chainRattlePlayed;   // S6-03: cuántos tintineos van, para alternar los dos clips
    private int chairSqueaksPlayed;   // S6-04: cuántos chirridos van, para rotar las tres variaciones
    private float chairFadeLeft;      // S6-04: segundos que le quedan al fundido de salida
    private float chairFadeTotal;     // S6-04: duración total del fundido, para interpolar
    private float chairFadeFrom;      // S6-04: volumen desde el que arranca el fundido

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
        EnsureLifeSupportSources();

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
        if (Instance == this) Instance = null;
    }

    public void StartLevelAudio()
    {
        if (levelStarted) return;
        levelStarted = true;

        PlayLoopWithFade(ambientSource, ambientLoop, ambientVolume, ambientFadeIn, ref ambientFadeCo);

        // El zumbido de cabina es equipo eléctrico: no arranca si el vehículo ya está apagado.
        VehiclePowerController power = FindFirstObjectByType<VehiclePowerController>();
        if (power == null || !power.IsShutdown)
        {
            PlayLoopWithFade(cabinSource, cabinLoop, cabinVolume, cabinFadeIn, ref cabinFadeCo);
        }

        // El motor inicia apagado (Marcha N)
        if (engineSource != null)
        {
            engineSource.Stop();
            engineSource.volume = 0f;
            engineSource.pitch = pitchDos; // Pitch base
        }

        engineRunning = false;
    }

    /// <summary>
    /// API principal para cambiar de marcha. Recibe el enum desde el script del vehículo.
    /// </summary>
    public void SetMarcha(Marcha marcha)
    {
        if (marcha == Marcha.N)
        {
            StopEngine();
            return;
        }

        // Si el motor no estaba corriendo, lo encendemos (pasando si es reversa o no)
        if (!engineRunning)
        {
            StartEngine(marcha == Marcha.Reversa);
        }
        else if (marcha == Marcha.Reversa && engineSource.clip != reverseEngineLoop)
        {
            // Si ya estaba encendido pero cambiamos a reversa, cambiamos el clip
            engineSource.clip = reverseEngineLoop;
            engineSource.Play();
        }
        else if (marcha != Marcha.Reversa && engineSource.clip != engineLoop)
        {
            // Si volvemos a una marcha normal, restauramos el clip original
            engineSource.clip = engineLoop;
            engineSource.Play();
        }

        // El pitch ahora solo se usa para las marchas normales (la reversa ya tiene su propio audio)
        if (marcha != Marcha.Reversa)
        {
            float targetPitch = GetPitchForGear(marcha);
            if (enginePitchCo != null) StopCoroutine(enginePitchCo);
            enginePitchCo = StartCoroutine(FadePitch(engineSource, targetPitch, engineFadeTime));
        }
        else
        {
            // Para la reversa, reseteamos el pitch a 1 para que el clip suene natural
            if (enginePitchCo != null) StopCoroutine(enginePitchCo);
            enginePitchCo = StartCoroutine(FadePitch(engineSource, 1f, engineFadeTime));
        }
    }

    /// <summary>
    /// Método de apoyo por si la palanca usa índices enteros (0=N, 1=R, etc.)
    /// </summary>
    public void SetMarchaPorInt(int valor)
    {
        SetMarcha((Marcha)valor);
    }

    public void PlaySFX(AudioClip clip, float volume = 1f)
    {
        if (clip != null && sfxSource != null)
            sfxSource.PlayOneShot(clip, volume);
    }

    /// <summary>Volumen del Impacto (S6-06): la banda de efectos, por debajo de los avisos críticos.</summary>
    public float ImpactVolume => impactVolume;

    /// <summary>Volumen del tintineo leve (S6-03): por encima del motor y del ambiente.</summary>
    public float ChainRattleMinVolume => chainRattleMinVolume;

    /// <summary>Volumen del tintineo con movimiento brusco (S6-03): por debajo del impacto y de los avisos críticos.</summary>
    public float ChainRattleMaxVolume => chainRattleMaxVolume;

    /// <summary>
    /// Efecto de Impacto: el vehículo choca con un obstáculo del terreno (S4-05) o el monstruo abolla la
    /// cabina (S5-04). Desde S6-06 suenan los <b>dos clips del diseño</b> alternándose choque a choque
    /// (GDD § 12), una sola vez por golpe y nunca en bucle.
    /// <para>
    /// Va en su propia voz y no por <see cref="PlaySFX"/>: un <c>PlayOneShot</c> sobre la fuente
    /// compartida encima voces —dos golpes seguidos suenan a la vez— y no deja leer qué clip sonó. Con
    /// voz propia el segundo choque reutiliza la voz y la alternancia se oye limpia.
    /// </para>
    /// <para>
    /// <b>Sin provisional.</b> Si falta un clip no se sintetiza nada: el silencio deja visible el fallo
    /// de importación, mientras que un pitido lo disfraza de función cumplida. Los dos clips ya no
    /// están: la HU existe para quitarlos.
    /// </para>
    /// </summary>
    public void PlayImpact()
    {
        EnsureImpactSource();
        if (impactSource == null)
        {
            return;
        }

        AudioClip next = NextImpactClip();
        if (next == null)
        {
            return;
        }

        impactSource.Stop();
        impactSource.clip = next;
        impactSource.loop = false;
        impactSource.volume = impactVolume;
        impactSource.Play();
    }

    /// <summary>
    /// Clip del próximo choque (S6-06). Con los dos asignados alterna Impact 1 / Impact 2 empezando
    /// siempre por el primero, de modo que dos golpes seguidos no suenan igual y el orden es el mismo
    /// en cada partida. Con uno solo asignado se repite ese, en vez de alternar hacia el vacío.
    /// </summary>
    private AudioClip NextImpactClip()
    {
        if (impactClip == null)
        {
            return impactClip2;
        }

        if (impactClip2 == null)
        {
            return impactClip;
        }

        return (impactPlayed++ % 2 == 0) ? impactClip : impactClip2;
    }

    /// <summary>
    /// Garantiza la fuente del Impacto. Se crea aquí y no en la escena por el mismo motivo que
    /// <see cref="EnsureRadarSource"/>: añadir AudioSource serializadas al gestor obligaría a editar el
    /// YAML de SampleScene. Es idempotente.
    /// </summary>
    private void EnsureImpactSource()
    {
        if (impactSource == null)
        {
            impactSource = gameObject.AddComponent<AudioSource>();
        }

        SetupSource(impactSource, sfxGroup, false);
    }

    /// <summary>
    /// Tintineo de la cadena del foco colgante (S6-03, GDD § 12). Lo dispara el movimiento del foco, no un
    /// temporizador (Regla 1); <paramref name="intensity"/> (0 = roce, 1 = movimiento brusco) elige el
    /// volumen entre <see cref="ChainRattleMinVolume"/> y <see cref="ChainRattleMaxVolume"/>.
    /// <para>
    /// Va en su propia voz y no por <see cref="PlaySFX"/>: un <c>PlayOneShot</c> de la fuente compartida
    /// mezcla voces y no se puede cortar, así que dos tintineos seguidos se encimarían. Con voz propia, el
    /// siguiente reutiliza la voz y la alternancia de clips se oye limpia.
    /// </para>
    /// <para>
    /// Es siempre un one-shot (<c>loop = false</c>): la cadena no es un bucle de ambiente (Regla 2). Sin
    /// clips del diseño no suena nada —no se sintetiza un sustituto—, porque un silencio deja visible el
    /// fallo de importación.
    /// </para>
    /// </summary>
    public void PlayChainRattle(float intensity)
    {
        EnsureChainRattleSource();
        if (chainRattleSource == null)
        {
            return;
        }

        AudioClip next = NextChainRattleClip();
        if (next == null)
        {
            return;
        }

        chainRattleSource.Stop();
        chainRattleSource.clip = next;
        chainRattleSource.loop = false;
        chainRattleSource.volume = Mathf.Lerp(chainRattleMinVolume, chainRattleMaxVolume, Mathf.Clamp01(intensity));
        chainRattleSource.Play();
    }

    /// <summary>
    /// Clip del próximo tintineo (S6-03): alterna los dos del diseño empezando siempre por el primero, de
    /// modo que dos balanceos seguidos no suenan igual y el orden es el mismo en cada partida. Con uno solo
    /// asignado se repite ese, en vez de alternar hacia el vacío.
    /// </summary>
    private AudioClip NextChainRattleClip()
    {
        if (chainRattleClip1 == null)
        {
            return chainRattleClip2;
        }

        if (chainRattleClip2 == null)
        {
            return chainRattleClip1;
        }

        return (chainRattlePlayed++ % 2 == 0) ? chainRattleClip1 : chainRattleClip2;
    }

    /// <summary>
    /// Garantiza la fuente del tintineo. Se crea aquí y no en la escena por el mismo motivo que
    /// <see cref="EnsureImpactSource"/>: añadir AudioSource serializadas al gestor obligaría a editar el
    /// YAML de SampleScene. Es idempotente.
    /// </summary>
    private void EnsureChainRattleSource()
    {
        if (chainRattleSource == null)
        {
            chainRattleSource = gameObject.AddComponent<AudioSource>();
        }

        SetupSource(chainRattleSource, sfxGroup, false);
    }

    /// <summary>Volumen del chirrido del sillón (S6-04): el más bajo de la banda de efectos.</summary>
    public float ChairSqueakVolume => chairSqueakVolume;

    /// <summary>
    /// Chirrido del sillón al girar la vista (S6-04, GDD § 12). Lo dispara el giro de la cámara, no un
    /// temporizador (Regla 1), y siempre es un one-shot (<c>loop = false</c>): nunca un bucle. El sillón
    /// tiene tres variaciones del mismo clip del diseño y rotan giro a giro; la cadencia del disparo —un
    /// chirrido por episodio de giro— es lo que evita que se encadenen.
    /// <para>
    /// Va en su propia voz y no por <see cref="PlaySFX"/>: un <c>PlayOneShot</c> de la fuente compartida
    /// mezcla voces y no se puede fundir, así que el corte al detenerse la vista
    /// (<see cref="StopChairSqueak"/>) no podría bajar el volumen sin tocar el resto de los efectos.
    /// </para>
    /// <para>
    /// Sin clips del diseño no suena nada —no se sintetiza un sustituto—, porque un silencio deja visible
    /// el fallo de importación.
    /// </para>
    /// </summary>
    public void PlayChairSqueak()
    {
        EnsureChairSqueakSource();
        if (chairSqueakSource == null)
        {
            return;
        }

        AudioClip next = NextChairSqueakClip();
        if (next == null)
        {
            return;   // sin clips del diseño no se sintetiza un sustituto
        }

        // Un giro nuevo manda sobre el fundido de salida en curso: si siguiera vivo, cortaría el
        // chirrido que se acaba de disparar.
        chairFadeLeft = 0f;

        chairSqueakSource.Stop();
        chairSqueakSource.clip = next;
        chairSqueakSource.loop = false;
        chairSqueakSource.volume = chairSqueakVolume;
        chairSqueakSource.Play();
    }

    /// <summary>
    /// Corta el chirrido cuando la vista se detiene (Escenario 2). Con <paramref name="fadeSeconds"/> no
    /// positivo se apaga en seco; con un valor positivo funde y apaga, para que el final del chirrido no
    /// deje un clic al caer en mitad de la señal.
    /// </summary>
    public void StopChairSqueak(float fadeSeconds)
    {
        if (chairSqueakSource == null)
        {
            return;   // sin voz no hubo chirrido que cortar: no se crea una aquí
        }

        chairFadeLeft = 0f;

        if (!(fadeSeconds > 0f))
        {
            chairSqueakSource.Stop();
            chairSqueakSource.volume = 0f;
            return;
        }

        chairFadeFrom = chairSqueakSource.volume;
        chairFadeTotal = fadeSeconds;
        chairFadeLeft = fadeSeconds;
    }

    /// <summary>
    /// Avanza el fundido de salida <paramref name="deltaTime"/> segundos. Lo llama <c>Update</c> con
    /// tiempo no escalado; es público para poder verificarlo en EditMode. Al terminarlo deja el volumen
    /// en cero, de modo que el chirrido siguiente arranca desde <see cref="ChairSqueakVolume"/> y no desde
    /// un resto del fundido.
    /// </summary>
    public void TickChairFade(float deltaTime)
    {
        if (chairFadeLeft <= 0f || chairSqueakSource == null || deltaTime <= 0f)
        {
            return;
        }

        chairFadeLeft -= deltaTime;
        if (chairFadeLeft <= 0f)
        {
            chairSqueakSource.volume = 0f;
            chairSqueakSource.Stop();
            chairFadeLeft = 0f;
            return;
        }

        chairSqueakSource.volume =
            Mathf.Lerp(chairFadeFrom, 0f, 1f - chairFadeLeft / Mathf.Max(0.0001f, chairFadeTotal));
    }

    /// <summary>
    /// Clip del próximo chirrido (S6-04): rota las tres variaciones del mismo montaje del diseño
    /// (1 → 2 → 3 → 1), así que dos giros seguidos nunca suenan igual y el orden es el mismo en cada
    /// partida. Con una o dos asignadas rota solo entre las que existen, en vez de caer al vacío.
    /// </summary>
    private AudioClip NextChairSqueakClip()
    {
        AudioClip[] variations = { chairSqueakClip1, chairSqueakClip2, chairSqueakClip3 };
        int start = chairSqueaksPlayed++ % variations.Length;

        for (int i = 0; i < variations.Length; i++)
        {
            AudioClip clip = variations[(start + i) % variations.Length];
            if (clip != null)
            {
                return clip;
            }
        }

        return null;   // ninguna variación asignada
    }

    /// <summary>
    /// Garantiza la fuente del chirrido. Se crea aquí y no en la escena por el mismo motivo que
    /// <see cref="EnsureImpactSource"/>: añadir AudioSource serializadas al gestor obligaría a editar el
    /// YAML de SampleScene. Es idempotente.
    /// </summary>
    private void EnsureChairSqueakSource()
    {
        if (chairSqueakSource == null)
        {
            chairSqueakSource = gameObject.AddComponent<AudioSource>();
        }

        SetupSource(chairSqueakSource, sfxGroup, false);
    }

    /// <summary>Efecto de destrucción: el vehículo cae por un barranco (S4-05).</summary>
    public void PlayCrash()
    {
        PlaySFX(crashClip != null ? crashClip : TerrainAudioPlaceholders.Crash, crashVolume);
    }

    /// <summary>
    /// Alarma del sistema (S6-07, GDD § 12): un solo clip para la muerte inminente por oxígeno y para
    /// los choques repetidos contra la misma pared. Es un aviso puntual en su propia fuente y no por
    /// <see cref="PlaySFX"/>: dura varios segundos, debe poder cortarse en la muerte y no puede encimar
    /// voces si se dispara dos veces. Ya no se sintetiza nada: si falta el clip no suena, porque un
    /// silencio visible es preferible a otra alarma distinta que oculte el fallo de importación.
    /// </summary>
    public void PlayAlarm()
    {
        EnsureLifeSupportSources();
        if (alarmSource == null || alarmClip == null)
        {
            return;
        }

        alarmSource.Stop();
        alarmSource.clip = alarmClip;
        alarmSource.loop = false;
        alarmSource.volume = alarmVolume;
        alarmSource.Play();
    }

    /// <summary>Corta la alarma aunque no haya terminado (muerte del jugador, fin del intento).</summary>
    public void StopAlarm()
    {
        if (alarmSource != null && alarmSource.isPlaying)
        {
            alarmSource.Stop();
        }
    }

    /// <summary>
    /// Arranca o detiene la respiración de apoyo del estado crítico (S4-03: el oxígeno baja del 20 % de
    /// su capacidad). Es un bucle ligado al estado, no al gesto, igual que el zumbido de la manivela.
    /// </summary>
    public void SetCriticalBreathing(bool active)
    {
        EnsureLifeSupportSources();
        if (breathingSource == null)
        {
            return;
        }

        if (!active)
        {
            if (breathingSource.isPlaying)
            {
                breathingSource.Stop();
            }
            return;
        }

        AudioClip clip = breathingClip != null ? breathingClip : OxygenAudioPlaceholders.Breathing;
        if (clip == null)
        {
            return;
        }

        if (breathingSource.clip != clip)
        {
            breathingSource.clip = clip;
        }

        breathingSource.loop = true;
        breathingSource.volume = breathingVolume;

        if (!breathingSource.isPlaying)
        {
            breathingSource.Play();
        }
    }

    /// <summary>
    /// Instante exacto en que el jugador muere (S4-03: el oxígeno llegó a 0). Va en su fuente dedicada,
    /// con el clip del diseño y con <c>ignoreListenerPause</c>: el menú de fin de partida pausa el
    /// <see cref="AudioListener"/>, y el golpe tiene que oírse completo aunque el menú aparezca mientras
    /// suena. El provisional sintetizado queda solo como respaldo si falta el clip.
    /// </summary>
    public void PlayDeath()
    {
        EnsureLifeSupportSources();
        if (deathSource == null)
        {
            return;
        }

        AudioClip clip = deathClip != null ? deathClip : OxygenAudioPlaceholders.Death;
        if (clip == null)
        {
            return;
        }

        deathSource.Stop();
        deathSource.clip = clip;
        deathSource.loop = false;
        deathSource.volume = deathVolume;
        deathSource.Play();
    }

    /// <summary>
    /// Zumbido de luz fluorescente de las pantallas del Sensor Frente y del Sensor Trasero (S5-17,
    /// GDD 12): suena al activar o revisar cualquiera de las dos. Es el mismo clip para los dos sensores
    /// porque son la misma máquina vista en dos paredes (Regla 2), y suena una sola vez por acción, nunca
    /// en bucle (Regla 1).
    ///
    /// Va en su propia fuente y no por <see cref="PlaySFX"/>: un <c>PlayOneShot</c> de la fuente compartida
    /// mezcla voces y no se puede cortar, así que dos activaciones seguidas se solaparían (Escenario 2).
    /// Con fuente propia, volver a activar la pantalla mientras el zumbido aún suena lo reinicia en vez de
    /// superponer otro.
    ///
    /// Volumen de interfaz (<see cref="fluorescentVolume"/>) por debajo de los avisos críticos: la alarma
    /// de oxígeno y la muerte suenan a 0.85 y 1.0, de modo que el zumbido se oye por encima del ambiente,
    /// la cabina y el motor sin taparlos (Escenario 4, Regla 3).
    /// </summary>
    public void PlayFluorescent()
    {
        EnsureFluorescentSource();
        if (fluorescentSource == null || fluorescentClip == null)
        {
            return;
        }

        // Una activación nueva manda sobre un apagado en curso: si el fundido de salida siguiera vivo,
        // cortaría el zumbido que se acaba de encender.
        CancelFluorescentFade();

        fluorescentSource.Stop();
        fluorescentSource.clip = fluorescentClip;
        fluorescentSource.loop = false;
        fluorescentSource.volume = fluorescentVolume;
        fluorescentSource.Play();
    }

    /// <summary>
    /// Funde el zumbido y lo apaga (S5-17). Al salir de la pantalla la lámpara se apaga con el mismo
    /// movimiento que la cámara, en vez de cortar en seco o dejar sonando los 15 s del clip: el sonido
    /// dura exactamente lo que el jugador está mirando la pantalla.
    ///
    /// El fundido va en la fuente del zumbido, no en el grupo SFX: el grupo mezcla todos los efectos de
    /// interfaz y bajarlo aquí bajaría también la alarma de oxígeno y el golpe de muerte.
    /// </summary>
    /// <param name="fadeSeconds">
    /// Duración del fundido en segundos; con un valor no positivo el zumbido se corta en seco.
    /// </param>
    public void StopFluorescent(float fadeSeconds)
    {
        // Sin fuente no hubo zumbido que apagar: no se crea una aquí, solo se apaga lo que ya suena.
        if (fluorescentSource == null)
        {
            return;
        }

        CancelFluorescentFade();

        if (!(fadeSeconds > 0f))
        {
            fluorescentSource.Stop();
            fluorescentSource.volume = 0f;
            return;
        }

        fluorescentFadeCo = StartCoroutine(FadeOutFluorescent(fadeSeconds));
    }

    /// <summary>
    /// Corta el fundido de salida en curso, si lo hay. Lo llama tanto el encendido como el apagado para
    /// que dos acciones seguidas no se pisen.
    /// </summary>
    private void CancelFluorescentFade()
    {
        if (fluorescentFadeCo == null)
        {
            return;
        }

        StopCoroutine(fluorescentFadeCo);
        fluorescentFadeCo = null;
    }

    /// <summary>
    /// Funde el zumbido hasta el silencio y se detiene. Deja el volumen a cero para que un encendido
    /// posterior arranque desde <see cref="fluorescentVolume"/> y no desde un resto del fundido.
    /// </summary>
    private IEnumerator FadeOutFluorescent(float duration)
    {
        yield return FadeTo(fluorescentSource, 0f, duration, true);

        fluorescentSource.volume = 0f;
        fluorescentFadeCo = null;
    }

    /// <summary>
    /// Garantiza la fuente del zumbido de las pantallas. Se crea aquí y no en la escena por el mismo motivo
    /// que <see cref="EnsureLifeSupportSources"/>: añadir AudioSource serializadas al gestor obligaría a
    /// editar el YAML de SampleScene. Es idempotente.
    /// </summary>
    private void EnsureFluorescentSource()
    {
        if (fluorescentSource == null)
        {
            fluorescentSource = gameObject.AddComponent<AudioSource>();
        }

        SetupSource(fluorescentSource, sfxGroup, false);
    }

    /// <summary>Volumen de interfaz del radar (S5-16), por debajo de los avisos críticos.</summary>
    public float RadarVolume => radarVolume;

    /// <summary>
    /// Peticiones de reproducción del radar acumuladas (S5-16). Telemetría para las pruebas —mismo
    /// criterio que <see cref="MonsterAudioGateway.PlayCount"/>—: cuenta las llamadas a
    /// <see cref="PlayRadar"/>, no las reproducciones reales. Se incrementa al entrar a
    /// <see cref="PlayRadar"/>, antes de los guardas, así que también cuenta las peticiones en las que no
    /// hay clip o fuente. Sirve para comprobar que el Frente pide el sondeo una sola vez por escaneo
    /// resuelto y que el Trasero no lo pide dos veces por compartir la condición (R-S3). No altera el
    /// comportamiento del audio.
    /// </summary>
    public int RadarPlayCount { get; private set; }

    /// <summary>
    /// Radar del sensor topográfico (S5-16, GDD 12): suena al resolver el minijuego del sensor lateral,
    /// del Trasero o del Frente. Va en su propia fuente y no por <see cref="PlaySFX"/>: un
    /// <c>PlayOneShot</c> de la fuente compartida mezcla voces y no se puede cortar, así que dos
    /// resoluciones seguidas solaparían dos radares de 5 s. Con fuente propia, la segunda reinicia la
    /// primera. Es un one-shot: nunca en bucle (Regla 1).
    /// </summary>
    public void PlayRadar()
    {
        RadarPlayCount++;
        EnsureRadarSource();
        if (radarSource == null || radarClip == null)
        {
            return;
        }

        radarSource.Stop();
        radarSource.clip = radarClip;
        radarSource.loop = false;
        radarSource.volume = radarVolume;
        radarSource.Play();
    }

    /// <summary>
    /// Garantiza la fuente del radar. Se crea aquí y no en la escena por el mismo motivo que
    /// <see cref="EnsureFluorescentSource"/>: añadir AudioSource serializadas al gestor obligaría a
    /// editar el YAML de SampleScene. Es idempotente.
    /// </summary>
    private void EnsureRadarSource()
    {
        if (radarSource == null)
        {
            radarSource = gameObject.AddComponent<AudioSource>();
        }

        SetupSource(radarSource, sfxGroup, false);
    }

    /// <summary>Volumen de la interacción del monstruo (S5-10), por encima del ambiente.</summary>
    public float MonsterInteractVolume => monsterInteractVolume;

    /// <summary>Volumen del golpe de abolladura (S5-10), por debajo de la muerte.</summary>
    public float MonsterImpactVolume => monsterImpactVolume;

    /// <summary>Volumen de la destrucción del vehículo (S5-10): el aviso más alto.</summary>
    public float MonsterDeathVolume => monsterDeathVolume;

    /// <summary>Volumen de la ruptura de la roca (S5-10), por debajo de la muerte.</summary>
    public float RockBreakVolume => rockBreakVolume;

    /// <summary>
    /// Interacción del monstruo (Reacción 2, GDD 16.6): se detiene junto al vehículo y produce un sonido.
    /// Va en su propia fuente y no por <see cref="PlaySFX"/>: un <c>PlayOneShot</c> de la fuente compartida
    /// mezcla voces y no se puede cortar, así que dos interacciones seguidas se solaparían (Escenario 1).
    /// </summary>
    public void PlayMonsterInteract()
    {
        PlayEffect(ref monsterInteractSource, monsterInteractClip, monsterInteractVolume, MonsterAudioPlaceholders.Interact);
    }

    /// <summary>Golpe metálico de la abolladura de cabina (Reacción 4, GDD 16.6).</summary>
    public void PlayMonsterImpact()
    {
        PlayEffect(ref monsterImpactSource, monsterImpactClip, monsterImpactVolume, TerrainAudioPlaceholders.Impact);
    }

    /// <summary>Destrucción del vehículo (Reacción 5, GDD 16.6): el sonido de la derrota.</summary>
    public void PlayMonsterDeath()
    {
        PlayEffect(ref monsterDeathSource, monsterDeathClip, monsterDeathVolume, OxygenAudioPlaceholders.Death);
    }

    /// <summary>Ruptura de la roca al desactivar sus frutos (Acción 2, GDD 16.7).</summary>
    public void PlayRockBreak()
    {
        PlayEffect(ref rockBreakSource, rockBreakClip, rockBreakVolume, MonsterAudioPlaceholders.RockBreak);
    }

    /// <summary>
    /// Reproduce un efecto en su fuente dedicada. Si no hay clip asignado cae al provisional; si tampoco
    /// hay provisional, no suena (el juego sigue funcionando sin audio). Dos disparos seguidos reutilizan
    /// la misma voz en vez de encimar otra (Escenario 7, Regla 3).
    /// </summary>
    private void PlayEffect(ref AudioSource source, AudioClip clip, float volume, AudioClip placeholder)
    {
        EnsureEffectSource(ref source);
        if (source == null)
        {
            return;
        }

        AudioClip resolved = clip != null ? clip : placeholder;
        if (resolved == null)
        {
            return;
        }

        source.Stop();
        source.clip = resolved;
        source.loop = false;
        source.volume = volume;
        source.Play();
    }

    /// <summary>
    /// Garantiza la fuente de un efecto. Se crea aquí y no en la escena por el mismo motivo que
    /// <see cref="EnsureRadarSource"/>: añadir AudioSource serializadas al gestor obligaría a editar el
    /// YAML de SampleScene. Es idempotente.
    /// </summary>
    private void EnsureEffectSource(ref AudioSource source)
    {
        if (source == null)
        {
            source = gameObject.AddComponent<AudioSource>();
        }

        SetupSource(source, sfxGroup, false);
    }

    /// <summary>Volumen de la estática de interferencia (S5-19), por debajo de los avisos críticos.</summary>
    public float InterferenceVolume => interferenceVolume;

    /// <summary>
    /// Enciende o apaga la estática de interferencia (S5-19, GDD 12). Mientras <paramref name="active"/>
    /// sea true, la estática suena en bucle sobre las pantallas; en cuanto pasa a false, corta en seco:
    /// el clip dura lo que dura la interferencia, no más (Regla 1).
    ///
    /// Va en su propia fuente y no por <see cref="PlaySFX"/>: un <c>PlayOneShot</c> de la fuente
    /// compartida mezcla voces y no se puede cortar, así que la estática no podría detenerse al terminar
    /// el evento. Con fuente propia, una reentrada rápida (jitter en el borde del radio) reutiliza la
    /// misma voz en vez de encimar otra.
    ///
    /// Volumen de interfaz (<see cref="interferenceVolume"/>) por encima del ambiente y del motor, por
    /// debajo de los avisos críticos: la alarma de oxígeno y la muerte suenan a 0.85 y 1.0, de modo que
    /// la estática se oye sobre el exterior sin taparlos (Escenario 4, Regla 3). Es el efecto de interfaz
    /// más alto (0.75 > radar 0.7 > ui 0.7 > fluorescente 0.55): cuando la interferencia entra, domina
    /// al resto de la interfaz a propósito —es el pánico de perder los ojos—, sin llegar a los avisos
    /// críticos.
    /// </summary>
    public void SetInterference(bool active)
    {
        if (!active)
        {
            // Apagar: si no hay fuente, nunca hubo estática que cortar (no se crea una al apagar).
            if (interferenceSource != null && interferenceSource.isPlaying)
            {
                interferenceSource.Stop();
            }
            return;
        }

        // Ya sonando: no se rebobina. El watcher llama esto cada frame mientras el monstruo está cerca;
        // sin este guard, Stop()+Play() devolvería el clip al segundo 0 ~60 veces por segundo (stutter).
        if (interferenceSource != null && interferenceSource.isPlaying)
        {
            return;
        }

        if (staticInterferenceClip == null)
        {
            return;
        }

        EnsureInterferenceSource();
        if (interferenceSource == null)
        {
            return;
        }

        interferenceSource.clip = staticInterferenceClip;
        interferenceSource.loop = true;
        interferenceSource.volume = interferenceVolume;
        interferenceSource.Play();
    }

    /// <summary>
    /// Garantiza la fuente de la estática. Se crea aquí y no en la escena por el mismo motivo que
    /// <see cref="EnsureRadarSource"/>: añadir AudioSource serializadas al gestor obligaría a editar el
    /// YAML de SampleScene. Es idempotente.
    /// </summary>
    private void EnsureInterferenceSource()
    {
        if (interferenceSource == null)
        {
            interferenceSource = gameObject.AddComponent<AudioSource>();
        }

        SetupSource(interferenceSource, sfxGroup, true);
    }

    /// <summary>
    /// Garantiza las dos fuentes del soporte vital. Se crean aquí y no en la escena a propósito: añadir
    /// AudioSource serializadas al AudioManager obligaría a editar el YAML de SampleScene, que es
    /// justo lo que el proyecto evita (ver VehiclePowerInstaller). Es idempotente.
    /// </summary>
    private void EnsureLifeSupportSources()
    {
        if (alarmSource == null)
        {
            alarmSource = gameObject.AddComponent<AudioSource>();
        }

        if (breathingSource == null)
        {
            breathingSource = gameObject.AddComponent<AudioSource>();
        }

        if (deathSource == null)
        {
            deathSource = gameObject.AddComponent<AudioSource>();
        }

        SetupSource(alarmSource, sfxGroup, false);
        SetupSource(breathingSource, sfxGroup, true);
        SetupSource(deathSource, sfxGroup, false);

        // El menú de fin de partida hace AudioListener.pause = true en el mismo frame de la muerte:
        // sin esto, el golpe del instante final no se oye.
        deathSource.ignoreListenerPause = true;
    }

    /// <summary>
    /// Garantiza la fuente exclusiva de los avisos de interfaz (S5-20). Se crea aquí en runtime, como
    /// la alarma y la respiración, para no editar el YAML de la escena; es idempotente. Es una única
    /// voz en serie (una sola AudioSource): los cuatro avisos suenan uno tras otro y nunca se enciman.
    /// </summary>
    private void EnsureUiSource()
    {
        if (uiSource == null)
        {
            uiSource = gameObject.AddComponent<AudioSource>();
        }

        SetupSource(uiSource, sfxGroup, false);
    }

    /// <summary>Señal de nivel superado (S4-08): sonido interno de la cabina, sin nada del exterior.</summary>
    public void PlayVictory()
    {
        PlaySFX(victoryClip != null ? victoryClip : FlowAudioPlaceholders.Victory, victoryVolume);
    }

    /// <summary>Volumen único de los cuatro avisos de interfaz (S5-20), por debajo de los avisos críticos.</summary>
    public float UiVolume => uiVolume;

    /// <summary>Clic sobre un control de la pantalla del minijuego (S5-20).</summary>
    public void PlayUIClick()
    {
        EnqueueUiCue(uiClickClip);
    }

    /// <summary>Acierto resuelto (S5-20): el jingle suena solo al resolver.</summary>
    public void PlayUISuccess()
    {
        EnqueueUiCue(uiSuccessClip);
    }

    /// <summary>El intento del minijuego falló (S5-20).</summary>
    public void PlayUIError()
    {
        EnqueueUiCue(uiErrorClip);
    }

    /// <summary>El minijuego volvió a empezar (S5-20).</summary>
    public void PlayUIReset()
    {
        EnqueueUiCue(uiResetClip);
    }

    /// <summary>
    /// Saca el siguiente aviso si la voz está libre (S5-20). La llama <see cref="Update"/> cuando se
    /// libera y <see cref="EnqueueUiCue"/> para que el primer aviso suene en el mismo frame. Una sola
    /// voz en serie: si ya hay algo sonando, espera; nunca corta ni encima avisos.
    /// </summary>
    public void TickUiCues()
    {
        if (uiSource == null || uiSource.isPlaying || uiCues.Count == 0)
        {
            return;
        }

        uiSource.clip = uiCues.Dequeue();
        uiSource.loop = false;
        uiSource.volume = uiVolume;
        uiSource.Play();
    }

    private void EnqueueUiCue(AudioClip clip)
    {
        if (clip == null)
        {
            return;
        }

        EnsureUiSource();
        if (uiCues.TryEnqueue(clip))
        {
            TickUiCues();
        }
    }

    /// <summary>Tensión ambiental actual, 0 = calma y 1 = monstruo encima (S5-10).</summary>
    public float AmbientTension { get; private set; }

    /// <summary>Volumen del ambiente cuando la tensión está al máximo (S5-10).</summary>
    public float AmbientTenseVolume => ambientTenseVolume;

    /// <summary>Fuente del ambiente (S5-10, lectura para pruebas y calibración).</summary>
    public AudioSource AmbientSource => ambientSource;

    /// <summary>Volumen de calma del ambiente (S5-10, lectura para verificar la mezcla).</summary>
    public float AmbientVolume => ambientVolume;

    /// <summary>Volumen base del motor (S5-10, lectura para verificar la mezcla).</summary>
    public float EngineVolume => engineVolume;

    /// <summary>Volumen de la alarma (S6-07): el aviso más alto del proyecto, por debajo del fader de muerte.</summary>
    public float AlarmVolume => alarmVolume;

    /// <summary>Volumen de la respiración del estado crítico (S6-08): por debajo de la alarma y por encima del ambiente y del motor.</summary>
    public float BreathingVolume => breathingVolume;

    /// <summary>
    /// Fija la tensión del ambiente (0 = calma, 1 = peligro encima): el loop sube hacia
    /// <see cref="AmbientTenseVolume"/> y vuelve a <c>ambientVolume</c> al alejarse el peligro
    /// (Escenario 6). El volumen se interpola en <see cref="TickAmbientTension"/>; el clip nunca se
    /// rebobina, así que no hay cortes ni clics al subir y bajar.
    /// </summary>
    public void SetAmbientTension(float normalized)
    {
        AmbientTension = Mathf.Clamp01(normalized);
        if (AmbientTension > 0f)
        {
            ambientTensionActive = true;
        }
    }

    /// <summary>
    /// Avanza el suavizado del ambiente <paramref name="deltaTime"/> segundos. Lo llama
    /// <c>Update</c> con tiempo no escalado; es público para poder verificarlo en EditMode.
    /// Mientras no haya habido tensión no toca el volumen, para no pisar el fade de entrada del nivel.
    /// </summary>
    public void TickAmbientTension(float deltaTime)
    {
        if (!ambientTensionActive || ambientSource == null || deltaTime <= 0f)
        {
            return;
        }

        float step = deltaTime / Mathf.Max(0.05f, ambientTensionSmoothSeconds);
        ambientTensionCurrent = Mathf.MoveTowards(ambientTensionCurrent, AmbientTension, step);
        ambientSource.volume = Mathf.Lerp(ambientVolume, ambientTenseVolume, ambientTensionCurrent);

        if (AmbientTension <= 0f && ambientTensionCurrent <= 0.0001f)
        {
            ambientSource.volume = ambientVolume;   // calma exacta, sin deriva de coma flotante
            ambientTensionActive = false;
        }
    }

    private void Update()
    {
        TickUiCues();
        TickChairFade(Time.unscaledDeltaTime);
        TickAmbientTension(Time.unscaledDeltaTime);
    }

    public void FadeOutLevel(float duration = 1.5f)
    {
        StartCoroutine(FadeOutAll(duration));
    }

    // --- LÓGICA INTERNA DEL MOTOR ---

    private float GetPitchForGear(Marcha marcha)
    {
        switch (marcha)
        {
            case Marcha.Reversa: return pitchReversa;
            case Marcha.Uno:     return pitchUno;
            case Marcha.Dos:     return pitchDos;
            case Marcha.Tres:    return pitchTres;
            default:             return pitchDos; // Fallback
        }
    }

    private void StartEngine(bool isReverse = false)
    {
        if (engineSource == null) return;

        AudioClip clipToPlay = isReverse && reverseEngineLoop != null ? reverseEngineLoop : engineLoop;
        if (clipToPlay == null) return;

        engineRunning = true;
        
        // Si el clip cambió, lo asignamos y reiniciamos
        if (engineSource.clip != clipToPlay)
        {
            engineSource.clip = clipToPlay;
            engineSource.loop = true;
            engineSource.Play();
        }
        else if (!engineSource.isPlaying)
        {
            engineSource.Play();
        }

        FadeEngine(engineVolume, false);
    }

    private void StopEngine()
    {
        engineRunning = false;
        FadeEngine(0f, true); // Fade out y luego Stop
    }

    /// <summary>
    /// Corta el zumbido de cabina en seco con energía 0. El ambiente exterior sigue sonando: la cabina
    /// se queda sin su ruido eléctrico, no sin el mundo.
    /// </summary>
    public void CutCabinLoop()
    {
        if (cabinFadeCo != null)
        {
            StopCoroutine(cabinFadeCo);
            cabinFadeCo = null;
        }

        if (cabinSource != null)
        {
            cabinSource.volume = 0f;
            cabinSource.Stop();
        }
    }

    /// <summary>Devuelve el zumbido de cabina cuando la manivela restaura la energía.</summary>
    public void ResumeCabinLoop()
    {
        if (!levelStarted || cabinSource == null || cabinLoop == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            PlayLoopWithFade(cabinSource, cabinLoop, cabinVolume, cabinFadeIn, ref cabinFadeCo);
            return;
        }

        cabinSource.clip = cabinLoop;
        cabinSource.loop = true;
        cabinSource.volume = cabinVolume;
        cabinSource.Play();
    }

    /// <summary>
    /// Corta el motor en seco, sin desvanecido (S4-02). La historia pide que el apagado por energía 0
    /// se note: «el motor calla de golpe» es la señal, y el fundido de <see cref="StopEngine"/> suena
    /// igual que mover la palanca a N, que es justo lo contrario de lo que hace falta transmitir.
    /// </summary>
    public void CutEngine()
    {
        engineRunning = false;

        if (enginePitchCo != null)
        {
            StopCoroutine(enginePitchCo);
            enginePitchCo = null;
        }

        if (engineFadeCo != null)
        {
            StopCoroutine(engineFadeCo);
            engineFadeCo = null;
        }

        if (engineSource != null)
        {
            engineSource.volume = 0f;
            engineSource.Stop();
        }
    }

    private void FadeEngine(float targetVolume, bool stopAfterFade)
    {
        if (engineFadeCo != null) StopCoroutine(engineFadeCo);
        engineFadeCo = StartCoroutine(FadeTo(engineSource, targetVolume, engineFadeTime, stopAfterFade));
    }

    // --- NUEVO: Fade suave para el Pitch ---
    private IEnumerator FadePitch(AudioSource source, float targetPitch, float duration)
    {
        if (source == null) yield break;

        float startPitch = source.pitch;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            source.pitch = Mathf.Lerp(startPitch, targetPitch, t);
            yield return null;
        }

        source.pitch = targetPitch;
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

        if (coroutine != null) StopCoroutine(coroutine);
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

        if (stopAfterFade) source.Stop();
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