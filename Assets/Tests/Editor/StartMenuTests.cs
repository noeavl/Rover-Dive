// Assets/Tests/Editor/StartMenuTests.cs
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;

/// <summary>S5-14 — Menú de arranque: seis entradas, nueva partida con confirmación, continuar, cargar, créditos y opciones.</summary>
public class StartMenuTests
{
    private string dir;
    private GameProgress progress;
    private StartMenu menu;
    private readonly List<int> started = new List<int>();
    private int quits;

    [SetUp]
    public void SetUp()
    {
        dir = Path.Combine(Path.GetTempPath(), "rd_menu_" + System.Guid.NewGuid().ToString("N"));
        progress = GameProgress.Load(Path.Combine(dir, GameProgress.FileName));
        started.Clear();
        quits = 0;
        menu = new StartMenu(progress, started.Add, () => quits++);
        SensitivitySettings.ResetStored();
    }

    [TearDown]
    public void TearDown()
    {
        SensitivitySettings.ResetStored();
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
    }

    [Test]
    public void Scenario1_SixEntries_InTheGddOrder()
    {
        var labels = new List<string>();
        foreach (StartMenuEntry e in StartMenu.Entries) labels.Add(StartMenu.EntryLabel(e));
        CollectionAssert.AreEqual(
            new[] { "Nueva partida", "Continuar", "Cargar", "Opciones", "Créditos", "Salir" }, labels);
        Assert.AreEqual(StartMenuScreen.Main, menu.Screen);
    }

    [Test]
    public void TheLevelScreenNamesTheMissions_WithoutSubtitles()
    {
        Assert.AreEqual("Misión 1", StartMenu.MissionTitle(1));
        Assert.AreEqual("Misión 2", StartMenu.MissionTitle(2));
    }

    [Test]
    public void Scenario3_NewGame_AsksFirst_AndOnlyErasesWhenConfirmed()
    {
        progress.RecordLevelCompleted(1);
        menu.Select(StartMenuEntry.NewGame);

        Assert.AreEqual(StartMenuScreen.ConfirmNewGame, menu.Screen);
        Assert.IsTrue(progress.IsCompleted(1), "Aún no se borró nada");
        Assert.IsEmpty(started);

        menu.Back(); // cancelar
        Assert.IsTrue(GameProgress.Load(progress.Path).IsCompleted(1));
        Assert.IsEmpty(started);

        menu.Select(StartMenuEntry.NewGame);
        menu.ConfirmNewGame();
        Assert.IsFalse(GameProgress.Load(progress.Path).IsCompleted(1));
        CollectionAssert.AreEqual(new[] { 1 }, started);
    }

    [Test]
    public void ConfirmNewGame_WithoutAskingFirst_DoesNothing()
    {
        progress.RecordLevelCompleted(1);
        menu.ConfirmNewGame();
        Assert.IsTrue(progress.IsCompleted(1));
        Assert.IsEmpty(started);
    }

    [Test]
    public void Scenario4_Continue_ResumesTheLastPlayedLevel()
    {
        progress.RecordLevelCompleted(1);
        progress.RecordLevelStarted(2);
        menu.Select(StartMenuEntry.Continue);
        CollectionAssert.AreEqual(new[] { 2 }, started);
    }

    [Test]
    public void Continue_WithoutProgress_StartsTheTutorial()
    {
        menu.Select(StartMenuEntry.Continue);
        CollectionAssert.AreEqual(new[] { 1 }, started);
    }

    [Test]
    public void Scenario5_Load_ListsOnlyUnlockedLevels_NeverSkippingTheTutorial()
    {
        menu.Select(StartMenuEntry.Load);
        CollectionAssert.AreEqual(new[] { 1 }, menu.LoadableMissions);
        Assert.IsFalse(menu.LoadMission(2), "La misión 2 no se puede forzar sin pasar la 1");
        Assert.IsEmpty(started);

        progress.RecordLevelCompleted(1);
        CollectionAssert.AreEqual(new[] { 1, 2 }, menu.LoadableMissions);
        Assert.IsTrue(menu.LoadMission(2));
        CollectionAssert.AreEqual(new[] { 2 }, started);
    }

    [Test]
    public void Scenario6_QuitCreditsAndOptions()
    {
        menu.Select(StartMenuEntry.Quit);
        Assert.AreEqual(1, quits);

        menu.Select(StartMenuEntry.Credits);
        Assert.AreEqual(StartMenuScreen.Credits, menu.Screen);
        Assert.IsNotEmpty(StartMenu.CreditsLines);
        menu.Back();

        menu.Select(StartMenuEntry.Options);
        Assert.AreEqual(StartMenuScreen.Options, menu.Screen);
        menu.Back();
        Assert.AreEqual(StartMenuScreen.Main, menu.Screen);
    }

    [Test]
    public void Credits_ListEveryAuthorOfTheGame()
    {
        CollectionAssert.AreEqual(
            new[]
            {
                "ROVER DIVE",
                "",
                "Juan Alfredo Gómez González",
                "Tobías Gabriel Rodríguez Lujan",
                "Aaron Alejandro Martinez Solis",
                "Noé Abel Vargas López",
                "Jonathan Iram Talavera Pardo",
                "",
                "Universidad Tecnológica de Torreón",
                "Integradora II"
            },
            StartMenu.CreditsLines);
    }

    [Test]
    public void Scenario7_CreditsCanBeOpenedDirectly_AndGoBackToTheMenu()
    {
        menu.Show(StartMenuScreen.Credits);
        Assert.AreEqual(StartMenuScreen.Credits, menu.Screen);
        menu.Back();
        Assert.AreEqual(StartMenuScreen.Main, menu.Screen);
    }

    [Test]
    public void Entries_OnlyWorkFromTheMainScreen()
    {
        menu.Select(StartMenuEntry.Options);
        menu.Select(StartMenuEntry.Quit);
        Assert.AreEqual(0, quits);
        Assert.AreEqual(StartMenuScreen.Options, menu.Screen);
    }

    [Test]
    public void Scenario8_Sensitivity_IsClampedTo1To10_AndKept()
    {
        Assert.AreEqual(SensitivitySettings.Default, SensitivitySettings.Value);
        Assert.AreEqual(1f, SensitivitySettings.Multiplier, 1e-5f, "Por defecto no cambia la velocidad actual");

        SensitivitySettings.Value = 99;
        Assert.AreEqual(10, SensitivitySettings.Value);
        SensitivitySettings.Value = -3;
        Assert.AreEqual(1, SensitivitySettings.Value);

        SensitivitySettings.Value = 8;
        Assert.AreEqual(8, UnityEngine.PlayerPrefs.GetInt(SensitivitySettings.PrefKey), "Se conserva entre sesiones");
        Assert.AreEqual(1.6f, SensitivitySettings.Multiplier, 1e-5f);
    }
}
