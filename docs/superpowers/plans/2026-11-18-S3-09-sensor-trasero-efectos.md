# S3-09 — Sensor Trasero: marcador del monstruo, actualización continua y efectos — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Conectar el `RearSensor` con la escena de pruebas de modo que, al resolverse el minijuego de S3-08, el marcador azul ya visible siga al monstruo simulado en tiempo real durante 13 s, el sensor vuelva automáticamente al estado inicial al terminar, y los efectos de energía, atención y reacción definidos en el GDD 16.8.3 se apliquen a través del `SensorEffectsManager` ya existente.

**Architecture:**

- `RearSensor` (ya existe): ciclo de vida de 13 s y 40 fps de actualizaciones discretas ya implementados en S3-01. No requiere cambios de lógica.
- `RearSensorScreenView` (ya existe): el marcador azul se actualiza en cada `LateUpdate` usando `IsMapVisible`, que ya es verdadero mientras `IsScanActive`. La pantalla solo necesita que el sensor esté conectado a la pantalla (`SensorScreen`) y que el monstruo simulado esté en la escena. No requiere cambios de lógica.
- `SensorEffectsManager` (ya existe): aplica energía, atención, reacción y área en cuanto `ScanEffectsRegistered` se emite. Los valores del Sensor Trasero ya están en `SensorConfig.CreateDefault(SensorType.Trasero)`. No requiere cambios de lógica.
- **Lo que falta es integración en la escena de pruebas:** el monstruo simulado necesita moverse lentamente por la zona trasera, y debe existir un test de efectos específico del Trasero que verifique los cuatro efectos juntos con los valores exactos del GDD.

**Tech Stack:** Unity 6 (6000.0.83f1), C#, NUnit (EditMode), `ProvisionalRearMonster` (ya existe), `SensorEffectsManager` (ya existe), `SensorConfig.CreateDefault` (ya existe).

**Spec:** HU S3-09 (Épica M-03), GDD 16.8.3 — Sensor Trasero. Rama `feature/S3-09-sensor-trasero-efectos`, base `main`.

## Global Constraints

- El sensor vuelve a `SensorStage.Inactive` exactamente al alcanzar `scanDuration = 13 s`; lo hace `SensorBase.Tick` → `CompleteScan`, que ya está implementado. No se agrega ningún temporizador propio.
- Los efectos se aplican **una única vez** por escaneo: `ScanEffectsRegistered` se emite en `NotifyMinigameCompleted`; `SensorEffectsManager.ApplyScanEffects` lo idempotentiza con el `HashSet`. No se reaplican en las 40 actualizaciones por segundo.
- **Consumo de energía:** 40 % del Ratio de consumo actual durante 3 s.
- **Atracción:** se agrega una única vez `Mathf.RoundToInt(currentAttractionAmount × 5 / 100)` a la cantidad actual; puede superar el máximo propio.
- **Reacción:** se agrega una única vez `Mathf.RoundToInt(currentReaction × 2 / 100)` a los `ProvisionalInterested` dentro del Área de Atracción.
- **Área de Atracción:** se aumenta 100 % durante 10 s y vuelve sola a la normalidad.
- El monstruo simulado (`ProvisionalRearMonster`) es una esfera sin collider, sin IA y sin efectos. Se mueve despacio en la zona trasera solo para que el marcador azul se vea en movimiento; **no** implementa persecución ni IA real (eso es un sprint posterior).
- El movimiento del monstruo no tiene impacto en el gameplay de este sprint; es solo para verificar visualmente el marcador.
- La escena de pruebas (`SampleScene` / `CabinTestRig`) ya crea el monstruo en `ProvisionalRearMonster.Build`; en S3-09 solo se le agrega movimiento.
- No se toca `RearSensor`, `SensorEffectsManager`, `SensorBase`, `RearSensorScreenView` ni ningún sistema de efectos.
- Todo el código nuevo vive en `Assets/Scripts/Debug/` (movimiento del monstruo) y `Assets/Tests/Editor/` (pruebas de efectos). Se mantiene el estilo de las pruebas existentes.

