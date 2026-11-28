using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// «Interesado» provisional (S3-07): cualquier elemento del mundo que puede acumular Reacción
/// hacia un objeto con atracción. Desde S5-04 lleva un contador <b>por emisor</b> (GDD 16.4):
/// cada objeto con Atracción tiene su propia Reacción de 0 a 200. Los métodos legados
/// (<see cref="Configure(int)"/>, <see cref="ApplyReactionPercentage(float)"/>) siguen
/// operando sobre el emisor primario para no romper S3.
/// <see cref="ProvisionalEnemyReaction"/> los busca en la escena al aplicar cada escaneo.
/// </summary>
[DisallowMultipleComponent]
public class ProvisionalInterested : MonoBehaviour
{
    [Tooltip("Reacción acumulada de este Interesado hacia el emisor primario (legado).")]
    [SerializeField] private int currentReaction = 50;

    private readonly Dictionary<GameObject, float> reactions = new Dictionary<GameObject, float>();
    private readonly HashSet<GameObject> attending = new HashSet<GameObject>();
    private GameObject primaryEmitter;

    /// <summary>Reacción acumulada hacia el emisor primario (legado).</summary>
    public int CurrentReaction => primaryEmitter != null ? ReactionTo(primaryEmitter) : currentReaction;

    /// <summary>Veces que este Interesado recibió un incremento de Reacción.</summary>
    public int ReactionIncreaseCount { get; private set; }

    /// <summary>Reacción actual (0–200) hacia <paramref name="emitter"/>.</summary>
    public int ReactionTo(GameObject emitter)
    {
        return emitter != null && reactions.TryGetValue(emitter, out float value)
            ? Mathf.RoundToInt(Mathf.Clamp(value, 0f, 200f))
            : 0;
    }

    /// <summary>Fija la Reacción (0–200) hacia <paramref name="emitter"/>.</summary>
    public void Configure(GameObject emitter, int reaction)
    {
        if (emitter == null)
        {
            return;
        }

        reactions[emitter] = Mathf.Clamp(reaction, 0, 200);
        primaryEmitter = emitter;
    }

    /// <summary>Fija la Reacción del emisor primario (legado).</summary>
    public void Configure(int reaction)
    {
        int clamped = Mathf.Clamp(reaction, 0, 200);
        currentReaction = clamped;
        if (primaryEmitter != null)
        {
            reactions[primaryEmitter] = clamped;
        }
    }

    /// <summary>
    /// Aplica el porcentaje indicado sobre la Reacción actual hacia <paramref name="emitter"/>,
    /// redondeado con <see cref="Mathf.RoundToInt"/>, y devuelve los puntos sumados (0 si el
    /// redondeo da 0).
    /// </summary>
    public int ApplyReactionPercentage(GameObject emitter, float percentage)
    {
        if (emitter == null || percentage <= 0f)
        {
            return 0;
        }

        float current = primaryEmitter == null ? currentReaction : ValueOf(emitter);
        int increase = Mathf.RoundToInt(current * percentage / 100f);
        if (increase <= 0)
        {
            return 0;
        }

        reactions[emitter] = Mathf.Clamp(current + increase, 0f, 200f);
        if (primaryEmitter == null)
        {
            currentReaction = Mathf.Clamp(currentReaction + increase, 0, 200);
        }

        ReactionIncreaseCount++;
        return increase;
    }

    /// <summary>Aplica el porcentaje sobre el emisor primario (legado).</summary>
    public int ApplyReactionPercentage(float percentage)
    {
        if (primaryEmitter != null)
        {
            return ApplyReactionPercentage(primaryEmitter, percentage);
        }

        if (percentage <= 0f)
        {
            return 0;
        }

        int increase = Mathf.RoundToInt(currentReaction * percentage / 100f);
        if (increase <= 0)
        {
            return 0;
        }

        currentReaction = Mathf.Clamp(currentReaction + increase, 0, 200);
        ReactionIncreaseCount++;
        return increase;
    }

    /// <summary>
    /// Avanza un acumulador en punto flotante de la Reacción hacia <paramref name="emitter"/>:
    /// sube <paramref name="risePerSecond"/> dentro del Área y baja
    /// <paramref name="decayPerSecond"/> fuera, sin salir de 0–200.
    /// </summary>
    public float AdvancePassive(
        GameObject emitter,
        bool insideArea,
        float risePerSecond,
        float decayPerSecond,
        float deltaTime)
    {
        if (emitter == null || deltaTime <= 0f)
        {
            return ReactionTo(emitter);
        }

        float current = ValueOf(emitter);
        float rate = insideArea ? Mathf.Max(0f, risePerSecond) : -Mathf.Max(0f, decayPerSecond);
        float next = Mathf.Clamp(current + rate * deltaTime, 0f, 200f);
        reactions[emitter] = next;
        return next;
    }

    /// <summary>True si este Interesado está atendiendo el Área de <paramref name="emitter"/>.</summary>
    public bool IsAttending(GameObject emitter)
    {
        return emitter != null && attending.Contains(emitter);
    }

    /// <summary>Marca o desmarca el Área de <paramref name="emitter"/> como atendida.</summary>
    public void SetAttending(GameObject emitter, bool attending)
    {
        if (emitter == null)
        {
            return;
        }

        if (attending)
        {
            this.attending.Add(emitter);
        }
        else
        {
            this.attending.Remove(emitter);
        }
    }

    private float ValueOf(GameObject emitter)
    {
        return reactions.TryGetValue(emitter, out float value) ? value : 0f;
    }
}