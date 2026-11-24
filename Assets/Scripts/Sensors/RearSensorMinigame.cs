using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Resultado de pulsar una casilla del minijuego del Sensor Trasero.</summary>
public enum CellSelectionOutcome
{
    /// <summary>El índice no es una casilla válida o el intento ya terminó.</summary>
    Ignored,

    /// <summary>La casilla tenía el número esperado y la secuencia continúa.</summary>
    Correct,

    /// <summary>La casilla tenía otro número: se descarta el progreso y se reparte un acomodo nuevo.</summary>
    Failed,

    /// <summary>Se completó la secuencia 1 → 2 → 3: el minijuego queda resuelto.</summary>
    Solved
}

/// <summary>
/// Minijuego del Sensor Trasero (S3-08, GDD 16.8.3): una fila de tres casillas con los números 1, 2
/// y 3 repartidos al azar. El jugador debe pulsarlos en orden ascendente, sin importar su posición;
/// una casilla equivocada descarta todo el progreso y reparte un acomodo nuevo. Al completar el 3 el
/// minijuego se desactiva antes de emitir <see cref="Solved"/>, de modo que una secuencia produce un
/// único resultado. El clic se resuelve con el raycast del mouse contra los colliders de las casillas
/// (<see cref="RearSensorCell"/>), así que un clic fuera de ellas no avanza la secuencia.
/// </summary>
public class RearSensorMinigame : MonoBehaviour, ISensorMinigame
{
    /// <summary>Número de casillas de la fila.</summary>
    public const int CellCount = 3;

    private readonly int[] cells = { 1, 2, 3 };
    private System.Random random = new System.Random();

    /// <inheritdoc/>
    public event Action<float> Solved;

    /// <inheritdoc/>
    public event Action Clicked;

    /// <inheritdoc/>
    public event Action Failed;

    /// <inheritdoc/>
    public event Action Restarted;

    /// <inheritdoc/>
    public bool IsActive { get; private set; }

    /// <summary>Número que muestra cada casilla, en el orden de la fila (de izquierda a derecha).</summary>
    public IReadOnlyList<int> Cells => cells;

    /// <summary>Número que debe pulsarse ahora: 1, 2 o 3.</summary>
    public int ExpectedNumber { get; private set; } = 1;

    /// <summary>Acomodos generados: el de <see cref="Begin"/> y cada regeneración tras un fallo.</summary>
    public int AttemptsGenerated { get; private set; }

    /// <summary>Selecciones incorrectas acumuladas.</summary>
    public int FailedAttempts { get; private set; }

    /// <summary>Números acertados en el intento en curso (0 a 3).</summary>
    public int CorrectSelections { get; private set; }

    /// <summary>Fija la semilla del reparto aleatorio (pruebas reproducibles).</summary>
    public void SetRandomSeed(int seed)
    {
        random = new System.Random(seed);
    }

    /// <inheritdoc/>
    public void Begin()
    {
        IsActive = true;
        ExpectedNumber = 1;
        CorrectSelections = 0;
        GenerateArrangement();
    }

    /// <inheritdoc/>
    public void Abort()
    {
        if (!IsActive)
        {
            return;
        }

        IsActive = false;
        ExpectedNumber = 1;
        CorrectSelections = 0;
    }

    /// <summary>
    /// Pulsa la casilla <paramref name="index"/>. Devuelve <see cref="CellSelectionOutcome.Ignored"/>
    /// si el índice no corresponde a ninguna casilla o el intento ya terminó.
    /// </summary>
    public CellSelectionOutcome SelectCell(int index)
    {
        if (!IsActive || index < 0 || index >= CellCount)
        {
            return CellSelectionOutcome.Ignored;
        }

        Clicked?.Invoke();

        if (cells[index] != ExpectedNumber)
        {
            FailedAttempts++;
            ExpectedNumber = 1;
            CorrectSelections = 0;
            Failed?.Invoke();
            GenerateArrangement();
            // No se emite Restarted aquí: suena al terminar el escaneo del sensor (S5-20).
            return CellSelectionOutcome.Failed;
        }

        if (ExpectedNumber == 3)
        {
            CorrectSelections = 3;
            // Desactivar antes de emitir evita que un clic repetido produzca un segundo resultado.
            IsActive = false;
            Solved?.Invoke(0f);
            return CellSelectionOutcome.Solved;
        }

        ExpectedNumber++;
        CorrectSelections++;
        return CellSelectionOutcome.Correct;
    }

    private SensorScreen cachedScreen;
    private bool screenResolved;

    private bool IsScreenFocused
    {
        get
        {
            if (!screenResolved)
            {
                cachedScreen = GetComponent<SensorScreen>();
                screenResolved = true;
            }
            return cachedScreen == null || cachedScreen.IsFocused;
        }
    }

    private void Update()
    {
        if (!IsActive)
        {
            return;
        }

        if (!IsScreenFocused)
        {
            Abort();
            return;
        }

        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame)
        {
            return;
        }

        Camera cam = Camera.main;
        if (cam == null)
        {
            return;
        }

        Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
        RaycastHit[] hits = Physics.RaycastAll(ray, float.PositiveInfinity, ~0, QueryTriggerInteraction.Ignore);

        RearSensorCell nearestCell = null;
        float nearestDistance = float.PositiveInfinity;
        foreach (RaycastHit hit in hits)
        {
            RearSensorCell cell = hit.collider.GetComponentInParent<RearSensorCell>();
            if (cell != null && hit.distance < nearestDistance)
            {
                nearestCell = cell;
                nearestDistance = hit.distance;
            }
        }

        // Un clic fuera de las casillas no es una selección y no avanza la secuencia.
        if (nearestCell != null)
        {
            SelectCell(nearestCell.Index);
        }
    }

    /// <summary>Reparte 1, 2 y 3 con Fisher-Yates y cuenta el acomodo generado.</summary>
    private void GenerateArrangement()
    {
        for (int i = cells.Length - 1; i > 0; i--)
        {
            int swap = random.Next(i + 1);
            int value = cells[i];
            cells[i] = cells[swap];
            cells[swap] = value;
        }

        AttemptsGenerated++;
    }
}
