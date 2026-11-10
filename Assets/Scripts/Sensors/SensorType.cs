/// <summary>
/// Identificador de los cuatro sensores base del vehículo según el GDD de Rover Dive (sección 16.8.3):
/// - Izquierdo: Sonar lateral de impulsos.
/// - Frente: Radar direccional de largo alcance.
/// - Derecho: Scanner electromagnético pasivo.
/// - Trasero: Sensor Doppler de proximidad.
/// </summary>
public enum SensorType
{
    Izquierdo,
    Frente,
    Derecho,
    Trasero
}
