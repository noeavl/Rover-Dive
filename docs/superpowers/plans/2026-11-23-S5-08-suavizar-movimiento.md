# S5-08 Suavizar Movimiento — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Recalibrar los multiplicadores de marcha para que las diferencias entre marchas se sientan más, y añadir frenado progresivo, detención suave de giro y transición fluida a Reversa al controlador de movimiento, sin cambiar el modelo de marchas ni la física.

**Architecture:** Primero recalibrar los multiplicadores por marcha en `VehicleMovementSettings` (M1→25%, M2→80%, M3→120%) y actualizar todos los tests. Luego extender el SO con `Deceleration` y `AngularDeceleration`, y modificar las tres ramas de `ApplyMovementStep` para que la velocidad siempre avance hacia su objetivo con `Mathf.MoveTowards`—tanto al acelerar como al frenar o detener el giro.

**Tech Stack:** Unity 6 LTS, C#, NUnit (Editor Tests), `Physics.simulationMode = Script`

**Spec:** `docs/superpowers/plans/2026-11-23-S5-08-suavizar-movimiento.md` (este archivo); HU S5-08 en Jira / mensaje del PM.

## Global Constraints

- Rama base: `main`; rama de trabajo: `feature/S5-08-suavizar-movimiento`.
- Solo se tocan `VehicleMovementSettings.cs`, `VehicleMovementController.cs` y sus archivos de test.
- El Rigidbody permanece no cinemático; `EnforceRigidbodySetup` no cambia.
- No se crean nuevas clases ni ScriptableObjects; los parámetros nuevos van dentro del SO existente.
- Los tests se ejecutan con Unity Test Runner (Edit Mode).
- Los valores por defecto de `Deceleration` y `AngularDeceleration` deben coincidir con los de `Acceleration` y `AngularAcceleration`.
- **Recalibración de marchas** — Los nuevos multiplicadores son:

  | Marcha | Speed mult | Turn mult | Vel. lineal (base 5 m/s) | Vel. angular (base 45 °/s) |
  | ------ | ---------- | --------- | ------------------------ | -------------------------- |
  | 1      | 0.25       | 0.25      | 1.25 m/s                 | 11.25 °/s                  |
  | 2      | 0.80       | 0.80      | 4.00 m/s                 | 36.00 °/s                  |
  | 3      | 1.20       | 1.20      | 6.00 m/s                 | 54.00 °/s                  |
  | R      | 0.50       | 0.00      | −2.50 m/s                | 0 °/s                      |
  | N      | 0.00       | 0.00      | 0 m/s                    | 0 °/s                      |

## Review Focus

1. **Suelta de palanca con velocidad muy baja** — el vehículo debe detenerse suavemente, sin un último salto brusco al cruzar por cero; `Mathf.MoveTowards` lo garantiza pero el test debe verificar que la velocidad desciende monótonamente hasta 0.
2. **Cambio de marcha mientras frena** — si el vehículo está desacelerando (target=0) y el jugador cambia a Marcha 3, la velocidad debe empezar a subir desde su valor actual sin saltar; el test de Tarea 3 que arranca con velocidad residual cubre este caso.
3. **Reversa con impulso lateral previo** — si hay velocidad lateral residual al entrar en Reversa, el amortiguador lateral debe seguir funcionando; la Tarea 4 comprueba `linearVelocity.x ≈ 0` tras el primer paso.
4. **Giro que se invierte de dirección** — al pasar de Derecha a Izquierda el yaw actual puede ser positivo; el `MoveTowards` ya lo gestiona pero debe verificarse que no hay salto en la prueba de inversión de giro.
5. **PropulsionEnabled = false** — con energía 0 el controlador ya resolvía como N; con los nuevos parámetros debe seguir frenando gradualmente hacia 0 en lugar de cortar en seco.

---

## Task 1: Recalibrar multiplicadores de marcha en el SO y actualizar tests

**Files:**

- Modify: `Assets/Scripts/Vehicle/VehicleMovementSettings.cs:44-64`
- Test: `Assets/Tests/Editor/VehicleMovementSettingsTests.cs`
- Test: `Assets/Tests/Editor/VehicleMovementControllerTests.cs`

