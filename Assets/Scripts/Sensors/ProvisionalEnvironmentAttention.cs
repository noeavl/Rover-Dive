using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Implementación provisional de <see cref="IEnvironmentAttention"/> para S3-02.
/// No aplica las reglas definitivas del Sistema de Atracción (rango 1–100, autorregulación,
/// drenaje por Interesados: S4); solo acumula lo que los sensores suman para que el equipo
/// pueda verificarlo, y lleva el tiempo restante de cada modificación del Área de Atracción.
/// </summary>
public class ProvisionalEnvironmentAttention : MonoBehaviour, IEnvironmentAttention
{
    private readonly List<AreaModifier> activeAreaModifiers = new List<AreaModifier>();

    /// <summary>Suma de los incrementos de Atracción recibidos (puntos porcentuales).</summary>
    public float TotalAttractionAdded { get; private set; }

    /// <summary>Cantidad de incrementos de Atracción recibidos.</summary>
    public int AttractionIncreaseCount { get; private set; }

    /// <summary>Suma de las modificaciones de Área recibidas (puntos porcentuales).</summary>
    public float TotalAreaAdded { get; private set; }

    /// <summary>Cantidad de modificaciones de Área recibidas.</summary>
    public int AreaModificationCount { get; private set; }

    /// <summary>Cantidad de modificaciones de Área todavía vigentes.</summary>
    public int ActiveAreaModifierCount => activeAreaModifiers.Count;

    /// <summary>Suma de las modificaciones de Área vigentes (puntos porcentuales).</summary>
    public float ActiveAreaModifierPercentage
    {
        get
        {
            float total = 0f;
            for (int i = 0; i < activeAreaModifiers.Count; i++)
            {
                total += activeAreaModifiers[i].Percentage;
            }

            return total;
        }
    }

    /// <summary>Último objeto que recibió atención (el vehículo).</summary>
    public GameObject LastSource { get; private set; }

    /// <inheritdoc/>
    public void IncreaseAttraction(GameObject source, float percentage)
    {
        if (percentage <= 0f)
        {
            return;
        }

        LastSource = source;
        TotalAttractionAdded += percentage;
        AttractionIncreaseCount++;
    }

    /// <inheritdoc/>
    public void ModifyAttractionArea(GameObject source, float percentage, float duration)
    {
        if (percentage <= 0f)
        {
            return;
        }

        LastSource = source;
        TotalAreaAdded += percentage;
        AreaModificationCount++;

        if (duration > 0f)
        {
            activeAreaModifiers.Add(new AreaModifier(percentage, duration));
        }
    }

    /// <summary>Avanza el tiempo de las modificaciones de Área y retira las que expiran.</summary>
    public void Tick(float deltaTime)
    {
        if (deltaTime <= 0f)
        {
            return;
        }

        for (int i = activeAreaModifiers.Count - 1; i >= 0; i--)
        {
            AreaModifier modifier = activeAreaModifiers[i];
            modifier.Remaining -= deltaTime;
            if (modifier.Remaining <= 0f)
            {
                activeAreaModifiers.RemoveAt(i);
            }
        }
    }

    private void Update()
    {
        Tick(Time.deltaTime);
    }

    private sealed class AreaModifier
    {
        public AreaModifier(float percentage, float remaining)
        {
            Percentage = percentage;
            Remaining = remaining;
        }

        public float Percentage { get; }

        public float Remaining { get; set; }
    }
}
