using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Vista de diagnóstico textual para QA de los sensores (S3-01 Escenario 8, S3-02 Escenario 5).
/// Expone en pantalla el estado y los parámetros cargados de cada sensor, el escaneo
/// activo y los efectos registrados y, cuando hay un <see cref="SensorEffectsManager"/>
/// conectado, el impacto aplicado al juego: energía consumida, atención, reacción y área sumadas.
/// No integra ni modifica la lógica de los sensores: los botones de prueba invocan
/// únicamente la API pública de <see cref="SensorBase"/> para poder verificar el ciclo
/// de vida directamente en Play Mode.
/// </summary>
public class SensorDiagnosticView : MonoBehaviour
{
    /// <summary>Aviso mostrado cuando no hay gestor de efectos conectado a la vista.</summary>
    public const string NoEffectsManagerNotice =
        "AVISO: Sin gestor de efectos conectado. Los efectos solo se registran; ningún valor se ha aplicado al juego.";

    private const int WindowId = 0x53656E73; // Id estable de la ventana IMGUI.
    private const float WindowWidth = 660f;

    private static readonly SensorType[] SensorTabs =
    {
        SensorType.Izquierdo,
        SensorType.Frente,
        SensorType.Derecho,
        SensorType.Trasero
    };

    private static readonly string[] SensorTabLabels =
    {
        "Izquierdo",
        "Frente",
        "Derecho",
        "Trasero"
    };

    [SerializeField] private VehicleSensorController sensorController;

    [SerializeField] private SensorEffectsManager effectsManager;

    /// <summary>
    /// Controlador del que se leen los sensores. Puede asignarse por código o cablearse
    /// en el Inspector; si queda null, <see cref="Awake"/> busca o crea uno. Puede seguir
    /// siendo null (la vista nunca falla por ello).
    /// </summary>
    public VehicleSensorController SensorController
    {
        get => sensorController;
        set => sensorController = value;
    }

    /// <summary>
    /// Gestor de efectos del que se lee el impacto aplicado (S3-02). Puede asignarse por código
    /// o en el Inspector; si queda null, <see cref="Awake"/> busca o crea uno. Si sigue siendo
    /// null la vista muestra <see cref="NoEffectsManagerNotice"/>.
    /// </summary>
    public SensorEffectsManager EffectsManager
    {
        get => effectsManager;
        set => effectsManager = value;
    }

    /// <summary>Sensor seleccionado actualmente en las pestañas de la vista.</summary>
    public SensorType SelectedSensorType { get; set; } = SensorType.Izquierdo;

    /// <summary>Indica si la ventana de diagnóstico está visible (alternable con F8).</summary>
    public bool IsVisible { get; set; } = true;

    private Rect windowRect = new Rect(20f, 20f, WindowWidth, 520f);
    private Vector2 scrollPosition;
    private bool controllerResolutionAttempted;
    private bool effectsManagerResolutionAttempted;
    private bool verificationRequested;
    private string verificationSummary;
    private string verificationFailures;

    /// <summary>
    /// Resuelve una única vez el controlador de sensores y el gestor de efectos para que la
    /// vista sea usable en Play Mode sin cableado manual.
    /// </summary>
    private void Awake()
    {
        ResolveSensorController();
        ResolveEffectsManager();
    }

    /// <summary>
    /// Reutiliza el controlador asignado, busca uno en la escena o, si no existe, agrega e
    /// inicializa uno en este GameObject. No re-inicializa un controlador que solo fue
    /// encontrado (podría tener estado en curso).
    /// </summary>
    private void ResolveSensorController()
    {
        if (sensorController != null || controllerResolutionAttempted)
        {
            return;
        }

        controllerResolutionAttempted = true;
        sensorController = FindFirstObjectByType<VehicleSensorController>();

        if (sensorController == null)
        {
            sensorController = gameObject.AddComponent<VehicleSensorController>();
            sensorController.Initialize();
        }
    }

    /// <summary>
    /// Reutiliza el gestor asignado, busca uno en la escena o, si no existe, agrega uno en
    /// este GameObject; el gestor resuelve sus propias dependencias en su Start.
    /// </summary>
    private void ResolveEffectsManager()
    {
        if (effectsManager != null || effectsManagerResolutionAttempted)
        {
            return;
        }

        effectsManagerResolutionAttempted = true;
        effectsManager = FindFirstObjectByType<SensorEffectsManager>();

        if (effectsManager == null)
        {
            effectsManager = gameObject.AddComponent<SensorEffectsManager>();
        }
    }

