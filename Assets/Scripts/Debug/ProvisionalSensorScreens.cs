using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Solo para pruebas (igual que <see cref="CabinTestRig"/>): crea una pantalla de sensor provisional
/// por pared, según el GDD 16.8.4 — Frente 0° → Sensor Frente, Derecha 90° → Sensor Derecho,
/// Atrás 180° → Sensor Trasero, Izquierda 270° → Sensor Izquierdo. Cada pantalla tiene marco,
/// display, texto de estado, collider y <see cref="SensorScreen"/>. La del Frente usa su minijuego
/// real (<see cref="ShapeClassificationMinigame"/>) en un grupo propio centrado en el display; al
/// resolver, el minijuego desaparece y durante el escaneo se muestra solo el mapa topográfico del
/// cono frontal, centrado (Tarea 4); la del Izquierdo, el patrón de puntos y el mapa de terreno firme
/// <see cref="LeftSensorMinigame"/>, S3-06); la del Trasero, las tres casillas numeradas y el mapa
/// del terreno firme (<see cref="RearSensorMinigame"/>, S3-08); la del Derecho, el juego de memoria
/// 3×3 y el minimapa completo del nivel (<see cref="RightSensorMinigame"/> y
/// <see cref="RightSensorScreenView"/>). Se reemplaza cuando exista el modelo de cabina definitivo.
/// </summary>
public static class ProvisionalSensorScreens
{
    /// <summary>Sensor de cada pared, en el orden de índices de <see cref="CabinCameraLook"/>.</summary>
    public static readonly SensorType[] WallSensors =
    {
        SensorType.Frente,
        SensorType.Derecho,
        SensorType.Trasero,
        SensorType.Izquierdo
    };

    /// <summary>
    /// Distancia (m) del asiento a la pantalla de cada pared, en el orden de <see cref="WallSensors"/>
    /// (Frente, Derecho, Trasero, Izquierdo). Todas quedan dentro del habitáculo estrecho
    /// (<see cref="CabinInteriorInfo"/>) y por debajo del alcance de la retícula (3 m).
    /// </summary>
    public static readonly float[] WallScreenDistances = { 1.85f, 1.6f, 1.85f, 1.6f };

    /// <summary>Altura (m) de cada pantalla sobre el asiento (la misma en las cuatro paredes).</summary>
    public const float ScreenHeight = 0.35f;

    private static readonly Vector2 DisplaySize = new Vector2(0.9f, 0.55f);
    private const float BezelMargin = 0.04f;
    private const float BezelDepth = 0.04f;

    private static readonly Color BezelColor = new Color(0.12f, 0.12f, 0.14f);
    private static readonly Color DisplayColor = new Color(0.02f, 0.1f, 0.07f);
    private static readonly Color LabelColor = new Color(0.55f, 1f, 0.7f);

    // Panel del Sensor Frente (Tarea 2), en metros sobre la cara de la pantalla.
    private const float FrontLabelY = 0.215f;
    // Grupo del minijuego (figuras + recuadros) centrado en el display: la fila y los dos recuadros
    // quedan alrededor de y ≈ 0.
    private const float FrontFigureBottomY = -0.085f;
    private const float FrontFigureStepY = 0.045f;
    private const float FrontFigureSize = 0.036f;
    private const float FrontBoxY = -0.15f;
    private const float FrontBoxWidth = 0.18f;
    private const float FrontBoxHeight = 0.055f;
    private const float FrontBoxDepth = 0.012f;
    private const float FrontBoxOffsetX = 0.105f;
    private const float FrontGlyphSize = 0.03f;
    private static readonly Color FigureColor = new Color(0.85f, 0.8f, 0.6f);
    private static readonly Color BoxColor = new Color(0.45f, 0.34f, 0.1f);
    private static readonly Color VehicleIconColor = new Color(0.5f, 0.5f, 0.55f);

    // Mapa del Sensor Frente (Tarea 4): centrado en el display durante el escaneo. Escala reducida
    // para que los 50 m del cono frontal quepan completos.
    private static readonly Vector2 FrontMapVehiclePosition = new Vector2(0f, -0.10f);
    private const float FrontMapScale = 0.005f;
    private const int FrontMapPoolSize = 25; // muestras cada 2.5° en el hueco frontal de ±30°
    private static readonly Rect FrontMapBounds = new Rect(-0.22f, -0.20f, 0.44f, 0.36f);

