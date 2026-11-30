# Sensores Frente y Trasero con escaneo topográfico — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** El Sensor Frente y el Sensor Trasero escanean el terreno con la misma mecánica topográfica del Sensor Izquierdo (abanico de rayos, borde del terreno firme, relleno transitable, una sola cota y mancha verde del área), cambiando únicamente el ángulo que barren: el Frente cubre el cono frontal de ±30° que el Izquierdo deja sin ver; el Trasero cubre su abanico de ±70° con la misma curva de distancias del Izquierdo (50 m laterales que se acortan a 16 m justo atrás). Cada sensor conserva su minijuego actual y sus efectos de energía/atracción/reacción.

**Architecture:**
- Se extrae el núcleo de escaneo del Izquierdo a `TerrainSectorScan` (clase estática): ventana angular, curva de cobertura 50/16, sondeo radial con bisección y clasificación `TerrainGround`. `LateralTerrainScanner` pasa a delegar en él sin cambiar su comportamiento (sus suites son la red de seguridad).
- `FrontTerrainScanner` (nuevo, en `Rover_Vehicle`) usa ese núcleo con centro 0° y semiángulo 30°. `RearTerrainScanner` usa el mismo núcleo con centro 180°, semiángulo 70° y la curva 50/16 en lugar del radio plano de 125 m.
- Se extrae el dibujo del mapa (relleno, contorno de sector, malla del área, recorte al panel) a `SensorMapView`, compartido por las tres vistas. `FrontSensorScreenView` gana un panel de mapa que sustituye al trazado de huellas mientras el escaneo está activo; al terminar, vuelve el trazado.
- El minijuego, `SensorBase`, `SensorScreen`, la energía y los efectos no cambian.

**Tech Stack:** Unity 6000.0.83f1 (URP), C#, NUnit EditMode en `Assets/Tests/Editor`, `Physics`/`TerrainGround` para el sondeo.

**Spec:** Decisión del PM (30/11/2026) sobre el GDD 16.8.3; HUs S3-04, S3-05, S3-08 y S3-09 (anexos del GDD).

**Rama:** crear `feature/sensores-frente-trasero-topografico` desde `main` y fusionar directo a `main` al terminar (sin encadenarla a `feature/S6-07-modelo-cabina`). Los materiales sin commitear de la rama actual no entran: guardarlos con `git stash` (o confirmarlos en su rama) antes de cambiar a `main`.

---

## Global Constraints

- **El Sensor Izquierdo no cambia de comportamiento:** misma cobertura 50 m laterales / 16 m atrás, recorte frontal de ±30°, mismas 61 muestras cada 5°, mismo mapa. Cualquier diferencia la delata su suite completa.
- **Frente:** cono de ±30° alrededor de 0° (el hueco que deja el Izquierdo), radio 50 m (curva del Izquierdo en el hemisferio frontal), radio interior 2.2 m, paso angular 5°, paso radial 0.5 m. 13 muestras (`-30…30`).
- **Trasero:** abanico de 110°…250° (180° ± 70°), curva del Izquierdo: `r(180°)=16 m`, `r(110°)=r(250°)=35.13 m`, `r(90°)=r(270°)=0`. 29 muestras cada 5° con la calibración por defecto (el componente conserva su paso mínimo de 2°). Ya no existe el radio plano de 125 m.
- **Minijuegos intactos:** Frente = botón sostenido + huellas; Trasero = casillas 1-2-3; Izquierdo = patrón de 9 puntos.
- **Resultado del Frente visible junto al mapa (Ruling T4-1):** como en el Izquierdo, el trazado resuelto (líneas punteadas, marcas X/✓ y distancia) permanece a la vista mientras corre el escaneo, al lado del mapa; no se oculta. El trazado se mueve a la mitad izquierda del panel y el mapa a la derecha.
- **Una sola cota:** se conserva `TerrainEdgeScan.NearestContourSegments`; el mapa dibuja relleno y no contorno amarillo, como el Izquierdo.
- **Sin texto en el mapa:** todo se lee en relleno, sector y color; el único rótulo permitido es el estado del sensor (`SensorScreen`).
- **Compatibilidad de API:** `RearTerrainScanner.ConfigureCoverage(float range, float halfAngle)` sigue existiendo; fija `lateralRange = rearRange = range` (círculo) para no romper las llamadas de S3-08/S4-05 y sus pruebas. La sobrecarga nueva de 3 argumentos configura la curva 50/16.
- **Rama y commits:** rama corta desde `main`; un commit por tarea; mensajes `feat(sensores): …` / `refactor(sensores): …` / `test(sensores): …`.
- **Editor cerrado:** los comandos de prueba usan `-batchmode`; si el Editor está abierto, cerrarlo o correr la suite desde Test Runner → EditMode.

## Review Focus

1. **El cono frontal cruza 0°.** Un `Mathf.Repeat`/`DeltaAngle` mal aplicado deja el cono vacío o duplica el frente; la prueba debe cubrir `-30°, 0°, 30°, 330°, 31° y 180°`.
2. **La curva del Trasero ya no es un radio plano.** Usar `CoverageRange` (50) como radio a 180° haría que el mapa y el marcador del monstruo mientan; el radio a 180° debe ser 16 m.
3. **Recorte del mapa del Frente.** Un área descentrada corta el cono o deja barras fuera del panel (el bug ya visto en el Izquierdo); la prueba debe verificar `HasBarOutsidePanel() == false` y que cada relleno dibujado conserva su radio.
4. **Alternancia trazado/mapa en el Frente.** Si el escaneo termina o se pierde el foco, no debe quedar el mapa encendido ni el trazado a medias; al volver con el escaneo activo, el mapa debe restaurarse.
5. **La sobrecarga de 2 argumentos de `ConfigureCoverage`.** Cambiar su semántica rompería en silencio S3-08 y la guardia de terreno; debe seguir comportándose como un círculo del radio indicado.

---

## File Structure

| Path | Acción |
|---|---|
| `Assets/Scripts/Sensors/TerrainSectorScan.cs` | Create — núcleo estático de cobertura y sondeo |
| `Assets/Scripts/Sensors/LateralTerrainScanner.cs` | Modify — delega en el núcleo, misma API |
| `Assets/Scripts/Sensors/FrontTerrainScanner.cs` | Create — escáner del cono frontal |
| `Assets/Scripts/Sensors/RearTerrainScanner.cs` | Modify — curva 50/16 y sobrecarga de 3 argumentos |
| `Assets/Scripts/Sensors/SensorMapView.cs` | Create — dibujo compartido del mapa |
| `Assets/Scripts/Sensors/LeftSensorScreenView.cs` | Modify — usa `SensorMapView` (sin cambio visible) |
| `Assets/Scripts/Sensors/RearSensorScreenView.cs` | Modify — usa `SensorMapView` y recalibra el mapa |
| `Assets/Scripts/Sensors/FrontSensorScreenView.cs` | Modify — panel de mapa y alternancia con el trazado |
| `Assets/Scripts/Debug/ProvisionalSensorScreens.cs` | Modify — panel del mapa del Frente y escala del Trasero |
| `Assets/Scenes/SampleScene.unity` | Modify — `FrontTerrainScanner` en `Rover_Vehicle` y valores del Trasero |
| `Assets/Tests/Editor/FrontTerrainScannerTests.cs` | Create |
| `Assets/Tests/Editor/FrontSensorScreenViewTests.cs` | Create |
| `Assets/Tests/Editor/RearTerrainScannerTests.cs` | Modify — curva nueva y una prueba reescrita |
| `Assets/Tests/Editor/RearSensorScreenViewTests.cs` | Modify — una prueba pasa a la curva 50/16 |
| `Assets/Tests/Editor/SampleSceneHierarchyTests.cs` | Modify — calibración de ambos escáneres |
| `~/Documents/rover-dive/concept-definition.md` | Modify — §16.8.3 (Frente y Trasero) |
| `~/Documents/rover-dive/user-stories/s3.md` | Modify — anexos de S3-04, S3-05, S3-08, S3-09 |

