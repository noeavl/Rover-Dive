# Joystick Congruente, Mecánica de Palanca Fija y Calibración de Marchas Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Corregir la excepción de Play Mode en el editor, rediseñar el joystick de la palanca de dirección para que sus piezas estén sólidamente conectadas según el arte de referencia, transformar su interacción física para que pivote sobre su eje fijo en lugar de trasladarse flotando, asegurar que el vehículo siempre inicie en Marcha Neutral (N) y calibrar las velocidades de avance y rotación para las marchas 1, 2, 3, N y R.

**Architecture:** 
1. `DirectionLeverBuilder.cs` y `EditorSceneManager`: inclusión de guardas de ciclo de vida (`EditorApplication.isPlayingOrWillChangePlaymode`) para impedir operaciones de escena fuera de tiempo durante Play Mode.
2. `DirectionLeverBuilder.cs`: reconstrucción de la geometría del joystick con una cadena cinemática continua y conectada (fuelle escalonado -> cuello de inserción -> vástago continuo -> mango ergonómico -> acento de gatillo amarillo -> cabeza biselada -> botón superior concéntrico) eliminando separaciones y flotaciones.
3. `CabinInteractable.cs`, `LeverSnapper.cs` y `DirectionLeverController.cs`: soporte de pivote angular fijo para el joystick donde `transform.localPosition` permanece firmemente anclado en `(0, 0.05, 0)` y el arrastre del mouse deflecta angularmente la palanca en pitch ($\pm 20^\circ$) y roll ($\mp 20^\circ$) con snap cardinal (Frente, Detrás, Derecha, Izquierda, Reposo).
4. `VehicleMovementController.cs`, `VehicleMovementSettings.cs` y `LeverSnapper.cs`: inicio determinista en marcha `Marcha.N` (inmóvil) inicializando `CurrentNotch` en `Awake()`, con velocidades de avance y rotación escaladas al 195% (Marcha 3), 100% (Marcha 2), 60% (Marcha 1), 0% (Marcha N) y 60% retroceso inmediato en -z (Marcha R), respetando la activación direccional.

**Tech Stack:** Unity 6000.0.83f1 (6.3 LTS), URP Lit, PhysX (Rigidbody & BoxCollider), C# .NET Standard 2.1, NUnit Test Framework.

**Spec:** `Rover_Dive_compress.docx` (Sección 16.8.2 «Movimiento del Vehículo», «Funcionamiento de la Palanca de dirección» y «Funcionamiento de la Palanca de aceleración y Detalle de cada Marcha»).

---

## Global Constraints

- Idioma: Código, comentarios XML, mensajes de depuración y aserciones de prueba en **español**.
- Enlaces de código: Enlaces markdown clicables con esquema `file://` para todos los archivos modificados y símbolos de código.
- Compilación: Cero errores y cero advertencias en `Assembly-CSharp.csproj` y `Assembly-CSharp-Editor.csproj`.
- Locomoción tipo tanque: Sin strafe lateral en X; gravedad natural en Y preservada; velocidades lineales y angulares suaves mediante `Mathf.MoveTowards`.
- Inicio en Marcha Neutral: El vehículo debe inicializarse en reposo absoluto (`linearVelocity = Vector3.zero`, `angularVelocity = Vector3.zero`, `currentMarcha = Marcha.N`).

---

## Review Focus

1. **Excepción en Play Mode:** Iniciar el Play Mode en Unity no debe disparar `InvalidOperationException: This cannot be used during play mode`.
2. **Inicio en Neutral:** Al presionar Play en `SampleScene.unity`, el vehículo no debe moverse hacia adelante ni retroceder por sí solo; debe esperar a que el jugador opere las palancas.
3. **Congruencia Geométrica:** Ninguna parte del joystick (`Joystick_Shaft`, `Joystick_Grip`, `Joystick_Head`, `Button_Accent`, `Boot_Neck`) puede flotar en el aire desconectada de otra al inclinarse en reposo o en cualquiera de las 4 direcciones.
4. **Palanca Fija al Eje:** El joystick no debe desplazarse en el plano XZ de la consola al arrastrarse con el mouse; debe pivotar angularmente sobre su base en la boca del fuelle.
5. **Velocidad y Rotación de Marchas:** Marcha 3 debe ser notablemente más rápida al avanzar (9.75 m/s) y al rotar (87.75°/s) que Marcha 2 (5.0 m/s, 45.0°/s) y Marcha 1 (3.0 m/s, 27.0°/s). Marcha N no debe moverse ante ninguna dirección. Marcha R debe retroceder inmediatamente en reversa a 3.0 m/s sin requerir la palanca de dirección.

