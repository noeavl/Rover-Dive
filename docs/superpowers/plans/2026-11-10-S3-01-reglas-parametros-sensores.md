# S3-01 — Reglas Compartidas y Parámetros Configurables de los Sensores — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implementar la base de funcionamiento compartida para los cuatro sensores del vehículo (Izquierdo, Frente, Derecho, Trasero) con configuración independiente por sensor editable externamente en archivos JSON sin recompilar, garantizando la secuencia común (Minijuego → Información exterior → Consumo energía → Efectos entorno), la unicidad de registro de efectos por escaneo, duraciones independientes, cancelación/reinicio y una vista de diagnóstico textual para pruebas.

**Architecture:** Una clase base abstracta `SensorBase` (MonoBehaviour) encapsula la máquina de estados de escaneo, la secuencia lógica de etapas, el control de duraciones independientes y la prevención de efectos duplicados mediante un identificador único de escaneo y registro de flags. Cada sensor concreto (`LeftSensor`, `FrontSensor`, `RightSensor`, `RearSensor`) hereda de `SensorBase` y define sus particularidades (ej. fórmula de duración y cancelación inmediata en Frente, cadencia de actualizaciones en Izquierdo y Trasero). `SensorConfigLoader` carga archivos JSON independientes por sensor desde `StreamingAssets/Config/Sensors/` al iniciar la partida (con fallback a valores por defecto). Un coordinador `VehicleSensorController` expone los cuatro sensores en el vehículo y un componente `SensorDiagnosticView` (IMGUI) proporciona la visualización textual de diagnóstico para pruebas requerida por la especificación.

**Tech Stack:** Unity 6 (6000.0.83f1), C#, NUnit (EditMode unit tests), Unity `JsonUtility`, IMGUI (`OnGUI`).

**Spec:** Historia de usuario S3-01 (Épica M-03 Gameplay), GDD Rover-Dive sección 16.8.3 ("Sensores del Vehículo").

---

## Global Constraints

- Todos los sensores comparten la misma clase base `SensorBase`; queda prohibido crear cuatro implementaciones divergentes de las reglas comunes (Spec §3.1).
- Secuencia de activación obligatoria: Minijuego → Información del exterior → Consumo de energía → Efectos sobre el entorno (Spec §3.2).
- Ningún escaneo, consumo ni efecto puede iniciarse o registrarse sin confirmación válida de minijuego completado (Spec §3.2, §7).
- Unicidad de efectos por escaneo: cada efecto (consumo, atracción, reacción, área) se registra una sola vez por escaneo activo, independientemente del número de actualizaciones de información (Spec §3.3).
- Las duraciones de información exterior, consumo de energía y modificación de área son independientes y no deben fusionarse en una sola duración global (Spec §3.2, §6 Escenario 5).
- Sensor Frente soporta cancelación inmediata de la visualización y reinicio para un nuevo uso (Spec §3.4, §4.4).
- La configuración de cada sensor es independiente y reside en archivos JSON externos en `Assets/StreamingAssets/Config/Sensors/` para edición sin recompilación (Spec §4.1).
- Los valores de configuración se leen al iniciar la partida; no se exige recarga en caliente durante una partida en curso (Spec §4.1).
- Los efectos con valor 0 (ej. Reacción y Área en Sensor Frente) no producen modificación y deben registrarse explícitamente como "Sin modificación" (Spec §5.1, §7).
- S3-01 no descuenta energía del tanque, no altera el Ratio de consumo actual, no busca entidades interesadas ni altera la IA del monstruo; únicamente registra los datos para S3-02 (Spec §1, §3.2, §8 Alcance).
- La visualización es estrictamente de diagnóstico textual para el equipo de pruebas (Spec §5.1).

---

## Review Focus

