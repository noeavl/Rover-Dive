// Assets/Tests/Editor/PauseMenuTests.cs
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>S5-15 — Menú de pausa: cuatro entradas, reanudar, reiniciar, opciones, menú y cuándo se puede pausar.</summary>
public class PauseMenuTests
{
    private PauseMenu menu;
    private int resumes;
    private int restarts;
    private int toMenu;

    [SetUp]
    public void SetUp()
    {
        resumes = restarts = toMenu = 0;
        menu = new PauseMenu(() => resumes++, () => restarts++, () => toMenu++);
    }

    [Test]
    public void Scenario1_FourEntries_InTheGddOrder()
    {
        var labels = new List<string>();
        foreach (PauseMenuEntry e in PauseMenu.Entries) labels.Add(PauseMenu.EntryLabel(e));
        CollectionAssert.AreEqual(new[] { "Reanudar", "Reiniciar nivel", "Opciones", "Menu" }, labels);
        Assert.AreEqual(PauseMenuScreen.Main, menu.Screen);
    }

    [Test]
    public void Scenario2_Resume_ResumesOnly()
    {
        menu.Select(PauseMenuEntry.Resume);
        Assert.AreEqual(1, resumes);
        Assert.AreEqual(0, restarts);
        Assert.AreEqual(0, toMenu);
    }

    [Test]
    public void Scenario3_Restart_RestartsOnly()
    {
        menu.Select(PauseMenuEntry.Restart);
        Assert.AreEqual(1, restarts);
        Assert.AreEqual(0, resumes);
        Assert.AreEqual(0, toMenu);
    }

    [Test]
    public void Scenario4_Options_OpensAndBackReturnsToPause()
    {
        menu.Select(PauseMenuEntry.Options);
        Assert.AreEqual(PauseMenuScreen.Options, menu.Screen);

        menu.Select(PauseMenuEntry.Menu); // dentro de Opciones las entradas no responden
        Assert.AreEqual(0, toMenu);

        menu.Back();
        Assert.AreEqual(PauseMenuScreen.Main, menu.Screen);
    }

    [Test]
    public void Scenario5_Menu_AbandonsTheAttempt()
    {
        menu.Select(PauseMenuEntry.Menu);
        Assert.AreEqual(1, toMenu);
        Assert.AreEqual(0, resumes);
        Assert.AreEqual(0, restarts);
    }

    [Test]
    public void CanPause_OnlyWhilePlaying_AndNotOverTheStartMenu()
    {
        Assert.IsTrue(PauseMenu.CanPause(GameFlowPhase.Playing, false));
        Assert.IsTrue(PauseMenu.CanPause(GameFlowPhase.Idle, false));
        Assert.IsFalse(PauseMenu.CanPause(GameFlowPhase.Playing, true));
        foreach (GameFlowPhase p in new[]
                 {
                     GameFlowPhase.Celebrating, GameFlowPhase.CrashPerceiving, GameFlowPhase.FadingOut,
                     GameFlowPhase.Loading, GameFlowPhase.FadingIn, GameFlowPhase.Finished
                 })
        {
            Assert.IsFalse(PauseMenu.CanPause(p, false), p.ToString());
        }
    }

    [Test]
    public void Abandon_LeavesTheFlowWithoutMission_AndKeepsProgress()
    {
        var go = new GameObject("GameFlow_Test");
        try
        {
            var flow = go.AddComponent<GameFlow>();
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "rd_pause_progress_unused.json");
            flow.Progress = new GameProgress(path);
            flow.Progress.RecordLevelCompleted(1);

            flow.Abandon();

            Assert.AreEqual(GameFlow.NoMission, flow.CurrentMission);
            Assert.AreEqual(GameFlowPhase.Idle, flow.Phase);
            Assert.IsTrue(flow.Progress.IsCompleted(1));
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }
}
