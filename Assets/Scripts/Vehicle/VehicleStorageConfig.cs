using System;

/// <summary>
/// Parámetros de los tanques del vehículo («Almacenamiento del Vehículo», GDD 16.8.1) que el equipo
/// puede calibrar sin recompilar. Se carga desde un JSON externo en StreamingAssets mediante
/// <see cref="VehicleStorageConfigLoader"/>, igual que la configuración de los sensores (S3-01).
///
/// S4-01 solo define la restauración de energía por giro de la manivela; el oxígeno (S4-03) añadirá
/// aquí sus propios campos, tal como el GDD 16.1 agrupa ambos tanques en «Vehiculo_Almacenamiento.cfg».
/// </summary>
[Serializable]
public class VehicleStorageConfig
{
    /// <summary>Unidades de energía restauradas por cada giro completo de la manivela (GDD 16.8.1: 74).</summary>
    public const float DefaultEnergyPerTurn = 74f;

    public float energyPerTurn = DefaultEnergyPerTurn;

    /// <summary>Valores por defecto del GDD, usados cuando el archivo externo falta o es ilegible.</summary>
    public static VehicleStorageConfig CreateDefault()
    {
        return new VehicleStorageConfig
        {
            energyPerTurn = DefaultEnergyPerTurn
        };
    }
}
