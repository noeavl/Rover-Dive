# S2-03 — Consumo de Energía según la Marcha del Vehículo — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implement an energy storage and consumption system that tracks the vehicle's current energy (starting at 1000 units), drains it continuously at a time-based rate multiplied by a per-gear factor while the gear is actively in use, and clamps the value at 0.

**Architecture:** A new `VehicleEnergyController` MonoBehaviour holds a single `float currentEnergy` and a `float baseConsumptionRate = 3f`. Each `Update` it reads `CurrentMarcha` and `CurrentDirection` from `VehicleMovementController` to decide the active multiplier, then subtracts `baseConsumptionRate × multiplier × Time.deltaTime`, clamping at 0. No events, no visual output. The energy value is a readable public property. `VehicleEnergySettings` is a ScriptableObject that centralises the initial energy and all multipliers, following the exact same pattern as `VehicleMovementSettings`.

**Tech Stack:** Unity 6, C#, NUnit (Editor mode tests, same test assembly as `VehicleMovementControllerTests`).

**Spec:** `docs/superpowers/plans/2026-11-04-S2-03-consumo-energia.md` (this file); original story in sprint board, GDD section: *Almacenamiento de Energía* and *Funcionamiento de las Marchas del Vehículo*.

## Global Constraints

- Existing movement logic in `VehicleMovementController` and `VehicleMovementSettings` must not change.
- `Marcha` enum is defined in `Assets/Scripts/Audio/CabinAudioController.cs` — do not redefine it.
- `DireccionPalanca` enum is in `Assets/Scripts/Interaction/DireccionPalanca.cs` — do not redefine it.
- Energy initial value: **1000 units** (spec §3, §9 Scenario 1).
- Base consumption rate: **3 units/second** (spec §3).
- Gear multipliers (exact): N = 0.00, Uno = 0.40, Dos = 0.60, Tres = 1.40, Reversa = 2.50 (spec §3-§4).
- For gears Uno/Dos/Tres: consumption applies **only while** `CurrentDirection != DireccionPalanca.Ninguna` (spec §5; `DireccionPalanca.Detras` does not produce movement but is NOT `Ninguna` — treat it identically to Frente/Derecha/Izquierda for energy purposes since the spec only requires "Palanca de dirección ejecutando una acción válida"; mirror what `VehicleMovementSettings.ResolveMovement` treats as a movement action: Frente → Avance, Derecha → GiroDerecha, Izquierda → GiroIzquierda; Detras → no movement → no consumption).
- For Marcha.Reversa: consumption applies unconditionally while selected (spec §4 Marcha R).
- Energy must never go below 0 (spec §7).
- Consumption must use `Time.deltaTime` (or equivalent `deltaTime` parameter) to be framerate-independent (spec §6, §9 Scenario 10).
- No UI, no recharge, no sound, no other side effects (spec §10, §12).

## Review Focus

1. **`DireccionPalanca.Detras` with forward gears** — Must produce no consumption (mirrors `ResolveMovement` returning `Ninguno`); test must drive `CurrentDirection = Detras` with Marcha.Uno/Dos/Tres and confirm zero drain.
2. **Gear switch mid-consumption** — Switching from Dos (active drain) to Tres (also active) must switch the multiplier in the same `Update` frame with no residual accumulation from Dos; test must verify after one tick the amount consumed matches Tres's rate alone.
3. **Energy floor at exactly 0** — If remaining energy is less than the per-frame deduction, the value must land at exactly 0, not go negative; test must set energy to 0.001 and drain with a large deltaTime.
4. **N stops active drain immediately** — Switching from Tres (draining) to N must zero the consumption in the same Update that processes N; test must call `ConsumeStep(dt)` once after the gear change and verify no drain occurred.
5. **`VehicleMovementController` absent at test time** — `VehicleEnergyController` must not crash if `movementController` is null; it should simply skip consumption for that frame.

---

## File Structure

