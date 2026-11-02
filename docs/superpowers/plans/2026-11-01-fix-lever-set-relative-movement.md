# Fix Lever Set Relative Movement Implementation Plan

**Goal:** Hacer que la palanca de cambios (`Moving_Lever`) esté completamente arraigada mecánica, jerárquica y dinámicamente a su consola (`GearLeverConsole`), de modo que mover o rotar el set completo en Unity mantenga la palanca fija en su riel físico sin desplazamientos independientes, y que el arrastre con el ratón responda siempre de manera intuitiva y consistente a lo largo del riel sin importar cómo se oriente o dónde se ubique la consola.

## Tasks

### Task 1: Proyección de Arrastre 3D Invariante y Bloqueo de Transform en `CabinInteractable`
- **Files:** `Assets/Scripts/Interaction/CabinInteractable.cs`, `Assets/Tests/Editor/CabinInteractableDragTests.cs`
- Actualizar `Drag()` en `CabinInteractable.cs` para proyectar el delta del ratón usando la intención 3D en espacio de mundo (`cam.transform.right * mouseDelta.x + (cam.transform.up + cam.transform.forward) * mouseDelta.y`), calculando el producto punto directamente contra el eje del riel en coordenadas de mundo (`worldAxis`).
- En `LateUpdate()` / `Update()` asegurar que la rotación local permanezca rígidamente en `Quaternion.identity` y X/Y en `(0, 0.05)`.
- Actualizar tests unitarios para verificar la nueva proyección de arrastre 3D bajo diferentes rotaciones de consola (0°, 45°, 90°, 180°).

### Task 2: Bloqueo Jerárquico en Edición y Ejecución en `GearLeverConsole`
- **Files:** `Assets/Scripts/Interaction/GearLeverConsole.cs`, `Assets/Tests/Editor/GearLeverConsoleTests.cs`
- Añadir `[ExecuteAlways]` a `GearLeverConsole` para que mantenga a `Moving_Lever` rígidamente anclada tanto en Play Mode como en Edit Mode.
- En `Update()` / `OnValidate()`, asegurar que `movingLever.transform.localRotation = Quaternion.identity`, `localScale = Vector3.one`, y `localPosition` mantenga estrictamente `(SlotLocalAnchor.x, SlotLocalAnchor.y, SlotLocalAnchor.z + offset)`.
- Evitar que cualquier manipulación en Scene View pueda desfasar o rotar la palanca independientemente de la consola.

### Task 3: Consolidación de Prefab, Escena y Generador
- **Files:** `Assets/Scripts/Editor/GearLeverBuilder.cs`, `Assets/Prefabs/GearLeverConsole.prefab`, `Assets/Scenes/SampleScene.unity`
- Actualizar `GearLeverBuilder.cs` para sincronizar las nuevas restricciones y el prefab.
- Regenerar `GearLeverConsole.prefab` y actualizar `SampleScene.unity` asegurando la correcta jerarquía y componentes.
- Ejecutar la suite completa de tests de regresión (18+ tests).
