# Auditoría de Lineamientos de Movimiento del Rover Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Alinear el movimiento del rover con los lineamientos de `Rover_Dive_compress.docx`, incluyendo la prioridad absoluta de R, la inmovilidad inmediata de N y la ejecución exclusiva de una acción de tanque por instante.

**Architecture:** Mantener `VehicleMovementSettings` como la única fuente de velocidades objetivo y `VehicleMovementController` como el único consumidor de los estados de ambas palancas. El controlador seguirá usando el `Rigidbody`, preservará la velocidad vertical para gravedad y establecerá explícitamente el plano horizontal y el yaw para que nunca quede inercia de una acción anterior mezclada con la nueva orden.

**Tech Stack:** Unity 6 (6000.0.83f1), C#, Rigidbody/BoxCollider/PhysicMaterial, Unity Test Framework EditMode, URP.

**Spec:** `Rover_Dive_compress.docx`, sección de movimiento del vehículo y criterios de aceptación S2-02; texto extraído en `pasted-text-9b8c868c-2e89-4c3c-8d19-9adc64516ed6.txt`.

## Global Constraints

- La palanca de aceleración conserva su posición hasta que el jugador la cambie; sus posiciones son `3`, `2`, `1`, `N`, `R`.
- La palanca de dirección ordena únicamente `Derecha=1`, `Izquierda=2`, `Frente=3` y `Detras=4`.
- `N` ignora la dirección y mantiene el vehículo completamente inmóvil.
- `R` ignora la dirección y retrocede inmediatamente en el eje local `-Z`.
- Las marchas `1`, `2` y `3` escalan exclusivamente la velocidad lineal y angular; no combinan avance con giro.
- No se permite strafe, desplazamiento lateral, diagonal, derrape ni más de una acción simultánea.
- El movimiento debe operar sobre un `Rigidbody`; la gravedad y las colisiones deben seguir funcionando.
- Los efectos fuera de alcance son energía, atracción, reacción, sonido, vibración, foco y consecuencias de colisión.

## Review Focus

1. Cambiar de avance o giro a `N` con velocidad residual: debe quedar inmóvil en el mismo paso de física.
2. Cambiar de avance a `R` con dirección `Frente`: la velocidad longitudinal debe ser negativa inmediatamente, sin conservar avance.
3. Cambiar de avance a giro: no debe quedar velocidad lineal residual mientras se aplica yaw.
4. Cambiar de giro a avance/retroceso: no debe quedar velocidad angular residual.
5. Vehículo rotado respecto al mundo: las decisiones deben usar el eje local del rover y conservar únicamente la componente vertical mundial.

---

### Task 1: Precisar las reglas de velocidad en `VehicleMovementSettings`

**Files:**
- Modify: `Assets/Scripts/Vehicle/VehicleMovementSettings.cs`
- Modify: `Assets/Tests/Editor/VehicleMovementSettingsTests.cs`

**Interfaces:**
- `CalculateTargetLinearSpeed(Marcha, DireccionPalanca) -> float`
- `CalculateTargetAngularSpeed(Marcha, DireccionPalanca) -> float`
- `GetSpeedMultiplier(Marcha) -> float`

- [ ] **Step 1: Añadir pruebas de tabla para todos los pares válidos de marcha/dirección**, incluyendo `N` siempre cero, `R` siempre `-3.0 m/s`, avance/retroceso únicamente con `Frente`/`Detras` y giro únicamente con `Derecha`/`Izquierda`.
- [ ] **Step 2: Ejecutar la suite focalizada de `VehicleMovementSettingsTests` y confirmar que las pruebas nuevas fallen si la precedencia no está implementada.**
- [ ] **Step 3: Ajustar las funciones de cálculo sin duplicar la precedencia**, conservando los valores existentes: marcha 1 `0.60`, marcha 2 `1.00`, marcha 3 `1.95`, reversa `0.60`, neutral `0`.
- [ ] **Step 4: Ejecutar de nuevo `VehicleMovementSettingsTests` y confirmar que todos los casos pasan.**

### Task 2: Hacer exclusiva e inmediata la acción física en `VehicleMovementController`

