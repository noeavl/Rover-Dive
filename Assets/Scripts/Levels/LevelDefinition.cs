using System;
using UnityEngine;

/// <summary>
/// Raíz de un nivel instalado (S4-06): misión, punto de inicio, metas y si el nivel admite amenazas.
/// El flujo entre niveles (S4-08) escucha <see cref="GoalReached"/> para dar la victoria.
/// </summary>
[DisallowMultipleComponent]
public class LevelDefinition : MonoBehaviour
{
    [Tooltip("Número de misión (1 = tutorial).")]
    [SerializeField] private int missionNumber = 1;

    [Tooltip("Nombre visible del nivel.")]
    [SerializeField] private string displayName = "Misión 1 — Tutorial";

    [Tooltip("False en el tutorial: cero enemigos y cero objetos reactivos.")]
    [SerializeField] private bool hasThreats;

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

    public Transform StartPoint => startPoint;

    public LevelGoal[] Goals => goals;

    /// <summary>True cuando ya se alcanzó una meta.</summary>
    public bool IsCompleted => completed;

    /// <summary>Configura la definición (lo usa el constructor del prefab).</summary>
    public void Configure(int mission, string levelName, bool threats, Transform start, LevelGoal[] levelGoals)
    {
        missionNumber = mission;
        displayName = levelName;
        hasThreats = threats;
        startPoint = start;
        goals = levelGoals ?? Array.Empty<LevelGoal>();
    }

    /// <summary>Coloca <paramref name="vehicle"/> en el punto de inicio, detenido.</summary>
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
