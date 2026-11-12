# S3-05 — Sensor Frente: duración del trazado, cancelación y efectos — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Que el resultado del Sensor Frente permanezca visible 3 s tras terminar de dibujarse, se pueda descartar con una nueva pulsación del mismo botón y que cada activación válida aplique una sola vez el consumo del 20 % del Ratio durante 1 s y el incremento redondeado del 2 % de la Cantidad de Atracción actual, sin tocar Reacción ni Área de Atracción.

**Architecture:** `FrontSensorMinigame` conserva el trazado terminado y lleva el temporizador de permanencia (`additionalDuration`, 3 s) que arranca cuando ambas líneas dejaron de dibujarse; al expirar borra el trazado y completa el escaneo. `FrontSensor.NotifyMinigameCompleted` siembra `CurrentScanElapsedTime` con el tiempo que ya duró el dibujo, de modo que la duración total de S3-01 (`distancia / ritmo + 3 s`) termina exactamente 3 s después de soltar. La cancelación reutiliza el mismo botón: una pulsación con el resultado visible llama a `FrontSensor.RequestImmediateCancelAndReset` y abre un intento nuevo; los efectos siguen aplicándose una sola vez por escaneo desde `SensorEffectsManager`, y el contrato de atención se precisa para calcular el 2 % sobre la Cantidad actual y devolver el entero aplicado.

**Tech Stack:** Unity 6 (6000.0.83f1), C#, NUnit (EditMode), Input System, `SensorEffectsManager` y sus puertos (`IVehicleEnergySource`, `IEnvironmentAttention`, `IEnemyReaction`).

**Spec:** `docs/superpowers/specs/2026-11-12-S3-05-sensor-frente.md` — HU S3-05 (Épica M-03), GDD 16.8.3. Rama `feature/S3-05-sensor-frente-efectos`, base `origin/main` (incluye S3-04 fusionada).

## Global Constraints

- Las condiciones de éxito del minijuego, la detección de obstáculos, las líneas, las hitboxes y las marcas de S3-04 no se modifican; solo se añade el estado de presentación necesario para la permanencia y la cancelación.
- La permanencia adicional es de **3 s** y sale de `SensorConfig.additionalDuration` (JSON del Sensor Frente = 3.0). Si la configuración no está disponible, se usa 3 s.
- Los 3 s empiezan cuando **ambas** líneas terminaron de dibujarse, no al iniciar el escaneo ni cuando la primera línea se detiene en un obstáculo.
- Al cumplirse los 3 s: se borra el resultado, el sensor vuelve a `Inactive` y **no** se inicia otro escaneo por sí solo.
- Cancelar no tiene coste propio, no añade Atracción, no devuelve energía ya consumida y no interrumpe un consumo de 1 s ya activado.
- Una nueva pulsación cancela y deja un intento nuevo disponible; por sí sola **no** produce un escaneo válido: hay que completar el minijuego.
- El consumo energético es **20 % del Ratio de consumo actual durante 1 s** (con 3 u/s: 0.6 u/s × 1 s = 0.6 u). Es aditivo, nunca baja la energía de 0 y no se extiende por el trazado ni por los 3 s.
- El incremento de Atracción es **2 % de la Cantidad de Atracción actual, redondeado con `Mathf.RoundToInt`** (redondeo al entero par más cercano en los .5). Se aplica una sola vez por activación válida.
- El incremento de Atracción modifica la cantidad actual y **no** el máximo propio; puede superarlo. No se tocan los límites globales ni la autorregulación del sistema de Atracción (S4).
- Reacción y Área de Atracción del Frente son **0 %**: no se llama a `IEnemyReaction.IncreaseReaction` ni a `IEnvironmentAttention.ModifyAttractionArea`.
- No se añaden botones, controles de teclado, historial, contadores, avisos, sonidos, animaciones ni indicadores nuevos.
- Los cambios de comportamiento se limitan al Sensor Frente y a la interpretación del porcentaje de Atracción en la capa de atención; las clases de los demás sensores no se tocan.
- Todo el código nuevo va en `Assets/Scripts/Sensors/` y las pruebas en `Assets/Tests/Editor/`.

## Review Focus

1. **Temporizador viejo que borra la utilización nueva:** cancelar a los 2.9 s y empezar a trazar otra vez no debe hacer que el temporizador anterior borre el trazado nuevo ni complete el sensor mientras el nuevo intento sigue. (Test: `OldResultTimer_CannotClearTheNewAttempt`.)
2. **Inicio del conteo en el momento equivocado:** con una línea bloqueada a los 50 m y la otra todavía trazando, el resultado no debe existir ni contar hasta que se suelte el botón y ambas líneas terminen. (Test: `ResultHold_StartsWhenBothLinesFinish_NotWhenTheFirstLineStops`.)
3. **Consumo de energía prolongado o reembolsado:** los 0.6 u se descuentan en 1 s y no siguen durante los 3 s de lectura; cancelar después no los devuelve. (Tests: `FrontEnergyConsumption_IsNotExtendedByTheThreeSecondHold`, `CancellingAfterActivation_DoesNotRefundEnergyNorAttraction`.)
4. **Atracción duplicada o sin redondear:** el 2 % se aplica una sola vez por activación, se redondea sobre la Cantidad actual y puede dejar la cantidad por encima del máximo sin cambiar el máximo. (Tests: `ValidFrontActivation_AddsRoundedTwoPercentOfTheCurrentAttractionOnce`, `ProvisionalAttention_CanExceedTheMaximumWithoutChangingIt`.)
5. **Pulsación de cancelación que “regala” un escaneo:** cancelar y soltar sin mantener el botón no debe iniciar escaneo ni aplicar efectos; hace falta completar el minijuego de nuevo. (Test: `CancelPressWithoutCompletingTheMinigame_DoesNotSolve`.)

---

## Contexto de partida (S3-04, S3-02, S3-01)

