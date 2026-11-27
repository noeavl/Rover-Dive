// Assets/Tests/Editor/LevelThreatsTests.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S5-07 — El monstruo y La Roca viven en el nivel 2 y el Sensor Trasero los delata: el monstruo real se
/// coloca solo en la Misión 2 desde su JSON, los puntos de Atracción naturales compiten con el vehículo,
/// La Roca sigue integrada como objetivo, el marcador azul se engancha al monstruo real y todo se calibra
/// desde la configuración del nivel.
/// </summary>
public class LevelThreatsTests
{
    private readonly List<GameObject> spawned = new List<GameObject>();
    private HashSet<AttractionBody> registryBefore;
    private string tempDir;

    [SetUp]
    public void SetUp()
    {
        AttractionSystemConfig.Current = AttractionSystemConfig.CreateDefault();
        registryBefore = new HashSet<AttractionBody>(AttractionRegistry.All);
        foreach (MonsterController stray in Object.FindObjectsByType<MonsterController>(FindObjectsSortMode.None))
        {
            Object.DestroyImmediate(stray.gameObject); // restos de otra prueba: cada prueba parte sin monstruo
        }

        tempDir = Path.Combine(Path.GetTempPath(), "RoverDive_S5-07_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (AttractionBody body in AttractionRegistry.All.ToList())
        {
            if (!registryBefore.Contains(body)) AttractionRegistry.Unregister(body);
        }

        foreach (MonsterController monster in Object.FindObjectsByType<MonsterController>(FindObjectsSortMode.None))
        {
            spawned.Add(monster.gameObject);
        }

        foreach (GameObject go in spawned) if (go != null) Object.DestroyImmediate(go);
        spawned.Clear();
        AttractionSystemConfig.Current = null;
        if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
    }

    private LevelDefinition InstantiateLevel(string resourcePath)
    {
        var prefab = Resources.Load<LevelDefinition>(resourcePath);
        Assert.IsNotNull(prefab, $"Prefab del nivel en Resources/{resourcePath}");
        LevelDefinition level = Object.Instantiate(prefab);
        spawned.Add(level.gameObject);
        return level;
    }

    private static Vector2 Horizontal(Vector3 v) => new Vector2(v.x, v.z);

    private static List<AttractionBody> NaturalPoints(LevelDefinition level)
    {
        Transform root = level.transform.Find(LevelThreatsInstaller.AttractionPointsRootName);
        return root == null ? new List<AttractionBody>() : root.GetComponentsInChildren<AttractionBody>().ToList();
    }

    private static AttractionBody RegisterLaRoca(LevelDefinition level)
    {
        LaRoca roca = level.GetComponentInChildren<LaRoca>(true);
        Assert.IsNotNull(roca, "La Roca sigue en el nivel 2 (S4-07)");
        roca.Attraction.Initialize(AttractionConfigLoader.LoadConfig(AttractionConfig.LaRocaId));
        AttractionRegistry.Register(roca.Attraction);
        return roca.Attraction;
    }

    // ---------------------------------------------------------------- Escenario 1

    [Test]
    public void Scenario1_TheMonsterIsPlacedInMission2_WithAllItsBehaviours()
    {
        LevelDefinition level = InstantiateLevel(LevelSession.Mission2ResourcePath);
        LevelLayoutConfig config = Mision2PlanoLayout.Config;

        MonsterController monster = LevelThreatsInstaller.Install(level);

        Assert.IsNotNull(monster, "La Misión 2 tiene monstruo");
        Assert.AreEqual(1, Object.FindObjectsByType<MonsterController>(FindObjectsSortMode.None).Length, "Uno solo");
        Assert.IsNotNull(monster.GetComponent<MonsterVehicleReactionController>(), "Reacciones frente al vehículo (S5-03)");
        Assert.IsNotNull(monster.GetComponent<InterestedBody>(), "Interesado del contrato (S5-01)");
        Assert.IsNotNull(monster.GetComponent<RearSensorMonster>(), "Lo delata el Sensor Trasero");
        Assert.IsEmpty(monster.GetComponentsInChildren<Collider>(), "Sin collider: tocarlo no detiene ni derrota al vehículo");

        Vector3 expected = LevelThreatsInstaller.WorldPosition(
            level, LevelLayoutLoader.ToLayout(config), config.monster.col, config.monster.row, config.monster.offset);
        Assert.Less(Vector2.Distance(Horizontal(expected), Horizontal(monster.transform.position)), 0.01f, "En la celda del JSON");
        Assert.Greater(monster.MapBounds.size.x, 0f, "Con los límites del mapa del nivel 2");
        Assert.IsTrue(monster.MapBounds.Contains(new Vector3(expected.x, monster.MapBounds.center.y, expected.z)));
    }

    [Test]
    public void Scenario1_TheTutorialNeverGetsTheMonster()
    {
        Assert.IsFalse(Mision1TutorialLayout.Config.monster != null && Mision1TutorialLayout.Config.monster.enabled,
            "El JSON del tutorial no declara monstruo");
        LevelDefinition tutorial = InstantiateLevel(LevelSession.Mission1ResourcePath);

        Assert.IsNull(LevelThreatsInstaller.Install(tutorial));
        Assert.IsNull(Object.FindFirstObjectByType<MonsterController>(), "Sin enemigos en el nivel 1");
        Assert.IsEmpty(NaturalPoints(tutorial));
    }

    [Test]
    public void Scenario1_ALevelWithoutThreats_IgnoresAMonsterEvenIfItsConfigDeclaresOne()
    {
        LevelDefinition tutorial = InstantiateLevel(LevelSession.Mission1ResourcePath);

        Assert.IsNull(LevelThreatsInstaller.Install(tutorial, Mision2PlanoLayout.Config));
        Assert.IsNull(Object.FindFirstObjectByType<MonsterController>());
    }

    [Test]
    public void Scenario1_InstallIsIdempotent()
    {
        LevelDefinition level = InstantiateLevel(LevelSession.Mission2ResourcePath);

        MonsterController first = LevelThreatsInstaller.Install(level);
        MonsterController second = LevelThreatsInstaller.Install(level);

        Assert.AreSame(first, second);
        Assert.AreEqual(1, Object.FindObjectsByType<MonsterController>(FindObjectsSortMode.None).Length);
        Assert.AreEqual(Mision2PlanoLayout.Config.attractionPoints.Length, NaturalPoints(level).Count);
    }

    [Test]
    public void Scenario1And4_TheShippedMonsterPrefab_IsUpToDate()
    {
        var prefab = Resources.Load<GameObject>(LevelThreatsInstaller.MonsterResourcePath);

        Assert.IsNotNull(prefab, "El prefab vive en Resources para instanciarlo en runtime");
        Assert.IsNotNull(prefab.GetComponent<MonsterController>());
        Assert.IsNotNull(prefab.GetComponent<MonsterVehicleReactionController>(), "Reacciones 1–3 (S5-03)");
        Assert.IsNotNull(prefab.GetComponent<ProvisionalInterested>(), "Reacción hacia el vehículo que usa S5-03");
        Assert.IsNotNull(prefab.GetComponent<InterestedBody>(), "Contrato S5-01");
        Assert.IsNotNull(prefab.GetComponent<RearSensorMonster>());
    }

    // ---------------------------------------------------------------- Escenario 2 y 6

    [Test]
    public void Scenario2And6_LaRocaIsInTheLevel_AndTheMonsterCanChooseIt()
    {
        LevelDefinition level = InstantiateLevel(LevelSession.Mission2ResourcePath);
        AttractionBody roca = RegisterLaRoca(level);
        MonsterController monster = LevelThreatsInstaller.Install(level);

        Assert.AreEqual(24, roca.BaseMax);
        Assert.AreEqual(120f, roca.CurrentRadius, 1e-3f);
        Assert.IsTrue(monster.CollectTargets().Any(t => ReferenceEquals(t.Identity, roca.gameObject)),
            "La Roca es un objetivo posible del monstruo");
    }

    // ---------------------------------------------------------------- Escenario 3

    [Test]
    public void Scenario3_ShippedJson_DistributesSeveralNaturalPointsOverTheMap()
    {
        LevelLayoutConfig config = Mision2PlanoLayout.Config;
        LevelLayout layout = LevelLayoutLoader.ToLayout(config);

        Assert.GreaterOrEqual(config.attractionPoints.Length, 3, "Varios puntos repartidos");
        foreach (LevelAttractionPoint point in config.attractionPoints)
        {
            Assert.IsTrue(layout.IsFloor(new Vector2Int(point.col, point.row)), $"{point.id} sobre suelo del mapa");
            Assert.That(point.maxAttraction, Is.InRange(1, 100));
            Assert.Greater(point.areaRadius, 0f);
        }

        int west = config.attractionPoints.Count(p => p.col < layout.Width / 2);
        int east = config.attractionPoints.Count(p => p.col >= layout.Width / 2);
        int south = config.attractionPoints.Count(p => p.row < layout.Height / 2);
        int north = config.attractionPoints.Count(p => p.row >= layout.Height / 2);
        Assert.IsTrue(west > 0 && east > 0 && south > 0 && north > 0, "Repartidos por el escenario, no amontonados");
        Assert.IsTrue(layout.IsFloor(new Vector2Int(config.monster.col, config.monster.row)), "Monstruo sobre suelo");
    }

    [Test]
    public void Scenario3_NaturalPoints_AreFixedInvisibleEmitters_ThatCompeteForTheMonster()
    {
        LevelDefinition level = InstantiateLevel(LevelSession.Mission2ResourcePath);
        MonsterController monster = LevelThreatsInstaller.Install(level);
        List<AttractionBody> points = NaturalPoints(level);
        LevelAttractionPoint[] declared = Mision2PlanoLayout.Config.attractionPoints;

        Assert.AreEqual(declared.Length, points.Count);
        for (int i = 0; i < points.Count; i++)
        {
            AttractionBody point = points[i];
            Assert.AreEqual(declared[i].maxAttraction, point.CurrentMax);
            Assert.AreEqual(declared[i].areaRadius, point.CurrentRadius, 1e-3f);
            Assert.IsFalse(point.Config.turnsEnabled, "Fijos: sin turnos");
            Assert.IsTrue(point.gameObject.isStatic);
            Assert.IsEmpty(point.GetComponentsInChildren<Collider>(), "No estorban al vehículo ni a los sensores");
            Assert.IsEmpty(point.GetComponentsInChildren<Renderer>());
            Assert.IsTrue(monster.MapBounds.Contains(new Vector3(point.Position.x, monster.MapBounds.center.y, point.Position.z)));
        }

        // Sin el vehículo como objetivo (Atracción mínima o fuera del mapa) el monstruo sigue teniendo a dónde ir.
        IReadOnlyList<MonsterTargetSnapshot> targets = monster.CollectTargets();
        Assert.GreaterOrEqual(targets.Count, declared.Length);
        Assert.GreaterOrEqual(MonsterBrain.PickTargetIndex(targets, monster.Config.targetHalvingFactor, 0.5f), 0);
    }

    // ---------------------------------------------------------------- Escenario 5

    [Test]
    public void Scenario5_TheRearSensorMarker_FollowsTheRealMonster_AndTheSimulatedOneIsGone()
    {
        LevelDefinition level = InstantiateLevel(LevelSession.Mission2ResourcePath);
        MonsterController monster = LevelThreatsInstaller.Install(level);

        RearSensorMonster[] markers = Object.FindObjectsByType<RearSensorMonster>(FindObjectsSortMode.None);
        Assert.AreEqual(1, markers.Length, "Un solo objetivo para el marcador azul");
        Assert.AreSame(monster.gameObject, markers[0].gameObject, "Enganchado al monstruo real");
        Assert.IsNull(Type.GetType("ProvisionalRearMonster, Assembly-CSharp"), "El monstruo simulado se retiró");
        Assert.IsNull(Type.GetType("RearMonsterMover, Assembly-CSharp"));
    }

    // ---------------------------------------------------------------- Escenario 8

    [Test]
    public void Scenario8_MonsterAndNaturalPoints_AreAdjustableFromTheLevelJson()
    {
        LevelLayoutConfig shipped = LevelLayoutLoader.LoadMision2Config();
        shipped.monster.col = 6;
        shipped.monster.row = 10;
        shipped.attractionPoints = new[]
        {
            new LevelAttractionPoint { id = "Prueba", col = 12, row = 20, maxAttraction = 40, areaRadius = 25f }
        };
        File.WriteAllText(Path.Combine(tempDir, "Mision2_Plano.json"), JsonUtility.ToJson(shipped, true));
        LevelLayoutConfig edited = LevelLayoutLoader.LoadMision2Config(tempDir);

        LevelDefinition level = InstantiateLevel(LevelSession.Mission2ResourcePath);
        MonsterController monster = LevelThreatsInstaller.Install(level, edited);

        Vector3 expected = LevelThreatsInstaller.WorldPosition(level, LevelLayoutLoader.ToLayout(edited), 6, 10, Vector2.zero);
        Assert.Less(Vector2.Distance(Horizontal(expected), Horizontal(monster.transform.position)), 0.01f);
        List<AttractionBody> points = NaturalPoints(level);
        Assert.AreEqual(1, points.Count);
        Assert.AreEqual(40, points[0].CurrentMax);
        Assert.AreEqual(25f, points[0].CurrentRadius, 1e-3f);
    }

    [Test]
    public void Scenario8_DisablingTheMonsterInTheJson_LeavesTheLevelWithoutIt()
    {
        LevelLayoutConfig config = LevelLayoutLoader.LoadMision2Config();
        config.monster.enabled = false;
        LevelDefinition level = InstantiateLevel(LevelSession.Mission2ResourcePath);

        Assert.IsNull(LevelThreatsInstaller.Install(level, config));
        Assert.IsNull(Object.FindFirstObjectByType<MonsterController>());
        Assert.AreEqual(config.attractionPoints.Length, NaturalPoints(level).Count, "Los puntos naturales se colocan igual");
    }
}