    // Panel del Sensor Izquierdo (S3-06): la cuadrícula del patrón y el mapa del área lateral y trasera
    // viven cada uno en su grupo centrado en el display, a la misma profundidad. Escala reducida para
    // que el abanico lateral (50 m) quepa completo centrado alrededor del icono del vehículo.
    private static readonly Vector2 LeftMapVehiclePosition = new Vector2(0f, 0f);
    private const float LeftMapScale = 0.0042f;
    private const int LeftMapPoolSize = 73; // muestras cada 5° en una vuelta completa
    private static readonly Color PatternPointColor = new Color(0.3f, 0.32f, 0.35f);
    private static readonly Color PatternStrokeColor = new Color(0.4f, 0.9f, 1f);
    private static readonly Color CoverageColor = new Color(0.55f, 0.3f, 0.9f);
    private static readonly Color ContourColor = new Color(1f, 0.8f, 0.2f);
    private static readonly Color MonsterColor = new Color(0.2f, 0.55f, 1f);
    private static readonly Color FillColor = new Color(0.2f, 0.9f, 0.5f, 0.35f);
    private static readonly Color SectorColor = new Color(1f, 0.55f, 0.1f);

    // Área que el sensor puede escanear: el mismo verde de siempre (S3-06 / S3-08), solo que translúcido.
    // La opacidad es el alfa de ScanAreaColor: bajarlo la apaga sin tocar el tono ni la emisión.
    private static readonly Color ScanAreaColor = new Color(0.18f, 0.5f, 0.28f, 0.35f);
    private static readonly Color ScanAreaEmission = new Color(0.1f, 0.32f, 0.18f);

    // Panel del Sensor Trasero (S3-08): las tres casillas y el mapa viven cada uno en su grupo centrado
    // en el display, a la misma profundidad. Escala calibrada para la cobertura redonda de 50 m: el
    // abanico de 70° mide 50 m en cualquier dirección, así que a 0,006 el mapa cabe completo centrado
    // alrededor del icono del vehículo.
    private static readonly Vector2 RearMapVehiclePosition = new Vector2(0f, 0f);
    private const float RearMapScale = 0.006f;
    private const int RearMapPoolSize = 91; // media vuelta a paso mínimo de 2°
    private const float RearCellWidth = 0.18f;
    private const float RearCellHeight = 0.16f;
    private const float RearCellDepth = 0.012f;
    private const float RearCellGap = 0.04f;
    private const float RearCellY = 0f;

    /// <summary>
    /// Crea las cuatro pantallas como hijas rígidas de <paramref name="seat"/>, mirando hacia el asiento.
    /// </summary>
    public static SensorScreen[] Build(Transform seat, VehicleSensorController sensors)
    {
        if (seat == null)
        {
            return new SensorScreen[0];
        }

        Vector3 origin = seat.position;
        Vector3 up = seat.up;
        Vector3[] forward = { seat.forward, seat.right, -seat.forward, -seat.right };
        var screens = new SensorScreen[forward.Length];

        for (int i = 0; i < forward.Length; i++)
        {
            Vector3 f = forward[i];
            Vector3 position = origin + f * WallScreenDistances[i] + up * ScreenHeight;

            screens[i] = CreateScreen(seat, WallSensors[i], sensors, position, Quaternion.LookRotation(-f, up));
        }

        return screens;
    }

    /// <summary>
    /// Crea una pantalla provisional. Su eje +Z local apunta hacia el jugador (cara visible).
    /// </summary>
    public static SensorScreen CreateScreen(
        Transform parent,
        SensorType type,
        VehicleSensorController sensors,
        Vector3 position,
        Quaternion rotation)
    {
        var root = new GameObject("SensorScreen_" + type);
        root.transform.SetPositionAndRotation(position, rotation);
        if (parent != null)
        {
            root.transform.SetParent(parent, true);
        }

        var collider = root.AddComponent<BoxCollider>();
        collider.size = new Vector3(DisplaySize.x + 2f * BezelMargin, DisplaySize.y + 2f * BezelMargin, BezelDepth);

        Renderer bezel = CreatePart(
            root.transform,
            "Bezel",
            Vector3.zero,
            new Vector3(DisplaySize.x + 2f * BezelMargin, DisplaySize.y + 2f * BezelMargin, BezelDepth),
            BezelColor);

        Renderer display = CreatePart(
            root.transform,
            "Display",
            new Vector3(0f, 0f, BezelDepth * 0.5f + 0.002f),
            new Vector3(DisplaySize.x, DisplaySize.y, 0.004f),
            DisplayColor);

        bool isFront = type == SensorType.Frente;
        bool isLeft = type == SensorType.Izquierdo;
        bool isRear = type == SensorType.Trasero;
        bool isRight = type == SensorType.Derecho;
        bool hasPanel = isFront || isLeft || isRear;
        float labelDepth = BezelDepth * 0.5f + 0.006f;

        // TextMesh se lee mirando a lo largo de su +Z: se gira para que el jugador (en +Z) lo lea.
        // Con panel propio (Frente S3-04, Izquierdo S3-06, Trasero S3-08) el estado sube al borde superior.
        TextMesh label = CreateText(
            root.transform,
            "Label",
            new Vector3(0f, hasPanel ? FrontLabelY : 0f, labelDepth),
            Quaternion.Euler(0f, 180f, 0f),
            hasPanel ? 0.0065f : 0.01f);

        ShapeClassificationMinigame frontMinigame = null;
        LeftSensorMinigame leftMinigame = null;
        RearSensorMinigame rearMinigame = null;
        RightSensorMinigame rightMinigame = null;

        if (isFront)
        {
            frontMinigame = root.AddComponent<ShapeClassificationMinigame>();
        }
        else if (isLeft)
        {
            leftMinigame = root.AddComponent<LeftSensorMinigame>();
        }
        else if (isRear)
        {
            rearMinigame = root.AddComponent<RearSensorMinigame>();
        }
        else if (isRight)
        {
            rightMinigame = root.AddComponent<RightSensorMinigame>();
        }

        SensorScreen screen = root.AddComponent<SensorScreen>();
        screen.Configure(type, sensors, new[] { bezel, display }, label);

        if (frontMinigame != null)
        {
            BuildFrontPanel(root.transform, frontMinigame, labelDepth);
        }

        if (leftMinigame != null)
        {
            BuildLeftPanel(root.transform, screen, leftMinigame, labelDepth);
        }

        if (rearMinigame != null)
        {
            BuildRearPanel(root.transform, screen, rearMinigame, labelDepth);
        }

        if (rightMinigame != null)
        {
            BuildRightPanel(root.transform, screen, rightMinigame, labelDepth);
        }

        // Sensor Derecho: la vista de memoria/minimapa convive con la pantalla de "SIN SEÑAL", que
        // muestra la estática solo cuando el sensor está en recarga.
        if (type == SensorType.Derecho)
        {
            var noSignal = root.AddComponent<NoSignalScreenView>();
            noSignal.Configure(screen, label, display, null); // clip se asigna en el Inspector
        }

        return screen;
    }