- **S3-04:** `FrontSensorMinigame` dibuja las dos líneas mientras se mantiene pulsado el botón. Al soltar (o al llegar a 200 m) `FinishTrace()` completa las líneas, pone `IsActive = false` y emite `Solved(distancia)`. El trazado queda visible porque no se resetea; hoy desaparece cuando `SensorScreen` inicia otro intento al terminar el escaneo.
- **S3-03:** `SensorScreen.HandleMinigameSolved` solo actúa si la pantalla está enfocada; llama a `FrontSensor.NotifyMinigameCompleted(distancia)`.
- **S3-02:** `SensorEffectsManager` se suscribe a `SensorBase.ScanEffectsRegistered`, aplica los efectos una sola vez por `(sensorType, scanId)` y descuenta el consumo con su propio `Tick`.
- **S3-01:** `SensorConfig.CalculateScanDuration(distancia)` = `distancia / distanceIncrementRate + additionalDuration`. Con 76 m: `2 s + 3 s = 5 s`.
- **Decisión de reloj:** como el trazado ya se dibujó durante el sostenimiento, al completar el minijuego se descuenta ese tiempo del reloj del escaneo (`CurrentScanElapsedTime = TotalScanDuration − additionalDuration`). Así la duración total de S3-01 se conserva y al resultado le quedan exactamente los 3 s de lectura.
- **Decisión de redondeo (aclarada en la solicitud):** el incremento es `Mathf.RoundToInt(CantidadActual × 2 / 100)`. Con 50 → 1; con 100 → 2; con 75 → 2 (1.5 redondeado a par); con 25 → 0 (0.5 redondeado a par). El máximo propio no se modifica ni se usa para recortar.

## File Structure

| Path | Acción | Responsabilidad |
|---|---|---|
| `Assets/Scripts/Sensors/FrontSensorMinigame.cs` | Modify | Estado `IsResultVisible`, temporizador de 3 s, limpieza al expirar, cancelación por nueva pulsación y finalización del escaneo. |
| `Assets/Scripts/Sensors/FrontSensor.cs` | Modify | Sembrar `CurrentScanElapsedTime` con el tiempo de dibujo al completar el minijuego. |
| `Assets/Scripts/Sensors/IEnvironmentAttention.cs` | Modify | `IncreaseAttraction` devuelve el incremento aplicado (entero) y documenta el redondeo y el máximo. |
| `Assets/Scripts/Sensors/ProvisionalEnvironmentAttention.cs` | Modify | Cantidad actual/máximo propio, cálculo del 2 % redondeado y acumulación del incremento aplicado. |
| `Assets/Scripts/Sensors/SensorEffectsManager.cs` | Modify | Registrar el incremento devuelto por el puerto de atención (no el porcentaje configurado). |
| `Assets/Scripts/Sensors/SensorImpactRecord.cs` | Modify | Documentar `AttractionAdded` como incremento aplicado en puntos. |
| `Assets/Tests/Editor/FrontSensorMinigameTests.cs` | Modify | Pruebas de permanencia, limpieza, cancelación y protección del intento nuevo. |
| `Assets/Tests/Editor/FrontSensorEffectsTests.cs` | Create | Pruebas de energía, Atracción, Reacción/Área y cancelación con el minijuego real. |
| `Assets/Tests/Editor/SensorEffectsTestDoubles.cs` | Modify | Adaptar `FakeAttention` y `DefinitiveAttentionStub` a `int IncreaseAttraction(...)`. |
| `Assets/Tests/Editor/SensorEffectsManagerTests.cs` | Modify | Pruebas del redondeo y del máximo en `ProvisionalEnvironmentAttention`; ajustar la expectativa del total si cambia. |

No se modifica `FrontSensorScreenView.cs`: sigue leyendo `LeftTrace`/`RightTrace` y limpia puntos y marcas en cuanto `ResetTraces()` deja los resultados en `None`.

---

### Task 1: Permanencia de 3 s y regreso al estado inicial

**Files:**
- Modify: `Assets/Scripts/Sensors/FrontSensorMinigame.cs`
- Modify: `Assets/Scripts/Sensors/FrontSensor.cs`
- Test: `Assets/Tests/Editor/FrontSensorMinigameTests.cs`

**Interfaces:**
- Consumes: `FrontSensorMinigame.Solved`, `LeftTrace`/`RightTrace`, `SensorConfig.additionalDuration`, `SensorScreen.Sensor`, `FrontSensor.NotifyMinigameCompleted`, `SensorBase.CurrentScanElapsedTime`, `SensorBase.TotalScanDuration`.
- Produces:
  - `public bool FrontSensorMinigame.IsResultVisible { get; }`
  - `public float FrontSensorMinigame.ResultHoldDuration { get; }` — `additionalDuration` (3 s con el JSON del Frente) o 3 s si no hay configuración.
  - `FrontSensorMinigame.Tick(float)` avanza la permanencia cuando el resultado está visible y no se está sosteniendo el botón.
  - `FrontSensor.NotifyMinigameCompleted(float)` deja `CurrentScanElapsedTime = TotalScanDuration − additionalDuration` (acotado a `[0, TotalScanDuration]`).

- [ ] **Step 1: Escribir las pruebas que fallan**

Añadir al final de `FrontSensorMinigameTests.cs`, en una región `// ── S3-05: permanencia del resultado ──`, estas pruebas. Reutilizar `HoldFor`, `View`, `solvedDistances` y `AddObstacleInFront` del archivo.

