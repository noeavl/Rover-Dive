// Assets/Tests/Editor/AttractionBodyTests.cs
using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S4-07 — Reglas compartidas de Atracción (GDD 16.3) aplicadas a La Roca (GDD 16.7): rango 1–100,
/// autorregulación ±1 cada 2 s, turnos de 9–13 s con máximo 24 ±10 y +300 % de generación, Área circular
/// de 120 m y parámetros ajustables sin recompilar.
/// </summary>
public class AttractionBodyTests
{
    private GameObject go;
    private AttractionBody body;
    private string tempDir;

    [SetUp]
    public void SetUp()
    {
        go = new GameObject("LaRoca_Attraction_Test");
        body = go.AddComponent<AttractionBody>();
        body.Random01 = () => 0.5f;
        tempDir = Path.Combine(Path.GetTempPath(), "RoverDive_S4-07_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
    }

    [TearDown]
    public void TearDown()
    {
        AttractionRegistry.Unregister(body);
        Object.DestroyImmediate(go);
        if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
    }

    private static AttractionConfig NoTurns(int max = 24, int initial = 24)
    {
        AttractionConfig config = AttractionConfig.CreateLaRocaDefault();
        config.turnsEnabled = false;
        config.maxAttraction = max;
        config.initialAttraction = initial;
        return config;
    }

    private AttractionBody NewBody(int max, int initial)
    {
        body.Initialize(NoTurns(max, initial));
        return body;
    }

    // ---------------------------------------------------------------- Valores del GDD

    [Test]
    public void ShippedJson_HasTheGddValuesForLaRoca()
    {
        AttractionConfig config = AttractionConfigLoader.LoadConfig(AttractionConfig.LaRocaId);

        Assert.AreEqual(24, config.maxAttraction);
        Assert.AreEqual(10, config.maxVariation);
        Assert.AreEqual(9f, config.turnMinSeconds);
        Assert.AreEqual(13f, config.turnMaxSeconds);
        Assert.AreEqual(300f, config.generationBoostPercentage);
        Assert.AreEqual(120f, config.areaRadius);
        Assert.AreEqual("Circle", config.areaShape);
        Assert.AreEqual(2f, AttractionSystemConfigLoader.LoadConfig().regulationIntervalSeconds, "Ritmo global (S5-01)");
        Assert.IsTrue(config.turnsEnabled);
    }

    [Test]
    public void Config_IsAdjustableWithoutRecompiling_AndSanitized()
    {
        File.WriteAllText(AttractionConfigLoader.GetConfigJsonPath("LaRoca", tempDir),
            "{ \"maxAttraction\": 40, \"areaRadius\": 90.0, \"maxVariation\": -5, \"initialAttraction\": 500 }");

        AttractionConfig config = AttractionConfigLoader.LoadConfig("LaRoca", tempDir);

        Assert.AreEqual(40, config.maxAttraction);
        Assert.AreEqual(90f, config.areaRadius);
        Assert.AreEqual(0, config.maxVariation, "Variación negativa → 0");
        Assert.AreEqual(100, config.initialAttraction, "Nunca más de 100");

        Assert.AreEqual(24, AttractionConfigLoader.LoadConfig("NoExiste", tempDir).maxAttraction, "Sin archivo → GDD");
    }

    [Test]
    public void Initialize_StartsAtTheMax_WithTheCircularArea()
    {
        body.Initialize(AttractionConfig.CreateLaRocaDefault());

        Assert.AreEqual(24, body.CurrentAmount);
        Assert.AreEqual(24, body.CurrentMax);
        Assert.AreEqual(120f, body.CurrentRadius);
        Assert.IsTrue(body.IsInsideArea(go.transform.position + new Vector3(119f, 30f, 0f)), "Distancia horizontal");
        Assert.IsFalse(body.IsInsideArea(go.transform.position + new Vector3(85f, 0f, 85f)));
    }

    // ---------------------------------------------------------------- Autorregulación

    [Test]
    public void Regulation_RisesOneUnitEveryTwoSeconds_UpToTheMax()
    {
        body.Initialize(NoTurns(max: 24, initial: 20));

        body.Tick(1.9f);
        Assert.AreEqual(20, body.CurrentAmount);
        body.Tick(0.1f);
        Assert.AreEqual(21, body.CurrentAmount);
        body.Tick(20f);
        Assert.AreEqual(24, body.CurrentAmount, "No pasa del máximo por regulación");
    }

    [Test]
    public void ExternalIncrease_CanExceedTheMax_ButNever100_ThenDecaysGradually()
    {
        body.Initialize(NoTurns());

        Assert.AreEqual(12, body.IncreaseAttraction(null, 50f), "50 % de 24");
        Assert.AreEqual(36, body.CurrentAmount, "Sobrepasa el máximo actual");
        body.Tick(2f);
        Assert.AreEqual(35, body.CurrentAmount, "Baja gradualmente");

        body.IncreaseAttraction(null, 1000f);
        Assert.AreEqual(100, body.CurrentAmount, "Nunca más de 100");
        Assert.AreEqual(0, body.IncreaseAttraction(null, 0f));
    }

    // ---------------------------------------------------------------- Turnos de La Roca

    [Test]
    public void Turn_ChangesTheMaxWithinPlusMinusTen()
    {
        body.Initialize(AttractionConfig.CreateLaRocaDefault());
        int changes = 0;
        body.MaxChanged += (_, from, to) => changes++;

        body.Random01 = () => 1f;
        body.AdvanceTurn();
        Assert.AreEqual(34, body.CurrentMax, "24 + 10");

        body.Random01 = () => 0f;
        body.AdvanceTurn();
        Assert.AreEqual(24, body.CurrentMax, "34 − 10: la variación se acumula sobre el máximo vigente (S5-05)");

        body.AdvanceTurn();
        Assert.AreEqual(14, body.CurrentMax, "24 − 10");
        Assert.AreEqual(3, changes);
    }

    [Test]
    public void Turn_LastsBetweenNineAndThirteenSeconds()
    {
        body.Random01 = () => 0f;
        body.Initialize(AttractionConfig.CreateLaRocaDefault());
        Assert.AreEqual(9f, body.SecondsToNextTurn, 1e-4f);

        body.Random01 = () => 1f;
        body.Tick(8.9f);
        Assert.AreEqual(24, body.CurrentMax, "Aún no termina el turno");
        body.Tick(0.2f);
        Assert.AreEqual(34, body.CurrentMax, "Terminó el turno de 9 s");
        Assert.AreEqual(13f - 0.1f, body.SecondsToNextTurn, 1e-3f, "El siguiente dura 13 s");
    }

    [Test]
    public void AfterAMaxChange_GenerationIsFourTimesFaster_UntilReachingIt()
    {
        body.Initialize(AttractionConfig.CreateLaRocaDefault());
        body.Random01 = () => 1f;
        body.AdvanceTurn();

        Assert.IsTrue(body.IsBoosting);
        Assert.AreEqual(0.5f, body.RegulationInterval, 1e-4f, "2 s / (1 + 300 %)");
        body.Tick(0.5f);
        Assert.AreEqual(25, body.CurrentAmount);

        body.Tick(4.5f);
        Assert.AreEqual(34, body.CurrentAmount, "Alcanza el nuevo máximo a +300 %");
        Assert.IsFalse(body.IsBoosting);
        Assert.AreEqual(2f, body.RegulationInterval, 1e-4f, "Vuelve al ritmo normal");
    }

    [Test]
    public void Turn_NeverLeavesTheOneToHundredRange()
    {
        AttractionConfig high = AttractionConfig.CreateLaRocaDefault();
        high.maxAttraction = 95;
        body.Initialize(high);
        body.Random01 = () => 1f;
        body.AdvanceTurn();
        Assert.AreEqual(100, body.CurrentMax);

        AttractionConfig low = AttractionConfig.CreateLaRocaDefault();
        low.maxAttraction = 4;
        low.initialAttraction = 4;
        body.Initialize(low);
        body.Random01 = () => 0f;
        body.AdvanceTurn();
        Assert.AreEqual(1, body.CurrentMax);
    }

    // ---------------------------------------------------------------- Área y registro

    [Test]
    public void AreaModification_IsInstant_AndExpires()
    {
        body.Initialize(NoTurns());

        body.ModifyAttractionArea(null, 50f, 5f);
        Assert.AreEqual(180f, body.GetAttractionRadius(null), 1e-3f);
        body.Tick(5f);
        Assert.AreEqual(120f, body.GetAttractionRadius(null), 1e-3f);
    }

    [Test]
    public void Registry_FindsTheBodiesWhoseAreaContainsAPoint()
    {
        body.Initialize(NoTurns());
        AttractionRegistry.Register(body);

        CollectionAssert.Contains(AttractionRegistry.BodiesAt(new Vector3(100f, 0f, 0f)), body);
        CollectionAssert.DoesNotContain(AttractionRegistry.BodiesAt(new Vector3(200f, 0f, 0f)), body);
        Assert.IsInstanceOf<IEnvironmentAttention>(body, "Usa el mismo puerto que los sensores");
    }

    // ---------------------------------------------------------------- Drenaje y recuperación

    [Test]
    public void AttendedBodyDrainsToMinimumOne()
    {
        AttractionBody attended = NewBody(max: 24, initial: 24);

        attended.SetAttended(true);
        attended.Tick(48f);

        Assert.AreEqual(1, attended.CurrentAmount);
        Assert.IsTrue(attended.IsAttended);
    }

    [Test]
    public void ReEntryInterruptsRecoveryAndDrainsAgain()
    {
        AttractionBody attended = NewBody(max: 24, initial: 24);

        attended.SetAttended(true);
        attended.Tick(10f);
        attended.SetAttended(false);
        attended.Tick(4f);
        attended.SetAttended(true);
        attended.Tick(4f);

        Assert.AreEqual(19, attended.CurrentAmount);
    }

    [Test]
    public void UnattendedBodyRecoversOneUnitEveryTwoSeconds()
    {
        AttractionBody attended = NewBody(max: 24, initial: 10);

        attended.Tick(6f);

        Assert.AreEqual(13, attended.CurrentAmount);
    }
}
