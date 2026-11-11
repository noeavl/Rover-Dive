using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Resultado de una comprobación individual de la verificación S3-01.
/// </summary>
public sealed class SensorVerificationCheck
{
    public SensorVerificationCheck(string name, bool passed, string details)
    {
        Name = name;
        Passed = passed;
        Details = details;
    }

    /// <summary>Nombre legible de la comprobación.</summary>
    public string Name { get; }

    /// <summary>True si la comprobación pasó.</summary>
    public bool Passed { get; }

    /// <summary>Detalle del fallo, o "OK" cuando pasó.</summary>
    public string Details { get; }

    public override string ToString()
    {
        return (Passed ? "[OK] " : "[FALLO] ") + Name + (Passed ? string.Empty : ": " + Details);
    }
}

/// <summary>
/// Verificación de aceptación de S3-01 ejecutable sin Play Mode y sin NUnit.
/// Recorre los escenarios del plan (configuración, puerta de minijuego, unicidad de
/// efectos, duraciones independientes, expiración, cancelación, sensores concretos y
/// vista de diagnóstico) usando objetos temporales aislados, y devuelve un informe
/// estructurado que el menú del Editor, la ventana de diagnóstico y los tests comparten.
/// </summary>
public static class SensorVerification
{
    private const string EffectsNotice = SensorDiagnosticView.NoEffectsManagerNotice;

    /// <summary>
    /// Ejecuta todas las comprobaciones y retorna sus resultados en orden.
    /// No lanza: cada comprobación falla de forma aislada y se reporta con su detalle.
    /// </summary>
    public static IReadOnlyList<SensorVerificationCheck> RunAll()
    {
        var checks = new List<SensorVerificationCheck>();
        var createdObjects = new List<GameObject>();
        string tempDir = Path.Combine(
            Application.temporaryCachePath,
            "S3-01-Verification-" + Guid.NewGuid().ToString("N"));

        try
        {
            Directory.CreateDirectory(tempDir);

            Run(checks, "Valores por defecto del GDD", CheckDefaults);
            Run(checks, "Carga de los 4 JSON externos", CheckJsonLoads);
            Run(checks, "Edición externa de JSON sin recompilar", () => CheckExternalEdit(tempDir));
            Run(checks, "Bloqueo sin minijuego completado", () => CheckMinigameGate(createdObjects));
            Run(checks, "Secuencia y registro único de efectos", () => CheckScanSequence(createdObjects));
            Run(checks, "Confirmación duplicada ignorada", () => CheckDuplicateConfirmation(createdObjects));
            Run(checks, "Duraciones independientes", () => CheckIndependentDurations(createdObjects));
            Run(checks, "Expiración por tiempo y nuevo uso", () => CheckExpiration(createdObjects));
            Run(checks, "Cancelación y reinicio limpio", () => CheckCancellation(createdObjects));
            Run(checks, "Frente: duración por trazado y efectos cero", () => CheckFrontDurationAndZero(createdObjects));
            Run(checks, "Frente: cancelación inmediata y reinicio", () => CheckFrontImmediateReset(createdObjects));
            Run(checks, "Trasero: 40 fps sin duplicar efectos", () => CheckRear40Fps(createdObjects));
            Run(checks, "Vista de diagnóstico textual", () => CheckDiagnosticView(createdObjects, tempDir));
        }
        finally
        {
            foreach (var createdObject in createdObjects)
            {
                DestroyTemporary(createdObject);
            }

            try
            {
                if (Directory.Exists(tempDir))
                {
                    Directory.Delete(tempDir, true);
                }
            }
            catch (Exception)
            {
                // La limpieza del directorio temporal no debe invalidar la verificación.
            }
        }

        return checks;
    }

    /// <summary>Resumen de una línea, por ejemplo "Verificación S3-01: 13/13 comprobaciones OK".</summary>
    public static string BuildSummary(IReadOnlyList<SensorVerificationCheck> checks)
    {
        int passed = 0;
        for (int i = 0; i < checks.Count; i++)
        {
            if (checks[i].Passed)
            {
                passed++;
            }
        }

        return "Verificación S3-01: " + passed + "/" + checks.Count + " comprobaciones OK";
    }

