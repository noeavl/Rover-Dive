# S4-10 — Línea Única en la Orilla Más Cercana (Sensor Izquierdo) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [x]`) syntax for tracking.

**Goal:** Hacer que `LeftSensorScreenView` dibuje solo la cota de la orilla más cercana (`NearestContourSegments`), igual que ya hace `RearSensorScreenView`, y cubrir el criterio con un caso de prueba que plante dos caídas desconectadas.

**Architecture:** El criterio de «una sola cota» ya está implementado en `TerrainEdgeScan.NearestContourSegments` (backfilled en S3-08). El único cambio de producción es una línea en `LeftSensorScreenView.DrawScan()`: reemplazar `ContourSegments` por `NearestContourSegments`. La prueba existente que compara `VisibleContourSegmentCount` con `ContourSegments.Count` debe actualizarse para comparar con `NearestContourSegments.Count`.

**Tech Stack:** C# · Unity 6 · NUnit (EditMode) · `TerrainEdgeScan` · `LeftSensorScreenView` · `LeftSensorMinigameTests`

**Spec:** `Assets/Tests/Editor/RearSensorScreenViewTests.cs:338-358` — prueba gemela del Trasero que ya documenta el patrón exacto; GDD 16.8.3 citado en el comentario de `TerrainEdgeScan` líneas 60-62.

## Global Constraints

- No tocar el minijuego del patrón (S3-06), sus actualizaciones ni sus efectos (S3-07).
- No tocar `RearSensorScreenView` ni `RearTerrainScanner`.
- No tocar el consumo de energía, Atracción, Reacción ni Área: solo cambia el criterio de dibujo.
- `NearestContourSegments` y `ContourSegments` ya existen en `TerrainEdgeScan`; no se modifican.
- El vehículo de prueba va en `x = 300 m` (posición canónica de `LeftSensorMinigameTests`).
- Suite EditMode: comando `unity test-runner run --testPlatform editmode`.

## Review Focus

- **Cadena única con un solo segmento** (dos muestras contiguas con borde): `NearestContourSegments.Count == 1` → `VisibleContourSegmentCount == 1`; ya cubierta por el Escenario 2 reutilizado.
- **Dos caídas de igual distancia mínima** (empate): `NearestContourSegments` conserva la primera cadena evaluada; el test nuevo no planta este caso, pero es inofensivo porque la condición de la spec dice «más cercana», no «desempate definido». No requiere test adicional.
- **Parpadeo de actualización (S3-07) con dos caídas**: `ApplyContourVisibility` lee `shownSegmentCount` que ahora viene de `NearestContourSegments.Count`; los tests de parpadeo de `LeftSensorEffectsTests` siguen pasando sin cambio porque usan un barranco simple. Cubierto implícitamente; no requiere test nuevo.
- **Cobertura sin escáner** (`Scanner == null`): `DrawScan` recibe `scan == null` → `shownSegmentCount = 0`; sin cambio en esta rama. Ya cubierto.
- **Contour bars insuficientes** (más segmentos que slots en `contourBars`): el bucle ya tiene `i < contourBars.Length && i < shownSegmentCount`; sin cambio. No requiere test.

---

## Task 1: Cambiar el criterio de dibujo a `NearestContourSegments`

**Files:**
- Modify: `Assets/Scripts/Sensors/LeftSensorScreenView.cs:320-328`

**Interfaces:**
- Consumes: `TerrainEdgeScan.NearestContourSegments` — `IReadOnlyList<KeyValuePair<Vector2, Vector2>>` (ya existe, mismo tipo que `ContourSegments`)
- Produces: `VisibleContourSegmentCount` ahora refleja solo la cadena más cercana

