# Plan de Corrección del Movimiento del Vehículo y Palancas de Control (S2-02)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Resolver la causa raíz por la cual el vehículo no avanza ni retrocede al accionar las palancas en la cabina (bloqueo por fricción estática del colisionador de 800 kg frente a fuerzas débiles, velocidad y torque insuficientes, falta de indicadores visuales y orientación invertida de la palanca de dirección), garantizando el cumplimiento estricto y responsivo de los Criterios de Aceptación de S2-02 (Escenario 1: Avance en Marcha 2 con Frente y rotación tipo tanque con Derecha/Izquierda; Escenario 2: Retroceso inmediato en Marcha R hacia -z sin requerir palanca de dirección).

**Architecture:** 
1. **Física del Vehículo:** Se añade un `PhysicMaterial` sin fricción (`PM_Rover_Vehicle.physicMaterial`, fricción estática = 0, dinámica = 0, fricción combinada = Minimum) al `BoxCollider` del `Rover_Vehicle`, permitiendo que el cuerpo rígido se apoye sobre el suelo sólido (`Ground_Terrain`) y responda a la gravedad sin quedar clavado por fricción estática de PhysX (~4700 N).
2. **Modelo de Velocidad y Control de Tanque:** `VehicleMovementSettings` y `VehicleMovementController` se actualizan para calcular velocidades objetivo (*target linear speed* y *target angular speed*) calibradas según las especificaciones de `Vehiculo_Movimiento.cfg`: Marcha 2 como base (5.0 m/s y 45°/s), Marcha 1 (60% = 3.0 m/s), Marcha 3 (195% = 9.75 m/s), Marcha R (60% reversa en -z = -3.0 m/s), Marcha N (0 m/s). `VehicleMovementController` acelera suavemente hacia la velocidad objetivo en el plano horizontal (eje Z local) y velocidad angular (eje Y local), amortiguando la deriva lateral (eje X local) y preservando intacta la velocidad vertical (eje Y mundial) para que la gravedad y las colisiones con obstáculos operen de manera natural y física.
3. **Ergonomía e Indicadores Visuales de la Palanca de Dirección:** `DirectionLeverBuilder` se amplía para construir un panel de marcas (`Markings_Panel`) con ticks físicos y puntero (`Position_Pointer`) en `Moving_Direction_Lever`, mostrando con claridad las 5 posiciones: 3 (Frente), 1 (Derecha), • (Reposo/Centro), 2 (Izquierda), 4 (Detrás). Además, se asegura que la rotación local de la consola sea `Euler(15f, 0f, 0f)`, alineando el arrastre del mouse hacia adelante (+Y) con el avance (+Z) de la palanca hacia Frente (3).
4. **Persistencia e Integración en Escena:** Se sincroniza la escena `SampleScene.unity` con el material antifricción, el prefab actualizado de `DirectionLeverConsole`, y las referencias enlazadas en `VehicleMovementController`.

**Tech Stack:** Unity 6 (6000.0.83f1), C# (.NET Standard 2.1), Universal Render Pipeline (URP), Unity Physics (`Rigidbody`, `BoxCollider`, `PhysicMaterial`), NUnit / Unity Test Framework (EditMode tests), MSBuild / dotnet CLI.

**Spec:** `Rover_Dive_compress.docx` (Sección 16.8.2 «Movimiento del Vehículo», «Vehiculo_Movimiento.cfg», «Vehiculo_General.cfg», y Criterios de Aceptación S2-02).

---

## Global Constraints

- **Control de Tanque:** No existe desplazamiento lateral (strafe en X). La rotación debe ser un giro sobre el eje vertical propio del vehículo (yaw en Y).
- **Escenario 1 (Avance y Giro):** En Marcha 2 (aceleración en notch 3, +0.08 m), si la palanca de dirección está al Frente (posición 3, +0.16 m), el vehículo debe avanzar hacia adelante a velocidad nominal (~5.0 m/s). Si está en Derecha (posición 1, +0.08 m) o Izquierda (posición 2, -0.08 m), debe rotar sobre su propio eje sin avanzar. Si está en Neutral/Reposo (posición 0, 0.00 m), no debe haber avance ni rotación.
- **Escenario 2 (Reversa):** Al activar Marcha R (aceleración en notch 0, -0.16 m), el vehículo retrocede inmediatamente hacia -z a velocidad de reversa (~3.0 m/s), sin importar la posición de la palanca de dirección.
- **Gravedad y Colisiones Físicas:** El vehículo debe ser un `Rigidbody` activo con `BoxCollider` sólido que no penetre el piso exterior `Ground_Terrain` ni caiga al vacío, y debe colisionar físicamente con obstáculos en el mapa.
- **Preservación de Estándares:** Código, documentación XML y mensajes de aserción en español; cero errores y cero advertencias en la compilación de `Assembly-CSharp.csproj` y `Assembly-CSharp-Editor.csproj`.

