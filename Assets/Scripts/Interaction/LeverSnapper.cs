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

    public int CurrentNotch { get; private set; }

    /// <summary>Se dispara con el índice de la nueva muesca cada vez que cambia la posición.</summary>
    public event Action<int> OnLeverChanged;

    private CabinInteractable interactable;

    private void Awake()
    {
        interactable = GetComponent<CabinInteractable>();
    }

    private void Start()
    {
        if ((notchOffsets != null && notchOffsets.Length > 0) || (planarNotchOffsets != null && planarNotchOffsets.Length > 0))
        {
            interactable = interactable != null ? interactable : GetComponent<CabinInteractable>();
            if (interactable != null)
            {
                CurrentNotch = planarNotchOffsets != null && planarNotchOffsets.Length > 0
                    ? FindNearestNotch(interactable.CurrentPlanarOffset, planarNotchOffsets)
                    : FindNearestNotch(interactable.CurrentOffset, notchOffsets);
            }
        }
    }

    /// <summary>Establece la muesca actual y sincroniza la posición física de la palanca.</summary>
    public void SetNotch(int notchIndex)
    {
        if (planarNotchOffsets != null && notchIndex >= 0 && notchIndex < planarNotchOffsets.Length)
        {
            CurrentNotch = notchIndex;
            interactable = interactable != null ? interactable : GetComponent<CabinInteractable>();
            if (interactable != null)
                interactable.SetPlanarOffset(planarNotchOffsets[notchIndex]);
        }
        else if (notchOffsets != null && notchIndex >= 0 && notchIndex < notchOffsets.Length)
        {
            CurrentNotch = notchIndex;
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
            CurrentNotch = FindNearestNotch(interactable.CurrentOffset, notchOffsets);
        }
        else
        {
            CurrentNotch = 0;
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

            int planarBest = FindNearestNotch(interactable.CurrentPlanarOffset, planarNotchOffsets);
            interactable.SetPlanarOffset(planarNotchOffsets[planarBest]);
            if (planarBest != CurrentNotch)
            {
                CurrentNotch = planarBest;
                OnLeverChanged?.Invoke(CurrentNotch);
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

        if (best != CurrentNotch)
        {
            CurrentNotch = best;
            OnLeverChanged?.Invoke(CurrentNotch);
        }
    }

    public void ConfigurePlanarNotches(Vector2[] notches)
    {
        planarNotchOffsets = notches;
        CurrentNotch = 0;
        interactable = interactable != null ? interactable : GetComponent<CabinInteractable>();
        if (interactable != null && notches != null && notches.Length > 0)
            CurrentNotch = FindNearestNotch(interactable.CurrentPlanarOffset, notches);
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
}