    /// <summary>
    /// Panel del Sensor Derecho: los 9 pads de la cuadrícula viven en su grupo propio y el minimapa
    /// completo del nivel es su hermano, oculto hasta que el sensor lo revela 6 s. El minimapa se arma
    /// desde el mismo <see cref="LevelLayout"/> del nivel instalado, así que incluye suelo, rocas y meta
    /// sin mantener una segunda copia de los datos.
    /// </summary>
        private static void BuildRightPanel(Transform root, SensorScreen screen, RightSensorMinigame minigame, float depth)
        {
            Transform padPanel = new GameObject("RightMinigame").transform;
            padPanel.SetParent(root, false);
            padPanel.localPosition = new Vector3(0f, 0f, depth);
            padPanel.localRotation = Quaternion.Euler(0f, 180f, 0f);
            minigame.GridPanel = padPanel;

            var pads = new Renderer[RightSensorMinigame.PadCount];
            for (int i = 0; i < pads.Length; i++)
            {
                Vector2 point = minigame.GetPadPosition(i);
                Renderer pad = CreatePart(
                    padPanel,
                    "Pad_" + i,
                    new Vector3(point.x, point.y, -0.003f),
                    new Vector3(0.08f, 0.08f, 0.003f),
                    Color.black,
                    keepCollider: true);
                pad.gameObject.AddComponent<RightMemoryPad>().Index = i;
                pads[i] = pad;
            }

            Transform mapPanel = new GameObject("RightMap").transform;
            mapPanel.SetParent(root, false);
            mapPanel.localPosition = new Vector3(0f, 0f, depth);
            mapPanel.localRotation = padPanel.localRotation;

            LevelLayout layout = LevelSession.CurrentLayout;
            float scale = layout != null ? RightSensorMapBuilder.ScaleFor(layout) : 0.002f;
            Vector2 origin = layout != null ? RightSensorMapBuilder.OriginFor(layout) : Vector2.zero;
            List<RightMapCell> cells = layout != null ? RightSensorMapBuilder.Build(layout) : new List<RightMapCell>();

            for (int i = 0; i < cells.Count; i++)
            {
                RightMapCell cell = cells[i];
                float z = cell.kind == RightMapCellKind.Background ? -0.001f
                    : cell.kind == RightMapCellKind.Floor ? -0.002f
                    : cell.kind == RightMapCellKind.Rock ? -0.003f
                    : cell.kind == RightMapCellKind.RockEdge ? -0.004f
                    : -0.005f;
                Renderer part = CreatePart(
                    mapPanel,
                    "MapCell_" + i,
                    new Vector3(cell.rect.center.x, cell.rect.center.y, z),
                    new Vector3(cell.rect.width, cell.rect.height, 0.002f),
                    cell.color,
                    emission: cell.color * 0.5f);
                part.transform.localRotation = Quaternion.Euler(0f, 0f, cell.angle);
            }

            Transform marker = CreatePart(
                mapPanel,
                "VehicleMarker",
                Vector3.zero,
                new Vector3(0.02f, 0.026f, 0.002f),
                VehicleIconColor,
                emission: VehicleIconColor).transform;

            mapPanel.gameObject.SetActive(false);

            TextMesh mapCounter = CreateText(
                root,
                "RightMapCounter",
                new Vector3(0f, 0.20f, depth),
                Quaternion.Euler(0f, 180f, 0f),
                0.009f);
            mapCounter.text = string.Empty;

            // Botón JUGAR: el jugador decide cuándo empieza la memoria. Vive en su propio grupo, delante
            // del display, y la vista lo apaga en cuanto arranca el intento o el sensor queda sin señal.
            Transform buttonPanel = new GameObject("RightPlayButton").transform;
            buttonPanel.SetParent(root, false);
            buttonPanel.localPosition = new Vector3(0f, 0f, depth);
            buttonPanel.localRotation = Quaternion.Euler(0f, 180f, 0f);

            Color buttonColor = new Color(0.15f, 0.85f, 0.35f);
            CreatePart(
                buttonPanel,
                "Button",
                Vector3.zero,
                new Vector3(0.26f, 0.10f, 0.004f),
                buttonColor,
                keepCollider: true,
                emission: buttonColor);

            TextMesh buttonLabel = CreateText(
                buttonPanel,
                "ButtonLabel",
                new Vector3(0f, 0f, 0.004f),
                Quaternion.identity,
                0.014f);
            buttonLabel.text = "JUGAR";
            buttonLabel.color = Color.black;
            buttonPanel.gameObject.SetActive(false);

            RightSensorScreenView view = root.gameObject.AddComponent<RightSensorScreenView>();
            view.Configure(minigame, screen, padPanel.gameObject, pads, mapPanel.gameObject, marker, origin, scale);
            view.ConfigurePlayButton(buttonPanel.gameObject);
            view.ConfigureCounter(mapCounter);
        }

