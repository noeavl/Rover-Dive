using UnityEngine;

/// <summary>
/// Foco colgante de la cabina con física real (S2-04). Se coloca en el punto de anclaje del techo,
/// hijo de Rover_Vehicle. Al iniciar separa el cuerpo del foco a la raíz de la escena, le añade un
/// Rigidbody y lo cuelga del Rigidbody del vehículo con un ConfigurableJoint: la inercia del vehículo
/// al acelerar, frenar o chocar lo balancea.
/// <para>
/// El joint no basta como tope: un límite angular blando se penetra en un golpe fuerte y la combinación de
/// varios ejes puede abrir más el ángulo que el propio límite. La garantía es <see cref="EnforceSwingCone"/>,
/// que en cada paso de física devuelve la bombilla al borde del cono de balanceo y le quita la velocidad
/// hacia afuera. El foco sigue sin empujar el chasis: la garantía no es la colisión, sino esa comprobación.
/// </para>
/// </summary>
public class HangingLamp : MonoBehaviour
{
    [Header("Referencias")]
    [Tooltip("Rigidbody del vehículo del que cuelga el foco. Si está vacío se busca en los padres.")]
    [SerializeField] private Rigidbody vehicleBody;

    [Tooltip("Cuerpo del foco (cable + bombilla). Su pivote debe coincidir con el anclaje del techo.")]
    [SerializeField] private Transform lampBody;

    [Header("Física")]
    [Tooltip("Largo del cable hasta el centro de la bombilla (m).")]
    [Min(0.05f)] [SerializeField] private float rodLength = 0.5f;

    [Tooltip("Masa del foco (kg).")]
    [Min(0.01f)] [SerializeField] private float mass = 2f;

    [Tooltip("Ángulo máximo de balanceo respecto a la vertical (grados). Menor a 90 para no cruzar el techo.")]
    [Range(5f, 80f)] [SerializeField] private float swingLimit = 25f;

    [Tooltip("Amortiguación angular: cuánto tarda el foco en volver a su centro.")]
    [Min(0f)] [SerializeField] private float angularDamping = 0.9f;

    [Header("Inclinación al desplazarse")]
    [Tooltip("Inclinación (grados) que mantiene el foco mientras el vehículo avanza, retrocede o gira, en sentido contrario al movimiento.")]
    [Range(0f, 45f)] [SerializeField] private float driveLean = 8f;

    [Tooltip("Velocidad (m/s) a la que la inclinación llega al máximo.")]
    [Min(0.1f)] [SerializeField] private float leanSpeedRef = 10f;

    [Tooltip("Velocidad angular (grados/s) a la que la inclinación por giro llega al máximo.")]
    [Min(1f)] [SerializeField] private float leanYawRef = 45f;

    [Tooltip("Amortiguación mientras se sostiene inclinado; menor = más suelto y flojo.")]
    [Min(0f)] [SerializeField] private float holdDamping = 4f;

    [Tooltip("Temblor del foco por la vibración del vehículo en marcha (0 = ninguno).")]
    [Min(0f)] [SerializeField] private float tremor = 0.4f;

    [Tooltip("Velocidad (m/s) bajo la cual el vehículo cuenta como detenido y el foco se suelta a oscilar libremente.")]
    [Min(0.01f)] [SerializeField] private float stoppedSpeed = 0.2f;

    [Header("Pendientes")]
    [Tooltip("Cuánto sigue el foco la inclinación del terreno (1 = igual que el terreno). Bajando se va hacia adelante, subiendo hacia atrás.")]
    [Range(0f, 1.5f)] [SerializeField] private float slopeFollow = 1f;

    [Tooltip("Inclinación máxima (grados) que el foco toma por el terreno.")]
    [Range(0f, 40f)] [SerializeField] private float maxSlopeLean = 20f;

    [Tooltip("Distancia (m) hacia abajo para buscar el terreno bajo el vehículo.")]
    [Min(0.5f)] [SerializeField] private float groundProbeDistance = 6f;

    [Header("Choques")]
    [Tooltip("Cambio brusco de velocidad (m/s en un paso físico) a partir del cual cuenta como choque.")]
    [Min(0.1f)] [SerializeField] private float impactDeltaV = 2.5f;

