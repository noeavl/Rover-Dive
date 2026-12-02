using UnityEngine;

/// <summary>
/// Configuración de energía del vehículo y multiplicadores de consumo por marcha.
/// </summary>
[CreateAssetMenu(fileName = "VehicleEnergySettings", menuName = "Rover-Dive/Vehicle/Energy Settings")]
public class VehicleEnergySettings : ScriptableObject
{
    [Header("Energía Base")]
    [Tooltip("Energía inicial de la batería del rover (MJ o unidades arbitrarias).")]
    [SerializeField] private float initialEnergy = 1000f;

    [Tooltip("Tasa base de consumo de energía por segundo cuando el motor está activo (12 u/s; ajustada en S6-10 para que la manivela forme parte del viaje).")]
    [SerializeField] private float baseConsumptionRate = 12f;

    [Header("Multiplicadores de Consumo por Marcha")]
    [Tooltip("Multiplicador de consumo en Marcha 1 (40%).")]
    [SerializeField] private float multiplierUno = 0.4f;

    [Tooltip("Multiplicador de consumo en Marcha 2 (60%).")]
    [SerializeField] private float multiplierDos = 0.6f;

    [Tooltip("Multiplicador de consumo en Marcha 3 (140%).")]
    [SerializeField] private float multiplierTres = 1.4f;

    [Tooltip("Multiplicador de consumo en Reversa (250%).")]
    [SerializeField] private float multiplierReversa = 2.5f;

    public float InitialEnergy => initialEnergy;
    public float BaseConsumptionRate => baseConsumptionRate;

    public float GetConsumptionMultiplier(Marcha marcha) => marcha switch
    {
        Marcha.N => 0f,
        Marcha.Uno => multiplierUno,
        Marcha.Dos => multiplierDos,
        Marcha.Tres => multiplierTres,
        Marcha.Reversa => multiplierReversa,
        _ => 0f
    };
}