---

## Review Focus

1. **Desplazamiento Efectivo en Marcha 2 + Frente:** Al activar Marcha 2 y colocar la dirección en Frente (3), el vehículo debe registrar un desplazamiento medible y sostenido en +Z en espacio de mundo (`rb.linearVelocity.z > 0`), sin detenerse por fricción de suelo.
2. **Retroceso Inmediato en Marcha R:** Al activar Marcha R con cualquier posición de dirección (incluso Frente), el vehículo debe registrar una velocidad negativa en Z (`rb.linearVelocity.z < 0`).
3. **Rotación Limpia sobre el Eje Y:** Al activar Marcha 2 y mover la dirección a Derecha (1) o Izquierda (2), `rb.angularVelocity.y` debe ser significativamente distinta de cero mientras que la velocidad lineal horizontal se mantiene en cero.
4. **Respuesta Intuitiva del Arrastre:** Al hacer clic y arrastrar el mouse hacia arriba (+Y en pantalla), la palanca de dirección debe desplazarse hacia adelante en la cabina (+Z) alcanzando la muesca 3 (Frente), y los ticks/puntero deben indicar con exactitud la posición alcanzada.
5. **Estabilidad Física y Gravedad:** El vehículo debe permanecer en $Y \approx 0$ sobre `Ground_Terrain` sin hundirse, vibrar ni salir despedido por fuerzas de penetración física.

---

## Plan de Tareas

### Task 1: PhysicMaterial Antifricción y Calibración de Velocidades en `VehicleMovementSettings`

**Files:**
- Create: `Assets/Materials/Physics/PM_Rover_Vehicle.physicMaterial`
- Create: `Assets/Materials/Physics/PM_Rover_Vehicle.physicMaterial.meta`
- Modify: `Assets/Scripts/Vehicle/VehicleMovementSettings.cs`
- Modify: `Assets/Tests/Editor/VehicleMovementSettingsTests.cs`

**Interfaces:**
- `VehicleMovementSettings`:
  - `float BaseSpeed { get; }` (Valor base 5.0 m/s para Marcha 2)
  - `float BaseTurnSpeed { get; }` (Valor base 45.0 °/s para Marcha 2)
  - `float Acceleration { get; }` (Valor de aceleración lineal ~12.0 m/s²)
  - `float AngularAcceleration { get; }` (Valor de aceleración angular ~90.0 °/s²)
  - `float LateralDamping { get; }` (Valor de amortiguación lateral ~20.0)
  - `float GetSpeedMultiplier(Marcha marcha)` (1 -> 0.60, 2 -> 1.00, 3 -> 1.95, R -> 0.60, N -> 0.0)
  - `float CalculateTargetLinearSpeed(Marcha marcha, DireccionPalanca direccion)`
  - `float CalculateTargetAngularSpeed(Marcha marcha, DireccionPalanca direccion)`

- [ ] **Step 1: Escribir pruebas unitarias para `CalculateTargetLinearSpeed` y `CalculateTargetAngularSpeed` en `VehicleMovementSettingsTests.cs`**
- [ ] **Step 2: Ejecutar `dotnet build Assembly-CSharp-Editor.csproj` y comprobar fallo esperado**
- [ ] **Step 3: Implementar cálculo de velocidades y aceleraciones en `VehicleMovementSettings.cs`**
- [ ] **Step 4: Crear el material físico `PM_Rover_Vehicle.physicMaterial` con fricción dinámica y estática en 0 y combinador en Minimum**
- [ ] **Step 5: Ejecutar pruebas unitarias de `VehicleMovementSettingsTests` y verificar que pasen al 100%**
- [ ] **Step 6: Commitear cambios de la Tarea 1**

---

### Task 2: Modelo de Locomoción Físico y Suave en `VehicleMovementController`

**Files:**
- Modify: `Assets/Scripts/Vehicle/VehicleMovementController.cs`
- Modify: `Assets/Tests/Editor/VehicleMovementControllerTests.cs`

