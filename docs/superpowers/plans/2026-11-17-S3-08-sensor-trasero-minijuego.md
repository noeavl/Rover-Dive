# S3-08 — Sensor Trasero: minijuego de tres casillas y línea del terreno firme — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** En la pantalla del Sensor Trasero, el jugador resuelve una fila de tres casillas pulsando 1 → 2 → 3 en ese orden, sin importar la posición; al completar el 3 se ocultan las casillas y se muestra de inmediato una única línea de contorno del borde del terreno firme detrás del vehículo, calculada una sola vez al iniciar el escaneo.

**Architecture:**

- `RearSensorMinigame : ISensorMinigame` (en la pantalla del Trasero): reparte aleatoriamente los números 1, 2 y 3 en tres casillas, acepta solo la secuencia 1 → 2 → 3, regenera el acomodo y vuelve al 1 tras un error o una salida, y emite `Solved` una única vez. El clic se resuelve con `Physics.RaycastAll` desde el mouse contra los colliders de las celdas, de modo que un clic fuera de las tres casillas no avanza nada.
- `RearTerrainScanner` (en `Rover_Vehicle`): cobertura fija en abanico hacia atrás (-Z local), con alcance y semiángulo configurables; sondea el suelo hacia abajo en cada dirección y devuelve un `TerrainEdgeScan` reutilizado de S3-06 con la distancia al borde del terreno firme. Si el alcance o el ángulo valen 0, la cobertura está sin calibrar y no inventa una línea.
- `RearSensorScreenView`: dibuja las tres casillas con sus números durante el intento y, al resolverse, oculta las casillas y dibuja el mapa con **una sola** línea de contorno, sin abanico de cobertura. Solo vuelve a sondear cuando cambia `CurrentScanId`; ignora las actualizaciones de 40 fps y el ciclo de 13 s, que son de S3-09.
- `ProvisionalSensorScreens`: la pantalla del Trasero deja de usar `ProvisionalSensorMinigame` y construye casillas, números y mapa con el estilo 3D existente de las pantallas de S3-04/S3-06.

**Tech Stack:** Unity 6 (6000.0.83f1), C#, Input System, NUnit (EditMode), pantallas 3D provisionales e IMGUI solo para el botón de salida existente de S3-03.

**Spec:** HU S3-08 (Épica M-03), GDD 16.8.3 — Sensor Trasero (`Rover_Dive_compress.docx`, §16.8.3). Rama `feature/S3-08-sensor-trasero-minijuego`, base `main`.

## Global Constraints

- Hay exactamente **tres casillas** en una fila horizontal, con los números **1, 2 y 3**, cada uno una sola vez; nunca hay repetidos, casillas vacías ni números distintos.
- El único orden válido es **1 → 2 → 3**. La posición en pantalla no decide el orden.
- Las posiciones se aleatorizan al activar el minijuego (`Begin`) y después de **cada** selección incorrecta. No se impone que el acomodo nuevo sea distinto del anterior: un repeat por azar está permitido.
- Las selecciones correctas no reordenan ni mueven las casillas durante el intento.
- Una selección incorrecta descarta **todo** el progreso, genera un nuevo acomodo, vuelve a esperar el 1 y no inicia escaneo.
- Re-pulsar un número ya seleccionado correctamente (p. ej. el 1 cuando se espera el 2) es un error, no un clic ignorado.
- Un clic fuera de las tres casillas no es una selección y no avanza la secuencia.
- Abandonar = salir de la interacción del minijuego antes de completar la secuencia. Ese progreso no se conserva, no se activa el resultado y al volver se empieza de nuevo por el 1. La salida usa el mecanismo de S3-03; no se añade botón propio.
- No hay límite temporal de resolución, penalizaciones, vidas, límites de intentos, consumos por fallo, contadores, puntuaciones, sonidos ni animaciones nuevas.
- Completar el 3 transiciona de inmediato al resultado: sin confirmación, sin segunda ronda, sin espera artificial y sin múltiples resultados por clics repetidos.
- La cobertura es un único abanico fijo orientado hacia atrás (-Z local del vehículo), con el mayor alcance y ángulo previstos para los sensores. No se ajusta manualmente desde la interfaz ni detecta frente ni laterales superiores.
- **Los valores de alcance y ángulo no existen en el GDD ni en `SensorTrasero.json` (`maxDistance = 0.0`).** Por decisión de producto, la escena queda **sin calibrar** (`coverageRange = 0`, `coverageHalfAngle = 0`) y la pantalla muestra `COBERTURA SIN CONFIGURAR`. No se escribe ninguna cifra arbitraria en la escena. Las pruebas inyectan valores con `ConfigureCoverage`.
- El resultado es **una sola cota**: una única línea de contorno del límite del terreno firme. No se añaden varias cotas, malla completa, texturas, imagen de cámara, mapa 3D, ruta recomendada, alertas, marcadores de objetos ni el círculo azul del monstruo. No se dibuja el abanico de cobertura: la representación se limita a la línea, el icono de referencia del vehículo y la leyenda.
- Solo se implementa la obtención y presentación **inicial** de la línea. No se recalcula a 40 fps, no se implementa el ciclo de 13 s ni el retorno automático de S3-09. No se sustituyen por otro temporizador o ciclo inventado.
- No se tocan `RearSensor`, `SensorEffectsManager` ni la configuración de efectos: el consumo, la Atracción, la Reacción y el Área de Atracción siguen siendo los genéricos de S3-01/S3-02 y no forman parte de esta entrega.
- No se añaden controles de acceso/salida, cambios de cámara ni navegación de cabina: todo eso es S3-03.
- Todo el código nuevo vive en `Assets/Scripts/Sensors/` y las pruebas en `Assets/Tests/Editor/`. Se mantiene el estilo existente de pantallas 3D provisionales.