## Review Focus

1. **Efectos aplicados más de una vez:** las 40 actualizaciones de 40 fps no deben disparar `ScanEffectsRegistered` de nuevo ni replicar energía, atención o reacción. Test: `RearScan_AppliesAllFourEffects_ExactlyOnce`.
2. **Sensor que no vuelve al estado inicial:** al pasar 13 s exactos, `IsScanActive` debe ser `false` y el mapa debe desaparecer. Test: `RearScan_ReturnsToInactive_After13Seconds`.
3. **Marcador visible antes y oculto después de los 13 s:** el marcador azul debe desaparecer cuando `IsScanActive` es `false`, independientemente de la posición del monstruo. Test: `RearScan_HidesMonsterMarker_WhenScanEnds` (ya existe en `RearSensorScreenViewTests`; se añade el Tick de 13 s explícito aquí si no cubre exactamente la frontera).
4. **Área de Atracción que no expira sola:** `ProvisionalEnvironmentAttention.Tick` ya la descuenta, pero si `SensorEffectsManager.Tick` no se llama externamente, el área nunca expira en tests. Test: `RearScan_AttractionArea_ExpiresAfter10Seconds`.
5. **Monstruo fuera del área trasera que muestra el marcador:** `RearSensorScreenView.DrawMonster` ya filtra por `IsInCoverage`; el test debe confirmar que el marcador permanece oculto si el monstruo pasa a la zona delantera. Test: `RearScan_MonsterMarker_HiddenWhenMonsterLeavesRearFan` (ya cubierto en `RearSensorScreenViewTests`; se anota aquí para que el revisor lo compruebe).

---

## Contexto de partida

- **S3-08 ya aporta:** `RearSensorMinigame`, `RearSensorScreenView`, `RearTerrainScanner`, `RearSensorMonster`, `ProvisionalRearMonster`. El minijuego, el mapa del terreno y el marcador azul ya funcionan.
- **S3-02 ya aporta:** `SensorEffectsManager`, `IVehicleEnergySource`, `IEnvironmentAttention`, `IEnemyReaction` y los provisionales. Los efectos del Trasero ya se aplican correctamente cuando se llama a `NotifyMinigameCompleted`; existe el test `RearScanUpdatingAt40Fps_AppliesEffectsOnce` que lo verifica.
- **Lo que S3-09 añade:**
  1. Un componente de movimiento para el monstruo simulado (`RearMonsterMover`) que lo mueve lentamente en la zona trasera, para que el marcador se vea en movimiento durante los 13 s.
  2. Un archivo de prueba dedicado (`RearSensorEffectsTests.cs`) que verifica los cuatro efectos del Sensor Trasero con los valores exactos del GDD, el retorno automático a Inactive y la idempotencia de los efectos ante las 40 actualizaciones.

## File Structure

| Archivo | Acción | Responsabilidad |
|---|---|---|
| `Assets/Scripts/Debug/RearMonsterMover.cs` | Crear | Mueve el monstruo simulado despacio hacia adelante y atrás en la zona trasera del vehículo, para que el marcador azul se vea en movimiento durante el escaneo. |
| `Assets/Scripts/Debug/ProvisionalRearMonster.cs` | Modificar | Agregar `RearMonsterMover` al GameObject del monstruo en `Build`. |
| `Assets/Tests/Editor/RearSensorEffectsTests.cs` | Crear | Pruebas EditMode que verifican los cuatro efectos del Sensor Trasero con valores exactos del GDD, la vuelta a Inactive a los 13 s y la idempotencia ante 40 actualizaciones. |

---

## Task 1: Pruebas de efectos del Sensor Trasero (TDD primero)

**Files:**
- Create: `Assets/Tests/Editor/RearSensorEffectsTests.cs`

