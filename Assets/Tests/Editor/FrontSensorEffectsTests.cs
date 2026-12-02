// Assets/Tests/Editor/FrontSensorEffectsTests.cs
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S3-05 — Efectos únicos del Sensor Frente: energía (20 % del Ratio durante 1 s) y Atracción
/// (2 % de la cantidad actual, redondeada) aplicados una sola vez por activación válida, sin
/// Reacción ni Área. Cubre además que la lectura de 3 s y el abandono no repiten ni devuelven los
/// efectos ya aplicados. El minijuego se resuelve con el clasificador de figuras de la Tarea 2.
/// S3-07/R-S8: el parpadeo de la línea del borde —el mismo efecto del Izquierdo y el Trasero, pero por
/// cuadro, porque el escaneo del Frente no emite actualizaciones informativas— y el sonido de sondeo del
/// Frente, que suena una sola vez por escaneo resuelto (R-S3).
/// </summary>
public class FrontSensorEffectsTests
{
    private const float Tolerance = 1e-3f;

    /// <summary>
    /// Capa propia de la prueba para el suelo sondeado: aísla el escaneo de los colliders que otras
    /// suites dejan en la escena (la contaminación entre fixtures que ya afecta a las pruebas de
    /// sensores topográficos del baseline).
    /// </summary>
    private const int GroundProbeLayer = 31;

    private static readonly Vector3 VehiclePosition = new Vector3(200f, 0f, 0f);

    private string tempConfigDir;
    private GameObject vehicleGO;
    private VehicleSensorController sensors;
    private FrontTerrainScanner scanner;
    private SensorScreen frontScreen;
    private ShapeClassificationMinigame minigame;
    private FrontSensorScreenView view;
    private SensorEffectsManager manager;
    private FakeEnergySource energy;
    private ProvisionalEnvironmentAttention attention;
    private FakeReaction reaction;
    private GameObject groundRoot;
    private CabinAudioController audio;

    [SetUp]
    public void SetUp()
    {
        tempConfigDir = Path.Combine(Application.temporaryCachePath, "FrontSensorEffects_" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempConfigDir);
        foreach (SensorType type in System.Enum.GetValues(typeof(SensorType)))
        {
            SensorConfigLoader.SaveConfig(SensorConfig.CreateDefault(type), tempConfigDir);
        }

        // El singleton de audio es estático y otra suite puede haber dejado uno vivo: se limpia antes
        // de cada prueba de esta clase.
        ClearAudioSingleton();

        vehicleGO = new GameObject("Vehicle_S3-05_Effects");
        vehicleGO.transform.position = VehiclePosition;
        vehicleGO.AddComponent<FrontTrackDetector>();
        scanner = vehicleGO.AddComponent<FrontTerrainScanner>();
        // El sondeo del terreno se restringe a una capa propia de la prueba: así los colliders que otras
        // suites dejan en la escena no ensucian el escaneo (contaminación entre fixtures).
        SetScannerGroundLayer(scanner, GroundProbeLayer);
        // Y las reglas del terreno se fijan a las por defecto, para que un fixture que las dejara
        // cambiadas no altere el borde sondeado.
        TerrainRulesLoader.SetCurrent(TerrainRules.CreateDefault());
        sensors = vehicleGO.AddComponent<VehicleSensorController>();
        sensors.Initialize(tempConfigDir);

        // Pantalla completa del Frente (Tarea 2/4): sobre ella viven el minijuego de figuras y el mapa
        // topográfico del cono, cuyo parpadeo del contorno (S3-07) se prueba aquí, igual que el del
        // Trasero en RearSensorEffectsTests.
        var seat = new GameObject("PlayerSeat");
        seat.transform.SetParent(vehicleGO.transform, false);
        seat.transform.localPosition = new Vector3(0f, 1f, 0f);
        SensorScreen[] screens = ProvisionalSensorScreens.Build(seat.transform, sensors);
        frontScreen = screens.First(screen => screen.SensorType == SensorType.Frente);
        minigame = frontScreen.GetComponent<ShapeClassificationMinigame>();
        view = frontScreen.GetComponent<FrontSensorScreenView>();

        groundRoot = new GameObject("Ground_S3-05_Effects");
        groundRoot.transform.SetPositionAndRotation(VehiclePosition, Quaternion.identity);
        Physics.SyncTransforms();

        energy = new FakeEnergySource();
        attention = vehicleGO.AddComponent<ProvisionalEnvironmentAttention>();
        attention.Configure(50, 100);
        reaction = new FakeReaction();
        manager = vehicleGO.AddComponent<SensorEffectsManager>();
        manager.LogImpacts = false;
        manager.Bind(sensors, energy, attention, reaction);

        frontScreen.BeginFocus();
    }

