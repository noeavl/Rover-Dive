using System;
using UnityEngine;

/// <summary>
/// Añade posiciones fijas (muescas) a un CabinInteractable.
/// Llamar SnapOnRelease() al soltar el drag para que la palanca salte a la muesca
/// más cercana y dispare OnLeverChanged con el índice de la nueva muesca.
/// </summary>
[RequireComponent(typeof(CabinInteractable))]
public class LeverSnapper : MonoBehaviour
{
    [Tooltip("Desplazamientos (metros) de cada muesca, en orden ascendente. " +
             "Deben estar dentro del rango [minOffset, maxOffset] del CabinInteractable.")]
    [SerializeField] private float[] notchOffsets = { -0.1f, 0f, 0.1f };
    [SerializeField] private Vector2[] planarNotchOffsets;

    public float[] NotchOffsets => notchOffsets;
    public Vector2[] PlanarNotchOffsets => planarNotchOffsets;

    private int currentNotch = -1;

    public int CurrentNotch
    {
        get
        {
            if (currentNotch < 0 && ((notchOffsets != null && notchOffsets.Length > 0) || (planarNotchOffsets != null && planarNotchOffsets.Length > 0)))
            {
                InitializeCurrentNotch();
            }
            return currentNotch;
        }
        private set => currentNotch = value;
    }

    /// <summary>Se dispara con el índice de la nueva muesca cada vez que cambia la posición.</summary>
    public event Action<int> OnLeverChanged;

    private CabinInteractable interactable;

    private void Awake()
    {
        interactable = GetComponent<CabinInteractable>();
        InitializeCurrentNotch();
    }

    private void Start()
    {
        InitializeCurrentNotch();
    }

    /// <summary>
    /// Inicializa CurrentNotch calculando la muesca más cercana a partir de la posición o desplazamiento inicial del interactuable.
    /// </summary>
    public void InitializeCurrentNotch()
    {
        interactable = interactable != null ? interactable : GetComponent<CabinInteractable>();
        if (planarNotchOffsets != null && planarNotchOffsets.Length > 0)
        {
            Vector2 currentPlanar = interactable != null ? interactable.CurrentPlanarOffset : Vector2.zero;
            currentNotch = FindNearestNotch(currentPlanar, planarNotchOffsets);
        }
        else if (notchOffsets != null && notchOffsets.Length > 0)
        {
            float currentVal = interactable != null ? interactable.CurrentOffset : 0f;
            currentNotch = FindNearestNotch(currentVal, notchOffsets);
        }
        else
        {
            currentNotch = -1;
        }
    }

    /// <summary>Establece la muesca actual y sincroniza la posición física de la palanca.</summary>
    public void SetNotch(int notchIndex)
    {
        if (planarNotchOffsets != null && notchIndex >= 0 && notchIndex < planarNotchOffsets.Length)
        {
            currentNotch = notchIndex;
            interactable = interactable != null ? interactable : GetComponent<CabinInteractable>();
            if (interactable != null)
                interactable.SetPlanarOffset(planarNotchOffsets[notchIndex]);
        }
        else if (notchOffsets != null && notchIndex >= 0 && notchIndex < notchOffsets.Length)
        {
            currentNotch = notchIndex;
            interactable = interactable != null ? interactable : GetComponent<CabinInteractable>();
            if (interactable != null)
                interactable.SetOffset(notchOffsets[notchIndex]);
        }
    }

    /// <summary>Configura las muescas por código (objetos creados en runtime). Recalcula CurrentNotch.</summary>
    public void ConfigureNotches(float[] notches)
    {
        notchOffsets = notches;
        interactable = interactable != null ? interactable : GetComponent<CabinInteractable>();
        if (interactable != null && notchOffsets != null && notchOffsets.Length > 0)
        {
            currentNotch = FindNearestNotch(interactable.CurrentOffset, notchOffsets);
        }
        else
        {
            currentNotch = -1;
        }
    }

