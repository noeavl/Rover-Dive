using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// S4-01: la manivela giratoria del panel trasero restaura energía al recorrer su trayecto en sentido
/// antihorario (74 unidades por vuelta completa, GDD 16.8.1), con tope en el máximo del tanque y
/// sonido eléctrico mientras dura la restauración.
/// </summary>
public class HandCrankTests
{
    private GameObject crankObject;
    private GameObject wheelObject;
    private GameObject energyObject;
    private GameObject cameraObject;
    private Camera cam;
    private RenderTexture renderTexture;
    private CabinInteractable interactable;
    private HandCrankController crank;
    private VehicleEnergyController energy;
    private VehicleEnergySettings settings;
    private string tempConfigDir;

    [SetUp]
    public void SetUp()
    {
        // Tanque de energía real, con los valores del GDD (1000 unidades de capacidad).
        energyObject = new GameObject("EnergyController_Test");
        energy = energyObject.AddComponent<VehicleEnergyController>();
        settings = ScriptableObject.CreateInstance<VehicleEnergySettings>();
        energy.Settings = settings;
        energy.Initialize();

        // Manivela: el interactuable va en la raíz y la rueda es el pivote que gira.
        crankObject = new GameObject("Crank_Test");
        wheelObject = new GameObject("Wheel");
        wheelObject.transform.SetParent(crankObject.transform, false);
        crankObject.AddComponent<BoxCollider>();
        interactable = crankObject.AddComponent<CabinInteractable>();
        interactable.ConfigureCrankDrag(wheelObject.transform, 0.26f);

        crank = crankObject.AddComponent<HandCrankController>();
        crank.Energy = energy;
        crank.Config = new VehicleStorageConfig { energyPerTurn = 74f };
        crank.ConfigureCrank(interactable, null);

        // Cámara de la cabina mirando la rueda de frente, igual que CabinInteractableDragTests.
        cameraObject = new GameObject("Camera_Test");
        cam = cameraObject.AddComponent<Camera>();
        renderTexture = new RenderTexture(1920, 1080, 24);
        cam.targetTexture = renderTexture;
        cameraObject.transform.position = Vector3.zero;
        cameraObject.transform.rotation = Quaternion.identity;

        tempConfigDir = Path.Combine(Path.GetTempPath(), "RoverDive_S4_01_" + Path.GetRandomFileName());
        Directory.CreateDirectory(tempConfigDir);
    }

    [TearDown]
    public void TearDown()
    {
        if (cam != null) cam.targetTexture = null;
        if (renderTexture != null) Object.DestroyImmediate(renderTexture);
        if (cameraObject != null) Object.DestroyImmediate(cameraObject);
        if (crankObject != null) Object.DestroyImmediate(crankObject);
        if (energyObject != null) Object.DestroyImmediate(energyObject);
        if (settings != null) Object.DestroyImmediate(settings);
        if (Directory.Exists(tempConfigDir)) Directory.Delete(tempConfigDir, true);
    }

    // ── Escenario 1: recuperación por vuelta completa ──────────────────────────

    [Test]
    public void CounterClockwiseFullTurn_Restores74Units()
    {
        energy.ConsumeExternal(200f);

        float restored = crank.RegisterRotation(360f);

        Assert.AreEqual(74f, restored, 1e-3f, "Una vuelta completa antihoraria debe restaurar 74 unidades.");
        Assert.AreEqual(874f, energy.CurrentEnergy, 1e-3f, "La energía del tanque debe subir 74 unidades.");
        Assert.AreEqual(1, crank.CompletedTurns, "Debe contarse exactamente una vuelta completa.");
    }

    [Test]
    public void SeveralFullTurns_RestoreOncePerTurn()
    {
        energy.ConsumeExternal(500f);

        crank.RegisterRotation(1080f);

        Assert.AreEqual(3, crank.CompletedTurns, "Tres vueltas seguidas deben contarse como tres trayectos.");
        Assert.AreEqual(722f, energy.CurrentEnergy, 1e-3f, "Tres vueltas deben restaurar 3 × 74 unidades.");
    }

    // ── Escenario 2: vuelta incompleta sin crédito ─────────────────────────────