    /// <summary>
    /// Panel del Sensor Izquierdo (S3-06): la cuadrícula de 9 puntos vive en su grupo propio, centrado
    /// (<c>LeftMinigame</c>), centrada en el display: es lo único visible mientras el intento está en
    /// curso. El mapa del área lateral y trasera (<c>LeftMap</c>) es su hermano, a la misma rotación y
    /// profundidad, y solo se enciende durante el escaneo, con el vehículo en el centro.
    /// </summary>
    private static void BuildLeftPanel(Transform root, SensorScreen screen, LeftSensorMinigame minigame, float depth)
    {
        // Grupo propio del minijuego, centrado en el display. Arranca visible; la vista lo apaga
        // entero durante el escaneo.
        Transform minigamePanel = new GameObject("LeftMinigame").transform;
        minigamePanel.SetParent(root, false);
        minigamePanel.localPosition = new Vector3(0f, 0f, depth);
        // Girado como el texto: +X = derecha del jugador, +Y = arriba, -Z = hacia el jugador.
        minigamePanel.localRotation = Quaternion.Euler(0f, 180f, 0f);
        minigame.GridPanel = minigamePanel;

        var points = new Renderer[PatternLock.PointCount];
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 position = minigame.GetPointPosition(i);
            points[i] = CreatePart(
                minigamePanel,
                "Point_" + i,
                new Vector3(position.x, position.y, -0.002f),
                new Vector3(0.035f, 0.035f, 0.003f),
                PatternPointColor);
        }

        var strokes = new Transform[PatternLock.TargetCount - 1];
        for (int i = 0; i < strokes.Length; i++)
        {
            strokes[i] = CreatePart(
                minigamePanel,
                "Stroke_" + i,
                new Vector3(0f, 0f, -0.004f),
                new Vector3(0.1f, 0.008f, 0.002f),
                PatternStrokeColor,
                emission: PatternStrokeColor).transform;
            strokes[i].gameObject.SetActive(false);
        }

        Transform liveStroke = CreatePart(
            minigamePanel,
            "Stroke_Live",
            new Vector3(0f, 0f, -0.004f),
            new Vector3(0.1f, 0.006f, 0.002f),
            PatternStrokeColor,
            emission: PatternStrokeColor).transform;
        liveStroke.gameObject.SetActive(false);

        // Mapa del terreno, hermano del minijuego, en su misma rotación y profundidad, centrado en el
        // display. Arranca oculto: solo se enciende mientras dura el escaneo.
        Transform mapPanel = new GameObject("LeftMap").transform;
        mapPanel.SetParent(root, false);
        mapPanel.localPosition = new Vector3(0f, 0f, depth);
        mapPanel.localRotation = minigamePanel.localRotation;
        MeshFilter scanArea = CreateScanArea(mapPanel);

        CreatePart(mapPanel, "VehicleIcon", new Vector3(LeftMapVehiclePosition.x, LeftMapVehiclePosition.y, -0.002f),
            new Vector3(0.018f, 0.026f, 0.002f), VehicleIconColor, emission: VehicleIconColor * 0.5f);

