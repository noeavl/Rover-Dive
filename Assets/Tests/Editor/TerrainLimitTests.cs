// Assets/Tests/Editor/TerrainLimitTests.cs
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Cierre S6 — El borde del suelo firme detiene al vehículo (función pura + clamp del paso motriz).
/// <para>
/// El filo del terreno firme frena el paso motriz antes de que la huella se salga del suelo, sin tocar el
/// giro, y solo el barranco bloquea: las rocas las resuelve la física, que ya detiene al vehículo frente a
/// ellas. El arnés no monta <see cref="VehicleTerrainGuard"/>: la parada la hereda el propio
/// <c>ApplyMovementStep</c> (decisión R8 del controlador).
/// </para>
/// </summary>
public class TerrainLimitTests
{
    private const float Dt = 0.02f;
    private static readonly Vector3 VehiclePosition = new Vector3(0f, 0f, 600f);

    private GameObject vehicleGO;
    private BoxCollider chassis;
    private Rigidbody body;
    private VehicleMovementController movement;
    private VehicleMovementSettings settings;
    private GameObject groundRoot;
    private SimulationMode previousSimulationMode;

    [SetUp]
    public void SetUp()
    {
        TerrainRulesLoader.SetCurrent(TerrainRules.CreateDefault());
        previousSimulationMode = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script;

        vehicleGO = new GameObject("Vehicle_TerrainLimit_Test");
        vehicleGO.transform.position = VehiclePosition;
        chassis = vehicleGO.AddComponent<BoxCollider>();
        // Caja del chasis de producción (3.68 × 4.28, DirectionLeverBuilder.cs:302-304); media huella: 1.84 × 1 × 2.14.
        chassis.size = new Vector3(3.68f, 2.0f, 4.28f);
        chassis.center = new Vector3(0f, 1f, 0f);
        body = vehicleGO.AddComponent<Rigidbody>();
        body.mass = 800f;
        movement = vehicleGO.AddComponent<VehicleMovementController>();
        settings = ScriptableObject.CreateInstance<VehicleMovementSettings>();
        movement.Settings = settings;
        movement.EnforceRigidbodySetup();

        groundRoot = new GameObject("Ground_TerrainLimit_Test");
        groundRoot.transform.SetPositionAndRotation(VehiclePosition, Quaternion.identity);
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        Physics.simulationMode = previousSimulationMode;
        TerrainRulesLoader.SetCurrent(null);
        if (groundRoot != null) Object.DestroyImmediate(groundRoot);
        if (vehicleGO != null) Object.DestroyImmediate(vehicleGO);
        if (settings != null) Object.DestroyImmediate(settings);
    }

    private GameObject AddGround(float xMin, float xMax, float zMin, float zMax, float topY = 0f)
    {
        GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        slab.name = "Ground_" + groundRoot.transform.childCount;
        slab.transform.SetParent(groundRoot.transform, false);
        slab.transform.localPosition = new Vector3((xMin + xMax) * 0.5f, topY - 0.5f, (zMin + zMax) * 0.5f);
        slab.transform.localScale = new Vector3(xMax - xMin, 1f, zMax - zMin);
        Physics.SyncTransforms();
        return slab;
    }

    private GameObject AddRock(Vector3 localCenter, Vector3 size)
    {
        GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rock.name = "Rock_" + groundRoot.transform.childCount;
        rock.transform.SetParent(groundRoot.transform, false);
        rock.transform.localPosition = localCenter;
        rock.transform.localScale = size;
        rock.AddComponent<TerrainObstacle>();
        Physics.SyncTransforms();
        return rock;
    }

    /// <summary>Simula <paramref name="steps"/> pasos de física con la marcha y dirección indicadas.</summary>
    private void Drive(Marcha marcha, DireccionPalanca direction, int steps)
    {
        movement.CurrentMarcha = marcha;
        movement.CurrentDirection = direction;
        for (int i = 0; i < steps; i++)
        {
            movement.ApplyMovementStep(Dt);
            Physics.Simulate(Dt);
        }
    }

