# S4-03 — Oxígeno: drenaje exponencial y reinicio con la palanca de vaivén — Implementation Plan

**Goal:** Que el oxígeno sea la cuenta regresiva sin retorno de la partida: baja a un ritmo que se acelera solo, avisa con una alarma cuando la situación se descontrola, se percibe crítico por debajo del 20 % y mata al jugador al llegar a cero. La única defensa es la palanca de vaivén de la pared trasera, que reinicia el ritmo y el conteo **sin devolver ni una unidad** de lo consumido. A diferencia de la energía, aquí no hay recuperación: cada minuto es la decisión de seguir mirando sensores o voltear a la pared.

**Architecture:**

- `VehicleOxygenController` (en `Assets/Scripts/Vehicle/`, sobre `Rover_Vehicle`, junto al tanque de energía) concentra toda la regla: tanque, ritmo, temporizador del incremento, conteo consecutivo, alarma, estado crítico y muerte. Toda la lógica vive en `Tick(float)`, puro respecto al tiempo, de modo que las pruebas lo avanzan con el delta que quieran sin Play Mode.
- **No se apaga con el vehículo, a propósito.** El GDD suspende sensores y movimiento cuando la energía llega a 0, no los procesos vitales. El controlador corre su propio `Update` y **nunca** consulta a `VehiclePowerController`: si alguien lo acoplara al apagado, el jugador sobreviviría indefinidamente quedándose sin energía. Queda documentado en el propio componente.
- **Sin espejo de `RestoreEnergy`.** No existe ningún método que devuelva oxígeno. La ausencia es la regla: `ResetDrain()` toca el ritmo y el conteo, nunca la cantidad.
- `SeesawLeverController` (en `Assets/Scripts/Interaction/`, sobre la empuñadura del prefab) solo sabe de recorrido. Mismo reparto que la manivela de S4-01: la geometría del arrastre en `CabinInteractable` (riel de un eje, el camino ya probado de las palancas de marcha y dirección), el clic y la suspensión de la cámara en `CabinCameraLook`, y aquí el gesto y el sonido.
- `CabinInteractable` gana `DragBegan` / `DragEnded`, que dispara la cámara. Hacen falta porque el efecto de esta palanca depende de si el recorrido se completó **antes** de soltar; `HandCrankController` se las arregla declarando el giro frame a frame, pero eso solo le sirve para encender y apagar un sonido.
- Parámetros calibrables sin recompilar en `VehicleStorageConfig` + `VehiculoAlmacenamiento.json`, que ya existían para la energía (S4-01) y cuyo propio docstring anunciaba estos campos. El GDD 16.1 agrupa ambos tanques en «Vehiculo_Almacenamiento.cfg» y aquí se respeta.
- El sorteo del intervalo entra por `RandomRange`, un `Func<float, float, float>` inyectable que en el juego es `UnityEngine.Random.Range`: sin él las pruebas del ritmo no serían deterministas.
- El dial de oxígeno de S4-04 ya existía con `SetLevel` esperando: el controlador apaga su valor provisional de prueba y le empuja el nivel real.

**Tech Stack:** Unity 6 (6000.0.83f1), C#, NUnit (EditMode), generador de prefab e instaladores de escena por `[MenuItem]`.

**Spec:** HU S4-03 (Épica M-10), GDD 16.8.1 — Almacenamiento del Vehículo (Tanque de Oxígeno, Reinicio del incremento) y 16.8.4 — Interacción en la cabina; mesa de sonido del diseño (Falta de Oxígeno — Estado Crítico). Rama `feature/S4-03-oxigeno-drenaje-reinicio`, base `main`.

## Global Constraints

- El oxígeno arranca en 1500 unidades y **nunca** se recupera la cantidad consumida.
- La bajada inicial es de 0.5 u/s; cada incremento multiplica por 1.3 el ritmo **actual**, no el inicial.
- Los incrementos ocurren en intervalos aleatorios de 10 a 15 segundos, contados de forma consecutiva desde el último reinicio.
- A la 9.ª subida consecutiva suena una alarma de 5 segundos; después el incremento continúa con normalidad.
- El vaivén exige el recorrido completo terminando hacia abajo: solo eso reinicia ritmo y conteo.
- Al llegar a 0 el jugador muere. Por debajo del 20 % (300 unidades) hay estado crítico perceptible.
- La palanca es acción manual: funciona con energía en cero, y el oxígeno sigue bajando durante el apagado.
- **Ninguna regla de energía, sensores o movimiento cambia por esta HU.** Ni un multiplicador se toca.

