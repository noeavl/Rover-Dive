using UnityEngine;

/// <summary>
/// Las Reacciones 1 a 5 del monstruo frente al vehículo (S5-03 y S5-04, GDD 16.6): rondar, interactuar,
/// seguir, abollar la cabina y destruir el vehículo, activadas por el nivel de Reacción que el monstruo
/// acumula hacia el vehículo. Vive en el mismo prefab
/// que <see cref="MonsterController"/> y mueve el mismo <see cref="Rigidbody"/>, congelando el ciclo de
/// «Turno» mientras dura (<see cref="MonsterController.ExternalControl"/>) en vez de cancelarlo.
/// <para>
/// <b>Cómo conoce al vehículo y su Área.</b> Igual patrón que <see cref="LaRoca"/>:
/// <c>FindFirstObjectByType&lt;VehicleMovementController&gt;()</c> para su posición y orientación. El radio
/// vigente del Área sale de <see cref="IEnvironmentAttention.GetAttractionRadius"/>, resuelto por el mismo
/// <see cref="SensorEffectsManager"/> que usan los sensores (<see cref="SensorEffectsManager.Attention"/>),
/// sin tocar <see cref="AttractionRegistry"/> ni duplicar su lógica de resolución.
/// </para>
/// <para>
/// <b>Cómo trackea su Reacción hacia el vehículo.</b> El monstruo lleva un
/// <see cref="ProvisionalInterested"/> más (sin modificarlo): así sigue recibiendo gratis los incrementos
/// por uso de sensores del jugador vía <see cref="ProvisionalEnemyReaction"/>, y esta HU <b>no</b>
/// implementa <see cref="IEnemyReaction"/> en el monstruo, que desplazaría la resolución de
/// <see cref="SensorEffectsManager.ResolveProvider{TPort,TProvisional}"/> para toda la escena.
/// </para>
/// <para>
/// <b>Las dos Reacciones que sí cobran (S5-04).</b> La Reacción 4 «Abollar cabina» se planta a la
/// <b>derecha</b> del vehículo, deja la marca en el mamparo, sacude el interior y suma +20 de Reacción; la
/// Reacción 5 «Destruir vehículo» se planta delante o detrás y termina la partida, pero <b>solo</b> si la
/// 4 ya ocurrió (<see cref="HasDentedCabin"/>). Ninguna toca directamente la cabina: todo el daño pasa por
/// <see cref="VehicleCabinDamage"/>, que es quien sabe de abolladuras, sacudidas y destrucción.
/// </para>
/// <para>
/// <b>Lo que esta HU no hace.</b> Los sonidos propios del monstruo (S5-10, aquí se reutiliza el Impacto
/// que ya existe en la cabina) y la integración real en el nivel 2 (S5-07: hoy el vehículo no es un
/// <see cref="AttractionBody"/>, así que la exclusión de turno de
/// <see cref="MonsterController.ExcludeFromNextDeterminedTurn"/> no tiene efecto observable en el juego
/// todavía).
/// </para>
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(MonsterController))]
[RequireComponent(typeof(ProvisionalInterested))]
public class MonsterVehicleReactionController : MonoBehaviour
{
    /// <summary>En qué parte de una Reacción está el monstruo.</summary>
    public enum ReactionPhase
    {
        /// <summary>Observando su Reacción hacia el vehículo; ninguna Reacción está activa.</summary>
        Idle,

        /// <summary>Ejecutando Rondar, Interacción o Seguir.</summary>
        Active,

        /// <summary>Saliendo del Área de Atracción del vehículo a paso lento.</summary>
        Exiting,

        /// <summary>Vehículo destruido (Reacción 5): el intento terminó y el monstruo ya no actúa.</summary>
        Finished
    }

    [Header("Configuración")]
    [Tooltip("Vehículo del jugador. Vacío: se busca en la escena al evaluar.")]
    [SerializeField] private VehicleMovementController vehicle;

    [Header("Telemetría (solo lectura)")]
    [SerializeField] private ReactionPhase phase = ReactionPhase.Idle;
    [SerializeField] private MonsterReactionLevel activeLevel = MonsterReactionLevel.None;
    [SerializeField] private float phaseSecondsElapsed;

