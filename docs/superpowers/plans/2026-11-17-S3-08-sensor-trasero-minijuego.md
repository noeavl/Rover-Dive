# S3-08 — Sensor Trasero: minijuego de tres casillas y línea del terreno firme — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** En la pantalla del Sensor Trasero, el jugador resuelve una fila de tres casillas pulsando 1 → 2 → 3 en ese orden, sin importar la posición; al completar el 3 se ocultan las casillas y se muestra de inmediato una única línea de contorno del borde del terreno firme detrás del vehículo, calculada una sola vez al iniciar el escaneo.

**Architecture:**

- `RearSensorMinigame : ISensorMinigame` (en la pantalla del Trasero): reparte aleatoriamente los números 1, 2 y 3 en tres casillas, acepta solo la secuencia 1 → 2 → 3, regenera el acomodo y vuelve al 1 tras un error o una salida, y emite `Solved` una única vez. El clic se resuelve con `Physics.RaycastAll` desde el mouse contra los colliders de las celdas, de modo que un clic fuera de las tres casillas no avanza nada.
- `RearTerrainScanner` (en `Rover_Vehicle`): cobertura fija en abanico hacia atrás (-Z local), calibrada a **62.5 m de alcance** (2.5 × el alcance lateral del Izquierdo, 25 m) y **45° de semiángulo** (90° total); sondea el suelo hacia abajo en cada dirección y devuelve un `TerrainEdgeScan` reutilizado de S3-06 con la distancia al borde del terreno firme. El código conserva el modo sin calibrar (0/0) como salvaguarda y para las pruebas, pero la escena queda calibrada.
- `RearSensorScreenView`: dibuja las tres casillas con sus números durante el intento y, al resolverse, oculta las casillas y dibuja el mapa con el **abanico de cobertura como puntos**, **una sola** línea de contorno y el **marcador azul del monstruo** si un `RearSensorMonster` está dentro de la cobertura. Solo vuelve a sondear cuando cambia `CurrentScanId`; ignora las actualizaciones de 40 fps y el ciclo de 13 s, que son de S3-09.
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
- La cobertura es un único abanico fijo orientado hacia atrás (-Z local del vehículo), **calibrado a 62.5 m de alcance y ±45°** (90° total, según el abanico rojo de la referencia). El alcance sale de la regla de producto **2.5 × el alcance lateral del Sensor Izquierdo** (`LateralTerrainScanner.LateralRange`, 25 m). No se ajusta manualmente desde la interfaz ni detecta frente ni laterales superiores.
- El código conserva el modo **sin calibrar** (`coverageRange = 0`, `coverageHalfAngle = 0`) como salvaguarda y para las pruebas de contrato; en ese modo no dibuja línea y la pantalla muestra `COBERTURA SIN CONFIGURAR`. La escena de `SampleScene` **sí está calibrada** (`62.5` / `45`).
- El resultado es **una sola cota**: una única línea de contorno del límite del terreno firme. Se dibuja además la **capa topográfica del abanico** como puntos de cobertura (como el Izquierdo) y el **marcador azul del monstruo** cuando un `RearSensorMonster` está dentro de la cobertura. No se añaden varias cotas, malla completa, texturas, imagen de cámara, mapa 3D, ruta recomendada, alertas, otros marcadores de objetos ni el círculo azul fuera de la cobertura. El abanico usa el color de cobertura existente (morado), no rojo.
- **Efecto completo (decisión de producto, 2026-11-17):** el marcador azul del monstruo se adelanta de S3-09 a petición del usuario. El monstruo de la escena de pruebas es un target provisional sin IA, sin collider y sin efectos; la actualización continua, el ciclo de 13 s, el retorno automático y los efectos del sensor siguen fuera de esta entrega.
- Solo se implementa la obtención y presentación **inicial** de la línea. No se recalcula a 40 fps, no se implementa el ciclo de 13 s ni el retorno automático de S3-09. No se sustituyen por otro temporizador o ciclo inventado.
- No se tocan `RearSensor`, `SensorEffectsManager` ni la configuración de efectos: el consumo, la Atracción, la Reacción y el Área de Atracción siguen siendo los genéricos de S3-01/S3-02 y no forman parte de esta entrega.
- No se añaden controles de acceso/salida, cambios de cámara ni navegación de cabina: todo eso es S3-03.
- Todo el código nuevo vive en `Assets/Scripts/Sensors/` y las pruebas en `Assets/Tests/Editor/`. Se mantiene el estilo existente de pantallas 3D provisionales.

