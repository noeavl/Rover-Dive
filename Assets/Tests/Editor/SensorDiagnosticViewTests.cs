// Assets/Tests/Editor/SensorDiagnosticViewTests.cs
using NUnit.Framework;
using UnityEngine;

public class SensorDiagnosticViewTests
{
    private GameObject go;
    private VehicleSensorController controller;
    private SensorDiagnosticView view;

    [SetUp]
    public void SetUp()
    {
        go = new GameObject("DiagView_Test");
        controller = go.AddComponent<VehicleSensorController>();
        controller.Initialize();
        view = go.AddComponent<SensorDiagnosticView>();
        view.SensorController = controller;
    }

    [TearDown]
    public void TearDown()
    {
        if (go != null) Object.DestroyImmediate(go);
    }

    // Escenario 8: Verificación visible sin integración real
    [Test]
    public void GenerateDiagnosticText_ContainsSensorIdentityAndStage()
    {
        string text = view.GenerateDiagnosticText(SensorType.Izquierdo);
        StringAssert.Contains("Sensor: Izquierdo", text);
        StringAssert.Contains("Etapa: Inactive", text);
        StringAssert.Contains("Parámetros cargados", text);
    }

    [Test]
    public void GenerateDiagnosticText_AfterScanStarted_DisplaysRegisteredEffectsNotice()
    {
        var left = controller.GetSensor(SensorType.Izquierdo);
        left.NotifyMinigameCompleted();

        string text = view.GenerateDiagnosticText(SensorType.Izquierdo);
        StringAssert.Contains("Escaneo ID: 1", text);
        StringAssert.Contains("Consumo registrado: 100% (Ratio actual) por 1s", text);
        StringAssert.Contains("Atracción registrada: +2%", text);
        StringAssert.Contains("Reacción registrada: +4%", text);
        StringAssert.Contains("Área registrada: +80% por 8s", text);
        StringAssert.Contains("AVISO: Sin gestor de efectos conectado. Los efectos solo se registran; ningún valor se ha aplicado al juego.", text);
    }

    [Test]
    public void GenerateDiagnosticText_ZeroEffects_ClearlyIdentifiedAsSinModificacion()
    {
        var front = (FrontSensor)controller.GetSensor(SensorType.Frente);
        front.NotifyMinigameCompleted(100f);

        string text = view.GenerateDiagnosticText(SensorType.Frente);
        StringAssert.Contains("Reacción registrada: 0% (Sin modificación)", text);
        StringAssert.Contains("Área registrada: 0% (Sin modificación)", text);
    }

    // ── S3-02 Escenario 5: verificación en pantalla del impacto aplicado ──

    private FakeEnergySource ConnectEffectsManager()
    {
        var energy = new FakeEnergySource();
        var manager = go.AddComponent<SensorEffectsManager>();
        manager.LogImpacts = false;
        manager.Bind(controller, energy, new FakeAttention(), new FakeReaction { PointsToApply = 4 });
        view.EffectsManager = manager;
        return energy;
    }

    [Test]
    public void GenerateDiagnosticText_WithEffectsManager_ShowsEnergyAttentionReactionAndAreaApplied()
    {
        ConnectEffectsManager();
        controller.GetSensor(SensorType.Izquierdo).NotifyMinigameCompleted();
        view.EffectsManager.Tick(1f);

        string text = view.GenerateDiagnosticText(SensorType.Izquierdo);
        StringAssert.Contains("Impacto aplicado al juego (S3-02):", text);
        StringAssert.Contains("Escaneo aplicado ID: 1", text);
        StringAssert.Contains("Energía consumida: 3 / 3 u (100% de 3 u/s por 1s)", text);
        StringAssert.Contains("Atención sumada: +2 puntos", text);
        StringAssert.Contains("Reacción sumada: +4 puntos", text);
        StringAssert.Contains("Área sumada: +80% por 8s", text);
        StringAssert.Contains("Energía del vehículo: 997 u", text);
        StringAssert.DoesNotContain(SensorDiagnosticView.NoEffectsManagerNotice, text);
    }

    [Test]
    public void GenerateDiagnosticText_WhileConsuming_ShowsProgress()
    {
        ConnectEffectsManager();
        controller.GetSensor(SensorType.Derecho).NotifyMinigameCompleted();
        view.EffectsManager.Tick(1f);

        string text = view.GenerateDiagnosticText(SensorType.Derecho);
        StringAssert.Contains("Energía consumida: 0.3 / 1.5 u (10% de 3 u/s por 5s) — consumiendo", text);
    }

    [Test]
    public void GenerateDiagnosticText_FrontZeroEffects_ShownAsSinModificacionWhenApplied()
    {
        ConnectEffectsManager();
        ((FrontSensor)controller.GetSensor(SensorType.Frente)).NotifyMinigameCompleted(100f);

        string text = view.GenerateDiagnosticText(SensorType.Frente);
        StringAssert.Contains("Atención sumada: +2 puntos", text);
        StringAssert.Contains("Reacción sumada: 0 puntos (Sin modificación)", text);
        StringAssert.Contains("Área sumada: 0% (Sin modificación)", text);
    }

    [Test]
    public void GenerateDiagnosticText_SensorWithoutAppliedScan_SaysSo()
    {
        ConnectEffectsManager();

        string text = view.GenerateDiagnosticText(SensorType.Trasero);
        StringAssert.Contains("Sin efectos aplicados todavía para este sensor.", text);
        StringAssert.Contains("Escaneos aplicados: 0", text);
    }
}
