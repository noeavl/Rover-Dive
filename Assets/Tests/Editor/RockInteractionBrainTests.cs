// Assets/Tests/Editor/RockInteractionBrainTests.cs
using System;
using System.IO;
using NUnit.Framework;

/// <summary>
/// S5-04 — Reglas puras de La Roca (GDD 16.7): «Soltar frutos» exige monstruo dentro y 5 de Reacción;
/// «Destrucción frutos» exige monstruo dentro, roca activa y perfil completo.
/// </summary>
public class RockInteractionBrainTests
{
    private string tempDir;

    [SetUp]
    public void SetUp()
    {
        tempDir = Path.Combine(Path.GetTempPath(), "RoverDive_S5-04_" + Guid.NewGuid().ToString("N"));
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
    public void ReleaseFruitRequiresMonsterInsideAndFiveReaction()
    {
        RockInteractionConfig config = RockInteractionConfig.CreateDefault();

        Assert.IsFalse(RockInteractionBrain.ShouldReleaseFruit(false, 5, config));
        Assert.IsFalse(RockInteractionBrain.ShouldReleaseFruit(true, 4, config));
        Assert.IsTrue(RockInteractionBrain.ShouldReleaseFruit(true, 5, config));
        Assert.IsTrue(RockInteractionBrain.ShouldReleaseFruit(true, 6, config));
    }

    [Test]
    public void ReducedProfileDisablesDestroyFruit()
    {
        RockInteractionConfig config = RockInteractionConfig.CreateDefault();
        int armed = config.destroyMinReaction;

        Assert.IsFalse(RockInteractionBrain.ShouldDestroyFruit(true, true, false, armed, config));
        Assert.IsTrue(RockInteractionBrain.ShouldDestroyFruit(true, true, true, armed, config));
        Assert.IsFalse(RockInteractionBrain.ShouldDestroyFruit(false, true, true, armed, config));
        Assert.IsFalse(RockInteractionBrain.ShouldDestroyFruit(true, false, true, armed, config));
    }

    [Test]
    public void DestroyFruitRequiresTheConfiguredReaction()
    {
        RockInteractionConfig config = RockInteractionConfig.CreateDefault();
        int minimum = config.destroyMinReaction;

        Assert.Greater(minimum, 0, "El umbral por defecto no puede ser 0: la roca rompería por mera presencia");
        Assert.IsFalse(RockInteractionBrain.ShouldDestroyFruit(true, true, true, minimum - 1, config),
            "Un punto por debajo del umbral y la roca no rompe");
        Assert.IsTrue(RockInteractionBrain.ShouldDestroyFruit(true, true, true, minimum, config));
    }

    [Test]
    public void ShippedJsonHasTheGddValues()
    {
        RockInteractionConfig config = RockInteractionConfigLoader.LoadConfig();

        Assert.AreEqual(5, config.releaseMinReaction);
        Assert.AreEqual(120, config.releaseReactionDelta);
        Assert.IsTrue(config.destructiveEnabled);
    }

    [Test]
    public void MissingOrBrokenConfigFallsBackToTheGddValues()
    {
        RockInteractionConfig missing = RockInteractionConfigLoader.LoadConfig(tempDir);
        Assert.AreEqual(5, missing.releaseMinReaction);

        File.WriteAllText(RockInteractionConfigLoader.GetConfigJsonPath(tempDir), "{ roto");
        RockInteractionConfig broken = RockInteractionConfigLoader.LoadConfig(tempDir);
        Assert.AreEqual(120, broken.releaseReactionDelta);
    }
}