```csharp
[Test]
public void ValidActivation_KeepsTheFinishedResultVisibleForThreeSeconds()
{
    frontScreen.BeginFocus();    // necesario para que Solved inicie el escaneo
    HoldFor(2f);                 // 76 m
    minigame.ReleaseButton();

    var front = (FrontSensor)sensors.GetSensor(SensorType.Frente);
    Assert.IsTrue(front.IsScanActive);
    Assert.IsTrue(minigame.IsResultVisible);
    minigame.Tick(2.9f);
    Assert.IsTrue(minigame.IsResultVisible, "A los 2.9 s todavía se lee el resultado");

    minigame.Tick(0.1f);
    Assert.IsFalse(minigame.IsResultVisible);
    Assert.AreEqual(TrackTraceResult.None, minigame.LeftTrace.Result);
    Assert.AreEqual(TrackTraceResult.None, minigame.RightTrace.Result);
    Assert.AreEqual(0f, minigame.CurrentDistance);
    Assert.IsFalse(front.IsScanActive);
}

[Test]
public void ResultHold_StartsWhenBothLinesFinish_NotWhenTheFirstLineStops()
{
    AddObstacleInFront(-0.95f, 50f, Rock);

    minigame.Begin();
    Assert.IsTrue(minigame.PressButton());
    minigame.Tick(1.4f);         // la izquierda ya chocó; la derecha sigue

    Assert.AreEqual(TrackTraceResult.Blocked, minigame.LeftTrace.Result);
    Assert.AreEqual(TrackTraceResult.Tracing, minigame.RightTrace.Result);
    Assert.IsFalse(minigame.IsResultVisible, "Todavía queda recorrido por dibujar");

    minigame.Tick(0.6f);
    minigame.ReleaseButton();

    Assert.IsTrue(minigame.IsResultVisible);
}

[Test]
public void ResultExpiry_ClearsTheViewAndCompletesTheScanWithoutANewScan()
{
    frontScreen.BeginFocus();
    HoldFor(2f);
    minigame.ReleaseButton();
    view.Refresh();
    Assert.IsTrue(view.IsClearMarkVisible(FrontTrack.Left));
    Assert.IsTrue(view.IsClearMarkVisible(FrontTrack.Right));

    var front = (FrontSensor)sensors.GetSensor(SensorType.Frente);
    Assert.IsTrue(front.IsScanActive);
    int scanId = front.CurrentScanId;
    minigame.Tick(3.1f);
    view.Refresh();

    Assert.IsFalse(view.IsClearMarkVisible(FrontTrack.Left));
    Assert.IsFalse(view.IsClearMarkVisible(FrontTrack.Right));
    Assert.AreEqual(0, view.VisibleDotCount(FrontTrack.Left));
    Assert.IsFalse(front.IsScanActive);
    Assert.AreEqual(scanId, front.CurrentScanId, "No se inicia otro escaneo solo");
    CollectionAssert.AreEqual(new[] { 76f }, solvedDistances);
}

[Test]
public void FrontScan_LeavesExactlyThreeSecondsAfterTheDrawing()
{
    frontScreen.BeginFocus();
    HoldFor(2f);
    minigame.ReleaseButton();

    var front = (FrontSensor)sensors.GetSensor(SensorType.Frente);
    Assert.IsTrue(front.IsScanActive);
    Assert.AreEqual(2f, front.CurrentScanElapsedTime, Tolerance);
    Assert.AreEqual(5f, front.TotalScanDuration, Tolerance);

    sensors.TickSensors(2.9f);
    Assert.IsTrue(front.IsScanActive);

    sensors.TickSensors(0.2f);
    Assert.IsFalse(front.IsScanActive, "El escaneo termina 3 s después del dibujo");
}

[Test]
public void ResultHoldDuration_ComesFromTheFrontAdditionalDuration()
{
    SensorConfig config = sensors.GetSensor(SensorType.Frente).Config;
    config.additionalDuration = 1.5f;

    HoldFor(1f);
    minigame.ReleaseButton();

    minigame.Tick(1.4f);
    Assert.IsTrue(minigame.IsResultVisible);
    minigame.Tick(0.2f);
    Assert.IsFalse(minigame.IsResultVisible);
}

[Test]
public void ResultHold_ContinuesAndExpiresWhenTheScreenIsNotFocused()
{
    frontScreen.BeginFocus();
    HoldFor(1f);
    minigame.ReleaseButton();
    frontScreen.EndFocus();

    Assert.IsTrue(minigame.IsResultVisible);
    minigame.Tick(3.1f);
    Assert.IsFalse(minigame.IsResultVisible);
    Assert.IsFalse(((FrontSensor)sensors.GetSensor(SensorType.Frente)).IsScanActive);
}
```

- [ ] **Step 2: Ejecutar las pruebas y comprobar que fallan**

Run: Unity Test Runner → EditMode → `FrontSensorMinigameTests` (o el comando batch del proyecto).
Expected: FAIL de compilación porque `IsResultVisible` y `ResultHoldDuration` no existen; las pruebas nuevas no compilan.

- [ ] **Step 3: Implementar la permanencia en `FrontSensorMinigame`**

Añadir a los campos/propiedades:

```csharp
public const float DefaultResultHoldDuration = 3f;

public bool IsResultVisible { get; private set; }
private float resultHoldRemaining;

public float ResultHoldDuration
{
    get
    {
        SensorConfig current = Config;
        return current != null
            ? Mathf.Max(0f, current.additionalDuration)
            : DefaultResultHoldDuration;
    }
}
```

Cambiar `Begin()`, `Abort()` y `FinishTrace()`:

- `Begin()`: `IsResultVisible = false; resultHoldRemaining = 0f;` antes de `ResetTraces()`.
- `Abort()`: conserva su guardia actual (`if (!IsActive) return;`); cuando `IsActive` es true, limpia también `IsResultVisible` y `resultHoldRemaining` antes de `ResetTraces()`.
- `FinishTrace()`: tras `CompleteTrace(...)` y `IsActive = false;`, asignar `IsResultVisible = true; resultHoldRemaining = ResultHoldDuration;` y después `Solved?.Invoke(distance);`. El caso `distance <= 0` sigue reseteando y no marca resultado.
- Añadir `private void CompleteResultHold()`: pone `IsResultVisible = false`, `resultHoldRemaining = 0`, `ResetTraces()`, resuelve el `FrontSensor` de la pantalla y, si `IsScanActive`, llama a `CompleteScan()`. No llama a `NotifyMinigameCompleted`.
- Añadir `private FrontSensor ResolveFrontSensor()` usando `GetComponent<SensorScreen>()?.Sensor as FrontSensor`; si no hay pantalla, `null`.

Cambiar `Tick(float deltaTime)` para que, después de comprobar `deltaTime > 0`, haga:

```csharp
if (IsHolding)
{
    // ... lógica actual de avance, obstáculos y FinishTrace; return tras FinishTrace
    return;
}

if (IsResultVisible)
{
    resultHoldRemaining -= deltaTime;
    if (resultHoldRemaining <= 0f)
    {
        CompleteResultHold();
    }
}
```

Mantener intacta la lógica actual de `AdvanceTrace` y del tope de `MaxDistance`.

Cambiar `Update()` para que la permanencia avance aunque no haya ratón o la pantalla no esté enfocada:

```csharp
if (!IsActive && !IsResultVisible) return;

if (IsResultVisible)
{
    Tick(Time.deltaTime);   // la cancelación por pulsación llega en Task 2
    return;
}

Mouse mouse = Mouse.current;
if (mouse == null) return;
// ... lógica actual de pulsación/sostenimiento
```

No añadir todavía la cancelación por pulsación (Task 2).

- [ ] **Step 4: Implementar la siembra del reloj en `FrontSensor`**

En `NotifyMinigameCompleted`, después de `LastDistanceRequested = frontDistance;`:

```csharp
SensorConfig activeConfig = Config != null ? Config : SensorConfig.CreateDefault(Type);
float additional = Mathf.Max(0f, activeConfig.additionalDuration);
CurrentScanElapsedTime = Mathf.Clamp(TotalScanDuration - additional, 0f, TotalScanDuration);
```