## Review Focus

1. **Clic fuera de las casillas que avanza la secuencia:** un clic en el marco o en el fondo de la pantalla no debe contar como 1, 2 ni 3. Test: `SelectingOutsideTheThreeCells_IsIgnored`.
2. **Re-pulsar un número ya acertado:** después de acertar el 1, volver a pulsar el 1 debe fallar y regenerar, no ignorarse. Test: `SelectingTheSameNumberAgain_FailsAndRegenerates`.
3. **Progreso conservado al abandonar:** salir después del 1 o del 1 y 2 no debe permitir continuar desde el número pendiente al volver. Test: `LeavingHalfway_DiscardsProgress_AndTheNextAttemptStartsAtOne`.
4. **Acomodo inválido o no aleatorio:** cada intento debe contener exactamente 1, 2 y 3, sin repetidos ni huecos; que un acomodo se repita por azar es válido. Test: `EveryGeneratedAttempt_ContainsExactlyOneTwoAndThree`.
5. **Capa topográfica y marcador:** en suelo plano el mapa debe mostrar los puntos del abanico (no quedar vacío), la línea solo si hay borde, y el marcador azul solo si un `RearSensorMonster` está dentro de la cobertura. Tests: `Screen_DrawsTheCoverageFan_OnFlatGround`, `Screen_ShowsTheMonsterMarker_InsideTheRearFan`, `Screen_HidesTheMonsterMarker_OutsideTheRearFan`, `Coverage_IsOnlyAWideFanBehindTheVehicle`, `UnconfiguredCoverage_ReturnsAnEmptyScan`, `RearCliff_IsDelimitedByASingleLine`.

---

## Contexto de partida y decisiones

- **S3-03 ya resuelve:** apuntado, resaltado, acercamiento, cursor libre, botón «DESCONECTAR», `SensorScreen.BeginFocus/EndFocus` y el aborto del minijuego al salir. S3-08 solo implementa `ISensorMinigame` y la vista de la pantalla.
- **S3-06 ya aporta:** `TerrainEdgeScan` (radios de cobertura, distancias al borde, segmentos del contorno) y el patrón de pantalla 3D con mapa. Se reutiliza `TerrainEdgeScan`; no se refactoriza `LateralTerrainScanner` para no tocar S3-06.
- **Marco del vehículo:** +Z = frente, -Z = atrás, +X = derecha. Los ángulos de `TerrainEdgeScan` van en grados desde el frente en sentido horario: 0 = frente, 90 = derecha, 180 = atrás, 270 = izquierda. La cobertura trasera se muestrea entre `180 - halfAngle` y `180 + halfAngle`.
- **Terreno firme:** hay suelo bajo el punto y no está más de `dropThreshold` (0.75 m por defecto) por debajo de la base del vehículo. Un obstáculo sobre el suelo no es un barranco.
- **Calibración aprobada (2026-11-17):** alcance trasero = **2.5 × el alcance lateral del Izquierdo** = `2.5 × 25 m = 62.5 m`; semiángulo = **45°** (±45°, 90° total) según el abanico rojo de la referencia. La escena usa `coverageRange: 62.5` y `coverageHalfAngle: 45`; la prueba de escena verifica además la relación `2.5 × LateralTerrainScanner.LateralRange`. El modo 0/0 sigue existiendo para las pruebas de contrato.
- **Escena de pruebas:** `SampleScene` no tiene un barranco trasero cerca del vehículo (el suelo es una losa de 300 × 300 m). La línea se verifica en EditMode construyendo barrancos; en Play, con la cobertura calibrada y suelo plano, el mapa muestra `SIN BORDE EN LA COBERTURA` (no `COBERTURA SIN CONFIGURAR`). No se añade geometría nueva a la escena.
- **Capa topográfica y marcador (2026-11-17):** la pantalla debe mostrar el abanico de cobertura como puntos, una sola cota y el marcador azul si un `RearSensorMonster` entra en la cobertura. El monstruo de la escena de pruebas es un target provisional sin IA; la actualización continua, el ciclo de 13 s y los efectos siguen en S3-09.
- **40 fps y 13 s:** `RearSensor` ya emite actualizaciones genéricas de S3-01. S3-08 **no** las usa para volver a sondear; la vista solo reacciona al cambio de `CurrentScanId`. El ciclo completo y el retorno automático quedan para S3-09.

