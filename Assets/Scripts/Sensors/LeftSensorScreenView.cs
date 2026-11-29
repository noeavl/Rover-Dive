using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pantalla del Sensor Izquierdo (S3-06): mientras hay un intento del minijuego dibuja la cuadrícula
/// de 9 puntos (señalados en verde), el trazo entre los puntos conectados y una línea en vivo hasta el
/// puntero; al resolverse, el patrón completo queda en verde junto al mapa mientras dura el escaneo.
/// El mapa muestra el área lateral y trasera con el contorno de la cobertura y una sola línea (cota)
/// que delimita el borde del terreno firme. El terreno se sondea al iniciar cada escaneo.
/// </summary>
public class LeftSensorScreenView : MonoBehaviour
{
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [SerializeField] private LeftSensorMinigame minigame;
    [SerializeField] private SensorScreen screen;
    [SerializeField] private LateralTerrainScanner scanner;

    [Header("Cuadrícula")]
    [SerializeField] private GameObject gridRoot;
    [SerializeField] private Renderer[] pointRenderers;
    [SerializeField] private Transform[] strokeBars;
    [Tooltip("Tramo que une el último punto conectado con el puntero mientras se traza.")]
    [SerializeField] private Transform liveStrokeBar;

    [Header("Mapa")]
    [SerializeField] private GameObject mapRoot;
    [SerializeField] private Transform[] coverageDots;
    [SerializeField] private Transform[] contourBars;
    [Tooltip("Posición del vehículo en el mapa (m sobre la pantalla).")]
    [SerializeField] private Vector2 mapVehiclePosition = new Vector2(0.19f, -0.091f);
    [Tooltip("Metros de pantalla por metro de terreno.")]
    [SerializeField] private float mapScale = 0.0072f;

    [Header("Indicadores del mapa")]
    [Tooltip("Barras que rellenan el terreno transitable (una por muestra sondeada).")]
    [SerializeField] private Transform[] fillBars;
    [Tooltip("Segmentos del contorno del sector escaneado (borde del abanico).")]
    [SerializeField] private Transform[] sectorOutline;
    [Tooltip("Malla del área que el sensor puede escanear (la mancha verde del mapa).")]
    [SerializeField] private MeshFilter scanArea;

    /// <summary>Margen (m) que se deja alrededor del abanico dentro del área del mapa.</summary>
    public const float MapClipMargin = 0.005f;

    /// <summary>Alcance lateral (m) del GDD 16.8.3, mientras la escena no tenga escáner.</summary>
    private const float DefaultLateralRange = 50f;

    /// <summary>Alcance trasero (m) del GDD 16.8.3, mientras la escena no tenga escáner.</summary>
    private const float DefaultRearRange = 16f;

    /// <summary>Radio interior (m) del GDD 16.8.3 (borde interior del abanico), mientras no haya escáner.</summary>
    private const float DefaultInnerRadius = 2.2f;

    [Header("Colores (emisión)")]
    [SerializeField, ColorUsage(false, true)] private Color idlePointEmission = new Color(0.12f, 0.12f, 0.14f);
    [SerializeField, ColorUsage(false, true)] private Color targetPointEmission = new Color(0.1f, 1.2f, 0.25f);
    [SerializeField, ColorUsage(false, true)] private Color connectedPointEmission = new Color(0.6f, 1.6f, 2f);
    [SerializeField, ColorUsage(false, true)] private Color strokeEmission = new Color(0.4f, 0.9f, 1f);
    [SerializeField, ColorUsage(false, true)] private Color solvedEmission = new Color(0.2f, 1.8f, 0.4f);

    /// <summary>Duración (s) del parpadeo de la línea de contorno en cada actualización (S3-07).</summary>
    public const float ContourBlinkDuration = 0.1f;

    private MaterialPropertyBlock block;
    private bool scannerSearchAttempted;
    private int shownScanId = -1;
    private int shownUpdateCount = -1;
    private int shownSegmentCount;
    private float blinkRemaining;

    /// <summary>Último escaneo del terreno dibujado.</summary>
    public TerrainEdgeScan CurrentScan { get; private set; }

    /// <summary>
    /// Veces que se sondeó el terreno: una al iniciar cada escaneo (S3-06) más una por cada
    /// actualización informativa del sensor (S3-07).
    /// </summary>
    public int TerrainScanCount { get; private set; }

