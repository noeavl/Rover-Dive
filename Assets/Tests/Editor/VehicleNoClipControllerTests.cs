// Assets/Tests/Editor/VehicleNoClipControllerTests.cs
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Modo no-clip del vehículo: al entrar se congela la física, se desactivan los colisionadores, se
/// ocultan paredes y pantallas, y se pausan energía/oxígeno/guardia; al salir se restaura todo el
/// snapshot, se desincrusta y se anulan las velocidades residuales.
/// </summary>
public class VehicleNoClipControllerTests
{
    private GameObject vehicleGO;
    private GameObject seatGO;
    private GameObject cameraGO;
    private GameObject wallGO;
    private GameObject floorGO;
    private GameObject screenGO;

    private Renderer wallRenderer;
    private Renderer floorRenderer;
    private Renderer screenRenderer;

    private Rigidbody body;
    private BoxCollider box;
    private VehicleMovementController movement;
    private VehicleEnergyController energy;
    private VehicleOxygenController oxygen;
    private VehicleTerrainGuard guard;
    private CabinCameraLook look;
    private VehicleNoClipController noClip;

    [SetUp]
    public void SetUp()
    {
        vehicleGO = new GameObject("Vehicle_NoClip_Test");
        vehicleGO.transform.position = new Vector3(0f, 5f, 0f);

        body = vehicleGO.AddComponent<Rigidbody>();
        body.isKinematic = false;
        body.useGravity = true;
        body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

        box = vehicleGO.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 1f, 0f);
        box.size = new Vector3(2.4f, 2f, 3.5f);

        movement = vehicleGO.AddComponent<VehicleMovementController>();

        energy = vehicleGO.AddComponent<VehicleEnergyController>();
        var energySettings = ScriptableObject.CreateInstance<VehicleEnergySettings>();
        energy.Settings = energySettings;
        energy.Initialize();

        oxygen = vehicleGO.AddComponent<VehicleOxygenController>();
        guard = vehicleGO.AddComponent<VehicleTerrainGuard>();

        seatGO = new GameObject("PlayerSeat");
        seatGO.transform.SetParent(vehicleGO.transform, false);
        seatGO.transform.localPosition = new Vector3(0f, 1f, 0f);

        cameraGO = new GameObject("Main Camera");
        cameraGO.transform.SetParent(seatGO.transform, false);
        cameraGO.AddComponent<Camera>();
        look = cameraGO.AddComponent<CabinCameraLook>();

        wallGO = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wallGO.name = "TestWall_0";
        Object.DestroyImmediate(wallGO.GetComponent<Collider>());
        wallGO.transform.SetParent(seatGO.transform, true);
        wallRenderer = wallGO.GetComponent<Renderer>();

        floorGO = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floorGO.name = "TestCabin_Floor";
        Object.DestroyImmediate(floorGO.GetComponent<Collider>());
        floorGO.transform.SetParent(seatGO.transform, true);
        floorRenderer = floorGO.GetComponent<Renderer>();

        screenGO = GameObject.CreatePrimitive(PrimitiveType.Cube);
        screenGO.name = "SensorScreen_Frente";
        screenGO.transform.SetParent(seatGO.transform, true);
        screenGO.AddComponent<SensorScreen>();
        screenRenderer = screenGO.GetComponent<Renderer>();

