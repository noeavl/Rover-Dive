using UnityEngine;

/// <summary>
/// Recuadro de destino de las figuras del minijuego del Sensor Frente: «Cuadrados» a la izquierda y
/// «Triángulos» a la derecha. El minijuego recibe el collider (el clic se resuelve por raycast) y la
/// vista el renderer y el transform, para iluminarlo y saber dónde se dibuja.
/// </summary>
public sealed class ShapeBox
{
    public ShapeBox(ShapeKind kind)
    {
        Kind = kind;
    }

    /// <summary>Forma que acepta este recuadro.</summary>
    public ShapeKind Kind { get; }

    /// <summary>Collider que recibe el clic sobre el recuadro.</summary>
    public Collider Collider { get; set; }

    /// <summary>Transform del recuadro en el panel de la pantalla.</summary>
    public Transform Transform { get; set; }

    /// <summary>Renderer del recuadro (la vista lo ilumina mientras el intento está activo).</summary>
    public Renderer Renderer { get; set; }
}