    /// <summary>True mientras la línea de contorno está apagada por el parpadeo de una actualización.</summary>
    public bool IsContourBlinking => blinkRemaining > 0f;

    /// <summary>True mientras se ve la cuadrícula del minijuego.</summary>
    public bool IsGridVisible => gridRoot != null && gridRoot.activeSelf;

    /// <summary>True mientras se ve el mapa del terreno.</summary>
    public bool IsMapVisible => mapRoot != null && mapRoot.activeSelf;

    /// <summary>Raíz de lo dibujado en el mapa (para las pruebas: en ella no debe quedar ningún texto).</summary>
    public GameObject MapRoot => mapRoot;

    /// <summary>True mientras el área que el sensor puede escanear (verde) se ve pintada en el mapa.</summary>
    public bool IsScanAreaVisible => IsMapVisible && scanArea != null && scanArea.gameObject.activeSelf;

    /// <summary>Muestras sondeadas con las que se pintó el área del escaneo.</summary>
    public int CoverageAreaSampleCount { get; private set; }

    /// <summary>Alcance máximo (m de terreno) pintado en el área del escaneo: el borde exterior del abanico.</summary>
    public float CoverageAreaMaxRadius { get; private set; }

    /// <summary>Alcance mínimo (m de terreno) pintado: el borde interior, pegado a la carrocería.</summary>
    public float CoverageAreaMinRadius { get; private set; }

    /// <summary>Amplitud angular (grados) del área pintada: el abanico menos el recorte frontal en «V».</summary>
    public float CoverageAreaAngularSpan { get; private set; }

    /// <summary>Leyenda del mapa.</summary>