---

### Task 1: Extraer el escaneo sectorial compartido (sin cambiar al Izquierdo)

**Files:**
- Create: `Assets/Scripts/Sensors/TerrainSectorScan.cs`
- Modify: `Assets/Scripts/Sensors/LateralTerrainScanner.cs`
- Test: las suites existentes (`LeftSensorMinigameTests`, `VehicleTerrainGuardTests`, `TerrainRulesTests`, `Mision2PlanoTests`, `LeftSensorEffectsTests`)

**Interfaces:**
- Produce:
  - `public static class TerrainSectorScan`
  - `public static bool IsAngleCovered(float angle, float centerAngle, float halfAngle)`
  - `public static float CoverageRadius(float angle, float centerAngle, float halfAngle, float lateralRange, float rearRange)`
  - `public static bool IsInCoverage(Vector3 localPoint, float innerRadius, float centerAngle, float halfAngle, float lateralRange, float rearRange)`
  - `public static TerrainEdgeScan Scan(Transform origin, float centerAngle, float halfAngle, float lateralRange, float rearRange, float innerRadius, float angleStep, float radialStep, LayerMask groundLayers)`

- [ ] **Step 1: Correr la línea base del Izquierdo**

Run:
`"/Applications/Unity/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter LeftSensorMinigameTests -testResults Logs/LeftSensorMinigameTests.xml`

Expected: PASS antes de tocar nada. Repetir con `VehicleTerrainGuardTests`, `TerrainRulesTests` y `Mision2PlanoTests`; todas PASS.

- [ ] **Step 2: Crear `TerrainSectorScan` moviendo el algoritmo del Izquierdo**

Mover a la clase estática, sin cambiar fórmulas, `IsAngleCovered`, `CoverageRadius`, `IsInCoverage`, `Scan`, `FindEdge`, `ClassifyAt`, `IsFirmDetailed` y `Refine`. El sondeo usa `origin` (el transform del escáner), `TerrainGround.ClassifyDetailed` y `TerrainRulesLoader.Current.cliffDropThreshold`, igual que hoy. `Scan` calcula `start = centerAngle - halfAngle`, `end = centerAngle + halfAngle`, `step = Mathf.Max(0.5f, angleStep)` y `count = Mathf.FloorToInt((end - start) / step + 1e-4f) + 1`; devuelve `new TerrainEdgeScan(angles, coverage, edges, innerRadius, kinds)`.

- [ ] **Step 3: Hacer que `LateralTerrainScanner` delegue**

En `LateralTerrainScanner`, conservar campos y propiedades públicas (`LateralRange`, `RearRange`, `InnerRadius`, `FrontExclusionHalfAngle`, `DropThreshold`, `IsFirmGround`). Reemplazar el cuerpo de:
- `IsAngleCovered(angle) => TerrainSectorScan.IsAngleCovered(angle, 180f, 180f - frontExclusionHalfAngle)`
- `CoverageRadius(angle) => TerrainSectorScan.CoverageRadius(angle, 180f, 180f - frontExclusionHalfAngle, lateralRange, rearRange)`
- `IsInCoverage(localPoint) => TerrainSectorScan.IsInCoverage(localPoint, innerRadius, 180f, 180f - frontExclusionHalfAngle, lateralRange, rearRange)`
- `Scan() => TerrainSectorScan.Scan(transform, 180f, 180f - frontExclusionHalfAngle, lateralRange, rearRange, innerRadius, angleStep, radialStep, groundLayers)`

No tocar `OnDrawGizmosSelected` salvo para usar las mismas propiedades.

- [ ] **Step 4: Correr las suites del Izquierdo y de la guardia**

Run: el comando del Step 1, más `-testFilter VehicleTerrainGuardTests`, `-testFilter TerrainRulesTests` y `-testFilter Mision2PlanoTests`.
Expected: PASS sin cambios. `LeftSensorMinigameTests.Coverage_IsCircularWithNarrowerFrontCut_AndDoubledRanges` y `Screen_LeftMap_PaintsTheScanAreaForTheWholeFan` son la prueba dura de que el Izquierdo quedó idéntico (50/16, 300°, 61 muestras).

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Sensors/TerrainSectorScan.cs Assets/Scripts/Sensors/TerrainSectorScan.cs.meta \
        Assets/Scripts/Sensors/LateralTerrainScanner.cs
