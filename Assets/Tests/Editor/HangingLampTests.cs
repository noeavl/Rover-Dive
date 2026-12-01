using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Pruebas del foco colgante con física (S2-04): balanceo por inercia al acelerar, sacudida al chocar,
/// retorno al centro y la garantía del cono: el foco nunca se sale de su cono de balanceo, ni con un golpe
/// violento ni con una sacudida sostenida, y por tanto no puede atravesar las paredes ni el techo de la cabina.
/// </summary>
public class HangingLampTests
{
    private const float Dt = 0.02f;

    private GameObject vehicleGO;
    private Rigidbody vehicleRb;
    private HangingLamp lamp;
    private Vector3 anchor;
    private SimulationMode prevMode;
    private Vector3 prevGravity;

    [SetUp]
    public void SetUp()
    {
        prevMode = Physics.simulationMode;
        prevGravity = Physics.gravity;
        Physics.simulationMode = SimulationMode.Script;
        Physics.gravity = new Vector3(0f, -9.81f, 0f);

        vehicleGO = new GameObject("Rover_TestRoot");
        vehicleGO.transform.position = new Vector3(0f, 10f, 0f);
        vehicleRb = vehicleGO.AddComponent<Rigidbody>();
        vehicleRb.useGravity = false;
        vehicleRb.mass = 800f;

        anchor = vehicleGO.transform.position + Vector3.up * 2f;
        lamp = HangingLamp.CreatePlaceholder(vehicleRb, anchor, 0.5f);
        // Awake corre al añadir el componente: el cuerpo ya está separado y con joint.
    }

    [TearDown]
    public void TearDown()
    {
        Physics.simulationMode = prevMode;
        Physics.gravity = prevGravity;
        if (lamp != null && lamp.LampBody != null) Object.DestroyImmediate(lamp.LampBody.gameObject);
        if (vehicleGO != null) Object.DestroyImmediate(vehicleGO);
    }

    private void Advance()
    {
        lamp.Tick(Dt);
        Physics.Simulate(Dt);
        // En el bucle del jugador el foco se acota justo después de cada paso de física
        // (corrutina WaitForFixedUpdate); aquí se replica ese orden a mano.
        lamp.EnforceSwingCone();
    }

    /// <summary>
    /// Ángulo real del péndulo medido en la geometría del cuerpo (anclaje → centro de masas), relativo a la
    /// vertical de la cabina. Es la medida que exige el contrato: no se apoya en <see cref="HangingLamp.SwingAngle"/>,
    /// que se lee antes del paso de física.
    /// </summary>
    private float MeasuredSwingAngle()
    {
        Vector3 hang = lamp.LampRigidbody.worldCenterOfMass - lamp.transform.position;
        Vector3 local = vehicleRb.transform.InverseTransformDirection(hang);
        return Mathf.Atan2(new Vector2(local.x, local.z).magnitude, -local.y) * Mathf.Rad2Deg;
    }

    private void Step(int steps)
    {
        for (int i = 0; i < steps; i++) Advance();
    }

    [Test]
    public void Setup_LampHangsFromVehicleWithJointAndRigidbody()
    {
        Assert.IsNotNull(lamp.LampRigidbody);
        Assert.IsNotNull(lamp.Joint);
        Assert.IsTrue(lamp.Joint.connectedBody.isKinematic, "Cuelga de un soporte cinemático que sigue al techo del vehículo.");
        Assert.IsNull(lamp.LampBody.parent, "El cuerpo del foco debe estar en la raíz de la escena.");
    }

    [Test]
    public void Scenario1_Acceleration_LampSwingsBackwardThenReturnsToCenter()
    {
        float minZ = 0f;
        for (int i = 0; i < 25; i++)
        {
            float speed = Mathf.Min(5f, i * 12f * Dt);
            vehicleRb.linearVelocity = new Vector3(0f, 0f, speed);
            vehicleRb.position += vehicleRb.linearVelocity * Dt;
            Advance();
            minZ = Mathf.Min(minZ, lamp.LampRigidbody.worldCenterOfMass.z - vehicleRb.position.z);
        }
        Assert.Less(minZ, -0.02f, "El foco debe irse hacia atrás por inercia al acelerar.");

        vehicleRb.linearVelocity = Vector3.zero;
        Step(1000);
        Vector3 hang = lamp.LampRigidbody.worldCenterOfMass - (vehicleRb.position + Vector3.up * 2f);
        Assert.Less(Vector3.Angle(hang, Vector3.down), 3f, "El foco debe volver a su centro.");
    }