    [TearDown]
    public void TearDown()
    {
        if (groundRoot != null) Object.DestroyImmediate(groundRoot);
        if (audio != null) Object.DestroyImmediate(audio.gameObject);
        ClearAudioSingleton();
        if (vehicleGO != null) Object.DestroyImmediate(vehicleGO);
        TerrainRulesLoader.SetCurrent(null);
        if (Directory.Exists(tempConfigDir)) Directory.Delete(tempConfigDir, true);
    }

    /// <summary>Envía las seis figuras por su recuadro correcto: el Frente resuelve con distancia 0.</summary>
    private void Solve()
    {
        for (int i = 0; i < ShapeClassificationMinigame.FigureCount; i++)
        {
            minigame.PressBox(minigame.CurrentShape);
        }
    }

    /// <summary>Sensor Frente bajo prueba.</summary>
    private SensorBase FrontSensor => sensors.GetSensor(SensorType.Frente);

    /// <summary>Losa de suelo (coordenadas locales del vehículo) con la cara superior a <paramref name="topY"/>.</summary>
    private void AddGround(float xMin, float xMax, float zMin, float zMax, float topY = 0f)
    {
        GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        slab.name = "Ground_" + groundRoot.transform.childCount;
        slab.layer = GroundProbeLayer;
        slab.transform.SetParent(groundRoot.transform, false);
        slab.transform.localPosition = new Vector3((xMin + xMax) * 0.5f, topY - 0.5f, (zMin + zMax) * 0.5f);
        slab.transform.localScale = new Vector3(xMax - xMin, 1f, zMax - zMin);
        Physics.SyncTransforms();
    }

    /// <summary>Borde delante: el suelo firme termina en z = 10 m (el cono frontal lo toca en todo su ancho).</summary>
    private void AddFrontCliff() => AddGround(-100f, 100f, -100f, 10f);

    /// <summary>
    /// Controlador de audio como doble de prueba, dejado como <see cref="CabinAudioController.Instance"/>
    /// para que la pantalla del Frente le dispare el sondeo. Sin clip asignado: la prueba cuenta los
    /// disparos, no el audio renderizado.
    /// </summary>
    private CabinAudioController NewAudioController()
    {
        var go = new GameObject("Audio_S3-07_Front_Test");
        go.transform.SetParent(vehicleGO.transform, false);
        audio = go.AddComponent<CabinAudioController>();
        if (CabinAudioController.Instance != audio)
        {
            typeof(CabinAudioController)
                .GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(audio, null);
        }

        return audio;
    }

    private static void ClearAudioSingleton()
    {
        typeof(CabinAudioController)
            .GetProperty("Instance", BindingFlags.Public | BindingFlags.Static)
            .SetValue(null, null);
    }

