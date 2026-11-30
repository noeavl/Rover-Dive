# Plan: el Frente se activa con el minijuego de figuras del Derecho y el sondeo se densifica

Fecha: 2026-11-30
Estado: aprobado por el PM (2 decisiones cerradas en la sesión)

## Goal

Dos cambios sobre los sensores topográficos, sin tocar el Sensor Izquierdo:

1. **Minijuego del Frente = minijuego del Sensor Derecho** (GDD 16.8.3, punto 3): una fila
   vertical de 6 figuras (cuadrados y triángulos) que el jugador clasifica de abajo hacia
   arriba haciendo clic en el recuadro «Cuadrados» (izquierda) o «Triángulos» (derecha). Un
   clic equivocado (o abandonar) genera un orden nuevo. Al completar las 6, el Frente inicia
   su escaneo. El Sensor Derecho conserva su propia configuración (9 s, +3 %/+3 %/+30 %): solo
   se comparte la implementación del minijuego, que hoy no existe en el proyecto.
2. **Densidad de rayos**: el sondeo topográfico del Frente y del Trasero pasa de cada 5° a
   cada 2.5° (Frente 13 → 25 rayos; Trasero 29 → 57), y el sondeo a lo largo de cada oruga del
   Frente pasa de 0.5 m a 0.25 m, para que la X caiga donde está el obstáculo real.

Decisiones cerradas (PM, 30/11):

- Densidad: doble (2.5°), solo Frente y Trasero — el Izquierdo se queda igual.
- Efecto en pantalla del Frente: se conservan las dos líneas por oruga con X/✓ (diseño del
  GDD, una línea por oruga); no se pasa a abanico. Como el minijuego de figuras ya no mide
  tiempo, el trazado se resuelve completo al activarse, contra el alcance calibrado del
  sensor (50 m), y el escaneo dura los 3 s de lectura.

## Reflection

El botón sostenido del Frente no era solo un minijuego: era el **selector de distancia** del
escaneo (`FrontSensor.CalculateScanDuration` = distancia / 38 m/s + 3 s) y el que hacía crecer
las líneas. Al cambiarlo por las figuras desaparecen las dos funciones, así que:

- La distancia del trazado pasa a ser el alcance calibrado del escáner frontal
  (`FrontTerrainScanner.LateralRange`, hoy 50 m). Las dos líneas se calculan una sola vez al
  activarse (choque → X a la distancia del obstáculo; sin choque → ✓ a 50 m).
- La duración del escaneo queda en `additionalDuration` (3 s) porque la distancia pedida es 0
  (`CalculateScanDuration(0)` = 3 s). No hace falta tocar `FrontSensor`: con 0 la lectura es
  la completa.

`FrontSensorMinigame` (772 líneas de pruebas incluidas) queda retirado de la pantalla: su
`TrackTrace`/`TrackTraceResult` se conservan (los usa el trazado) y el resto se elimina. El
minijuego nuevo no depende del Sensor Derecho en runtime: es una clase propia que el Derecho
podrá montar cuando se implemente su pantalla.

## Architecture

- `Assets/Scripts/Sensors/ShapeClassificationMinigame.cs` (nuevo): `ISensorMinigame` con 6
  figuras (`ShapeKind.Square` / `ShapeKind.Triangle`), un índice de progreso de abajo hacia
  arriba, dos recuadros (`Cuadrados`, `Triángulos`) con collider, y `Solved` con distancia 0.
  Reutiliza el patrón de entrada del Izquierdo/Trasero: `Mouse.current` + `Raycast` del
  collider de cada recuadro, sin `Input System` en la pantalla.
- `Assets/Scripts/Sensors/TrackTrace.cs` (nuevo): `TrackTrace` y `TrackTraceResult` movidos
  tal cual desde `FrontSensorMinigame.cs`.
- `Assets/Scripts/Sensors/FrontSensorScreenView.cs`: deja de recibir el `TextMesh` de
  distancia; dibuja el trazado ya resuelto (dos líneas + X/✓) y conserva el mapa topográfico
  y sus contadores públicos.
- `Assets/Scripts/Debug/ProvisionalSensorScreens.cs`: `BuildFrontPanel` sustituye el botón
  sostenido y el texto de distancia por la columna de 6 figuras y los dos recuadros; el resto
  del panel (orugas, marcas, mapa) se queda.
- `FrontTerrainScanner.cs` / `RearTerrainScanner.cs`: `angleStep` por defecto 2.5.
- `FrontTrackDetector.cs`: `radialStep` por defecto 0.25.

## Global Constraints

- **El Sensor Izquierdo no cambia**: 5°, 61 muestras, curva 50/16, mismo mapa. Sus suites son
  la red de seguridad.
- **El Trasero conserva** su paso mínimo de 2° (`Mathf.Max(2f, angleStep)`; 2.5 lo respeta), su
  curva 50/16 y su mapa; solo cambia la densidad.
- **Sin texto en el mapa**; el único texto permitido es el estado del sensor (`SensorScreen`).
- **No hay rama**: se commitea directo a `main` (instrucción del PM); el `.mat` ajeno
  (`Assets/Materials/Lever/M_Lever_YellowBadge.mat`) nunca entra en un commit.
