using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Minijuego del Sensor Izquierdo (S3-06, GDD 16.8.3): patrón de desbloqueo de 9 puntos en la
/// pantalla. El jugador mantiene el clic y une, en un solo trazo y en cualquier orden, los 3 puntos
/// señalados; al conectar el tercero el minijuego se resuelve y el sensor inicia su efecto de
/// inmediato. Pasar por un punto no señalado o soltar a medias genera otro patrón aleatorio.
/// El puntero se lee del mouse (cursor libre en el modo pantalla de S3-03) proyectado sobre el
/// plano de la cuadrícula; se barre el segmento entre frames para no saltarse puntos.
/// </summary>
public class LeftSensorMinigame : MonoBehaviour, ISensorMinigame
{
    [Tooltip("Plano de la cuadrícula: +X = derecha del jugador, +Y = arriba (metros).")]
    [SerializeField] private Transform gridPanel;

    [Tooltip("Centro de la cuadrícula en el plano (m). Va centrada en el display.")]
    [SerializeField] private Vector2 gridCenter = new Vector2(0f, 0f);

    [Tooltip("Separación entre puntos vecinos (m).")]
    [SerializeField] private float gridSpacing = 0.1f;

    [Tooltip("Radio (m) dentro del cual el puntero toca un punto.")]
    [SerializeField] private float pointRadius = 0.035f;

    private readonly PatternLock pattern = new PatternLock();
    private readonly List<KeyValuePair<float, int>> sweepBuffer = new List<KeyValuePair<float, int>>(PatternLock.PointCount);
    private System.Random random = new System.Random();
    private Vector2 lastPointer;
    private bool pointerDown;
    private bool awaitingRelease;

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

    /// <summary>Lógica del patrón actual.</summary>
    public PatternLock Pattern => pattern;

    /// <summary>Cantidad de patrones generados (el primero y cada regeneración tras un fallo).</summary>
    public int PatternsGenerated { get; private set; }

    /// <summary>Cantidad de patrones fallidos.</summary>
    public int FailureCount { get; private set; }

    /// <summary>Plano de la cuadrícula (por defecto, este transform).</summary>
    public Transform GridPanel
    {
        get => gridPanel != null ? gridPanel : transform;
        set => gridPanel = value;
    }

    /// <summary>Radio (m) dentro del cual el puntero toca un punto.</summary>
    public float PointRadius => pointRadius;

    /// <summary>True mientras el clic se mantiene sobre la cuadrícula.</summary>
    public bool IsPointerDown => pointerDown;

    /// <summary>Última posición del puntero en el plano de la cuadrícula (m).</summary>
    public Vector2 PointerPosition => lastPointer;

    /// <summary>Posición del punto <paramref name="index"/> en el plano de la cuadrícula (fila 0 arriba).</summary>
    public Vector2 GetPointPosition(int index)
    {
        int row = index / PatternLock.GridSize;
        int column = index % PatternLock.GridSize;
        return gridCenter + new Vector2((column - 1) * gridSpacing, (1 - row) * gridSpacing);
    }

    /// <summary>Fija la semilla de los patrones aleatorios (pruebas reproducibles).</summary>
    public void SetRandomSeed(int seed)
    {
        random = new System.Random(seed);
    }

    /// <inheritdoc/>
    public void Begin()
    {
        IsActive = true;
        pointerDown = false;
        awaitingRelease = false;
        GenerateNewPattern();
    }

    /// <inheritdoc/>
    public void Abort()
    {
        if (!IsActive)
        {
            return;
        }

        IsActive = false;
        pointerDown = false;
        awaitingRelease = false;
        pattern.ResetStroke();
    }

    /// <summary>Clic sobre la cuadrícula en <paramref name="panelPoint"/> (m en el plano).</summary>
    public PatternStrokeOutcome PointerDown(Vector2 panelPoint)
    {
        if (!IsActive)
        {
            return PatternStrokeOutcome.Ignored;
        }

        pointerDown = true;
        awaitingRelease = false;
        lastPointer = panelPoint;

        int point = FindPointAt(panelPoint);
        if (point < 0)
        {
            return PatternStrokeOutcome.Ignored;
        }

        Clicked?.Invoke();
        return Handle(pattern.BeginStroke(point));
    }

