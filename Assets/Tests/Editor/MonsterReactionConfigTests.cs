// Assets/Tests/Editor/MonsterReactionConfigTests.cs
using System;
using System.IO;
using NUnit.Framework;

/// <summary>
/// S5-03 — Umbrales y efectos de las Reacciones 1 a 3 del monstruo frente al vehículo (GDD 16.6): valores
/// del GDD por defecto, saneado de valores imposibles, y calibración sin recompilar vía
/// <c>MonstruoAcciones.json</c>, igual patrón que <see cref="MonsterConfig"/>.
/// </summary>
public class MonsterReactionConfigTests
{
    private string tempDir;

    [SetUp]
    public void SetUp()
    {
        tempDir = Path.Combine(Path.GetTempPath(), "RoverDive_S5-03_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(tempDir))
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Test]
    public void ShippedJsonHasTheGddValues()
    {
        MonsterReactionConfig config = MonsterReactionConfigLoader.LoadConfig();

        Assert.AreEqual(10, config.roamingMinReaction);
        Assert.AreEqual(30, config.roamingMaxReaction);
        Assert.AreEqual(20, config.interactionMinReaction);
        Assert.AreEqual(40, config.interactionMaxReaction);
        Assert.AreEqual(40, config.followingMinReaction);
        Assert.AreEqual(80, config.followingMaxReaction);
        Assert.AreEqual(12f, config.roamingDurationSeconds, 1e-4f);
        Assert.AreEqual(9f, config.interactionDurationSeconds, 1e-4f);
        Assert.AreEqual(15f, config.followingDurationSeconds, 1e-4f);
        Assert.AreEqual(0.5f, config.exitSpeedMultiplier, 1e-4f);
        Assert.AreEqual(1.5f, config.followingReactionRiseMultiplier, 1e-4f);
        Assert.AreEqual(10, config.interactionReactionDelta);
        Assert.AreEqual(4, config.followingReactionDelta);
    }

    [Test]
    public void AMissingOrBrokenConfigFallsBackToTheGddValues()
    {
        MonsterReactionConfig missing = MonsterReactionConfigLoader.LoadConfig(tempDir);
        Assert.AreEqual(MonsterReactionConfig.DefaultRoamingMinReaction, missing.roamingMinReaction);

        File.WriteAllText(MonsterReactionConfigLoader.GetConfigJsonPath(tempDir), "esto no es json");
        MonsterReactionConfig broken = MonsterReactionConfigLoader.LoadConfig(tempDir);
        Assert.AreEqual(MonsterReactionConfig.DefaultFollowingMaxReaction, broken.followingMaxReaction);
    }

    [Test]
    public void ConfigIsAdjustableWithoutRecompilingAndSanitized()
    {
        File.WriteAllText(
            MonsterReactionConfigLoader.GetConfigJsonPath(tempDir),
            "{ \"roamingMinReaction\": 50, \"roamingMaxReaction\": 10, \"roamingDurationSeconds\": -1.0, " +
            "\"exitSpeedMultiplier\": -2.0, \"interactionReactionDelta\": -5 }");

        MonsterReactionConfig config = MonsterReactionConfigLoader.LoadConfig(tempDir);

        Assert.AreEqual(50, config.roamingMinReaction, "El umbral mínimo se puede calibrar");
        Assert.AreEqual(50, config.roamingMaxReaction, "Un rango invertido se endereza");
        Assert.AreEqual(MonsterReactionConfig.DefaultRoamingDurationSeconds, config.roamingDurationSeconds, 1e-4f, "Una duración imposible vuelve al GDD");
        Assert.AreEqual(MonsterReactionConfig.DefaultExitSpeedMultiplier, config.exitSpeedMultiplier, 1e-4f);
        Assert.AreEqual(MonsterReactionConfig.DefaultInteractionReactionDelta, config.interactionReactionDelta, "Un delta negativo vuelve al GDD");
    }

    // ------------------------------------------------- S5-04: Reacciones 4 y 5 en el mismo archivo

    [Test]
    public void TheShippedJsonCarriesTheGddValuesForDentingAndDestroying()
    {
        MonsterReactionConfig shipped = MonsterReactionConfigLoader.LoadConfig();

        Assert.AreEqual(81, shipped.dentMinReaction, "Reacción 4: «mayor a 80» es desde 81 (GDD 16.6)");
        Assert.AreEqual(81, shipped.destroyMinReaction, "Reacción 5: mismo umbral que la 4");
        Assert.AreEqual(200, shipped.dentMaxReaction, "El tope es el de la escala de Reacción (GDD 16.4)");
        Assert.AreEqual(200, shipped.destroyMaxReaction);
        Assert.AreEqual(20, shipped.dentReactionDelta, "Abollar suma 20 puntos planos (GDD 16.6)");
    }

    [Test]
    public void TheHitCanNeverFallAfterTheReactionIsOver()
    {
        File.WriteAllText(
            MonsterReactionConfigLoader.GetConfigJsonPath(tempDir),
            "{ \"dentDurationSeconds\": 2.0, \"dentImpactSeconds\": 9.0, " +
            "\"destroyDurationSeconds\": 2.0, \"destroyImpactSeconds\": 9.0, \"dentReactionDelta\": -3 }");

        MonsterReactionConfig config = MonsterReactionConfigLoader.LoadConfig(tempDir);

        Assert.AreEqual(2f, config.dentImpactSeconds, 1e-4f, "Un golpe fuera de plazo nunca ocurriría");
        Assert.AreEqual(2f, config.destroyImpactSeconds, 1e-4f);
        Assert.AreEqual(
            MonsterReactionConfig.DefaultDentReactionDelta, config.dentReactionDelta,
            "Un delta negativo vuelve al GDD");
    }
}