git commit -m "refactor(sensores): extraer el sondeo sectorial del Sensor Izquierdo"
```

---

### Task 2: `FrontTerrainScanner` (cono frontal de ±30°)

**Files:**
- Create: `Assets/Scripts/Sensors/FrontTerrainScanner.cs`
- Test: `Assets/Tests/Editor/FrontTerrainScannerTests.cs`

**Interfaces:**
- Consume: `TerrainSectorScan`, `TerrainEdgeScan`, `TerrainGround`.
- Produce:
  - `public class FrontTerrainScanner : MonoBehaviour`
  - Campos serializados: `lateralRange = 50f`, `rearRange = 16f`, `coverageHalfAngle = 30f`, `innerRadius = 2.2f`, `angleStep = 5f`, `radialStep = 0.5f`, `groundLayers = ~0`.
  - `public float LateralRange`, `RearRange`, `CoverageHalfAngle`, `InnerRadius`, `CoverageRange => lateralRange`, `DropThreshold`, `bool IsConfigured`.
  - `public void ConfigureCoverage(float range, float halfAngle)` — fija `lateralRange = rearRange = Mathf.Max(0, range)` y `coverageHalfAngle = Mathf.Clamp(halfAngle, 0, 90)`.
  - `public void ConfigureCoverage(float lateralRange, float rearRange, float halfAngle)` — clamp de rangos a `[0, ∞)` y semiángulo a `[0, 90]`.
  - `public bool IsAngleCovered(float angle)`, `float CoverageRadius(float angle)`, `bool IsInCoverage(Vector3 localPoint)`, `bool IsFirmGround(float localX, float localZ)`, `TerrainEdgeScan Scan()`.
  - `IsConfigured` es verdadero solo si `lateralRange > 0 && coverageHalfAngle > 0` (`rearRange` no interviene en el cono frontal: ponerlo a 0 no debe apagar el sensor). — Ruling FR-1 del cierre.

- [ ] **Step 1: Escribir las pruebas que fallan**

En `FrontTerrainScannerTests.cs`, colocar el vehículo en `(300, 0, 0)`, añadir un `BoxCollider` de carrocería y construir el suelo con cubos locales como en `LeftSensorMinigameTests.AddGround`. Incluir:

```csharp
[Test]
public void Coverage_IsOnlyTheFrontalWedge()
{
    Assert.AreEqual(50f, scanner.LateralRange, 1e-3f);
    Assert.AreEqual(16f, scanner.RearRange, 1e-3f);
    Assert.AreEqual(30f, scanner.CoverageHalfAngle, 1e-3f);
    Assert.IsTrue(scanner.IsConfigured);

    Assert.IsTrue(scanner.IsAngleCovered(0f));
    Assert.IsTrue(scanner.IsAngleCovered(30f));
    Assert.IsTrue(scanner.IsAngleCovered(-30f));
    Assert.IsTrue(scanner.IsAngleCovered(330f));
    Assert.IsFalse(scanner.IsAngleCovered(31f));
    Assert.IsFalse(scanner.IsAngleCovered(-31f));
    Assert.IsFalse(scanner.IsAngleCovered(90f));
    Assert.IsFalse(scanner.IsAngleCovered(180f));

    Assert.AreEqual(50f, scanner.CoverageRadius(0f), 1e-3f);
    Assert.AreEqual(50f, scanner.CoverageRadius(30f), 1e-3f);
    Assert.AreEqual(0f, scanner.CoverageRadius(31f), 1e-3f);
    Assert.AreEqual(0f, scanner.CoverageRadius(180f), 1e-3f);
    Assert.IsTrue(scanner.IsInCoverage(new Vector3(0f, 0f, 10f)));
    Assert.IsTrue(scanner.IsInCoverage(new Vector3(-3f, 0f, 10f)), "Dentro del cono");
    Assert.IsFalse(scanner.IsInCoverage(new Vector3(0f, 0f, -10f)), "Atrás");
    Assert.IsFalse(scanner.IsInCoverage(new Vector3(0f, 0f, 1f)), "Dentro de la carrocería");
    Assert.IsFalse(scanner.IsInCoverage(new Vector3(55f, 0f, 0f)), "Más allá de 50 m");
}

[Test]
public void FrontCliff_IsDelimitedByTheSingleLine()
{
    AddGround(-100f, 100f, -100f, 10f); // el suelo termina 10 m delante del vehículo

    TerrainEdgeScan scan = scanner.Scan();

    Assert.IsTrue(scan.HasEdge);
    Assert.AreEqual(1, scan.ContourChainCount, "Una sola línea de contorno");
    int front = Enumerable.Range(0, scan.SampleCount)
        .First(i => Mathf.Approximately(scan.GetAngle(i), 0f));
    Assert.AreEqual(10f, scan.GetEdgeDistance(front), 0.15f);
    for (int i = 0; i < scan.SampleCount; i++)
    {
        if (scan.HasEdgeAt(i))
        {
            Assert.AreEqual(10f, scan.GetEdgePoint(i).y, 0.15f, "La línea sigue el borde real");
        }
    }
}

[Test]
public void RearCliff_IsNotDetectedByTheFrontCoverage()
{
    AddGround(-100f, 100f, -10f, 100f); // falta el suelo detrás, no delante

    Assert.IsFalse(scanner.Scan().HasEdge);
}

[Test]
public void UnconfiguredCoverage_ReturnsAnEmptyScan()
{
    scanner.ConfigureCoverage(0f, 0f);

    Assert.IsFalse(scanner.IsConfigured);
    Assert.IsFalse(scanner.IsInCoverage(new Vector3(0f, 0f, 10f)));
    TerrainEdgeScan scan = scanner.Scan();
    Assert.AreEqual(0, scan.SampleCount);
    Assert.IsFalse(scan.HasEdge);
}

[Test]
public void ConfigureCoverage_ClampsRangesAndHalfAngle()
{
    scanner.ConfigureCoverage(60f, 20f, 120f);
    Assert.AreEqual(60f, scanner.LateralRange, 1e-3f);
    Assert.AreEqual(20f, scanner.RearRange, 1e-3f);
    Assert.AreEqual(90f, scanner.CoverageHalfAngle, 1e-3f, "El semiángulo se limita a 90°");

    scanner.ConfigureCoverage(-5f, -10f, -3f);
    Assert.AreEqual(0f, scanner.LateralRange, 1e-3f);
    Assert.AreEqual(0f, scanner.RearRange, 1e-3f);
    Assert.AreEqual(0f, scanner.CoverageHalfAngle, 1e-3f);
    Assert.IsFalse(scanner.IsConfigured);
}

[Test]
public void Scan_ExposesFillRadius_AndStopsAtTheFrontEdge()
{
    AddGround(-100f, 100f, -100f, 10f);
    TerrainEdgeScan scan = scanner.Scan();

    int front = Enumerable.Range(0, scan.SampleCount)
        .First(i => Mathf.Approximately(scan.GetAngle(i), 0f));
    Assert.AreEqual(10f, scan.GetFillRadius(front), 0.15f);
    Assert.IsTrue(scan.IsTransitableAt(front));
}

[Test]
public void Scan_RockInTheCone_IsNotTransitable_AndFlaggedObstacle()
{
    AddGround(-100f, 100f, -100f, 100f);
    var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
    rock.name = "Rock_Front_Test";
    rock.transform.SetParent(groundRoot.transform, false);
    rock.transform.localPosition = new Vector3(0f, 0.5f, 20f);
    rock.transform.localScale = new Vector3(2f, 1f, 2f);
    rock.AddComponent<TerrainObstacle>();
    Physics.SyncTransforms();

    TerrainEdgeScan scan = scanner.Scan();
    int front = Enumerable.Range(0, scan.SampleCount)
        .First(i => Mathf.Approximately(scan.GetAngle(i), 0f));
    Assert.IsFalse(scan.IsTransitableAt(front));
    Assert.IsTrue(scan.IsObstacleAt(front));
    Assert.AreEqual(0f, scan.GetFillRadius(front), 1e-3f);
}
```

- [ ] **Step 2: Correr las pruebas y ver que fallan**

Run:
`"/Applications/Unity/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter FrontTerrainScannerTests -testResults Logs/FrontTerrainScannerTests.xml`

Expected: no compila; `FrontTerrainScanner` no existe.

- [ ] **Step 3: Implementar `FrontTerrainScanner`**

Delegar todo el cálculo en `TerrainSectorScan` con `centerAngle = 0f`. `IsAngleCovered`, `CoverageRadius` e `IsInCoverage` pasan `coverageHalfAngle`, `lateralRange`, `rearRange` e `innerRadius`. `Scan()` devuelve un `TerrainEdgeScan` vacío (`new float[0]` tres veces) cuando `!IsConfigured`, y solo entonces llama a `TerrainSectorScan.Scan(transform, 0f, …)`; sin ese guardo, un semiángulo 0 produciría una muestra falsa. `DropThreshold => TerrainRulesLoader.Current.cliffDropThreshold`. `IsFirmGround` delega en `TerrainGround.IsFirmGround(transform, localX, localZ, groundLayers)`.