1. **Confirmación de minijuego duplicada mientras un escaneo está activo** — Llamar a `NotifyMinigameCompleted()` en un sensor con escaneo activo debe ser ignorado limpiamente (no-op), sin generar un nuevo escaneo, sin reiniciar contadores de tiempo y sin duplicar registros de efectos (Test: `SensorBaseTests.NotifyMinigameCompleted_WhileScanActive_IgnoredWithoutDuplication`).
2. **Cálculo de duración en Sensor Frente con distancia cero o parámetros límite** — La fórmula `(distancia / ritmo) + 3s` debe manejar distancia 0 o valores límite sin arrojar `DivideByZeroException` o `NaN`, manteniendo al menos los 3s base (Test: `SensorConfigTests.CalculateFrontScanDuration_ZeroOrInvalidRate_HandlesGracefully`).
3. **Archivo JSON de configuración inexistente o con sintaxis corrupta** — Si un archivo JSON falta en `StreamingAssets` o tiene sintaxis rota, `SensorConfigLoader` debe recurrir a los valores por defecto del GDD sin lanzar excepciones no controladas ni colgar el inicio de partida (Test: `SensorConfigTests.LoadConfig_MissingOrCorruptedJson_FallsBackToDefaults`).
4. **Cancelación o reinicio solicitado en sensor inactivo** — Llamar a `CancelScan()` o `ResetSensor()` cuando no hay escaneo activo no debe provocar errores ni corromper el estado interno (Test: `SensorBaseTests.CancelScan_WhenInactive_IsSafeNoOp`).
5. **Efectos con valor 0% (Frente: Reacción 0%, Área 0%)** — Deben identificarse con la bandera `hasModification = false` para que la vista de diagnóstico y el futuro S3-02 distingan claramente que no alteran el juego (Test: `SensorBaseTests.StartScan_ZeroPercentageEffects_MarkedAsNoModification`).

---

## File Structure

| Path | Action | Responsibility |
|---|---|---|
| `Assets/Scripts/Sensors/SensorType.cs` | **Create** | Enum de los 4 sensores: `Izquierdo`, `Frente`, `Derecho`, `Trasero`. |
| `Assets/Scripts/Sensors/SensorStage.cs` | **Create** | Enum de las etapas del ciclo de vida del sensor. |
| `Assets/Scripts/Sensors/RegisteredEffects.cs` | **Create** | DTO con los datos de consumo y efectos registrados por escaneo. |
| `Assets/Scripts/Sensors/SensorConfig.cs` | **Create** | DTO serializable con los parámetros configurables por sensor y cálculo de duración. |
| `Assets/Scripts/Sensors/SensorConfigLoader.cs` | **Create** | Carga y serialización de JSON desde `StreamingAssets/Config/Sensors/`. |
| `Assets/StreamingAssets/Config/Sensors/SensorIzquierdo.json` | **Create** | Valores iniciales JSON del Sensor Izquierdo (Spec §4.3). |
| `Assets/StreamingAssets/Config/Sensors/SensorFrente.json` | **Create** | Valores iniciales JSON del Sensor Frente (Spec §4.4). |
| `Assets/StreamingAssets/Config/Sensors/SensorDerecho.json` | **Create** | Valores iniciales JSON del Sensor Derecho (Spec §4.5). |
| `Assets/StreamingAssets/Config/Sensors/SensorTrasero.json` | **Create** | Valores iniciales JSON del Sensor Trasero (Spec §4.6). |
| `Assets/Scripts/Sensors/SensorBase.cs` | **Create** | Clase base abstracta con las reglas comunes de uso, etapas, duraciones y unicidad. |
| `Assets/Scripts/Sensors/LeftSensor.cs` | **Create** | Implementación concreta del Sensor Izquierdo (3 actualizaciones en 4 s). |
| `Assets/Scripts/Sensors/FrontSensor.cs` | **Create** | Implementación concreta del Sensor Frente (cancelación inmediata y duración por trazado). |
| `Assets/Scripts/Sensors/RightSensor.cs` | **Create** | Implementación concreta del Sensor Derecho (1 efecto en 9 s). |
| `Assets/Scripts/Sensors/RearSensor.cs` | **Create** | Implementación concreta del Sensor Trasero (40 fps en 13 s). |
| `Assets/Scripts/Sensors/VehicleSensorController.cs` | **Create** | Controlador del vehículo que coordina los 4 sensores y carga sus configs al iniciar. |
| `Assets/Scripts/Sensors/SensorDiagnosticView.cs` | **Create** | Componente visual IMGUI para inspección textual y controles de prueba. |
| `Assets/Tests/Editor/SensorConfigTests.cs` | **Create** | Pruebas unitarias de configuración, carga JSON, aislamiento y fallbacks. |
| `Assets/Tests/Editor/SensorBaseTests.cs` | **Create** | Pruebas unitarias de secuencia común, unicidad de efectos, duraciones y cancelación. |
| `Assets/Tests/Editor/VehicleSensorControllerTests.cs` | **Create** | Pruebas unitarias de integración de los 4 sensores en el vehículo. |
| `Assets/Tests/Editor/SensorDiagnosticViewTests.cs` | **Create** | Pruebas unitarias del formato y visualización de diagnóstico. |

