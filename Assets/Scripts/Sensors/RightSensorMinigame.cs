using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Los cinco colores de los pads del Sensor Derecho.</summary>
public enum MemoryPadColor
{
    Azul = 0,
    Rojo = 1,
    Amarillo = 2,
    Verde = 3,
    Rosa = 4
}

/// <summary>Resultado de tocar un pad del juego de memoria.</summary>
public enum MemoryPadOutcome
{
    /// <summary>No hay turno del jugador, el intento terminó o el índice no es válido.</summary>
    Ignored,

    /// <summary>El pad es el esperado; la secuencia continúa.</summary>
    Correct,

    /// <summary>El pad no es el esperado: el intento falla.</summary>
    Failed,

    /// <summary>Se completó la secuencia de 9 pads: el minijuego queda resuelto.</summary>
    Solved
}

/// <summary>
/// Minijuego del Sensor Derecho: memoria tipo Simón en una cuadrícula de 3×3 con cinco colores.
/// La secuencia empieza con 3 pasos y crece uno por ronda hasta 9; repetir la de 9 resuelve.
/// Un pad equivocado falla el intento. El clic se resuelve con el raycast del mouse contra los
/// colliders de los pads (<see cref="RightMemoryPad"/>), así que tocar fuera de la cuadrícula no cuenta.
/// </summary>
public class RightSensorMinigame : MonoBehaviour, ISensorMinigame
{
    /// <summary>Pads por lado de la cuadrícula.</summary>
    public const int GridSize = 3;

    /// <summary>Total de pads.</summary>
    public const int PadCount = GridSize * GridSize;

    /// <summary>Colores distintos del juego.</summary>
    public const int ColorCount = 5;

    /// <summary>Longitud de la primera secuencia.</summary>
    public const int StartingLength = 3;

    /// <summary>Longitud de la secuencia que resuelve el minijuego.</summary>
    public const int MaxLength = 9;

    /// <summary>Segundos que un pad permanece encendido por paso.</summary>
    public const float StepLitSeconds = 0.45f;

    /// <summary>Segundos de apagado entre pasos.</summary>
    public const float StepGapSeconds = 0.15f;

    /// <summary>Pausa antes de aceptar toques al terminar de mostrar la secuencia.</summary>
    public const float InputDelaySeconds = 0.30f;

    // Paleta fija por posición: los cinco colores, con cuatro repetidos (9 pads / 5 colores).
    private static readonly MemoryPadColor[] PadPalette =
    {
        MemoryPadColor.Azul, MemoryPadColor.Rojo, MemoryPadColor.Amarillo,
        MemoryPadColor.Verde, MemoryPadColor.Rosa, MemoryPadColor.Azul,
        MemoryPadColor.Rojo, MemoryPadColor.Amarillo, MemoryPadColor.Verde
    };

    private const int PhaseIdle = 0;
    private const int PhaseShowing = 1;
    private const int PhaseInput = 2;

    [Tooltip("Plano de la cuadrícula: +X = derecha del jugador, +Y = arriba (metros).")]
    [SerializeField] private Transform gridPanel;

    [Tooltip("Centro de la cuadrícula en el plano (m). Va centrada en el display.")]
    [SerializeField] private Vector2 gridCenter = Vector2.zero;

    [Tooltip("Separación entre pads vecinos (m).")]
    [SerializeField] private float gridSpacing = 0.1f;

    private readonly List<int> sequence = new List<int>(MaxLength);
    private System.Random random = new System.Random();
    private float timer;
    private int phase;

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

    /// <summary>True mientras se está mostrando la secuencia (no se aceptan toques).</summary>
    public bool IsShowingSequence => phase == PhaseShowing;

    /// <summary>True cuando la secuencia terminó y el jugador puede tocar pads.</summary>
    public bool IsInputOpen => phase == PhaseInput;

    /// <summary>Pad encendido en este instante, o -1 si ninguno.</summary>
    public int LitPad { get; private set; } = -1;

    /// <summary>Cuántos pads de la secuencia lleva repetidos el jugador.</summary>
    public int Progress { get; private set; }

    /// <summary>Longitud de la secuencia actual.</summary>
    public int SequenceLength => sequence.Count;

    /// <summary>Secuencia que hay que repetir, en orden.</summary>
    public IReadOnlyList<int> Sequence => sequence;

    /// <summary>Intentos iniciados con <see cref="Begin"/>.</summary>
    public int AttemptsGenerated { get; private set; }

    /// <summary>Intentos fallidos acumulados.</summary>
    public int FailureCount { get; private set; }

