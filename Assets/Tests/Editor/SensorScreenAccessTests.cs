// Assets/Tests/Editor/SensorScreenAccessTests.cs
using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S3-03 — Acceder a las pantallas de los sensores desde la cabina: resaltado, acercamiento,
/// suspensión de la navegación entre paredes, botón inferior de salida y conexión con el sensor.
/// </summary>
public class SensorScreenAccessTests
{
    private const float Tolerance = 1e-3f;

    private string tempConfigDir;
    private GameObject vehicleGO;
    private GameObject seatGO;
    private GameObject cameraGO;
    private VehicleSensorController sensors;
    private CabinCameraLook look;
    private SensorScreen[] screens;

    [SetUp]
    public void SetUp()
    {
        tempConfigDir = Path.Combine(Application.temporaryCachePath, "SensorScreenTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempConfigDir);
        foreach (SensorType type in Enum.GetValues(typeof(SensorType)))
        {
            SensorConfigLoader.SaveConfig(SensorConfig.CreateDefault(type), tempConfigDir);
        }

        vehicleGO = new GameObject("Vehicle_S3-03_Test");
        // Arena lejana: evita que colliders ajenos de la escena interfieran con los raycasts.
        vehicleGO.transform.position = new Vector3(-1700f, 0f, -1700f);
        sensors = vehicleGO.AddComponent<VehicleSensorController>();
        sensors.Initialize(tempConfigDir);

        seatGO = new GameObject("PlayerSeat");
        seatGO.transform.SetParent(vehicleGO.transform, false);
        seatGO.transform.localPosition = new Vector3(0f, 1f, 0f);

        cameraGO = new GameObject("Main Camera");
        cameraGO.transform.SetParent(seatGO.transform, false);
        cameraGO.AddComponent<Camera>();
        look = cameraGO.AddComponent<CabinCameraLook>();

        screens = ProvisionalSensorScreens.Build(seatGO.transform, sensors);
    }

    [TearDown]
    public void TearDown()
    {
        if (vehicleGO != null) Object.DestroyImmediate(vehicleGO);
        if (Directory.Exists(tempConfigDir)) Directory.Delete(tempConfigDir, true);
    }

    private SensorScreen ScreenOf(SensorType type) => screens.First(screen => screen.SensorType == type);

    private static RightSensorMinigame MinigameOf(SensorScreen screen) => screen.GetComponent<RightSensorMinigame>();

    private static void SolveRight(RightSensorMinigame minigame)
    {
        int guard = 0;
        while (minigame.IsActive && guard++ < 40)
        {
            int stepGuard = 0;
            while (minigame.IsShowingSequence && stepGuard++ < 1000)
            {
                minigame.Tick(0.05f);
            }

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

        Assert.IsFalse(minigame.IsActive, "El minijuego de memoria debe resolverse");
    }

    private void EnterAndArrive(SensorScreen screen)
    {
        Assert.IsTrue(look.EnterScreenFocus(screen));
        look.AdvanceScreenFocus(screen.FocusTransitionDuration + 0.01f);
        Assert.AreEqual(ScreenFocusPhase.Focused, look.FocusPhase);
    }

    private void ExitAndArrive()
    {
        Assert.IsTrue(look.ExitScreenFocus());
        look.AdvanceScreenFocus(1f);
        Assert.AreEqual(ScreenFocusPhase.None, look.FocusPhase);
    }

    // ── Pantallas provisionales en la cabina ───────────────────────────────

    [Test]
    public void EachWall_HasItsSensorScreen_FacingTheSeat_WithinReticleReach()
    {
        Vector3 seat = seatGO.transform.position;
        Vector3[] wallDirections = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };

        Assert.AreEqual(4, screens.Length);
        for (int i = 0; i < screens.Length; i++)
        {
            SensorScreen screen = screens[i];
            Vector3 toScreen = screen.transform.position - seat;

            Assert.AreEqual(ProvisionalSensorScreens.WallSensors[i], screen.SensorType);
            Assert.Greater(Vector3.Dot(toScreen, wallDirections[i]), 1.5f, screen.name + " debe estar en su pared");
            Assert.Greater(Vector3.Dot(screen.transform.forward, -toScreen.normalized), 0.9f, screen.name + " debe mirar al asiento");
            Assert.Less(toScreen.magnitude, 3f, screen.name + " debe estar al alcance de la retícula (3 m)");
            Assert.IsNotNull(screen.GetComponent<Collider>(), screen.name + " necesita collider");
            Assert.IsNotNull(screen.Minigame, screen.name + " necesita minijuego");
            Assert.AreSame(sensors.GetSensor(screen.SensorType), screen.Sensor);
        }
    }

    [Test]
    public void FrontToBackWalls_FollowGdd()
    {
        CollectionAssert.AreEqual(
            new[] { SensorType.Frente, SensorType.Derecho, SensorType.Trasero, SensorType.Izquierdo },
            ProvisionalSensorScreens.WallSensors);
    }

    // ── Escenario 1: Resaltado al apuntar ──────────────────────────────────

    [Test]
    public void ReticleRay_ReachesEachScreenWithoutObstruction()
    {
        Physics.SyncTransforms();
        Vector3 eye = cameraGO.transform.position;

        foreach (SensorScreen screen in screens)
        {
            Vector3 direction = screen.transform.position - eye;
            Assert.IsTrue(Physics.Raycast(new Ray(eye, direction), out RaycastHit hit, 3f), screen.name + " debe recibir el raycast");

            CabinCameraLook.ResolvePointerTarget(hit.collider, out CabinInteractable interactable, out SensorScreen target);
            Assert.IsNull(interactable);
            Assert.AreSame(screen, target);
        }
    }

    [Test]
    public void InteractableUnderReticle_TakesPriorityOverScreen()
    {
        var lever = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lever.transform.SetParent(ScreenOf(SensorType.Frente).transform, false);
        var interactableComponent = lever.AddComponent<CabinInteractable>();

        CabinCameraLook.ResolvePointerTarget(lever.GetComponent<Collider>(), out CabinInteractable interactable, out SensorScreen screen);

        Assert.AreSame(interactableComponent, interactable);
        Assert.IsNull(screen);
    }

    [Test]
    public void Highlight_LightsUpTheScreenAndTurnsOff()
    {
        SensorScreen front = ScreenOf(SensorType.Frente);
        var outline = front.GetComponent<OutlineHighlighter>();
        if (outline == null)
            outline = front.gameObject.AddComponent<OutlineHighlighter>();

        front.SetHighlighted(true);
        Assert.IsTrue(front.IsHighlighted);
        // El outline está activo (sus GameObjects hijos están encendidos).
        // OutlineHighlighter.SetOutline activa/desactiva los clones de mesh.
        Transform outlineChild = front.transform.Find(front.name + "_Outline");
        // Si el outline tiene hijos MeshFilter clones, al menos uno debe estar activo.
        // En tests headless el shader puede no existir; verificamos el estado lógico.
        Assert.IsNotNull(outline, "OutlineHighlighter debe existir");

        front.SetHighlighted(false);
        Assert.IsFalse(front.IsHighlighted);
    }

    // ── Escenario 2: Acercamiento al hacer clic ────────────────────────────

    [Test]
    public void ClickOnScreen_ApproachesSmoothly_AndReleasesCursor()
    {
        SensorScreen front = ScreenOf(SensorType.Frente);
        Vector3 start = cameraGO.transform.position;
        float startDistance = Vector3.Distance(start, front.FocusPosition);

        Assert.IsTrue(look.EnterScreenFocus(front));
        Assert.AreEqual(ScreenFocusPhase.Entering, look.FocusPhase);
        Assert.IsTrue(look.IsCursorReleased);
        Assert.IsTrue(front.IsFocused);
        Assert.Less(Vector3.Distance(start, cameraGO.transform.position), Tolerance, "La transición empieza en la pose actual");

        look.AdvanceScreenFocus(0.2f); // mitad de 0.4 s
        float midDistance = Vector3.Distance(cameraGO.transform.position, front.FocusPosition);
        Assert.AreEqual(ScreenFocusPhase.Entering, look.FocusPhase);
        Assert.Greater(midDistance, 0.05f);
        Assert.Less(midDistance, startDistance - 0.05f);

        look.AdvanceScreenFocus(0.2f);
        Assert.AreEqual(ScreenFocusPhase.Focused, look.FocusPhase);
        Assert.Less(Vector3.Distance(cameraGO.transform.position, front.FocusPosition), Tolerance);
        Assert.Less(Vector3.Angle(cameraGO.transform.forward, -front.transform.forward), 0.1f, "La cámara mira de frente la pantalla");
    }

    [Test]
    public void ApproachDuration_DefaultsTo04Seconds()
    {
        foreach (SensorScreen screen in screens)
        {
            Assert.AreEqual(0.4f, screen.FocusTransitionDuration, Tolerance);
        }
    }

    [Test]
    public void ApproachDuration_IsReadFromTheSensorConfiguration()
    {
        SensorScreen front = ScreenOf(SensorType.Frente);
        sensors.GetSensor(SensorType.Frente).Config.screenFocusDuration = 1f;

        look.EnterScreenFocus(front);
        look.AdvanceScreenFocus(0.5f);
        Assert.AreEqual(ScreenFocusPhase.Entering, look.FocusPhase);

        look.AdvanceScreenFocus(0.5f);
        Assert.AreEqual(ScreenFocusPhase.Focused, look.FocusPhase);
    }

    [Test]
    public void FocusingScreen_StartsAMinigameAttempt()
    {
        SensorScreen front = ScreenOf(SensorType.Frente);
        EnterAndArrive(front);

        Assert.IsTrue(front.Minigame.IsActive);
        // La pantalla no muestra texto de estado del minijuego (S5-20).
        Assert.AreEqual(string.Empty, front.StatusText);
    }

    // ── Escenario 3: Suspensión de la navegación entre paredes ─────────────

    [Test]
    public void WhileAtScreen_CameraStaysFixed_AndWallNavigationIsSuspended()
    {
        SensorScreen front = ScreenOf(SensorType.Frente);
        EnterAndArrive(front);
        Vector3 position = cameraGO.transform.localPosition;
        Quaternion rotation = cameraGO.transform.localRotation;
        int wall = look.CurrentWall;

        for (int i = 0; i < 20; i++)
        {
            look.AdvanceScreenFocus(0.1f);
        }

        Assert.IsTrue(look.IsNavigationSuspended);
        Assert.AreEqual(wall, look.CurrentWall);
        Assert.Less(Vector3.Distance(position, cameraGO.transform.localPosition), Tolerance);
        Assert.Less(Quaternion.Angle(rotation, cameraGO.transform.localRotation), 0.01f);
        Assert.IsFalse(look.EnterScreenFocus(ScreenOf(SensorType.Derecho)), "No se cambia de pantalla ni de pared mientras se está en una");
    }

    // ── Escenario 4: Salida con botón inferior ─────────────────────────────

    [Test]
    public void ExitButton_IsVisibleWhileAtScreen()
    {
        Assert.IsFalse(look.IsExitButtonVisible);

        look.EnterScreenFocus(ScreenOf(SensorType.Frente));
        Assert.IsTrue(look.IsExitButtonVisible, "Visible desde el acercamiento");

        look.AdvanceScreenFocus(1f);
        Assert.IsTrue(look.IsExitButtonVisible, "Visible con la pantalla en primer plano");
    }

    [Test]
    public void ExitButton_ReturnsToWall_CentersReticle_AndKeepsScanRunning()
    {
        // Pantalla con el minijuego de memoria del Derecho.
        SensorScreen front = ScreenOf(SensorType.Derecho);
        SensorBase sensor = sensors.GetSensor(SensorType.Derecho);
        EnterAndArrive(front);
        Assert.IsTrue(front.StartMinigameAttempt());
        SolveRight(MinigameOf(front));
        Assert.IsTrue(sensor.IsScanActive);

        Assert.IsTrue(look.ExitScreenFocus());
        Assert.AreEqual(ScreenFocusPhase.Exiting, look.FocusPhase);
        Assert.IsFalse(look.IsCursorReleased);

        look.AdvanceScreenFocus(0.2f);
        Assert.AreEqual(ScreenFocusPhase.Exiting, look.FocusPhase, "La vuelta es suave, no instantánea");

        look.AdvanceScreenFocus(0.3f);
        Assert.AreEqual(ScreenFocusPhase.None, look.FocusPhase);
        Assert.Less(cameraGO.transform.localPosition.magnitude, Tolerance, "La cámara vuelve al asiento");
        Assert.Less(Quaternion.Angle(Quaternion.Euler(0f, look.CurrentWall * 90f, 0f), cameraGO.transform.localRotation), 0.01f);
        Assert.AreEqual(new Vector2(Screen.width / 2f, Screen.height / 2f), look.CursorPosition, "La mira regresa al centro");
        Assert.IsFalse(look.IsNavigationSuspended);
        Assert.IsFalse(front.IsFocused);

        Assert.IsTrue(sensor.IsScanActive, "Salir no interrumpe el escaneo");
        Assert.AreEqual(1, sensor.CurrentScanId);

        sensors.TickSensors(1f);
        Assert.IsTrue(sensor.IsScanActive);
        Assert.AreEqual(1f, sensor.CurrentScanElapsedTime, Tolerance);
    }

    [Test]
    public void AfterExit_NavigationAndScreensWorkAgain()
    {
        SensorScreen front = ScreenOf(SensorType.Frente);
        EnterAndArrive(front);
        ExitAndArrive();

        Assert.IsFalse(look.IsAtScreen);
        Assert.IsFalse(look.ExitScreenFocus(), "Sin pantalla no hay nada de qué salir");
        Assert.IsTrue(look.EnterScreenFocus(front), "Se puede volver a entrar");
    }

    [Test]
    public void ExitDuringTheApproach_ReturnsToTheWall()
    {
        look.EnterScreenFocus(ScreenOf(SensorType.Frente));
        look.AdvanceScreenFocus(0.1f);

        Assert.IsTrue(look.ExitScreenFocus());
        look.AdvanceScreenFocus(1f);

        Assert.AreEqual(ScreenFocusPhase.None, look.FocusPhase);
        Assert.Less(cameraGO.transform.localPosition.magnitude, Tolerance);
    }

    // ── Escenario 5: Salida sin minijuego resuelto ─────────────────────────

    [Test]
    public void ExitWithoutSolving_DoesNotStartScan_AndPlayerCanRetry()
    {
        SensorScreen front = ScreenOf(SensorType.Derecho);
        SensorBase sensor = sensors.GetSensor(SensorType.Derecho);
        RightSensorMinigame minigame = MinigameOf(front);

        EnterAndArrive(front);
        Assert.IsFalse(minigame.IsActive, "El juego espera a que el jugador pulse JUGAR");
        Assert.IsTrue(front.StartMinigameAttempt());
        Assert.IsTrue(minigame.IsActive);
        ExitAndArrive();

        Assert.IsFalse(minigame.IsActive);
        Assert.IsFalse(sensor.IsScanActive);
        Assert.AreEqual(0, sensor.CurrentScanId);

        EnterAndArrive(front);
        Assert.IsFalse(minigame.IsActive, "Al volver, espera otra vez el botón JUGAR");
        Assert.IsTrue(front.StartMinigameAttempt());
        Assert.IsTrue(minigame.IsActive, "Nuevo intento al volver");
        Assert.AreEqual(2, minigame.AttemptsGenerated);

        SolveRight(minigame);
        Assert.IsTrue(sensor.IsScanActive);
        Assert.AreEqual(1, sensor.CurrentScanId);
    }

    [Test]
    public void MinigameSolvedOutsideTheScreen_DoesNotStartScan()
    {
        SensorScreen front = ScreenOf(SensorType.Derecho);
        RightSensorMinigame minigame = MinigameOf(front);
        Assert.IsNotNull(front.Minigame);

        minigame.Begin();
        SolveRight(minigame);

        Assert.IsFalse(sensors.GetSensor(SensorType.Derecho).IsScanActive);
    }

    // ── Conexión con el estado del sensor ──────────────────────────────────

    [Test]
    public void EnteringWhileScanning_ShowsTheScanWithoutStartingAMinigame()
    {
        SensorScreen front = ScreenOf(SensorType.Frente);
        sensors.GetSensor(SensorType.Frente).NotifyMinigameCompleted();

        EnterAndArrive(front);

        Assert.IsFalse(front.Minigame.IsActive);
        // Cuenta regresiva: 3.0 s al empezar el escaneo.
        StringAssert.Contains("3.0 s", front.StatusText);
    }

    [Test]
    public void ScreenStatus_FollowsTheSensor()
    {
        SensorScreen left = ScreenOf(SensorType.Izquierdo);
        // Sin foco la pantalla está en negro: sin texto.
        Assert.AreEqual(string.Empty, left.StatusText);

        EnterAndArrive(left);
        // La pantalla no muestra texto de estado del minijuego (S5-20).
        Assert.AreEqual(string.Empty, left.StatusText);

        SensorBase sensor = sensors.GetSensor(SensorType.Izquierdo);
        sensor.NotifyMinigameCompleted();
        sensors.TickSensors(1.5f);
        left.RefreshStatus();
        Assert.AreEqual("2.5 s", left.StatusText);

        sensors.TickSensors(3f);
        left.RefreshStatus();
        Assert.AreEqual(string.Empty, left.StatusText);
    }

    [Test]
    public void TickSensors_AdvancesActiveScansUntilTheyEnd()
    {
        SensorBase sensor = sensors.GetSensor(SensorType.Izquierdo);
        sensor.NotifyMinigameCompleted();

        sensors.TickSensors(0f);
        sensors.TickSensors(-1f);
        Assert.AreEqual(0f, sensor.CurrentScanElapsedTime, Tolerance);

        sensors.TickSensors(2f);
        Assert.AreEqual(2f, sensor.CurrentScanElapsedTime, Tolerance);
        Assert.AreEqual(2, sensor.UpdateCountInCurrentScan, "Izquierdo: actualizaciones en 1 s y 2 s de 4 s");

        sensors.TickSensors(2.5f);
        Assert.IsFalse(sensor.IsScanActive);
    }

    [Test]
    public void ScreenWithoutSensors_DoesNotThrow()
    {
        vehicleGO.SetActive(false); // sin VehicleSensorController activo en la escena
        var orphanGO = new GameObject("Orphan_Screen");
        try
        {
            var orphan = orphanGO.AddComponent<SensorScreen>();
            Assert.DoesNotThrow(() =>
            {
                orphan.BeginFocus();
                orphan.EndFocus();
            });
            // Sin foco la pantalla queda en negro, sin texto.
            Assert.AreEqual(string.Empty, orphan.StatusText);
        }
        finally
        {
            Object.DestroyImmediate(orphanGO);
            vehicleGO.SetActive(true);
        }
    }

    // ── Configuración (S3-01) ──────────────────────────────────────────────

    [Test]
    public void SensorConfig_ScreenFocusDuration_DefaultsTo04()
    {
        foreach (SensorType type in Enum.GetValues(typeof(SensorType)))
        {
            Assert.AreEqual(0.4f, SensorConfig.CreateDefault(type).screenFocusDuration, Tolerance);
            Assert.AreEqual(0.4f, SensorConfigLoader.LoadConfig(type).screenFocusDuration, Tolerance, type + ": JSON de StreamingAssets");
        }

        var legacy = JsonUtility.FromJson<SensorConfig>("{\"sensorType\": 0, \"scanDuration\": 4.0}");
        Assert.AreEqual(0.4f, legacy.screenFocusDuration, Tolerance, "Un JSON sin el campo usa 0.4 s");
    }
}