## Decisiones de producto

| Pregunta | Decisión |
|---|---|
| Gesto del vaivén | En un solo arrastre continuo: tope de **arriba** y después tope de **abajo**. Soltar a mitad no reinicia nada y pierde el progreso del gesto. |
| Posición de reposo de la palanca | Se queda donde el jugador la deja, como la de marchas, y **arranca abajo**: así el primer reinicio también exige subir y bajar, igual que todos los siguientes. Sin muelle de retorno, que convertiría el gesto en un simple tirón. |
| Muerte por oxígeno 0 | Mismo patrón que `VehicleTerrainGuard.DestroyByFall`: se corta el control, suena un «Death Effect» provisional, se desvanece el audio del nivel y se emite `Died` para que S4-08 se enganche. |
| Alarma | Una sola vez por ciclo, exactamente a la 9.ª subida consecutiva. Vuelve a ser posible tras un reinicio con la palanca. |
| Audio de la alarma y la respiración | Provisional sintetizado, como el del terreno (S4-05). La mezcla definitiva es de audio. |

## Review Focus

1. **El oxígeno no se apaga con el vehículo.** Es la trampa de diseño más fácil de caer: `VehiclePowerController` apaga todo lo demás. Test: `WithTheVehicleShutDown_TheOxygenKeepsDraining`.
2. **El reinicio no devuelve oxígeno.** Es la diferencia entera entre este tanque y el de energía. Tests: `ResetDrain_RestoresTheRateAndTheCountButNotTheOxygen`, `AFullStrokeUpThenDown_ResetsTheRateAndTheCount`.
3. **El incremento es compuesto.** Multiplica el ritmo actual, no el inicial: nueve subidas son `0.5 · 1.3⁹`, no `0.5 · 3.7`. Test: `NineIncrements_CompoundOverTheCurrentRate`.
4. **La alarma no se repite.** `alarmFired` se limpia solo en `ResetDrain`. Tests: `AfterTheAlarm_TheRateKeepsGrowingWithoutSoundingAgain`, `AfterAReset_TheAlarmCanSoundAgainOnTheNinthIncrement`.
5. **El vaivén exige las dos puntas.** Quedarse corto arriba o corto abajo no vale, y soltar a mitad borra el progreso. Tests: `StoppingJustShortOfTheTop_DoesNotCountAsReachingIt`, `StoppingJustShortOfTheBottom_DoesNotCompleteTheStroke`, `ReleasingHalfway_LeavesTheRateAndTheCountUntouched`, `AfterAFullStroke_GoingDownAgainWithoutGoingUpDoesNothing`.
6. **El soltar llega de verdad al controlador.** Sin los eventos nuevos de `CabinInteractable`, «soltó a mitad» y «dejó de mover el ratón» son indistinguibles. Tests: `TheCameraReleasingTheLever_AlsoCancelsTheStrokeInProgress`, `TheGrabEventStartsTheStrokeAndTheReleaseEventEndsIt`.
7. **El apagado no le quita la palanca al jugador.** `CancelUnpoweredInteraction` solo suelta los mandos que necesitan energía. Test: `ShuttingDownDoesNotCancelADragOnTheLever`.
8. **Un frame largo no regala incrementos.** El bucle de `Tick` aplica todos los que tocaban y arrastra el sobrante. Test: `ALongFrame_DoesNotGiveAwayIncrements`.
9. **El umbral crítico es estricto.** En 300 unidades exactas todavía no es crítico: hay que *bajar* del 20 %. Test: `BelowTwentyPercent_TheCriticalStateBegins`.
10. **Muere una sola vez y nunca baja de 0.** Tests: `WhenOxygenReachesZero_ThePlayerDiesOnceAndTheTankStops`, `TheTankStopsDrainingOnceDepleted_SoItNeverGoesNegative`, `OnceDead_TheLeverNoLongerDoesAnything`.

## Contexto de partida y decisiones

