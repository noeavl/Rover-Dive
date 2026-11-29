using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Fase del flujo de niveles (S4-08).</summary>
public enum GameFlowPhase
{
    /// <summary>Sin nivel vigente (suelo de pruebas).</summary>
    Idle,

    /// <summary>El jugador conduce.</summary>
    Playing,

    /// <summary>Meta cruzada: motor apagándose y sonido de nivel superado.</summary>
    Celebrating,

    /// <summary>Vehículo destruido: se deja terminar la sacudida y el estruendo.</summary>
    CrashPerceiving,

    /// <summary>
    /// Intento perdido: la pantalla de Game Over está a la vista con la causa, esperando a que el jugador
    /// elija Reintentar o Menu. El flujo no avanza solo (S5-04).
    /// </summary>
    Defeated,

    /// <summary>
    /// Nivel completado y fundido a negro: la pantalla de cierre espera a que el jugador elija «Siguiente
    /// nivel» o «Menu» (GDD 17.3, P14). El flujo no avanza solo; en el último nivel no existe esta fase
    /// (van los créditos).
    /// </summary>
    LevelCleared,

    /// <summary>Fundido a negro antes de cargar el siguiente intento o el final.</summary>
    FadingOut,

    /// <summary>Recargando la escena con la misión que toca.</summary>
    Loading,

    /// <summary>Volviendo del negro al empezar un nivel.</summary>
    FadingIn,

    /// <summary>Partida terminada: créditos como final del juego.</summary>
    Finished
}

/// <summary>
/// Flujo de niveles (S4-08): misión 1 → misión 2 → final, en orden fijo y sin elecciones.
/// <list type="bullet">
/// <item><b>Meta:</b> el nivel queda completado al instante. La señal es toda interna: se apaga el motor,
/// suena la cabina y la pantalla funde a negro. Tras la misión 1, sobre ese negro aparecen «Siguiente
/// nivel» y «Menu» y el flujo espera al jugador; tras la 2 la partida termina en negro con los créditos
/// (decisión de PM: sin título, sin pantalla de cierre de juego y sin créditos fuera de P8).</item>
/// <item><b>Derrota:</b> cuando el vehículo queda destruido (<see cref="VehicleTerrainGuard"/>) —por caída
/// o aplastado por el monstruo— se deja terminar la percepción del accidente y aparece la pantalla de
/// Game Over con la causa (<see cref="DefeatCause"/>), desde donde el jugador elige Reintentar o Menu
/// (S5-04). El flujo ya no reinicia solo: esperar al jugador es parte de la derrota.</item>
/// </list>
/// Pasar de misión y reiniciar recargan la escena: vehículo, cámara, palancas, energía, oxígeno y peligros
/// vuelven a su estado inicial sin restaurar cada sistema a mano, y el intento anterior no deja ventaja ni
/// castigo. Lo único que sobrevive a la recarga es este objeto (la misión en curso y el fundido).
/// </summary>
[DisallowMultipleComponent]
public class GameFlow : MonoBehaviour
{
    public const int NoMission = 0;
    public const int FirstMission = 1;
    public const int FinalMission = 2;

    /// <summary>Tiempo máximo (s) esperando a que la escena recargada instale el nivel antes de volver del negro.</summary>
    public const float LoadTimeoutSeconds = 6f;

    [Tooltip("Duración (s) de la señal de nivel superado antes del fundido: motor apagándose y sonido.")]
    [SerializeField, Min(0f)] private float victorySignalSeconds = 2.5f;

    [Tooltip("Duración (s) de la percepción del accidente antes del fundido: sacudida (0.8 s) y estruendo (1.6 s).")]
    [SerializeField, Min(0f)] private float crashPerceptionSeconds = 2.5f;

    [Tooltip("Duración (s) del fundido a negro.")]
    [SerializeField, Min(0.01f)] private float fadeOutSeconds = 1.5f;

    [Tooltip("Duración (s) del regreso desde el negro al empezar un nivel.")]
    [SerializeField, Min(0.01f)] private float fadeInSeconds = 1.2f;

    private ScreenFader fader;
    private LevelDefinition level;
    private VehicleTerrainGuard guard;
    private VehicleOxygenController oxygen;
    private float timer;
    private int targetMission;

    public static GameFlow Instance { get; private set; }

    public GameFlowPhase Phase { get; private set; } = GameFlowPhase.Idle;

    /// <summary>Misión en curso (1 o 2).</summary>
    public int CurrentMission { get; private set; } = NoMission;

    /// <summary>Misión que se cargará al terminar el fundido (0 = final de la partida).</summary>
    public int TargetMission => targetMission;