    private MonsterReactionConfig config;
    private MonsterController monsterController;
    private ProvisionalInterested interested;
    private SensorEffectsManager sensorEffectsManager;
    private VehicleCabinDamage cabinDamage;
    private MonsterHitbox hitbox;

    private int sideSign = 1;
    private int axialSign = 1;
    private Vector3 activeTargetPoint;
    private Vector3 exitDirection;
    private bool impactDelivered;

    /// <summary>Umbrales y efectos de las 3 Reacciones. Se cargan del JSON externo si nadie las inyecta.</summary>
    public MonsterReactionConfig Config
    {
        get => config ??= MonsterReactionConfigLoader.LoadConfig();
        set => config = value != null ? value.Sanitized() : null;
    }

    /// <summary>Vehículo del jugador (inyectable para pruebas).</summary>
    public VehicleMovementController Vehicle
    {
        get => vehicle;
        set => vehicle = value;
    }

    /// <summary>En qué parte de una Reacción está el monstruo.</summary>
    public ReactionPhase Phase => phase;

    /// <summary>Cuál de las 3 Reacciones está activa; <see cref="MonsterReactionLevel.None"/> en reposo.</summary>
    public MonsterReactionLevel ActiveLevel => activeLevel;

    /// <summary>Segundos transcurridos de la fase activa o de salida en curso.</summary>
    public float PhaseSecondsElapsed => phaseSecondsElapsed;

    /// <summary>Reacción acumulada del monstruo hacia el vehículo, leída de su <see cref="ProvisionalInterested"/>.</summary>
    public int ReactionToVehicle => Interested != null
        ? Interested.ReactionTo(vehicle != null ? vehicle.gameObject : null)
        : 0;

    /// <summary>
    /// True desde que la Reacción 4 abolló la cabina. Es el requisito que la Reacción 5 exige
    /// (Escenario 4, regla 4) y se lee del propio vehículo, no de una copia local: así reiniciar el nivel
    /// —que recarga la escena con una cabina nueva— vuelve a dejar la destrucción fuera de alcance.
    /// </summary>
    public bool HasDentedCabin => CabinDamage != null && CabinDamage.IsDented;

    /// <summary>Daño del vehículo (inyectable para pruebas). Vacío: se busca en el vehículo resuelto.</summary>
    public VehicleCabinDamage CabinDamage
    {
        get
        {
            if (cabinDamage == null && vehicle != null)
            {
                cabinDamage = vehicle.GetComponentInParent<VehicleCabinDamage>()
                    ?? vehicle.GetComponentInChildren<VehicleCabinDamage>(true);
            }

            return cabinDamage;
        }

        set => cabinDamage = value;
    }

    /// <summary>Hitbox de contacto del monstruo (inyectable para pruebas).</summary>
    public MonsterHitbox Hitbox
    {
        get => hitbox != null ? hitbox : (hitbox = GetComponentInChildren<MonsterHitbox>(true));
        set => hitbox = value;
    }

    private ProvisionalInterested Interested => interested != null ? interested : (interested = GetComponent<ProvisionalInterested>());

    private MonsterController Monster => monsterController != null ? monsterController : (monsterController = GetComponent<MonsterController>());

    private void Start()
    {
        if (vehicle == null)
        {
            vehicle = FindFirstObjectByType<VehicleMovementController>();
        }

        ApplyProfile(LevelSession.MonsterProfile);
    }

    /// <summary>Aplica el perfil del nivel (el reducido no puede abollar ni destruir).</summary>
    public void ApplyProfile(MonsterProfile profile)
    {
        MonsterReactionConfig cfg = Config;
        if (cfg == null)
        {
            cfg = MonsterReactionConfig.CreateDefault();
        }

        cfg.ApplyProfile(profile);
        Config = cfg;
    }

    private void FixedUpdate()
    {
        Tick(Time.fixedDeltaTime);
    }

