using UnityEngine;

/// <summary>
/// Pantalla del Sensor Trasero (S3-08): la fila de tres casillas con los números 1, 2 y 3 vive en su
/// grupo propio, centrado en el display, y es lo único visible mientras el intento está en curso; al
/// resolverse y arrancar el escaneo las casillas se apagan enteras y aparece el mapa centrado, con la
/// capa topográfica del abanico de cobertura (puntos morados), el relleno del terreno transitable, la
/// línea amarilla del borde que tocó cada rayo y el icono del vehículo. Sin leyenda: el estado del
/// borde se lee en el relleno, el contorno y la línea amarilla, no en un texto. El
/// <see cref="RearSensorMonster"/> se marca con un punto azul que sigue su
/// posición cada cuadro: en su sitio real del mapa si cae dentro de la cobertura y oculto si queda
/// fuera. El terreno se sondea solo al iniciar
/// cada escaneo: las actualizaciones de 40 fps del Sensor Trasero
/// (<see cref="SensorBase.UpdateCountInCurrentScan"/>) no vuelven a sondear el terreno, solo hacen
/// parpadear la línea del borde (S3-07), igual que en el Izquierdo. Sin energía o sin foco, todo
/// apagado.
/// </summary>
public class RearSensorScreenView : MonoBehaviour
{
    [SerializeField] private RearSensorMinigame minigame;
    [SerializeField] private SensorScreen screen;
    [SerializeField] private RearTerrainScanner scanner;

    [Header("Casillas")]
    [SerializeField] private GameObject cellsRoot;
    [SerializeField] private RearSensorCell[] cells;

    [Header("Mapa")]
    [SerializeField] private GameObject mapRoot;
    [SerializeField] private Transform[] coverageDots;
    [SerializeField] private Transform[] contourBars;
    [SerializeField] private Transform monsterMarker;
    [SerializeField] private RearSensorMonster monster;
    [Tooltip("Posición del vehículo en el mapa (m sobre la pantalla).")]
    [SerializeField] private Vector2 mapVehiclePosition = new Vector2(0f, 0.16f);
    [Tooltip("Metros de pantalla por metro de terreno.")]
    [SerializeField] private float mapScale = 0.005f;

    [Header("Indicadores del mapa")]
    [Tooltip("Barras que rellenan el terreno transitable (una por muestra sondeada).")]
    [SerializeField] private Transform[] fillBars;
    [Tooltip("Segmentos del contorno del sector escaneado (borde del abanico).")]
    [SerializeField] private Transform[] sectorOutline;
    [Tooltip("Malla del área que el sensor puede escanear (la mancha verde del mapa).")]
    [SerializeField] private MeshFilter scanArea;
    [Tooltip("Rectángulo visible del mapa (espacio local): el dibujo se recorta a estos límites.")]
    [SerializeField] private Rect mapBounds = new Rect(-0.42f, -0.26f, 0.84f, 0.44f);

    [Header("Meta")]
    [Tooltip("Triángulo blanco de la meta. Vacío = la vista lo construye en ejecución bajo el mapa.")]
    [SerializeField] private Transform goalMarker;
    [Tooltip("Meta a la que apunta el triángulo. Vacía = se busca en la escena.")]
    [SerializeField] private GoalBeacon goal;

    /// <summary>Radio interior (m) del GDD 16.8.3 (borde interior del abanico), mientras no haya escáner.</summary>
    private const float DefaultInnerRadius = 2.2f;

    private bool scannerSearchAttempted;
    private bool goalSearchAttempted;
    private bool monsterSearchAttempted;
    private int shownScanId = -1;
    private int shownUpdateCount = -1;
    private bool[] contourDrawnMask;
    private SensorMapView.ContourBlink contourBlink;

    /// <summary>Último escaneo del terreno dibujado (null si no hay escáner).</summary>
    public TerrainEdgeScan CurrentScan { get; private set; }

    /// <summary>Veces que se sondeó el terreno: una por cada escaneo distinto del sensor.</summary>
    public int TerrainScanCount { get; private set; }

