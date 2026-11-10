/// <summary>
/// Instantánea de los efectos registrados por un sensor para un escaneo concreto.
/// Los flags *Registered indican que el dato de ese efecto fue registrado para el escaneo
/// (aunque su porcentaje sea cero); las propiedades Has*Modification distinguen los efectos
/// con valor cero (Sin Modificación) de los que sí modifican un parámetro.
/// </summary>
public class RegisteredEffects
{
    public int scanId;
    public SensorType sensorType;

    public float energyConsumptionPercentage;
    public float energyConsumptionDuration;
    public bool consumptionRegistered;

    public float attractionIncreasePercentage;
    public bool attractionRegistered;

    public float reactionIncreasePercentage;
    public bool reactionRegistered;

    public float attractionAreaModifierPercentage;
    public float attractionAreaDuration;
    public bool attractionAreaRegistered;

    public bool HasReactionModification => reactionIncreasePercentage > 0f;
    public bool HasAreaModification => attractionAreaModifierPercentage > 0f;
    public bool HasAttractionModification => attractionIncreasePercentage > 0f;
    public bool HasConsumptionModification => energyConsumptionPercentage > 0f;
}