    public LevelDefinition CurrentLevel => level;

    /// <summary>
    /// Por qué se perdió el intento en curso. Solo tiene sentido en
    /// <see cref="GameFlowPhase.CrashPerceiving"/> y <see cref="GameFlowPhase.Defeated"/>.
    /// </summary>
    public VehicleDestructionCause DefeatCause { get; private set; } = VehicleDestructionCause.Caida;

    private GameProgress progress;

    /// <summary>Avance guardado (S5-13). Se carga la primera vez que se usa; inyectable para pruebas y el menú.</summary>
    public GameProgress Progress
    {
        get => progress ?? (progress = GameProgress.Load(GameProgress.DefaultPath));
        set => progress = value;
    }

    public ScreenFader Fader => fader != null ? fader : (fader = GetOrAddFader());

    public float VictorySignalSeconds => victorySignalSeconds;

    public float CrashPerceptionSeconds => crashPerceptionSeconds;

    public float FadeOutSeconds => fadeOutSeconds;

    public float FadeInSeconds => fadeInSeconds;

    /// <summary>Carga la misión indicada. Por defecto fija la misión y recarga la escena activa.</summary>
    public Action<int> LoadMission { get; set; } = DefaultLoadMission;

    /// <summary>Muestra los créditos al terminar la partida (S5-14). Por defecto, los de <see cref="StartMenuHost"/>.</summary>
    public Action ShowCredits { get; set; } = StartMenuHost.ShowCredits;

    /// <summary>
    /// Muestra la pantalla de Game Over con la causa (S5-04). Por defecto, la de
    /// <see cref="GameOverMenuHost"/>; inyectable para probar la derrota sin escenas ni GUI.
    /// </summary>
    public Action<VehicleDestructionCause> ShowGameOver { get; set; } = GameOverMenuHost.Show;

    /// <summary>
    /// Muestra el cierre del nivel con «Siguiente nivel» y «Menu» (GDD 17.3, P14). Por defecto, la de
    /// <see cref="LevelCompleteMenuHost"/>; inyectable para probar el cierre sin escenas ni GUI.
    /// </summary>
    public Action<int> ShowLevelComplete { get; set; } = LevelCompleteMenuHost.Show;

    /// <summary>Cierra el juego (entrada Salir del menú). Por defecto, <see cref="Application.Quit()"/> fuera del Editor.</summary>
    public Action QuitGame { get; set; } = DefaultQuit;

    /// <summary>Nivel completado (misión). Se emite al cruzar la meta.</summary>
    public event Action<int> LevelCompleted;

    /// <summary>Nivel reiniciado por caída (misión). Se emite al quedar destruido el vehículo.</summary>
    public event Action<int> LevelRestarting;

    /// <summary>Partida terminada tras la misión final.</summary>
    public event Action GameFinished;

    /// <summary>Misión que sigue a <paramref name="mission"/>: 1 → 2 → final (0).</summary>
    public static int NextMission(int mission)
    {
        return mission >= FinalMission || mission < FirstMission ? NoMission : mission + 1;
    }

    /// <summary>Devuelve el flujo vigente, creándolo (persistente entre escenas) si no existe.</summary>
    public static GameFlow EnsureExists()
    {
        if (Instance != null)
        {
            return Instance;
        }

        var go = new GameObject("GameFlow");
        if (Application.isPlaying)
        {
            DontDestroyOnLoad(go);
        }

        return go.AddComponent<GameFlow>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        fader = GetOrAddFader();
    }

    private void OnDestroy()
    {
        Unbind();
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        Tick(Time.unscaledDeltaTime);
    }

    /// <summary>
    /// Conecta el flujo con un nivel recién instalado: escucha su meta, la destrucción del vehículo y la
    /// asfixia (el oxígeno llegó a 0). Si la pantalla venía en negro (paso de misión o reinicio), vuelve de él.
    /// </summary>
    public void Bind(LevelDefinition newLevel, VehicleTerrainGuard vehicleGuard, VehicleOxygenController vehicleOxygen = null)
    {
        Unbind();
        level = newLevel;
        guard = vehicleGuard;
        oxygen = vehicleOxygen;
        if (level == null)
        {
            Phase = GameFlowPhase.Idle;
            return;
        }

        CurrentMission = level.MissionNumber;
        Progress.RecordLevelStarted(CurrentMission);
        level.GoalReached += HandleGoalReached;
        if (guard != null)
        {
            guard.Destroyed += HandleVehicleDestroyed;
        }

        if (oxygen != null)
        {
            oxygen.Died += HandleVehicleAsphyxiated;
        }

        timer = 0f;
        Phase = Fader.Alpha > 0.001f ? GameFlowPhase.FadingIn : GameFlowPhase.Playing;
    }