    /// <summary>
    /// Genera el texto de diagnóstico del sensor indicado. Nunca lanza: si falta el
    /// controlador o el sensor, retorna un texto legible explicando la ausencia.
    /// </summary>
    public string GenerateDiagnosticText(SensorType type)
    {
        var builder = new StringBuilder();
        AppendLine(builder, "Sensor: " + type);

        SensorBase sensor = SensorController != null ? SensorController.GetSensor(type) : null;
        if (sensor == null)
        {
            AppendLine(builder, "Etapa: Desconocida");
            AppendLine(builder, "Sin controlador de sensores: no hay VehicleSensorController asignado para leer los parámetros.");
            AppendImpact(builder, type, EffectsManager);
            return builder.ToString();
        }

        AppendLine(builder, "Etapa: " + sensor.CurrentStage);
        AppendConfig(builder, sensor);
        AppendScanState(builder, sensor);
        AppendImpact(builder, type, EffectsManager);

        return builder.ToString();
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame)
        {
            IsVisible = !IsVisible;
        }

        if (verificationRequested)
        {
            verificationRequested = false;
            RunVerification();
        }
    }

    private void OnGUI()
    {
        if (!IsVisible)
        {
            return;
        }

        windowRect = GUI.Window(WindowId, windowRect, DrawWindow, "Diagnóstico de Sensores (F8)");
    }

    private void DrawWindow(int windowId)
    {
        GUILayout.BeginVertical();

        DrawSensorTabs();

        scrollPosition = GUILayout.BeginScrollView(scrollPosition, GUILayout.Height(320f));
        GUILayout.Label(GenerateDiagnosticText(SelectedSensorType));
        if (!string.IsNullOrEmpty(verificationSummary))
        {
            GUILayout.Space(8f);
            GUILayout.Label(verificationSummary);
            if (!string.IsNullOrEmpty(verificationFailures))
            {
                GUILayout.Label(verificationFailures);
            }
        }

        GUILayout.EndScrollView();

        DrawTestButtons();

        GUILayout.EndVertical();

        GUI.DragWindow(new Rect(0f, 0f, windowRect.width, 20f));
    }

    private void DrawSensorTabs()
    {
        GUILayout.BeginHorizontal();
        for (int i = 0; i < SensorTabs.Length; i++)
        {
            if (GUILayout.Button(SensorTabLabels[i]))
            {
                SelectedSensorType = SensorTabs[i];
            }
        }

        GUILayout.EndHorizontal();
    }

    private void DrawTestButtons()
    {
        GUILayout.Space(6f);
        GUILayout.Label("Botones de prueba (solo Play Mode)");

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Completar Minijuego"))
        {
            SensorBase sensor = GetSelectedSensor();
            if (sensor != null)
            {
                sensor.NotifyMinigameCompleted();
            }
        }

        if (GUILayout.Button("Actualizar Información"))
        {
            SensorBase sensor = GetSelectedSensor();
            if (sensor != null)
            {
                sensor.TriggerInformationUpdate();
            }
        }

        if (GUILayout.Button("Avanzar Tick (0.25s)"))
        {
            SensorBase sensor = GetSelectedSensor();
            if (sensor != null)
            {
                sensor.Tick(0.25f);
            }
        }

        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Cancelar"))
        {
            SensorBase sensor = GetSelectedSensor();
            if (sensor != null)
            {
                sensor.CancelScan();
            }
        }

        if (GUILayout.Button("Reiniciar"))
        {
            SensorBase sensor = GetSelectedSensor();
            if (sensor != null)
            {
                sensor.ResetSensor();
            }
        }

        if (SelectedSensorType == SensorType.Frente && GUILayout.Button("Cancelar y reiniciar"))
        {
            SensorBase sensor = GetSelectedSensor();
            if (sensor is FrontSensor frontSensor)
            {
                frontSensor.RequestImmediateCancelAndReset();
            }
        }

        GUILayout.EndHorizontal();

        GUILayout.Space(6f);
        if (GUILayout.Button("Ejecutar verificación S3-01"))
        {
            verificationRequested = true;
        }
    }

    private SensorBase GetSelectedSensor()
    {
        return SensorController != null ? SensorController.GetSensor(SelectedSensorType) : null;
    }

    /// <summary>
    /// Ejecuta la verificación de aceptación S3-01 fuera del ciclo de dibujo IMGUI
    /// (se solicita desde un botón y se atiende en <see cref="Update"/>), y guarda
    /// el resumen y los fallos para mostrarlos en la propia ventana.
    /// </summary>
    private void RunVerification()
    {
        var checks = SensorVerification.RunAll();
        verificationSummary = SensorVerification.BuildSummary(checks);

        var failures = new StringBuilder();
        foreach (var check in checks)
        {
            if (check.Passed)
            {
                continue;
            }

            failures.Append("[FALLO] ").Append(check.Name).Append(": ").AppendLine(check.Details);
        }

        verificationFailures = failures.ToString();

        if (failures.Length == 0)
        {
            Debug.Log("[S3-01] " + verificationSummary);
        }
        else
        {
            Debug.LogError("[S3-01] " + verificationSummary + "\n" + verificationFailures);
        }
    }

    private static void AppendConfig(StringBuilder builder, SensorBase sensor)
    {
        AppendLine(builder, "Parámetros cargados:");

        SensorConfig config = sensor.Config;
        if (config == null)
        {
            AppendLine(builder, "  Sin configuración: se usarán los valores por defecto del GDD.");
            return;
        }

        AppendLine(builder, "  Consumo configurado: " + Format(config.energyConsumptionPercentage) + "% por " + Format(config.energyConsumptionDuration) + "s");
        AppendLine(builder, "  Atracción configurada: +" + Format(config.attractionIncreasePercentage) + "%");
        AppendLine(builder, "  Reacción configurada: +" + Format(config.reactionIncreasePercentage) + "%");
        AppendLine(builder, "  Área configurada: +" + Format(config.attractionAreaModifierPercentage) + "% por " + Format(config.attractionAreaDuration) + "s");

        if (sensor.Type == SensorType.Frente)
        {
            AppendLine(builder, "  Distancia máxima: " + Format(config.maxDistance) + " m");
            AppendLine(builder, "  Ritmo de avance: " + Format(config.distanceIncrementRate) + " m/s");
            AppendLine(builder, "  Duración adicional: " + Format(config.additionalDuration) + "s");
            AppendLine(builder, "  Duración de escaneo: (distancia/" + Format(config.distanceIncrementRate) + ")+" + Format(config.additionalDuration) + "s");
        }
        else
        {
            AppendLine(builder, "  Duración de escaneo: " + Format(config.scanDuration) + "s");

            if (config.updateCount > 0)
            {
                AppendLine(builder, "  Actualizaciones por escaneo: " + config.updateCount);
            }

            if (config.updateFrequencyFps > 0f)
            {
                AppendLine(builder, "  Frecuencia de actualización: " + Format(config.updateFrequencyFps) + " fps");
            }
        }
    }

    private static void AppendScanState(StringBuilder builder, SensorBase sensor)
    {
        RegisteredEffects effects = sensor.CurrentRegisteredEffects;
        AppendLine(builder, "Escaneo ID: " + (effects != null ? effects.scanId : 0));

        if (effects == null)
        {
            AppendLine(builder, "Sin escaneo activo: no hay efectos registrados.");
            return;
        }

        AppendLine(builder, "Progreso del escaneo: " + Format(sensor.CurrentScanElapsedTime) + "s / " + Format(sensor.TotalScanDuration) + "s");
        AppendLine(builder, "Actualizaciones del escaneo: " + sensor.UpdateCountInCurrentScan);

        if (effects.HasConsumptionModification)
        {
            AppendLine(builder, "Consumo registrado: " + Format(effects.energyConsumptionPercentage) + "% (Ratio actual) por " + Format(effects.energyConsumptionDuration) + "s");
        }
        else
        {
            AppendLine(builder, "Consumo registrado: 0% (Sin modificación)");
        }

        if (effects.HasAttractionModification)
        {
            AppendLine(builder, "Atracción registrada: +" + Format(effects.attractionIncreasePercentage) + "%");
        }
        else
        {
            AppendLine(builder, "Atracción registrada: 0% (Sin modificación)");
        }

        if (effects.HasReactionModification)
        {
            AppendLine(builder, "Reacción registrada: +" + Format(effects.reactionIncreasePercentage) + "%");
        }
        else
        {
            AppendLine(builder, "Reacción registrada: 0% (Sin modificación)");
        }

        if (effects.HasAreaModification)
        {
            AppendLine(builder, "Área registrada: +" + Format(effects.attractionAreaModifierPercentage) + "% por " + Format(effects.attractionAreaDuration) + "s");
        }
        else
        {
            AppendLine(builder, "Área registrada: 0% (Sin modificación)");
        }
    }

    /// <summary>
    /// Sección del impacto aplicado al juego (S3-02, Escenario 5): energía consumida, atención,
    /// reacción y área sumadas por el último escaneo aplicado del sensor, más los totales.
    /// </summary>
    private static void AppendImpact(StringBuilder builder, SensorType type, SensorEffectsManager manager)
    {
        if (manager == null)
        {
            AppendLine(builder, NoEffectsManagerNotice);
            return;
        }

        AppendLine(builder, "Impacto aplicado al juego (S3-02):");

        SensorImpactRecord impact = manager.GetLastImpact(type);
        if (impact == null)
        {
            AppendLine(builder, "  Sin efectos aplicados todavía para este sensor.");
        }
        else
        {
            AppendLine(builder, "  Escaneo aplicado ID: " + impact.ScanId);
            AppendLine(builder, "  Energía consumida: " + DescribeEnergy(impact));
            // Atracción (S3-05) y Reacción (S3-07) se aplican en puntos, no en porcentaje.
            AppendLine(builder, "  Atención sumada: " + DescribePoints(impact.AttentionConnected, impact.AttractionAdded, "atención"));
            AppendLine(builder, "  Reacción sumada: " + DescribePoints(impact.ReactionConnected, impact.ReactionAdded, "reacción"));
            AppendLine(builder, "  Área usada para la Reacción: " + Format(impact.AttractionAreaRadius) + " m de radio");

            string area = DescribePercentage(impact.AttentionConnected, impact.AreaAdded, "atención");
            if (impact.AttentionConnected && impact.AreaAdded > 0f)
            {
                area += " por " + Format(impact.AreaDuration) + "s";
            }

            AppendLine(builder, "  Área sumada: " + area);
        }

        AppendLine(builder, "Totales de la sesión (todos los sensores):");
        if (manager.Energy != null)
        {
            AppendLine(builder, "  Energía del vehículo: " + FormatEnergy(manager.Energy.CurrentEnergy) + " u");
        }

        AppendLine(builder, "  Escaneos aplicados: " + manager.AppliedScanCount);
        if (manager.Attention is ProvisionalEnvironmentAttention provisionalAttention)
        {
            AppendLine(builder, "  Área de Atracción vigente: " + Format(provisionalAttention.CurrentAttractionRadius) +
                                " m (normal " + Format(provisionalAttention.BaseAttractionRadius) + " m)");
        }

        if (manager.Reaction is ProvisionalEnemyReaction provisionalReaction)
        {
            AppendLine(builder, "  Interesados en la escena: " + provisionalReaction.FindInterested().Length +
                                "; dentro del Área en el último escaneo: " + provisionalReaction.LastInsideAreaCount +
                                "; con Reacción aumentada: " + provisionalReaction.LastReachedCount);
        }

        AppendLine(builder, "  Energía consumida: " + FormatEnergy(manager.TotalEnergyConsumed) + " u");
        AppendLine(builder, "  Atención sumada: +" + Format(manager.TotalAttractionAdded) + " puntos");
        AppendLine(builder, "  Reacción sumada: +" + Format(manager.TotalReactionAdded) + " puntos");
        AppendLine(builder, "  Área sumada: +" + Format(manager.TotalAreaAdded) + "%");
    }

    private static string DescribeEnergy(SensorImpactRecord impact)
    {
        if (!impact.EnergyConnected)
        {
            return "sin sistema de energía conectado";
        }

        if (impact.EnergyPlanned <= 0f)
        {
            return "0 u (Sin modificación)";
        }

        string text = FormatEnergy(impact.EnergyConsumed) + " / " + FormatEnergy(impact.EnergyPlanned) + " u (" +
                      Format(impact.EnergyConsumptionPercentage) + "% de " + FormatEnergy(impact.ConsumptionRatio) +
                      " u/s por " + Format(impact.EnergyConsumptionDuration) + "s)";
        return impact.IsConsuming ? text + " — consumiendo" : text;
    }

    private static string DescribePercentage(bool connected, float added, string systemName)
    {
        if (!connected)
        {
            return "sin sistema de " + systemName + " conectado";
        }

        return added > 0f ? "+" + Format(added) + "%" : "0% (Sin modificación)";
    }

    /// <summary>
    /// Igual que <see cref="DescribePercentage"/> pero para los efectos que se aplican en puntos
    /// sobre una cantidad actual: Atracción (S3-05) y Reacción (S3-07).
    /// </summary>
    private static string DescribePoints(bool connected, float added, string systemName)
    {
        if (!connected)
        {
            return "sin sistema de " + systemName + " conectado";
        }

        return added > 0f ? "+" + Format(added) + " puntos" : "0 puntos (Sin modificación)";
    }

    private static string FormatEnergy(float value)
    {
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static string Format(float value)
    {
        return value.ToString("0.#", CultureInfo.InvariantCulture);
    }

    private static void AppendLine(StringBuilder builder, string line)
    {
        builder.Append(line);
        builder.Append('\n');
    }
}