- [ ] **Step 4: Correr las pruebas y ver que pasan**

Run: el mismo comando del Step 2.
Expected: PASS. Comprobar que `scan.SampleCount == 13` en una prueba de humo y que el escaneo del frente no toca el ángulo 180°.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Sensors/FrontTerrainScanner.cs Assets/Scripts/Sensors/FrontTerrainScanner.cs.meta \
        Assets/Tests/Editor/FrontTerrainScannerTests.cs Assets/Tests/Editor/FrontTerrainScannerTests.cs.meta
git commit -m "feat(sensores): escáner topográfico del cono frontal del Sensor Frente"
```

---

### Task 3: Extraer el dibujo del mapa a `SensorMapView` (sin cambio visible)

**Files:**
- Create: `Assets/Scripts/Sensors/SensorMapView.cs`
- Modify: `Assets/Scripts/Sensors/LeftSensorScreenView.cs`, `Assets/Scripts/Sensors/RearSensorScreenView.cs`
- Test: `LeftSensorMinigameTests`, `RearSensorScreenViewTests`, `SensorScreenAccessTests`

**Interfaces:**
- Produce:
  - `public static class SensorMapView`
  - `public static Vector2 MapPoint(Vector2 vehiclePosition, float scale, Vector2 terrainPoint)`
  - `public static Vector3 ToMap(Vector2 vehiclePosition, float scale, Vector2 terrainPoint, float z)`
  - `public static Vector2 Polar(float angle, float radius)`
  - `public static void PlaceBar(Transform bar, Vector2 from, Vector2 to)`
  - `public static bool TryClipToBounds(Vector2 from, Vector2 to, Rect bounds, out Vector2 clippedFrom, out Vector2 clippedTo)`
  - `public static void PlaceBarClipped(Transform bar, Vector2 from, Vector2 to, Rect bounds)`
  - `public static float VisibleFillRadius(TerrainEdgeScan scan, Transform[] fillBars, Vector2 vehiclePosition, float scale, int index)`
  - `public static void DrawFill(TerrainEdgeScan scan, Transform[] fillBars, Vector2 vehiclePosition, float scale, Rect bounds)`
  - `public static void DrawSectorOutline(TerrainEdgeScan scan, Transform[] sectorOutline, Vector2 vehiclePosition, float scale, Rect bounds)`
  - `public static SensorMapScanArea.Stats DrawScanArea(MeshFilter scanArea, TerrainEdgeScan scan, Vector2 vehiclePosition, float scale, float innerRadius, Rect bounds)`
  - `public static bool HasBarOutside(Transform[] bars, Rect bounds)`
  - `public static int CountActive(Transform[] items)`, `public static bool AnyActive(Transform[] items)`, `public static void SetActive(Transform[] items, bool active)`

- [ ] **Step 1: Correr la línea base de las vistas**

Run: `LeftSensorMinigameTests`, `RearSensorScreenViewTests` y `SensorScreenAccessTests` con el patrón de comando de la Tarea 1.
Expected: PASS.

- [ ] **Step 2: Crear `SensorMapView` con los métodos duplicados**

Mover a la clase estática los métodos de geometría y pintado que hoy están copiados en `LeftSensorScreenView` y `RearSensorScreenView` (`MapPoint`, `ToMap`, `Polar`, `PlaceBar`, `PlaceBarClipped`, `TryClipToBounds`, `ClipAxis`, `DrawFill`, `DrawSectorOutline`, `DrawScanArea`, `VisibleFillRadius`, `HasBarOutside`, `CountActive`, `AnyActive`, `SetActive`). `ClipAxis` queda privado dentro de `SensorMapView`.

- [ ] **Step 3: Reemplazar las copias en las dos vistas**

En `LeftSensorScreenView` y `RearSensorScreenView`, sustituir los cuerpos por llamadas a `SensorMapView`; conservar las propiedades públicas (`CurrentScan`, `IsMapVisible`, `CoverageArea*`, `VisibleFillSegmentCount`, `IsScanAreaVisible`, `HasBarOutsidePanel`, `MapClipBounds`/`mapBounds`) y la lógica de cuándo se sondea. No cambiar colores, escalas ni recortes.

- [ ] **Step 4: Correr las suites de las vistas**

Run: los tres filtros del Step 1.
Expected: PASS. En particular, `Screen_LeftMapFan_IsDrawnComplete`, `Screen_LeftMap_PaintsTheScanAreaForTheWholeFan`, `Screen_RearMap_PaintsTheScanAreaForTheWholeFan` y `Screen_RearMapContent_StaysInsidePanel` deben seguir verdes.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Sensors/SensorMapView.cs Assets/Scripts/Sensors/SensorMapView.cs.meta \
        Assets/Scripts/Sensors/LeftSensorScreenView.cs Assets/Scripts/Sensors/RearSensorScreenView.cs
git commit -m "refactor(sensores): compartir el dibujo del mapa topográfico entre las vistas"
```

---

### Task 4: Pantalla del Frente con mapa topográfico

**Files:**
- Modify: `Assets/Scripts/Sensors/FrontSensorScreenView.cs`
- Modify: `Assets/Scripts/Debug/ProvisionalSensorScreens.cs`
- Test: `Assets/Tests/Editor/FrontSensorScreenViewTests.cs`

**Interfaces:**
- Consume: `SensorMapView`, `FrontTerrainScanner`, `FrontSensorMinigame`.
- Produce en `FrontSensorScreenView`:
  - `public FrontTerrainScanner Scanner { get; set; }`
  - `public TerrainEdgeScan CurrentScan { get; }`, `public int TerrainScanCount { get; }`
  - `public bool IsMapVisible { get; }`, `public GameObject MapRoot { get; }`, `public bool IsTraceVisible { get; }`
  - `public bool IsScanAreaVisible`, `public int CoverageAreaSampleCount`, `public float CoverageAreaMaxRadius`, `CoverageAreaMinRadius`, `CoverageAreaAngularSpan`
  - `public bool IsSectorOutlineVisible`, `public bool IsActiveSectorVisible`, `public bool IsActiveSectorOnFrontSide()`
  - `public int VisibleFillSegmentCount`, `VisibleCoverageDotCount`, `VisibleContourSegmentCount`
  - `public float VisibleFillRadius(int index)`, `public bool HasBarOutsidePanel()`
  - `public void ConfigureMap(GameObject map, Transform[] coverage, Transform[] fill, Transform[] sector, MeshFilter area, Vector2 vehiclePosition, float scale, Rect bounds)`