    [Tooltip("Fracción del cambio de velocidad del choque que se transmite como sacudida al foco.")]
    [Range(0f, 1f)] [SerializeField] private float impactKick = 0.35f;

    private static readonly RaycastHit[] GroundHits = new RaycastHit[8];

    private Rigidbody lampRb;
    private float holdWeight;
    private Vector3 previousVelocity;
    private float impactGrace;
    private float clock;
    private Vector2 slopeTilt;
    private ConfigurableJoint joint;
    private Rigidbody mount;

    public Rigidbody LampRigidbody => lampRb;
    public ConfigurableJoint Joint => joint;
    public Transform LampBody => lampBody;
    public float SwingLimit => swingLimit;
    public float RodLength => rodLength;
    public Rigidbody VehicleBody => vehicleBody;

    /// <summary>
    /// Ángulo de balanceo actual del foco respecto a la vertical de la cabina (grados), leído de la geometría
    /// del péndulo: la dirección del anclaje al centro de masas. Es solo lectura —no aplica fuerzas ni cambia
    /// el movimiento (Regla 4)— y sirve para que el sonido de la cadena siga el mece real.
    /// </summary>
    public float SwingAngle { get; private set; }

    /// <summary>Configura el foco por código (usado al construir la cabina de pruebas).</summary>
    public void Configure(Rigidbody vehicle, Transform body, float length, float limitDegrees)
    {
        vehicleBody = vehicle;
        lampBody = body;
        rodLength = length;
        swingLimit = limitDegrees;
        Setup();
    }

    private void Awake()
    {
        Setup();
    }

    private void Setup()
    {
        if (joint != null)
            return;
        if (vehicleBody == null)
            vehicleBody = GetComponentInParent<Rigidbody>();
        if (vehicleBody == null || lampBody == null)
            return;

        // Un Rigidbody hijo de otro que se mueve por física se desplaza dos veces: se separa a la raíz.
        lampBody.SetParent(null, true);

        lampRb = lampBody.GetComponent<Rigidbody>();
        if (lampRb == null)
            lampRb = lampBody.gameObject.AddComponent<Rigidbody>();

        lampRb.mass = mass;
        lampRb.useGravity = true;
        lampRb.angularDamping = angularDamping;
        lampRb.linearDamping = 0.05f;
        lampRb.interpolation = RigidbodyInterpolation.Interpolate;
        lampRb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        lampRb.solverIterations = 20;
        previousVelocity = vehicleBody.linearVelocity;
        lampRb.centerOfMass = Vector3.down * rodLength;

        // Ya al colgar no debe empujar el chasis ni la cabina.
        foreach (Collider lampCol in lampBody.GetComponentsInChildren<Collider>())
            foreach (Collider vehicleCol in vehicleBody.GetComponentsInChildren<Collider>())
                Physics.IgnoreCollision(lampCol, vehicleCol);

        joint = lampBody.gameObject.AddComponent<ConfigurableJoint>();
        // El vehículo (cientos de kg) frente a un foco de pocos kg vuelve inestable un joint directo: el foco se
        // estiraría y caería. Se cuelga de un soporte cinemático que sigue al anclaje del techo, cuya velocidad
        // sí se transmite al foco por inercia.
        var mountGO = new GameObject("HangingLamp_Mount");
        mountGO.transform.SetPositionAndRotation(transform.position, transform.rotation);
        mount = mountGO.AddComponent<Rigidbody>();
        mount.isKinematic = true;
        mount.interpolation = RigidbodyInterpolation.None;

        joint.connectedBody = mount;
        joint.autoConfigureConnectedAnchor = true;
        joint.anchor = Vector3.zero;
        joint.axis = Vector3.up;
        joint.secondaryAxis = Vector3.right;

        joint.xMotion = ConfigurableJointMotion.Locked;
        joint.yMotion = ConfigurableJointMotion.Locked;
        joint.zMotion = ConfigurableJointMotion.Locked;

        // Ningún eje queda libre: un giro sin tope sobre el cable combinado con los ejes limitados abre el cono
        // más de la cuenta. El giro sobre el cable (X, eje vertical del cuerpo) se limita en vez de bloquearse
        // porque una lámpara colgada gira sobre sí misma con naturalidad y ese giro no mueve el centro de masas
        // —no agranda el cono—; bloquearlo dejaría el mece rígido.
        var limit = new SoftJointLimit { limit = swingLimit, bounciness = 0f, contactDistance = 2f };
        var lowLimit = new SoftJointLimit { limit = -swingLimit, bounciness = 0f, contactDistance = 2f };
        joint.angularXMotion = ConfigurableJointMotion.Limited;
        joint.angularYMotion = ConfigurableJointMotion.Limited;
        joint.angularZMotion = ConfigurableJointMotion.Limited;
        joint.lowAngularXLimit = lowLimit;
        joint.highAngularXLimit = limit;
        joint.angularYLimit = limit;
        joint.angularZLimit = limit;

        // El acotado también corre justo después de cada paso de física (el joint limita por eje y la
        // combinación de los tres abre más ángulo que el cono). En pruebas de edición el bucle del jugador no
        // existe: el arnés llama a EnforceSwingCone() tras Physics.Simulate para replicar este orden.
        if (Application.isPlaying)
            StartCoroutine(EnforceAfterPhysics());
    }

