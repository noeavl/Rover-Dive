using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Implementación provisional de <see cref="IEnvironmentAttention"/> para S3-02/S3-05.
/// No aplica las reglas definitivas del Sistema de Atracción (rango 1–100, autorregulación,
/// drenaje por Interesados: S4); solo modela la cantidad actual y el máximo propio para poder
/// verificar la regla del incremento (porcentaje de la cantidad actual, redondeado), acumula lo
/// que los sensores suman y lleva el tiempo restante de cada modificación del Área de Atracción.
/// </summary>
public class ProvisionalEnvironmentAttention : MonoBehaviour, IEnvironmentAttention
{
    private readonly List<AreaModifier> activeAreaModifiers = new List<AreaModifier>();

    [SerializeField] private int currentAttractionAmount = 100;
    [SerializeField] private int maxAttractionAmount = 100;

    [Tooltip("Radio normal (m) del Área de Atracción, sin modificaciones activas.")]
    [SerializeField] private float baseAttractionRadius = 20f;

    /// <summary>Radio normal (m) del Área de Atracción, sin modificaciones activas.</summary>
    public float BaseAttractionRadius => baseAttractionRadius;

    /// <summary>
    /// Radio vigente (m) del Área: el radio normal escalado por las modificaciones activas
    /// (+80 % ⇒ ×1.8). Vuelve solo al radio normal cuando expiran, sin restaurar nada a mano.
    /// </summary>
    public float CurrentAttractionRadius => baseAttractionRadius * (1f + ActiveAreaModifierPercentage / 100f);

    /// <summary>Cantidad de Atracción actual del objeto (puede superar el máximo propio).</summary>
    public int CurrentAttractionAmount => currentAttractionAmount;

    /// <summary>Máximo propio de Atracción del objeto; <see cref="IncreaseAttraction"/> no lo modifica.</summary>
    public int MaxAttractionAmount => maxAttractionAmount;

    /// <summary>Suma de los incrementos de Atracción aplicados (puntos).</summary>
    public int TotalAttractionAmountAdded { get; private set; }

    /// <summary>Suma de los incrementos de Atracción recibidos (puntos porcentuales, S3-02).</summary>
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

    /// <summary>
    /// Ajusta la cantidad actual y el máximo propio para las pruebas y la verificación
    /// provisional. No aplica las reglas definitivas de S4.
    /// </summary>
    public void Configure(int currentAttraction, int maxAttraction)
    {
        currentAttractionAmount = Mathf.Max(0, currentAttraction);
        maxAttractionAmount = Mathf.Max(0, maxAttraction);
    }

    /// <summary>
    /// Igual que <see cref="Configure(int, int)"/> y además fija el radio normal del Área de
    /// Atracción (S3-07).
    /// </summary>
    public void Configure(int currentAttraction, int maxAttraction, float baseRadius)
    {
        Configure(currentAttraction, maxAttraction);
        baseAttractionRadius = Mathf.Max(0f, baseRadius);
    }

    /// <inheritdoc/>
    public float GetAttractionRadius(GameObject source)
    {
        return CurrentAttractionRadius;
    }

    /// <inheritdoc/>
    public int IncreaseAttraction(GameObject source, float percentage)
    {
        if (percentage <= 0f)
        {
            return 0;
        }

        int increase = Mathf.RoundToInt(currentAttractionAmount * percentage / 100f);
        currentAttractionAmount += increase;   // sin recortar al máximo
        TotalAttractionAmountAdded += increase;

        LastSource = source;
        TotalAttractionAdded += percentage;    // se conserva el acumulado de porcentajes de S3-02
        AttractionIncreaseCount++;
        return increase;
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
