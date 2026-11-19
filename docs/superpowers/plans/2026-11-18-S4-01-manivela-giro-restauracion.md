# S4-01 — Manivela: giro antihorario y restauración de energía — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** El jugador se da la vuelta hacia la Pared 3, sujeta la manivela giratoria con el mouse y recorre su trayecto en sentido antihorario; cada vuelta completa del eje restaura 74 unidades de energía, con sonido eléctrico mientras dura la restauración que cesa en cuanto el tanque se llena. Es la única vía de recuperar energía definida en el diseño, y la tensión está en tener que soltar los sensores para usarla.

**Architecture:**

- `CabinInteractable` gana un tercer modo de arrastre junto a `planarDrag` y `pivotDrag`: **`crankDrag`**. El arrastre no desplaza el objeto, hace girar el pivote `Wheel` sobre su eje Z local. La geometría vive en la función estática pura `CalculateCrankDegrees`, al lado de `CalculateDragPixels3D`, y el resultado se publica en `event Action<float> OnCrankRotated` (grados con signo; positivo = antihorario).
- `HandCrankController` (en `Assets/Scripts/Interaction/`) es la regla de negocio: acumula los grados netos, acredita `energyPerTurn` por cada 360°, delega el tope en el tanque y arranca/para el sonido. Mismo reparto que la palanca de dirección — geometría en el interactuable, regla en el controlador, clic y suspensión de cámara en `CabinCameraLook`.
- `VehicleEnergyController` gana `MaxEnergy`, `IsFull` y `RestoreEnergy(float)`, espejo exacto de `ConsumeExternal` (S3-02). `MaxEnergy` reutiliza `settings.InitialEnergy`, que es la capacidad que ya usan el dial del tanque y la telemetría: no se introduce una segunda fuente de verdad del 1000.
- `VehicleStorageConfig` + `VehicleStorageConfigLoader` + `Assets/StreamingAssets/Config/Vehicle/VehiculoAlmacenamiento.json` calcan el patrón de `SensorConfig`/`SensorConfigLoader` (S3-01): el valor se edita en el JSON externo sin recompilar y hay respaldo limpio a los valores del GDD. El GDD 16.1 agrupa energía y oxígeno en `Vehiculo_Almacenamiento.cfg`, así que S4-03 extenderá este mismo archivo.
- `CrankBuilder` deja de configurar la manivela como riel inerte y la arma como control giratorio con su `HandCrankController` y una `AudioSource` propia en loop.

**Tech Stack:** Unity 6 (6000.0.83f1), C#, Input System, NUnit (EditMode), prefab procedural generado desde el editor.

**Spec:** HU S4-01 (Épica M-10), GDD 16.8.1 — Almacenamiento del Vehículo (Energía) y 16.8.4 — Interacción en la cabina. Rama `feature/S4-01-manivela-giro-restauracion`, base `main`.

## Global Constraints

- La restauración solo cuenta **trayectos completos en sentido antihorario**: 74 unidades por vuelta completa del eje de la manivela.
- «Trayecto completo» es una vuelta de la **manivela sobre su propio eje** (360° del pivote), no el recorrido circular del cursor. Durante el arrastre, el 100% del movimiento del ratón se transfiere al giro del mecanismo (GDD 16.8.4).
- El progreso de una vuelta incompleta **se acumula** hacia la siguiente: soltar el botón no pierde nada y tampoco acredita nada.
- El sentido horario **no restaura ni penaliza**; descuenta progreso pendiente pero nunca por debajo de 0.
- La energía nunca supera su máximo de 1000 unidades. Con el tanque lleno la manivela no tiene ningún efecto: ni energía, ni sonido, ni nada más.
- El sonido eléctrico suena mientras se gira para restaurar y **cesa en cuanto el tanque se llena**, aunque el jugador siga girando.
- **Libertad de velocidad:** no hay velocidad mínima ni máxima del ratón; solo se exige cumplir el trayecto.
- Las unidades por vuelta son un parámetro **ajustable sin recompilar**, igual que los parámetros de los sensores.
- La manivela **solo suma energía**: no cambia tasas de consumo, marchas ni efectos de los sensores.
- Mientras dura el arrastre la vista queda suspendida y al soltar vuelve al control normal. Eso ya lo garantiza el `return` de `CabinCameraLook.Update` durante el drag; esta historia no toca la cámara.
- No se modela nada nuevo: la manivela es la de S4-04 y solo se le añaden componentes. El collider sigue siendo `isTrigger` para no alterar la masa ni el centro de masa del Rigidbody del vehículo.