## Review Focus

1. **Clic fuera de las casillas que avanza la secuencia:** un clic en el marco o en el fondo de la pantalla no debe contar como 1, 2 ni 3. Test: `SelectingOutsideTheThreeCells_IsIgnored`.
2. **Re-pulsar un número ya acertado:** después de acertar el 1, volver a pulsar el 1 debe fallar y regenerar, no ignorarse. Test: `SelectingTheSameNumberAgain_FailsAndRegenerates`.
3. **Progreso conservado al abandonar:** salir después del 1 o del 1 y 2 no debe permitir continuar desde el número pendiente al volver. Test: `LeavingHalfway_DiscardsProgress_AndTheNextAttemptStartsAtOne`.
4. **Acomodo inválido o no aleatorio:** cada intento debe contener exactamente 1, 2 y 3, sin repetidos ni huecos; que un acomodo se repita por azar es válido. Test: `EveryGeneratedAttempt_ContainsExactlyOneTwoAndThree`.
5. **Cobertura o línea inventada:** el escáner no debe detectar el frente ni los laterales, y con la cobertura sin calibrar no debe dibujar una línea ni una cifra supuesta. Tests: `Coverage_IsOnlyAWideFanBehindTheVehicle`, `UnconfiguredCoverage_ReturnsAnEmptyScan`, `RearCliff_IsDelimitedByASingleLine`.

---

## Contexto de partida y decisiones

- **S3-03 ya resuelve:** apuntado, resaltado, acercamiento, cursor libre, botón «DESCONECTAR», `SensorScreen.BeginFocus/EndFocus` y el aborto del minijuego al salir. S3-08 solo implementa `ISensorMinigame` y la vista de la pantalla.
- **S3-06 ya aporta:** `TerrainEdgeScan` (radios de cobertura, distancias al borde, segmentos del contorno) y el patrón de pantalla 3D con mapa. Se reutiliza `TerrainEdgeScan`; no se refactoriza `LateralTerrainScanner` para no tocar S3-06.
- **Marco del vehículo:** +Z = frente, -Z = atrás, +X = derecha. Los ángulos de `TerrainEdgeScan` van en grados desde el frente en sentido horario: 0 = frente, 90 = derecha, 180 = atrás, 270 = izquierda. La cobertura trasera se muestrea entre `180 - halfAngle` y `180 + halfAngle`.
- **Terreno firme:** hay suelo bajo el punto y no está más de `dropThreshold` (0.75 m por defecto) por debajo de la base del vehículo. Un obstáculo sobre el suelo no es un barranco.
- **Valores pendientes:** `coverageRange` y `coverageHalfAngle` quedan en 0 en `SampleScene`; `ConfigureCoverage(range, halfAngle)` existe para las pruebas y para la futura calibración de producto. `IsConfigured` es falso mientras alguno sea 0.
- **Escena de pruebas:** `SampleScene` no tiene un barranco trasero cerca del vehículo (el suelo es una losa de 300 × 300 m). La línea se verifica en EditMode construyendo barrancos; en Play, con la cobertura sin calibrar, se verifica el aviso `COBERTURA SIN CONFIGURAR` y el flujo del minijuego. No se añade geometría nueva a la escena.
- **40 fps y 13 s:** `RearSensor` ya emite actualizaciones genéricas de S3-01. S3-08 **no** las usa para volver a sondear; la vista solo reacciona al cambio de `CurrentScanId`. El ciclo completo y el retorno automático quedan para S3-09.

## File Structure

| Path | Acción | Responsabilidad |
|---|---|---|
| `Assets/Scripts/Sensors/RearSensorCell.cs` | Create | Marcador de una casilla: índice y `TextMesh` del número. |
| `Assets/Scripts/Sensors/RearSensorMinigame.cs` | Create | Reparto aleatorio, secuencia 1→2→3, fallo con regeneración, abandono y clic por raycast. |
| `Assets/Scripts/Sensors/RearTerrainScanner.cs` | Create | Cobertura trasera fija, sondeo de terreno firme y `TerrainEdgeScan`. |
| `Assets/Scripts/Sensors/RearSensorScreenView.cs` | Create | Casillas con números, mapa, una línea de contorno, leyenda y re-sondeo solo por escaneo. |
| `Assets/Scripts/Debug/ProvisionalSensorScreens.cs` | Modify | Panel del Trasero: casillas, números, mapa y `RearSensorScreenView`; deja de usar el minijuego provisional. |
| `Assets/Scripts/Sensors/LateralTerrainScanner.cs` | Modify | Solo el comentario de `TerrainEdgeScan`: pasa a ser un resultado genérico de terreno (Izquierdo/Trasero). |
| `Assets/Scenes/SampleScene.unity` | Modify | `RearTerrainScanner` en `Rover_Vehicle` con cobertura 0/0 (sin calibrar). |
| `Assets/Tests/Editor/RearSensorMinigameTests.cs` | Create | Lógica del minijuego y conexión con `SensorScreen`/`RearSensor`. |
| `Assets/Tests/Editor/RearTerrainScannerTests.cs` | Create | Cobertura, terreno firme, barranco trasero, no detección frontal y sin calibrar. |
| `Assets/Tests/Editor/RearSensorScreenViewTests.cs` | Create | Casillas, mapa, línea única, aviso sin calibrar y no re-sondeo por actualizaciones. |
| `Assets/Tests/Editor/FrontSensorMinigameTests.cs` | Modify | El Trasero ya no usa el minijuego provisional; solo la Derecha. |
| `Assets/Tests/Editor/SampleSceneHierarchyTests.cs` | Modify | `Rover_Vehicle` tiene `RearTerrainScanner` sin calibrar. |

---

### Task 1: Minijuego de tres casillas y secuencia ascendente

