using UnityEngine;

/// <summary>
/// Efecto en la pantalla del Sensor Frente (S3-04 / Tarea 2): la fila vertical de seis figuras del
/// minijuego de clasificación y sus recuadros «Cuadrados» y «Triángulos» viven en un grupo propio
/// (<c>FrontMinigame</c>) centrado en el display, lo único visible mientras el intento está en curso.
/// Al enviar la última figura el minijuego se resuelve y arranca el escaneo: la vista oculta el
/// minijuego y muestra solo el mapa topográfico del cono frontal (Tarea 4), centrado en el display.
/// Al terminar el escaneo el mapa se apaga y vuelve el minijuego. El terreno se sondea solo al iniciar
/// cada escaneo. Como el escaneo del Frente no emite actualizaciones informativas, la línea amarilla del
/// borde parpadea por cuadro mientras está a la vista (R-S8), con el mismo piso de separación que el
/// Izquierdo y el Trasero (~2.5 destellos por segundo). Sin energía o
/// sin foco todo queda a oscuras. Sin texto más allá del estado del sensor (S5-20). Solo lee el estado de
/// <see cref="ShapeClassificationMinigame"/> y <see cref="SensorScreen"/>; no tiene lógica de juego.
/// </summary>
public class FrontSensorScreenView : MonoBehaviour
{
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [SerializeField] private ShapeClassificationMinigame minigame;

    [Tooltip("Pantalla a la que pertenece la vista. Vacío = se busca en los padres.")]
    [SerializeField] private SensorScreen screen;

    [Tooltip("Cuadros de las seis posiciones de la fila (índice 0 = abajo).")]
    [SerializeField] private Renderer[] figureSquares;

    [Tooltip("Triángulos de las seis posiciones de la fila (índice 0 = abajo).")]
    [SerializeField] private Transform[] figureTriangles;

    [Tooltip("Raíz del grupo del minijuego (figuras y recuadros). Se ve solo fuera del escaneo.")]
    [SerializeField] private GameObject minigamePanel;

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
    [Tooltip("Barras de la línea amarilla del borde que tocó cada rayo (una por par de muestras).")]
    [SerializeField] private Transform[] contourBars;
    [Tooltip("Malla del área que el sensor puede escanear (la mancha verde del mapa).")]
    [SerializeField] private MeshFilter scanArea;
    [Tooltip("Posición del vehículo en el mapa (m sobre la pantalla).")]
    [SerializeField] private Vector2 mapVehiclePosition = new Vector2(0f, -0.20f);
    [Tooltip("Metros de pantalla por metro de terreno.")]
    [SerializeField] private float mapScale = 0.008f;
    [Tooltip("Rectángulo visible del mapa (espacio local): el dibujo se recorta a estos límites.")]
    [SerializeField] private Rect mapBounds = new Rect(-0.44f, -0.26f, 0.88f, 0.52f);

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

    /// <summary>Radio interior (m) del GDD 16.8.3 (borde interior del cono), mientras no haya escáner.</summary>
    private const float DefaultInnerRadius = 2.2f;

    private MaterialPropertyBlock block;
    private bool scannerSearchAttempted;
    private bool goalSearchAttempted;
    private bool monsterSearchAttempted;
    private int shownScanId = -1;
    private int shownUpdateCount = -1;
    private bool[] contourDrawnMask;
    private SensorMapView.ContourBlink contourBlink;
    private bool squareBoxLit;
    private bool triangleBoxLit;

    /// <summary>Minijuego cuyo estado se dibuja.</summary>
    public ShapeClassificationMinigame Minigame => minigame;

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

    /// <summary>True mientras se ve el grupo del minijuego (figuras y recuadros).</summary>
    public bool IsMinigameVisible => minigamePanel != null && minigamePanel.activeSelf;

    /// <summary>Raíz del grupo del minijuego (para las pruebas: posición y visibilidad).</summary>
    public GameObject MinigameRoot => minigamePanel;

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
    /// Cantidad de segmentos del contorno amarillo visibles: el borde que tocó cada rayo. El Frente
    /// delimita la orilla con el relleno del terreno transitable y, además, con la línea amarilla.
    /// </summary>
    public int VisibleContourSegmentCount => IsMapVisible ? SensorMapView.CountActive(contourBars) : 0;