- **S4-02 dejó el hueco hecho.** `CabinInteractable.WorksWithoutPower` y el filtro `ManualActionsOnly` de la cámara se escribieron nombrando explícitamente esta palanca. La palanca solo tiene que marcarse; no se tocó ni la cámara ni el controlador de apagado para el Escenario 6.
- **S4-04 dejó el dial hecho.** `OxygenGaugeDial` existía con un valor de prueba senoidal y un `SetLevel` esperando a S4-03. Aquí se apaga `UseProvisionalTestLevel` y se le empuja el nivel real; si el dial no estuviera, el valor sigue expuesto en `Fill` y la búsqueda se reintenta cada segundo.
- **Por qué el porcentaje y no el multiplicador en el JSON.** El GDD habla de «crecimiento del 30 %» y es el número que el equipo va a querer tocar al calibrar la presión. `OxygenIncrementFactor` lo traduce a 1.3 en un solo sitio.
- **Por qué la palanca arranca abajo.** Si reposara arriba, el primer uso sería un simple tirón hacia abajo y los siguientes un vaivén completo: dos gestos distintos para la misma acción. Arrancando abajo el gesto es siempre el mismo.
- **Por qué dos fuentes de audio creadas en runtime.** La alarma dura segundos y debe poder cortarse (un one-shot del `sfxSource` compartido seguiría sonando sobre la muerte), y la respiración es un bucle. Añadir `AudioSource` serializadas al `AudioManager` obligaría a editar el YAML de la escena, que es justo lo que el proyecto evita; `EnsureLifeSupportSources()` las crea y es idempotente.
- **Por qué un generador de prefab y dos instaladores.** Todo lo que vive en `Rover_Vehicle` llegó por un `[MenuItem]` re-ejecutable, nunca editando la escena a mano: un merge ya dejó la manivela fuera una vez (`87dd52e`). `SeesawLeverBuilder` y `VehicleOxygenInstaller` se enganchan en `Pared3Layout.BuildAndInstallAll`.
- **Dónde va la palanca.** Sobre el tanque de oxígeno (x = +1.2, el recurso que reinicia) y al otro lado de la pantalla del sensor trasero, que está centrada en x = 0: así nada la ocluye desde el asiento. Sale de la pared sobre un soporte de 1 m, igual que la manivela, para quedar a 2.76 m del asiento, dentro de los 3 m que alcanza la retícula.

## File Structure

```
Assets/Scripts/Vehicle/VehicleOxygenController.cs        (nuevo)
Assets/Scripts/Interaction/SeesawLeverController.cs      (nuevo)
Assets/Scripts/Audio/OxygenAudioPlaceholders.cs          (nuevo)
Assets/Scripts/Editor/SeesawLeverBuilder.cs              (nuevo)
Assets/Scripts/Editor/VehicleOxygenInstaller.cs          (nuevo)
Assets/Scripts/Vehicle/VehicleStorageConfig.cs           (campos de oxígeno + defaults del GDD)
Assets/Scripts/Interaction/CabinInteractable.cs          (DragBegan/DragEnded, Min/MaxOffset, NormalizedOffset)
Assets/Scripts/Camera/CabinCameraLook.cs                 (dispara los eventos al agarrar y al soltar)
Assets/Scripts/Audio/CabinAudioController.cs             (PlayAlarm, StopAlarm, SetCriticalBreathing, PlayDeath)
Assets/Scripts/Editor/Pared3Layout.cs                    (hueco y alta de la palanca en la pared 3)
Assets/StreamingAssets/Config/Vehicle/VehiculoAlmacenamiento.json  (valores calibrables)
Assets/Prefabs/SeesawLever.prefab                        (nuevo, provisional)
Assets/Scenes/SampleScene.unity                          (controlador + palanca, vía instaladores)
Assets/Tests/Editor/VehicleOxygenControllerTests.cs      (nuevo)
Assets/Tests/Editor/SeesawLeverTests.cs                  (nuevo)
Assets/Tests/Editor/SampleSceneHierarchyTests.cs         (la escena sigue cableada)
```

## Tareas

### Task 1: Parámetros calibrables sin recompilar
- [x] Campos de oxígeno en `VehicleStorageConfig` con sus constantes `Default*`: capacidad (1500), ritmo (0.5 u/s), porcentaje (30), rango del intervalo (10–15 s), conteo de alarma (9), duración de la alarma (5 s) y umbral crítico (20 %).
- [x] `OxygenIncrementFactor` y `OxygenCriticalUnits` traducen porcentaje a multiplicador y a unidades en un solo sitio.
- [x] `VehiculoAlmacenamiento.json` ampliado; el loader ya tolera archivo ausente o corrupto.

### Task 2: El tanque de oxígeno
- [x] `VehicleOxygenController` con `Tick`, `ResetDrain`, `Initialize`, `SyncDial` y los eventos `Died`, `RateIncreased`, `AlarmTriggered`, `CriticalChanged`, `DrainReset`.
- [x] `RandomRange` inyectable para el sorteo del intervalo.
- [x] Muerte con el corte de control de `VehicleTerrainGuard`; si el vehículo ya estaba destruido por caída no se repite el feedback.
- [x] Telemetría en consola alternable con la tecla 8, como la de energía con la 9.