- **Unity**: binario `/Applications/Unity/Unity.app/Contents/MacOS/Unity`, batchmode y **sin
  `-quit`**; la primera corrida tarda minutos.
- Comentarios XML en español, sin namespaces, un archivo por clase.

---

## Task 1: Densidad del sondeo (2.5° y 0.25 m)

**Files:**
- Modify: `Assets/Scripts/Sensors/FrontTerrainScanner.cs`, `Assets/Scripts/Sensors/RearTerrainScanner.cs`,
  `Assets/Scripts/Sensors/FrontTrackDetector.cs`,
  `Assets/Scripts/Debug/ProvisionalSensorScreens.cs`, `Assets/Scenes/SampleScene.unity`
- Test: `Assets/Tests/Editor/FrontTerrainScannerTests.cs`,
  `Assets/Tests/Editor/FrontSensorScreenViewTests.cs`,
  `Assets/Tests/Editor/SampleSceneHierarchyTests.cs` (si codifica el paso)

- [ ] **Step 1: Pruebas que fallan.** En `FrontTerrainScannerTests`, cambiar las aserciones de
  13 muestras a 25 (y el mensaje); añadir que con `angleStep` por defecto el barrido da 25
  muestras de −30° a +30° cada 2.5°. En `RearTerrainScannerTests`, afirmar 57 muestras de 110°
  a 250°. En `FrontSensorScreenViewTests`, `SampleCount`/`VisibleFillSegmentCount` de 13 a 25.
  En la prueba del detector (si existe `FrontTrackDetectorTests`), afirmar el paso de 0.25 m.
- [ ] **Step 2: Correr y ver el rojo.** Unity sin `-quit`, filtros `FrontTerrainScannerTests`,
  `RearTerrainScannerTests`, `FrontSensorScreenViewTests`. Deben fallar por los conteos.
- [ ] **Step 3: Implementar.** `angleStep = 2.5f` en ambos escáneres (tooltip igual);
  `radialStep = 0.25f` en `FrontTrackDetector`; `FrontMapPoolSize = 13 → 25` con su comentario;
  en la escena, `angleStep: 5` del Trasero y del Frente → `2.5` (**el del Izquierdo se queda en
  5**).
- [ ] **Step 4: Verde.** Las tres suites + `LeftSensorMinigameTests` (regresión del Izquierdo).
- [ ] **Step 5: Commit.** `git commit -m "feat(sensores): doblar la densidad del sondeo del Frente y del Trasero"`.

**Acceptance:** Frente 25 rayos y Trasero 57; el Izquierdo sigue con 61; el sondeo de oruga
usa 0.25 m; la escena serializa 2.5 en los dos escáneres nuevos y 5 en el Izquierdo.

---

## Task 2: Minijuego de figuras, pantalla y trazado fijo a 50 m

> **Ruling M-1 (30/11)**: las antiguas Tareas 2 y 3 se ejecutan juntas. Separarlas dejaría un
> estado intermedio roto (la pantalla sin botón pero el trazado aún pidiendo la distancia del
> botón). Esta tarea absorbe la integración: al recibir `Solved`, la vista resuelve las dos
> líneas contra `FrontTerrainScanner.LateralRange` (50 m) y `FrontSensor.NotifyMinigameCompleted(0f)`
> deja el escaneo en `additionalDuration` (3 s). La documentación pasa a ser la Tarea 3.

**Files:**
- Create: `Assets/Scripts/Sensors/ShapeClassificationMinigame.cs` (+ `.meta`),
  `Assets/Scripts/Sensors/TrackTrace.cs` (+ `.meta`)
- Modify: `Assets/Scripts/Debug/ProvisionalSensorScreens.cs`,
  `Assets/Scripts/Sensors/FrontSensorScreenView.cs`
- Delete: `Assets/Scripts/Sensors/FrontSensorMinigame.cs` (+ `.meta`) y
  `Assets/Tests/Editor/FrontSensorMinigameTests.cs` (+ `.meta`)
- Test: `Assets/Tests/Editor/ShapeClassificationMinigameTests.cs`,
  `Assets/Tests/Editor/FrontSensorScreenViewTests.cs`

- [ ] **Step 1: Pruebas que fallan.** `ShapeClassificationMinigameTests`: Begin genera 6
  figuras (mezcla de cuadrados y triángulos, al menos una de cada una); la secuencia correcta
  de abajo hacia arriba resuelve con `Solved` (distancia 0) y `Clicked` por clic; un recuadro
  equivocado emite `Failed` y genera un orden nuevo; `Abort` deja `IsActive` en false.
- [ ] **Step 2: Rojo.**
- [ ] **Step 3: Implementar la clase.** `ShapeKind { Square, Triangle }`;
  `shapeOrder[SensorScreen]`; `CurrentIndex`; `Boxes[2]` con collider (Cuadrados izquierda,
  Triángulos derecha); `PressBox(ShapeKind)` → acierto avanza, fallo reinicia con orden nuevo;
  completar → `Solved?.Invoke(0f)`; `Begin`/`Abort` según la interfaz. Sin dependencias del
  Sensor Derecho.
