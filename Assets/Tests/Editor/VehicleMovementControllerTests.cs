using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Pruebas unitarias para el controlador físico de locomoción VehicleMovementController (S2-02).
/// Valida el modelo cinemático-dinámico, amortiguación lateral de tanque, preservación
/// de gravedad vertical y enlace reactivo de palancas de mando.
/// </summary>
public class VehicleMovementControllerTests
{
    private GameObject roverGO;
    private Rigidbody rb;
    private VehicleMovementController controller;
    private VehicleMovementSettings settings;
    private SimulationMode prevSimulationMode;

    [SetUp]
    public void SetUp()
    {
        prevSimulationMode = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script;

        roverGO = new GameObject("Rover_TestRoot");
        rb = roverGO.AddComponent<Rigidbody>();
        controller = roverGO.AddComponent<VehicleMovementController>();
        settings = ScriptableObject.CreateInstance<VehicleMovementSettings>();
        controller.Settings = settings;
        controller.EnforceRigidbodySetup();
        rb.useGravity = false;
    }

    [TearDown]
    public void TearDown()
    {
        Physics.simulationMode = prevSimulationMode;

        if (settings != null) Object.DestroyImmediate(settings);
        if (roverGO != null) Object.DestroyImmediate(roverGO);
    }

    [Test]
    public void AwakeEnforcesRotationConstraintsAndInterpolation()
    {
        controller.EnforceRigidbodySetup();

        Assert.IsTrue((rb.constraints & RigidbodyConstraints.FreezeRotationX) != 0, "Debe congelar la rotación en X");
        Assert.IsTrue((rb.constraints & RigidbodyConstraints.FreezeRotationZ) != 0, "Debe congelar la rotación en Z");
        Assert.AreEqual(RigidbodyInterpolation.Interpolate, rb.interpolation, "Debe activar interpolación física");
        Assert.AreEqual(CollisionDetectionMode.ContinuousDynamic, rb.collisionDetectionMode, "Debe usar detección de colisiones continua dinámica");
        Assert.IsFalse(rb.isKinematic, "El Rigidbody no debe ser cinemático");
    }

    [Test]
    public void EnforceRigidbodySetup_AssignsPhysicMaterialToBoxCollider()
    {
        var boxCol = roverGO.AddComponent<BoxCollider>();
        controller.EnforceRigidbodySetup();

        Assert.IsNotNull(boxCol.sharedMaterial, "El BoxCollider debe tener asignado un PhysicMaterial");
        Assert.AreEqual("PM_Rover_Vehicle", boxCol.sharedMaterial.name, "El material asignado debe ser PM_Rover_Vehicle");
    }

    [Test]
    public void Scenario1_MarchaDosAndFrenteAcceleratesForward()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Frente;

        controller.ApplyMovementStep(0.02f);
        Physics.Simulate(0.02f);

