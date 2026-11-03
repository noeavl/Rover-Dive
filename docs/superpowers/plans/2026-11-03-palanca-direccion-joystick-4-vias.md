# Plan de Implementación: Palanca de Dirección Joystick 4-Vías (Visual y Mecánica S2-02)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Transformar la palanca de dirección (`DirectionLeverConsole`) visual y mecánicamente en un joystick direccional de 4 vías con fuelle de goma corrugado tipo acordeón, mango ergonómico curvado con botón superior y badges direccionales cardinales (3 Frente, 1 Derecha, 2 Izquierda, 4 Detrás), con interacción bidireccional por mouse, retención fija de posición y cumplimiento estricto de los 6 escenarios de aceptación de S2-02.

**Architecture:** 
1. **Modelo Visual del Joystick (según imagen de referencia):**
   - Base compacta con fuelle de goma escalonado/acordeón (`Bellows_Boot`) de 4-5 pliegues cónicos concéntricos en material goma oscura mate (`M_Lever_Boot.mat`).
   - Mango ergonómico (`Joystick_Handle`) compuesto por cuello curvado anatómico, cabeza biselada y botón/anillo decorativo superior en plateado (`Button_Accent`).
   - 4 Badges/Marcas cardinales circulares amarillos con numeración y etiquetas (`3 frente`, `1 derecha`, `2 izquierda`, `4 detras`) y flechas direccionales.
   - Pivoteo visual de inclinación ($\pm 20^\circ$) en los ejes X y Z según la dirección activa (Frente: $+Z$, Detrás: $-Z$, Derecha: $+X$, Izquierda: $-X$, Reposo: erguido en el centro).
2. **Mecánica e Interacción Bidireccional:**
   - La palanca se manipula mediante clic y arrastre con mouse sobre el colisionador del joystick.
   - El arrastre 2D proyecta la intención del mouse en los ejes $X$ y $Y$ locales:
     - Arrastre adelante (+Y mouse) $\to$ Muesca 3 (Frente).
     - Arrastre atrás (-Y mouse) $\to$ Muesca 4 (Detrás).
     - Arrastre derecha (+X mouse) $\to$ Muesca 1 (Derecha).
     - Arrastre izquierda (-X mouse) $\to$ Muesca 2 (Izquierda).
     - Zona central / sin arrastre $\to$ Muesca 0 (Reposo / Ninguna).
   - Al soltar el clic, la palanca se fija (snap) en la posición alcanzada, manteniendo visualmente su inclinación y conservando su estado en `DirectionLeverController.CurrentDirection`.
3. **Integración con Locomoción del Vehículo (S2-02):**
   - El vehículo responde en tiempo real a la combinación de Marcha (Aceleración) y Dirección:
     - Escenario 1: Marcha 2 + Frente (3) $\to$ Avance continuo en $+Z$ local a velocidad nominal ($5.0\text{ m/s}$).
     - Escenario 2: Marcha 2 + Derecha (1) $\to$ Giro sobre eje $Y$ a la derecha ($+45^\circ/\text{s}$) sin avance ni deriva.
     - Escenario 3: Marcha 2 + Izquierda (2) $\to$ Giro sobre eje $Y$ a la izquierda ($-45^\circ/\text{s}$) sin avance ni deriva.
     - Escenario 4: Marcha 2 + Detrás (4) $\to$ Retroceso continuo en $-Z$ local a velocidad nominal ($-5.0\text{ m/s}$).
     - Escenario 5: Marcha N $\to$ Inmóvil con cualquier posición de dirección.
     - Escenario 6: Marcha R $\to$ Retroceso inmediato en $-Z$ ($-3.0\text{ m/s}$) ignorando la palanca de dirección.
   - Control de tanque estricto: Cero strafe lateral en $X$, cero giros con avance simultáneo.

**Tech Stack:** Unity 6 (6000.0.83f1), C# (.NET Standard 2.1), Universal Render Pipeline (URP), Unity Physics (`Rigidbody`, `BoxCollider`, `PhysicsMaterial`), NUnit / EditMode Tests.