    /// <summary>
    /// Acota el cono después de cada paso de física, en el bucle del jugador. La corrección del <see cref="Tick"/>
    /// llega al paso siguiente; esta la adelanta para que lo dibujado en el fotograma nunca esté fuera del cono.
    /// </summary>
    private System.Collections.IEnumerator EnforceAfterPhysics()
    {
        var step = new WaitForFixedUpdate();
        while (true)
        {
            yield return step;
            if (lampRb != null && vehicleBody != null)
                EnforceSwingCone();
        }
    }

    private void FixedUpdate()
    {
        Tick(Time.fixedDeltaTime);
    }

    /// <summary>
    /// Un paso de la lógica de inclinación, pendientes y choques. Lo llama FixedUpdate; las pruebas de edición
    /// lo invocan a mano porque Physics.Simulate no dispara FixedUpdate.
    /// </summary>
    public void Tick(float dt)
    {
        if (lampRb == null || vehicleBody == null || mount == null)
            return;
        clock += dt;

        mount.MovePosition(transform.position);
        mount.MoveRotation(transform.rotation);

        // Garantía dura del contrato: tras mover el soporte, la bombilla vuelve al cono si se ha salido.
        EnforceSwingCone();

        // Balanceo real dentro de la cabina (S6-03): la dirección del anclaje al centro de masas. Se lee
        // después del acotado para que nunca reporte un ángulo imposible. Solo lectura; no toca el movimiento.
        Vector3 hang = lampRb.worldCenterOfMass - transform.position;
        SwingAngle = ConeAngleDegrees(vehicleBody.transform.InverseTransformDirection(hang));

        Vector3 localVel = vehicleBody.transform.InverseTransformDirection(vehicleBody.linearVelocity);
        localVel.y = 0f;
        float speed = localVel.magnitude;
        float yawDeg = vehicleBody.angularVelocity.y * Mathf.Rad2Deg;

        // Choque: un cambio brusco de velocidad sacude el foco hacia donde iba y suelta cualquier inclinación sostenida.
        Vector3 deltaV = vehicleBody.linearVelocity - previousVelocity;
        previousVelocity = vehicleBody.linearVelocity;
        if (deltaV.magnitude > impactDeltaV)
        {
            lampRb.AddForce(-deltaV * impactKick, ForceMode.VelocityChange);
            holdWeight = 0f;
            impactGrace = 0.6f;
        }
        impactGrace = Mathf.Max(0f, impactGrace - dt);

        ApplySlope(dt);

        // Mientras haya movimiento el foco se sostiene inclinado; al detenerse se suelta y oscila libre por inercia.
        bool driving = speed > stoppedSpeed || Mathf.Abs(yawDeg) > 5f;
        holdWeight = Mathf.MoveTowards(holdWeight, driving && impactGrace <= 0f ? 1f : 0f, dt / 0.35f);
        if (holdWeight <= 0f)
            return;

        // Equivale a una aceleración constante opuesta al movimiento: el péndulo se inclina hasta tan(ángulo) = a/g
        // y se queda ahí sin tensión artificial. La inclinación crece con la velocidad.
        Vector2 tilt = Vector2.zero;
        float speedFactor = Mathf.Lerp(0.2f, 1f, Mathf.Clamp01(speed / leanSpeedRef));
        if (speed > stoppedSpeed)
            tilt -= new Vector2(localVel.x, localVel.z).normalized * speedFactor;
        tilt.x -= Mathf.Clamp(yawDeg / leanYawRef, -1f, 1f);
        tilt = Vector2.ClampMagnitude(tilt, 1f) * Mathf.Tan(driveLean * Mathf.Deg2Rad);

        // Vibración del motor: más fuerte cuanto más rápido va.
        float shake = tremor * Mathf.Clamp01(speed / leanSpeedRef);
        float t = clock * 7f;
        tilt += new Vector2(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f) * shake * 0.3f;

        Vector3 accel = vehicleBody.transform.TransformDirection(new Vector3(tilt.x, 0f, tilt.y)) * Physics.gravity.magnitude;
        lampRb.AddForce(accel * holdWeight, ForceMode.Acceleration);
        lampRb.AddTorque(-(lampRb.angularVelocity - vehicleBody.angularVelocity) * holdDamping * holdWeight, ForceMode.Acceleration);
    }