`CurrentScanElapsedTime` ya es `protected set` en `SensorBase`. Añadir un comentario XML: el tiempo de dibujo ya transcurrió durante el sostenimiento, por lo que se descuenta de la duración total y solo quedan los `additionalDuration` segundos de lectura.

- [ ] **Step 5: Ejecutar las pruebas y comprobar que pasan**

Run: EditMode → `FrontSensorMinigameTests`, `SensorBaseTests`, `VehicleSensorControllerTests`, `SensorScreenAccessTests`.
Expected: PASS. En particular, `SolvingOnTheScreen_StartsTheFrontScanWithTheTracedDistance` sigue viendo `TotalScanDuration == 5f`; `FrontScan_LeavesExactlyThreeSecondsAfterTheDrawing` ve `CurrentScanElapsedTime == 2f`.

- [ ] **Step 6: Commit**

```bash
git add Assets/Scripts/Sensors/FrontSensorMinigame.cs Assets/Scripts/Sensors/FrontSensor.cs Assets/Tests/Editor/FrontSensorMinigameTests.cs
git commit -m "feat(sensors): mantener 3 s el resultado del Sensor Frente (S3-05)"
```

---

### Task 2: Cancelación con una nueva pulsación y protección del intento nuevo

**Files:**
- Modify: `Assets/Scripts/Sensors/FrontSensorMinigame.cs`
- Test: `Assets/Tests/Editor/FrontSensorMinigameTests.cs`

**Interfaces:**
- Consumes: `IsResultVisible`, `ResultHoldDuration` y el temporizador privado (Task 1); `FrontSensor.RequestImmediateCancelAndReset()` (S3-01); `HoldButton`, `IsPointerOverButton(Vector2)`; `SensorScreen.IsFocused`.
- Produces:
  - `public bool CancelResult()` — `true` si descartó un resultado o un trazado en curso; borra líneas/marcas, resetea el sensor Frente y deja un intento nuevo activo (`Begin()`).
  - `PressButton()` con resultado visible: cancela y **consume la pulsación** (`CancelResult(); return true;`), sin empezar a sostener; la siguiente pulsación inicia el intento nuevo. Sin resultado, conserva su comportamiento actual.
  - `Update()`: con resultado visible y clic sobre el botón (pantalla enfocada), llama a `PressButton()` sin avanzar el trazado en ese frame.

- [ ] **Step 1: Escribir las pruebas que fallan**

Añadir a `FrontSensorMinigameTests.cs`, en una región `// ── S3-05: cancelación ──`:

```csharp
[Test]
public void NewPressWhileTheResultIsVisible_ClearsItAndStartsANewAttempt()
{
    frontScreen.BeginFocus();
    HoldFor(2f);
    minigame.ReleaseButton();
    var front = (FrontSensor)sensors.GetSensor(SensorType.Frente);
    Assert.IsTrue(front.IsScanActive);
    int scanId = front.CurrentScanId;

    Assert.IsTrue(minigame.PressButton());   // cancela y se consume

    Assert.IsFalse(minigame.IsResultVisible);
    Assert.IsTrue(minigame.IsActive);
    Assert.IsFalse(minigame.IsHolding, "La pulsación de cancelación no inicia el sostenido");
    Assert.AreEqual(0f, minigame.CurrentDistance);
    Assert.AreEqual(TrackTraceResult.None, minigame.LeftTrace.Result);
    Assert.AreEqual(TrackTraceResult.None, minigame.RightTrace.Result);
    Assert.IsFalse(front.IsScanActive, "El escaneo anterior se cancela y el sensor queda listo");
    Assert.AreEqual(scanId, front.CurrentScanId, "Cancelar no inicia un escaneo");
    CollectionAssert.AreEqual(new[] { 76f }, solvedDistances);

    view.Refresh();
    Assert.IsFalse(view.IsBlockedMarkVisible(FrontTrack.Left));
    Assert.IsFalse(view.IsClearMarkVisible(FrontTrack.Left));
    Assert.IsFalse(view.IsBlockedMarkVisible(FrontTrack.Right));
    Assert.IsFalse(view.IsClearMarkVisible(FrontTrack.Right));

    Assert.IsTrue(minigame.PressButton(), "La siguiente pulsación empieza el intento nuevo");
    Assert.IsTrue(minigame.IsHolding);
    Assert.AreEqual(TrackTraceResult.Tracing, minigame.LeftTrace.Result);
    Assert.AreEqual(TrackTraceResult.Tracing, minigame.RightTrace.Result);
}

[Test]
public void CancelPressWithoutCompletingTheMinigame_DoesNotSolve()
{
    frontScreen.BeginFocus();
    HoldFor(2f);
    minigame.ReleaseButton();
    Assert.IsTrue(minigame.PressButton());

    Assert.IsFalse(minigame.IsHolding, "La pulsación de cancelación se consume");
    minigame.Tick(0.5f);       // clic realista: varios frames con el botón aún pulsado
    Assert.AreEqual(0f, minigame.CurrentDistance, "La pulsación de cancelación no avanza el intento");
    minigame.ReleaseButton();

    Assert.IsEmpty(solvedDistances.Skip(1), "El nuevo intento no genera un resultado válido");
    Assert.IsTrue(minigame.IsActive, "El intento sigue abierto");
    Assert.IsFalse(((FrontSensor)sensors.GetSensor(SensorType.Frente)).IsScanActive);
}

[Test]
public void NewPressAfterCancelling_CanCompleteANewActivation()
{
    frontScreen.BeginFocus();
    HoldFor(2f);
    minigame.ReleaseButton();
    Assert.IsTrue(minigame.PressButton());   // cancela y se consume
    Assert.IsTrue(minigame.PressButton());   // empieza a sostener

    minigame.Tick(1f);
    minigame.ReleaseButton();

    CollectionAssert.AreEqual(new[] { 76f, 38f }, solvedDistances);
    Assert.AreEqual(2, ((FrontSensor)sensors.GetSensor(SensorType.Frente)).CurrentScanId);
}

[Test]
public void OldResultTimer_CannotClearTheNewAttempt()
{
    frontScreen.BeginFocus();
    HoldFor(2f);
    minigame.ReleaseButton();
    minigame.Tick(2.9f);       // al resultado anterior le queda 0.1 s

    Assert.IsTrue(minigame.PressButton());   // cancela y se consume
    Assert.IsTrue(minigame.PressButton());   // empieza a sostener
    minigame.Tick(0.5f);
    minigame.Tick(0.2f);       // ya pasó el momento en que el anterior habría expirado

    Assert.IsTrue(minigame.IsHolding);
    Assert.IsTrue(minigame.IsActive);
    Assert.AreEqual(26.6f, minigame.CurrentDistance, Tolerance);
    Assert.AreEqual(TrackTraceResult.Tracing, minigame.LeftTrace.Result);
    Assert.IsFalse(((FrontSensor)sensors.GetSensor(SensorType.Frente)).IsScanActive);
    CollectionAssert.AreEqual(new[] { 76f }, solvedDistances);
}

[Test]
public void CancelResult_WithVisibleResult_ReturnsTrueAndLeavesANewAttempt()
{
    frontScreen.BeginFocus();
    HoldFor(2f);
    minigame.ReleaseButton();
    Assert.IsTrue(minigame.IsResultVisible);

    Assert.IsTrue(minigame.CancelResult());

    Assert.IsFalse(minigame.IsHolding);
    Assert.IsTrue(minigame.IsActive);
    Assert.IsFalse(minigame.IsResultVisible);
}

[Test]
public void CancelDuringTheTrace_ClearsTheTraceWithoutSolving()
{
    minigame.Begin();
    minigame.PressButton();
    minigame.Tick(1f);

    Assert.IsTrue(minigame.CancelResult());

    Assert.IsFalse(minigame.IsHolding);
    Assert.IsTrue(minigame.IsActive, "Queda un intento nuevo listo");
    Assert.AreEqual(0f, minigame.CurrentDistance);
    Assert.AreEqual(TrackTraceResult.None, minigame.LeftTrace.Result);
    Assert.AreEqual(TrackTraceResult.None, minigame.RightTrace.Result);
    Assert.IsEmpty(solvedDistances);
}

[Test]
public void CancelResult_WithNothingToCancel_ReturnsFalse()
{
    minigame.Begin();

    Assert.IsFalse(minigame.CancelResult());
    Assert.IsTrue(minigame.IsActive);
    Assert.IsFalse(minigame.IsHolding);
}
```