    [Test]
    public void PartialTurn_RestoresNothing()
    {
        energy.ConsumeExternal(200f);

        float restored = crank.RegisterRotation(300f);

        Assert.AreEqual(0f, restored, 1e-4f, "Media vuelta no debe acreditar energía.");
        Assert.AreEqual(800f, energy.CurrentEnergy, 1e-3f, "La energía no cambia hasta completar el trayecto.");
        Assert.AreEqual(0, crank.CompletedTurns, "Una vuelta incompleta no cuenta.");
    }

    [Test]
    public void PartialTurn_KeepsProgressForTheNextDrag()
    {
        energy.ConsumeExternal(200f);

        crank.RegisterRotation(300f);   // El jugador suelta el botón a mitad del trayecto.
        Assert.AreEqual(300f, crank.PendingDegrees, 1e-3f, "Soltar el botón no debe perder lo avanzado.");

        float restored = crank.RegisterRotation(60f); // Vuelve a sujetar y completa el recorrido.

        Assert.AreEqual(74f, restored, 1e-3f, "Al cerrar el trayecto debe acreditarse la vuelta.");
        Assert.AreEqual(874f, energy.CurrentEnergy, 1e-3f, "La energía sube 74 al completar la vuelta.");
    }

    // ── Escenario 3: el sentido horario no restaura ────────────────────────────

    [Test]
    public void ClockwiseTurn_DoesNotRestoreEnergy()
    {
        energy.ConsumeExternal(200f);

        float restored = crank.RegisterRotation(-720f);

        Assert.AreEqual(0f, restored, 1e-4f, "El sentido horario no restaura energía.");
        Assert.AreEqual(800f, energy.CurrentEnergy, 1e-3f, "El sentido horario tampoco penaliza energía.");
        Assert.AreEqual(0, crank.CompletedTurns, "Girar en horario no cuenta vueltas.");
    }

    [Test]
    public void ClockwiseTurn_NeverPushesProgressBelowZero()
    {
        energy.ConsumeExternal(200f);

        crank.RegisterRotation(90f);
        crank.RegisterRotation(-500f);

        Assert.AreEqual(0f, crank.PendingDegrees, 1e-4f, "El progreso no debe bajar de cero.");

        float restored = crank.RegisterRotation(360f);
        Assert.AreEqual(74f, restored, 1e-3f, "Tras volver a cero, una vuelta entera sigue acreditando 74.");
    }

    // ── Escenario 4: sonido eléctrico durante la restauración ──────────────────

    [Test]
    public void ElectricSound_PlaysWhileTurningWithRoomInTheTank()
    {
        energy.ConsumeExternal(200f);

        crank.RegisterRotation(45f);

        Assert.IsTrue(crank.ShouldPlaySound, "Mientras se gira con el tanque sin llenar debe sonar el zumbido.");
    }

    [Test]
    public void ElectricSound_StopsWhenTheTankFillsUpEvenIfThePlayerKeepsTurning()
    {
        energy.ConsumeExternal(10f); // Faltan 10 unidades para el máximo.

        crank.RegisterRotation(360f); // Llena el tanque: solo entran 10 de las 74.
        Assert.IsTrue(energy.IsFull, "El tanque debe quedar lleno tras la vuelta.");
        Assert.IsFalse(crank.ShouldPlaySound, "Con el tanque lleno el sonido cesa aunque se siga girando.");

        crank.RegisterRotation(360f);
        Assert.IsFalse(crank.ShouldPlaySound, "Seguir girando con el tanque lleno no vuelve a arrancar el sonido.");
    }

    [Test]
    public void ElectricSound_DoesNotPlayWhenTheCrankIsStill()
    {
        energy.ConsumeExternal(200f);

        Assert.IsFalse(crank.ShouldPlaySound, "Sin giro no debe sonar nada.");
    }

    // ── Escenario 5: tope en el máximo ─────────────────────────────────────────

    [Test]
    public void TurningWithAFullTank_DoesNothing()
    {
        Assert.AreEqual(1000f, energy.CurrentEnergy, 1e-3f);

        float restored = crank.RegisterRotation(1440f);

        Assert.AreEqual(0f, restored, 1e-4f, "Con el tanque lleno la manivela no aporta energía.");
        Assert.AreEqual(1000f, energy.CurrentEnergy, 1e-3f, "La energía nunca pasa del máximo.");
    }

    [Test]
    public void RestorationStopsExactlyAtMaxEnergy()
    {
        energy.ConsumeExternal(30f); // 970: la vuelta aportaría 74, pero solo caben 30.

        float restored = crank.RegisterRotation(360f);

        Assert.AreEqual(30f, restored, 1e-3f, "Solo debe restaurarse lo que cabe en el tanque.");
        Assert.AreEqual(1000f, energy.CurrentEnergy, 1e-3f, "La energía se topa en el máximo de 1000.");
    }

