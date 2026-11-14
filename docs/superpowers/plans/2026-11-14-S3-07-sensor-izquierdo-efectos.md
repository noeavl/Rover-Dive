# S3-07 — Sensor Izquierdo: actualizaciones durante el escaneo y efectos — Implementation Plan

**Goal:** Que la línea del terreno firme del Sensor Izquierdo se re-sondee tres veces (con un parpadeo
breve de 0.1 s en cada una) a lo largo de los 4 s del escaneo, y que cada escaneo aplique una sola vez
sus efectos: 100 % del Ratio de consumo durante 1 s, +2 % redondeado de la Cantidad de Atracción
actual, +4 % redondeado de la Reacción actual de los «Interesados» que estén dentro del Área de
Atracción, y +80 % del Área de Atracción durante 8 s.

**Architecture:**

- `LeftSensorScreenView` ya re-sondeaba al cambiar el id de escaneo (S3-06); ahora lo hace por el par
  `(CurrentScanId, UpdateCountInCurrentScan)`, así que cada actualización de `LeftSensor` vuelve a
  llamar a `LateralTerrainScanner.Scan()` y la línea sigue al vehículo en marcha. En cada
  actualización arranca un parpadeo de 0.1 s que apaga solo las barras del contorno; el temporizador
  vive en un `Tick(float)` público llamado desde `LateUpdate`, sin corrutinas, como el resto del
  proyecto.
- La capa de efectos se completa por simetría con lo que S3-05 hizo con la Atracción:
  `IEnvironmentAttention` gana `GetAttractionRadius(source)` (radio vigente del Área, ya con las
  modificaciones activas aplicadas) y `IEnemyReaction.IncreaseReaction` recibe ese radio y devuelve
  los puntos de Reacción aplicados. `SensorEffectsManager` sigue siendo la única pieza que orquesta:
  lee el radio del puerto de atención y se lo pasa al de reacción.
- `ProvisionalEnemyReaction` aplica a cada `ProvisionalInterested` de la escena el porcentaje
  redondeado sobre **su** Reacción actual, solo si está dentro del radio del Área.
  `ProvisionalEnvironmentAttention` gana un radio base, con lo que su `ActiveAreaModifierPercentage`
  (que ya expiraba por `Tick`) hace que el radio vuelva solo a la normalidad a los 8 s, sin restaurar
  nada a mano.
- `ProvisionalInterestedTargets` coloca en la cabina de pruebas dos Interesados —uno dentro del Área
  normal y otro que solo entra con la expansión del 80 %— igual que `ProvisionalFrontObstacles` en
  S3-04.

**Tech Stack:** Unity 6 (6000.0.83f1), C#, NUnit (EditMode), Input System, `SensorEffectsManager` y sus
puertos (`IVehicleEnergySource`, `IEnvironmentAttention`, `IEnemyReaction`).

**Spec:** HU S3-07 (Épica M-03), GDD 16.8.3 — Sensor Izquierdo. Rama
`feature/S3-07-sensor-izquierdo-efectos`, base `main` (incluye S3-05 y S3-06 fusionadas).

---

## Reglas y decisiones

| Regla / escenario | Implementación |
|---|---|
| E1 / R1 — la línea se actualiza 3 veces en 4 s y luego el sensor vuelve al estado inicial | La cadencia es la de S3-01 (`updateCount = 3`, umbrales en `TotalScanDuration × (i+1)/(updateCount+1)` → 1 s, 2 s y 3 s). La vista re-sondea en cada una; a los 4 s `CompleteScan` apaga el mapa. |
| E1 — feedback de cada actualización | Parpadeo de 0.1 s (apagada → encendida) de la línea de contorno. El trazado inicial del escaneo no parpadea: aparece directo. |
| E2 / R2 — consumo de energía | 100 % del Ratio de consumo actual durante 1 s (con 3 u/s: 3 u/s × 1 s = 3 u), ya desde S3-02. No se extiende por los 4 s ni por las actualizaciones. |
| E3 / R3 — atención del entorno | +2 % de la Cantidad de Atracción actual, redondeado, una sola vez (S3-05). Modifica la cantidad actual, no el máximo, y puede superarlo. |
| E3 / R3 — reacción de los elementos interesados | +4 % de la Reacción actual de cada Interesado, redondeado, una sola vez, y solo a los que estén dentro del Área de Atracción. |
| E3 / R3 — duración definida | El Área de Atracción se expande un 80 % de forma instantánea durante 8 s y luego vuelve a la normalidad. |

- **Las 3 actualizaciones no re-aplican efectos:** se conserva la unicidad por `(sensorType, scanId)`
  de S3-02 y `TriggerInformationUpdate` sigue sin tocar `CurrentRegisteredEffects`.
- **Orden de aplicación:** se conserva el orden de `ApplyScanEffects`
  (Atracción → Reacción → Área), así que el +4 % usa el radio del Área **previo** a la expansión del
  80 %, igual que el orden en que el GDD lista los efectos.
- **Parpadeo independiente del framerate:** un cuadro largo consume el parpadeo completo en vez de
  dejar la línea apagada, y el parpadeo no sobrevive al final del escaneo.
- **`ReactionAdded` pasa a ser puntos aplicados**, no el porcentaje configurado, igual que
  `AttractionAdded` en S3-05. El diagnóstico (F8) muestra ambos en puntos y añade el radio del Área
  usado, los Interesados dentro del Área y cuántos subieron de verdad.
