using System;
using UnityEngine;

/// <summary>
/// Marca un objeto de la cabina como interactuable (palancas, manivelas, pantallas...).
/// Cuando la mira central lo apunta, se resalta con un brillo de emisión. El objeto necesita un Collider.
/// Se puede arrastrar sobre un único eje (ver Drag);
/// el clic y la suspensión de cámara los gestiona CabinCameraLook. Qué hace el objeto al moverse va en S2-01/S2-02.
/// </summary>
public class CabinInteractable : MonoBehaviour
{
    [Tooltip("Color de emisión que se aplica mientras el objeto está resaltado.")]
    [SerializeField, ColorUsage(false, true)] private Color highlightColor = new Color(0.4f, 1.2f, 1.6f);

    [Header("Drag")]
    [Tooltip("Punto de anclaje base en espacio local del padre.")]
    [SerializeField] private Vector3 anchorLocalPosition = new Vector3(0f, 0.05f, 0f);

    [Tooltip("Eje local (respecto al padre) sobre el que se mueve el objeto al arrastrarlo.")]
    [SerializeField] private Vector3 dragAxis = Vector3.up;

    [Tooltip("Desplazamiento mínimo y máximo (metros) respecto a la posición inicial, sobre el eje.")]
    [SerializeField] private float minOffset = -0.1f;
    [SerializeField] private float maxOffset = 0.1f;

    [Tooltip("Metros de desplazamiento por píxel de movimiento del mouse a lo largo del eje en pantalla.")]
    [SerializeField] private float dragSensitivity = 0.002f;

    [Tooltip("Desplazamiento inicial sobre el eje (metros) respecto a la posición base.")]
    [SerializeField] private float initialOffset = 0f;

    [Header("Arrastre planar opcional")]
    [SerializeField] private bool planarDrag;
    [SerializeField] private Vector3 planarAxisX = Vector3.right;
    [SerializeField] private Vector3 planarAxisY = Vector3.forward;
    [SerializeField] private Vector2 planarMin = new Vector2(-0.1f, -0.1f);
    [SerializeField] private Vector2 planarMax = new Vector2(0.1f, 0.1f);
    [SerializeField] private Vector2 initialPlanarOffset;

    [Header("Arrastre de pivote angular (Joystick fijo a su base)")]
    [Tooltip("Si es true, la posición local se mantiene bloqueada en anchorLocalPosition y el arrastre rota el objeto sobre su eje.")]
    [SerializeField] private bool pivotDrag;
    [Tooltip("Ángulo máximo de inclinación (grados) en torno al pivote.")]
    [SerializeField] private float maxTiltAngle = 22f;

    [Header("Giro de manivela (rueda que gira sobre su propio eje)")]
    [Tooltip("Si es true, el arrastre no desplaza el objeto: hace girar crankPivot sobre su eje Z local.")]
    [SerializeField] private bool crankDrag;
    [Tooltip("Pivote que rota al arrastrar (la rueda). Su eje Z local es el eje de giro.")]
    [SerializeField] private Transform crankPivot;
    [Tooltip("Radio del asidero (metros): a esa distancia del centro el mouse arrastra la rueda 1:1.")]
    [SerializeField] private float crankRadius = 0.26f;

    [Header("Acción manual")]
    [Tooltip("Si es true, el mando sigue disponible con el vehículo apagado por energía 0 (manivela, palanca de vaivén).")]
    [SerializeField] private bool worksWithoutPower;

    [Tooltip("Contorno tipo cell-shading que se dibuja al resaltar. Vacío = se crea automáticamente.")]
    [SerializeField] private OutlineHighlighter outlineHighlighter;

    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private Renderer[] renderers;
    private MaterialPropertyBlock block;
    private Vector3 startLocalPosition;
    private float offset;
    private bool isOffsetInitialized;
    private Quaternion visualRotation = Quaternion.identity;
    private Vector2 handleDirection = Vector2.up;   // Posición angular del asidero en el plano de la rueda.

    /// <summary>Desplazamiento actual sobre el eje (metros). Solo lectura.</summary>
    public float CurrentOffset => isOffsetInitialized ? offset : initialOffset;
    public Vector2 CurrentPlanarOffset => initialPlanarOffset;
    public bool UsesPlanarDrag => planarDrag;