    /// <summary>True mientras se ve la fila de casillas del minijuego.</summary>
    public bool IsCellsVisible => cellsRoot != null && cellsRoot.activeSelf;

    /// <summary>True mientras se ve el mapa del terreno.</summary>
    public bool IsMapVisible => mapRoot != null && mapRoot.activeSelf;

    /// <summary>Raíz de lo dibujado en el mapa (para las pruebas: en ella no debe quedar ningún texto).</summary>
    public GameObject MapRoot => mapRoot;

    /// <summary>Raíz del grupo de las tres casillas (para las pruebas: posición y visibilidad).</summary>
    public GameObject CellsRoot => cellsRoot;

    /// <summary>Posición del icono del vehículo en el mapa (m, plano del panel).</summary>
    public Vector2 MapVehiclePosition => mapVehiclePosition;

    /// <summary>Metros de pantalla por metro de terreno con el que se dibuja el mapa.</summary>
    public float MapScale => mapScale;

    /// <summary>Rectángulo del panel al que se recorta el dibujo del mapa.</summary>
    public Rect MapBounds => mapBounds;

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

    /// <summary>True mientras el área que el sensor puede escanear (verde) se ve pintada en el mapa.</summary>
    public bool IsScanAreaVisible => IsMapVisible && scanArea != null && scanArea.gameObject.activeSelf;

    /// <summary>Muestras sondeadas con las que se pintó el área del escaneo.</summary>
    public int CoverageAreaSampleCount { get; private set; }

    /// <summary>Alcance máximo (m de terreno) pintado en el área del escaneo: el borde exterior del abanico.</summary>
    public float CoverageAreaMaxRadius { get; private set; }

    /// <summary>Alcance mínimo (m de terreno) pintado: el borde interior, pegado a la carrocería.</summary>
    public float CoverageAreaMinRadius { get; private set; }

    /// <summary>Amplitud angular (grados) del área pintada: el abanico trasero completo.</summary>
    public float CoverageAreaAngularSpan { get; private set; }

    /// <summary>Cantidad de casillas visibles (0 si el grupo está oculto).</summary>
    public int VisibleCellCount => IsCellsVisible ? CountActiveCells() : 0;

    /// <summary>Cantidad de barras del contorno amarillo visibles: el borde que tocó cada rayo (0 si el mapa está oculto).</summary>
    public int VisibleContourSegmentCount => IsMapVisible ? SensorMapView.CountActive(contourBars) : 0;

    /// <summary>True mientras la línea de contorno está apagada por el parpadeo de una actualización del escaneo (S3-07).</summary>
    public bool IsContourBlinking => contourBlink.IsBlinking;

    /// <summary>
    /// Alcance (m de terreno) que dibuja la barra de relleno de la muestra <paramref name="index"/>:
    /// distancia del icono del vehículo al extremo dibujado de la barra, o 0 si esa muestra no se ve.
    /// Es lo que deja ver que el rayo sale y se queda justo donde el terreno deja de ser firme.
    /// </summary>
    public float VisibleFillRadius(int index)
    {
        return SensorMapView.VisibleFillRadius(CurrentScan, fillBars, mapVehiclePosition, mapScale, index);
    }


    /// <summary>Cantidad de puntos del abanico de cobertura visibles (0 si el mapa está oculto).</summary>
    public int VisibleCoverageDotCount => IsMapVisible ? SensorMapView.CountActive(coverageDots) : 0;

    /// <summary>True si el marcador azul del monstruo está visible en el mapa.</summary>
    public bool IsMonsterMarkerVisible => IsMapVisible && monsterMarker != null && monsterMarker.gameObject.activeSelf;

    /// <summary>Punto azul del monstruo en el mapa (null mientras no se haya dibujado el mapa).</summary>
    public Transform MonsterMarker => monsterMarker;

