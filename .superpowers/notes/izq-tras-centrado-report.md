# Sensores Izquierdo y Trasero — minijuego centrado y solo el escaneo durante la lectura

Regla del Frente (commit `dca74f1`) aplicada al **Izquierdo** (S3-06) y al **Trasero** (S3-08):
el minijuego vive en un grupo propio centrado en el display y es lo único visible mientras el intento
está en curso; al resolverlo y arrancar el escaneo (`sensor.IsScanActive`) el minijuego se apaga
**entero** y solo se ve el mapa/escáner, centrado; al terminar el escaneo vuelve el minijuego. Sin
energía o sin foco, todo apagado. Sin texto nuevo salvo el `Label` de estado.

## Izquierdo (S3-06)

### Posiciones antes → después (metros sobre la cara del display; display = 0.9 × 0.55)
Antes:
- Un único `LeftPanel` en (0, 0, depth). Dentro, la cuadrícula (`PatternGrid`) con
  `LeftSensorMinigame.gridCenter = (-0.22, -0.03)`, `gridSpacing = 0.1` → 9 puntos en
  x ∈ [-0.32, -0.12], y ∈ [-0.13, 0.07] (a la izquierda del display).
- El mapa (`TerrainMap`) con el icono del vehículo en `LeftMapVehiclePosition = (0.12, -0.06)`,
  `LeftMapScale = 0.0042` (a la derecha).

Después:
- Grupo propio del minijuego **`LeftMinigame`** en (0, 0, depth) con los 9 puntos y sus trazos.
  `gridCenter = (0, 0)` → puntos en x ∈ [-0.1, 0.1], y ∈ [-0.1, 0.1] (≈ ±0.1175 con el tamaño del
  punto): **centrado** en el display.
- Grupo del mapa **`LeftMap`** en (0, 0, depth) (hermano, misma rotación), icono del vehículo en
  **`LeftMapVehiclePosition = (0, 0)`**, `LeftMapScale = 0.0042` **sin cambios**: el abanico de 50 m
  (±0.21 m) cabe completo y centrado en el display.

### Contrato de visibilidad (`LeftSensorScreenView`)
- Fuera del escaneo (intento en curso): `LeftMinigame` **encendido** (cuadrícula + trazos), `LeftMap`
  apagado.
- `sensor.IsScanActive`: `LeftMinigame` **apagado entero** —también el patrón ya resuelto en verde— y
  `LeftMap` encendido, centrado.
- Al terminar el escaneo: vuelve la cuadrícula (intento nuevo).
- Sin energía o sin foco: todo apagado (`Blank`).
- Se eliminó el caso «patrón resuelto en verde durante el escaneo» (`solvedEmission` y la rama
  `solved` de `DrawGrid`). Nuevo API: `GridRoot`.

## Trasero (S3-08)

### Posiciones antes → después
Antes:
- Un único `RearPanel` en (0, 0, depth). Dentro, `Cells` (3 casillas a `RearCellY = 0.02`, centradas
  en horizontal) y `TerrainMap` (icono del vehículo en `RearMapVehiclePosition = (0, 0.16)`,
  `RearMapScale = 0.006`).

Después:
- Grupo de casillas **`RearCells`** en (0, 0, depth) con las 3 casillas a **`RearCellY = 0`**
  (centradas en el display; ancho total 0.62 m < 0.9 m).
- Grupo del mapa **`RearMap`** en (0, 0, depth) (hermano), icono del vehículo en
  **`RearMapVehiclePosition = (0, 0)`**, `RearMapScale = 0.006` sin cambios. El abanico (16 m justo
  atrás, ≈35 m en el borde, 70° de semiángulo) cabe completo centrado.

### Contrato de visibilidad (`RearSensorScreenView`)
- Fuera del escaneo: `RearCells` **encendido**, `RearMap` apagado.
- `sensor.IsScanActive`: `RearCells` **apagado entero** y `RearMap` encendido, centrado, con su
  marcador azul del monstruo como hoy.
- Al terminar el escaneo: vuelven las casillas.
- Sin energía o sin foco: todo apagado.
- Nota: `RearSensorMinigame.IsActive` ya queda en `false` al resolver, así que las casillas se
  ocultaban solas; ahora se apagan **explícitamente** durante `IsScanActive` (`&& !scanning`) para que
  el contrato no dependa de ese detalle. Nuevo API: `CellsRoot`, `MapVehiclePosition`.