    /// <summary>Indica si el interactuable se comporta como una palanca fija sobre su eje esférico.</summary>
    public bool UsesPivotDrag => pivotDrag;

    /// <summary>Activa o desactiva el modo de palanca fija pivotante.</summary>
    public bool PivotDrag
    {
        get => pivotDrag;
        set
        {
            pivotDrag = value;
            if (pivotDrag && transform != null)
            {
                transform.localPosition = anchorLocalPosition;
                UpdatePivotRotationFromPlanarOffset();
            }
        }
    }

    /// <summary>Alias de compatibilidad para modo de pivote angular.</summary>
    public bool IsPivotLever { get => pivotDrag; set => PivotDrag = value; }

    /// <summary>Bloquea la posición local en el anclaje, permitiendo únicamente rotación angular.</summary>
    public bool LockLocalPositionToAnchor { get => pivotDrag; set => PivotDrag = value; }

    /// <summary>Ángulo límite máximo de inclinación en grados.</summary>
    public float MaxTiltAngle { get => maxTiltAngle; set => maxTiltAngle = value; }

    /// <summary>Rotación visual local aplicada y preservada por el interactuable.</summary>
    public Quaternion VisualRotation
    {
        get => visualRotation;
        set
        {
            visualRotation = value;
            if (transform != null)
                transform.localRotation = visualRotation;
        }
    }

    /// <summary>Desplazamiento inicial sobre el eje.</summary>
    public float InitialOffset
    {
        get => initialOffset;
        set
        {
            initialOffset = value;
            if (!isOffsetInitialized)
            {
                offset = value;
            }
        }
    }

    /// <summary>Punto de anclaje base en espacio local del padre.</summary>
    public Vector3 AnchorLocalPosition
    {
        get => anchorLocalPosition;
        set
        {
            anchorLocalPosition = value;
            startLocalPosition = value;
            if (transform != null)
            {
                if (pivotDrag)
                {
                    transform.localPosition = anchorLocalPosition;
                }
                else
                {
                    transform.localPosition = planarDrag
                        ? anchorLocalPosition
                            + planarAxisX.normalized * initialPlanarOffset.x
                            + planarAxisY.normalized * initialPlanarOffset.y
                        : anchorLocalPosition + DragAxis * offset;
                }
                transform.localRotation = visualRotation;
            }
        }
    }

    /// <summary>Eje de arrastre normalizado (espacio local del padre). Solo lectura.</summary>
    public Vector3 DragAxis => dragAxis.sqrMagnitude > 0f ? dragAxis.normalized : Vector3.up;

    /// <summary>Extremo inferior del recorrido sobre el eje (metros). Solo lectura.</summary>
    public float MinOffset => minOffset;

    /// <summary>Extremo superior del recorrido sobre el eje (metros). Solo lectura.</summary>
    public float MaxOffset => maxOffset;

    /// <summary>
    /// Posición dentro del recorrido, de 0 (extremo inferior) a 1 (extremo superior). Es lo que mira la
    /// palanca de vaivén del oxígeno (S4-03) para saber si el jugador completó el trayecto.
    /// </summary>
    public float NormalizedOffset
    {
        get
        {
            float span = maxOffset - minOffset;
            return span > 1e-6f ? Mathf.Clamp01((CurrentOffset - minOffset) / span) : 0f;
        }
    }

    /// <summary>Indica si el interactuable se opera girando una rueda sobre su propio eje (manivela, S4-01).</summary>
    public bool UsesCrankDrag => crankDrag;

    /// <summary>Pivote que gira al arrastrar la manivela.</summary>
    public Transform CrankPivot => crankPivot;

