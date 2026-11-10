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
        StringAssert.Contains("AVISO: Efectos registrados para S3-02. Ningún valor ha sido descontado ni aplicado al juego real.", text);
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
}
