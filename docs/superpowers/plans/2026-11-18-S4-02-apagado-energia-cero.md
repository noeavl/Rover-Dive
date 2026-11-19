# S4-02 — Manivela y recarga con energía cero (apagado total del vehículo) — Implementation Plan

**Goal:** Que llegar a cero unidades de energía apague el vehículo por completo —sensores y movimiento muertos, pantallas a oscuras y motor callado de golpe— dejando vivas únicamente las acciones manuales de la Pared 3, y que superar cero devuelva el control de inmediato con las mismas reglas de consumo de siempre. El ciclo apagar → recuperarse → continuar se repite sin límite durante la partida: no existe un estado de energía 0 sin salida.

**Architecture:**

- `VehiclePowerController` (en `Assets/Scripts/Vehicle/`, sobre `Rover_Vehicle`) es el único componente que sabe que energía 0 significa apagado. **Empuja** el estado a los sistemas que viven en su mismo GameObject (movimiento, sensores, efectos y audio) y los objetos lejanos o creados en runtime lo **consultan**. Ningún sistema existente aprende nada sobre energía: todos reciben una bandera booleana neutra. Mismo reparto que S3-02 y S4-01: la regla de negocio en un controlador dedicado y los sistemas afectados expuestos por una propiedad simple.
- `VehicleEnergyController` solo gana `IsDepleted`. **Sin evento, a propósito:** la energía la mutan tres sistemas en tres `Update` distintos sin orden de ejecución definido (consumo por marcha, consumo de los sensores en `SensorEffectsManager` y restauración de la manivela a través de la cámara), así que un evento emitido desde cualquiera de ellos llegaría un frame tarde o reentraría en mitad de su propio bucle —`ClearActiveConsumptions` mutando `activeConsumptions` mientras `Tick` lo recorre—. El controlador consulta el tanque en `LateUpdate`, con la energía del frame ya definitiva.
- El movimiento se suprime con `PropulsionEnabled`, **no** desactivando el componente como hace `VehicleTerrainGuard.EndControl()` al destruir el vehículo por caída: apagarlo detendría `FixedUpdate` y dejaría la velocidad residual congelada, y el ciclo de `OnDisable`/`OnEnable` desuscribiría y resuscribiría las palancas en cada apagado. Con la bandera en false, `ApplyMovementStep` resuelve como `Marcha.N` + `DireccionPalanca.Ninguna`, que es la rama que ya anula velocidad lineal y angular preservando la gravedad en Y.
- `CabinInteractable.WorksWithoutPower` marca las «acciones manuales» del glosario de la HU. La cámara filtra por esa bandera en lugar de conocer la manivela, de modo que la palanca de vaivén de S4-03 solo tendrá que marcarse.
- La manivela no aparece en ningún punto del apagado: vive en su propio GameObject y solo depende del arrastre que despacha la cámara, así que sigue girando sola mientras el resto está muerto.

**Tech Stack:** Unity 6 (6000.0.83f1), C#, NUnit (EditMode), instalador de escena por `[MenuItem]`.

**Spec:** HU S4-02 (Épica M-10), GDD 16.8.1 — Almacenamiento del Vehículo (Energía) y 16.8.4 — Interacción en la cabina. Rama `feature/S4-02-manivela-recarga-con-energia-cero`, base `main`.

## Global Constraints

- Con energía 0 quedan deshabilitados por completo **todos** los sensores y **todas** las maneras de moverse; solo siguen disponibles las acciones manuales de la pared trasera.
- La manivela nunca se apaga: restaura energía con total normalidad durante el apagado.
- En cuanto la energía vuelve a ser mayor que 0, sensores y movimiento se reactivan **aplicando las reglas de consumo vigentes, sin cambios**. Ni un multiplicador se toca.
- Las palancas no se mueven durante el apagado, así que tampoco se tocan `CurrentMarcha` ni `CurrentDirection`: al volver la energía el vehículo retoma exactamente lo que el jugador dejó puesto. Eso hace real el ciclo —si quedó en marcha 3, la energía recién restaurada se empieza a gastar otra vez— y el apagado puede repetirse sin límite.
- Un vehículo destruido por caer a un barranco no resucita porque vuelva la energía.
- Sin interfaz nueva ni aviso dedicado (decisión de PM). El apagado en sí es la señal.