    /// <summary>Plano de la cuadrícula (por defecto, este transform).</summary>
    public Transform GridPanel
    {
        get => gridPanel != null ? gridPanel : transform;
        set => gridPanel = value;
    }

    /// <summary>Color fijo del pad <paramref name="index"/>.</summary>
    public static MemoryPadColor ColorOf(int index)
    {
        return PadPalette[Mathf.Clamp(index, 0, PadCount - 1)];
    }

    /// <summary>Posición del pad <paramref name="index"/> en el plano (fila 0 arriba).</summary>
    public Vector2 GetPadPosition(int index)
    {
        int row = index / GridSize;
        int column = index % GridSize;
        return gridCenter + new Vector2((column - 1) * gridSpacing, (1 - row) * gridSpacing);
    }

    /// <summary>Fija la semilla de las secuencias (reproducibles).</summary>
    public void SetRandomSeed(int seed)
    {
        random = new System.Random(seed);
    }

    /// <inheritdoc/>
    public void Begin()
    {
        IsActive = true;
        Progress = 0;
        sequence.Clear();
        for (int i = 0; i < StartingLength; i++)
        {
            int previous = sequence.Count > 0 ? sequence[sequence.Count - 1] : -1;
            sequence.Add(NextPad(previous));
        }

        AttemptsGenerated++;
        StartShowing();
    }

    /// <inheritdoc/>
    public void Abort()
    {
        IsActive = false;
        phase = PhaseIdle;
        LitPad = -1;
        Progress = 0;
    }

    /// <summary>
    /// Toca el pad <paramref name="index"/>. Devuelve <see cref="MemoryPadOutcome.Ignored"/> si no
    /// es el turno del jugador o el intento ya terminó.
    /// </summary>
    public MemoryPadOutcome SelectPad(int index)
    {
        if (!IsActive || !IsInputOpen || index < 0 || index >= PadCount || Time.timeScale <= 0f)
        {
            return MemoryPadOutcome.Ignored;
        }

        Clicked?.Invoke();

        if (index != sequence[Progress])
        {
            FailureCount++;
            IsActive = false;
            phase = PhaseIdle;
            LitPad = -1;
            Failed?.Invoke();
            return MemoryPadOutcome.Failed;
        }

        Progress++;

        if (Progress < sequence.Count)
        {
            return MemoryPadOutcome.Correct;
        }

        if (sequence.Count >= MaxLength)
        {
            IsActive = false;
            phase = PhaseIdle;
            LitPad = -1;
            Solved?.Invoke(0f);
            return MemoryPadOutcome.Solved;
        }

        sequence.Add(NextPad(sequence[sequence.Count - 1]));
        Progress = 0;
        StartShowing();
        return MemoryPadOutcome.Correct;
    }

    /// <summary>Reloj de la secuencia. En juego lo llama <see cref="Update"/>; las pruebas lo llaman a mano.</summary>
    public void Tick(float deltaTime)
    {
        if (!IsActive || !IsShowingSequence || deltaTime <= 0f)
        {
            return;
        }

        timer += deltaTime;
        float span = StepLitSeconds + StepGapSeconds;
        int step = Mathf.FloorToInt(timer / span);

        if (step >= sequence.Count)
        {
            LitPad = -1;
            if (timer >= sequence.Count * span + InputDelaySeconds)
            {
                phase = PhaseInput;
                timer = 0f;
            }

            return;
        }

        LitPad = (timer - step * span) < StepLitSeconds ? sequence[step] : -1;
    }

    private void StartShowing()
    {
        phase = PhaseShowing;
        timer = 0f;
        LitPad = -1;
    }

    private int NextPad(int avoid)
    {
        int pad = random.Next(PadCount);
        if (pad == avoid)
        {
            pad = (pad + 1 + random.Next(PadCount - 1)) % PadCount;
        }

        return pad;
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

        // La pausa y los menús de fin de nivel congelan el tiempo; sus clics no son pads.
        if (Time.timeScale <= 0f)
        {
            return;
        }

        Tick(Time.deltaTime);
        if (!IsInputOpen)
        {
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

        RightMemoryPad nearest = null;
        float nearestDistance = float.PositiveInfinity;
        foreach (RaycastHit hit in hits)
        {
            RightMemoryPad pad = hit.collider.GetComponentInParent<RightMemoryPad>();
            if (pad != null && hit.distance < nearestDistance)
            {
                nearest = pad;
                nearestDistance = hit.distance;
            }
        }

        if (nearest != null)
        {
            SelectPad(nearest.Index);
        }
    }
}