**Interfaces:**

- Consumes: nada de tareas anteriores.
- Produces: multiplicadores recalibrados: `speedMultiplierUno=0.25`, `speedMultiplierDos=0.80`, `speedMultiplierTres=1.20`, `turnMultiplierUno=0.25`, `turnMultiplierDos=0.80`, `turnMultiplierTres=1.20`. El resto no cambia.

- [x] **Step 1: Escribir el test de los nuevos multiplicadores que falla**

Reemplazar los valores esperados en `SpeedMultipliersMatchGDDParameters` dentro de `VehicleMovementSettingsTests.cs`:

```csharp
[Test]
public void SpeedMultipliersMatchGDDParameters()
{
    Assert.AreEqual(0f,   settings.GetSpeedMultiplier(Marcha.N),       1e-4f);
    Assert.AreEqual(0.25f, settings.GetSpeedMultiplier(Marcha.Uno),    1e-4f);
    Assert.AreEqual(0.80f, settings.GetSpeedMultiplier(Marcha.Dos),    1e-4f);
    Assert.AreEqual(1.20f, settings.GetSpeedMultiplier(Marcha.Tres),   1e-4f);
    Assert.AreEqual(0.50f, settings.GetSpeedMultiplier(Marcha.Reversa),1e-4f);
}
```

Y en `TurnSpeedMultipliersMatchGDDParameters`:

```csharp
[Test]
public void TurnSpeedMultipliersMatchGDDParameters()
{
    Assert.AreEqual(0f,   settings.GetTurnSpeedMultiplier(Marcha.N),       1e-4f);
    Assert.AreEqual(0f,   settings.GetTurnSpeedMultiplier(Marcha.Reversa), 1e-4f);
    Assert.AreEqual(0.25f, settings.GetTurnSpeedMultiplier(Marcha.Uno),    1e-4f);
    Assert.AreEqual(0.80f, settings.GetTurnSpeedMultiplier(Marcha.Dos),    1e-4f);
    Assert.AreEqual(1.20f, settings.GetTurnSpeedMultiplier(Marcha.Tres),   1e-4f);
}
```

- [x] **Step 2: Ejecutar los tests y verificar que fallan**

  Run: Unity Test Runner → `SpeedMultipliersMatchGDDParameters`, `TurnSpeedMultipliersMatchGDDParameters`
  Expected: FAIL (los multiplicadores aún son los antiguos)

- [x] **Step 3: Cambiar los valores por defecto en `VehicleMovementSettings.cs`**

  Localizar los campos serializados y cambiar:

  ```csharp
  // Multiplicadores de Velocidad Lineal por Marcha
  [SerializeField] private float speedMultiplierUno   = 0.25f;  // era 0.50
  [SerializeField] private float speedMultiplierDos   = 0.80f;  // era 1.00
  [SerializeField] private float speedMultiplierTres  = 1.20f;  // era 1.60

  // Multiplicadores de Rotación por Marcha
  [SerializeField] private float turnMultiplierUno    = 0.25f;  // era 0.50
  [SerializeField] private float turnMultiplierDos    = 0.80f;  // era 1.00
  [SerializeField] private float turnMultiplierTres   = 1.20f;  // era 1.60
  ```

  Actualizar también la documentación `<summary>` de la clase para reflejar las nuevas proporciones:
  - Marcha 1 = 25% → 1.25 m/s, 11.25 °/s
  - Marcha 2 = 80% → 4.00 m/s, 36.00 °/s
  - Marcha 3 = 120% → 6.00 m/s, 54.00 °/s

- [x] **Step 4: Ejecutar los tests de multiplicadores y verificar que pasan**

  Run: Unity Test Runner → `SpeedMultipliersMatchGDDParameters`, `TurnSpeedMultipliersMatchGDDParameters`
  Expected: PASS