    /// <summary>
    /// Abandona el intento en curso (S5-15, entrada Menu de la pausa): desconecta el nivel y deja el flujo sin
    /// misión vigente. No toca el avance guardado.
    /// </summary>
    public void Abandon()
    {
        Unbind();
        CurrentMission = NoMission;
        Phase = GameFlowPhase.Idle;
        timer = 0f;
        Fader.Alpha = 0f;
    }

    /// <summary>Meta cruzada. Devuelve true si completa el nivel (solo una vez y solo mientras se juega).</summary>
    public bool NotifyGoalReached()
    {
        if (Phase != GameFlowPhase.Playing)
        {
            return false;
        }

        Phase = GameFlowPhase.Celebrating;
        timer = 0f;
        EndVehicleControl();
        CabinAudioController audio = CabinAudioController.Instance;
        if (audio != null)
        {
            audio.SetMarcha(Marcha.N);
            audio.PlayVictory();
        }

        Progress.RecordLevelCompleted(CurrentMission);
        LevelCompleted?.Invoke(CurrentMission);
        return true;
    }

    /// <summary>Vehículo destruido por caída. Atajo de <see cref="NotifyVehicleDestroyed(VehicleDestructionCause)"/>.</summary>
    public bool NotifyVehicleDestroyed()
    {
        return NotifyVehicleDestroyed(VehicleDestructionCause.Caida);
    }

    /// <summary>
    /// Vehículo destruido por <paramref name="cause"/>. Devuelve true si inicia la derrota: percepción del
    /// accidente y, al terminar, pantalla de Game Over.
    /// </summary>
    public bool NotifyVehicleDestroyed(VehicleDestructionCause cause)
    {
        if (Phase != GameFlowPhase.Playing)
        {
            return false;
        }

        DefeatCause = cause;
        Phase = GameFlowPhase.CrashPerceiving;
        timer = 0f;
        LevelRestarting?.Invoke(CurrentMission);
        return true;
    }

    /// <summary>
    /// Reintentar desde la pantalla de Game Over (S5-04): recarga la misión en curso, que vuelve a su
    /// estado inicial —vehículo, cámara, palancas, recursos y la cabina sin abolladura— porque recargar la
    /// escena es lo mismo que hace el reinicio de S4-08.
    /// </summary>
    public void RetryCurrentMission()
    {
        int mission = CurrentMission;
        Phase = GameFlowPhase.Loading;
        timer = 0f;
        Unbind();
        LoadMission?.Invoke(mission);
    }

    /// <summary>
    /// «Siguiente nivel» del cierre de nivel (GDD 17.3, P14): carga la misión que toca y vuelve del negro.
    /// Solo se acepta desde <see cref="GameFlowPhase.LevelCleared"/>; en cualquier otra fase devuelve false
    /// para que un clic de más no cargue dos veces.
    /// </summary>
    public bool ContinueToNextMission()
    {
        if (Phase != GameFlowPhase.LevelCleared || targetMission == NoMission)
        {
            return false;
        }

        int mission = targetMission;
        Phase = GameFlowPhase.Loading;
        timer = 0f;
        Unbind();
        LoadMission?.Invoke(mission);
        return true;
    }

    /// <summary>Avanza el flujo <paramref name="deltaTime"/> segundos (tiempo real, sin escala).</summary>
    public void Tick(float deltaTime)
    {
        if (deltaTime <= 0f)
        {
            return;
        }

        timer += deltaTime;
        switch (Phase)
        {
            case GameFlowPhase.Celebrating:
                if (timer >= victorySignalSeconds)
                {
                    BeginFadeOut(NextMission(CurrentMission));
                }

                break;

            case GameFlowPhase.CrashPerceiving:
                if (timer >= crashPerceptionSeconds)
                {
                    BeginDefeat();
                }

                break;

            case GameFlowPhase.FadingOut:
                Fader.Alpha = timer / fadeOutSeconds;
                if (timer >= fadeOutSeconds)
                {
                    Fader.Alpha = 1f;
                    if (targetMission == NoMission)
                    {
                        Finish();
                    }
                    else
                    {
                        Phase = GameFlowPhase.LevelCleared;
                        timer = 0f;
                        ShowLevelComplete?.Invoke(CurrentMission);
                    }
                }

                break;

            case GameFlowPhase.Loading:
                // Si la escena recargada no instaló ningún nivel, no se queda en negro para siempre.
                if (timer >= LoadTimeoutSeconds)
                {
                    Phase = GameFlowPhase.FadingIn;
                    timer = 0f;
                }

                break;

            case GameFlowPhase.FadingIn:
                Fader.Alpha = 1f - timer / fadeInSeconds;
                if (timer >= fadeInSeconds)
                {
                    Fader.Alpha = 0f;
                    Phase = level != null ? GameFlowPhase.Playing : GameFlowPhase.Idle;
                }

                break;
        }
    }