## File Structure

| Path | Acción | Responsabilidad |
|---|---|---|
| `Assets/Scripts/Sensors/RearSensorCell.cs` | Create | Marcador de una casilla: índice y `TextMesh` del número. |
| `Assets/Scripts/Sensors/RearSensorMinigame.cs` | Create | Reparto aleatorio, secuencia 1→2→3, fallo con regeneración, abandono y clic por raycast. |
| `Assets/Scripts/Sensors/RearTerrainScanner.cs` | Create | Cobertura trasera fija, sondeo de terreno firme y `TerrainEdgeScan`. |
| `Assets/Scripts/Sensors/RearSensorScreenView.cs` | Create + Modify | Casillas con números, abanico de cobertura, una línea de contorno, marcador azul del monstruo, leyenda y re-sondeo solo por escaneo. |
| `Assets/Scripts/Sensors/RearSensorMonster.cs` | Create | Marcador del monstruo para la pantalla trasera (target provisional). |
| `Assets/Scripts/Debug/ProvisionalRearMonster.cs` | Create | Monstruo provisional de la escena de pruebas, 25 m detrás del vehículo, sin collider. |
| `Assets/Scripts/Debug/ProvisionalSensorScreens.cs` | Modify | Panel del Trasero: casillas, números, abanico de cobertura, marcador azul y `RearSensorScreenView`. |
| `Assets/Scripts/Debug/CabinTestRig.cs` | Modify | Crea el monstruo provisional al cargar la escena de pruebas. |
| `Assets/Scripts/Sensors/LateralTerrainScanner.cs` | Modify | Solo el comentario de `TerrainEdgeScan`: pasa a ser un resultado genérico de terreno (Izquierdo/Trasero). |
| `Assets/Scenes/SampleScene.unity` | Modify | `RearTerrainScanner` en `Rover_Vehicle` con cobertura calibrada 62.5 m / ±45° (2.5 × el alcance lateral del Izquierdo). |
| `Assets/Tests/Editor/RearSensorMinigameTests.cs` | Create | Lógica del minijuego y conexión con `SensorScreen`/`RearSensor`. |
| `Assets/Tests/Editor/RearTerrainScannerTests.cs` | Create | Cobertura, terreno firme, barranco trasero, no detección frontal y sin calibrar. |
| `Assets/Tests/Editor/RearSensorScreenViewTests.cs` | Create + Modify | Casillas, abanico de cobertura, línea única, marcador azul, aviso sin calibrar y no re-sondeo. |
| `Assets/Tests/Editor/FrontSensorMinigameTests.cs` | Modify | El Trasero ya no usa el minijuego provisional; solo la Derecha. |
| `Assets/Tests/Editor/SampleSceneHierarchyTests.cs` | Modify | `Rover_Vehicle` tiene `RearTerrainScanner` calibrado y la relación 2.5 × alcance del Izquierdo. |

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

### Task 4: Integración en `SampleScene` y calibración de la cobertura

**Files:**
- Modify: `Assets/Scenes/SampleScene.unity`
- Modify: `Assets/Tests/Editor/SampleSceneHierarchyTests.cs`

**Interfaces:**
- Consumes: `RearTerrainScanner`, `LateralTerrainScanner.LateralRange` (Task 2).
- Produces: `Rover_Vehicle` tiene un `RearTerrainScanner` con `coverageRange: 62.5` y `coverageHalfAngle: 45`; `IsConfigured == true`; la prueba de escena verifica la relación `coverageRange == 2.5 × LateralRange` del Izquierdo.

**Calibración (decisión de producto, 2026-11-17):** el alcance trasero es **2.5 × el alcance lateral del Sensor Izquierdo**: `2.5 × 25 m = 62.5 m`. El semiángulo es **45°** (±45°, 90° total), tomado del abanico rojo de la referencia. El componente ya existe en la escena desde `f6f2c75` con 0/0; esta tarea cambia solo esos dos valores y actualiza la prueba.

- [ ] **Step 1: Escribir la prueba que falla**

