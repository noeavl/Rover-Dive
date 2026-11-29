using UnityEngine;

/// <summary>
/// Pantalla del Sensor Trasero (S3-08): durante el intento muestra la fila de tres casillas con los
/// números 1, 2 y 3, sin marcas de selección; al resolverse, las casillas desaparecen y aparece el
/// mapa con la capa topográfica del abanico de cobertura (puntos morados), una única línea del borde
/// del terreno firme y el icono del vehículo. Sin leyenda: el estado del borde se lee en el relleno y
/// el contorno, no en un texto. Si un <see cref="RearSensorMonster"/> cae
/// dentro de la cobertura, se pinta además un marcador azul que sigue su posición cada cuadro. El
/// terreno se sondea solo al iniciar cada escaneo: las actualizaciones de 40 fps del Sensor Trasero
/// (<see cref="SensorBase.UpdateCountInCurrentScan"/>) no vuelven a sondear ni redibujan la línea.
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

    /// <summary>Radio interior (m) del GDD 16.8.3 (borde interior del abanico), mientras no haya escáner.</summary>
    private const float DefaultInnerRadius = 2.2f;

    private bool scannerSearchAttempted;
    private int shownScanId = -1;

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

    /// <summary>Cantidad de barras del contorno amarillo visibles (ninguna: el Trasero ya no lo dibuja).</summary>
    public int VisibleContourSegmentCount => IsMapVisible ? CountActive(contourBars) : 0;

    /// <summary>
    /// Alcance (m de terreno) que dibuja la barra de relleno de la muestra <paramref name="index"/>:
    /// distancia del icono del vehículo al extremo dibujado de la barra, o 0 si esa muestra no se ve.
    /// Es lo que deja ver que el rayo sale y se queda justo donde el terreno deja de ser firme.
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


    /// <summary>Cantidad de puntos del abanico de cobertura visibles (0 si el mapa está oculto).</summary>
    public int VisibleCoverageDotCount => IsMapVisible ? CountActive(coverageDots) : 0;

    /// <summary>True si el marcador azul del monstruo está visible en el mapa.</summary>
    public bool IsMonsterMarkerVisible => IsMapVisible && monsterMarker != null && monsterMarker.gameObject.activeSelf;

    /// <summary>Leyenda del mapa.</summary>

    /// <summary>
    /// Monstruo marcado en la pantalla. Si queda vacío, la vista lo resuelve en la escena la primera
    /// vez que dibuja el mapa.
    /// </summary>
    public RearSensorMonster Monster
    {
        get => monster;
        set => monster = value;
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
    public int VisibleFillSegmentCount => CountActive(fillBars);

    /// <summary>True si algún segmento del contorno del sector escaneado está visible.</summary>
    public bool IsSectorOutlineVisible => AnyActive(sectorOutline);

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
    }

    /// <summary>Apaga todo lo que dibuja la pantalla, sin tocar el estado del sensor ni del minijuego.</summary>
    private void Blank()
    {
        if (cellsRoot != null) cellsRoot.SetActive(false);
        if (mapRoot != null) mapRoot.SetActive(false);
        if (monsterMarker != null) monsterMarker.gameObject.SetActive(false);
        SetActive(fillBars, false);
        SetActive(sectorOutline, false);
        SetScanAreaVisible(false);
        // Al perder el foco se olvida el último escaneo dibujado: al volver con el escaneo aún
        // activo (cambio de sensor) el mapa debe redibujarse completo (relleno y sector).
        shownScanId = -1;
    }

    private void LateUpdate()
    {
        Refresh();
    }

    /// <summary>
    /// Muestra las casillas solo durante el intento y escribe en cada una el número que le tocó. No
    /// cambia colores ni añade marcas de selección: la pantalla no delata el orden correcto.
    /// </summary>
    private void DrawCells()
    {
        bool visible = minigame != null && minigame.IsActive;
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
    /// <see cref="SensorBase.CurrentScanId"/>. Las actualizaciones de 40 fps no alteran el dibujo.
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
            // Fuera del escaneo no queda nada dibujado: el próximo escaneo vuelve a sondear.
            shownScanId = -1;
            SetActive(fillBars, false);
            SetActive(sectorOutline, false);
            SetScanAreaVisible(false);
            return;
        }

        if (sensor.CurrentScanId == shownScanId)
        {
            return;
        }

        shownScanId = sensor.CurrentScanId;
        RearTerrainScanner currentScanner = Scanner;
        CurrentScan = currentScanner != null ? currentScanner.Scan() : null;
        TerrainScanCount++;
        DrawScan();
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
                    Vector2 p = MapPoint(scan.GetCoveragePoint(i));
                    active = mapBounds.Contains(p);
                    if (active)
                    {
                        coverageDots[i].localPosition = ToMap(scan.GetCoveragePoint(i), coverageDots[i].localPosition.z);
                    }
                }
                coverageDots[i].gameObject.SetActive(active);
            }
        }

        // El Sensor Trasero ya no dibuja el contorno amarillo: rellena el terreno transitable y delimita
        // la orilla con el relleno, igual que el Izquierdo. La detección del borde no cambia: el rayo
        // sigue saliendo y se queda donde el terreno deja de ser firme.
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
        SensorMapScanArea.Stats stats = SensorMapScanArea.Build(
            scanArea.sharedMesh,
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
    /// Rellena con barras el terreno transitable: desde el vehículo hasta el límite firme de cada
    /// muestra (borde si lo hay, cobertura completa si no). Las muestras no transitables quedan sin
    /// relleno, distinguiéndose del terreno detectado como no transitable.
    /// </summary>
    private void DrawFill(TerrainEdgeScan scan, int samples)
    {
        Vector2 origin = MapPoint(Vector2.zero);
        if (fillBars != null)
        {
            for (int i = 0; i < fillBars.Length; i++)
            {
                bool active = scan != null && i < samples && scan.IsTransitableAt(i);
                fillBars[i].gameObject.SetActive(active);
                if (active)
                {
                    float angle = scan.GetAngle(i);
                    float radius = scan.GetFillRadius(i);
                    Vector2 edge = Polar(angle, radius);
                    PlaceBarClipped(fillBars[i], origin, MapPoint(edge));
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
        for (int i = 0; i < sectorOutline.Length; i++)
        {
            bool active = scan != null && i < segments;
            sectorOutline[i].gameObject.SetActive(active);
            if (active)
            {
                PlaceBarClipped(sectorOutline[i], MapPoint(scan.GetCoveragePoint(i)), MapPoint(scan.GetCoveragePoint(i + 1)));
            }
        }
    }

    private static Vector2 Polar(float angle, float radius)
    {
        float radians = angle * Mathf.Deg2Rad;
        return new Vector2(Mathf.Sin(radians), Mathf.Cos(radians)) * radius;
    }

    /// <summary>
    /// Pinta el marcador azul sobre la posición actual del monstruo mientras el mapa está visible. El
    /// marcador sigue al monstruo cada cuadro, pero el terreno no se vuelve a sondear: solo se
    /// consulta si su posición local cae dentro de la cobertura trasera. Si no hay monstruo o queda
    /// fuera, el marcador se oculta.
    /// </summary>
    private void DrawMonster()
    {
        if (monsterMarker == null)
        {
            return;
        }

        if (!IsMapVisible)
        {
            monsterMarker.gameObject.SetActive(false);
            return;
        }

        if (monster == null)
        {
            monster = FindFirstObjectByType<RearSensorMonster>();
        }

        RearTerrainScanner currentScanner = Scanner;
        if (monster == null || currentScanner == null)
        {
            monsterMarker.gameObject.SetActive(false);
            return;
        }

        Vector3 local = currentScanner.transform.InverseTransformPoint(monster.transform.position);
        if (!currentScanner.IsInCoverage(local))
        {
            monsterMarker.gameObject.SetActive(false);
            return;
        }

        Vector2 point = MapPoint(new Vector2(local.x, local.z));
        monsterMarker.localPosition = new Vector3(point.x, point.y, monsterMarker.localPosition.z);
        monsterMarker.gameObject.SetActive(true);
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
    private void PlaceBarClipped(Transform bar, Vector2 from, Vector2 to)
    {
        if (bar == null)
        {
            return;
        }
        if (!TryClipToBounds(from, to, out Vector2 clippedFrom, out Vector2 clippedTo))
        {
            bar.gameObject.SetActive(false);
            return;
        }
        PlaceBar(bar, clippedFrom, clippedTo);
    }

    private bool TryClipToBounds(Vector2 from, Vector2 to, out Vector2 clippedFrom, out Vector2 clippedTo)
    {
        clippedFrom = from;
        clippedTo = to;
        float t0 = 0f, t1 = 1f;
        Vector2 delta = to - from;
        if (!ClipAxis(ref t0, ref t1, from.x, delta.x, mapBounds.xMin, mapBounds.xMax)) return false;
        if (!ClipAxis(ref t0, ref t1, from.y, delta.y, mapBounds.yMin, mapBounds.yMax)) return false;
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
        foreach (Transform bar in bars)
        {
            if (bar == null || !bar.gameObject.activeSelf)
            {
                continue;
            }
            Vector3 p = bar.localPosition;
            if (p.x < mapBounds.xMin || p.x > mapBounds.xMax
                || p.y < mapBounds.yMin || p.y > mapBounds.yMax)
            {
                return true;
            }
        }
        return false;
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