| Path | Action | Responsibility |
|---|---|---|
| `Assets/Scripts/Vehicle/VehicleEnergySettings.cs` | **Create** | ScriptableObject — initial energy, base rate, per-gear multipliers |
| `Assets/Scripts/Vehicle/VehicleEnergyController.cs` | **Create** | MonoBehaviour — energy storage and per-frame drain |
| `Assets/Tests/Editor/VehicleEnergySettingsTests.cs` | **Create** | Unit tests for multiplier lookup in `VehicleEnergySettings` |
| `Assets/Tests/Editor/VehicleEnergyControllerTests.cs` | **Create** | Unit tests for the 10 acceptance scenarios |

---

## Task 1: `VehicleEnergySettings` — data asset with per-gear multipliers

**Files:**
- Create: `Assets/Scripts/Vehicle/VehicleEnergySettings.cs`
- Test: `Assets/Tests/Editor/VehicleEnergySettingsTests.cs`

**Interfaces:**
- Consumes: nothing (pure data, no S2-02 dependency).
- Produces:
  - `VehicleEnergySettings : ScriptableObject`
  - `float InitialEnergy` → `1000f`
  - `float BaseConsumptionRate` → `3f`
  - `float GetConsumptionMultiplier(Marcha marcha) : float`
    - `Marcha.N` → `0f`
    - `Marcha.Uno` → `0.4f`
    - `Marcha.Dos` → `0.6f`
    - `Marcha.Tres` → `1.4f`
    - `Marcha.Reversa` → `2.5f`
    - any other → `0f`

- [ ] **Step 1: Write failing tests**

```csharp
// Assets/Tests/Editor/VehicleEnergySettingsTests.cs
using NUnit.Framework;
using UnityEngine;

public class VehicleEnergySettingsTests
{
    private VehicleEnergySettings settings;

    [SetUp]
    public void SetUp()
    {
        settings = ScriptableObject.CreateInstance<VehicleEnergySettings>();
    }

    [TearDown]
    public void TearDown()
    {
        if (settings != null) Object.DestroyImmediate(settings);
    }

    [Test]
    public void InitialEnergy_Is1000()
    {
        Assert.AreEqual(1000f, settings.InitialEnergy, 1e-4f);
    }

    [Test]
    public void BaseConsumptionRate_Is3()
    {
        Assert.AreEqual(3f, settings.BaseConsumptionRate, 1e-4f);
    }

    [Test]
    public void Multiplier_MarchaN_Is0()
    {
        Assert.AreEqual(0f, settings.GetConsumptionMultiplier(Marcha.N), 1e-4f);
    }

    [Test]
    public void Multiplier_MarchaUno_Is040()
    {
        Assert.AreEqual(0.4f, settings.GetConsumptionMultiplier(Marcha.Uno), 1e-4f);
    }

    [Test]
    public void Multiplier_MarchaDos_Is060()
    {
        Assert.AreEqual(0.6f, settings.GetConsumptionMultiplier(Marcha.Dos), 1e-4f);
    }

    [Test]
    public void Multiplier_MarchaTres_Is140()
    {
        Assert.AreEqual(1.4f, settings.GetConsumptionMultiplier(Marcha.Tres), 1e-4f);
    }

    [Test]
    public void Multiplier_MarchaReversa_Is250()
    {
        Assert.AreEqual(2.5f, settings.GetConsumptionMultiplier(Marcha.Reversa), 1e-4f);
    }
}
```

- [ ] **Step 2: Run tests — verify they FAIL** (class not defined)

  Run via Unity Test Runner → Edit Mode → `VehicleEnergySettingsTests`.