## Review Focus

1. **Sentido de giro** — `CabinInteractable.CounterClockwiseSign` es el único punto donde vive la convención. Tests: `CalculateCrankDegrees_MouseLeftAtTheTop_IsCounterClockwise`, `CalculateCrankDegrees_MouseRightAtTheTop_IsClockwise`.
2. **Crédito por vuelta completa y solo por vuelta completa** — Tests: `CounterClockwiseFullTurn_Restores74Units`, `PartialTurn_RestoresNothing`, `PartialTurn_KeepsProgressForTheNextDrag`.
3. **El horario no restaura ni penaliza** — Tests: `ClockwiseTurn_DoesNotRestoreEnergy`, `ClockwiseTurn_NeverPushesProgressBelowZero`.
4. **Tope en el máximo** — Tests: `TurningWithAFullTank_DoesNothing`, `RestorationStopsExactlyAtMaxEnergy`, `RestoreEnergy_ClampsAtMaxEnergy`.
5. **Sonido ligado a la restauración, no al giro** — Tests: `ElectricSound_PlaysWhileTurningWithRoomInTheTank`, `ElectricSound_StopsWhenTheTankFillsUpEvenIfThePlayerKeepsTurning`.
6. **Libertad de velocidad** — Tests: `TheTurnCountsTheSameWhateverTheGranularityOfTheMovement`, `CalculateCrankDegrees_HasNoMinimumSpeed`, `CalculateCrankDegrees_HasNoMaximumSpeed`.
7. **Parametría externa sin recompilar** — Tests: `EnergyPerTurn_ComesFromTheExternalConfigFile`, `StorageConfig_FallsBackToTheGddValueWhenTheFileIsMissing`, `StorageConfig_FallsBackToTheGddValueWhenTheFileIsCorrupt`, `ShippedConfigFileHoldsTheGddValue`.
8. **No se tocan las reglas de consumo** — Test: `TheCrankDoesNotAlterGearConsumption`.

## Contexto de partida y decisiones

- **La pieza ya existía.** S4-04 dejó `Assets/Prefabs/Crank.prefab` con el pivote `Wheel` explícitamente reservado para esta historia, y el interactuable configurado como `ConfigureDrag(Vector3.up, 0f, 0f)`: resaltaba al apuntar pero no hacía nada. Aquí solo se le añade comportamiento.
- **Por qué el signo sale positivo.** El grupo `Face` del prefab está rotado 180° en Y, de modo que `wheel.right` es la derecha del jugador, `wheel.up` su arriba y `wheel.forward` la dirección en la que mira. Esa base coincide con la de una cámara estándar de Unity, luego un giro Z positivo se ve antihorario en pantalla.
- **Cómo se mide el giro.** Se proyecta la intención del ratón al plano de la rueda y se mide el ángulo que barre el asidero alrededor del centro. Mover en círculos gira; empujar en línea recta se queda sin efecto al volverse radial — que es justamente el gesto que pide el GDD («movimientos circulares con el ratón como si estuviese girando una manivela»).
- **Por qué `AudioSource` propia y no `CabinAudioController.PlaySFX`.** El zumbido es un loop sostenido de un dispositivo concreto que arranca y para con el estado del tanque; `sfxSource` está configurado como no-loop y sirve para one-shots. El resto de ajustes se mantiene en línea con el proyecto (`spatialBlend = 0`, `playOnAwake = false`).
- **Sonido provisional.** `Assets/Audio/SFX/crank_electric_loop.wav` es un zumbido sintetizado (fundamental de 50 Hz con armónicos, 1 s exacto = 50 ciclos, por lo que empalma sin clic). Es deliberadamente provisional: la mezcla y el sonido definitivo quedan fuera de alcance.

## File Structure

```
Assets/Scripts/Vehicle/VehicleStorageConfig.cs          (nuevo)
Assets/Scripts/Vehicle/VehicleStorageConfigLoader.cs    (nuevo)
Assets/Scripts/Vehicle/VehicleEnergyController.cs       (MaxEnergy, IsFull, RestoreEnergy)
Assets/Scripts/Interaction/HandCrankController.cs       (nuevo)
Assets/Scripts/Interaction/CabinInteractable.cs         (modo crankDrag)
Assets/Scripts/Editor/CrankBuilder.cs                   (giro + controlador + audio)
Assets/StreamingAssets/Config/Vehicle/VehiculoAlmacenamiento.json (nuevo)
Assets/Audio/SFX/crank_electric_loop.wav                (nuevo, provisional)
Assets/Prefabs/Crank.prefab                             (regenerado)
Assets/Scenes/SampleScene.unity                         (instancia reinstalada)
Assets/Tests/Editor/HandCrankTests.cs                   (nuevo)
Assets/Tests/Editor/VehicleEnergyControllerTests.cs     (suite de RestoreEnergy)
```

