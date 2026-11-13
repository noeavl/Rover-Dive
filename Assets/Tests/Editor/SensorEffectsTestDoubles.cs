// Assets/Tests/Editor/SensorEffectsTestDoubles.cs
using System.Collections.Generic;
using UnityEngine;

/// <summary>Doble de prueba del puerto de energía: registra lo solicitado y descuenta con piso 0.</summary>
public sealed class FakeEnergySource : IVehicleEnergySource
{
    public float CurrentEnergy { get; set; } = 1000f;

    public float CurrentConsumptionRatio { get; set; } = 3f;

    public float TotalRequested { get; private set; }

    public int ConsumeCalls { get; private set; }

    public float ConsumeEnergy(float amount)
    {
        if (!(amount > 0f))
        {
            return 0f;
        }

        ConsumeCalls++;
        TotalRequested += amount;
        float consumed = Mathf.Min(amount, CurrentEnergy);
        CurrentEnergy -= consumed;
        return consumed;
    }
}

/// <summary>Doble de prueba del puerto de atención: registra cada llamada recibida.</summary>
public sealed class FakeAttention : IEnvironmentAttention
{
    public readonly List<float> AttractionIncreases = new List<float>();
    public readonly List<(float percentage, float duration)> AreaModifications = new List<(float, float)>();

    public GameObject LastSource { get; private set; }

    public int IncreaseAttraction(GameObject source, float percentage)
    {
        LastSource = source;
        AttractionIncreases.Add(percentage);
        return Mathf.RoundToInt(percentage);
    }

    public void ModifyAttractionArea(GameObject source, float percentage, float duration)
    {
        LastSource = source;
        AreaModifications.Add((percentage, duration));
    }
}

/// <summary>Doble de prueba del puerto de reacción: registra cada llamada recibida.</summary>
public sealed class FakeReaction : IEnemyReaction
{
    public readonly List<float> ReactionIncreases = new List<float>();

    public GameObject LastSource { get; private set; }

    public void IncreaseReaction(GameObject source, float percentage)
    {
        LastSource = source;
        ReactionIncreases.Add(percentage);
    }
}

/// <summary>Simula el sistema definitivo de atención de S4 (implementa el puerto en un MonoBehaviour).</summary>
public class DefinitiveAttentionStub : MonoBehaviour, IEnvironmentAttention
{
    public int IncreaseAttraction(GameObject source, float percentage)
    {
        return 0;
    }

    public void ModifyAttractionArea(GameObject source, float percentage, float duration)
    {
    }
}

/// <summary>Simula el sistema definitivo de reacción de S5 (implementa el puerto en un MonoBehaviour).</summary>
public class DefinitiveReactionStub : MonoBehaviour, IEnemyReaction
{
    public void IncreaseReaction(GameObject source, float percentage)
    {
    }
}
