using UnityEngine;

/// <summary>
/// Dibuja un contorno tipo cell-shading alrededor de los renderers de un GameObject.
/// Se activa con <see cref="SetOutline"/>(true/false) —típicamente desde CabinCameraLook o SensorScreen—
/// y clona los meshes originales con un material de outline (cull front, expandido), sin tocar los
/// materiales base. Se destruye automáticamente con el GameObject.
/// </summary>
[DisallowMultipleComponent]
public class OutlineHighlighter : MonoBehaviour
{
    [Tooltip("Color del contorno (HDR para que brille con bloom si está en la cámara).")]
    [SerializeField, ColorUsage(false, true)] private Color outlineColor = new Color(0.6f, 2.0f, 2.8f, 1f);

    [Tooltip("Grosor del contorno (se expande en espacio de vista).")]
    [SerializeField, Range(0.001f, 0.15f)] private float outlineWidth = 0.05f;

    [Tooltip("Renderers a contornear. Vacío = todos los hijos.")]
    [SerializeField] private Renderer[] targetRenderers;

    private Material outlineMaterial;
    private GameObject[] outlineObjects;
    private bool isOn;

    /// <summary>Activa o desactiva el contorno.</summary>
    public void SetOutline(bool on)
    {
        if (isOn == on) return;
        isOn = on;

        if (outlineObjects != null)
        {
            foreach (GameObject go in outlineObjects)
            {
                if (go != null) go.SetActive(on);
            }
        }
    }

    private void Awake()
    {
        BuildOutline();
    }

    private void BuildOutline()
    {
        // Shader de outline: cull front (solo caras traseras), expandir vértices en espacio de vista.
        Shader shader = Shader.Find("RoverDive/OutlineOnly");
        if (shader == null)
        {
            // Fallback: si el shader no está, no crear nada (no romper el juego).
            Debug.LogWarning("OutlineHighlighter: Shader 'RoverDive/OutlineOnly' no encontrado.", this);
            return;
        }

        outlineMaterial = new Material(shader);
        outlineMaterial.SetColor("_OutlineColor", outlineColor);
        outlineMaterial.SetFloat("_OutlineWidth", outlineWidth);

        Renderer[] sources = GetTargetRenderers();
        outlineObjects = new GameObject[sources.Length];

        for (int i = 0; i < sources.Length; i++)
        {
            MeshFilter mf = sources[i].GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;

            GameObject outlineGO = new GameObject($"{sources[i].name}_Outline");
            outlineGO.transform.SetParent(sources[i].transform, false);
            outlineGO.transform.localPosition = Vector3.zero;
            outlineGO.transform.localRotation = Quaternion.identity;
            outlineGO.transform.localScale = Vector3.one;

            MeshFilter omf = outlineGO.AddComponent<MeshFilter>();
            omf.sharedMesh = mf.sharedMesh;

            MeshRenderer omr = outlineGO.AddComponent<MeshRenderer>();
            omr.sharedMaterial = outlineMaterial;
            omr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            omr.receiveShadows = false;
            omr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            omr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

            outlineObjects[i] = outlineGO;
            outlineGO.SetActive(false);
        }
    }

    private Renderer[] GetTargetRenderers()
    {
        if (targetRenderers != null && targetRenderers.Length > 0)
            return targetRenderers;

        return GetComponentsInChildren<Renderer>();
    }

    private void OnDestroy()
    {
        if (outlineMaterial != null)
        {
            if (Application.isPlaying)
                Destroy(outlineMaterial);
            else
                DestroyImmediate(outlineMaterial);
        }
    }

    /// <summary>Configura el color del contorno en runtime.</summary>
    public void SetOutlineColor(Color color)
    {
        outlineColor = color;
        if (outlineMaterial != null)
            outlineMaterial.SetColor("_OutlineColor", color);
    }

    /// <summary>
    /// Fija los renderers que se contornean y reconstruye el contorno. Lo usan los objetos creados por
    /// código (el manual del piloto), que no pueden serializar <c>targetRenderers</c> desde el Inspector.
    /// </summary>
    public void Configure(Renderer[] renderers)
    {
        if (outlineObjects != null)
        {
            foreach (GameObject outlineObject in outlineObjects)
            {
                if (outlineObject == null)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    Destroy(outlineObject);
                }
                else
                {
                    DestroyImmediate(outlineObject);
                }
            }
        }

        outlineObjects = null;
        targetRenderers = renderers;
        isOn = false;
        BuildOutline();
    }
}