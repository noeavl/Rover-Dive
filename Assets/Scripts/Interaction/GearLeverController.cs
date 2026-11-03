using UnityEngine;

/// <summary>
/// Conecta la palanca de marchas con el sistema de audio de la cabina.
/// Mapeo de muesca a Marcha en orden físico: 0=Reversa, 1=N, 2=Uno, 3=Dos, 4=Tres.
/// Solo debe adjuntarse a la palanca de Aceleración, no a la de Dirección.
/// </summary>
public class GearLeverController : MonoBehaviour
{
    [Tooltip("LeverSnapper de la palanca de marchas (Aceleración).")]
    [SerializeField] private LeverSnapper gearLever;

    private static readonly Marcha[] IndexToMarcha =
    {
        Marcha.Reversa, Marcha.N, Marcha.Uno, Marcha.Dos, Marcha.Tres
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
        var audio = CabinAudioController.Instance;
        if (audio != null)
        {
            audio.SetMarcha(GetMarchaForIndex(notchIndex));
        }
    }

    /// <summary>
    /// Mapea un índice de muesca a Marcha en orden físico (de menor a mayor desplazamiento):
    /// 0 -> Reversa (R), 1 -> Neutral (N), 2 -> Uno (1), 3 -> Dos (2), 4 -> Tres (3).
    /// Si el índice es menor a 0 o está fuera del rango conocido, devuelve de forma segura Marcha.N.
    /// </summary>
    public static Marcha GetMarchaForIndex(int notchIndex)
    {
        if (notchIndex < 0 || notchIndex >= IndexToMarcha.Length)
        {
            return Marcha.N;
        }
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