    /// <summary>Avance longitudinal del vehículo respecto de su posición inicial.</summary>
    private float TraveledZ => vehicleGO.transform.position.z - VehiclePosition.z;

    // ---------------------------------------------------------------- El borde detiene y permite retroceder

    [Test]
    public void TowardTheEdge_StopsBeforeTheEdge_AndReverses()
    {
        AddGround(-100f, 100f, -100f, 6f); // plataforma que termina 6 m delante del centro del vehículo
        Drive(Marcha.Dos, DireccionPalanca.Frente, 400);

        float bumper = vehicleGO.transform.position.z - VehiclePosition.z + chassis.size.z * 0.5f; // mitad del chasis
        Assert.LessOrEqual(bumper, 6f + 0.05f, "El parachoques no pasa el borde");
        Assert.Greater(bumper, 4.5f, "Llegó hasta el límite, no se quedó quieto antes");

        float stopped = vehicleGO.transform.position.z;
        Drive(Marcha.Reversa, DireccionPalanca.Ninguna, 60);
        Assert.Less(vehicleGO.transform.position.z, stopped - 1f, "Puede retroceder");
    }

    // ---------------------------------------------------------------- El escalón pequeño no es un límite

    [Test]
    public void StepDownOfHalfAMetre_IsNotALimit()
    {
        AddGround(-100f, 100f, -100f, 6f);
        AddGround(-100f, 100f, 6f, 100f, topY: -0.5f); // escalón de 0.5 m: por debajo del umbral de barranco

        Drive(Marcha.Dos, DireccionPalanca.Frente, 300);

        Assert.Greater(TraveledZ, 8f, "Un desnivel por debajo del umbral no es un límite: el vehículo lo atraviesa");
        Assert.IsFalse(movement.BlockedByLimitThisStep, "Un escalón de medio metro no bloquea el paso motriz");
    }

    // ---------------------------------------------------------------- Sin velocidad no hay huella que sacar

    [Test]
    public void InPlace_WithoutVelocity_DoesNotBlock()
    {
        AddGround(-100f, 100f, -100f, 6f);

        Assert.IsFalse(
            TerrainLimit.Blocks(vehicleGO.transform, chassis, Vector3.zero, ~0),
            "Sin velocidad horizontal no hay huella que sacar del terreno firme");

        // Una velocidad diminuta sigue contando como reposo.
        Assert.IsFalse(
            TerrainLimit.Blocks(vehicleGO.transform, chassis, new Vector3(0f, 0f, 1e-4f), ~0),
            "Una velocidad despreciable no debe bloquear");
    }

    // ---------------------------------------------------------------- La roca no es un límite: la física la resuelve

    [Test]
    public void Rock_IsNotALimit_PhysicsStopsIt()
    {
        AddGround(-100f, 100f, -100f, 100f);
        AddRock(new Vector3(0f, 1.5f, 8f), new Vector3(4f, 3f, 2f)); // cara frontal a 7 m

        Drive(Marcha.Dos, DireccionPalanca.Frente, 300);

        float frontOfVehicle = vehicleGO.transform.position.z - VehiclePosition.z + chassis.size.z * 0.5f;
        Assert.LessOrEqual(frontOfVehicle, 7.05f, "No atraviesa la roca");
        Assert.Greater(frontOfVehicle, 6.5f, "La física lo detiene frente a ella");
        Assert.IsFalse(movement.BlockedByLimitThisStep, "Blocks nunca trata la roca como borde del terreno");

        float stopped = vehicleGO.transform.position.z;
        Drive(Marcha.Reversa, DireccionPalanca.Ninguna, 60);
        Assert.Less(vehicleGO.transform.position.z, stopped - 1f, "Puede retroceder tras la roca");
    }
}
