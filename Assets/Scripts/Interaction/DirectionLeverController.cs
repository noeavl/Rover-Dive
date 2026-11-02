using System;
using UnityEngine;

/// <summary>
/// Conecta la palanca física de dirección con el sistema motriz del rover.
/// Mapeo de muesca a DireccionPalanca: 0=Ninguna, 1=Derecha, 2=Izquierda, 3=Frente, 4=Detras.
/// </summary>
public class DirectionLeverController : MonoBehaviour
{
    [Tooltip("LeverSnapper de la palanca de dirección.")]
    [SerializeField] private LeverSnapper directionLever;

    private static readonly DireccionPalanca[] IndexToDireccion =
    {
        DireccionPalanca.Ninguna,
        DireccionPalanca.Derecha,
        DireccionPalanca.Izquierda,
        DireccionPalanca.Frente,
        DireccionPalanca.Detras
    };

    private DireccionPalanca currentDirection = DireccionPalanca.Ninguna;

    public DireccionPalanca CurrentDirection => currentDirection;
    public LeverSnapper DirectionLever => directionLever;

    public event Action<DireccionPalanca> OnDirectionChanged;

    private void Awake()
    {
        if (directionLever == null)
            TryGetComponent(out directionLever);
    }

    private void OnEnable()
    {
        if (directionLever != null)
            directionLever.OnLeverChanged += HandleNotchChanged;
    }

    private void OnDisable()
    {
        if (directionLever != null)
            directionLever.OnLeverChanged -= HandleNotchChanged;
    }

    private void HandleNotchChanged(int notchIndex)
    {
        SetDirection(GetDireccionForIndex(notchIndex));
    }

    public void SetDirection(DireccionPalanca direction)
    {
        if (currentDirection == direction) return;
        currentDirection = direction;
        OnDirectionChanged?.Invoke(currentDirection);
    }

    public static DireccionPalanca GetDireccionForIndex(int notchIndex)
    {
        if (notchIndex <= 0) return DireccionPalanca.Ninguna;
        if (notchIndex >= IndexToDireccion.Length) return IndexToDireccion[IndexToDireccion.Length - 1];
        return IndexToDireccion[notchIndex];
    }

    public void ConfigureDirectionLever(LeverSnapper lever)
    {
        if (directionLever != null && isActiveAndEnabled)
            directionLever.OnLeverChanged -= HandleNotchChanged;

        directionLever = lever;

        if (directionLever != null && isActiveAndEnabled)
            directionLever.OnLeverChanged += HandleNotchChanged;
    }
}
