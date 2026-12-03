// Assets/Tests/Editor/DebugMenuTests.cs
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

/// <summary>
/// Menú de debug: cuatro entradas (Nivel 1, Nivel 2, Vuelo libre, Cerrar), etiquetas y despacho
/// de callbacks. La lógica no conoce escenas ni controladores: solo enteros y acciones.
/// </summary>
public class DebugMenuTests
{
    private List<int> missions;
    private int flies;
    private int closes;
    private DebugMenu menu;

    [SetUp]
    public void SetUp()
    {
        missions = new List<int>();
        flies = closes = 0;
        menu = new DebugMenu(missions.Add, () => flies++, () => flies > 0, () => closes++);
    }

    [Test]
    public void Scenario1_EntriesAndLabels()
    {
        CollectionAssert.AreEqual(new[] { "Nivel 1", "Nivel 2", "Vuelo libre", "Cerrar" },
            DebugMenu.Entries.Select(e => DebugMenu.EntryLabel(e, false)).ToArray());
        Assert.AreEqual("Salir del vuelo libre", DebugMenu.EntryLabel(DebugMenuEntry.Fly, true));
    }

    [Test]
    public void Scenario2_LevelsLoadThatMissionAndNothingElse()
    {
        menu.Select(DebugMenuEntry.Level1);
        menu.Select(DebugMenuEntry.Level2);
        CollectionAssert.AreEqual(new[] { 1, 2 }, missions);
        Assert.AreEqual(0, flies);
        Assert.AreEqual(0, closes);
    }

    [Test]
    public void Scenario3_FlyTogglesAndCloseCloses()
    {
        menu.Select(DebugMenuEntry.Fly);
        Assert.AreEqual(1, flies);
        Assert.AreEqual(0, closes);

        menu.Select(DebugMenuEntry.Close);
        Assert.AreEqual(1, closes);
    }
}
