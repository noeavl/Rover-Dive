using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Forma geométrica de una figura del minijuego del Sensor Frente.</summary>
public enum ShapeKind
{
    Square,
    Triangle
}

/// <summary>Resultado de pulsar uno de los dos recuadros del minijuego.</summary>
public enum ShapeSelectionOutcome
{
    /// <summary>El intento no está activo o ya terminó: la pulsación no cuenta.</summary>
    Ignored,

    /// <summary>La figura activa era de la forma del recuadro y la secuencia continúa.</summary>
    Correct,

    /// <summary>Recuadro equivocado: se descarta el progreso y se reparte un orden nuevo.</summary>
    Failed,

    /// <summary>Se enviaron las seis figuras: el minijuego queda resuelto.</summary>
    Solved
}

/// <summary>
/// Minijuego del Sensor Frente (Tarea 2, GDD 16.8.3 punto 3): una fila vertical de seis figuras
/// geométricas (cuadrados y triángulos, al menos una de cada forma) en orden aleatorio. El jugador
/// envía cada figura, de abajo hacia arriba, al recuadro «Cuadrados» (izquierda) o «Triángulos»
/// (derecha) según su forma, haciendo clic en el recuadro correcto para la figura activa. Al enviar
/// las seis el minijuego se resuelve con distancia 0 (el escaneo del Frente es la lectura de 3 s);
/// un recuadro equivocado descarta el progreso y reparte un orden nuevo. El clic se resuelve con el
/// raycast del mouse contra los colliders de los dos recuadros (<see cref="ShapeBox"/>), igual que
/// en los minijuegos del Izquierdo y del Trasero, así que un clic fuera de ellos no cuenta.
/// </summary>
public class ShapeClassificationMinigame : MonoBehaviour, ISensorMinigame
{
    /// <summary>Cantidad de figuras de la fila vertical.</summary>
    public const int FigureCount = 6;

    /// <summary>Cantidad de recuadros de destino (Cuadrados y Triángulos).</summary>
    public const int BoxCount = 2;

    private const float PointerRayLength = 10f;

    private readonly ShapeKind[] shapeOrder = new ShapeKind[FigureCount];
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

    /// <summary>Forma de cada figura, de abajo (índice 0) hacia arriba (índice 5).</summary>
    public IReadOnlyList<ShapeKind> ShapeOrder => shapeOrder;

    /// <summary>Figuras ya enviadas: índice de la figura activa (0 a 6).</summary>
    public int CurrentIndex { get; private set; }

    /// <summary>Forma de la figura activa; la última del orden si el intento ya terminó.</summary>
    public ShapeKind CurrentShape => shapeOrder[Mathf.Clamp(CurrentIndex, 0, FigureCount - 1)];

    /// <summary>Órdenes generados: el de <see cref="Begin"/> y cada regeneración tras un fallo.</summary>
    public int AttemptsGenerated { get; private set; }

    /// <summary>Pulsaciones en el recuadro equivocado acumuladas.</summary>
    public int FailedAttempts { get; private set; }

    /// <summary>Los dos recuadros de destino: Cuadrados (izquierda) y Triángulos (derecha).</summary>
    public ShapeBox[] Boxes { get; } =
    {
        new ShapeBox(ShapeKind.Square),
        new ShapeBox(ShapeKind.Triangle)
    };

    /// <summary>Fija la semilla del reparto aleatorio (pruebas reproducibles).</summary>
    public void SetRandomSeed(int seed)
    {
        random = new System.Random(seed);
    }

    /// <summary>Forma de la figura en la posición <paramref name="index"/> de la fila (0 = abajo).</summary>
    public ShapeKind GetShapeAt(int index)
    {
        return shapeOrder[Mathf.Clamp(index, 0, FigureCount - 1)];
    }

    /// <summary>Recuadro que acepta la forma indicada.</summary>
    public ShapeBox GetBox(ShapeKind kind)
    {
        return kind == ShapeKind.Square ? Boxes[0] : Boxes[1];
    }