- [ ] **Step 2: Ejecutar las pruebas y comprobar que fallan**

Run: EditMode → `FrontSensorMinigameTests`.
Expected: FAIL de compilación porque `CancelResult()` no existe.

- [ ] **Step 3: Implementar `CancelResult()` y la nueva pulsación**

Añadir:

```csharp
public bool CancelResult()
{
    if (!IsResultVisible && !IsHolding)
    {
        return false;
    }

    IsResultVisible = false;
    resultHoldRemaining = 0f;
    IsHolding = false;
    ResetTraces();

    FrontSensor front = ResolveFrontSensor();
    if (front != null)
    {
        front.RequestImmediateCancelAndReset();
    }

    Begin();   // intento nuevo, sin trazado y sin escaneo
    return true;
}
```

Cambiar `PressButton()`: antes de la comprobación actual, si `IsResultVisible`, llamar a `CancelResult()` y devolver `true` inmediatamente (`CancelResult(); return true;`). La pulsación de cancelación se consume: no empieza a sostener ni a trazar; la siguiente pulsación inicia el intento nuevo por el flujo actual (`if (!IsActive || IsHolding) return false; ResetTraces(); IsHolding = true; ...`). Así ni un clic corto ni uno de varios frames avanzan el intento nuevo.

Cambiar `Update()` para la rama del resultado:

```csharp
if (IsResultVisible)
{
    Mouse mouse = Mouse.current;
    bool overButton = mouse != null
        && mouse.leftButton.wasPressedThisFrame
        && IsPointerOverButton(mouse.position.ReadValue());
    SensorScreen screen = GetComponent<SensorScreen>();
    bool focused = screen == null || screen.IsFocused;

    if (overButton && focused)
    {
        PressButton();   // cancela el resultado; la pulsación se consume
        return;          // no avanzar: aunque el clic siga pulsado, no debe resolver nada
    }

    Tick(Time.deltaTime);
    return;
}
```

Mantener el resto de `Update()` para el intento activo. `CancelResult()` no debe crear un escaneo, no debe llamar a `Solved` y no debe tocar `SensorEffectsManager`.

> **Cancelación durante el trazado:** con un único botón sostenido, el sistema de entrada no entrega un segundo `wasPressedThisFrame` mientras se mantiene; el caso real es soltar (queda el resultado) y volver a pulsar, que ya cubre la rama del resultado. Para dejar el estado cubierto aunque otra fuente de entrada entregue una nueva pulsación durante `IsHolding`, la rama de sostenimiento puede comprobar `mouse.leftButton.wasPressedThisFrame` y llamar a `CancelResult()` antes de seguir; no afecta al flujo normal porque en el frame inicial de pulsación se entra por la rama `!IsHolding`.

> **Por qué no se avanza en el frame de cancelación:** la pulsación que descarta el resultado se consume (`PressButton()` devuelve `true` sin iniciar el sostenido), así que ni siquiera un clic de varios frames avanza el intento nuevo: la distancia queda en 0 y `FinishTrace()` no resuelve nada al soltar; el intento nuevo queda abierto y la siguiente pulsación lo inicia. Saltarse el avance en ese frame es defensa adicional para la rama de `Update()`, no la protección principal. Esto es lo que impide que la pulsación de cancelación “regale” un escaneo válido.

- [ ] **Step 4: Ejecutar las pruebas y comprobar que pasan**

