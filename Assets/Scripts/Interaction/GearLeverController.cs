using UnityEngine;

/// <summary>
/// Conecta la palanca de marchas con el sistema de audio de la cabina.
/// Mapeo de muesca a Marcha en orden físico de Z local (menor a mayor):
///   Índice 0 → z=-0.16 → Tick_3 → Marcha.Tres
///   Índice 1 → z=-0.08 → Tick_2 → Marcha.Dos
///   Índice 2 → z= 0.00 → Tick_1 → Marcha.Uno
///   Índice 3 → z=+0.08 → Tick_N → Marcha.N
///   Índice 4 → z=+0.16 → Tick_R → Marcha.Reversa
/// Con dragAxis=back, empujar el mouse hacia adelante desplaza la palanca hacia z=-0.16 (Tres).
/// Solo debe adjuntarse a la palanca de Aceleración, no a la de Dirección.
/// </summary>
public class GearLeverController : MonoBehaviour
{
    [Tooltip("LeverSnapper de la palanca de marchas (Aceleración).")]
    [SerializeField] private LeverSnapper gearLever;

    private static readonly Marcha[] IndexToMarcha =
    {
        Marcha.Tres, Marcha.Dos, Marcha.Uno, Marcha.N, Marcha.Reversa
    };

    /// <summary>Referencia a la palanca de marchas asociada.</summary>
    public LeverSnapper GearLever => gearLever;

    private void Awake()
    {
        if (gearLever == null)
        {
            TryGetComponent(out gearLever);
        }
    }

    private void OnEnable()
    {
        if (gearLever != null)
            gearLever.OnLeverChanged += HandleGearChanged;
    }

    private void OnDisable()
    {
        if (gearLever != null)
            gearLever.OnLeverChanged -= HandleGearChanged;
    }

    private void HandleGearChanged(int notchIndex)
    {
        if (notchIndex < 0 || notchIndex >= IndexToMarcha.Length) return;
        CabinAudioController.Instance?.SetMarcha(GetMarchaForIndex(notchIndex));
    }

    /// <summary>
    /// Mapea un índice de muesca a Marcha según posición física del riel (z menor = marcha más alta):
    /// 0 → Tres (3), 1 → Dos (2), 2 → Uno (1), 3 → N, 4 → Reversa (R).
    /// Índices fuera de rango se clampan al extremo más cercano.
    /// </summary>
    public static Marcha GetMarchaForIndex(int notchIndex)
    {
        if (notchIndex <= 0) return Marcha.Tres;
        if (notchIndex >= IndexToMarcha.Length) return Marcha.Reversa;
        return IndexToMarcha[notchIndex];
    }

    /// <summary>Asigna y suscribe una nueva palanca de marchas por código.</summary>
    public void ConfigureGearLever(LeverSnapper lever)
    {
        if (gearLever != null && isActiveAndEnabled)
            gearLever.OnLeverChanged -= HandleGearChanged;

        gearLever = lever;

        if (gearLever != null && isActiveAndEnabled)
            gearLever.OnLeverChanged += HandleGearChanged;
    }
}