    /// <summary>
    /// Avanza el reloj de las Reacciones. Resuelve el vehículo y el puerto de Atención perezosamente (por
    /// si todavía no existen cuando arranca la escena), aplica la subida/bajada pasiva de Reacción, y
    /// conduce la máquina de 3 fases (<see cref="ReactionPhase.Idle"/>, <see cref="ReactionPhase.Active"/>,
    /// <see cref="ReactionPhase.Exiting"/>). Sin vehículo resuelto no hace nada: el monstruo sigue su
    /// ciclo de turnos normal de S5-02.
    /// </summary>
    public void Tick(float deltaTime)
    {
        if (deltaTime <= 0f || phase == ReactionPhase.Finished)
        {
            return;
        }

        if (vehicle == null)
        {
            vehicle = FindFirstObjectByType<VehicleMovementController>();
        }

        if (vehicle == null)
        {
            return;
        }

        IEnvironmentAttention attention = ResolveAttention();
        float areaRadius = attention != null ? attention.GetAttractionRadius(vehicle.gameObject) : 0f;
        bool insideArea = MonsterVehicleReactionBrain.IsInsideArea(Monster.CurrentPosition, vehicle.transform.position, areaRadius);

        switch (phase)
        {
            case ReactionPhase.Idle:
                TickIdle(insideArea);
                break;
            case ReactionPhase.Active:
                TickActive(deltaTime);
                break;
            case ReactionPhase.Exiting:
                TickExiting(areaRadius, deltaTime);
                break;
        }
    }

    private void TickIdle(bool insideArea)
    {
        // Sin esta puerta, una Reacción que termina con su Reacción hacia el vehículo todavía dentro de
        // su propio umbral (p. ej. Interacción: +10 planos puede dejarla en el mismo rango) se
        // re-disparía en el instante siguiente. Al terminar, el monstruo ya está, por construcción, fuera
        // del Área (es la condición de salida de Exiting): la siguiente Reacción solo puede activarse
        // cuando vuelva a entrar al Área por su cuenta.
        if (!insideArea)
        {
            return;
        }

        MonsterReactionLevel level = MonsterVehicleReactionBrain.SelectLevel(
            ReactionToVehicle, HasDentedCabin, Config);
        if (level == MonsterReactionLevel.None)
        {
            return;
        }

        BeginActive(level);
    }

    private void BeginActive(MonsterReactionLevel level)
    {
        activeLevel = level;
        phase = ReactionPhase.Active;
        phaseSecondsElapsed = 0f;
        impactDelivered = false;
        Monster.ExternalControl = true;

        Vector3 monsterPosition = Monster.CurrentPosition;
        Vector3 vehiclePosition = vehicle.transform.position;
        sideSign = MonsterVehicleReactionBrain.NearestSideSign(monsterPosition, vehiclePosition, vehicle.transform.right);
        axialSign = MonsterVehicleReactionBrain.NearestAxialSign(monsterPosition, vehiclePosition, vehicle.transform.forward);

        switch (level)
        {
            case MonsterReactionLevel.Interaction:
                // «Se ubicará... y se quedará completamente quieto»: posicionamiento instantáneo (GDD 16.6).
                // S5-10 sustituirá este Impacto por el Suffocating Effect; mientras tanto se reutiliza.
                if (CabinAudioController.Instance != null)
                {
                    CabinAudioController.Instance.PlayImpact();
                }

                activeTargetPoint = MonsterVehicleReactionBrain.SidePoint(vehiclePosition, vehicle.transform.right, sideSign, Config.sideStandoffMeters);
                activeTargetPoint.y = monsterPosition.y;
                SnapTo(activeTargetPoint);
                break;

            case MonsterReactionLevel.DentCabin:
                // «Se ubicará en la parte derecha del vehículo» (GDD 16.6): el lado no se elige, es el
                // derecho, porque la abolladura cae siempre en el mismo mamparo.
                sideSign = 1;
                activeTargetPoint = MonsterVehicleReactionBrain.SidePoint(vehiclePosition, vehicle.transform.right, sideSign, Config.sideStandoffMeters);
                activeTargetPoint.y = monsterPosition.y;
                Hitbox?.SetReduced(true);
                SnapTo(activeTargetPoint);
                break;

            case MonsterReactionLevel.DestroyVehicle:
                // «Se ubicará en la parte trasera o delantera» (GDD 16.6): el extremo que ya tenga a mano.
                activeTargetPoint = MonsterVehicleReactionBrain.AxialPoint(vehiclePosition, vehicle.transform.forward, axialSign, Config.axialStandoffMeters);
                activeTargetPoint.y = monsterPosition.y;
                SnapTo(activeTargetPoint);
                break;
        }
    }

