using System;
using UnityEngine;

/// <summary>
/// Raíz de un nivel instalado (S4-06): misión, punto de inicio, metas y si el nivel admite amenazas.
/// El flujo entre niveles (S4-08) escucha <see cref="GoalReached"/> para dar la victoria.
/// </summary>
/// <summary>Perfil de agresividad del monstruo del nivel (S5-04, GDD 17.1/17.2).</summary>
public enum MonsterProfile
{
    /// <summary>Sin monstruo.</summary>
    None,

    /// <summary>Monstruo del tutorial: reacciones 1–3 y «Soltar frutos»; sin Abollar/Destruir.</summary>
    Reduced,

    /// <summary>Monstruo completo del nivel 2.</summary>
    Full
}

[DisallowMultipleComponent]
public class LevelDefinition : MonoBehaviour
{
    [Tooltip("Número de misión (1 = tutorial).")]
    [SerializeField] private int missionNumber = 1;

    [Tooltip("Nombre visible del nivel.")]
    [SerializeField] private string displayName = "Misión 1 — Tutorial";

    [Tooltip("False en el tutorial: cero enemigos y cero objetos reactivos.")]
    [SerializeField] private bool hasThreats;

    [Tooltip("Perfil del monstruo del nivel.")]
    [SerializeField] private MonsterProfile monster = MonsterProfile.Full;

    [Tooltip("Prefab del monstruo que se instancia al cargar el nivel.")]
    [SerializeField] private GameObject monsterPrefab;

    [Tooltip("Posición local del monstruo dentro del nivel.")]
    [SerializeField] private Vector3 monsterSpawnLocal = new Vector3(0f, 0f, -30f);

    [Tooltip("Loop de ambiente propio del nivel. Vacío: suena el ambiente base del AudioManager.")]
    [SerializeField] private AudioClip ambientLoop;

    [Tooltip("Pose de inicio del vehículo (posición sobre el suelo y orientación).")]
    [SerializeField] private Transform startPoint;

    [Tooltip("Metas del nivel: cualquiera completa la misión.")]
    [SerializeField] private LevelGoal[] goals = Array.Empty<LevelGoal>();

    private bool completed;

    /// <summary>Se invoca una sola vez cuando el vehículo alcanza cualquier meta.</summary>
    public event Action<LevelDefinition, LevelGoal> GoalReached;

    public int MissionNumber => missionNumber;

    public string DisplayName => displayName;

    /// <summary>True si el nivel admite enemigos u objetos reactivos.</summary>
    public bool HasThreats => hasThreats;

    /// <summary>Perfil del monstruo del nivel.</summary>
    public MonsterProfile Monster => monster;

    /// <summary>Prefab del monstruo del nivel, o null si el nivel no lo trae.</summary>
    public GameObject MonsterPrefab => monsterPrefab;

    /// <summary>Posición local de aparición del monstruo.</summary>
    public Vector3 MonsterSpawnLocal => monsterSpawnLocal;

    /// <summary>Loop de ambiente propio del nivel, o null si usa el ambiente base del AudioManager.</summary>
    public AudioClip AmbientLoop => ambientLoop;

    /// <summary>Fija el loop de ambiente del nivel (lo usa el constructor del prefab).</summary>
    public void SetAmbientLoop(AudioClip clip)
    {
        ambientLoop = clip;
    }

    /// <summary>Posición mundial de aparición del monstruo.</summary>
    public Vector3 MonsterSpawnWorld => transform.TransformPoint(monsterSpawnLocal);

    public Transform StartPoint => startPoint;

    public LevelGoal[] Goals => goals;

    /// <summary>True cuando ya se alcanzó una meta.</summary>
    public bool IsCompleted => completed;