    /// <summary>
    /// Selecciona la muesca más cercana al offset actual, mueve la palanca y,
    /// si la muesca cambió, dispara OnLeverChanged. Llamar desde CabinCameraLook al soltar el clic.
    /// En caso de empate exacto se elige la muesca de índice más bajo.
    /// </summary>
    public void SnapOnRelease()
    {
        if (planarNotchOffsets != null && planarNotchOffsets.Length > 0)
        {
            interactable = interactable != null ? interactable : GetComponent<CabinInteractable>();
            if (interactable == null) return;

            int planarBest;
            if (planarNotchOffsets.Length == 5 && (interactable.UsesPivotDrag || interactable.UsesPlanarDrag))
            {
                planarBest = FindNearestCardinalNotch(interactable.CurrentPlanarOffset);
            }
            else
            {
                planarBest = FindNearestNotch(interactable.CurrentPlanarOffset, planarNotchOffsets);
            }

            interactable.SetPlanarOffset(planarNotchOffsets[planarBest]);
            if (planarBest != currentNotch)
            {
                currentNotch = planarBest;
                OnLeverChanged?.Invoke(currentNotch);
            }
            return;
        }

        if (notchOffsets == null || notchOffsets.Length == 0) return;

        // Scene-loaded objects can be invoked before Unity has populated the cached
        // reference through Awake. Resolve it defensively without changing valid behavior.
        interactable = interactable != null ? interactable : GetComponent<CabinInteractable>();
        if (interactable == null) return;

        int best = FindNearestNotch(interactable.CurrentOffset, notchOffsets);
        interactable.SetOffset(notchOffsets[best]);

        if (best != currentNotch)
        {
            currentNotch = best;
            OnLeverChanged?.Invoke(currentNotch);
        }
    }

    public void ConfigurePlanarNotches(Vector2[] notches)
    {
        planarNotchOffsets = notches;
        interactable = interactable != null ? interactable : GetComponent<CabinInteractable>();
        if (interactable != null && notches != null && notches.Length > 0)
            currentNotch = FindNearestNotch(interactable.CurrentPlanarOffset, notches);
        else
            currentNotch = -1;
    }

    /// <summary>
    /// Devuelve el índice de la muesca en <paramref name="notches"/> más cercana a <paramref name="current"/>.
    /// En caso de empate devuelve el índice más bajo. Si el arreglo es nulo o vacío devuelve 0.
    /// </summary>
    public static int FindNearestNotch(float current, float[] notches)
    {
        if (notches == null || notches.Length == 0) return 0;

        int best = 0;
        float bestDist = Mathf.Abs(current - notches[0]);
        for (int i = 1; i < notches.Length; i++)
        {
            float d = Mathf.Abs(current - notches[i]);
            if (d < bestDist) { bestDist = d; best = i; }
        }
        return best;
    }

    public static int FindNearestNotch(Vector2 current, Vector2[] notches)
    {
        if (notches == null || notches.Length == 0) return 0;

        int best = 0;
        float bestDist = (current - notches[0]).sqrMagnitude;
        for (int i = 1; i < notches.Length; i++)
        {
            float distance = (current - notches[i]).sqrMagnitude;
            if (distance < bestDist)
            {
                bestDist = distance;
                best = i;
            }
        }
        return best;
    }

    /// <summary>
    /// Calcula la muesca cardinal más próxima (0=Reposo, 1=Derecha, 2=Izquierda, 3=Frente, 4=Detras)
    /// a partir del vector de inclinación planar (u, v) o ángulo polar con zona muerta en reposo.
    /// </summary>
    public static int FindNearestCardinalNotch(Vector2 deflection, float deadzone = 0.035f)
    {
        if (deflection.magnitude < deadzone)
            return 0; // Reposo / Ninguna

        float angleDeg = Mathf.Atan2(deflection.y, deflection.x) * Mathf.Rad2Deg;
        if (angleDeg >= -45f && angleDeg < 45f)
            return 1; // Derecha (+X)
        if (angleDeg >= 45f && angleDeg < 135f)
            return 3; // Frente (+Y)
        if (angleDeg <= -45f && angleDeg > -135f)
            return 4; // Detrás (-Y)
        return 2; // Izquierda (-X: >= 135 o < -135)
    }
}