Sustituir la prueba `SampleScene_RoverVehicleHasAnUnconfiguredRearTerrainScanner` de `SampleSceneHierarchyTests.cs` por:

```csharp
[Test]
public void SampleScene_RoverVehicleHasTheCalibratedRearTerrainScanner()
{
    EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

    var vehicle = GameObject.Find("Rover_Vehicle");
    Assert.IsNotNull(vehicle, "Rover_Vehicle debe existir en SampleScene");

    var scanner = vehicle.GetComponent<RearTerrainScanner>();
    Assert.IsNotNull(scanner, "Rover_Vehicle necesita el escáner del Sensor Trasero");

    var left = vehicle.GetComponent<LateralTerrainScanner>();
    Assert.IsNotNull(left, "Rover_Vehicle necesita el escáner del Sensor Izquierdo");

    Assert.AreEqual(25f, left.LateralRange, 1e-3f,
        "El alcance lateral del Izquierdo es la base de calibración");
    Assert.AreEqual(2.5f * left.LateralRange, scanner.CoverageRange, 1e-3f,
        "El Trasero cubre 2.5 veces el alcance del Izquierdo");
    Assert.AreEqual(62.5f, scanner.CoverageRange, 1e-3f);
    Assert.AreEqual(45f, scanner.CoverageHalfAngle, 1e-3f);
    Assert.IsTrue(scanner.IsConfigured);
}
```

- [ ] **Step 2: Ejecutar la prueba y ver que falla**

Run:
`"/Applications/Unity/Hub/Editor/6000.0.83f1/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter SampleSceneHierarchyTests -testResults Logs/SampleSceneHierarchyTests.xml -quit`

Expected: FAIL; `CoverageRange` es 0 y `CoverageHalfAngle` es 0, así que la prueba de calibración no se cumple. (En este Unity, ejecutar sin `-quit`: con `-quit` el runner no llega a arrancar.)

- [ ] **Step 3: Calibrar el componente existente en la escena**

En `Assets/Scenes/SampleScene.unity`, buscar el bloque `--- !u!114 &783399361` de `Rover_Vehicle` y cambiar solo:

```yaml
  coverageRange: 0
  coverageHalfAngle: 0
```

por:

```yaml
  coverageRange: 62.5
  coverageHalfAngle: 45
```

No cambiar `m_Script`, `m_GameObject`, `innerRadius`, `angleStep`, `radialStep`, `dropThreshold`, `probeHeight`, `probeDepth`, `groundLayers`, `Ground_Terrain`, `PlayerSeat` ni ningún otro componente. El `LateralTerrainScanner` conserva `lateralRange: 25`.

- [ ] **Step 4: Ejecutar la prueba y la regresión nombrada**

Run: el comando del Step 2.
Expected: PASS.

Después, ejecutar las clases afectadas: `RearSensorMinigameTests`, `RearTerrainScannerTests`, `RearSensorScreenViewTests`, `FrontSensorMinigameTests`, `SensorScreenAccessTests`, `LeftSensorMinigameTests`, `SensorBaseTests`, `VehicleSensorControllerTests`.
Expected: todas en verde.

