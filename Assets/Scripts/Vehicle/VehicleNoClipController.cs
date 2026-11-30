using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Modo no-clip del vehículo (S2-02 / debug de vuelo). Con <b>Ctrl + Shift + N</b> el jugador
/// alterna un modo de vuelo libre: el <see cref="Rigidbody"/> pasa a cinemático, se desactivan
/// todos los colisionadores del vehículo (atraviesa el escenario), se ocultan las paredes y
/// pantallas de la cabina, y se pausa el consumo de energía y oxígeno. El vehículo se mantiene
/// erguido (solo yaw); el pitch lo aplica la cámara localmente.
///
/// Al salir se restaura el snapshot (cinemático, gravedad, restricciones, colisionadores), se
/// depenetra si el vehículo quedó dentro de la geometría y se reactivan movimiento, cámara,
/// guardia de terreno y consumos. Las velocidades se anulan para que la física no salte.
///
/// Todo el estado es de ejecución, no dato de autoría: no se serializa, igual que
/// <see cref="VehicleMovementController.PropulsionEnabled"/> o <see cref="CabinCameraLook.ManualActionsOnly"/>.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public class VehicleNoClipController : MonoBehaviour
{
    [Header("Configuración de vuelo")]
    [Tooltip("Velocidad base de vuelo (m/s).")]
    [SerializeField, Min(0f)] private float flySpeed = 30f;

    [Tooltip("Multiplicador de velocidad al mantener Shift.")]
    [SerializeField, Min(1f)] private float boostMultiplier = 2.5f;

    [Tooltip("Sensibilidad del ratón (grados por píxel).")]
    [SerializeField, Min(0f)] private float mouseSensitivity = 2f;

    [Tooltip("Altura máxima (m) que se eleva el vehículo al salir para desincrustarse de la geometría.")]
    [SerializeField, Min(0f)] private float maxDepenetrationRise = 20f;

    [Tooltip("Paso (m) de la búsqueda de desincrustación hacia arriba.")]
    [SerializeField, Min(0.01f)] private float depenetrationStep = 0.5f;

    [Header("Referencias (vacías = se resuelven solas)")]
    [Tooltip("Rigidbody del vehículo.")]
    [SerializeField] private Rigidbody body;

    [Tooltip("Colisionador del chasis (se desactiva durante el vuelo).")]
    [SerializeField] private BoxCollider boxCollider;

    [Tooltip("Movimiento del vehículo: se le suprime el paso motriz.")]
    [SerializeField] private VehicleMovementController movement;

    [Tooltip("Cámara de cabina: se suspende su navegación y se controla el pitch.")]
    [SerializeField] private CabinCameraLook cameraLook;

    [Tooltip("Guardia de terreno: se suspende para no destruir el vehículo sobre un barranco.")]
    [SerializeField] private VehicleTerrainGuard terrainGuard;

    [Tooltip("Tanque de energía: se pausa su consumo.")]
    [SerializeField] private VehicleEnergyController energy;

    [Tooltip("Tanque de oxígeno: se pausa su drenaje.")]
    [SerializeField] private VehicleOxygenController oxygen;

    [Tooltip("Lista opcional de renderers de pared a ocultar. Si se deja vacía, se autodetectan.")]
    [SerializeField] private Renderer[] wallRenderers;

    private bool isActive;
    private float yaw;
    private float cameraPitch;
    private float cameraBaseYaw;

    private readonly List<Collider> colliders = new List<Collider>();
    private readonly List<bool> colliderWasEnabled = new List<bool>();
    private readonly List<Renderer> hiddenRenderers = new List<Renderer>();
    private readonly List<bool> rendererWasEnabled = new List<bool>();

    // Snapshot del estado físico previo al vuelo.
    private bool snapKinematic;
    private bool snapUseGravity;
    private bool snapColliderEnabled;
    private RigidbodyConstraints snapConstraints;
    private Vector3 lastSafePosition;
    private Quaternion lastSafeRotation;

    /// <summary>True mientras el modo no-clip está activo.</summary>
    public bool IsActive => isActive;

    private void Awake()
    {
        ResolveDependencies();
    }

    public void ResolveDependencies()
    {
        if (body == null) body = GetComponent<Rigidbody>();
        if (boxCollider == null) boxCollider = GetComponent<BoxCollider>();
        if (movement == null) movement = GetComponent<VehicleMovementController>();
        if (terrainGuard == null) terrainGuard = GetComponent<VehicleTerrainGuard>();
        if (energy == null) energy = GetComponent<VehicleEnergyController>();
        if (oxygen == null) oxygen = GetComponent<VehicleOxygenController>();
        if (cameraLook == null) cameraLook = GetComponentInChildren<CabinCameraLook>(true);
    }

    private void Update()
    {
        HandleToggleInput();

        if (!isActive)
            return;

        HandleMouseLook();
    }

    private void FixedUpdate()
    {
        if (!isActive || body == null)
            return;

        // El vehículo se mantiene erguido: solo yaw. El pitch vive en la cámara.
        body.MoveRotation(Quaternion.Euler(0f, yaw, 0f));

        Vector3 input = ReadMoveInput();
        Vector3 forward = cameraLook != null ? cameraLook.transform.forward : transform.forward;
        Vector3 right = cameraLook != null ? cameraLook.transform.right : transform.right;
        Vector3 direction = forward * input.z + right * input.x + Vector3.up * input.y;
        if (direction.sqrMagnitude > 1f)
            direction.Normalize();

        float speed = flySpeed;
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed))
            speed *= boostMultiplier;

        body.MovePosition(body.position + direction * speed * Time.fixedDeltaTime);
    }

    private static Vector3 ReadMoveInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return Vector3.zero;

        Vector3 input = Vector3.zero;
        if (keyboard.wKey.isPressed) input.z += 1f;
        if (keyboard.sKey.isPressed) input.z -= 1f;
        if (keyboard.dKey.isPressed) input.x += 1f;
        if (keyboard.aKey.isPressed) input.x -= 1f;
        if (keyboard.spaceKey.isPressed) input.y += 1f;
        if (keyboard.cKey.isPressed) input.y -= 1f;
        return input;
    }

    private void HandleToggleInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        bool ctrl = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
        bool shift = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
        if (ctrl && shift && keyboard.nKey.wasPressedThisFrame)
        {
            ToggleNoClip();
        }
    }

    private void HandleMouseLook()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null)
            return;

        Vector2 delta = mouse.delta.ReadValue();
        yaw += delta.x * mouseSensitivity;
        cameraPitch = Mathf.Clamp(cameraPitch - delta.y * mouseSensitivity, -89f, 89f);
        ApplyCameraPitch();
    }

    private void ApplyCameraPitch()
    {
        if (cameraLook != null)
            cameraLook.transform.localRotation = Quaternion.Euler(cameraPitch, cameraBaseYaw, 0f);
    }

    /// <summary>Alterna el modo no-clip.</summary>
    public void ToggleNoClip()
    {
        if (isActive)
            ExitNoClip();
        else
            EnterNoClip();
    }

    /// <summary>Entra en modo no-clip: congela la física, atraviesa geometría y oculta la cabina.</summary>
    public void EnterNoClip()
    {
        if (isActive)
            return;

        ResolveDependencies();
        if (body == null)
            return;

        isActive = true;

        // 1. Snapshot del estado previo.
        snapKinematic = body.isKinematic;
        snapUseGravity = body.useGravity;
        snapConstraints = body.constraints;
        snapColliderEnabled = boxCollider != null && boxCollider.enabled;
        lastSafePosition = transform.position;
        lastSafeRotation = transform.rotation;

        // 2. Congelar la física y anular velocidades.
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.isKinematic = true;
        body.useGravity = false;

        // 3. Desactivar todos los colisionadores del vehículo (incluidos los de las pantallas).
        colliders.Clear();
        colliderWasEnabled.Clear();
        foreach (Collider collider in GetComponentsInChildren<Collider>(true))
        {
            colliders.Add(collider);
            colliderWasEnabled.Add(collider.enabled);
            collider.enabled = false;
        }

        // 4. Ocultar paredes y pantallas de la cabina.
        CollectAndHideCabin();

        // 5. Suspender los sistemas que pelearían por el vehículo.
        if (movement != null) movement.ExternalControlActive = true;
        if (cameraLook != null) cameraLook.NoClipActive = true;
        if (terrainGuard != null) terrainGuard.Suspended = true;
        if (energy != null) energy.ConsumptionPaused = true;
        if (oxygen != null) oxygen.ConsumptionPaused = true;

        // 6. Inicializar la orientación de vuelo (yaw del vehículo, pitch y base de la cámara).
        yaw = transform.eulerAngles.y;
        cameraBaseYaw = cameraLook != null ? cameraLook.transform.localEulerAngles.y : 0f;
        cameraPitch = cameraLook != null ? cameraLook.transform.localEulerAngles.x : 0f;
        if (cameraPitch > 180f) cameraPitch -= 360f;
        ApplyCameraPitch();
    }

    /// <summary>Sale del modo no-clip: restaura la física, desincrusta y reactiva los sistemas.</summary>
    public void ExitNoClip()
    {
        if (!isActive)
            return;

        isActive = false;

        // 1. Desincrustar antes de reactivar colisionadores (todos siguen desactivados).
        Depenetrate();

        // 2. Restaurar colisionadores.
        for (int i = 0; i < colliders.Count; i++)
        {
            if (colliders[i] != null)
                colliders[i].enabled = colliderWasEnabled[i];
        }
        colliders.Clear();
        colliderWasEnabled.Clear();

        // 3. Mostrar paredes y pantallas.
        for (int i = 0; i < hiddenRenderers.Count; i++)
        {
            if (hiddenRenderers[i] != null)
                hiddenRenderers[i].enabled = rendererWasEnabled[i];
        }
        hiddenRenderers.Clear();
        rendererWasEnabled.Clear();

        // 4. Restaurar el Rigidbody y anular velocidades residuales.
        body.isKinematic = snapKinematic;
        body.useGravity = snapUseGravity;
        body.constraints = snapConstraints;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        if (boxCollider != null)
            boxCollider.enabled = snapColliderEnabled;

        // 5. Reactivar sistemas.
        if (movement != null) movement.ExternalControlActive = false;
        if (cameraLook != null)
        {
            cameraLook.NoClipActive = false;
            cameraLook.ResetToWallPose();
        }
        if (terrainGuard != null) terrainGuard.Suspended = false;
        if (energy != null) energy.ConsumptionPaused = false;
        if (oxygen != null) oxygen.ConsumptionPaused = false;
    }

    private void Depenetrate()
    {
        if (boxCollider == null)
            return;

        // En EditMode (y tras mover el Transform a mano) el motor físico aún no ha sincronizado
        // los Transforms: sin esto, CheckBox consultaría la geometría en su pose anterior.
        Physics.SyncTransforms();

        Vector3 position = transform.position;
        Quaternion rotation = transform.rotation;
        Vector3 size = Vector3.Scale(boxCollider.size, transform.lossyScale);
        Vector3 halfExtents = size * 0.5f;
        Vector3 centerOffset = transform.TransformVector(boxCollider.center);

        if (!Physics.CheckBox(position + centerOffset, halfExtents, rotation, ~0, QueryTriggerInteraction.Ignore))
            return;

        bool freed = false;
        for (float rise = depenetrationStep; rise <= maxDepenetrationRise; rise += depenetrationStep)
        {
            Vector3 candidate = position + Vector3.up * rise;
            if (!Physics.CheckBox(candidate + centerOffset, halfExtents, rotation, ~0, QueryTriggerInteraction.Ignore))
            {
                position = candidate;
                freed = true;
                break;
            }
        }

        if (!freed)
        {
            position = lastSafePosition;
            rotation = lastSafeRotation;
        }

        transform.SetPositionAndRotation(position, rotation);
        body.position = position;
        body.rotation = rotation;
    }

    private void CollectAndHideCabin()
    {
        hiddenRenderers.Clear();
        rendererWasEnabled.Clear();

        Transform root = cameraLook != null && cameraLook.transform.parent != null
            ? cameraLook.transform.parent
            : transform;

        // La búsqueda de estructura se limita a la cabina: un renderer de pared/piso/techo ajeno a
        // CabinInterior (aunque cuelgue del asiento o del vehículo) no debe ocultarse.
        Transform boundary = CabinInteriorInfo.Find(root);
        if (boundary == null)
        {
            boundary = root;
        }

        var collected = new HashSet<Renderer>();
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            if (IsWallOrScreen(renderer, boundary))
                collected.Add(renderer);
        }

        if (wallRenderers != null)
        {
            foreach (Renderer renderer in wallRenderers)
            {
                if (renderer != null)
                    collected.Add(renderer);
            }
        }

        foreach (Renderer renderer in collected)
        {
            hiddenRenderers.Add(renderer);
            rendererWasEnabled.Add(renderer.enabled);
            renderer.enabled = false;
        }
    }

    /// <summary>
    /// True si el renderer pertenece a la estructura de la cabina (pared, piso, techo o pantalla) y debe
    /// ocultarse en no-clip. Solo cuenta lo que cuelga de <paramref name="boundary"/> (la raíz
    /// <c>CabinInterior</c>, o el vehículo si no hay cabina): un objeto <c>Wall</c>/<c>Pared</c>/
    /// <c>Floor</c>/<c>Piso</c>/<c>Techo</c>/<c>Ceiling</c> fuera de la cabina no se toca.
    /// </summary>
    private static bool IsWallOrScreen(Renderer renderer, Transform boundary)
    {
        if (boundary != null && !renderer.transform.IsChildOf(boundary))
        {
            return false;
        }

        if (renderer.GetComponentInParent<SensorScreen>() != null)
            return true;

        // Los renderers de la cabina cuelgan de grupos (Pared_*, Piso_Cabina, Techo_Cabina) y el
        // GameObject del renderer se llama "Mesh": hay que mirar también los ancestros, pero sin pasar
        // de la raíz de la cabina.
        for (Transform candidate = renderer.transform; candidate != null; candidate = candidate.parent)
        {
            string name = candidate.name;
            if (name.Contains("Wall")
                || name.Contains("Pared")
                || name.Contains("Ceiling")
                || name.Contains("Techo")
                || name.Contains("Floor")
                || name.Contains("Piso"))
            {
                return true;
            }

            if (candidate == boundary)
            {
                break;
            }
        }

        return false;
    }
}