    /// <summary>Escáner del terreno (se resuelve en el vehículo o en la escena si queda vacío).</summary>
    public LateralTerrainScanner Scanner
    {
        get
        {
            if (scanner == null && !scannerSearchAttempted)
            {
                scannerSearchAttempted = true;
                VehicleSensorController sensors = screen != null ? screen.SensorController : null;
                if (sensors != null)
                {
                    scanner = sensors.GetComponentInParent<LateralTerrainScanner>();
                }

                if (scanner == null)
                {
                    scanner = GetComponentInParent<LateralTerrainScanner>();
                }

                if (scanner == null)
                {
                    scanner = FindFirstObjectByType<LateralTerrainScanner>();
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
        LeftSensorMinigame target,
        SensorScreen sensorScreen,
        GameObject grid,
        Renderer[] points,
        Transform[] strokes,
        Transform liveStroke,
        GameObject map,
        Transform[] coverage,
        Transform[] contour,
        Vector2 vehiclePosition,
        float scale,
        Transform[] fill = null,
        Transform[] sector = null,
        MeshFilter area = null)
    {
        minigame = target;
        screen = sensorScreen;
        gridRoot = grid;
        pointRenderers = points;
        strokeBars = strokes;
        liveStrokeBar = liveStroke;
        mapRoot = map;
        coverageDots = coverage;
        contourBars = contour;
        mapVehiclePosition = vehiclePosition;
        mapScale = scale;
        fillBars = fill;
        sectorOutline = sector;
        scanArea = area;
        Refresh();
    }

    /// <summary>Cantidad de barras de relleno transitable visibles.</summary>
    public int VisibleFillSegmentCount => CountActive(fillBars);

    /// <summary>True si algún segmento del contorno del sector escaneado está visible.</summary>
    public bool IsSectorOutlineVisible => AnyActive(sectorOutline);

    /// <summary>True mientras el sector del sensor activo está resaltado (igual que el contorno del sector).</summary>
    public bool IsActiveSectorVisible => IsSectorOutlineVisible;

    /// <summary>True si el sector activo queda a la izquierda del vehículo (x&lt;0 en el mapa).</summary>
    public bool IsActiveSectorOnLeftSide()
    {
        if (sectorOutline == null) return false;
        foreach (Transform bar in sectorOutline)
        {
            if (bar != null && bar.gameObject.activeSelf && bar.localPosition.x < mapVehiclePosition.x)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Área del mapa (espacio local del panel) a la que se recorta el dibujo: el abanico completo que
    /// sondea el escáner alrededor del icono del vehículo —alcance lateral a cada lado y alcance
    /// trasero— más un margen. Se deriva de la posición del vehículo en el mapa, de la escala y de los
    /// alcances del escáner, así que mover el icono o cambiar la escala no vuelve a dejar medio abanico
    /// cortado contra un rectángulo fijo que ya no le quedaba.
    /// </summary>
    public Rect MapClipBounds
    {
        get
        {
            LateralTerrainScanner currentScanner = Scanner;
            float lateral = currentScanner != null ? currentScanner.LateralRange : DefaultLateralRange;
            float rear = currentScanner != null ? currentScanner.RearRange : DefaultRearRange;
            float side = lateral * mapScale + MapClipMargin;
            float top = lateral * mapScale + MapClipMargin;
            float bottom = rear * mapScale + MapClipMargin;
            return new Rect(
                mapVehiclePosition.x - side,
                mapVehiclePosition.y - bottom,
                2f * side,
                top + bottom);
        }
    }

    /// <summary>Cantidad de segmentos visibles del contorno del sector escaneado (borde del abanico).</summary>
    public int VisibleSectorSegmentCount => CountActive(sectorOutline);

    /// <summary>Posición del icono del vehículo en el mapa (m, plano del panel).</summary>
    public Vector2 MapVehiclePosition => mapVehiclePosition;

    /// <summary>Cantidad de puntos de cobertura visibles (una por muestra sondeada).</summary>
    public int VisibleCoverageDotCount => CountActive(coverageDots);

    /// <summary>
    /// Alcance (m de terreno) que dibuja la barra de relleno de la muestra <paramref name="index"/>:
    /// distancia del icono del vehículo al extremo dibujado de la barra, o 0 si esa muestra no se ve.
    /// Delata un área de mapa demasiado pequeña: la barra sigue encendida pero pierde alcance.
    /// </summary>
    public float VisibleFillRadius(int index)
    {
        if (fillBars == null || index < 0 || index >= fillBars.Length)
        {
            return 0f;
        }

        Transform bar = fillBars[index];
        if (bar == null || !bar.gameObject.activeSelf)
        {
            return 0f;
        }

        Vector2 origin = MapPoint(Vector2.zero);
        Vector3 tip = bar.localPosition + bar.localRotation * new Vector3(bar.localScale.x * 0.5f, 0f, 0f);
        return Vector2.Distance(origin, new Vector2(tip.x, tip.y)) / mapScale;
    }

    /// <summary>Cantidad de segmentos visibles de la línea de terreno firme.</summary>
    public int VisibleContourSegmentCount => CountActive(contourBars);

    /// <summary>Cantidad de trazos visibles entre puntos conectados.</summary>
    public int VisibleStrokeCount => CountActive(strokeBars);

    /// <summary>True mientras se ve la línea en vivo hacia el puntero.</summary>
    public bool IsLiveStrokeVisible => liveStrokeBar != null && liveStrokeBar.gameObject.activeSelf;

    /// <summary>Redibuja la pantalla con el estado actual del minijuego y del sensor.</summary>
    public void Refresh()
    {
        // Apagado por energía 0 o pantalla sin foco: se queda a oscuras (S4-02, S5-20).
        if (screen != null && (!screen.IsPowered || !screen.IsFocused))
        {
            Blank();
            return;
        }

        DrawGrid();
        DrawMap();
    }

    /// <summary>Apaga todo lo que dibuja la pantalla, sin tocar el estado del sensor ni del minijuego.</summary>
    private void Blank()
    {
        if (gridRoot != null) gridRoot.SetActive(false);
        if (mapRoot != null) mapRoot.SetActive(false);
        if (liveStrokeBar != null) liveStrokeBar.gameObject.SetActive(false);
        SetActive(fillBars, false);
        SetActive(sectorOutline, false);
        SetScanAreaVisible(false);
        // Al perder el foco se olvida el último escaneo dibujado: al volver con el escaneo aún
        // activo (cambio de sensor) el mapa debe redibujarse completo (relleno y sector).
        shownScanId = -1;
        shownUpdateCount = -1;
        shownSegmentCount = 0;
        blinkRemaining = 0f;
    }

    /// <summary>
    /// Avanza el parpadeo de la línea de contorno. Independiente del framerate: un paso largo
    /// consume el parpadeo completo en vez de dejar la línea apagada.
    /// </summary>
    public void Tick(float deltaTime)
    {
        if (deltaTime <= 0f || blinkRemaining <= 0f)
        {
            return;
        }

        blinkRemaining = Mathf.Max(0f, blinkRemaining - deltaTime);
    }

    private void LateUpdate()
    {
        Tick(Time.deltaTime);
        Refresh();
    }

    private void DrawGrid()
    {
        PatternLock pattern = minigame != null ? minigame.Pattern : null;
        SensorBase sensor = screen != null ? screen.Sensor : null;

        // Durante un intento se ve la cuadrícula; al resolverse, el patrón completo sigue a la vista
        // (en verde) mientras corre el escaneo, para que el jugador vea qué trazó.
        bool solved = pattern != null && pattern.IsSolved && sensor != null && sensor.IsScanActive;
        bool visible = minigame != null && (minigame.IsActive || solved);
        if (gridRoot != null)
        {
            gridRoot.SetActive(visible);
        }

        if (!visible)
        {
            return;
        }

        if (pointRenderers != null)
        {
            for (int i = 0; i < pointRenderers.Length; i++)
            {
                Color emission = Contains(pattern, i)
                    ? (solved ? solvedEmission : connectedPointEmission)
                    : pattern.IsTarget(i) ? targetPointEmission : idlePointEmission;
                SetEmission(pointRenderers[i], emission);
            }
        }

        Color lineEmission = solved ? solvedEmission : strokeEmission;
        if (strokeBars != null)
        {
            for (int i = 0; i < strokeBars.Length; i++)
            {
                bool active = i + 1 < pattern.Connected.Count;
                if (strokeBars[i] == null)
                {
                    continue;
                }

                strokeBars[i].gameObject.SetActive(active);
                if (active)
                {
                    PlaceBar(
                        strokeBars[i],
                        minigame.GetPointPosition(pattern.Connected[i]),
                        minigame.GetPointPosition(pattern.Connected[i + 1]));
                    SetEmission(strokeBars[i].GetComponent<Renderer>(), lineEmission);
                }
            }
        }

        // Línea en vivo: del último punto conectado hasta el puntero mientras se mantiene el clic.
        if (liveStrokeBar != null)
        {
            bool live = minigame.IsActive && pattern.IsDrawing && minigame.IsPointerDown && pattern.Connected.Count > 0;
            liveStrokeBar.gameObject.SetActive(live);
            if (live)
            {
                PlaceBar(
                    liveStrokeBar,
                    minigame.GetPointPosition(pattern.Connected[pattern.Connected.Count - 1]),
                    minigame.PointerPosition);
                SetEmission(liveStrokeBar.GetComponent<Renderer>(), strokeEmission);
            }
        }
    }

    private void DrawMap()
    {
        SensorBase sensor = screen != null ? screen.Sensor : null;
        bool scanning = sensor != null && sensor.IsScanActive;
        if (mapRoot != null)
        {
            mapRoot.SetActive(scanning);
        }

        if (!scanning)
        {
            // Fuera del escaneo no queda nada dibujado ni ningún parpadeo pendiente: el próximo
            // escaneo vuelve a sondear desde cero.
            shownScanId = -1;
            shownUpdateCount = -1;
            shownSegmentCount = 0;
            blinkRemaining = 0f;
            SetActive(fillBars, false);
            SetActive(sectorOutline, false);
            SetScanAreaVisible(false);
            return;
        }

        // El terreno se re-sondea al iniciar el escaneo y en cada actualización informativa
        // (3 veces en 4 s para el Izquierdo, S3-01), para que la línea siga al vehículo en marcha.
        if (sensor.CurrentScanId != shownScanId || sensor.UpdateCountInCurrentScan != shownUpdateCount)
        {
            bool isInformationUpdate = sensor.CurrentScanId == shownScanId;
            shownScanId = sensor.CurrentScanId;
            shownUpdateCount = sensor.UpdateCountInCurrentScan;

            LateralTerrainScanner currentScanner = Scanner;
            CurrentScan = currentScanner != null ? currentScanner.Scan() : null;
            TerrainScanCount++;
            DrawScan();

            // Solo las actualizaciones parpadean; el primer trazado del escaneo aparece directo.
            if (isInformationUpdate)
            {
                blinkRemaining = ContourBlinkDuration;
            }
        }

        ApplyContourVisibility();
    }

    /// <summary>
    /// Enciende o apaga la línea de terreno firme según los segmentos del escaneo vigente y el
    /// parpadeo en curso. Se aplica cada cuadro, porque el parpadeo cambia sin que cambie el escaneo.
    /// </summary>
    private void ApplyContourVisibility()
    {
        if (contourBars == null)
        {
            return;
        }

        bool lineVisible = !IsContourBlinking;
        for (int i = 0; i < contourBars.Length; i++)
        {
            if (contourBars[i] != null)
            {
                contourBars[i].gameObject.SetActive(lineVisible && i < shownSegmentCount);
            }
        }
    }

    private void DrawScan()
    {
        TerrainEdgeScan scan = CurrentScan;
        int samples = scan != null ? scan.SampleCount : 0;

        if (coverageDots != null)
        {
            Rect bounds = MapClipBounds;
            for (int i = 0; i < coverageDots.Length; i++)
            {
                bool active = i < samples;
                if (active)
                {
                    Vector2 p = MapPoint(scan.GetCoveragePoint(i));
                    active = bounds.Contains(p);
                    if (active)
                    {
                        coverageDots[i].localPosition = ToMap(scan.GetCoveragePoint(i), coverageDots[i].localPosition.z);
                    }
                }
                coverageDots[i].gameObject.SetActive(active);
            }
        }

        // Ninguno de los dos mapas dibuja ya el contorno amarillo: el Izquierdo rellena el terreno
        // transitable y delimita la orilla con el relleno, sin línea amarilla.
        shownSegmentCount = 0;
        if (contourBars != null)
        {
            for (int i = 0; i < contourBars.Length; i++)
            {
                if (contourBars[i] != null)
                {
                    contourBars[i].gameObject.SetActive(false);
                }
            }
        }

        DrawScanArea(scan);
        DrawFill(scan, samples);
        DrawSectorOutline(scan, samples);
    }

    /// <summary>
    /// Pinta el área que el sensor puede escanear: el abanico completo de la cobertura, desde el borde
    /// interior (carrocería) hasta el alcance de cada muestra sondeada. Va por debajo de los rayos, que
    /// siguen marcando el terreno transitable.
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

        LateralTerrainScanner currentScanner = Scanner;
        float inner = currentScanner != null ? currentScanner.InnerRadius : DefaultInnerRadius;
        SensorMapScanArea.Stats stats = SensorMapScanArea.Build(
            scanArea.sharedMesh,
            scan,
            mapVehiclePosition,
            mapScale,
            inner,
            MapClipBounds);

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

    /// <summary>
    /// Rellena con barras el terreno transitable: desde el vehículo hasta el límite firme de cada
    /// muestra (borde si lo hay, cobertura completa si no). Las muestras no transitables quedan sin
    /// relleno, distinguiéndose del terreno detectado como no transitable.
    /// </summary>
    private void DrawFill(TerrainEdgeScan scan, int samples)
    {
        Vector2 origin = MapPoint(Vector2.zero);
        if (fillBars != null)
        {
            Rect bounds = MapClipBounds;
            for (int i = 0; i < fillBars.Length; i++)
            {
                bool active = scan != null && i < samples && scan.IsTransitableAt(i);
                fillBars[i].gameObject.SetActive(active);
                if (active)
                {
                    float angle = scan.GetAngle(i);
                    float radius = scan.GetFillRadius(i);
                    Vector2 edge = Polar(angle, radius);
                    PlaceBarClipped(fillBars[i], origin, MapPoint(edge), bounds);
                }
            }
        }
    }

    /// <summary>
    /// Dibuja el contorno del sector escaneado: segmentos entre los puntos consecutivos del borde
    /// de la cobertura (el abanico), con un color distinto al relleno transitable.
    /// </summary>
    private void DrawSectorOutline(TerrainEdgeScan scan, int samples)
    {
        if (sectorOutline == null)
        {
            return;
        }

        int segments = samples > 0 ? samples - 1 : 0;
        Rect bounds = MapClipBounds;
        for (int i = 0; i < sectorOutline.Length; i++)
        {
            bool active = scan != null && i < segments;
            sectorOutline[i].gameObject.SetActive(active);
            if (active)
            {
                PlaceBarClipped(sectorOutline[i], MapPoint(scan.GetCoveragePoint(i)), MapPoint(scan.GetCoveragePoint(i + 1)), bounds);
            }
        }
    }

    private static Vector2 Polar(float angle, float radius)
    {
        float radians = angle * Mathf.Deg2Rad;
        return new Vector2(Mathf.Sin(radians), Mathf.Cos(radians)) * radius;
    }

    private Vector2 MapPoint(Vector2 terrainPoint)
    {
        return mapVehiclePosition + terrainPoint * mapScale;
    }

    private Vector3 ToMap(Vector2 terrainPoint, float z)
    {
        Vector2 point = MapPoint(terrainPoint);
        return new Vector3(point.x, point.y, z);
    }

    private static void PlaceBar(Transform bar, Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        Vector2 middle = (from + to) * 0.5f;
        bar.localPosition = new Vector3(middle.x, middle.y, bar.localPosition.z);
        bar.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        Vector3 scale = bar.localScale;
        scale.x = Mathf.Max(0.001f, delta.magnitude);
        bar.localScale = scale;
    }

    /// <summary>Coloca una barra recortada al rectángulo del mapa. Oculta la barra si no cruza el rect.</summary>
    private void PlaceBarClipped(Transform bar, Vector2 from, Vector2 to, Rect bounds)
    {
        if (bar == null)
        {
            return;
        }
        if (!TryClipToBounds(from, to, bounds, out Vector2 clippedFrom, out Vector2 clippedTo))
        {
            bar.gameObject.SetActive(false);
            return;
        }
        PlaceBar(bar, clippedFrom, clippedTo);
    }

    /// <summary>Recorta el segmento from→to al rectángulo <paramref name="bounds"/> (Liang-Barsky). False si no cruza.</summary>
    private static bool TryClipToBounds(Vector2 from, Vector2 to, Rect bounds, out Vector2 clippedFrom, out Vector2 clippedTo)
    {
        clippedFrom = from;
        clippedTo = to;
        float t0 = 0f, t1 = 1f;
        Vector2 delta = to - from;
        if (!ClipAxis(ref t0, ref t1, from.x, delta.x, bounds.xMin, bounds.xMax)) return false;
        if (!ClipAxis(ref t0, ref t1, from.y, delta.y, bounds.yMin, bounds.yMax)) return false;
        clippedFrom = from + delta * t0;
        clippedTo = from + delta * t1;
        return true;
    }

    private static bool ClipAxis(ref float t0, ref float t1, float p, float d, float min, float max)
    {
        if (Mathf.Abs(d) < 1e-6f)
        {
            return p >= min && p <= max;
        }
        float tA = (min - p) / d;
        float tB = (max - p) / d;
        if (tA > tB) { float tmp = tA; tA = tB; tB = tmp; }
        t0 = Mathf.Max(t0, tA);
        t1 = Mathf.Min(t1, tB);
        return t0 <= t1;
    }

    /// <summary>True si alguna barra activa tiene extremos fuera del rectángulo del mapa.</summary>
    public bool HasBarOutsidePanel()
    {
        return HasBarOutside(fillBars) || HasBarOutside(sectorOutline);
    }

    private bool HasBarOutside(Transform[] bars)
    {
        if (bars == null)
        {
            return false;
        }

        Rect bounds = MapClipBounds;
        foreach (Transform bar in bars)
        {
            if (bar == null || !bar.gameObject.activeSelf)
            {
                continue;
            }
            // Tras el recorte, los extremos caen en el borde; basta comprobar que el centro está dentro.
            Vector3 p = bar.localPosition;
            if (p.x < bounds.xMin || p.x > bounds.xMax
                || p.y < bounds.yMin || p.y > bounds.yMax)
            {
                return true;
            }
        }
        return false;
    }

    private void SetEmission(Renderer target, Color emission)
    {
        if (target == null)
        {
            return;
        }

        if (block == null)
        {
            block = new MaterialPropertyBlock();
        }

        block.SetColor(EmissionColorId, emission);
        target.SetPropertyBlock(block);
    }

    private static bool Contains(PatternLock pattern, int point)
    {
        for (int i = 0; i < pattern.Connected.Count; i++)
        {
            if (pattern.Connected[i] == point)
            {
                return true;
            }
        }

        return false;
    }

    private static int CountActive(Transform[] items)
    {
        int count = 0;
        if (items == null)
        {
            return count;
        }

        foreach (Transform item in items)
        {
            if (item != null && item.gameObject.activeSelf)
            {
                count++;
            }
        }

        return count;
    }

    private static bool AnyActive(Transform[] items)
    {
        if (items == null)
        {
            return false;
        }

        foreach (Transform item in items)
        {
            if (item != null && item.gameObject.activeSelf)
            {
                return true;
            }
        }

        return false;
    }

    private static void SetActive(Transform[] items, bool active)
    {
        if (items == null)
        {
            return;
        }

        foreach (Transform item in items)
        {
            if (item != null)
            {
                item.gameObject.SetActive(active);
            }
        }
    }
}