- [x] **Step 5: Actualizar todos los tests con valores absolutos obsoletos**

  **En `VehicleMovementSettingsTests.cs`:**

  | Test                                                          | Valor viejo → nuevo                                                                             |
  | ------------------------------------------------------------- | ----------------------------------------------------------------------------------------------- |
  | `CalculateTargetLinearSpeed_MarchaDosFrente_ReturnsBaseSpeed` | `5.0` → `4.0`                                                                                   |
  | `CalculateTargetLinearSpeed_MarchaUnoFrente_...`              | `2.5` → `1.25`, mensaje `"25% de 5.0"`                                                          |
  | `CalculateTargetLinearSpeed_MarchaTresFrente_...`             | `8.0` → `6.0`, mensaje `"120% de 5.0"`                                                          |
  | `CalculateTargetAngularSpeed_MarchaDosDerecha_...`            | `45.0` → `36.0`                                                                                 |
  | `CalculateTargetAngularSpeed_ScalesWithMarchaMultiplier`      | `22.5` → `11.25`, `45.0` → `36.0`, `72.0` → `54.0`                                              |
  | `CalculateTargetAngularSpeed_Izquierda_...`                   | `−22.5` → `−11.25`, `−45.0` → `−36.0`, `−72.0` → `−54.0`                                        |
  | `MarchaDosFrenteProducesBaseFiftyNewtonsForward`              | `forward * 50f` → `forward * (50f * 0.80f)` = `forward * 40f`                                   |
  | `MarchaUnoFrenteProducesTwentyFiveNewtonsForward`             | `forward * 25f` → `forward * 12.5f`                                                             |
  | `MarchaTresFrenteProducesEightyNewtonsForward`                | `forward * 80f` → `forward * 60f`                                                               |
  | `RotationTorqueScalesWithMarchaMultiplier`                    | `40*0.50=20` → `40*0.25=10`, `40*1.00=40` → `40*0.80=32`, `40*1.60=64` → `40*1.20=48`           |
  | `Calibrations_MatchExactPercentageFormulas`                   | Todos los valores como en la tabla de Global Constraints                                        |
  | `TurnMultiplierTres_DecoupledFromLinearMultiplier`            | `8.0` → `6.0` para la velocidad lineal de M3                                                    |
  | `CalcularVelocidades_AplicaPrecedenciaDeMovimiento...`        | `-2.5f` para Reversa no cambia; los demás usan `settings.GetSpeedMultiplier` dinámicamente → OK |

  **En `VehicleMovementControllerTests.cs`:**

  | Test                                                               | Valor viejo → nuevo                                                                                                                     |
  | ------------------------------------------------------------------ | --------------------------------------------------------------------------------------------------------------------------------------- |
  | `Scenario1_Avance_MarchaDos...ForwardPositiveZ`                    | `5.0` → `4.0`, desplazamiento threshold `1.0` → `0.5`                                                                                   |
  | `Scenario2_GiroDerecha_MarchaDos...`                               | `45.0` → `36.0`                                                                                                                         |
  | `Scenario3_GiroIzquierda_MarchaDos...`                             | `−45.0` → `−36.0`                                                                                                                       |
  | `Scenario6_MarchaReversa...`                                       | `−2.5` → no cambia (Reversa 0.50 intacto)                                                                                               |
  | `SpeedScaling_Marchas123_ScalesLinearSpeedCorrectly`               | `2.5, 5.0, 8.0` → `1.25, 4.0, 6.0`                                                                                                      |
  | `SpeedScaling_Marchas123_ScalesAngularSpeedCorrectly`              | Usa `GetTurnSpeedMultiplier` → se recalcula dinámicamente. Los assert estáticos `22.5, 45.0, 72.0` → `11.25, 36.0, 54.0`                |
  | `TurnSpeedScaling_IndependentFromLinearSpeedMultiplier`            | La prueba fija `turnMultiplierTres=1.0`; con `baseTurnSpeed=45` espera `45°/s`. La línea de velocidad lineal M3 cambia de `8.0` → `6.0` |
  | `TankControl_LateralDriftDampedToZero_PreservesForwardVelocity`    | `5.0` → `4.0`                                                                                                                           |
  | `TranslationUsesAccelerationAndFixedDeltaTimeToApproachTarget`     | 12 × 0.02 = `0.24` → no cambia, arranca de 0 y el step no depende del target                                                            |
  | `TranslationUsesLocalAxesAndPreservesWorldVerticalVelocity`        | `1.24` → no cambia (empieza en 1.0 + 0.24 step); `1.6` → no cambia (lateral damping step)                                               |
  | `CalibrateGearSpeeds_AllMarchas_VerifySpeedAndRotationConvergence` | `8.00, 72.00, −72.00` → `6.00, 54.00, −54.00`; `5.00, 45.00` → `4.00, 36.00`; `2.50, 22.50` → `1.25, 11.25`                             |

