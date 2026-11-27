using System;
using UnityEngine;

/// <summary>
/// La Roca (S4-07, GDD 16.7): objeto único del nivel 2, estático, reactivo y con Atracción propia.
/// <list type="bullet">
/// <item>Es un obstáculo infranqueable (<see cref="TerrainObstacle"/>, S4-05): el vehículo choca y el Sensor
/// Frente la marca con X.</item>
/// <item>Es un objeto Reactivo: fijo, no se desplaza aunque el vehículo choque con ella (su
/// <see cref="TerrainObstacle"/> vuelve cinemático cualquier Rigidbody) y el monstruo no tiene collider.</item>
/// <item>Tiene su propia Atracción (<see cref="AttractionBody"/>, configurada en
/// <c>StreamingAssets/Config/Attraction/LaRoca.json</c>, S5-05): máximo base 24 y Área circular de 120 m;
/// cada turno de 9–13 s su máximo sube o baja 10 al azar (recortado a 1–100) y, al cambiar, genera un
/// 300 % más rápido hasta alcanzarlo. Respeta las reglas globales del contrato (S5-01): autorregulación
/// 1 u/2 s y drenaje hasta 1 con un Interesado dentro.</item>
/// <item>Sabe cuándo el vehículo está dentro de su Área (<see cref="VehicleEnteredArea"/>,
/// <see cref="VehicleExitedArea"/>), para que el monstruo de S5 la use como señuelo.</item>
/// <item>Acciones sobre el monstruo (S5-06, GDD 16.7), al terminar cada turno y como mucho una por turno
/// (regla en <see cref="LaRocaActionsConfig"/>): Acción 1 «Soltar frutos» (+120 de Reacción, expulsión del
/// Área y exclusión como objetivo del siguiente turno del monstruo) o Acción 2 «Destrucción de frutos» (la
/// roca se desactiva por el resto de la partida y el monstruo ejecuta una Acción determinada inmediata).
/// Ninguna daña al vehículo ni a la cabina, y no cambian las reglas de las Reacciones del monstruo.</item>
/// <item>Mientras el monstruo está dentro de su Área, su Reacción hacia la roca sube con la misma regla que
/// hacia el vehículo (<see cref="MonsterReactionConfig.passiveRisePerSecond"/>); fuera, decae según el
/// contrato de S5-01.</item>
/// </list>
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(AttractionBody), typeof(TerrainObstacle))]
public class LaRoca : MonoBehaviour
{
    private AttractionBody attraction;
    private Transform vehicle;

    /// <summary>True mientras el vehículo está dentro del Área de Atracción de la roca.</summary>
    public bool IsVehicleInArea { get; private set; }

    /// <summary>El vehículo entra en el Área de Atracción de la roca.</summary>
    public event Action<LaRoca> VehicleEnteredArea;

    /// <summary>El vehículo sale del Área de Atracción de la roca.</summary>
    public event Action<LaRoca> VehicleExitedArea;

    public AttractionBody Attraction => attraction != null ? attraction : (attraction = GetComponent<AttractionBody>());

    private LaRocaActionsConfig actionsConfig;
    private float? monsterReactionRisePerSecond;

    /// <summary>Parámetros de las acciones. Se cargan de <c>LaRocaAcciones.json</c> si nadie los inyecta.</summary>
    public LaRocaActionsConfig ActionsConfig
    {
        get => actionsConfig ??= LaRocaActionsConfigLoader.LoadConfig();
        set => actionsConfig = value?.Sanitized();
    }

    /// <summary>
    /// Subida (u/s) de la Reacción del monstruo hacia la roca mientras está dentro de su Área: la misma que
    /// hacia el vehículo (<c>MonstruoAcciones.json</c>), salvo que las pruebas fijen otra.
    /// </summary>
    public float MonsterReactionRisePerSecond
    {
        get => monsterReactionRisePerSecond ??= MonsterReactionConfigLoader.LoadConfig().passiveRisePerSecond;
        set => monsterReactionRisePerSecond = Mathf.Max(0f, value);
    }

    /// <summary>Fuente de aleatoriedad (0–1) de la Acción 2. Por defecto, <see cref="UnityEngine.Random.value"/>.</summary>
    public Func<float> Random01 { get; set; } = () => UnityEngine.Random.value;

    /// <summary>True tras la Acción 2: la roca quedó desactivada por el resto de la partida.</summary>
    public bool IsDestroyed { get; private set; }

    /// <summary>Última acción ejecutada al terminar un turno.</summary>
    public LaRocaAction LastAction { get; private set; }

    /// <summary>Acción 1 «Soltar frutos» ejecutada sobre el monstruo indicado.</summary>
    public event Action<LaRoca, MonsterController> FruitsDropped;

    /// <summary>Acción 2 «Destrucción de frutos»: la roca se desactiva (enganche para su sonido, S5-10).</summary>
    public event Action<LaRoca> Destroyed;

    /// <summary>Se invoca al terminar cada turno de la roca (S5-05); S5-06 engancha aquí sus acciones.</summary>
    public event Action<LaRoca> TurnCompleted;

    private void OnEnable()
    {
        if (Attraction != null)
        {
            Attraction.TurnCompleted += HandleTurnCompleted;
        }
    }