**Interfaces:**
- Consumes: `SensorEffectsManager.Bind(sensors, energy, attention, reaction)`, `SensorBase.NotifyMinigameCompleted()`, `SensorBase.Tick(float)`, `SensorEffectsManager.Tick(float)`, `SensorBase.IsScanActive`, `SensorConfig.CreateDefault(SensorType.Trasero)` → `energyConsumptionPercentage=40`, `energyConsumptionDuration=3`, `attractionIncreasePercentage=5`, `reactionIncreasePercentage=2`, `attractionAreaModifierPercentage=100`, `attractionAreaDuration=10`, `scanDuration=13`, `updateFrequencyFps=40`. `FakeEnergySource`, `FakeAttention`, `FakeReaction` (de `SensorEffectsTestDoubles.cs`).
- Produces: archivo de pruebas listo para ejecutarse; usado por los siguientes pasos para confirmar que el código existente ya cubre los efectos.

- [ ] **Step 1: Escribir la clase de prueba con SetUp/TearDown**

```csharp
// Assets/Tests/Editor/RearSensorEffectsTests.cs
using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public class RearSensorEffectsTests
{
    private const float Tolerance = 1e-3f;

    private string tempConfigDir;
    private GameObject vehicleGO;
    private VehicleSensorController sensors;
    private SensorEffectsManager manager;
    private FakeEnergySource energy;
    private FakeAttention attention;
    private FakeReaction reaction;

    [SetUp]
    public void SetUp()
    {
        tempConfigDir = Path.Combine(Application.temporaryCachePath,
            "RearEffectsTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempConfigDir);
        foreach (SensorType type in Enum.GetValues(typeof(SensorType)))
            SensorConfigLoader.SaveConfig(SensorConfig.CreateDefault(type), tempConfigDir);

        vehicleGO = new GameObject("Vehicle_RearEffects_Test");
        sensors = vehicleGO.AddComponent<VehicleSensorController>();
        sensors.Initialize(tempConfigDir);

        energy = new FakeEnergySource();
        attention = new FakeAttention();
        reaction = new FakeReaction();

        manager = vehicleGO.AddComponent<SensorEffectsManager>();
        manager.LogImpacts = false;
        manager.Bind(sensors, energy, attention, reaction);
    }

    [TearDown]
    public void TearDown()
    {
        if (vehicleGO != null) Object.DestroyImmediate(vehicleGO);
        if (Directory.Exists(tempConfigDir)) Directory.Delete(tempConfigDir, true);
    }
}
```

- [ ] **Step 2: Escribir el test `RearScan_AppliesAllFourEffects_ExactlyOnce`**

```csharp
[Test]
public void RearScan_AppliesAllFourEffects_ExactlyOnce()
{
    // Arrange: ratio base 3 u/s → 40% × 3 = 1.2 u/s durante 3 s = 3.6 u
    energy.CurrentConsumptionRatio = 3f;
    energy.CurrentEnergy = 1000f;

    var rear = sensors.GetSensor(SensorType.Trasero);
    Assert.IsTrue(rear.NotifyMinigameCompleted());

    // Act: 40 actualizaciones de 40 fps (1 segundo) + el manager consume energía
    for (int i = 0; i < 40; i++)
    {
        rear.Tick(0.025f);
        manager.Tick(0.025f);
    }

    // Assert efectos registrados una sola vez
    Assert.AreEqual(1, manager.AppliedScanCount);
    // Atracción: +5 % de currentAttractionAmount (100 por defecto en FakeAttention)
    Assert.AreEqual(1, attention.AttractionIncreases.Count, "Solo una llamada a IncreaseAttraction");
    Assert.AreEqual(5f, attention.AttractionIncreases[0], Tolerance);
    // Reacción: +2 %
    Assert.AreEqual(1, reaction.ReactionIncreases.Count, "Solo una llamada a IncreaseReaction");
    Assert.AreEqual(2f, reaction.ReactionIncreases[0], Tolerance);
    // Área de Atracción: +100 % durante 10 s
    Assert.AreEqual(1, attention.AreaModifications.Count, "Solo una modificación de Área");
    Assert.AreEqual(100f, attention.AreaModifications[0].percentage, Tolerance);
    Assert.AreEqual(10f, attention.AreaModifications[0].duration, Tolerance);
    // Energía: 40 % × 3 u/s × 1 s consumido (aún quedan 2 s de los 3)
    Assert.AreEqual(996.8f, energy.CurrentEnergy, Tolerance);
}
```

