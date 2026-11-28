using UnityEngine;

/// <summary>
/// Expone al contrato el máximo de Atracción del vehículo según su Marcha (S5-01, Escenario 3): lee
/// <see cref="VehicleMovementController.CurrentMarcha"/> y, cuando cambia, fija el máximo con
/// <see cref="AttractionBody.SetMax"/>. La cantidad no salta: se acerca al nuevo máximo 1 unidad cada 2 s.
/// Los máximos salen de <c>StreamingAssets/Config/Attraction/Vehiculo.json</c> (<c>gearMaxAttraction</c>;
/// GDD: Marcha 2 = 30, Marcha 3 = 72). No toca el movimiento ni la energía del vehículo.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(AttractionBody))]
public class VehicleAttractionGear : MonoBehaviour
{
    private AttractionBody body;
    private VehicleMovementController movement;
    private bool hasGear;
    private Marcha lastGear;

    public AttractionBody Body => body != null ? body : (body = GetComponent<AttractionBody>());

    private VehicleMovementController Movement =>
        movement != null ? movement : (movement = GetComponent<VehicleMovementController>());

    private void Update()
    {
        if (Movement != null)
        {
            ApplyGear(Movement.CurrentMarcha);
        }
    }

    /// <summary>Fija el máximo de la Marcha indicada si cambió desde la última vez. Devuelve el máximo vigente.</summary>
    public int ApplyGear(Marcha gear)
    {
        if (Body == null || Body.Config == null)
        {
            return 0;
        }

        if (!hasGear || gear != lastGear)
        {
            hasGear = true;
            lastGear = gear;
            Body.SetMax(Body.Config.MaxForGear(gear.ToString()));
        }

        return Body.BaseMax;
    }
}