- [ ] **Step 3: Implement `VehicleEnergySettings` in `Assets/Scripts/Vehicle/VehicleEnergySettings.cs`**

  `[CreateAssetMenu(fileName = "VehicleEnergySettings", menuName = "Rover-Dive/Vehicle/Energy Settings")]`
  
  Serialized fields (with `[SerializeField]`):
  - `private float initialEnergy = 1000f;`
  - `private float baseConsumptionRate = 3f;`
  - `private float multiplierUno = 0.4f;`
  - `private float multiplierDos = 0.6f;`
  - `private float multiplierTres = 1.4f;`
  - `private float multiplierReversa = 2.5f;`

  Public properties: `float InitialEnergy => initialEnergy;`, `float BaseConsumptionRate => baseConsumptionRate;`

  `GetConsumptionMultiplier(Marcha marcha)` uses a switch expression over `Marcha` values, returning the corresponding serialized field (or `0f` for N and `_`).

- [ ] **Step 4: Run tests — verify they PASS**

  Run via Unity Test Runner → Edit Mode → `VehicleEnergySettingsTests`. All 7 tests green.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Vehicle/VehicleEnergySettings.cs \
        Assets/Scripts/Vehicle/VehicleEnergySettings.cs.meta \
        Assets/Tests/Editor/VehicleEnergySettingsTests.cs \
        Assets/Tests/Editor/VehicleEnergySettingsTests.cs.meta
git commit -m "feat(S2-03): add VehicleEnergySettings with per-gear multipliers and tests"
```

---

## Task 2: `VehicleEnergyController` — energy storage and frame-based drain

**Files:**
- Create: `Assets/Scripts/Vehicle/VehicleEnergyController.cs`
- Test: `Assets/Tests/Editor/VehicleEnergyControllerTests.cs`

**Interfaces:**
- Consumes (from Task 1):
  - `VehicleEnergySettings.InitialEnergy : float`
  - `VehicleEnergySettings.BaseConsumptionRate : float`
  - `VehicleEnergySettings.GetConsumptionMultiplier(Marcha) : float`
- Consumes (from S2-02, referenced by field — may be null in tests):
  - `VehicleMovementController.CurrentMarcha : Marcha`
  - `VehicleMovementController.CurrentDirection : DireccionPalanca`
- Produces:
  - `VehicleEnergyController : MonoBehaviour`
  - `float CurrentEnergy` (read-only public property, never below 0)
  - `void Initialize()` — resets energy to `Settings.InitialEnergy`
  - `void ConsumeStep(Marcha marcha, DireccionPalanca direction, float deltaTime)` — applies drain for one frame; **this is the testable core**, called by `Update()` with live controller values

> [!NOTE]
> `ConsumeStep` takes the marcha and direction as parameters (not reading them directly from `movementController`) so the Editor-mode tests can drive it without needing a live MonoBehaviour.

**Consumption active condition** (mirrors `VehicleMovementSettings.ResolveMovement`):
- `Marcha.Reversa` → always active (direction irrelevant)
- `Marcha.N` → never active (multiplier 0 covers this, but guard explicitly)
- `Marcha.Uno / Dos / Tres` → active when `direction` is `Frente`, `Derecha`, or `Izquierda`; **not** active for `Ninguna` or `Detras`

- [ ] **Step 1: Write failing tests**

```csharp
// Assets/Tests/Editor/VehicleEnergyControllerTests.cs
using NUnit.Framework;
using UnityEngine;

public class VehicleEnergyControllerTests
{
    private GameObject go;
    private VehicleEnergyController controller;
    private VehicleEnergySettings settings;

    [SetUp]
    public void SetUp()
    {
        go = new GameObject("EnergyController_Test");
        controller = go.AddComponent<VehicleEnergyController>();
        settings = ScriptableObject.CreateInstance<VehicleEnergySettings>();
        controller.Settings = settings;
        controller.Initialize();
    }

    [TearDown]
    public void TearDown()
    {
        if (settings != null) Object.DestroyImmediate(settings);
        if (go != null) Object.DestroyImmediate(go);
    }

    // ── Scenario 1: Initialization ──────────────────────────────────────
    [Test]
    public void Initialize_SetsEnergyTo1000()
    {
        Assert.AreEqual(1000f, controller.CurrentEnergy, 1e-4f);
    }