        var coverage = new Transform[LeftMapPoolSize];
        var contour = new Transform[LeftMapPoolSize];
        var fill = new Transform[LeftMapPoolSize];
        var sector = new Transform[LeftMapPoolSize];
        for (int i = 0; i < LeftMapPoolSize; i++)
        {
            coverage[i] = CreatePart(mapPanel, "Coverage_" + i, new Vector3(0f, 0f, -0.001f),
                new Vector3(0.005f, 0.005f, 0.002f), CoverageColor, emission: CoverageColor).transform;
            coverage[i].gameObject.SetActive(false);

            contour[i] = CreatePart(mapPanel, "Contour_" + i, new Vector3(0f, 0f, -0.003f),
                new Vector3(0.01f, 0.006f, 0.002f), ContourColor, emission: ContourColor * 1.5f).transform;
            contour[i].gameObject.SetActive(false);

            fill[i] = CreatePart(mapPanel, "Fill_" + i, new Vector3(0f, 0f, -0.0005f),
                new Vector3(0.006f, 0.004f, 0.001f), FillColor, emission: FillColor * 0.6f).transform;
            fill[i].gameObject.SetActive(false);

            sector[i] = CreatePart(mapPanel, "Sector_" + i, new Vector3(0f, 0f, -0.0025f),
                new Vector3(0.01f, 0.006f, 0.002f), SectorColor, emission: SectorColor * 1.5f).transform;
            sector[i].gameObject.SetActive(false);
        }