No se exige la suite EditMode completa: el baseline `48d47fe` ya tiene 5 fallos en `SampleSceneHierarchyTests` y 2 fallos de coma flotante en `Scenario1`/`Scenario6`, y `DirectionLeverBuilderTests` guarda escena/prefab/materiales como efecto secundario. Si se ejecuta, restaurar esos assets antes de commitear.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scenes/SampleScene.unity Assets/Tests/Editor/SampleSceneHierarchyTests.cs
git commit -m "feat(sensors): calibrar la cobertura del Sensor Trasero (S3-08)"
```

---

### Task 5: Capa topográfica del abanico y marcador azul del monstruo

**Motivo:** la pantalla trasera solo pintaba la línea cuando había borde; en suelo plano quedaba vacía (solo la leyenda). El efecto del GDD incluye una capa topográfica sobre la zona trasera y el marcador azul del monstruo si entra en la cobertura. Se adelanta el marcador de S3-09 a petición de producto; el monstruo de la escena de pruebas es un target provisional sin IA, sin collider y sin efectos. La actualización continua, el ciclo de 13 s y los efectos siguen fuera.

**Files:**
- Create: `Assets/Scripts/Sensors/RearSensorMonster.cs`
- Create: `Assets/Scripts/Debug/ProvisionalRearMonster.cs`
- Modify: `Assets/Scripts/Sensors/RearSensorScreenView.cs`
- Modify: `Assets/Scripts/Debug/ProvisionalSensorScreens.cs`
- Modify: `Assets/Scripts/Debug/CabinTestRig.cs`
- Test: `Assets/Tests/Editor/RearSensorScreenViewTests.cs`

**Interfaces:**
- `public class RearSensorMonster : MonoBehaviour` — marcador vacío sobre el monstruo.
- `public static class ProvisionalRearMonster` con `Distance = 25f`, `Height = 1f` y `public static GameObject Build(Transform vehicle)`; crea una esfera azul sin collider detrás del vehículo y le añade `RearSensorMonster`.
- `RearSensorScreenView`:
  - `public RearSensorMonster Monster { get; set; }`
  - `public int VisibleCoverageDotCount { get; }` — 0 si el mapa está oculto.
  - `public bool IsMonsterMarkerVisible { get; }`
  - `Configure(..., GameObject map, Transform[] coverage, Transform[] contour, Transform monsterMarker, TextMesh caption, Vector2 vehiclePosition, float scale)`.
  - `DrawScan()` activa los puntos del abanico hasta `scan.SampleCount` y los coloca con `scan.GetCoveragePoint(i)`.
  - `DrawMonster()` se llama en cada `Refresh`/`LateUpdate` mientras el mapa está visible; resuelve el `RearSensorMonster` de la escena si no está asignado, transforma su posición al espacio del vehículo y, si `scanner.IsInCoverage(local)`, coloca el marcador azul en el mapa; si no, lo oculta.

- [ ] **Step 1: Escribir las pruebas que fallan**

En `RearSensorScreenViewTests.cs`, añadir el helper:

```csharp
private RearSensorMonster AddMonster(Vector3 localPosition)
{
    var go = new GameObject("Monster_S3-08_Test");
    go.transform.SetParent(vehicleGO.transform, false);
    go.transform.localPosition = localPosition;
    var monster = go.AddComponent<RearSensorMonster>();
    view.Monster = monster;
    return monster;
}
```

Añadir:

```csharp
[Test]
public void Screen_DrawsTheCoverageFan_OnFlatGround()
{
    scanner.ConfigureCoverage(62.5f, 45f);
    AddFlatGround();
    rearScreen.BeginFocus();
    Solve();
    view.Refresh();

    Assert.IsTrue(view.IsMapVisible);
    Assert.Greater(view.VisibleCoverageDotCount, 0);
    Assert.AreEqual("SIN BORDE EN LA COBERTURA", view.MapCaption);
}

[Test]
public void Screen_ShowsTheMonsterMarker_InsideTheRearFan()
{
    scanner.ConfigureCoverage(62.5f, 45f);
    AddFlatGround();
    AddMonster(new Vector3(0f, 0f, -25f));
    rearScreen.BeginFocus();
    Solve();
    view.Refresh();

    Assert.IsTrue(view.IsMonsterMarkerVisible);
}

[Test]
public void Screen_HidesTheMonsterMarker_OutsideTheRearFan()
{
    scanner.ConfigureCoverage(62.5f, 45f);
    AddFlatGround();
    AddMonster(new Vector3(0f, 0f, 25f)); // delante del vehículo
    rearScreen.BeginFocus();
    Solve();
    view.Refresh();

    Assert.IsFalse(view.IsMonsterMarkerVisible);
}

[Test]
public void Screen_HidesTheMonsterMarker_WhenTheScanEnds()
{
    scanner.ConfigureCoverage(62.5f, 45f);
    AddFlatGround();
    AddMonster(new Vector3(0f, 0f, -25f));
    rearScreen.BeginFocus();
    Solve();
    view.Refresh();
    Assert.IsTrue(view.IsMonsterMarkerVisible);

    sensors.TickSensors(14f);
    view.Refresh();
    Assert.IsFalse(view.IsMonsterMarkerVisible);
}

