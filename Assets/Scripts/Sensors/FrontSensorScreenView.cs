using UnityEngine;

/// <summary>
/// Efecto en la pantalla del Sensor Frente (S3-04 / Tarea 2): la fila vertical de seis figuras del
/// minijuego de clasificación y sus recuadros «Cuadrados» y «Triángulos» viven en un grupo propio
/// (<c>FrontMinigame</c>) centrado en el display, lo único visible mientras el intento está en curso.
/// Al enviar la última figura el minijuego se resuelve y arranca el escaneo: la vista oculta el
/// minijuego y muestra solo lo escaneado, como pareja centrada — el trazado de las dos orugas a la
/// izquierda del centro y el mapa topográfico del cono frontal (Tarea 4) a la derecha. El trazado
/// consulta el detector una vez por oruga contra el alcance calibrado del <see cref="FrontTerrainScanner"/>
/// (50 m por defecto): la línea choca en el primer obstáculo (X) o llega al alcance completo (✓). Al
/// terminar el escaneo el trazado y el mapa se apagan y vuelve el minijuego. Sin energía o sin foco
/// todo queda a oscuras. Sin texto más allá del estado del sensor (S5-20). Solo lee el estado de
/// <see cref="ShapeClassificationMinigame"/>, <see cref="FrontTrackDetector"/> y <see cref="SensorScreen"/>;
/// no tiene lógica de juego.
/// </summary>
public class FrontSensorScreenView : MonoBehaviour
{
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    /// <summary>Alcance (m) del trazado cuando la pantalla no tiene escáner calibrado.</summary>
    public const float DefaultLateralRange = 50f;

    [SerializeField] private ShapeClassificationMinigame minigame;

    [Tooltip("Pantalla a la que pertenece la vista. Vacío = se busca en los padres.")]
    [SerializeField] private SensorScreen screen;

    [Tooltip("Cuadros de las seis posiciones de la fila (índice 0 = abajo).")]
    [SerializeField] private Renderer[] figureSquares;

    [Tooltip("Triángulos de las seis posiciones de la fila (índice 0 = abajo).")]
    [SerializeField] private Transform[] figureTriangles;

    [SerializeField] private GameObject[] leftDots;
    [SerializeField] private GameObject[] rightDots;
    [SerializeField] private GameObject leftBlockedMark;
    [SerializeField] private GameObject leftClearMark;
    [SerializeField] private GameObject rightBlockedMark;
    [SerializeField] private GameObject rightClearMark;

    [Tooltip("Detector de obstáculos por oruga (se resuelve en el vehículo o en la escena si queda vacío).")]
    [SerializeField] private FrontTrackDetector detector;

    [Tooltip("Raíz del panel de trazado del Sensor Frente. Se oculta fuera del escaneo.")]
    [SerializeField] private GameObject tracePanel;

    [Tooltip("Raíz del grupo del minijuego (figuras y recuadros). Se ve solo fuera del escaneo.")]
    [SerializeField] private GameObject minigamePanel;

    [Tooltip("Altura local del inicio de las líneas (0 m, frente del vehículo).")]
    [SerializeField] private float traceBottomY = -0.16f;

    [Tooltip("Altura local del final de las líneas (distancia máxima).")]
    [SerializeField] private float traceTopY = 0.09f;

    [SerializeField, ColorUsage(false, true)] private Color figureIdleEmission = new Color(0.3f, 0.33f, 0.36f);
    [SerializeField, ColorUsage(false, true)] private Color figureActiveEmission = new Color(1.5f, 1.3f, 0.4f);
    [SerializeField, ColorUsage(false, true)] private Color boxIdleEmission = new Color(0.35f, 0.22f, 0.02f);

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

    private readonly TrackTrace leftTrace = new TrackTrace(FrontTrack.Left);
    private readonly TrackTrace rightTrace = new TrackTrace(FrontTrack.Right);
    private MaterialPropertyBlock block;
    private bool scannerSearchAttempted;
    private bool detectorSearchAttempted;
    private int shownScanId = -1;
    private int shownAttempts = -1;
    private int resolvedAttempt = -1;
    private bool squareBoxLit;
    private bool triangleBoxLit;

    /// <summary>Minijuego cuyo estado se dibuja.</summary>
    public ShapeClassificationMinigame Minigame => minigame;

    /// <summary>Trazado resuelto de la oruga izquierda.</summary>
    public TrackTrace LeftTrace => leftTrace;

    /// <summary>Trazado resuelto de la oruga derecha.</summary>
    public TrackTrace RightTrace => rightTrace;

