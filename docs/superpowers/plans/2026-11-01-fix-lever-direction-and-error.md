# Plan de Corrección: Dirección de Palanca, 5 Posiciones y MissingComponentException

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Solucionar el `MissingComponentException` en `CabinTestRig.cs`, corregir la fórmula de proyección de arrastre en `CabinInteractable.cs` para que el movimiento del mouse hacia adelante/arriba desplace la palanca hacia las marchas superiores (`1, 2, 3`) y hacia abajo hacia `N, R`, reparar las transformaciones corruptas en `SampleScene.unity`, y garantizar que las 5 posiciones (`3, 2, 1, N, R`) sean claramente visibles e interactuables.

---

## Global Constraints

- Preservar las interfaces existentes de `CabinInteractable`, `LeverSnapper` y `GearLeverController`.
- Comentarios y documentación XML en español manteniendo el estilo del proyecto.
- Cero errores de compilación y 100% de pruebas unitarias pasando.
- No agregar paquetes externos innecesarios.

---

## Task 1 — Corrección de `CabinTestRig.cs` (MissingComponentException)

### Files
- Modify: `Assets/Scripts/Debug/CabinTestRig.cs`

### Interfaces
- `CabinTestRig.Build()` resuelve `interactMat` usando `GetComponentInChildren<Renderer>()` con verificación de nulidad de Unity (`!= null`), evitando el operador `?.` sobre referencias de componentes de Unity.

---

- [ ] **Step 1: Modificar `CabinTestRig.cs`**
  Reemplazar:
  ```csharp
  Material interactMat = template.GetComponent<Renderer>()?.sharedMaterial 
      ?? template.GetComponentInChildren<Renderer>()?.sharedMaterial;
  ```
  Por:
  ```csharp
  Renderer rend = template.GetComponent<Renderer>();
  if (rend == null)
      rend = template.GetComponentInChildren<Renderer>();
  Material interactMat = rend != null ? rend.sharedMaterial : null;
  ```

- [ ] **Step 2: Verificar compilación y pruebas unitarias**
  Compilar ensamblados y verificar 0 errores.

- [ ] **Step 3: Commit**
  ```bash
  git add Assets/Scripts/Debug/CabinTestRig.cs
  git commit -m "fix(S2-01): resolve MissingComponentException in CabinTestRig with safe Unity null check"
  ```

---

## Task 2 — Corrección de Arrastre en `CabinInteractable.cs`

### Files
- Modify: `Assets/Scripts/Interaction/CabinInteractable.cs`

### Interfaces
- `CabinInteractable.Drag(Vector2 mouseDelta, Camera cam)`:
  - Mapea el eje de arrastre al espacio de cámara: `camAxis = cam.transform.InverseTransformDirection(worldAxis)`.
  - Cuando el eje tiene componente en profundidad (`camAxis.z`), el mouse vertical `mouseDelta.y` controla el avance hacia adelante/arriba y retroceso hacia atrás/abajo.

---

- [ ] **Step 1: Modificar `CabinInteractable.Drag()`**
  Actualizar el método `Drag` en `CabinInteractable.cs`:
  ```csharp
  public void Drag(Vector2 mouseDelta, Camera cam)
  {
      Transform parent = transform.parent;
      Vector3 worldAxis = parent != null ? parent.TransformDirection(dragAxis) : dragAxis;

      Vector3 camAxis = cam.transform.InverseTransformDirection(worldAxis);

      Vector2 screenDir;
      if (Mathf.Abs(camAxis.z) > Mathf.Abs(camAxis.y))
      {
          screenDir = new Vector2(camAxis.x, Mathf.Sign(camAxis.z) * Mathf.Abs(camAxis.z) + camAxis.y);
      }
      else
      {
          screenDir = new Vector2(camAxis.x, camAxis.y);
      }

      if (screenDir.sqrMagnitude < 1e-6f)
          return;

      float pixels = Vector2.Dot(mouseDelta, screenDir.normalized);
      offset = Mathf.Clamp(offset + pixels * dragSensitivity, minOffset, maxOffset);
      transform.localPosition = startLocalPosition + dragAxis * offset;
  }
  ```

- [ ] **Step 2: Verificar compilación y pruebas unitarias**
  Ejecutar `LeverSnapperTests` y `GearLeverControllerTests` para asegurar 8/8 pruebas pasando.

- [ ] **Step 3: Commit**
  ```bash
  git add Assets/Scripts/Interaction/CabinInteractable.cs
  git commit -m "fix(S2-01): correct depth drag projection in CabinInteractable for intuitive forward/back movement"
  ```

---

## Task 3 — Textura de Etiquetas de Marchas y Alineación de Escena

### Files
- Create: `Assets/Materials/Lever/T_GearLever_Labels.png` (Textura con etiquetas nítidas R, N, 1, 2, 3 y marcas de posición)
- Modify: `Assets/Materials/Lever/M_Lever_Labels.mat` (Asignar `_BaseMap` a `T_GearLever_Labels.png`)
- Modify: `Assets/Scripts/Editor/GearLeverBuilder.cs` (Alinear jerarquía, aplicar panel con textura limpia de marchas)
- Modify: `Assets/Prefabs/GearLeverConsole.prefab`
- Modify: `Assets/Scenes/SampleScene.unity`

---

- [ ] **Step 1: Generar textura de etiquetas `T_GearLever_Labels.png`**
  Crear textura de alta resolución con fondo oscuro y marcas blancas nítidas con los textos `3`, `2`, `1`, `N`, `R` posicionados a lo largo del panel.
  Asignar a `M_Lever_Labels.mat` como `_BaseMap`.

- [ ] **Step 2: Actualizar `GearLeverBuilder.cs`**
  Asegurar que todas las piezas (`Base_Housing`, `Slot_Recess`, `Bezel_Top`, `Markings_Panel`, `Moving_Lever`) tengan rotación local `(0, 0, 0)` y posiciones correctas.
  El panel de marcas muestra la textura de etiquetas alineada con las 5 muescas (`R: -0.16, N: -0.08, 1: 0.0, 2: 0.08, 3: 0.16`).

- [ ] **Step 3: Actualizar Prefab y `SampleScene.unity`**
  Regenerar `GearLeverConsole.prefab` y actualizar la instancia en `SampleScene.unity` eliminando cualquier transformación rotada residual.

- [ ] **Step 4: Verificar integridad y pruebas unitarias**
  Validar YAML de escena y prefab, verificar 8/8 pruebas unitarias pasando.

- [ ] **Step 5: Commit**
  ```bash
  git add Assets/Materials/Lever Assets/Scripts/Editor/GearLeverBuilder.cs Assets/Prefabs Assets/Scenes/SampleScene.unity
  git commit -m "fix(S2-01): align gear lever console geometry and add crisp gear markings texture"
  ```
