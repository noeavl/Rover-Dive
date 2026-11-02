# Anclaje Físico y Movimiento Relativo de la Palanca de Marchas Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Anclar rígidamente la lógica de movimiento y la jerarquía de la palanca de cambios (`Moving_Lever`) a las piezas físicas de su consola (`GearLeverConsole`), de modo que mover, rotar o reubicar la consola libremente en la escena mantenga intacta la alineación mecánica en el riel, la selección unificada en el Editor y una interacción de arrastre (drag) 100% intuitiva e invariante a la orientación.

**Architecture:** Se introduce un componente raíz `GearLeverConsole` con el atributo de Unity `[SelectionBase]` para que cualquier clic en el Scene View seleccione la consola completa como una sola unidad física en lugar de piezas individuales sueltas. En `CabinInteractable`, el movimiento local se restringe de forma estricta a un ancla fija del riel (`anchorLocalPosition = (0, 0.05, 0)`), impidiendo que la palanca flote o se desacople en X/Y. El cálculo de arrastre en `Drag()` se actualiza proyectando el eje 3D del riel directamente al espacio de pantalla 2D mediante la cámara activa (`WorldToScreenPoint`), garantizando que mover el ratón a lo largo del riel visible siempre desplace la palanca a lo largo de dicho riel, sin importar la posición o rotación de la consola en la cabina.

**Tech Stack:** Unity 6000.0.83f1, C# 9.0, Universal Render Pipeline (URP), Unity Test Framework (NUnit), Unity Input System.

