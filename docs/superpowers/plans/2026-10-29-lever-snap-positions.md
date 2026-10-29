# Lever Snap Positions — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add snap-position logic to the two cabin levers (Acceleration/Gear: N, R, 1, 2, 3 — Steering/Direction: 1, 2, 3, 4) so that on mouse-release the lever locks to the nearest notch and the system records which position is active.

**Architecture:** A new `LeverSnapper` component sits beside the existing `CabinInteractable`. On drag-end (called from `CabinCameraLook`) it reads the lever's current `offset`, selects the nearest notch, snaps `localPosition` to that notch, and fires a C# event. A second new script, `GearLeverController`, listens to the Acceleration-lever's event and calls the existing `CabinAudioController.SetMarcha`. Notch positions are data-driven via a serialized `float[]` so both lever types share one component.

**Tech Stack:** Unity 6 LTS, URP, C# 9, `com.unity.inputsystem@1.19.0` (already installed). No new packages required.

**Spec:** `Rover_Dive_compress.docx` — Historia de Usuario S2-01 (lever retention + state registration).

## Global Constraints

- No vehicle movement or energy consumption in this task (explicitly out-of-scope).
- New scripts live under `Assets/Scripts/Interaction/` (mirrors existing `CabinInteractable.cs` location).
- `Marcha` enum already declared in `CabinAudioController.cs`; do not re-declare it.
- Follow the existing comment/docstring style in Spanish for public API and headers.
- No new Unity packages; no DOTS/ECS for this feature.
- Unity Input System already used by `CabinCameraLook` — no direct Input API usage in new scripts.

## Review Focus

1. **Mouse-release when lever is exactly between two equal-distance notches** — the lower-index notch wins (since the loop returns first minimum; tie-breaking documented in the method).
2. **`CabinInteractable.offset` is private** — `LeverSnapper.SnapOnRelease()` reads it via `CabinInteractable.CurrentOffset` (a new `public float` getter defined in Task 1); if the getter is missing the snapper silently snaps to notch 0 each time.
3. **Lever dragged past `maxOffset`** — `CabinInteractable.Drag()` already clamps `offset` to `[minOffset, maxOffset]`; the snapper always sees a clamped value, so notch arrays must cover the full `[minOffset, maxOffset]` range.
4. **`GearLeverController` wired to wrong lever** (e.g. Steering lever) — `SetMarcha` would be called with steering positions. Since the inspector wiring is manual, the verification plan includes a Play-mode smoke test before commit.
5. **`OnLeverChanged` event not unsubscribed** — `GearLeverController` subscribes in `OnEnable` and must unsubscribe in `OnDisable` to prevent memory leaks if the AudioManager is destroyed first.

---

## Task 1 — `LeverSnapper` component + `CurrentOffset` / `DragAxis` getters

### Files

- Modify: `Assets/Scripts/Interaction/CabinInteractable.cs` — add `public float CurrentOffset` and `public Vector3 DragAxis` getters
- Create: `Assets/Scripts/Interaction/LeverSnapper.cs`
- Modify: `Assets/Scripts/Camera/CabinCameraLook.cs` — call `SnapOnRelease()` on drag release

### Interfaces

- **Produces:**
  - `CabinInteractable.CurrentOffset : float` — read-only, returns the private `offset` field.
  - `CabinInteractable.DragAxis : Vector3` — read-only, returns the normalized `dragAxis`.
  - `LeverSnapper` — MonoBehaviour with:
    - `[SerializeField] float[] notchOffsets` — sorted array of stop positions (same metre unit as `offset`).
    - `public int CurrentNotch { get; private set; }` — zero-based index into `notchOffsets`.
    - `public event Action<int> OnLeverChanged` — fired with `CurrentNotch` when notch changes.
    - `public static int FindNearestNotch(float current, float[] notches) : int` — pure static helper; testable without a scene.
    - `public void SnapOnRelease()` — selects nearest notch, moves `transform.localPosition`, fires event.

---

- [ ] **Step 1: Add getters to `CabinInteractable`**

  In `Assets/Scripts/Interaction/CabinInteractable.cs`, after the `offset` field add:

  ```csharp
  /// <summary>Desplazamiento actual sobre el eje (metros). Solo lectura.</summary>
  public float CurrentOffset => offset;

  /// <summary>Eje de arrastre normalizado (espacio local del padre). Solo lectura.</summary>
  public Vector3 DragAxis => dragAxis.sqrMagnitude > 0f ? dragAxis.normalized : Vector3.up;
  ```