    /// <summary>True cuando el trazado de las dos orugas ya está resuelto.</summary>
    public bool IsTraceResolved =>
        leftTrace.Result != TrackTraceResult.None || rightTrace.Result != TrackTraceResult.None;

    /// <summary>Alcance (m) del trazado: el del escáner de la pantalla, o 50 m si no hay.</summary>
    public float LateralRange
    {
        get
        {
            FrontTerrainScanner currentScanner = Scanner;
            return currentScanner != null && currentScanner.LateralRange > 0f
                ? currentScanner.LateralRange
                : DefaultLateralRange;
        }
    }

    /// <summary>Figura activa: posición en la fila (0 = abajo); -1 si el intento no está activo.</summary>
    public int ActiveFigureSlot => minigame != null && minigame.IsActive ? minigame.CurrentIndex : -1;

    /// <summary>Cuántas figuras quedan por enviar (las ya enviadas se apagan).</summary>
    public int VisibleFigureCount
    {
        get
        {
            if (minigame == null)
            {
                return 0;
            }

            int count = 0;
            for (int slot = 0; slot < ShapeClassificationMinigame.FigureCount; slot++)
            {
                if (IsFigureVisible(slot)) count++;
            }

            return count;
        }
    }

    /// <summary>True si la figura de la posición <paramref name="slot"/> (0 = abajo) está a la vista.</summary>
    public bool IsFigureVisible(int slot)
    {
        Renderer square = SquareAt(slot);
        if (square != null && square.gameObject.activeSelf)
        {
            return true;
        }

        Transform triangle = TriangleAt(slot);
        return triangle != null && triangle.gameObject.activeSelf;
    }

    /// <summary>Forma que muestra la figura de la posición <paramref name="slot"/>.</summary>
    public ShapeKind VisibleShapeAt(int slot)
    {
        Renderer square = SquareAt(slot);
        return square != null && square.gameObject.activeSelf ? ShapeKind.Square : ShapeKind.Triangle;
    }

    /// <summary>True mientras el recuadro de esa forma está iluminado (intento activo).</summary>
    public bool IsBoxLit(ShapeKind kind)
    {
        return kind == ShapeKind.Square ? squareBoxLit : triangleBoxLit;
    }

    /// <summary>Último escaneo del terreno dibujado (null si no hay escáner).</summary>
    public TerrainEdgeScan CurrentScan { get; private set; }

    /// <summary>Veces que se sondeó el terreno: una por cada escaneo distinto del sensor.</summary>
    public int TerrainScanCount { get; private set; }

    /// <summary>True mientras se ve el trazado de huellas del minijuego (solo durante el escaneo).</summary>
    public bool IsTraceVisible => tracePanel != null && tracePanel.activeSelf;

    /// <summary>True mientras se ve el grupo del minijuego (figuras y recuadros).</summary>
    public bool IsMinigameVisible => minigamePanel != null && minigamePanel.activeSelf;

    /// <summary>Raíz del grupo del minijuego (para las pruebas: posición y visibilidad).</summary>
    public GameObject MinigameRoot => minigamePanel;

    /// <summary>Raíz del panel de trazado (para las pruebas: posición y visibilidad).</summary>
    public GameObject TraceRoot => tracePanel;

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

    /// <summary>Detector de obstáculos por oruga (se resuelve en el vehículo o en la escena si queda vacío).</summary>
    public FrontTrackDetector Detector
    {
        get
        {
            if (detector == null && !detectorSearchAttempted)
            {
                detectorSearchAttempted = true;
                SensorScreen owner = Screen;
                VehicleSensorController sensors = owner != null ? owner.SensorController : null;
                if (sensors != null)
                {
                    detector = sensors.GetComponentInParent<FrontTrackDetector>();
                }

                if (detector == null)
                {
                    detector = GetComponentInParent<FrontTrackDetector>();
                }

                if (detector == null)
                {
                    detector = FindFirstObjectByType<FrontTrackDetector>();
                }
            }

            return detector;
        }
        set
        {
            detector = value;
            detectorSearchAttempted = true;
        }
    }