## Tareas

### Task 1: Restauración en el tanque de energía
- [ ] **Step 1:** `MaxEnergy`, `IsFull` y `RestoreEnergy(float)` en `VehicleEnergyController`, espejo de `ConsumeExternal`.
- [ ] **Step 2:** Suite de pruebas en `VehicleEnergyControllerTests` (tope, tanque lleno, cantidades no positivas, tanque vacío).

### Task 2: Parametría externa del almacenamiento
- [ ] **Step 1:** `VehicleStorageConfig` con `energyPerTurn = 74` y `CreateDefault()`.
- [ ] **Step 2:** `VehicleStorageConfigLoader` con `basePath` opcional y respaldo ante archivo ausente, vacío o corrupto.
- [ ] **Step 3:** `VehiculoAlmacenamiento.json` en `StreamingAssets/Config/Vehicle/`.

### Task 3: Modo de giro en el interactuable
- [ ] **Step 1:** Campos `crankDrag`, `crankPivot`, `crankRadius` y `ConfigureCrankDrag(wheel, radius)`.
- [ ] **Step 2:** `CalculateCrankDegrees` estática y `DragCrank`, con el asidero siguiendo al ratón.
- [ ] **Step 3:** `event Action<float> OnCrankRotated`.

### Task 4: Regla de restauración
- [ ] **Step 1:** `HandCrankController` con `RegisterRotation`, `PendingDegrees`, `CompletedTurns`, `TotalRestored`.
- [ ] **Step 2:** `ShouldPlaySound` y arranque/parada del loop.

### Task 5: Prefab y escena
- [ ] **Step 1:** Sonido provisional en `Assets/Audio/SFX/`.
- [ ] **Step 2:** `CrankBuilder`: `ConfigureCrankDrag`, `HandCrankController` y `CrankSource`.
- [ ] **Step 3:** Regenerar el prefab e instalar la Pared 3 (`Tools/Rover-Dive/Install Rear Wall (Pared 3) in SampleScene`).

### Task 6: Pruebas y entrega
- [ ] **Step 1:** `HandCrankTests.cs`, un bloque por escenario de aceptación.
- [ ] **Step 2:** Correr EditMode y comparar con la línea base (2 fallos preexistentes en `SampleSceneHierarchyTests`, escenarios 1 y 6 de movimiento).
- [ ] **Step 3:** Revisar `git status` y restaurar los assets que los builders tocan como efecto colateral.
- [ ] **Step 4: Commit**
  ```
  git commit -m "feat(interaction): giro antihorario de la manivela y restauración de energía (S4-01)"
  ```

## Verificación en Play Mode

1. Girar la vista a la pared trasera (180°) y apuntar la rueda con la mira: debe resaltarse. La cara de la rueda queda a ~2.7 m del asiento, dentro de los 3 m de alcance de la retícula.
2. Clic sostenido y mover el ratón en círculos antihorarios: la rueda gira siguiendo la mano y la cámara queda congelada aunque el ratón llegue al borde de la pantalla; al soltar, la vista responde de inmediato.
3. Con los logs de energía activados (tecla `9`), cada vuelta completa sube 74 unidades, también visible en la aguja del tanque de la pared trasera.
4. Soltar a mitad de vuelta no acredita nada; retomar y cerrar el trayecto sí.
5. Girar en horario no cambia la energía en ningún sentido.
6. Al girar se oye el zumbido eléctrico; al llegar a 1000 el sonido para aunque se siga girando.
7. Hacer el movimiento muy rápido y muy lento acredita igual.
8. Poner `energyPerTurn: 150` en el JSON, volver a entrar a Play sin recompilar y comprobar que la vuelta sube 150. Dejarlo en 74 después.

Si el giro saliera invertido, `CabinInteractable.CounterClockwiseSign` es el único valor a cambiar.

## Fuera de alcance

Energía en cero y reactivación de sensores y movimiento (S4-02); tanque de oxígeno, drenaje y reinicio (S4-03); modelado definitivo de la manivela (cerrado en S4-04); reglas de consumo de energía; mezcla y ajuste final del sonido eléctrico; flujo de niveles y condiciones de victoria o derrota (S4-08).