**Files:**
- Modify: `Assets/Scripts/Vehicle/VehicleMovementController.cs`
- Modify: `Assets/Tests/Editor/VehicleMovementControllerTests.cs`

**Interfaces:**
- `ApplyMovementStep(float fixedDeltaTime) -> void`
- `EnforceRigidbodySetup() -> void`

- [ ] **Step 1: Añadir pruebas de regresión con velocidad lineal y angular residuales** para `N`, `R`, cambio a giro y cambio desde giro, comprobando que nunca se combinan acciones.
- [ ] **Step 2: Ejecutar `VehicleMovementControllerTests` y confirmar el fallo de las regresiones contra la interpolación residual actual.**
- [ ] **Step 3: Implementar la resolución de acción en `ApplyMovementStep`** con este orden: `R` fuerza `-Z` e ignora dirección; `N` fuerza plano y yaw a cero; giro fuerza la velocidad longitudinal a cero; avance/retroceso fuerza yaw a cero; direcciones inactivas fuerzan ambos a cero. Mantener la componente `Y` y expresar el plano en ejes locales `forward/right`.
- [ ] **Step 4: Conservar `Rigidbody` no cinemático, interpolación, detección continua, restricciones X/Z y material físico existente; no introducir controles de teclado ni sistemas fuera de alcance.**
- [ ] **Step 5: Ejecutar `VehicleMovementControllerTests` y confirmar avance, retroceso, giro, neutral, reversa, gravedad y amortiguación lateral.**

### Task 3: Verificar la integración real de palancas y escena

**Files:**
- Modify: `Assets/Tests/Editor/SampleSceneHierarchyTests.cs`
- Modify: `Assets/Scenes/SampleScene.unity` only if a test exposes a mismatch
- Modify: `Assets/Scripts/Interaction/GearLeverController.cs` or `Assets/Scripts/Interaction/DirectionLeverController.cs` only if event/state synchronization is defective

**Interfaces:**
- `VehicleMovementController.BindLevers(GearLeverController, DirectionLeverController) -> void`
- `VehicleMovementController.SyncLeverStates() -> void`

- [ ] **Step 1: Añadir una prueba de integración que cambie ambas palancas mediante sus APIs públicas**, verificando que el controlador reciba la marcha persistente y la dirección actual.
- [ ] **Step 2: Añadir comprobaciones de escena para Rigidbody, BoxCollider sólido, `PM_Rover_Vehicle`, jerarquía de controles y orientación ergonómica ya especificadas.**
- [ ] **Step 3: Corregir únicamente referencias o serialización que fallen; no modificar la escena por anticipado.**
- [ ] **Step 4: Ejecutar la suite combinada de movimiento, palancas y jerarquía de escena.**

### Task 4: Validación final de Unity y documentación relacionada

**Files:**
- Modify: `docs/superpowers/plans/2026-11-02-auditoria-lineamientos-movimiento.md` only for execution checkboxes

- [x] **Step 1: Ejecutar la compilación de los ensamblados generados por Unity y revisar errores y advertencias introducidos.** `unity projects verify --strict` pasó sin errores ni advertencias; la compilación de ensamblados no produjo veredicto por bloqueo de infraestructura Unity (ver `task-4-report.md`).
- [x] **Step 2: Ejecutar las pruebas EditMode focalizadas con Unity CLI; si el Editor está abierto, usar el flujo de `unity status` y no editar YAML manualmente.** Intento realizado; `STATUS_NO_INSTANCES` y `TEST_TIMED_OUT`, sin veredicto de pruebas.
- [x] **Step 3: Revisar el diff para confirmar que no se añadieron teclas, sistemas fuera de alcance ni cambios de arte.** `git diff --check` pasó; el diff contiene únicamente los cinco archivos de movimiento/pruebas esperados y no modifica escena, arte ni controles de entrada.
- [x] **Step 4: Marcar las tareas completadas y dejar el árbol listo para revisión.** Validación final documentada como `DONE_WITH_CONCERNS`; queda pendiente repetir Unity EditMode en un entorno con Editor/licensing operativo.