    /// <summary>
    /// True si es una «acción manual» de la pared trasera y por tanto sigue viva con el vehículo
    /// apagado por energía 0 (S4-02, GDD 16.8.1): girar la manivela y, cuando llegue S4-03, reiniciar
    /// el oxígeno con la palanca de vaivén. Todo lo demás —marchas, dirección, pantallas— deja de
    /// responder durante el apagado.
    ///
    /// El respaldo <c>|| crankDrag</c> es intencional: <c>Crank.prefab</c> ya viene serializado de S4-01
    /// con <c>crankDrag: 1</c> y sin este campo, de modo que la manivela queda cubierta sin regenerar
    /// el prefab. Se asigna con <see cref="SetWorksWithoutPower"/>, no con un setter, para que nadie
    /// espere poder apagárselo a la manivela.
    /// </summary>
    public bool WorksWithoutPower => worksWithoutPower || crankDrag;

    /// <summary>Marca el mando como acción manual, disponible con el vehículo apagado (S4-02).</summary>
    public void SetWorksWithoutPower(bool value)
    {
        worksWithoutPower = value;
    }

    /// <summary>Grados girados por la manivela en el último frame de arrastre. Positivo = antihorario.</summary>
    public event Action<float> OnCrankRotated;

    /// <summary>
    /// Se emite cuando el jugador toma posesión del mando y cuando lo suelta, lo haya movido o no.
    /// Los dispara <see cref="CabinCameraLook"/>, que es quien gestiona el clic.
    ///
    /// Hacen falta porque hay mandos cuyo efecto depende de si el recorrido se completó <i>antes</i> de
    /// soltar: la palanca de vaivén del oxígeno (S4-03) solo reinicia el ritmo si el jugador llega
    /// arriba y después abajo sin soltar. <see cref="HandCrankController"/> se las arregla declarando el
    /// giro frame a frame, pero eso solo le sirve para encender y apagar un sonido.
    /// </summary>
    public event Action DragBegan;

    /// <inheritdoc cref="DragBegan"/>
    public event Action DragEnded;

    private bool isDragged;

    /// <summary>True mientras el jugador tiene agarrado este mando.</summary>
    public bool IsDragged => isDragged;

    /// <summary>Anuncia el agarre del mando. Idempotente.</summary>
    public void NotifyDragBegan()
    {
        if (isDragged)
            return;

        isDragged = true;
        DragBegan?.Invoke();
    }

    /// <summary>Anuncia que se soltó el mando. Idempotente.</summary>
    public void NotifyDragEnded()
    {
        if (!isDragged)
            return;

        isDragged = false;
        DragEnded?.Invoke();
    }

    /// <summary>
    /// Configura el objeto como manivela: el arrastre hace girar <paramref name="wheel"/> sobre su eje Z
    /// local en lugar de desplazar el objeto. Llamar justo tras AddComponent (lo usa CrankBuilder).
    /// </summary>
    public void ConfigureCrankDrag(Transform wheel, float radius = 0.26f)
    {
        crankDrag = true;
        planarDrag = false;
        pivotDrag = false;
        worksWithoutPower = true;   // La manivela nunca se apaga (S4-02, GDD 16.8.1).
        crankPivot = wheel;
        crankRadius = radius > 0f ? radius : 0.26f;
        handleDirection = Vector2.up;
        minOffset = 0f;
        maxOffset = 0f;
        offset = 0f;
        initialOffset = 0f;
        isOffsetInitialized = true;
        anchorLocalPosition = transform.localPosition;
        startLocalPosition = anchorLocalPosition;
    }

    private void Awake()
    {
        dragAxis = dragAxis.sqrMagnitude > 0f ? dragAxis.normalized : Vector3.up;

        if (anchorLocalPosition == Vector3.zero && transform.localPosition != Vector3.zero)
        {
            anchorLocalPosition = transform.localPosition - dragAxis * initialOffset;
        }

        startLocalPosition = anchorLocalPosition;
        offset = initialOffset;
        isOffsetInitialized = true;

        if (pivotDrag)
        {
            transform.localPosition = anchorLocalPosition;
            UpdatePivotRotationFromPlanarOffset();
        }
        else
        {
            transform.localPosition = planarDrag
                ? anchorLocalPosition
                    + planarAxisX.normalized * initialPlanarOffset.x
                    + planarAxisY.normalized * initialPlanarOffset.y
                : anchorLocalPosition + dragAxis * offset;
            transform.localRotation = visualRotation;
        }

        renderers = GetComponentsInChildren<Renderer>();
        block = new MaterialPropertyBlock();

        // La emisión en URP Lit requiere la keyword activa; con color negro no cambia el aspecto.
        if (renderers != null)
        {
            foreach (Renderer r in renderers)
            {
                if (r == null || r.sharedMaterials == null) continue;
                foreach (Material m in r.sharedMaterials)
                {
                    if (m != null)
                        m.EnableKeyword("_EMISSION");
                }
            }
        }
    }