    /// <summary>True mientras la línea de contorno está apagada por el parpadeo de una actualización del escaneo (S3-07).</summary>
    public bool IsContourBlinking => contourBlink.IsBlinking;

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

    /// <summary>Conecta las piezas visuales del minijuego (pantallas creadas por código).</summary>
    public void Configure(
        ShapeClassificationMinigame target,
        Renderer[] squares,
        Transform[] triangles)
    {
        minigame = target;
        figureSquares = squares;
        figureTriangles = triangles;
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
        Transform[] contour,
        MeshFilter area,
        Vector2 vehiclePosition,
        float scale,
        Rect bounds)
    {
        mapRoot = map;
        coverageDots = coverage;
        fillBars = fill;
        sectorOutline = sector;
        contourBars = contour;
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

    /// <summary>Redibuja la pantalla con el estado actual del minijuego y del sensor.</summary>
    public void Refresh()
    {
        // Apagado por energía 0 o pantalla sin foco: se queda a oscuras (S4-02, S5-20).
        if (!IsPowered || !IsFocused)
        {
            Blank();
            return;
        }

        SensorBase sensor = Screen != null ? Screen.Sensor : null;
        if (sensor != null && sensor.IsScanActive)
        {
            // Durante el escaneo solo se ve el mapa topográfico, centrado. El minijuego desaparece
            // entero durante el escaneo (S5-20, sin texto).
            HideMinigame();
            DrawMap(sensor);
        }
        else
        {
            // Intento en curso: solo el minijuego; el mapa se apaga entero.
            ShowMinigame();
            HideMap();
        }

        DrawGoal();
        DrawMonster();
    }

    private void LateUpdate()
    {
        Tick(Time.deltaTime);
        Refresh();
    }

    /// <summary>
    /// Avanza el parpadeo de la línea de contorno, compartido con las vistas del Izquierdo y el Trasero
    /// (S3-07). Independiente del framerate: un paso largo consume el parpadeo completo en vez de dejar
    /// la línea apagada.
    /// </summary>
    public void Tick(float deltaTime)
    {
        contourBlink.Tick(deltaTime);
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

    /// <summary>Apaga todo lo que dibuja la pantalla, las figuras y el mapa incluidos.</summary>
    private void Blank()
    {
        if (minigamePanel != null)
            minigamePanel.SetActive(false);

        if (mapRoot != null)
            mapRoot.SetActive(false);

        if (goalMarker != null)
            goalMarker.gameObject.SetActive(false);

        if (monsterMarker != null)
            monsterMarker.gameObject.SetActive(false);

        for (int slot = 0; slot < ShapeClassificationMinigame.FigureCount; slot++)
        {
            ApplyFigure(slot, ShapeKind.Square, false, false);
        }

        SetBoxLit(ShapeKind.Square, false);
        SetBoxLit(ShapeKind.Triangle, false);

        SensorMapView.SetActive(fillBars, false);
        SensorMapView.SetActive(sectorOutline, false);
        SensorMapView.SetActive(contourBars, false);
        SetScanAreaVisible(false);

        // Al perder el foco se olvida el último escaneo dibujado: al volver con el escaneo aún
        // activo (cambio de sensor) el mapa debe redibujarse completo.
        shownScanId = -1;
        // Y no queda ningún parpadeo pendiente: la línea no puede quedar colgada apagada al volver (S3-07).
        shownUpdateCount = -1;
        contourDrawnMask = null;
        contourBlink.Clear();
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
    /// Muestra el mapa topográfico mientras dura el escaneo y vuelve a sondear el terreno solo cuando
    /// cambia <see cref="SensorBase.CurrentScanId"/>: una muestra por escaneo, y las actualizaciones
    /// informativas hacen parpadear la línea del borde (S3-07) sin volver a sondear ni a redibujar.
    /// </summary>
    private void DrawMap(SensorBase sensor)
    {
        if (mapRoot != null && !mapRoot.activeSelf)
        {
            mapRoot.SetActive(true);
        }

        if (sensor.CurrentScanId != shownScanId)
        {
            // Nuevo escaneo: se olvida el monstruo anterior y se vuelve a resolver.
            monster = null;
            monsterSearchAttempted = false;

            // Primer trazado de un escaneo: el terreno se sondea una sola vez y la línea del borde
            // aparece directa, sin parpadeo (S3-07).
            shownScanId = sensor.CurrentScanId;
            shownUpdateCount = sensor.UpdateCountInCurrentScan;
            FrontTerrainScanner currentScanner = Scanner;
            CurrentScan = currentScanner != null ? currentScanner.Scan() : null;
            TerrainScanCount++;
            DrawScan();
            contourBlink.OnScanDrawn(false);
        }
        else
        {
            if (sensor.UpdateCountInCurrentScan != shownUpdateCount)
            {
                // Actualización informativa del escaneo (si la hubiera): la línea parpadea al instante.
                shownUpdateCount = sensor.UpdateCountInCurrentScan;
                contourBlink.OnScanDrawn(true);
            }

            // R-S8: el escaneo del Frente no emite actualizaciones informativas, así que su línea pide
            // el destello en esta ruta —la misma que corre cada cuadro— mientras esté dibujada. Con el
            // piso de separación del ayudante (R-S6) eso da ~2.5 destellos por segundo: la misma
            // cadencia estable que el Trasero. El primer trazado queda sin parpadeo (R-S1): en ese
            // cuadro todavía no se pide el destello.
            if (IsContourDrawn)
            {
                contourBlink.RequestFlash();
            }
        }

        ApplyContourVisibility();
    }

    /// <summary>True si el último trazado dejó alguna barra de la línea del borde dibujada (la máscara del contorno).</summary>
    private bool IsContourDrawn
    {
        get
        {
            if (contourDrawnMask == null)
            {
                return false;
            }

            for (int i = 0; i < contourDrawnMask.Length; i++)
            {
                if (contourDrawnMask[i])
                {
                    return true;
                }
            }

            return false;
        }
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

    /// <summary>Apaga el mapa y deja el próximo escaneo listo para sondear desde cero.</summary>
    private void HideMap()
    {
        if (mapRoot != null && mapRoot.activeSelf)
        {
            mapRoot.SetActive(false);
        }

        SensorMapView.SetActive(fillBars, false);
        SensorMapView.SetActive(sectorOutline, false);
        SensorMapView.SetActive(contourBars, false);
        SetScanAreaVisible(false);
        shownScanId = -1;
        // Al acabar el escaneo no queda ningún parpadeo pendiente: la línea no se queda apagada y el
        // próximo escaneo arranca limpio (S3-07).
        shownUpdateCount = -1;
        contourDrawnMask = null;
        contourBlink.Clear();
    }

    /// <summary>
    /// Dibuja la capa topográfica del cono: los puntos del abanico de cobertura (uno por muestra),
    /// el área que el sensor puede escanear, el relleno del terreno transitable, el contorno del
    /// sector y la línea amarilla del borde que tocó cada rayo (S6-11).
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
        SensorMapView.DrawEdgeContour(scan, contourBars, mapVehiclePosition, mapScale, mapBounds);
        // La máscara guarda qué barras quedaron dibujadas para que el parpadeo (S3-07) apague la
        // línea entera y la devuelva tal cual, sin apagarla por índice.
        contourDrawnMask = SensorMapView.ActiveMask(contourBars);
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

    /// <summary>
    /// Dibuja el triángulo blanco de la meta pegado al borde del mapa del cono. La meta se busca una
    /// vez; su posición se pasa al plano del vehículo con el escáner y de ahí al del panel, y el
    /// marcador se coloca en el borde de <see cref="mapBounds"/> en esa dirección apuntando hacia
    /// ella. Solo se ve mientras el mapa está visible (fuera del escaneo, sin energía o sin foco,
    /// oculto); sin meta no se dibuja.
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
        FrontTerrainScanner currentScanner = Scanner;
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

    /// <summary>
    /// Dibuja el punto azul del monstruo: en su posición real del mapa si cae dentro del cono frontal y
    /// oculto si queda fuera. El monstruo se busca una vez; su posición se pasa al plano del vehículo con
    /// el escáner y de ahí al del panel. Solo se ve mientras el mapa está visible (fuera del escaneo, sin
    /// energía o sin foco, oculto); sin monstruo no se dibuja.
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
        FrontTerrainScanner currentScanner = Scanner;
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
}