**Files:**
- Create: `Assets/Scripts/Sensors/RearSensorCell.cs`
- Create: `Assets/Scripts/Sensors/RearSensorMinigame.cs`
- Test: `Assets/Tests/Editor/RearSensorMinigameTests.cs`

**Interfaces:**
- Consumes: `ISensorMinigame`, `SensorScreen`, `VehicleSensorController`, `SensorType.Trasero`, Input System (`Mouse`), `Physics.RaycastAll`.
- Produces:
  - `public class RearSensorCell : MonoBehaviour` con `public int Index { get; set; }` y `public TextMesh Label { get; set; }`.
  - `public enum CellSelectionOutcome { Ignored, Correct, Failed, Solved }`.
  - `public class RearSensorMinigame : MonoBehaviour, ISensorMinigame` con:
    - `public const int CellCount = 3;`
    - `public bool IsActive { get; }`
    - `public event Action<float> Solved;`
    - `public IReadOnlyList<int> Cells { get; }` — tres valores, exactamente {1,2,3}.
    - `public int ExpectedNumber { get; }` — 1, 2 o 3.
    - `public int AttemptsGenerated { get; }`, `public int FailedAttempts { get; }`, `public int CorrectSelections { get; }` — solo de apoyo a las pruebas; no se muestran en pantalla.
    - `public void SetRandomSeed(int seed);`
    - `public void Begin();`
    - `public void Abort();`
    - `public CellSelectionOutcome SelectCell(int index);`

- [ ] **Step 1: Escribir las pruebas que fallan**

En `RearSensorMinigameTests.cs`, crear el vehículo de prueba, un `SensorScreen` del Trasero con el minijuego y los helpers `IndexOf(number)` y `Solve()` (pulsar los índices de 1, 2 y 3 en ese orden). Incluir como mínimo:

```csharp
[Test]
public void Begin_DealsExactlyTheNumbersOneTwoAndThree()
{
    minigame.Begin();

    CollectionAssert.AreEquivalent(new[] { 1, 2, 3 }, minigame.Cells.ToArray());
    Assert.AreEqual(3, minigame.Cells.Count);
    Assert.AreEqual(1, minigame.ExpectedNumber);
    Assert.IsTrue(minigame.IsActive);
}

[Test]
public void SelectingOneThenTwoThenThree_SolvesOnce_AndKeepsTheLayout()
{
    minigame.Begin();
    int[] layout = minigame.Cells.ToArray();

    Assert.AreEqual(CellSelectionOutcome.Correct, minigame.SelectCell(IndexOf(1)));
    CollectionAssert.AreEqual(layout, minigame.Cells.ToArray(), "Las casillas no se reordenan");

    Assert.AreEqual(CellSelectionOutcome.Correct, minigame.SelectCell(IndexOf(2)));
    CollectionAssert.AreEqual(layout, minigame.Cells.ToArray(), "Las casillas no se reordenan");

    Assert.AreEqual(CellSelectionOutcome.Solved, minigame.SelectCell(IndexOf(3)));
    Assert.IsFalse(minigame.IsActive);
    Assert.AreEqual(1, solvedCount);

    Assert.AreEqual(CellSelectionOutcome.Ignored, minigame.SelectCell(IndexOf(1)));
    Assert.AreEqual(1, solvedCount, "Una secuencia produce un único resultado");
}

[Test]
public void WrongNumber_DiscardsTheProgress_AndDealsANewLayout()
{
    minigame.Begin();
    Assert.AreEqual(CellSelectionOutcome.Correct, minigame.SelectCell(IndexOf(1)));

    Assert.AreEqual(CellSelectionOutcome.Failed, minigame.SelectCell(IndexOf(3)));
    Assert.AreEqual(1, minigame.ExpectedNumber);
    Assert.AreEqual(1, minigame.FailedAttempts);
    Assert.AreEqual(2, minigame.AttemptsGenerated);
    Assert.IsTrue(minigame.IsActive);
    Assert.AreEqual(0, solvedCount);
}

[Test]
public void SelectingTheSameNumberAgain_FailsAndRegenerates()
{
    minigame.Begin();
    Assert.AreEqual(CellSelectionOutcome.Correct, minigame.SelectCell(IndexOf(1)));

    Assert.AreEqual(CellSelectionOutcome.Failed, minigame.SelectCell(IndexOf(1)));
    Assert.AreEqual(1, minigame.ExpectedNumber);
    Assert.AreEqual(1, minigame.FailedAttempts);
}

[Test]
public void SelectingOutsideTheThreeCells_IsIgnored()
{
    minigame.Begin();
    int generated = minigame.AttemptsGenerated;

    Assert.AreEqual(CellSelectionOutcome.Ignored, minigame.SelectCell(-1));
    Assert.AreEqual(CellSelectionOutcome.Ignored, minigame.SelectCell(RearSensorMinigame.CellCount));
    Assert.AreEqual(generated, minigame.AttemptsGenerated);
    Assert.AreEqual(1, minigame.ExpectedNumber);
    Assert.IsTrue(minigame.IsActive);
}

[Test]
public void EveryGeneratedAttempt_ContainsExactlyOneTwoAndThree()
{
    var layouts = new HashSet<string>();
    for (int i = 0; i < 64; i++)
    {
        minigame.Begin();
        int[] cells = minigame.Cells.ToArray();
        CollectionAssert.AreEquivalent(new[] { 1, 2, 3 }, cells);
        CollectionAssert.AllItemsAreUnique(cells);
        layouts.Add(string.Join(string.Empty, cells));
    }

    Assert.Greater(layouts.Count, 1, "La distribución debe ser aleatoria");
}
```

