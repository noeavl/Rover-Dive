// Assets/Tests/Editor/SensorBaseTests.cs
using NUnit.Framework;
using UnityEngine;

// Test sensor dummy that derives from SensorBase
public class TestSensor : SensorBase
{
    private SensorType type = SensorType.Izquierdo;
    public void SetType(SensorType t) => type = t;
    public override SensorType Type => type;
}

public class SensorBaseTests
{
    private GameObject go;
    private TestSensor sensor;

    [SetUp]
    public void SetUp()
    {
        go = new GameObject("SensorBase_Test");
        sensor = go.AddComponent<TestSensor>();
        sensor.Initialize(SensorConfig.CreateDefault(SensorType.Izquierdo));
    }

    [TearDown]
    public void TearDown()
    {
        if (go != null) Object.DestroyImmediate(go);
    }

    // Escenario 1: Secuencia común y bloqueo sin minijuego
    [Test]
    public void InitialState_IsInactive_NoScanActive_NoEffectsRegistered()
    {
        Assert.AreEqual(SensorStage.Inactive, sensor.CurrentStage);
        Assert.IsFalse(sensor.IsScanActive);
        Assert.IsFalse(sensor.IsMinigameCompleted);
        Assert.IsNull(sensor.CurrentRegisteredEffects);
    }

    [Test]
    public void TriggerInformationUpdate_WithoutMinigame_DoesNotStartScanOrRegisterEffects()
    {
        sensor.TriggerInformationUpdate();
        Assert.IsFalse(sensor.IsScanActive);
        Assert.IsNull(sensor.CurrentRegisteredEffects);
    }

    [Test]
    public void NotifyMinigameCompleted_StartsScan_FollowsOrder_RegistersEffectsOnce()
    {
        bool started = sensor.NotifyMinigameCompleted();
        Assert.IsTrue(started);
        Assert.IsTrue(sensor.IsScanActive);
        Assert.AreEqual(SensorStage.ExteriorInformation, sensor.CurrentStage);
        Assert.AreEqual(1, sensor.CurrentScanId);

        var effects = sensor.CurrentRegisteredEffects;
        Assert.IsNotNull(effects);
        Assert.IsTrue(effects.consumptionRegistered);
        Assert.IsTrue(effects.attractionRegistered);
        Assert.IsTrue(effects.reactionRegistered);
        Assert.IsTrue(effects.attractionAreaRegistered);
        Assert.AreEqual(100f, effects.energyConsumptionPercentage);
        Assert.AreEqual(1f, effects.energyConsumptionDuration);
        Assert.AreEqual(2f, effects.attractionIncreasePercentage);
        Assert.AreEqual(4f, effects.reactionIncreasePercentage);
        Assert.AreEqual(80f, effects.attractionAreaModifierPercentage);
        Assert.AreEqual(8f, effects.attractionAreaDuration);
    }

    // Escenario 4: Efectos no duplicados tras múltiples actualizaciones
    [Test]
    public void MultipleInformationUpdates_DoNotDuplicateRegisteredEffects()
    {
        sensor.NotifyMinigameCompleted();
        var effectsInitial = sensor.CurrentRegisteredEffects;

        // Perform 3 updates (como en Izquierdo)
        sensor.TriggerInformationUpdate();
        sensor.TriggerInformationUpdate();
        sensor.TriggerInformationUpdate();

        Assert.AreEqual(3, sensor.UpdateCountInCurrentScan);
        Assert.AreSame(effectsInitial, sensor.CurrentRegisteredEffects);
        Assert.AreEqual(100f, sensor.CurrentRegisteredEffects.energyConsumptionPercentage);
        Assert.AreEqual(2f, sensor.CurrentRegisteredEffects.attractionIncreasePercentage);
    }

    // Review Focus 1: Confirmación de minijuego repetida mientras está activo
    [Test]
    public void NotifyMinigameCompleted_WhileScanActive_IgnoredWithoutDuplication()
    {
        sensor.NotifyMinigameCompleted();
        int initialScanId = sensor.CurrentScanId;

        bool secondCall = sensor.NotifyMinigameCompleted();
        Assert.IsFalse(secondCall);
        Assert.AreEqual(initialScanId, sensor.CurrentScanId);
    }

    // Escenario 5: Duraciones independientes conservadas por separado
    [Test]
    public void Durations_AreKeptIndependently()
    {
        sensor.NotifyMinigameCompleted();
        Assert.AreEqual(4f, sensor.TotalScanDuration); // Duración exterior
        Assert.AreEqual(1f, sensor.CurrentRegisteredEffects.energyConsumptionDuration); // Consumo
        Assert.AreEqual(8f, sensor.CurrentRegisteredEffects.attractionAreaDuration); // Área
    }

    // Escenario 6: Finalización por tiempo y nuevo uso
    [Test]
    public void Tick_CompletesScanWhenDurationElapsed_RequiresNewMinigame()
    {
        sensor.NotifyMinigameCompleted();
        sensor.Tick(4.1f); // Excede 4s de scanDuration

        Assert.IsFalse(sensor.IsScanActive);
        Assert.IsFalse(sensor.IsMinigameCompleted);
        Assert.AreEqual(SensorStage.Inactive, sensor.CurrentStage);

        // Nuevo uso
        bool newStart = sensor.NotifyMinigameCompleted();
        Assert.IsTrue(newStart);
        Assert.AreEqual(2, sensor.CurrentScanId);
        Assert.AreEqual(0f, sensor.CurrentScanElapsedTime);
    }

    // Escenario 7: Cancelación y reinicio
    [Test]
    public void CancelScan_StopsActiveScan_AllowsCleanRestart()
    {
        sensor.NotifyMinigameCompleted();
        sensor.CancelScan();

        Assert.IsFalse(sensor.IsScanActive);
        Assert.IsFalse(sensor.IsMinigameCompleted);
        Assert.AreEqual(SensorStage.Inactive, sensor.CurrentStage);

        // Intento de actualizar tras cancelación no hace nada
        sensor.TriggerInformationUpdate();
        Assert.AreEqual(0, sensor.UpdateCountInCurrentScan);

        // Puede iniciar un nuevo escaneo limpio
        bool restarted = sensor.NotifyMinigameCompleted();
        Assert.IsTrue(restarted);
        Assert.AreEqual(2, sensor.CurrentScanId);
    }

    // Review Focus 4: Cancelación en sensor inactivo es segura
    [Test]
    public void CancelScan_WhenInactive_IsSafeNoOp()
    {
        Assert.DoesNotThrow(() => sensor.CancelScan());
        Assert.AreEqual(SensorStage.Inactive, sensor.CurrentStage);
    }

    // Review Focus 5: Efectos con valor cero se marcan como Sin Modificación
    [Test]
    public void StartScan_ZeroPercentageEffects_MarkedAsNoModification()
    {
        var frontConfig = SensorConfig.CreateDefault(SensorType.Frente);
        sensor.Initialize(frontConfig);
        sensor.NotifyMinigameCompleted(100f);

        var effects = sensor.CurrentRegisteredEffects;
        Assert.IsNotNull(effects);
        Assert.IsFalse(effects.HasReactionModification);
        Assert.IsFalse(effects.HasAreaModification);
        Assert.IsTrue(effects.HasAttractionModification);
        Assert.IsTrue(effects.HasConsumptionModification);
    }
}