---

## Tasks

### Task 1: Sensor Configuration Models, Initial JSON Assets, and Loader

**Files:**
- Create: `Assets/Scripts/Sensors/SensorType.cs`
- Create: `Assets/Scripts/Sensors/SensorConfig.cs`
- Create: `Assets/Scripts/Sensors/SensorConfigLoader.cs`
- Create: `Assets/StreamingAssets/Config/Sensors/SensorIzquierdo.json`
- Create: `Assets/StreamingAssets/Config/Sensors/SensorFrente.json`
- Create: `Assets/StreamingAssets/Config/Sensors/SensorDerecho.json`
- Create: `Assets/StreamingAssets/Config/Sensors/SensorTrasero.json`
- Test: `Assets/Tests/Editor/SensorConfigTests.cs`

**Interfaces:**
- `public enum SensorType { Izquierdo, Frente, Derecho, Trasero }`
- `public class SensorConfig`
  - Campos serializables:
    - `public SensorType sensorType;`
    - `public float energyConsumptionPercentage;`
    - `public float energyConsumptionDuration;`
    - `public float attractionIncreasePercentage;`
    - `public float reactionIncreasePercentage;`
    - `public float attractionAreaModifierPercentage;`
    - `public float attractionAreaDuration;`
    - `public float scanDuration;`
    - `public int updateCount;`
    - `public float updateFrequencyFps;`
    - `public float maxDistance;`
    - `public float distanceIncrementRate;`
    - `public float additionalDuration;`
  - Métodos:
    - `public static SensorConfig CreateDefault(SensorType type)`
    - `public float CalculateScanDuration(float frontDistance = 0f)`
- `public static class SensorConfigLoader`
  - `public static SensorConfig LoadConfig(SensorType type, string basePath = null)`
  - `public static void SaveConfig(SensorConfig config, string basePath = null)`
  - `public static string GetConfigJsonPath(SensorType type, string basePath = null)`

- [ ] **Step 1: Write failing tests for configuration models, default values, and JSON loading**