- [ ] **Step 3: Escribir el test `RearScan_EnergyConsumption_FullThreeSeconds`**

```csharp
[Test]
public void RearScan_EnergyConsumption_FullThreeSeconds()
{
    energy.CurrentConsumptionRatio = 3f;
    energy.CurrentEnergy = 1000f;

    sensors.GetSensor(SensorType.Trasero).NotifyMinigameCompleted();

    // Consumir los 3 s completos
    manager.Tick(20f);

    var impact = manager.GetLastImpact(SensorType.Trasero);
    Assert.AreEqual(3.6f, impact.EnergyConsumed, Tolerance);   // 40% × 3 u/s × 3 s
    Assert.AreEqual(996.4f, energy.CurrentEnergy, Tolerance);
    Assert.IsFalse(impact.IsConsuming);
}
```

- [ ] **Step 4: Escribir el test `RearScan_ReturnsToInactive_After13Seconds`**

```csharp
[Test]
public void RearScan_ReturnsToInactive_After13Seconds()
{
    var rear = sensors.GetSensor(SensorType.Trasero);
    rear.NotifyMinigameCompleted();
    Assert.IsTrue(rear.IsScanActive);

    // Tick de exactamente 13 s
    rear.Tick(13f);

    Assert.IsFalse(rear.IsScanActive, "El sensor debe volver a Inactive al cumplirse 13 s");
}
```

- [ ] **Step 5: Escribir el test `RearScan_AttractionArea_ExpiresAfter10Seconds`**

```csharp
[Test]
public void RearScan_AttractionArea_ExpiresAfter10Seconds()
{
    var provisionalAttention = vehicleGO.AddComponent<ProvisionalEnvironmentAttention>();
    provisionalAttention.Configure(100, 100, 20f);
    manager.Bind(sensors, energy, provisionalAttention, reaction);

    sensors.GetSensor(SensorType.Trasero).NotifyMinigameCompleted();

    // Antes de los 10 s el área está expandida (20 m × 2 = 40 m)
    Assert.AreEqual(40f, provisionalAttention.CurrentAttractionRadius, Tolerance);

    provisionalAttention.Tick(10f);

    // Después de los 10 s el área vuelve al radio base
    Assert.AreEqual(20f, provisionalAttention.CurrentAttractionRadius, Tolerance);
    Assert.AreEqual(0, provisionalAttention.ActiveAreaModifierCount);
}
```

- [ ] **Step 6: Escribir el test `RearScan_40FpsUpdates_DoNotReapplyEffects`**

```csharp
[Test]
public void RearScan_40FpsUpdates_DoNotReapplyEffects()
{
    var rear = sensors.GetSensor(SensorType.Trasero);
    rear.NotifyMinigameCompleted();

    // 520 ticks de 0.025 s = 13 s completos (520 actualizaciones de 40 fps)
    for (int i = 0; i < 520; i++)
    {
        rear.Tick(0.025f);
        manager.Tick(0.025f);
    }

    Assert.AreEqual(1, manager.AppliedScanCount);
    Assert.AreEqual(1, attention.AttractionIncreases.Count);
    Assert.AreEqual(1, reaction.ReactionIncreases.Count);
    Assert.AreEqual(1, attention.AreaModifications.Count);
    Assert.IsFalse(rear.IsScanActive, "El sensor volvió a Inactive al cumplirse 13 s");
}
```

- [ ] **Step 7: Ejecutar los tests para confirmar que pasan con el código existente**

```
Unity Test Runner → EditMode → RearSensorEffectsTests → Run All
```

Resultado esperado: **todos pasan** (el código de S3-01 y S3-02 ya implementa la lógica).