    private void TickActive(float deltaTime)
    {
        phaseSecondsElapsed += deltaTime;
        MonsterConfig monsterConfig = Monster.Config;
        Vector3 vehiclePosition = vehicle.transform.position;

        switch (activeLevel)
        {
            case MonsterReactionLevel.Roaming:
                // El punto se recentra sobre la posición actual del vehículo en cada tick: si se mueve,
                // el monstruo lo sigue rondando en vez de quedarse orbitando un punto fijo.
                activeTargetPoint = MonsterVehicleReactionBrain.SidePoint(vehiclePosition, vehicle.transform.right, sideSign, Config.sideStandoffMeters);
                MoveTowards(activeTargetPoint, monsterConfig, deltaTime);
                break;

            case MonsterReactionLevel.Interaction:
                // Completamente quieto durante toda la fase: ni siquiera se re-centra con el vehículo.
                StopHorizontalVelocity();
                break;

            case MonsterReactionLevel.Following:
                activeTargetPoint = MonsterVehicleReactionBrain.BehindPoint(vehiclePosition, vehicle.transform.forward, Config.followDistanceMeters);
                MoveTowards(activeTargetPoint, monsterConfig, deltaTime);
                break;

            case MonsterReactionLevel.DentCabin:
                // Plantado a la derecha mientras golpea; el golpe cae una sola vez, a mitad de la fase.
                StopHorizontalVelocity();
                if (!impactDelivered && phaseSecondsElapsed >= Config.dentImpactSeconds)
                {
                    impactDelivered = true;
                    DentTheCabin();
                }

                break;

            case MonsterReactionLevel.DestroyVehicle:
                StopHorizontalVelocity();
                if (!impactDelivered && phaseSecondsElapsed >= Config.destroyImpactSeconds)
                {
                    impactDelivered = true;
                    if (DestroyTheVehicle())
                    {
                        return;
                    }
                }

                break;
        }

        float duration = MonsterVehicleReactionBrain.DurationSeconds(activeLevel, Config);
        if (phaseSecondsElapsed >= duration)
        {
            BeginExiting();
        }
    }

    /// <summary>
    /// El golpe de la Reacción 4: marca visible en el mamparo, sacudida física del interior y sonido
    /// (Escenarios 1, 6 y 7). El cómo lo resuelve <see cref="VehicleCabinDamage"/>; aquí solo se decide
    /// el cuándo. Sin cabina resuelta no pasa nada: el monstruo sigue su reacción y la termina igual.
    /// </summary>
    private void DentTheCabin()
    {
        VehicleCabinDamage damage = CabinDamage;
        if (damage != null)
        {
            damage.DentFromRight();
        }
    }

    /// <summary>
    /// El golpe de la Reacción 5: destrucción total del vehículo y derrota (Escenarios 3 y 5). Devuelve
    /// true si el vehículo quedó destruido, en cuyo caso la reacción pasa a <see cref="ReactionPhase.Finished"/>:
    /// no hay salida del Área ni Reacción que sumar porque el intento terminó.
    /// </summary>
    private bool DestroyTheVehicle()
    {
        VehicleCabinDamage damage = CabinDamage;
        if (damage == null || !damage.Crush())
        {
            return false;
        }

        StopHorizontalVelocity();
        phase = ReactionPhase.Finished;
        activeLevel = MonsterReactionLevel.DestroyVehicle;
        return true;
    }

