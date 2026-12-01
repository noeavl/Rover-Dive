using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Hace cumplir las reglas del terreno sobre el vehículo (S4-05).
/// <list type="bullet">
/// <item><b>Terreno firme:</b> sostiene; los desniveles por debajo del umbral se recorren sin incidentes.</item>
/// <item><b>Barranco:</b> cuando el centro del vehículo (el mismo origen desde el que miden los sensores)
/// queda sobre suelo que <see cref="TerrainGround"/> clasifica como barranco, el vehículo queda destruido de
/// inmediato: sacudida, estruendo y fin del control. La partida no continúa; a dónde vuelve el jugador lo
/// decide el flujo de niveles (S4-08) escuchando <see cref="Destroyed"/>. Desde S5-04 la caída no es la
/// única causa: la Reacción 5 del monstruo lo aplasta con <see cref="Destroy"/>, y la causa viaja en
/// <see cref="LastCause"/>.</item>
/// <item><b>Roca obstructora:</b> el choque físico detiene al vehículo y suena el Impacto, sin destruirlo ni
/// sumar Atracción o Reacción.</item>
/// </list>
/// El filo usa el mismo definidor y el mismo umbral que la línea de terreno firme de los sensores, así que
/// antes de la línea dibujada hay suelo y al cruzarla hay caída.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public class VehicleTerrainGuard : MonoBehaviour
{
    [Tooltip("Capas que cuentan como suelo (las mismas que usan los escáneres de los sensores).")]
    [SerializeField] private LayerMask groundLayers = ~0;

    [Tooltip("Tiempo mínimo (s) entre dos sonidos de Impacto contra rocas, para no repetirlo mientras se empuja.")]
    [SerializeField, Min(0f)] private float impactCooldown = 0.5f;

    [Header("Feedback de destrucción")]
    [Tooltip("Duración (s) de la sacudida de cámara al caer por un barranco.")]
    [SerializeField, Min(0f)] private float shakeDuration = 0.8f;

    [Tooltip("Amplitud (m) de la sacudida de cámara al caer por un barranco.")]
    [SerializeField, Min(0f)] private float shakeMagnitude = 0.15f;

    [Tooltip("Duración (s) del desvanecimiento del ambiente y el motor tras la destrucción.")]
    [SerializeField, Min(0f)] private float audioFadeOut = 2.5f;

    private Rigidbody body;
    private VehicleMovementController movement;
    private float lastImpactTime = float.NegativeInfinity;

    /// <summary>True desde que el vehículo queda destruido. Ya no responde a los mandos.</summary>
    public bool IsDestroyed { get; private set; }

    /// <summary>
    /// Por qué quedó destruido (S5-04). Solo tiene sentido con <see cref="IsDestroyed"/> en true; antes
    /// vale <see cref="VehicleDestructionCause.Caida"/>, que era la única causa posible hasta S5-04.
    /// </summary>
    public VehicleDestructionCause LastCause { get; private set; } = VehicleDestructionCause.Caida;

    // Estado de ejecución, no dato de autoría: lo gobierna VehicleNoClipController y nunca se
    // serializa. Mientras está activo, la guardia no clasifica el suelo ni reacciona a choques
    // (modo no-clip: el vehículo vuela por encima de barrancos sin destruirse).
    private bool suspended;

    /// <summary>True mientras la guardia de terreno está suspendida (modo no-clip).</summary>
    public bool Suspended
    {
        get => suspended;
        set => suspended = value;
    }

    /// <summary>
    /// Se invoca una sola vez cuando el vehículo queda destruido, sea cual sea la causa (S4-08 decide a
    /// dónde vuelve el jugador; el porqué está en <see cref="LastCause"/>).
    /// </summary>
    public event Action<VehicleTerrainGuard> Destroyed;

    /// <summary>Se invoca cuando el vehículo choca con una roca obstructora (tras el enfriamiento del Impacto).</summary>
    public event Action<Collider> ObstacleHit;

    /// <summary>Capas que cuentan como suelo.</summary>
    public LayerMask GroundLayers
    {
        get => groundLayers;
        set => groundLayers = value;
    }

    private void Awake()
    {
        body = GetComponent<Rigidbody>();

        // El paso motriz avisa aquí cuando el borde del terreno firme detuvo al vehículo (cierre S6).
        movement = GetComponent<VehicleMovementController>();
    }

    private void FixedUpdate()
    {
        // La caída por barranco todavía no se resuelve aquí (llega en la Tarea 2): por ahora la guardia
        // solo avisa cuando el paso motriz chocó con el borde del terreno firme.
        if (suspended) return;
        if (movement != null && movement.BlockedByLimitThisStep) NotifyLimitCue();
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (suspended) return;
        HandleCollision(collision.collider);
    }

    /// <summary>Clasificación del suelo bajo el centro del vehículo.</summary>
    public TerrainKind GroundUnderVehicle()
    {
        return TerrainGround.Classify(transform, 0f, 0f, groundLayers);
    }

    /// <summary>
    /// Comprueba el suelo bajo el vehículo y lo destruye si está sobre un barranco.
    /// Devuelve true si el vehículo está destruido.
    /// </summary>
    public bool EvaluateTerrain()
    {
        if (!IsDestroyed && GroundUnderVehicle() == TerrainKind.Cliff)
        {
            DestroyByFall();
        }

        return IsDestroyed;
    }

    /// <summary>
    /// Reacciona al choque con <paramref name="other"/>: si es una roca obstructora suena el Impacto.
    /// La detención la resuelve la física (la roca es estática). Devuelve true si fue una roca.
    /// </summary>
    public bool HandleCollision(Collider other)
    {
        if (IsDestroyed || !TerrainObstacle.IsObstacle(other))
        {
            return false;
        }

        float now = Time.time;
        if (now - lastImpactTime < impactCooldown)
        {
            return true;
        }

        lastImpactTime = now;
        if (CabinAudioController.Instance != null)
        {
            CabinAudioController.Instance.PlayImpact();
        }

        ObstacleHit?.Invoke(other);
        return true;
    }

    /// <summary>
    /// Aviso de tope (cierre S6): el borde del terreno firme detuvo al vehículo. Reutiliza el Impacto —el
    /// único sonido de golpe del proyecto— y su mismo enfriamiento, para no repetirlo mientras el vehículo
    /// empuja contra el filo. Se separa de <see cref="HandleCollision"/> porque el tope no es un choque
    /// físico fino: lo decide <see cref="TerrainLimit"/> sobre el paso motriz.
    /// </summary>
    private void NotifyLimitCue()
    {
        float now = Time.time;
        if (now - lastImpactTime < impactCooldown)
        {
            return;
        }

        lastImpactTime = now;
        if (CabinAudioController.Instance != null)
        {
            CabinAudioController.Instance.PlayImpact();
        }
    }

    /// <summary>Destruye el vehículo por caída (S4-05): atajo de <see cref="Destroy"/>.</summary>
    public void DestroyByFall()
    {
        Destroy(VehicleDestructionCause.Caida);
    }

    /// <summary>
    /// Destruye el vehículo por <paramref name="cause"/>: fin del intento con feedback perceptible (fin
    /// del control, estruendo y sacudida de cámara). Es idempotente y la primera causa que llega es la
    /// que queda: el intento ya terminó con ella.
    /// </summary>
    public void Destroy(VehicleDestructionCause cause)
    {
        if (IsDestroyed)
        {
            return;
        }

        IsDestroyed = true;
        LastCause = cause;
        EndControl();
        PlayDestructionFeedback();
        Destroyed?.Invoke(this);
    }

    private void EndControl()
    {
        if (movement == null)
        {
            movement = GetComponent<VehicleMovementController>();
        }

        if (movement != null)
        {
            movement.CurrentMarcha = Marcha.N;
            movement.CurrentDirection = DireccionPalanca.Ninguna;
            movement.enabled = false;
        }

        if (body == null)
        {
            body = GetComponent<Rigidbody>();
        }

        if (body != null && !body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
        }

        CabinCameraLook look = GetComponentInChildren<CabinCameraLook>(true);
        if (look != null)
        {
            look.enabled = false;
        }
    }

    private void PlayDestructionFeedback()
    {
        CabinAudioController audioController = CabinAudioController.Instance;
        if (audioController != null)
        {
            audioController.SetMarcha(Marcha.N);
            audioController.StopAlarm();
            audioController.PlayCrash();
            audioController.FadeOutLevel(audioFadeOut);
        }

        if (!Application.isPlaying || shakeDuration <= 0f || shakeMagnitude <= 0f)
        {
            return;
        }

        CabinCameraLook look = GetComponentInChildren<CabinCameraLook>(true);
        Transform cameraTransform = look != null ? look.transform : (Camera.main != null ? Camera.main.transform : null);
        if (cameraTransform != null && cameraTransform.IsChildOf(transform))
        {
            StartCoroutine(Shake(cameraTransform));
        }
    }

    private IEnumerator Shake(Transform target)
    {
        Vector3 rest = target.localPosition;
        float elapsed = 0f;
        while (elapsed < shakeDuration && target != null)
        {
            float strength = shakeMagnitude * (1f - elapsed / shakeDuration);
            target.localPosition = rest + UnityEngine.Random.insideUnitSphere * strength;
            elapsed += Time.deltaTime;
            yield return null;
        }

        if (target != null)
        {
            target.localPosition = rest;
        }
    }
}
