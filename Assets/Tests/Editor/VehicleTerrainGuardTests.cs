// Assets/Tests/Editor/VehicleTerrainGuardTests.cs
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S4-05 — Terreno firme y cortante sobre el vehículo: el firme sostiene, el barranco destruye, el escalón
/// pequeño no mata, la roca estorba sin matar, y el filo real coincide con la línea de los sensores.
/// El vehículo de prueba va lejos de SampleScene (z = 600 m) y cada prueba construye su propio suelo.
/// </summary>
public class VehicleTerrainGuardTests
{
    private const float Dt = 0.02f;
    private const float EdgeMargin = 0.1f;
    private static readonly Vector3 VehiclePosition = new Vector3(0f, 0f, 600f);

    private GameObject vehicleGO;
    private Rigidbody body;
    private VehicleMovementController movement;
    private VehicleMovementSettings settings;
    private VehicleTerrainGuard guard;
    private GameObject groundRoot;
    private SimulationMode previousSimulationMode;
    private int destroyedEvents;

    [SetUp]
    public void SetUp()
    {
        TerrainRulesLoader.SetCurrent(TerrainRules.CreateDefault());
        previousSimulationMode = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script;

        vehicleGO = new GameObject("Vehicle_S4-05_Guard_Test");
        vehicleGO.transform.position = VehiclePosition;
        var box = vehicleGO.AddComponent<BoxCollider>();
        box.size = new Vector3(2.4f, 2f, 3.5f);
        box.center = new Vector3(0f, 1f, 0f);
        body = vehicleGO.AddComponent<Rigidbody>();
        body.mass = 800f;
        movement = vehicleGO.AddComponent<VehicleMovementController>();
        settings = ScriptableObject.CreateInstance<VehicleMovementSettings>();
        movement.Settings = settings;
        movement.EnforceRigidbodySetup();
        guard = vehicleGO.AddComponent<VehicleTerrainGuard>();
        destroyedEvents = 0;
        guard.Destroyed += _ => destroyedEvents++;

        groundRoot = new GameObject("Ground_S4-05_Guard_Test");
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
            if (guard.EvaluateTerrain())
            {
                return;
            }

            movement.ApplyMovementStep(Dt);
            Physics.Simulate(Dt);
        }

