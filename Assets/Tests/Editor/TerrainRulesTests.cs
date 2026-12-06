// Assets/Tests/Editor/TerrainRulesTests.cs
using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S4-05 — Reglas únicas del terreno: umbral de barranco compartido, ajustable sin recompilar
/// (Escenario 7) y definidor único de terreno firme / barranco (Escenarios 1, 3 y 6).
/// </summary>
public class TerrainRulesTests
{
    private static readonly Vector3 VehiclePosition = new Vector3(-300f, 0f, 0f);

    private string tempDir;
    private GameObject vehicleGO;
    private GameObject groundRoot;

    [SetUp]
    public void SetUp()
    {
        TerrainRulesLoader.SetCurrent(TerrainRules.CreateDefault());
        tempDir = Path.Combine(Path.GetTempPath(), "RoverDive_S4-05_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        vehicleGO = new GameObject("Vehicle_S4-05_Rules_Test");
        vehicleGO.transform.position = VehiclePosition;
        var body = vehicleGO.AddComponent<BoxCollider>();
        body.size = new Vector3(2.4f, 2f, 3.5f);
        body.center = new Vector3(0f, 1f, 0f);

        groundRoot = new GameObject("Ground_S4-05_Rules_Test");
        groundRoot.transform.SetPositionAndRotation(VehiclePosition, Quaternion.identity);
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        TerrainRulesLoader.SetCurrent(null);
        if (groundRoot != null) Object.DestroyImmediate(groundRoot);
        if (vehicleGO != null) Object.DestroyImmediate(vehicleGO);
        if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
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

    // ---------------------------------------------------------------- Reglas y JSON (Escenario 7)

    [Test]
    public void DefaultRules_UseTheOneMeterReferenceThreshold()
    {
        TerrainRules rules = TerrainRules.CreateDefault();

        Assert.AreEqual(1f, rules.cliffDropThreshold, 1e-4f);
        Assert.IsFalse(rules.IsCliffDrop(0.99f), "Por debajo del umbral es terreno firme");
        Assert.IsTrue(rules.IsCliffDrop(1f), "Igual al umbral ya es barranco");
        Assert.IsTrue(rules.IsCliffDrop(5f));
    }

    [Test]
    public void ShippedJson_DefinesTheOneMeterThreshold()
    {
        TerrainRules rules = TerrainRulesLoader.LoadRules();

        Assert.AreEqual(1f, rules.cliffDropThreshold, 1e-4f,
            "StreamingAssets/Config/Vehicle/Terreno.json debe traer el umbral de referencia");
    }

    [Test]
    public void Loader_ReadsACustomThresholdWithoutRecompiling()
    {
        File.WriteAllText(TerrainRulesLoader.GetConfigJsonPath(tempDir),
            "{ \"cliffDropThreshold\": 2.5, \"probeHeight\": 4.0, \"probeDepth\": 40.0 }");

        TerrainRules rules = TerrainRulesLoader.LoadRules(tempDir);

        Assert.AreEqual(2.5f, rules.cliffDropThreshold, 1e-4f);
        Assert.AreEqual(4f, rules.probeHeight, 1e-4f);
        Assert.AreEqual(40f, rules.probeDepth, 1e-4f);
    }

    [Test]
    public void Loader_MissingOrCorruptFile_FallsBackToDefaults()
    {
        Assert.AreEqual(1f, TerrainRulesLoader.LoadRules(tempDir).cliffDropThreshold, 1e-4f, "Sin archivo");

        File.WriteAllText(TerrainRulesLoader.GetConfigJsonPath(tempDir), "{ esto no es json");
        Assert.AreEqual(1f, TerrainRulesLoader.LoadRules(tempDir).cliffDropThreshold, 1e-4f, "JSON corrupto");
    }

    [Test]
    public void Loader_ImpossibleValues_AreSanitized()
    {
        File.WriteAllText(TerrainRulesLoader.GetConfigJsonPath(tempDir),
            "{ \"cliffDropThreshold\": -3.0, \"probeHeight\": 0.0, \"probeDepth\": 0.0 }");

        TerrainRules rules = TerrainRulesLoader.LoadRules(tempDir);

        Assert.AreEqual(TerrainRules.DefaultCliffDropThreshold, rules.cliffDropThreshold, 1e-4f);
        Assert.Greater(rules.probeHeight, 0f);
        Assert.Greater(rules.probeDepth, rules.cliffDropThreshold);
    }

    [Test]
    public void SaveAndReload_RoundTripsTheRules()
    {
        TerrainRulesLoader.SaveRules(new TerrainRules { cliffDropThreshold = 1.75f }, tempDir);

        TerrainRules reloaded = TerrainRulesLoader.Reload(tempDir);

        Assert.AreEqual(1.75f, reloaded.cliffDropThreshold, 1e-4f);
        Assert.AreSame(reloaded, TerrainRulesLoader.Current, "Reload deja vigentes las reglas leídas");
    }

    [Test]
    public void BothScanners_ExposeTheSharedThreshold()
    {
        var left = vehicleGO.AddComponent<LateralTerrainScanner>();
        var rear = vehicleGO.AddComponent<RearTerrainScanner>();

        TerrainRulesLoader.SetCurrent(new TerrainRules { cliffDropThreshold = 0.6f });

        Assert.AreEqual(0.6f, left.DropThreshold, 1e-4f);
        Assert.AreEqual(0.6f, rear.DropThreshold, 1e-4f);
    }

    // ---------------------------------------------------------------- Definidor único (Escenarios 1, 3, 6)

    [Test]
    public void FlatGround_IsFirm()
    {
        AddGround(-50f, 50f, -50f, 50f);

        Assert.AreEqual(TerrainKind.Firm, TerrainGround.Classify(vehicleGO.transform, 0f, 0f, ~0));
        Assert.AreEqual(TerrainKind.Firm, TerrainGround.Classify(vehicleGO.transform, 20f, -20f, ~0));
    }

    [Test]
    public void StepBelowThreshold_IsFirm_DropAtOrAboveThreshold_IsCliff()
    {
        AddGround(-50f, 0f, -50f, 50f, topY: -0.5f);
        AddGround(0f, 10f, -50f, 50f, topY: -1f);

        Assert.AreEqual(TerrainKind.Firm, TerrainGround.Classify(vehicleGO.transform, -5f, 0f, ~0), "Escalón de 0.5 m");
        Assert.AreEqual(TerrainKind.Cliff, TerrainGround.Classify(vehicleGO.transform, 5f, 0f, ~0), "Desnivel de 1 m");
        Assert.AreEqual(TerrainKind.Cliff, TerrainGround.Classify(vehicleGO.transform, 20f, 0f, ~0), "Sin suelo");
    }

    [Test]
    public void SameAccident_SameResult_AnywhereInTheWorld()
    {
        AddGround(-50f, 50f, -50f, 0f);
        AddGround(-50f, 50f, 0f, 50f, topY: -1.2f);

        foreach (float offset in new[] { -20f, 0f, 20f })
        {
            vehicleGO.transform.position = VehiclePosition + new Vector3(offset, 0f, 0f);
            Physics.SyncTransforms();
            for (float x = -20f; x <= 20f; x += 10f)
            {
                Assert.AreEqual(TerrainKind.Firm, TerrainGround.Classify(vehicleGO.transform, x, -2f, ~0));
                Assert.AreEqual(TerrainKind.Cliff, TerrainGround.Classify(vehicleGO.transform, x, 2f, ~0));
            }
        }

        // Mismo accidente desplazado y girado: misma clasificación relativa a la orilla.
        groundRoot.transform.SetPositionAndRotation(VehiclePosition + new Vector3(0f, 0f, 500f), Quaternion.Euler(0f, 90f, 0f));
        vehicleGO.transform.SetPositionAndRotation(VehiclePosition + new Vector3(0f, 0f, 500f), Quaternion.Euler(0f, 90f, 0f));
        Physics.SyncTransforms();
        Assert.AreEqual(TerrainKind.Firm, TerrainGround.Classify(vehicleGO.transform, 0f, -2f, ~0));
        Assert.AreEqual(TerrainKind.Cliff, TerrainGround.Classify(vehicleGO.transform, 0f, 2f, ~0));
    }

    [Test]
    public void VehicleOwnColliders_AndDynamicBodies_AreNotGround()
    {
        // Sin suelo: el chasis del vehículo y un foco dinámico bajo el punto no cuentan como terreno.
        var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        lamp.transform.position = VehiclePosition + new Vector3(0f, 1.5f, 0f);
        lamp.AddComponent<Rigidbody>().useGravity = false;
        Physics.SyncTransforms();

        try
        {
            Assert.AreEqual(TerrainKind.Cliff, TerrainGround.Classify(vehicleGO.transform, 0f, 0f, ~0));
        }
        finally
        {
            Object.DestroyImmediate(lamp);
        }
    }

    [Test]
    public void RockTop_CountsAsFirmGround()
    {
        AddGround(-50f, 50f, -50f, 50f);
        GameObject rock = AddGround(4f, 6f, -1f, 1f, topY: 1.5f);
        rock.AddComponent<TerrainObstacle>();

        Assert.AreEqual(TerrainKind.Firm, TerrainGround.Classify(vehicleGO.transform, 5f, 0f, ~0));
    }

    [Test]
    public void TerrainObstacle_WithDynamicBody_BecomesImmovable()
    {
        var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Rigidbody rockBody = rock.AddComponent<Rigidbody>();
        try
        {
            rock.AddComponent<TerrainObstacle>().EnsureImmovable();

            Assert.IsTrue(rockBody.isKinematic, "El vehículo no puede empujar una roca");
            Assert.IsTrue(TerrainObstacle.IsObstacle(rock.GetComponent<Collider>()));
        }
        finally
        {
            Object.DestroyImmediate(rock);
        }
    }

    [Test]
    public void ClassifyDetailed_RockCollider_IsObstacle_NotFirm()
    {
        var vehicle = new GameObject("V_ClassifyDetailed").transform;
        vehicle.position = new Vector3(400f, 0f, 0f);
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.transform.position = new Vector3(400f, -0.5f, 0f);
        ground.transform.localScale = new Vector3(50f, 1f, 50f);
        var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rock.transform.position = new Vector3(405f, 0.5f, 0f);
        rock.transform.localScale = new Vector3(1f, 1f, 1f);
        rock.AddComponent<TerrainObstacle>();
        Physics.SyncTransforms();
        try
        {
            Assert.AreEqual(TerrainKind.Obstacle, TerrainGround.ClassifyDetailed(vehicle, 5f, 0f, ~0, null));
            Assert.AreEqual(TerrainKind.Firm, TerrainGround.ClassifyDetailed(vehicle, 0f, 0f, ~0, null));
        }
        finally { Object.DestroyImmediate(rock); Object.DestroyImmediate(ground); Object.DestroyImmediate(vehicle.gameObject); }
    }

    [Test]
    public void ClassifyDetailed_TallRockContainingTheProbeOrigin_IsStillAnObstacle()
    {
        // Los peñascos del Nivel 2 miden 4.5 m de alto y el sondeo arranca a probeHeight = 3.0 m
        // (Terreno.json): el rayo nace DENTRO de la roca, y un rayo que arranca dentro de un collider no lo
        // reporta. Sin esta comprobación la piedra se clasificaba como suelo firme y los sensores dibujaban
        // el camino libre justo donde había una roca.
        var vehicle = new GameObject("V_TallRock").transform;
        vehicle.position = new Vector3(400f, 0f, 0f);
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.transform.position = new Vector3(400f, -0.5f, 0f);
        ground.transform.localScale = new Vector3(50f, 1f, 50f);
        var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rock.transform.position = new Vector3(405f, 2.25f, 0f);          // 0 → 4.5 m: contiene el origen
        rock.transform.localScale = new Vector3(7.5f, 4.5f, 7.5f);
        rock.AddComponent<TerrainObstacle>();
        Physics.SyncTransforms();
        try
        {
            Assert.AreEqual(TerrainKind.Obstacle, TerrainGround.ClassifyDetailed(vehicle, 5f, 0f, ~0, null),
                "Una roca más alta que probeHeight sigue siendo obstáculo, no suelo firme");
        }
        finally { Object.DestroyImmediate(rock); Object.DestroyImmediate(ground); Object.DestroyImmediate(vehicle.gameObject); }
    }

    [Test]
    public void ClassifyDetailed_Cliff_IsCliff_NotObstacle()
    {
        var vehicle = new GameObject("V_ClassifyCliff").transform;
        vehicle.position = new Vector3(400f, 0f, 0f);
        // Sin suelo bajo el punto: barranco.
        Physics.SyncTransforms();
        try
        {
            Assert.AreEqual(TerrainKind.Cliff, TerrainGround.ClassifyDetailed(vehicle, 50f, 0f, ~0, null));
        }
        finally { Object.DestroyImmediate(vehicle.gameObject); }
    }

    [Test]
    public void ClassifyDetailed_ElevatedCrossbar_IsObstacle_NotFirm()
    {
        var vehicle = new GameObject("V_Crossbar").transform;
        vehicle.position = new Vector3(400f, 0f, 0f);
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.transform.position = new Vector3(400f, -0.5f, 0f);
        ground.transform.localScale = new Vector3(50f, 1f, 50f);
        // Viga horizontal elevada (1.15–1.45 m), sin TerrainObstacle.
        var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bar.transform.position = new Vector3(405f, 1.3f, 0f);
        bar.transform.localScale = new Vector3(4f, 0.3f, 0.3f);
        Physics.SyncTransforms();
        try
        {
            Assert.AreEqual(TerrainKind.Obstacle, TerrainGround.ClassifyDetailed(vehicle, 5f, 0f, ~0, null),
                "La viga elevada es obstáculo, no suelo firme");
            Assert.AreEqual(TerrainKind.Firm, TerrainGround.ClassifyDetailed(vehicle, 0f, 0f, ~0, null));
        }
        finally { Object.DestroyImmediate(bar); Object.DestroyImmediate(ground); Object.DestroyImmediate(vehicle.gameObject); }
    }
}