**Spec:** Documentación de diseño [Movimiento del Vehículo](https://docs.google.com/document/d/1e59i7ZRD4mtCP5Qz7MjZABs743_O4lNqbRkXA1FhrLs/edit?tab=t.bdl88r3awaqn#heading=h.lp565gnuessa) y Criterios de Aceptación de la Historia de Usuario S2-01.

## Global Constraints

- La palanca de aceleración retiene su marcha (R, N, 1, 2, 3) y nunca regresa sola al origen.
- Las 5 posiciones físicas corresponden a los offsets `[-0.16, -0.08, 0.00, 0.08, 0.16]` metros a lo largo del eje local Z.
- Todo movimiento de la palanca debe ser estrictamente local al GameObject `GearLeverConsole`.
- La selección de la consola en el Editor debe ser monolítica mediante `[SelectionBase]`.
- No romper ni alterar los 8 tests unitarios existentes en `Assets/Tests/Editor/`.
- Comentarios y documentación XML en español manteniendo el estándar del proyecto.

## Review Focus

1. **Desplazamiento accidental en Scene View:** Si un diseñador arrastra la palanca en el Scene View, `[SelectionBase]` debe garantizar que se mueve la consola completa y `OnValidate()` debe forzar que la palanca móvil permanezca alineada en el riel local `(0, 0.05, z)`.
2. **Rotación arbitraria de la consola (Yaw/Pitch/Roll):** La proyección en pantalla de `Drag()` debe calcular el vector visual en píxeles usando `WorldToScreenPoint`, funcionando correctamente si la consola está inclinada 15°, girada 90° o montada en cualquier pared.
3. **Cámara en vista rasante o singularidad:** Si el riel apunta casi directamente a la lente de la cámara (longitud proyectada en pantalla menor a un umbral), el sistema debe recurrir suavemente a la componente de profundidad en espacio de cámara (`mouseDelta.y`).
4. **Conservación del offset al pausar o reactivar:** `CurrentOffset` y `CurrentNotch` deben permanecer sincronizados con `anchorLocalPosition` sin derivas numéricas.
5. **Compatibilidad con navegación de cabina (4 paredes):** El cálculo de drag debe funcionar idénticamente sin importar en qué pared (0°, 90°, 180°, 270°) o ángulo de inspección se encuentre `CabinCameraLook`.

---

### Task 1: Anclaje Físico Estricto y Proyección Invariante de Pantalla en `CabinInteractable`

**Files:**
- Modify: `Assets/Scripts/Interaction/CabinInteractable.cs:30-100`
- Create: `Assets/Tests/Editor/CabinInteractableDragTests.cs`

**Interfaces:**
- Consumes: `Camera.WorldToScreenPoint`, `Transform.TransformDirection`, `Vector2.Dot`
- Produces:
  - `public Vector3 AnchorLocalPosition { get; set; }`
  - `public static float CalculateDragPixels(Vector2 mouseDelta, Vector2 screenDirNormalized)`
  - `public static Vector2 ProjectWorldTrackToScreen(Camera cam, Vector3 trackOrigin, Vector3 trackDirection, float sampleDistance = 0.1f)`
  - `public void SetAnchorLocalPosition(Vector3 anchor)`

- [ ] **Step 1: Escribir los tests unitarios en `Assets/Tests/Editor/CabinInteractableDragTests.cs`**
Escribir tests que validen:
1. `CalculateDragPixels` con deltas paralelos, perpendiculares y opuestos.
2. `ProjectWorldTrackToScreen` devuelve la dirección normalizada en pantalla correcta para una cámara orientada hacia +Z y un riel inclinado.
3. El anclaje local `anchorLocalPosition` restringe la posición a `(anchor.x, anchor.y, anchor.z + offset * dragAxis.z)`.

- [ ] **Step 2: Ejecutar los tests para verificar que fallan**
Verificar que `CabinInteractableDragTests` no compila o falla antes de la implementación de las funciones estáticas y el ancla.

- [ ] **Step 3: Implementar el anclaje estricto y la proyección en `CabinInteractable.cs`**
1. Añadir el campo `[SerializeField] private Vector3 anchorLocalPosition = new Vector3(0f, 0.05f, 0f);` con propiedad pública `AnchorLocalPosition`.
2. En `Awake()`, inicializar `startLocalPosition` usando `anchorLocalPosition` (si `anchorLocalPosition` no está configurada, usar la posición local actual menos el eje por el offset).
3. Añadir el método estático `CalculateDragPixels(Vector2 mouseDelta, Vector2 screenDirNormalized)`.
4. Añadir el método estático `ProjectWorldTrackToScreen(Camera cam, Vector3 trackOrigin, Vector3 trackDirection, float sampleDistance = 0.1f)`.
5. En `Drag(Vector2 mouseDelta, Camera cam)`:
   - Obtener el origen del riel en mundo `p0 = transform.position` y la dirección en mundo `worldAxis = (parent != null ? parent.TransformDirection(dragAxis) : dragAxis).normalized`.
   - Proyectar en pantalla mediante `ProjectWorldTrackToScreen(cam, p0, worldAxis)`.
   - Si la magnitud al cuadrado de la proyección en pantalla es suficiente (`> 1e-4f`), usar `CalculateDragPixels(mouseDelta, screenVector.normalized)`.
   - De lo contrario, utilizar la proyección de profundidad de cámara (`mouseDelta.y * Mathf.Sign(camAxis.z)`).
   - Actualizar `transform.localPosition = anchorLocalPosition + dragAxis * offset;`.
6. En `SetOffset(float newOffset)`, actualizar `transform.localPosition = anchorLocalPosition + dragAxis * offset;`.

- [ ] **Step 4: Ejecutar los tests para verificar que pasan**
Verificar que todos los tests de `CabinInteractableDragTests` y los 8 tests existentes (`LeverSnapperTests`, `GearLeverControllerTests`) pasan.

- [ ] **Step 5: Commit de Task 1**
```bash
git add Assets/Scripts/Interaction/CabinInteractable.cs Assets/Tests/Editor/CabinInteractableDragTests.cs
git commit -m "fix(interaction): make CabinInteractable drag projection invariant to orientation and anchor to local slot"
```

---

### Task 2: Componente Raíz `GearLeverConsole` con `[SelectionBase]` y Gizmos en Scene View

**Files:**
- Create: `Assets/Scripts/Interaction/GearLeverConsole.cs`
- Create: `Assets/Tests/Editor/GearLeverConsoleTests.cs`

**Interfaces:**
- Consumes: `CabinInteractable`, `LeverSnapper`
- Produces:
  - `[SelectionBase] public class GearLeverConsole : MonoBehaviour`
  - `public CabinInteractable MovingLever => movingLever;`
  - `public float[] NotchOffsets => notchOffsets;`
  - Gizmos en `OnDrawGizmosSelected()` mostrando el recorrido del riel y las 5 muescas físicas (R, N, 1, 2, 3) con sus nombres en Scene View.
  - Validación en `OnValidate()` que fuerza la alineación estricta de `movingLever` al riel local `(0, 0.05, z)`.

- [ ] **Step 1: Escribir el test en `Assets/Tests/Editor/GearLeverConsoleTests.cs`**
Verificar que:
1. `GearLeverConsole` tiene la clase decorada con `[SelectionBase]`.
2. Las 5 posiciones de muescas corresponden a `[-0.16, -0.08, 0, 0.08, 0.16]`.
3. El ancla local del riel (`SlotLocalAnchor`) devuelve `Vector3(0f, 0.05f, 0f)`.

- [ ] **Step 2: Ejecutar el test para verificar que falla**
Verificar que falla porque `GearLeverConsole` aún no existe.

- [ ] **Step 3: Implementar `GearLeverConsole.cs`**
1. Crear `Assets/Scripts/Interaction/GearLeverConsole.cs` con `[SelectionBase]` y `[DisallowMultipleComponent]`.
2. Exponer referencias a `CabinInteractable movingLever` y las muescas `notchOffsets`.
3. Implementar `OnValidate()` para asegurar que si `movingLever` está asignado o es hijo, su `anchorLocalPosition` esté configurada en `(0f, 0.05f, 0f)` y su posición local X e Y se bloqueen a `0f` y `0.05f` respectivamente.
4. Implementar `OnDrawGizmosSelected()` para dibujar:
   - Línea azul cian que representa el riel físico desde `minOffset` (-0.18) hasta `maxOffset` (+0.18).
   - Esferas y etiquetas para las 5 muescas físicas (R, N, 1, 2, 3) en coordenadas de mundo calculadas con `transform.TransformPoint`.

- [ ] **Step 4: Ejecutar los tests para verificar que pasan**
Verificar que `GearLeverConsoleTests` pasa limpiamente.

- [ ] **Step 5: Commit de Task 2**
```bash
git add Assets/Scripts/Interaction/GearLeverConsole.cs Assets/Tests/Editor/GearLeverConsoleTests.cs
git commit -m "feat(interaction): add GearLeverConsole root component with SelectionBase, slot lock, and gizmos"
```

---

### Task 3: Actualización del Generador `GearLeverBuilder`, Prefab y Escena

**Files:**
- Modify: `Assets/Scripts/Editor/GearLeverBuilder.cs:100-270`
- Modify: `Assets/Prefabs/GearLeverConsole.prefab`
- Modify: `Assets/Scenes/SampleScene.unity`

**Interfaces:**
- Consumes: `GearLeverConsole`, `CabinInteractable`, `LeverSnapper`, `GearLeverController`
- Produces:
  - `GearLeverConsole.prefab` actualizado con el componente raíz `GearLeverConsole` (`[SelectionBase]`), ancla local explícita en `Moving_Lever` y muescas sincronizadas.
  - Instancia en `SampleScene.unity` colocada en la posición y orientación ergonómica de la cabina con la palanca debidamente empotrada en su riel.

- [ ] **Step 1: Actualizar `GearLeverBuilder.cs`**
1. En `BuildConsoleHierarchy()`, añadir el componente `GearLeverConsole` al GameObject raíz `consoleRoot`.
2. Configurar la referencia `movingLever` en el componente `GearLeverConsole`.
3. Configurar `anchorLocalPosition = new Vector3(0f, 0.05f, 0f)` en el `CabinInteractable` de `Moving_Lever`.
4. Asegurar que `Moving_Lever.transform.localPosition` sea exactamente `new Vector3(0f, 0.05f, -0.08f)` (Neutral).

- [ ] **Step 2: Regenerar el Prefab `GearLeverConsole.prefab` y la instancia de escena**
1. Ejecutar la reconstrucción del prefab mediante `GearLeverBuilder.BuildGearLeverPrefab()`.
2. Actualizar la escena `SampleScene.unity` para que `GearLeverConsole` contenga el nuevo componente raíz `GearLeverConsole`, la jerarquía fija y la palanca centrada en su ranura.

- [ ] **Step 3: Ejecutar todos los tests de regresión y verificación**
1. Ejecutar la suite completa de tests (`LeverSnapperTests`, `GearLeverControllerTests`, `CabinInteractableDragTests`, `GearLeverConsoleTests`).
2. Verificar que los 10+ tests pasan al 100%.

- [ ] **Step 4: Commit de Task 3**
```bash
git add Assets/Scripts/Editor/GearLeverBuilder.cs Assets/Prefabs/GearLeverConsole.prefab Assets/Scenes/SampleScene.unity
git commit -m "chore(prefab): regenerate GearLeverConsole prefab and scene instance with root anchoring"
```

---

## Plan Self-Review Checklist

1. **Spec coverage:** El plan aborda directamente la necesidad planteada por el usuario de "arraigar el movimiento a las piezas físicas para que no se rompa al mover la palanca de sitio en Unity".
2. **Step scan:** Cada tarea tiene pasos unívocos con tests concretos, implementación y commit.
3. **Type consistency:** Métodos y nombres consistentes (`AnchorLocalPosition`, `CalculateDragPixels`, `ProjectWorldTrackToScreen`, `GearLeverConsole`).
4. **Review Focus:** Se cubren los 5 modos de fallo (desplazamiento accidental en Scene View, rotaciones arbitrarias, singularidad de cámara, persistencia de offset y navegación por paredes de cabina).
5. **Proportion:** Plan conciso, focalizado y ejecutable sin código superfluo.