Si alguno falla, leer el mensaje de error antes de continuar. No tocar código de producción en este paso.

- [ ] **Step 8: Commit**

```bash
git add Assets/Tests/Editor/RearSensorEffectsTests.cs
git add Assets/Tests/Editor/RearSensorEffectsTests.cs.meta
git commit -m "test(S3-09): pruebas de efectos del Sensor Trasero — energía, atención, reacción y área"
```

---

## Task 2: Movimiento del monstruo simulado

**Files:**
- Create: `Assets/Scripts/Debug/RearMonsterMover.cs`
- Modify: `Assets/Scripts/Debug/ProvisionalRearMonster.cs`

**Interfaces:**
- Consumes: `GameObject.transform.position` del monstruo. El centro de movimiento se fija en `Build` a partir de la posición inicial del monstruo.
- Produces: `RearMonsterMover` — componente que oscila el monstruo hacia adelante y atrás (eje `-Z` local del vehículo) con amplitud y velocidad configurables. `ProvisionalRearMonster.Build` lo agrega al monstruo.

> [!NOTE]
> El movimiento es provisional y tiene el único objetivo de verificar visualmente que el marcador azul sigue al monstruo durante los 13 s. No modela persecución, ni IA, ni pathfinding. El monstruo definitivo de un sprint posterior compartirá el componente `RearSensorMonster` pero no este mover.

- [ ] **Step 1: Escribir la prueba que verifica que `Build` agrega el mover**

Añadir al final de `RearSensorScreenViewTests.cs`:

```csharp
[Test]
public void ProvisionalRearMonster_HasRearMonsterMover()
{
    var vehicle = new GameObject("Vehicle_Mover_Test");
    vehicle.transform.position = new Vector3(300f, 0f, 0f);

    GameObject monster = ProvisionalRearMonster.Build(vehicle.transform);

    Assert.IsNotNull(monster.GetComponent<RearMonsterMover>(),
        "Build debe agregar RearMonsterMover al monstruo provisional");

    Object.DestroyImmediate(monster);
    Object.DestroyImmediate(vehicle);
}
```

- [ ] **Step 2: Ejecutar el test para confirmar que falla**

```
Unity Test Runner → EditMode → ProvisionalRearMonster_HasRearMonsterMover → Run
```

Resultado esperado: **FAIL** — `RearMonsterMover` no existe aún.

- [ ] **Step 3: Implementar `RearMonsterMover` en `Assets/Scripts/Debug/RearMonsterMover.cs`**

Firma del componente:

```csharp
/// <summary>
/// Solo para pruebas: oscila el monstruo provisional a lo largo del eje -Z del mundo
/// (zona trasera del vehículo) para que el marcador azul del Sensor Trasero se vea en
/// movimiento durante el escaneo. Se puede eliminar cuando exista el monstruo definitivo.
/// </summary>
public class RearMonsterMover : MonoBehaviour
{
    // Centro de oscilación (posición inicial cuando Build lo crea).
    public Vector3 Center { get; set; }

    // Amplitud de la oscilación (metros). Por defecto 8 m.
    public float Amplitude { get; set; } = 8f;

    // Velocidad (m/s) de la oscilación. Por defecto 2 m/s.
    public float Speed { get; set; } = 2f;

    // Fase inicial (radianes); permite desfasar varios monstruos. Por defecto 0.
    public float Phase { get; set; }
}
```

La implementación de `Update` usa `Mathf.Sin` sobre `Time.time * (Speed / Amplitude) + Phase` para calcular el desplazamiento en el eje `-Z` y actualiza `transform.position` sumando el desplazamiento al `Center`.

- [ ] **Step 4: Modificar `ProvisionalRearMonster.Build` para agregar `RearMonsterMover`**

Localizar en `ProvisionalRearMonster.cs` la línea `monster.AddComponent<RearSensorMonster>();`. Justo después, agregar:

```csharp
var mover = monster.AddComponent<RearMonsterMover>();
mover.Center = monster.transform.position;
mover.Amplitude = 8f;
mover.Speed = 2f;
```

