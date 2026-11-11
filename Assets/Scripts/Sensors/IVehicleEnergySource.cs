/// <summary>
/// Puerto por el que los sensores descuentan energía del vehículo (S3-02, GDD 16.8.1)
/// sin depender de la implementación interna del sistema de energía.
/// </summary>
public interface IVehicleEnergySource
{
    /// <summary>Energía restante del vehículo (unidades).</summary>
    float CurrentEnergy { get; }

    /// <summary>
    /// «Ratio de consumo actual» de referencia (unidades por segundo) sobre el que se
    /// calculan los porcentajes de consumo de los sensores. Base del GDD: 3 u/s.
    /// </summary>
    float CurrentConsumptionRatio { get; }

    /// <summary>
    /// Descuenta la cantidad indicada de energía y retorna la cantidad realmente descontada
    /// (nunca más que la energía restante; 0 para cantidades no positivas).
    /// </summary>
    float ConsumeEnergy(float amount);
}
