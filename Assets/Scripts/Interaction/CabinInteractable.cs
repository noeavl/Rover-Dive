using UnityEngine;

/// <summary>
/// Marca un objeto de la cabina como interactuable (palancas, manivelas, pantallas...).
/// Cuando la mira central lo apunta, se resalta con un brillo de emisión. El objeto necesita un Collider.
/// Se puede arrastrar sobre un único eje (ver Drag);
/// el clic y la suspensión de cámara los gestiona CabinCameraLook. Qué hace el objeto al moverse va en S2-01/S2-02.
/// </summary>
public class CabinInteractable : MonoBehaviour
{
    [Tooltip("Color de emisión que se aplica mientras el objeto está resaltado.")]
    [SerializeField, ColorUsage(false, true)] private Color highlightColor = new Color(0.4f, 1.2f, 1.6f);

    [Header("Drag")]
    [Tooltip("Eje local (respecto al padre) sobre el que se mueve el objeto al arrastrarlo.")]
    [SerializeField] private Vector3 dragAxis = Vector3.up;

    [Tooltip("Desplazamiento mínimo y máximo (metros) respecto a la posición inicial, sobre el eje.")]
    [SerializeField] private float minOffset = -0.1f;
    [SerializeField] private float maxOffset = 0.1f;

    [Tooltip("Metros de desplazamiento por píxel de movimiento del mouse a lo largo del eje en pantalla.")]
    [SerializeField] private float dragSensitivity = 0.002f;

    [Tooltip("Desplazamiento inicial sobre el eje (metros) respecto a la posición base.")]
    [SerializeField] private float initialOffset = 0f;

    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private Renderer[] renderers;
    private MaterialPropertyBlock block;
    private Vector3 startLocalPosition;
    private float offset;

    /// <summary>Desplazamiento actual sobre el eje (metros). Solo lectura.</summary>
    public float CurrentOffset => offset;

    /// <summary>Desplazamiento inicial sobre el eje.</summary>
    public float InitialOffset
    {
        get => initialOffset;
        set => initialOffset = value;
    }

    /// <summary>Eje de arrastre normalizado (espacio local del padre). Solo lectura.</summary>
    public Vector3 DragAxis => dragAxis.sqrMagnitude > 0f ? dragAxis.normalized : Vector3.up;

    private void Awake()
    {
        dragAxis = dragAxis.sqrMagnitude > 0f ? dragAxis.normalized : Vector3.up;
        startLocalPosition = transform.localPosition - dragAxis * initialOffset;
        offset = initialOffset;

        renderers = GetComponentsInChildren<Renderer>();
        block = new MaterialPropertyBlock();

        // La emisión en URP Lit requiere la keyword activa; con color negro no cambia el aspecto.
        foreach (Renderer r in renderers)
            foreach (Material m in r.sharedMaterials)
                if (m != null)
                    m.EnableKeyword("_EMISSION");
    }

    /// <summary>
    /// Mueve el objeto a lo largo de su eje según el delta del mouse (en píxeles).
    /// Convierte el eje al espacio de la cámara para que los ejes con componente en profundidad (+Z hacia la escena)
    /// respondan intuitivamente al movimiento vertical del mouse (empujar el mouse adelante avanza el objeto).
    /// </summary>
    public void Drag(Vector2 mouseDelta, Camera cam)
    {
        Transform parent = transform.parent;
        Vector3 worldAxis = parent != null ? parent.TransformDirection(dragAxis) : dragAxis;

        Vector3 camAxis = cam.transform.InverseTransformDirection(worldAxis);

        Vector2 screenDir;
        if (Mathf.Abs(camAxis.z) > Mathf.Abs(camAxis.y))
        {
            screenDir = new Vector2(camAxis.x, Mathf.Sign(camAxis.z) * Mathf.Abs(camAxis.z) + camAxis.y);
        }
        else
        {
            screenDir = new Vector2(camAxis.x, camAxis.y);
        }

        if (screenDir.sqrMagnitude < 1e-6f)
            return;

        float pixels = Vector2.Dot(mouseDelta, screenDir.normalized);
        offset = Mathf.Clamp(offset + pixels * dragSensitivity, minOffset, maxOffset);
        transform.localPosition = startLocalPosition + dragAxis * offset;
    }

    /// <summary>Configura el drag por código (objetos creados en runtime). Llamar justo tras AddComponent.</summary>
    public void ConfigureDrag(Vector3 axis, float min, float max, float startOffset = 0f)
    {
        dragAxis = axis.sqrMagnitude > 0f ? axis.normalized : Vector3.up;
        minOffset = min;
        maxOffset = max;
        initialOffset = startOffset;
        offset = startOffset;
        startLocalPosition = transform.localPosition - dragAxis * initialOffset;
    }

    /// <summary>Configura el color de resaltado de emisión.</summary>
    public void SetHighlightColor(Color color)
    {
        highlightColor = color;
    }

    /// <summary>Establece y sincroniza el offset y posición local (usado por LeverSnapper).</summary>
    public void SetOffset(float newOffset)
    {
        offset = Mathf.Clamp(newOffset, minOffset, maxOffset);
        transform.localPosition = startLocalPosition + dragAxis * offset;
    }

    /// <summary>Configura las muescas por código si el objeto tiene LeverSnapper.</summary>
    public void ConfigureNotches(float[] notches)
    {
        if (TryGetComponent<LeverSnapper>(out var snapper))
        {
            snapper.ConfigureNotches(notches);
        }
    }

    public void SetHighlighted(bool highlighted)
    {
        block.SetColor(EmissionColorId, highlighted ? highlightColor : Color.black);

        foreach (Renderer r in renderers)
            r.SetPropertyBlock(block);
    }
}