## Decisiones de producto

| Pregunta | Decisión |
|---|---|
| Señal del apagado | Las pantallas de sensores mueren (no se resaltan, se quedan a oscuras y muestran «SIN ENERGÍA») y el motor calla de golpe. |
| Corte del motor | `CutEngine()`, sin desvanecido. El fundido de 0.35 s de `StopEngine` suena igual que mover la palanca a N, que es justo lo contrario de lo que hay que transmitir. |
| Escaneo en curso al apagarse | Se cancela de inmediato, y con él su consumo pendiente. |
| Palancas de marcha y dirección con 0 | Ni se resaltan bajo la mira ni se pueden arrastrar. |

## Review Focus

1. **Orden del apagado.** Soltar el arrastre en curso va primero: encajar la palanca en su muesca dispara `OnLeverChanged` y, con él, el audio de la marcha. Si el motor se cortara antes, ese encaje lo volvería a arrancar sobre un vehículo muerto. Cortar el motor es siempre lo último. Test: `Shutdown_SettlesTheCancelledLeverBeforeAnnouncingTheShutdown`.
2. **El arrastre en curso.** `CabinCameraLook.Update` retorna antes de `UpdateHover` mientras hay un arrastre o se está en una pantalla, así que el filtro de la retícula no basta: hace falta `CancelUnpoweredInteraction()`. Tests: `Shutdown_CancelsADragAlreadyInProgressOnTheGearLever`, `Shutdown_SnapsTheCancelledLeverIntoItsNearestNotch`.
3. **Nada de softlock.** Si el apagado sorprende al jugador dentro de una pantalla, se le devuelve a la pared con el cursor bloqueado; si no, se quedaría con el cursor liberado frente a una pantalla muerta y sin poder girarse a la manivela. Test: `Shutdown_WhileInsideAScreen_SendsThePlayerBackToTheWall`.
4. **El consumo del escaneo cancelado.** Los efectos de un escaneo se registran al empezarlo, no al terminarlo, así que `CancelScan` por sí solo dejaría su consumo cobrándose: se comería las primeras unidades que devolviera la manivela. Tests: `Shutdown_ClearsThePendingSensorConsumption`, `RestoredEnergy_IsNotEatenByTheCancelledScansConsumption`.
5. **El vehículo se para de verdad.** Traslación, giro en curso y Reversa, conservando la gravedad. Tests: `Shutdown_StopsTheVehicleInstantly`, `Shutdown_StopsATurnInProgress`, `Shutdown_StopsReversa`, `Shutdown_PreservesVerticalVelocitySoGravityKeepsActing`.
6. **Idempotencia.** Los efectos de flanco ocurren una vez por transición, nunca por frame: `SetMarcha` no es idempotente (reinicia la corrutina de pitch), así que re-afirmarlo cada frame haría tartamudear el motor. Test: `Evaluate_IsIdempotentWhileTheStateDoesNotChange`.
7. **El ciclo sin límite y sin fugas.** Tests: `ThePowerCycleRepeatsWithoutLimit`, `RepeatedCycles_DoNotLeakActiveConsumptions`, `Shutdown_KeepsAppliedScanIdsSoTheSameScanIsNeverReapplied`.
8. **Las reglas de consumo intactas.** Test: `CrossingAboveZero_DoesNotChangeTheConsumptionRules`.

## Contexto de partida y decisiones