```csharp
// Assets/Tests/Editor/SensorConfigTests.cs
using NUnit.Framework;
using System.IO;
using UnityEngine;

public class SensorConfigTests
{
    private string tempConfigDir;

    [SetUp]
    public void SetUp()
    {
        tempConfigDir = Path.Combine(Application.temporaryCachePath, "TestSensorConfigs_" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempConfigDir);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(tempConfigDir))
            Directory.Delete(tempConfigDir, true);
    }

    [Test]
    public void CreateDefault_LeftSensor_MatchesSpecValues()
    {
        var config = SensorConfig.CreateDefault(SensorType.Izquierdo);
        Assert.AreEqual(SensorType.Izquierdo, config.sensorType);
        Assert.AreEqual(100f, config.energyConsumptionPercentage);
        Assert.AreEqual(1f, config.energyConsumptionDuration);
        Assert.AreEqual(2f, config.attractionIncreasePercentage);
        Assert.AreEqual(4f, config.reactionIncreasePercentage);
        Assert.AreEqual(80f, config.attractionAreaModifierPercentage);
        Assert.AreEqual(8f, config.attractionAreaDuration);
        Assert.AreEqual(4f, config.scanDuration);
        Assert.AreEqual(3, config.updateCount);
    }

    [Test]
    public void CreateDefault_FrontSensor_MatchesSpecValues()
    {
        var config = SensorConfig.CreateDefault(SensorType.Frente);
        Assert.AreEqual(SensorType.Frente, config.sensorType);
        Assert.AreEqual(20f, config.energyConsumptionPercentage);
        Assert.AreEqual(1f, config.energyConsumptionDuration);
        Assert.AreEqual(2f, config.attractionIncreasePercentage);
        Assert.AreEqual(0f, config.reactionIncreasePercentage);
        Assert.AreEqual(0f, config.attractionAreaModifierPercentage);
        Assert.AreEqual(0f, config.attractionAreaDuration);
        Assert.AreEqual(200f, config.maxDistance);
        Assert.AreEqual(38f, config.distanceIncrementRate);
        Assert.AreEqual(3f, config.additionalDuration);
    }

    [Test]
    public void CreateDefault_RightSensor_MatchesSpecValues()
    {
        var config = SensorConfig.CreateDefault(SensorType.Derecho);
        Assert.AreEqual(SensorType.Derecho, config.sensorType);
        Assert.AreEqual(10f, config.energyConsumptionPercentage);
        Assert.AreEqual(5f, config.energyConsumptionDuration);
        Assert.AreEqual(3f, config.attractionIncreasePercentage);
        Assert.AreEqual(3f, config.reactionIncreasePercentage);
        Assert.AreEqual(30f, config.attractionAreaModifierPercentage);
        Assert.AreEqual(5f, config.attractionAreaDuration);
        Assert.AreEqual(9f, config.scanDuration);
        Assert.AreEqual(1, config.updateCount);
    }

    [Test]
    public void CreateDefault_RearSensor_MatchesSpecValues()
    {
        var config = SensorConfig.CreateDefault(SensorType.Trasero);
        Assert.AreEqual(SensorType.Trasero, config.sensorType);
        Assert.AreEqual(40f, config.energyConsumptionPercentage);
        Assert.AreEqual(3f, config.energyConsumptionDuration);
        Assert.AreEqual(5f, config.attractionIncreasePercentage);
        Assert.AreEqual(2f, config.reactionIncreasePercentage);
        Assert.AreEqual(100f, config.attractionAreaModifierPercentage);
        Assert.AreEqual(10f, config.attractionAreaDuration);
        Assert.AreEqual(13f, config.scanDuration);
        Assert.AreEqual(40f, config.updateFrequencyFps);
    }

    [Test]
    public void CalculateScanDuration_FrontSensor_ComputesTraceTimePlus3Seconds()
    {
        var config = SensorConfig.CreateDefault(SensorType.Frente);
        // 76m at 38m/s = 2.0s + 3.0s = 5.0s
        float duration = config.CalculateScanDuration(76f);
        Assert.AreEqual(5f, duration, 1e-4f);
    }

    [Test]
    public void CalculateScanDuration_FrontSensor_ClampsToMaxDistance()
    {
        var config = SensorConfig.CreateDefault(SensorType.Frente);
        // Distance 300m clamped to 200m -> 200/38 = 5.2631s + 3s = 8.2631s
        float duration = config.CalculateScanDuration(300f);
        float expected = (200f / 38f) + 3f;
        Assert.AreEqual(expected, duration, 1e-3f);
    }

    [Test]
    public void CalculateScanDuration_ZeroOrInvalidRate_HandlesGracefullyWithoutThrowing()
    {
        var config = SensorConfig.CreateDefault(SensorType.Frente);
        config.distanceIncrementRate = 0f;
        float duration = config.CalculateScanDuration(50f);
        Assert.AreEqual(3f, duration, 1e-4f);
    }

    [Test]
    public void SaveAndLoadConfig_RoundTripsJsonCorrectly()
    {
        var original = SensorConfig.CreateDefault(SensorType.Izquierdo);
        original.energyConsumptionPercentage = 75f;
        SensorConfigLoader.SaveConfig(original, tempConfigDir);

        var loaded = SensorConfigLoader.LoadConfig(SensorType.Izquierdo, tempConfigDir);
        Assert.AreEqual(75f, loaded.energyConsumptionPercentage);
        Assert.AreEqual(original.attractionIncreasePercentage, loaded.attractionIncreasePercentage);
    }

    [Test]
    public void LoadConfig_MissingFile_FallsBackToDefaultsWithoutCrashing()
    {
        string emptyDir = Path.Combine(tempConfigDir, "NonExistentSubDir");
        var loaded = SensorConfigLoader.LoadConfig(SensorType.Derecho, emptyDir);
        Assert.IsNotNull(loaded);
        Assert.AreEqual(SensorType.Derecho, loaded.sensorType);
        Assert.AreEqual(10f, loaded.energyConsumptionPercentage);
    }

    [Test]
    public void LoadConfig_CorruptedJson_FallsBackToDefaults()
    {
        string filePath = SensorConfigLoader.GetConfigJsonPath(SensorType.Trasero, tempConfigDir);
        Directory.CreateDirectory(Path.GetDirectoryName(filePath));
        File.WriteAllText(filePath, "{ corrupt json ::: 123 }");

        var loaded = SensorConfigLoader.LoadConfig(SensorType.Trasero, tempConfigDir);
        Assert.IsNotNull(loaded);
        Assert.AreEqual(40f, loaded.energyConsumptionPercentage);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run in Unity Test Runner / EditMode. Expected: Compilation failure because `SensorType`, `SensorConfig`, `SensorConfigLoader` do not exist yet.

- [ ] **Step 3: Implement `SensorType.cs`, `SensorConfig.cs`, and `SensorConfigLoader.cs`**

Implement `SensorType.cs` with the 4 sensor identifiers.
Implement `SensorConfig.cs` with JSON-serializable fields, `CreateDefault(type)` and `CalculateScanDuration()`.
Implement `SensorConfigLoader.cs` with `LoadConfig`, `SaveConfig`, fallback to `CreateDefault` on error/missing, and streaming assets path resolution.
Create the 4 default JSON files in `Assets/StreamingAssets/Config/Sensors/`:
- `SensorIzquierdo.json`
- `SensorFrente.json`
- `SensorDerecho.json`
- `SensorTrasero.json`

- [ ] **Step 4: Run tests to verify they pass**

Run EditMode tests. Expected: All 10 tests green.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Sensors/SensorType.cs Assets/Scripts/Sensors/SensorConfig.cs Assets/Scripts/Sensors/SensorConfigLoader.cs Assets/StreamingAssets/Config/Sensors/*.json Assets/Tests/Editor/SensorConfigTests.cs Assets/StreamingAssets.meta Assets/StreamingAssets/Config.meta Assets/StreamingAssets/Config/Sensors.meta Assets/StreamingAssets/Config/Sensors/*.meta
git commit -m "feat(sensors): add sensor configuration models, json loader and default configs"
```