- [ ] **Step 5: Ejecutar el test para confirmar que pasa**

```
Unity Test Runner → EditMode → ProvisionalRearMonster_HasRearMonsterMover → Run
```

Resultado esperado: **PASS**.

- [ ] **Step 6: Ejecutar todos los tests existentes para confirmar que no hay regresiones**

```
Unity Test Runner → EditMode → Run All
```

Resultado esperado: **todos pasan**.

- [ ] **Step 7: Commit**

```bash
git add Assets/Scripts/Debug/RearMonsterMover.cs
git add Assets/Scripts/Debug/RearMonsterMover.cs.meta
git add Assets/Scripts/Debug/ProvisionalRearMonster.cs
git commit -m "feat(S3-09): RearMonsterMover — monstruo simulado oscila en zona trasera"
```

---

## Task 3: Verificación en Play Mode y cierre del sprint

**Files:**
- Ninguno nuevo. Esta tarea es de verificación manual y documentación.

**Interfaces:**
- Consumes: `SampleScene` con `CabinTestRig`, `ProvisionalRearMonster`, `SensorEffectsManager`, `VehicleEnergyController`, `ProvisionalEnvironmentAttention`, `ProvisionalEnemyReaction`.
- Produces: confirmación manual de que los cinco criterios de aceptación de la HU se cumplen en Play Mode.

> [!IMPORTANT]
> Esta tarea no produce código. Es el gate de aceptación antes del PR.

- [ ] **Step 1: Abrir `SampleScene` y entrar en Play Mode**

Verificar que `CabinTestRig` crea el monstruo provisional detrás del vehículo con `RearMonsterMover`.

- [ ] **Step 2: Escenario 1 — Marcador del monstruo**

Iniciar el Sensor Trasero (resolver el minijuego 1 → 2 → 3).
Confirmar que aparece el marcador azul en la posición del monstruo mientras el monstruo está dentro del abanico trasero.

- [ ] **Step 3: Escenario 2 — Actualización continua**

Dejar correr los 13 s.
Confirmar que el marcador azul sigue al monstruo que oscila con `RearMonsterMover`.
Confirmar que al cumplirse los 13 s el mapa desaparece y el sensor vuelve al estado inicial (el minijuego puede volver a iniciarse).

- [ ] **Step 4: Escenario 3 — Consumo de energía**

Observar en el `SensorDiagnosticView` o en la consola (`logImpacts = true`) que la energía desciende durante 3 s al activar el sensor.

- [ ] **Step 5: Escenario 4 — Atención y reacción del entorno**

Observar en la consola que `SensorEffectsManager` registra: `atención +5`, `reacción +2 %`, `área +100 % por 10 s`.

- [ ] **Step 6: Escenario 5 — Monstruo simulado**

Confirmar que el monstruo que se mueve por la zona trasera es la esfera azul sin collider de `ProvisionalRearMonster`.

- [ ] **Step 7: Ejecutar todos los tests en modo Edit para el commit final**

```
Unity Test Runner → EditMode → Run All
```

Resultado esperado: **todos pasan**.

- [ ] **Step 8: Commit final y push**

```bash
git add .
git commit -m "feat(S3-09): sensor trasero — marcador en tiempo real, retorno automático y efectos GDD 16.8.3"
git push origin feature/S3-09-sensor-trasero-efectos
```

---

## Resumen de archivos

| Archivo | Acción |
|---|---|
| `Assets/Scripts/Debug/RearMonsterMover.cs` | **Crear** |
| `Assets/Scripts/Debug/ProvisionalRearMonster.cs` | **Modificar** (agregar `RearMonsterMover` en `Build`) |
| `Assets/Tests/Editor/RearSensorEffectsTests.cs` | **Crear** |
| `Assets/Tests/Editor/RearSensorScreenViewTests.cs` | **Modificar** (agregar `ProvisionalRearMonster_HasRearMonsterMover`) |