    // ── Escenario 6: operable con el mouse, la manivela gira y no se desplaza ──

    [Test]
    public void CrankIsConfiguredAsARotatingControl()
    {
        Assert.IsTrue(interactable.UsesCrankDrag, "La manivela se opera girando, no desplazándose.");
        Assert.AreSame(wheelObject.transform, interactable.CrankPivot, "El pivote que gira debe ser la rueda.");
    }

    [Test]
    public void Drag_RotatesTheWheelWithoutMovingTheCrank()
    {
        Vector3 positionBefore = crankObject.transform.localPosition;

        // Con el asidero arriba, llevar el ratón a la izquierda gira la rueda en antihorario.
        interactable.Drag(new Vector2(-120f, 0f), cam);

        Assert.AreEqual(positionBefore, crankObject.transform.localPosition, "La manivela gira, no se desplaza.");
        Assert.Greater(Mathf.Abs(wheelObject.transform.localEulerAngles.z), 0.01f, "La rueda debe haber girado.");
        Assert.Greater(crank.PendingDegrees, 0f, "El recorrido antihorario debe sumar progreso.");
    }

    [Test]
    public void Drag_TowardsTheOppositeSide_TurnsClockwiseAndAddsNoProgress()
    {
        interactable.Drag(new Vector2(120f, 0f), cam);

        Assert.AreEqual(0f, crank.PendingDegrees, 1e-4f, "El sentido horario no acumula progreso.");
        Assert.AreEqual(1000f, energy.CurrentEnergy, 1e-3f, "El sentido horario no toca la energía.");
    }

    // ── Geometría del giro: CalculateCrankDegrees ──────────────────────────────

    [Test]
    public void CalculateCrankDegrees_MouseLeftAtTheTop_IsCounterClockwise()
    {
        float degrees = CabinInteractable.CalculateCrankDegrees(
            new Vector2(-100f, 0f), cam, wheelObject.transform, Vector2.up, 0.26f, 0.002f);

        Assert.Greater(degrees, 0f, "Arriba del aro, mover el ratón a la izquierda gira en antihorario.");
    }

    [Test]
    public void CalculateCrankDegrees_MouseRightAtTheTop_IsClockwise()
    {
        float degrees = CabinInteractable.CalculateCrankDegrees(
            new Vector2(100f, 0f), cam, wheelObject.transform, Vector2.up, 0.26f, 0.002f);

        Assert.Less(degrees, 0f, "Arriba del aro, mover el ratón a la derecha gira en horario.");
    }

    [Test]
    public void CalculateCrankDegrees_RadialMovement_DoesNotTurnTheWheel()
    {
        // Con el asidero arriba, empujar el ratón hacia arriba es un movimiento puramente radial.
        float degrees = CabinInteractable.CalculateCrankDegrees(
            new Vector2(0f, 100f), cam, wheelObject.transform, Vector2.up, 0.26f, 0.002f);

        Assert.AreEqual(0f, degrees, 1e-3f, "Tirar en línea recta hacia afuera no hace girar la manivela.");
    }

    [Test]
    public void CalculateCrankDegrees_HasNoMinimumSpeed()
    {
        float degrees = CabinInteractable.CalculateCrankDegrees(
            new Vector2(-1f, 0f), cam, wheelObject.transform, Vector2.up, 0.26f, 0.002f);

        Assert.Greater(degrees, 0f, "No hay velocidad mínima: un movimiento diminuto también gira la rueda.");
    }

    [Test]
    public void CalculateCrankDegrees_HasNoMaximumSpeed()
    {
        float slow = CabinInteractable.CalculateCrankDegrees(
            new Vector2(-30f, 0f), cam, wheelObject.transform, Vector2.up, 0.26f, 0.002f);
        float fast = CabinInteractable.CalculateCrankDegrees(
            new Vector2(-4000f, 0f), cam, wheelObject.transform, Vector2.up, 0.26f, 0.002f);

        Assert.Greater(fast, slow, "No hay velocidad máxima: un movimiento muy rápido gira más, sin tope.");
    }