- **El puerto de reacción se queda mínimo:** devuelve los puntos totales y nada más. El detalle de
  Interesados lo lee el diagnóstico del `ProvisionalEnemyReaction`, para que el sistema definitivo de
  S5 no tenga que implementar miembros que solo sirven a QA.
- **Fuera de alcance:** reglas definitivas de Atracción (S4) y de Reacción / Interesados (S5), el
  minijuego de patrón y la línea del terreno (S3-06), y el resto de los sensores.

## File Structure

| Path | Acción | Responsabilidad |
|---|---|---|
| `Assets/Scripts/Sensors/LeftSensorScreenView.cs` | Modify | Re-sondeo por `(scanId, updateCount)`, `Tick(float)` con el parpadeo de 0.1 s, `TerrainScanCount` e `IsContourBlinking`. |
| `Assets/Scripts/Sensors/IEnvironmentAttention.cs` | Modify | `GetAttractionRadius(source)`: radio vigente del Área. |
| `Assets/Scripts/Sensors/ProvisionalEnvironmentAttention.cs` | Modify | `baseAttractionRadius` + `CurrentAttractionRadius` derivado de los modificadores activos; `Configure(current, max, baseRadius)`. |
| `Assets/Scripts/Sensors/IEnemyReaction.cs` | Modify | `int IncreaseReaction(source, percentage, attractionAreaRadius)`. |
| `Assets/Scripts/Sensors/ProvisionalEnemyReaction.cs` | Modify | 4 % redondeado por Interesado dentro del radio; totales y contadores de alcanzados. |
| `Assets/Scripts/Sensors/ProvisionalInterested.cs` | Create | Interesado provisional: Reacción actual y `ApplyReactionPercentage`. |
| `Assets/Scripts/Sensors/SensorEffectsManager.cs` | Modify | Pasa el radio del puerto de atención al de reacción y registra los puntos devueltos. |
| `Assets/Scripts/Sensors/SensorImpactRecord.cs` | Modify | `ReactionAdded` en puntos; nuevo `AttractionAreaRadius`. |
| `Assets/Scripts/Sensors/SensorDiagnosticView.cs` | Modify | Atracción y Reacción en puntos, radio del Área, Interesados dentro y alcanzados. |
| `Assets/Scripts/Debug/ProvisionalInterestedTargets.cs` | Create | Dos Interesados de prueba a 12 m y 28 m a la izquierda del vehículo. |
| `Assets/Scripts/Debug/CabinTestRig.cs` | Modify | Crea los Interesados provisionales en Play. |
| `Assets/Tests/Editor/LeftSensorEffectsTests.cs` | Create | Escenarios 1-3 desde el minijuego real (15 pruebas). |
| `Assets/Tests/Editor/SensorEffectsTestDoubles.cs` | Modify | Dobles con las firmas nuevas. |
| `Assets/Tests/Editor/SensorEffectsManagerTests.cs` | Modify | El record guarda los puntos devueltos por el puerto. |
| `Assets/Tests/Editor/SensorDiagnosticViewTests.cs` | Modify | Atracción y Reacción mostradas en puntos. |

## Verificación en Play Mode

1. Play, girar a la pared izquierda y clic en la pantalla «SENSOR IZQUIERDO»: aparece la cuadrícula
   con 3 puntos verdes.
2. Unir los 3 puntos: arranca el escaneo y aparece el mapa con la cobertura y la leyenda.
3. Observar los 4 s: la línea de contorno parpadea tres veces (a ~1 s, ~2 s y ~3 s) y a los 4 s el
   mapa se apaga y la pantalla vuelve a ofrecer la cuadrícula.
4. F8 (pestaña Izquierdo): el escaneo muestra 3 actualizaciones, energía 3 u en 1 s, atención
   +2 puntos, reacción en puntos con el radio del Área usado, Interesados dentro del Área y cuántos
   subieron, y área +80 % por 8 s; el radio vigente vuelve a su valor normal pasados los 8 s.
5. Tecla 9 (logs de energía): la energía baja ~3 u en el segundo siguiente al escaneo y no sigue
   bajando por el sensor durante el resto del escaneo.

## Review Focus

1. **Re-sondeo que no ocurre o que ocurre cada frame:** `Scan()` debe llamarse 4 veces por escaneo
   (inicio + 3 actualizaciones). Test: `LeftScan_ResamplesTheTerrainOnceAtEachOfTheThreeUpdates`.
2. **Parpadeo que se come la línea:** vuelve tras 0.1 s, se consume entero en un cuadro largo y no
   sobrevive al final del escaneo. Tests: `ContourBlink_TurnsTheLineOffForOneTenthAndBackOn`,
   `Blink_WithALongFrame_IsConsumedInsteadOfLeavingTheLineOff`, `Blink_DoesNotSurviveTheEndOfTheScan`.
3. **Efectos re-aplicados por las actualizaciones:** un escaneo con 3 actualizaciones aplica todo una
   sola vez. Test: `ThreeUpdates_DoNotReapplyTheEffects`.
4. **Reacción fuera del Área o sin redondear:** el de fuera no recibe nada y el redondeo es por
   Interesado. Tests: `Reaction_OnlyReachesInterestedInsideTheAttractionArea`,
   `Reaction_IsRoundedPerInterested`, `Reaction_UsesTheAreaRadiusBeforeTheScanExpandsIt`.
5. **Área que no vuelve:** a los 8 s el radio vigente es otra vez el radio normal. Test:
   `AttractionArea_ReturnsToTheBaseRadiusAfterEightSeconds`.