        guard.EvaluateTerrain();
    }

    private void MoveVehicleTo(Vector3 localPosition)
    {
        vehicleGO.transform.position = VehiclePosition + localPosition;
        Physics.SyncTransforms();
    }

    // ---------------------------------------------------------------- Escenario 1 — Terreno firme transitable

    [Test]
    public void Scenario1_FirmGround_HoldsWhileAdvancingReversingAndTurning()
    {
        AddGround(-100f, 100f, -100f, 100f);

        Drive(Marcha.Dos, DireccionPalanca.Frente, 100);
        Drive(Marcha.Uno, DireccionPalanca.Derecha, 60);
        Drive(Marcha.Reversa, DireccionPalanca.Ninguna, 100);

        Assert.IsFalse(guard.IsDestroyed);
        Assert.AreEqual(0, destroyedEvents);
        Assert.IsTrue(movement.enabled, "El jugador conserva el control");
        Assert.Greater(Vector3.Distance(vehicleGO.transform.position, VehiclePosition), 1f, "El vehículo se desplazó");
    }

    // ---------------------------------------------------------------- Escenario 2 — Caída por barranco

    [Test]
    public void Scenario2_CrossingACliffEdge_DestroysTheVehicleImmediately_AndEndsControl()
    {
        AddGround(-100f, 100f, -100f, 6f); // el suelo termina 6 m delante del centro

        Drive(Marcha.Dos, DireccionPalanca.Frente, 400);

        Assert.IsTrue(guard.IsDestroyed, "Cruzar el filo destruye el vehículo");
        Assert.AreEqual(1, destroyedEvents, "El evento de destrucción se emite una sola vez");
        Assert.IsFalse(movement.enabled, "Fin del control");
        Assert.AreEqual(Marcha.N, movement.CurrentMarcha);
        Assert.IsTrue(body.isKinematic, "El vehículo destruido deja de responder a la física de los mandos");

        float crossed = vehicleGO.transform.position.z - VehiclePosition.z;
        Assert.AreEqual(6f, crossed, 0.25f, "Se destruye justo al cruzar la orilla, no antes ni mucho después");
    }

    [Test]
    public void Scenario2_DestructionIsFinal_EvenIfGroundAppearsAgain()
    {
        MoveVehicleTo(Vector3.zero); // sin suelo

        Assert.IsTrue(guard.EvaluateTerrain());
        AddGround(-100f, 100f, -100f, 100f);
        guard.EvaluateTerrain();
        guard.DestroyByFall();

        Assert.IsTrue(guard.IsDestroyed);
        Assert.AreEqual(1, destroyedEvents);
    }

    // ---------------------------------------------------------------- Escenario 3 — El desnivel pequeño no mata

    [Test]
    public void Scenario3_StepBelowThreshold_IsCrossedWithoutFalling()
    {
        AddGround(-100f, 100f, -100f, 6f);
        AddGround(-100f, 100f, 6f, 100f, topY: -0.5f); // escalón de 0.5 m a 6 m

        Drive(Marcha.Dos, DireccionPalanca.Frente, 300);

        Assert.IsFalse(guard.IsDestroyed, "Un escalón de 0.5 m es terreno transitable");
        Assert.Greater(vehicleGO.transform.position.z - VehiclePosition.z, 12f, "Siguió avanzando tras el escalón");
        Assert.AreEqual(-0.5f, vehicleGO.transform.position.y - VehiclePosition.y, 0.1f, "Bajó al nivel inferior");
    }

    // ---------------------------------------------------------------- Escenario 4 — La roca grande estorba sin matar

    [Test]
    public void Scenario4_Rock_StopsTheVehicle_WithoutDestroyingIt_AndItCanBackOff()
    {
        AddGround(-100f, 100f, -100f, 100f);
        AddRock(new Vector3(0f, 1.5f, 8f), new Vector3(4f, 3f, 2f)); // cara frontal a 7 m

        Drive(Marcha.Dos, DireccionPalanca.Frente, 300);

        float frontOfVehicle = vehicleGO.transform.position.z - VehiclePosition.z + 1.75f;
        Assert.IsFalse(guard.IsDestroyed, "La roca no destruye");
        Assert.LessOrEqual(frontOfVehicle, 7.05f, "No atraviesa la roca");
        Assert.Greater(frontOfVehicle, 6.5f, "Queda detenido frente a ella");

        float stoppedZ = vehicleGO.transform.position.z;
        Drive(Marcha.Reversa, DireccionPalanca.Ninguna, 60);
        Assert.Less(vehicleGO.transform.position.z, stoppedZ - 1f, "Puede retroceder");
    }

    [Test]
    public void Scenario4_HittingARock_FiresImpact_HittingOtherThings_DoesNot()
    {
        AddGround(-100f, 100f, -100f, 100f);
        GameObject rock = AddRock(new Vector3(0f, 1.5f, 8f), new Vector3(4f, 3f, 2f));
        GameObject wall = AddGround(-2f, 2f, 20f, 21f, topY: 3f);
        Collider hit = null;
        int hits = 0;
        guard.ObstacleHit += c => { hit = c; hits++; };

        Assert.IsTrue(guard.HandleCollision(rock.GetComponent<Collider>()));
        Assert.AreSame(rock.GetComponent<Collider>(), hit);
        Assert.IsFalse(guard.HandleCollision(wall.GetComponent<Collider>()), "Solo las rocas obstructoras suenan a Impacto");
        Assert.IsFalse(guard.HandleCollision(null));
        Assert.AreEqual(1, hits);
        Assert.IsFalse(guard.IsDestroyed);
    }

    // ---------------------------------------------------------------- Escenario 5 — El filo real coincide con la línea

    [Test]
    public void Scenario5_LeftSensorLine_IsExactlyWhereTheFallStarts()
    {
        var scanner = vehicleGO.AddComponent<LateralTerrainScanner>();
        AddGround(-10f, 100f, -100f, 100f); // barranco a 10 m a la izquierda

        AssertEveryEdgePointMatchesTheGuard(scanner.Scan());
    }

    [Test]
    public void Scenario5_RearSensorLine_IsExactlyWhereTheFallStarts()
    {
        var scanner = vehicleGO.AddComponent<RearTerrainScanner>();
        scanner.ConfigureCoverage(40f, 70f);
        AddGround(-100f, 100f, -12f, 100f); // barranco a 12 m detrás

        AssertEveryEdgePointMatchesTheGuard(scanner.Scan());
    }

    /// <summary>
    /// Para cada punto de la línea dibujada: un poco antes el centro del vehículo pisa suelo firme y
    /// un poco después el vehículo queda destruido.
    /// </summary>
    private void AssertEveryEdgePointMatchesTheGuard(TerrainEdgeScan scan)
    {
        Assert.IsTrue(scan.HasEdge, "El sensor ve la orilla");
        int[] edgeSamples = Enumerable.Range(0, scan.SampleCount).Where(scan.HasEdgeAt).ToArray();
        Assert.Greater(edgeSamples.Length, 0);

        foreach (int i in edgeSamples)
        {
            Vector2 edge = scan.GetEdgePoint(i);
            Vector2 direction = edge.normalized;
            Vector2 before = edge - direction * EdgeMargin;
            Vector2 after = edge + direction * EdgeMargin;

            Assert.AreEqual(TerrainKind.Firm,
                TerrainGround.Classify(vehicleGO.transform, before.x, before.y, guard.GroundLayers),
                $"Antes de la línea hay suelo (ángulo {scan.GetAngle(i)}°)");
            Assert.AreEqual(TerrainKind.Cliff,
                TerrainGround.Classify(vehicleGO.transform, after.x, after.y, guard.GroundLayers),
                $"Cruzando la línea hay caída (ángulo {scan.GetAngle(i)}°)");
        }

        // El propio vehículo, con su centro en un punto de la línea, cae al cruzarla.
        Vector2 sample = scan.GetEdgePoint(edgeSamples[edgeSamples.Length / 2]);
        Vector2 dir = sample.normalized;

        MoveVehicleTo(new Vector3(sample.x - dir.x * EdgeMargin, 0f, sample.y - dir.y * EdgeMargin));
        Assert.IsFalse(guard.EvaluateTerrain(), "Detenido antes de la línea sigue entero");

        MoveVehicleTo(new Vector3(sample.x + dir.x * EdgeMargin, 0f, sample.y + dir.y * EdgeMargin));
        Assert.IsTrue(guard.EvaluateTerrain(), "Cruzando la línea queda destruido");
    }

    // ---------------------------------------------------------------- Escenario 6 — Reglas constantes

    [Test]
    public void Scenario6_SameDrop_SameOutcome_InDifferentPlaces()
    {
        AddGround(-100f, 100f, -100f, 0f);
        AddGround(-100f, 100f, 0f, 100f, topY: -1.5f);

        foreach (float x in new[] { -60f, -10f, 35f, 80f })
        {
            MoveVehicleTo(new Vector3(x, 0f, -EdgeMargin));
            Assert.IsFalse(guard.EvaluateTerrain(), $"x = {x}: antes del filo");
        }

        MoveVehicleTo(new Vector3(42f, 0f, EdgeMargin));
        Assert.IsTrue(guard.EvaluateTerrain(), "Cruzando el mismo filo en otro punto");
    }

    // ---------------------------------------------------------------- Escenario 7 — Umbral ajustable y compartido

    [Test]
    public void Scenario7_LoweringTheThreshold_ChangesTheWorldAndTheSensorsTogether()
    {
        var scanner = vehicleGO.AddComponent<LateralTerrainScanner>();
        AddGround(-10f, 100f, -100f, 100f);
        AddGround(-100f, -10f, -100f, 100f, topY: -0.5f); // escalón de 0.5 m a la izquierda

        Assert.IsFalse(scanner.Scan().HasEdge, "Con 1 m, el escalón no es barranco para el sensor");
        MoveVehicleTo(new Vector3(-12f, 0f, 0f));
        Assert.IsFalse(guard.EvaluateTerrain(), "…ni para el mundo");

        TerrainRulesLoader.SetCurrent(new TerrainRules { cliffDropThreshold = 0.4f });
        MoveVehicleTo(Vector3.zero);
        Assert.IsTrue(scanner.Scan().HasEdge, "Con 0.4 m el sensor dibuja la orilla");
        MoveVehicleTo(new Vector3(-12f, 0f, 0f));
        Assert.IsTrue(guard.EvaluateTerrain(), "…y el mundo la respeta");
    }

    // ---------------------------------------------------------------- Escena

    [Test]
    public void SampleScene_RoverVehicleHasTheTerrainGuard()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

        var vehicle = GameObject.Find("Rover_Vehicle");
        Assert.IsNotNull(vehicle, "Rover_Vehicle debe existir en SampleScene");
        Assert.IsNotNull(vehicle.GetComponent<VehicleTerrainGuard>(), "Rover_Vehicle necesita VehicleTerrainGuard (S4-05)");
        Assert.IsNotNull(vehicle.GetComponent<LateralTerrainScanner>());
        Assert.IsNotNull(vehicle.GetComponent<RearTerrainScanner>());
    }
}