- [x] **Step 6: Ejecutar la suite completa de los 2 archivos de test**

  Run: Unity Test Runner → `VehicleMovementSettingsTests` + `VehicleMovementControllerTests`
  Expected: todos pasan.

- [x] **Step 7: Commit**

  ```bash
  git add Assets/Scripts/Vehicle/VehicleMovementSettings.cs \
          Assets/Tests/Editor/VehicleMovementSettingsTests.cs \
          Assets/Tests/Editor/VehicleMovementControllerTests.cs
  git commit -m "feat(S5-08): recalibrate gear multipliers (M1=25%, M2=80%, M3=120%)"
  ```

---

## Task 2: Añadir `Deceleration` y `AngularDeceleration` al SO

**Files:**

- Modify: `Assets/Scripts/Vehicle/VehicleMovementSettings.cs`
- Test: `Assets/Tests/Editor/VehicleMovementSettingsTests.cs`

**Interfaces:**

- Consumes: multiplicadores recalibrados (Task 1).
- Produces:
  - `float VehicleMovementSettings.Deceleration` — tasa de frenado lineal (m/s²), `[SerializeField] private float deceleration = 12.0f`.
  - `float VehicleMovementSettings.AngularDeceleration` — tasa de frenado angular (°/s²), `[SerializeField] private float angularDeceleration = 90.0f`.

- [x] **Step 1: Escribir el test que falla**

Agregar en `VehicleMovementSettingsTests`:

```csharp
[Test]
public void DefaultDecelerationParameters_MatchAcceleration()
{
    Assert.AreEqual(12.0f, settings.Deceleration,        1e-4f, "Deceleration debe ser 12.0 por defecto");
    Assert.AreEqual(90.0f, settings.AngularDeceleration, 1e-4f, "AngularDeceleration debe ser 90.0 por defecto");
}
```

- [x] **Step 2: Ejecutar el test y verificar que falla**

  Run: Unity Test Runner → `DefaultDecelerationParameters_MatchAcceleration`
  Expected: FAIL — `'VehicleMovementSettings' does not contain a definition for 'Deceleration'`

- [x] **Step 3: Implementar los dos campos en `VehicleMovementSettings`**

  Dentro del `[Header("Velocidades y Aceleraciones Base")]`:

  ```csharp
  [Tooltip("Tasa de desaceleración lineal al frenar o soltar la palanca (m/s²).")]
  [SerializeField] private float deceleration = 12.0f;

  [Tooltip("Tasa de desaceleración angular al soltar el giro (°/s²).")]
  [SerializeField] private float angularDeceleration = 90.0f;
  ```

  Y las propiedades públicas:

  ```csharp
  public float Deceleration         => deceleration;
  public float AngularDeceleration  => angularDeceleration;
  ```

- [x] **Step 4: Ejecutar el test y verificar que pasa**

  Run: Unity Test Runner → `DefaultDecelerationParameters_MatchAcceleration`
  Expected: PASS

- [x] **Step 5: Verificar que toda la suite sigue pasando**

  Run: Unity Test Runner → `VehicleMovementSettingsTests` (suite completa)
  Expected: todos pasan.

- [x] **Step 6: Commit**

  ```bash
  git add Assets/Scripts/Vehicle/VehicleMovementSettings.cs \
          Assets/Tests/Editor/VehicleMovementSettingsTests.cs
  git commit -m "feat(S5-08): add Deceleration and AngularDeceleration to VehicleMovementSettings"
  ```

---

## Task 3: Frenado lineal progresivo al soltar la palanca o cambiar a Marcha N

**Files:**

- Modify: `Assets/Scripts/Vehicle/VehicleMovementController.cs:375-379`
- Test: `Assets/Tests/Editor/VehicleMovementControllerTests.cs`

