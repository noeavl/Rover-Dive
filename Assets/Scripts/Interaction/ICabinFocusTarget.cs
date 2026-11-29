using UnityEngine;

/// <summary>
/// Instrumento de la cabina al que la vista se puede acercar para operarlo: hoy la pantalla de un
/// sensor (<see cref="SensorScreen"/>, S3-03) y el manual de papel del piloto. <see cref="CabinCameraLook"/>
/// solo conoce este contrato: acercamiento, cursor libre, barra inferior de salida y ocultación del
/// diamante de la meta funcionan igual para cualquier instrumento que lo cumpla.
///
/// <see cref="WorksWithoutPower"/> distingue el papel del equipo eléctrico: con el vehículo apagado por
/// energía 0 (S4-02) una pantalla no se abre ni se resalta, pero el manual se sigue pudiendo leer.
/// </summary>
public interface ICabinFocusTarget
{
    /// <summary>Posición de la cámara al acercarse (mundo): frente a la cara visible del instrumento.</summary>
    Vector3 FocusPosition { get; }

    /// <summary>Rotación de la cámara al acercarse (mundo): mirando de frente al instrumento.</summary>
    Quaternion FocusRotation { get; }

    /// <summary>Duración (s) del acercamiento y del alejamiento.</summary>
    float FocusTransitionDuration { get; }

    /// <summary>True mientras la retícula resalta el instrumento.</summary>
    bool IsHighlighted { get; }

    /// <summary>True si el instrumento tiene energía para funcionar (una pantalla muerta no se abre).</summary>
    bool IsPowered { get; }

    /// <summary>True si el instrumento sigue siendo utilizable con el vehículo apagado (el papel, sí).</summary>
    bool WorksWithoutPower { get; }

    /// <summary>Activa o desactiva el resaltado.</summary>
    void SetHighlighted(bool highlighted);

    /// <summary>La vista se acercó al instrumento.</summary>
    void BeginFocus();

    /// <summary>La vista se aleja del instrumento.</summary>
    void EndFocus();
}