    /// <summary>
    /// Devuelve la bombilla al borde del cono de balanceo si en este paso se ha salido, y le quita la velocidad
    /// hacia afuera dejando la tangencial para que el mece siga natural. Se mide en el marco del vehículo: la
    /// dirección del anclaje al centro de masas y el ángulo con la vertical de la cabina, con
    /// <see cref="rodLength"/> como radio del cono.
    /// <para>
    /// El cuerpo gira sobre el anclaje (el pivote del joint) en vez de teletransportarse a otro sitio: así la
    /// corrección es la mínima —solo el ángulo que sobra, mismo acimut— y no rompe el bloqueo de traslación, que
    /// mantiene el foco colgado del techo. La traslación está bloqueada por el joint, de modo que el centro de
    /// masas solo se aleja del anclaje girando: esa velocidad es la que se cancela.
    /// </para>
    /// </summary>
    public void EnforceSwingCone()
    {
        Vector3 anchorWorld = transform.position;
        Vector3 rodWorld = lampRb.worldCenterOfMass - anchorWorld;
        if (rodWorld.sqrMagnitude < 1e-8f)
            return;

        Transform frame = vehicleBody.transform;
        Vector3 rodLocal = frame.InverseTransformDirection(rodWorld);
        if (ConeAngleDegrees(rodLocal) <= swingLimit + 1e-3f)
            return;

        // Se conserva el acimut del balanceo y se deja la inclinación exactamente en el borde del cono.
        Vector3 azimuth = new Vector3(rodLocal.x, 0f, rodLocal.z);
        if (azimuth.sqrMagnitude < 1e-8f)
            azimuth = Vector3.forward;          // bombilla justo sobre el anclaje: cualquier acimut sirve
        azimuth.Normalize();

        float limit = swingLimit * Mathf.Deg2Rad;
        Vector3 targetDown = frame.TransformDirection(azimuth * Mathf.Sin(limit) + Vector3.down * Mathf.Cos(limit));

        // El cable pasa a apuntar al borde del cono: el centro de masas queda en el radio de rodLength.
        Quaternion corrected = Quaternion.FromToRotation(lampRb.rotation * Vector3.down, targetDown) * lampRb.rotation;
        lampRb.position = anchorWorld;
        lampRb.rotation = corrected;

        // Velocidad con la que el ángulo se abría: giro relativo a la cabina alrededor de la tangente del cono.
        Vector3 tangentLocal = Vector3.Cross(Vector3.down, azimuth);
        if (tangentLocal.sqrMagnitude < 1e-8f)
            return;
        Vector3 tangentWorld = frame.TransformDirection(tangentLocal.normalized);
        Vector3 relativeAngular = lampRb.angularVelocity - vehicleBody.angularVelocity;
        float outward = Vector3.Dot(relativeAngular, tangentWorld);
        if (outward > 0f)
            lampRb.angularVelocity -= tangentWorld * outward;
    }