[Test]
public void ProvisionalRearMonster_IsCreatedBehindTheVehicle()
{
    var vehicle = new GameObject("Vehicle_Monster_Test");
    vehicle.transform.position = new Vector3(300f, 0f, 0f);

    GameObject monster = ProvisionalRearMonster.Build(vehicle.transform);

    Assert.IsNotNull(monster);
    Assert.Less(Vector3.Dot(monster.transform.position - vehicle.transform.position, vehicle.transform.forward), 0f);
    Assert.IsNotNull(monster.GetComponent<RearSensorMonster>());
    Assert.IsNull(monster.GetComponent<Collider>(), "El monstruo provisional no debe estorbar los raycasts");
    Object.DestroyImmediate(monster);
    Object.DestroyImmediate(vehicle);
}
```

- [ ] **Step 2: Ejecutar las pruebas y ver que fallan**

Run:
`"/Applications/Unity/Hub/Editor/6000.0.83f1/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter RearSensorScreenViewTests -testResults Logs/RearSensorScreenViewTests-fan.xml -logFile Logs/rear-view-fan-red.log`

Expected: no compila; faltan `RearSensorMonster`, `ProvisionalRearMonster`, `Monster`, `VisibleCoverageDotCount` e `IsMonsterMarkerVisible`.

- [ ] **Step 3: Implementar la capa, el marcador y el monstruo provisional**

- `RearSensorMonster.cs`: componente vacío con XML doc que indique que es el target provisional del monstruo.
- `ProvisionalRearMonster.cs`: `Build(Transform vehicle)` crea `GameObject.CreatePrimitive(PrimitiveType.Sphere)`, lo coloca en `vehicle.position - vehicle.forward * Distance + Vector3.up * Height`, lo escala a ~1.5 m, le quita el collider, le pone color azul (`_BaseColor`/`_Color` y emisión) y le añade `RearSensorMonster`. Sin padre (queda en el mundo, como los Interesados provisionales). Devuelve el GameObject.
- `CabinTestRig.Build`: después de `ProvisionalInterestedTargets.Build(vehicle)`, llamar `ProvisionalRearMonster.Build(vehicle)`.
- `ProvisionalSensorScreens.BuildRearPanel`:
  - Crear `var coverage = new Transform[RearMapPoolSize]` con cubos de `0.005 × 0.005 × 0.002`, color `CoverageColor` y emisión; inactivos.
  - Crear el marcador con `CreateDisc(map.transform, "MonsterMarker", new Vector3(0f, 0f, -0.004f), 0.02f, MonsterColor)`, azul y emisión; inactivo.
  - Pasar `coverage` y `monsterMarker` a `view.Configure`.
- `CreateDisc` en `ProvisionalSensorScreens`: primitiva `Sphere`, `RemoveCollider`, escala `(diameter, diameter, 0.002)`, material clonado con `_BaseColor`, `_Color`, `_EMISSION` y `_EmissionColor = color * 1.5f`.
- `RearSensorScreenView`:
  - Campos `coverageDots`, `monsterMarker`, `monster`; propiedades y `Configure` según Interfaces.
  - `Refresh()`: `DrawCells(); DrawMap(); DrawMonster();`.
  - `DrawScan()`: además del contorno, activar los puntos `i < scan.SampleCount` y colocarlos en `ToMap(scan.GetCoveragePoint(i), z)`.
  - `DrawMonster()`: si el mapa no está visible, ocultar; si `monster == null`, `FindFirstObjectByType<RearSensorMonster>()`; si existe, `local = Scanner.transform.InverseTransformPoint(monster.transform.position)`; si `Scanner.IsInCoverage(local)`, colocar en `MapPoint(new Vector2(local.x, local.z))` y activar; si no, ocultar.
  - `ToMap` y `MapPoint` como en el Izquierdo; `CountActive(coverageDots)` para `VisibleCoverageDotCount`.

- [ ] **Step 4: Ejecutar las pruebas y la regresión nombrada**

Run: el comando del Step 2.
Expected: PASS.

