using System.Globalization;
using UnityEngine;

/// <summary>
/// Efecto en la pantalla del Sensor Frente (S3-04): indicador numérico de distancia, una línea
/// punteada por oruga que crece en tiempo real, la marca de resultado de cada línea (X roja al
/// chocar, palomita verde si recorre todo sin chocar) y el botón que se mantiene pulsado.
/// Solo lee el estado de <see cref="FrontSensorMinigame"/>; no tiene lógica de juego.
/// </summary>
public class FrontSensorScreenView : MonoBehaviour
{
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [SerializeField] private FrontSensorMinigame minigame;
    [Tooltip("Pantalla a la que pertenece la vista. Vacío = se busca en los padres.")]
    [SerializeField] private SensorScreen screen;
    [SerializeField] private TextMesh distanceText;
    [SerializeField] private GameObject[] leftDots;
    [SerializeField] private GameObject[] rightDots;
    [SerializeField] private GameObject leftBlockedMark;
    [SerializeField] private GameObject leftClearMark;
    [SerializeField] private GameObject rightBlockedMark;
    [SerializeField] private GameObject rightClearMark;
    [SerializeField] private Renderer buttonRenderer;

    [Tooltip("Raíz del panel de trazado del Sensor Frente. Se oculta al desenfocar.")]
    [SerializeField] private GameObject tracePanel;

    [Tooltip("Altura local del inicio de las líneas (0 m, frente del vehículo).")]
    [SerializeField] private float traceBottomY = -0.16f;

    [Tooltip("Altura local del final de las líneas (distancia máxima).")]
    [SerializeField] private float traceTopY = 0.09f;

    [SerializeField, ColorUsage(false, true)] private Color buttonIdleEmission = new Color(0.35f, 0.22f, 0.02f);
    [SerializeField, ColorUsage(false, true)] private Color buttonHeldEmission = new Color(1.6f, 1.0f, 0.1f);

    private MaterialPropertyBlock block;

    /// <summary>Minijuego cuyo estado se dibuja.</summary>
    public FrontSensorMinigame Minigame => minigame;

    /// <summary>Texto actual del indicador de distancia.</summary>
    public string DistanceLabel => distanceText != null ? distanceText.text : string.Empty;

    /// <summary>Conecta las piezas visuales (pantallas creadas por código).</summary>
    public void Configure(
        FrontSensorMinigame target,
        TextMesh distance,
        GameObject[] left,
        GameObject[] right,
        GameObject leftBlocked,
        GameObject leftClear,
        GameObject rightBlocked,
        GameObject rightClear,
        Renderer button,
        GameObject panel,
        float bottomY,
        float topY)
    {
        minigame = target;
        distanceText = distance;
        leftDots = left;
        rightDots = right;
        leftBlockedMark = leftBlocked;
        leftClearMark = leftClear;
        rightBlockedMark = rightBlocked;
        rightClearMark = rightClear;
        buttonRenderer = button;
        tracePanel = panel;
        traceBottomY = bottomY;
        traceTopY = topY;
        Refresh();
    }

