// Assets/Tests/Editor/VehiclePowerControllerTests.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// S4-02 — Manivela y recarga con energía cero. Al llegar la energía a 0 el vehículo se apaga por
/// completo (GDD 16.8.1: «se deshabilitan por completo todos los sensores y todas las maneras de
/// moverse del vehículo, quedando disponibles únicamente las acciones manuales»); en cuanto la
/// manivela lleva la energía por encima de 0 todo vuelve con las mismas reglas de consumo, y el ciclo
/// apagar → recuperarse → continuar se repite sin límite.
/// </summary>
public class VehiclePowerControllerTests
{
    private const float Tolerance = 1e-3f;

    private string tempConfigDir;
    private GameObject vehicleGO;
    private GameObject seatGO;
    private GameObject cameraGO;
    private GameObject crankGO;
    private GameObject gearGO;

    private VehicleEnergyController energy;
    private VehicleEnergySettings energySettings;
    private VehicleMovementController movement;
    private VehicleSensorController sensors;
    private SensorEffectsManager effects;
    private VehicleTerrainGuard guard;
    private VehiclePowerController power;
    private CabinCameraLook look;
    private SensorScreen[] screens;

    private CabinInteractable crank;
    private HandCrankController handCrank;
    private CabinInteractable gearLever;
    private LeverSnapper gearSnapper;
    private GameObject directionGO;
    private CabinInteractable directionLever;