    private void LateUpdate()
    {
        if (pivotDrag)
        {
            transform.localPosition = anchorLocalPosition;
        }
        else
        {
            transform.localPosition = planarDrag
                ? anchorLocalPosition
                    + planarAxisX.normalized * initialPlanarOffset.x
                    + planarAxisY.normalized * initialPlanarOffset.y
                : anchorLocalPosition + DragAxis * offset;
        }
        transform.localRotation = visualRotation;
    }

    /// <summary>Establece el punto de anclaje base en espacio local del padre.</summary>
    public void SetAnchorLocalPosition(Vector3 anchor)
    {
        AnchorLocalPosition = anchor;
    }

    /// <summary>
    /// Calcula el desplazamiento en píxeles proyectando la intención del mouse en espacio 3D
    /// sobre el eje de mundo del riel físico, garantizando que empujar el mouse adelante (+Y)
    /// desplace la palanca hacia adelante en su ranura sin importar la orientación o posición de la consola.
    /// </summary>
    public static float CalculateDragPixels3D(Vector2 mouseDelta, Camera cam, Vector3 trackDirectionWorld)
    {
        if (cam == null || trackDirectionWorld.sqrMagnitude < 1e-6f)
            return 0f;

        Vector3 trackDir = trackDirectionWorld.normalized;
        Vector3 camRight = cam.transform.right;
        Vector3 camUp = cam.transform.up;
        Vector3 camFwd = cam.transform.forward;

        // El movimiento vertical del mouse (+Y) representa empuje hacia adelante en la cabina (camFwd + componente camUp).
        // El movimiento horizontal (+X) representa desplazamiento lateral (camRight).
        Vector3 mouseIntent = camRight * mouseDelta.x + (camUp * 0.5f + camFwd) * mouseDelta.y;

        return Vector3.Dot(mouseIntent, trackDir);
    }

    /// <summary>
    /// Proyecta el delta del mouse sobre la dirección normalizada de la guía en pantalla.
    /// </summary>
    /// <param name="mouseDelta">Delta de movimiento del cursor (píxeles).</param>
    /// <param name="screenDirNormalized">Dirección normalizada del riel en espacio de pantalla.</param>
    /// <returns>Desplazamiento en píxeles a lo largo del riel en pantalla.</returns>
    public static float CalculateDragPixels(Vector2 mouseDelta, Vector2 screenDirNormalized)
    {
        if (screenDirNormalized.sqrMagnitude < 1e-6f)
            return 0f;

        return Vector2.Dot(mouseDelta, screenDirNormalized.normalized);
    }

    /// <summary>
    /// Proyecta un segmento del riel en espacio de mundo a espacio de pantalla usando la cámara.
    /// </summary>
    /// <param name="cam">Cámara utilizada para la proyección.</param>
    /// <param name="trackOrigin">Punto de origen del riel en espacio de mundo.</param>
    /// <param name="trackDirection">Dirección del riel en espacio de mundo.</param>
    /// <param name="sampleDistance">Distancia en metros para muestrear el vector en pantalla.</param>
    /// <returns>Vector en píxeles de pantalla que representa el recorrido del riel.</returns>
    public static Vector2 ProjectWorldTrackToScreen(Camera cam, Vector3 trackOrigin, Vector3 trackDirection, float sampleDistance = 0.1f)
    {
        if (cam == null || trackDirection.sqrMagnitude < 1e-6f)
            return Vector2.zero;

        Vector3 p0 = trackOrigin;
        Vector3 p1 = trackOrigin + trackDirection.normalized * sampleDistance;

        Vector3 s0 = cam.WorldToScreenPoint(p0);
        Vector3 s1 = cam.WorldToScreenPoint(p1);

        return new Vector2(s1.x - s0.x, s1.y - s0.y);
    }