- Produce en `ProvisionalSensorScreens`: `FrontMapVehiclePosition = new Vector2(0f, -0.10f)`, `FrontMapScale = 0.005f`, `FrontMapPoolSize = 13`, `FrontMapBounds = new Rect(-0.22f, -0.20f, 0.44f, 0.36f)`. El panel `FrontMap` se coloca en `localPosition = (0.22, 0, depth)` y el panel `FrontTrace` en `(-0.20, 0, depth)` para que ambos quepan sin solaparse (Ruling T4-1).

- [ ] **Step 1: Escribir las pruebas que fallan**

En `FrontSensorScreenViewTests.cs`, montar el vehículo en `(300, 0, 0)` con `BoxCollider`, `FrontTerrainScanner`, `FrontTrackDetector`, `VehicleSensorController` y una pantalla creada con `ProvisionalSensorScreens.Build`. Incluir los ayudantes `AddGround`/`AddFlatGround`/`ClearGround` como en `FrontSensorMinigameTests` (crear/destruir las losas bajo un `groundRoot`). Resolver la pantalla `Frente`, su `FrontSensorMinigame` y su `FrontSensorScreenView`. Para resolver el minijuego: `frontScreen.BeginFocus(); minigame.PressButton(); minigame.Tick(1f); minigame.ReleaseButton(); view.Refresh();` (el minijuego se resuelve siempre en terreno plano; los barrancos se crean después y antes del primer `Refresh`, para que el detector de orugas no bloquee el trazado). Incluir:

```csharp
[Test]
public void Screen_ShowsTheTrace_AndNoMap_DuringTheAttempt()
{
    frontScreen.BeginFocus();
    view.Refresh();

    Assert.IsTrue(view.IsTraceVisible);
    Assert.IsFalse(view.IsMapVisible);
}

[Test]
public void Solving_KeepsTheTraceResult_AndShowsTheMap()
{
    AddFlatGround();
    frontScreen.BeginFocus();
    minigame.PressButton();
    minigame.Tick(1f);
    minigame.ReleaseButton();
    view.Refresh();

    Assert.IsTrue(view.IsTraceVisible, "El resultado del trazado se queda junto al mapa, como en el Izquierdo");
    Assert.IsTrue(view.IsClearMarkVisible(FrontTrack.Left), "La palomita del resultado sigue a la vista");
    Assert.IsTrue(view.IsClearMarkVisible(FrontTrack.Right));
    Assert.IsTrue(view.IsMapVisible);
    Assert.IsNotNull(view.CurrentScan);
    Assert.AreSame(scanner, view.Scanner);
}

[Test]
public void Screen_PaintsTheScanArea_ForTheFrontalWedge()
{
    AddFlatGround();
    frontScreen.BeginFocus();
    minigame.PressButton();
    minigame.Tick(1f);
    minigame.ReleaseButton();
    view.Refresh();

    Assert.IsTrue(view.IsScanAreaVisible);
    Assert.AreEqual(view.CurrentScan.SampleCount, view.CoverageAreaSampleCount);
    Assert.AreEqual(view.CurrentScan.SampleCount * 2,
        view.MapRoot.transform.Find("ScanArea").GetComponent<MeshFilter>().sharedMesh.vertexCount);
    Assert.AreEqual(50f, view.CoverageAreaMaxRadius, 0.01f, "El cono llega al alcance del Izquierdo");
    Assert.AreEqual(2.2f, view.CoverageAreaMinRadius, 0.01f);
    Assert.AreEqual(60f, view.CoverageAreaAngularSpan, 0.5f, "Solo el hueco frontal de ±30°");
}

[Test]
public void Screen_DrawsFillAndSector_ForTheFrontalWedge()
{
    // El minijuego se resuelve en terreno plano (el detector de orugas no debe bloquear el trazado)
    // y el barranco se crea después, antes del primer Refresh que sondea el mapa.
    AddFlatGround();
    frontScreen.BeginFocus();
    minigame.PressButton();
    minigame.Tick(1f);
    minigame.ReleaseButton();
    ClearGround();
    AddGround(-100f, 100f, -100f, 10f); // borde a 10 m delante
    view.Refresh();

    Assert.Greater(view.VisibleFillSegmentCount, 0);
    Assert.IsTrue(view.IsSectorOutlineVisible);
    Assert.AreEqual(0, view.VisibleContourSegmentCount, "Sin contorno amarillo, como el Izquierdo");
    Assert.IsFalse(view.HasBarOutsidePanel(), "Ninguna marca fuera del panel");
    for (int i = 0; i < view.CurrentScan.SampleCount; i++)
    {
        if (view.CurrentScan.IsTransitableAt(i))
        {
            Assert.AreEqual(view.CurrentScan.GetFillRadius(i), view.VisibleFillRadius(i), 0.01f);
        }
    }
}

[Test]
public void Screen_MapHasNoText_AndMarksTheVehicle()
{
    AddFlatGround();
    frontScreen.BeginFocus();
    minigame.PressButton();
    minigame.Tick(1f);
    minigame.ReleaseButton();
    view.Refresh();

    Assert.IsNotNull(view.MapRoot.transform.Find("VehicleIcon"));
    foreach (TextMesh text in view.MapRoot.GetComponentsInChildren<TextMesh>(true))
    {
        Assert.Fail("El mapa del sensor no debe llevar texto: " + text.gameObject.name);
    }
}

[Test]
public void Screen_HidesTheMap_WhenTheScanEnds()
{
    AddFlatGround();
    frontScreen.BeginFocus();
    minigame.PressButton();
    minigame.Tick(1f);
    minigame.ReleaseButton();
    view.Refresh();
    Assert.IsTrue(view.IsMapVisible);

    sensors.TickSensors(3.1f);
    view.Refresh();

    Assert.IsFalse(view.IsMapVisible);
    Assert.AreEqual(0, view.VisibleFillSegmentCount);
    Assert.IsFalse(view.IsScanAreaVisible);
}

[Test]
public void Screen_RestoresTheMap_AfterAFocusSwitch()
{
    AddFlatGround();
    frontScreen.BeginFocus();
    minigame.PressButton();
    minigame.Tick(1f);
    minigame.ReleaseButton();
    ClearGround();
    AddGround(-100f, 100f, -100f, 10f); // el borde se crea tras resolver el minijuego
    view.Refresh();
    Assert.IsTrue(view.IsMapVisible);

    frontScreen.EndFocus();
    view.Refresh();
    Assert.IsFalse(view.IsMapVisible);

    frontScreen.BeginFocus();
    view.Refresh();
    Assert.IsTrue(view.IsMapVisible, "El escaneo sigue activo: el mapa se restaura");
    Assert.IsTrue(view.IsSectorOutlineVisible);
}

[Test]
public void Screen_FrontSector_IsAboveTheVehicle()
{
    AddFlatGround();
    frontScreen.BeginFocus();
    minigame.PressButton();
    minigame.Tick(1f);
    minigame.ReleaseButton();
    view.Refresh();

    Assert.IsTrue(view.IsActiveSectorVisible);
    Assert.IsTrue(view.IsActiveSectorOnFrontSide());
}

[Test]
public void Screen_WithoutScanner_ShowsNoFillOrIndicators()
{
    view.Scanner = null;
    AddFlatGround();
    frontScreen.BeginFocus();
    minigame.PressButton();
    minigame.Tick(1f);
    minigame.ReleaseButton();
    view.Refresh();

    Assert.IsTrue(view.IsMapVisible);
    Assert.AreEqual(0, view.VisibleFillSegmentCount);
    Assert.IsFalse(view.IsScanAreaVisible);
}
```