- [ ] **Step 2: Create `LeverSnapper.cs`**

  Create `Assets/Scripts/Interaction/LeverSnapper.cs`:

  ```csharp
  using System;
  using UnityEngine;

  /// <summary>
  /// Añade posiciones fijas (muescas) a un CabinInteractable.
  /// Llamar SnapOnRelease() al soltar el drag para que la palanca salte a la muesca
  /// más cercana y dispare OnLeverChanged con el índice de la nueva muesca.
  /// </summary>
  [RequireComponent(typeof(CabinInteractable))]
  public class LeverSnapper : MonoBehaviour
  {
      [Tooltip("Desplazamientos (metros) de cada muesca, en orden ascendente. " +
               "Deben estar dentro del rango [minOffset, maxOffset] del CabinInteractable.")]
      [SerializeField] private float[] notchOffsets = { -0.1f, 0f, 0.1f };

      public int CurrentNotch { get; private set; }

      /// <summary>Se dispara con el índice de la nueva muesca cada vez que cambia la posición.</summary>
      public event Action<int> OnLeverChanged;

      private CabinInteractable interactable;
      private Vector3 startLocalPosition;
      private Vector3 dragAxis;

      private void Awake()
      {
          interactable = GetComponent<CabinInteractable>();
          startLocalPosition = transform.localPosition;
          dragAxis = interactable.DragAxis;
      }

      /// <summary>
      /// Selecciona la muesca más cercana al offset actual, mueve la palanca y,
      /// si la muesca cambió, dispara OnLeverChanged. Llamar desde CabinCameraLook al soltar el clic.
      /// En caso de empate exacto se elige la muesca de índice más bajo.
      /// </summary>
      public void SnapOnRelease()
      {
          if (notchOffsets == null || notchOffsets.Length == 0) return;

          int best = FindNearestNotch(interactable.CurrentOffset, notchOffsets);
          transform.localPosition = startLocalPosition + dragAxis * notchOffsets[best];

          if (best != CurrentNotch)
          {
              CurrentNotch = best;
              OnLeverChanged?.Invoke(CurrentNotch);
          }
      }

      /// <summary>
      /// Devuelve el índice de la muesca en <paramref name="notches"/> más cercana a <paramref name="current"/>.
      /// En caso de empate devuelve el índice más bajo.
      /// </summary>
      public static int FindNearestNotch(float current, float[] notches)
      {
          int best = 0;
          float bestDist = Mathf.Abs(current - notches[0]);
          for (int i = 1; i < notches.Length; i++)
          {
              float d = Mathf.Abs(current - notches[i]);
              if (d < bestDist) { bestDist = d; best = i; }
          }
          return best;
      }
  }
  ```

- [ ] **Step 3: Hook `SnapOnRelease()` into `CabinCameraLook.Update()`**

  In `Assets/Scripts/Camera/CabinCameraLook.cs`, find the exact line:

  ```csharp
  dragged = null; // Soltó el clic: la cámara responde de inmediato en este mismo frame.
  ```

  Replace with:

  ```csharp
  dragged.GetComponent<LeverSnapper>()?.SnapOnRelease();
  dragged = null; // Soltó el clic: la cámara responde de inmediato en este mismo frame.
  ```

  The null-conditional call is safe for any `CabinInteractable` that has no `LeverSnapper`.

- [ ] **Step 4: Build check**

  Open Unity, wait for script compilation. Verify **0 errors** in the Console.

- [ ] **Step 5: Commit**

  ```bash
  git add Assets/Scripts/Interaction/CabinInteractable.cs \
          Assets/Scripts/Interaction/LeverSnapper.cs \
          Assets/Scripts/Camera/CabinCameraLook.cs
  git commit -m "feat(S2-01): LeverSnapper — snap on release, CurrentOffset/DragAxis getters"
  ```

---

## Task 2 — `GearLeverController` — Acceleration lever → Marcha → Audio

### Files

- Create: `Assets/Scripts/Interaction/GearLeverController.cs`
- Modify (Inspector): `Assets/Scenes/SampleScene.unity` — add components to lever GameObjects

### Interfaces

- **Consumes:**
  - `LeverSnapper.OnLeverChanged : Action<int>` (Task 1)
  - `CabinAudioController.Instance.SetMarcha(Marcha)` (existing)
  - `Marcha` enum: `N=0, Reversa=1, Uno=2, Dos=3, Tres=4` (existing)

- **Produces:**
  - `GearLeverController` MonoBehaviour; inspector field `[SerializeField] LeverSnapper gearLever`.

---