    /// <summary>
    /// Fin de la percepción del accidente: el intento queda perdido y la pantalla de Game Over recoge al
    /// jugador con la causa. No se funde a negro ni se recarga nada hasta que él elija (S5-04).
    /// </summary>
    private void BeginDefeat()
    {
        Phase = GameFlowPhase.Defeated;
        timer = 0f;
        ShowGameOver?.Invoke(DefeatCause);
    }

    private void BeginFadeOut(int mission)
    {
        targetMission = mission;
        Phase = GameFlowPhase.FadingOut;
        timer = 0f;
        CabinAudioController audio = CabinAudioController.Instance;
        if (audio != null)
        {
            audio.FadeOutLevel(fadeOutSeconds);
        }
    }

    private void Finish()
    {
        Phase = GameFlowPhase.Finished;
        timer = 0f;
        Unbind();
        Debug.Log("[GameFlow] Fin de la partida.");
        GameFinished?.Invoke();
        ShowCredits?.Invoke();
    }

    /// <summary>
    /// Fin del control al completar el nivel: marcha N, sin propulsión y sin cámara. La destrucción por caída
    /// ya lo hace <see cref="VehicleTerrainGuard"/>.
    /// </summary>
    private void EndVehicleControl()
    {
        VehicleMovementController movement = guard != null
            ? guard.GetComponent<VehicleMovementController>()
            : Object.FindFirstObjectByType<VehicleMovementController>();
        if (movement == null)
        {
            return;
        }

        movement.CurrentMarcha = Marcha.N;
        movement.CurrentDirection = DireccionPalanca.Ninguna;
        movement.enabled = false;

        Rigidbody body = movement.GetComponent<Rigidbody>();
        if (body != null && !body.isKinematic)
        {
            body.linearVelocity = new Vector3(0f, body.linearVelocity.y, 0f);
            body.angularVelocity = Vector3.zero;
        }

        CabinCameraLook look = movement.GetComponentInChildren<CabinCameraLook>(true);
        if (look != null)
        {
            look.enabled = false;
        }
    }

    private void HandleGoalReached(LevelDefinition reached, LevelGoal goal)
    {
        NotifyGoalReached();
    }

    private void HandleVehicleDestroyed(VehicleTerrainGuard destroyed)
    {
        NotifyVehicleDestroyed(destroyed != null ? destroyed.LastCause : VehicleDestructionCause.Caida);
    }

    /// <summary>
    /// El oxígeno llegó a 0 (S6-07): es una derrota más, con su propia causa. El flujo ya cortó el
    /// control y sonó el golpe de muerte; aquí se percibe y se abre la pantalla de fin de intento.
    /// </summary>
    private void HandleVehicleAsphyxiated(VehicleOxygenController _)
    {
        NotifyVehicleDestroyed(VehicleDestructionCause.Asfixia);
    }

    private void Unbind()
    {
        if (level != null)
        {
            level.GoalReached -= HandleGoalReached;
        }

        if (guard != null)
        {
            guard.Destroyed -= HandleVehicleDestroyed;
        }

        if (oxygen != null)
        {
            oxygen.Died -= HandleVehicleAsphyxiated;
        }

        level = null;
        guard = null;
        oxygen = null;
    }

    private ScreenFader GetOrAddFader()
    {
        ScreenFader existing = GetComponent<ScreenFader>();
        return existing != null ? existing : gameObject.AddComponent<ScreenFader>();
    }

    private static void DefaultLoadMission(int mission)
    {
        LevelSession.MissionToInstall = mission;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name, LoadSceneMode.Single);
    }

    private static void DefaultQuit()
    {
#if !UNITY_EDITOR
        Application.Quit();
#endif
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        Instance = null;
        LevelSession.Installed -= HandleLevelInstalled;
        LevelSession.Installed += HandleLevelInstalled;
    }

    private static void HandleLevelInstalled(LevelDefinition installed)
    {
        if (!Application.isPlaying || installed == null)
        {
            return;
        }

        VehicleTerrainGuard vehicleGuard = Object.FindFirstObjectByType<VehicleTerrainGuard>();
        VehicleOxygenController vehicleOxygen = Object.FindFirstObjectByType<VehicleOxygenController>();
        EnsureExists().Bind(installed, vehicleGuard, vehicleOxygen);
    }
}