    [Test]
    public void Scenario2_Crash_LampSwingsForwardViolently()
    {
        vehicleRb.linearVelocity = new Vector3(0f, 0f, 5f);
        Step(100);
        float before = lamp.LampRigidbody.worldCenterOfMass.z - vehicleRb.position.z;

        // Choque: el vehículo se detiene en seco.
        vehicleRb.linearVelocity = Vector3.zero;
        float maxFwd = before;
        for (int i = 0; i < 50; i++)
        {
            Advance();
            maxFwd = Mathf.Max(maxFwd, lamp.LampRigidbody.worldCenterOfMass.z - vehicleRb.position.z);
        }
        Assert.Greater(maxFwd - before, 0.1f, "El foco debe sacudirse hacia el sentido del impacto.");
    }

    [Test]
    public void Driving_LampHoldsLeanOppositeToMotionWithoutOscillating()
    {
        vehicleRb.linearVelocity = new Vector3(0f, 0f, 5f);
        Step(100);
        float min = float.MaxValue, max = float.MinValue;
        for (int i = 0; i < 50; i++)
        {
            Advance();
            float z = lamp.LampRigidbody.worldCenterOfMass.z - vehicleRb.position.z;
            min = Mathf.Min(min, z);
            max = Mathf.Max(max, z);
        }
        Assert.Less(max, -0.015f, "Avanzando, el foco se mantiene hacia atrás.");
        Assert.Less(max - min, 0.05f, "Sin oscilar mientras avanza.");
    }

    [Test]
    public void Reversing_LampHoldsLeanForward()
    {
        vehicleRb.linearVelocity = new Vector3(0f, 0f, -3f);
        Step(100);
        Advance();
        Assert.Greater(lamp.LampRigidbody.worldCenterOfMass.z - vehicleRb.position.z, 0.008f);
    }

    [Test]
    public void Slope_Downhill_LampLeansForward_Uphill_LeansBack()
    {
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.transform.position = vehicleRb.position + Vector3.down * 2f;
        ground.transform.localScale = new Vector3(40f, 0.2f, 40f);
        try
        {
            ground.transform.rotation = Quaternion.Euler(15f, 0f, 0f);
            Physics.SyncTransforms();
            Step(200);
            Assert.Greater(lamp.LampRigidbody.worldCenterOfMass.z - vehicleRb.position.z, 0.03f, "Bajando, el foco se va hacia adelante.");

            ground.transform.rotation = Quaternion.Euler(-15f, 0f, 0f);
            Physics.SyncTransforms();
            Step(300);
            Assert.Less(lamp.LampRigidbody.worldCenterOfMass.z - vehicleRb.position.z, -0.03f, "Subiendo, el foco se va hacia atrás.");
        }
        finally
        {
            Object.DestroyImmediate(ground);
        }
    }

    [Test]
    public void Rule2_ExtremeImpact_LampNeverRisesAboveCeilingAnchor()
    {
        float maxY = float.MinValue;
        for (int i = 0; i < 200; i++)
        {
            if (i % 25 == 0) vehicleRb.linearVelocity = new Vector3(i % 50 == 0 ? 40f : -40f, 0f, i % 50 == 0 ? -40f : 40f);
            else vehicleRb.linearVelocity = Vector3.zero;
            vehicleRb.position += vehicleRb.linearVelocity * Dt;
            Advance();
            maxY = Mathf.Max(maxY, lamp.LampRigidbody.worldCenterOfMass.y - (vehicleRb.position.y + 2f));
        }
        Assert.LessOrEqual(maxY, 0.01f, "La bombilla no puede subir por encima del anclaje del techo.");
    }

