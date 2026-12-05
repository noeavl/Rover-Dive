// Assets/Tests/Editor/RightSensorScreenTests.cs
using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Pantalla del Sensor Derecho: enfocar arranca el juego de memoria; fallar deja 15 s sin señal y,
/// al volver, el intento reinicia solo si la pantalla sigue enfocada; resolver arranca el escaneo.
/// </summary>
public class RightSensorScreenTests
{
    private string tempConfigDir;
    private GameObject vehicleGO;
    private VehicleSensorController sensors;
    private SensorScreen screen;
    private RightSensorMinigame minigame;
    private RightSensor sensor;

    [SetUp]
    public void SetUp()
    {
        tempConfigDir = Path.Combine(Application.temporaryCachePath, "RightScreenTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempConfigDir);
        foreach (SensorType type in Enum.GetValues(typeof(SensorType)))
        {
            SensorConfigLoader.SaveConfig(SensorConfig.CreateDefault(type), tempConfigDir);
        }

        vehicleGO = new GameObject("Vehicle_RightScreen_Test");
        vehicleGO.transform.position = new Vector3(-2600f, 0f, -2600f);
        sensors = vehicleGO.AddComponent<VehicleSensorController>();
        sensors.Initialize(tempConfigDir);
        sensor = (RightSensor)sensors.GetSensor(SensorType.Derecho);

        var screenGO = new GameObject("SensorScreen_Derecho_Test");
        screenGO.transform.SetParent(vehicleGO.transform, false);
        screenGO.AddComponent<BoxCollider>();
        minigame = screenGO.AddComponent<RightSensorMinigame>();
        minigame.SetRandomSeed(4321);
        screen = screenGO.AddComponent<SensorScreen>();
        screen.Configure(SensorType.Derecho, sensors, null, null);
    }

    [TearDown]
    public void TearDown()
    {
        if (vehicleGO != null) Object.DestroyImmediate(vehicleGO);
        if (Directory.Exists(tempConfigDir)) Directory.Delete(tempConfigDir, true);
    }

    private void AdvanceToInput()
    {
        int guard = 0;
        while (minigame.IsShowingSequence && guard++ < 1000)
        {
            minigame.Tick(0.05f);
        }

        Assert.IsTrue(minigame.IsInputOpen);
    }

    private void SolveRight()
    {
        int guard = 0;
        while (minigame.IsActive && guard++ < 40)
        {
            AdvanceToInput();
            var expected = new int[minigame.SequenceLength];
            for (int i = 0; i < expected.Length; i++)
            {
                expected[i] = minigame.Sequence[i];
            }

            foreach (int pad in expected)
            {
                Assert.AreNotEqual(MemoryPadOutcome.Failed, minigame.SelectPad(pad));
                if (!minigame.IsActive)
                {
                    break;
                }
            }
        }

        Assert.IsFalse(minigame.IsActive, "El minijuego debió resolverse");
    }

    [Test]
    public void FocusingTheScreen_ShowsThePlayButton_AndWaitsForThePlayer()
    {
        screen.BeginFocus();

        Assert.AreSame(minigame, screen.Minigame);
        Assert.IsFalse(minigame.IsActive, "El juego espera a que el jugador pulse JUGAR");
        Assert.IsTrue(sensor.CanStartMinigame);
        Assert.IsTrue(screen.StartMinigameAttempt());
        Assert.IsTrue(minigame.IsActive);
        Assert.AreEqual(1, minigame.AttemptsGenerated);
        Assert.IsFalse(sensor.IsScanActive);
    }

    [Test]
    public void WrongPad_ShowsNoSignalFor15Seconds_ThenThePlayButtonReturns()
    {
        screen.BeginFocus();
        Assert.IsTrue(screen.StartMinigameAttempt());
        AdvanceToInput();

        int wrong = (minigame.Sequence[0] + 4) % RightSensorMinigame.PadCount;
        Assert.AreEqual(MemoryPadOutcome.Failed, minigame.SelectPad(wrong));

        Assert.IsTrue(sensor.IsRecharging, "El fallo deja la pantalla sin señal");
        Assert.IsFalse(minigame.IsActive);

        sensors.TickSensors(15.1f);
        screen.RefreshAttempt();
        Assert.IsFalse(minigame.IsActive, "Al volver la señal no arranca solo: espera el botón");

        Assert.IsTrue(screen.StartMinigameAttempt());
        Assert.IsTrue(minigame.IsActive);
        Assert.AreEqual(2, minigame.AttemptsGenerated);
        Assert.IsFalse(sensor.IsRecharging);
    }

    [Test]
    public void Solving_StartsTheScanAndTheMapReveal()
    {
        screen.BeginFocus();
        Assert.IsTrue(screen.StartMinigameAttempt());
        SolveRight();

        Assert.IsTrue(sensor.IsScanActive);
        Assert.IsTrue(sensor.IsRevealingMap);
        Assert.IsTrue(sensor.IsRecharging);
        Assert.AreEqual(1, sensor.CurrentScanId);
    }

    [Test]
    public void AfterTheScanEnds_NoNewAttemptStartsWhileThe90sRechargeRuns()
    {
        screen.BeginFocus();
        Assert.IsTrue(screen.StartMinigameAttempt());
        SolveRight();

        sensors.TickSensors(9.1f); // termina el escaneo pasivo de 9 s
        Assert.IsFalse(sensor.IsScanActive);

        screen.RefreshAttempt();

        Assert.IsFalse(minigame.IsActive, "La recarga de 90 s bloquea el minijuego");
        Assert.IsTrue(sensor.IsRecharging);
        Assert.IsFalse(screen.StartMinigameAttempt());
    }
}