Añadir además: `SelectingTwoOrThreeBeforeOne_Fails` (dos intentos nuevos, uno pulsando el 2 y otro el 3), `SelectingAnEarlierNumberWhenThreeIsExpected_Fails` (acertar 1 y 2, y fallar pulsando el 1 o el 2 en intentos separados), `LeavingHalfway_DiscardsProgress_AndTheNextAttemptStartsAtOne` (con `screen.BeginFocus()`, acertar el 1, `screen.EndFocus()`, comprobar `IsActive == false`, `solvedCount == 0`, sensor sin escaneo, `screen.BeginFocus()` y `ExpectedNumber == 1` con `AttemptsGenerated` mayor), `RemainingIdle_DoesNotResetTheSequence` (acertar el 1, `sensors.TickSensors(120f)`, seguir esperando el 2) y `SolvingOnTheScreen_StartsTheRearScanImmediately` (acertar 1-2-3 con la pantalla enfocada, `RearSensor.IsScanActive == true` y `CurrentScanId == 1`).

- [ ] **Step 2: Ejecutar las pruebas y ver que fallan**

Run:
`"/Applications/Unity/Hub/Editor/6000.0.83f1/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter RearSensorMinigameTests -testResults Logs/RearSensorMinigameTests.xml -quit`

Expected: no compila; `RearSensorMinigame` y `RearSensorCell` no existen. (Si el Editor está abierto, cerrarlo o usar Test Runner → EditMode.)

- [ ] **Step 3: Implementar `RearSensorCell` y `RearSensorMinigame`**

`RearSensorCell` es un marcador sin lógica.

`RearSensorMinigame`:
- `Cells` empieza en `{1, 2, 3}`; `ExpectedNumber = 1`; `IsActive = false`.
- `Begin()`: `IsActive = true; ExpectedNumber = 1; CorrectSelections = 0; GenerateArrangement();`
- `Abort()`: si no está activo no hace nada; si está activo, `IsActive = false; ExpectedNumber = 1; CorrectSelections = 0;` sin emitir `Solved`.
- `GenerateArrangement()`: Fisher-Yates sobre `{1,2,3}` con `System.Random` y `AttemptsGenerated++`.
- `SetRandomSeed(int)` reemplaza el `System.Random` (pruebas reproducibles).
- `SelectCell(int index)`:
  - `if (!IsActive || index < 0 || index >= CellCount) return Ignored;`
  - Si `Cells[index] != ExpectedNumber`: `FailedAttempts++; ExpectedNumber = 1; CorrectSelections = 0; GenerateArrangement(); return Failed;`
  - Si `ExpectedNumber == 3`: `CorrectSelections = 3; IsActive = false; Solved?.Invoke(0f); return Solved;` (desactivar **antes** de emitir evita resultados duplicados).
  - En otro caso: `ExpectedNumber++; CorrectSelections++; return Correct;`
- `Update()`: si `IsActive` y `mouse.leftButton.wasPressedThisFrame`, lanzar `Physics.RaycastAll` desde `Camera.main` con `QueryTriggerInteraction.Ignore`; elegir el impacto más cercano cuyo collider tenga `GetComponentInParent<RearSensorCell>()`; llamar `SelectCell(cell.Index)`. Si no hay celda, no hacer nada.

- [ ] **Step 4: Ejecutar las pruebas y ver que pasan**

Run: el mismo comando del Step 2.
Expected: PASS; `Logs/RearSensorMinigameTests.xml` con `result="Passed"`.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Sensors/RearSensorCell.cs Assets/Scripts/Sensors/RearSensorCell.cs.meta \
        Assets/Scripts/Sensors/RearSensorMinigame.cs Assets/Scripts/Sensors/RearSensorMinigame.cs.meta \
        Assets/Tests/Editor/RearSensorMinigameTests.cs Assets/Tests/Editor/RearSensorMinigameTests.cs.meta
git commit -m "feat(sensors): minijuego de tres casillas del Sensor Trasero (S3-08)"
```

---

### Task 2: Cobertura trasera y línea del terreno firme

**Files:**
- Create: `Assets/Scripts/Sensors/RearTerrainScanner.cs`
- Modify: `Assets/Scripts/Sensors/LateralTerrainScanner.cs` (solo el comentario de `TerrainEdgeScan`)
- Test: `Assets/Tests/Editor/RearTerrainScannerTests.cs`

**Interfaces:**
- Consumes: `TerrainEdgeScan` (definido en `LateralTerrainScanner.cs`), `Physics.RaycastAll`.
- Produces:
  - `public class RearTerrainScanner : MonoBehaviour` con:
    - `public bool IsConfigured { get; }` — verdadero solo si `CoverageRange > 0` y `CoverageHalfAngle > 0`.
    - `public float CoverageRange { get; }`, `public float CoverageHalfAngle { get; }`.
    - `public void ConfigureCoverage(float range, float halfAngle);` — clamp a `[0, ∞)` y `[0, 90]` (el semiángulo máximo conserva la cobertura estrictamente trasera).
    - `public bool IsAngleCovered(float angle);`
    - `public float CoverageRadius(float angle);`
    - `public bool IsInCoverage(Vector3 localPoint);`
    - `public bool IsFirmGround(float localX, float localZ);`
    - `public TerrainEdgeScan Scan();`
  - Campos serializados: `coverageRange = 0f`, `coverageHalfAngle = 0f`, `innerRadius = 2.2f`, `angleStep = 5f`, `radialStep = 0.5f`, `dropThreshold = 0.75f`, `probeHeight = 3f`, `probeDepth = 30f`, `groundLayers = ~0`.

- [ ] **Step 1: Escribir las pruebas que fallan**

En `RearTerrainScannerTests.cs`, colocar el vehículo en `(300, 0, 0)`, añadir un `BoxCollider` de carrocería y construir el suelo con cubos locales como en `LeftSensorMinigameTests.AddGround`. Incluir:

```csharp
[Test]
public void Coverage_IsOnlyAWideFanBehindTheVehicle()
{
    scanner.ConfigureCoverage(40f, 70f);

    Assert.IsTrue(scanner.IsConfigured);
    Assert.IsTrue(scanner.IsInCoverage(new Vector3(0f, 0f, -20f)));
    Assert.IsFalse(scanner.IsInCoverage(new Vector3(0f, 0f, 20f)), "Frente");
    Assert.IsFalse(scanner.IsInCoverage(new Vector3(20f, 0f, 0f)), "Lateral");
    Assert.IsFalse(scanner.IsInCoverage(new Vector3(0f, 0f, -45f)), "Fuera de alcance");
    Assert.IsFalse(scanner.IsInCoverage(new Vector3(0f, 0f, -1f)), "Dentro de la carrocería");
    Assert.AreEqual(40f, scanner.CoverageRadius(180f), 1e-3f);
    Assert.AreEqual(0f, scanner.CoverageRadius(0f), 1e-3f);
    Assert.AreEqual(0f, scanner.CoverageRadius(90f), 1e-3f);
}

