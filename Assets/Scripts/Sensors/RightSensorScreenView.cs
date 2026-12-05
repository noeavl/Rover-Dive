using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Vista de la pantalla del Sensor Derecho: mientras hay un intento dibuja los 9 pads de la cuadrícula
/// (color fijo por pad y el paso encendido en emisión); al resolver enseña el minimapa completo del nivel
/// durante los 6 s que el sensor lo revela y mueve el marcador del vehículo a su posición real. El
/// cartel «SIN SEÑAL» lo sigue dibujando <see cref="NoSignalScreenView"/>, que se calla mientras esta
/// vista tiene contenido.
/// </summary>
[DisallowMultipleComponent]
public class RightSensorScreenView : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int TintColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [SerializeField] private RightSensorMinigame minigame;
    [SerializeField] private SensorScreen screen;
    [SerializeField] private GameObject minigameRoot;
    [SerializeField] private Renderer[] padRenderers;
    [SerializeField] private GameObject mapRoot;
    [SerializeField] private Transform vehicleMarker;
    [SerializeField] private Vector2 mapOrigin;
    [SerializeField] private float mapScale = 0.002f;
    [SerializeField] private GameObject playButtonRoot;
    [SerializeField] private TextMesh counterLabel;

    private MaterialPropertyBlock block;
    private LevelDefinition level;
    private Transform vehicle;

    /// <summary>True mientras se ve el botón JUGAR.</summary>
    public bool IsPlayButtonVisible => playButtonRoot != null && playButtonRoot.activeSelf;

    /// <summary>Conecta la vista con el botón JUGAR construido por <see cref="ProvisionalSensorScreens"/>.</summary>
    public void ConfigurePlayButton(GameObject button)
    {
        playButtonRoot = button;
        if (playButtonRoot != null)
        {
            playButtonRoot.SetActive(false);
        }
    }

    /// <summary>Conecta la vista con el contador de segundos que se muestra encima del mapa.</summary>
    public void ConfigureCounter(TextMesh counter)
    {
        counterLabel = counter;
        if (counterLabel != null)
        {
            counterLabel.text = string.Empty;
        }
    }

    /// <summary>Pulsa el botón JUGAR. Devuelve true si arrancó el intento.</summary>
    public bool PressPlay()
    {
        return screen != null && screen.StartMinigameAttempt();
    }

    /// <summary>Resuelve un rayo del puntero contra el botón JUGAR. Devuelve true si arrancó el intento.</summary>
    public bool TryPressPlay(Ray ray)
    {
        if (playButtonRoot == null || !playButtonRoot.activeInHierarchy || Time.timeScale <= 0f)
        {
            return false;
        }

        RaycastHit[] hits = Physics.RaycastAll(ray, float.PositiveInfinity, ~0, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider != null && hit.collider.transform.IsChildOf(playButtonRoot.transform))
            {
                return PressPlay();
            }
        }

        return false;
    }

    /// <summary>True mientras se ve la cuadrícula del minijuego.</summary>
    public bool IsMinigameVisible => minigameRoot != null && minigameRoot.activeSelf;

    /// <summary>True mientras se ve el minimapa.</summary>
    public bool IsMapVisible => mapRoot != null && mapRoot.activeSelf;

    /// <summary>Minijuego conectado a la vista.</summary>
    public RightSensorMinigame Minigame => minigame;

    /// <summary>Metros de pantalla por metro de terreno del mapa.</summary>
    public float MapScale => mapScale;

    /// <summary>Esquina sur-oeste del mapa en el plano del display.</summary>
    public Vector2 MapOrigin => mapOrigin;

    /// <summary>Posición del marcador del vehículo en el plano del display.</summary>
    public Vector2 VehicleMarkerLocalPosition => vehicleMarker != null
        ? new Vector2(vehicleMarker.localPosition.x, vehicleMarker.localPosition.y)
        : Vector2.zero;

    /// <summary>Conecta la vista con lo construido por <see cref="ProvisionalSensorScreens"/>.</summary>
    public void Configure(
        RightSensorMinigame game,
        SensorScreen owner,
        GameObject gameRoot,
        Renderer[] pads,
        GameObject map,
        Transform marker,
        Vector2 origin,
        float scale)
    {
        minigame = game;
        screen = owner;
        minigameRoot = gameRoot;
        padRenderers = pads;
        mapRoot = map;
        vehicleMarker = marker;
        mapOrigin = origin;
        mapScale = Mathf.Max(0.00001f, scale);
        HideContent();
    }

    /// <summary>Referencias del nivel y del vehículo (las pruebas las fijan sin depender de la escena).</summary>
    public void ConfigureMapReferences(LevelDefinition levelDefinition, Transform vehicleTransform)
    {
        level = levelDefinition;
        vehicle = vehicleTransform;
    }

    /// <summary>Convierte una posición del mundo en un punto del plano del display.</summary>
    public Vector2 MapPositionOf(Vector3 worldPosition)
    {
        if (level == null)
        {
            return Vector2.zero;
        }

        Vector3 local = level.transform.InverseTransformPoint(worldPosition);
        return new Vector2(mapOrigin.x + local.x * mapScale, mapOrigin.y + local.z * mapScale);
    }

    /// <summary>Recalcula qué se ve. Es público para que las pruebas no dependan de LateUpdate.</summary>
    public void Refresh()
    {
        bool focused = screen != null && screen.IsFocused;
        RightSensor sensor = screen != null ? screen.Sensor as RightSensor : null;
        bool revealing = focused && sensor != null && sensor.IsRevealingMap;
        bool playing = focused && !revealing && minigame != null && minigame.IsActive;
        bool ready = focused && !revealing && sensor != null && sensor.CanStartMinigame
            && (minigame == null || !minigame.IsActive);

        if (minigameRoot != null)
        {
            minigameRoot.SetActive(playing);
        }

        if (playButtonRoot != null)
        {
            playButtonRoot.SetActive(ready);
        }

        if (mapRoot != null)
        {
            mapRoot.SetActive(revealing);
        }

        if (counterLabel != null)
        {
            if (revealing && sensor != null)
            {
                float remaining = Mathf.Max(0f, sensor.MapRevealRemaining);
                counterLabel.text = remaining.ToString("0.0", CultureInfo.InvariantCulture) + " s";
            }
            else
            {
                counterLabel.text = string.Empty;
            }
        }

        if (playing)
        {
            RenderPads();
        }

        if (revealing)
        {
            UpdateVehicleMarker();
        }
    }

    private void Awake()
    {
        HideContent();
    }

    private void OnEnable()
    {
        HideContent();
    }

    private void LateUpdate()
    {
        Refresh();
    }

    private void Update()
    {
        if (playButtonRoot == null || !playButtonRoot.activeSelf || Time.timeScale <= 0f)
        {
            return;
        }

        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame)
        {
            return;
        }

        Camera cam = Camera.main;
        if (cam == null)
        {
            return;
        }

        Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
        TryPressPlay(ray);
    }

    private void HideContent()
    {
        if (minigameRoot != null) minigameRoot.SetActive(false);
        if (playButtonRoot != null) playButtonRoot.SetActive(false);
        if (mapRoot != null) mapRoot.SetActive(false);
        if (counterLabel != null) counterLabel.text = string.Empty;
    }

    private void RenderPads()
    {
        if (padRenderers == null || padRenderers.Length == 0)
        {
            return;
        }

        if (block == null)
        {
            block = new MaterialPropertyBlock();
        }

        for (int i = 0; i < padRenderers.Length; i++)
        {
            Renderer pad = padRenderers[i];
            if (pad == null)
            {
                continue;
            }

            Color color = ColorFor(RightSensorMinigame.ColorOf(i));
            bool lit = minigame != null && minigame.LitPad == i;
            Color shown = lit ? color * 2f : color * 0.55f;

            pad.GetPropertyBlock(block);
            block.SetColor(BaseColorId, shown);
            block.SetColor(TintColorId, shown);
            block.SetColor(EmissionColorId, lit ? color * 2.5f : color * 0.35f);
            pad.SetPropertyBlock(block);
        }
    }

    private void UpdateVehicleMarker()
    {
        if (vehicleMarker == null)
        {
            return;
        }

        if (level == null)
        {
            level = FindFirstObjectByType<LevelDefinition>();
        }

        if (vehicle == null)
        {
            VehicleMovementController movement = FindFirstObjectByType<VehicleMovementController>();
            if (movement != null)
            {
                vehicle = movement.transform;
            }
        }

        if (level == null || vehicle == null)
        {
            vehicleMarker.gameObject.SetActive(false);
            return;
        }

        vehicleMarker.gameObject.SetActive(true);
        Vector2 point = MapPositionOf(vehicle.position);
        vehicleMarker.localPosition = new Vector3(point.x, point.y, -0.006f);

        Vector3 forward = level.transform.InverseTransformDirection(vehicle.forward);
        vehicleMarker.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg);
    }

    /// <summary>Color de emisión de cada pad.</summary>
    public static Color ColorFor(MemoryPadColor color)
    {
        switch (color)
        {
            case MemoryPadColor.Rojo:
                return new Color(1f, 0.2f, 0.15f);
            case MemoryPadColor.Amarillo:
                return new Color(1f, 0.85f, 0.1f);
            case MemoryPadColor.Verde:
                return new Color(0.15f, 1f, 0.3f);
            case MemoryPadColor.Rosa:
                return new Color(1f, 0.35f, 0.75f);
            default:
                return new Color(0.2f, 0.45f, 1f);
        }
    }
}