        LeftSensorScreenView view = root.gameObject.AddComponent<LeftSensorScreenView>();
        view.Configure(
            minigame,
            screen,
            minigamePanel.gameObject,
            points,
            strokes,
            liveStroke,
            mapPanel.gameObject,
            coverage,
            contour,
            LeftMapVehiclePosition,
            LeftMapScale,
            fill,
            sector,
            scanArea);
    }

    /// <summary>
    /// Panel del Sensor Trasero (S3-08): la fila de tres casillas numeradas con collider vive en su
    /// grupo propio (<c>RearCells</c>), centrada en el display: es lo único visible mientras el intento
    /// está en curso. El mapa (<c>RearMap</c>) es su hermano, a la misma rotación y profundidad, con el
    /// icono del vehículo, la capa topográfica del abanico de cobertura (puntos), el relleno del
    /// terreno transitable, la línea amarilla del borde que tocó cada rayo y el marcador azul del
    /// monstruo, y solo se enciende durante el escaneo, con el vehículo en el centro. Sin leyenda: el
    /// borde se lee en el relleno y la línea amarilla.
    /// </summary>
    private static void BuildRearPanel(Transform root, SensorScreen screen, RearSensorMinigame minigame, float depth)
    {
        // Grupo de las tres casillas, centrado en el display. Arranca visible; la vista lo apaga
        // entero durante el escaneo.
        Transform cellsRoot = new GameObject("RearCells").transform;
        cellsRoot.SetParent(root, false);
        cellsRoot.localPosition = new Vector3(0f, 0f, depth);
        // Girado como el texto: +X = derecha del jugador, +Y = arriba, -Z = hacia el jugador.
        cellsRoot.localRotation = Quaternion.Euler(0f, 180f, 0f);

        var cells = new RearSensorCell[RearSensorMinigame.CellCount];
        float totalWidth = RearSensorMinigame.CellCount * RearCellWidth
            + (RearSensorMinigame.CellCount - 1) * RearCellGap;
        float firstX = -(totalWidth - RearCellWidth) * 0.5f;
        for (int i = 0; i < cells.Length; i++)
        {
            float x = firstX + i * (RearCellWidth + RearCellGap);
            Renderer cube = CreatePart(
                cellsRoot,
                "Cell_" + i,
                new Vector3(x, RearCellY, 0f),
                new Vector3(RearCellWidth, RearCellHeight, RearCellDepth),
                PatternPointColor,
                keepCollider: true);
            cells[i] = cube.gameObject.AddComponent<RearSensorCell>();
            cells[i].Index = i;

            // La etiqueta cuelga del grupo de casillas, así que desaparece junto con ellas.
            cells[i].Label = CreateText(
                cellsRoot,
                "CellLabel_" + i,
                new Vector3(x, RearCellY, -0.008f),
                Quaternion.identity,
                0.02f);
        }

        // Mapa del terreno firme, hermano de las casillas, en su misma rotación y profundidad, centrado
        // en el display. Arranca oculto: solo se enciende mientras dura el escaneo.
        Transform mapPanel = new GameObject("RearMap").transform;
        mapPanel.SetParent(root, false);
        mapPanel.localPosition = new Vector3(0f, 0f, depth);
        mapPanel.localRotation = cellsRoot.localRotation;
        MeshFilter scanArea = CreateScanArea(mapPanel);

        CreatePart(mapPanel, "VehicleIcon", new Vector3(RearMapVehiclePosition.x, RearMapVehiclePosition.y, -0.002f),
            new Vector3(0.018f, 0.026f, 0.002f), VehicleIconColor, emission: VehicleIconColor * 0.5f);

        var coverage = new Transform[RearMapPoolSize];
        var contour = new Transform[RearMapPoolSize];
        var fill = new Transform[RearMapPoolSize];
        var sector = new Transform[RearMapPoolSize];
        for (int i = 0; i < RearMapPoolSize; i++)
        {
            coverage[i] = CreatePart(mapPanel, "Coverage_" + i, new Vector3(0f, 0f, -0.001f),
                new Vector3(0.005f, 0.005f, 0.002f), CoverageColor, emission: CoverageColor).transform;
            coverage[i].gameObject.SetActive(false);

            contour[i] = CreatePart(mapPanel, "Contour_" + i, new Vector3(0f, 0f, -0.003f),
                new Vector3(0.01f, 0.006f, 0.002f), ContourColor, emission: ContourColor * 1.5f).transform;
            contour[i].gameObject.SetActive(false);

            fill[i] = CreatePart(mapPanel, "Fill_" + i, new Vector3(0f, 0f, -0.0005f),
                new Vector3(0.006f, 0.004f, 0.001f), FillColor, emission: FillColor * 0.6f).transform;
            fill[i].gameObject.SetActive(false);

            sector[i] = CreatePart(mapPanel, "Sector_" + i, new Vector3(0f, 0f, -0.0025f),
                new Vector3(0.01f, 0.006f, 0.002f), SectorColor, emission: SectorColor * 1.5f).transform;
            sector[i].gameObject.SetActive(false);
        }

        Transform monsterMarker = CreateDisc(
            mapPanel,
            "MonsterMarker",
            new Vector3(0f, 0f, -0.004f),
            0.02f,
            MonsterColor);
        monsterMarker.gameObject.SetActive(false);

        RearSensorScreenView view = root.gameObject.AddComponent<RearSensorScreenView>();
        view.Configure(
            minigame,
            screen,
            cellsRoot.gameObject,
            cells,
            mapPanel.gameObject,
            coverage,
            contour,
            monsterMarker,
            RearMapVehiclePosition,
            RearMapScale,
            fill,
            sector,
            scanArea);
    }

    /// <summary>
    /// Panel del Sensor Frente (Tarea 2): la fila vertical de seis figuras geométricas y sus dos
    /// recuadros «Cuadrados» / «Triángulos» viven en su propio grupo (<c>FrontMinigame</c>), centrado
    /// en el display; es lo único que se ve mientras el intento está en curso. El mapa topográfico del
    /// cono frontal (Tarea 4) es su hermano, centrado a la misma profundidad, y solo se enciende
    /// mientras dura el escaneo. Sin texto: el único de la pantalla es el estado del sensor (S5-20).
    /// </summary>
    private static void BuildFrontPanel(Transform root, ShapeClassificationMinigame minigame, float depth)
    {
        // Grupo del minijuego: hermano del mapa, misma rotación y profundidad, centrado en el display.
        // Arranca visible; la vista lo apaga entero durante el escaneo.
        Transform minigamePanel = new GameObject("FrontMinigame").transform;
        minigamePanel.SetParent(root, false);
        minigamePanel.localPosition = new Vector3(0f, 0f, depth);
        minigamePanel.localRotation = Quaternion.Euler(0f, 180f, 0f);

        // Fila vertical de figuras centrada en el display, sobre los recuadros: la de abajo (índice 0)
        // es la primera que se envía. Cada posición muestra un cuadrado o un triángulo.
        var squares = new Renderer[ShapeClassificationMinigame.FigureCount];
        var triangles = new Transform[ShapeClassificationMinigame.FigureCount];
        for (int i = 0; i < squares.Length; i++)
        {
            float y = FrontFigureBottomY + i * FrontFigureStepY;
            squares[i] = CreatePart(
                minigamePanel,
                "Figure_Square_" + i,
                new Vector3(0f, y, -0.003f),
                new Vector3(FrontFigureSize, FrontFigureSize, 0.002f),
                FigureColor,
                emission: FigureColor * 0.6f);

            var triangle = new GameObject("Figure_Triangle_" + i);
            triangle.transform.SetParent(minigamePanel, false);
            triangle.transform.localPosition = new Vector3(0f, y, -0.003f);
            float side = FrontFigureSize;
            float halfHeight = side * 0.866f * 0.5f;
            CreateStroke(triangle.transform, "Stroke_Bottom", new Vector3(0f, -halfHeight, 0f), side, 0f, FigureColor);
            CreateStroke(triangle.transform, "Stroke_Left", new Vector3(-side * 0.25f, 0f, 0f), side, 60f, FigureColor);
            CreateStroke(triangle.transform, "Stroke_Right", new Vector3(side * 0.25f, 0f, 0f), side, -60f, FigureColor);
            triangle.SetActive(false);
            triangles[i] = triangle.transform;
        }

        // Recuadros de destino debajo de la fila: Cuadrados a la izquierda y Triángulos a la derecha,
        // cada uno con su collider para el clic del minijuego.
        var boxesRoot = new GameObject("ShapeBoxes").transform;
        boxesRoot.SetParent(minigamePanel, false);
        Renderer squareBox = CreatePart(
            boxesRoot,
            "Box_Squares",
            new Vector3(-FrontBoxOffsetX, FrontBoxY, 0f),
            new Vector3(FrontBoxWidth, FrontBoxHeight, FrontBoxDepth),
            BoxColor,
            keepCollider: true);
        Renderer triangleBox = CreatePart(
            boxesRoot,
            "Box_Triangles",
            new Vector3(FrontBoxOffsetX, FrontBoxY, 0f),
            new Vector3(FrontBoxWidth, FrontBoxHeight, FrontBoxDepth),
            BoxColor,
            keepCollider: true);
        // Glifos dentro de cada recuadro: un cuadrado relleno y un triángulo, sin texto (el único texto
        // de la pantalla es el estado del sensor, S5-20). Van delante de la cara del recuadro y sin
        // collider, así que el clic sigue entrando al recuadro.
        CreatePart(
            boxesRoot,
            "Glyph_Square",
            new Vector3(-FrontBoxOffsetX, FrontBoxY, -0.008f),
            new Vector3(FrontGlyphSize, FrontGlyphSize, 0.002f),
            LabelColor,
            emission: LabelColor);
        var triangleGlyph = new GameObject("Glyph_Triangle");
        triangleGlyph.transform.SetParent(boxesRoot, false);
        triangleGlyph.transform.localPosition = new Vector3(FrontBoxOffsetX, FrontBoxY, -0.008f);
        float glyphSide = FrontGlyphSize * 1.15f;
        float glyphHalfHeight = glyphSide * 0.866f * 0.5f;
        CreateStroke(triangleGlyph.transform, "Stroke_Bottom", new Vector3(0f, -glyphHalfHeight, 0f), glyphSide, 0f, LabelColor);
        CreateStroke(triangleGlyph.transform, "Stroke_Left", new Vector3(-glyphSide * 0.25f, 0f, 0f), glyphSide, 60f, LabelColor);
        CreateStroke(triangleGlyph.transform, "Stroke_Right", new Vector3(glyphSide * 0.25f, 0f, 0f), glyphSide, -60f, LabelColor);

        ShapeBox squaresTarget = minigame.GetBox(ShapeKind.Square);
        squaresTarget.Collider = squareBox.GetComponent<Collider>();
        squaresTarget.Renderer = squareBox;
        squaresTarget.Transform = squareBox.transform;
        ShapeBox trianglesTarget = minigame.GetBox(ShapeKind.Triangle);
        trianglesTarget.Collider = triangleBox.GetComponent<Collider>();
        trianglesTarget.Renderer = triangleBox;
        trianglesTarget.Transform = triangleBox.transform;

        FrontSensorScreenView view = root.gameObject.AddComponent<FrontSensorScreenView>();
        view.Configure(
            minigame,
            squares,
            triangles);

        // Mapa topográfico del cono frontal (Tarea 4): hermano del minijuego, en su misma rotación y
        // profundidad, centrado en el display. Arranca oculto y solo se enciende mientras dura el
        // escaneo del sensor.
        Transform mapPanel = new GameObject("FrontMap").transform;
        mapPanel.SetParent(root, false);
        mapPanel.localPosition = new Vector3(0f, 0f, depth);
        mapPanel.localRotation = Quaternion.Euler(0f, 180f, 0f);

        MeshFilter scanArea = CreateScanArea(mapPanel);

        CreatePart(mapPanel, "VehicleIcon", new Vector3(FrontMapVehiclePosition.x, FrontMapVehiclePosition.y, -0.002f),
            new Vector3(0.018f, 0.026f, 0.002f), VehicleIconColor, emission: VehicleIconColor * 0.5f);

        var coverage = new Transform[FrontMapPoolSize];
        var fill = new Transform[FrontMapPoolSize];
        var sector = new Transform[FrontMapPoolSize];
        var contour = new Transform[FrontMapPoolSize];
        for (int i = 0; i < FrontMapPoolSize; i++)
        {
            coverage[i] = CreatePart(mapPanel, "Coverage_" + i, new Vector3(0f, 0f, -0.001f),
                new Vector3(0.005f, 0.005f, 0.002f), CoverageColor, emission: CoverageColor).transform;
            coverage[i].gameObject.SetActive(false);

            fill[i] = CreatePart(mapPanel, "Fill_" + i, new Vector3(0f, 0f, -0.0005f),
                new Vector3(0.006f, 0.004f, 0.001f), FillColor, emission: FillColor * 0.6f).transform;
            fill[i].gameObject.SetActive(false);

            sector[i] = CreatePart(mapPanel, "Sector_" + i, new Vector3(0f, 0f, -0.0025f),
                new Vector3(0.01f, 0.006f, 0.002f), SectorColor, emission: SectorColor * 1.5f).transform;
            sector[i].gameObject.SetActive(false);

            contour[i] = CreatePart(mapPanel, "Contour_" + i, new Vector3(0f, 0f, -0.003f),
                new Vector3(0.01f, 0.006f, 0.002f), ContourColor, emission: ContourColor * 1.5f).transform;
            contour[i].gameObject.SetActive(false);
        }

        view.ConfigureMap(
            mapPanel.gameObject,
            coverage,
            fill,
            sector,
            contour,
            scanArea,
            FrontMapVehiclePosition,
            FrontMapScale,
            FrontMapBounds);

        view.ConfigureMinigame(minigamePanel.gameObject);
    }

    /// <summary>
    /// Crea la malla del área que el sensor puede escanear (la mancha verde del mapa). El material va
    /// translúcido (alfa del color base), sin escribir profundidad y por las dos caras, así que el
    /// sentido de los triángulos no decide si el área se ve; el dibujo del abanico lo rehace la vista
    /// en cada escaneo.
    /// </summary>
    private static MeshFilter CreateScanArea(Transform map)
    {
        var area = new GameObject("ScanArea");
        area.transform.SetParent(map, false);
        area.transform.localPosition = Vector3.zero;
        area.transform.localRotation = Quaternion.identity;

        var filter = area.AddComponent<MeshFilter>();
        filter.sharedMesh = new Mesh { name = "ScanAreaMesh" };

        var renderer = area.AddComponent<MeshRenderer>();
        Material material = renderer.sharedMaterial != null
            ? new Material(renderer.sharedMaterial)
            : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.name = "M_SensorScreen_ScanArea_Provisional";
        material.SetColor("_BaseColor", ScanAreaColor);
        material.SetColor("_Color", ScanAreaColor);
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", ScanAreaEmission);
        material.SetFloat("_Cull", (float)CullMode.Off);
        // Modo transparente de URP: alfa normal, sin escribir profundidad y dibujado después de lo opaco.
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 0f);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.DisableKeyword("_ALPHATEST_ON");
        material.renderQueue = (int)RenderQueue.Transparent;
        renderer.sharedMaterial = material;

        filter.gameObject.SetActive(false);
        return filter;
    }

    private static void CreateStroke(Transform parent, string name, Vector3 localPosition, float length, float angle, Color color)
    {
        Renderer stroke = CreatePart(parent, name, localPosition, new Vector3(length, 0.007f, 0.002f), color, emission: color);
        stroke.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
    }

    private static Renderer CreatePart(
        Transform parent,
        string name,
        Vector3 localPosition,
        Vector3 localScale,
        Color color,
        bool keepCollider = false,
        Color? emission = null)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        if (!keepCollider)
        {
            RemoveCollider(part);
        }

        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localRotation = Quaternion.identity;
        part.transform.localScale = localScale;

        Renderer renderer = part.GetComponent<Renderer>();
        Material material = renderer.sharedMaterial != null
            ? new Material(renderer.sharedMaterial)
            : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.name = "M_SensorScreen_" + name + "_Provisional";
        material.SetColor("_BaseColor", color);
        material.SetColor("_Color", color);
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", emission ?? Color.black);
        renderer.sharedMaterial = material;
        return renderer;
    }

    /// <summary>
    /// Crea un disco (esfera achatada) coloreado y con emisión. Se usa para el marcador azul del
    /// monstruo del Sensor Trasero.
    /// </summary>
    private static Transform CreateDisc(Transform parent, string name, Vector3 localPosition, float diameter, Color color)
    {
        GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        disc.name = name;
        RemoveCollider(disc);
        disc.transform.SetParent(parent, false);
        disc.transform.localPosition = localPosition;
        disc.transform.localRotation = Quaternion.identity;
        disc.transform.localScale = new Vector3(diameter, diameter, 0.002f);

        Renderer renderer = disc.GetComponent<Renderer>();
        Material material = renderer.sharedMaterial != null
            ? new Material(renderer.sharedMaterial)
            : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.name = "M_SensorScreen_" + name + "_Provisional";
        material.SetColor("_BaseColor", color);
        material.SetColor("_Color", color);
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", color * 1.5f);
        renderer.sharedMaterial = material;
        return disc.transform;
    }

    private static TextMesh CreateText(Transform parent, string name, Vector3 localPosition, Quaternion localRotation, float characterSize)
    {
        var textObject = new GameObject(name);
        textObject.transform.SetParent(parent, false);
        textObject.transform.localPosition = localPosition;
        textObject.transform.localRotation = localRotation;

        TextMesh text = textObject.AddComponent<TextMesh>();
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font != null)
        {
            text.font = font;
            textObject.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }

        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.fontSize = 48;
        text.characterSize = characterSize;
        text.color = LabelColor;
        return text;
    }

    private static void RemoveCollider(GameObject go)
    {
        Collider collider = go.GetComponent<Collider>();
        if (collider == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Object.Destroy(collider);
        }
        else
        {
            Object.DestroyImmediate(collider);
        }
    }
}
