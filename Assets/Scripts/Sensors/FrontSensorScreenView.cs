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
    [SerializeField] private TextMesh distanceText;
    [SerializeField] private GameObject[] leftDots;
    [SerializeField] private GameObject[] rightDots;
    [SerializeField] private GameObject leftBlockedMark;
    [SerializeField] private GameObject leftClearMark;
    [SerializeField] private GameObject rightBlockedMark;
    [SerializeField] private GameObject rightClearMark;
    [SerializeField] private Renderer buttonRenderer;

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
        if (minigame == null)
        {
            return;
        }

        float max = minigame.MaxDistance;
        if (distanceText != null)
        {
            distanceText.text = "DISTANCIA " + minigame.CurrentDistance.ToString("0.0", CultureInfo.InvariantCulture) + " m";
        }

        DrawTrace(minigame.LeftTrace, leftDots, leftBlockedMark, leftClearMark, max);
        DrawTrace(minigame.RightTrace, rightDots, rightBlockedMark, rightClearMark, max);
        DrawButton();
    }

    private void LateUpdate()
    {
        Refresh();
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