- **Antes de esta historia no pasaba nada al llegar a 0.** El tanque clampeaba en 0, escribía un `LogWarning` si los logs estaban activos y poco más: los sensores seguían escaneando gratis (`ConsumeExternal` devuelve 0 con el tanque vacío), el vehículo seguía moviéndose y el motor seguía sonando.
- **Por qué el respaldo `|| crankDrag` en `WorksWithoutPower`.** `Crank.prefab` viene de S4-01 con `crankDrag: 1` serializado y sin el campo nuevo. El respaldo deja la manivela cubierta sin regenerar el prefab, que es justo la clase de churn que ya obligó a reinstalar la manivela a mano tras un merge (`87dd52e`).
- **Por qué un instalador de editor y no editar el YAML de la escena.** Todo lo que vive en `Rover_Vehicle` llegó por un `[MenuItem]` (`Pared3Layout`, `CrankBuilder`, `EnergyTankBuilder`, `DirectionLeverBuilder`). Un instalador es re-ejecutable y repara un merge en un comando; además el GUID del script no existe hasta que Unity importa el archivo. `VehiclePowerInstaller` se engancha en `Pared3Layout.BuildAndInstallAll` para que reinstalar la pared trasera no pueda dejar el componente fuera.
- **Un paso de física de inercia.** La energía llega a 0 durante `Update`, cuando el `FixedUpdate` de ese frame ya corrió; el siguiente paso ya anula la velocidad. A 50 Hz son ≤20 ms. Queda documentado en `PropulsionEnabled` para que nadie lo «arregle» desactivando el componente.
- **Sin histéresis en el umbral.** La única vía de restauración acredita 74 unidades de golpe por vuelta completa, muy por encima de lo que cualquier sistema gasta en un frame, así que el estado no puede oscilar. Si algún día aparece una fuente que devuelva cantidades minúsculas, `ResolveShutdown` es el sitio a mirar.

## File Structure

```
Assets/Scripts/Vehicle/VehiclePowerController.cs        (nuevo)
Assets/Scripts/Vehicle/VehicleEnergyController.cs       (IsDepleted)
Assets/Scripts/Vehicle/VehicleMovementController.cs     (PropulsionEnabled)
Assets/Scripts/Sensors/VehicleSensorController.cs       (SensorsEnabled, CancelAllScans)
Assets/Scripts/Sensors/SensorEffectsManager.cs          (ClearActiveConsumptions)
Assets/Scripts/Sensors/SensorScreen.cs                  (IsPowered y estado apagado)
Assets/Scripts/Sensors/FrontSensorScreenView.cs         (pantalla a oscuras)
Assets/Scripts/Sensors/LeftSensorScreenView.cs          (pantalla a oscuras)
Assets/Scripts/Sensors/RearSensorScreenView.cs          (pantalla a oscuras)
Assets/Scripts/Camera/CabinCameraLook.cs                (ManualActionsOnly, BeginDrag, CancelUnpoweredInteraction)
Assets/Scripts/Interaction/CabinInteractable.cs         (WorksWithoutPower)
Assets/Scripts/Audio/CabinAudioController.cs            (CutEngine)
Assets/Scripts/Editor/VehiclePowerInstaller.cs          (nuevo)
Assets/Scripts/Editor/Pared3Layout.cs                   (reinstala el componente con la pared)
Assets/Scenes/SampleScene.unity                         (VehiclePowerController en Rover_Vehicle)
Assets/Tests/Editor/VehiclePowerControllerTests.cs      (nuevo)
Assets/Tests/Editor/SampleSceneHierarchyTests.cs        (el componente sigue cableado)
```

## Tareas

### Task 1: El tanque informa de que está vacío
- [x] `IsDepleted` en `VehicleEnergyController`, sin tocar `ConsumeStep`, `ConsumeExternal` ni `RestoreEnergy`.

### Task 2: Puertas de apagado en los sistemas afectados
- [x] `PropulsionEnabled` en `VehicleMovementController`, sustituyendo marcha y dirección en `ApplyMovementStep` (nunca un `return` temprano: la rama sin acción es la que anula la velocidad residual).
- [x] `SensorsEnabled` y `CancelAllScans()` en `VehicleSensorController`.
- [x] `ClearActiveConsumptions()` en `SensorEffectsManager`, marcando los registros como no consumiendo y conservando la unicidad por escaneo y los totales.
- [x] `WorksWithoutPower` en `CabinInteractable`; `ConfigureCrankDrag` lo activa.