- [ ] **Step 2: Correr las pruebas y ver que fallan**

Run:
`"/Applications/Unity/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter FrontSensorScreenViewTests -testResults Logs/FrontSensorScreenViewTests.xml`

Expected: no compila o falla; no existe `ConfigureMap`/`IsMapVisible`/`Scanner` en la vista del Frente.

- [ ] **Step 3: Implementar la vista y el panel**

En `FrontSensorScreenView`:
- Resolver `Scanner` como las otras vistas (controlador → padres → escena).
- `ConfigureMap(...)` guarda el panel, los arreglos y el rectángulo; el mapa arranca oculto.
- `Refresh`: si la pantalla no tiene energía/foco → `Blank` (oculta trazado y mapa); si `screen.Sensor.IsScanActive` → mantiene visible el trazado (el resultado X/✓ y la distancia se quedan a la vista, como en el Izquierdo), sondea una vez por `CurrentScanId` y dibuja el mapa con `SensorMapView` (solo se oculta la línea en vivo del puntero); si no → oculta el mapa y dibuja el trazado como hoy.
- `DrawScan`: puntos de cobertura, relleno, contorno de sector y malla del área; sin contorno amarillo; `SetScanAreaVisible(true)`.
- Propiedades de prueba espejo de `LeftSensorScreenView`; `IsActiveSectorOnFrontSide()` comprueba `bar.localPosition.y > mapVehiclePosition.y`.

En `ProvisionalSensorScreens.BuildFrontPanel`:
- Mover el panel `FrontTrace` a `localPosition = (-0.20, 0, depth)` (mitad izquierda).
- Crear un panel `FrontMap` hermano de `FrontTrace`, con la misma rotación y profundidad, en `localPosition = (0.22, 0, depth)` (mitad derecha).
- Añadir `VehicleIcon`, `ScanArea` (`CreateScanArea`), 13 puntos de cobertura, 13 barras de relleno y 13 de sector; sin contorno amarillo.
- Llamar `view.ConfigureMap(map, coverage, fill, sector, scanArea, FrontMapVehiclePosition, FrontMapScale, FrontMapBounds)`; dejar el mapa oculto hasta el escaneo.

- [ ] **Step 4: Correr las pruebas de la pantalla y las de regresión**

Run: `FrontSensorScreenViewTests`, `FrontSensorMinigameTests`, `SensorScreenAccessTests`, `LeftSensorMinigameTests` y `RearSensorScreenViewTests`.
Expected: PASS. El minijuego del Frente y el acceso a la pantalla no cambiaron.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Sensors/FrontSensorScreenView.cs Assets/Scripts/Debug/ProvisionalSensorScreens.cs \
        Assets/Tests/Editor/FrontSensorScreenViewTests.cs Assets/Tests/Editor/FrontSensorScreenViewTests.cs.meta
git commit -m "feat(sensores): mapa topográfico del cono frontal en la pantalla del Frente"
```

---

### Task 5: Trasero con la curva de distancias del Izquierdo

**Files:**
- Modify: `Assets/Scripts/Sensors/RearTerrainScanner.cs`
- Modify: `Assets/Tests/Editor/RearTerrainScannerTests.cs`
- Modify: `Assets/Tests/Editor/SampleSceneHierarchyTests.cs`

**Interfaces:**
- Campos serializados de `RearTerrainScanner`: `lateralRange = 50f`, `rearRange = 16f`, `coverageHalfAngle = 70f`, `innerRadius = 2.2f`, `angleStep = 5f`, `radialStep = 0.5f`, `groundLayers = ~0`.
- `public float LateralRange`, `RearRange`, `CoverageHalfAngle`, `InnerRadius`, `CoverageRange => lateralRange`, `DropThreshold`, `bool IsConfigured`.
- `ConfigureCoverage(float range, float halfAngle)` — compatibilidad: `lateralRange = rearRange = Mathf.Max(0, range)`, `coverageHalfAngle = Mathf.Clamp(halfAngle, 0, 90)`.
- `ConfigureCoverage(float lateralRange, float rearRange, float halfAngle)` — curva nueva.
- `IsAngleCovered`, `CoverageRadius`, `IsInCoverage`, `IsFirmGround`, `Scan` se conservan y delegan en `TerrainSectorScan` con `centerAngle = 180f`.

- [ ] **Step 1: Escribir las pruebas nuevas y reescribir la de calibración**

Añadir a `RearTerrainScannerTests`:

```csharp
[Test]
public void Defaults_UseTheLeftCoverageCurve()
{
    Assert.AreEqual(50f, scanner.LateralRange, 1e-3f);
    Assert.AreEqual(16f, scanner.RearRange, 1e-3f);
    Assert.AreEqual(70f, scanner.CoverageHalfAngle, 1e-3f);
    Assert.IsTrue(scanner.IsConfigured);

    Assert.AreEqual(16f, scanner.CoverageRadius(180f), 1e-3f, "Justo atrás, la distancia corta");
    Assert.AreEqual(35.13f, scanner.CoverageRadius(110f), 0.2f, "Borde del abanico");
    Assert.AreEqual(35.13f, scanner.CoverageRadius(250f), 0.2f);
    Assert.AreEqual(0f, scanner.CoverageRadius(90f), 1e-3f);
    Assert.AreEqual(0f, scanner.CoverageRadius(0f), 1e-3f);

    Assert.IsTrue(scanner.IsInCoverage(new Vector3(0f, 0f, -15f)));
    Assert.IsFalse(scanner.IsInCoverage(new Vector3(0f, 0f, -17f)), "Atrás más allá de 16 m");
    Assert.IsTrue(scanner.IsInCoverage(PointAt(110f, 30f)), "110° a 30 m");
    Assert.IsFalse(scanner.IsInCoverage(PointAt(110f, 40f)), "110° más allá de 35 m");
}

[Test]
public void TwoArgConfigureCoverage_KeepsTheFlatCircle_ForExistingCallers()
{
    scanner.ConfigureCoverage(40f, 70f);

    Assert.AreEqual(40f, scanner.CoverageRadius(180f), 1e-3f);
    Assert.AreEqual(40f, scanner.CoverageRadius(110f), 1e-3f);
}

