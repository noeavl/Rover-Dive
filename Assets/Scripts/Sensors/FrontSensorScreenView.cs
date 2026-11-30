using System.Globalization;
using UnityEngine;

/// <summary>
/// Efecto en la pantalla del Sensor Frente (S3-04): indicador numérico de distancia, una línea
/// punteada por oruga que crece en tiempo real, la marca de resultado de cada línea (X roja al
/// chocar, palomita verde si recorre todo sin chocar) y el botón que se mantiene pulsado.
/// Al resolverse el minijuego el sensor inicia su escaneo topográfico (Tarea 4) y, mientras dura,
/// el mapa del cono frontal se suma al trazado resuelto: la distancia y las marcas X/✓ se quedan a
/// la vista (Ruling T4-1, como en el Izquierdo) y junto a ellas aparecen el área que el sensor puede
/// escanear, el relleno del terreno transitable y el contorno del sector. Un solo mapa, sin texto:
/// el terreno se lee en el dibujo y el vehículo en su icono. Fuera del escaneo vuelve solo el trazado.
/// Solo lee el estado de <see cref="FrontSensorMinigame"/> y de <see cref="SensorScreen"/>; no tiene
/// lógica de juego.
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

    [Header("Mapa del cono frontal")]
    [Tooltip("Escáner topográfico del cono frontal (se resuelve en el vehículo o en la escena si queda vacío).")]
    [SerializeField] private FrontTerrainScanner scanner;
    [Tooltip("Raíz del mapa topográfico. Se ve solo mientras dura el escaneo.")]
    [SerializeField] private GameObject mapRoot;
    [Tooltip("Puntos del abanico de cobertura (uno por muestra sondeada).")]
    [SerializeField] private Transform[] coverageDots;
    [Tooltip("Barras que rellenan el terreno transitable (una por muestra sondeada).")]
    [SerializeField] private Transform[] fillBars;
    [Tooltip("Segmentos del contorno del sector escaneado (borde del abanico).")]
    [SerializeField] private Transform[] sectorOutline;
    [Tooltip("Malla del área que el sensor puede escanear (la mancha verde del mapa).")]
    [SerializeField] private MeshFilter scanArea;
    [Tooltip("Posición del vehículo en el mapa (m sobre la pantalla).")]
    [SerializeField] private Vector2 mapVehiclePosition = new Vector2(0f, -0.20f);
    [Tooltip("Metros de pantalla por metro de terreno.")]
    [SerializeField] private float mapScale = 0.008f;
    [Tooltip("Rectángulo visible del mapa (espacio local): el dibujo se recorta a estos límites.")]
    [SerializeField] private Rect mapBounds = new Rect(-0.44f, -0.26f, 0.88f, 0.52f);

    /// <summary>Radio interior (m) del GDD 16.8.3 (borde interior del cono), mientras no haya escáner.</summary>
    private const float DefaultInnerRadius = 2.2f;

    private MaterialPropertyBlock block;
    private bool scannerSearchAttempted;
    private int shownScanId = -1;

    /// <summary>Minijuego cuyo estado se dibuja.</summary>
    public FrontSensorMinigame Minigame => minigame;

    /// <summary>Texto actual del indicador de distancia.</summary>
    public string DistanceLabel => distanceText != null ? distanceText.text : string.Empty;

    /// <summary>Último escaneo del terreno dibujado (null si no hay escáner).</summary>
    public TerrainEdgeScan CurrentScan { get; private set; }

    /// <summary>Veces que se sondeó el terreno: una por cada escaneo distinto del sensor.</summary>
    public int TerrainScanCount { get; private set; }

    /// <summary>True mientras se ve el trazado de huellas del minijuego.</summary>
    public bool IsTraceVisible => tracePanel != null && tracePanel.activeSelf;

    /// <summary>True mientras se ve el mapa topográfico del cono frontal.</summary>
    public bool IsMapVisible => mapRoot != null && mapRoot.activeSelf;

    /// <summary>Raíz de lo dibujado en el mapa (para las pruebas: en ella no debe quedar ningún texto).</summary>
    public GameObject MapRoot => mapRoot;

    /// <summary>True mientras el área que el sensor puede escanear (verde) se ve pintada en el mapa.</summary>
    public bool IsScanAreaVisible => IsMapVisible && scanArea != null && scanArea.gameObject.activeSelf;

    /// <summary>Muestras sondeadas con las que se pintó el área del escaneo.</summary>
    public int CoverageAreaSampleCount { get; private set; }

    /// <summary>Alcance máximo (m de terreno) pintado en el área del escaneo: el borde exterior del cono.</summary>
    public float CoverageAreaMaxRadius { get; private set; }

    /// <summary>Alcance mínimo (m de terreno) pintado: el borde interior, pegado a la carrocería.</summary>
    public float CoverageAreaMinRadius { get; private set; }

    /// <summary>Amplitud angular (grados) del área pintada: el hueco frontal de ±30°.</summary>
    public float CoverageAreaAngularSpan { get; private set; }

    /// <summary>Cantidad de barras de relleno transitable visibles.</summary>
    public int VisibleFillSegmentCount => SensorMapView.CountActive(fillBars);

    /// <summary>Cantidad de puntos del abanico de cobertura visibles.</summary>
    public int VisibleCoverageDotCount => SensorMapView.CountActive(coverageDots);

    /// <summary>
    /// Cantidad de segmentos del contorno amarillo visibles: ninguna. El Frente delimita la orilla
    /// con el relleno del terreno transitable, igual que el Izquierdo, sin línea amarilla.
    /// </summary>
    public int VisibleContourSegmentCount => 0;

    /// <summary>True si algún segmento del contorno del sector escaneado está visible.</summary>
    public bool IsSectorOutlineVisible => SensorMapView.AnyActive(sectorOutline);

    /// <summary>True mientras el sector del sensor activo está resaltado (igual que el contorno del sector).</summary>
    public bool IsActiveSectorVisible => IsSectorOutlineVisible;

    /// <summary>True si el sector activo queda por delante del vehículo en el mapa (y&gt;icono).</summary>
    public bool IsActiveSectorOnFrontSide()
    {
        if (sectorOutline == null) return false;
        foreach (Transform bar in sectorOutline)
        {
            if (bar != null && bar.gameObject.activeSelf && bar.localPosition.y > mapVehiclePosition.y)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Posición del icono del vehículo en el mapa (m, plano del panel).</summary>
    public Vector2 MapVehiclePosition => mapVehiclePosition;

    /// <summary>Rectángulo del panel al que se recorta el dibujo del mapa.</summary>
    public Rect MapBounds => mapBounds;

    /// <summary>
    /// Alcance (m de terreno) que dibuja la barra de relleno de la muestra <paramref name="index"/>:
    /// distancia del icono del vehículo al extremo dibujado de la barra, o 0 si esa muestra no se ve.
    /// Delata un área de mapa demasiado pequeña: la barra sigue encendida pero pierde alcance.
    /// </summary>
    public float VisibleFillRadius(int index)
    {
        return SensorMapView.VisibleFillRadius(CurrentScan, fillBars, mapVehiclePosition, mapScale, index);
    }

    /// <summary>True si alguna barra activa tiene el centro fuera del rectángulo del mapa.</summary>
    public bool HasBarOutsidePanel()
    {
        return SensorMapView.HasBarOutside(fillBars, mapBounds)
            || SensorMapView.HasBarOutside(sectorOutline, mapBounds);
    }

    /// <summary>Escáner del terreno (se resuelve en el vehículo o en la escena si queda vacío).</summary>
    public FrontTerrainScanner Scanner
    {
        get
        {
            if (scanner == null && !scannerSearchAttempted)
            {
                scannerSearchAttempted = true;
                SensorScreen owner = Screen;
                VehicleSensorController sensors = owner != null ? owner.SensorController : null;
                if (sensors != null)
                {
                    scanner = sensors.GetComponentInParent<FrontTerrainScanner>();
                }

                if (scanner == null)
                {
                    scanner = GetComponentInParent<FrontTerrainScanner>();
                }

                if (scanner == null)
                {
                    scanner = FindFirstObjectByType<FrontTerrainScanner>();
                }
            }

            return scanner;
        }
        set
        {
            scanner = value;
            scannerSearchAttempted = true;
        }
    }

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

    /// <summary>
    /// Conecta el panel del mapa topográfico del cono frontal (pantallas creadas por código). El mapa
    /// arranca oculto: solo se enciende mientras dura el escaneo.
    /// </summary>
    public void ConfigureMap(
        GameObject map,
        Transform[] coverage,
        Transform[] fill,
        Transform[] sector,
        MeshFilter area,
        Vector2 vehiclePosition,
        float scale,
        Rect bounds)
    {
        mapRoot = map;
        coverageDots = coverage;
        fillBars = fill;
        sectorOutline = sector;
        scanArea = area;
        mapVehiclePosition = vehiclePosition;
        mapScale = scale;
        mapBounds = bounds;
        if (mapRoot != null) mapRoot.SetActive(false);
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

    /// <summary>Redibuja la pantalla con el estado actual del minijuego y del sensor.</summary>
    public void Refresh()
    {
        // Apagado por energía 0 o pantalla sin foco: se queda a oscuras (S4-02, S5-20).
        if (!IsPowered || !IsFocused)
        {
            Blank();
            return;
        }

        // El trazado del minijuego se ve siempre que la pantalla tenga energía y foco; durante el
        // escaneo convive con el mapa (Ruling T4-1). Solo Blank lo apaga.
        if (tracePanel != null && !tracePanel.activeSelf)
        {
            tracePanel.SetActive(true);
        }

        // El contenido del trazado se actualiza siempre: el resultado del minijuego se lee al
        // terminar el escaneo (S3-05) y sus marcas deben quedar al día.
        DrawTraceContent();

        SensorBase sensor = Screen != null ? Screen.Sensor : null;
        if (sensor != null && sensor.IsScanActive)
        {
            // El escaneo suma el mapa topográfico al trazado resuelto (Ruling T4-1): la distancia y
            // las marcas X/✓ se quedan a la vista, como en el Izquierdo. El Frente no dibuja línea
            // en vivo del puntero, así que no hay nada que ocultar aquí.
            DrawMap(sensor);
            return;
        }

        // Fuera del escaneo el mapa se apaga entero.
        HideMap();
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

    /// <summary>Apaga todo lo que dibuja la pantalla, el botón del minijuego y el mapa incluidos.</summary>
    private void Blank()
    {
        if (tracePanel != null)
            tracePanel.SetActive(false);

        if (mapRoot != null)
            mapRoot.SetActive(false);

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

        SensorMapView.SetActive(fillBars, false);
        SensorMapView.SetActive(sectorOutline, false);
        SetScanAreaVisible(false);

        // Al perder el foco se olvida el último escaneo dibujado: al volver con el escaneo aún
        // activo (cambio de sensor) el mapa debe redibujarse completo.
        shownScanId = -1;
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

    /// <summary>Dibuja el indicador de distancia, las dos líneas de oruga con sus marcas y el botón.</summary>
    private void DrawTraceContent()
    {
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

    /// <summary>
    /// Muestra el mapa topográfico mientras dura el escaneo y vuelve a sondear el terreno solo cuando
    /// cambia <see cref="SensorBase.CurrentScanId"/>: una muestra por escaneo, y las actualizaciones
    /// informativas no vuelven a sondear ni a redibujar.
    /// </summary>
    private void DrawMap(SensorBase sensor)
    {
        if (mapRoot != null && !mapRoot.activeSelf)
        {
            mapRoot.SetActive(true);
        }

        if (sensor.CurrentScanId == shownScanId)
        {
            return;
        }

        shownScanId = sensor.CurrentScanId;
        FrontTerrainScanner currentScanner = Scanner;
        CurrentScan = currentScanner != null ? currentScanner.Scan() : null;
        TerrainScanCount++;
        DrawScan();
    }

    /// <summary>Apaga el mapa y deja el próximo escaneo listo para sondear desde cero.</summary>
    private void HideMap()
    {
        if (mapRoot != null && mapRoot.activeSelf)
        {
            mapRoot.SetActive(false);
        }

        SensorMapView.SetActive(fillBars, false);
        SensorMapView.SetActive(sectorOutline, false);
        SetScanAreaVisible(false);
        shownScanId = -1;
    }

    /// <summary>
    /// Dibuja la capa topográfica del cono: los puntos del abanico de cobertura (uno por muestra),
    /// el área que el sensor puede escanear, el relleno del terreno transitable y el contorno del
    /// sector. Sin contorno amarillo: la orilla se lee en dónde termina cada relleno.
    /// </summary>
    private void DrawScan()
    {
        TerrainEdgeScan scan = CurrentScan;
        int samples = scan != null ? scan.SampleCount : 0;

        if (coverageDots != null)
        {
            for (int i = 0; i < coverageDots.Length; i++)
            {
                if (coverageDots[i] == null)
                {
                    continue;
                }

                bool active = i < samples;
                if (active)
                {
                    Vector2 point = SensorMapView.MapPoint(mapVehiclePosition, mapScale, scan.GetCoveragePoint(i));
                    active = mapBounds.Contains(point);
                    if (active)
                    {
                        coverageDots[i].localPosition = SensorMapView.ToMap(
                            mapVehiclePosition,
                            mapScale,
                            scan.GetCoveragePoint(i),
                            coverageDots[i].localPosition.z);
                    }
                }

                coverageDots[i].gameObject.SetActive(active);
            }
        }

        DrawScanArea(scan);
        SensorMapView.DrawFill(scan, fillBars, mapVehiclePosition, mapScale, mapBounds);
        SensorMapView.DrawSectorOutline(scan, sectorOutline, mapVehiclePosition, mapScale, mapBounds);
    }

    /// <summary>
    /// Pinta el área que el sensor puede escanear: el cono frontal completo, desde el borde interior
    /// (carrocería) hasta el alcance de cada muestra sondeada. Va por debajo del relleno, que sigue
    /// marcando dónde el terreno deja de ser transitable.
    /// </summary>
    private void DrawScanArea(TerrainEdgeScan scan)
    {
        if (scanArea == null)
        {
            return;
        }

        if (scan == null)
        {
            SetScanAreaVisible(false);
            return;
        }

        FrontTerrainScanner currentScanner = Scanner;
        float inner = currentScanner != null ? currentScanner.InnerRadius : DefaultInnerRadius;
        SensorMapScanArea.Stats stats = SensorMapView.DrawScanArea(
            scanArea,
            scan,
            mapVehiclePosition,
            mapScale,
            inner,
            mapBounds);

        CoverageAreaSampleCount = stats.SampleCount;
        CoverageAreaMaxRadius = stats.MaxRadius;
        CoverageAreaMinRadius = stats.MinRadius;
        CoverageAreaAngularSpan = stats.AngularSpan;
        SetScanAreaVisible(true);
    }

    private void SetScanAreaVisible(bool visible)
    {
        if (scanArea != null)
        {
            scanArea.gameObject.SetActive(visible);
        }

        if (!visible)
        {
            CoverageAreaSampleCount = 0;
            CoverageAreaMaxRadius = 0f;
            CoverageAreaMinRadius = 0f;
            CoverageAreaAngularSpan = 0f;
        }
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
        if (buttonRenderer == null || minigame == null)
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
