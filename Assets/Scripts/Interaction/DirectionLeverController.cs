using System;
using UnityEngine;

/// <summary>
/// Conecta la palanca física de dirección con el sistema motriz del rover.
/// Mapeo de muesca a DireccionPalanca: 0=Ninguna, 1=Derecha, 2=Izquierda, 3=Frente, 4=Detras.
/// Controla la inclinación física/visual del joystick hacia las 4 direcciones cardinales.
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

        ConfigurePlanarDirection();
        ApplyVisualTilt(currentDirection);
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

    /// <summary>
    /// Establece la dirección activa de la palanca, aplica la inclinación visual
    /// correspondiente en el transform y actualiza el desplazamiento físico del snapper.
    /// </summary>
    /// <param name="direction">Dirección cardinal o reposo deseada.</param>
    public void SetDirection(DireccionPalanca direction)
    {
        if (currentDirection == direction)
        {
            ApplyVisualTilt(direction);
            return;
        }

        currentDirection = direction;
        ApplyVisualTilt(direction);

        if (directionLever != null)
        {
            directionLever.SetNotch((int)direction);
        }
        else if (TryGetComponent(out CabinInteractable ci))
        {
            ci.SetPlanarOffset(GetTargetOffsetForDirection(direction));
        }

        OnDirectionChanged?.Invoke(currentDirection);
    }

    /// <summary>
    /// Devuelve el desplazamiento planar (X, Y) objetivo correspondiente a la dirección indicada.
    /// </summary>
    public Vector2 GetTargetOffsetForDirection(DireccionPalanca direction)
    {
        if (directionLever != null && directionLever.PlanarNotchOffsets != null && directionLever.PlanarNotchOffsets.Length >= 5)
        {
            int idx = (int)direction;
            if (idx >= 0 && idx < directionLever.PlanarNotchOffsets.Length)
                return directionLever.PlanarNotchOffsets[idx];
        }

        return GetDefaultOffsetForDirection(direction);
    }

    /// <summary>
    /// Devuelve el desplazamiento planar cardinal por defecto para la dirección especificada.
    /// </summary>
    public static Vector2 GetDefaultOffsetForDirection(DireccionPalanca direction)
    {
        switch (direction)
        {
            case DireccionPalanca.Derecha:
                return new Vector2(0.08f, 0f);
            case DireccionPalanca.Izquierda:
                return new Vector2(-0.08f, 0f);
            case DireccionPalanca.Frente:
                return new Vector2(0f, 0.08f);
            case DireccionPalanca.Detras:
                return new Vector2(0f, -0.08f);
            case DireccionPalanca.Ninguna:
            default:
                return Vector2.zero;
        }
    }

    /// <summary>
    /// Devuelve la rotación angular (inclinación física) para la dirección cardinal especificada:
    /// - Frente (3): +20° en X (+Z local)
    /// - Detrás (4): -20° en X (-Z local)
    /// - Derecha (1): -20° en Z (+X local)
    /// - Izquierda (2): +20° en Z (-X local)
    /// - Ninguna (0): Quaternion.identity
    /// </summary>
    public Quaternion GetTargetTiltForDirection(DireccionPalanca direction)
    {
        return GetTiltForDirection(direction);
    }

    /// <summary>
    /// Cálculo estático de rotación angular según la dirección solicitada.
    /// </summary>
    public static Quaternion GetTiltForDirection(DireccionPalanca direction)
    {
        switch (direction)
        {
            case DireccionPalanca.Frente:
                return Quaternion.Euler(20f, 0f, 0f);
            case DireccionPalanca.Detras:
                return Quaternion.Euler(-20f, 0f, 0f);
            case DireccionPalanca.Derecha:
                return Quaternion.Euler(0f, 0f, -20f);
            case DireccionPalanca.Izquierda:
                return Quaternion.Euler(0f, 0f, 20f);
            case DireccionPalanca.Ninguna:
            default:
                return Quaternion.identity;
        }
    }

    /// <summary>
    /// Aplica la inclinación visual al transform local y sincroniza la rotación visual
    /// en el CabinInteractable para evitar sobreescritura durante el LateUpdate,
    /// garantizando que la posición local permanezca anclada al pivote esférico.
    /// </summary>
    public void ApplyVisualTilt(DireccionPalanca direction)
    {
        Quaternion targetTilt = GetTargetTiltForDirection(direction);
        transform.localRotation = targetTilt;

        if (directionLever != null && directionLever.TryGetComponent(out CabinInteractable interactable))
        {
            interactable.VisualRotation = targetTilt;
            if (interactable.UsesPivotDrag)
            {
                interactable.transform.localPosition = interactable.AnchorLocalPosition;
            }
        }
        else if (TryGetComponent(out CabinInteractable selfInteractable))
        {
            selfInteractable.VisualRotation = targetTilt;
            if (selfInteractable.UsesPivotDrag)
            {
                selfInteractable.transform.localPosition = selfInteractable.AnchorLocalPosition;
            }
        }
    }

    /// <summary>
    /// Mapea un índice de muesca numérico al enum DireccionPalanca.
    /// </summary>
    public static DireccionPalanca GetDireccionForIndex(int notchIndex)
    {
        if (notchIndex <= 0) return DireccionPalanca.Ninguna;
        if (notchIndex >= IndexToDireccion.Length) return IndexToDireccion[IndexToDireccion.Length - 1];
        return IndexToDireccion[notchIndex];
    }

    /// <summary>
    /// Configura y vincula la referencia del componente LeverSnapper a este controlador.
    /// </summary>
    public void ConfigureDirectionLever(LeverSnapper lever)
    {
        if (directionLever != null && isActiveAndEnabled)
            directionLever.OnLeverChanged -= HandleNotchChanged;

        directionLever = lever;

        if (directionLever != null && isActiveAndEnabled)
            directionLever.OnLeverChanged += HandleNotchChanged;

        ConfigurePlanarDirection();
    }

    private void ConfigurePlanarDirection()
    {
        if (directionLever == null)
            return;

        CabinInteractable interactable = directionLever.GetComponent<CabinInteractable>();
        if (interactable != null)
        {
            interactable.ConfigurePivotDrag(
                Vector3.right,
                Vector3.forward,
                new Vector2(-0.18f, -0.18f),
                new Vector2(0.18f, 0.18f));
        }

        if (directionLever.PlanarNotchOffsets == null || directionLever.PlanarNotchOffsets.Length != 5)
        {
            directionLever.ConfigurePlanarNotches(new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0.08f, 0f),
                new Vector2(-0.08f, 0f),
                new Vector2(0f, 0.08f),
                new Vector2(0f, -0.08f)
            });
        }
    }
}