[Test]
public void ThreeArgConfigureCoverage_AppliesTheLeftCurve()
{
    scanner.ConfigureCoverage(50f, 16f, 70f);

    Assert.AreEqual(16f, scanner.CoverageRadius(180f), 1e-3f);
    Assert.Greater(scanner.CoverageRadius(110f), 16f);
}
```

Reescribir `Coverage_WiderFanReachesRearCorners_AndDoubledRange` como `Coverage_ReachesRearCorners_WithTheLeftCurve`: defaults 50/16/70; `IsAngleCovered(135f, 225f, 110f, 250f)` verdadero; `109f` falso; `0f`, `90f`, `270f` falsos; `CoverageRadius(180f) == 16f`; `IsInCoverage(0,0,-15f)` verdadero y `(0,0,-17f)` falso; a 110°, 30 m dentro y 40 m fuera.

- [ ] **Step 2: Correr las pruebas y ver que fallan**

Run:
`"/Applications/Unity/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter RearTerrainScannerTests -testResults Logs/RearTerrainScannerTests.xml`

Expected: fallan las de la curva nueva; las de compatibilidad de 2 argumentos deben seguir pasando.

- [ ] **Step 3: Implementar los campos, la curva y las sobrecargas**

Sustituir `coverageRange` por `lateralRange`/`rearRange`. `CoverageRadius`, `IsAngleCovered` e `IsInCoverage` delegan en `TerrainSectorScan` con centro 180°. `Scan()` conserva el guardo actual: si `!IsConfigured`, devuelve un `TerrainEdgeScan` vacío; si no, llama a `TerrainSectorScan.Scan(transform, 180f, coverageHalfAngle, lateralRange, rearRange, innerRadius, Mathf.Max(2f, angleStep), radialStep, groundLayers)` para no perder el paso mínimo de 2° del Trasero. `ConfigureCoverage` de 2 argumentos fija ambos rangos iguales; la de 3 argumentos los fija por separado. `CoverageRange` devuelve `lateralRange`.

- [ ] **Step 4: Correr las suites del Trasero y la guardia**

Run: `RearTerrainScannerTests`, `RearSensorScreenViewTests`, `VehicleTerrainGuardTests`, `Mision1TutorialTests` y `TerrainRulesTests`.
Expected: PASS. Las pruebas que usan `ConfigureCoverage(40, 70)` o `(125, 70)` siguen viendo un círculo y no cambian.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Sensors/RearTerrainScanner.cs Assets/Tests/Editor/RearTerrainScannerTests.cs
git commit -m "feat(sensores): el Trasero escanea con la curva de distancias del Izquierdo"
```

---

### Task 6: Recalibrar el mapa del Trasero y la escena

**Files:**
- Modify: `Assets/Scripts/Debug/ProvisionalSensorScreens.cs`
- Modify: `Assets/Scripts/Sensors/RearSensorScreenView.cs`
- Modify: `Assets/Tests/Editor/RearSensorScreenViewTests.cs`
- Modify: `Assets/Tests/Editor/SampleSceneHierarchyTests.cs`
- Modify: `Assets/Scenes/SampleScene.unity`

**Interfaces:**
- `ProvisionalSensorScreens`: `RearMapVehiclePosition = new Vector2(0f, 0.16f)`, `RearMapScale = 0.006f`.
- `RearSensorScreenView.mapBounds` conserva `new Rect(-0.42f, -0.26f, 0.84f, 0.44f)`.

- [ ] **Step 1: Ajustar la prueba del mapa a la curva nueva**

En `RearSensorScreenViewTests`:
- Reemplazar el cuerpo de `Solving_WithTwoDisconnectedDrops...` por la cobertura `50/16/70` y el acomodo de pozos cercanos (`z[-16,-6]`) de la prueba nueva, o eliminarla: `Screen_WithTwoDisconnectedDrops_DrawsBothShoreChains` la sustituye. No dejarla con `125/70`: con la escala nueva (`0.006`) el relleno se recorta contra el panel y la comparación de radios falla.
- Añadir:

```csharp
[Test]
public void Screen_RearMap_WithTheLeftCurve_StaysInsideThePanel()
{
    scanner.ConfigureCoverage(50f, 16f, 70f);
    AddFlatGround();
    rearScreen.BeginFocus();
    Solve();
    view.Refresh();

    Assert.IsTrue(view.IsScanAreaVisible);
    Assert.AreEqual(35.13f, view.CoverageAreaMaxRadius, 0.3f);
    Assert.AreEqual(140f, view.CoverageAreaAngularSpan, 0.5f);
    Assert.IsFalse(view.HasBarOutsidePanel(), "Ninguna marca fuera del panel");
    Assert.IsTrue(view.IsActiveSectorOnRearSide());
}

[Test]
public void Screen_WithTwoDisconnectedDrops_DrawsBothShoreChains()
{
    // Dos pozos desconectados dentro del abanico nuevo (x[-20,-8] y x[8,20], z[-16,-6]).
    scanner.ConfigureCoverage(50f, 16f, 70f);
    AddGround(-100f, 100f, -6f, 100f);
    AddGround(-100f, 100f, -100f, -16f);
    AddGround(-100f, -20f, -16f, -6f);
    AddGround(-8f, 8f, -16f, -6f);
    AddGround(20f, 100f, -16f, -6f);
    rearScreen.BeginFocus();
    Solve();
    view.Refresh();

    Assert.AreEqual(2, view.CurrentScan.ContourChainCount, "El terreno tiene dos caídas separadas");
    Assert.Greater(view.VisibleFillSegmentCount, 0);
    for (int i = 0; i < view.CurrentScan.SampleCount; i++)
    {
        if (view.CurrentScan.IsTransitableAt(i))
        {
            Assert.AreEqual(view.CurrentScan.GetFillRadius(i), view.VisibleFillRadius(i), 0.01f);
        }
    }
}
```

- [ ] **Step 2: Correr la prueba y ver que falla**

Run:
`"/Applications/Unity/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter RearSensorScreenViewTests -testResults Logs/RearSensorScreenViewTests.xml`

Expected: falla la prueba nueva (el mapa sigue con la escala de 125 m y el abanico queda diminuto o recortado).

- [ ] **Step 3: Recalibrar el mapa**

En `ProvisionalSensorScreens`: `RearMapVehiclePosition = new Vector2(0f, 0.16f)` y `RearMapScale = 0.006f`; actualizar el comentario que habla de 125 m. En `RearSensorScreenView`, mantener el rect y el icono en la nueva posición. No cambiar colores ni la lógica de dibujo.

- [ ] **Step 4: Añadir el escáner frontal y calibrar el Trasero en SampleScene**

Abrir `SampleScene` en el Editor:
- Seleccionar `Rover_Vehicle` → Add Component → `Front Terrain Scanner` (dejar los valores por defecto 50/16/30/2.2).
- Seleccionar el `RearTerrainScanner` existente → `Lateral Range = 50`, `Rear Range = 16`, `Coverage Half Angle = 70`.
- Guardar la escena.