[Test]
public void RearCliff_IsDelimitedByASingleLine()
{
    scanner.ConfigureCoverage(40f, 70f);
    AddGround(-100f, 100f, -10f, 100f); // el suelo termina 10 m detrás del vehículo

    TerrainEdgeScan scan = scanner.Scan();

    Assert.IsTrue(scan.HasEdge);
    Assert.AreEqual(1, scan.ContourChainCount, "Una sola línea de contorno");
    Assert.Greater(scan.ContourSegments.Count, 0);
    for (int i = 0; i < scan.SampleCount; i++)
    {
        if (scan.HasEdgeAt(i))
        {
            Assert.AreEqual(-10f, scan.GetEdgePoint(i).z, 0.15f, "La línea sigue el borde real");
        }
    }

    int rear = Enumerable.Range(0, scan.SampleCount).First(i => Mathf.Approximately(scan.GetAngle(i), 180f));
    Assert.AreEqual(10f, scan.GetEdgeDistance(rear), 0.15f);
}

[Test]
public void FrontCliff_IsNotDetectedByTheRearCoverage()
{
    scanner.ConfigureCoverage(40f, 70f);
    AddGround(-100f, 100f, -100f, 10f); // el suelo termina 10 m delante

    Assert.IsFalse(scanner.Scan().HasEdge);
}

[Test]
public void UnconfiguredCoverage_ReturnsAnEmptyScan()
{
    Assert.IsFalse(scanner.IsConfigured);
    Assert.IsFalse(scanner.IsInCoverage(new Vector3(0f, 0f, -10f)));
    TerrainEdgeScan scan = scanner.Scan();

    Assert.AreEqual(0, scan.SampleCount);
    Assert.IsFalse(scan.HasEdge);
    Assert.AreEqual(0, scan.ContourSegments.Count);
}
```

Añadir `SmallStepDown_IsStillFirmGround_ButADropIsAnEdge` (0.5 m no es borde; 1.0 m sí, con `dropThreshold = 0.75`) y `Coverage_ExcludesAnglesBeyondTheHalfAngle` (un punto a 71° del eje trasero con `halfAngle = 70` no está cubierto).

- [ ] **Step 2: Ejecutar las pruebas y ver que fallan**

Run:
`"/Applications/Unity/Hub/Editor/6000.0.83f1/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter RearTerrainScannerTests -testResults Logs/RearTerrainScannerTests.xml -quit`

Expected: no compila; `RearTerrainScanner` no existe.

- [ ] **Step 3: Implementar `RearTerrainScanner`**

- `IsConfigured => coverageRange > 0f && coverageHalfAngle > 0f`.
- `ConfigureCoverage(range, halfAngle)`: `coverageRange = Mathf.Max(0f, range); coverageHalfAngle = Mathf.Clamp(halfAngle, 0f, 90f);` (90° es el borde lateral exacto; el frente queda fuera).
- `IsAngleCovered(angle)`: `Mathf.Abs(Mathf.DeltaAngle(Mathf.Repeat(angle, 360f), 180f)) <= coverageHalfAngle + 1e-3f`.
- `CoverageRadius(angle)`: `!IsConfigured ? 0f : (IsAngleCovered(angle) ? coverageRange : 0f)`.
- `IsInCoverage(localPoint)`: si no está configurado, falso. Si está configurado, `flat = new Vector2(localPoint.x, localPoint.z)`; `distance = flat.magnitude`; verdadero solo si `distance >= innerRadius && distance <= coverageRange && IsAngleCovered(Atan2(flat.x, flat.y) * Rad2Deg)`.
- `Scan()`: si no está configurado, devolver `new TerrainEdgeScan(new float[0], new float[0], new float[0])`. Si está configurado, muestrear desde `180f - coverageHalfAngle` hasta `180f + coverageHalfAngle` con paso `Mathf.Max(2f, angleStep)`, calcular `CoverageRadius` y `FindEdge` por dirección, y devolver `new TerrainEdgeScan(angles, coverage, edges)`.
- `IsFirmGround`, `FindEdge` y `Refine`: portar sin cambios conceptuales desde `LateralTerrainScanner` (raycast hacia abajo desde `probeHeight`, ignorar los colliders hijos del vehículo y los triggers, comparar `groundY >= baseY - dropThreshold`, refinar por bisección con 6 iteraciones). La única diferencia es que `FindEdge` recibe el radio de la cobertura trasera.
- Actualizar el comentario de `TerrainEdgeScan` para decir que es un resultado genérico de escaneo de terreno (Izquierdo S3-06 / Trasero S3-08). No cambiar su lógica.

- [ ] **Step 4: Ejecutar las pruebas y ver que pasan**

