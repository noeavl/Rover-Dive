# Fix Gear Lever Drag Direction, 5-Gear Snapping, and CabinTestRig MissingComponentException — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 
1. Fix `MissingComponentException: There is no 'Renderer' attached to the "Moving_Lever" game object` in `CabinTestRig.cs`.
2. Fix the inverted/incorrect drag direction of the gear lever so pushing mouse up/forward advances to higher gears (1, 2, 3) and pulling mouse down/backward shifts down (N, R).
3. Restore clean, uncorrupted transforms on all 3D console components in `SampleScene.unity` and verify seamless snapping across all 5 gear positions (R, N, 1, 2, 3) with corresponding engine audio transitions.

**Root Causes Identified:**
1. `CabinTestRig.cs:27` uses `template.GetComponent<Renderer>()?.sharedMaterial`. In Unity, `template` is `Moving_Lever` which has no `Renderer` on its root. C# null-conditional `?.` bypasses Unity's overloaded `== null` operator and attempts to invoke `get_sharedMaterial()` on a null native pointer, triggering `MissingComponentException`.
2. `GearLeverConsole` in `SampleScene.unity` has rotation `(15, 0, 0)`. In Unity's coordinate system, `+15°` tilts the console down and away into the floor. In perspective projection, moving forward along the down-sloping axis causes screen Y to decrease (`b.y < a.y`), inverting mouse input (mouse up moved lever down into Reverse; mouse down moved lever up). Inverting console pitch to `-15°` tilts the console face up towards the driver, making screen projection strictly positive (+323 px) so mouse up moves forward to 1, 2, 3.
3. Commit `8047f69` inadvertently saved corrupted local positions and 53.491° Euler rotations on `Moving_Lever` children (`Lever_Shaft`, `Grip_Main`, `Cap_Left`, `Cap_Right`, `Position_Pointer`), causing the shaft and pointer to be detached ~0.5m behind the handle.

**Tech Stack:** Unity 6 LTS, Universal Render Pipeline (URP), C# 9, NUnit.

---

## Global Constraints

- Do not alter existing public APIs of `CabinInteractable`, `LeverSnapper`, or `CabinAudioController`.
- Preserve existing 8/8 passing EditMode unit tests.
- Spanish XML documentation comments.
- Keep `GearLeverConsole.prefab` synchronized with the scene instance.

---

## Task 1 — Fix `CabinTestRig.cs` MissingComponentException & Add `invertDrag` Toggle in `CabinInteractable.cs`

### Files

- Modify: `Assets/Scripts/Debug/CabinTestRig.cs`
- Modify: `Assets/Scripts/Interaction/CabinInteractable.cs`

### Interfaces

- `CabinTestRig.Build()`:
  - Safely extracts `Renderer` using `GetComponentInChildren<Renderer>()` with Unity null equality:
    ```csharp
    Renderer rend = template.GetComponentInChildren<Renderer>();
    Material interactMat = (rend != null) ? rend.sharedMaterial : null;
    ```
- `CabinInteractable`:
  - Add `[Tooltip("Invierte la dirección del arrastre respecto al eje proyectado.")]`
  - `[SerializeField] private bool invertDrag = false;`
  - In `Drag(...)`:
    ```csharp
    float pixels = Vector2.Dot(mouseDelta, screenAxis.normalized) * (invertDrag ? -1f : 1f);
    ```

---

- [ ] **Step 1: Update `CabinTestRig.cs`**

  Replace lines 27-28 in `Assets/Scripts/Debug/CabinTestRig.cs`:
  ```csharp
  Renderer rend = template.GetComponentInChildren<Renderer>();
  Material interactMat = (rend != null) ? rend.sharedMaterial : null;
  ```
  Ensure `Spawn()` also retains its null guard:
  ```csharp
  if (mat != null)
      go.GetComponent<Renderer>().sharedMaterial = mat;
  ```

- [ ] **Step 2: Add `invertDrag` in `CabinInteractable.cs`**

  Add field in `CabinInteractable.cs`:
  ```csharp
  [Tooltip("Invierte el sentido del arrastre respecto al eje proyectado en pantalla.")]
  [SerializeField] private bool invertDrag = false;
  ```
  And public property:
  ```csharp
  public bool InvertDrag
  {
      get => invertDrag;
      set => invertDrag = value;
  }
  ```
  And in `Drag(...)`:
  ```csharp
  float pixels = Vector2.Dot(mouseDelta, screenAxis.normalized);
  if (invertDrag) pixels = -pixels;
  offset = Mathf.Clamp(offset + pixels * dragSensitivity, minOffset, maxOffset);
  transform.localPosition = startLocalPosition + dragAxis * offset;
  ```

- [ ] **Step 3: Compile & verify tests**

  Run Roslyn compiler and test runner: verify 8/8 tests pass with 0 errors.

- [ ] **Step 4: Commit**

  ```bash
  git add Assets/Scripts/Debug/CabinTestRig.cs Assets/Scripts/Interaction/CabinInteractable.cs
  git commit -m "fix(S2-01): resolve MissingComponentException in CabinTestRig and add invertDrag to CabinInteractable"
  ```

---