En `SampleSceneHierarchyTests`, redefinir la invariante de `SampleScene_RoverVehicleHasTheCalibratedRearTerrainScanner` (ya no «el Trasero cubre 2.5 × el lateral»): el Trasero usa la curva del Izquierdo dentro de su abanico.
```csharp
var front = vehicle.GetComponent<FrontTerrainScanner>();
Assert.IsNotNull(front, "Rover_Vehicle necesita el escáner del Sensor Frente");
Assert.AreEqual(50f, front.LateralRange, 1e-3f);
Assert.AreEqual(30f, front.CoverageHalfAngle, 1e-3f);

var rear = vehicle.GetComponent<RearTerrainScanner>();
Assert.IsNotNull(rear, "Rover_Vehicle necesita el escáner del Sensor Trasero");
Assert.AreEqual(50f, rear.LateralRange, 1e-3f, "El Trasero usa la distancia lateral del Izquierdo");
Assert.AreEqual(16f, rear.RearRange, 1e-3f, "Justo atrás, la distancia corta del Izquierdo");
Assert.AreEqual(70f, rear.CoverageHalfAngle, 1e-3f);
Assert.AreEqual(16f, rear.CoverageRadius(180f), 1e-3f);
Assert.AreEqual(35.13f, rear.CoverageRadius(110f), 0.2f, "En el borde del abanico, la curva real");
Assert.IsTrue(rear.IsConfigured);
```

- [ ] **Step 5: Correr las pruebas de escena y de la pantalla**

Run: `SampleSceneHierarchyTests` y `RearSensorScreenViewTests`.
Expected: PASS. Si la escena conserva el `coverageRange: 125` viejo, el componente lo ignora; verificar en el Inspector que quedaron 50/16/70.

- [ ] **Step 6: Commit**

```bash
git add Assets/Scripts/Debug/ProvisionalSensorScreens.cs Assets/Scripts/Sensors/RearSensorScreenView.cs \
        Assets/Tests/Editor/RearSensorScreenViewTests.cs Assets/Tests/Editor/SampleSceneHierarchyTests.cs \
        Assets/Scenes/SampleScene.unity
git commit -m "feat(sensores): recalibrar el mapa del Trasero y montar el escáner frontal en la escena"
```

---

### Task 7: Alinear el GDD 16.8.3 y los anexos de las HUs

**Files:**
- Modify: `~/Documents/rover-dive/concept-definition.md` — §16.8.3
- Modify: `~/Documents/rover-dive/user-stories/s3.md` — anexos de S3-04, S3-05, S3-08 y S3-09

**Interfaces:**
- No hay código; el texto nuevo debe coincidir con los valores implementados (50/16, ±30°, ±70°).

- [ ] **Step 1: Reescribir la cobertura y el efecto del Sensor Frente**

En §16.8.3, apartado 2, sustituir la descripción de cobertura lineal por: el Frente detecta el terreno del cono frontal que el Izquierdo deja sin ver (±30° alrededor del frente), con la misma lectura topográfica del Izquierdo —sondeo del suelo, borde del terreno firme, relleno transitable y una sola cota—, a 50 m de alcance. Conserva su minijuego de botón sostenido (0→200 m a 38 m/s) y sus efectos. El efecto en pantalla: al soltar el botón, el trazado de huellas se queda a la vista con su resultado (líneas punteadas, marcas X/✓ y distancia) junto al mapa topográfico del cono frontal, que aparece durante los 3 s de lectura; después el escaneo termina y el trazado vuelve a su estado de intento.

- [ ] **Step 2: Reescribir la cobertura del Sensor Trasero**

En el apartado 4, sustituir «el alcance más grande y el ángulo más amplio» por: abanico trasero de ±70° que usa la misma curva de distancias del Izquierdo, 50 m hacia los laterales que se acortan hasta 16 m justo detrás; conserva la lectura topográfica, el marcador del monstruo y las actualizaciones de 40 fps durante 13 s. Ya no es el sensor de mayor alcance.

- [ ] **Step 3: Actualizar los anexos de las HUs**

En `user-stories/s3.md`, reemplazar el texto literal del GDD citado en S3-04, S3-05, S3-08 y S3-09 por los párrafos nuevos. No tocar criterios de aceptación, story points ni dependencias; el cambio es de cobertura y efecto, no de alcance de las HUs.

- [ ] **Step 4: Verificar que no queda el texto viejo**

Run:
`rg -n "no detecta huecos ni variaciones de nivel|mayor alcance y el ángulo más amplio|125 m" ~/Documents/rover-dive/concept-definition.md ~/Documents/rover-dive/user-stories/s3.md`

Expected: sin coincidencias en las secciones de Frente y Trasero (las menciones históricas de `reviews.md` no se tocan).

- [ ] **Step 5: Commit**

Solo si el repositorio de documentación lo permite; `~/Documents/rover-dive` no es un repositorio git, así que el cambio queda en disco y se reporta en el resumen. No hay commit de docs.

---

## Verificación en Play Mode

1. Abrir `SampleScene` y Play. Girar al frente, apuntar la pantalla y mantener el botón; soltar: el trazado se queda a la vista con su resultado (líneas, X/✓ y distancia) y el mapa del cono frontal aparece a su lado; a los 3 s el escaneo termina y el trazado vuelve a su estado de intento.
2. Con un barranco delante, la orilla se lee en el relleno del cono; en terreno plano no hay cota y la mancha verde llega a 50 m.
3. Girar a la izquierda: el mapa del Izquierdo sigue igual (300°, 50 m laterales, 16 m atrás).
4. Girar atrás, resolver 1-2-3: el abanico trasero se ve más corto justo detrás (16 m) y más amplio a los lados (35 m); el marcador azul del monstruo sigue funcionando.
5. Confirmar que el Frente no pinta nada detrás y que el Trasero no pinta nada delante.

## Self-review

- **Cobertura del pedido:** Frente = cono frontal del hueco del Izquierdo (±30°) con la mecánica del Izquierdo; Trasero = abanico trasero con la distancia del Izquierdo (50/16); minijuegos intactos; ambos mapas con relleno, sector y área. Cubierto por Tareas 2, 4, 5 y 6.
- **Sin cambio en el Izquierdo:** Tarea 1 delega en el núcleo y sus suites completas son la red.
- **Compatibilidad:** la sobrecarga de 2 argumentos del Trasero y las llamadas de la guardia/misiones se conservan; Tarea 5 lo prueba explícitamente.
- **Tipos y nombres:** `TerrainSectorScan`, `FrontTerrainScanner`, `SensorMapView`, `ConfigureMap`, `IsActiveSectorOnFrontSide` se usan igual en todas las tareas.
- **Review Focus:** cada línea tiene su prueba (Tareas 2, 4, 5 y 6).
- **Proporción:** el plan describe decisiones y pruebas; los cuerpos de implementación quedan en una línea por método.

## Execution Handoff

El plan está completo. Revisarlo y elegir el método de ejecución:

- **Subagent-driven:** un subagente implementa cada tarea y un revisor fresco la comprueba antes de la siguiente; al final, una revisión de toda la rama. Más caro, más seguro para un cambio que toca tres escáneres y tres vistas.
- **Native:** lo implemento yo en esta sesión tarea por tarea y luego un revisor fresco revisa la rama. Más rápido y barato; sin revisión independiente hasta el final.

Para este plan recomiendo **subagent-driven**, porque las tareas 4 y 5 dependen de las interfaces de las tareas 1–3 y un error en el recorte del mapa o en la curva del Trasero se propaga a varias suites.