    /// <summary>
    /// Mueve el objeto a lo largo de su riel según la proyección de intención 3D del mouse.
    /// </summary>
    public void Drag(Vector2 mouseDelta, Camera cam)
    {
        if (cam == null)
            return;

        if (crankDrag)
        {
            DragCrank(mouseDelta, cam);
            return;
        }

        if (planarDrag)
        {
            DragPlanar(mouseDelta, cam);
            return;
        }

        Transform parent = transform.parent;
        Vector3 worldAxis = (parent != null ? parent.TransformDirection(DragAxis) : DragAxis).normalized;

        float pixels = CalculateDragPixels3D(mouseDelta, cam, worldAxis);

        offset = Mathf.Clamp(offset + pixels * dragSensitivity, minOffset, maxOffset);
        isOffsetInitialized = true;
        transform.localPosition = anchorLocalPosition + DragAxis * offset;
        transform.localRotation = visualRotation;
    }

    /// <summary>
    /// Signo del giro antihorario sobre el eje Z local del pivote. El grupo "Face" de la manivela está
    /// rotado 180° en Y, así que wheel.right es la derecha del jugador, wheel.up su arriba y wheel.forward
    /// la dirección en la que mira: esa base coincide con la de una cámara estándar y un giro Z positivo
    /// se ve antihorario en pantalla. Si en Play Mode saliera invertido, este es el único sitio a tocar.
    /// </summary>
    private const float CounterClockwiseSign = 1f;

    /// <summary>
    /// Grados que gira la rueda al mover el mouse, midiendo el ángulo que barre el asidero alrededor
    /// del centro (no el recorrido circular del cursor): el 100% del movimiento del ratón se transfiere
    /// al mecanismo (GDD 16.8.4). Positivo = antihorario visto por el jugador.
    /// Sin velocidad mínima ni máxima: solo cuenta cuánto trayecto se recorre (GDD 16.8.1).
    /// </summary>
    /// <param name="mouseDelta">Delta del ratón en píxeles.</param>
    /// <param name="cam">Cámara de la cabina, que define la intención del movimiento.</param>
    /// <param name="wheel">Pivote de la rueda; su eje Z local es el eje de giro.</param>
    /// <param name="handleDir">Dirección actual del asidero en el plano de la rueda (x = wheel.right, y = wheel.up).</param>
    /// <param name="radiusMeters">Radio del asidero en metros.</param>
    /// <param name="metersPerPixel">Metros que recorre el asidero por píxel de ratón.</param>
    public static float CalculateCrankDegrees(Vector2 mouseDelta, Camera cam, Transform wheel,
        Vector2 handleDir, float radiusMeters, float metersPerPixel)
    {
        if (cam == null || wheel == null || radiusMeters <= 1e-6f || handleDir.sqrMagnitude < 1e-6f)
            return 0f;

        // Misma intención de movimiento que el resto de los mandos de la cabina (ver CalculateDragPixels3D).
        Vector3 mouseIntent = cam.transform.right * mouseDelta.x
            + (cam.transform.up * 0.5f + cam.transform.forward) * mouseDelta.y;

        // Proyección al plano de la rueda, que es el plano de pantalla del jugador frente a la pared.
        Vector2 planar = new Vector2(
            Vector3.Dot(mouseIntent, wheel.right),
            Vector3.Dot(mouseIntent, wheel.up)) * metersPerPixel;

        Vector2 from = handleDir.normalized * radiusMeters;
        Vector2 to = from + planar;
        if (to.sqrMagnitude < 1e-10f)
            return 0f;

        // SignedAngle es positivo cuando el giro de "from" a "to" es antihorario en la base (right, up).
        return Vector2.SignedAngle(from, to);
    }