Después, ejecutar `RearSensorMinigameTests`, `RearTerrainScannerTests`, `FrontSensorMinigameTests`, `SensorScreenAccessTests`, `LeftSensorMinigameTests`, `SensorBaseTests`, `VehicleSensorControllerTests` y `SampleSceneHierarchyTests`.
Expected: las clases de sensores en verde; `SampleSceneHierarchyTests` mantiene sus 5 fallos preexistentes y la prueba de calibración pasa.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Sensors/RearSensorMonster.cs Assets/Scripts/Sensors/RearSensorMonster.cs.meta \
        Assets/Scripts/Debug/ProvisionalRearMonster.cs Assets/Scripts/Debug/ProvisionalRearMonster.cs.meta \
        Assets/Scripts/Sensors/RearSensorScreenView.cs Assets/Scripts/Debug/ProvisionalSensorScreens.cs \
        Assets/Scripts/Debug/CabinTestRig.cs \
        Assets/Tests/Editor/RearSensorScreenViewTests.cs
git commit -m "feat(sensors): capa topográfica y marcador del monstruo del Sensor Trasero (S3-08)"
```

---

## Verificación en Play Mode

1. Play en `SampleScene`, girar a la pared trasera (detrás del asiento) y apuntar la retícula a «SENSOR TRASERO»; hacer clic.
2. Aparecen tres casillas en fila con el 1, el 2 y el 3 en orden aleatorio. Pulsar 1 → 2 → 3: las casillas desaparecen y el mapa aparece de inmediato.
3. Pulsar un número equivocado o volver a pulsar uno ya acertado: se genera un acomodo nuevo y se vuelve a esperar el 1. Salir con «▼ DESCONECTAR» a medias y volver: el intento empieza de nuevo por el 1.
4. Con la cobertura calibrada (62.5 m / ±45°), en suelo plano el mapa muestra el **abanico punteado** y `SIN BORDE EN LA COBERTURA`, no `COBERTURA SIN CONFIGURAR`. El monstruo provisional colocado 25 m detrás debe verse como un **círculo azul** dentro del abanico; si se mueve fuera de la cobertura, desaparece.
5. Para comprobar la línea, colocar el vehículo junto a un desnivel dentro del abanico trasero; el mapa debe mostrar **una sola** línea de contorno, no varias cotas. La verificación reproducible de la línea se hace en EditMode con los barrancos construidos por las pruebas; `SampleScene` no tiene un barranco trasero cercano.
6. La pantalla no se actualiza a 40 fps: el terreno se calcula una vez al iniciar el escaneo. El marcador del monstruo sí sigue su posición mientras dura el escaneo. El ciclo de 13 s, el retorno automático y los efectos no se modifican en esta entrega.

## Self-Review

- **Cobertura de la spec:** E1 → Task 1/3 (`Begin` y tres casillas); E2 → Task 1/3 (1→2→3 y transición); E3 → Task 1 (acomodo conservado); E4 → Task 1 (fallo y regeneración); E5 → Task 1 (`EndFocus`/`Abort`); E6 → Task 1 (`RemainingIdle_...`); E7 → Task 2/3 (línea única); E8 → Task 2/4 (solo abanico trasero, calibrado 62.5/45); E9 → Task 2/3 (sin 40 fps ni efectos nuevos).
- **Capa y marcador:** Task 5 añade el abanico punteado (como el Izquierdo) y el marcador azul del monstruo; el monstruo de la escena de pruebas es `ProvisionalRearMonster` (25 m detrás, sin collider) y el marcador solo aparece si `RearTerrainScanner.IsInCoverage` lo acepta.
- **Calibración:** 62.5 m = 2.5 × `LateralTerrainScanner.LateralRange` (25 m); semiángulo 45° (±45°). La escena la fija en Task 4 y la prueba de escena verifica la relación, no solo los números. El modo 0/0 sigue cubierto por `UnconfiguredCoverage_ReturnsAnEmptyScan`.
- **Consistencia de tipos:** `Cells` es `IReadOnlyList<int>` en Task 1 y se consume como tal en Task 3; `TerrainEdgeScan` es el mismo tipo en Task 2 y Task 3; `ConfigureCoverage(float, float)` es la única puerta de calibración en pruebas; `RearSensorMonster` es el target que consume la vista.
- **Review Focus:** cada línea tiene su prueba en la tarea que posee el código (Task 1 para clics/secuencia/abandono, Task 2 para cobertura/sin calibrar, Task 3 para la línea única, Task 4 para la calibración de escena, Task 5 para el abanico y el marcador).
- **Proporción:** el plan fija nombres, firmas, valores y pruebas; no transcribe los cuerpos completos de `RearTerrainScanner` ni de la vista.
