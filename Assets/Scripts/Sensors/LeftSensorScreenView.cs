using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pantalla del Sensor Izquierdo (S3-06): la cuadrícula de 9 puntos vive en su grupo propio, centrado
/// en el display, y es lo único visible mientras hay un intento del minijuego: los puntos señalados en
/// verde, el trazo entre los puntos conectados y una línea en vivo hasta el puntero. Al resolverse y
/// arrancar el escaneo la cuadrícula se apaga entera (también el patrón ya resuelto) y solo se ve el
/// mapa, centrado. El mapa muestra las dos ventanas laterales con el relleno del terreno transitable y
/// el contorno de cada ventana, cortado en el hueco del frente y del abanico trasero; se sondea al
/// iniciar cada escaneo. El monstruo se marca con un punto azul, en su posición real si cae dentro de
/// alguna ventana y pegado al borde del mapa en su dirección si queda fuera. Sin energía o sin foco,
/// todo apagado.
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
    [Tooltip("Posición del vehículo en el mapa (m sobre la pantalla). Centrada: el semicírculo de 50 m entra completo alrededor.")]
    [SerializeField] private Vector2 mapVehiclePosition = Vector2.zero;
    [Tooltip("Metros de pantalla por metro de terreno. A 0,005 los 50 m redondos caben en el display de 0,9 × 0,55 m con el vehículo centrado.")]
    [SerializeField] private float mapScale = 0.005f;

    [Header("Indicadores del mapa")]
    [Tooltip("Barras que rellenan el terreno transitable (una por muestra sondeada).")]
    [SerializeField] private Transform[] fillBars;
    [Tooltip("Segmentos del contorno del sector escaneado (borde del abanico).")]
    [SerializeField] private Transform[] sectorOutline;
    [Tooltip("Malla del área que el sensor puede escanear (la mancha verde del mapa).")]
    [SerializeField] private MeshFilter scanArea;

    [Header("Meta")]
    [Tooltip("Triángulo blanco de la meta. Vacío = la vista lo construye en ejecución bajo el mapa.")]
    [SerializeField] private Transform goalMarker;
    [Tooltip("Meta a la que apunta el triángulo. Vacía = se busca en la escena.")]
    [SerializeField] private GoalBeacon goal;

    [Header("Monstruo")]
    [Tooltip("Punto azul del monstruo. Vacío = la vista lo construye en ejecución bajo el mapa.")]
    [SerializeField] private Transform monsterMarker;
    [Tooltip("Monstruo marcado en el mapa. Vacío = se busca en la escena.")]
    [SerializeField] private RearSensorMonster monster;

    /// <summary>Margen (m) que se deja alrededor del abanico dentro del área del mapa.</summary>
    public const float MapClipMargin = 0.005f;

    /// <summary>Alcance lateral (m) del GDD 16.8.3, mientras la escena no tenga escáner.</summary>
    private const float DefaultLateralRange = 50f;

    /// <summary>Alcance trasero (m) del GDD 16.8.3, mientras la escena no tenga escáner: redondo, 50 m.</summary>
    private const float DefaultRearRange = 50f;

    /// <summary>Radio interior (m) del GDD 16.8.3 (borde interior del abanico), mientras no haya escáner.</summary>
    private const float DefaultInnerRadius = 2.2f;

    [Header("Colores (emisión)")]
    [SerializeField, ColorUsage(false, true)] private Color idlePointEmission = new Color(0.12f, 0.12f, 0.14f);
    [SerializeField, ColorUsage(false, true)] private Color targetPointEmission = new Color(0.1f, 1.2f, 0.25f);
    [SerializeField, ColorUsage(false, true)] private Color connectedPointEmission = new Color(0.6f, 1.6f, 2f);
    [SerializeField, ColorUsage(false, true)] private Color strokeEmission = new Color(0.4f, 0.9f, 1f);

    /// <summary>Duración (s) del parpadeo de la línea de contorno en cada actualización (S3-07).</summary>
    public const float ContourBlinkDuration = 0.1f;

    private MaterialPropertyBlock block;
    private bool scannerSearchAttempted;
    private bool goalSearchAttempted;
    private bool monsterSearchAttempted;
    private int shownScanId = -1;
    private int shownUpdateCount = -1;
    private bool[] contourDrawnMask;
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

    /// <summary>Raíz del grupo del minijuego (para las pruebas: posición y visibilidad).</summary>
    public GameObject GridRoot => gridRoot;

    /// <summary>True mientras el área que el sensor puede escanear (verde) se ve pintada en el mapa.</summary>
    public bool IsScanAreaVisible => IsMapVisible && scanArea != null && scanArea.gameObject.activeSelf;

    /// <summary>Muestras sondeadas con las que se pintó el área del escaneo.</summary>
    public int CoverageAreaSampleCount { get; private set; }

    /// <summary>Alcance máximo (m de terreno) pintado en el área del escaneo: el borde exterior del abanico.</summary>
    public float CoverageAreaMaxRadius { get; private set; }

    /// <summary>Alcance mínimo (m de terreno) pintado: el borde interior, pegado a la carrocería.</summary>
    public float CoverageAreaMinRadius { get; private set; }

    /// <summary>Amplitud angular (grados) de la ventana más ancha pintada: cada lateral mide 80°.</summary>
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
    public int VisibleFillSegmentCount => SensorMapView.CountActive(fillBars);

    /// <summary>True si algún segmento del contorno del sector escaneado está visible.</summary>
    public bool IsSectorOutlineVisible => SensorMapView.AnyActive(sectorOutline);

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
    /// Área del mapa (espacio local del panel) a la que se recorta el dibujo: el semicírculo que sondea
    /// el escáner alrededor del icono del vehículo —alcance lateral a cada lado y alcance trasero, que
    /// con la cobertura redonda de 50 m son el mismo— más un margen. Se deriva de la posición del
    /// vehículo en el mapa, de la escala y de los alcances del escáner, así que mover el icono o cambiar
    /// la escala no vuelve a dejar medio abanico cortado contra un rectángulo fijo que ya no le quedaba.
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
    public int VisibleSectorSegmentCount => SensorMapView.CountActive(sectorOutline);

    /// <summary>Marcador triangular blanco de la meta (null mientras no se haya dibujado el mapa).</summary>
    public Transform GoalMarker => goalMarker;

    /// <summary>True si el triángulo blanco de la meta se ve pegado al borde del mapa.</summary>
    public bool IsGoalMarkerVisible => IsMapVisible && goalMarker != null && goalMarker.gameObject.activeSelf;

    /// <summary>
    /// Meta a la que apunta el triángulo. Si queda vacía, la vista la busca una vez en la escena; la
    /// asignación vacía a propósito (pruebas sin meta) también marca la búsqueda como hecha.
    /// </summary>
    public GoalBeacon Goal
    {
        get
        {
            if (goal == null && !goalSearchAttempted)
            {
                goalSearchAttempted = true;
                goal = FindFirstObjectByType<GoalBeacon>();
            }

            return goal;
        }
        set
        {
            goal = value;
            goalSearchAttempted = true;
        }
    }

    /// <summary>Punto azul del monstruo en el mapa (null mientras no se haya dibujado el mapa).</summary>
    public Transform MonsterMarker => monsterMarker;

    /// <summary>True si el punto azul del monstruo se ve en el mapa.</summary>
    public bool IsMonsterMarkerVisible => IsMapVisible && monsterMarker != null && monsterMarker.gameObject.activeSelf;

    /// <summary>
    /// Monstruo marcado en el mapa. Si queda vacío, la vista lo busca una vez en la escena; la
    /// asignación vacía a propósito (pruebas sin monstruo) también marca la búsqueda como hecha. La
    /// propiedad permite inyectarlo en las pruebas sin depender de la escena.
    /// </summary>
    public RearSensorMonster Monster
    {
        get
        {
            if (monster == null && !monsterSearchAttempted)
            {
                monsterSearchAttempted = true;
                monster = FindFirstObjectByType<RearSensorMonster>();
            }

            return monster;
        }
        set
        {
            monster = value;
            monsterSearchAttempted = true;
        }
    }

    /// <summary>Posición del icono del vehículo en el mapa (m, plano del panel).</summary>
    public Vector2 MapVehiclePosition => mapVehiclePosition;

    /// <summary>Metros de pantalla por metro de terreno con el que se dibuja el mapa.</summary>
    public float MapScale => mapScale;

    /// <summary>Cantidad de puntos de cobertura visibles (una por muestra sondeada).</summary>
    public int VisibleCoverageDotCount => SensorMapView.CountActive(coverageDots);

    /// <summary>
    /// Alcance (m de terreno) que dibuja la barra de relleno de la muestra <paramref name="index"/>:
    /// distancia del icono del vehículo al extremo dibujado de la barra, o 0 si esa muestra no se ve.
    /// Delata un área de mapa demasiado pequeña: la barra sigue encendida pero pierde alcance.
    /// </summary>
    public float VisibleFillRadius(int index)
    {
        return SensorMapView.VisibleFillRadius(CurrentScan, fillBars, mapVehiclePosition, mapScale, index);
    }

    /// <summary>Cantidad de segmentos visibles de la línea de terreno firme.</summary>
    public int VisibleContourSegmentCount => SensorMapView.CountActive(contourBars);

    /// <summary>Cantidad de trazos visibles entre puntos conectados.</summary>
    public int VisibleStrokeCount => SensorMapView.CountActive(strokeBars);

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
        DrawGoal();
        DrawMonster();
    }

    /// <summary>Apaga todo lo que dibuja la pantalla, sin tocar el estado del sensor ni del minijuego.</summary>
    private void Blank()
    {
        if (gridRoot != null) gridRoot.SetActive(false);
        if (mapRoot != null) mapRoot.SetActive(false);
        if (liveStrokeBar != null) liveStrokeBar.gameObject.SetActive(false);
        if (goalMarker != null) goalMarker.gameObject.SetActive(false);
        if (monsterMarker != null) monsterMarker.gameObject.SetActive(false);
        SensorMapView.SetActive(fillBars, false);
        SensorMapView.SetActive(sectorOutline, false);
        SensorMapView.SetActive(contourBars, false);
        SetScanAreaVisible(false);
        // Al perder el foco se olvida el último escaneo dibujado: al volver con el escaneo aún
        // activo (cambio de sensor) el mapa debe redibujarse completo (relleno y sector).
        shownScanId = -1;
        shownUpdateCount = -1;
        contourDrawnMask = null;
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

        // Mientras corre el escaneo la cuadrícula se apaga entera (también el patrón ya resuelto en
        // verde): la pantalla muestra solo el mapa. Fuera del escaneo la cuadrícula es lo único visible.
        bool scanning = sensor != null && sensor.IsScanActive;
        bool visible = minigame != null && minigame.IsActive && !scanning;
        if (gridRoot != null)
        {
            gridRoot.SetActive(visible);
        }

        if (!visible)
        {
            // La cuadrícula queda apagada entera; se limpian sus trazos para que el estado quede
            // coherente si vuelve a encenderse (intento nuevo).
            if (liveStrokeBar != null)
            {
                liveStrokeBar.gameObject.SetActive(false);
            }

            if (strokeBars != null)
            {
                for (int i = 0; i < strokeBars.Length; i++)
                {
                    if (strokeBars[i] != null)
                    {
                        strokeBars[i].gameObject.SetActive(false);
                    }
                }
            }

            return;
        }

        if (pointRenderers != null)
        {
            for (int i = 0; i < pointRenderers.Length; i++)
            {
                Color emission = Contains(pattern, i)
                    ? connectedPointEmission
                    : pattern.IsTarget(i) ? targetPointEmission : idlePointEmission;
                SetEmission(pointRenderers[i], emission);
            }
        }

        Color lineEmission = strokeEmission;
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
                    SensorMapView.PlaceBar(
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
                SensorMapView.PlaceBar(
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
            contourDrawnMask = null;
            blinkRemaining = 0f;
            SensorMapView.SetActive(fillBars, false);
            SensorMapView.SetActive(sectorOutline, false);
            SensorMapView.SetActive(contourBars, false);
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
    /// parpadeo en curso. La visibilidad se multiplica por lo que dibujó la última actualización (la
    /// máscara del contorno): el parpadeo apaga la línea entera y la vuelve a encender tal como
    /// estaba, sin apagar por índice. Se aplica cada cuadro, porque el parpadeo cambia sin que cambie
    /// el escaneo.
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
            if (contourBars[i] == null)
            {
                continue;
            }

            bool drawn = contourDrawnMask != null && i < contourDrawnMask.Length && contourDrawnMask[i];
            contourBars[i].gameObject.SetActive(lineVisible && drawn);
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
                    Vector2 p = SensorMapView.MapPoint(mapVehiclePosition, mapScale, scan.GetCoveragePoint(i));
                    active = bounds.Contains(p);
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

        // La línea amarilla del borde que tocó cada rayo (S6-11). La máscara guarda qué barras
        // quedaron dibujadas para que el parpadeo (S3-07) apague la línea entera y la devuelva tal
        // cual, sin apagarla por índice.
        DrawScanArea(scan);
        SensorMapView.DrawFill(scan, fillBars, mapVehiclePosition, mapScale, MapClipBounds);
        SensorMapView.DrawSectorOutline(scan, sectorOutline, mapVehiclePosition, mapScale, MapClipBounds);
        SensorMapView.DrawEdgeContour(scan, contourBars, mapVehiclePosition, mapScale, MapClipBounds);
        contourDrawnMask = SensorMapView.ActiveMask(contourBars);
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
        SensorMapScanArea.Stats stats = SensorMapView.DrawScanArea(
            scanArea,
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
    /// Dibuja el triángulo blanco de la meta pegado al borde del mapa lateral y trasero. La meta se
    /// busca una vez; su posición se pasa al plano del vehículo con el escáner y de ahí al del panel, y
    /// el marcador se coloca en el borde de <see cref="MapClipBounds"/> en esa dirección apuntando
    /// hacia ella. Solo se ve mientras el mapa está visible (fuera del escaneo, sin energía o sin
    /// foco, oculto); sin meta no se dibuja.
    /// </summary>
    private void DrawGoal()
    {
        if (goalMarker == null && mapRoot != null)
        {
            goalMarker = SensorMapView.EnsureGoalMarker(
                mapRoot.transform,
                SensorMapView.FirstMapMaterial(sectorOutline, coverageDots, fillBars));
        }

        GoalBeacon beacon = Goal;
        LateralTerrainScanner currentScanner = Scanner;
        if (!IsMapVisible || goalMarker == null || beacon == null || currentScanner == null)
        {
            if (goalMarker != null)
            {
                goalMarker.gameObject.SetActive(false);
            }

            return;
        }

        Vector3 local = currentScanner.transform.InverseTransformPoint(beacon.transform.position);
        Vector2 goalPoint = SensorMapView.MapPoint(mapVehiclePosition, mapScale, new Vector2(local.x, local.z));
        SensorMapView.PlaceGoalMarker(goalMarker, mapVehiclePosition, goalPoint, MapClipBounds);
    }

    /// <summary>
    /// Dibuja el punto azul del monstruo: en su posición real del mapa si cae dentro de alguna de las dos
    /// ventanas laterales y, si queda fuera, pegado al borde de <see cref="MapClipBounds"/> en su
    /// dirección —la misma regla que la brújula de la meta— para que se vea siempre. El monstruo se busca
    /// una vez; su posición se pasa al plano del vehículo con el escáner y de ahí al del panel. Solo se ve
    /// mientras el mapa está visible (fuera del escaneo, sin energía o sin foco, oculto); sin monstruo no
    /// se dibuja.
    /// </summary>
    private void DrawMonster()
    {
        if (monsterMarker == null && mapRoot != null)
        {
            monsterMarker = SensorMapView.EnsureMonsterMarker(
                mapRoot.transform,
                SensorMapView.FirstMapMaterial(sectorOutline, coverageDots, fillBars));
        }

        RearSensorMonster target = Monster;
        LateralTerrainScanner currentScanner = Scanner;
        if (!IsMapVisible || monsterMarker == null || target == null || currentScanner == null)
        {
            if (monsterMarker != null)
            {
                monsterMarker.gameObject.SetActive(false);
            }

            return;
        }

        Vector3 local = currentScanner.transform.InverseTransformPoint(target.transform.position);
        Vector2 point = SensorMapView.MapPoint(mapVehiclePosition, mapScale, new Vector2(local.x, local.z));
        SensorMapView.PlaceMonsterMarker(monsterMarker, mapVehiclePosition, point, MapClipBounds, currentScanner.IsInCoverage(local));
    }

    /// <summary>True si alguna barra activa tiene extremos fuera del rectángulo del mapa.</summary>
    public bool HasBarOutsidePanel()
    {
        Rect bounds = MapClipBounds;
        return SensorMapView.HasBarOutside(fillBars, bounds)
            || SensorMapView.HasBarOutside(sectorOutline, bounds);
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
}
