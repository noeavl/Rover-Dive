# Modo No-Clip del Vehículo — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A Ctrl+Shift+N toggle that lets the player fly `Rover_Vehicle` freely through the level (no collisions, cabin walls and screens hidden, energy/oxygen drain paused), and restores normal vehicle physics cleanly on exit.

**Architecture:** One new `VehicleNoClipController` on `Rover_Vehicle` owns the mode. It flips execution-state flags on the existing controllers (movement, camera, terrain guard, energy, oxygen) instead of disabling components, so power/shutdown logic keeps working. Flight moves a kinematic Rigidbody; exit restores the snapshot and depenetrates before re-enabling the collider.

**Tech Stack:** Unity 6000.0.83f1, new Input System (`UnityEngine.InputSystem`), NUnit EditMode tests.

**Spec:** This conversation (plan approved by the user): hide walls + screens, pause energy + oxygen, keep vehicle upright, toggle Ctrl+Shift+N, fly WASD + mouse + Space/Ctrl.

## Global Constraints

- Unity 6000.0.83f1; new Input System only (`Keyboard.current`, `Mouse.current`).
- No serialized execution state: mode flags are runtime-only, like `PropulsionEnabled` / `ManualActionsOnly`.
- Vehicle stays upright (yaw only); pitch is applied to the camera locally.
- Existing public APIs and test style must be preserved.

## Review Focus

- Exiting while the vehicle overlaps terrain/walls → must depenetrate or fall back to the last safe pose, never explode.
- Entering with energy 0 or a destroyed vehicle → must not resurrect or crash.
- Cabin rebuilt on scene reload (`CabinTestRig`) → hidden-renderer list must be re-collected on each entry.
- Child colliders (sensor screens) must be disabled too, not just the root BoxCollider.
- Residual velocity must be zero on exit so physics does not lurch.

---

### Task 1: Execution-state flags on existing controllers

**Files:**
- Modify: `Assets/Scripts/Vehicle/VehicleMovementController.cs`
- Modify: `Assets/Scripts/Camera/CabinCameraLook.cs`
- Modify: `Assets/Scripts/Vehicle/VehicleEnergyController.cs`
- Modify: `Assets/Scripts/Vehicle/VehicleOxygenController.cs`
- Modify: `Assets/Scripts/Terrain/VehicleTerrainGuard.cs`
- Test: `Assets/Tests/Editor/VehicleNoClipControllerTests.cs`

**Interfaces (Produces):**
- `VehicleMovementController.ExternalControlActive { get; set; }`
- `CabinCameraLook.NoClipActive { get; set; }`, `CabinCameraLook.ResetToWallPose()`
- `VehicleEnergyController.ConsumptionPaused { get; set; }`
- `VehicleOxygenController.ConsumptionPaused { get; set; }`
- `VehicleTerrainGuard.Suspended { get; set; }`

- [ ] **Step 1: Write failing tests** for each flag (movement skips step, energy/oxygen skip drain, guard skips classify, camera reset pose).
- [ ] **Step 2: Run tests, verify fail.**
- [ ] **Step 3: Add the flags and guards.**
- [ ] **Step 4: Run tests, verify pass.**
- [ ] **Step 5: Commit.**

### Task 2: VehicleNoClipController (enter/exit + flight)

**Files:**
- Create: `Assets/Scripts/Vehicle/VehicleNoClipController.cs`
- Test: `Assets/Tests/Editor/VehicleNoClipControllerTests.cs`

**Interfaces (Consumes):** Task 1 flags.
**Produces:** `VehicleNoClipController.IsActive`, `EnterNoClip()`, `ExitNoClip()`, `ToggleNoClip()`.

- [ ] **Step 1: Write failing tests** for enter/exit state transitions, wall/screen hide, consumption pause, zero residual velocity.
- [ ] **Step 2: Run, verify fail.**
- [ ] **Step 3: Implement controller.**
- [ ] **Step 4: Run, verify pass.**
- [ ] **Step 5: Commit.**