### Task 3: La cabina con el vehículo apagado
- [x] `ManualActionsOnly` en `CabinCameraLook`, con la sobrecarga de `ResolvePointerTarget` que filtra por acción manual.
- [x] `BeginDrag` como punto de entrada del arrastre, con la misma comprobación.
- [x] `CancelUnpoweredInteraction()`: suelta el arrastre encajando la palanca, limpia el resaltado colgado y saca al jugador de la pantalla.

### Task 4: El controlador de apagado
- [x] `VehiclePowerController` con `ResolveShutdown`, `IsShutdown`, `ShutdownChanged`, `Evaluate()`, `ApplyState(bool)` y `LateUpdate`.
- [x] `Start()` fija el estado inicial sin efectos de flanco.
- [x] Guarda de `VehicleTerrainGuard.IsDestroyed` en el encendido.

### Task 5: La señal del apagado
- [x] `SensorScreen.IsPowered`: sin resaltado, sin foco, sin minijuego y estado «SIN ENERGÍA».
- [x] Las tres vistas de pantalla se quedan a oscuras.
- [x] `CabinAudioController.CutEngine()`: el motor calla de golpe.

### Task 6: Escena y pruebas
- [x] `VehiclePowerInstaller` y su enganche en `Pared3Layout`; componente instalado en `SampleScene`.
- [x] 62 pruebas EditMode nuevas, un bloque por escenario de aceptación.
- [x] Suite completa: **566 pruebas, 564 en verde**. Los 2 fallos son los preexistentes de `SampleSceneHierarchyTests` (escenarios de movimiento 1 y 6, deriva lateral de 0.0009 y velocidad de retroceso en el límite exacto de -2.5), idénticos a la línea base de `main`.

## Verificación en Play Mode

1. Play en `SampleScene`. Activar los logs de energía (tecla `9`).
2. Poner marcha 3 y dirección Frente y dejar que la energía baje hasta 0 (4.2 u/s; se puede acelerar escaneando).
3. Al llegar a 0: el vehículo se detiene en seco, el motor calla de golpe y las pantallas de los sensores se quedan a oscuras con «SIN ENERGÍA».
4. Apuntar la palanca de marchas y la de dirección: no se resaltan y el clic no las mueve. Apuntar una pantalla: no se resalta y el clic no acerca la vista.
5. Girarse a la Pared 3 (180°): la manivela **sí** se resalta y **sí** gira. Una vuelta antihoraria completa sube 74 unidades y suena el zumbido eléctrico.
6. En cuanto la energía pasa de 0: las pantallas vuelven, el motor arranca con la marcha que quedó puesta y el vehículo se mueve otra vez. Como sigue en marcha 3, la energía se vuelve a gastar.
7. Repetir el ciclo varias veces seguidas: funciona siempre, sin reiniciar el nivel y sin quedarse bloqueado.
8. Caso límite: entrar a una pantalla de sensor y dejar que la energía llegue a 0 estando dentro — la vista sale sola a la pared, con la mira centrada y el cursor bloqueado de nuevo.

Si el componente faltara en la escena tras un merge, `Tools/Rover-Dive/Install Vehicle Power Controller in SampleScene` lo repone.

## Fuera de alcance

El gesto de giro, el crédito de 74 unidades y el sonido eléctrico (S4-01, ya hecho); el oxígeno y su reinicio manual con la palanca de vaivén (S4-03) — esta historia solo deja preparado `WorksWithoutPower` para que esa palanca lo marque; cuánto consume cada sistema (las reglas de consumo no se modifican); el modelado definitivo de la Pared 3 (S4-04); el flujo de niveles y las condiciones de victoria o derrota (S4-08).

## Interacción conocida con el terreno (S4-08)

Con la propulsión suprimida el vehículo no puede caer por un barranco, pero sí puede estar ya cayendo cuando la energía llega a 0: la gravedad se conserva a propósito. `VehicleTerrainGuard` lo destruye entonces y la manivela deja de servir de nada, porque el vehículo destruido no revive. No es un softlock introducido aquí sino el contrato que ya tiene el guardia de terreno: el reinicio del intento es de S4-08.