### Task 3: Audio del soporte vital
- [x] `OxygenAudioPlaceholders`: alarma pulsada de dos tonos (duración configurable), respiración en bucle que cierra sin chasquido y golpe de muerte.
- [x] `CabinAudioController.PlayAlarm/StopAlarm/SetCriticalBreathing/PlayDeath`, con campos para los clips definitivos y fuentes creadas en `Awake` sin tocar la escena.

### Task 4: Agarre y recorrido de la palanca
- [x] `DragBegan` / `DragEnded` en `CabinInteractable`, disparados por `CabinCameraLook` en los tres puntos donde ya gestiona la posesión del mando.
- [x] `MinOffset`, `MaxOffset` y `NormalizedOffset` para leer el recorrido sin duplicar los límites.
- [x] `SeesawLeverController` con `BeginStroke` / `SampleStroke` / `EndStroke`.

### Task 5: Prefab provisional y pared trasera
- [x] `SeesawLeverBuilder`: placa con ranura vertical, marcas en los topes, chevrones hacia abajo y empuñadura amarilla, todo con mallas del kit. Riel vertical que arranca abajo y `SetWorksWithoutPower(true)`.
- [x] `VehicleOxygenInstaller` idempotente con su `[MenuItem]`.
- [x] Ambos enganchados en `Pared3Layout.BuildAndInstallAll`; prefab e instalación aplicados a `SampleScene`.

### Task 6: Pruebas
- [x] 39 pruebas EditMode nuevas, un bloque por escenario de aceptación.
- [x] Suite completa: **625 pruebas, 618 en verde**. Los 7 fallos son los preexistentes de `main` —verificados corriendo la suite completa sobre `origin/main` antes de empezar—: 4 de `LeftSensorMinigameTests`, 1 de `RearSensorScreenViewTests` y los 2 de movimiento de `SampleSceneHierarchyTests` (deriva lateral de 0.0009 y velocidad de retroceso en el límite exacto de -2.5).

## Verificación en Play Mode

1. Play en `SampleScene`. Activar los logs de oxígeno (tecla `8`).
2. La aguja del dial de oxígeno ya **no** oscila sola: baja despacio y sin volver.
3. Esperar: el ritmo sube a saltos cada 10–15 segundos. A la novena subida suena la alarma durante 5 segundos.
4. Girarse a la Pared 3 (180°) y apuntar la palanca: se resalta. Clic y arrastrar **arriba y luego abajo**: el ritmo vuelve a 0.5 u/s y el conteo a cero, pero la aguja no sube — lo gastado no vuelve.
5. Agarrar la palanca, subirla a la mitad y soltar: no pasa nada.
6. Dejar que el oxígeno baje de 300 unidades: se oye la respiración de apoyo.
7. Dejarlo llegar a 0: el vehículo deja de responder, suena la muerte y el audio del nivel se desvanece.
8. Poner marcha 3 y agotar la **energía**: con el vehículo apagado, la palanca de vaivén sigue resaltándose y reiniciando el oxígeno, y el oxígeno sigue bajando durante el apagado.
9. Editar `Assets/StreamingAssets/Config/Vehicle/VehiculoAlmacenamiento.json` (por ejemplo ritmo 5 u/s e intervalo 2–3 s) y volver a dar Play: los valores nuevos se aplican sin recompilar.

Si tras un merge faltara algo en la escena, `Tools/Rover-Dive/Install Rear Wall (Pared 3) in SampleScene` lo repone todo; hay menús sueltos para la palanca y para el controlador de oxígeno.

## Fuera de alcance

La manivela de energía y el apagado con energía cero (S4-01, S4-02, ya en `main`); el modelado definitivo de la palanca y de la pared trasera (S4-04) — aquí se trabaja sobre representación provisional; a dónde va el jugador tras morir (S4-08) — aquí solo el evento `Died`, igual que `VehicleTerrainGuard.Destroyed`; la mezcla y el ajuste final de la alarma y la respiración; cualquier regla de energía, sensores o movimiento.

## Nota de mantenimiento

Cada corrida de Unity en batch (generar prefabs o pasar las pruebas) re-serializa varios materiales y `DirectionLeverConsole.prefab` quitándoles la keyword `_EMISSION`. Es churn preexistente y ajeno a esta historia —ya obligó a commits de «enable emission keyword on lever materials»—, así que se dejó **fuera** de este commit deliberadamente.