    /// <summary>
    /// Gira el pivote de la manivela siguiendo el ratón y publica los grados recorridos en
    /// <see cref="OnCrankRotated"/>. La posición del objeto no cambia: la manivela solo gira.
    /// </summary>
    private void DragCrank(Vector2 mouseDelta, Camera cam)
    {
        if (crankPivot == null)
            return;

        float degrees = CalculateCrankDegrees(mouseDelta, cam, crankPivot, handleDirection, crankRadius, dragSensitivity);
        if (Mathf.Approximately(degrees, 0f))
            return;

        // El asidero acompaña al ratón, así que la siguiente medida parte de su nueva posición angular.
        handleDirection = Rotate(handleDirection, degrees).normalized;
        crankPivot.localRotation *= Quaternion.Euler(0f, 0f, degrees * CounterClockwiseSign);

        OnCrankRotated?.Invoke(degrees);
    }

    /// <summary>Rota un vector del plano de la rueda los grados indicados en sentido antihorario.</summary>
    private static Vector2 Rotate(Vector2 v, float degrees)
    {
        float rad = degrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(rad);
        float sin = Mathf.Sin(rad);
        return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
    }

    private void DragPlanar(Vector2 mouseDelta, Camera cam)
    {
        Transform parent = transform.parent;
        Vector3 axisXWorld = (parent != null ? parent.TransformDirection(planarAxisX) : planarAxisX).normalized;
        Vector3 axisYWorld = (parent != null ? parent.TransformDirection(planarAxisY) : planarAxisY).normalized;
        Vector3 mouseIntent = cam.transform.right * mouseDelta.x
            + (cam.transform.up * 0.5f + cam.transform.forward) * mouseDelta.y;

        Vector2 delta = new Vector2(
            Vector3.Dot(mouseIntent, axisXWorld),
            Vector3.Dot(mouseIntent, axisYWorld));
        initialPlanarOffset = new Vector2(
            Mathf.Clamp(initialPlanarOffset.x + delta.x * dragSensitivity, planarMin.x, planarMax.x),
            Mathf.Clamp(initialPlanarOffset.y + delta.y * dragSensitivity, planarMin.y, planarMax.y));

        if (pivotDrag)
        {
            transform.localPosition = anchorLocalPosition;
            UpdatePivotRotationFromPlanarOffset();
        }
        else
        {
            transform.localPosition = anchorLocalPosition
                + planarAxisX.normalized * initialPlanarOffset.x
                + planarAxisY.normalized * initialPlanarOffset.y;
            transform.localRotation = visualRotation;
        }
    }

    public void ConfigurePlanarDrag(
        Vector3 axisX,
        Vector3 axisY,
        Vector2 min,
        Vector2 max,
        Vector2 startOffset = default)
    {
        planarDrag = true;
        pivotDrag = false;
        planarAxisX = axisX.sqrMagnitude > 0f ? axisX.normalized : Vector3.right;
        planarAxisY = axisY.sqrMagnitude > 0f ? axisY.normalized : Vector3.forward;
        planarMin = min;
        planarMax = max;
        initialPlanarOffset = startOffset;
        offset = 0f;
        anchorLocalPosition = transform.localPosition
            - planarAxisX * initialPlanarOffset.x
            - planarAxisY * initialPlanarOffset.y;
        transform.localPosition = anchorLocalPosition
            + planarAxisX * initialPlanarOffset.x
            + planarAxisY * initialPlanarOffset.y;
        transform.localRotation = visualRotation;
    }

    /// <summary>
    /// Configura el arrastre en modo palanca fija sobre su eje esférico (pivote angular).
    /// En este modo, transform.localPosition se mantiene fijado en anchorLocalPosition y el arrastre
    /// inclina angularmente la palanca en pitch (X) y roll (Z) sin desplazarla físicamente.
    /// </summary>
    public void ConfigurePivotDrag(
        Vector3 axisX,
        Vector3 axisY,
        Vector2 min,
        Vector2 max,
        Vector2 startOffset = default,
        float limitAngle = 22f)
    {
        planarDrag = true;
        pivotDrag = true;
        planarAxisX = axisX.sqrMagnitude > 0f ? axisX.normalized : Vector3.right;
        planarAxisY = axisY.sqrMagnitude > 0f ? axisY.normalized : Vector3.forward;
        planarMin = min;
        planarMax = max;
        initialPlanarOffset = startOffset;
        maxTiltAngle = limitAngle;
        offset = 0f;
        if (transform.localPosition != Vector3.zero)
        {
            anchorLocalPosition = transform.localPosition;
        }
        startLocalPosition = anchorLocalPosition;
        transform.localPosition = anchorLocalPosition;
        UpdatePivotRotationFromPlanarOffset();
    }

