using NUnit.Framework;
using UnityEngine;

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

        Object.DestroyImmediate(settings);
        Object.DestroyImmediate(roverGO);
    }

    [Test]
    public void AwakeEnforcesRotationConstraintsAndInterpolation()
    {
        controller.EnforceRigidbodySetup();

        Assert.IsTrue((rb.constraints & RigidbodyConstraints.FreezeRotationX) != 0);
        Assert.IsTrue((rb.constraints & RigidbodyConstraints.FreezeRotationZ) != 0);
        Assert.AreEqual(RigidbodyInterpolation.Interpolate, rb.interpolation);
        Assert.AreEqual(CollisionDetectionMode.ContinuousDynamic, rb.collisionDetectionMode);
        Assert.IsFalse(rb.isKinematic);
    }

    [Test]
    public void Scenario1_MarchaDosAndFrenteAcceleratesForward()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Frente;

        controller.ApplyMovementStep(0.02f);
        Physics.Simulate(0.02f);

        Assert.Greater(rb.linearVelocity.z, 0f);
        Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f);
    }

    [Test]
    public void Scenario1_MarchaDosAndDetrasAcceleratesBackward()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Detras;

        controller.ApplyMovementStep(0.02f);
        Physics.Simulate(0.02f);

        Assert.Less(rb.linearVelocity.z, 0f);
        Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f);
    }

    [Test]
    public void Scenario1_MarchaDosAndDerechaAppliesPositiveAngularVelocity()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Derecha;

        controller.ApplyMovementStep(0.02f);
        Physics.Simulate(0.02f);

        Assert.Greater(rb.angularVelocity.y, 0f);
        Assert.AreEqual(0f, rb.linearVelocity.z, 1e-4f);
    }

    [Test]
    public void Scenario1_MarchaDosAndIzquierdaAppliesNegativeAngularVelocity()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Izquierda;

        controller.ApplyMovementStep(0.02f);
        Physics.Simulate(0.02f);

        Assert.Less(rb.angularVelocity.y, 0f);
        Assert.AreEqual(0f, rb.linearVelocity.z, 1e-4f);
    }

    [Test]
    public void Scenario2_MarchaReversaMovesBackwardRegardlessOfDirectionLever()
    {
        controller.CurrentMarcha = Marcha.Reversa;
        controller.CurrentDirection = DireccionPalanca.Frente;

        controller.ApplyMovementStep(0.02f);
        Physics.Simulate(0.02f);

        Assert.Less(rb.linearVelocity.z, 0f);
        Assert.AreEqual(0f, rb.angularVelocity.y, 1e-4f);
    }

    [Test]
    public void MarchaNProducesZeroLinearForceAndZeroTorque()
    {
        controller.CurrentMarcha = Marcha.N;
        controller.CurrentDirection = DireccionPalanca.Frente;

        controller.ApplyMovementStep(0.02f);
        Physics.Simulate(0.02f);

        Assert.AreEqual(0f, rb.linearVelocity.sqrMagnitude, 1e-4f);
        Assert.AreEqual(0f, rb.angularVelocity.sqrMagnitude, 1e-4f);
    }

    [Test]
    public void LateralVelocityIsDampedImmediately()
    {
        controller.CurrentMarcha = Marcha.Dos;
        controller.CurrentDirection = DireccionPalanca.Frente;
        rb.linearVelocity = new Vector3(5f, 0f, 0f); // Lateral velocity to be damped

        controller.ApplyMovementStep(0.02f);
        Physics.Simulate(0.02f);

        Assert.Less(Mathf.Abs(rb.linearVelocity.x), 5f);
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

        // Set initial positions
        interactable.SetOffset(0.1f);
        gearSnapper.SnapOnRelease(); // Notch 3 = Marcha.Dos
        dirCtrl.SetDirection(DireccionPalanca.Frente);

        controller.BindLevers(gearCtrl, dirCtrl);

        Assert.AreEqual(Marcha.Dos, controller.CurrentMarcha);
        Assert.AreEqual(DireccionPalanca.Frente, controller.CurrentDirection);

        // Test updating direction through event
        dirCtrl.SetDirection(DireccionPalanca.Derecha);
        Assert.AreEqual(DireccionPalanca.Derecha, controller.CurrentDirection);

        // Test updating gear through event
        interactable.SetOffset(0.2f);
        gearSnapper.SnapOnRelease(); // Notch 4 = Marcha.Tres
        Assert.AreEqual(Marcha.Tres, controller.CurrentMarcha);

        Object.DestroyImmediate(gearGO);
        Object.DestroyImmediate(dirGO);
    }
}
