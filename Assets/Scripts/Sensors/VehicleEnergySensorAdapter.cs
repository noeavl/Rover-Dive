/// <summary>
/// Adaptador del puerto <see cref="IVehicleEnergySource"/> sobre el sistema de energía de S2-03.
/// Solo usa la API pública de <see cref="VehicleEnergyController"/>, de modo que el consumo por
/// marcha y su lógica interna quedan intactos (Regla 1 de S3-02).
/// </summary>
public sealed class VehicleEnergySensorAdapter : IVehicleEnergySource
{
    /// <summary>Ratio base del GDD 16.8.1 (12 u/s, ajustado en S6-10) usado cuando el controlador no tiene ajustes.</summary>
    public const float FallbackConsumptionRatio = 12f;

    private readonly VehicleEnergyController controller;

    public VehicleEnergySensorAdapter(VehicleEnergyController controller)
    {
        this.controller = controller;
    }

    /// <summary>Controlador de energía adaptado (puede ser null o estar destruido).</summary>
    public VehicleEnergyController Controller => controller;

    /// <inheritdoc/>
    public float CurrentEnergy => controller != null ? controller.CurrentEnergy : 0f;

    /// <inheritdoc/>
    public float CurrentConsumptionRatio =>
        controller != null && controller.Settings != null
            ? controller.Settings.BaseConsumptionRate
            : FallbackConsumptionRatio;

    /// <inheritdoc/>
    public float ConsumeEnergy(float amount)
    {
        return controller != null ? controller.ConsumeExternal(amount) : 0f;
    }
}