    /// <summary>
    /// Mapea la desviación planar actual (u, v) a rotación angular local en torno al pivote esférico,
    /// limitando la inclinación a ±maxTiltAngle y sincronizando visualRotation.
    /// </summary>
    public void UpdatePivotRotationFromPlanarOffset()
    {
        const float degreesPerMeter = 20f / 0.08f; // 250 grados/metro
        float pitch = Mathf.Clamp(initialPlanarOffset.y * degreesPerMeter, -maxTiltAngle, maxTiltAngle);
        float roll = Mathf.Clamp(-initialPlanarOffset.x * degreesPerMeter, -maxTiltAngle, maxTiltAngle);
        visualRotation = Quaternion.Euler(pitch, 0f, roll);
        if (transform != null)
        {
            transform.localRotation = visualRotation;
        }
    }

    /// <summary>Configura el drag por código (objetos creados en runtime). Llamar justo tras AddComponent.</summary>
    public void ConfigureDrag(Vector3 axis, float min, float max, float startOffset = 0f)
    {
        planarDrag = false;
        pivotDrag = false;
        dragAxis = axis.sqrMagnitude > 0f ? axis.normalized : Vector3.up;
        minOffset = min;
        maxOffset = max;
        initialOffset = startOffset;
        offset = startOffset;
        isOffsetInitialized = true;
        anchorLocalPosition = transform.localPosition - dragAxis * startOffset;
        startLocalPosition = anchorLocalPosition;
        transform.localPosition = anchorLocalPosition + DragAxis * offset;
        transform.localRotation = visualRotation;
    }

    /// <summary>Configura el color del contorno de resaltado.</summary>
    public void SetHighlightColor(Color color)
    {
        highlightColor = color;
        OutlineHighlighter outline = Outline;
        if (outline != null)
            outline.SetOutlineColor(color);
    }

    /// <summary>Establece y sincroniza el offset y posición local (usado por LeverSnapper).</summary>
    public void SetOffset(float newOffset)
    {
        planarDrag = false;
        pivotDrag = false;
        offset = Mathf.Clamp(newOffset, minOffset, maxOffset);
        isOffsetInitialized = true;
        transform.localPosition = anchorLocalPosition + DragAxis * offset;
        transform.localRotation = visualRotation;
    }

    public void SetPlanarOffset(Vector2 newOffset)
    {
        planarDrag = true;
        initialPlanarOffset = new Vector2(
            Mathf.Clamp(newOffset.x, planarMin.x, planarMax.x),
            Mathf.Clamp(newOffset.y, planarMin.y, planarMax.y));
        if (pivotDrag)
        {
            transform.localPosition = anchorLocalPosition;
            UpdatePivotRotationFromPlanarOffset();
        }
        else
        {
            transform.localPosition = anchorLocalPosition
                + planarAxisX.normalized * initialPlanarOffset.x
                + planarAxisY.normalized * initialPlanarOffset.y;
            transform.localRotation = visualRotation;
        }
    }

    /// <summary>Configura las muescas por código si el objeto tiene LeverSnapper.</summary>
    public void ConfigureNotches(float[] notches)
    {
        if (TryGetComponent<LeverSnapper>(out var snapper))
        {
            snapper.ConfigureNotches(notches);
        }
    }

    public void SetHighlighted(bool highlighted)
    {
        OutlineHighlighter outline = Outline;
        if (outline != null)
        {
            outline.SetOutline(highlighted);
        }
    }

    /// <summary>Contorno cell-shading del interactuable. Se crea automáticamente si se deja vacío.</summary>
    public OutlineHighlighter Outline
    {
        get
        {
            if (outlineHighlighter == null)
            {
                outlineHighlighter = GetComponent<OutlineHighlighter>();
                if (outlineHighlighter == null)
                {
                    outlineHighlighter = gameObject.AddComponent<OutlineHighlighter>();
                }
            }
            return outlineHighlighter;
        }
    }
}