**Spec:** `Rover_Dive_compress.docx` (Sección 16.8.2 «Movimiento del Vehículo», diagrama de la palanca de dirección con 4 flechas y círculos 1 a 4, y Criterios de Aceptación S2-02).

---

## Global Constraints

- **Fidelidad Visual:** El prefab `DirectionLeverConsole` debe reflejar la ilustración provista: fuelle de goma corrugado tipo acordeón en la base, mango de joystick curvado ergonómico con botón superior y esquema cardinal de 4 posiciones claramente identificadas (3 Frente, 4 Detrás, 1 Derecha, 2 Izquierda).
- **Control Exclusivo en Cabina:** La manipulación se realiza 100% mediante mouse (clic y arrastre) sobre la palanca en el espacio 3D de la cabina, sin comandos de teclado.
- **Fijación de Posición:** La palanca permanece físicamente en la posición alcanzada al soltar el botón del mouse (no regresa automáticamente al centro a menos que se arrastre al centro).
- **Prioridad Absoluta de Marcha R:** En Marcha R el vehículo siempre retrocede en $-Z$ sin importar la posición de la palanca de dirección.
- **Bloqueo Total en Marcha N:** En Marcha N el vehículo permanece completamente inmóvil, ignorando cualquier orden de la palanca de dirección.
- **Estándares del Repositorio:** C# en Unity 6 URP, documentación XML en español, aserciones en español, 0 errores y 0 advertencias en `Assembly-CSharp.csproj` y `Assembly-CSharp-Editor.csproj`.

---

## Review Focus

1. **Alineación Visual con la Foto de Referencia:** El prefab debe contar con los pliegues de acordeón de goma (`Bellows_Boot`), el vástago curvado ergonómico (`Joystick_Handle`) y las etiquetas/marcas cardinales (3, 1, 2, 4) con sus flechas.
2. **Inclinación Mecánica:** Al fijarse en Frente (3), la palanca debe inclinarse visiblemente hacia adelante; en Detrás (4) hacia atrás; en Derecha (1) hacia la derecha; en Izquierda (2) hacia la izquierda; y en Reposo (0) mantenerse erguida en el centro.
3. **Mapeo Intuitivo del Arrastre:** Mover el mouse hacia arriba (+Y) debe activar Frente (3); mover hacia abajo (-Y) debe activar Detrás (4); mover a la derecha (+X) debe activar Derecha (1); mover a la izquierda (-X) debe activar Izquierda (2).
4. **Cumplimiento de los 6 Escenarios de Aceptación:** Validación matemática y física de los 6 escenarios (Avance, Giro Der, Giro Izq, Retroceso normal, Neutral y Reversa de emergencia).
5. **Estabilidad Física:** Sin atascos por fricción, sin deslizamiento parásito en $X$ (control de tanque), preservación de la gravedad en $Y$.

---

## Plan de Tareas

### Task 1: Componente de Control Joystick 4-Vías con Inclinación Física (`DirectionLeverController` y `CabinInteractable`)

**Files:**
- Modify: `Assets/Scripts/Interaction/DirectionLeverController.cs`
- Modify: `Assets/Scripts/Interaction/CabinInteractable.cs`
- Modify: `Assets/Scripts/Interaction/LeverSnapper.cs`
- Modify: `Assets/Tests/Editor/DirectionLeverControllerTests.cs`