---

### Task 2: Shared Sensor Core Rules and Lifecycle (`SensorStage`, `RegisteredEffects`, `SensorBase`)

**Files:**
- Create: `Assets/Scripts/Sensors/SensorStage.cs`
- Create: `Assets/Scripts/Sensors/RegisteredEffects.cs`
- Create: `Assets/Scripts/Sensors/SensorBase.cs`
- Test: `Assets/Tests/Editor/SensorBaseTests.cs`

**Interfaces:**
- `public enum SensorStage { Inactive, MinigameInProgress, ExteriorInformation, Completed }`
- `public class RegisteredEffects`
  - `public int scanId;`
  - `public SensorType sensorType;`
  - `public float energyConsumptionPercentage;`
  - `public float energyConsumptionDuration;`
  - `public bool consumptionRegistered;`
  - `public float attractionIncreasePercentage;`
  - `public bool attractionRegistered;`
  - `public float reactionIncreasePercentage;`
  - `public bool reactionRegistered;`
  - `public float attractionAreaModifierPercentage;`
  - `public float attractionAreaDuration;`
  - `public bool attractionAreaRegistered;`
  - Properties: `public bool HasReactionModification => reactionIncreasePercentage > 0f;`, `public bool HasAreaModification => attractionAreaModifierPercentage > 0f;`, `public bool HasAttractionModification => attractionIncreasePercentage > 0f;`, `public bool HasConsumptionModification => energyConsumptionPercentage > 0f;`
- `public abstract class SensorBase : MonoBehaviour`
  - `public abstract SensorType Type { get; }`
  - `public SensorConfig Config { get; set; }`
  - `public SensorStage CurrentStage { get; protected set; }`
  - `public int CurrentScanId { get; protected set; }`
  - `public bool IsScanActive { get; }`
  - `public bool IsMinigameCompleted { get; protected set; }`
  - `public RegisteredEffects CurrentRegisteredEffects { get; protected set; }`
  - `public float CurrentScanElapsedTime { get; protected set; }`
  - `public float TotalScanDuration { get; protected set; }`
  - `public int UpdateCountInCurrentScan { get; protected set; }`
  - `public virtual void Initialize(SensorConfig config = null)`
  - `public virtual bool NotifyMinigameCompleted(float frontDistance = 0f)`
  - `public virtual void TriggerInformationUpdate()`
  - `public virtual void Tick(float deltaTime)`
  - `public virtual void CompleteScan()`
  - `public virtual void CancelScan()`
  - `public virtual void ResetSensor()`