    private void BeginExiting()
    {
        // El efecto de «Abollar cabina» terminó: la hitbox vuelve a su tamaño normal aunque el
        // monstruo aún esté saliendo del Área (GDD 16.6: «al terminar el efecto»).
        Hitbox?.SetReduced(false);

        Vector3 vehiclePosition = vehicle.transform.position;
        Vector3 away = Monster.CurrentPosition - vehiclePosition;
        away.y = 0f;
        exitDirection = away.sqrMagnitude >= MonsterVehicleReactionBrain.MinimumPlanarDistance
            ? away.normalized
            : vehicle.transform.right;

        phase = ReactionPhase.Exiting;
        phaseSecondsElapsed = 0f;
    }

    private void TickExiting(float areaRadius, float deltaTime)
    {
        phaseSecondsElapsed += deltaTime;

        MonsterConfig monsterConfig = Monster.Config;
        float exitSpeed = monsterConfig.TerminalSpeed * Config.exitSpeedMultiplier;
        Rigidbody body = Monster.Body;
        if (body != null)
        {
            body.linearVelocity = new Vector3(exitDirection.x * exitSpeed, 0f, exitDirection.z * exitSpeed);
        }

        bool outsideArea = !MonsterVehicleReactionBrain.IsInsideArea(Monster.CurrentPosition, vehicle.transform.position, areaRadius);
        if (outsideArea)
        {
            EndReaction();
        }
    }

    private void EndReaction()
    {
        int delta = MonsterVehicleReactionBrain.ReactionDelta(activeLevel, Config);
        if (delta != 0)
        {
            Interested.Configure(
                vehicle.gameObject,
                Mathf.Clamp(Interested.ReactionTo(vehicle.gameObject) + delta, 0, 200));
        }

        Monster.ExcludeFromNextDeterminedTurn(vehicle.gameObject);
        Hitbox?.SetReduced(false);

        StopHorizontalVelocity();
        Monster.ExternalControl = false;
        phase = ReactionPhase.Idle;
        activeLevel = MonsterReactionLevel.None;
        phaseSecondsElapsed = 0f;
    }

    private void MoveTowards(Vector3 target, MonsterConfig monsterConfig, float deltaTime)
    {
        Vector3 position = Monster.CurrentPosition;
        Vector3 toTarget = target - position;
        toTarget.y = 0f;
        float remaining = toTarget.magnitude;

        Rigidbody body = Monster.Body;
        if (body == null)
        {
            return;
        }

        if (remaining < MonsterVehicleReactionBrain.MinimumPlanarDistance)
        {
            StopHorizontalVelocity();
            return;
        }

        float currentSpeed = new Vector2(body.linearVelocity.x, body.linearVelocity.z).magnitude;
        float speed = MonsterController.SpeedTowards(currentSpeed, remaining, monsterConfig.Acceleration, monsterConfig.TerminalSpeed, deltaTime);
        Vector3 direction = toTarget / remaining;
        body.linearVelocity = new Vector3(direction.x * speed, 0f, direction.z * speed);
    }

    private void SnapTo(Vector3 point)
    {
        Rigidbody body = Monster.Body;
        if (body != null)
        {
            body.position = point;
            body.linearVelocity = Vector3.zero;
        }

        transform.position = point;
    }

    private void StopHorizontalVelocity()
    {
        Rigidbody body = Monster.Body;
        if (body == null)
        {
            return;
        }

        Vector3 velocity = body.linearVelocity;
        velocity.x = 0f;
        velocity.z = 0f;
        body.linearVelocity = velocity;
    }


    /// <summary>
    /// Puerto de Atención del entorno ya resuelto por <see cref="SensorEffectsManager"/>: el mismo que
    /// usan los sensores, sin duplicar su lógica de resolución ni tocar <see cref="AttractionRegistry"/>.
    /// </summary>
    private IEnvironmentAttention ResolveAttention()
    {
        if (sensorEffectsManager == null)
        {
            sensorEffectsManager = FindFirstObjectByType<SensorEffectsManager>();
        }

        if (sensorEffectsManager == null)
        {
            return null;
        }

        if (sensorEffectsManager.Attention == null)
        {
            sensorEffectsManager.ResolveDependencies();
        }

        return sensorEffectsManager.Attention;
    }
}