## Task 2 — Correct Console Pitch Angle & Restore Clean Transforms in `SampleScene.unity` and `GearLeverBuilder.cs`

### Files

- Modify: `Assets/Scripts/Editor/GearLeverBuilder.cs`
- Modify: `Assets/Scenes/SampleScene.unity`
- Modify: `Assets/Prefabs/GearLeverConsole.prefab`

### Specifications

1. **`GearLeverConsole` Root Rotation**:
   - Change from `Euler: (15, 0, 0)` to `Euler: (-15, 0, 0)` (`quaternion: {-0.13052619, 0, 0, 0.9914449}`).
   - Faces the console top plate ergonomically towards the driver's eyes at `PlayerSeat` `(0, 1, -10)`.
   - Projections along `worldAxis` (`Vector3.forward`) project with positive Y (+323 px per meter), so mouse forward/up slides the lever forward towards gears 1, 2, 3, and mouse backward/down slides back to N, R.
2. **`Moving_Lever` Child Transforms**:
   - `Lever_Shaft`: reset `localPosition = (0, 0.045, 0)`, `localRotation = (0, 0, 0, 1)` (identity).
   - `Lever_Handle`: `localPosition = (0, 0.10, 0)`, `localRotation = (0, 0, 0, 1)` (identity).
     - `Grip_Main`: `localPosition = (0, 0, 0)`, `localRotation = (0, 0, 0.7071068, 0.7071068)` (`Euler: 0, 0, 90`).
     - `Cap_Left`: `localPosition = (-0.065, 0, 0)`, `localRotation = (0, 0, 0.7071068, 0.7071068)` (`Euler: 0, 0, 90`).
     - `Cap_Right`: `localPosition = (0.065, 0, 0)`, `localRotation = (0, 0, 0.7071068, 0.7071068)` (`Euler: 0, 0, 90`).
   - `Position_Pointer`: `localPosition = (-0.025, 0.005, 0)`, `localRotation = (0, 0, 0, 1)` (identity).
   - `Base_Housing`, `Bezel_Top` plates, `Slot_Recess`, and `Markings_Panel`: ensure clean un-rotated local transforms matching `GearLeverBuilder.cs`.

---

- [ ] **Step 1: Update `GearLeverBuilder.cs`**

  In `GearLeverBuilder.cs`:
  Update `instance.transform.rotation = Quaternion.Euler(-15f, 0f, 0f);` at line 89.

- [ ] **Step 2: Update `SampleScene.unity` and `GearLeverConsole.prefab`**

  Apply the clean, uncorrupted transforms to all child GameObjects in `SampleScene.unity` and `GearLeverConsole.prefab`.
  Set `GearLeverConsole` rotation to `{-0.13052619, 0, 0, 0.9914449}` (`Euler: -15, 0, 0`).
  Validate YAML integrity (zero dangling fileIDs, reciprocal transform links).

- [ ] **Step 3: Verification**

  - Run `verify_scene.py` to ensure 100% reciprocal transforms and valid references.
  - Run test runner: verify 8/8 tests pass.

- [ ] **Step 4: Commit**

  ```bash
  git add Assets/Scripts/Editor/GearLeverBuilder.cs Assets/Scenes/SampleScene.unity Assets/Prefabs/GearLeverConsole.prefab
  git commit -m "fix(S2-01): correct console inclination to -15 deg and restore clean lever child transforms"
  ```

---

## Verification Plan

### Automated Tests

- `LeverSnapperTests.cs` (5 tests):
  - `PicksLowestOnExactMiddle`
  - `PicksNearestAbove`
  - `PicksNearestBelow`
  - `PicksExactMatch`
  - `ReturnsZeroOnNullOrEmpty`
- `GearLeverControllerTests.cs` (3 tests):
  - `MapsNotchesToMarchaCorrectly` (0->Reversa, 1->N, 2->Uno, 3->Dos, 4->Tres)
  - `ClampsNegativeIndexToReversa`
  - `ClampsHighIndexToTres`

Expected: 8/8 tests PASS.

### Manual Verification in Play Mode

| Step | Action | Expected Result |
|---|---|---|
| 1 | Enter Play Mode | Console displays with zero errors in the Unity Console (no `MissingComponentException`). |
| 2 | Visual Inspection | The T-grip handle, cylindrical caps, rectangular shaft, and pointer needle are fully connected as a single solid lever assembly emerging from the slot. The console is tilted up 15° facing the player. |
| 3 | Hover Reticle | Reticle aims at handle -> entire lever assembly glows with cyan emission highlight. |
| 4 | Drag Forward (Mouse Up) | Lever moves smoothly forward towards 1, 2, 3. Pointer slides next to the tick marks. |
| 5 | Snap to Gear 3 | Release near tick 3 -> snaps to notch 4 (`+0.16m`), pointer aligns with `3`, engine sound plays. |
| 6 | Drag Backward (Mouse Down) | Lever moves smoothly back towards N, R. |
| 7 | Snap to Neutral | Release near tick N -> snaps to notch 1 (`-0.08m`), pointer aligns with `N`, engine sound stops. |
| 8 | Snap to Reverse | Drag back to R and release -> snaps to notch 0 (`-0.16m`), pointer aligns with `R`, engine sound plays. |
