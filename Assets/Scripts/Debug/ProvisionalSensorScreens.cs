using UnityEngine;

/// <summary>
/// Solo para pruebas (igual que <see cref="CabinTestRig"/>): crea una pantalla de sensor provisional
/// por pared, según el GDD 16.8.4 — Frente 0° → Sensor Frente, Derecha 90° → Sensor Derecho,
/// Atrás 180° → Sensor Trasero, Izquierda 270° → Sensor Izquierdo. Cada pantalla tiene marco,
/// display, texto de estado, collider y <see cref="SensorScreen"/>. La del Frente usa su minijuego
/// real (<see cref="FrontSensorMinigame"/>, S3-04) con su panel de trazado; las demás, el
/// <see cref="ProvisionalSensorMinigame"/> hasta S3-06 / S3-08. Se reemplaza cuando exista el
/// modelo de cabina definitivo.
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

    /// <summary>Distancia (m) del asiento a cada pantalla; menor que el alcance de la retícula (3 m).</summary>
    public const float ScreenDistance = 2.2f;

    /// <summary>Altura (m) de cada pantalla sobre el asiento (la misma en las cuatro paredes).</summary>
    public const float ScreenHeight = 0.35f;

    private static readonly Vector2 DisplaySize = new Vector2(0.9f, 0.55f);
    private const float BezelMargin = 0.04f;
    private const float BezelDepth = 0.04f;

    private static readonly Color BezelColor = new Color(0.12f, 0.12f, 0.14f);
    private static readonly Color DisplayColor = new Color(0.02f, 0.1f, 0.07f);
    private static readonly Color LabelColor = new Color(0.55f, 1f, 0.7f);

    // Panel del Sensor Frente (S3-04), en metros sobre la cara de la pantalla.
    private const float FrontLabelY = 0.215f;
    private const float FrontDistanceY = 0.14f;
    private const float FrontTraceBottomY = -0.16f;
    private const float FrontTraceTopY = 0.09f;
    private const float FrontTrackOffsetX = 0.1f;
    private const float FrontButtonY = -0.235f;
    private const int FrontDotsPerTrack = 20;
    private static readonly Color TraceColor = new Color(0.4f, 0.9f, 1f);
    private static readonly Color BlockedColor = new Color(1f, 0.15f, 0.1f);
    private static readonly Color ClearColor = new Color(0.2f, 1f, 0.3f);
    private static readonly Color ButtonColor = new Color(0.55f, 0.36f, 0.05f);
    private static readonly Color VehicleIconColor = new Color(0.5f, 0.5f, 0.55f);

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
            Vector3 position = origin + f * ScreenDistance + up * ScreenHeight;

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
        float labelDepth = BezelDepth * 0.5f + 0.006f;

        // TextMesh se lee mirando a lo largo de su +Z: se gira para que el jugador (en +Z) lo lea.
        // En el Frente el estado sube al borde superior para dejar sitio al trazado (S3-04).
        TextMesh label = CreateText(
            root.transform,
            "Label",
            new Vector3(0f, isFront ? FrontLabelY : 0f, labelDepth),
            Quaternion.Euler(0f, 180f, 0f),
            isFront ? 0.0065f : 0.01f);

        FrontSensorMinigame frontMinigame = null;
        if (isFront)
        {
            frontMinigame = root.AddComponent<FrontSensorMinigame>();
        }
        else
        {
            root.AddComponent<ProvisionalSensorMinigame>();
        }

        SensorScreen screen = root.AddComponent<SensorScreen>();
        screen.Configure(type, sensors, new[] { bezel, display }, label);

        if (frontMinigame != null)
        {
            BuildFrontPanel(root.transform, frontMinigame, labelDepth);
        }

        return screen;
    }

    /// <summary>
    /// Panel del Sensor Frente (S3-04): indicador de distancia, una línea punteada por oruga
    /// (de abajo = frente del vehículo hacia arriba = distancia máxima), marcas X / ✓ y el botón
    /// «MANTENER PULSADO».
    /// </summary>
    private static void BuildFrontPanel(Transform root, FrontSensorMinigame minigame, float depth)
    {
        Transform panel = new GameObject("FrontTrace").transform;
        panel.SetParent(root, false);
        panel.localPosition = new Vector3(0f, 0f, depth);
        // Girado como el texto: +X = derecha del jugador, -Z = hacia el jugador.
        panel.localRotation = Quaternion.Euler(0f, 180f, 0f);

        TextMesh distance = CreateText(panel, "Distance", new Vector3(0f, FrontDistanceY, -0.002f), Quaternion.identity, 0.006f);

        CreatePart(panel, "VehicleIcon", new Vector3(0f, FrontTraceBottomY - 0.025f, -0.001f), new Vector3(0.3f, 0.025f, 0.002f), VehicleIconColor);

        GameObject[] leftDots = CreateDots(panel, "Left", -FrontTrackOffsetX);
        GameObject[] rightDots = CreateDots(panel, "Right", FrontTrackOffsetX);
        GameObject leftBlocked = CreateCross(panel, "Left", -FrontTrackOffsetX);
        GameObject leftClear = CreateCheck(panel, "Left", -FrontTrackOffsetX);
        GameObject rightBlocked = CreateCross(panel, "Right", FrontTrackOffsetX);
        GameObject rightClear = CreateCheck(panel, "Right", FrontTrackOffsetX);

        Renderer button = CreatePart(
            panel,
            "HoldButton",
            new Vector3(0f, FrontButtonY, -0.004f),
            new Vector3(0.34f, 0.05f, 0.012f),
            ButtonColor,
            keepCollider: true);
        CreateText(panel, "HoldButtonLabel", new Vector3(0f, FrontButtonY, -0.012f), Quaternion.identity, 0.005f).text = "MANTENER PULSADO";
        minigame.HoldButton = button.GetComponent<Collider>();

        FrontSensorScreenView view = root.gameObject.AddComponent<FrontSensorScreenView>();
        view.Configure(
            minigame,
            distance,
            leftDots,
            rightDots,
            leftBlocked,
            leftClear,
            rightBlocked,
            rightClear,
            button,
            FrontTraceBottomY,
            FrontTraceTopY);
    }

    private static GameObject[] CreateDots(Transform panel, string side, float x)
    {
        var dots = new GameObject[FrontDotsPerTrack];
        for (int i = 0; i < dots.Length; i++)
        {
            float y = Mathf.Lerp(FrontTraceBottomY, FrontTraceTopY, (i + 1f) / dots.Length);
            dots[i] = CreatePart(
                panel,
                "Dot_" + side + "_" + i,
                new Vector3(x, y, -0.001f),
                new Vector3(0.014f, 0.006f, 0.002f),
                TraceColor,
                emission: TraceColor).gameObject;
            dots[i].SetActive(false);
        }

        return dots;
    }

    private static GameObject CreateCross(Transform panel, string side, float x)
    {
        var mark = new GameObject("Mark_X_" + side);
        mark.transform.SetParent(panel, false);
        mark.transform.localPosition = new Vector3(x, FrontTraceBottomY, -0.002f);
        CreateStroke(mark.transform, "Stroke_A", Vector3.zero, 0.042f, 45f, BlockedColor);
        CreateStroke(mark.transform, "Stroke_B", Vector3.zero, 0.042f, -45f, BlockedColor);
        mark.SetActive(false);
        return mark;
    }

    private static GameObject CreateCheck(Transform panel, string side, float x)
    {
        var mark = new GameObject("Mark_Check_" + side);
        mark.transform.SetParent(panel, false);
        mark.transform.localPosition = new Vector3(x, FrontTraceBottomY, -0.002f);
        CreateStroke(mark.transform, "Stroke_Short", new Vector3(-0.0105f, -0.0055f, 0f), 0.016f, -45f, ClearColor);
        CreateStroke(mark.transform, "Stroke_Long", new Vector3(0.0065f, 0.0025f, 0f), 0.036f, 50f, ClearColor);
        mark.SetActive(false);
        return mark;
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