    /// <summary>
    /// El puntero se mueve con el clic sostenido: recorre el segmento desde la posición anterior y
    /// procesa cada punto tocado en orden. Si el trazo aún no había empezado, empieza en el primero.
    /// </summary>
    public PatternStrokeOutcome PointerMove(Vector2 panelPoint)
    {
        if (!IsActive || !pointerDown || awaitingRelease)
        {
            lastPointer = panelPoint;
            return PatternStrokeOutcome.Ignored;
        }

        Vector2 from = lastPointer;
        lastPointer = panelPoint;

        PatternStrokeOutcome last = PatternStrokeOutcome.Ignored;
        foreach (int point in PointsAlong(from, panelPoint))
        {
            PatternStrokeOutcome outcome = Handle(pattern.IsDrawing ? pattern.PassOver(point) : pattern.BeginStroke(point));
            if (outcome == PatternStrokeOutcome.Solved || outcome == PatternStrokeOutcome.Failed)
            {
                return outcome;
            }

            if (outcome != PatternStrokeOutcome.Ignored)
            {
                last = outcome;
            }
        }

        return last;
    }

    /// <summary>Suelta el clic: un trazo a medias es un fallo.</summary>
    public PatternStrokeOutcome PointerUp()
    {
        pointerDown = false;
        awaitingRelease = false;
        return IsActive && pattern.IsDrawing ? Handle(pattern.EndStroke()) : PatternStrokeOutcome.Ignored;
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
        if (mouse == null)
        {
            return;
        }

        bool hasPointer = TryGetPanelPoint(mouse.position.ReadValue(), out Vector2 point);
        if (mouse.leftButton.wasPressedThisFrame)
        {
            if (hasPointer)
            {
                PointerDown(point);
            }
        }
        else if (mouse.leftButton.isPressed)
        {
            if (hasPointer)
            {
                PointerMove(point);
            }
        }
        else if (pointerDown)
        {
            PointerUp();
        }
    }

    private PatternStrokeOutcome Handle(PatternStrokeOutcome outcome)
    {
        if (outcome == PatternStrokeOutcome.Solved)
        {
            IsActive = false;
            pointerDown = false;
            Solved?.Invoke(0f);
        }
        else if (outcome == PatternStrokeOutcome.Failed)
        {
            FailureCount++;
            Failed?.Invoke();
            GenerateNewPattern();
            // No se emite Restarted aquí: suena al terminar el escaneo del sensor (S5-20).
            // Tras un fallo hay que soltar antes de volver a trazar.
            awaitingRelease = pointerDown;
        }

        return outcome;
    }

    private void GenerateNewPattern()
    {
        int[] previous = null;
        if (pattern.Targets.Count > 0)
        {
            previous = new int[pattern.Targets.Count];
            for (int i = 0; i < previous.Length; i++)
            {
                previous[i] = pattern.Targets[i];
            }
        }

        pattern.Generate(random, previous);
        PatternsGenerated++;
    }

    private int FindPointAt(Vector2 panelPoint)
    {
        int nearest = -1;
        float nearestDistance = pointRadius;
        for (int i = 0; i < PatternLock.PointCount; i++)
        {
            float distance = Vector2.Distance(panelPoint, GetPointPosition(i));
            if (distance <= nearestDistance)
            {
                nearest = i;
                nearestDistance = distance;
            }
        }

        return nearest;
    }

    private IEnumerable<int> PointsAlong(Vector2 from, Vector2 to)
    {
        sweepBuffer.Clear();
        Vector2 segment = to - from;
        float lengthSquared = segment.sqrMagnitude;

        for (int i = 0; i < PatternLock.PointCount; i++)
        {
            Vector2 point = GetPointPosition(i);
            float t = lengthSquared > 1e-10f ? Mathf.Clamp01(Vector2.Dot(point - from, segment) / lengthSquared) : 0f;
            if (Vector2.Distance(point, from + segment * t) <= pointRadius)
            {
                sweepBuffer.Add(new KeyValuePair<float, int>(t, i));
            }
        }

        sweepBuffer.Sort((a, b) => a.Key.CompareTo(b.Key));
        var ordered = new int[sweepBuffer.Count];
        for (int i = 0; i < ordered.Length; i++)
        {
            ordered[i] = sweepBuffer[i].Value;
        }

        return ordered;
    }

    private bool TryGetPanelPoint(Vector2 screenPosition, out Vector2 panelPoint)
    {
        panelPoint = default;
        Camera cam = Camera.main;
        if (cam == null)
        {
            return false;
        }

        Transform panel = GridPanel;
        Ray ray = cam.ScreenPointToRay(screenPosition);
        var plane = new Plane(panel.forward, panel.position);
        if (!plane.Raycast(ray, out float enter))
        {
            return false;
        }

        Vector3 local = panel.InverseTransformPoint(ray.GetPoint(enter));
        panelPoint = new Vector2(local.x, local.y);
        return true;
    }
}
