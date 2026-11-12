using UnityEngine;

/// <summary>
/// Solo para pruebas (igual que <see cref="CabinTestRig"/>): crea una pantalla de sensor provisional
/// por pared, según el GDD 16.8.4 — Frente 0° → Sensor Frente, Derecha 90° → Sensor Derecho,
/// Atrás 180° → Sensor Trasero, Izquierda 270° → Sensor Izquierdo. Cada pantalla tiene marco,
/// display, texto de estado, collider, <see cref="SensorScreen"/> y un
/// <see cref="ProvisionalSensorMinigame"/>. Se reemplaza cuando exista el modelo de cabina definitivo.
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

    /// <summary>Altura (m) de cada pantalla sobre el asiento.</summary>
    public const float ScreenHeight = 0.35f;

    /// <summary>
    /// Desplazamiento lateral (m) de la pantalla del Frente: a la izquierda, para no tapar las
    /// palancas ni quedar detrás del foco colgante.
    /// </summary>
    public const float FrontScreenLateralOffset = -0.55f;

    private static readonly Vector2 DisplaySize = new Vector2(0.9f, 0.55f);
    private const float BezelMargin = 0.04f;
    private const float BezelDepth = 0.04f;

    private static readonly Color BezelColor = new Color(0.12f, 0.12f, 0.14f);
    private static readonly Color DisplayColor = new Color(0.02f, 0.1f, 0.07f);
    private static readonly Color LabelColor = new Color(0.55f, 1f, 0.7f);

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
            Vector3 right = Vector3.Cross(up, f);
            float lateral = i == 0 ? FrontScreenLateralOffset : 0f;
            Vector3 position = origin + f * ScreenDistance + up * ScreenHeight + right * lateral;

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

        TextMesh label = CreateLabel(root.transform, BezelDepth * 0.5f + 0.006f);

        root.AddComponent<ProvisionalSensorMinigame>();
        SensorScreen screen = root.AddComponent<SensorScreen>();
        screen.Configure(type, sensors, new[] { bezel, display }, label);
        return screen;
    }

    private static Renderer CreatePart(Transform parent, string name, Vector3 localPosition, Vector3 localScale, Color color)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        RemoveCollider(part);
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
        material.SetColor("_EmissionColor", Color.black);
        renderer.sharedMaterial = material;
        return renderer;
    }

    private static TextMesh CreateLabel(Transform parent, float depth)
    {
        var labelObject = new GameObject("Label");
        labelObject.transform.SetParent(parent, false);
        labelObject.transform.localPosition = new Vector3(0f, 0f, depth);
        // TextMesh se lee mirando a lo largo de su +Z: se gira para que el jugador (en +Z) lo lea.
        labelObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        TextMesh text = labelObject.AddComponent<TextMesh>();
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font != null)
        {
            text.font = font;
            labelObject.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }

        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.fontSize = 48;
        text.characterSize = 0.01f;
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