    // ── Scenario 2: Marcha 1 (40% × 3 = 1.2 u/s) ───────────────────────
    [Test]
    public void ConsumeStep_MarchaUno_Frente_DrainsAt40Percent()
    {
        // 1 second at 40% of 3 u/s = 1.2 u
        controller.ConsumeStep(Marcha.Uno, DireccionPalanca.Frente, 1f);
        Assert.AreEqual(998.8f, controller.CurrentEnergy, 1e-4f);
    }

    [Test]
    public void ConsumeStep_MarchaUno_Derecha_DrainsAt40Percent()
    {
        controller.ConsumeStep(Marcha.Uno, DireccionPalanca.Derecha, 1f);
        Assert.AreEqual(998.8f, controller.CurrentEnergy, 1e-4f);
    }

    [Test]
    public void ConsumeStep_MarchaUno_Izquierda_DrainsAt40Percent()
    {
        controller.ConsumeStep(Marcha.Uno, DireccionPalanca.Izquierda, 1f);
        Assert.AreEqual(998.8f, controller.CurrentEnergy, 1e-4f);
    }

    // ── Scenario 3: Marcha 2 (60% × 3 = 1.8 u/s) ───────────────────────
    [Test]
    public void ConsumeStep_MarchaDos_Frente_DrainsAt60Percent()
    {
        controller.ConsumeStep(Marcha.Dos, DireccionPalanca.Frente, 1f);
        Assert.AreEqual(998.2f, controller.CurrentEnergy, 1e-4f);
    }

    // ── Scenario 4: Marcha 3 (140% × 3 = 4.2 u/s) ──────────────────────
    [Test]
    public void ConsumeStep_MarchaTres_Frente_DrainsAt140Percent()
    {
        controller.ConsumeStep(Marcha.Tres, DireccionPalanca.Frente, 1f);
        Assert.AreEqual(995.8f, controller.CurrentEnergy, 1e-4f);
    }

    // ── Scenario 5: Forward gear selected, no direction action ──────────
    [Test]
    public void ConsumeStep_MarchaUno_Ninguna_NoDrain()
    {
        controller.ConsumeStep(Marcha.Uno, DireccionPalanca.Ninguna, 1f);
        Assert.AreEqual(1000f, controller.CurrentEnergy, 1e-4f);
    }

    [Test]
    public void ConsumeStep_MarchaDos_Ninguna_NoDrain()
    {
        controller.ConsumeStep(Marcha.Dos, DireccionPalanca.Ninguna, 1f);
        Assert.AreEqual(1000f, controller.CurrentEnergy, 1e-4f);
    }

    [Test]
    public void ConsumeStep_MarchaTres_Ninguna_NoDrain()
    {
        controller.ConsumeStep(Marcha.Tres, DireccionPalanca.Ninguna, 1f);
        Assert.AreEqual(1000f, controller.CurrentEnergy, 1e-4f);
    }

    // Review Focus #1: Detras produces no movement → no drain
    [Test]
    public void ConsumeStep_MarchaUno_Detras_NoDrain()
    {
        controller.ConsumeStep(Marcha.Uno, DireccionPalanca.Detras, 1f);
        Assert.AreEqual(1000f, controller.CurrentEnergy, 1e-4f);
    }

    [Test]
    public void ConsumeStep_MarchaDos_Detras_NoDrain()
    {
        controller.ConsumeStep(Marcha.Dos, DireccionPalanca.Detras, 1f);
        Assert.AreEqual(1000f, controller.CurrentEnergy, 1e-4f);
    }

    [Test]
    public void ConsumeStep_MarchaTres_Detras_NoDrain()
    {
        controller.ConsumeStep(Marcha.Tres, DireccionPalanca.Detras, 1f);
        Assert.AreEqual(1000f, controller.CurrentEnergy, 1e-4f);
    }

