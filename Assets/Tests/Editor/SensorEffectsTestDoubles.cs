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

    /// <summary>Radio del Área que este doble informa a quien lo consulte.</summary>
    public float AttractionRadius { get; set; } = 20f;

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

    public float GetAttractionRadius(GameObject source)
    {
        return AttractionRadius;
    }
}

/// <summary>Doble de prueba del puerto de reacción: registra cada llamada recibida.</summary>
public sealed class FakeReaction : IEnemyReaction
{
    public readonly List<float> ReactionIncreases = new List<float>();
    public readonly List<float> AreaRadii = new List<float>();

    public GameObject LastSource { get; private set; }

    /// <summary>Puntos que este doble devuelve como aplicados en cada llamada.</summary>
    public int PointsToApply { get; set; }

    public int IncreaseReaction(GameObject source, float percentage, float attractionAreaRadius)
    {
        LastSource = source;
        ReactionIncreases.Add(percentage);
        AreaRadii.Add(attractionAreaRadius);
        return PointsToApply;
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

    public float GetAttractionRadius(GameObject source)
    {
        return 0f;
    }
}

/// <summary>Simula el sistema definitivo de reacción de S5 (implementa el puerto en un MonoBehaviour).</summary>
public class DefinitiveReactionStub : MonoBehaviour, IEnemyReaction
{
    public int IncreaseReaction(GameObject source, float percentage, float attractionAreaRadius)
    {
        return 0;
    }
}
