using UnityEngine;

/// <summary>
/// Pantalla del Sensor Trasero (S3-08): durante el intento muestra la fila de tres casillas con los
/// números 1, 2 y 3, sin marcas de selección; al resolverse, las casillas desaparecen y aparece el
/// mapa con una única línea del borde del terreno firme, el icono del vehículo y la leyenda. El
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
    [SerializeField] private Transform[] contourBars;
    [SerializeField] private TextMesh mapCaption;
    [Tooltip("Posición del vehículo en el mapa (m sobre la pantalla).")]
    [SerializeField] private Vector2 mapVehiclePosition = new Vector2(0f, 0.16f);
    [Tooltip("Metros de pantalla por metro de terreno.")]
    [SerializeField] private float mapScale = 0.005f;

    private bool scannerSearchAttempted;
    private int shownScanId = -1;
    private int shownSegmentCount;

    /// <summary>Último escaneo del terreno dibujado (null si no hay escáner).</summary>
    public TerrainEdgeScan CurrentScan { get; private set; }

    /// <summary>Veces que se sondeó el terreno: una por cada escaneo distinto del sensor.</summary>
    public int TerrainScanCount { get; private set; }

    /// <summary>True mientras se ve la fila de casillas del minijuego.</summary>
    public bool IsCellsVisible => cellsRoot != null && cellsRoot.activeSelf;

    /// <summary>True mientras se ve el mapa del terreno.</summary>
    public bool IsMapVisible => mapRoot != null && mapRoot.activeSelf;

    /// <summary>Cantidad de casillas visibles (0 si el grupo está oculto).</summary>
    public int VisibleCellCount => IsCellsVisible ? CountActiveCells() : 0;

    /// <summary>Cantidad de barras del contorno visibles (0 si el mapa está oculto).</summary>
    public int VisibleContourSegmentCount => IsMapVisible ? CountActive(contourBars) : 0;

    /// <summary>Leyenda del mapa.</summary>
    public string MapCaption => mapCaption != null ? mapCaption.text : string.Empty;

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
        set => scanner = value;
    }

    /// <summary>Conecta las piezas visuales (pantallas creadas por código).</summary>
    public void Configure(
        RearSensorMinigame target,
        SensorScreen sensorScreen,
        GameObject cellsGroup,
        RearSensorCell[] targetCells,
        GameObject map,
        Transform[] contour,
        TextMesh caption,
        Vector2 vehiclePosition,
        float scale)
    {
        minigame = target;
        screen = sensorScreen;
        cellsRoot = cellsGroup;
        cells = targetCells;
        mapRoot = map;
        contourBars = contour;
        mapCaption = caption;
        mapVehiclePosition = vehiclePosition;
        mapScale = scale;
        Refresh();
    }

    /// <summary>Redibuja la pantalla con el estado actual del minijuego y del sensor.</summary>
    public void Refresh()
    {
        DrawCells();
        DrawMap();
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
            shownSegmentCount = 0;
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

    /// <summary>Dibuja la única línea del terreno firme y escribe la leyenda; sin abanico ni puntos.</summary>
    private void DrawScan()
    {
        TerrainEdgeScan scan = CurrentScan;
        shownSegmentCount = scan != null ? scan.ContourSegments.Count : 0;

        if (contourBars != null)
        {
            for (int i = 0; i < contourBars.Length; i++)
            {
                if (contourBars[i] == null)
                {
                    continue;
                }

                bool active = i < shownSegmentCount;
                contourBars[i].gameObject.SetActive(active);
                if (active)
                {
                    PlaceBar(
                        contourBars[i],
                        MapPoint(scan.ContourSegments[i].Key),
                        MapPoint(scan.ContourSegments[i].Value));
                }
            }
        }

        if (mapCaption != null)
        {
            mapCaption.text = CaptionFor(scan, Scanner);
        }
    }

    private static string CaptionFor(TerrainEdgeScan scan, RearTerrainScanner currentScanner)
    {
        if (currentScanner == null)
        {
            return "SIN ESCÁNER DE TERRENO";
        }

        if (!currentScanner.IsConfigured)
        {
            return "COBERTURA SIN CONFIGURAR";
        }

        return scan != null && scan.HasEdge ? "BORDE DE TERRENO FIRME" : "SIN BORDE EN LA COBERTURA";
    }

    private Vector2 MapPoint(Vector2 terrainPoint)
    {
        return mapVehiclePosition + terrainPoint * mapScale;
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
}