    [Test]
    public void CalculateCrankDegrees_WithoutCameraOrWheel_ReturnsZero()
    {
        Assert.AreEqual(0f, CabinInteractable.CalculateCrankDegrees(
            new Vector2(-100f, 0f), null, wheelObject.transform, Vector2.up, 0.26f, 0.002f), 1e-5f);
        Assert.AreEqual(0f, CabinInteractable.CalculateCrankDegrees(
            new Vector2(-100f, 0f), cam, null, Vector2.up, 0.26f, 0.002f), 1e-5f);
    }

    // ── Libertad de velocidad: solo cuenta cumplir el trayecto (regla 5) ───────

    [Test]
    public void TheTurnCountsTheSameWhateverTheGranularityOfTheMovement()
    {
        energy.ConsumeExternal(300f);

        // Trayecto lento: 360 pasos de un grado.
        for (int i = 0; i < 360; i++)
            crank.RegisterRotation(1f);

        Assert.AreEqual(1, crank.CompletedTurns, "Un trayecto lento acredita una vuelta.");
        Assert.AreEqual(74f, crank.TotalRestored, 1e-2f, "La energía restaurada no depende de la velocidad.");

        // Trayecto rápido: cuatro tirones de 90 grados.
        for (int i = 0; i < 4; i++)
            crank.RegisterRotation(90f);

        Assert.AreEqual(2, crank.CompletedTurns, "Un trayecto rápido acredita exactamente lo mismo.");
        Assert.AreEqual(148f, crank.TotalRestored, 1e-2f, "Dos vueltas restauran 2 × 74 unidades.");
    }

    // ── Escenario 7: parametría ajustable sin recompilar ──────────────────────

    [Test]
    public void EnergyPerTurn_ComesFromTheExternalConfigFile()
    {
        File.WriteAllText(
            VehicleStorageConfigLoader.GetConfigJsonPath(tempConfigDir),
            "{\"energyPerTurn\": 150.0}");

        VehicleStorageConfig loaded = VehicleStorageConfigLoader.LoadConfig(tempConfigDir);
        Assert.AreEqual(150f, loaded.energyPerTurn, 1e-4f, "El valor debe leerse del JSON externo.");

        crank.Config = loaded;
        energy.ConsumeExternal(300f);
        float restored = crank.RegisterRotation(360f);

        Assert.AreEqual(150f, restored, 1e-3f, "La manivela debe usar el valor calibrado sin recompilar.");
    }

    [Test]
    public void StorageConfig_FallsBackToTheGddValueWhenTheFileIsMissing()
    {
        VehicleStorageConfig config = VehicleStorageConfigLoader.LoadConfig(
            Path.Combine(tempConfigDir, "no-existe"));

        Assert.AreEqual(74f, config.energyPerTurn, 1e-4f, "Sin archivo debe usarse el valor del GDD (74).");
    }

    [Test]
    public void StorageConfig_FallsBackToTheGddValueWhenTheFileIsCorrupt()
    {
        File.WriteAllText(VehicleStorageConfigLoader.GetConfigJsonPath(tempConfigDir), "{ esto no es json ");

        VehicleStorageConfig config = VehicleStorageConfigLoader.LoadConfig(tempConfigDir);

        Assert.AreEqual(74f, config.energyPerTurn, 1e-4f, "Con JSON corrupto debe usarse el valor del GDD.");
    }

    [Test]
    public void ShippedConfigFileHoldsTheGddValue()
    {
        string shipped = Path.Combine(Application.streamingAssetsPath, "Config/Vehicle/VehiculoAlmacenamiento.json");

        Assert.IsTrue(File.Exists(shipped), "El proyecto debe traer el archivo de calibración del almacenamiento.");
        Assert.AreEqual(74f, VehicleStorageConfigLoader.LoadConfig().energyPerTurn, 1e-4f,
            "El archivo entregado debe calibrar la manivela en 74 unidades por vuelta.");
    }

    // ── Regla 7: la manivela solo suma energía ────────────────────────────────

    [Test]
    public void TheCrankDoesNotAlterGearConsumption()
    {
        energy.ConsumeExternal(500f);
        crank.RegisterRotation(360f);

        energy.ConsumeStep(Marcha.Uno, DireccionPalanca.Frente, 1f);

        // 500 + 74 - 4.8 (40 % de 12 u/s durante 1 s), igual que sin manivela.
        Assert.AreEqual(569.2f, energy.CurrentEnergy, 1e-3f, "La manivela no cambia la tasa de consumo.");
    }
}