    /// <summary>Cantidad de puntos visibles de la línea de la oruga indicada.</summary>
    public int VisibleDotCount(FrontTrack track)
    {
        GameObject[] dots = track == FrontTrack.Left ? leftDots : rightDots;
        int count = 0;
        if (dots == null)
        {
            return count;
        }

        foreach (GameObject dot in dots)
        {
            if (dot != null && dot.activeSelf)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>True si la marca X (choque) de la oruga indicada está visible.</summary>
    public bool IsBlockedMarkVisible(FrontTrack track)
    {
        GameObject mark = track == FrontTrack.Left ? leftBlockedMark : rightBlockedMark;
        return mark != null && mark.activeSelf;
    }

    /// <summary>True si la palomita (recorrido libre) de la oruga indicada está visible.</summary>
    public bool IsClearMarkVisible(FrontTrack track)
    {
        GameObject mark = track == FrontTrack.Left ? leftClearMark : rightClearMark;
        return mark != null && mark.activeSelf;
    }

    /// <summary>Redibuja la pantalla con el estado actual del minijuego.</summary>
    public void Refresh()
    {
        // Apagado por energía 0 o pantalla sin foco: se queda a oscuras (S4-02, S5-20).
        if (!IsPowered || !IsFocused)
        {
            Blank();
            return;
        }

        if (tracePanel != null && !tracePanel.activeSelf)
            tracePanel.SetActive(true);

        if (minigame == null)
        {
            return;
        }

        float max = minigame.MaxDistance;
        if (distanceText != null)
        {
            // Sin rótulo: el número con su unidad se lee solo y deja el panel limpio (S3-04).
            distanceText.text = minigame.CurrentDistance.ToString("0.0", CultureInfo.InvariantCulture) + " m";
        }

        DrawTrace(minigame.LeftTrace, leftDots, leftBlockedMark, leftClearMark, max);
        DrawTrace(minigame.RightTrace, rightDots, rightBlockedMark, rightClearMark, max);
        DrawButton();
    }

    private void LateUpdate()
    {
        Refresh();
    }

    /// <summary>Pantalla a la que pertenece la vista (se resuelve sola si queda vacía).</summary>
    private SensorScreen Screen => screen != null ? screen : (screen = GetComponentInParent<SensorScreen>());

    private bool IsPowered
    {
        get
        {
            SensorScreen owner = Screen;
            return owner == null || owner.IsPowered;
        }
    }

    private bool IsFocused
    {
        get
        {
            SensorScreen owner = Screen;
            return owner == null || owner.IsFocused;
        }
    }

    /// <summary>Apaga todo lo que dibuja la pantalla, el botón del minijuego incluido.</summary>
    private void Blank()
    {
        if (tracePanel != null)
            tracePanel.SetActive(false);

        if (distanceText != null) distanceText.text = string.Empty;

        HideAll(leftDots);
        HideAll(rightDots);
        Hide(leftBlockedMark);
        Hide(leftClearMark);
        Hide(rightBlockedMark);
        Hide(rightClearMark);

        if (buttonRenderer != null)
        {
            if (block == null) block = new MaterialPropertyBlock();
            block.SetColor(EmissionColorId, Color.black);
            buttonRenderer.SetPropertyBlock(block);
        }
    }

    private static void HideAll(GameObject[] objects)
    {
        if (objects == null) return;
        foreach (GameObject target in objects) Hide(target);
    }

    private static void Hide(GameObject target)
    {
        if (target != null && target.activeSelf) target.SetActive(false);
    }

    private void DrawTrace(TrackTrace trace, GameObject[] dots, GameObject blockedMark, GameObject clearMark, float max)
    {
        bool hasTrace = trace.Result != TrackTraceResult.None;

        if (dots != null && dots.Length > 0)
        {
            float spacing = max / dots.Length;
            for (int i = 0; i < dots.Length; i++)
            {
                if (dots[i] != null)
                {
                    dots[i].SetActive(hasTrace && spacing * (i + 1) <= trace.Length + 1e-3f);
                }
            }
        }

        PlaceMark(blockedMark, trace.Result == TrackTraceResult.Blocked, trace.Length, max);
        PlaceMark(clearMark, trace.Result == TrackTraceResult.Clear, trace.Length, max);
    }

    private void PlaceMark(GameObject mark, bool visible, float length, float max)
    {
        if (mark == null)
        {
            return;
        }

        mark.SetActive(visible);
        if (!visible)
        {
            return;
        }

        Vector3 position = mark.transform.localPosition;
        position.y = DistanceToY(length, max);
        mark.transform.localPosition = position;
    }

    private void DrawButton()
    {
        if (buttonRenderer == null)
        {
            return;
        }

        if (block == null)
        {
            block = new MaterialPropertyBlock();
        }

        Color emission = minigame.IsHolding
            ? buttonHeldEmission
            : minigame.IsActive ? buttonIdleEmission : Color.black;
        block.SetColor(EmissionColorId, emission);
        buttonRenderer.SetPropertyBlock(block);
    }

    private float DistanceToY(float distance, float max)
    {
        float t = max > 0f ? Mathf.Clamp01(distance / max) : 0f;
        return Mathf.Lerp(traceBottomY, traceTopY, t);
    }
}