    /// <summary>Conecta las piezas visuales (pantallas creadas por código) y el trazado del minijuego.</summary>
    public void Configure(
        ShapeClassificationMinigame target,
        Renderer[] squares,
        Transform[] triangles,
        GameObject[] left,
        GameObject[] right,
        GameObject leftBlocked,
        GameObject leftClear,
        GameObject rightBlocked,
        GameObject rightClear,
        GameObject panel,
        float bottomY,
        float topY)
    {
        if (minigame != null)
        {
            minigame.Solved -= HandleSolved;
        }

        minigame = target;
        figureSquares = squares;
        figureTriangles = triangles;
        leftDots = left;
        rightDots = right;
        leftBlockedMark = leftBlocked;
        leftClearMark = leftClear;
        rightBlockedMark = rightBlocked;
        rightClearMark = rightClear;
        tracePanel = panel;
        traceBottomY = bottomY;
        traceTopY = topY;

        if (minigame != null)
        {
            minigame.Solved += HandleSolved;
        }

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

    /// <summary>
    /// Conecta el grupo del minijuego (figuras y recuadros). Es lo único visible mientras el intento
    /// está en curso: la vista lo apaga entero durante el escaneo.
    /// </summary>
    public void ConfigureMinigame(GameObject panel)
    {
        minigamePanel = panel;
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

        SyncAttemptState();

        SensorBase sensor = Screen != null ? Screen.Sensor : null;
        if (sensor != null && sensor.IsScanActive)
        {
            // Solo lo escaneado, como pareja centrada: el trazado a la izquierda del centro y el mapa
            // a la derecha. El minijuego desaparece entero durante el escaneo (S5-20, sin texto).
            HideMinigame();
            ShowTrace();
            DrawMap(sensor);
            return;
        }

        // Intento en curso: solo el minijuego; el trazado y el mapa se apagan enteros.
        ShowMinigame();
        HideTrace();
        HideMap();
    }

    private void OnDestroy()
    {
        if (minigame != null)
        {
            minigame.Solved -= HandleSolved;
        }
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

    /// <summary>Apaga todo lo que dibuja la pantalla, las figuras, el trazado y el mapa incluidos.</summary>
    private void Blank()
    {
        if (tracePanel != null)
            tracePanel.SetActive(false);

        if (minigamePanel != null)
            minigamePanel.SetActive(false);

        if (mapRoot != null)
            mapRoot.SetActive(false);

        HideAll(leftDots);
        HideAll(rightDots);
        Hide(leftBlockedMark);
        Hide(leftClearMark);
        Hide(rightBlockedMark);
        Hide(rightClearMark);

        for (int slot = 0; slot < ShapeClassificationMinigame.FigureCount; slot++)
        {
            ApplyFigure(slot, ShapeKind.Square, false, false);
        }

        SetBoxLit(ShapeKind.Square, false);
        SetBoxLit(ShapeKind.Triangle, false);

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

    /// <summary>
    /// Un intento nuevo (o un fallo) reparte orden nuevo y borra el trazado resuelto: las marcas solo
    /// viven hasta que el jugador vuelve a empezar. El reparto recién resuelto se conserva.
    /// </summary>
    private void SyncAttemptState()
    {
        if (minigame == null)
        {
            return;
        }

        if (minigame.AttemptsGenerated != shownAttempts)
        {
            shownAttempts = minigame.AttemptsGenerated;

            if (shownAttempts != resolvedAttempt)
            {
                leftTrace.Reset();
                rightTrace.Reset();
            }
        }
    }

    /// <summary>
    /// Enciende el trazado (solo durante el escaneo) y dibuja las dos líneas ya resueltas de las
    /// orugas, con sus marcas X / ✓ en la distancia medida.
    /// </summary>
    private void ShowTrace()
    {
        if (tracePanel != null && !tracePanel.activeSelf)
        {
            tracePanel.SetActive(true);
        }

        float range = LateralRange;
        DrawTrace(leftTrace, leftDots, leftBlockedMark, leftClearMark, range);
        DrawTrace(rightTrace, rightDots, rightBlockedMark, rightClearMark, range);
    }

    /// <summary>Apaga el trazado entero: el panel, sus líneas y sus marcas (fuera del escaneo).</summary>
    private void HideTrace()
    {
        if (tracePanel != null && tracePanel.activeSelf)
        {
            tracePanel.SetActive(false);
        }

        HideAll(leftDots);
        HideAll(rightDots);
        Hide(leftBlockedMark);
        Hide(leftClearMark);
        Hide(rightBlockedMark);
        Hide(rightClearMark);
    }

    /// <summary>Enciende el grupo del minijuego y dibuja figura activa, pendientes y recuadros.</summary>
    private void ShowMinigame()
    {
        if (minigamePanel != null && !minigamePanel.activeSelf)
        {
            minigamePanel.SetActive(true);
        }

        DrawFigures();
        DrawBoxes();
    }

    /// <summary>Apaga el minijuego entero: el grupo, las seis figuras y los dos recuadros.</summary>
    private void HideMinigame()
    {
        if (minigamePanel != null && minigamePanel.activeSelf)
        {
            minigamePanel.SetActive(false);
        }

        for (int slot = 0; slot < ShapeClassificationMinigame.FigureCount; slot++)
        {
            ApplyFigure(slot, ShapeKind.Square, false, false);
        }

        SetBoxLit(ShapeKind.Square, false);
        SetBoxLit(ShapeKind.Triangle, false);
    }

    /// <summary>
    /// Al resolver el minijuego, una consulta por oruga contra el alcance calibrado del escáner: X en
    /// la distancia del primer obstáculo o ✓ si la oruga llega despejada al alcance completo.
    /// </summary>
    private void HandleSolved(float distance)
    {
        resolvedAttempt = minigame != null ? minigame.AttemptsGenerated : -1;
        ResolveTraces();
    }

    private void ResolveTraces()
    {
        float range = LateralRange;
        FrontTrackDetector currentDetector = Detector;
        ResolveTrace(leftTrace, FrontTrack.Left, range, currentDetector);
        ResolveTrace(rightTrace, FrontTrack.Right, range, currentDetector);
    }

    private static void ResolveTrace(TrackTrace trace, FrontTrack track, float range, FrontTrackDetector detector)
    {
        if (detector != null && detector.TryDetectObstacle(track, range, out float obstacleDistance))
        {
            trace.Length = obstacleDistance;
            trace.Result = TrackTraceResult.Blocked;
            return;
        }

        trace.Length = range;
        trace.Result = TrackTraceResult.Clear;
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

    /// <summary>
    /// Dibuja la fila vertical: la figura activa se ilumina, las pendientes quedan tenues y las ya
    /// enviadas se apagan. El índice 0 es la de abajo, la primera que se envía.
    /// </summary>
    private void DrawFigures()
    {
        for (int slot = 0; slot < ShapeClassificationMinigame.FigureCount; slot++)
        {
            bool sent = slot < minigame.CurrentIndex;
            bool active = minigame.IsActive && slot == minigame.CurrentIndex;
            ApplyFigure(slot, minigame.GetShapeAt(slot), !sent, active);
        }
    }

    private void ApplyFigure(int slot, ShapeKind shape, bool visible, bool active)
    {
        Renderer square = SquareAt(slot);
        Transform triangle = TriangleAt(slot);
        Color emission = active ? figureActiveEmission : figureIdleEmission;

        if (square != null)
        {
            square.gameObject.SetActive(visible && shape == ShapeKind.Square);
            SetEmission(square, emission);
        }

        if (triangle != null)
        {
            triangle.gameObject.SetActive(visible && shape == ShapeKind.Triangle);
            foreach (Renderer stroke in triangle.GetComponentsInChildren<Renderer>(true))
            {
                SetEmission(stroke, emission);
            }
        }
    }

    /// <summary>Ilumina los dos recuadros mientras el intento está activo.</summary>
    private void DrawBoxes()
    {
        bool active = minigame != null && minigame.IsActive;
        SetBoxLit(ShapeKind.Square, active);
        SetBoxLit(ShapeKind.Triangle, active);
    }

    private void SetBoxLit(ShapeKind kind, bool lit)
    {
        if (kind == ShapeKind.Square) squareBoxLit = lit;
        else triangleBoxLit = lit;

        ShapeBox box = minigame != null ? minigame.GetBox(kind) : null;
        SetEmission(box != null ? box.Renderer : null, lit ? boxIdleEmission : Color.black);
    }

    private Renderer SquareAt(int slot)
    {
        return figureSquares != null && slot >= 0 && slot < figureSquares.Length ? figureSquares[slot] : null;
    }

    private Transform TriangleAt(int slot)
    {
        return figureTriangles != null && slot >= 0 && slot < figureTriangles.Length ? figureTriangles[slot] : null;
    }

    private void SetEmission(Renderer target, Color color)
    {
        if (target == null)
        {
            return;
        }

        if (block == null) block = new MaterialPropertyBlock();
        block.SetColor(EmissionColorId, color);
        target.SetPropertyBlock(block);
    }

    private float DistanceToY(float distance, float max)
    {
        float t = max > 0f ? Mathf.Clamp01(distance / max) : 0f;
        return Mathf.Lerp(traceBottomY, traceTopY, t);
    }
}