    private void OnDisable()
    {
        if (Attraction != null)
        {
            Attraction.TurnCompleted -= HandleTurnCompleted;
        }
    }

    private void HandleTurnCompleted(AttractionBody body)
    {
        TurnCompleted?.Invoke(this);
        EvaluateTurn();
    }

    /// <summary>
    /// Decide y ejecuta la acción de fin de turno sobre el primer monstruo que esté dentro del Área
    /// (<see cref="LaRocaActionRules.Choose"/>). Devuelve la acción ejecutada.
    /// </summary>
    public LaRocaAction EvaluateTurn()
    {
        LastAction = LaRocaAction.None;
        if (IsDestroyed || Attraction == null)
        {
            return LastAction;
        }

        foreach (InterestedBody interested in InterestedRegistry.All)
        {
            MonsterController monster = MonsterOf(interested);
            if (monster == null || !Attraction.IsInsideArea(monster.CurrentPosition))
            {
                continue;
            }

            float reaction = interested.GetReaction(Attraction);
            LaRocaAction action = LaRocaActionRules.Choose(true, reaction, Random01(), ActionsConfig);
            if (action == LaRocaAction.DropFruits)
            {
                DropFruits(monster, interested);
            }
            else if (action == LaRocaAction.DestroyFruits)
            {
                DestroyFruits(monster);
            }

            LastAction = action;
            return action;
        }

        return LastAction;
    }

    /// <summary>
    /// Acción 1 «Soltar frutos»: +<see cref="LaRocaActionsConfig.action1ReactionBonus"/> de Reacción del
    /// monstruo hacia la roca, expulsión inmediata fuera del Área y exclusión de la roca como objetivo del
    /// siguiente turno del monstruo. La roca sigue activa.
    /// </summary>
    public void DropFruits(MonsterController monster, InterestedBody interested)
    {
        if (monster == null || IsDestroyed)
        {
            return;
        }

        LaRocaActionsConfig config = ActionsConfig;
        if (interested != null)
        {
            interested.AddReaction(Attraction, config.action1ReactionBonus);
        }

        Vector3 exit = LaRocaActionRules.ExpulsionPoint(
            Attraction.Position, monster.CurrentPosition, Attraction.CurrentRadius, config.expulsionMarginMeters,
            monster.MapBounds, monster.Config.edgeMarginMeters);
        monster.ExpelTo(exit);

        if (config.excludeFromNextMonsterTurn)
        {
            monster.ExcludeFromNextDeterminedTurn(gameObject);
        }

        FruitsDropped?.Invoke(this, monster);
    }

    /// <summary>
    /// Acción 2 «Destrucción de frutos»: la roca se desactiva por el resto de la partida (sin Atracción, sin
    /// collider, sin silueta) y el monstruo ejecuta de inmediato una única Acción determinada.
    /// </summary>
    public void DestroyFruits(MonsterController monster)
    {
        if (IsDestroyed)
        {
            return;
        }

        IsDestroyed = true;
        Destroyed?.Invoke(this);

        // Primero se apaga: así la roca ya no figura entre los objetivos de la Acción determinada forzada.
        gameObject.SetActive(false);

        if (monster != null)
        {
            monster.ForceDeterminedActionNow();
        }
    }

    /// <summary>
    /// Sube la Reacción hacia la roca de cada monstruo que está dentro de su Área, con la misma regla que
    /// hacia el vehículo. Fuera del Área la baja el propio <see cref="InterestedBody"/> (S5-01).
    /// </summary>
    public void TickMonsterReaction(float deltaTime)
    {
        if (deltaTime <= 0f || IsDestroyed || Attraction == null)
        {
            return;
        }

        float rise = MonsterReactionRisePerSecond * deltaTime;
        foreach (InterestedBody interested in InterestedRegistry.All)
        {
            MonsterController monster = MonsterOf(interested);
            if (monster != null && Attraction.IsInsideArea(monster.CurrentPosition))
            {
                interested.AddReaction(Attraction, rise);
            }
        }
    }

    private static MonsterController MonsterOf(InterestedBody interested)
    {
        return interested != null && interested.isActiveAndEnabled ? interested.GetComponent<MonsterController>() : null;
    }

    private void Start()
    {
        VehicleMovementController movement = FindFirstObjectByType<VehicleMovementController>();
        vehicle = movement != null ? movement.transform : null;
    }

    private void FixedUpdate()
    {
        if (vehicle != null)
        {
            EvaluateVehicle(vehicle.position);
        }

        TickMonsterReaction(Time.fixedDeltaTime);
    }

    /// <summary>
    /// Actualiza si el vehículo en <paramref name="vehiclePosition"/> está dentro del Área y emite los
    /// eventos de entrada y salida. Devuelve true si está dentro.
    /// </summary>
    public bool EvaluateVehicle(Vector3 vehiclePosition)
    {
        bool inside = Attraction != null && Attraction.IsInsideArea(vehiclePosition);
        if (inside != IsVehicleInArea)
        {
            IsVehicleInArea = inside;
            if (inside)
            {
                VehicleEnteredArea?.Invoke(this);
            }
            else
            {
                VehicleExitedArea?.Invoke(this);
            }
        }

        return inside;
    }
}