**Interfaces:**

- Consumes: `settings.Deceleration` (Task 2).
- Produces: rama `!hasLinearAction && !hasTurnAction` de `ApplyMovementStep` usa `Mathf.MoveTowards` en lugar de asignación directa a cero.

- [x] **Step 1: Escribir los tests que fallan**

```csharp
[Test]
public void Braking_WhenPalancaSuelta_LinearVelocityDecreasesByDecelerationStep()
{
    controller.CurrentMarcha = Marcha.N;
    controller.CurrentDirection = DireccionPalanca.Ninguna;
    rb.linearVelocity = new Vector3(0f, 0f, 4f);

    controller.ApplyMovementStep(0.02f);

    float expected = Mathf.MoveTowards(4f, 0f, settings.Deceleration * 0.02f);
    Assert.AreEqual(expected, rb.linearVelocity.z, 1e-4f,
        "Al soltar la palanca la velocidad debe reducirse con Deceleration * dt, no cortar a 0");
    Assert.Greater(rb.linearVelocity.z, 0f, "La velocidad no debe cortar a 0 en un único paso");
}

[Test]
public void Braking_WhenChangingToMarchaN_SlowsToZeroOverMultipleSteps()
{
    controller.CurrentMarcha = Marcha.N;
    controller.CurrentDirection = DireccionPalanca.Ninguna;
    rb.linearVelocity = new Vector3(0f, 0f, 4f);
    float prevZ = 4f;

    for (int i = 0; i < 50; i++)
    {
        controller.ApplyMovementStep(0.02f);
        Assert.LessOrEqual(rb.linearVelocity.z, prevZ + 1e-4f,
            $"Paso {i}: la velocidad no debe subir durante el frenado");
        prevZ = rb.linearVelocity.z;
    }

    Assert.AreEqual(0f, rb.linearVelocity.z, 0.01f, "El vehículo debe detenerse completamente");
}
```

- [x] **Step 2: Ejecutar los tests y verificar que fallan**

  Run: Unity Test Runner → `Braking_WhenPalancaSuelta_LinearVelocityDecreasesByDecelerationStep`, `Braking_WhenChangingToMarchaN_SlowsToZeroOverMultipleSteps`
  Expected: FAIL

- [x] **Step 3: Modificar la rama sin acción lineal de `ApplyMovementStep`**

  Reemplazar `rb.linearVelocity = Vector3.up * currentY` por:

  ```csharp
  float currentForwardBrake = Vector3.Dot(rb.linearVelocity, forward);
  float currentRightBrake   = Vector3.Dot(rb.linearVelocity, right);
  float decStep      = settings.Deceleration   * fixedDeltaTime;
  float latDecStep   = settings.LateralDamping * fixedDeltaTime;
  float newFwdBrake  = Mathf.MoveTowards(currentForwardBrake, 0f, decStep);
  float newRightBrake = Mathf.MoveTowards(currentRightBrake, 0f, latDecStep);
  rb.linearVelocity  = forward * newFwdBrake + right * newRightBrake + Vector3.up * currentY;
  ```

- [x] **Step 4: Ejecutar los tests nuevos y verificar que pasan**

  Run: Unity Test Runner → ambos tests de Braking
  Expected: PASS

- [x] **Step 5: Ajustar tests existentes que esperaban frenado instantáneo con Marcha N**

  Los tests que fallarán ahora:
  - `MarchaNStopsResidualPlanarAndAngularVelocityImmediately` — asertaba `z == 0` en un paso. Cambiar:

    ```csharp
    // Antes:
    Assert.AreEqual(0f, rb.linearVelocity.z, 1e-4f);
    // Después:
    Assert.Less(rb.linearVelocity.z, 4f, "La velocidad debe reducirse en el primer paso");
    Assert.GreaterOrEqual(rb.linearVelocity.z, 0f, "No debe invertir el sentido");
    ```

  - `Scenario5_Neutral_MarchaNAndAnyDirection_RemainsCompletelyImmobile` — inyecta velocidad residual (3, 0, 4) y espera 0 en un paso. Cambiar las aserciones de `linearVelocity.x` y `linearVelocity.z` a verificar que se redujeron, no que son exactamente 0. Dejar un bucle de ~50 pasos para confirmar convergencia a 0.

  - `CalibrateGearSpeeds...` — la sección de Marcha N (líneas 907-917) aserta `z == 0` en un paso con velocidad residual. Cambiar a: verificar que `z < 5f`, y luego en un bucle de 50 pasos confirmar convergencia a 0.