## Profundidad (el bug que rompió el Frente)
Los grupos (`LeftMinigame`, `LeftMap`, `RearCells`, `RearMap`) son hijos directos de la raíz de la
pantalla y quedan a **z = depth** (`labelDepth = BezelDepth*0.5 + 0.006 = 0.026`), **delante** de la
cara del `Display` (z = `BezelDepth*0.5 + 0.002 = 0.022`). Ninguno en `Vector3.zero`. Se añadió la
aserción `AssertInFrontOfDisplay` (z local del grupo > z local del `Display`, y que coincida entre
minijuego y mapa) en las dos suites nuevas.

## Pruebas (EditMode, Unity `-batchmode -runTests -testPlatform EditMode`)
Comando por suite:
`"/Applications/Unity/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter <Suite> -testResults Logs/<suite>.xml` (sin `-quit`).

- **Nueva suite** `LeftSensorScreenViewTests` (7 casos): minijuego centrado y único fuera del escaneo;
  oculto durante el escaneo (mapa centrado y solo); vuelve tras el escaneo; apagado sin foco y sin
  energía; nada de texto salvo el `Label`; puntos dentro del display; profundidad delante del display.
- `RearSensorScreenViewTests` (29 casos): + centrado de casillas y mapa, apagado de casillas durante el
  escaneo, profundidad.
- `LeftSensorMinigameTests`: reescritas las dos pruebas que asumían la cuadrícula visible en verde
  durante el escaneo (`Screen_ShowsTheMapWithTheLine_WhileTheScanRuns` →
  `Screen_ShowsOnlyTheMinigame_WhileTheAttemptRuns_AndOnlyTheMapDuringTheScan`, y
  `Screen_LeftMapArea_CoversTheFanAndStaysClearOfTheGrid` →
  `Screen_LeftMap_IsCentered_CoversTheFan_AndDoesNotShareTheScreenWithTheGrid`).

### Rojo → verde (contrato nuevo)
Se revirtió temporalmente el arreglo (posiciones viejas, `minigamePanel` en `Vector3.zero`, y la rama
`IsActive || solved`) y se corrieron las dos suites nuevas:

- **Rojo** — `LeftSensorScreenViewTests` 4/7 (fallan: profundidad `LeftMinigame debe quedar delante del
  display... Expected: > 0.022 / But was: 0.0`; cuadrícula visible durante el escaneo ×2);
  `RearSensorScreenViewTests` 27/29 (fallan: casilla centrada en vertical `But was: 0.02`; posición del
  vehículo en el mapa `But was: 0.16`).
- **Verde** (con el arreglo) — `LeftSensorScreenViewTests` 7/7; `RearSensorScreenViewTests` 29/29.

### Verde final (todas las suites)
- `LeftSensorScreenViewTests` 7/7 · `RearSensorScreenViewTests` 29/29
- `LeftSensorMinigameTests` 46/46 · `RearTerrainScannerTests` 19/19 · `SensorScreenAccessTests` 21/21
- `FrontSensorScreenViewTests` 20/20 (regresión) · `ShapeClassificationMinigameTests` 11/11
- Extra de seguridad: `LeftSensorEffectsTests` 15/15 · `CabinInteriorScreenAccessTests` 2/2 ·
  `VehiclePowerControllerTests` 37/37
- `MinijuegoUiAudioTests`: 0 pruebas con el filtro (el archivo existe; preexistente, ver dudas).
- `SampleSceneHierarchyTests.Scenario1_Avance`: falla preexistente; no se persiguió.

## Dudas / notas
- **La suite `LeftSensorScreenViewTests` no existía**: las pruebas de pantalla del Izquierdo vivían
  dentro de `LeftSensorMinigameTests.cs`. Se creó la suite dedicada (7 casos, mismo patrón que
  `FrontSensorScreenViewTests`) y se reescribieron en su sitio las dos pruebas que contradecían el
  contrato nuevo. No se borró ninguna prueba sin sustituto.
- **Mapa del Trasero a (0,0)**: con el vehículo centrado, el abanico **real** (16 m atrás / ≈35 m en el
  borde) cabe completo en el display. Un abanico circular artificial de 62,5 m (radio 0,375 m) ya no
  cabría centrado (el display solo llega a ±0,275 m), así que `Screen_DrawsTheCoverageFan_OnFlatGround`
  pasó a usar la curva real `ConfigureCoverage(50, 16, 70)`.
- **Escala del Izquierdo sin cambios (0,0042)**: el abanico de 50 m (±0,21 m) cabe completo centrado.
- **`MinijuegoUiAudioTests` devuelve 0 casos** con `-testFilter MinijuegoUiAudioTests` (el archivo
  existe en `Assets/Tests/Editor`). Es el mismo comportamiento que reportó el informe del Frente;
  conviene confirmarlo con el PM.
- No se tocó el Frente ni el Derecho (el Derecho sigue con `ProvisionalSensorMinigame`).
- Los `Assets/Materials/**/*.mat` modificados por Unity quedaron **fuera** del commit.
