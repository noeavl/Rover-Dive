using UnityEngine;

/// <summary>
/// Conecta la palanca de marchas con el sistema de audio de la cabina.
/// Mapeo de muesca a Marcha: 0=N, 1=Reversa, 2=Uno, 3=Dos, 4=Tres.
/// Solo debe adjuntarse a la palanca de Aceleración, no a la de Dirección.
/// </summary>
public class GearLeverController : MonoBehaviour
{
    [Tooltip("LeverSnapper de la palanca de marchas (Aceleración).")]
    [SerializeField] private LeverSnapper gearLever;

    private static readonly Marcha[] IndexToMarcha =
    {
        Marcha.N, Marcha.Reversa, Marcha.Uno, Marcha.Dos, Marcha.Tres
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
    /// Mapea un índice de muesca a Marcha con control seguro de límites.
    /// 0 -> N, 1 -> Reversa, 2 -> Uno, 3 -> Dos, 4 -> Tres.
    /// Valores menores o iguales a 0 devuelven N; valores mayores o iguales a 4 devuelven Tres.
    /// </summary>
    public static Marcha GetMarchaForIndex(int notchIndex)
    {
        if (notchIndex <= 0) return Marcha.N;
        if (notchIndex >= IndexToMarcha.Length) return IndexToMarcha[IndexToMarcha.Length - 1];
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