- [x] **Step 6: Ejecutar la suite completa de movimiento**

  Run: Unity Test Runner → `VehicleMovementControllerTests` (suite completa)
  Expected: todos pasan.

- [x] **Step 7: Commit**

  ```bash
  git add Assets/Scripts/Vehicle/VehicleMovementController.cs \
          Assets/Tests/Editor/VehicleMovementControllerTests.cs
  git commit -m "feat(S5-08): progressive linear braking when throttle released or gear N"
  ```

---

## Task 4: Transición suave al entrar en Marcha Reversa

**Files:**

- Modify: `Assets/Scripts/Vehicle/VehicleMovementController.cs:357-363`
- Test: `Assets/Tests/Editor/VehicleMovementControllerTests.cs`

**Interfaces:**

- Consumes: `settings.Deceleration` (Task 2); rama lineal de `ApplyMovementStep`.
- Produces: la supresión brusca de inercia contraria (`currentForward = 0f`) se elimina; `Mathf.MoveTowards` gestiona el cruce por cero.

- [x] **Step 1: Escribir el test que falla**

```csharp
[Test]
public void Reversa_WithResidualForwardVelocity_DeceleratesSmoothly()
{
    controller.CurrentMarcha = Marcha.Reversa;
    controller.CurrentDirection = DireccionPalanca.Ninguna;
    rb.linearVelocity = new Vector3(0f, 0f, 4f);

    controller.ApplyMovementStep(0.02f);

    Assert.Greater(rb.linearVelocity.z, 0f,
        "Al entrar en Reversa con impulso de avance, la velocidad debe reducirse gradualmente, no invertirse de golpe");
    Assert.AreEqual(0f, rb.linearVelocity.x, 1e-4f, "No debe haber deriva lateral");
}

[Test]
public void Reversa_EventuallyReachesTargetReverseSpeed()
{
    controller.CurrentMarcha = Marcha.Reversa;
    controller.CurrentDirection = DireccionPalanca.Ninguna;
    rb.linearVelocity = new Vector3(0f, 0f, 4f);

    for (int i = 0; i < 100; i++)
    {
        controller.ApplyMovementStep(0.02f);
        Physics.Simulate(0.02f);
    }

    Assert.AreEqual(-2.5f, rb.linearVelocity.z, 0.05f,
        "Después de desacelerar, el vehículo debe alcanzar la velocidad de Reversa (-2.5 m/s)");
}
```

- [x] **Step 2: Ejecutar los tests y verificar que fallan**

  Run: Unity Test Runner → `Reversa_WithResidualForwardVelocity_DeceleratesSmoothly`
  Expected: FAIL (la velocidad salta a negativo en el paso actual)

- [x] **Step 3: Eliminar la supresión brusca de inercia contraria**

  Localizar y **eliminar completamente** el bloque:

  ```csharp
  if ((targetSpeed < 0f && currentForward > 0f) || (targetSpeed > 0f && currentForward < 0f))
  {
      currentForward = 0f;
  }
  ```

  `Mathf.MoveTowards` ya gestiona el cruce por cero de forma natural.

- [x] **Step 4: Ajustar tests existentes que esperaban inversión instantánea**
  - `MarchaReversaReplacesResidualForwardVelocityImmediately` — asertaba `z < 0` con velocidad inicial +4. Cambiar a:

    ```csharp
    Assert.Less(rb.linearVelocity.z, 4f,
        "Al entrar en Reversa, la velocidad debe reducirse en el primer paso");
    ```

  - `Scenario6_MarchaReversa...` — el sub-assert de la línea 257 (`Assert.Less(rb.linearVelocity.z, 0f, "... suprime de inmediato...")`) falla con +4 m/s residual. Cambiar a verificar que la velocidad se redujo:
    ```csharp
    Assert.Less(rb.linearVelocity.z, 4f,
        "Marcha Reversa debe reducir gradualmente la velocidad de avance residual");
    ```