**Interfaces:**
- `VehicleMovementController`:
  - `void ApplyMovementStep(float fixedDeltaTime)`: Calcula las velocidades horizontal y angular objetivo según la marcha y dirección actual, ajusta `rb.linearVelocity` (preservando `rb.linearVelocity.y` para gravedad natural) y `rb.angularVelocity` en Y, eliminando deriva lateral en X.
  - `void EnforceRigidbodySetup()`: Asegura Rigidbody no kinemático, interpolación activada, detección continua dinámica, restricciones de rotación en X y Z, y asignación de `PM_Rover_Vehicle` al `BoxCollider`.

- [ ] **Step 1: Actualizar pruebas en `VehicleMovementControllerTests.cs` simulando el Rigidbody con colisionador sobre suelo y verificando avance (>0), reversa (<0), y giro angular**
- [ ] **Step 2: Ejecutar compilación y verificar fallos esperados**
- [ ] **Step 3: Refactorizar `VehicleMovementController.cs` con el modelo cinemático-dinámico que garantiza avance y retroceso estables bajo gravedad**
- [ ] **Step 4: Asegurar la suscripción robusta a eventos de `gearLever` y `directionLever` en `Start()` y `OnEnable()` para evitar desincronización por orden de inicialización**
- [ ] **Step 5: Ejecutar compilación y pruebas unitarias de `VehicleMovementControllerTests` confirmando 100% aprobadas**
- [ ] **Step 6: Commitear cambios de la Tarea 2**

---

### Task 3: Panel de Marcas, Puntero y Alineación en `DirectionLeverBuilder`

**Files:**
- Modify: `Assets/Scripts/Editor/DirectionLeverBuilder.cs`
- Modify: `Assets/Tests/Editor/DirectionLeverBuilderTests.cs`
- Create (si aplica): `Assets/Materials/Lever/T_DirectionLever_Labels.png`

**Interfaces:**
- `DirectionLeverBuilder`:
  - `BuildDirectionLeverHierarchy()`: Agrega `Markings_Panel` lateral con marcas/ticks (`Tick_3`, `Tick_1`, `Tick_0`, `Tick_2`, `Tick_4`), puntero indicador (`Position_Pointer`) solidario a la palanca, y orientación local de consola `Euler(15f, 0f, 0f)` para que arrastrar el mouse adelante desplace la palanca al Frente (3).
  - `SetupVehicleRootInScene()`: Asigna automáticamente `PM_Rover_Vehicle` al `BoxCollider` de `Rover_Vehicle`, garantiza la posición simétrica de `DirectionLeverConsole` y guarda el prefab actualizado.

- [ ] **Step 1: Escribir pruebas en `DirectionLeverBuilderTests.cs` verificando la existencia del panel de marcas, los 5 ticks, el puntero y el material físico asignado**
- [ ] **Step 2: Ejecutar compilación y comprobar fallos esperados**
- [ ] **Step 3: Implementar la construcción del panel de marcas, los ticks de dirección y el puntero en `DirectionLeverBuilder.cs`**
- [ ] **Step 4: Regenerar el prefab `Assets/Prefabs/DirectionLeverConsole.prefab`**
- [ ] **Step 5: Ejecutar pruebas de `DirectionLeverBuilderTests` y validar 100% aprobadas**
- [ ] **Step 6: Commitear cambios de la Tarea 3**

---

### Task 4: Sincronización de la Escena `SampleScene.unity` y Verificación Integral

**Files:**
- Modify: `Assets/Scenes/SampleScene.unity`
- Modify: `Assets/Tests/Editor/SampleSceneHierarchyTests.cs`

**Interfaces:**
- `DirectionLeverBuilder.SetupVehicleInActiveScene()`: Ejecución en Editor para instanciar/actualizar `Rover_Vehicle`, consolas, colisionador con `PM_Rover_Vehicle` y referencias enlazadas.

- [ ] **Step 1: Escribir prueba de integración en `SampleSceneHierarchyTests.cs` verificando que en la escena el vehículo avanza en Marcha 2 + Frente y retrocede en Marcha R**
- [ ] **Step 2: Ejecutar la actualización de `SampleScene.unity` aplicando la rotación de consola `Euler(15f, 0f, 0f)`, asignando el material físico y guardando la escena**
- [ ] **Step 3: Ejecutar compilación de todos los proyectos (`Assembly-CSharp.csproj` y `Assembly-CSharp-Editor.csproj`) verificando 0 errores y 0 advertencias**
- [ ] **Step 4: Commitear cambios de la Tarea 4 y escena sincronizada**
