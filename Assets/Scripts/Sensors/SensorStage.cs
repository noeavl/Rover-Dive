/// <summary>
/// Etapas del ciclo de vida común de un sensor base.
/// - Inactive: el sensor no está ejecutando ningún escaneo (estado de reposo).
/// - MinigameInProgress: el sensor está resolviendo su minijuego asociado.
/// - ExteriorInformation: el sensor muestra información exterior y aplica sus efectos.
/// - Completed: valor de interfaz reservado para completitud explícita; el reposo tras
///   completar un escaneo es <see cref="Inactive"/>.
/// </summary>
public enum SensorStage
{
    Inactive,
    MinigameInProgress,
    ExteriorInformation,
    Completed
}