    private const BindingFlags NonPublicInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    [SetUp]
    public void SetUp()
    {
        tempConfigDir = Path.Combine(Application.temporaryCachePath, "VehiclePowerTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempConfigDir);
        foreach (SensorType type in Enum.GetValues(typeof(SensorType)))
        {
            SensorConfigLoader.SaveConfig(SensorConfig.CreateDefault(type), tempConfigDir);
        }

        vehicleGO = new GameObject("Vehicle_S4-02_Test");

        // Movimiento (arrastra su Rigidbody por RequireComponent) y tanque de energía con los valores del GDD.
        movement = vehicleGO.AddComponent<VehicleMovementController>();
        energy = vehicleGO.AddComponent<VehicleEnergyController>();
        energySettings = ScriptableObject.CreateInstance<VehicleEnergySettings>();
        energy.Settings = energySettings;
        energy.Initialize();

        // Sensores reales y gestor de efectos conectado al tanque real, para poder comprobar que un
        // consumo pendiente no se come la energía que devuelve la manivela.
        sensors = vehicleGO.AddComponent<VehicleSensorController>();
        sensors.Initialize(tempConfigDir);
        effects = vehicleGO.AddComponent<SensorEffectsManager>();
        effects.LogImpacts = false;
        effects.Bind(
            sensors,
            new VehicleEnergySensorAdapter(energy),
            vehicleGO.AddComponent<ProvisionalEnvironmentAttention>(),
            vehicleGO.AddComponent<ProvisionalEnemyReaction>());

        guard = vehicleGO.AddComponent<VehicleTerrainGuard>();

        // El controlador de energía se monta antes que la cabina: las pantallas lo buscan por sus
        // padres en cuanto nacen y, si no lo encuentran, caen a un barrido de escena que en EditMode
        // podría toparse con el de SampleScene si otra prueba la dejó abierta.
        power = vehicleGO.AddComponent<VehiclePowerController>();

        // Cabina: asiento, cámara y las cuatro pantallas provisionales.
        seatGO = new GameObject("PlayerSeat");
        seatGO.transform.SetParent(vehicleGO.transform, false);
        seatGO.transform.localPosition = new Vector3(0f, 1f, 0f);

        cameraGO = new GameObject("Main Camera");
        cameraGO.transform.SetParent(seatGO.transform, false);
        cameraGO.AddComponent<Camera>();
        look = cameraGO.AddComponent<CabinCameraLook>();

        screens = ProvisionalSensorScreens.Build(seatGO.transform, sensors);
        foreach (SensorScreen screen in screens)
        {
            screen.PowerController = power;
        }

        // Manivela: acción manual que debe seguir viva con el vehículo apagado (S4-01).
        crankGO = new GameObject("Crank_Test");
        crankGO.transform.SetParent(vehicleGO.transform, false);
        GameObject wheel = new GameObject("Wheel");
        wheel.transform.SetParent(crankGO.transform, false);
        crankGO.AddComponent<BoxCollider>();
        crank = crankGO.AddComponent<CabinInteractable>();
        crank.ConfigureCrankDrag(wheel.transform, 0.26f);
        handCrank = crankGO.AddComponent<HandCrankController>();
        handCrank.Energy = energy;
        handCrank.Config = new VehicleStorageConfig { energyPerTurn = 74f };
        handCrank.ConfigureCrank(crank, null);

        // Palanca de marchas: se mueve con el vehículo apagado, pero no propulsa.
        gearGO = new GameObject("GearLever_Test");
        gearGO.transform.SetParent(vehicleGO.transform, false);
        gearGO.AddComponent<BoxCollider>();
        gearLever = gearGO.AddComponent<CabinInteractable>();
        gearLever.ConfigureDrag(Vector3.forward, -0.2f, 0.2f);
        gearLever.SetWorksWithoutPower(true);
        gearSnapper = gearGO.AddComponent<LeverSnapper>();
        gearSnapper.ConfigureNotches(GearNotches);

        // Palanca de dirección: misma regla que la de marchas.
        directionGO = new GameObject("DirectionLever_Test");
        directionGO.transform.SetParent(vehicleGO.transform, false);
        directionGO.AddComponent<BoxCollider>();
        directionLever = directionGO.AddComponent<CabinInteractable>();
        directionLever.ConfigurePivotDrag(Vector3.right, Vector3.forward,
            new Vector2(-0.18f, -0.18f), new Vector2(0.18f, 0.18f));
        directionLever.SetWorksWithoutPower(true);

        power.ResolveDependencies();
        power.Evaluate();   // Estado inicial: tanque lleno, vehículo encendido.
    }

    [TearDown]
    public void TearDown()
    {
        if (vehicleGO != null) Object.DestroyImmediate(vehicleGO);
        if (energySettings != null) Object.DestroyImmediate(energySettings);
        if (Directory.Exists(tempConfigDir)) Directory.Delete(tempConfigDir, true);
    }

    // Orden físico de la palanca de aceleración: 0=R, 1=N, 2=Uno, 3=Dos, 4=Tres.
    private static readonly float[] GearNotches = { -0.16f, -0.08f, 0f, 0.08f, 0.16f };

    private SensorScreen ScreenOf(SensorType type) => screens.First(screen => screen.SensorType == type);

    /// <summary>Vacía el tanque y deja que el controlador aplique el apagado.</summary>
    private void Drain()
    {
        energy.ConsumeExternal(energy.MaxEnergy);
        Assert.AreEqual(0f, energy.CurrentEnergy, Tolerance, "El tanque debe quedar exactamente en 0.");
        power.Evaluate();
    }

    /// <summary>Da una vuelta completa a la manivela y deja que el controlador aplique el encendido.</summary>
    private float CrankOneTurn()
    {
        float restored = handCrank.RegisterRotation(HandCrankController.DegreesPerTurn);
        power.Evaluate();
        return restored;
    }

    private void BuildVelocity(Marcha marcha, DireccionPalanca direction)
    {
        movement.CurrentMarcha = marcha;
        movement.CurrentDirection = direction;
        for (int i = 0; i < 200; i++)
        {
            movement.ApplyMovementStep(0.02f);
        }
    }

    private static Vector3 Horizontal(Vector3 velocity) => new Vector3(velocity.x, 0f, velocity.z);

    // ── Regla: el umbral del apagado ──────────────────────────────────────

    [Test]
    public void ResolveShutdown_IsTrueOnlyAtOrBelowZero()
    {
        Assert.IsTrue(VehiclePowerController.ResolveShutdown(0f));
        Assert.IsTrue(VehiclePowerController.ResolveShutdown(-1f));
        Assert.IsFalse(VehiclePowerController.ResolveShutdown(0.0001f));
        Assert.IsFalse(VehiclePowerController.ResolveShutdown(1000f));
    }

    [Test]
    public void IsDepleted_TracksTheTankWithoutTouchingTheConsumptionRules()
    {
        Assert.IsFalse(energy.IsDepleted, "Con el tanque lleno no hay apagado.");
        energy.ConsumeExternal(energy.MaxEnergy);
        Assert.IsTrue(energy.IsDepleted);
        energy.RestoreEnergy(74f);
        Assert.IsFalse(energy.IsDepleted);
    }

    [Test]
    public void TheVehicleStartsPoweredWithAFullTank()
    {
        Assert.IsFalse(power.IsShutdown);
        Assert.IsTrue(movement.PropulsionEnabled);
        Assert.IsTrue(sensors.SensorsEnabled);
        Assert.IsFalse(look.ManualActionsOnly);
    }

    // ── Escenario 1: la manivela funciona con todo lo demás apagado ───────

    [Test]
    public void TheCrankStillRestoresEnergyWhileTheVehicleIsShutDown()
    {
        Drain();
        Assert.IsTrue(power.IsShutdown, "El vehículo debe estar apagado antes de girar la manivela.");

        float restored = CrankOneTurn();

        Assert.AreEqual(74f, restored, Tolerance, "El apagado no afecta a la manivela: la vuelta restaura con normalidad.");
        Assert.AreEqual(74f, energy.CurrentEnergy, Tolerance);
    }

    [Test]
    public void TheCrankAndTheLeversWorkWithoutPower()
    {
        Assert.IsTrue(crank.WorksWithoutPower, "La manivela nunca se apaga (GDD 16.8.1).");
        Assert.IsTrue(gearLever.WorksWithoutPower, "marchas se mueve con energía 0, aunque no propulse");
        Assert.IsTrue(directionLever.WorksWithoutPower, "dirección se mueve con energía 0, aunque no gire");
    }

    [Test]
    public void TheCrankPrefabFromS4_01_WorksWithoutPowerWithoutBeingReserialized()
    {
        // Crank.prefab viene de S4-01 con crankDrag serializado y sin el campo nuevo: el respaldo del
        // modo manivela es lo que evita tener que regenerar el prefab.
        GameObject legacyGO = new GameObject("Crank_Legacy");
        try
        {
            GameObject wheel = new GameObject("Wheel");
            wheel.transform.SetParent(legacyGO.transform, false);
            CabinInteractable legacy = legacyGO.AddComponent<CabinInteractable>();
            legacy.ConfigureCrankDrag(wheel.transform, 0.26f);
            legacy.SetWorksWithoutPower(false);   // como si el prefab no trajera el campo

            Assert.IsTrue(legacy.WorksWithoutPower);
        }
        finally
        {
            Object.DestroyImmediate(legacyGO);
        }
    }

    [Test]
    public void ManualActionsOnly_KeepsTheCrankHoverableAndDraggable()
    {
        Drain();

        CabinCameraLook.ResolvePointerTarget(crankGO.GetComponent<Collider>(), true,
            out CabinInteractable target, out SensorScreen screen);

        Assert.AreSame(crank, target, "La manivela sigue resaltándose con el vehículo apagado.");
        Assert.IsNull(screen);
        Assert.IsTrue(look.BeginDrag(crank), "La manivela sigue pudiéndose agarrar.");
    }

    // ── Escenario 2: superar cero devuelve el control ─────────────────────

    [Test]
    public void CrossingAboveZero_ReenablesMovementAndSensorsImmediately()
    {
        Drain();
        Assert.IsFalse(movement.PropulsionEnabled);
        Assert.IsFalse(sensors.SensorsEnabled);

        CrankOneTurn();

        Assert.IsFalse(power.IsShutdown);
        Assert.IsTrue(movement.PropulsionEnabled);
        Assert.IsTrue(sensors.SensorsEnabled);
        Assert.IsFalse(look.ManualActionsOnly);
    }

    [Test]
    public void CrossingAboveZero_ResumesUnderTheLeverPositionsTheDriverLeft()
    {
        movement.CurrentMarcha = Marcha.Tres;
        movement.CurrentDirection = DireccionPalanca.Frente;

        Drain();
        Assert.AreEqual(Marcha.Tres, movement.CurrentMarcha, "El apagado no mueve las palancas.");
        Assert.AreEqual(DireccionPalanca.Frente, movement.CurrentDirection);

        CrankOneTurn();
        movement.ApplyMovementStep(0.02f);

        Assert.Greater(Horizontal(movement.Rigidbody.linearVelocity).magnitude, 0f,
            "Con la energía de vuelta el vehículo retoma la marcha que el jugador había dejado puesta.");
    }

    [Test]
    public void CrossingAboveZero_DoesNotChangeTheConsumptionRules()
    {
        Drain();
        CrankOneTurn();

        float before = energy.CurrentEnergy;
        energy.ConsumeStep(Marcha.Tres, DireccionPalanca.Frente, 1f);

        // Marcha 3: 140% de 12 u/s = 16.8 u en un segundo, exactamente igual que antes del apagado.
        Assert.AreEqual(before - 16.8f, energy.CurrentEnergy, Tolerance);
    }

    [Test]
    public void CrossingAboveZero_LetsTheScreensAndTheLeversRespondAgain()
    {
        Drain();
        CrankOneTurn();

        SensorScreen screen = ScreenOf(SensorType.Trasero);
        Assert.IsTrue(screen.IsPowered);
        Assert.IsTrue(look.EnterScreenFocus(screen));
        look.ExitScreenFocus();
        look.AdvanceScreenFocus(1f);

        Assert.IsTrue(look.BeginDrag(gearLever), "La palanca de marchas vuelve a responder.");
    }

    // ── Escenario 3: solo quedan las acciones manuales ────────────────────

    [Test]
    public void Shutdown_StopsTheVehicleInstantly()
    {
        BuildVelocity(Marcha.Tres, DireccionPalanca.Frente);
        float initialSpeed = Horizontal(movement.Rigidbody.linearVelocity).magnitude;
        Assert.Greater(initialSpeed, 0f, "Precondición: el vehículo se mueve.");

        Drain();
        movement.ApplyMovementStep(0.02f);

        Assert.Less(Horizontal(movement.Rigidbody.linearVelocity).magnitude, initialSpeed,
            "Al cortar energía debe frenar progresivamente.");

        for (int i = 0; i < 60; i++)
        {
            movement.ApplyMovementStep(0.02f);
        }

        Assert.AreEqual(0f, Horizontal(movement.Rigidbody.linearVelocity).magnitude, Tolerance,
            "Con energía 0 el vehículo debe detenerse completamente.");
    }

    [Test]
    public void Shutdown_StopsATurnInProgress()
    {
        BuildVelocity(Marcha.Dos, DireccionPalanca.Derecha);
        float initialTurn = Mathf.Abs(movement.Rigidbody.angularVelocity.y);
        Assert.Greater(initialTurn, 0f, "Precondición: el vehículo gira.");

        Drain();
        movement.ApplyMovementStep(0.02f);

        Assert.Less(Mathf.Abs(movement.Rigidbody.angularVelocity.y), initialTurn,
            "Al cortar energía el giro debe desacelerar progresivamente.");

        for (int i = 0; i < 60; i++)
        {
            movement.ApplyMovementStep(0.02f);
        }

        Assert.AreEqual(0f, movement.Rigidbody.angularVelocity.y, Tolerance);
    }

    [Test]
    public void Shutdown_StopsReversa()
    {
        BuildVelocity(Marcha.Reversa, DireccionPalanca.Ninguna);
        float initialReverse = Horizontal(movement.Rigidbody.linearVelocity).magnitude;
        Assert.Greater(initialReverse, 0f, "Precondición: el vehículo retrocede.");

        Drain();
        movement.ApplyMovementStep(0.02f);

        Assert.Less(Horizontal(movement.Rigidbody.linearVelocity).magnitude, initialReverse,
            "Al cortar energía el retroceso debe desacelerar progresivamente.");

        for (int i = 0; i < 60; i++)
        {
            movement.ApplyMovementStep(0.02f);
        }

        Assert.AreEqual(0f, Horizontal(movement.Rigidbody.linearVelocity).magnitude, Tolerance);
    }

    [Test]
    public void Shutdown_PreservesVerticalVelocitySoGravityKeepsActing()
    {
        Drain();
        movement.Rigidbody.linearVelocity = new Vector3(0f, -9f, 0f);
        movement.ApplyMovementStep(0.02f);

        Assert.AreEqual(-9f, movement.Rigidbody.linearVelocity.y, Tolerance,
            "El apagado suprime la propulsión, no la gravedad.");
    }

    [Test]
    public void Shutdown_StopsSensorTicking()
    {
        SensorBase rear = sensors.GetSensor(SensorType.Trasero);
        Assert.IsTrue(rear.NotifyMinigameCompleted());
        sensors.TickSensors(0.5f);
        float elapsed = rear.CurrentScanElapsedTime;
        Assert.Greater(elapsed, 0f, "Precondición: el escaneo avanza con energía.");

        Drain();
        sensors.TickSensors(1f);

        Assert.IsFalse(sensors.SensorsEnabled);
        Assert.AreEqual(0f, rear.CurrentScanElapsedTime, Tolerance, "Sin energía los sensores no avanzan.");
    }

    [Test]
    public void Shutdown_CancelsTheScanInFlightOnEverySensor()
    {
        foreach (SensorType type in Enum.GetValues(typeof(SensorType)))
        {
            Assert.IsTrue(sensors.GetSensor(type).NotifyMinigameCompleted(type == SensorType.Frente ? 100f : 0f));
        }

        Drain();

        foreach (SensorType type in Enum.GetValues(typeof(SensorType)))
        {
            Assert.IsFalse(sensors.GetSensor(type).IsScanActive, $"El escaneo del sensor {type} debe quedar cancelado.");
        }
    }

    [Test]
    public void Shutdown_ClearsThePendingSensorConsumption()
    {
        Assert.IsTrue(sensors.GetSensor(SensorType.Derecho).NotifyMinigameCompleted());
        Assert.AreEqual(1, effects.ActiveConsumptionCount, "Precondición: el escaneo dejó un consumo en curso.");

        Drain();

        Assert.AreEqual(0, effects.ActiveConsumptionCount);
        Assert.IsFalse(effects.GetLastImpact(SensorType.Derecho).IsConsuming,
            "El registro del escaneo no puede quedarse marcado como consumiendo para siempre.");
    }

    [Test]
    public void RestoredEnergy_IsNotEatenByTheCancelledScansConsumption()
    {
        // El sensor derecho consume el 10% del ratio durante 5 s, así que su consumo sobreviviría al
        // apagado y se comería las primeras unidades que devolviera la manivela.
        Assert.IsTrue(sensors.GetSensor(SensorType.Derecho).NotifyMinigameCompleted());

        Drain();
        CrankOneTurn();
        effects.Tick(5f);

        Assert.AreEqual(74f, energy.CurrentEnergy, Tolerance,
            "La energía recién restaurada es íntegra del jugador.");
    }

    [Test]
    public void Shutdown_KeepsAppliedScanIdsSoTheSameScanIsNeverReapplied()
    {
        Assert.IsTrue(sensors.GetSensor(SensorType.Izquierdo).NotifyMinigameCompleted());
        int applied = effects.AppliedScanCount;

        Drain();
        CrankOneTurn();

        Assert.AreEqual(applied, effects.AppliedScanCount,
            "La unicidad por escaneo debe sobrevivir al ciclo de apagado.");
    }

    [Test]
    public void ManualActionsOnly_KeepsTheGearLeverHoverableAndDraggable()
    {
        Drain();

        CabinCameraLook.ResolvePointerTarget(gearGO.GetComponent<Collider>(), true,
            out CabinInteractable gear, out SensorScreen screen);

        Assert.AreSame(gearLever, gear, "La palanca de marchas se resalta con el vehículo apagado.");
        Assert.IsNull(screen);
        Assert.IsTrue(look.BeginDrag(gearLever), "Y se puede agarrar, aunque no propulse.");
    }

    [Test]
    public void ManualActionsOnly_KeepsTheDirectionLeverHoverableAndDraggable()
    {
        Drain();

        CabinCameraLook.ResolvePointerTarget(directionGO.GetComponent<Collider>(), true,
            out CabinInteractable direction, out SensorScreen screen);

        Assert.AreSame(directionLever, direction, "La palanca de dirección se resalta con el vehículo apagado.");
        Assert.IsNull(screen);
        Assert.IsTrue(look.BeginDrag(directionLever), "Y se puede agarrar, aunque no gire.");
    }

    [Test]
    public void Shutdown_RefusesScreenFocusEvenWithoutTheManualFlag()
    {
        Drain();
        look.ManualActionsOnly = false;   // simula una referencia de cámara perdida

        Assert.IsFalse(look.EnterScreenFocus(ScreenOf(SensorType.Trasero)),
            "Una pantalla sin energía no puede enfocarse aunque falte la bandera de acciones manuales.");
    }

    [Test]
    public void Shutdown_UnpoweredScreenIsNeverHoverableEvenWithoutTheManualFlag()
    {
        Drain();
        look.ManualActionsOnly = false;

        CabinCameraLook.ResolvePointerTarget(ScreenOf(SensorType.Trasero).GetComponentInChildren<Collider>(), false,
            out CabinInteractable target, out SensorScreen screen);

        Assert.IsNull(screen, "Una pantalla sin energía no se resalta nunca.");
        Assert.IsNull(target);
    }

    [Test]
    public void ManualActionsOnly_NeverResolvesASensorScreen()
    {
        Drain();
        SensorScreen rear = ScreenOf(SensorType.Trasero);

        CabinCameraLook.ResolvePointerTarget(rear.GetComponentInChildren<Collider>(), true,
            out CabinInteractable target, out SensorScreen screen);

        Assert.IsNull(screen, "Las pantallas están muertas: no se resaltan.");
        Assert.IsNull(target);
    }

    [Test]
    public void Shutdown_RefusesToOpenASensorScreen()
    {
        Drain();

        Assert.IsFalse(look.EnterScreenFocus(ScreenOf(SensorType.Izquierdo)));
        Assert.IsFalse(look.IsAtScreen);
    }

    [Test]
    public void Shutdown_WhileInsideAScreen_SendsThePlayerBackToTheWall()
    {
        SensorScreen rear = ScreenOf(SensorType.Trasero);
        Assert.IsTrue(look.EnterScreenFocus(rear));
        look.AdvanceScreenFocus(rear.FocusTransitionDuration + 0.01f);
        Assert.AreEqual(ScreenFocusPhase.Focused, look.FocusPhase);

        Drain();
        look.AdvanceScreenFocus(1f);

        Assert.AreEqual(ScreenFocusPhase.None, look.FocusPhase,
            "Quedarse con el cursor liberado frente a una pantalla muerta bloquearía la partida.");
        Assert.IsFalse(rear.IsFocused);
        Assert.IsFalse(look.IsCursorReleased);
    }

    [Test]
    public void Shutdown_KeepsADragInProgressOnTheGearLever()
    {
        Assert.IsTrue(look.BeginDrag(gearLever), "Precondición: el jugador está moviendo la palanca.");

        Drain();

        Assert.AreSame(gearLever, look.DraggedInteractable, "El apagado no suelta la palanca.");
    }

    [Test]
    public void Shutdown_LeavesAHeldLeverWhereThePlayerLeftIt()
    {
        gearLever.SetOffset(0.15f);   // entre la muesca 3 (0.08) y la 4 (0.16)
        Assert.IsTrue(look.BeginDrag(gearLever));

        Drain();

        Assert.AreEqual(0.15f, gearLever.CurrentOffset, Tolerance,
            "La palanca se queda donde el jugador la tiene: el apagado no la encaja.");
    }

    [Test]
    public void Shutdown_DoesNotFireALeverChangeWhileThePlayerHoldsTheLever()
    {
        // Sin cancelar el arrastre no hay encaje, así que el apagado no dispara OnLeverChanged y el
        // motor no puede reaparecer por el sonido de la marcha.
        List<string> order = new List<string>();
        gearSnapper.OnLeverChanged += _ => order.Add("lever");
        power.ShutdownChanged += _ => order.Add("shutdown");

        gearLever.SetOffset(0.15f);
        Assert.IsTrue(look.BeginDrag(gearLever));

        Drain();

        CollectionAssert.AreEqual(new[] { "shutdown" }, order);
    }

    [Test]
    public void Shutdown_GearChangeAfterShutdown_DoesNotMoveNorRestartTheEngine()
    {
        if (CabinAudioController.Instance != null)
            Object.DestroyImmediate(CabinAudioController.Instance.gameObject);

        var audioGO = new GameObject("Audio_S4-02_Test");
        AudioClip clip = AudioClip.Create("engine", 4410, 1, 44100, false);
        try
        {
            var audio = audioGO.AddComponent<CabinAudioController>();
            var source = audioGO.AddComponent<AudioSource>();
            typeof(CabinAudioController).GetField("engineSource", NonPublicInstance).SetValue(audio, source);
            typeof(CabinAudioController).GetField("engineLoop", NonPublicInstance).SetValue(audio, clip);
            typeof(CabinAudioController).GetMethod("Awake", NonPublicInstance).Invoke(audio, null);

            Drain();
            InvokeHandleGearChanged(movement, 3);          // índice 3 = Marcha.Dos
            Assert.AreEqual(Marcha.Dos, movement.CurrentMarcha);
            Assert.IsFalse((bool)typeof(CabinAudioController)
                    .GetField("engineRunning", NonPublicInstance).GetValue(audio),
                "el motor no puede arrancar sobre un vehículo con energía 0");

            for (int i = 0; i < 60; i++) movement.ApplyMovementStep(0.02f);
            Assert.AreEqual(0f, Horizontal(movement.Rigidbody.linearVelocity).magnitude, Tolerance,
                "mover la palanca con energía 0 no puede propulsar el vehículo");
        }
        finally
        {
            Object.DestroyImmediate(audioGO);
            Object.DestroyImmediate(clip);
        }
    }

    private static void InvokeHandleGearChanged(VehicleMovementController target, int notchIndex)
    {
        typeof(VehicleMovementController).GetMethod("HandleGearChanged", NonPublicInstance)
            .Invoke(target, new object[] { notchIndex });
    }

    [Test]
    public void Shutdown_LeavesTheCrankUntouched()
    {
        float pendingBefore = handCrank.PendingDegrees;
        int turnsBefore = handCrank.CompletedTurns;

        Drain();

        Assert.AreEqual(pendingBefore, handCrank.PendingDegrees, Tolerance);
        Assert.AreEqual(turnsBefore, handCrank.CompletedTurns);
    }

    // ── Escenario 3 (pantallas): la señal del apagado ─────────────────────

    [Test]
    public void UnpoweredScreen_RefusesHighlightFocusAndMinigame()
    {
        SensorScreen rear = ScreenOf(SensorType.Trasero);
        Drain();

        rear.SetHighlighted(true);
        Assert.IsFalse(rear.IsHighlighted, "Una pantalla muerta no se enciende por apuntarla.");

        rear.BeginFocus();
        Assert.IsFalse(rear.IsFocused);
        Assert.IsFalse(rear.Minigame != null && rear.Minigame.IsActive);
    }

    [Test]
    public void UnpoweredScreen_ShowsTheOffState()
    {
        SensorScreen rear = ScreenOf(SensorType.Trasero);
        rear.BeginFocus(); // sin foco la pantalla está en negro
        Drain();
        rear.RefreshStatus();

        StringAssert.Contains(SensorScreen.OffStateText, rear.StatusText);
    }

    [Test]
    public void PoweredScreen_GoesBackToItsNormalState()
    {
        SensorScreen rear = ScreenOf(SensorType.Trasero);
        rear.BeginFocus(); // sin foco la pantalla está en negro
        Drain();
        rear.RefreshStatus();
        StringAssert.Contains(SensorScreen.OffStateText, rear.StatusText);

        CrankOneTurn();
        rear.RefreshStatus();

        StringAssert.DoesNotContain(SensorScreen.OffStateText, rear.StatusText);
        Assert.IsTrue(rear.IsPowered);
    }

    // ── Escenario 4: el ciclo completo es jugable ─────────────────────────

    [Test]
    public void ThePowerCycleRepeatsWithoutLimit()
    {
        for (int cycle = 0; cycle < 10; cycle++)
        {
            Drain();
            Assert.IsTrue(power.IsShutdown, $"Ciclo {cycle}: el vehículo debe apagarse.");
            Assert.IsFalse(movement.PropulsionEnabled);

            CrankOneTurn();
            Assert.IsFalse(power.IsShutdown, $"Ciclo {cycle}: el vehículo debe volver a responder.");
            Assert.IsTrue(movement.PropulsionEnabled);
            Assert.IsTrue(sensors.SensorsEnabled);
            Assert.AreEqual(74f, energy.CurrentEnergy, Tolerance);
        }
    }

    [Test]
    public void RepeatedCycles_DoNotLeakActiveConsumptions()
    {
        for (int cycle = 0; cycle < 5; cycle++)
        {
            CrankOneTurn();
            Assert.IsTrue(sensors.GetSensor(SensorType.Trasero).NotifyMinigameCompleted());
            Drain();
            Assert.AreEqual(0, effects.ActiveConsumptionCount, $"Ciclo {cycle}: ningún consumo sobrevive al apagado.");
        }
    }

    [Test]
    public void Evaluate_IsIdempotentWhileTheStateDoesNotChange()
    {
        int edges = 0;
        power.ShutdownChanged += _ => edges++;

        Drain();
        for (int i = 0; i < 5; i++)
        {
            power.Evaluate();
        }

        Assert.AreEqual(1, edges, "Los efectos de flanco ocurren una vez por transición, no por frame.");
    }

    [Test]
    public void ApplyState_DoesNotThrowWithoutAnyDependency()
    {
        GameObject bareGO = new GameObject("BarePower");
        try
        {
            VehiclePowerController bare = bareGO.AddComponent<VehiclePowerController>();
            Assert.DoesNotThrow(() => bare.ApplyState(true));
            Assert.DoesNotThrow(() => bare.ApplyState(false));
            Assert.DoesNotThrow(() => bare.Evaluate());
        }
        finally
        {
            Object.DestroyImmediate(bareGO);
        }
    }

    // ── Regla: un vehículo destruido no resucita ──────────────────────────

    [Test]
    public void ADestroyedVehicleIsNotRevivedWhenEnergyComesBack()
    {
        Drain();
        guard.Destroy(VehicleDestructionCause.Aplastamiento);
        Assert.IsTrue(guard.IsDestroyed);

        CrankOneTurn();

        Assert.IsFalse(power.CanOperate);
        Assert.IsFalse(movement.PropulsionEnabled, "La destrucción es definitiva: la energía no la revierte.");
        Assert.IsFalse(sensors.SensorsEnabled);
    }

    [Test]
    public void ShuttingDownAnAlreadyDestroyedVehicleDoesNotThrow()
    {
        guard.Destroy(VehicleDestructionCause.Aplastamiento);
        Assert.DoesNotThrow(() => Drain());
    }
}
