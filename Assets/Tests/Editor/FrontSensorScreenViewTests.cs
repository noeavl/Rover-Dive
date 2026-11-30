// Assets/Tests/Editor/FrontSensorScreenViewTests.cs
using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Tarea 4 — Pantalla del Sensor Frente con mapa topográfico: durante el intento se ve el trazado
/// de huellas y, al resolverse, el escaneo añade el mapa del cono frontal junto al trazado resuelto
/// (Ruling T4-1: la distancia y las marcas X/✓ se quedan a la vista), con su área pintada, el
/// relleno del terreno transitable y el contorno del sector. El vehículo de prueba
/// se coloca lejos de cualquier objeto de SampleScene (x = 300 m) y cada prueba construye su propio
/// suelo, como en <c>RearSensorScreenViewTests</c>.
/// El minijuego se resuelve siempre en terreno plano y los barrancos se crean después, antes del
/// primer <c>Refresh</c> que sondea el mapa: si el barranco existe durante el trazado, el detector
/// de orugas bloquea la línea y el botón emite <c>Failed</c> en vez de <c>Solved</c> (sin escaneo).
/// </summary>
public class FrontSensorScreenViewTests
{
    private static readonly Vector3 VehiclePosition = new Vector3(300f, 0f, 0f);

    private string tempConfigDir;
    private GameObject vehicleGO;
    private VehicleSensorController sensors;
    private FrontTerrainScanner scanner;
    private SensorScreen frontScreen;
    private FrontSensorMinigame minigame;
    private FrontSensorScreenView view;
    private GameObject groundRoot;

