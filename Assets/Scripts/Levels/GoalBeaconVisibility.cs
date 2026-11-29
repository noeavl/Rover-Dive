using System;
using UnityEngine;

/// <summary>
/// Prioridad visual del diamante de la meta (GDD 17.3, decisión del PM del 29/11/2026): mientras la vista
/// está dentro de la pantalla de un sensor o de su minijuego, el marcador desaparece; fuera de ella se ve
/// completo. Así la información y los elementos interactivos del instrumento siempre tienen prioridad, sin
/// desplazar el diamante a otro punto de la pantalla ni atenuarlo en la vista normal de la cabina.
/// </summary>
[DisallowMultipleComponent]
public class GoalBeaconVisibility : MonoBehaviour
{
    [Tooltip("Diamante al que gobierna. Vacío = el de este mismo GameObject.")]
    [SerializeField] private GoalBeacon beacon;

    private Func<bool> viewIsFocused = DefaultViewIsFocused;

    /// <summary>1 = el diamante se ve entero; 0 = la vista está dentro de un instrumento.</summary>
    public float Visibility { get; private set; } = 1f;

    /// <summary>True mientras el marcador se oculta porque hay una pantalla de sensor delante.</summary>
    public bool HiddenByFocus { get; private set; }

    /// <summary>
    /// Consulta de foco de la vista. Por defecto pregunta a las <see cref="CabinCameraLook"/> de la escena
    /// si el jugador está dentro de una pantalla; inyectable para probar el comportamiento sin cabina.
    /// </summary>
    public Func<bool> ViewIsFocused
    {
        get => viewIsFocused;
        set => viewIsFocused = value ?? DefaultViewIsFocused;
    }

    /// <summary>Añade el componente al diamante (lo reusa si ya está) y lo deja gobernando ese diamante.</summary>
    public static GoalBeaconVisibility Attach(GoalBeacon beacon)
    {
        GoalBeaconVisibility visibility = beacon.GetComponent<GoalBeaconVisibility>();
        if (visibility == null)
        {
            visibility = beacon.gameObject.AddComponent<GoalBeaconVisibility>();
        }

        visibility.Configure(beacon);
        return visibility;
    }

    /// <summary>Fija el diamante gobernado y recalcula. Nulo = el del propio GameObject.</summary>
    public void Configure(GoalBeacon target)
    {
        beacon = target != null ? target : GetComponent<GoalBeacon>();
        Refresh();
    }

    /// <summary>Recalcula si el marcador debe verse y lo aplica al diamante.</summary>
    public void Refresh()
    {
        if (beacon == null)
        {
            beacon = GetComponent<GoalBeacon>();
        }

        if (beacon == null)
        {
            Visibility = 1f;
            HiddenByFocus = false;
            return;
        }

        HiddenByFocus = ViewIsFocused();
        Visibility = HiddenByFocus ? 0f : 1f;
        beacon.SetVisibility(Visibility);
    }

    private void LateUpdate()
    {
        Refresh();
    }

    private static bool DefaultViewIsFocused()
    {
        foreach (CabinCameraLook look in FindObjectsByType<CabinCameraLook>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (look != null && look.IsAtScreen)
            {
                return true;
            }
        }

        return false;
    }
}