    /// <summary>Restringe el sondeo del escáner a la capa de la prueba (campo serializado privado).</summary>
    private static void SetScannerGroundLayer(FrontTerrainScanner target, int layer)
    {
        typeof(FrontTerrainScanner)
            .GetField("groundLayers", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(target, (LayerMask)(1 << layer));
    }

    [Test]
    public void ValidFrontActivation_ConsumesTwentyPercentOfTheRatioForOneSecond()
    {
        Solve();
        manager.Tick(1f);

        var impact = manager.GetLastImpact(SensorType.Frente);
        Assert.AreEqual(999.4f, energy.CurrentEnergy, Tolerance);  // 3 u/s × 20% × 1 s
        Assert.AreEqual(0.6f, impact.EnergyRatePerSecond, Tolerance);
        Assert.AreEqual(0.6f, impact.EnergyConsumed, Tolerance);
        Assert.AreEqual(1f, impact.EnergyConsumptionDuration, Tolerance);
        Assert.AreEqual(0, manager.ActiveConsumptionCount);
    }

    [Test]
    public void FrontEnergyConsumption_IsNotExtendedByTheThreeSecondScan()
    {
        Solve();
        manager.Tick(1f);
        Assert.AreEqual(999.4f, energy.CurrentEnergy, Tolerance);

        sensors.TickSensors(3.1f);       // termina la lectura de 3 s
        manager.Tick(5f);

        Assert.AreEqual(999.4f, energy.CurrentEnergy, Tolerance);
        Assert.AreEqual(0, manager.ActiveConsumptionCount);
    }

    [Test]
    public void EnergyConsumption_UsesTheCurrentRatio()
    {
        energy.CurrentConsumptionRatio = 6f;
        Solve();
        manager.Tick(1f);

        Assert.AreEqual(998.8f, energy.CurrentEnergy, Tolerance);  // 6 u/s × 20% × 1 s
    }

    [Test]
    public void ValidFrontActivation_AddsRoundedTwoPercentOfTheCurrentAttractionOnce()
    {
        Solve();

        Assert.AreEqual(51, attention.CurrentAttractionAmount);    // 2% de 50 = 1
        Assert.AreEqual(1f, manager.GetLastImpact(SensorType.Frente).AttractionAdded, Tolerance);
        Assert.AreEqual(1, attention.AttractionIncreaseCount);

        sensors.TickSensors(3.1f);

        Assert.AreEqual(51, attention.CurrentAttractionAmount, "La lectura no repite Atracción");
        Assert.AreEqual(1, attention.AttractionIncreaseCount);
    }

    [Test]
    public void FrontActivation_AddsNoReactionNorAreaModifier()
    {
        Solve();

        Assert.IsEmpty(reaction.ReactionIncreases);
        Assert.AreEqual(0, attention.AreaModificationCount);
        Assert.AreEqual(0, attention.ActiveAreaModifierCount);
        Assert.AreEqual(0f, attention.TotalAreaAdded);
        Assert.AreEqual(0f, manager.GetLastImpact(SensorType.Frente).ReactionAdded);
        Assert.AreEqual(0f, manager.GetLastImpact(SensorType.Frente).AreaAdded);
    }

    [Test]
    public void LeavingTheScreenAfterActivation_DoesNotRefundEnergyNorAttraction()
    {
        Solve();
        manager.Tick(0.5f);
        Assert.AreEqual(999.7f, energy.CurrentEnergy, Tolerance);
        Assert.AreEqual(51, attention.CurrentAttractionAmount);

        frontScreen.EndFocus();          // el escaneo sigue su curso
        manager.Tick(0.5f);              // el consumo de 1 s termina igual

        Assert.AreEqual(999.4f, energy.CurrentEnergy, Tolerance);
        Assert.AreEqual(51, attention.CurrentAttractionAmount);
        Assert.AreEqual(1, attention.AttractionIncreaseCount);
        Assert.AreEqual(1, manager.AppliedScanCount);
    }

    [Test]
    public void AbortingBeforeSolving_AppliesNoEffects()
    {
        minigame.PressBox(minigame.CurrentShape);
        minigame.PressBox(minigame.CurrentShape);
        minigame.Abort();

        manager.Tick(1f);
        Assert.AreEqual(1000f, energy.CurrentEnergy, Tolerance);
        Assert.AreEqual(50, attention.CurrentAttractionAmount);
        Assert.AreEqual(0, manager.AppliedScanCount);
    }

    [Test]
    public void SecondValidActivation_AppliesTheEffectsAgain()
    {
        Solve();
        manager.Tick(1f);
        sensors.TickSensors(3.1f);       // termina la lectura
        minigame.Begin();                // en runtime lo hace SensorScreen

        Solve();
        manager.Tick(1f);

        Assert.AreEqual(998.8f, energy.CurrentEnergy, Tolerance);
        Assert.AreEqual(52, attention.CurrentAttractionAmount);    // 51 + 2% de 51 = 52
        Assert.AreEqual(2, attention.AttractionIncreaseCount);
        Assert.AreEqual(2, manager.AppliedScanCount);
    }

    // ── S3-07/R-S8: el parpadeo de la línea del borde (el mismo efecto del Izquierdo y el Trasero) ──
    // El Frente no emite actualizaciones informativas en el juego: su línea parpadea por cuadro mientras
    // está a la vista, y eso lo prueba FrontContourBlink_AtSixtyFps_KeepsTheLineVisibleMostOfTheTime.
    // Donde una prueba llama a TriggerInformationUpdate() a mano es solo una vía de prueba que en el
    // juego no existe (R-S8).

    [Test]
    public void FrontContourBlink_FirstTrace_DoesNotBlink()
    {
        AddFrontCliff();
        Solve();
        view.Refresh();

        int drawn = view.CurrentScan.ContourSegments.Count;
        Assert.Greater(drawn, 0, "Con el borde delante, el Frente dibuja la línea amarilla");
        Assert.IsFalse(view.IsContourBlinking, "El primer trazado de un escaneo no parpadea");
        Assert.AreEqual(drawn, view.VisibleContourSegmentCount, "La línea aparece completa, sin parpadeo");
    }

    [Test]
    public void FrontContourBlink_OnScanUpdate_TurnsTheLineOffForOneTenthAndBackOn()
    {
        AddFrontCliff();
        Solve();
        view.Refresh();
        int drawn = view.CurrentScan.ContourSegments.Count;
        Assert.Greater(drawn, 0);

        // El Frente no emite actualizaciones informativas en el juego (R-S8): el parpadeo real lo pide
        // la vista cada cuadro. Aquí se dispara una actualización a mano solo para ejercitar la misma
        // puerta (OnScanDrawn → RequestFlash) y comprobar que el destello dura 0.1 s y vuelve.
        FrontSensor.TriggerInformationUpdate();
        view.Refresh();
        Assert.IsTrue(view.IsContourBlinking, "Cada actualización marca el parpadeo");
        Assert.AreEqual(0, view.VisibleContourSegmentCount, "El parpadeo apaga la línea entera");

        // …y a los 0.1 s vuelve tal como estaba (sin volver a tocar el escáner: solo avanza la vista).
        view.Tick(SensorMapView.ContourBlink.Duration);
        view.Refresh();
        Assert.IsFalse(view.IsContourBlinking);
        Assert.AreEqual(drawn, view.VisibleContourSegmentCount, "La línea vuelve tal como estaba");
    }

    [Test]
    public void FrontContourBlink_WithALongFrame_IsConsumedInsteadOfLeavingTheLineOff()
    {
        AddFrontCliff();
        Solve();
        view.Refresh();
        int drawn = view.CurrentScan.ContourSegments.Count;

        FrontSensor.TriggerInformationUpdate();
        view.Refresh();
        Assert.IsTrue(view.IsContourBlinking);

        // Un cuadro largo (0.3 s > 0.1 s) consume el parpadeo completo, no lo deja a medias.
        view.Tick(0.3f);
        view.Refresh();
        Assert.IsFalse(view.IsContourBlinking);
        Assert.AreEqual(drawn, view.VisibleContourSegmentCount, "La línea vuelve completa tras consumir el parpadeo");
    }

    [Test]
    public void FrontContourBlink_DoesNotSurviveTheEndOfTheScan()
    {
        AddFrontCliff();
        Solve();
        view.Refresh();

        // El parpadeo arranca con una actualización…
        FrontSensor.TriggerInformationUpdate();
        view.Refresh();
        Assert.IsTrue(view.IsContourBlinking);

        // …y al terminar el escaneo no queda ningún parpadeo pendiente: la línea no se queda apagada.
        sensors.TickSensors(3.1f);
        view.Refresh();
        Assert.IsFalse(FrontSensor.IsScanActive);
        Assert.IsFalse(view.IsContourBlinking, "El parpadeo no sobrevive al final del escaneo");
        Assert.IsFalse(view.IsMapVisible, "Y el mapa se apaga sin dejar la línea colgada");
    }

    [Test]
    public void FrontContourBlink_IsClearedByAMidScanFocusSwitch()
    {
        AddFrontCliff();
        Solve();
        view.Refresh();

        // Se arma el destello ANTES de perder el foco (R-S7): sin esto la aserción sería vacua, porque
        // nada habría encendido el parpadeo y borrar el Clear() de la ruta de pérdida de foco no haría
        // fallar la prueba.
        FrontSensor.TriggerInformationUpdate();
        view.Refresh();
        Assert.IsTrue(view.IsContourBlinking, "El destello queda armado antes de salir de la pantalla");

        frontScreen.EndFocus();
        view.Refresh();
        Assert.IsFalse(view.IsMapVisible, "Sin foco el mapa se apaga");
        Assert.IsFalse(view.IsContourBlinking, "Sin foco no queda ningún parpadeo pendiente");

        frontScreen.BeginFocus();
        view.Refresh();
        Assert.IsTrue(view.IsMapVisible, "El mapa se restaura al volver");
        Assert.IsFalse(view.IsContourBlinking, "La línea vuelve encendida, sin parpadeo colgado");
        Assert.AreEqual(view.CurrentScan.ContourSegments.Count, view.VisibleContourSegmentCount,
            "La línea del borde vuelve tal como estaba");
    }

    [Test]
    public void FrontContourBlink_AtSixtyFps_KeepsTheLineVisibleMostOfTheTime()
    {
        // R-S8: el Frente no emite actualizaciones informativas, así que su línea parpadea por cuadro
        // mientras está dibujada —la vista pide el destello en la ruta que corre cada cuadro— y el piso
        // de separación del ayudante (R-S6) lo limita a ~2.5 destellos por segundo. Esta prueba maneja
        // cuadros reales a 60 Hz: si se quita el RequestFlash() por cuadro, no hay ni un destello y falla.
        AddFrontCliff();
        Solve();
        view.Refresh(); // primer trazado, sin parpadeo (R-S1)
        int drawn = view.CurrentScan.ContourSegments.Count;
        Assert.Greater(drawn, 0, "Con el borde delante, el Frente dibuja la línea amarilla");

        const float step = 1f / 60f; // un cuadro a 60 fps
        const int frames = 120;       // 2 s de escaneo
        int visibleFrames = 0;
        int flashes = 0;
        bool wasBlinking = false;
        for (int i = 0; i < frames; i++)
        {
            view.Tick(step);
            view.Refresh();

            bool blinking = view.IsContourBlinking;
            if (blinking)
            {
                Assert.AreEqual(0, view.VisibleContourSegmentCount, "El destello apaga la línea entera");
            }
            else
            {
                visibleFrames++;
            }

            if (blinking && !wasBlinking)
            {
                flashes++;
            }

            wasBlinking = blinking;
        }

        Assert.IsTrue(FrontSensor.IsScanActive, "Los 2 s caben en el escaneo de 3 s");
        Assert.Greater(visibleFrames, frames / 2, "La línea del borde se ve la mayor parte del tiempo");
        Assert.GreaterOrEqual(flashes, 4, "Destella a un ritmo perceptible (≈2–3 por segundo)");
        Assert.LessOrEqual(flashes, 6, "Y no más rápido que el piso de separación (0.4 s)");
    }

    [Test]
    public void FrontContourBlink_EndsOff_WhenTheMapTurnsOff()
    {
        // R-S8: al terminar el escaneo (o al perderse el foco) la línea no queda apagada. Aquí se maneja
        // un cuadro a la vez, como la ruta real, y se apaga el mapa con el escaneo terminado.
        AddFrontCliff();
        Solve();
        view.Refresh(); // primer trazado, sin parpadeo
        view.Tick(1f / 60f);
        view.Refresh();
        Assert.IsTrue(view.IsContourBlinking, "El parpadeo por cuadro ya está en marcha");

        sensors.TickSensors(3.1f); // termina el escaneo de 3 s
        view.Tick(1f / 60f);
        view.Refresh();

        Assert.IsFalse(FrontSensor.IsScanActive);
        Assert.IsFalse(view.IsMapVisible, "El mapa se apaga");
        Assert.IsFalse(view.IsContourBlinking, "La línea no queda colgada apagada");
        Assert.AreEqual(0, view.VisibleContourSegmentCount, "Ni ningún segmento encendido fuera del mapa");

        // Al perder el foco con el escaneo aún activo, tampoco queda apagada al volver.
        minigame.Begin();
        Solve();
        view.Refresh();
        view.Tick(1f / 60f);
        view.Refresh();
        Assert.IsTrue(view.IsContourBlinking);
        frontScreen.EndFocus();
        view.Refresh();
        Assert.IsFalse(view.IsContourBlinking, "Sin foco no queda ningún parpadeo pendiente");
    }

    // ── R-S3: el sonido de sondeo del Frente, una sola vez por escaneo resuelto ──

    [Test]
    public void FrontScan_PlaysTheProbingSoundExactlyOncePerSolvedScan()
    {
        CabinAudioController audioDouble = NewAudioController();
        Assert.AreEqual(0, audioDouble.RadarPlayCount);

        Solve();
        Assert.AreEqual(1, audioDouble.RadarPlayCount, "Resolver el minijuego del Frente dispara el sondeo una sola vez");

        // Las actualizaciones del escaneo (la lectura de 3 s) no vuelven a sonar.
        sensors.TickSensors(3.1f);
        Assert.AreEqual(1, audioDouble.RadarPlayCount, "El escaneo en curso no repite el sondeo");

        // Un segundo escaneo resuelto sí vuelve a sonar, de nuevo una sola vez.
        minigame.Begin();
        Solve();
        Assert.AreEqual(2, audioDouble.RadarPlayCount, "El segundo escaneo resuelto suena una vez más");
    }
}
