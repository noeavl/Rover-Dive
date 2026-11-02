using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Componente raíz de la consola de palanca de cambios (GearLeverConsole).
/// Decora la consola con [ExecuteAlways] y [SelectionBase] para evitar desarmar las piezas hijas al hacer clic en Scene View,
/// bloquea la palanca móvil rígidamente dentro de su riel físico (0, 0.05, z) y dibuja la guía visual
/// y las muescas de marcha mediante Gizmos.
/// </summary>
[ExecuteAlways]
[SelectionBase]
[DisallowMultipleComponent]
public class GearLeverConsole : MonoBehaviour
{
    /// <summary>
    /// Anclaje local base de la ranura de la palanca respecto a la consola raíz.
    /// </summary>
    public static readonly Vector3 SlotLocalAnchor = new Vector3(0f, 0.05f, 0f);

    /// <summary>
    /// Desplazamientos por defecto de las 5 muescas físicas (R, N, 1, 2, 3) sobre el riel.
    /// </summary>
    public static readonly float[] DefaultNotches = { -0.16f, -0.08f, 0.00f, 0.08f, 0.16f };

    private const float RailMinOffset = -0.18f;
    private const float RailMaxOffset = 0.18f;

    private static readonly string[] NotchLabels = { "R", "N", "1", "2", "3" };

    [Header("Referencias")]
    [Tooltip("Referencia al componente CabinInteractable de la palanca móvil.")]
    [SerializeField] private CabinInteractable movingLever;

    [Header("Muescas Físicas")]
    [Tooltip("Desplazamientos en Z de las 5 muescas físicas (R, N, 1, 2, 3) sobre el riel.")]
    [SerializeField] private float[] notchOffsets = { -0.16f, -0.08f, 0.00f, 0.08f, 0.16f };

    /// <summary>
    /// Componente interactuable de la palanca móvil.
    /// </summary>
    public CabinInteractable MovingLever
    {
        get => movingLever;
        set => movingLever = value;
    }

    /// <summary>
    /// Arreglo de posiciones locales en Z correspondientes a cada muesca de marcha.
    /// </summary>
    public float[] NotchOffsets => notchOffsets;

    /// <summary>
    /// Asegura el bloqueo jerárquico, rotación identidad, escala unitaria y anclaje al riel
    /// de la palanca móvil en cada frame (tanto en modo edición como en ejecución).
    /// </summary>
    public void LateUpdate()
    {
        EnforceHierarchicalLock();
    }

    /// <summary>
    /// Valida y asegura en el editor que la palanca móvil permanezca perfectamente
    /// emparentada, alineada y anclada a la ranura física de la consola.
    /// </summary>
    public void OnValidate()
    {
        EnforceHierarchicalLock();
    }

    /// <summary>
    /// Aplica estrictamente las restricciones físicas y jerárquicas: emparentamiento a la consola,
    /// rotación identidad, escala unitaria, alineación en X e Y al riel y preservación del eje Z de marchas.
    /// </summary>
    public void EnforceHierarchicalLock()
    {
        if (movingLever == null)
        {
            movingLever = GetComponentInChildren<CabinInteractable>();
        }

        if (movingLever != null)
        {
            if (movingLever.transform.parent != this.transform)
            {
                movingLever.transform.SetParent(this.transform, false);
            }

            float preservedZ = movingLever.transform.localPosition.z;
            float clampedZ = Mathf.Clamp(preservedZ, RailMinOffset, RailMaxOffset);

            movingLever.AnchorLocalPosition = SlotLocalAnchor;
            movingLever.transform.localRotation = Quaternion.identity;
            movingLever.transform.localScale = Vector3.one;
            movingLever.transform.localPosition = new Vector3(SlotLocalAnchor.x, SlotLocalAnchor.y, clampedZ);
        }
    }

    /// <summary>
    /// Dibuja en Scene View la trayectoria del riel y la ubicación de las muescas físicas
    /// calculadas en espacio de mundo cuando la consola o sus piezas están seleccionadas.
    /// </summary>
    public void OnDrawGizmosSelected()
    {
        // 1. Riel físico central (Línea cian a lo largo del eje Z local)
        Vector3 localStart = SlotLocalAnchor + Vector3.forward * RailMinOffset;
        Vector3 localEnd = SlotLocalAnchor + Vector3.forward * RailMaxOffset;

        Vector3 worldStart = transform.TransformPoint(localStart);
        Vector3 worldEnd = transform.TransformPoint(localEnd);

        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(worldStart, worldEnd);

        // 2. Muescas físicas fijas
        if (notchOffsets != null)
        {
            for (int i = 0; i < notchOffsets.Length; i++)
            {
                float z = notchOffsets[i];
                Vector3 notchLocal = SlotLocalAnchor + Vector3.forward * z;
                Vector3 notchWorld = transform.TransformPoint(notchLocal);

                Gizmos.color = Color.yellow;
                Gizmos.DrawWireSphere(notchWorld, 0.012f);

#if UNITY_EDITOR
                string label = (NotchLabels != null && i < NotchLabels.Length) ? NotchLabels[i] : i.ToString();
                Handles.color = Color.white;
                Handles.Label(notchWorld + transform.up * 0.02f, label);
#endif
            }
        }
    }
}