- [x] **Step 5: Ejecutar la suite completa**

  Run: Unity Test Runner → `VehicleMovementControllerTests` (suite completa)
  Expected: todos pasan.

- [x] **Step 6: Commit**

  ```bash
  git add Assets/Scripts/Vehicle/VehicleMovementController.cs \
          Assets/Tests/Editor/VehicleMovementControllerTests.cs
  git commit -m "feat(S5-08): smooth transition into reverse gear, remove abrupt inertia cut"
  ```

---

## Task 5: Detención progresiva del giro al soltar la palanca de dirección

**Files:**

- Modify: `Assets/Scripts/Vehicle/VehicleMovementController.cs:398-401`
- Test: `Assets/Tests/Editor/VehicleMovementControllerTests.cs`

**Interfaces:**

- Consumes: `settings.AngularDeceleration` (Task 2).
- Produces: rama `!hasTurnAction` usa `Mathf.MoveTowards` en lugar de `Vector3.zero`.

- [x] **Step 1: Escribir los tests que fallan**

```csharp
[Test]
public void TurnBraking_WhenDirectionReleased_AngularVelocityDecreasesProgressively()
{
    controller.CurrentMarcha = Marcha.N;
    controller.CurrentDirection = DireccionPalanca.Ninguna;
    rb.angularVelocity = new Vector3(0f, 36f * Mathf.Deg2Rad, 0f);

    controller.ApplyMovementStep(0.02f);

    float expectedRad = Mathf.MoveTowards(
        36f * Mathf.Deg2Rad, 0f, settings.AngularDeceleration * Mathf.Deg2Rad * 0.02f);
    Assert.AreEqual(expectedRad, rb.angularVelocity.y, 1e-4f,
        "Al soltar el giro, la velocidad angular debe reducirse con AngularDeceleration * dt");
    Assert.Greater(rb.angularVelocity.y, 0f, "No debe cortar el giro a 0 en un único paso");
}

[Test]
public void TurnBraking_SlowsToZeroOverTime()
{
    controller.CurrentMarcha = Marcha.N;
    controller.CurrentDirection = DireccionPalanca.Ninguna;
    rb.angularVelocity = new Vector3(0f, 36f * Mathf.Deg2Rad, 0f);

    for (int i = 0; i < 60; i++)
    {
        controller.ApplyMovementStep(0.02f);
    }

    Assert.AreEqual(0f, rb.angularVelocity.y, 0.01f, "El giro debe detenerse completamente");
}
```

- [x] **Step 2: Ejecutar los tests y verificar que fallan**

  Run: Unity Test Runner → ambos tests de TurnBraking
  Expected: FAIL

- [x] **Step 3: Reemplazar el corte brusco de angular velocity**

  Localizar el `else` interior (dentro de `!hasLinearAction`):

  ```csharp
  else
  {
      rb.angularVelocity = Vector3.zero;
  }
  ```

  Reemplazar por:

  ```csharp
  else
  {
      float currentYawDegBrake = rb.angularVelocity.y * Mathf.Rad2Deg;
      float angDecStep = settings.AngularDeceleration * fixedDeltaTime;
      float newYawBrake = Mathf.MoveTowards(currentYawDegBrake, 0f, angDecStep);
      rb.angularVelocity = new Vector3(0f, newYawBrake * Mathf.Deg2Rad, 0f);
  }
  ```

- [x] **Step 4: Ejecutar los tests nuevos y verificar que pasan**

  Run: Unity Test Runner → ambos tests de TurnBraking
  Expected: PASS

- [x] **Step 5: Verificar tests existentes relacionados con giro y la suite completa**

  > `ChangingFromTurnToForwardClearsResidualAngularVelocity` está en la rama `hasLinearAction=true` (línea 373), que ya asigna `Vector3.zero` y no cambia aquí. Debe seguir pasando.

  Run: Unity Test Runner → `VehicleMovementControllerTests` + `VehicleMovementSettingsTests`
  Expected: todos pasan.