    [Test]
    public void Joint_HasNoFreeAxis_SoTheLampCannotTwirlBeyondItsLimit()
    {
        // El eje libre del cable permitía que el giro sin tope, combinado con los ejes limitados, abriera el
        // cono más de la cuenta: ningún eje queda libre. El giro sobre el cable se limita (no se bloquea) para
        // que la lámpara siga girando sobre sí misma sin enrollarse.
        Assert.AreNotEqual(ConfigurableJointMotion.Free, lamp.Joint.angularXMotion,
            "el eje del cable no puede quedar libre");
        Assert.AreEqual(ConfigurableJointMotion.Limited, lamp.Joint.angularXMotion);
        Assert.LessOrEqual(lamp.Joint.highAngularXLimit.limit, lamp.SwingLimit + 0.01f);
        Assert.GreaterOrEqual(lamp.Joint.lowAngularXLimit.limit, -lamp.SwingLimit - 0.01f);
        Assert.LessOrEqual(lamp.Joint.angularYLimit.limit, lamp.SwingLimit + 0.01f);
        Assert.LessOrEqual(lamp.Joint.angularZLimit.limit, lamp.SwingLimit + 0.01f);
    }

    [Test]
    public void Impact_ViolentDeltaVInOneStep_LampNeverLeavesTheSwingCone()
    {
        vehicleRb.linearVelocity = new Vector3(0f, 0f, 5f);
        Step(150);

        // Golpe violento de los que reporta el PM: el vehículo cambia más de 10 m/s en un solo paso.
        vehicleRb.linearVelocity = new Vector3(-12f, 2f, -9f);
        vehicleRb.position += vehicleRb.linearVelocity * Dt;
        Physics.SyncTransforms();
        Assert.Greater((new Vector3(-12f, 2f, -9f) - new Vector3(0f, 0f, 5f)).magnitude, 10f,
            "la prueba debe aplicar un cambio de al menos 10 m/s en un paso");

        float max = 0f;
        for (int i = 0; i < 300; i++)
        {
            Advance();
            max = Mathf.Max(max, MeasuredSwingAngle());
            Assert.LessOrEqual(MeasuredSwingAngle(), lamp.SwingLimit + 0.5f,
                "la bombilla se salió del cono en el paso " + i);
            Assert.LessOrEqual(lamp.SwingAngle, lamp.SwingLimit + 0.5f,
                "el ángulo reportado no puede ser imposible en el paso " + i);
        }

        Assert.GreaterOrEqual(max, lamp.SwingLimit - 2f,
            "el golpe tiene que llevar el foco al borde del cono; si no, la prueba no comprueba nada");
    }

    [Test]
    public void SustainedShake_LateralVerticalAndYaw_LampNeverLeavesTheSwingCone()
    {
        float max = 0f;
        for (int i = 0; i < 600; i++)
        {
            // Sacudida sostenida en las tres direcciones, con relevos bruscos y giro de la cabina.
            int phase = (i / 5) % 6;
            Vector3 velocity = phase switch
            {
                0 => new Vector3(9f, 0f, 0f),
                1 => new Vector3(-9f, 0f, 0f),
                2 => new Vector3(0f, 7f, 0f),
                3 => new Vector3(0f, -7f, 0f),
                4 => new Vector3(0f, 0f, 9f),
                _ => new Vector3(0f, 0f, -9f),
            };
            vehicleRb.linearVelocity = velocity;
            vehicleRb.rotation = Quaternion.Euler(0f, Mathf.Sin(i * 0.05f) * 12f, 0f);
            vehicleRb.position += velocity * Dt;
            Physics.SyncTransforms();

            Advance();
            float angle = MeasuredSwingAngle();
            max = Mathf.Max(max, angle);
            Assert.LessOrEqual(angle, lamp.SwingLimit + 0.5f, "la bombilla se salió del cono en el paso " + i);
            Assert.LessOrEqual(lamp.SwingAngle, lamp.SwingLimit + 0.5f, "ángulo imposible en el paso " + i);
        }

        Assert.GreaterOrEqual(max, lamp.SwingLimit - 2f,
            "la sacudida tiene que llevar el foco al borde del cono; si no, la prueba no comprueba nada");
    }
}