Run: el mismo comando del Step 2.
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Sensors/RearTerrainScanner.cs Assets/Scripts/Sensors/RearTerrainScanner.cs.meta \
        Assets/Scripts/Sensors/LateralTerrainScanner.cs \
        Assets/Tests/Editor/RearTerrainScannerTests.cs Assets/Tests/Editor/RearTerrainScannerTests.cs.meta
git commit -m "feat(sensors): cobertura y línea del terreno firme del Sensor Trasero (S3-08)"
```

---

### Task 3: Pantalla del Trasero con casillas y mapa

**Files:**
- Create: `Assets/Scripts/Sensors/RearSensorScreenView.cs`
- Modify: `Assets/Scripts/Debug/ProvisionalSensorScreens.cs`
- Modify: `Assets/Tests/Editor/FrontSensorMinigameTests.cs`
- Test: `Assets/Tests/Editor/RearSensorScreenViewTests.cs`

**Interfaces:**
- Consumes: `RearSensorMinigame` y `RearSensorCell` (Task 1), `RearTerrainScanner` y `TerrainEdgeScan` (Task 2), `SensorScreen`, `VehicleSensorController`.
- Produces:
  - `public class RearSensorScreenView : MonoBehaviour` con:
    - `public RearTerrainScanner Scanner { get; set; }`
    - `public TerrainEdgeScan CurrentScan { get; }`
    - `public int TerrainScanCount { get; }`
    - `public bool IsCellsVisible { get; }`
    - `public bool IsMapVisible { get; }`
    - `public int VisibleCellCount { get; }`
    - `public int VisibleContourSegmentCount { get; }`
    - `public string MapCaption { get; }`
    - `public void Configure(RearSensorMinigame minigame, SensorScreen screen, GameObject cellsRoot, RearSensorCell[] cells, GameObject mapRoot, Transform[] contourBars, TextMesh caption, Vector2 vehiclePosition, float scale);`
    - `public void Refresh();`
  - `ProvisionalSensorScreens` construye la pantalla del Trasero con `RearSensorMinigame` + `RearSensorScreenView` y deja de añadirle `ProvisionalSensorMinigame`.

- [ ] **Step 1: Escribir las pruebas que fallan**

En `RearSensorScreenViewTests.cs`, montar vehículo + `RearTerrainScanner` + `VehicleSensorController` + asiento + `ProvisionalSensorScreens.Build`, obtener la pantalla del Trasero, su minijuego, su vista y las tres `RearSensorCell` ordenadas por `Index`. Reutilizar los helpers de las pruebas de S3-06: `AddGround(xMin, xMax, zMin, zMax, topY = 0)` construye una losa local; `AddRearCliff()` es `AddGround(-100f, 100f, -10f, 100f)`; `AddFlatGround()` es `AddGround(-100f, 100f, -100f, 100f)`; `Solve()` pulsa los índices de 1, 2 y 3. Incluir:

```csharp
[Test]
public void Screen_ShowsThreeNumberedCells_DuringTheAttempt()
{
    rearScreen.BeginFocus();
    view.Refresh();

    Assert.IsTrue(view.IsCellsVisible);
    Assert.AreEqual(3, view.VisibleCellCount);
    Assert.IsFalse(view.IsMapVisible);
    for (int i = 0; i < 3; i++)
    {
        Assert.AreEqual(minigame.Cells[i].ToString(), cells[i].Label.text);
    }
}

[Test]
public void Solving_ShowsOneContourLine_AndHidesTheCells()
{
    scanner.ConfigureCoverage(40f, 70f);
    AddRearCliff();
    rearScreen.BeginFocus();
    Solve();
    view.Refresh();

    Assert.IsFalse(view.IsCellsVisible);
    Assert.IsTrue(view.IsMapVisible);
    Assert.AreEqual("BORDE DE TERRENO FIRME", view.MapCaption);
    Assert.AreEqual(1, view.CurrentScan.ContourChainCount, "Una sola línea de contorno");
    Assert.Greater(view.VisibleContourSegmentCount, 0);
    Assert.AreEqual(view.CurrentScan.ContourSegments.Count, view.VisibleContourSegmentCount);
}

[Test]
public void UnconfiguredCoverage_ShowsTheWarning_WithoutALine()
{
    rearScreen.BeginFocus();
    Solve();
    view.Refresh();

    Assert.IsTrue(view.IsMapVisible);
    Assert.AreEqual("COBERTURA SIN CONFIGURAR", view.MapCaption);
    Assert.AreEqual(0, view.VisibleContourSegmentCount);
    Assert.AreEqual(0, view.CurrentScan.SampleCount);
}

[Test]
public void RearScan_DoesNotResampleOnTheFortyFpsUpdates()
{
    scanner.ConfigureCoverage(40f, 70f);
    AddRearCliff();
    rearScreen.BeginFocus();
    Solve();
    view.Refresh();

    TerrainEdgeScan firstScan = view.CurrentScan;
    int scans = view.TerrainScanCount;

    sensors.TickSensors(0.03f); // una actualización de 40 fps
    view.Refresh();

    Assert.AreEqual(scans, view.TerrainScanCount);
    Assert.AreSame(firstScan, view.CurrentScan);
}
```

Añadir `Screen_OnFlatGround_SaysThereIsNoEdge`, `Screen_HidesTheMapWhenTheScanEnds` (`sensors.TickSensors(14f)` y `IsMapVisible == false`), `RearScreen_UsesTheRealMinigame_AndTheRightKeepsTheProvisionalOne` y `Screen_LabelsUseOnlyTheThreeNumbers`.

- [ ] **Step 2: Ejecutar las pruebas y ver que fallan**

Run:
`"/Applications/Unity/Hub/Editor/6000.0.83f1/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter RearSensorScreenViewTests -testResults Logs/RearSensorScreenViewTests.xml -quit`