        Assert.Greater(rb.linearVelocity.z, 0f, "Marcha Dos + Frente debe acelerar hacia adelante (+Z)");
        Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f, "No debe haber deriva en el eje lateral X");
        Assert.AreEqual(0f, rb.angularVelocity.y, 1e-4f, "No debe haber rotación angular en Y");
    }

    [Test]
    public void Scenario1_MarchaDosAndDetrasAcceleratesBackward()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Detras;

        controller.ApplyMovementStep(0.02f);
        Physics.Simulate(0.02f);

        Assert.Less(rb.linearVelocity.z, 0f, "Marcha Dos + Detrás debe acelerar hacia atrás (-Z)");
        Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f, "No debe haber deriva en el eje lateral X");
        Assert.AreEqual(0f, rb.angularVelocity.y, 1e-4f, "No debe haber rotación angular en Y");
    }

    [Test]
    public void Scenario1_MarchaDosAndDerechaAppliesPositiveAngularVelocity()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Derecha;

        controller.ApplyMovementStep(0.02f);
        Physics.Simulate(0.02f);

        Assert.Greater(rb.angularVelocity.y, 0f, "Marcha Dos + Derecha debe producir velocidad angular positiva en Y (giro horario)");
        Assert.AreEqual(0f, rb.linearVelocity.z, 1e-4f, "La velocidad lineal longitudinal Z debe ser 0 durante el giro");
        Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f, "La velocidad lineal lateral X debe ser 0 durante el giro");
    }

    [Test]
    public void Scenario1_MarchaDosAndIzquierdaAppliesNegativeAngularVelocity()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Izquierda;

        controller.ApplyMovementStep(0.02f);
        Physics.Simulate(0.02f);

        Assert.Less(rb.angularVelocity.y, 0f, "Marcha Dos + Izquierda debe producir velocidad angular negativa en Y (giro antihorario)");
        Assert.AreEqual(0f, rb.linearVelocity.z, 1e-4f, "La velocidad lineal longitudinal Z debe ser 0 durante el giro");
        Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f, "La velocidad lineal lateral X debe ser 0 durante el giro");
    }

    [Test]
    public void Scenario2_MarchaReversaMovesBackwardRegardlessOfDirectionLever()
    {
        controller.CurrentMarcha = Marcha.Reversa;
        controller.CurrentDirection = DireccionPalanca.Frente;

        controller.ApplyMovementStep(0.02f);
        Physics.Simulate(0.02f);

        Assert.Less(rb.linearVelocity.z, 0f, "Marcha Reversa debe retroceder hacia -Z incluso si la dirección indica Frente");
        Assert.AreEqual(0f, rb.angularVelocity.y, 1e-4f, "En reversa no debe aplicarse torque angular");
    }

    [Test]
    public void MarchaNProducesZeroLinearForceAndZeroTorque()
    {
        controller.CurrentMarcha = Marcha.N;
        controller.CurrentDirection = DireccionPalanca.Frente;

        controller.ApplyMovementStep(0.02f);
        Physics.Simulate(0.02f);

        Assert.AreEqual(0f, rb.linearVelocity.sqrMagnitude, 1e-4f, "En Neutro (N) la velocidad lineal debe ser cero");
        Assert.AreEqual(0f, rb.angularVelocity.sqrMagnitude, 1e-4f, "En Neutro (N) la velocidad angular debe ser cero");
    }

    [Test]
    public void MarchaNStopsResidualPlanarAndAngularVelocityImmediately()
    {
        controller.CurrentMarcha = Marcha.N;
        controller.CurrentDirection = DireccionPalanca.Frente;
        rb.linearVelocity = new Vector3(3f, -2f, 4f);
        rb.angularVelocity = new Vector3(0f, 2f, 0f);

        controller.ApplyMovementStep(0.02f);

        Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f);
        Assert.AreEqual(-2f, rb.linearVelocity.y, 1e-4f);
        Assert.AreEqual(0f, rb.linearVelocity.z, 1e-4f);
        Assert.AreEqual(0f, rb.angularVelocity.y, 1e-4f);
    }

    [Test]
    public void MarchaReversaReplacesResidualForwardVelocityImmediately()
    {
        controller.CurrentMarcha = Marcha.Reversa;
        controller.CurrentDirection = DireccionPalanca.Frente;
        rb.linearVelocity = new Vector3(0f, -1f, 4f);

        controller.ApplyMovementStep(0.02f);

        Assert.Less(rb.linearVelocity.z, 0f);
        Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f);
        Assert.AreEqual(-1f, rb.linearVelocity.y, 1e-4f);
    }

    [Test]
    public void ChangingFromForwardToTurnClearsResidualLinearVelocity()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Derecha;
        rb.linearVelocity = new Vector3(2f, -1f, 4f);

        controller.ApplyMovementStep(0.02f);

        Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f);
        Assert.AreEqual(-1f, rb.linearVelocity.y, 1e-4f);
        Assert.AreEqual(0f, rb.linearVelocity.z, 1e-4f);
        Assert.Greater(rb.angularVelocity.y, 0f);
    }

    [Test]
    public void ChangingFromTurnToForwardClearsResidualAngularVelocity()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Frente;
        rb.angularVelocity = new Vector3(0f, 2f, 0f);

        controller.ApplyMovementStep(0.02f);

        Assert.Greater(rb.linearVelocity.z, 0f);
        Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f);
        Assert.AreEqual(0f, rb.angularVelocity.y, 1e-4f);
    }

    [Test]
    public void TranslationUsesAccelerationAndFixedDeltaTimeToApproachTarget()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Frente;
        rb.linearVelocity = Vector3.zero;

        controller.ApplyMovementStep(0.02f);

        Assert.AreEqual(0.24f, rb.linearVelocity.z, 1e-4f,
            "La traslación debe avanzar con Acceleration * fixedDeltaTime, no saltar a la velocidad objetivo");
    }

    [Test]
    public void TurnUsesAngularAccelerationAndFixedDeltaTimeToApproachTarget()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Derecha;
        rb.angularVelocity = Vector3.zero;

        controller.ApplyMovementStep(0.02f);

        Assert.AreEqual(1.8f * Mathf.Deg2Rad, rb.angularVelocity.y, 1e-4f,
            "El giro debe avanzar con AngularAcceleration * fixedDeltaTime, no saltar a la velocidad objetivo");
    }

    [Test]
    public void TranslationUsesLocalAxesAndPreservesWorldVerticalVelocity()
    {
        roverGO.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Frente;
        Vector3 forward = roverGO.transform.forward;
        Vector3 right = roverGO.transform.right;
        rb.linearVelocity = forward * 1f + right * 2f + Vector3.up * -3f;

        controller.ApplyMovementStep(0.02f);

        Assert.AreEqual(1.24f, Vector3.Dot(rb.linearVelocity, forward), 1e-4f,
            "La aceleración debe aplicarse sobre el forward local");
        Assert.AreEqual(1.6f, Vector3.Dot(rb.linearVelocity, right), 1e-4f,
            "La velocidad lateral debe amortiguarse con LateralDamping * fixedDeltaTime");
        Assert.AreEqual(-3f, rb.linearVelocity.y, 1e-4f,
            "La componente vertical mundial debe preservarse");
    }

    [Test]
    public void PreservesVerticalVelocity_WhenApplyingLocomotion()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Frente;

        float expectedYVelocity = -9.81f;
        rb.linearVelocity = new Vector3(0f, expectedYVelocity, 0f);

        controller.ApplyMovementStep(0.02f);

        Assert.AreEqual(expectedYVelocity, rb.linearVelocity.y, 1e-4f, "La velocidad vertical Y no debe ser alterada por la locomoción");
        Assert.Greater(rb.linearVelocity.z, 0f, "La velocidad longitudinal Z debe incrementarse hacia adelante");
    }

    [Test]
    public void LateralVelocityIsDampedImmediately()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Frente;
        rb.linearVelocity = new Vector3(5f, 0f, 0f);

        controller.ApplyMovementStep(0.02f);
        Physics.Simulate(0.02f);

        Assert.Less(Mathf.Abs(rb.linearVelocity.x), 5f, "La velocidad lateral X debe amortiguarse inmediatamente");
    }

    [Test]
    public void BindLevers_SyncsMarchaAndDirection()
    {
        var gearGO = new GameObject("GearLeverGO");
        var interactable = gearGO.AddComponent<CabinInteractable>();
        interactable.ConfigureDrag(Vector3.forward, -0.2f, 0.2f, 0f);
        var gearSnapper = gearGO.AddComponent<LeverSnapper>();
        gearSnapper.ConfigureNotches(new float[] { -0.2f, -0.1f, 0f, 0.1f, 0.2f });
        var gearCtrl = gearGO.AddComponent<GearLeverController>();
        gearCtrl.ConfigureGearLever(gearSnapper);

        var dirGO = new GameObject("DirLeverGO");
        var dirCtrl = dirGO.AddComponent<DirectionLeverController>();

        interactable.SetOffset(0.1f);
        gearSnapper.SnapOnRelease(); // Notch 3 = Marcha.Dos
        dirCtrl.SetDirection(DireccionPalanca.Frente);

        controller.BindLevers(gearCtrl, dirCtrl);

        Assert.AreEqual(Marcha.Dos, controller.CurrentMarcha, "La marcha inicial debe sincronizarse con la palanca");
        Assert.AreEqual(DireccionPalanca.Frente, controller.CurrentDirection, "La dirección inicial debe sincronizarse con la palanca");

        dirCtrl.SetDirection(DireccionPalanca.Derecha);
        Assert.AreEqual(DireccionPalanca.Derecha, controller.CurrentDirection, "El evento de cambio de dirección debe actualizar el controlador");

        interactable.SetOffset(0.2f);
        gearSnapper.SnapOnRelease(); // Notch 4 = Marcha.Tres
        Assert.AreEqual(Marcha.Tres, controller.CurrentMarcha, "El evento de cambio de marcha debe actualizar el controlador");

        Object.DestroyImmediate(gearGO);
        Object.DestroyImmediate(dirGO);
    }

    [Test]
    public void AutoDiscovery_FindsLeversInChildren()
    {
        var gearGO = new GameObject("GearLeverGO");
        gearGO.transform.SetParent(roverGO.transform);
        var gearSnapper = gearGO.AddComponent<LeverSnapper>();
        gearSnapper.ConfigureNotches(new float[] { -0.2f, -0.1f, 0f, 0.1f, 0.2f });
        var gearCtrl = gearGO.AddComponent<GearLeverController>();
        gearCtrl.ConfigureGearLever(gearSnapper);

        var dirGO = new GameObject("DirLeverGO");
        dirGO.transform.SetParent(roverGO.transform);
        var dirCtrl = dirGO.AddComponent<DirectionLeverController>();

        controller.EnsureLeversFound();

        Assert.IsNotNull(controller.GearLever, "Debe descubrir automáticamente el GearLeverController en los hijos");
        Assert.IsNotNull(controller.DirectionLever, "Debe descubrir automáticamente el DirectionLeverController en los hijos");
    }

    [Test]
    public void SimulatedGroundMotion_AdvancesAndReversesWithoutSticking()
    {
        var groundGO = GameObject.CreatePrimitive(PrimitiveType.Plane);
        groundGO.transform.position = new Vector3(0f, -0.5f, 0f);
        groundGO.transform.localScale = new Vector3(5f, 1f, 5f);

        var boxCol = roverGO.AddComponent<BoxCollider>();
        boxCol.size = new Vector3(2f, 1f, 3f);
        boxCol.center = Vector3.zero;
        roverGO.transform.position = new Vector3(0f, 0.5f, 0f);

        controller.EnforceRigidbodySetup();
        rb.useGravity = true;

        // Simular 5 pasos para asentar sobre el suelo
        for (int i = 0; i < 5; i++)
        {
            Physics.Simulate(0.02f);
        }

        float initialZ = roverGO.transform.position.z;

        // Marcha Dos + Frente
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Frente;

        for (int i = 0; i < 10; i++)
        {
            controller.ApplyMovementStep(0.02f);
            Physics.Simulate(0.02f);
        }

        Assert.Greater(roverGO.transform.position.z, initialZ, "El vehículo debe avanzar sobre el suelo sin atascarse por fricción");

        // Marcha Reversa
        float advancedZ = roverGO.transform.position.z;
        controller.CurrentMarcha = Marcha.Reversa;

        // Simular suficientes pasos para desacelerar el avance previo y acelerar en retroceso (inercia suave)
        for (int i = 0; i < 30; i++)
        {
            controller.ApplyMovementStep(0.02f);
            Physics.Simulate(0.02f);
        }

        Assert.Less(roverGO.transform.position.z, advancedZ, "El vehículo debe retroceder sobre el suelo al colocar Reversa");

        Object.DestroyImmediate(groundGO);
    }
}