- [x] **Step 6: Commit**

  ```bash
  git add Assets/Scripts/Vehicle/VehicleMovementController.cs \
          Assets/Tests/Editor/VehicleMovementControllerTests.cs
  git commit -m "feat(S5-08): progressive angular braking when direction lever released"
  ```

---

## Task 6: Verificación de los 7 escenarios de aceptación y PR

**Files:**

- Test: `Assets/Tests/Editor/VehicleMovementControllerTests.cs`

**Interfaces:**

- Consumes: todo lo producido en Tasks 1-5.
- Produces: suite de tests que mapea uno a uno con los 7 escenarios de aceptación de la HU.

- [x] **Step 1: Mapear cada escenario a un test**

  | Escenario HU                   | Test que lo cubre                                                                  |
  | ------------------------------ | ---------------------------------------------------------------------------------- |
  | 1 — Arranque progresivo        | `TranslationUsesAccelerationAndFixedDeltaTimeToApproachTarget` (existente)         |
  | 2 — Frenado progresivo         | `Braking_WhenPalancaSuelta_LinearVelocityDecreasesByDecelerationStep` (Task 3)     |
  | 3 — Cambio de marcha sin tirón | `Braking_WhenChangingToMarchaN_SlowsToZeroOverMultipleSteps` (Task 3)              |
  | 4 — Giro con inercia           | `TurnBraking_WhenDirectionReleased_AngularVelocityDecreasesProgressively` (Task 5) |
  | 5 — Reversa sin sacudida       | `Reversa_WithResidualForwardVelocity_DeceleratesSmoothly` (Task 4)                 |
  | 6 — Sin drift lateral          | `TankControl_LateralDriftDampedToZero_PreservesForwardVelocity` (existente)        |
  | 7 — Parámetros ajustables      | `DefaultDecelerationParameters_MatchAcceleration` (Task 2)                         |

- [x] **Step 2: Escribir el test de ajuste de parámetros en caliente (Escenario 7 completo)**

```csharp
[Test]
public void Scenario7_AdjustingDecelerationAtRuntime_AffectsBrakingRate()
{
    var serializedSettings = new SerializedObject(settings);
    SerializedProperty dec = serializedSettings.FindProperty("deceleration");
    Assert.IsNotNull(dec, "El campo serializado 'deceleration' debe existir en VehicleMovementSettings");

    dec.floatValue = 1.0f;
    serializedSettings.ApplyModifiedPropertiesWithoutUndo();

    controller.CurrentMarcha = Marcha.N;
    controller.CurrentDirection = DireccionPalanca.Ninguna;
    rb.linearVelocity = new Vector3(0f, 0f, 4f);

    controller.ApplyMovementStep(0.02f);

    Assert.AreEqual(4f - 0.02f, rb.linearVelocity.z, 1e-4f,
        "Un deceleration de 1 m/s² debe reducir la velocidad 0.02 m/s en un paso de 0.02s");
}
```

- [x] **Step 3: Ejecutar el test y verificar que pasa**

  Run: Unity Test Runner → `Scenario7_AdjustingDecelerationAtRuntime_AffectsBrakingRate`
  Expected: PASS

- [x] **Step 4: Ejecutar la suite completa**

  Run: Unity Test Runner → Edit Mode → todos los tests
  Expected: todos pasan.

- [x] **Step 5: Revisar diff final**

  ```bash
  git diff main..HEAD --stat
  ```

  Verificar que solo cambian los 4 archivos esperados.

- [x] **Step 6: Commit y push**

  ```bash
  git add Assets/Tests/Editor/VehicleMovementControllerTests.cs
  git commit -m "test(S5-08): acceptance test coverage for all 7 scenarios"
  git push origin feature/S5-08-suavizar-movimiento
  ```

- [x] **Step 7: Abrir PR**
  - Base: `main` → Head: `feature/S5-08-suavizar-movimiento`
  - Título: `feat(S5-08): recalibrar marchas y suavizar arranque, frenado y giro`
  - Revisor: Noé Abel Vargas López
  - Descripción: referenciar HU S5-08; mencionar recalibración (M1=25%, M2=80%, M3=120%) y los 7 escenarios cubiertos.