    /// <summary>Informe Markdown apto para guardar en disco o mostrar en la consola.</summary>
    public static string BuildReport(IReadOnlyList<SensorVerificationCheck> checks)
    {
        var builder = new StringBuilder();
        builder.AppendLine("# Verificación S3-01 — Sensores del vehículo");
        builder.AppendLine();
        builder.AppendLine("- Fecha: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        builder.AppendLine("- Resumen: " + BuildSummary(checks));
        builder.AppendLine();
        builder.AppendLine("| # | Comprobación | Resultado | Detalle |");
        builder.AppendLine("|---|---|---|---|");

        for (int i = 0; i < checks.Count; i++)
        {
            var check = checks[i];
            builder.AppendLine(
                "| " + (i + 1) + " | " + check.Name + " | " + (check.Passed ? "OK" : "FALLO") + " | " +
                check.Details.Replace("|", "\\|") + " |");
        }

        builder.AppendLine();
        builder.AppendLine("Ejecutable desde el menú `Rover-Dive/Verificar S3-01 (Sensores)`, " +
                           "con el botón `Ejecutar verificación S3-01` de la vista de diagnóstico, " +
                           "o desde EditMode con `SensorVerificationTests`.");
        return builder.ToString();
    }

    private static void Run(List<SensorVerificationCheck> checks, string name, Action action)
    {
        try
        {
            action();
            checks.Add(new SensorVerificationCheck(name, true, "OK"));
        }
        catch (Exception exception)
        {
            checks.Add(new SensorVerificationCheck(name, false, exception.Message));
        }
    }

    private static void CheckDefaults()
    {
        var left = SensorConfig.CreateDefault(SensorType.Izquierdo);
        RequireEqual(100f, left.energyConsumptionPercentage, "Izquierdo consumo");
        RequireEqual(1f, left.energyConsumptionDuration, "Izquierdo duración consumo");
        RequireEqual(2f, left.attractionIncreasePercentage, "Izquierdo atracción");
        RequireEqual(4f, left.reactionIncreasePercentage, "Izquierdo reacción");
        RequireEqual(80f, left.attractionAreaModifierPercentage, "Izquierdo área");
        RequireEqual(8f, left.attractionAreaDuration, "Izquierdo duración área");
        RequireEqual(4f, left.scanDuration, "Izquierdo duración escaneo");
        Require(left.updateCount == 3, "Izquierdo debe tener 3 actualizaciones");

        var front = SensorConfig.CreateDefault(SensorType.Frente);
        RequireEqual(20f, front.energyConsumptionPercentage, "Frente consumo");
        RequireEqual(0f, front.reactionIncreasePercentage, "Frente reacción");
        RequireEqual(0f, front.attractionAreaModifierPercentage, "Frente área");
        RequireEqual(200f, front.maxDistance, "Frente distancia máxima");
        RequireEqual(38f, front.distanceIncrementRate, "Frente ritmo");
        RequireEqual(3f, front.additionalDuration, "Frente duración adicional");

        var right = SensorConfig.CreateDefault(SensorType.Derecho);
        RequireEqual(10f, right.energyConsumptionPercentage, "Derecho consumo");
        RequireEqual(9f, right.scanDuration, "Derecho duración escaneo");
        Require(right.updateCount == 1, "Derecho debe tener 1 actualización");

        var rear = SensorConfig.CreateDefault(SensorType.Trasero);
        RequireEqual(40f, rear.energyConsumptionPercentage, "Trasero consumo");
        RequireEqual(13f, rear.scanDuration, "Trasero duración escaneo");
        RequireEqual(40f, rear.updateFrequencyFps, "Trasero frecuencia");
    }

    private static void CheckJsonLoads()
    {
        foreach (SensorType type in Enum.GetValues(typeof(SensorType)))
        {
            var config = SensorConfigLoader.LoadConfig(type);
            Require(config != null, type + ": configuración nula");
            Require(config.sensorType == type, type + ": sensorType cargado = " + config.sensorType);
        }
    }

    private static void CheckExternalEdit(string tempDir)
    {
        foreach (SensorType type in Enum.GetValues(typeof(SensorType)))
        {
            SensorConfigLoader.SaveConfig(SensorConfig.CreateDefault(type), tempDir);
        }

        var edited = SensorConfigLoader.LoadConfig(SensorType.Izquierdo, tempDir);
        edited.energyConsumptionPercentage = 80f;
        SensorConfigLoader.SaveConfig(edited, tempDir);

        var reloadedLeft = SensorConfigLoader.LoadConfig(SensorType.Izquierdo, tempDir);
        RequireEqual(80f, reloadedLeft.energyConsumptionPercentage, "Izquierdo editado");

        var untouchedFront = SensorConfigLoader.LoadConfig(SensorType.Frente, tempDir);
        RequireEqual(20f, untouchedFront.energyConsumptionPercentage, "Frente no debe cambiar");
    }

    private static void CheckMinigameGate(List<GameObject> created)
    {
        var sensor = CreateSensor<LeftSensor>(created, "Verify_MinigameGate");
        sensor.TriggerInformationUpdate();

        Require(!sensor.IsScanActive, "sin minijuego no debe haber escaneo activo");
        Require(sensor.CurrentRegisteredEffects == null, "sin minijuego no debe registrarse efectos");
        Require(sensor.UpdateCountInCurrentScan == 0, "sin minijuego no debe haber actualizaciones");
    }

    private static void CheckScanSequence(List<GameObject> created)
    {
        var sensor = CreateSensor<LeftSensor>(created, "Verify_Sequence");
        bool started = sensor.NotifyMinigameCompleted();

        Require(started, "NotifyMinigameCompleted debe iniciar el escaneo");
        Require(sensor.IsScanActive, "el escaneo debe quedar activo");
        Require(sensor.CurrentStage == SensorStage.ExteriorInformation, "la etapa debe ser ExteriorInformation");
        Require(sensor.CurrentScanId == 1, "el primer escaneo debe tener ID 1");

        var effects = sensor.CurrentRegisteredEffects;
        Require(effects != null, "debe existir el snapshot de efectos");
        Require(effects.consumptionRegistered && effects.attractionRegistered &&
                effects.reactionRegistered && effects.attractionAreaRegistered,
            "los cuatro efectos deben quedar registrados");
        RequireEqual(100f, effects.energyConsumptionPercentage, "consumo registrado");
        RequireEqual(1f, effects.energyConsumptionDuration, "duración consumo registrada");
        RequireEqual(2f, effects.attractionIncreasePercentage, "atracción registrada");
        RequireEqual(4f, effects.reactionIncreasePercentage, "reacción registrada");
        RequireEqual(80f, effects.attractionAreaModifierPercentage, "área registrada");
        RequireEqual(8f, effects.attractionAreaDuration, "duración área registrada");

        for (int i = 0; i < 3; i++)
        {
            sensor.TriggerInformationUpdate();
        }

        Require(sensor.UpdateCountInCurrentScan == 3, "deben contarse 3 actualizaciones");
        Require(ReferenceEquals(effects, sensor.CurrentRegisteredEffects),
            "las actualizaciones no deben crear un nuevo snapshot");
        RequireEqual(100f, sensor.CurrentRegisteredEffects.energyConsumptionPercentage, "consumo tras actualizar");
        RequireEqual(2f, sensor.CurrentRegisteredEffects.attractionIncreasePercentage, "atracción tras actualizar");
    }

    private static void CheckDuplicateConfirmation(List<GameObject> created)
    {
        var sensor = CreateSensor<LeftSensor>(created, "Verify_Duplicate");
        sensor.NotifyMinigameCompleted();

        int scanId = sensor.CurrentScanId;
        float elapsed = sensor.CurrentScanElapsedTime;
        float duration = sensor.TotalScanDuration;
        var effects = sensor.CurrentRegisteredEffects;

        bool second = sensor.NotifyMinigameCompleted();

        Require(!second, "una segunda confirmación debe devolver false");
        Require(sensor.CurrentScanId == scanId, "no debe cambiar el ID de escaneo");
        RequireEqual(elapsed, sensor.CurrentScanElapsedTime, "no debe reiniciar el tiempo");
        RequireEqual(duration, sensor.TotalScanDuration, "no debe reiniciar la duración");
        Require(ReferenceEquals(effects, sensor.CurrentRegisteredEffects), "no debe duplicar los efectos");
    }

    private static void CheckIndependentDurations(List<GameObject> created)
    {
        var sensor = CreateSensor<LeftSensor>(created, "Verify_Durations");
        sensor.NotifyMinigameCompleted();

        RequireEqual(4f, sensor.TotalScanDuration, "duración de información exterior");
        RequireEqual(1f, sensor.CurrentRegisteredEffects.energyConsumptionDuration, "duración de consumo");
        RequireEqual(8f, sensor.CurrentRegisteredEffects.attractionAreaDuration, "duración de área");
    }

    private static void CheckExpiration(List<GameObject> created)
    {
        var sensor = CreateSensor<LeftSensor>(created, "Verify_Expiration");
        sensor.NotifyMinigameCompleted();
        sensor.Tick(4.1f);

        Require(!sensor.IsScanActive, "el escaneo debe terminar al superar la duración");
        Require(sensor.CurrentStage == SensorStage.Inactive, "la etapa debe volver a Inactive");
        Require(sensor.CurrentRegisteredEffects == null, "los efectos del escaneo terminado deben limpiarse");

        bool restarted = sensor.NotifyMinigameCompleted();
        Require(restarted, "debe poder iniciarse un nuevo escaneo");
        Require(sensor.CurrentScanId == 2, "el nuevo escaneo debe tener ID 2");
        RequireEqual(0f, sensor.CurrentScanElapsedTime, "el nuevo escaneo debe empezar en 0");
    }

    private static void CheckCancellation(List<GameObject> created)
    {
        var sensor = CreateSensor<LeftSensor>(created, "Verify_Cancellation");
        sensor.NotifyMinigameCompleted();
        sensor.CancelScan();

        Require(!sensor.IsScanActive, "cancelar debe desactivar el escaneo");
        Require(sensor.CurrentStage == SensorStage.Inactive, "cancelar debe volver a Inactive");
        Require(sensor.CurrentRegisteredEffects == null, "cancelar debe limpiar los efectos");

        sensor.TriggerInformationUpdate();
        Require(sensor.UpdateCountInCurrentScan == 0, "tras cancelar no deben contarse actualizaciones");

        bool restarted = sensor.NotifyMinigameCompleted();
        Require(restarted, "debe poder reiniciarse tras cancelar");
        Require(sensor.CurrentScanId == 2, "el reinicio debe usar el siguiente ID");
    }

    private static void CheckFrontDurationAndZero(List<GameObject> created)
    {
        var sensor = CreateSensor<FrontSensor>(created, "Verify_Front");
        sensor.NotifyMinigameCompleted(76f);

        RequireEqual(5f, sensor.TotalScanDuration, "Frente 76 m debe durar 5 s", 1e-3f);
        RequireEqual(76f, sensor.LastDistanceRequested, "Frente debe recordar la distancia");
        Require(sensor.CurrentRegisteredEffects != null, "Frente debe registrar efectos");
        Require(!sensor.CurrentRegisteredEffects.HasReactionModification, "reacción 0 debe ser Sin modificación");
        Require(!sensor.CurrentRegisteredEffects.HasAreaModification, "área 0 debe ser Sin modificación");
        Require(sensor.CurrentRegisteredEffects.HasAttractionModification, "atracción 2% sí modifica");
        Require(sensor.CurrentRegisteredEffects.HasConsumptionModification, "consumo 20% sí modifica");
    }

    private static void CheckFrontImmediateReset(List<GameObject> created)
    {
        var sensor = CreateSensor<FrontSensor>(created, "Verify_FrontReset");
        sensor.NotifyMinigameCompleted(76f);
        sensor.RequestImmediateCancelAndReset();

        Require(!sensor.IsScanActive, "la cancelación inmediata debe desactivar el escaneo");
        Require(sensor.CurrentStage == SensorStage.Inactive, "la cancelación inmediata debe volver a Inactive");

        bool restarted = sensor.NotifyMinigameCompleted(38f);
        Require(restarted, "Frente debe aceptar un nuevo uso inmediato");
        Require(sensor.CurrentScanId == 2, "el nuevo uso debe tener el siguiente ID");
        RequireEqual(4f, sensor.TotalScanDuration, "38 m a 38 m/s + 3 s deben ser 4 s", 1e-3f);
    }

    private static void CheckRear40Fps(List<GameObject> created)
    {
        var sensor = CreateSensor<RearSensor>(created, "Verify_Rear");
        sensor.NotifyMinigameCompleted();
        var effects = sensor.CurrentRegisteredEffects;

        for (int i = 0; i < 40; i++)
        {
            sensor.Tick(0.025f);
        }

        Require(sensor.UpdateCountInCurrentScan == 40, "40 ticks de 0.025 s deben dar 40 actualizaciones");
        Require(ReferenceEquals(effects, sensor.CurrentRegisteredEffects), "Trasero no debe duplicar efectos");
        RequireEqual(40f, sensor.CurrentRegisteredEffects.energyConsumptionPercentage, "consumo trasero");
        RequireEqual(5f, sensor.CurrentRegisteredEffects.attractionIncreasePercentage, "atracción trasera");
        RequireEqual(2f, sensor.CurrentRegisteredEffects.reactionIncreasePercentage, "reacción trasera");
    }

    private static void CheckDiagnosticView(List<GameObject> created, string tempDir)
    {
        foreach (SensorType type in Enum.GetValues(typeof(SensorType)))
        {
            SensorConfigLoader.SaveConfig(SensorConfig.CreateDefault(type), tempDir);
        }

        var go = new GameObject("Verify_DiagnosticView");
        created.Add(go);
        var controller = go.AddComponent<VehicleSensorController>();
        controller.Initialize(tempDir);
        var view = go.AddComponent<SensorDiagnosticView>();
        view.SensorController = controller;
        // La verificación S3-01 revisa solo los efectos registrados: en Play Mode Awake pudo
        // conectar un gestor de efectos (S3-02), así que se desconecta para un texto determinista.
        view.EffectsManager = null;

        var left = controller.GetSensor(SensorType.Izquierdo);
        left.NotifyMinigameCompleted();
        string activeText = view.GenerateDiagnosticText(SensorType.Izquierdo);

        RequireContains(activeText, "Sensor: Izquierdo", "identidad del sensor");
        RequireContains(activeText, "Etapa: ExteriorInformation", "etapa activa");
        RequireContains(activeText, "Parámetros cargados", "parámetros cargados");
        RequireContains(activeText, "Escaneo ID: 1", "ID de escaneo");
        RequireContains(activeText, "Consumo registrado: 100% (Ratio actual) por 1s", "consumo registrado");
        RequireContains(activeText, "Atracción registrada: +2%", "atracción registrada");
        RequireContains(activeText, "Reacción registrada: +4%", "reacción registrada");
        RequireContains(activeText, "Área registrada: +80% por 8s", "área registrada");
        RequireContains(activeText, EffectsNotice, "aviso sin gestor de efectos");

        var front = (FrontSensor)controller.GetSensor(SensorType.Frente);
        front.NotifyMinigameCompleted(100f);
        string zeroText = view.GenerateDiagnosticText(SensorType.Frente);

        RequireContains(zeroText, "Reacción registrada: 0% (Sin modificación)", "reacción cero");
        RequireContains(zeroText, "Área registrada: 0% (Sin modificación)", "área cero");

        string idleText = view.GenerateDiagnosticText(SensorType.Derecho);
        RequireContains(idleText, "Etapa: Inactive", "sensor sin escaneo");
        RequireContains(idleText, "Sin escaneo activo", "estado sin escaneo");
    }

    private static T CreateSensor<T>(List<GameObject> created, string name) where T : SensorBase
    {
        var go = new GameObject(name);
        created.Add(go);
        var sensor = go.AddComponent<T>();
        sensor.Initialize(SensorConfig.CreateDefault(sensor.Type));
        return sensor;
    }

    private static void DestroyTemporary(GameObject go)
    {
        if (go == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            UnityEngine.Object.Destroy(go);
        }
        else
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void RequireEqual(float expected, float actual, string what, float tolerance = 1e-4f)
    {
        if (Mathf.Abs(expected - actual) > tolerance)
        {
            throw new InvalidOperationException(what + ": esperado " + expected + ", obtenido " + actual);
        }
    }

    private static void RequireContains(string text, string expected, string what)
    {
        if (text == null || text.IndexOf(expected, StringComparison.Ordinal) < 0)
        {
            throw new InvalidOperationException(what + ": no se encontró \"" + expected + "\"");
        }
    }
}
