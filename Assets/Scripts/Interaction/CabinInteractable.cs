using UnityEngine;

/// <summary>
/// Marca un objeto de la cabina como interactuable (palancas, manivelas, pantallas...).
/// Cuando la mira central lo apunta, se resalta con un brillo de emisión. El objeto necesita un Collider.
/// La lógica de clic y arrastre se añadirá en S1-04.
/// </summary>
public class CabinInteractable : MonoBehaviour
{
    [Tooltip("Color de emisión que se aplica mientras el objeto está resaltado.")]
    [SerializeField, ColorUsage(false, true)] private Color highlightColor = new Color(0.4f, 1.2f, 1.6f);

    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private Renderer[] renderers;
    private MaterialPropertyBlock block;

    private void Awake()
    {
        renderers = GetComponentsInChildren<Renderer>();
        block = new MaterialPropertyBlock();

        // La emisión en URP Lit requiere la keyword activa; con color negro no cambia el aspecto.
        foreach (Renderer r in renderers)
            foreach (Material m in r.sharedMaterials)
                m.EnableKeyword("_EMISSION");
    }

    public void SetHighlighted(bool highlighted)
    {
        block.SetColor(EmissionColorId, highlighted ? highlightColor : Color.black);

        foreach (Renderer r in renderers)
            r.SetPropertyBlock(block);
    }
}