- [ ] **Step 1: Create `GearLeverController.cs`**

  Create `Assets/Scripts/Interaction/GearLeverController.cs`:

  ```csharp
  using UnityEngine;

  /// <summary>
  /// Conecta la palanca de marchas con el sistema de audio de la cabina.
  /// Mapeo de muesca a Marcha: 0=N, 1=Reversa, 2=Uno, 3=Dos, 4=Tres.
  /// Solo debe adjuntarse a la palanca de Aceleración, no a la de Dirección.
  /// </summary>
  public class GearLeverController : MonoBehaviour
  {
      [Tooltip("LeverSnapper de la palanca de marchas (Aceleración).")]
      [SerializeField] private LeverSnapper gearLever;

      private static readonly Marcha[] IndexToMarcha =
      {
          Marcha.N, Marcha.Reversa, Marcha.Uno, Marcha.Dos, Marcha.Tres
      };

      private void OnEnable()
      {
          if (gearLever != null)
              gearLever.OnLeverChanged += HandleGearChanged;
      }

      private void OnDisable()
      {
          if (gearLever != null)
              gearLever.OnLeverChanged -= HandleGearChanged;
      }

      private void HandleGearChanged(int notchIndex)
      {
          if ((uint)notchIndex >= (uint)IndexToMarcha.Length) return;
          CabinAudioController.Instance?.SetMarcha(IndexToMarcha[notchIndex]);
      }
  }
  ```

- [ ] **Step 2: Wire components in the Inspector**

  **Acceleration lever GameObject** (the one that represents Marcha positions):
  1. Add component **`LeverSnapper`** → set `Notch Offsets` to 5 values that span `[minOffset, maxOffset]` of its `CabinInteractable`, e.g. `{ -0.2, -0.1, 0.0, 0.1, 0.2 }`.
  2. Add component **`GearLeverController`** → drag the same GameObject into the `Gear Lever` field.

  **Steering/Direction lever GameObject** (positions 1–4):
  1. Add component **`LeverSnapper`** → set `Notch Offsets` to 4 values, e.g. `{ -0.15, -0.05, 0.05, 0.15 }`.
  2. **Do not** add `GearLeverController`.

- [ ] **Step 3: Play-mode smoke test**

  Enter Play mode and verify:
  - Drag Acceleration lever fully down (notch 0 = N) → release → lever locks at N, engine silent.
  - Drag to fully up (notch 4 = Tres) → release → lever locks at Tres, engine loop plays.
  - Drag back to notch 0 (N) → release → engine fades out.
  - Drag Steering lever to each extreme → release → lever locks, no audio side-effect.
  - Drag `InteractableTest` cube (no `LeverSnapper`) → release → no null-ref errors.

- [ ] **Step 4: Commit**

  ```bash
  git add Assets/Scripts/Interaction/GearLeverController.cs \
          Assets/Scenes/SampleScene.unity
  git commit -m "feat(S2-01): GearLeverController — gear notch → Marcha + CabinAudioController integration"
  ```

---

## Verification Plan

### Automated Tests

Create `Assets/Tests/Editor/LeverSnapperTests.cs` (EditMode, no scene needed):

```csharp
using NUnit.Framework;

public class LeverSnapperTests
{
    private static readonly float[] FiveNotches = { -0.2f, -0.1f, 0f, 0.1f, 0.2f };

    [Test] public void PicksLowestOnExactMiddle() =>
        Assert.AreEqual(1, LeverSnapper.FindNearestNotch(-0.05f, FiveNotches)); // equidistant -0.1/0: picks index 1

    [Test] public void PicksNearestAbove() =>
        Assert.AreEqual(3, LeverSnapper.FindNearestNotch(0.09f, FiveNotches));

    [Test] public void PicksNearestBelow() =>
        Assert.AreEqual(0, LeverSnapper.FindNearestNotch(-0.19f, FiveNotches));

    [Test] public void PicksExactMatch() =>
        Assert.AreEqual(2, LeverSnapper.FindNearestNotch(0f, FiveNotches));
}
```

Run: **Window → General → Test Runner → EditMode → Run All**.  
Expected: 4/4 PASS.

### Manual Verification

| # | Action | Expected |
|---|--------|----------|
| 1 | Drag Acceleration lever to top, release | Lever snaps to Marcha 3 (Tres); engine plays |
| 2 | Drag Acceleration lever to middle (N), release | Lever snaps to N; engine stops |
| 3 | Drag Steering lever to each of 4 positions, release | Lever locks at each; no audio changes |
| 4 | Drag `InteractableTest` cube, release | No exceptions in Console |
| 5 | Build project (File → Build Settings → Build) | 0 errors |