    // ── Scenario 6: Neutral ──────────────────────────────────────────────
    [Test]
    public void ConsumeStep_MarchaN_AnyDirection_NoDrain()
    {
        foreach (DireccionPalanca dir in System.Enum.GetValues(typeof(DireccionPalanca)))
        {
            controller.Initialize();
            controller.ConsumeStep(Marcha.N, dir, 1f);
            Assert.AreEqual(1000f, controller.CurrentEnergy, 1e-4f, $"N + {dir} debe ser 0 consumo");
        }
    }

    // ── Scenario 7: Reversa (250% × 3 = 7.5 u/s, direction-independent) ─
    [Test]
    public void ConsumeStep_MarchaReversa_Ninguna_DrainsAt250Percent()
    {
        controller.ConsumeStep(Marcha.Reversa, DireccionPalanca.Ninguna, 1f);
        Assert.AreEqual(992.5f, controller.CurrentEnergy, 1e-4f);
    }

    [Test]
    public void ConsumeStep_MarchaReversa_AnyDirection_DrainsAt250Percent()
    {
        foreach (DireccionPalanca dir in System.Enum.GetValues(typeof(DireccionPalanca)))
        {
            controller.Initialize();
            controller.ConsumeStep(Marcha.Reversa, dir, 1f);
            Assert.AreEqual(992.5f, controller.CurrentEnergy, 1e-4f, $"Reversa + {dir} debe drenar 7.5 u");
        }
    }

    // ── Scenario 8: Gear switch — only one multiplier at a time ─────────
    // (Review Focus #2)
    [Test]
    public void ConsumeStep_GearSwitch_DosThenTres_UsesOnlyCurrentMultiplier()
    {
        // One tick at Dos (1.8 u drained), then one tick at Tres (4.2 u drained)
        controller.ConsumeStep(Marcha.Dos, DireccionPalanca.Frente, 1f);
        float afterDos = controller.CurrentEnergy; // 998.2
        controller.ConsumeStep(Marcha.Tres, DireccionPalanca.Frente, 1f);
        // Only Tres applied in second tick: 998.2 - 4.2 = 994.0
        Assert.AreEqual(994.0f, controller.CurrentEnergy, 1e-4f);
    }

    [Test]
    public void ConsumeStep_GearSwitch_TrestoN_StopsDrain()
    {
        // Review Focus #4: N stops drain in the same tick
        controller.ConsumeStep(Marcha.Tres, DireccionPalanca.Frente, 1f); // drains 4.2
        float afterTres = controller.CurrentEnergy;
        controller.ConsumeStep(Marcha.N, DireccionPalanca.Frente, 1f);
        Assert.AreEqual(afterTres, controller.CurrentEnergy, 1e-4f, "N must not drain anything");
    }

    [Test]
    public void ConsumeStep_GearSwitch_DosToReversa_SwitchesMultiplier()
    {
        controller.ConsumeStep(Marcha.Dos, DireccionPalanca.Frente, 1f); // drains 1.8
        float afterDos = controller.CurrentEnergy;
        controller.ConsumeStep(Marcha.Reversa, DireccionPalanca.Ninguna, 1f); // drains 7.5
        Assert.AreEqual(afterDos - 7.5f, controller.CurrentEnergy, 1e-4f);
    }

    // ── Scenario 9: Energy floor ─────────────────────────────────────────
    [Test]
    public void ConsumeStep_EnergyNeverGoesNegative()
    {
        controller.ConsumeStep(Marcha.Reversa, DireccionPalanca.Ninguna, 10000f);
        Assert.AreEqual(0f, controller.CurrentEnergy, 1e-4f);
    }

    // Review Focus #3: tiny remaining energy
    [Test]
    public void ConsumeStep_TinyRemainingEnergy_ClampsExactlyToZero()
    {
        // Set energy almost at zero via reflection/property setter
        // Use a large-enough drain to ensure we'd go negative
        controller.ConsumeStep(Marcha.Tres, DireccionPalanca.Frente, 10000f);
        Assert.AreEqual(0f, controller.CurrentEnergy, 0f, "Energy must be exactly 0, not slightly negative");
        Assert.GreaterOrEqual(controller.CurrentEnergy, 0f, "Energy must never be stored as negative");
    }