        noClip = vehicleGO.AddComponent<VehicleNoClipController>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(vehicleGO);
    }

    private static void InvokeUpdate(MonoBehaviour target)
    {
        MethodInfo update = target.GetType().GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
        update.Invoke(target, null);
    }

    [Test]
    public void EnterNoClip_FreezesPhysicsDisablesCollidersAndHidesCabin()
    {
        noClip.EnterNoClip();

        Assert.IsTrue(noClip.IsActive);
        Assert.IsTrue(body.isKinematic, "El Rigidbody debe quedar cinemático.");
        Assert.IsFalse(body.useGravity, "Sin gravedad durante el vuelo.");
        Assert.IsFalse(box.enabled, "El colisionador del chasis debe desactivarse.");
        Assert.IsFalse(screenGO.GetComponent<Collider>().enabled, "Los colisionadores hijos (pantallas) también se desactivan.");
        Assert.IsFalse(wallRenderer.enabled, "La pared debe ocultarse.");
        Assert.IsFalse(floorRenderer.enabled, "El piso debe ocultarse.");
        Assert.IsFalse(screenRenderer.enabled, "La pantalla debe ocultarse.");
    }

    [Test]
    public void EnterNoClip_SuspendsMovementCameraGuardAndConsumption()
    {
        noClip.EnterNoClip();

        Assert.IsTrue(movement.ExternalControlActive);
        Assert.IsTrue(look.NoClipActive);
        Assert.IsTrue(guard.Suspended);
        Assert.IsTrue(energy.ConsumptionPaused);
        Assert.IsTrue(oxygen.ConsumptionPaused);
    }

    [Test]
    public void ExitNoClip_RestoresPhysicsAndShowsCabin()
    {
        noClip.EnterNoClip();
        noClip.ExitNoClip();

        Assert.IsFalse(noClip.IsActive);
        Assert.IsFalse(body.isKinematic, "El Rigidbody debe volver a ser dinámico.");
        Assert.IsTrue(body.useGravity, "La gravedad debe restablecerse.");
        Assert.IsTrue(box.enabled, "El colisionador del chasis debe reactivarse.");
        Assert.IsTrue(screenGO.GetComponent<Collider>().enabled);
        Assert.IsTrue(wallRenderer.enabled, "La pared debe reaparecer.");
        Assert.IsTrue(floorRenderer.enabled);
        Assert.IsTrue(screenRenderer.enabled);
    }

    [Test]
    public void ExitNoClip_ResumesSystems()
    {
        noClip.EnterNoClip();
        noClip.ExitNoClip();

        Assert.IsFalse(movement.ExternalControlActive);
        Assert.IsFalse(look.NoClipActive);
        Assert.IsFalse(guard.Suspended);
        Assert.IsFalse(energy.ConsumptionPaused);
        Assert.IsFalse(oxygen.ConsumptionPaused);
    }

    [Test]
    public void ExitNoClip_ZeroesResidualVelocity()
    {
        noClip.EnterNoClip();
        body.linearVelocity = new Vector3(3f, 4f, 5f);
        body.angularVelocity = new Vector3(1f, 2f, 3f);

        noClip.ExitNoClip();

        Assert.AreEqual(0f, body.linearVelocity.magnitude, 1e-4f, "La velocidad lineal residual debe anularse.");
        Assert.AreEqual(0f, body.angularVelocity.magnitude, 1e-4f, "La velocidad angular residual debe anularse.");
    }

    [Test]
    public void EnterNoClip_PausesEnergyDrainInUpdate()
    {
        movement.CurrentMarcha = Marcha.Tres;
        movement.CurrentDirection = DireccionPalanca.Frente;
        float before = energy.CurrentEnergy;

        noClip.EnterNoClip();
        InvokeUpdate(energy);

        Assert.AreEqual(before, energy.CurrentEnergy, 1e-3f, "El consumo por marcha no debe correr en no-clip.");
    }

    [Test]
    public void ExitNoClip_DepenetratesFromOverlappingGeometry()
    {
        GameObject obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obstacle.name = "Obstacle_Test";
        obstacle.transform.position = new Vector3(0f, 1f, 0f);
        obstacle.transform.localScale = new Vector3(4f, 4f, 4f);

        try
        {
            noClip.EnterNoClip();

            // Mover el vehículo dentro del obstáculo mientras está en no-clip.
            vehicleGO.transform.position = new Vector3(0f, 0f, 0f);
            body.position = vehicleGO.transform.position;

            noClip.ExitNoClip();
            Physics.SyncTransforms();

            Vector3 center = vehicleGO.transform.TransformPoint(box.center);
            Vector3 halfExtents = Vector3.Scale(box.size, vehicleGO.transform.lossyScale) * 0.5f;
            Collider[] overlaps = Physics.OverlapBox(center, halfExtents, vehicleGO.transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            bool foreignOverlap = overlaps.Any(c => c != null && !c.transform.IsChildOf(vehicleGO.transform));

            Assert.IsFalse(foreignOverlap, "Al salir, el vehículo debe desincrustarse de la geometría.");
        }
        finally
        {
            Object.DestroyImmediate(obstacle);
        }
    }

    [Test]
    public void ToggleNoClip_AlternatesTheMode()
    {
        noClip.ToggleNoClip();
        Assert.IsTrue(noClip.IsActive);

        noClip.ToggleNoClip();
        Assert.IsFalse(noClip.IsActive);
    }

    [Test]
    public void EnterAndExitAreIdempotent()
    {
        noClip.EnterNoClip();
        Assert.DoesNotThrow(() => noClip.EnterNoClip());
        noClip.ExitNoClip();
        Assert.DoesNotThrow(() => noClip.ExitNoClip());
        Assert.IsFalse(noClip.IsActive);
    }
}