- [x] **Step 1: Escribir el test que falla**

  En `Assets/Tests/Editor/LeftSensorMinigameTests.cs`, añadir el método **antes** del cierre de la clase:

  ```csharp
  [Test]
  public void Screen_WithTwoDisconnectedDrops_DrawsOnlyTheNearestShoreLine()
  {
      // Dos caídas desconectadas en el lateral izquierdo:
      // suelo firme de x[-100,100] hasta z[-100,100] excepto un hoyo en x[-20,-8] z[-40,-20].
      AddGround(-100f, 100f, -20f, 100f);           // banda frontal-lateral
      AddGround(-100f, 100f, -100f, -40f);           // banda trasera lejana
      AddGround(-100f, -20f, -40f, -20f);            // puente izquierdo del hoyo
      AddGround(-8f,   8f,   -40f, -20f);            // puente central del hoyo
      AddGround(20f,  100f,  -40f, -20f);            // puente derecho del hoyo
      Physics.SyncTransforms();

      leftScreen.BeginFocus();
      SolveWithPointer();
      view.Refresh();

      Assert.IsTrue(view.IsMapVisible);
      Assert.AreEqual(2, view.CurrentScan.ContourChainCount,
          "El terreno tiene dos caídas separadas");
      Assert.AreEqual(view.CurrentScan.NearestContourSegments.Count,
          view.VisibleContourSegmentCount,
          "La pantalla dibuja solo la cota de la orilla más cercana, no las dos");
      Assert.Less(view.VisibleContourSegmentCount,
          view.CurrentScan.ContourSegments.Count,
          "La línea completa traía las dos cadenas; la dibujada conserva solo una");
      Assert.Greater(view.VisibleContourSegmentCount, 0);
  }
  ```

- [x] **Step 2: Correr el test para verificar que falla**

  ```
  unity test-runner run --testPlatform editmode --filter "LeftSensorMinigameTests.Screen_WithTwoDisconnectedDrops_DrawsOnlyTheNearestShoreLine"
  ```

  Resultado esperado: **FAIL** — `view.VisibleContourSegmentCount` es igual a `ContourSegments.Count` (dibuja las dos cadenas) en vez de `NearestContourSegments.Count`.

- [x] **Step 3: Implementar el cambio en `LeftSensorScreenView.DrawScan()`**

  En `Assets/Scripts/Sensors/LeftSensorScreenView.cs`, dentro de `DrawScan()`, reemplazar las dos referencias a `ContourSegments` por `NearestContourSegments`:

  ```
  // Antes (línea ~320):
  shownSegmentCount = scan != null ? scan.ContourSegments.Count : 0;
  // Después:
  shownSegmentCount = scan != null ? scan.NearestContourSegments.Count : 0;

  // Antes (línea ~328):
  PlaceBar(contourBars[i], MapPoint(scan.ContourSegments[i].Key), MapPoint(scan.ContourSegments[i].Value));
  // Después:
  IReadOnlyList<KeyValuePair<Vector2, Vector2>> contour = scan.NearestContourSegments;
  PlaceBar(contourBars[i], MapPoint(contour[i].Key), MapPoint(contour[i].Value));
  ```

  > Extraer `scan.NearestContourSegments` a una variable local `contour` antes del bucle evita la doble indirección, igual que hace `RearSensorScreenView.DrawScan()` (línea 236).

- [x] **Step 4: Correr el test nuevo para verificar que pasa**

  ```
  unity test-runner run --testPlatform editmode --filter "LeftSensorMinigameTests.Screen_WithTwoDisconnectedDrops_DrawsOnlyTheNearestShoreLine"
  ```

  Resultado esperado: **PASS**.

- [x] **Step 5: Actualizar la aserción del test existente**

  En `Assets/Tests/Editor/LeftSensorMinigameTests.cs`, método `Screen_ShowsTheMapWithTheLine_WhileTheScanRuns` (línea 385), cambiar:

  ```csharp
  // Antes:
  Assert.AreEqual(view.CurrentScan.ContourSegments.Count, view.VisibleContourSegmentCount);
  // Después:
  Assert.AreEqual(view.CurrentScan.NearestContourSegments.Count, view.VisibleContourSegmentCount);
  ```

  > Con un barranco único, `NearestContourSegments.Count == ContourSegments.Count`, así que la semántica del test no cambia; solo se alínea con el criterio nuevo.

- [x] **Step 6: Correr la suite completa de EditMode**

  ```
  unity test-runner run --testPlatform editmode
  ```

  Resultado esperado: **todo verde**, incluyendo `LeftSensorMinigameTests`, `LeftSensorEffectsTests` y `RearSensorScreenViewTests`.

- [x] **Step 7: Commit**

  ```bash
  git add Assets/Scripts/Sensors/LeftSensorScreenView.cs \
          Assets/Tests/Editor/LeftSensorMinigameTests.cs
  git commit -m "feat(S4-10): izquierdo dibuja solo la orilla más cercana (NearestContourSegments)"
  ```
