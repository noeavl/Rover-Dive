// Assets/Tests/Editor/RightSensorScreenViewTests.cs
using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Vista del Sensor Derecho: alterna cuadrícula y minimapa, y coloca el marcador del vehículo.</summary>
public class RightSensorScreenViewTests
{
    private string tempConfigDir;
    private GameObject vehicleGO;
    private VehicleSensorController sensors;
    private SensorScreen screen;
    private RightSensorMinigame minigame;
    private RightSensorScreenView view;
    private GameObject padRoot;
    private GameObject mapRoot;
    private GameObject playButtonRoot;
    private Transform marker;
    private TextMesh counterLabel;

    [SetUp]
    public void SetUp()
    {
        tempConfigDir = Path.Combine(Application.temporaryCachePath, "RightViewTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempConfigDir);
        foreach (SensorType type in Enum.GetValues(typeof(SensorType)))
        {
            SensorConfigLoader.SaveConfig(SensorConfig.CreateDefault(type), tempConfigDir);
        }

        vehicleGO = new GameObject("Vehicle_RightView_Test");
        vehicleGO.transform.position = new Vector3(-2800f, 0f, -2800f);
        sensors = vehicleGO.AddComponent<VehicleSensorController>();
        sensors.Initialize(tempConfigDir);

        var screenGO = new GameObject("SensorScreen_Derecho_View_Test");
        screenGO.transform.SetParent(vehicleGO.transform, false);
        screenGO.AddComponent<BoxCollider>();
        minigame = screenGO.AddComponent<RightSensorMinigame>();
        screen = screenGO.AddComponent<SensorScreen>();
        screen.Configure(SensorType.Derecho, sensors, null, null);

        var pads = new Renderer[RightSensorMinigame.PadCount];
        for (int i = 0; i < pads.Length; i++)
        {
            var padGO = GameObject.CreatePrimitive(PrimitiveType.Cube);
            padGO.name = "Pad_" + i;
            padGO.transform.SetParent(screenGO.transform, false);
            pads[i] = padGO.GetComponent<Renderer>();
        }

        padRoot = new GameObject("RightMinigame");
        padRoot.transform.SetParent(screenGO.transform, false);
        mapRoot = new GameObject("RightMap");
        mapRoot.transform.SetParent(screenGO.transform, false);
        playButtonRoot = new GameObject("RightPlayButton");
        playButtonRoot.transform.SetParent(screenGO.transform, false);
        playButtonRoot.transform.localPosition = new Vector3(0f, 0f, 0.6f);
        var button = GameObject.CreatePrimitive(PrimitiveType.Cube);
        button.name = "Button";
        button.transform.SetParent(playButtonRoot.transform, false);
        button.transform.localScale = new Vector3(0.26f, 0.10f, 0.004f);
        playButtonRoot.SetActive(false);

        var counterGO = new GameObject("RightMapCounter");
        counterGO.transform.SetParent(screenGO.transform, false);
        counterLabel = counterGO.AddComponent<TextMesh>();
        marker = new GameObject("VehicleMarker").transform;
        marker.SetParent(mapRoot.transform, false);

        view = screenGO.AddComponent<RightSensorScreenView>();
        view.Configure(minigame, screen, padRoot, pads, mapRoot, marker, new Vector2(-0.1f, -0.05f), 0.004f);
        view.ConfigurePlayButton(playButtonRoot);
        view.ConfigureCounter(counterLabel);
    }

    [TearDown]
    public void TearDown()
    {
        if (vehicleGO != null) Object.DestroyImmediate(vehicleGO);
        if (Directory.Exists(tempConfigDir)) Directory.Delete(tempConfigDir, true);
    }

    [Test]
    public void WhileFocused_ShowsThePlayButton_AndHidesTheGrid()
    {
        screen.BeginFocus();
        view.Refresh();

        Assert.IsTrue(view.IsPlayButtonVisible);
        Assert.IsFalse(view.IsMinigameVisible);
        Assert.IsFalse(view.IsMapVisible);
    }

    [Test]
    public void AfterPressingPlay_ShowsTheGrid_AndHidesThePlayButton()
    {
        screen.BeginFocus();
        view.Refresh();

        Assert.IsTrue(view.PressPlay());
        view.Refresh();

        Assert.IsFalse(view.IsPlayButtonVisible);
        Assert.IsTrue(view.IsMinigameVisible);
        Assert.IsFalse(view.IsMapVisible);
    }

    [Test]
    public void WhileTheSensorRevealsTheMap_ShowsTheMapAndHidesTheGrid()
    {
        screen.BeginFocus();
        Assert.IsTrue(view.PressPlay());
        sensors.GetSensor(SensorType.Derecho).NotifyMinigameCompleted();
        view.Refresh();

        Assert.IsTrue(view.IsMapVisible);
        Assert.IsFalse(view.IsMinigameVisible);
        Assert.IsFalse(view.IsPlayButtonVisible);
        Assert.AreEqual("6.0 s", counterLabel.text);
    }

    [Test]
    public void WhileRevealing_CountsDownTheSecondsAboveTheMap()
    {
        screen.BeginFocus();
        Assert.IsTrue(view.PressPlay());
        sensors.GetSensor(SensorType.Derecho).NotifyMinigameCompleted();

        sensors.TickSensors(1f);
        view.Refresh();
        Assert.AreEqual("5.0 s", counterLabel.text);

        sensors.TickSensors(5.2f);
        view.Refresh();
        Assert.AreEqual(string.Empty, counterLabel.text);
        Assert.IsFalse(view.IsMapVisible);
    }

    [Test]
    public void ClickOnPlayButton_StartsTheMinigame()
    {
        screen.BeginFocus();
        view.Refresh();
        Physics.SyncTransforms();

        Vector3 origin = screen.transform.position + new Vector3(0f, 0f, 0.8f);
        Ray ray = new Ray(origin, Vector3.back);

        Assert.IsTrue(view.TryPressPlay(ray));
        Assert.IsTrue(minigame.IsActive);
    }

    [Test]
    public void MapPosition_UsesTheLevelOriginAndTheMapScale()
    {
        var levelGO = new GameObject("Level_Test");
        levelGO.transform.position = new Vector3(100f, 0f, 50f);
        var level = levelGO.AddComponent<LevelDefinition>();
        var vehicle = new GameObject("Vehicle_Marker_Test").transform;
        vehicle.position = new Vector3(125f, 0f, 85f);
        view.ConfigureMapReferences(level, vehicle);

        Vector2 point = view.MapPositionOf(vehicle.position);

        Assert.AreEqual(0f, point.x, 1e-4f);
        Assert.AreEqual(0.09f, point.y, 1e-4f);

        Object.DestroyImmediate(vehicle.gameObject);
        Object.DestroyImmediate(levelGO);
    }
}