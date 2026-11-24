// Assets/Tests/Editor/RearSensorMinigameTests.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S3-08 — Minijuego de tres casillas y secuencia ascendente del Sensor Trasero.
/// El vehículo de prueba se coloca lejos de cualquier objeto de SampleScene (x = 400 m) y la
/// pantalla del Trasero se construye por código, sin las casillas 3D (eso es S3-08/Task 3).
/// </summary>
public class RearSensorMinigameTests
{
    private static readonly Vector3 VehiclePosition = new Vector3(400f, 0f, 0f);

    private string tempConfigDir;
    private GameObject vehicleGO;
    private VehicleSensorController sensors;
    private SensorScreen rearScreen;
    private RearSensorMinigame minigame;
    private int solvedCount;

    [SetUp]
    public void SetUp()
    {
        tempConfigDir = Path.Combine(Application.temporaryCachePath, "RearSensorTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempConfigDir);
        foreach (SensorType type in Enum.GetValues(typeof(SensorType)))
        {
            SensorConfigLoader.SaveConfig(SensorConfig.CreateDefault(type), tempConfigDir);
        }

        vehicleGO = new GameObject("Vehicle_S3-08_Test");
        vehicleGO.transform.position = VehiclePosition;
        var body = vehicleGO.AddComponent<BoxCollider>();
        body.size = new Vector3(2.4f, 2f, 3.5f);
        body.center = new Vector3(0f, 1f, 0f);
        sensors = vehicleGO.AddComponent<VehicleSensorController>();
        sensors.Initialize(tempConfigDir);

        var screenGO = new GameObject("SensorScreen_Trasero_S3-08_Test");
        screenGO.transform.SetParent(vehicleGO.transform, false);
        screenGO.AddComponent<BoxCollider>();
        minigame = screenGO.AddComponent<RearSensorMinigame>();
        rearScreen = screenGO.AddComponent<SensorScreen>();
        rearScreen.Configure(SensorType.Trasero, sensors, null, null);
        minigame.SetRandomSeed(1234);
        minigame.Solved += _ => solvedCount++;
        solvedCount = 0;

        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        if (vehicleGO != null) Object.DestroyImmediate(vehicleGO);
        if (Directory.Exists(tempConfigDir)) Directory.Delete(tempConfigDir, true);
    }

    /// <summary>Índice de la casilla que muestra <paramref name="number"/> en el acomodo actual.</summary>
    private int IndexOf(int number)
    {
        for (int i = 0; i < minigame.Cells.Count; i++)
        {
            if (minigame.Cells[i] == number)
            {
                return i;
            }
        }

        Assert.Fail("El acomodo no contiene el número " + number);
        return -1;
    }

    /// <summary>Pulsa las casillas del 1, luego del 2 y luego del 3.</summary>
    private void Solve()
    {
        Assert.AreEqual(CellSelectionOutcome.Correct, minigame.SelectCell(IndexOf(1)));
        Assert.AreEqual(CellSelectionOutcome.Correct, minigame.SelectCell(IndexOf(2)));
        Assert.AreEqual(CellSelectionOutcome.Solved, minigame.SelectCell(IndexOf(3)));
    }

    // ── Intento y secuencia ────────────────────────────────────────────────

    [Test]
    public void Begin_DealsExactlyTheNumbersOneTwoAndThree()
    {
        minigame.Begin();

        CollectionAssert.AreEquivalent(new[] { 1, 2, 3 }, minigame.Cells.ToArray());
        Assert.AreEqual(3, minigame.Cells.Count);
        Assert.AreEqual(1, minigame.ExpectedNumber);
        Assert.IsTrue(minigame.IsActive);
    }

    [Test]
    public void SelectingOneThenTwoThenThree_SolvesOnce_AndKeepsTheLayout()
    {
        minigame.Begin();
        int[] layout = minigame.Cells.ToArray();

        Assert.AreEqual(CellSelectionOutcome.Correct, minigame.SelectCell(IndexOf(1)));
        CollectionAssert.AreEqual(layout, minigame.Cells.ToArray(), "Las casillas no se reordenan");

        Assert.AreEqual(CellSelectionOutcome.Correct, minigame.SelectCell(IndexOf(2)));
        CollectionAssert.AreEqual(layout, minigame.Cells.ToArray(), "Las casillas no se reordenan");

        Assert.AreEqual(CellSelectionOutcome.Solved, minigame.SelectCell(IndexOf(3)));
        Assert.IsFalse(minigame.IsActive);
        Assert.AreEqual(1, solvedCount);

        Assert.AreEqual(CellSelectionOutcome.Ignored, minigame.SelectCell(IndexOf(1)));
        Assert.AreEqual(1, solvedCount, "Una secuencia produce un único resultado");
    }

    [Test]
    public void EveryGeneratedAttempt_ContainsExactlyOneTwoAndThree()
    {
        var layouts = new HashSet<string>();
        for (int i = 0; i < 64; i++)
        {
            minigame.Begin();
            int[] cells = minigame.Cells.ToArray();
            CollectionAssert.AreEquivalent(new[] { 1, 2, 3 }, cells);
            CollectionAssert.AllItemsAreUnique(cells);
            layouts.Add(string.Join(string.Empty, cells));
        }

        Assert.Greater(layouts.Count, 1, "La distribución debe ser aleatoria");
    }

    [Test]
    public void SelectingOutsideTheThreeCells_IsIgnored()
    {
        minigame.Begin();
        int generated = minigame.AttemptsGenerated;

        Assert.AreEqual(CellSelectionOutcome.Ignored, minigame.SelectCell(-1));
        Assert.AreEqual(CellSelectionOutcome.Ignored, minigame.SelectCell(RearSensorMinigame.CellCount));
        Assert.AreEqual(generated, minigame.AttemptsGenerated);
        Assert.AreEqual(1, minigame.ExpectedNumber);
        Assert.IsTrue(minigame.IsActive);
    }

    // ── Fallo y regeneración ───────────────────────────────────────────────

    [Test]
    public void SelectingTwoOrThreeBeforeOne_Fails()
    {
        minigame.Begin();
        Assert.AreEqual(CellSelectionOutcome.Failed, minigame.SelectCell(IndexOf(2)));
        Assert.AreEqual(1, minigame.FailedAttempts);
        Assert.AreEqual(1, minigame.ExpectedNumber);
        Assert.IsTrue(minigame.IsActive);

        minigame.Begin();
        Assert.AreEqual(CellSelectionOutcome.Failed, minigame.SelectCell(IndexOf(3)));
        Assert.AreEqual(2, minigame.FailedAttempts);
        Assert.AreEqual(1, minigame.ExpectedNumber);
        Assert.IsTrue(minigame.IsActive);
        Assert.AreEqual(0, solvedCount);
    }

    [Test]
    public void SelectingAnEarlierNumberWhenThreeIsExpected_Fails()
    {
        minigame.Begin();
        Assert.AreEqual(CellSelectionOutcome.Correct, minigame.SelectCell(IndexOf(1)));
        Assert.AreEqual(CellSelectionOutcome.Correct, minigame.SelectCell(IndexOf(2)));
        Assert.AreEqual(CellSelectionOutcome.Failed, minigame.SelectCell(IndexOf(1)));
        Assert.AreEqual(1, minigame.FailedAttempts);
        Assert.AreEqual(1, minigame.ExpectedNumber);
        Assert.IsTrue(minigame.IsActive);
        Assert.AreEqual(0, solvedCount);

        minigame.Begin();
        Assert.AreEqual(CellSelectionOutcome.Correct, minigame.SelectCell(IndexOf(1)));
        Assert.AreEqual(CellSelectionOutcome.Correct, minigame.SelectCell(IndexOf(2)));
        Assert.AreEqual(CellSelectionOutcome.Failed, minigame.SelectCell(IndexOf(2)));
        Assert.AreEqual(2, minigame.FailedAttempts);
        Assert.AreEqual(1, minigame.ExpectedNumber);
        Assert.AreEqual(0, solvedCount);
    }

    [Test]
    public void WrongNumber_DiscardsTheProgress_AndDealsANewLayout()
    {
        minigame.Begin();
        Assert.AreEqual(CellSelectionOutcome.Correct, minigame.SelectCell(IndexOf(1)));

        Assert.AreEqual(CellSelectionOutcome.Failed, minigame.SelectCell(IndexOf(3)));
        Assert.AreEqual(1, minigame.ExpectedNumber);
        Assert.AreEqual(1, minigame.FailedAttempts);
        Assert.AreEqual(2, minigame.AttemptsGenerated);
        Assert.IsTrue(minigame.IsActive);
        Assert.AreEqual(0, solvedCount);
    }

    [Test]
    public void SelectingTheSameNumberAgain_FailsAndRegenerates()
    {
        minigame.Begin();
        Assert.AreEqual(CellSelectionOutcome.Correct, minigame.SelectCell(IndexOf(1)));

        Assert.AreEqual(CellSelectionOutcome.Failed, minigame.SelectCell(IndexOf(1)));
        Assert.AreEqual(1, minigame.ExpectedNumber);
        Assert.AreEqual(1, minigame.FailedAttempts);
    }

    // ── Abandono, reposo y conexión con la pantalla ────────────────────────

    [Test]
    public void LeavingHalfway_DiscardsProgress_AndTheNextAttemptStartsAtOne()
    {
        rearScreen.BeginFocus();
        Assert.IsTrue(minigame.IsActive);
        Assert.AreEqual(CellSelectionOutcome.Correct, minigame.SelectCell(IndexOf(1)));
        int generated = minigame.AttemptsGenerated;

        rearScreen.EndFocus();

        Assert.IsFalse(minigame.IsActive);
        Assert.AreEqual(0, solvedCount);
        Assert.IsFalse(sensors.GetSensor(SensorType.Trasero).IsScanActive);

        rearScreen.BeginFocus();

        Assert.IsTrue(minigame.IsActive);
        Assert.AreEqual(1, minigame.ExpectedNumber);
        Assert.AreEqual(0, minigame.CorrectSelections);
        Assert.Greater(minigame.AttemptsGenerated, generated);
    }

    [Test]
    public void RemainingIdle_DoesNotResetTheSequence()
    {
        minigame.Begin();
        Assert.AreEqual(CellSelectionOutcome.Correct, minigame.SelectCell(IndexOf(1)));
        int generated = minigame.AttemptsGenerated;

        sensors.TickSensors(120f);

        Assert.IsTrue(minigame.IsActive);
        Assert.AreEqual(2, minigame.ExpectedNumber);
        Assert.AreEqual(1, minigame.CorrectSelections);
        Assert.AreEqual(generated, minigame.AttemptsGenerated);
    }

    [Test]
    public void SolvingOnTheScreen_StartsTheRearScanImmediately()
    {
        rearScreen.BeginFocus();
        Assert.IsTrue(minigame.IsActive);

        Solve();

        var rear = (RearSensor)sensors.GetSensor(SensorType.Trasero);
        Assert.IsTrue(rear.IsScanActive);
        Assert.AreEqual(1, rear.CurrentScanId);
        Assert.AreEqual(1, solvedCount);
    }

    // ── Avisos observables (S5-20) ─────────────────────────────────────────

    /// <summary>Registra los cuatro avisos del minijuego en el orden en que se emiten.</summary>
    private void RecordCues(List<string> cues)
    {
        minigame.Clicked += () => cues.Add("click");
        minigame.Solved += _ => cues.Add("success");
        minigame.Failed += () => cues.Add("error");
        minigame.Restarted += () => cues.Add("reset");
    }

    [Test]
    public void SelectingOutsideTheThreeCells_RaisesNoClick()
    {
        var cues = new List<string>();
        RecordCues(cues);
        minigame.Begin();

        Assert.AreEqual(CellSelectionOutcome.Ignored, minigame.SelectCell(99));
        Assert.IsEmpty(cues);
    }

    [Test]
    public void AWrongCell_RaisesClickThenErrorThenReset()
    {
        var cues = new List<string>();
        RecordCues(cues);
        minigame.Begin();

        Assert.AreEqual(CellSelectionOutcome.Failed, minigame.SelectCell(IndexOf(2)));
        CollectionAssert.AreEqual(new[] { "click", "error" }, cues);
    }

    [Test]
    public void SolvingOnce_RaisesExactlyOneSuccessCue()
    {
        var cues = new List<string>();
        RecordCues(cues);
        minigame.Begin();

        Solve();

        Assert.AreEqual(1, cues.FindAll(cue => cue == "success").Count, "Un solo acierto");
        Assert.IsFalse(cues.Contains("error"));
    }
}