- [ ] **Step 1: Write failing tests for shared sensor rules and lifecycle**

```csharp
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
```

- [ ] **Step 2: Run tests to verify they fail**

Run EditMode tests. Expected: Compilation failure due to missing `SensorStage`, `RegisteredEffects`, `SensorBase`.

- [ ] **Step 3: Implement `SensorStage.cs`, `RegisteredEffects.cs`, and `SensorBase.cs`**

Write `SensorStage.cs` and `RegisteredEffects.cs`.
Implement `SensorBase.cs` with:
- State management (`Inactive`, `ExteriorInformation`, `Completed`).
- Scan ID incrementer on each valid new start.
- `NotifyMinigameCompleted`: guards against active scans, initializes `RegisteredEffects` with config values, sets stage, marks each effect as registered.
- `TriggerInformationUpdate`: increments count for the active scan, guards against inactive state.
- `Tick(deltaTime)`: updates `CurrentScanElapsedTime` and calls `CompleteScan()` when duration reached.
- `CancelScan()` and `ResetSensor()`: cleanly clears state without leaking.

- [ ] **Step 4: Run tests to verify they pass**

Run EditMode tests. Expected: All tests pass.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Sensors/SensorStage.cs Assets/Scripts/Sensors/RegisteredEffects.cs Assets/Scripts/Sensors/SensorBase.cs Assets/Tests/Editor/SensorBaseTests.cs
git commit -m "feat(sensors): implement SensorBase shared lifecycle and uniqueness rules"
```

---

### Task 3: Concrete Sensors and Vehicle Sensor Coordinator

**Files:**
- Create: `Assets/Scripts/Sensors/LeftSensor.cs`
- Create: `Assets/Scripts/Sensors/FrontSensor.cs`
- Create: `Assets/Scripts/Sensors/RightSensor.cs`
- Create: `Assets/Scripts/Sensors/RearSensor.cs`
- Create: `Assets/Scripts/Sensors/VehicleSensorController.cs`
- Test: `Assets/Tests/Editor/VehicleSensorControllerTests.cs`

**Interfaces:**
- `public class LeftSensor : SensorBase` (`override SensorType Type => SensorType.Izquierdo`)
  - Manejo de sus 3 actualizaciones durante los 4 segundos.
- `public class FrontSensor : SensorBase` (`override SensorType Type => SensorType.Frente`)
  - `public float LastDistanceRequested { get; private set; }`
  - `public void RequestImmediateCancelAndReset()`
  - Calcula la duración como `(distancia / ritmo) + additionalDuration`.
- `public class RightSensor : SensorBase` (`override SensorType Type => SensorType.Derecho`)
  - 1 efecto durante 9 segundos.
- `public class RearSensor : SensorBase` (`override SensorType Type => SensorType.Trasero`)
  - Acumulador de tiempo para tasa de refresco a 40 fps (`1f / 40f` s por tick) durante 13 segundos.
- `public class VehicleSensorController : MonoBehaviour`
  - `public LeftSensor LeftSensor { get; }`
  - `public FrontSensor FrontSensor { get; }`
  - `public RightSensor RightSensor { get; }`
  - `public RearSensor RearSensor { get; }`
  - `public SensorBase GetSensor(SensorType type)`
  - `public void Initialize(string configDirectory = null)`
  - En `Awake()` / `Start()`: instancia o asigna los 4 sensores y carga sus configs independientes mediante `SensorConfigLoader`.

- [ ] **Step 1: Write failing tests for concrete sensors and vehicle coordinator**

```csharp
// Assets/Tests/Editor/VehicleSensorControllerTests.cs
using NUnit.Framework;
using System.IO;
using UnityEngine;

public class VehicleSensorControllerTests
{
    private GameObject vehicleGO;
    private VehicleSensorController controller;
    private string tempConfigDir;

    [SetUp]
    public void SetUp()
    {
        tempConfigDir = Path.Combine(Application.temporaryCachePath, "VehicleSensorTest_" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempConfigDir);

        vehicleGO = new GameObject("Vehicle_Sensor_Test");
        controller = vehicleGO.AddComponent<VehicleSensorController>();
        controller.Initialize(tempConfigDir);
    }