    /// <summary>Ángulo (grados) de una dirección local con la vertical de la cabina: el balanceo del péndulo.</summary>
    private static float ConeAngleDegrees(Vector3 rodLocal)
    {
        return Mathf.Atan2(new Vector2(rodLocal.x, rodLocal.z).magnitude, -rodLocal.y) * Mathf.Rad2Deg;
    }

    /// <summary>
    /// El foco cuelga perpendicular al suelo visto desde el vehículo: bajando una pendiente se inclina hacia adelante,
    /// subiendo hacia atrás y en una pendiente lateral hacia el lado más bajo. Se aplica siempre, aun detenido.
    /// </summary>
    private void ApplySlope(float dt)
    {
        Vector3 normal = Vector3.up;
        Vector3 origin = vehicleBody.worldCenterOfMass + Vector3.up * 0.5f;
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, GroundHits, groundProbeDistance + 0.5f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = GroundHits[i];
            if (hit.rigidbody == vehicleBody || hit.rigidbody == lampRb || hit.distance >= best)
                continue;
            best = hit.distance;
            normal = hit.normal;
        }

        Transform v = vehicleBody.transform;
        Vector2 target = new Vector2(Vector3.Dot(normal, v.right), Vector3.Dot(normal, v.forward)) / Mathf.Max(0.2f, normal.y);
        target = Vector2.ClampMagnitude(target * slopeFollow, Mathf.Tan(maxSlopeLean * Mathf.Deg2Rad));

        // Suaviza los cambios de terreno para que el foco se acomode en lugar de saltar.
        slopeTilt = Vector2.MoveTowards(slopeTilt, target, 1.5f * dt);
        Vector3 accel = v.TransformDirection(new Vector3(slopeTilt.x, 0f, slopeTilt.y)) * Physics.gravity.magnitude;
        lampRb.AddForce(accel, ForceMode.Acceleration);
    }

    private void OnDestroy()
    {
        if (lampBody != null && lampBody.parent == null && lampBody.gameObject != gameObject)
            DestroyObject(lampBody.gameObject);
        if (mount != null)
            DestroyObject(mount.gameObject);
    }

    private static void DestroyObject(Object obj)
    {
        if (Application.isPlaying) Destroy(obj);
        else DestroyImmediate(obj);
    }

    /// <summary>
    /// Crea la lámpara con jaula (ver <see cref="CageLampModel"/>) colgando de
    /// <paramref name="anchorWorld"/> por un cable, y lo vincula a <paramref name="vehicle"/>. <paramref name="rodLength"/> es la distancia del
    /// anclaje al centro del globo. El anclaje se emparenta al vehículo para acompañar su movimiento.
    /// </summary>
    public static HangingLamp CreatePlaceholder(Rigidbody vehicle, Vector3 anchorWorld, float rodLength = 0.5f)
    {
        var anchor = new GameObject("HangingLamp_Anchor");
        anchor.transform.SetPositionAndRotation(anchorWorld, Quaternion.identity);
        anchor.transform.SetParent(vehicle.transform, true);

        var body = new GameObject("HangingLamp_Body");
        body.transform.SetPositionAndRotation(anchorWorld, Quaternion.identity);
        body.transform.SetParent(anchor.transform, true);
        Transform root = body.transform;

        // El modelo se escala desde el anclaje; el cable se compensa para que la bombilla siga a rodLength.
        const float modelScale = 1.0f;
        var model = new GameObject("Modelo");
        model.transform.SetParent(root, false);
        model.transform.localScale = Vector3.one * modelScale;
        CageLampModel.Build(model.transform, rodLength / modelScale);

        HangingLamp lamp = anchor.AddComponent<HangingLamp>();
        lamp.Configure(vehicle, root, rodLength, 25f);

        // La cadena suena con el mece del foco (S6-03); el disparador vive con el ancla y muere con ella.
        anchor.AddComponent<HangingLampRattle>().Configure(lamp);

        // El foco se apaga por completo con energía 0 y vuelve con la manivela.
        LampPower lampPower = root.gameObject.AddComponent<LampPower>();
        lampPower.Configure(vehicle.GetComponent<VehiclePowerController>());
        return lamp;
    }
}