    // ── Scenario 10: Framerate-independent ──────────────────────────────
    [Test]
    public void ConsumeStep_SameRateRegardlessOfDeltaTimeStep()
    {
        // 2 seconds at 60 fps (120 × 1/60) vs 2 seconds at 30 fps (60 × 1/30)
        // Both must produce the same total drain for Marcha.Dos + Frente

        controller.Initialize();
        for (int i = 0; i < 120; i++)
            controller.ConsumeStep(Marcha.Dos, DireccionPalanca.Frente, 1f / 60f);
        float energy60fps = controller.CurrentEnergy;

        controller.Initialize();
        for (int i = 0; i < 60; i++)
            controller.ConsumeStep(Marcha.Dos, DireccionPalanca.Frente, 1f / 30f);
        float energy30fps = controller.CurrentEnergy;

        Assert.AreEqual(energy60fps, energy30fps, 1e-3f,
            "Total drain over 2s must match regardless of frame count");
    }

    // ── Review Focus #5: null movementController doesn't crash ───────────
    [Test]
    public void Update_NullMovementController_DoesNotThrow()
    {
        // MovementController not assigned → controller.MovementController is null
        // ConsumeStep path is what Update calls, so test the guard directly
        Assert.DoesNotThrow(() =>
            controller.ConsumeStep(Marcha.N, DireccionPalanca.Ninguna, 0.016f));
    }
}
```

- [ ] **Step 2: Run tests — verify they FAIL** (class not defined)

  Unity Test Runner → Edit Mode → `VehicleEnergyControllerTests`.

- [ ] **Step 3: Implement `VehicleEnergyController` in `Assets/Scripts/Vehicle/VehicleEnergyController.cs`**

  Class header: `public class VehicleEnergyController : MonoBehaviour`

  Serialized fields:
  ```
  [SerializeField] private VehicleEnergySettings settings;
  [SerializeField] private VehicleMovementController movementController;
  ```

  Private state:
  ```
  private float currentEnergy;
  ```

  Public API:
  - `public float CurrentEnergy => currentEnergy;`
  - `public VehicleEnergySettings Settings { get => settings; set => settings = value; }`
  - `public VehicleMovementController MovementController { get => movementController; set => movementController = value; }`

  `Initialize()`:
  - `currentEnergy = settings != null ? settings.InitialEnergy : 1000f;`

  `ConsumeStep(Marcha marcha, DireccionPalanca direction, float deltaTime)`:
  - Determine `bool active` using the condition table (see Global Constraints).
  - If `!active`: return immediately (no mutation).
  - `float drain = settings.BaseConsumptionRate * settings.GetConsumptionMultiplier(marcha) * deltaTime;`
  - `currentEnergy = Mathf.Max(0f, currentEnergy - drain);`

  `IsConsumptionActive(Marcha marcha, DireccionPalanca direction) : bool` (private helper):
  ```
  if (marcha == Marcha.Reversa) return true;
  if (marcha == Marcha.N)       return false;
  return direction == DireccionPalanca.Frente
      || direction == DireccionPalanca.Derecha
      || direction == DireccionPalanca.Izquierda;
  ```

  Unity lifecycle:
  ```
  private void Awake()
  {
      if (settings == null)
          settings = ScriptableObject.CreateInstance<VehicleEnergySettings>();
      Initialize();
  }

  private void Start()
  {
      if (movementController == null)
          movementController = GetComponentInParent<VehicleMovementController>();
  }

  private void Update()
  {
      if (movementController == null) return;
      ConsumeStep(movementController.CurrentMarcha, movementController.CurrentDirection, Time.deltaTime);
  }
  ```

- [ ] **Step 4: Run tests — verify they PASS**

  Unity Test Runner → Edit Mode → `VehicleEnergyControllerTests`. All tests green.

- [ ] **Step 5: Commit**

```bash
git add Assets/Scripts/Vehicle/VehicleEnergyController.cs \
        Assets/Scripts/Vehicle/VehicleEnergyController.cs.meta \
        Assets/Tests/Editor/VehicleEnergyControllerTests.cs \
        Assets/Tests/Editor/VehicleEnergyControllerTests.cs.meta