    [TearDown]
    public void TearDown()
    {
        if (vehicleGO != null) Object.DestroyImmediate(vehicleGO);
        if (Directory.Exists(tempConfigDir)) Directory.Delete(tempConfigDir, true);
    }

    [Test]
    public void Initialize_CreatesAndConfiguresAllFourSensors()
    {
        Assert.IsNotNull(controller.GetSensor(SensorType.Izquierdo));
        Assert.IsNotNull(controller.GetSensor(SensorType.Frente));
        Assert.IsNotNull(controller.GetSensor(SensorType.Derecho));
        Assert.IsNotNull(controller.GetSensor(SensorType.Trasero));
    }

    // Escenario 2: Configuración independiente (modificar uno no altera los demás)
    [Test]
    public void ModifySingleSensorConfig_DoesNotAffectOtherSensors()
    {
        // Custom config for Left sensor: 50% consumption
        var customLeft = SensorConfig.CreateDefault(SensorType.Izquierdo);
        customLeft.energyConsumptionPercentage = 50f;
        SensorConfigLoader.SaveConfig(customLeft, tempConfigDir);

        var newGO = new GameObject("Vehicle_Second");
        var newCtrl = newGO.AddComponent<VehicleSensorController>();
        newCtrl.Initialize(tempConfigDir);

        Assert.AreEqual(50f, newCtrl.GetSensor(SensorType.Izquierdo).Config.energyConsumptionPercentage);
        Assert.AreEqual(20f, newCtrl.GetSensor(SensorType.Frente).Config.energyConsumptionPercentage);
        Assert.AreEqual(10f, newCtrl.GetSensor(SensorType.Derecho).Config.energyConsumptionPercentage);
        Assert.AreEqual(40f, newCtrl.GetSensor(SensorType.Trasero).Config.energyConsumptionPercentage);

        Object.DestroyImmediate(newGO);
    }

    // Front sensor immediate cancellation and reset
    [Test]
    public void FrontSensor_RequestImmediateCancelAndReset_PreparesForNewScanInstantly()
    {
        var front = (FrontSensor)controller.GetSensor(SensorType.Frente);
        front.NotifyMinigameCompleted(76f); // 2s + 3s = 5s
        Assert.IsTrue(front.IsScanActive);

        front.RequestImmediateCancelAndReset();
        Assert.IsFalse(front.IsScanActive);
        Assert.AreEqual(SensorStage.Inactive, front.CurrentStage);

        bool newStarted = front.NotifyMinigameCompleted(38f);
        Assert.IsTrue(newStarted);
        Assert.AreEqual(2, front.CurrentScanId);
    }