**Interfaces:**
- `DirectionLeverController`:
  - `DireccionPalanca CurrentDirection { get; }` (0=Ninguna, 1=Derecha, 2=Izquierda, 3=Frente, 4=Detras)
  - `event Action<DireccionPalanca> OnDirectionChanged`
  - `void SetDirection(DireccionPalanca direction)`
  - `Vector2 GetTargetOffsetForDirection(DireccionPalanca direction)`
  - `Quaternion GetTargetTiltForDirection(DireccionPalanca direction)`
  - Control de inclinación visual/angular en el transform del vástago (`Moving_Direction_Lever`):
    - Frente (3): Inclinación hacia $+Z$ ($+20^\circ$ en X o offset local)
    - Detrás (4): Inclinación hacia $-Z$ ($-20^\circ$ en X o offset local)
    - Derecha (1): Inclinación hacia $+X$ ($-20^\circ$ en Z o offset local)
    - Izquierda (2): Inclinación hacia $-X$ ($+20^\circ$ en Z o offset local)
    - Ninguna (0): Rotación neutra `Quaternion.identity` y offset `Vector2.zero`
- `CabinInteractable`:
  - Soporte de arrastre 2D cardinal en plano ($X$ / $Y$).
- `LeverSnapper`:
  - Soporte de encaje en muescas cardinales 2D `(0, 0)`, `(0.08, 0)`, `(-0.08, 0)`, `(0, 0.08)`, `(0, -0.08)`.

- [ ] **Step 1: Escribir pruebas unitarias en `DirectionLeverControllerTests.cs` para el encaje 4-vías, cálculo de inclinación visual y cambio de muescas**
- [ ] **Step 2: Ejecutar `dotnet build Assembly-CSharp-Editor.csproj` y verificar fallos esperados**
- [ ] **Step 3: Implementar la lógica de inclinación física, arrastre cardinal y fijación en `DirectionLeverController.cs` y componentes asociados**
- [ ] **Step 4: Ejecutar pruebas unitarias de `DirectionLeverControllerTests` y verificar 100% aprobadas**
- [ ] **Step 5: Commitear cambios de la Tarea 1**

---

### Task 2: Generador Visual del Joystick y Prefab de Dirección (`DirectionLeverBuilder`)

**Files:**
- Modify: `Assets/Scripts/Editor/DirectionLeverBuilder.cs`
- Modify: `Assets/Tests/Editor/DirectionLeverBuilderTests.cs`
- Create: `Assets/Materials/Lever/M_Lever_Boot.mat` (Material goma mate oscura)
- Create: `Assets/Materials/Lever/M_Lever_YellowBadge.mat` (Material amarillo para badges 1, 2, 3, 4)
- Create: `Assets/Materials/Lever/T_Direction_Badges.png` (Textura con badges 1, 2, 3, 4, flechas y textos frente, derecha, detras, izquierda)
- Create: `Assets/Materials/Lever/T_Direction_Badges.png.meta`
- Modify: `Assets/Prefabs/DirectionLeverConsole.prefab`

**Interfaces:**
- `DirectionLeverBuilder`:
  - `BuildDirectionLeverHierarchy()`:
    - Base de consola `Base_Housing` adaptada con bisel curvo.
    - Fuelle de goma escalonado `Bellows_Boot` con 4 pliegues concéntricos apilados con reducción cónica.
    - Vástago y mango ergonómico `Joystick_Lever` con cuello curvado hacia el operador, empuñadura anatómica, cabeza biselada y botón superior plateado (`Button_Accent`).
    - 4 Badges/Indicadores cardinales amarillos con numeración clara y flechas:
      - `Badge_3_Frente` en $+Z$ con label "3 frente"
      - `Badge_4_Detras` en $-Z$ con label "4 detras"
      - `Badge_1_Derecha` en $+X$ con label "1 derecha"
      - `Badge_2_Izquierda` en $-X$ con label "2 izquierda"
    - Colisionador `BoxCollider` envolvente optimizado sobre el cabezal del joystick para facilitar el clic y arrastre con mouse.
  - `BuildDirectionLeverPrefab()`: Regenera y guarda el prefab modular en `Assets/Prefabs/DirectionLeverConsole.prefab`.