---

## Tasks

### Task 1: Corrección de Excepción en Play Mode y Protección de Editor

**Files:**
- Modify: [Assets/Scripts/Editor/DirectionLeverBuilder.cs](file:///Users/torres/Documents/UTT/4to/Juegos/Rover-Dive/Assets/Scripts/Editor/DirectionLeverBuilder.cs)
- Test: [Assets/Tests/Editor/DirectionLeverBuilderTests.cs](file:///Users/torres/Documents/UTT/4to/Juegos/Rover-Dive/Assets/Tests/Editor/DirectionLeverBuilderTests.cs)

- [x] **Paso 1.1: Escribir prueba unitaria que valide que la sincronización respeta el estado de Play Mode**
  - En `DirectionLeverBuilderTests.cs`, agregar prueba `SynchronizeSampleScene_WhenInPlayMode_DoesNotThrowException`.
- [x] **Paso 1.2: Ejecutar compilación y verificar si falla o compila**
  - `dotnet build Assembly-CSharp-Editor.csproj`.
- [x] **Paso 1.3: Agregar guardas de seguridad en `DirectionLeverBuilder.cs`**
  - En `AutoSyncPrefabOnLoad` y `SynchronizeSampleScene`:
    ```csharp
    if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isPlaying || EditorApplication.isPaused)
    {
        return;
    }
    ```
- [x] **Paso 1.4: Compilar y validar que compila limpiamente con 0 advertencias**
- [x] **Paso 1.5: Commit git de Tarea 1**
  - `git commit -m "fix(editor): prevent scene operations during play mode in DirectionLeverBuilder"`

---

### Task 2: Inicio en Neutral (N) y Calibración de Velocidades de Marchas

**Files:**
- Modify: [Assets/Scripts/Interaction/LeverSnapper.cs](file:///Users/torres/Documents/UTT/4to/Juegos/Rover-Dive/Assets/Scripts/Interaction/LeverSnapper.cs)
- Modify: [Assets/Scripts/Interaction/GearLeverController.cs](file:///Users/torres/Documents/UTT/4to/Juegos/Rover-Dive/Assets/Scripts/Interaction/GearLeverController.cs)
- Modify: [Assets/Scripts/Vehicle/VehicleMovementController.cs](file:///Users/torres/Documents/UTT/4to/Juegos/Rover-Dive/Assets/Scripts/Vehicle/VehicleMovementController.cs)
- Modify: [Assets/Scripts/Vehicle/VehicleMovementSettings.cs](file:///Users/torres/Documents/UTT/4to/Juegos/Rover-Dive/Assets/Scripts/Vehicle/VehicleMovementSettings.cs)
- Modify: [Assets/Scripts/Editor/GearLeverBuilder.cs](file:///Users/torres/Documents/UTT/4to/Juegos/Rover-Dive/Assets/Scripts/Editor/GearLeverBuilder.cs)
- Test: [Assets/Tests/Editor/VehicleMovementControllerTests.cs](file:///Users/torres/Documents/UTT/4to/Juegos/Rover-Dive/Assets/Tests/Editor/VehicleMovementControllerTests.cs)
- Test: [Assets/Tests/Editor/VehicleMovementSettingsTests.cs](file:///Users/torres/Documents/UTT/4to/Juegos/Rover-Dive/Assets/Tests/Editor/VehicleMovementSettingsTests.cs)

- [x] **Paso 2.1: Escribir pruebas unitarias que verifiquen el arranque estricto en Marcha N y las velocidades de rotación y avance**
  - En `VehicleMovementControllerTests.cs`, verificar que al invocar `Start()` o `SyncLeverStates()` con palanca en reposo/neutral, `CurrentMarcha == Marcha.N` y `linearVelocity == Vector3.zero`.
  - Validar que en Marcha 3 la velocidad angular al rotar (Derecha/Izquierda) sea un 195% de la velocidad base (87.75°/s), en Marcha 2 sea 100% (45.0°/s) y en Marcha 1 sea 60% (27.0°/s).
  - Validar que en Marcha N, rotar hacia la derecha o izquierda produzca 0°/s (inmóvil).
  - Validar que en Marcha R, el vehículo retroceda a velocidad lenta (60% = -3.0 m/s) independientemente de la palanca de dirección.
- [x] **Paso 2.2: Ajustar `LeverSnapper.cs` para inicialización temprana de muesca**
  - En `LeverSnapper.Awake()`, invocar `InitializeCurrentNotch()` para que `CurrentNotch` calcule la muesca más cercana a partir de `interactable.CurrentOffset` o `initialOffset` antes de que otros componentes ejecuten `Start()`.
- [x] **Paso 2.3: Ajustar `GearLeverController.cs` y `GearLeverBuilder.cs`**
  - En `GearLeverController.GetMarchaForIndex(int notchIndex)`, asegurar que índices menores a 0 o desconocidos resuelvan de forma segura a `Marcha.N`.
  - En `GearLeverBuilder.cs`, verificar que `Moving_Lever` se cree en offset `-0.08f` (Muesca 1 = N) y `initialOffset = -0.08f`.
- [x] **Paso 2.4: Ajustar `VehicleMovementController.cs` y `VehicleMovementSettings.cs`**
  - Asegurar que `currentMarcha` permanezca en `Marcha.N` durante el inicio hasta que el usuario o el snapper modifiquen la muesca explícitamente.
  - Asegurar que `CalculateTargetAngularSpeed` y `CalculateTargetLinearSpeed` apliquen con precisión los multiplicadores:
    - Marcha 3: $1.95 \times \text{baseSpeed}$ ($9.75\text{ m/s}$), $1.95 \times \text{baseTurnSpeed}$ ($87.75^\circ/\text{s}$).
    - Marcha 2: $1.00 \times \text{baseSpeed}$ ($5.00\text{ m/s}$), $1.00 \times \text{baseTurnSpeed}$ ($45.00^\circ/\text{s}$).
    - Marcha 1: $0.60 \times \text{baseSpeed}$ ($3.00\text{ m/s}$), $0.60 \times \text{baseTurnSpeed}$ ($27.00^\circ/\text{s}$).
    - Marcha N: $0.00\text{ m/s}$, $0.00^\circ/\text{s}$.
    - Marcha R: $-0.60 \times \text{baseSpeed}$ ($-3.00\text{ m/s}$), $0.00^\circ/\text{s}$.
- [x] **Paso 2.5: Compilar y validar que los tests de locomoción pasan**
  - `dotnet build Assembly-CSharp.csproj && dotnet build Assembly-CSharp-Editor.csproj`.
- [x] **Paso 2.6: Commit git de Tarea 2**
  - `git commit -m "feat(movement): enforce vehicle startup in neutral and calibrate gear linear and angular speeds"`

---

### Task 3: Rediseño Visual del Joystick (Congruencia, Piezas Conectadas y Estilo Industrial)

**Files:**
- Modify: [Assets/Scripts/Editor/DirectionLeverBuilder.cs](file:///Users/torres/Documents/UTT/4to/Juegos/Rover-Dive/Assets/Scripts/Editor/DirectionLeverBuilder.cs)
- Test: [Assets/Tests/Editor/DirectionLeverBuilderTests.cs](file:///Users/torres/Documents/UTT/4to/Juegos/Rover-Dive/Assets/Tests/Editor/DirectionLeverBuilderTests.cs)

- [ ] **Paso 3.1: Escribir pruebas unitarias para la jerarquía del joystick y continuidad geométrica**
  - En `DirectionLeverBuilderTests.cs`, verificar que `Moving_Direction_Lever` contenga:
    - `Boot_Neck`: anillo/cuello de inserción que entra al fuelle.
    - `Joystick_Shaft` (y alias `Lever_Shaft`): vástago cilíndrico continuo negro.
    - `Joystick_Grip` (y alias `Lever_Grip`): empuñadura ergonómica que solapa y contiene al vástago sin holgura.
    - `Joystick_Trigger`: gatillo amarillo de inserción frontal.
    - `Joystick_Head`: cabezal biselado negro que remata la empuñadura.
    - `Button_Accent` y `Button_Core`: botón superior concéntrico plateado/oscuro.
  - Verificar que las distancias relativas entre los centros de las primitivas garanticen solapamiento físico positivo (sin huecos de aire).
- [ ] **Paso 3.2: Reimplementar `BuildDirectionLeverHierarchy()` en `DirectionLeverBuilder.cs`**
  - Modelar una estructura ergonómica industrial fiel a la imagen de referencia:
    - El punto de pivote de `Moving_Direction_Lever` se sitúa en `(0, 0.05, 0)` (salida superior del fuelle).
    - `Boot_Neck`: cilindro de base `(0f, 0.015f, 0f)`, escala `(0.026f, 0.020f, 0.026f)`, material `matBoot`.
    - `Joystick_Shaft`: cilindro inclinado ergonómico en Z `(0f, 0.055f, 0.008f)`, rotación `Euler(-8f, 0f, 0f)`, escala `(0.022f, 0.045f, 0.022f)`, material `matHandle`.
    - `Joystick_Grip`: cápsula o cilindro ergonómico `(0f, 0.115f, 0.022f)`, rotación `Euler(-12f, 0f, 0f)`, escala `(0.040f, 0.045f, 0.044f)`, material `matHousing`.
    - `Joystick_Trigger`: detalle de gatillo frontal amarillo `(0f, 0.100f, 0.042f)`, escala `(0.018f, 0.016f, 0.008f)`, material `matYellowBadge`.
    - `Joystick_Head`: remate superior biselado `(0f, 0.155f, 0.032f)`, rotación `Euler(-12f, 0f, 0f)`, escala `(0.042f, 0.015f, 0.042f)`, material `matHousing`.
    - `Button_Accent`: anillo bisel plateado `(0f, 0.168f, 0.035f)`, rotación `Euler(-12f, 0f, 0f)`, escala `(0.026f, 0.004f, 0.026f)`, material `matBezel`.
    - `Button_Core`: botón central `(0f, 0.170f, 0.035f)`, rotación `Euler(-12f, 0f, 0f)`, escala `(0.016f, 0.003f, 0.016f)`, material `matHousing`.
  - Asegurar la preservación de colisionadores y aliases heredados (`Lever_Shaft`, `Lever_Grip`) para retrocompatibilidad de tests previos.
- [ ] **Paso 3.3: Compilar y verificar tests**
  - `dotnet build Assembly-CSharp-Editor.csproj`.
- [ ] **Paso 3.4: Commit git de Tarea 3**
  - `git commit -m "feat(joystick): redesign direction lever into a solid connected industrial ergonomic joystick"`

---

### Task 4: Mecánica Realista de Palanca Fija sobre su Eje (Pivote Angular vs Objeto Levantable)

**Files:**
- Modify: [Assets/Scripts/Interaction/CabinInteractable.cs](file:///Users/torres/Documents/UTT/4to/Juegos/Rover-Dive/Assets/Scripts/Interaction/CabinInteractable.cs)
- Modify: [Assets/Scripts/Interaction/DirectionLeverController.cs](file:///Users/torres/Documents/UTT/4to/Juegos/Rover-Dive/Assets/Scripts/Interaction/DirectionLeverController.cs)
- Modify: [Assets/Scripts/Interaction/LeverSnapper.cs](file:///Users/torres/Documents/UTT/4to/Juegos/Rover-Dive/Assets/Scripts/Interaction/LeverSnapper.cs)
- Test: [Assets/Tests/Editor/CabinInteractableDragTests.cs](file:///Users/torres/Documents/UTT/4to/Juegos/Rover-Dive/Assets/Tests/Editor/CabinInteractableDragTests.cs)
- Test: [Assets/Tests/Editor/DirectionLeverControllerTests.cs](file:///Users/torres/Documents/UTT/4to/Juegos/Rover-Dive/Assets/Tests/Editor/DirectionLeverControllerTests.cs)

- [ ] **Paso 4.1: Escribir pruebas unitarias para el comportamiento de palanca fija pivotante**
  - En `CabinInteractableDragTests.cs`, verificar que cuando un interactuable está configurado en modo `pivotDrag`, `transform.localPosition` se mantiene exactamente igual a `anchorLocalPosition` durante el arrastre, mientras que `transform.localRotation` varía según el delta del mouse.
  - En `DirectionLeverControllerTests.cs`, verificar que la interacción angular se defina en torno al pivote esférico:
    - Frente (3): Pitch positivo $+20^\circ$ en X.
    - Detrás (4): Pitch negativo $-20^\circ$ en X.
    - Derecha (1): Roll negativo $-20^\circ$ en Z.
    - Izquierda (2): Roll positivo $+20^\circ$ en Z.
    - Reposo (0): Identidad $(0^\circ, 0^\circ, 0^\circ)$.
    - Local position fija en $(0f, 0.05f, 0f)$ sin traslación planar.
- [ ] **Paso 4.2: Implementar modo de pivote angular en `CabinInteractable.cs`**
  - Añadir soporte de modo pivote (`isPivotLever` o `lockLocalPositionToAnchor`):
    - Al arrastrar (`Drag`), mantener `transform.localPosition = anchorLocalPosition`.
    - Proyectar el delta del mouse en intención 2D $(u, v)$ y mapearlo a rotación angular local $(\theta_x, \theta_z)$ hasta el ángulo límite ($\pm 22^\circ$).
    - Almacenar la rotación angular en `visualRotation` para que `LateUpdate` no la sobreescriba.
- [ ] **Paso 4.3: Adaptar `LeverSnapper.cs` y `DirectionLeverController.cs`**
  - Al soltar el mouse (`SnapOnRelease`), calcular la muesca cardinal más próxima a partir del vector de inclinación $(u, v)$ o ángulo polar.
  - En `DirectionLeverController.SetDirection`, aplicar la rotación de la muesca cardinal correspondiente preservando `localPosition = anchorLocalPosition`.
- [ ] **Paso 4.4: Compilar y validar que los tests de interacción y de controlador pasan**
  - `dotnet build Assembly-CSharp.csproj && dotnet build Assembly-CSharp-Editor.csproj`.
- [ ] **Paso 4.5: Commit git de Tarea 4**
  - `git commit -m "feat(interaction): implement fixed-pivot angular joystick mechanics without planar translation"`

---

### Task 5: Sincronización Integral de Prefabs, SampleScene y Verificación de Suite Completa

**Files:**
- Modify: [Assets/Prefabs/DirectionLeverConsole.prefab](file:///Users/torres/Documents/UTT/4to/Juegos/Rover-Dive/Assets/Prefabs/DirectionLeverConsole.prefab)
- Modify: [Assets/Prefabs/GearLeverConsole.prefab](file:///Users/torres/Documents/UTT/4to/Juegos/Rover-Dive/Assets/Prefabs/GearLeverConsole.prefab)
- Modify: [Assets/Scenes/SampleScene.unity](file:///Users/torres/Documents/UTT/4to/Juegos/Rover-Dive/Assets/Scenes/SampleScene.unity)
- Test: [Assets/Tests/Editor/SampleSceneHierarchyTests.cs](file:///Users/torres/Documents/UTT/4to/Juegos/Rover-Dive/Assets/Tests/Editor/SampleSceneHierarchyTests.cs)

- [ ] **Paso 5.1: Actualizar los prefabs en disco**
  - Invocar `DirectionLeverBuilder.BuildDirectionLeverPrefab()` y `GearLeverBuilder.BuildGearLeverPrefab()` vía editor/test runner.
- [ ] **Paso 5.2: Sincronizar `SampleScene.unity`**
  - Sincronizar la jerarquía del vehículo, las consolas y el suelo en `SampleScene.unity`.
  - Garantizar que la palanca de marchas guarde el offset `-0.08f` (Neutral) y la palanca de dirección guarde la orientación vertical en reposo.
- [ ] **Paso 5.3: Ejecutar compilación limpia de la solución**
  - `dotnet build Assembly-CSharp.csproj && dotnet build Assembly-CSharp-Editor.csproj`.
- [ ] **Paso 5.4: Ejecutar todas las pruebas unitarias y de integración del proyecto**
  - Verificar que pasan al 100% las suites:
    - `VehicleMovementControllerTests`
    - `VehicleMovementSettingsTests`
    - `DirectionLeverBuilderTests`
    - `DirectionLeverControllerTests`
    - `GearLeverControllerTests`
    - `GearLeverConsoleTests`
    - `CabinInteractableDragTests`
    - `LeverSnapperTests`
    - `SampleSceneHierarchyTests`
- [ ] **Paso 5.5: Commit git de Tarea 5**
  - `git commit -m "feat(scene): update DirectionLeverConsole prefab and synchronize SampleScene with neutral start and fixed-pivot joystick"`