    [SetUp]
    public void SetUp()
    {
        tempConfigDir = Path.Combine(Application.temporaryCachePath, "FrontSensorScreenTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempConfigDir);
        foreach (SensorType type in Enum.GetValues(typeof(SensorType)))
        {
            SensorConfigLoader.SaveConfig(SensorConfig.CreateDefault(type), tempConfigDir);
        }

        vehicleGO = new GameObject("Vehicle_Tarea4_Screen_Test");
        vehicleGO.transform.position = VehiclePosition;
        var body = vehicleGO.AddComponent<BoxCollider>();
        body.size = new Vector3(2.4f, 2f, 3.5f);
        body.center = new Vector3(0f, 1f, 0f);
        scanner = vehicleGO.AddComponent<FrontTerrainScanner>();
        // El detector de orugas vive en el vehículo (como en FrontSensorMinigameTests): el minijuego
        // no depende de encontrar uno en la escena.
        vehicleGO.AddComponent<FrontTrackDetector>();
        sensors = vehicleGO.AddComponent<VehicleSensorController>();
        sensors.Initialize(tempConfigDir);

        var seat = new GameObject("PlayerSeat");
        seat.transform.SetParent(vehicleGO.transform, false);
        seat.transform.localPosition = new Vector3(0f, 1f, 0f);

        SensorScreen[] screens = ProvisionalSensorScreens.Build(seat.transform, sensors);
        frontScreen = screens.First(screen => screen.SensorType == SensorType.Frente);
        minigame = frontScreen.GetComponent<FrontSensorMinigame>();
        view = frontScreen.GetComponent<FrontSensorScreenView>();

        groundRoot = new GameObject("Ground_Tarea4_Screen_Test");
        groundRoot.transform.SetPositionAndRotation(VehiclePosition, Quaternion.identity);
        Physics.SyncTransforms();
    }

    [TearDown]
    public void TearDown()
    {
        if (groundRoot != null) Object.DestroyImmediate(groundRoot);
        if (vehicleGO != null) Object.DestroyImmediate(vehicleGO);
        if (Directory.Exists(tempConfigDir)) Directory.Delete(tempConfigDir, true);
    }

    /// <summary>Losa de suelo (coordenadas locales del vehículo) con la cara superior a <paramref name="topY"/>.</summary>
    private void AddGround(float xMin, float xMax, float zMin, float zMax, float topY = 0f)
    {
        GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        slab.name = "Ground_" + groundRoot.transform.childCount;
        slab.transform.SetParent(groundRoot.transform, false);
        slab.transform.localPosition = new Vector3((xMin + xMax) * 0.5f, topY - 0.5f, (zMin + zMax) * 0.5f);
        slab.transform.localScale = new Vector3(xMax - xMin, 1f, zMax - zMin);
        Physics.SyncTransforms();
    }

    private void AddFlatGround() => AddGround(-100f, 100f, -100f, 100f);

    /// <summary>Destruye todas las losas de suelo para dejar el terreno a la medida de la prueba.</summary>
    private void ClearGround()
    {
        for (int i = groundRoot.transform.childCount - 1; i >= 0; i--)
        {
            Object.DestroyImmediate(groundRoot.transform.GetChild(i).gameObject);
        }

        Physics.SyncTransforms();
    }

    [Test]
    public void Screen_ShowsTheTrace_AndNoMap_DuringTheAttempt()
    {
        frontScreen.BeginFocus();
        view.Refresh();

        Assert.IsTrue(view.IsTraceVisible);
        Assert.IsFalse(view.IsMapVisible);
    }

    [Test]
    public void Solving_KeepsTheTraceResult_AndShowsTheMap()
    {
        AddFlatGround();
        frontScreen.BeginFocus();
        minigame.PressButton();
        minigame.Tick(1f);
        minigame.ReleaseButton();
        view.Refresh();

        Assert.IsTrue(view.IsTraceVisible, "El resultado del trazado se queda junto al mapa, como en el Izquierdo");
        Assert.IsTrue(view.IsClearMarkVisible(FrontTrack.Left), "La palomita del resultado sigue a la vista");
        Assert.IsTrue(view.IsClearMarkVisible(FrontTrack.Right));
        Assert.IsTrue(view.IsMapVisible);
        Assert.IsNotNull(view.CurrentScan);
        Assert.AreSame(scanner, view.Scanner);
    }

    [Test]
    public void Screen_PaintsTheScanArea_ForTheFrontalWedge()
    {
        AddFlatGround();
        frontScreen.BeginFocus();
        minigame.PressButton();
        minigame.Tick(1f);
        minigame.ReleaseButton();
        view.Refresh();

        Assert.IsTrue(view.IsScanAreaVisible);
        Assert.AreEqual(view.CurrentScan.SampleCount, view.CoverageAreaSampleCount);
        Assert.AreEqual(view.CurrentScan.SampleCount * 2,
            view.MapRoot.transform.Find("ScanArea").GetComponent<MeshFilter>().sharedMesh.vertexCount);
        Assert.AreEqual(50f, view.CoverageAreaMaxRadius, 0.01f, "El cono llega al alcance del Izquierdo");
        Assert.AreEqual(2.2f, view.CoverageAreaMinRadius, 0.01f);
        Assert.AreEqual(60f, view.CoverageAreaAngularSpan, 0.5f, "Solo el hueco frontal de ±30°");
    }

    [Test]
    public void Screen_DrawsFillAndSector_ForTheFrontalWedge()
    {
        // El minijuego se resuelve en terreno plano (el detector de orugas no debe bloquear el trazado)
        // y el barranco se crea después, antes del primer Refresh que sondea el mapa.
        AddFlatGround();
        frontScreen.BeginFocus();
        minigame.PressButton();
        minigame.Tick(1f);
        minigame.ReleaseButton();
        ClearGround();
        AddGround(-100f, 100f, -100f, 10f); // borde a 10 m delante
        view.Refresh();

        Assert.Greater(view.VisibleFillSegmentCount, 0);
        Assert.IsTrue(view.IsSectorOutlineVisible);
        Assert.AreEqual(0, view.VisibleContourSegmentCount, "Sin contorno amarillo, como el Izquierdo");
        Assert.IsFalse(view.HasBarOutsidePanel(), "Ninguna marca fuera del panel");
        for (int i = 0; i < view.CurrentScan.SampleCount; i++)
        {
            if (view.CurrentScan.IsTransitableAt(i))
            {
                Assert.AreEqual(view.CurrentScan.GetFillRadius(i), view.VisibleFillRadius(i), 0.01f);
            }
        }
    }

    [Test]
    public void Screen_OnFlatGround_FillsTheFullFiftyMetreReach()
    {
        // Ata el alcance de 50 m del cono a FrontMapBounds/FrontMapScale: en un plano que cubre
        // de sobra las 25 muestras, todas se rellenan hasta el alcance completo sin recortarse
        // contra el marco del panel (criterio 3 de la revisión final).
        AddFlatGround();
        frontScreen.BeginFocus();
        minigame.PressButton();
        minigame.Tick(1f);
        minigame.ReleaseButton();
        view.Refresh();

        Assert.IsNotNull(view.CurrentScan);
        Assert.AreEqual(25, view.CurrentScan.SampleCount);
        Assert.AreEqual(25, view.VisibleFillSegmentCount, "Todas las muestras se rellenan");
        Assert.IsFalse(view.HasBarOutsidePanel(), "Ninguna marca fuera del panel");
        for (int i = 0; i < view.CurrentScan.SampleCount; i++)
        {
            Assert.AreEqual(50f, view.VisibleFillRadius(i), 0.01f,
                "El alcance de 50 m cabe entero en el mapa");
        }
    }

    [Test]
    public void Screen_MapHasNoText_AndMarksTheVehicle()
    {
        AddFlatGround();
        frontScreen.BeginFocus();
        minigame.PressButton();
        minigame.Tick(1f);
        minigame.ReleaseButton();
        view.Refresh();

        Assert.IsNotNull(view.MapRoot.transform.Find("VehicleIcon"));
        foreach (TextMesh text in view.MapRoot.GetComponentsInChildren<TextMesh>(true))
        {
            Assert.Fail("El mapa del sensor no debe llevar texto: " + text.gameObject.name);
        }
    }

    [Test]
    public void Screen_HidesTheMap_WhenTheScanEnds()
    {
        AddFlatGround();
        frontScreen.BeginFocus();
        minigame.PressButton();
        minigame.Tick(1f);
        minigame.ReleaseButton();
        view.Refresh();
        Assert.IsTrue(view.IsMapVisible);

        sensors.TickSensors(3.1f);
        view.Refresh();

        Assert.IsFalse(view.IsMapVisible);
        Assert.AreEqual(0, view.VisibleFillSegmentCount);
        Assert.IsFalse(view.IsScanAreaVisible);
    }

    [Test]
    public void Screen_RestoresTheMap_AfterAFocusSwitch()
    {
        AddFlatGround();
        frontScreen.BeginFocus();
        minigame.PressButton();
        minigame.Tick(1f);
        minigame.ReleaseButton();
        ClearGround();
        AddGround(-100f, 100f, -100f, 10f); // el borde se crea tras resolver el minijuego
        view.Refresh();
        Assert.IsTrue(view.IsMapVisible);

        frontScreen.EndFocus();
        view.Refresh();
        Assert.IsFalse(view.IsMapVisible);

        frontScreen.BeginFocus();
        view.Refresh();
        Assert.IsTrue(view.IsMapVisible, "El escaneo sigue activo: el mapa se restaura");
        Assert.IsTrue(view.IsSectorOutlineVisible);
    }

    [Test]
    public void Screen_FrontSector_IsAboveTheVehicle()
    {
        AddFlatGround();
        frontScreen.BeginFocus();
        minigame.PressButton();
        minigame.Tick(1f);
        minigame.ReleaseButton();
        view.Refresh();

        Assert.IsTrue(view.IsActiveSectorVisible);
        Assert.IsTrue(view.IsActiveSectorOnFrontSide());
    }

    [Test]
    public void Screen_WithoutScanner_ShowsNoFillOrIndicators()
    {
        view.Scanner = null;
        AddFlatGround();
        frontScreen.BeginFocus();
        minigame.PressButton();
        minigame.Tick(1f);
        minigame.ReleaseButton();
        view.Refresh();

        Assert.IsTrue(view.IsMapVisible);
        Assert.AreEqual(0, view.VisibleFillSegmentCount);
        Assert.IsFalse(view.IsScanAreaVisible);
    }
}
