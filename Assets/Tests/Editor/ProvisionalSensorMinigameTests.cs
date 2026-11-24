// Assets/Tests/Editor/ProvisionalSensorMinigameTests.cs
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S3-03 / S5-20 — Minijuego provisional (panel con «Resolver minijuego») y sus avisos observables.
/// El provisional solo resuelve: no tiene estado de fallo ni reinicio, así que no emite error ni reset.
/// </summary>
public class ProvisionalSensorMinigameTests
{
    private GameObject screenGO;
    private ProvisionalSensorMinigame minigame;

    [SetUp]
    public void SetUp()
    {
        screenGO = new GameObject("ProvisionalScreen_S5-20_Test");
        minigame = screenGO.AddComponent<ProvisionalSensorMinigame>();
        minigame.ScanParameter = 12f;
    }

    [TearDown]
    public void TearDown()
    {
        if (screenGO != null) Object.DestroyImmediate(screenGO);
    }

    /// <summary>Registra los cuatro avisos del minijuego en el orden en que se emiten.</summary>
    private void RecordCues(List<string> cues)
    {
        minigame.Clicked += () => cues.Add("click");
        minigame.Solved += _ => cues.Add("success");
        minigame.Failed += () => cues.Add("error");
        minigame.Restarted += () => cues.Add("reset");
    }

    [Test]
    public void Solving_RaisesSolvedOnce_AndTheMinigameStops()
    {
        var cues = new List<string>();
        RecordCues(cues);
        minigame.Begin();

        minigame.Solve();
        minigame.Solve();

        Assert.AreEqual(1, cues.FindAll(cue => cue == "success").Count, "Un solo acierto");
        Assert.IsFalse(minigame.IsActive);
    }

    [Test]
    public void Aborting_RaisesNoFailureOrReset()
    {
        var cues = new List<string>();
        RecordCues(cues);
        minigame.Begin();

        minigame.Abort();

        Assert.IsEmpty(cues);
    }
}