Expected: no compila; `RearSensorScreenView` no existe y el Trasero sigue con el minijuego provisional.

- [ ] **Step 3: Implementar `RearSensorScreenView`**

`RearSensorScreenView`:
- `Refresh()` llama `DrawCells()` y `DrawMap()`.
- `DrawCells()`: activa `cellsRoot` solo si `minigame != null && minigame.IsActive`; para cada `i`, asigna `cells[i].Label.text = minigame.Cells[i].ToString()`. No cambia colores ni añade marcas de selección.
- `DrawMap()`: con `SensorBase sensor = screen != null ? screen.Sensor : null`, activa `mapRoot` solo si `sensor != null && sensor.IsScanActive`. Si no hay escaneo, resetea `shownScanId = -1` y `shownSegmentCount = 0`. Si `sensor.CurrentScanId != shownScanId`, guarda el id, ejecuta `CurrentScan = Scanner != null ? Scanner.Scan() : null`, incrementa `TerrainScanCount` y llama `DrawScan()`. **No** usa `UpdateCountInCurrentScan`.
- `DrawScan()`: activa exactamente `scan.ContourSegments.Count` barras de contorno con `PlaceBar`; no dibuja el abanico de cobertura ni puntos de muestreo, solo la única línea; escribe la leyenda:
  - sin escáner: `SIN ESCÁNER DE TERRENO`;
  - `!Scanner.IsConfigured`: `COBERTURA SIN CONFIGURAR`;
  - `scan.HasEdge`: `BORDE DE TERRENO FIRME`;
  - si no: `SIN BORDE EN LA COBERTURA`.
- `Scanner` se resuelve como en `LeftSensorScreenView`: `screen.SensorController.GetComponentInParent<RearTerrainScanner>()`, luego `GetComponentInParent`, luego `FindFirstObjectByType`.
- `LateUpdate()` llama `Refresh()`.
- `VisibleCellCount`/`VisibleContourSegmentCount` devuelven 0 cuando el grupo correspondiente está oculto; `MapCaption` lee el `TextMesh`.

- [ ] **Step 4: Construir el panel del Trasero en `ProvisionalSensorScreens`**

- `bool isRear = type == SensorType.Trasero; bool hasPanel = isFront || isLeft || isRear;`
- Añadir `RearSensorMinigame rearMinigame` y su rama (antes del `ProvisionalSensorMinigame`).
- `BuildRearPanel(root, screen, minigame, labelDepth)`:
  - Panel girado `Quaternion.Euler(0f, 180f, 0f)`, igual que los paneles de S3-04/S3-06.
  - `cellsRoot` con tres cubos de `0.18 × 0.16 × 0.012` separados `0.04`, centrados en `y = 0.02`; cada cubo con `keepCollider: true` y un `RearSensorCell` cuyo `Index` es 0, 1 o 2.
  - Un `TextMesh` por casilla, hijo de `cellsRoot`, en la misma posición y con `characterSize = 0.02`, para que se oculte junto con las casillas; asignarlo a `RearSensorCell.Label`.
  - `mapRoot` con icono del vehículo en `(0, 0.16)`, `RearMapPoolSize = 91` barras de contorno (media vuelta a paso mínimo de 2°), sin puntos de cobertura, y leyenda en `y = -0.235`.
  - Color de cobertura: `CoverageColor` existente (morado); contorno: `ContourColor` existente (ámbar). No usar rojo.
  - `RearSensorScreenView.Configure(...)` con `RearMapVehiclePosition = (0, 0.16)` y `RearMapScale = 0.005`.
- Actualizar el comentario de la clase: solo la pantalla Derecha conserva el minijuego provisional.
- Actualizar `FrontSensorMinigameTests.FrontScreen_UsesTheRealMinigame_RightAndRearKeepTheProvisionalOne` para que solo espere `ProvisionalSensorMinigame` en `SensorType.Derecho`, y renombrarlo a `FrontScreen_UsesTheRealMinigame_OnlyTheRightKeepsTheProvisionalOne`.

- [ ] **Step 5: Ejecutar las pruebas y ver que pasan**

Run:
`"/Applications/Unity/Hub/Editor/6000.0.83f1/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter RearSensorScreenViewTests -testResults Logs/RearSensorScreenViewTests.xml -quit`

Y después:
`"...Unity" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter FrontSensorMinigameTests -testResults Logs/FrontSensorMinigameTests.xml -quit`

Expected: PASS en ambas clases.

- [ ] **Step 6: Commit**

```bash
git add Assets/Scripts/Sensors/RearSensorScreenView.cs Assets/Scripts/Sensors/RearSensorScreenView.cs.meta \
        Assets/Scripts/Debug/ProvisionalSensorScreens.cs \
        Assets/Tests/Editor/RearSensorScreenViewTests.cs Assets/Tests/Editor/RearSensorScreenViewTests.cs.meta \
        Assets/Tests/Editor/FrontSensorMinigameTests.cs
git commit -m "feat(sensors): pantalla del Sensor Trasero con casillas y mapa (S3-08)"
```

---

### Task 4: Integración en `SampleScene` y regresión

**Files:**
- Modify: `Assets/Scenes/SampleScene.unity`
- Modify: `Assets/Tests/Editor/SampleSceneHierarchyTests.cs`

**Interfaces:**
- Consumes: `RearTerrainScanner` (Task 2).
- Produces: `Rover_Vehicle` tiene un `RearTerrainScanner` con `coverageRange: 0` y `coverageHalfAngle: 0`; `IsConfigured == false`.

- [ ] **Step 1: Escribir la prueba que falla**

Añadir a `SampleSceneHierarchyTests.cs`:

```csharp
[Test]
public void SampleScene_RoverVehicleHasAnUnconfiguredRearTerrainScanner()
{
    EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

    var vehicle = GameObject.Find("Rover_Vehicle");
    Assert.IsNotNull(vehicle, "Rover_Vehicle debe existir en SampleScene");

    var scanner = vehicle.GetComponent<RearTerrainScanner>();
    Assert.IsNotNull(scanner, "Rover_Vehicle necesita el escáner del Sensor Trasero");
    Assert.AreEqual(0f, scanner.CoverageRange);
    Assert.AreEqual(0f, scanner.CoverageHalfAngle);
    Assert.IsFalse(scanner.IsConfigured,
        "La cobertura trasera sigue pendiente de calibración; no se inventan valores");
}
```

- [ ] **Step 2: Ejecutar la prueba y ver que falla**

Run:
`"/Applications/Unity/Hub/Editor/6000.0.83f1/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter SampleSceneHierarchyTests -testResults Logs/SampleSceneHierarchyTests.xml -quit`

Expected: FAIL; `scanner` es null.

- [ ] **Step 3: Añadir el componente a `Rover_Vehicle` en la escena**

En `Assets/Scenes/SampleScene.unity`:
- Añadir `- component: {fileID: 783399361}` a la lista `m_Component` del GameObject `Rover_Vehicle` (fileID `783399351`).
- Añadir el bloque `MonoBehaviour` con `m_Script` igual al GUID que Unity asigne en `Assets/Scripts/Sensors/RearTerrainScanner.cs.meta`, `m_GameObject: {fileID: 783399351}` y estos valores serializados:

```yaml
--- !u!114 &783399361
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: 783399351}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {fileID: 11500000, guid: <GUID de RearTerrainScanner.cs.meta>, type: 3}
  m_Name: 
  m_EditorClassIdentifier: 
  coverageRange: 0
  coverageHalfAngle: 0
  innerRadius: 2.2
  angleStep: 5
  radialStep: 0.5
  dropThreshold: 0.75
  probeHeight: 3
  probeDepth: 30
  groundLayers:
    serializedVersion: 2
    m_Bits: 4294967295
```

No cambiar `Ground_Terrain`, `PlayerSeat` ni ningún otro componente. La cobertura queda deliberadamente sin calibrar.

- [ ] **Step 4: Ejecutar la prueba y la suite completa**

Run: el comando del Step 2.
Expected: PASS.

Después, ejecutar las clases afectadas y la suite EditMode completa:
`RearSensorMinigameTests`, `RearTerrainScannerTests`, `RearSensorScreenViewTests`, `FrontSensorMinigameTests`, `SampleSceneHierarchyTests`, `SensorScreenAccessTests`, `LeftSensorMinigameTests`, `SensorBaseTests`, `VehicleSensorControllerTests`.

Expected: toda la suite en verde; ninguna prueba existente de S3-06/S3-03 cambia de comportamiento.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scenes/SampleScene.unity Assets/Tests/Editor/SampleSceneHierarchyTests.cs
git commit -m "chore(sensors): conectar el escáner trasero sin calibrar en SampleScene (S3-08)"
```

---

## Verificación en Play Mode

1. Play en `SampleScene`, girar a la pared trasera (detrás del asiento) y apuntar la retícula a «SENSOR TRASERO»; hacer clic.
2. Aparecen tres casillas en fila con el 1, el 2 y el 3 en orden aleatorio. Pulsar 1 → 2 → 3: las casillas desaparecen y el mapa aparece de inmediato.
3. Pulsar un número equivocado o volver a pulsar uno ya acertado: se genera un acomodo nuevo y se vuelve a esperar el 1. Salir con «▼ DESCONECTAR» a medias y volver: el intento empieza de nuevo por el 1.
4. Con la escena sin calibrar, el mapa muestra `COBERTURA SIN CONFIGURAR` y no dibuja ninguna línea. Esto es lo acordado: no se inventan alcance ni ángulo.
5. Para comprobar la línea antes de la calibración, poner temporalmente en el Inspector del `RearTerrainScanner` de `Rover_Vehicle` `coverageRange = 40` y `coverageHalfAngle = 70` (sin guardar la escena) y colocar el vehículo junto a un desnivel; el mapa debe mostrar **una sola** línea de contorno, no varias cotas. La verificación reproducible de la línea se hace en EditMode con los barrancos construidos por las pruebas.
6. La pantalla no se actualiza a 40 fps: la línea se calcula una vez al iniciar el escaneo. El ciclo de 13 s y el retorno automático no se modifican en esta entrega.

## Self-Review

- **Cobertura de la spec:** E1 → Task 1/3 (`Begin` y tres casillas); E2 → Task 1/3 (1→2→3 y transición); E3 → Task 1 (acomodo conservado); E4 → Task 1 (fallo y regeneración); E5 → Task 1 (`EndFocus`/`Abort`); E6 → Task 1 (`RemainingIdle_...`); E7 → Task 2/3 (línea única); E8 → Task 2 (solo abanico trasero); E9 → Task 2/3 (sin 40 fps ni efectos nuevos).
- **Valores pendientes:** no se escribe ninguna cifra de alcance/ángulo en la escena; `ConfigureCoverage` solo se usa en pruebas. El aviso `COBERTURA SIN CONFIGURAR` es explícito.
- **Consistencia de tipos:** `Cells` es `IReadOnlyList<int>` en Task 1 y se consume como tal en Task 3; `TerrainEdgeScan` es el mismo tipo en Task 2 y Task 3; `ConfigureCoverage(float, float)` es la única puerta de calibración.
- **Review Focus:** cada línea tiene su prueba en la tarea que posee el código (Task 1 para clics/secuencia/abandono, Task 2 para cobertura/sin calibrar, Task 3 para la línea única).
- **Proporción:** el plan fija nombres, firmas, valores y pruebas; no transcribe los cuerpos completos de `RearTerrainScanner` ni de la vista.