- [ ] **Step 4: Mover `TrackTrace`** a su archivo, sin cambios de comportamiento, y borrar
  `FrontSensorMinigame` + sus pruebas.
- [ ] **Step 5: Pantalla.** En `BuildFrontPanel`: quitar `HoldButton` y el `TextMesh` de
  distancia; crear la columna de 6 figuras (arriba del icono del vehículo, en el panel del
  trazado) y los dos recuadros; montar `ShapeClassificationMinigame` en la raíz de la pantalla
  y pasarlo a `FrontSensorScreenView`. `FrontSensorScreenView` deja de recibir el texto de
  distancia y dibuja las figuras/marcas.
- [ ] **Step 6: Verde.** `ShapeClassificationMinigameTests` + `SensorScreenAccessTests`.
- [ ] **Step 7: Commit.** `git commit -m "feat(sensores): minijuego de clasificación de figuras en la pantalla del Frente"`.

**Acceptance:** la pantalla del Frente muestra 6 figuras y dos recuadros; resolver la
secuencia llama a `Solved(0)`; un fallo reinicia con orden nuevo; no queda ninguna referencia a
`FrontSensorMinigame`; `TrackTrace` sigue compilando donde se usa.

---

## Task 3: Integración del Frente (trazado a 50 m y escaneo de 3 s)

**Files:**
- Modify: `Assets/Scripts/Sensors/FrontSensorScreenView.cs`,
  `Assets/Scripts/Debug/ProvisionalSensorScreens.cs`
- Test: `Assets/Tests/Editor/FrontSensorScreenViewTests.cs`,
  `Assets/Tests/Editor/SensorScreenAccessTests.cs`

- [ ] **Step 1: Pruebas que fallan.** Con suelo plano hasta 60 m y el minijuego resuelto: las
  dos líneas van a 50 m con ✓; con un obstáculo a 12 m en la oruga izquierda: esa línea mide
  12 m con X y la derecha 50 m con ✓; el escaneo del Frente dura 3 s
  (`FrontSensor.TotalScanDuration`); el trazado ya está resuelto antes del primer `Tick` (no
  crece con el tiempo).
- [ ] **Step 2: Rojo.**
- [ ] **Step 3: Implementar.** El trazado se resuelve al recibir `Solved`: distancia =
  `FrontTerrainScanner.LateralRange` (50 m por defecto), una consulta por oruga a
  `FrontTrackDetector.TryDetectObstacle`. `FrontSensor.NotifyMinigameCompleted(0f)` deja el
  escaneo en 3 s. Eliminar el estado `IsHolding`/`CurrentDistance` de la vista y sus usos.
- [ ] **Step 4: Verde.** `FrontSensorScreenViewTests`, `SensorScreenAccessTests` y la regresión
  del `RearSensorScreenViewTests` (28).
- [ ] **Step 5: Escena.** Revisar que `SampleScene` no conserve campos serializados del
  minijuego retirado; si el builder es procedural, no hay cambio de escena.
- [ ] **Step 6: Commit.** `git commit -m "feat(sensores): el Frente resuelve el trazado a su alcance al activarse"`.

**Acceptance:** X a la distancia real del obstáculo, ✓ a 50 m sin obstáculo, escaneo de 3 s,
sin rastro del botón sostenido.

---

## Task 3: Documentación

**Files:**
- Modify: `~/Documents/rover-dive/concept-definition.md` (§16.8.3 punto 2 y la línea de la tabla
  `Vehiculo_Sensores.cfg`), `~/Documents/rover-dive/user-stories/s3.md` (anexos S3-04 y S3-05)
- Modify: la sección de verificación en Play Mode de este plan.

- [ ] Reemplazar en el GDD el minijuego del Frente (botón 38 m/s) por la clasificación de 6
  figuras y dejar el efecto en «trazado completo al activarse, hasta los 50 m del alcance, X en
  el obstáculo / ✓ si está despejado, con 3 s de lectura».
- [ ] Actualizar la tabla de sensores y los anexos con el mismo texto literal.
- [ ] Verificación: `rg -n "38.00 m/s|hasta 200|botón de presión continua"` sin coincidencias en
  las secciones del Frente.

**Acceptance:** GDD y anexos describen el minijuego de figuras y el trazado fijo; el resto de
los sensores intacto.

---

## Verificación en Play Mode

1. Pared frontal, clic en la pantalla: aparecen 6 figuras y dos recuadros; clasificar mal
   genera un orden nuevo.
2. Clasificar las 6 de abajo hacia arriba: las dos líneas se dibujan completas al instante; con
   una roca delante de una oruga, esa línea lleva X a la distancia de la roca y la otra ✓ a
   50 m.
3. El mapa del cono (25 rayos ahora) se enciende junto al trazado y dura 3 s.
4. El Izquierdo sigue igual (61 muestras) y el Trasero muestra 57 rayos en su abanico.