Run: EditMode → `FrontSensorMinigameTests` y `SensorScreenAccessTests`.
Expected: PASS. Comprobar especialmente que `OldResultTimer_CannotClearTheNewAttempt` deja el trazado nuevo en 26.6 m y que `CancelPressWithoutCompletingTheMinigame_DoesNotSolve` no añade distancias resueltas.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Sensors/FrontSensorMinigame.cs Assets/Tests/Editor/FrontSensorMinigameTests.cs
git commit -m "feat(sensors): cancelar el resultado del Sensor Frente con nueva pulsación (S3-05)"
```

---

### Task 3: Efectos únicos de energía y Atracción, sin Reacción ni Área

**Files:**
- Modify: `Assets/Scripts/Sensors/IEnvironmentAttention.cs`
- Modify: `Assets/Scripts/Sensors/ProvisionalEnvironmentAttention.cs`
- Modify: `Assets/Scripts/Sensors/SensorEffectsManager.cs`
- Modify: `Assets/Scripts/Sensors/SensorImpactRecord.cs`
- Modify: `Assets/Tests/Editor/SensorEffectsTestDoubles.cs`
- Modify: `Assets/Tests/Editor/SensorEffectsManagerTests.cs`
- Test: `Assets/Tests/Editor/FrontSensorEffectsTests.cs` (Create)

**Interfaces:**
- Consumes: `FrontSensorMinigame` (Task 1/2), `SensorScreen.BeginFocus`, `SensorEffectsManager.Bind/ApplyScanEffects/Tick/GetLastImpact`, `FakeEnergySource`, `FakeReaction`, `FrontSensor.NotifyMinigameCompleted`.
- Produces:
  - `public int IEnvironmentAttention.IncreaseAttraction(GameObject source, float percentage)` — devuelve el incremento aplicado en puntos.
  - `public int ProvisionalEnvironmentAttention.CurrentAttractionAmount { get; }`
  - `public int ProvisionalEnvironmentAttention.MaxAttractionAmount { get; }`
  - `public int ProvisionalEnvironmentAttention.TotalAttractionAmountAdded { get; }`
  - `public void ProvisionalEnvironmentAttention.Configure(int currentAttraction, int maxAttraction)`
  - El gestor registra `record.AttractionAdded` con el valor devuelto por el puerto, no con `effects.attractionIncreasePercentage`.

- [ ] **Step 1: Escribir las pruebas que fallan**

**1a. Redondeo y máximo en `SensorEffectsManagerTests.cs`** (sección de sistemas provisionales):

```csharp
[Test]
public void ProvisionalAttention_RoundsTwoPercentOfTheCurrentAmount()
{
    var attentionProbe = vehicleGO.AddComponent<ProvisionalEnvironmentAttention>();

    attentionProbe.Configure(50, 100);
    Assert.AreEqual(1, attentionProbe.IncreaseAttraction(vehicleGO, 2f));  // 1.0
    Assert.AreEqual(51, attentionProbe.CurrentAttractionAmount);

    attentionProbe.Configure(75, 100);
    Assert.AreEqual(2, attentionProbe.IncreaseAttraction(vehicleGO, 2f));  // 1.5 → 2
    Assert.AreEqual(77, attentionProbe.CurrentAttractionAmount);

    attentionProbe.Configure(25, 100);
    Assert.AreEqual(0, attentionProbe.IncreaseAttraction(vehicleGO, 2f));  // 0.5 → 0
    Assert.AreEqual(25, attentionProbe.CurrentAttractionAmount);
}