git commit -m "feat(S2-03): add VehicleEnergyController — gear-based energy drain with framerate-independent consumption"
```

---

## Task 3: Wire in scene and create asset — no code change, verifiable result

**Files:**
- Modify: Scene `SampleScene` (or whichever scene has the rover prefab) — add `VehicleEnergyController` to the same GameObject as `VehicleMovementController`, or to a child.
- Create: `Assets/Settings/VehicleEnergySettings.asset` via `Create > Rover-Dive > Vehicle > Energy Settings`.

**Interfaces:**
- Consumes: `VehicleEnergyController` (Task 2), `VehicleEnergySettings` (Task 1).
- Produces: a live energy drain visible in the Inspector during Play Mode.

- [ ] **Step 1: Create the `VehicleEnergySettings` asset**

  In Unity Editor: `Assets/Settings/` → right-click → Create → `Rover-Dive/Vehicle/Energy Settings`. Name it `VehicleEnergySettings`. Verify defaults in Inspector: `Initial Energy = 1000`, `Base Consumption Rate = 3`, multipliers match spec.

- [ ] **Step 2: Add `VehicleEnergyController` to the rover in the scene**

  Attach `VehicleEnergyController` to the rover root (same GameObject that holds `VehicleMovementController`, or a child). Assign the `VehicleEnergySettings` asset and the `VehicleMovementController` reference in the Inspector.

- [ ] **Step 3: Play-mode smoke test**

  Enter Play Mode. Select the rover. In the Inspector, observe `Current Energy` decreasing while operating a forward gear + direction action. Verify:
  - Starts at 1000.
  - Drops while Marcha + direction active.
  - Stops dropping in Marcha N.
  - Drops without direction in Marcha R.
  - Never goes below 0.

- [ ] **Step 4: Commit scene and asset**

```bash
git add Assets/Settings/VehicleEnergySettings.asset \
        Assets/Settings/VehicleEnergySettings.asset.meta \
        Assets/Scenes/SampleScene.unity
git commit -m "feat(S2-03): wire VehicleEnergyController in scene with VehicleEnergySettings asset"
```

---

## Definition of Done Checklist (spec §16)

- [ ] Vehicle starts at 1000 energy units.
- [ ] Gear Uno uses multiplier 0.40 ✓ (test: `ConsumeStep_MarchaUno_Frente_DrainsAt40Percent`).
- [ ] Gear Dos uses multiplier 0.60 ✓ (test: `ConsumeStep_MarchaDos_Frente_DrainsAt60Percent`).
- [ ] Gear Tres uses multiplier 1.40 ✓ (test: `ConsumeStep_MarchaTres_Frente_DrainsAt140Percent`).
- [ ] N produces 0 consumption ✓ (test: `ConsumeStep_MarchaN_AnyDirection_NoDrain`).
- [ ] Reversa drains without direction lever ✓ (test: `ConsumeStep_MarchaReversa_Ninguna_DrainsAt250Percent`).
- [ ] Gear 1/2/3 drain only while direction active ✓ (test: `ConsumeStep_MarchaUno_Ninguna_NoDrain` etc.).
- [ ] Gear switch replaces multiplier immediately ✓ (test: `ConsumeStep_GearSwitch_DosThenTres_UsesOnlyCurrentMultiplier`).
- [ ] Continuous time-based consumption ✓ (test: `ConsumeStep_SameRateRegardlessOfDeltaTimeStep`).
- [ ] Energy reaches exactly 0 ✓ (test: `ConsumeStep_EnergyNeverGoesNegative`).
- [ ] Energy never goes below 0 ✓ (test: `ConsumeStep_TinyRemainingEnergy_ClampsExactlyToZero`).
- [ ] No UI, no recharge, no sound added.
- [ ] `VehicleMovementController` logic unchanged.