- [ ] **Step 1: Escribir pruebas unitarias en `DirectionLeverBuilderTests.cs` verificando la presencia del fuelle `Bellows_Boot`, mango ergonómico con botón, los 4 badges cardinales y el colisionador**
- [ ] **Step 2: Ejecutar compilación y comprobar fallos esperados**
- [ ] **Step 3: Implementar la construcción geométrica del fuelle de goma, el mango anatómico y las marcas direccionales en `DirectionLeverBuilder.cs`**
- [ ] **Step 4: Regenerar el prefab `DirectionLeverConsole.prefab`**
- [ ] **Step 5: Ejecutar pruebas de `DirectionLeverBuilderTests` y validar 100% aprobadas**
- [ ] **Step 6: Commitear cambios de la Tarea 2**

---

### Task 3: Verificación del Modelo Motriz y los 6 Escenarios de Aceptación en `VehicleMovementController`

**Files:**
- Modify: `Assets/Scripts/Vehicle/VehicleMovementController.cs`
- Modify: `Assets/Scripts/Vehicle/VehicleMovementSettings.cs`
- Modify: `Assets/Tests/Editor/VehicleMovementControllerTests.cs`

**Interfaces:**
- `VehicleMovementController`:
  - Verificación y garantía de los 6 escenarios de la especificación:
    - Escenario 1 (Avance): Marcha 2 + Frente (3) $\to$ Avance continuo en $+Z$ local ($5.0\text{ m/s}$).
    - Escenario 2 (Giro Derecha): Marcha 2 + Derecha (1) $\to$ Rotación en $Y$ derecha ($+45^\circ/\text{s}$), avance 0.
    - Escenario 3 (Giro Izquierda): Marcha 2 + Izquierda (2) $\to$ Rotación en $Y$ izquierda ($-45^\circ/\text{s}$), avance 0.
    - Escenario 4 (Retroceso Normal): Marcha 2 + Detrás (4) $\to$ Retroceso continuo en $-Z$ local ($-5.0\text{ m/s}$).
    - Escenario 5 (Neutral): Marcha N + cualquier dirección $\to$ Inmóvil total ($0\text{ m/s}$, $0^\circ/\text{s}$).
    - Escenario 6 (Marcha Reversa): Marcha R $\to$ Retroceso inmediato en $-Z$ ($-3.0\text{ m/s}$), ignora palanca de dirección.
  - Supresión total de strafe en $X$ (regla de control de tanque).

- [ ] **Step 1: Escribir pruebas unitarias en `VehicleMovementControllerTests.cs` cubriendo explícitamente los 6 escenarios de aceptación con nombres coincidentes**
- [ ] **Step 2: Ejecutar compilación y validar ejecución**
- [ ] **Step 3: Refinar cualquier ajuste necesario en la respuesta física para asegurar que los 6 escenarios pasen de forma determinista**
- [ ] **Step 4: Ejecutar la suite completa de `VehicleMovementControllerTests` confirmando 100% de éxito**
- [ ] **Step 5: Commitear cambios de la Tarea 3**

---

### Task 4: Sincronización en `SampleScene.unity` y Verificación Integral E2E

**Files:**
- Modify: `Assets/Scenes/SampleScene.unity`
- Modify: `Assets/Tests/Editor/SampleSceneHierarchyTests.cs`

**Interfaces:**
- `DirectionLeverBuilder.SynchronizeSampleScene()`:
  - Actualiza la instancia de `DirectionLeverConsole` en la cabina de `SampleScene.unity` con el nuevo prefab visual y componentes de joystick.
  - Verifica que `Rover_Vehicle` mantenga conectado `PM_Rover_Vehicle.physicMaterial`, la consola de marchas y la nueva consola de dirección joystick.

- [ ] **Step 1: Actualizar pruebas de integración en `SampleSceneHierarchyTests.cs` validando la presencia del nuevo prefab con fuelle, badges y respuesta física en escena**
- [ ] **Step 2: Sincronizar y persistir `SampleScene.unity` con la instancia renovada del joystick**
- [ ] **Step 3: Compilar proyectos con `dotnet build` asegurando 0 errores y 0 advertencias**
- [ ] **Step 4: Ejecutar suite de pruebas completa en el Unity Editor**
- [ ] **Step 5: Commitear cambios de la Tarea 4**