    /// <inheritdoc/>
    public void Begin()
    {
        IsActive = true;
        CurrentIndex = 0;
        GenerateOrder();
    }

    /// <inheritdoc/>
    public void Abort()
    {
        if (!IsActive)
        {
            return;
        }

        IsActive = false;
        CurrentIndex = 0;
    }

    /// <summary>
    /// Pulsa el recuadro de la forma <paramref name="kind"/>. Devuelve
    /// <see cref="ShapeSelectionOutcome.Ignored"/> si el intento no está activo. Un acierto avanza a
    /// la figura siguiente; el último resuelve con distancia 0. Un recuadro equivocado emite
    /// <see cref="Failed"/> y reparte un orden nuevo (S5-20 reserva <see cref="Restarted"/> para el
    /// final del escaneo del sensor).
    /// </summary>
    public ShapeSelectionOutcome PressBox(ShapeKind kind)
    {
        if (!IsActive)
        {
            return ShapeSelectionOutcome.Ignored;
        }

        Clicked?.Invoke();

        if (kind != CurrentShape)
        {
            FailedAttempts++;
            CurrentIndex = 0;
            Failed?.Invoke();
            GenerateOrder();
            // No se emite Restarted aquí: suena al terminar el escaneo del sensor (S5-20), como en
            // los minijuegos del Izquierdo y del Trasero.
            return ShapeSelectionOutcome.Failed;
        }

        CurrentIndex++;
        if (CurrentIndex >= FigureCount)
        {
            // Desactivar antes de emitir evita que un clic repetido produzca un segundo resultado.
            IsActive = false;
            Solved?.Invoke(0f);
            return ShapeSelectionOutcome.Solved;
        }

        return ShapeSelectionOutcome.Correct;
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
        ShapeBox pressed = null;
        float nearestDistance = float.PositiveInfinity;
        foreach (ShapeBox box in Boxes)
        {
            if (box.Collider == null)
            {
                continue;
            }

            if (box.Collider.Raycast(ray, out RaycastHit hit, PointerRayLength) && hit.distance < nearestDistance)
            {
                pressed = box;
                nearestDistance = hit.distance;
            }
        }

        // Un clic fuera de los recuadros no es una selección y no avanza la secuencia.
        if (pressed != null)
        {
            PressBox(pressed.Kind);
        }
    }

    /// <summary>
    /// Reparte seis figuras con una tirada independiente por posición, garantiza al menos una de cada
    /// forma (si sale una sola clase, cambia una figura al azar) y no repite el orden del intento
    /// anterior: cada fallo deja un reparto distinto al que se estaba jugando.
    /// </summary>
    private void GenerateOrder()
    {
        var previous = new ShapeKind[FigureCount];
        Array.Copy(shapeOrder, previous, FigureCount);
        bool hasPrevious = AttemptsGenerated > 0;

        do
        {
            FillRandomOrder();
        }
        while (hasPrevious && IsSameOrder(previous));

        AttemptsGenerated++;
    }

    private void FillRandomOrder()
    {
        for (int i = 0; i < FigureCount; i++)
        {
            shapeOrder[i] = random.Next(2) == 0 ? ShapeKind.Square : ShapeKind.Triangle;
        }

        // Al menos una figura de cada forma: si salió una sola clase, se cambia una al azar.
        bool hasSquare = false;
        bool hasTriangle = false;
        foreach (ShapeKind shape in shapeOrder)
        {
            if (shape == ShapeKind.Square) hasSquare = true;
            else hasTriangle = true;
        }

        if (!hasSquare || !hasTriangle)
        {
            shapeOrder[random.Next(FigureCount)] = hasSquare ? ShapeKind.Triangle : ShapeKind.Square;
        }
    }

    private bool IsSameOrder(ShapeKind[] other)
    {
        for (int i = 0; i < FigureCount; i++)
        {
            if (shapeOrder[i] != other[i])
            {
                return false;
            }
        }

        return true;
    }
}