    /// <summary>
    /// Monstruo marcado en la pantalla. Si queda vacío, la vista lo busca una vez en la escena; la
    /// asignación vacía a propósito (pruebas sin monstruo) también marca la búsqueda como hecha. La
    /// propiedad permite inyectarlo en las pruebas sin depender de la escena.
    /// </summary>
    public RearSensorMonster Monster
    {
        get
        {
            if (monster == null && !monsterSearchAttempted)
            {
                monster = FindFirstObjectByType<RearSensorMonster>();
                if (monster != null)
                {
                    monsterSearchAttempted = true;
                }
            }

            return monster;
        }
        set
        {
            monster = value;
            monsterSearchAttempted = true;
        }
    }

    /// <summary>Escáner del terreno (se resuelve en el vehículo o en la escena si queda vacío).</summary>
    public RearTerrainScanner Scanner
    {
        get
        {
            if (scanner == null && !scannerSearchAttempted)
            {
                scannerSearchAttempted = true;
                VehicleSensorController sensors = screen != null ? screen.SensorController : null;
                if (sensors != null)
                {
                    scanner = sensors.GetComponentInParent<RearTerrainScanner>();
                }

                if (scanner == null)
                {
                    scanner = GetComponentInParent<RearTerrainScanner>();
                }

                if (scanner == null)
                {
                    scanner = FindFirstObjectByType<RearTerrainScanner>();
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
        RearSensorMinigame target,
        SensorScreen sensorScreen,
        GameObject cellsGroup,
        RearSensorCell[] targetCells,
        GameObject map,
        Transform[] coverage,
        Transform[] contour,
        Transform monsterMarker,
        Vector2 vehiclePosition,
        float scale,
        Transform[] fill = null,
        Transform[] sector = null,
        MeshFilter area = null)
    {
        minigame = target;
        screen = sensorScreen;
        cellsRoot = cellsGroup;
        cells = targetCells;
        mapRoot = map;
        coverageDots = coverage;
        contourBars = contour;
        this.monsterMarker = monsterMarker;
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

    /// <summary>True si el sector activo queda por debajo del vehículo en el mapa (detrás).</summary>
    public bool IsActiveSectorOnRearSide()
    {
        if (sectorOutline == null) return false;
        foreach (Transform bar in sectorOutline)
        {
            if (bar != null && bar.gameObject.activeSelf && bar.localPosition.y < mapVehiclePosition.y)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Redibuja la pantalla con el estado actual del minijuego y del sensor.</summary>
    public void Refresh()
    {
        // Apagado por energía 0 o pantalla sin foco: se queda a oscuras (S4-02, S5-20).
        if (screen != null && (!screen.IsPowered || !screen.IsFocused))
        {
            Blank();
            return;
        }

        DrawCells();
        DrawMap();
        DrawMonster();
        DrawGoal();
    }

    /// <summary>Apaga todo lo que dibuja la pantalla, sin tocar el estado del sensor ni del minijuego.</summary>
    private void Blank()
    {
        if (cellsRoot != null) cellsRoot.SetActive(false);
        if (mapRoot != null) mapRoot.SetActive(false);
        if (monsterMarker != null) monsterMarker.gameObject.SetActive(false);
        if (goalMarker != null) goalMarker.gameObject.SetActive(false);
        SensorMapView.SetActive(fillBars, false);
        SensorMapView.SetActive(sectorOutline, false);
        SensorMapView.SetActive(contourBars, false);
        SetScanAreaVisible(false);
        // Al perder el foco se olvida el último escaneo dibujado: al volver con el escaneo aún
        // activo (cambio de sensor) el mapa debe redibujarse completo (relleno y sector).
        shownScanId = -1;
        shownUpdateCount = -1;
        contourDrawnMask = null;
        contourBlink.Clear();
    }

    /// <summary>
    /// Avanza el parpadeo de la línea de contorno, compartido con las vistas del Izquierdo y el Frente
    /// (S3-07). Independiente del framerate: un paso largo consume el parpadeo completo en vez de dejar
    /// la línea apagada.
    /// </summary>
    public void Tick(float deltaTime)
    {
        contourBlink.Tick(deltaTime);
    }

    private void LateUpdate()
    {
        Tick(Time.deltaTime);
        Refresh();
    }

    /// <summary>
    /// Muestra las casillas solo durante el intento y escribe en cada una el número que le tocó. No
    /// cambia colores ni añade marcas de selección: la pantalla no delata el orden correcto.
    /// </summary>
    private void DrawCells()
    {
        SensorBase sensor = screen != null ? screen.Sensor : null;

        // Durante el escaneo las casillas se apagan enteras: la pantalla muestra solo el mapa. Fuera
        // del escaneo las casillas son lo único visible.
        bool scanning = sensor != null && sensor.IsScanActive;
        bool visible = minigame != null && minigame.IsActive && !scanning;
        if (cellsRoot != null)
        {
            cellsRoot.SetActive(visible);
        }

        if (!visible || cells == null)
        {
            return;
        }

        int count = Mathf.Min(cells.Length, minigame.Cells.Count);
        for (int i = 0; i < count; i++)
        {
            if (cells[i] != null && cells[i].Label != null)
            {
                cells[i].Label.text = minigame.Cells[i].ToString();
            }
        }
    }

    /// <summary>
    /// Muestra el mapa mientras dura el escaneo y vuelve a sondear el terreno solo cuando cambia
    /// <see cref="SensorBase.CurrentScanId"/>. Las actualizaciones de 40 fps del escaneo no vuelven a
    /// sondear el terreno: solo hacen parpadear la línea del borde (S3-07).
    /// </summary>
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
            // escaneo vuelve a sondear desde cero y arranca con la línea encendida.
            shownScanId = -1;
            shownUpdateCount = -1;
            contourDrawnMask = null;
            contourBlink.Clear();
            SensorMapView.SetActive(fillBars, false);
            SensorMapView.SetActive(sectorOutline, false);
            SensorMapView.SetActive(contourBars, false);
            SetScanAreaVisible(false);
            return;
        }

        if (sensor.CurrentScanId != shownScanId)
        {
            // Nuevo escaneo: se olvida el monstruo anterior y se vuelve a resolver.
            monster = null;
            monsterSearchAttempted = false;

            // Primer trazado de un escaneo: el terreno se sondea una sola vez (S3-08) y la línea del
            // borde aparece directa, sin parpadeo.
            shownScanId = sensor.CurrentScanId;
            shownUpdateCount = sensor.UpdateCountInCurrentScan;
            RearTerrainScanner currentScanner = Scanner;
            CurrentScan = currentScanner != null ? currentScanner.Scan() : null;
            TerrainScanCount++;
            DrawScan();
            contourBlink.OnScanDrawn(false);
        }
        else if (sensor.UpdateCountInCurrentScan != shownUpdateCount)
        {
            // Actualización informativa del escaneo (las de 40 fps del Doppler): la línea del borde
            // parpadea al instante, igual que en el Izquierdo, pero el terreno no se vuelve a sondear.
            shownUpdateCount = sensor.UpdateCountInCurrentScan;
            contourBlink.OnScanDrawn(true);
        }

        ApplyContourVisibility();
    }

    /// <summary>
    /// Enciende o apaga la línea del borde según lo que dibujó la última actualización (la máscara del
    /// contorno) y el parpadeo en curso. La visibilidad efectiva la aplica el ayudante compartido del
    /// parpadeo (<see cref="SensorMapView.ContourBlink"/>): el parpadeo apaga la línea entera y la
    /// vuelve a encender tal como estaba, sin apagar por índice. Se aplica cada cuadro, porque el
    /// parpadeo cambia sin que cambie el escaneo.
    /// </summary>
    private void ApplyContourVisibility()
    {
        contourBlink.ApplyVisibility(contourBars, contourDrawnMask);
    }

    /// <summary>
    /// Dibuja la capa topográfica del abanico (un punto por dirección sondeada), la única línea del
    /// terreno firme.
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
                    Vector2 p = SensorMapView.MapPoint(mapVehiclePosition, mapScale, scan.GetCoveragePoint(i));
                    active = mapBounds.Contains(p);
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

        // El Sensor Trasero dibuja el contorno amarillo del borde que tocó cada rayo (S6-11), además
        // de rellenar el terreno transitable. La detección del borde no cambia: el rayo sigue saliendo
        // y se queda donde el terreno deja de ser firme.
        DrawScanArea(scan);
        SensorMapView.DrawFill(scan, fillBars, mapVehiclePosition, mapScale, mapBounds);
        SensorMapView.DrawSectorOutline(scan, sectorOutline, mapVehiclePosition, mapScale, mapBounds);
        SensorMapView.DrawEdgeContour(scan, contourBars, mapVehiclePosition, mapScale, mapBounds);
        // La máscara guarda qué barras quedaron dibujadas para que el parpadeo (S3-07) apague la
        // línea entera y la devuelva tal cual, sin apagarla por índice.
        contourDrawnMask = SensorMapView.ActiveMask(contourBars);
    }

    /// <summary>
    /// Pinta el área que el sensor puede escanear: el abanico trasero completo, desde el borde interior
    /// (carrocería) hasta el alcance de cada muestra sondeada. Va por debajo de los rayos, que siguen
    /// marcando el terreno transitable.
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

        RearTerrainScanner currentScanner = Scanner;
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

    /// <summary>
    /// Pinta el punto azul del monstruo mientras el mapa está visible: en su posición real del mapa si
    /// cae dentro de la cobertura trasera y oculto si queda fuera. El marcador sigue al monstruo cada
    /// cuadro sin volver a sondear el terreno: solo consulta si su posición local cae dentro de la
    /// cobertura. Sin monstruo, sin escáner o con el mapa oculto no se dibuja.
    /// </summary>
    private void DrawMonster()
    {
        if (monsterMarker == null && mapRoot != null)
        {
            monsterMarker = SensorMapView.EnsureMonsterMarker(
                mapRoot.transform,
                SensorMapView.FirstMapMaterial(sectorOutline, coverageDots, fillBars));
        }

        if (!IsMapVisible || monsterMarker == null)
        {
            if (monsterMarker != null)
            {
                monsterMarker.gameObject.SetActive(false);
            }

            return;
        }

        RearSensorMonster target = Monster;
        RearTerrainScanner currentScanner = Scanner;
        if (target == null || currentScanner == null)
        {
            monsterMarker.gameObject.SetActive(false);
            return;
        }

        Vector3 local = currentScanner.transform.InverseTransformPoint(target.transform.position);
        Vector2 point = SensorMapView.MapPoint(mapVehiclePosition, mapScale, new Vector2(local.x, local.z));
        bool inside = CurrentScan != null
            && CurrentScan.IsInCoverage(new Vector2(local.x, local.z), currentScanner.InnerRadius);
        SensorMapView.PlaceMonsterMarker(monsterMarker, point, mapBounds, inside);
    }

    /// <summary>
    /// Dibuja el triángulo blanco de la meta pegado al borde del mapa. La meta se busca una vez; su
    /// posición se pasa al plano del vehículo con el escáner y de ahí al del panel, y el marcador se
    /// coloca en el borde de <see cref="mapBounds"/> en esa dirección apuntando hacia ella. Solo se
    /// ve mientras el mapa está visible (fuera del escaneo, sin energía o sin foco, oculto); sin meta
    /// no se dibuja.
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
        RearTerrainScanner currentScanner = Scanner;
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
        SensorMapView.PlaceGoalMarker(goalMarker, mapVehiclePosition, goalPoint, mapBounds);
    }

    /// <summary>True si alguna barra activa tiene extremos fuera del rectángulo del mapa.</summary>
    public bool HasBarOutsidePanel()
    {
        return SensorMapView.HasBarOutside(fillBars, mapBounds)
            || SensorMapView.HasBarOutside(sectorOutline, mapBounds);
    }

    private int CountActiveCells()
    {
        int count = 0;
        if (cells == null)
        {
            return count;
        }

        foreach (RearSensorCell cell in cells)
        {
            if (cell != null && cell.gameObject.activeSelf)
            {
                count++;
            }
        }

        return count;
    }
}
