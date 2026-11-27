// Assets/Tests/Editor/LaRocaTurnsTests.cs
using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S5-05 — La Roca emite Atracción que sube y baja por turnos (GDD 16.7): máximo base 24 y Área circular de
/// 120 m, turnos de 9–13 s que se encadenan, máximo que sube o baja exactamente 10 al azar (acumulado y
/// recortado a 1–100), generación +300 % hasta alcanzar el nuevo máximo, roca fija y parámetros ajustables
/// sin recompilar. Se apoya en el contrato de S5-01 sin redefinirlo.
/// </summary>
public class LaRocaTurnsTests
{
    private readonly List<GameObject> created = new List<GameObject>();
    private AttractionBody roca;
    private string tempDir;

    [SetUp]
    public void SetUp()
    {
        AttractionSystemConfig.Current = AttractionSystemConfig.CreateDefault();
        GameObject go = new GameObject("LaRoca_S5-05");
        created.Add(go);
        roca = go.AddComponent<AttractionBody>();
        roca.HasInterestedInside = _ => false;
        roca.Random01 = () => 0.5f;
        tempDir = Path.Combine(Path.GetTempPath(), "RoverDive_S5-05_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject go in created) if (go != null) Object.DestroyImmediate(go);
        created.Clear();
        AttractionSystemConfig.Current = null;
        if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
    }

    private static AttractionConfig ShippedRoca()
    {
        return AttractionConfigLoader.LoadConfig(AttractionConfig.LaRocaId);
    }

    // ---------------------------------------------------------------- Escenario 1

    [Test]
    public void Scenario1_EmitsWithMax24_AndA120mCircularArea()
    {
        roca.Initialize(ShippedRoca());

        Assert.AreEqual(24, roca.BaseMax);
        Assert.AreEqual(24, roca.CurrentMax);
        Assert.AreEqual("Circle", roca.Config.areaShape);
        Assert.AreEqual(120f, roca.CurrentRadius, 1e-3f);
        Assert.IsTrue(roca.IsInsideArea(new Vector3(119f, 0f, 0f)));
        Assert.IsFalse(roca.IsInsideArea(new Vector3(121f, 0f, 0f)));
        Assert.IsInstanceOf<IAttractionEmitter>(roca, "Usa el contrato de S5-01");
    }

    [Test]
    public void Scenario1_BelowItsMax_RisesGraduallyUpTo24()
    {
        AttractionConfig config = ShippedRoca();
        config.initialAttraction = 20;
        config.turnsEnabled = false;
        roca.Initialize(config);

        roca.Tick(2f);
        Assert.AreEqual(21, roca.CurrentAmount, "1 u / 2 s (regla global)");
        roca.Tick(20f);
        Assert.AreEqual(24, roca.CurrentAmount, "Hasta su máximo y no más");
    }

    // ---------------------------------------------------------------- Escenario 2

    [Test]
    public void Scenario2_EachTurnLastsBetween9And13s_AndTheNextOneStartsAutomatically()
    {
        var rolls = new Queue<float>(new[] { 0f, /* turno 1: 9 s */ 1f, 1f, /* turno 2: 13 s */ 0.5f, 0.5f /* turno 3: 11 s */ });
        roca.Random01 = () => rolls.Count > 0 ? rolls.Dequeue() : 0.5f;
        roca.Initialize(ShippedRoca());
        int turns = 0;
        roca.TurnCompleted += _ => turns++;

        Assert.AreEqual(9f, roca.SecondsToNextTurn, 1e-4f);
        roca.Tick(8.5f);
        Assert.AreEqual(0, turns, "Aún no termina el primer turno");
        roca.Tick(0.5f);
        Assert.AreEqual(1, turns);
        Assert.AreEqual(13f, roca.SecondsToNextTurn, 1e-3f, "El siguiente turno se sortea de nuevo");

        roca.Tick(13f);
        Assert.AreEqual(2, turns);
        Assert.AreEqual(11f, roca.SecondsToNextTurn, 1e-3f);
        Assert.AreEqual(2, roca.TurnCount);
    }

    [Test]
    public void Scenario2_TurnDurations_AlwaysFallInsideTheRange()
    {
        var random = new System.Random(505);
        roca.Random01 = () => (float)random.NextDouble();
        roca.Initialize(ShippedRoca());

        for (int i = 0; i < 200; i++)
        {
            float duration = roca.SecondsToNextTurn;
            Assert.That(duration, Is.InRange(9f - 0.01f, 13f), $"Turno {i}");
            roca.Tick(duration + 0.001f);
        }

        Assert.AreEqual(200, roca.TurnCount);
    }

    // ---------------------------------------------------------------- Escenario 3

    [Test]
    public void Scenario3_EachTurn_TheMaxGoesUpOrDownExactly10_AtRandom()
    {
        roca.Initialize(ShippedRoca());

        roca.Random01 = () => 0.9f;
        roca.AdvanceTurn();
        Assert.AreEqual(34, roca.CurrentMax, "+10");

        roca.AdvanceTurn();
        Assert.AreEqual(44, roca.CurrentMax, "Se acumula sobre el máximo vigente");

        roca.Random01 = () => 0.1f;
        roca.AdvanceTurn();
        Assert.AreEqual(34, roca.CurrentMax, "−10");
        Assert.AreEqual(24, roca.BaseMax, "El máximo base no cambia");
    }

    [Test]
    public void Scenario3_RandomWalk_OnlyEverMovesInStepsOf10_OrIsClipped()
    {
        var random = new System.Random(24);
        roca.Random01 = () => (float)random.NextDouble();
        roca.Initialize(ShippedRoca());

        int ups = 0, downs = 0;
        for (int i = 0; i < 300; i++)
        {
            int before = roca.CurrentMax;
            roca.AdvanceTurn();
            int delta = roca.CurrentMax - before;
            Assert.That(roca.CurrentMax, Is.InRange(1, 100));
            Assert.IsTrue(Math.Abs(delta) == 10 || roca.CurrentMax == 1 || roca.CurrentMax == 100,
                $"Turno {i}: {before} → {roca.CurrentMax}");
            if (delta > 0) ups++;
            if (delta < 0) downs++;
        }

        Assert.Greater(ups, 0, "A veces sube");
        Assert.Greater(downs, 0, "A veces baja");
    }

    [Test]
    public void Scenario3_IsClippedTo1And100()
    {
        AttractionConfig high = ShippedRoca();
        high.maxAttraction = 95;
        roca.Initialize(high);
        roca.Random01 = () => 1f;
        roca.AdvanceTurn();
        Assert.AreEqual(100, roca.CurrentMax, "95 + 10 → 100");
        int changes = 0;
        roca.MaxChanged += (_, from, to) => changes++;
        roca.AdvanceTurn();
        Assert.AreEqual(100, roca.CurrentMax, "Nunca más de 100");
        Assert.AreEqual(0, changes, "Recortado: no cambia");
        roca.Random01 = () => 0f;
        roca.AdvanceTurn();
        Assert.AreEqual(90, roca.CurrentMax, "Baja desde el tope recortado, sin arrastrar variación oculta");

        AttractionConfig low = ShippedRoca();
        low.maxAttraction = 4;
        low.initialAttraction = 4;
        roca.Initialize(low);
        roca.AdvanceTurn();
        Assert.AreEqual(1, roca.CurrentMax, "4 − 10 → 1");
    }

    // ---------------------------------------------------------------- Escenario 4

    [Test]
    public void Scenario4_AfterTheMaxChanges_GenerationIsFourTimesFaster_UntilItReachesIt()
    {
        roca.Initialize(ShippedRoca());
        roca.Random01 = () => 1f;
        roca.AdvanceTurn(); // 24 → 34

        Assert.IsTrue(roca.IsBoosting);
        Assert.AreEqual(0.5f, roca.RegulationInterval, 1e-4f, "2 s / 4");
        roca.Tick(0.5f);
        Assert.AreEqual(25, roca.CurrentAmount);
        roca.Tick(4.5f);
        Assert.AreEqual(34, roca.CurrentAmount, "10 unidades en 5 s en vez de 20 s");
        Assert.IsFalse(roca.IsBoosting, "Al alcanzarlo vuelve al ritmo normal");
        Assert.AreEqual(2f, roca.RegulationInterval, 1e-4f);
    }

    [Test]
    public void Scenario4_ContractRulesStillApply_InterestedInsideDrainsTo1()
    {
        roca.Initialize(ShippedRoca());
        roca.Random01 = () => 1f;
        roca.AdvanceTurn();
        roca.HasInterestedInside = _ => true;

        roca.Tick(2f);
        Assert.IsTrue(roca.IsDrained);
        Assert.AreEqual(23, roca.CurrentAmount, "El drenaje del contrato manda sobre la aceleración");
        roca.Tick(200f);
        Assert.AreEqual(1, roca.CurrentAmount);
    }

    // ---------------------------------------------------------------- Escenario 5

    [Test]
    public void Scenario5_LaRocaOfLevel2_IsFixed_AndCannotBePushed()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<LevelDefinition>(Mision2PlanoBuilder.PrefabPath);
        Assert.IsNotNull(prefab, "Prefab del nivel 2");
        LaRoca level2Roca = prefab.GetComponentInChildren<LaRoca>(true);

        Assert.IsNotNull(level2Roca);
        Assert.IsTrue(level2Roca.gameObject.isStatic, "Objeto Reactivo: estático");
        Assert.IsNotNull(level2Roca.GetComponent<TerrainObstacle>());
        Rigidbody body = level2Roca.GetComponent<Rigidbody>();
        Assert.IsTrue(body == null || body.isKinematic, "Sin cuerpo dinámico que el choque pueda desplazar");
    }