    /// <summary>Configura la definición (lo usa el constructor del prefab).</summary>
    public void Configure(
        int mission,
        string levelName,
        bool threats,
        Transform start,
        LevelGoal[] levelGoals,
        MonsterProfile monsterProfile = MonsterProfile.Full,
        GameObject monsterPrefab = null,
        Vector3 monsterSpawnLocal = default)
    {
        missionNumber = mission;
        displayName = levelName;
        hasThreats = threats;
        startPoint = start;
        goals = levelGoals ?? Array.Empty<LevelGoal>();
        monster = monsterProfile;
        this.monsterPrefab = monsterPrefab;
        this.monsterSpawnLocal = monsterSpawnLocal;
    }

    /// <summary>Coloca <paramref name="vehicle"/> en el punto de inicio, detenido y apoyado en el suelo.</summary>
    public void PlaceAtStart(Transform vehicle)
    {
        if (vehicle == null || startPoint == null)
        {
            return;
        }

        Rigidbody body = vehicle.GetComponent<Rigidbody>();
        if (body != null)
        {
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            body.position = startPoint.position;
            body.rotation = startPoint.rotation;
        }

        vehicle.SetPositionAndRotation(startPoint.position, startPoint.rotation);
        Physics.SyncTransforms();

        // Ajuste de aparición: si el punto de inicio queda por encima del suelo, baja el vehículo hasta
        // apoyar la base del chasis a 2 cm del terreno. Evita que un startPoint alto provoque una caída
        // inmediata al primer FixedUpdate. No sube el vehículo: solo lo acerca al suelo.
        const float groundSkin = 0.02f;
        if (TerrainGround.TryGetGroundHeight(
                vehicle, 0f, 0f, ~0, TerrainRules.CreateDefault(), out float groundY))
        {
            BoxCollider box = vehicle.GetComponent<BoxCollider>();
            float bottomOffset = box != null ? box.center.y - box.size.y * 0.5f : 0f;
            float targetY = groundY + bottomOffset + groundSkin;
            if (targetY < vehicle.position.y - 0.01f)
            {
                vehicle.position += Vector3.down * (vehicle.position.y - targetY);
                if (body != null)
                {
                    body.position = vehicle.position;
                }

                Physics.SyncTransforms();
            }
        }
    }

    /// <summary>True si <paramref name="worldPoint"/> está dentro de alguna meta.</summary>
    public bool IsInsideAnyGoal(Vector3 worldPoint)
    {
        foreach (LevelGoal goal in goals)
        {
            if (goal != null && goal.Contains(worldPoint))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// True si el punto está dentro del radio de llegada de alguna meta: la regla con la que se gana el
    /// nivel (GDD 17.3, ~20 m en horizontal). A diferencia de <see cref="IsInsideAnyGoal"/>, que exige
    /// estar dentro del volumen del faro, cuenta la distancia. Sin estado: no completa el nivel.
    /// </summary>
    public bool IsWithinVictoryRadius(Vector3 worldPoint)
    {
        foreach (LevelGoal goal in goals)
        {
            if (goal != null && goal.IsReachedBy(worldPoint))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Comprobación de llegada por radio (GDD 17.3): si <paramref name="vehiclePosition"/> está a menos de
    /// <see cref="LevelGoal.VictoryRadius"/> en horizontal de cualquier meta, el nivel queda completado.
    /// Devuelve true solo la primera vez; después, el nivel ya está completado.
    /// </summary>
    public bool CheckGoalReached(Vector3 vehiclePosition)
    {
        if (completed)
        {
            return false;
        }

        foreach (LevelGoal goal in goals)
        {
            if (goal != null && goal.IsReachedBy(vehiclePosition))
            {
                return NotifyGoalReached(goal);
            }
        }

        return false;
    }

    /// <summary>Registra que el vehículo llegó a <paramref name="goal"/>. Devuelve true la primera vez.</summary>
    public bool NotifyGoalReached(LevelGoal goal)
    {
        if (completed)
        {
            return false;
        }

        completed = true;
        Debug.Log($"[Level] {displayName}: meta alcanzada ({(goal != null ? goal.name : "?")}).");
        GoalReached?.Invoke(this, goal);
        return true;
    }
}
