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
        Assert.IsFalse(RockInteractionBrain.ShouldDestroyFruit(true, true, false));
        Assert.IsTrue(RockInteractionBrain.ShouldDestroyFruit(true, true, true));
        Assert.IsFalse(RockInteractionBrain.ShouldDestroyFruit(false, true, true));
        Assert.IsFalse(RockInteractionBrain.ShouldDestroyFruit(true, false, true));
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