    [Test]
    public void Scenario5_ADynamicRigidbody_IsMadeKinematic()
    {
        GameObject go = new GameObject("Roca_Rigidbody");
        created.Add(go);
        Rigidbody body = go.AddComponent<Rigidbody>();
        body.isKinematic = false;
        go.AddComponent<TerrainObstacle>().EnsureImmovable();

        Assert.IsTrue(body.isKinematic);
    }

    // ---------------------------------------------------------------- Escenario 6

    [Test]
    public void Scenario6_ShippedJson_HasTheGddValues()
    {
        AttractionConfig config = ShippedRoca();

        Assert.AreEqual(24, config.maxAttraction);
        Assert.AreEqual(120f, config.areaRadius);
        Assert.AreEqual(9f, config.turnMinSeconds);
        Assert.AreEqual(13f, config.turnMaxSeconds);
        Assert.AreEqual(10, config.maxVariation);
        Assert.AreEqual(300f, config.generationBoostPercentage);
        Assert.IsTrue(config.turnsEnabled);
    }

    [Test]
    public void Scenario6_AllDistractionParameters_AreAdjustableWithoutRecompiling()
    {
        AttractionConfig custom = AttractionConfig.CreateLaRocaDefault();
        custom.maxAttraction = 40;
        custom.initialAttraction = 40;
        custom.areaRadius = 80f;
        custom.turnMinSeconds = 5f;
        custom.turnMaxSeconds = 6f;
        custom.maxVariation = 5;
        custom.generationBoostPercentage = 100f;
        AttractionConfigLoader.SaveConfig(custom, tempDir);

        roca.Random01 = () => 1f;
        roca.Initialize(AttractionConfigLoader.LoadConfig(AttractionConfig.LaRocaId, tempDir));

        Assert.AreEqual(40, roca.CurrentMax);
        Assert.AreEqual(80f, roca.CurrentRadius, 1e-3f);
        Assert.AreEqual(6f, roca.SecondsToNextTurn, 1e-4f, "Rango de turno del JSON");
        roca.AdvanceTurn();
        Assert.AreEqual(45, roca.CurrentMax, "Variación del JSON");
        Assert.AreEqual(1f, roca.RegulationInterval, 1e-4f, "+100 % ⇒ el doble de rápido");
    }
}