[Test]
public void ProvisionalAttention_CanExceedTheMaximumWithoutChangingIt()
{
    var attentionProbe = vehicleGO.AddComponent<ProvisionalEnvironmentAttention>();
    attentionProbe.Configure(100, 100);

    Assert.AreEqual(2, attentionProbe.IncreaseAttraction(vehicleGO, 2f));
    Assert.AreEqual(102, attentionProbe.CurrentAttractionAmount);
    Assert.AreEqual(100, attentionProbe.MaxAttractionAmount, "El máximo propio no se modifica");
    Assert.AreEqual(2, attentionProbe.TotalAttractionAmountAdded);
}
```

**1b. Efectos del Frente en `FrontSensorEffectsTests.cs`** (archivo nuevo). Montaje mínimo:

```csharp
// Assets/Tests/Editor/FrontSensorEffectsTests.cs
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public class FrontSensorEffectsTests
{
    private const float Tolerance = 1e-3f;
    private string tempConfigDir;
    private GameObject vehicleGO;
    private VehicleSensorController sensors;
    private SensorScreen frontScreen;
    private FrontSensorMinigame minigame;
    private SensorEffectsManager manager;
    private FakeEnergySource energy;
    private ProvisionalEnvironmentAttention attention;
    private FakeReaction reaction;

    [SetUp]
    public void SetUp()
    {
        tempConfigDir = Path.Combine(Application.temporaryCachePath, "FrontSensorEffects_" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempConfigDir);
        foreach (SensorType type in System.Enum.GetValues(typeof(SensorType)))
        {
            SensorConfigLoader.SaveConfig(SensorConfig.CreateDefault(type), tempConfigDir);
        }

        vehicleGO = new GameObject("Vehicle_S3-05_Effects");
        vehicleGO.transform.position = new Vector3(200f, 0f, 0f);
        vehicleGO.AddComponent<FrontTrackDetector>();
        sensors = vehicleGO.AddComponent<VehicleSensorController>();
        sensors.Initialize(tempConfigDir);

        var screenGO = new GameObject("FrontScreen");
        screenGO.transform.SetParent(vehicleGO.transform, false);
        minigame = screenGO.AddComponent<FrontSensorMinigame>();
        minigame.HoldButton = screenGO.AddComponent<BoxCollider>();
        frontScreen = screenGO.AddComponent<SensorScreen>();
        frontScreen.Configure(SensorType.Frente, sensors, null, null);

        energy = new FakeEnergySource();
        attention = vehicleGO.AddComponent<ProvisionalEnvironmentAttention>();
        attention.Configure(50, 100);
        reaction = new FakeReaction();
        manager = vehicleGO.AddComponent<SensorEffectsManager>();
        manager.LogImpacts = false;
        manager.Bind(sensors, energy, attention, reaction);

        frontScreen.BeginFocus();
    }

    [TearDown]
    public void TearDown()
    {
        if (vehicleGO != null) Object.DestroyImmediate(vehicleGO);
        if (Directory.Exists(tempConfigDir)) Directory.Delete(tempConfigDir, true);
    }

    private void Solve(float seconds)
    {
        Assert.IsTrue(minigame.PressButton());
        minigame.Tick(seconds);
        minigame.ReleaseButton();
    }

    [Test]
    public void ValidFrontActivation_ConsumesTwentyPercentOfTheRatioForOneSecond()
    {
        Solve(2f);                       // 76 m
        manager.Tick(1f);

        var impact = manager.GetLastImpact(SensorType.Frente);
        Assert.AreEqual(999.4f, energy.CurrentEnergy, Tolerance);  // 3 u/s × 20% × 1 s
        Assert.AreEqual(0.6f, impact.EnergyRatePerSecond, Tolerance);
        Assert.AreEqual(0.6f, impact.EnergyConsumed, Tolerance);
        Assert.AreEqual(1f, impact.EnergyConsumptionDuration, Tolerance);
        Assert.AreEqual(0, manager.ActiveConsumptionCount);
    }

    [Test]
    public void FrontEnergyConsumption_IsNotExtendedByTheThreeSecondHold()
    {
        Solve(2f);
        manager.Tick(1f);
        Assert.AreEqual(999.4f, energy.CurrentEnergy, Tolerance);

        minigame.Tick(3.5f);             // expira la lectura
        manager.Tick(5f);

        Assert.AreEqual(999.4f, energy.CurrentEnergy, Tolerance);
        Assert.AreEqual(0, manager.ActiveConsumptionCount);
    }

    [Test]
    public void EnergyConsumption_UsesTheCurrentRatio()
    {
        energy.CurrentConsumptionRatio = 6f;
        Solve(2f);
        manager.Tick(1f);

        Assert.AreEqual(998.8f, energy.CurrentEnergy, Tolerance);  // 6 u/s × 20% × 1 s
    }

    [Test]
    public void ValidFrontActivation_AddsRoundedTwoPercentOfTheCurrentAttractionOnce()
    {
        Solve(2f);

        Assert.AreEqual(51, attention.CurrentAttractionAmount);    // 2% de 50 = 1
        Assert.AreEqual(1f, manager.GetLastImpact(SensorType.Frente).AttractionAdded, Tolerance);
        Assert.AreEqual(1, attention.AttractionIncreaseCount);

        minigame.Tick(1f);
        minigame.Tick(1f);
        minigame.Tick(1f);

        Assert.AreEqual(51, attention.CurrentAttractionAmount, "La lectura no repite Atracción");
        Assert.AreEqual(1, attention.AttractionIncreaseCount);
    }

    [Test]
    public void FrontActivation_AddsNoReactionNorAreaModifier()
    {
        Solve(2f);

        Assert.IsEmpty(reaction.ReactionIncreases);
        Assert.AreEqual(0, attention.AreaModificationCount);
        Assert.AreEqual(0, attention.ActiveAreaModifierCount);
        Assert.AreEqual(0f, attention.TotalAreaAdded);
        Assert.AreEqual(0f, manager.GetLastImpact(SensorType.Frente).ReactionAdded);
        Assert.AreEqual(0f, manager.GetLastImpact(SensorType.Frente).AreaAdded);
    }

    [Test]
    public void CancellingAfterActivation_DoesNotRefundEnergyNorAttraction()
    {
        Solve(2f);
        manager.Tick(0.5f);
        Assert.AreEqual(999.7f, energy.CurrentEnergy, Tolerance);
        Assert.AreEqual(51, attention.CurrentAttractionAmount);

        Assert.IsTrue(minigame.CancelResult());
        manager.Tick(0.5f);              // el consumo de 1 s termina igual

        Assert.AreEqual(999.4f, energy.CurrentEnergy, Tolerance);
        Assert.AreEqual(51, attention.CurrentAttractionAmount);
        Assert.AreEqual(1, attention.AttractionIncreaseCount);
        Assert.AreEqual(1, manager.AppliedScanCount);
    }

    [Test]
    public void CancellingBeforeTheMinigameCompletes_AppliesNoEffects()
    {
        Assert.IsTrue(minigame.PressButton());
        minigame.Tick(1f);
        Assert.IsTrue(minigame.CancelResult());

        manager.Tick(1f);
        Assert.AreEqual(1000f, energy.CurrentEnergy, Tolerance);
        Assert.AreEqual(50, attention.CurrentAttractionAmount);
        Assert.AreEqual(0, manager.AppliedScanCount);
    }

    [Test]
    public void SecondValidActivation_AppliesTheEffectsAgain()
    {
        Solve(2f);
        manager.Tick(1f);
        minigame.Tick(3.1f);             // expira la lectura
        minigame.Begin();                // en runtime lo hace SensorScreen

        Solve(2f);
        manager.Tick(1f);

        Assert.AreEqual(998.8f, energy.CurrentEnergy, Tolerance);
        Assert.AreEqual(52, attention.CurrentAttractionAmount);    // 51 + 2% de 51 = 52
        Assert.AreEqual(2, attention.AttractionIncreaseCount);
        Assert.AreEqual(2, manager.AppliedScanCount);
    }
}
```

- [ ] **Step 2: Ejecutar las pruebas y comprobar que fallan**

Run: EditMode → `FrontSensorEffectsTests`, `SensorEffectsManagerTests`.
Expected: FAIL de compilación porque `IncreaseAttraction` devuelve `void`, `Configure` no existe y `CurrentAttractionAmount` no existe. `FrontSensorEffectsTests` tampoco compila.

- [ ] **Step 3: Cambiar el contrato de atención y su implementación provisional**

En `IEnvironmentAttention`:

```csharp
/// <summary>
/// Aumenta una vez la Cantidad de Atracción del objeto en el porcentaje indicado
/// (2 = 2 % de la cantidad actual), redondeado con Mathf.RoundToInt.
/// Devuelve el incremento aplicado en puntos. No modifica el máximo propio del objeto;
/// la cantidad actual puede superarlo.
/// </summary>
int IncreaseAttraction(GameObject source, float percentage);
```

En `ProvisionalEnvironmentAttention`:

```csharp
[SerializeField] private int currentAttractionAmount = 100;
[SerializeField] private int maxAttractionAmount = 100;

public int CurrentAttractionAmount => currentAttractionAmount;
public int MaxAttractionAmount => maxAttractionAmount;
public int TotalAttractionAmountAdded { get; private set; }

public void Configure(int currentAttraction, int maxAttraction)
{
    currentAttractionAmount = Mathf.Max(0, currentAttraction);
    maxAttractionAmount = Mathf.Max(0, maxAttraction);
}