    // Rear sensor 40 fps tick simulation without duplicating effects
    [Test]
    public void RearSensor_TickingAt40Fps_DoesNotDuplicateEffects()
    {
        var rear = (RearSensor)controller.GetSensor(SensorType.Trasero);
        rear.NotifyMinigameCompleted();

        // Simulate 40 frames of 0.025s (1 second)
        for (int i = 0; i < 40; i++)
        {
            rear.Tick(0.025f);
        }

        Assert.AreEqual(40, rear.UpdateCountInCurrentScan);
        Assert.AreEqual(40f, rear.CurrentRegisteredEffects.energyConsumptionPercentage);
        Assert.AreEqual(5f, rear.CurrentRegisteredEffects.attractionIncreasePercentage);
        Assert.AreEqual(2f, rear.CurrentRegisteredEffects.reactionIncreasePercentage);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run EditMode tests. Expected: Failure due to missing sensor classes.

- [ ] **Step 3: Implement concrete sensors and `VehicleSensorController.cs`**

Implement `LeftSensor`, `FrontSensor`, `RightSensor`, `RearSensor` inheriting from `SensorBase`.
Implement `VehicleSensorController`:
- Finds or adds the 4 sensor components.
- Loads configs for each sensor independently via `SensorConfigLoader`.
- Provides `GetSensor(type)` and properties for each sensor.

- [ ] **Step 4: Run tests to verify they pass**

Run EditMode tests. Expected: All tests green.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Sensors/LeftSensor.cs Assets/Scripts/Sensors/FrontSensor.cs Assets/Scripts/Sensors/RightSensor.cs Assets/Scripts/Sensors/RearSensor.cs Assets/Scripts/Sensors/VehicleSensorController.cs Assets/Tests/Editor/VehicleSensorControllerTests.cs
git commit -m "feat(sensors): implement concrete sensor classes and vehicle controller"
```

---

### Task 4: Diagnostic Test View (`SensorDiagnosticView`) and Verification Suite

**Files:**
- Create: `Assets/Scripts/Sensors/SensorDiagnosticView.cs`
- Test: `Assets/Tests/Editor/SensorDiagnosticViewTests.cs`

**Interfaces:**
- `public class SensorDiagnosticView : MonoBehaviour`
  - `public VehicleSensorController SensorController { get; set; }`
  - `public SensorType SelectedSensorType { get; set; }`
  - `public bool IsVisible { get; set; }`
  - `public string GenerateDiagnosticText(SensorType type)`
  - `private void OnGUI()`: Dibuja la ventana textual legible con selector de sensor, parámetros cargados, escaneo activo, etapa, efectos registrados (indicando explícitamente "Registrado para S3-02 — No aplicado al juego"), y botones de prueba (Completar Minijuego, Tick actualización, Cancelar, Reset).

- [ ] **Step 1: Write failing tests for diagnostic view text generation**

```csharp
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
```

- [ ] **Step 2: Run tests to verify they fail**

Run EditMode tests. Expected: Failure due to missing `SensorDiagnosticView`.

- [ ] **Step 3: Implement `SensorDiagnosticView.cs`**

Implement `SensorDiagnosticView`:
- Method `GenerateDiagnosticText(SensorType type)` formatting all required fields from Spec §5.1, §5.2.
- `OnGUI()` rendering the window, sensor tabs (`Izquierdo`, `Frente`, `Derecho`, `Trasero`), toggle shortcut (e.g. key `8` or `F8`), and interactive test buttons allowing QA testers to trigger minigame completion, information updates, cancellation, and resets directly from Play Mode.

- [ ] **Step 4: Run tests to verify they pass**

Run EditMode tests. Expected: All tests pass.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Sensors/SensorDiagnosticView.cs Assets/Tests/Editor/SensorDiagnosticViewTests.cs
git commit -m "feat(sensors): implement textual diagnostic test view and verification suite"
```

---

## Verification Plan

### Automated Tests
Run via Unity Test Runner → Edit Mode (or via Unity batchmode when Editor instance is unlocked):
- `SensorConfigTests` (10 tests): default values, JSON serialization, independent loading, fallback on missing/corrupted files, Front sensor formula.
- `SensorBaseTests` (9 tests): common sequence, minigame gate, non-duplicated effects across updates, independent durations, expiration & new use, cancellation, safe no-ops, zero-percentage flags.
- `VehicleSensorControllerTests` (4 tests): multi-sensor initialization, independent config isolation (modifying one does not touch others), Front cancel & reset, Rear 40 fps tick accumulation.
- `SensorDiagnosticViewTests` (3 tests): textual diagnostic readout, registered effects notice, zero-value clear identification.

Total: 26+ automated EditMode tests covering all 8 acceptance criteria scenarios and 5 review focus edge cases.

### Manual Verification
1. **Verificación de archivos JSON externos:**
   - Navegar a `Assets/StreamingAssets/Config/Sensors/`.
   - Modificar `SensorIzquierdo.json` con un editor externo (ej. cambiar `energyConsumptionPercentage` a `80`).
   - Iniciar Play Mode en Unity.
   - En la vista de diagnóstico (`SensorDiagnosticView`), verificar que el Sensor Izquierdo muestra `80%` y que los demás sensores mantienen sus valores originales.
2. **Prueba interactiva del ciclo de vida en Play Mode:**
   - Presionar "Completar Minijuego" en la ventana de diagnóstico.
   - Observar que el estado pasa a `ExteriorInformation` con `Escaneo ID: 1`.
   - Presionar "Actualizar Información" varias veces: verificar que el contador de actualizaciones sube pero los efectos no se vuelven a registrar ni a duplicar.
   - Verificar la leyenda: `"AVISO: Efectos registrados para S3-02. Ningún valor ha sido descontado ni aplicado al juego real."`
   - Probar la cancelación en el Sensor Frente: presionar "Cancelar y reiniciar", verificar que vuelve al estado inicial inmediatamente listo para otro uso.