public int IncreaseAttraction(GameObject source, float percentage)
{
    if (percentage <= 0f)
    {
        return 0;
    }

    int increase = Mathf.RoundToInt(currentAttractionAmount * percentage / 100f);
    currentAttractionAmount += increase;   // sin recortar al máximo
    TotalAttractionAmountAdded += increase;

    LastSource = source;
    TotalAttractionAdded += percentage;    // se conserva el acumulado de porcentajes de S3-02
    AttractionIncreaseCount++;
    return increase;
}
```

Mantener `TotalAttractionAdded` (suma de porcentajes) y `AttractionIncreaseCount` para no romper S3-02; añadir `TotalAttractionAmountAdded` (puntos aplicados).

En `SensorEffectsManager.ApplyAttention`:

```csharp
int applied = Attention.IncreaseAttraction(vehicle, effects.attractionIncreasePercentage);
record.AttractionAdded = applied;
```

Así `ValidFrontActivation_AddsRoundedTwoPercentOfTheCurrentAttractionOnce` comprueba que el registro vale **1** (incremento aplicado sobre 50) y no **2** (porcentaje configurado).

En `SensorImpactRecord`, documentar `AttractionAdded` como “incremento de Atracción aplicado en puntos; 0 = sin modificación”.

En `SensorEffectsTestDoubles.cs`, adaptar las firmas:

```csharp
public int IncreaseAttraction(GameObject source, float percentage)
{
    LastSource = source;
    AttractionIncreases.Add(percentage);
    return Mathf.RoundToInt(percentage);
}
```

`DefinitiveAttentionStub.IncreaseAttraction` devuelve `0` (es un stub sin estado); no se usa en aserciones de efecto.

- [ ] **Step 4: Ejecutar las pruebas y comprobar que pasan**

Run: EditMode → `FrontSensorEffectsTests`, `SensorEffectsManagerTests`, `SensorDiagnosticViewTests`, `SensorBaseTests`.
Expected: PASS. `ProvisionalSystems_AccumulateWhatSensorsAdd_AndExpireTheArea` sigue dando `TotalAttractionAdded == 5` porque con la cantidad inicial 100 el 2 % = 2 y el 3 % de 102 = 3; añadir si se quiere `Assert.AreEqual(105, provisionalAttention.CurrentAttractionAmount)` y `Assert.AreEqual(100, provisionalAttention.MaxAttractionAmount)`.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Sensors/IEnvironmentAttention.cs Assets/Scripts/Sensors/ProvisionalEnvironmentAttention.cs Assets/Scripts/Sensors/SensorEffectsManager.cs Assets/Scripts/Sensors/SensorImpactRecord.cs Assets/Tests/Editor/SensorEffectsTestDoubles.cs Assets/Tests/Editor/SensorEffectsManagerTests.cs Assets/Tests/Editor/FrontSensorEffectsTests.cs
git commit -m "feat(sensors): aplicar una vez los efectos del Sensor Frente (S3-05)"
```

---

## Cobertura de los criterios de aceptación

| Escenario | Prueba |
|---|---|
| E1 — Permanencia del resultado completo | `ValidActivation_KeepsTheFinishedResultVisibleForThreeSeconds`, `ResultHold_StartsWhenBothLinesFinish_NotWhenTheFirstLineStops` |
| E2 — Regreso automático al estado inicial | `ResultExpiry_ClearsTheViewAndCompletesTheScanWithoutANewScan`, `FrontScan_LeavesExactlyThreeSecondsAfterTheDrawing` |
| E3 — Cancelación durante el trazado | `CancelDuringTheTrace_ClearsTheTraceWithoutSolving`, `NewPressWhileTheResultIsVisible_ClearsItAndStartsANewAttempt` |
| E4 — Cancelación durante la lectura | `NewPressWhileTheResultIsVisible_ClearsItAndStartsANewAttempt`, `OldResultTimer_CannotClearTheNewAttempt` |
| E5 — Independencia del nuevo resultado | `OldResultTimer_CannotClearTheNewAttempt` |
| E6 — Consumo energético | `ValidFrontActivation_ConsumesTwentyPercentOfTheRatioForOneSecond`, `FrontEnergyConsumption_IsNotExtendedByTheThreeSecondHold`, `EnergyConsumption_UsesTheCurrentRatio` |
| E7 — Incremento único de Atracción | `ValidFrontActivation_AddsRoundedTwoPercentOfTheCurrentAttractionOnce`, `ProvisionalAttention_RoundsTwoPercentOfTheCurrentAmount`, `ProvisionalAttention_CanExceedTheMaximumWithoutChangingIt` |
| E8 — Cancelación sin coste ni devolución | `CancellingAfterActivation_DoesNotRefundEnergyNorAttraction`, `CancellingBeforeTheMinigameCompletes_AppliesNoEffects` |
| E9 — Sin Reacción ni Área | `FrontActivation_AddsNoReactionNorAreaModifier` |

## Verificación final (manual y suite completa)

1. **Suite EditMode completa** en Unity Test Runner → EditMode → Run All. Expected: todas las pruebas en verde, incluidas las de S3-01, S3-02, S3-03, S3-04 y S3-05.
2. **Play Mode, escenario 1/2:** entrar a la pantalla del Frente, mantener hasta ~76 m y soltar. Las dos marcas quedan visibles; esperar 3 s y comprobar que la pantalla vuelve a `DISTANCIA 0.0 m`, sin marcas, y que el sensor queda listo (sin iniciar un escaneo solo).
3. **Play Mode, escenario 3/4/5:** resolver, pulsar de nuevo durante la lectura y comprobar que el resultado desaparece al instante y empieza un trazado nuevo; soltar sin avanzar no debe iniciar escaneo. Repetir el ciclo y verificar que el temporizador anterior no borra el trazado nuevo.
4. **Play Mode, efectos:** con `SensorDiagnosticView` (F8) conectado, un escaneo del Frente debe mostrar 0.6 u planificadas/consumidas en 1 s (con Ratio 3), la Atracción aplicada una sola vez (2 puntos con la cantidad provisional 100) y Reacción/Área “Sin modificación”. Cancelar después no debe devolver energía ni Atracción.
5. **Salir de la pantalla durante los 3 s:** el resultado debe desaparecer igualmente al cumplirse el tiempo y el escaneo debe quedar inactivo (sin iniciar otro escaneo solo).

## Notas de implementación

- `FrontSensorMinigame.Update()` se ejecuta aunque la pantalla no esté enfocada; por eso la permanencia expira incluso si el jugador sale. La cancelación por clic sí exige `SensorScreen.IsFocused` para no capturar clics fuera de la pantalla.
- `CompleteResultHold()` debe ser idempotente: si el sensor ya se completó por su propio `Tick` (el reloj sembrado en Task 1), `CompleteScan()` no hace nada y la limpieza del trazado sigue siendo válida.
- `CancelResult()` no debe llamar a `Solved` ni a `NotifyMinigameCompleted`; solo descarta el estado visual y reinicia el sensor. Los efectos ya aplicados viven en `SensorEffectsManager` y no se tocan.
- `ProvisionalEnvironmentAttention` sigue siendo una implementación **provisional**: modela la cantidad actual y el máximo solo para verificar la regla. La autorregulación y los límites globales son de S4 y no se implementan aquí.
- El sufijo `%` de la vista de diagnóstico para “Atención sumada” se conserva; a partir de S3-05 el valor mostrado es el incremento aplicado en puntos. No se añaden indicadores nuevos.
